using System.Collections.Generic;
using Conquerror.Interaction;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// Manages dual-slot weapons (active in-hand + holstered on back, swapped with Tab),
/// Conquerror Interactor pickups, 360-degree camera-pitched shooting, crouch/prone support,
/// natural sprint/run firearm carry, melee Left/Right attacks, sound effects, and Q drop.
/// </summary>
[DefaultExecutionOrder(25)]
[RequireComponent(typeof(Interactor))]
public class PlayerWeapons : MonoBehaviour
{
    private readonly struct FirearmSpec
    {
        public readonly bool TwoHanded;
        public readonly bool Automatic;
        public readonly float FireInterval;
        public readonly float Damage;
        public readonly int Pellets;
        public readonly float SpreadDegrees;
        public readonly float DisplayScale;
        public readonly Vector3 RightHandLocalPos;
        public readonly Vector3 GunOffsetFromPalm;
        public readonly Vector3 LeftGripLocalPos;
        public readonly Vector3 MuzzleLocalPos;

        public FirearmSpec(
            bool twoHanded,
            bool automatic,
            float fireInterval,
            float damage,
            int pellets,
            float spreadDegrees,
            float displayScale,
            Vector3 rightHandLocalPos,
            Vector3 gunOffsetFromPalm,
            Vector3 leftGripLocalPos,
            Vector3 muzzleLocalPos)
        {
            TwoHanded = twoHanded;
            Automatic = automatic;
            FireInterval = fireInterval;
            Damage = damage;
            Pellets = pellets;
            SpreadDegrees = spreadDegrees;
            DisplayScale = displayScale;
            RightHandLocalPos = rightHandLocalPos;
            GunOffsetFromPalm = gunOffsetFromPalm;
            LeftGripLocalPos = leftGripLocalPos;
            MuzzleLocalPos = muzzleLocalPos;
        }
    }

    private readonly struct MeleeSpec
    {
        public readonly bool TwoHanded;
        public readonly float LightDamage;
        public readonly float HeavyDamage;
        public readonly float Range;
        public readonly Vector3 ReadyRightHandPos;
        public readonly Vector3 WeaponOffsetFromPalm;

        public MeleeSpec(
            bool twoHanded,
            float lightDamage,
            float heavyDamage,
            float range,
            Vector3 readyRightHandPos,
            Vector3 weaponOffsetFromPalm)
        {
            TwoHanded = twoHanded;
            LightDamage = lightDamage;
            HeavyDamage = heavyDamage;
            Range = range;
            ReadyRightHandPos = readyRightHandPos;
            WeaponOffsetFromPalm = weaponOffsetFromPalm;
        }
    }

    // All Low Poly Weapons VOL.1 meshes point barrel-forward along local -Z and sights along +Y.
    private static readonly Dictionary<string, FirearmSpec> FirearmSpecs = new Dictionary<string, FirearmSpec>
    {
        {
            "M1911", new FirearmSpec(
                twoHanded: true, automatic: false, fireInterval: 0.20f, damage: 30f, pellets: 1, spreadDegrees: 0.7f,
                displayScale: 1.28f,
                rightHandLocalPos: new Vector3(0.12f, 1.40f, 0.44f),
                gunOffsetFromPalm: new Vector3(0f, 0.02f, 0.02f),
                leftGripLocalPos: new Vector3(-0.025f, -0.025f, 0.03f),
                muzzleLocalPos: new Vector3(0f, 0.025f, -0.20f))
        },
        {
            "Uzi", new FirearmSpec(
                twoHanded: true, automatic: true, fireInterval: 0.075f, damage: 20f, pellets: 1, spreadDegrees: 1.6f,
                displayScale: 1.25f,
                rightHandLocalPos: new Vector3(0.13f, 1.36f, 0.36f),
                gunOffsetFromPalm: new Vector3(0f, 0.01f, 0.02f),
                leftGripLocalPos: new Vector3(-0.01f, -0.015f, -0.09f),
                muzzleLocalPos: new Vector3(0f, 0.03f, -0.24f))
        },
        {
            "AK74", new FirearmSpec(
                twoHanded: true, automatic: true, fireInterval: 0.10f, damage: 26f, pellets: 1, spreadDegrees: 0.9f,
                displayScale: 1.20f,
                rightHandLocalPos: new Vector3(0.14f, 1.34f, 0.25f),
                gunOffsetFromPalm: new Vector3(0f, 0.01f, 0.01f),
                leftGripLocalPos: new Vector3(-0.01f, -0.025f, -0.20f),
                muzzleLocalPos: new Vector3(0f, 0.04f, -0.45f))
        },
        {
            "M4_8", new FirearmSpec(
                twoHanded: true, automatic: true, fireInterval: 0.09f, damage: 25f, pellets: 1, spreadDegrees: 0.8f,
                displayScale: 1.22f,
                rightHandLocalPos: new Vector3(0.14f, 1.34f, 0.25f),
                gunOffsetFromPalm: new Vector3(0f, 0.01f, 0.05f),
                leftGripLocalPos: new Vector3(-0.01f, -0.02f, -0.15f),
                muzzleLocalPos: new Vector3(0f, 0.045f, -0.38f))
        },
        {
            "Bennelli_M4", new FirearmSpec(
                twoHanded: true, automatic: false, fireInterval: 0.60f, damage: 18f, pellets: 5, spreadDegrees: 3.2f,
                displayScale: 1.18f,
                rightHandLocalPos: new Vector3(0.14f, 1.34f, 0.25f),
                gunOffsetFromPalm: new Vector3(0f, 0.02f, 0.09f),
                leftGripLocalPos: new Vector3(-0.01f, -0.04f, -0.14f),
                muzzleLocalPos: new Vector3(0f, 0.03f, -0.46f))
        },
    };

