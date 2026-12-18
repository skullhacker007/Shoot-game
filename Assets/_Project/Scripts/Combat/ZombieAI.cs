using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// AI controller for all zombie archetypes (ShirtlessZombieFree, ZombieMale_AAB, ZombieMutant, FatZombie).
/// Chases the player using CharacterController, raises arms in a zombie stance via Humanoid IK,
/// swipes to damage the player at close range, and collapses when defeated.
/// </summary>
[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(Health))]
public class ZombieAI : MonoBehaviour
{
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
    private static readonly List<ZombieAI> ActiveInstances = new List<ZombieAI>();
    private static readonly RaycastHit[] AttackObstructionBuffer = new RaycastHit[12];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        ActiveInstances.Clear();
    }

    private Animator animator;
    private CharacterController controller;
    private Health health;
    private Transform targetPlayer;
    private Health targetHealth;
    private CharacterController targetController;

    private Vector3 homePoint;
    private Vector3 patrolTarget;
    private float nextPatrolPickTime;
    private float patrolPauseUntil;
    private float nextGroanTime;
    private float lastRecordedHealth;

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
    private Quaternion deathStartRot;
    private Quaternion deathEndRot;

    public bool IsChasing { get; private set; }

    private void Awake()
    {
        animator = GetComponent<Animator>();
        controller = GetComponent<CharacterController>();
        health = GetComponent<Health>();

        animator.applyRootMotion = false;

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
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        homePoint = transform.position;
        patrolTarget = homePoint;
        nextGroanTime = Time.time + Random.Range(2f, 8f);
        lastRecordedHealth = health != null ? health.MaxHealth : 100f;

        personalMoveSpeed = moveSpeed * Random.Range(0.78f, 1.24f);
        personalPatrolSpeed = patrolSpeed * Random.Range(0.80f, 1.20f);
        personalChaseRange = chaseRange * Random.Range(0.68f, 1.05f);
        flankAngleOffset = Random.Range(-56f, 56f);
        flankDriftPhase = Random.Range(0f, Mathf.PI * 2f);
    }

    public void SetHomePoint(Vector3 pos)
    {
        homePoint = pos;
        patrolTarget = pos;
    }

    /// <summary>Applies archetype movement, range, and combat values to this zombie instance.</summary>
    public void ApplyArchetype(ZombieArchetype archetype)
    {
        if (archetype == null)
        {
            return;
        }

        moveSpeed = archetype.MoveSpeed;
        patrolSpeed = archetype.PatrolSpeed;
        chaseRange = archetype.ChaseRange;
        attackRange = archetype.AttackRange;
        attackHitRadius = archetype.AttackHitRadius;
        attackDamagePercent = archetype.AttackDamagePercent;
        attackCooldown = archetype.AttackCooldown;

        personalMoveSpeed = moveSpeed * Random.Range(0.78f, 1.24f);
        personalPatrolSpeed = patrolSpeed * Random.Range(0.80f, 1.20f);
        personalChaseRange = chaseRange * Random.Range(0.72f, 1.08f);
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
            health.HealthChanged += OnHealthChanged;
        }
    }

    private void OnDisable()
    {
        ActiveInstances.Remove(this);
        IsChasing = false;
        if (health != null)
        {
            health.Died -= OnDied;
            health.HealthChanged -= OnHealthChanged;
        }
    }

    private void OnHealthChanged(float current, float max)
    {
        if (current < lastRecordedHealth && current > 0f)
        {
            GameAudio.PlayZombieHit(transform.position + Vector3.up * 1.4f);
        }
        lastRecordedHealth = current;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f)
        {
            return;
        }

        if (health.IsDead)
        {
            IsChasing = false;
            UpdateDeathCollapse(dt);
            return;
        }

        EnsureTarget();

        bool grounded = controller.isGrounded;
        if (!grounded && transform.position.y <= 0.001f && verticalVelocity <= 0f &&
            !Physics.Raycast(transform.position + Vector3.up * 0.25f, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore))
        {
            Vector3 pos = transform.position;
            pos.y = 0f;
            transform.position = pos;
            verticalVelocity = 0f;
            grounded = true;
        }

        verticalVelocity = grounded && verticalVelocity < 0f ? -2f : verticalVelocity + gravity * dt;

        float currentSpeed = 0f;
        Vector3 moveDir = Vector3.zero;
        bool chasingNow = false;

        float distance = 999f;
        if (targetPlayer != null && targetHealth != null && !targetHealth.IsDead)
        {
            Vector3 toPlayer = targetPlayer.position - transform.position;
            toPlayer.y = 0f;
            distance = toPlayer.magnitude;
            bool playerDeepInWater = FloodedGroundsBackground.HasWater && targetPlayer.position.y < FloodedGroundsBackground.WaterLevelY - 0.6f;

            if (distance <= personalChaseRange && !playerDeepInWater)
            {
                chasingNow = true;
                if (Time.time >= nextGroanTime)
                {
                    nextGroanTime = Time.time + Random.Range(4.5f, 10.5f);
                    GameAudio.PlayZombieGroan(transform.position + Vector3.up * 1.5f);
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
                    Quaternion targetRot = Quaternion.LookRotation(distance <= 3.5f ? directDir : steerDir);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeed * dt);

                    if (attackTimer <= 0f && distance > attackRange * 0.85f && TryResolveDryMoveDirection(steerDir, out Vector3 safeDir))
                    {
                        moveDir = safeDir;
                        currentSpeed = personalMoveSpeed;
                    }
                }

                if (attackTimer <= 0f && Time.time >= nextAttackTime && IsPlayerOnSameFloorAndInRange(attackRange))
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

        Vector3 motion = moveDir * currentSpeed + Vector3.up * verticalVelocity;
        controller.Move(motion * dt);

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

        Vector3 toPatrol = patrolTarget - transform.position;
        toPatrol.y = 0f;
        if (toPatrol.magnitude > 0.9f)
        {
            Vector3 desired = toPatrol.normalized + ComputeSeparationVector(2.8f) * 1.2f;
            desired.y = 0f;
            Vector3 dir = desired.sqrMagnitude > 0.001f ? desired.normalized : toPatrol.normalized;
            if (TryResolveDryMoveDirection(dir, out Vector3 safeDir))
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(safeDir), turnSpeed * 0.55f * dt);
                moveDir = safeDir;
                currentSpeed = personalPatrolSpeed;
            }
        }
    }

    private Vector3 ComputeSeparationVector(float radius)
    {
        Vector3 push = Vector3.zero;
        float radiusSq = radius * radius;
        Vector3 myPos = transform.position;

        for (int i = 0; i < ActiveInstances.Count; i++)
        {
            ZombieAI other = ActiveInstances[i];
            if (other == null || other == this || (other.health != null && other.health.IsDead))
            {
                continue;
            }

            Vector3 diff = myPos - other.transform.position;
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
        if (!FloodedGroundsBackground.HasWater)
        {
            return false;
        }

        Vector3 aheadProbe = transform.position + dir * 1.1f + Vector3.up * 0.5f;
        Vector3 aheadSurface = FloodedGroundsBackground.SampleSurfaceBelow(aheadProbe);
        return aheadSurface.y < FloodedGroundsBackground.WaterLevelY - 0.35f;
    }

    private void StartAttack()
    {
        attackTimer = 0.45f;
        attackDealtDamage = false;
        nextAttackTime = Time.time + attackCooldown;
        GameAudio.PlayZombieAttack(transform.position + Vector3.up * 1.5f);
    }

    private void UpdateAttack(float dt)
    {
        if (attackTimer <= 0f)
        {
            return;
        }

        attackTimer -= dt;

        // Deal damage near the peak of the swipe (~0.22s in).
        if (!attackDealtDamage && attackTimer <= 0.23f)
        {
            attackDealtDamage = true;
            if (IsPlayerOnSameFloorAndInRange(attackHitRadius))
            {
                targetHealth.TakeDamage(targetHealth.MaxHealth * attackDamagePercent / 100f, transform.forward);
            }
        }
    }

    /// <summary>
    /// Returns true only when the target player is on the same floor (within vertical reach,
    /// within horizontal attack radius, and with no floor/ceiling/wall collider blocking the strike).
    /// </summary>
    private bool IsPlayerOnSameFloorAndInRange(float maxHorizontalRadius)
    {
        if (targetPlayer == null || targetHealth == null || targetHealth.IsDead)
        {
            return false;
        }

        Vector3 toTarget = targetPlayer.position - transform.position;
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
        Vector3 origin = transform.position + Vector3.up * zombieStrikeHeight;
        Vector3 targetCenter = targetPlayer.position + Vector3.up * playerBodyHeight;
        Vector3 ray = targetCenter - origin;
        float rayLen = ray.magnitude;
        if (rayLen <= 0.02f)
        {
            return true;
        }

        int hits = Physics.RaycastNonAlloc(origin, ray / rayLen, AttackObstructionBuffer, rayLen, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits; i++)
        {
            Collider col = AttackObstructionBuffer[i].collider;
            if (col == null || col.transform.IsChildOf(transform) || col.transform.IsChildOf(targetPlayer))
            {
                continue;
            }

            if (col.GetComponentInParent<ZombieAI>() != null)
            {
                continue;
            }

            return false;
        }

        return true;
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (layerIndex != 0 || animator == null || health.IsDead)
        {
            return;
        }

        if (targetPlayer != null && (targetPlayer.position - transform.position).sqrMagnitude > 3600f)
        {
            return;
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

        // Zombie outstretched arms pose + forward swipe when attacking, scaled to body width/height.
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
        animator.enabled = false;
        controller.enabled = false;
        deathStartRot = transform.rotation;
        deathEndRot = Quaternion.Euler(-85f, transform.eulerAngles.y, 0f);
        GameAudio.PlayZombieDeath(transform.position + Vector3.up * 1.2f);
        Destroy(gameObject, 3f);
    }

    private void UpdateDeathCollapse(float dt)
    {
        if (deathFallProgress >= 1f)
        {
            return;
        }

        deathFallProgress = Mathf.Min(1f, deathFallProgress + dt * 3f);
        transform.rotation = Quaternion.Slerp(deathStartRot, deathEndRot, deathFallProgress);
    }
}
