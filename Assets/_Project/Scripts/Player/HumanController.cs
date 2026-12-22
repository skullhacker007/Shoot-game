using UnityEngine;

/// <summary>
/// Flexible third-person character controller supporting Standing, Crouching ('C'), Prone/Sleep ('X'),
/// auto-detected Swimming in Flooded Grounds water, 8-directional strafing when aiming firearms,
/// and natural posture/limb articulation via Animator IK and LateUpdate bone layering.
/// </summary>
[DefaultExecutionOrder(15)]
[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(CharacterController))]
public class HumanController : MonoBehaviour
{
    public enum StanceMode
    {
        Standing = 0,
        Crouching = 1,
        Prone = 2,
        Swimming = 3,
    }

    [Header("Movement Speeds")]
    [SerializeField] private float walkSpeed = 1.6f;
    [SerializeField] private float runSpeed = 3.8f;
    [SerializeField] private float sprintSpeed = 6.2f;
    [SerializeField] private float crouchSpeed = 2.0f;
    [SerializeField] private float crouchRunSpeed = 2.9f;
    [SerializeField] private float proneSpeed = 1.15f;
    [SerializeField] private float swimSpeed = 1.65f;
    [SerializeField] private float fastSwimSpeed = 2.45f;

    [Header("Rotation & Jump")]
    [SerializeField] private float turnSpeed = 640f;
    [SerializeField] private float aimTurnSpeed = 1080f;
    [SerializeField] private float jumpHeight = 1.2f;
    [SerializeField] private float gravity = -18f;

    [Tooltip("How quickly the locomotion animation blends to a new velocity.")]
    [SerializeField] private float speedDampTime = 0.08f;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveZHash = Animator.StringToHash("MoveZ");
    private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
    private static readonly int JumpHash = Animator.StringToHash("Jump");
    private static readonly int TalkHash = Animator.StringToHash("Talk");
    private static readonly int AttackHash = Animator.StringToHash("Attack");

    private const string SwimAudioResourcePath = "Audio/swiming";
    private const float SwimAudioVolume = 0.55f;
    private const float MaxFrameDeltaTime = 0.05f;
    private const int MaxMoveSubSteps = 6;
    private static readonly Collider[] OverlapBuffer = new Collider[16];

    private Animator animator;
    private CharacterController controller;
    private PlayerWeapons playerWeapons;
    private Camera cachedMainCam;
    private AudioSource swimAudioSource;
    private AudioClip swimAudioClip;
    private bool swimAudioLoadAttempted;

    // Cached humanoid bones for clean Prone ('X'), Crouch ('C'), Running, and Swimming poses.
    private Transform hipsBone;
    private Transform spineBone;
    private Transform chestBone;
    private Transform upperChestBone;
    private Transform neckBone;
    private Transform headBone;
    private Transform leftUpperArm;
    private Transform leftForeArm;
    private Transform leftHand;
    private Transform leftMiddleProximal;
    private Transform rightUpperArm;
    private Transform rightForeArm;
    private Transform rightHand;
    private Transform rightMiddleProximal;
    private Transform leftUpperLeg;
    private Transform leftLowerLeg;
    private Transform leftFoot;
    private Transform rightUpperLeg;
    private Transform rightLowerLeg;
    private Transform rightFoot;

    private StanceMode currentStance = StanceMode.Standing;
    private float verticalVelocity;
    private bool jumpedThisFrame;
    private float airborneTime;
    private float swimPhase;
    private float crawlPhase;
    private float crouchBlend;
    private float proneBlend;
    private float proneBellyBlend;
    private float swimBlend;
    private float runUprightBlend;
    private float activeWaterSurfaceY;
    private Vector3 currentPlanarVelocity;
    private bool isDead;
    private float embeddedTime;

    public StanceMode CurrentStance => currentStance;
    public bool IsDead => isDead;
    public bool IsCrouching => currentStance == StanceMode.Crouching;
    public bool IsProne => currentStance == StanceMode.Prone;
    public bool IsSwimming => currentStance == StanceMode.Swimming;
    public bool IsSprinting { get; private set; }
    public float CurrentSpeed { get; private set; }

    public float CameraFocusHeight
    {
        get
        {
            float baseH = 1.48f;
            baseH = Mathf.Lerp(baseH, 1.12f, crouchBlend);
            baseH = Mathf.Lerp(baseH, 0.48f, proneBlend);
            baseH = Mathf.Lerp(baseH, 1.22f, swimBlend);
            return baseH;
        }
    }

    public float ShoulderOffsetY => Mathf.Lerp(0f, -0.31f, crouchBlend) + Mathf.Lerp(0f, -0.96f, proneBlend);

    private void Awake()
    {
        animator = GetComponent<Animator>();
        controller = GetComponent<CharacterController>();
        playerWeapons = GetComponent<PlayerWeapons>();

        animator.applyRootMotion = false;
        GameLayers.SetLayerRecursively(gameObject, GameLayers.PlayerLayer);
        BlobShadow.Attach(gameObject, 0.50f);
        CacheHumanoidBones();
        ApplyControllerDimensions(1.8f, 0.3f);
    }

    private void CacheHumanoidBones()
    {
        if (animator == null || !animator.isHuman)
        {
            return;
        }

        hipsBone = animator.GetBoneTransform(HumanBodyBones.Hips);
        spineBone = animator.GetBoneTransform(HumanBodyBones.Spine);
        chestBone = animator.GetBoneTransform(HumanBodyBones.Chest);
        upperChestBone = animator.GetBoneTransform(HumanBodyBones.UpperChest);
        neckBone = animator.GetBoneTransform(HumanBodyBones.Neck);
        headBone = animator.GetBoneTransform(HumanBodyBones.Head);
        leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        leftForeArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        leftMiddleProximal = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
        rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        rightForeArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
        rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        rightMiddleProximal = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        leftUpperLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        leftLowerLeg = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        rightUpperLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        rightLowerLeg = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
    }