    // MYFG-Weapon Pack Lite meshes extend blade/head along +Y from the hilt at origin.
    private static readonly Dictionary<string, MeleeSpec> MeleeSpecs = new Dictionary<string, MeleeSpec>
    {
        {
            "Sword01", new MeleeSpec(
                twoHanded: false, lightDamage: 35f, heavyDamage: 60f, range: 2.3f,
                readyRightHandPos: new Vector3(0.24f, 1.08f, 0.26f),
                weaponOffsetFromPalm: new Vector3(0f, -0.02f, 0.02f))
        },
        {
            "Axe01", new MeleeSpec(
                twoHanded: false, lightDamage: 40f, heavyDamage: 68f, range: 2.2f,
                readyRightHandPos: new Vector3(0.24f, 1.08f, 0.26f),
                weaponOffsetFromPalm: new Vector3(0f, -0.02f, 0.02f))
        },
        {
            "TH_Sword03", new MeleeSpec(
                twoHanded: true, lightDamage: 48f, heavyDamage: 78f, range: 2.7f,
                readyRightHandPos: new Vector3(0.16f, 1.10f, 0.30f),
                weaponOffsetFromPalm: new Vector3(0f, -0.02f, 0.02f))
        },
    };

    private static readonly RaycastHit[] AimHitBuffer = new RaycastHit[16];
    private static readonly Collider[] MeleeOverlapBuffer = new Collider[32];

    [Tooltip("How fast the arms blend into weapon stance.")]
    [SerializeField] private float aimBlendSpeed = 14f;

    private static readonly int HoldingHash = Animator.StringToHash("Holding");
    private static readonly int HoldingTwoHandedHash = Animator.StringToHash("HoldingTwoHanded");

    private readonly List<string> collectedItems = new List<string>();
    private readonly HashSet<Health> meleeHitSet = new HashSet<Health>();
    private Interactor interactor;
    private Animator animator;
    private HumanController humanController;
    private ThirdPersonCamera zoomCamera;
    private ShootingCrosshairUI crosshairUI;
    private Transform rightHandBone;
    private Transform rightHandPropBone;
    private Transform backHolsterBone;

    private GameObject equipped;
    private string equippedName;
    private GameObject holstered;
    private string holsteredName;

    private bool holdingFirearm;
    private bool holdingMelee;
    private FirearmSpec currentFirearm;
    private MeleeSpec currentMelee;
    private float stanceWeight;
    private float runCarryBlend;
    private float recoilOffset;
    private float nextFireTime;
    private float lastFireTime = -10f;
    private float currentAimPitch;
    private bool isStowedForSwim;

    private bool isSwinging;
    private bool isHeavyAttack;
    private float swingElapsed;
    private float swingDuration;
    private bool swingHitApplied;

    /// <summary>Returns proportional visual scale for weapon prefabs relative to the character.</summary>
    public static float GetDisplayScale(string weaponName)
    {
        return FirearmSpecs.TryGetValue(weaponName, out FirearmSpec spec) ? spec.DisplayScale : 1f;
    }

    /// <summary>The weapon currently held, or null.</summary>
    public GameObject Equipped => equipped;

    /// <summary>The secondary weapon strapped on the character's back, or null.</summary>
    public GameObject Holstered => holstered;

    /// <summary>Display name of the currently equipped weapon, or empty string.</summary>
    public string EquippedName => equipped != null ? equippedName ?? string.Empty : string.Empty;

    /// <summary>Display name of the holstered back weapon, or empty string.</summary>
    public string HolsteredName => holstered != null ? holsteredName ?? string.Empty : string.Empty;

    /// <summary>True when actively holding a firearm (and not swimming).</summary>
    public bool IsHoldingFirearm => equipped != null && holdingFirearm && !isStowedForSwim;

    /// <summary>True when stowed temporarily while swimming.</summary>
    public bool IsStowedForSwim => isStowedForSwim;

    /// <summary>Raised whenever the active or holstered weapon changes.</summary>
    public event System.Action WeaponsChanged;

    /// <summary>Non-weapon (or generic Pickup) item IDs collected via Conquerror.Interaction.Pickup.</summary>
    public IReadOnlyList<string> CollectedItems => collectedItems;

    private void Awake()
    {
        interactor = GetComponent<Interactor>();
        animator = GetComponent<Animator>();
        humanController = GetComponent<HumanController>();
        CacheBones();
    }

