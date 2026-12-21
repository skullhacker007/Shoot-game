using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Pooled AI controller for all zombie archetypes.
/// Uses O(1) spatial-grid separation, staggered water queries, obstacle-avoidance steering,
/// frustum-culled Humanoid IK, hit stagger/knockback, directional collapse death, and contact blob shadows.
/// </summary>
[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(Health))]
public class ZombieAI : MonoBehaviour
{
    private const float IkCullDistanceSq = 42f * 42f;
    private const float WaterCheckInterval = 0.16f;
    private const float ObstacleProbeDist = 1.6f;
    private const float MaxFrameDeltaTime = 0.05f;
    private const int MaxMoveSubSteps = 4;

    [SerializeField] private float moveSpeed = 2.2f;
    [SerializeField] private float patrolSpeed = 1.1f;
    [SerializeField] private float chaseRange = 38f;
    [SerializeField] private float turnSpeed = 360f;
    [SerializeField] private float attackRange = 1.75f;
    [SerializeField] private float attackHitRadius = 2.1f;
    [Tooltip("Maximum vertical height difference (meters) allowed for a zombie to hit a player on the same floor.")]
    [SerializeField] private float maxAttackVerticalDelta = 1.45f;
    [Tooltip("Damage per strike, as a percent of the target's max health.")]
    [SerializeField] private float attackDamagePercent = 1f;
    [SerializeField] private float attackCooldown = 1.35f;
    [SerializeField] private float gravity = -18f;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
    private static readonly List<ZombieAI> ActiveInstances = new List<ZombieAI>(96);
    private static readonly RaycastHit[] AttackObstructionBuffer = new RaycastHit[16];
    private static Camera cachedCam;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        ActiveInstances.Clear();
        cachedCam = null;
    }

    private Animator animator;
    private CharacterController controller;
    private Health health;
    private Transform targetPlayer;
    private Health targetHealth;
    private CharacterController targetController;
    private ZombieArchetype currentArchetype;
    private ZombieSpatialGrid spatialGrid;

    private Vector3 homePoint;
    private Vector3 patrolTarget;
    private Vector3 cachedPosition;
    private Vector3 cachedWaterSafeDir;
    private Vector3 staggerVelocity;
    private float staggerTimer;
    private float nextPatrolPickTime;
    private float patrolPauseUntil;
    private float nextGroanTime;
    private float nextWaterCheckTime;
    private float lastWaterSafeResult;
    private float nextObstacleCheckTime;
    private float nextPlayerSearchTime;
    private float obstacleAvoidAngle;
    private float waveSpeedMultiplier = 1f;

    private float personalMoveSpeed;
    private float personalPatrolSpeed;
    private float personalChaseRange;
    private float flankAngleOffset;
    private float flankDriftPhase;

    private float verticalVelocity;
    private float nextAttackTime;
    private float attackTimer;
    private bool attackDealtDamage;
    private bool deathHandled;
    private float deathFallProgress;
    private float deathTimer;
    private Quaternion deathStartRot;
    private Quaternion deathEndRot;
    private bool readyToReturnToPool;

    public bool IsChasing { get; private set; }
    public bool IsAlive => health != null && !health.IsDead;
    public bool ReadyToReturnToPool => readyToReturnToPool;
    public Vector3 CachedPosition => cachedPosition;
    public string ArchetypeId => currentArchetype != null ? currentArchetype.Id : string.Empty;
    public Health HealthComponent => health;
    public CharacterController ControllerComponent => controller;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        controller = GetComponent<CharacterController>();
        health = GetComponent<Health>();

        animator.applyRootMotion = false;
        GameLayers.SetLayerRecursively(gameObject, GameLayers.ZombieLayer);

        if (controller.center == Vector3.zero && Mathf.Approximately(controller.height, 2f))
        {
            controller.height = 1.85f;
            controller.radius = 0.35f;
            controller.center = new Vector3(0f, 0.92f, 0f);
            controller.stepOffset = 0.3f;
            controller.skinWidth = 0.05f;
        }

        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (r.gameObject.name == "BlobShadow") continue;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        BlobShadow.Attach(gameObject, Mathf.Max(0.45f, controller.radius * 1.45f));

        homePoint = transform.position;
        patrolTarget = homePoint;
        cachedPosition = transform.position;
        RandomizePersonalTraits();
    }

    private void RandomizePersonalTraits()
    {
        nextGroanTime = Time.time + Random.Range(2f, 8f);
        nextWaterCheckTime = Time.time + Random.Range(0f, WaterCheckInterval);
        nextObstacleCheckTime = Time.time + Random.Range(0f, 0.2f);
        personalMoveSpeed = moveSpeed * waveSpeedMultiplier * Random.Range(0.78f, 1.24f);
        personalPatrolSpeed = patrolSpeed * Random.Range(0.80f, 1.20f);
        personalChaseRange = chaseRange * Random.Range(0.68f, 1.05f);
        flankAngleOffset = Random.Range(-56f, 56f);
        flankDriftPhase = Random.Range(0f, Mathf.PI * 2f);
    }

    public void SetSpatialGrid(ZombieSpatialGrid grid)
    {
        spatialGrid = grid;
    }

    public void SetHomePoint(Vector3 pos)
    {
        homePoint = pos;
        patrolTarget = pos;
        cachedPosition = pos;
    }

    public void SetWaveSpeedMultiplier(float multiplier)
    {
        waveSpeedMultiplier = Mathf.Clamp(multiplier, 0.75f, 1.65f);
        personalMoveSpeed = moveSpeed * waveSpeedMultiplier * Random.Range(0.85f, 1.20f);
    }

    public void ApplyArchetype(ZombieArchetype archetype)
    {
        if (archetype == null)
        {
            return;
        }

        currentArchetype = archetype;
        moveSpeed = archetype.MoveSpeed;
        patrolSpeed = archetype.PatrolSpeed;
        chaseRange = archetype.ChaseRange;
        attackRange = archetype.AttackRange;
        attackHitRadius = archetype.AttackHitRadius;
        attackDamagePercent = archetype.AttackDamagePercent;
        attackCooldown = archetype.AttackCooldown;
        RandomizePersonalTraits();
    }

    /// <summary>Prepares a pooled zombie for clean reuse at a new spawn location.</summary>
    public void ResetForPool(Vector3 spawnPos, Quaternion rotation, ZombieArchetype archetype, float speedMult)
    {
        readyToReturnToPool = false;
        deathHandled = false;
        deathFallProgress = 0f;
        deathTimer = 0f;
        staggerTimer = 0f;
        staggerVelocity = Vector3.zero;
        verticalVelocity = 0f;
        attackTimer = 0f;
        attackDealtDamage = false;
        nextAttackTime = 0f;
        IsChasing = false;
        obstacleAvoidAngle = 0f;
        lastWaterSafeResult = 0f;
        cachedWaterSafeDir = Vector3.zero;
        nextWaterCheckTime = 0f;
        nextObstacleCheckTime = 0f;
        nextPatrolPickTime = 0f;
        patrolPauseUntil = 0f;
        nextPlayerSearchTime = 0f;
        waveSpeedMultiplier = Mathf.Clamp(speedMult, 0.75f, 1.65f);

        if (controller != null)
        {
            controller.enabled = false;
        }
        transform.SetPositionAndRotation(spawnPos, rotation);
        if (controller != null)
        {
            controller.enabled = true;
        }

        if (animator != null)
        {
            animator.enabled = true;
            animator.Rebind();
            animator.Update(0f);
        }

        if (archetype != null)
        {
            ApplyArchetype(archetype);
            if (health != null)
            {
                health.ResetForPool(archetype.MaxHealth);
            }
        }
        else if (health != null)
        {
            health.ResetForPool();
        }

        SetHomePoint(spawnPos);
        gameObject.SetActive(true);
    }

    private void OnEnable()
    {
        if (!ActiveInstances.Contains(this))
        {
            ActiveInstances.Add(this);
        }
        if (health != null)
        {
            health.Died += OnDied;
            health.Damaged += OnDamaged;
        }
    }

    private void OnDisable()
    {
        ActiveInstances.Remove(this);
        IsChasing = false;
        if (health != null)
        {
            health.Died -= OnDied;
            health.Damaged -= OnDamaged;
        }
    }

    private void OnDamaged(float amount, Vector3 hitDir, bool isHeadshot)
    {
        if (health.IsDead)
        {
            return;
        }

        GameAudio.PlayZombieHit(cachedPosition + Vector3.up * 1.4f);

        // Apply crisp knockback/stagger impulse scaled up on headshots.
        Vector3 flatDir = new Vector3(hitDir.x, 0f, hitDir.z);
        if (flatDir.sqrMagnitude > 0.001f)
        {
            float knockStrength = isHeadshot ? 4.2f : Mathf.Clamp(amount * 0.06f, 1.2f, 3.0f);
            staggerVelocity = flatDir.normalized * knockStrength;
            staggerTimer = isHeadshot ? 0.24f : 0.12f;
        }
    }

    private void Update()
    {
        float rawDt = Time.deltaTime;
        if (rawDt <= 0f)
        {
            return;
        }
        float dt = Mathf.Min(rawDt, MaxFrameDeltaTime);

        cachedPosition = transform.position;

        if (health.IsDead)
        {
            IsChasing = false;
            UpdateDeathCollapse(dt);
            return;
        }

        EnsureTarget();

        bool grounded = controller.isGrounded;
        if (!grounded && cachedPosition.y <= 0.001f && verticalVelocity <= 0f &&
            !Physics.Raycast(cachedPosition + Vector3.up * 0.25f, Vector3.down, 2f, GameLayers.EnvironmentMask, QueryTriggerInteraction.Ignore))
        {
            cachedPosition.y = 0f;
            controller.enabled = false;
            transform.position = cachedPosition;
            controller.enabled = true;
            verticalVelocity = 0f;
            grounded = true;
        }

        verticalVelocity = grounded && verticalVelocity < 0f ? -2f : verticalVelocity + gravity * dt;

        float currentSpeed = 0f;
        Vector3 moveDir = Vector3.zero;
        bool chasingNow = false;

        if (staggerTimer > 0f)
        {
            staggerTimer = Mathf.Max(0f, staggerTimer - dt);
        }

        if (staggerVelocity.sqrMagnitude > 0.0001f)
        {
            staggerVelocity = Vector3.MoveTowards(staggerVelocity, Vector3.zero, 14f * dt);
        }
        else
        {
            staggerVelocity = Vector3.zero;
        }

        if (targetPlayer != null && targetHealth != null && !targetHealth.IsDead)
        {
            Vector3 toPlayer = targetPlayer.position - cachedPosition;
            toPlayer.y = 0f;
            float distance = toPlayer.magnitude;
            bool playerDeepInWater = FloodedGroundsBackground.IsDeepWaterAt(targetPlayer.position, out _);

            if (distance <= personalChaseRange && !playerDeepInWater)
            {
                chasingNow = true;
                if (Time.time >= nextGroanTime)
                {
                    nextGroanTime = Time.time + Random.Range(4.5f, 10.5f);
                    GameAudio.PlayZombieGroan(cachedPosition + Vector3.up * 1.5f);
                }

                if (distance > 0.01f)
                {
                    Vector3 directDir = toPlayer / distance;
                    float flankBlend = Mathf.InverseLerp(3.2f, 16f, distance);
                    float dynamicFlank = flankAngleOffset * Mathf.Sin(Time.time * 0.45f + flankDriftPhase);
                    float appliedFlank = Mathf.Lerp(flankAngleOffset, dynamicFlank, 0.35f) * flankBlend;

                    Vector3 desiredDir = Quaternion.Euler(0f, appliedFlank, 0f) * directDir;
                    desiredDir += ComputeSeparationVector(2.5f) * 1.4f;
                    desiredDir.y = 0f;

                    Vector3 steerDir = desiredDir.sqrMagnitude > 0.001f ? desiredDir.normalized : directDir;
                    steerDir = ApplyObstacleAvoidance(steerDir);

                    Quaternion targetRot = Quaternion.LookRotation(distance <= 3.5f ? directDir : steerDir);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeed * dt);

                    if (staggerTimer <= 0.05f && attackTimer <= 0f && distance > attackRange * 0.85f &&
                        TryResolveDryMoveDirectionCached(steerDir, out Vector3 safeDir))
                    {
                        moveDir = safeDir;
                        currentSpeed = personalMoveSpeed;
                    }
                }

                if (staggerTimer <= 0f && attackTimer <= 0f && Time.time >= nextAttackTime && IsPlayerOnSameFloorAndInRange(attackRange))
                {
                    StartAttack();
                }
            }
            else if (distance <= 90f)
            {
                UpdatePatrol(dt, ref moveDir, ref currentSpeed);
            }
        }

        UpdateAttack(dt);
        IsChasing = chasingNow || attackTimer > 0f;

        Vector3 motion = moveDir * currentSpeed + staggerVelocity + Vector3.up * verticalVelocity;
        MoveControllerSubStepped(motion * dt);
        cachedPosition = transform.position;

        animator.SetBool(IsGroundedHash, grounded);
        animator.SetFloat(SpeedHash, currentSpeed, 0.15f, dt);
    }

    private void UpdatePatrol(float dt, ref Vector3 moveDir, ref float currentSpeed)
    {
        if (Time.time < patrolPauseUntil)
        {
            return;
        }

        if (Time.time >= nextPatrolPickTime)
        {
            nextPatrolPickTime = Time.time + Random.Range(4.5f, 9.5f);
            patrolPauseUntil = Time.time + Random.Range(0.8f, 2.6f);
            float wanderAngle = Random.Range(0f, Mathf.PI * 2f);
            Vector2 offset = new Vector2(Mathf.Cos(wanderAngle), Mathf.Sin(wanderAngle)) * Random.Range(8f, 22f);
            patrolTarget = homePoint + new Vector3(offset.x, 0f, offset.y);
            return;
        }

        Vector3 toPatrol = patrolTarget - cachedPosition;
        toPatrol.y = 0f;
        if (toPatrol.magnitude > 0.9f)
        {
            Vector3 desired = toPatrol.normalized + ComputeSeparationVector(2.8f) * 1.2f;
            desired.y = 0f;
            Vector3 dir = desired.sqrMagnitude > 0.001f ? desired.normalized : toPatrol.normalized;
            dir = ApplyObstacleAvoidance(dir);
            if (TryResolveDryMoveDirectionCached(dir, out Vector3 safeDir))
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(safeDir), turnSpeed * 0.55f * dt);
                moveDir = safeDir;
                currentSpeed = personalPatrolSpeed;
            }
        }
    }

    private void MoveControllerSubStepped(Vector3 displacement)
    {
        if (controller == null || !controller.enabled)
        {
            return;
        }

        // Safety net: a move must never end inside solid geometry. Undo the move if it caused an overlap.
        Vector3 startPos = transform.position;
        bool startedClear = !ObstacleGuard.OverlapsSolid(controller, startPos);
        MoveControllerCore(displacement);
        if (startedClear && ObstacleGuard.OverlapsSolid(controller, transform.position))
        {
            ObstacleGuard.RestorePosition(controller, transform, startPos);
        }
    }

    private void MoveControllerCore(Vector3 displacement)
    {
        if (controller == null || !controller.enabled)
        {
            return;
        }

        Vector3 safePlanar = ClampHorizontalMovementWithSlide(new Vector3(displacement.x, 0f, displacement.z));
        Vector3 finalDisplacement = new Vector3(safePlanar.x, displacement.y, safePlanar.z);

        float maxStep = Mathf.Max(0.14f, controller.radius * 0.5f);
        float planarMag = Mathf.Sqrt(finalDisplacement.x * finalDisplacement.x + finalDisplacement.z * finalDisplacement.z);
        int steps = planarMag > maxStep
            ? Mathf.Min(MaxMoveSubSteps, Mathf.CeilToInt(planarMag / maxStep))
            : 1;

        if (steps == 1)
        {
            controller.Move(finalDisplacement);
            return;
        }

        Vector3 stepDelta = finalDisplacement / steps;
        for (int i = 0; i < steps; i++)
        {
            controller.Move(stepDelta);
        }
    }

    private Vector3 ClampHorizontalMovementWithSlide(Vector3 planarDelta)
    {
        float dist = planarDelta.magnitude;
        if (dist <= 0.0005f)
        {
            return Vector3.zero;
        }

        float skinMargin = Mathf.Max(0.03f, controller.skinWidth);
        float castRadius = Mathf.Max(0.18f, controller.radius + 0.01f);
        float stepLift = Mathf.Max(controller.stepOffset, 0.25f);
        float bottomY = transform.position.y + stepLift + castRadius;
        float topY = Mathf.Max(bottomY, transform.position.y + controller.height - castRadius);
        Vector3 originOffset = new Vector3(transform.position.x, 0f, transform.position.z);

        Vector3 accumulated = Vector3.zero;
        Vector3 remaining = planarDelta;

        for (int iter = 0; iter < 2; iter++)
        {
            float remDist = remaining.magnitude;
            if (remDist <= 0.0005f)
            {
                break;
            }

            Vector3 dir = remaining / remDist;
            Vector3 p1 = new Vector3(originOffset.x + accumulated.x, bottomY, originOffset.z + accumulated.z);
            Vector3 p2 = new Vector3(originOffset.x + accumulated.x, topY, originOffset.z + accumulated.z);

            if (Physics.CapsuleCast(
                p1, p2, castRadius, dir, out RaycastHit hit, remDist + skinMargin,
                GameLayers.SolidWorldMask, QueryTriggerInteraction.Ignore) &&
                hit.collider != null &&
                hit.collider != controller &&
                hit.normal.y < 0.55f)
            {
                float safeAdvance = Mathf.Max(0f, hit.distance - skinMargin);
                accumulated += dir * safeAdvance;

                Vector3 flatNormal = new Vector3(hit.normal.x, 0f, hit.normal.z);
                if (flatNormal.sqrMagnitude < 0.0001f)
                {
                    break;
                }
                flatNormal.Normalize();

                Vector3 leftover = dir * (remDist - safeAdvance);
                float intoWall = Vector3.Dot(leftover, flatNormal);
                remaining = intoWall < 0f ? leftover - flatNormal * intoWall : leftover;
            }
            else
            {
                accumulated += remaining;
                break;
            }
        }

        return accumulated;
    }

    private Vector3 ApplyObstacleAvoidance(Vector3 steerDir)
    {
        if (Time.time >= nextObstacleCheckTime)
        {
            nextObstacleCheckTime = Time.time + 0.14f;
            float probeRadius = controller != null ? Mathf.Clamp(controller.radius * 0.85f, 0.22f, 0.36f) : 0.30f;
            Vector3 origin = cachedPosition + Vector3.up * 0.72f;
            if (Physics.SphereCast(origin, probeRadius, steerDir, out RaycastHit forwardHit, ObstacleProbeDist, GameLayers.SolidWorldMask, QueryTriggerInteraction.Ignore))
            {
                Vector3 leftDir = Quaternion.Euler(0f, -55f, 0f) * steerDir;
                Vector3 rightDir = Quaternion.Euler(0f, 55f, 0f) * steerDir;
                bool leftBlocked = Physics.SphereCast(origin, probeRadius, leftDir, out RaycastHit leftHit, ObstacleProbeDist, GameLayers.SolidWorldMask, QueryTriggerInteraction.Ignore);
                bool rightBlocked = Physics.SphereCast(origin, probeRadius, rightDir, out RaycastHit rightHit, ObstacleProbeDist, GameLayers.SolidWorldMask, QueryTriggerInteraction.Ignore);

                if (!leftBlocked && rightBlocked)
                {
                    obstacleAvoidAngle = -60f;
                }
                else if (leftBlocked && !rightBlocked)
                {
                    obstacleAvoidAngle = 60f;
                }
                else if (leftBlocked && rightBlocked)
                {
                    obstacleAvoidAngle = leftHit.distance >= rightHit.distance ? -80f : 80f;
                }
                else
                {
                    Vector3 slide = Vector3.ProjectOnPlane(steerDir, forwardHit.normal);
                    slide.y = 0f;
                    if (slide.sqrMagnitude > 0.001f)
                    {
                        float signed = Vector3.SignedAngle(steerDir, slide.normalized, Vector3.up);
                        obstacleAvoidAngle = Mathf.Clamp(signed, -80f, 80f);
                        if (Mathf.Abs(obstacleAvoidAngle) < 25f)
                        {
                            obstacleAvoidAngle = flankAngleOffset >= 0f ? 60f : -60f;
                        }
                    }
                    else
                    {
                        obstacleAvoidAngle = flankAngleOffset >= 0f ? 68f : -68f;
                    }
                }
            }
            else
            {
                obstacleAvoidAngle = 0f;
            }
        }

        return Mathf.Abs(obstacleAvoidAngle) > 0.1f
            ? Quaternion.Euler(0f, obstacleAvoidAngle, 0f) * steerDir
            : steerDir;
    }

    private Vector3 ComputeSeparationVector(float radius)
    {
        if (spatialGrid != null)
        {
            return spatialGrid.ComputeSeparation(this, cachedPosition, radius);
        }

        Vector3 push = Vector3.zero;
        float radiusSq = radius * radius;
        for (int i = 0; i < ActiveInstances.Count; i++)
        {
            ZombieAI other = ActiveInstances[i];
            if (other == null || other == this || !other.IsAlive)
            {
                continue;
            }

            Vector3 diff = cachedPosition - other.cachedPosition;
            diff.y = 0f;
            float sq = diff.sqrMagnitude;
            if (sq > 0.0001f && sq < radiusSq)
            {
                float dist = Mathf.Sqrt(sq);
                push += (diff / dist) * (1f - dist / radius);
            }
        }

        return push;
    }

    private bool TryResolveDryMoveDirectionCached(Vector3 desiredDir, out Vector3 safeDir)
    {
        if (!FloodedGroundsBackground.HasWater)
        {
            safeDir = desiredDir;
            return true;
        }

        if (Time.time < nextWaterCheckTime)
        {
            if (lastWaterSafeResult > 0f)
            {
                safeDir = cachedWaterSafeDir.sqrMagnitude > 0.01f ? cachedWaterSafeDir : desiredDir;
                return true;
            }
            safeDir = Vector3.zero;
            return false;
        }

        nextWaterCheckTime = Time.time + WaterCheckInterval;
        bool ok = TryResolveDryMoveDirection(desiredDir, out safeDir);
        lastWaterSafeResult = ok ? 1f : 0f;
        cachedWaterSafeDir = safeDir;
        return ok;
    }

    private bool TryResolveDryMoveDirection(Vector3 desiredDir, out Vector3 safeDir)
    {
        if (!WouldEnterDeepWater(desiredDir))
        {
            safeDir = desiredDir;
            return true;
        }

        float[] probeAngles = { 42f, -42f, 78f, -78f };
        for (int i = 0; i < probeAngles.Length; i++)
        {
            Vector3 alt = Quaternion.Euler(0f, probeAngles[i], 0f) * desiredDir;
            if (!WouldEnterDeepWater(alt))
            {
                safeDir = alt;
                return true;
            }
        }

        safeDir = Vector3.zero;
        return false;
    }

    private bool WouldEnterDeepWater(Vector3 dir)
    {
        Vector3 aheadProbe = cachedPosition + dir * 1.1f + Vector3.up * 0.5f;
        if (!FloodedGroundsBackground.TryGetWaterSurfaceAt(aheadProbe, out float waterY))
        {
            return false;
        }

        // Check actual walkable surface (bridges/docks/piers) rather than terrain only.
        float surfaceY = FloodedGroundsBackground.SampleSurfaceBelow(aheadProbe).y;
        return surfaceY < waterY - 0.35f;
    }

    private void StartAttack()
    {
        attackTimer = 0.45f;
        attackDealtDamage = false;
        nextAttackTime = Time.time + attackCooldown;
        GameAudio.PlayZombieAttack(cachedPosition + Vector3.up * 1.5f);
    }

    private void UpdateAttack(float dt)
    {
        if (attackTimer <= 0f)
        {
            return;
        }

        attackTimer -= dt;

        if (!attackDealtDamage && attackTimer <= 0.23f)
        {
            attackDealtDamage = true;
            if (IsPlayerOnSameFloorAndInRange(attackHitRadius))
            {
                targetHealth.TakeDamage(targetHealth.MaxHealth * attackDamagePercent / 100f, transform.forward);
            }
        }
    }

    private bool IsPlayerOnSameFloorAndInRange(float maxHorizontalRadius)
    {
        if (targetPlayer == null || targetHealth == null || targetHealth.IsDead)
        {
            return false;
        }

        Vector3 toTarget = targetPlayer.position - cachedPosition;
        if (Mathf.Abs(toTarget.y) > maxAttackVerticalDelta)
        {
            return false;
        }

        toTarget.y = 0f;
        if (toTarget.sqrMagnitude > maxHorizontalRadius * maxHorizontalRadius)
        {
            return false;
        }

        float zombieStrikeHeight = controller != null ? Mathf.Clamp(controller.height * 0.62f, 0.7f, 1.4f) : 1.15f;
        float playerBodyHeight = targetController != null ? Mathf.Max(0.30f, targetController.height * 0.50f) : 0.90f;
        Vector3 origin = cachedPosition + Vector3.up * zombieStrikeHeight;
        Vector3 targetCenter = targetPlayer.position + Vector3.up * playerBodyHeight;
        Vector3 ray = targetCenter - origin;
        float rayLen = ray.magnitude;
        if (rayLen <= 0.02f)
        {
            return true;
        }

        int hits = Physics.RaycastNonAlloc(origin, ray / rayLen, AttackObstructionBuffer, rayLen, GameLayers.SolidWorldMask, QueryTriggerInteraction.Ignore);
        return hits == 0;
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (layerIndex != 0 || animator == null || health.IsDead)
        {
            return;
        }

        if (cachedCam == null || !cachedCam.isActiveAndEnabled)
        {
            cachedCam = Camera.main;
        }

        if (cachedCam != null)
        {
            Vector3 toZombie = cachedPosition - cachedCam.transform.position;
            if (toZombie.sqrMagnitude > IkCullDistanceSq || Vector3.Dot(cachedCam.transform.forward, toZombie) < -2f)
            {
                return;
            }
        }

        float swipe = 0f;
        if (attackTimer > 0f)
        {
            float normalized = 1f - (attackTimer / 0.45f);
            swipe = Mathf.Sin(normalized * Mathf.PI);
        }

        float heightScale = controller != null ? Mathf.Max(0.85f, controller.height / 1.85f) : 1f;
        float handHalfWidth = controller != null ? Mathf.Max(0.24f, controller.radius * 0.72f) : 0.24f;
        float handForward = controller != null ? Mathf.Max(0.42f, controller.radius * 1.15f) : 0.42f;

        Vector3 rightLocal = new Vector3(handHalfWidth - swipe * 0.18f, 1.32f * heightScale - swipe * 0.08f, handForward + swipe * 0.28f);
        Vector3 leftLocal = new Vector3(-handHalfWidth + swipe * 0.18f, 1.30f * heightScale - swipe * 0.08f, (handForward - 0.02f) + swipe * 0.28f);

        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0.85f);
        animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0.65f);
        animator.SetIKPosition(AvatarIKGoal.RightHand, transform.TransformPoint(rightLocal));
        animator.SetIKRotation(AvatarIKGoal.RightHand, Quaternion.LookRotation(transform.forward, transform.up));

        animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0.85f);
        animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0.65f);
        animator.SetIKPosition(AvatarIKGoal.LeftHand, transform.TransformPoint(leftLocal));
        animator.SetIKRotation(AvatarIKGoal.LeftHand, Quaternion.LookRotation(transform.forward, transform.up));
    }

    private void EnsureTarget()
    {
        if (targetPlayer != null)
        {
            return;
        }

        GameObject playerObj = CharacterSpawner.SpawnedCharacter;
        if (playerObj != null)
        {
            targetPlayer = playerObj.transform;
            targetHealth = playerObj.GetComponent<Health>();
            targetController = playerObj.GetComponent<CharacterController>();
            return;
        }

        if (Time.time < nextPlayerSearchTime)
        {
            return;
        }
        nextPlayerSearchTime = Time.time + 0.5f;

        HumanController player = FindFirstObjectByType<HumanController>();
        if (player != null)
        {
            targetPlayer = player.transform;
            targetHealth = player.GetComponent<Health>();
            targetController = player.GetComponent<CharacterController>();
        }
    }

    private void OnDied()
    {
        if (deathHandled)
        {
            return;
        }

        IsChasing = false;
        deathHandled = true;
        deathTimer = 2.6f;
        animator.enabled = false;
        controller.enabled = false;
        deathStartRot = transform.rotation;

        // Collapse away from the lethal shot direction for natural impact feedback.
        Vector3 hitDir = health != null ? health.LastHitDirection : transform.forward;
        Vector3 flatHit = new Vector3(hitDir.x, 0f, hitDir.z);
        Vector3 fallAxis = flatHit.sqrMagnitude > 0.01f
            ? Vector3.Cross(Vector3.up, flatHit.normalized)
            : transform.right;
        deathEndRot = Quaternion.AngleAxis(86f, fallAxis) * transform.rotation;

        GameAudio.PlayZombieDeath(cachedPosition + Vector3.up * 1.2f);
    }

    private void UpdateDeathCollapse(float dt)
    {
        if (deathFallProgress < 1f)
        {
            deathFallProgress = Mathf.Min(1f, deathFallProgress + dt * 3.4f);
            float eased = 1f - (1f - deathFallProgress) * (1f - deathFallProgress);
            transform.rotation = Quaternion.Slerp(deathStartRot, deathEndRot, eased);
        }

        deathTimer -= dt;
        if (deathTimer <= 0f)
        {
            readyToReturnToPool = true;
        }
    }
}