    private void Update()
    {
        float rawDt = Time.deltaTime;
        if (rawDt <= 0f)
        {
            return;
        }
        float dt = Mathf.Min(rawDt, MaxFrameDeltaTime);

        if (isDead)
        {
            UpdateDeathSleep(dt);
            return;
        }

        UpdateWaterAndStance(dt);
        UpdateColliderForStance(dt);

        bool grounded = CheckGrounded(allowSlopeSnap: true);
        jumpedThisFrame = false;

        Vector2 rawMove = GameInput.Move;
        Vector3 moveInput = new Vector3(rawMove.x, 0f, rawMove.y);
        Vector3 moveDirection = ToCameraRelativeDirection(moveInput);
        bool moving = moveDirection.sqrMagnitude > 0.01f;

        bool shiftHeld = GameInput.SprintHeld;
        IsSprinting = currentStance == StanceMode.Standing && moving && shiftHeld;

        bool aimStrafeMode = !IsSprinting &&
                             currentStance != StanceMode.Swimming &&
                             playerWeapons != null &&
                             playerWeapons.IsHoldingFirearm;

        if (GameInput.JumpPressed)
        {
            if (currentStance == StanceMode.Prone || currentStance == StanceMode.Crouching)
            {
                if (CanStandUp())
                {
                    currentStance = StanceMode.Standing;
                }
            }
            else if (currentStance == StanceMode.Standing && grounded)
            {
                StartJump();
                grounded = false;
            }
        }

        if (GameInput.TalkPressed && currentStance != StanceMode.Prone && currentStance != StanceMode.Swimming)
        {
            animator.SetTrigger(TalkHash);
        }

        if (GameInput.FirePressed &&
            Cursor.lockState == CursorLockMode.Locked &&
            currentStance != StanceMode.Swimming &&
            currentStance != StanceMode.Prone &&
            playerWeapons == null)
        {
            animator.SetTrigger(AttackHash);
        }

        float targetSpeed = 0f;
        Vector3 worldVelocity = Vector3.zero;

        if (moving)
        {
            moveDirection.Normalize();
            targetSpeed = GetSpeedForStance();
            worldVelocity = moveDirection * targetSpeed;
        }

        CurrentSpeed = targetSpeed;
        currentPlanarVelocity = worldVelocity;
        UpdateSwimAudio();

        if (aimStrafeMode)
        {
            Vector3 camForward = GetCameraFlatForward();
            if (camForward.sqrMagnitude > 0.001f)
            {
                Quaternion aimRotation = Quaternion.LookRotation(camForward);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, aimRotation, aimTurnSpeed * dt);
            }
        }
        else if (moving)
        {
            Quaternion moveRotation = Quaternion.LookRotation(moveDirection);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, moveRotation, turnSpeed * dt);
        }

        if (currentStance == StanceMode.Swimming)
        {
            UpdateSwimMotion(worldVelocity, targetSpeed, dt);
            grounded = false;
            airborneTime = 0f;
        }
        else
        {
            if (grounded && !jumpedThisFrame && verticalVelocity <= 0f)
            {
                // Keep feet planted cleanly when running/sprinting down hills so slope bumps don't trigger Fall01.
                // Idle: use a light stick-to-ground force so slopes don't turn a hard downward push into sideways sliding.
                verticalVelocity = moving ? -Mathf.Max(4.5f, worldVelocity.magnitude * 1.2f) : -2f;
            }
            else
            {
                verticalVelocity += gravity * dt;
            }

            Vector3 preMovePos = transform.position;
            MoveControllerSubStepped((worldVelocity + Vector3.up * verticalVelocity) * dt);

            // No input while grounded: the character must stay put. Cancel any slope slide / drift toward water.
            if (!moving && grounded && !jumpedThisFrame && verticalVelocity <= 0f)
            {
                Vector3 afterPos = transform.position;
                if (Mathf.Abs(afterPos.x - preMovePos.x) > 0.0001f || Mathf.Abs(afterPos.z - preMovePos.z) > 0.0001f)
                {
                    ObstacleGuard.RestorePosition(controller, transform, new Vector3(preMovePos.x, afterPos.y, preMovePos.z));
                }
            }

            ResolveObstacleOverlap();
            RecoverIfEmbedded(dt);

            if (!jumpedThisFrame)
            {
                grounded = CheckGrounded(allowSlopeSnap: true);
                if (!grounded && transform.position.y <= 0.001f && verticalVelocity <= 0f && !HasGroundBelow())
                {
                    Vector3 pos = transform.position;
                    pos.y = 0f;
                    controller.enabled = false;
                    transform.position = pos;
                    controller.enabled = true;
                    verticalVelocity = 0f;
                    grounded = true;
                }
            }

            airborneTime = grounded ? 0f : airborneTime + dt;
        }

        EnforceTerrainBoundsAndWaterSurface();

        if (currentStance == StanceMode.Prone && moving)
        {
            crawlPhase += dt * (2.6f + targetSpeed * 2.2f);
        }

        // Convert world velocity to character-local axes; keep base locomotion idle while Swimming/Prone so legs don't walk.
        bool suppressWalkCycles = currentStance == StanceMode.Swimming || currentStance == StanceMode.Prone;
        Vector3 animLocalVel = suppressWalkCycles ? Vector3.zero : transform.InverseTransformDirection(worldVelocity);
        float animSpeed = suppressWalkCycles ? 0f : targetSpeed;
        bool animGrounded = currentStance == StanceMode.Swimming || grounded || (!jumpedThisFrame && airborneTime < 0.18f);

        float targetRunUpright = (currentStance == StanceMode.Standing && animGrounded && targetSpeed > walkSpeed + 0.2f)
            ? Mathf.InverseLerp(walkSpeed + 0.2f, sprintSpeed, targetSpeed)
            : 0f;
        runUprightBlend = Mathf.MoveTowards(runUprightBlend, targetRunUpright, 8f * dt);

        animator.SetBool(IsGroundedHash, animGrounded);
        animator.SetFloat(SpeedHash, animSpeed, speedDampTime, dt);
        animator.SetFloat(MoveXHash, animLocalVel.x, speedDampTime, dt);
        animator.SetFloat(MoveZHash, animLocalVel.z, speedDampTime, dt);
    }

    private void UpdateWaterAndStance(float dt)
    {
        bool inDeepWater = FloodedGroundsBackground.IsDeepWaterAt(transform.position, out float waterSurfaceY);
        bool inAnyWater = FloodedGroundsBackground.IsInWater(transform.position, out float shallowSurfaceY, out float waterDepth);

        if (inDeepWater)
        {
            activeWaterSurfaceY = waterSurfaceY;
            if (currentStance != StanceMode.Swimming)
            {
                currentStance = StanceMode.Swimming;
                verticalVelocity = 0f;
            }
        }
        else if (currentStance == StanceMode.Swimming)
        {
            float checkSurfaceY = activeWaterSurfaceY > 0.01f ? activeWaterSurfaceY : waterSurfaceY;
            float surfaceY = FloodedGroundsBackground.SampleSurfaceBelow(transform.position + Vector3.up * 0.6f).y;
            if (!FloodedGroundsBackground.HasWater || surfaceY >= checkSurfaceY - 0.50f)
            {
                currentStance = CanStandUp() ? StanceMode.Standing : StanceMode.Crouching;
            }
        }

        // Prevent crouching or lying prone underwater; only swimming/wading upright is allowed in water.
        bool blockLowStanceInWater = inAnyWater && waterDepth > 0.18f;
        if (blockLowStanceInWater && (currentStance == StanceMode.Crouching || currentStance == StanceMode.Prone))
        {
            if (CanStandUp())
            {
                currentStance = StanceMode.Standing;
            }
        }

        if (currentStance != StanceMode.Swimming && !blockLowStanceInWater)
        {
            if (GameInput.CrouchPressed)
            {
                if (currentStance == StanceMode.Crouching)
                {
                    if (CanStandUp()) currentStance = StanceMode.Standing;
                }
                else
                {
                    currentStance = StanceMode.Crouching;
                }
            }
            else if (GameInput.PronePressed)
            {
                if (currentStance == StanceMode.Prone)
                {
                    if (CanStandUp()) currentStance = StanceMode.Standing;
                }
                else
                {
                    currentStance = StanceMode.Prone;
                }
            }
        }

        float blendRate = 9f * dt;
        crouchBlend = Mathf.MoveTowards(crouchBlend, currentStance == StanceMode.Crouching ? 1f : 0f, blendRate);
        proneBlend = Mathf.MoveTowards(proneBlend, currentStance == StanceMode.Prone ? 1f : 0f, blendRate);
        swimBlend = Mathf.MoveTowards(swimBlend, currentStance == StanceMode.Swimming ? 1f : 0f, blendRate);

        bool wantsBelly = (playerWeapons != null && playerWeapons.IsHoldingFirearm) || currentPlanarVelocity.sqrMagnitude > 0.04f;
        proneBellyBlend = Mathf.MoveTowards(proneBellyBlend, wantsBelly ? 1f : 0f, 6f * dt);
    }

    private void UpdateSwimAudio()
    {
        bool shouldPlay = currentStance == StanceMode.Swimming && !isDead && currentPlanarVelocity.sqrMagnitude > 0.04f;
        if (!shouldPlay)
        {
            StopSwimAudio();
            return;
        }

        if (swimAudioClip == null && !swimAudioLoadAttempted)
        {
            swimAudioLoadAttempted = true;
            swimAudioClip = Resources.Load<AudioClip>(SwimAudioResourcePath);
            if (swimAudioClip != null && swimAudioClip.loadState == AudioDataLoadState.Unloaded)
            {
                swimAudioClip.LoadAudioData();
            }
        }

        if (swimAudioClip == null)
        {
            return;
        }

        if (swimAudioSource == null)
        {
            swimAudioSource = gameObject.AddComponent<AudioSource>();
            swimAudioSource.playOnAwake = false;
            swimAudioSource.loop = true;
            swimAudioSource.spatialBlend = 0.5f;
            swimAudioSource.minDistance = 5f;
            swimAudioSource.maxDistance = 25f;
            swimAudioSource.volume = SwimAudioVolume;
            swimAudioSource.clip = swimAudioClip;
        }

        if (!swimAudioSource.isPlaying)
        {
            swimAudioSource.Play();
        }
    }

    private void StopSwimAudio()
    {
        if (swimAudioSource != null && swimAudioSource.isPlaying)
        {
            swimAudioSource.Stop();
        }
    }

    private void OnDisable()
    {
        StopSwimAudio();
    }

    private void UpdateSwimMotion(Vector3 worldVelocity, float targetSpeed, float dt)
    {
        if (FloodedGroundsBackground.TryGetWaterSurfaceAt(transform.position, out float waterSurfaceY))
        {
            activeWaterSurfaceY = waterSurfaceY;
        }
        else if (activeWaterSurfaceY <= 0.01f)
        {
            activeWaterSurfaceY = FloodedGroundsBackground.WaterLevelY;
        }

        // Surface swimming only: player stays on top of the water and cannot dive underneath.
        float targetY = activeWaterSurfaceY - 0.84f;
        if (GameInput.JumpHeld)
        {
            targetY = activeWaterSurfaceY - 0.66f;
        }

        float buoyancyVel = (targetY - transform.position.y) * 5.5f;
        verticalVelocity = Mathf.Clamp(buoyancyVel, -3.2f, 4.8f);

        MoveControllerSubStepped((worldVelocity + Vector3.up * verticalVelocity) * dt);
        ResolveObstacleOverlap();

        swimPhase += dt * (targetSpeed > 0.2f ? (2.4f + targetSpeed * 1.15f) : 1.7f);
    }

    private void EnforceTerrainBoundsAndWaterSurface()
    {
        Vector3 pos = transform.position;
        bool corrected = false;

        if (FloodedGroundsBackground.TryGetPlayableBounds(out Vector3 tOrigin, out Vector3 tSize))
        {
            // Thin safety margin only: lets the player use the whole map up to the terrain edge without falling off.
            const float edgeMargin = 0.3f;
            float minX = tOrigin.x + edgeMargin;
            float maxX = tOrigin.x + tSize.x - edgeMargin;
            float minZ = tOrigin.z + edgeMargin;
            float maxZ = tOrigin.z + tSize.z - edgeMargin;

            float clampedX = Mathf.Clamp(pos.x, minX, maxX);
            float clampedZ = Mathf.Clamp(pos.z, minZ, maxZ);
            if (!Mathf.Approximately(clampedX, pos.x) || !Mathf.Approximately(clampedZ, pos.z))
            {
                pos.x = clampedX;
                pos.z = clampedZ;
                corrected = true;
            }
        }

        float terrainY = FloodedGroundsBackground.SampleTerrainHeightAt(pos);
        if (pos.y < terrainY - 0.05f)
        {
            pos.y = terrainY + 0.02f;
            verticalVelocity = 0f;
            corrected = true;
        }

        if (FloodedGroundsBackground.IsDeepWaterAt(pos, out float waterY))
        {
            float minSwimY = Mathf.Max(terrainY, waterY - 0.88f);
            if (pos.y < minSwimY)
            {
                pos.y = minSwimY;
                verticalVelocity = 0f;
                if (currentStance != StanceMode.Swimming)
                {
                    currentStance = StanceMode.Swimming;
                    activeWaterSurfaceY = waterY;
                }
                corrected = true;
            }
        }

        if (corrected)
        {
            bool wasEnabled = controller.enabled;
            controller.enabled = false;
            transform.position = pos;
            controller.enabled = wasEnabled;
            Physics.SyncTransforms();
        }
    }

    private void UpdateColliderForStance(float dt)
    {
        float targetHeight = currentStance switch
        {
            StanceMode.Crouching => 1.15f,
            StanceMode.Prone => 0.52f,
            StanceMode.Swimming => 1.05f,
            _ => 1.8f,
        };
        float targetRadius = currentStance == StanceMode.Prone ? 0.26f : 0.30f;

        float targetStep = currentStance == StanceMode.Standing ? 0.3f : 0.18f;
        float h = Mathf.MoveTowards(controller.height, targetHeight, 4.5f * dt);
        float r = Mathf.MoveTowards(controller.radius, targetRadius, 1.5f * dt);
        if (r > controller.radius + 0.001f && !CanExpandRadius(r, h))
        {
            r = controller.radius;
        }
        if (Mathf.Abs(controller.height - h) > 0.001f ||
            Mathf.Abs(controller.radius - r) > 0.001f ||
            Mathf.Abs(controller.stepOffset - targetStep) > 0.001f)
        {
            ApplyControllerDimensions(h, r);
        }
    }

    private void ApplyControllerDimensions(float height, float radius)
    {
        controller.height = height;
        controller.radius = radius;
        controller.center = new Vector3(0f, height * 0.5f, 0f);
        controller.stepOffset = currentStance == StanceMode.Standing ? 0.3f : 0.18f;
        controller.skinWidth = 0.05f;
    }

    /// <summary>Stops player control and smoothly collapses into the flat-on-back sleep/death posture.</summary>
    public void TriggerDeathSleep()
    {
        if (isDead)
        {
            return;
        }

        isDead = true;
        StopSwimAudio();
        currentStance = StanceMode.Prone;
        crouchBlend = 0f;
        swimBlend = 0f;
        runUprightBlend = 0f;
        proneBellyBlend = 0f;
        IsSprinting = false;
        currentPlanarVelocity = Vector3.zero;
        ApplyControllerDimensions(0.52f, 0.26f);

        if (animator != null)
        {
            animator.SetFloat(SpeedHash, 0f);
            animator.SetFloat(MoveXHash, 0f);
            animator.SetFloat(MoveZHash, 0f);
            animator.SetBool(IsGroundedHash, true);
        }
    }

    private void UpdateDeathSleep(float dt)
    {
        crouchBlend = 0f;
        swimBlend = 0f;
        runUprightBlend = 0f;
        proneBellyBlend = 0f;
        proneBlend = Mathf.MoveTowards(proneBlend, 1f, 2.2f * dt);

        if (controller != null && controller.enabled)
        {
            bool grounded = CheckGrounded(allowSlopeSnap: true);
            verticalVelocity = grounded && verticalVelocity < 0f ? -2f : verticalVelocity + gravity * dt;
            controller.Move(Vector3.up * (verticalVelocity * dt));
        }

        if (animator != null)
        {
            animator.SetFloat(SpeedHash, 0f, 0.1f, dt);
            animator.SetFloat(MoveXHash, 0f, 0.1f, dt);
            animator.SetFloat(MoveZHash, 0f, 0.1f, dt);
            animator.SetBool(IsGroundedHash, true);
        }
    }

    /// <summary>Resets stance and locomotion animation when mounting a vehicle.</summary>
    public void ResetForMount()
    {
        StopSwimAudio();
        currentStance = StanceMode.Standing;
        crouchBlend = 0f;
        proneBlend = 0f;
        swimBlend = 0f;
        proneBellyBlend = 0f;
        verticalVelocity = 0f;
        currentPlanarVelocity = Vector3.zero;
        ApplyControllerDimensions(1.8f, 0.3f);
        if (animator != null)
        {
            animator.SetFloat(SpeedHash, 0f);
            animator.SetFloat(MoveXHash, 0f);
            animator.SetFloat(MoveZHash, 0f);
            animator.SetBool(IsGroundedHash, true);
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

        float maxStep = Mathf.Max(0.12f, controller.radius * 0.45f);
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
        float castRadius = Mathf.Max(0.16f, controller.radius + 0.01f);
        float stepLift = Mathf.Max(controller.stepOffset, 0.25f);
        float bottomY = transform.position.y + stepLift + castRadius;
        float topY = Mathf.Max(bottomY, transform.position.y + controller.height - castRadius);
        Vector3 originOffset = new Vector3(transform.position.x, 0f, transform.position.z);

        Vector3 accumulated = Vector3.zero;
        Vector3 remaining = planarDelta;

        for (int iter = 0; iter < 3; iter++)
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
                if (intoWall < 0f)
                {
                    remaining = leftover - flatNormal * intoWall;
                }
                else
                {
                    remaining = leftover;
                }
            }
            else
            {
                accumulated += remaining;
                break;
            }
        }

        return accumulated;
    }

    /// <summary>If the player stays embedded in solid geometry (e.g. a bad start point), moves it to the nearest clear spot.</summary>
    private void RecoverIfEmbedded(float dt)
    {
        if (controller == null || !controller.enabled)
        {
            return;
        }

        if (!ObstacleGuard.OverlapsSolid(controller, transform.position))
        {
            embeddedTime = 0f;
            return;
        }

        embeddedTime += dt;
        if (embeddedTime > 0.3f)
        {
            embeddedTime = 0f;
            if (ObstacleGuard.TryFindClearPosition(controller, transform.position, out Vector3 clearPos))
            {
                ObstacleGuard.RestorePosition(controller, transform, clearPos);
                verticalVelocity = 0f;
            }
        }
    }

    private void ResolveObstacleOverlap()
    {
        if (controller == null || !controller.enabled)
        {
            return;
        }

        float radius = controller.radius;
        float halfHeight = Mathf.Max(radius, controller.height * 0.5f);
        Vector3 worldCenter = transform.position + controller.center;
        float capOffset = Mathf.Max(0f, halfHeight - radius);
        Vector3 p1 = worldCenter + Vector3.up * capOffset;
        Vector3 p2 = worldCenter - Vector3.up * capOffset;

        int hitCount = Physics.OverlapCapsuleNonAlloc(
            p1, p2, radius + 0.01f, OverlapBuffer, GameLayers.SolidWorldMask, QueryTriggerInteraction.Ignore);
        if (hitCount == 0)
        {
            return;
        }

        Vector3 totalPush = Vector3.zero;
        for (int i = 0; i < hitCount; i++)
        {
            Collider other = OverlapBuffer[i];
            if (other == null || other == controller || other.isTrigger)
            {
                continue;
            }

            if (Physics.ComputePenetration(
                controller, transform.position, transform.rotation,
                other, other.transform.position, other.transform.rotation,
                out Vector3 direction, out float distance))
            {
                // Ignore contact-level penetration (CharacterController skin) so resting beside a collider never pushes sideways.
                if (distance <= 0.04f || direction.y > 0.7f)
                {
                    continue;
                }

                Vector3 planarDir = new Vector3(direction.x, 0f, direction.z);
                float planarLen = planarDir.magnitude;
                if (planarLen > 0.001f)
                {
                    totalPush += (planarDir / planarLen) * distance;
                }
            }
        }

        if (totalPush.sqrMagnitude > 0.00001f)
        {
            // Gentle per-call correction: depenetrates smoothly instead of dragging the player a large step every frame.
            float maxPush = Mathf.Min(radius * 1.5f, 0.1f);
            if (totalPush.sqrMagnitude > maxPush * maxPush)
            {
                totalPush = totalPush.normalized * maxPush;
            }

            bool wasEnabled = controller.enabled;
            controller.enabled = false;
            transform.position += totalPush;
            controller.enabled = wasEnabled;
            Physics.SyncTransforms();
        }
    }

    private bool CanExpandRadius(float targetRadius, float height)
    {
        float checkRadius = targetRadius + 0.02f;
        float halfHeight = Mathf.Max(checkRadius, height * 0.5f);
        float capOffset = Mathf.Max(0f, halfHeight - checkRadius);
        Vector3 center = transform.position + new Vector3(0f, height * 0.5f, 0f);
        Vector3 p1 = center + Vector3.up * capOffset;
        Vector3 p2 = center - Vector3.up * capOffset;
        int hitCount = Physics.OverlapCapsuleNonAlloc(
            p1, p2, checkRadius, OverlapBuffer, GameLayers.SolidWorldMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hitCount; i++)
        {
            Collider other = OverlapBuffer[i];
            if (other != null && other != controller && !other.isTrigger)
            {
                return false;
            }
        }
        return true;
    }

    private bool CanStandUp()
    {
        float radius = Mathf.Max(controller.radius, 0.30f) + 0.02f;
        float topY = transform.position.y + Mathf.Max(controller.height, radius * 2f);
        float targetTopY = transform.position.y + 1.8f;
        float castDistance = Mathf.Max(0f, (targetTopY - radius) - (topY - radius));
        if (castDistance <= 0.001f)
        {
            return true;
        }

        Vector3 origin = new Vector3(transform.position.x, topY - radius, transform.position.z);
        return !Physics.SphereCast(origin, radius, Vector3.up, out _, castDistance, GameLayers.SolidWorldMask, QueryTriggerInteraction.Ignore);
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (layerIndex != 0 || animator == null)
        {
            return;
        }

        if (crouchBlend > 0.01f)
        {
            animator.SetIKHintPositionWeight(AvatarIKHint.LeftKnee, crouchBlend * 0.45f);
            animator.SetIKHintPositionWeight(AvatarIKHint.RightKnee, crouchBlend * 0.45f);
            animator.SetIKHintPosition(AvatarIKHint.LeftKnee, transform.TransformPoint(new Vector3(-0.20f, 0.48f, 0.56f)));
            animator.SetIKHintPosition(AvatarIKHint.RightKnee, transform.TransformPoint(new Vector3(0.20f, 0.48f, 0.56f)));
        }
    }

    private void LateUpdate()
    {
        if (hipsBone == null)
        {
            CacheHumanoidBones();
        }

        if (crouchBlend > 0.01f)
        {
            ApplyCrouchPose();
        }

        if (proneBlend > 0.01f)
        {
            ApplyProneOrSleepPose();
        }
        else if (swimBlend > 0.01f)
        {
            ApplySwimPose();
        }
        else if (runUprightBlend > 0.01f && crouchBlend < 0.05f)
        {
            ApplyRunningPosture();
        }
    }

    private void ApplyRunningPosture()
    {
        // Straighten the excessive forward lean in running/sprinting clips into a natural upright athletic running posture.
        float uprightDeg = -13f * runUprightBlend;
        if (upperChestBone != null)
        {
            if (spineBone != null) spineBone.rotation = Quaternion.AngleAxis(uprightDeg * 0.35f, transform.right) * spineBone.rotation;
            if (chestBone != null) chestBone.rotation = Quaternion.AngleAxis(uprightDeg * 0.35f, transform.right) * chestBone.rotation;
            upperChestBone.rotation = Quaternion.AngleAxis(uprightDeg * 0.30f, transform.right) * upperChestBone.rotation;
        }
        else
        {
            if (spineBone != null) spineBone.rotation = Quaternion.AngleAxis(uprightDeg * 0.50f, transform.right) * spineBone.rotation;
            if (chestBone != null) chestBone.rotation = Quaternion.AngleAxis(uprightDeg * 0.50f, transform.right) * chestBone.rotation;
        }

        if (headBone != null)
        {
            headBone.rotation = Quaternion.AngleAxis(-2.5f * runUprightBlend, transform.right) * headBone.rotation;
        }
    }

    private void ApplyCrouchPose()
    {
        if (hipsBone == null)
        {
            return;
        }

        float moveScale = Mathf.Lerp(1f, 0.78f, Mathf.Clamp01(CurrentSpeed / crouchSpeed));

        if (spineBone != null)
        {
            spineBone.rotation = Quaternion.AngleAxis(14f * crouchBlend, transform.right) * spineBone.rotation;
        }
        if (chestBone != null)
        {
            chestBone.rotation = Quaternion.AngleAxis(6f * crouchBlend, transform.right) * chestBone.rotation;
        }
        if (headBone != null)
        {
            headBone.rotation = Quaternion.AngleAxis(-16f * crouchBlend, transform.right) * headBone.rotation;
        }

        float thighPitch = -56f * crouchBlend * moveScale;
        float shinPitch = 98f * crouchBlend * moveScale;
        float footPitch = -36f * crouchBlend * moveScale;
        float kneeFlare = 8f * crouchBlend;

        if (leftUpperLeg != null)
        {
            leftUpperLeg.rotation = Quaternion.AngleAxis(thighPitch, transform.right)
                                  * Quaternion.AngleAxis(kneeFlare, transform.forward)
                                  * leftUpperLeg.rotation;
        }
        if (rightUpperLeg != null)
        {
            rightUpperLeg.rotation = Quaternion.AngleAxis(thighPitch, transform.right)
                                   * Quaternion.AngleAxis(-kneeFlare, transform.forward)
                                   * rightUpperLeg.rotation;
        }
        if (leftLowerLeg != null) leftLowerLeg.rotation = Quaternion.AngleAxis(shinPitch, transform.right) * leftLowerLeg.rotation;
        if (rightLowerLeg != null) rightLowerLeg.rotation = Quaternion.AngleAxis(shinPitch, transform.right) * rightLowerLeg.rotation;
        if (leftFoot != null) leftFoot.rotation = Quaternion.AngleAxis(footPitch, transform.right) * leftFoot.rotation;
        if (rightFoot != null) rightFoot.rotation = Quaternion.AngleAxis(footPitch, transform.right) * rightFoot.rotation;

        // Keep feet planted cleanly on the ground surface so crotch and legs never sink underground.
        if (leftFoot != null && rightFoot != null)
        {
            float lowestAnkleY = Mathf.Min(leftFoot.position.y, rightFoot.position.y);
            float groundAnkleY = transform.position.y + 0.09f;
            float lift = groundAnkleY - lowestAnkleY;
            if (lift > 0f || crouchBlend > 0.9f)
            {
                Vector3 hipsPos = hipsBone.position;
                hipsPos.y += lift;
                hipsBone.position = hipsPos;
            }
        }
    }

    private void ApplyProneOrSleepPose()
    {
        if (hipsBone == null)
        {
            return;
        }

        bool isAimingFirearm = !isDead && playerWeapons != null && playerWeapons.IsHoldingFirearm;
        bool moving = currentPlanarVelocity.sqrMagnitude > 0.04f;

        Vector3 hipsPos = hipsBone.position;
        float floorPelvisY = transform.position.y + 0.135f;
        hipsPos.y = Mathf.Lerp(hipsPos.y, floorPelvisY, proneBlend);
        hipsBone.position = hipsPos;

        // SpineProxy runs at order 0 before HumanController (order 15), so rotating hipsBone pitches the ENTIRE body + legs flat to the floor.
        float targetPelvisPitch = Mathf.Lerp(-88f, isAimingFirearm ? 80f : 86f, proneBellyBlend);
        float relaxedSideRoll = Mathf.Lerp(2f, 0f, proneBellyBlend);

        hipsBone.rotation = Quaternion.AngleAxis(targetPelvisPitch * proneBlend, transform.right)
                          * Quaternion.AngleAxis(relaxedSideRoll * proneBlend, transform.forward)
                          * hipsBone.rotation;

        if (proneBellyBlend < 0.5f)
        {
            // Full flat ground sleep posture: natural resting head, shoulders, elbows, hands, and legs along the ground.
            float sleepW = proneBlend * (1f - proneBellyBlend * 2f);
            if (spineBone != null) spineBone.rotation = Quaternion.AngleAxis(-2f * sleepW, transform.right) * spineBone.rotation;
            if (chestBone != null) chestBone.rotation = Quaternion.AngleAxis(-2f * sleepW, transform.right) * chestBone.rotation;
            if (headBone != null)
            {
                // Keep head resting back comfortably on the ground instead of lifting/twisting sideways.
                headBone.rotation = Quaternion.AngleAxis(-6f * sleepW, transform.right)
                                  * Quaternion.AngleAxis(8f * sleepW, transform.forward)
                                  * headBone.rotation;
            }
            if (leftUpperLeg != null) leftUpperLeg.rotation = Quaternion.AngleAxis(-3f * sleepW, transform.right) * Quaternion.AngleAxis(-4f * sleepW, transform.up) * leftUpperLeg.rotation;
            if (leftLowerLeg != null) leftLowerLeg.rotation = Quaternion.AngleAxis(6f * sleepW, transform.right) * leftLowerLeg.rotation;
            if (rightUpperLeg != null) rightUpperLeg.rotation = Quaternion.AngleAxis(-2f * sleepW, transform.right) * Quaternion.AngleAxis(4f * sleepW, transform.up) * rightUpperLeg.rotation;
            if (rightLowerLeg != null) rightLowerLeg.rotation = Quaternion.AngleAxis(4f * sleepW, transform.right) * rightLowerLeg.rotation;

            Vector3 sleepUpperL = transform.TransformDirection(new Vector3(-0.30f, -0.18f, 0.94f)).normalized;
            Vector3 sleepUpperR = transform.TransformDirection(new Vector3(0.32f, -0.18f, 0.93f)).normalized;
            Vector3 sleepForeL = transform.TransformDirection(new Vector3(-0.18f, -0.10f, 0.98f)).normalized;
            Vector3 sleepForeR = transform.TransformDirection(new Vector3(0.24f, -0.10f, 0.96f)).normalized;
            Vector3 sleepHandL = transform.TransformDirection(new Vector3(-0.14f, -0.14f, 0.98f)).normalized;
            Vector3 sleepHandR = transform.TransformDirection(new Vector3(0.20f, -0.14f, 0.97f)).normalized;

            AimLimbSegment(leftUpperArm, leftForeArm, sleepUpperL, sleepW);
            AimLimbSegment(rightUpperArm, rightForeArm, sleepUpperR, sleepW);
            AimLimbSegment(leftForeArm, leftHand, sleepForeL, sleepW);
            AimLimbSegment(rightForeArm, rightHand, sleepForeR, sleepW);
            AimLimbSegment(leftHand, leftMiddleProximal, sleepHandL, sleepW);
            AimLimbSegment(rightHand, rightMiddleProximal, sleepHandR, sleepW);
            return;
        }

        // Belly crawl / tactical prone aiming posture.
        float bellyW = proneBlend * Mathf.Clamp01((proneBellyBlend - 0.5f) * 2f);
        if (spineBone != null)
        {
            float chestLift = isAimingFirearm ? -14f : -6f;
            spineBone.rotation = Quaternion.AngleAxis(chestLift * bellyW, transform.right) * spineBone.rotation;
        }
        if (chestBone != null) chestBone.rotation = Quaternion.AngleAxis(-8f * bellyW, transform.right) * chestBone.rotation;
        if (headBone != null) headBone.rotation = Quaternion.AngleAxis(-26f * bellyW, transform.right) * headBone.rotation;

        float crawl = moving ? Mathf.Sin(crawlPhase) * 16f : 0f;
        if (leftUpperLeg != null) leftUpperLeg.rotation = Quaternion.AngleAxis((4f + crawl) * bellyW, transform.right) * leftUpperLeg.rotation;
        if (rightUpperLeg != null) rightUpperLeg.rotation = Quaternion.AngleAxis((4f - crawl) * bellyW, transform.right) * rightUpperLeg.rotation;
        if (leftLowerLeg != null) leftLowerLeg.rotation = Quaternion.AngleAxis((moving ? 14f : 4f) * bellyW, transform.right) * leftLowerLeg.rotation;
        if (rightLowerLeg != null) rightLowerLeg.rotation = Quaternion.AngleAxis((moving ? 14f : 4f) * bellyW, transform.right) * rightLowerLeg.rotation;

        if (!isAimingFirearm)
        {
            float reach = moving ? Mathf.Sin(crawlPhase) * 0.28f : 0f;
            Vector3 bellyUpperL = transform.TransformDirection(new Vector3(-0.62f, -0.14f, 0.76f + reach)).normalized;
            Vector3 bellyUpperR = transform.TransformDirection(new Vector3(0.62f, -0.14f, 0.76f - reach)).normalized;
            Vector3 bellyForeL = transform.TransformDirection(new Vector3(0.24f, -0.12f, 0.96f)).normalized;
            Vector3 bellyForeR = transform.TransformDirection(new Vector3(-0.24f, -0.12f, 0.96f)).normalized;

            AimLimbSegment(leftUpperArm, leftForeArm, bellyUpperL, bellyW);
            AimLimbSegment(rightUpperArm, rightForeArm, bellyUpperR, bellyW);
            AimLimbSegment(leftForeArm, leftHand, bellyForeL, bellyW);
            AimLimbSegment(rightForeArm, rightHand, bellyForeR, bellyW);
        }
    }

    private void ApplySwimPose()
    {
        if (hipsBone == null)
        {
            return;
        }

        float speedRatio = Mathf.Clamp01(currentPlanarVelocity.magnitude / swimSpeed);
        float bob = Mathf.Sin(swimPhase * 0.75f) * 0.03f;

        Vector3 hipsPos = hipsBone.position;
        float desiredHipY = Mathf.Lerp(activeWaterSurfaceY - 0.56f, activeWaterSurfaceY - 0.19f, speedRatio) + bob;
        hipsPos.y = Mathf.Lerp(hipsPos.y, desiredHipY, swimBlend);
        hipsBone.position = hipsPos;

        float pullLift = Mathf.Sin(swimPhase - 0.8f) * 3.5f * speedRatio;
        float leanAngle = Mathf.Lerp(10f, 64f - pullLift, speedRatio);
        hipsBone.rotation = Quaternion.AngleAxis(leanAngle * swimBlend, transform.right) * hipsBone.rotation;

        if (spineBone != null) spineBone.rotation = Quaternion.AngleAxis(-12f * swimBlend * speedRatio, transform.right) * spineBone.rotation;
        if (chestBone != null) chestBone.rotation = Quaternion.AngleAxis(-10f * swimBlend * speedRatio, transform.right) * chestBone.rotation;
        if (upperChestBone != null) upperChestBone.rotation = Quaternion.AngleAxis(-8f * swimBlend * speedRatio, transform.right) * upperChestBone.rotation;
        if (headBone != null) headBone.rotation = Quaternion.AngleAxis(Mathf.Lerp(-6f, -34f, speedRatio) * swimBlend, transform.right) * headBone.rotation;

        // Compute natural treading-water scull vs. wide breaststroke arm/forearm/hand trajectories in character local space.
        float sinP = Mathf.Sin(swimPhase);
        float cosP = Mathf.Cos(swimPhase);

        Vector3 treadUpperR = new Vector3(0.58f, -0.74f, 0.26f + sinP * 0.14f);
        Vector3 treadUpperL = new Vector3(-0.58f, -0.74f, 0.26f - sinP * 0.14f);
        Vector3 treadForeR = new Vector3(0.26f + cosP * 0.34f, -0.24f, 0.84f);
        Vector3 treadForeL = new Vector3(-0.26f - cosP * 0.34f, -0.24f, 0.84f);

        float strokeUx = Mathf.Max(0.20f, 0.48f + 0.44f * sinP - 0.24f * cosP);
        float strokeUy = -0.36f + 0.32f * cosP - 0.22f * sinP;
        float strokeUz = 0.42f + 0.56f * cosP - 0.14f * sinP;

        float strokeFx = 0.18f + 0.44f * sinP - 0.06f * cosP;
        float strokeFy = -0.22f + 0.18f * cosP - 0.34f * sinP;
        float strokeFz = 0.18f + 0.80f * cosP - 0.25f * sinP;

        Vector3 swimUpperR = new Vector3(strokeUx, strokeUy, strokeUz);
        Vector3 swimUpperL = new Vector3(-strokeUx, strokeUy, strokeUz);
        Vector3 swimForeR = new Vector3(strokeFx, strokeFy, strokeFz);
        Vector3 swimForeL = new Vector3(-strokeFx, strokeFy, strokeFz);

        Vector3 desiredUpperR = transform.TransformDirection(Vector3.Slerp(treadUpperR.normalized, swimUpperR.normalized, speedRatio)).normalized;
        Vector3 desiredUpperL = transform.TransformDirection(Vector3.Slerp(treadUpperL.normalized, swimUpperL.normalized, speedRatio)).normalized;
        Vector3 desiredForeR = transform.TransformDirection(Vector3.Slerp(treadForeR.normalized, swimForeR.normalized, speedRatio)).normalized;
        Vector3 desiredForeL = transform.TransformDirection(Vector3.Slerp(treadForeL.normalized, swimForeL.normalized, speedRatio)).normalized;

        // Angle palms smoothly with the stroke (flat/slightly downward on glide, angled back/out during pull).
        Vector3 handPitchOffset = Vector3.Lerp(Vector3.down * 0.18f, new Vector3(0f, -0.14f - Mathf.Max(0f, sinP) * 0.20f, -0.16f * Mathf.Max(0f, -cosP)), speedRatio);
        Vector3 desiredHandR = (desiredForeR + transform.TransformDirection(handPitchOffset + Vector3.right * (0.14f * sinP))).normalized;
        Vector3 desiredHandL = (desiredForeL + transform.TransformDirection(handPitchOffset - Vector3.right * (0.14f * sinP))).normalized;

        AimLimbSegment(leftUpperArm, leftForeArm, desiredUpperL, swimBlend);
        AimLimbSegment(rightUpperArm, rightForeArm, desiredUpperR, swimBlend);
        AimLimbSegment(leftForeArm, leftHand, desiredForeL, swimBlend);
        AimLimbSegment(rightForeArm, rightHand, desiredForeR, swimBlend);
        AimLimbSegment(leftHand, leftMiddleProximal, desiredHandL, swimBlend);
        AimLimbSegment(rightHand, rightMiddleProximal, desiredHandR, swimBlend);

        // Natural surface flutter kick extending behind torso.
        float kick = Mathf.Sin(swimPhase * 2f) * Mathf.Lerp(10f, 20f, speedRatio);
        if (leftUpperLeg != null) leftUpperLeg.rotation = Quaternion.AngleAxis((8f + kick) * swimBlend, transform.right) * leftUpperLeg.rotation;
        if (rightUpperLeg != null) rightUpperLeg.rotation = Quaternion.AngleAxis((8f - kick) * swimBlend, transform.right) * rightUpperLeg.rotation;
        if (leftLowerLeg != null) leftLowerLeg.rotation = Quaternion.AngleAxis((18f + Mathf.Max(0f, -kick) * 0.7f) * swimBlend, transform.right) * leftLowerLeg.rotation;
        if (rightLowerLeg != null) rightLowerLeg.rotation = Quaternion.AngleAxis((18f + Mathf.Max(0f, kick) * 0.7f) * swimBlend, transform.right) * rightLowerLeg.rotation;
    }

    private static void AimLimbSegment(Transform bone, Transform childBone, Vector3 desiredWorldDir, float blendWeight)
    {
        if (bone == null || childBone == null || blendWeight <= 0.001f || desiredWorldDir.sqrMagnitude < 0.001f)
        {
            return;
        }

        Vector3 currentDir = childBone.position - bone.position;
        if (currentDir.sqrMagnitude < 0.0001f)
        {
            return;
        }

        Quaternion delta = Quaternion.FromToRotation(currentDir.normalized, desiredWorldDir.normalized);
        Quaternion targetRot = delta * bone.rotation;
        bone.rotation = Quaternion.Slerp(bone.rotation, targetRot, blendWeight);
    }

    private bool CheckGrounded(bool allowSlopeSnap)
    {
        if (currentStance == StanceMode.Swimming)
        {
            return false;
        }

        if (controller.isGrounded)
        {
            return true;
        }

        if (verticalVelocity > 0.1f)
        {
            return false;
        }

        float probeDistance = allowSlopeSnap ? 0.28f : 0.18f;
        Vector3 probeOrigin = transform.position + Vector3.up * (controller.radius + 0.05f);
        if (Physics.SphereCast(probeOrigin, controller.radius * 0.9f, Vector3.down, out RaycastHit hit, probeDistance, GameLayers.SolidWorldMask, QueryTriggerInteraction.Ignore))
        {
            return !allowSlopeSnap || hit.normal.y > 0.55f;
        }

        return false;
    }

    private bool HasGroundBelow()
    {
        return Physics.Raycast(transform.position + Vector3.up * 0.25f, Vector3.down, 5f, GameLayers.SolidWorldMask, QueryTriggerInteraction.Ignore);
    }

    private Camera GetMainCamera()
    {
        if (cachedMainCam == null || !cachedMainCam.isActiveAndEnabled)
        {
            cachedMainCam = Camera.main;
        }
        return cachedMainCam;
    }

    private Vector3 GetCameraFlatForward()
    {
        Camera cam = GetMainCamera();
        if (cam == null)
        {
            return Vector3.forward;
        }

        Vector3 forward = cam.transform.forward;
        forward.y = 0f;
        return forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward;
    }

    private Vector3 ToCameraRelativeDirection(Vector3 input)
    {
        if (input.sqrMagnitude < 0.001f)
        {
            return Vector3.zero;
        }

        Camera cam = GetMainCamera();
        if (cam == null)
        {
            return input;
        }

        Vector3 forward = cam.transform.forward;
        Vector3 right = cam.transform.right;
        forward.y = 0f;
        right.y = 0f;

        if (forward.sqrMagnitude < 0.001f || right.sqrMagnitude < 0.001f)
        {
            return input;
        }

        forward.Normalize();
        right.Normalize();
        return forward * input.z + right * input.x;
    }

    private float GetSpeedForStance()
    {
        bool shift = GameInput.SprintHeld;
        bool ctrl = GameInput.RunModifierHeld;

        return currentStance switch
        {
            StanceMode.Crouching => (ctrl || shift) ? crouchRunSpeed : crouchSpeed,
            StanceMode.Prone => proneSpeed,
            StanceMode.Swimming => shift ? fastSwimSpeed : swimSpeed,
            _ => shift ? sprintSpeed : (ctrl ? runSpeed : walkSpeed),
        };
    }

    private void StartJump()
    {
        verticalVelocity = Mathf.Sqrt(-2f * gravity * jumpHeight);
        jumpedThisFrame = true;
        animator.SetTrigger(JumpHash);
    }
}