    private void OnEnable()
    {
        if (interactor == null)
        {
            interactor = GetComponent<Interactor>();
        }

        if (interactor != null)
        {
            interactor.ItemPickedUp += OnItemPickedUp;
        }
    }

    private void OnDisable()
    {
        if (interactor != null)
        {
            interactor.ItemPickedUp -= OnItemPickedUp;
        }
    }

    private void Update()
    {
        bool swimming = humanController != null && humanController.IsSwimming;
        UpdateSwimStowState(swimming);

        float targetWeight = !swimming && ((equipped != null && (holdingFirearm || holdingMelee)) || isSwinging) ? 1f : 0f;
        stanceWeight = Mathf.MoveTowards(stanceWeight, targetWeight, aimBlendSpeed * Time.deltaTime);
        recoilOffset = Mathf.MoveTowards(recoilOffset, 0f, 0.35f * Time.deltaTime);
        UpdateAimPitch();
        UpdateRunCarryBlend();

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && !swimming)
        {
            if (keyboard.tabKey.wasPressedThisFrame)
            {
                SwapWeapons();
            }

            if (keyboard.qKey.wasPressedThisFrame)
            {
                Drop();
            }
        }

        UpdateSwing(Time.deltaTime);
        if (!swimming)
        {
            HandleCombatInput();
        }
    }

    private void UpdateSwimStowState(bool swimming)
    {
        if (swimming && !isStowedForSwim)
        {
            isStowedForSwim = true;
            isSwinging = false;
            if (equipped != null)
            {
                AttachToBack(equipped, equippedName);
                SetHolding(false, false);
            }
            WeaponsChanged?.Invoke();
        }
        else if (!swimming && isStowedForSwim)
        {
            isStowedForSwim = false;
            if (equipped != null)
            {
                ActivateWeaponInstance(equipped, equippedName);
            }
            else
            {
                WeaponsChanged?.Invoke();
            }
        }
    }

    private void UpdateRunCarryBlend()
    {
        if (!holdingFirearm || isStowedForSwim || (humanController != null && humanController.IsProne))
        {
            runCarryBlend = Mathf.MoveTowards(runCarryBlend, 0f, 12f * Time.deltaTime);
            return;
        }

        float speed = humanController != null ? humanController.CurrentSpeed : 0f;
        bool sprinting = humanController != null && humanController.IsSprinting;
        bool recentlyFired = Time.time <= lastFireTime + 0.45f || isSwinging;

        float targetBlend = 0f;
        if (!recentlyFired && speed > 1.85f)
        {
            targetBlend = sprinting ? 1f : Mathf.InverseLerp(1.85f, 4.0f, speed) * 0.65f;
        }

        float rate = recentlyFired ? 22f : 8.5f;
        runCarryBlend = Mathf.MoveTowards(runCarryBlend, targetBlend, rate * Time.deltaTime);
    }

    private void UpdateAimPitch()
    {
        if (!holdingFirearm || Camera.main == null)
        {
            currentAimPitch = Mathf.MoveTowards(currentAimPitch, 0f, 180f * Time.deltaTime);
            return;
        }

        float camPitch = Camera.main.transform.eulerAngles.x;
        if (camPitch > 180f) camPitch -= 360f;
        currentAimPitch = Mathf.Clamp(camPitch, -35f, 40f);
    }

    private void HandleCombatInput()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || Cursor.lockState != CursorLockMode.Locked && mouse.leftButton.wasPressedThisFrame)
        {
            return;
        }

        if (holdingFirearm && equipped != null)
        {
            bool wantsFire = currentFirearm.Automatic
                ? mouse.leftButton.isPressed
                : mouse.leftButton.wasPressedThisFrame;

            if (wantsFire && Time.time >= nextFireTime && !isSwinging)
            {
                nextFireTime = Time.time + currentFirearm.FireInterval;
                Fire();
            }

            if (mouse.rightButton.wasPressedThisFrame && !isSwinging)
            {
                StartAttackSwing(heavy: true, duration: 0.28f);
            }

            return;
        }

        if (humanController != null && humanController.IsProne && !holdingFirearm)
        {
            return;
        }

        if (!isSwinging)
        {
            if (mouse.leftButton.wasPressedThisFrame)
            {
                StartAttackSwing(heavy: false, duration: 0.28f);
            }
            else if (mouse.rightButton.wasPressedThisFrame)
            {
                StartAttackSwing(heavy: true, duration: 0.36f);
            }
        }
    }

    private void StartAttackSwing(bool heavy, float duration)
    {
        FaceCameraDirection();
        isSwinging = true;
        isHeavyAttack = heavy;
        swingElapsed = 0f;
        swingDuration = duration;
        swingHitApplied = false;
        stanceWeight = 1f;

        bool isUnarmed = equipped == null || (!holdingMelee && !holdingFirearm);
        GameAudio.PlaySwordSwing(heavy, isUnarmed, transform.position + Vector3.up * 1.2f);
    }

    private void UpdateSwing(float dt)
    {
        if (!isSwinging)
        {
            return;
        }

        swingElapsed += dt;
        float t = Mathf.Clamp01(swingElapsed / swingDuration);

        if (!swingHitApplied && t >= 0.42f)
        {
            swingHitApplied = true;
            ApplyMeleeHit();
        }

        if (t >= 1f)
        {
            isSwinging = false;
        }
    }

    private void ApplyMeleeHit()
    {
        float damage;
        float range;
        float minDot;

        if (holdingMelee && equipped != null)
        {
            damage = isHeavyAttack ? currentMelee.HeavyDamage : currentMelee.LightDamage;
            range = currentMelee.Range;
            minDot = isHeavyAttack ? 0.15f : 0.0f;
        }
        else if (holdingFirearm && equipped != null)
        {
            damage = 35f;
            range = 2.0f;
            minDot = 0.25f;
        }
        else
        {
            damage = isHeavyAttack ? 30f : 20f;
            range = 1.8f;
            minDot = 0.2f;
        }

        Vector3 origin = transform.position + Vector3.up * 1.1f;
        int hitCount = Physics.OverlapSphereNonAlloc(origin + transform.forward * (range * 0.45f), range * 0.75f, MeleeOverlapBuffer, ~0, QueryTriggerInteraction.Ignore);
        meleeHitSet.Clear();

        for (int i = 0; i < hitCount; i++)
        {
            Collider col = MeleeOverlapBuffer[i];
            if (col == null || col.transform.IsChildOf(transform))
            {
                continue;
            }

            Health targetHealth = col.GetComponentInParent<Health>();
            if (targetHealth == null || targetHealth.IsDead || meleeHitSet.Contains(targetHealth))
            {
                continue;
            }

            Vector3 toTarget = targetHealth.transform.position - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;
            if (dist > range)
            {
                continue;
            }

            if (dist > 0.01f && Vector3.Dot(transform.forward, toTarget / dist) < minDot)
            {
                continue;
            }

            meleeHitSet.Add(targetHealth);
            targetHealth.TakeDamage(damage, transform.forward);
            GameAudio.PlayMeleeHit(isHeavyAttack, targetHealth.transform.position + Vector3.up * 1.1f);
        }
    }

    public Vector3 GetAimTargetPoint(out bool aimingAtEnemy)
    {
        aimingAtEnemy = false;
        Camera cam = Camera.main;
        if (cam == null)
        {
            return transform.position + Vector3.up * 1.35f + transform.forward * 60f;
        }

        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        int hitCount = Physics.RaycastNonAlloc(ray, AimHitBuffer, 150f, ~0, QueryTriggerInteraction.Ignore);
        float closestDist = float.MaxValue;
        RaycastHit? bestHit = null;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = AimHitBuffer[i];
            if (hit.transform.IsChildOf(transform))
            {
                continue;
            }

            if (Vector3.Dot(hit.point - transform.position, ray.direction) < 0.25f)
            {
                continue;
            }

            if (hit.distance < closestDist)
            {
                closestDist = hit.distance;
                bestHit = hit;
            }
        }

        if (bestHit.HasValue)
        {
            Health hitHealth = bestHit.Value.collider.GetComponentInParent<Health>();
            aimingAtEnemy = hitHealth != null && !hitHealth.IsDead;
            return bestHit.Value.point;
        }

        return ray.origin + ray.direction * 80f;
    }

    private void FaceCameraDirection()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            return;
        }

        Vector3 camForward = cam.transform.forward;
        camForward.y = 0f;
        if (camForward.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(camForward.normalized);
        }
    }

    private Vector3 GetAimForward3D()
    {
        return Quaternion.AngleAxis(currentAimPitch, transform.right) * transform.forward;
    }

    private void Fire()
    {
        FaceCameraDirection();
        lastFireTime = Time.time;
        runCarryBlend = 0f;

        Vector3 muzzlePos = equipped.transform.TransformPoint(currentFirearm.MuzzleLocalPos);
        Vector3 targetPoint = GetAimTargetPoint(out _);
        Vector3 aimForward = targetPoint - muzzlePos;
        if (aimForward.sqrMagnitude < 0.01f || Vector3.Dot(aimForward.normalized, transform.forward) < 0.1f)
        {
            aimForward = GetAimForward3D();
        }
        else
        {
            aimForward.Normalize();
        }

        Bullet.SpawnMuzzleFlash(muzzlePos, aimForward);
        GameAudio.PlayGunshot(equippedName, muzzlePos);

        for (int i = 0; i < currentFirearm.Pellets; i++)
        {
            Vector3 shotDirection = ApplySpread(aimForward, currentFirearm.SpreadDegrees * GetAccuracyScale());
            Bullet.Spawn(muzzlePos, shotDirection, transform, currentFirearm.Damage);
        }

        if (crosshairUI == null)
        {
            crosshairUI = FindFirstObjectByType<ShootingCrosshairUI>();
        }
        if (crosshairUI != null)
        {
            crosshairUI.TriggerPulse();
        }

        recoilOffset = Mathf.Min(recoilOffset + 0.035f, 0.06f);
    }

    /// <summary>Multiplier on firearm spread: tighter while the camera is zoomed (hold Z).</summary>
    private float GetAccuracyScale()
    {
        if (zoomCamera == null && Camera.main != null)
        {
            zoomCamera = Camera.main.GetComponent<ThirdPersonCamera>();
        }

        return zoomCamera != null && zoomCamera.IsZoomed ? 0.35f : 1f;
    }

    private static Vector3 ApplySpread(Vector3 forward, float spreadDegrees)
    {
        if (spreadDegrees <= 0.01f)
        {
            return forward;
        }

        Vector2 randomCone = Random.insideUnitCircle * spreadDegrees;
        Quaternion spreadRot = Quaternion.Euler(randomCone.y, randomCone.x, 0f);
        return (Quaternion.LookRotation(forward) * spreadRot) * Vector3.forward;
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (layerIndex != 0 || animator == null || isStowedForSwim || stanceWeight <= 0.001f)
        {
            return;
        }

        if (holdingFirearm && equipped != null)
        {
            ApplyFirearmIK();
        }
        else if (holdingMelee && equipped != null)
        {
            ApplyMeleeIK();
        }
        else if (isSwinging)
        {
            ApplyUnarmedPunchIK();
        }
    }

    private void ApplyFirearmIK()
    {
        ComputeFirearmCarryAxes(out Vector3 rightTarget, out Vector3 aimDir3D, out Quaternion gunUpRefRot);
        Quaternion rightRot = Quaternion.LookRotation(aimDir3D, gunUpRefRot * Vector3.right);

        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, stanceWeight);
        animator.SetIKRotationWeight(AvatarIKGoal.RightHand, stanceWeight);
        animator.SetIKPosition(AvatarIKGoal.RightHand, rightTarget);
        animator.SetIKRotation(AvatarIKGoal.RightHand, rightRot);

        float shoulderDrop = humanController != null ? humanController.ShoulderOffsetY : 0f;
        animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, stanceWeight * 0.65f);
        animator.SetIKHintPosition(AvatarIKHint.RightElbow, transform.TransformPoint(new Vector3(0.36f, 1.10f + shoulderDrop, 0.04f)));

        float lookWeight = Mathf.Lerp(0.55f, 0.18f, runCarryBlend);
        animator.SetLookAtWeight(stanceWeight * lookWeight, 0.25f, 0.65f, 0f, 0.5f);
        animator.SetLookAtPosition(transform.position + Vector3.up * (1.48f + shoulderDrop) + aimDir3D * 10f);

        if (currentFirearm.TwoHanded)
        {
            Vector3 estimatedPalmPos = rightTarget + aimDir3D * 0.09f;
            ComputeFirearmWorldPose(estimatedPalmPos, aimDir3D, out Vector3 gunPos, out Quaternion gunRot);
            Vector3 leftTarget = gunPos + gunRot * (currentFirearm.LeftGripLocalPos * currentFirearm.DisplayScale);
            Vector3 leftUp = Vector3.Cross(aimDir3D, transform.right).normalized;
            Quaternion leftRot = Quaternion.LookRotation(transform.right, -leftUp);

            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, stanceWeight);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, stanceWeight);
            animator.SetIKPosition(AvatarIKGoal.LeftHand, leftTarget);
            animator.SetIKRotation(AvatarIKGoal.LeftHand, leftRot);

            animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, stanceWeight * 0.65f);
            animator.SetIKHintPosition(AvatarIKHint.LeftElbow, transform.TransformPoint(new Vector3(-0.32f, 1.06f + shoulderDrop, 0.24f)));
        }
    }

    private void ComputeFirearmCarryAxes(out Vector3 rightTargetWorld, out Vector3 aimDir3D, out Quaternion refRot)
    {
        float bashOffsetZ = 0f;
        float bashOffsetX = 0f;
        if (isSwinging)
        {
            float p = Mathf.Clamp01(swingElapsed / swingDuration);
            float lunge = Mathf.Sin(p * Mathf.PI);
            bashOffsetZ = lunge * 0.28f;
            bashOffsetX = -lunge * 0.14f;
        }

        float shoulderDrop = humanController != null ? humanController.ShoulderOffsetY : 0f;
        float proneForwardZ = (humanController != null && humanController.IsProne) ? 0.16f : 0f;
        float pitch = (runCarryBlend > 0.5f) ? 0f : currentAimPitch;

        Vector3 pivotShoulder = new Vector3(0.14f, 1.38f + shoulderDrop, proneForwardZ);
        Vector3 rawHandOffset = (currentFirearm.RightHandLocalPos - new Vector3(0.14f, 1.38f, 0f))
                              + new Vector3(bashOffsetX, 0f, bashOffsetZ - recoilOffset);
        Vector3 aimedLocal = pivotShoulder + Quaternion.Euler(pitch, 0f, 0f) * rawHandOffset;

        // Forward-oriented tactical carry with rhythmic stride bounce while running/sprinting.
        bool sprinting = humanController != null && humanController.IsSprinting;
        float cadence = sprinting ? 13.5f : 10.5f;
        float speedNorm = humanController != null ? Mathf.Clamp01(humanController.CurrentSpeed / 6.2f) : 0f;
        Vector3 strideBob = new Vector3(
            Mathf.Cos(Time.time * cadence * 0.5f) * 0.015f,
            -Mathf.Abs(Mathf.Sin(Time.time * cadence)) * 0.024f,
            Mathf.Sin(Time.time * cadence) * 0.045f) * (0.25f * speedNorm + runCarryBlend * 0.85f);

        Vector3 carryHandLocal = new Vector3(0.14f, 1.25f + shoulderDrop, 0.34f) + strideBob;
        Vector3 finalLocal = Vector3.Lerp(aimedLocal, carryHandLocal, runCarryBlend);
        if (runCarryBlend < 0.05f && speedNorm > 0.05f)
        {
            finalLocal += strideBob * 0.45f;
        }

        rightTargetWorld = transform.TransformPoint(finalLocal);

        Vector3 standardAim3D = GetAimForward3D();
        Vector3 carryForward = (transform.forward * 0.97f - transform.right * 0.08f + Vector3.up * (sprinting ? -0.14f : -0.10f)).normalized;
        aimDir3D = Vector3.Slerp(standardAim3D, carryForward, runCarryBlend).normalized;
        refRot = transform.rotation;
    }

    private void ApplyMeleeIK()
    {
        float shoulderDrop = humanController != null ? humanController.ShoulderOffsetY : 0f;
        Vector3 rightLocal = ComputeMeleeHandLocalPos() + new Vector3(0f, shoulderDrop, 0f);
        Vector3 rightTarget = transform.TransformPoint(rightLocal);
        Quaternion rightRot = Quaternion.LookRotation(transform.forward, transform.right);

        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, stanceWeight);
        animator.SetIKRotationWeight(AvatarIKGoal.RightHand, stanceWeight);
        animator.SetIKPosition(AvatarIKGoal.RightHand, rightTarget);
        animator.SetIKRotation(AvatarIKGoal.RightHand, rightRot);

        animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, stanceWeight * 0.55f);
        animator.SetIKHintPosition(AvatarIKHint.RightElbow, transform.TransformPoint(new Vector3(0.40f, 1.05f + shoulderDrop, 0.02f)));

        if (currentMelee.TwoHanded)
        {
            Vector3 leftLocal = rightLocal + new Vector3(-0.05f, -0.08f, -0.04f);
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, stanceWeight);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, stanceWeight);
            animator.SetIKPosition(AvatarIKGoal.LeftHand, transform.TransformPoint(leftLocal));
            animator.SetIKRotation(AvatarIKGoal.LeftHand, Quaternion.LookRotation(transform.forward, -transform.right));

            animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, stanceWeight * 0.55f);
            animator.SetIKHintPosition(AvatarIKHint.LeftElbow, transform.TransformPoint(new Vector3(-0.32f, 1.05f + shoulderDrop, 0.12f)));
        }
    }

    private void ApplyUnarmedPunchIK()
    {
        float p = Mathf.Clamp01(swingElapsed / swingDuration);
        float punch = Mathf.Sin(p * Mathf.PI);

        float xOffset = isHeavyAttack ? -0.16f : 0.16f;
        AvatarIKGoal goal = isHeavyAttack ? AvatarIKGoal.LeftHand : AvatarIKGoal.RightHand;
        Vector3 punchPos = new Vector3(xOffset, 1.35f + (isHeavyAttack ? 0.08f : 0f), 0.25f + punch * 0.55f);

        animator.SetIKPositionWeight(goal, punch);
        animator.SetIKRotationWeight(goal, punch * 0.7f);
        animator.SetIKPosition(goal, transform.TransformPoint(punchPos));
        animator.SetIKRotation(goal, Quaternion.LookRotation(transform.forward, isHeavyAttack ? -transform.right : transform.right));
    }

    private Vector3 ComputeMeleeHandLocalPos()
    {
        if (!isSwinging)
        {
            return currentMelee.ReadyRightHandPos;
        }

        float p = Mathf.Clamp01(swingElapsed / swingDuration);
        if (isHeavyAttack)
        {
            if (p < 0.35f)
            {
                float u = p / 0.35f;
                return Vector3.Lerp(currentMelee.ReadyRightHandPos, new Vector3(0.16f, 1.66f, 0.14f), u);
            }
            float d = (p - 0.35f) / 0.65f;
            return Vector3.Lerp(new Vector3(0.16f, 1.66f, 0.14f), new Vector3(0.06f, 0.88f, 0.58f), Mathf.SmoothStep(0f, 1f, d));
        }

        if (p < 0.25f)
        {
            float u = p / 0.25f;
            return Vector3.Lerp(currentMelee.ReadyRightHandPos, new Vector3(0.48f, 1.24f, 0.16f), u);
        }
        float s = (p - 0.25f) / 0.75f;
        Vector3 mid = new Vector3(0.08f, 1.22f, 0.62f);
        Vector3 end = new Vector3(-0.34f, 1.06f, 0.26f);
        return s < 0.5f
            ? Vector3.Lerp(new Vector3(0.48f, 1.24f, 0.16f), mid, s * 2f)
            : Vector3.Lerp(mid, end, (s - 0.5f) * 2f);
    }

    private Quaternion ComputeMeleeWorldRotation()
    {
        if (!isSwinging)
        {
            return Quaternion.LookRotation(transform.forward, transform.up) * Quaternion.Euler(40f, 0f, 0f);
        }

        float p = Mathf.Clamp01(swingElapsed / swingDuration);
        if (isHeavyAttack)
        {
            float angle = p < 0.35f
                ? Mathf.Lerp(40f, -25f, p / 0.35f)
                : Mathf.Lerp(-25f, 125f, (p - 0.35f) / 0.65f);
            return Quaternion.LookRotation(transform.forward, transform.up) * Quaternion.Euler(angle, 0f, 0f);
        }

        float yawAngle = p < 0.25f
            ? Mathf.Lerp(25f, 75f, p / 0.25f)
            : Mathf.Lerp(75f, -85f, (p - 0.25f) / 0.75f);
        return Quaternion.LookRotation(transform.forward, transform.up)
               * Quaternion.Euler(0f, yawAngle, -78f)
               * Quaternion.Euler(75f, 0f, 0f);
    }

    private void LateUpdate()
    {
        if (equipped == null || isStowedForSwim)
        {
            return;
        }

        Transform anchor = GetHandAnchor();
        if (anchor == null)
        {
            return;
        }

        if (holdingFirearm)
        {
            ComputeFirearmCarryAxes(out _, out Vector3 aimDir3D, out _);
            ComputeFirearmWorldPose(anchor.position, aimDir3D, out Vector3 targetPos, out Quaternion targetRot);
            equipped.transform.rotation = Quaternion.Slerp(equipped.transform.rotation, targetRot, stanceWeight);
            equipped.transform.position = targetPos;
        }
        else if (holdingMelee)
        {
            equipped.transform.rotation = ComputeMeleeWorldRotation();
            equipped.transform.position = anchor.position + transform.TransformDirection(currentMelee.WeaponOffsetFromPalm);
        }
    }

    private void ComputeFirearmWorldPose(Vector3 anchorWorldPos, Vector3 aimForward3D, out Vector3 gunPos, out Quaternion gunRot)
    {
        Vector3 upDir = Vector3.Cross(aimForward3D, transform.right).normalized;
        gunRot = Quaternion.LookRotation(-aimForward3D, upDir);
        Vector3 offset = Quaternion.Euler(currentAimPitch, 0f, 0f) * (currentFirearm.GunOffsetFromPalm - new Vector3(0f, 0f, recoilOffset * 0.5f));

        if (isSwinging)
        {
            float p = Mathf.Clamp01(swingElapsed / swingDuration);
            float lunge = Mathf.Sin(p * Mathf.PI);
            gunRot *= Quaternion.Euler(0f, lunge * 35f, 0f);
        }

        gunPos = anchorWorldPos + transform.TransformDirection(offset);
    }

    private void OnItemPickedUp(string itemId, Pickup pickup)
    {
        if (string.IsNullOrEmpty(itemId))
        {
            return;
        }

        GameObject weaponPrefab = WeaponPickup.GetWeaponPrefab(itemId);
        if (weaponPrefab != null)
        {
            Equip(itemId);
            return;
        }

        collectedItems.Add(itemId);
    }

    /// <summary>
    /// Equips a weapon by name. Moves the currently equipped weapon to the character's back if the back slot is empty,
    /// otherwise drops the active in-hand weapon onto the ground.
    /// </summary>
    public void Equip(string weaponName)
    {
        if (equipped != null)
        {
            if (holstered == null)
            {
                HolsterActiveWeapon();
            }
            else
            {
                Drop();
            }
        }

        GameObject prefab = WeaponPickup.GetWeaponPrefab(weaponName);
        if (prefab == null)
        {
            Debug.LogError($"PlayerWeapons: could not load '{WeaponPickup.ResourceFolder}{weaponName}' from Resources.");
            return;
        }

        Transform parent = GetHandAnchor();
        GameObject instance = Instantiate(prefab, parent);
        instance.name = weaponName;
        DisableShadows(instance);

        ActivateWeaponInstance(instance, weaponName);
    }

    /// <summary>Swaps the in-hand weapon with the weapon holstered on the character's back (Tab).</summary>
    public void SwapWeapons()
    {
        if (holstered == null)
        {
            return;
        }

        GameAudio.PlayWeaponSwap(transform.position + Vector3.up * 1.2f);

        GameObject oldActive = equipped;
        string oldActiveName = equippedName;

        GameObject newActive = holstered;
        string newActiveName = holsteredName;

        holstered = null;
        holsteredName = null;
        equipped = null;
        equippedName = null;

        if (oldActive != null)
        {
            AttachToBack(oldActive, oldActiveName);
            holstered = oldActive;
            holsteredName = oldActiveName;
        }

        ActivateWeaponInstance(newActive, newActiveName);
    }

    private void HolsterActiveWeapon()
    {
        if (equipped == null)
        {
            return;
        }

        holstered = equipped;
        holsteredName = equippedName;
        AttachToBack(holstered, holsteredName);

        equipped = null;
        equippedName = null;
        holdingFirearm = false;
        holdingMelee = false;
        isSwinging = false;
        stanceWeight = 0f;
        recoilOffset = 0f;
        SetHolding(false, false);
        WeaponsChanged?.Invoke();
    }

    private void ActivateWeaponInstance(GameObject weaponObj, string weaponName)
    {
        Transform handAnchor = GetHandAnchor();
        weaponObj.transform.SetParent(handAnchor, false);

        equipped = weaponObj;
        equippedName = weaponName;
        holdingFirearm = FirearmSpecs.TryGetValue(weaponName, out currentFirearm);
        holdingMelee = !holdingFirearm && MeleeSpecs.TryGetValue(weaponName, out currentMelee);
        isSwinging = false;

        if (holdingFirearm)
        {
            equipped.transform.localScale = Vector3.one * currentFirearm.DisplayScale;
            stanceWeight = 1f;
            Vector3 aimForward3D = GetAimForward3D();
            ComputeFirearmWorldPose(handAnchor.position, aimForward3D, out Vector3 pos, out Quaternion rot);
            equipped.transform.SetPositionAndRotation(pos, rot);
        }
        else if (holdingMelee)
        {
            equipped.transform.localScale = Vector3.one;
            stanceWeight = 1f;
            equipped.transform.rotation = ComputeMeleeWorldRotation();
            equipped.transform.position = handAnchor.position + transform.TransformDirection(currentMelee.WeaponOffsetFromPalm);
        }
        else
        {
            equipped.transform.localScale = Vector3.one;
            stanceWeight = 0f;
            equipped.transform.localPosition = Vector3.zero;
            equipped.transform.localRotation = Quaternion.identity;
        }

        bool twoHanded = holdingFirearm ? currentFirearm.TwoHanded : (holdingMelee && currentMelee.TwoHanded);
        SetHolding(true, twoHanded);
        WeaponsChanged?.Invoke();
    }

    private void AttachToBack(GameObject weaponObj, string weaponName)
    {
        Transform back = GetBackHolsterBone();
        weaponObj.transform.SetParent(back, false);

        bool isGun = FirearmSpecs.TryGetValue(weaponName, out FirearmSpec gunSpec);
        if (isGun)
        {
            weaponObj.transform.localScale = Vector3.one * gunSpec.DisplayScale;
            // Strap rifle/SMG/pistol diagonally across the upper back.
            weaponObj.transform.localPosition = new Vector3(-0.04f, 0.14f, -0.17f);
            weaponObj.transform.localRotation = Quaternion.Euler(40f, 90f, 15f);
        }
        else
        {
            weaponObj.transform.localScale = Vector3.one;
            // Strap sword/axe diagonally across the back with hilt near right shoulder.
            weaponObj.transform.localPosition = new Vector3(-0.02f, 0.12f, -0.16f);
            weaponObj.transform.localRotation = Quaternion.Euler(10f, 0f, 145f);
        }
    }

    /// <summary>Drops the equipped weapon on the ground in front of the character.</summary>
    public void Drop()
    {
        if (equipped == null)
        {
            return;
        }

        Vector3 dropProbe = transform.position + transform.forward * 1.15f + Vector3.up * 0.6f;
        Vector3 dropSurface = FloodedGroundsBackground.SampleSurfaceBelow(dropProbe);
        WeaponPickup.Create(equippedName, dropSurface);

        Destroy(equipped);
        equipped = null;
        equippedName = null;
        holdingFirearm = false;
        holdingMelee = false;
        isSwinging = false;
        stanceWeight = 0f;
        recoilOffset = 0f;

        SetHolding(false, false);
        WeaponsChanged?.Invoke();
    }

    private static void DisableShadows(GameObject target)
    {
        foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
    }

    private void SetHolding(bool holding, bool twoHanded)
    {
        if (animator != null)
        {
            animator.SetBool(HoldingHash, holding);
            animator.SetBool(HoldingTwoHandedHash, twoHanded);
        }
    }

    private void CacheBones()
    {
        if (animator != null && animator.isHuman)
        {
            rightHandBone = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (rightHandBone != null)
            {
                rightHandPropBone = rightHandBone.Find("B-handProp.R");
            }

            backHolsterBone = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (backHolsterBone == null)
            {
                backHolsterBone = animator.GetBoneTransform(HumanBodyBones.Spine);
            }
        }
    }

    private Transform GetHandAnchor()
    {
        if (rightHandPropBone == null && rightHandBone == null)
        {
            CacheBones();
        }

        if (rightHandPropBone != null)
        {
            return rightHandPropBone;
        }

        return rightHandBone != null ? rightHandBone : transform;
    }

    private Transform GetBackHolsterBone()
    {
        if (backHolsterBone == null)
        {
            CacheBones();
        }

        return backHolsterBone != null ? backHolsterBone : transform;
    }
}
