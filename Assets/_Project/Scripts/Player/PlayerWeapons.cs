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
        public readonly bool IsPistolGrip;
        public readonly bool Automatic;
        public readonly float FireInterval;
        public readonly float Damage;
        public readonly int Pellets;
        public readonly float SpreadDegrees;
        public readonly float DisplayScale;
        public readonly Vector3 RightPalmLocalPos;
        public readonly Vector3 RightGripLocalPos;
        public readonly Vector3 LeftGripLocalPos;
        public readonly Vector3 MuzzleLocalPos;

        public FirearmSpec(
            bool twoHanded,
            bool isPistolGrip,
            bool automatic,
            float fireInterval,
            float damage,
            int pellets,
            float spreadDegrees,
            float displayScale,
            Vector3 rightPalmLocalPos,
            Vector3 rightGripLocalPos,
            Vector3 leftGripLocalPos,
            Vector3 muzzleLocalPos)
        {
            TwoHanded = twoHanded;
            IsPistolGrip = isPistolGrip;
            Automatic = automatic;
            FireInterval = fireInterval;
            Damage = damage;
            Pellets = pellets;
            SpreadDegrees = spreadDegrees;
            DisplayScale = displayScale;
            RightPalmLocalPos = rightPalmLocalPos;
            RightGripLocalPos = rightGripLocalPos;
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
        public readonly Vector3 ReadyRightPalmPos;
        public readonly Vector3 RightGripLocalPos;
        public readonly Vector3 LeftGripLocalPos;

        public MeleeSpec(
            bool twoHanded,
            float lightDamage,
            float heavyDamage,
            float range,
            Vector3 readyRightPalmPos,
            Vector3 rightGripLocalPos,
            Vector3 leftGripLocalPos)
        {
            TwoHanded = twoHanded;
            LightDamage = lightDamage;
            HeavyDamage = heavyDamage;
            Range = range;
            ReadyRightPalmPos = readyRightPalmPos;
            RightGripLocalPos = rightGripLocalPos;
            LeftGripLocalPos = leftGripLocalPos;
        }
    }

    // All Low Poly Weapons VOL.1 meshes point barrel-forward along local -Z and sights along +Y.
    private static readonly Dictionary<string, FirearmSpec> FirearmSpecs = new Dictionary<string, FirearmSpec>
    {
        {
            "M1911", new FirearmSpec(
                twoHanded: true, isPistolGrip: true, automatic: false, fireInterval: 0.20f, damage: 30f, pellets: 1, spreadDegrees: 0.7f,
                displayScale: 1.22f,
                rightPalmLocalPos: new Vector3(0.09f, 1.38f, 0.36f),
                rightGripLocalPos: new Vector3(0f, -0.045f, 0.030f),
                leftGripLocalPos: new Vector3(0.022f, -0.045f, 0.025f),
                muzzleLocalPos: new Vector3(0f, 0.024f, -0.151f))
        },
        {
            "Uzi", new FirearmSpec(
                twoHanded: true, isPistolGrip: false, automatic: true, fireInterval: 0.075f, damage: 20f, pellets: 1, spreadDegrees: 1.6f,
                displayScale: 1.15f,
                rightPalmLocalPos: new Vector3(0.12f, 1.36f, 0.27f),
                rightGripLocalPos: new Vector3(0f, -0.050f, 0.016f),
                leftGripLocalPos: new Vector3(0f, -0.020f, -0.105f),
                muzzleLocalPos: new Vector3(0f, 0.026f, -0.219f))
        },
        {
            "AK74", new FirearmSpec(
                twoHanded: true, isPistolGrip: false, automatic: true, fireInterval: 0.10f, damage: 26f, pellets: 1, spreadDegrees: 0.9f,
                displayScale: 1.10f,
                rightPalmLocalPos: new Vector3(0.12f, 1.35f, 0.22f),
                rightGripLocalPos: new Vector3(0f, -0.064f, 0.072f),
                leftGripLocalPos: new Vector3(0f, -0.032f, -0.120f),
                muzzleLocalPos: new Vector3(0f, 0.025f, -0.448f))
        },
        {
            "M4_8", new FirearmSpec(
                twoHanded: true, isPistolGrip: false, automatic: true, fireInterval: 0.09f, damage: 25f, pellets: 1, spreadDegrees: 0.8f,
                displayScale: 1.12f,
                rightPalmLocalPos: new Vector3(0.12f, 1.35f, 0.21f),
                rightGripLocalPos: new Vector3(0f, -0.042f, 0.120f),
                leftGripLocalPos: new Vector3(0f, -0.010f, -0.085f),
                muzzleLocalPos: new Vector3(0f, 0.042f, -0.338f))
        },
        {
            "Bennelli_M4", new FirearmSpec(
                twoHanded: true, isPistolGrip: false, automatic: false, fireInterval: 0.60f, damage: 18f, pellets: 5, spreadDegrees: 3.2f,
                displayScale: 1.08f,
                rightPalmLocalPos: new Vector3(0.12f, 1.35f, 0.20f),
                rightGripLocalPos: new Vector3(0f, -0.068f, 0.175f),
                leftGripLocalPos: new Vector3(0f, -0.025f, -0.025f),
                muzzleLocalPos: new Vector3(0f, 0.022f, -0.478f))
        },
    };

    // MYFG-Weapon Pack Lite meshes extend blade/head along +Y and cutting edge along +X from origin.
    private static readonly Dictionary<string, MeleeSpec> MeleeSpecs = new Dictionary<string, MeleeSpec>
    {
        {
            "Sword01", new MeleeSpec(
                twoHanded: false, lightDamage: 35f, heavyDamage: 60f, range: 2.3f,
                readyRightPalmPos: new Vector3(0.26f, 1.02f, 0.20f),
                rightGripLocalPos: new Vector3(0f, -0.075f, 0f),
                leftGripLocalPos: Vector3.zero)
        },
        {
            "Axe01", new MeleeSpec(
                twoHanded: false, lightDamage: 40f, heavyDamage: 68f, range: 2.2f,
                readyRightPalmPos: new Vector3(0.26f, 1.00f, 0.20f),
                rightGripLocalPos: new Vector3(0f, -0.135f, 0f),
                leftGripLocalPos: Vector3.zero)
        },
        {
            "TH_Sword03", new MeleeSpec(
                twoHanded: true, lightDamage: 48f, heavyDamage: 78f, range: 2.7f,
                readyRightPalmPos: new Vector3(0.13f, 1.12f, 0.28f),
                rightGripLocalPos: new Vector3(0f, -0.065f, 0f),
                leftGripLocalPos: new Vector3(0f, -0.195f, 0f))
        },
    };

    // Unity Humanoid IK hand space: +Z = fingers, +Y = back of hand (-Y = palm), -X = right thumb / +X = left thumb.
    private static readonly Vector3 RightWristToGripIK = new Vector3(-0.006f, -0.034f, 0.072f);
    private static readonly Vector3 LeftWristToGripIK = new Vector3(0.006f, -0.034f, 0.072f);
    private static readonly Quaternion MeleeMeshEdgeAlign = Quaternion.Euler(0f, -90f, 0f);

    public const int DefaultStartingAmmo = 50;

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
    private Transform leftUpperArmBone;
    private Transform leftLowerArmBone;
    private Transform leftHandBone;
    private Transform backHolsterBone;
    private Vector3 rightBoneGripOffset;
    private Vector3 leftBoneGripOffset;
    private Quaternion leftBoneToIKFrame = Quaternion.identity;

    private GameObject equipped;
    private string equippedName;
    private int equippedAmmo;
    private GameObject holstered;
    private string holsteredName;
    private int holsteredAmmo;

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

    /// <summary>Returns true if the named weapon is a firearm that uses bullets.</summary>
    public static bool IsFirearm(string weaponName)
    {
        return !string.IsNullOrEmpty(weaponName) && FirearmSpecs.ContainsKey(weaponName);
    }

    /// <summary>Bullets remaining in the active weapon (0 if melee or unarmed).</summary>
    public int EquippedAmmo => equipped != null && holdingFirearm ? equippedAmmo : 0;

    /// <summary>Bullets remaining in the holstered weapon (0 if none or melee).</summary>
    public int HolsteredAmmo => holstered != null && IsFirearm(holsteredName) ? holsteredAmmo : 0;

    /// <summary>Bullets to show on the HUD (active gun if held, otherwise holstered gun if carried).</summary>
    public int CurrentBulletCount => equipped != null && holdingFirearm ? equippedAmmo : HolsteredAmmo;

    /// <summary>True if either the equipped or holstered slot holds a firearm.</summary>
    public bool HasAnyFirearm => (equipped != null && holdingFirearm) || (holstered != null && IsFirearm(holsteredName));

    /// <summary>Raised whenever the active or holstered weapon changes.</summary>
    public event System.Action WeaponsChanged;

    /// <summary>Raised whenever bullet counts change (shot, equip, swap, drop, or ammo pickup).</summary>
    public event System.Action AmmoChanged;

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
                if (equippedAmmo > 0)
                {
                    nextFireTime = Time.time + currentFirearm.FireInterval;
                    Fire();
                }
                else
                {
                    nextFireTime = Time.time + 0.25f;
                }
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
        if (equippedAmmo <= 0)
        {
            return;
        }

        equippedAmmo = Mathf.Max(0, equippedAmmo - 1);
        AmmoChanged?.Invoke();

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
        ComputeFirearmCarryAxes(out Vector3 rightPalmWorld, out Vector3 aimDir3D, out Quaternion gunRot);
        Quaternion rightRot = ComputeFirearmRightHandIKRotation(gunRot, aimDir3D);
        Vector3 rightWristTarget = rightPalmWorld - rightRot * RightWristToGripIK;

        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, stanceWeight);
        animator.SetIKRotationWeight(AvatarIKGoal.RightHand, stanceWeight);
        animator.SetIKPosition(AvatarIKGoal.RightHand, rightWristTarget);
        animator.SetIKRotation(AvatarIKGoal.RightHand, rightRot);

        float shoulderDrop = humanController != null ? humanController.ShoulderOffsetY : 0f;
        animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, stanceWeight * 0.65f);
        animator.SetIKHintPosition(AvatarIKHint.RightElbow, transform.TransformPoint(new Vector3(0.36f, 1.10f + shoulderDrop, 0.04f)));

        float lookWeight = Mathf.Lerp(0.55f, 0.18f, runCarryBlend);
        animator.SetLookAtWeight(stanceWeight * lookWeight, 0.25f, 0.65f, 0f, 0.5f);
        animator.SetLookAtPosition(transform.position + Vector3.up * (1.48f + shoulderDrop) + aimDir3D * 10f);

        if (currentFirearm.TwoHanded)
        {
            Vector3 gunPos = rightPalmWorld - gunRot * (currentFirearm.RightGripLocalPos * currentFirearm.DisplayScale);
            Vector3 leftGripWorld = gunPos + gunRot * (currentFirearm.LeftGripLocalPos * currentFirearm.DisplayScale);
            Quaternion leftRot = ComputeFirearmLeftHandIKRotation(gunRot, aimDir3D, currentFirearm.IsPistolGrip);
            Vector3 leftWristTarget = leftGripWorld - leftRot * LeftWristToGripIK;

            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, stanceWeight);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, stanceWeight);
            animator.SetIKPosition(AvatarIKGoal.LeftHand, leftWristTarget);
            animator.SetIKRotation(AvatarIKGoal.LeftHand, leftRot);

            animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, stanceWeight * 0.65f);
            animator.SetIKHintPosition(AvatarIKHint.LeftElbow, GetFirearmLeftElbowHintWorld(shoulderDrop));
        }
    }

    private Quaternion ComputeFirearmRightHandIKRotation(Quaternion gunRot, Vector3 aimDir3D)
    {
        Vector3 gunRight = -(gunRot * Vector3.right);
        Vector3 gunUp = gunRot * Vector3.up;
        // Angle fingers slightly down along the pistol grip / trigger while palm wraps from the right side.
        Vector3 fingersDir = (aimDir3D * 0.96f - gunUp * 0.28f).normalized;
        return Quaternion.LookRotation(fingersDir, gunRight);
    }

    private Quaternion ComputeFirearmLeftHandIKRotation(Quaternion gunRot, Vector3 aimDir3D, bool isPistolGrip)
    {
        Vector3 gunRight = -(gunRot * Vector3.right);
        Vector3 gunUp = gunRot * Vector3.up;

        if (isPistolGrip)
        {
            // Two-handed Weaver/isosceles grip: left palm cups around the left/front of the right grip.
            Vector3 fingersDir = (gunRight * 0.48f + aimDir3D * 0.85f - gunUp * 0.20f).normalized;
            Vector3 backOfHandDir = (-gunRight * 0.88f + aimDir3D * 0.47f).normalized;
            return Quaternion.LookRotation(fingersDir, backOfHandDir);
        }

        // Rifle/SMG/Shotgun support hand: palm cradles bottom-left of handguard, thumb forward along barrel.
        Vector3 supportFingers = (gunRight * 0.78f + gunUp * 0.55f + aimDir3D * 0.30f).normalized;
        Vector3 supportBack = (-gunRight * 0.45f - gunUp * 0.89f).normalized;
        return Quaternion.LookRotation(supportFingers, supportBack);
    }

    private Vector3 GetFirearmLeftElbowHintWorld(float shoulderDrop)
    {
        return transform.TransformPoint(new Vector3(-0.30f, 1.06f + shoulderDrop, 0.22f));
    }

    private void ComputeFirearmCarryAxes(out Vector3 rightPalmWorld, out Vector3 aimDir3D, out Quaternion gunRot)
    {
        float bashOffsetZ = 0f;
        float bashOffsetX = 0f;
        if (isSwinging)
        {
            float p = Mathf.Clamp01(swingElapsed / swingDuration);
            float lunge = Mathf.Sin(p * Mathf.PI);
            bashOffsetZ = lunge * 0.26f;
            bashOffsetX = -lunge * 0.14f;
        }

        float shoulderDrop = humanController != null ? humanController.ShoulderOffsetY : 0f;
        float proneForwardZ = (humanController != null && humanController.IsProne) ? 0.16f : 0f;
        float pitch = (runCarryBlend > 0.5f) ? 0f : currentAimPitch;

        Vector3 pivotShoulder = new Vector3(0.12f, 1.38f + shoulderDrop, proneForwardZ);
        Vector3 rawPalmOffset = (currentFirearm.RightPalmLocalPos - new Vector3(0.12f, 1.38f, 0f))
                              + new Vector3(bashOffsetX, 0f, bashOffsetZ - recoilOffset);
        Vector3 aimedLocal = pivotShoulder + Quaternion.Euler(pitch, 0f, 0f) * rawPalmOffset;

        // Forward-oriented low-ready tactical carry with rhythmic stride bounce while running/sprinting.
        bool sprinting = humanController != null && humanController.IsSprinting;
        float cadence = sprinting ? 13.5f : 10.5f;
        float speedNorm = humanController != null ? Mathf.Clamp01(humanController.CurrentSpeed / 6.2f) : 0f;
        Vector3 strideBob = new Vector3(
            Mathf.Cos(Time.time * cadence * 0.5f) * 0.015f,
            -Mathf.Abs(Mathf.Sin(Time.time * cadence)) * 0.022f,
            Mathf.Sin(Time.time * cadence) * 0.038f) * (0.20f * speedNorm + runCarryBlend * 0.85f);

        Vector3 carryPalmLocal = new Vector3(0.12f, 1.21f + shoulderDrop, 0.22f) + strideBob;
        Vector3 finalLocal = Vector3.Lerp(aimedLocal, carryPalmLocal, runCarryBlend);
        if (runCarryBlend < 0.05f && speedNorm > 0.05f)
        {
            finalLocal += strideBob * 0.45f;
        }

        rightPalmWorld = transform.TransformPoint(finalLocal);

        Vector3 standardAim3D = GetAimForward3D();
        Vector3 carryForward = (transform.forward * 0.80f - transform.right * 0.56f + Vector3.up * (sprinting ? -0.20f : -0.14f)).normalized;
        aimDir3D = Vector3.Slerp(standardAim3D, carryForward, runCarryBlend).normalized;

        Vector3 gunUp = Vector3.Cross(aimDir3D, transform.right).normalized;
        if (gunUp.sqrMagnitude < 0.001f)
        {
            gunUp = transform.up;
        }

        gunRot = Quaternion.LookRotation(-aimDir3D, gunUp);
        if (isSwinging)
        {
            float p = Mathf.Clamp01(swingElapsed / swingDuration);
            float lunge = Mathf.Sin(p * Mathf.PI);
            gunRot *= Quaternion.Euler(0f, lunge * 32f, 0f);
        }
    }

    private void ApplyMeleeIK()
    {
        float shoulderDrop = humanController != null ? humanController.ShoulderOffsetY : 0f;
        Vector3 rightPalmLocal = ComputeMeleePalmLocalPos() + new Vector3(0f, shoulderDrop, 0f);
        Vector3 rightPalmWorld = transform.TransformPoint(rightPalmLocal);
        Quaternion swordFrameRot = ComputeMeleeFrameRotation();
        Quaternion rightRot = swordFrameRot * Quaternion.LookRotation(Vector3.forward, Vector3.right);
        Vector3 rightWristTarget = rightPalmWorld - rightRot * RightWristToGripIK;

        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, stanceWeight);
        animator.SetIKRotationWeight(AvatarIKGoal.RightHand, stanceWeight);
        animator.SetIKPosition(AvatarIKGoal.RightHand, rightWristTarget);
        animator.SetIKRotation(AvatarIKGoal.RightHand, rightRot);

        animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, stanceWeight * 0.60f);
        animator.SetIKHintPosition(AvatarIKHint.RightElbow, transform.TransformPoint(new Vector3(0.38f, 1.05f + shoulderDrop, 0.02f)));

        if (currentMelee.TwoHanded)
        {
            Quaternion weaponRot = swordFrameRot * MeleeMeshEdgeAlign;
            Vector3 weaponPos = rightPalmWorld - weaponRot * currentMelee.RightGripLocalPos;
            Vector3 leftGripWorld = weaponPos + weaponRot * currentMelee.LeftGripLocalPos;
            Quaternion leftRot = swordFrameRot * Quaternion.LookRotation(Vector3.forward, Vector3.left);
            Vector3 leftWristTarget = leftGripWorld - leftRot * LeftWristToGripIK;

            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, stanceWeight);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, stanceWeight);
            animator.SetIKPosition(AvatarIKGoal.LeftHand, leftWristTarget);
            animator.SetIKRotation(AvatarIKGoal.LeftHand, leftRot);

            animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, stanceWeight * 0.60f);
            animator.SetIKHintPosition(AvatarIKHint.LeftElbow, GetMeleeLeftElbowHintWorld(shoulderDrop));
        }
    }

    private Vector3 GetMeleeLeftElbowHintWorld(float shoulderDrop)
    {
        return transform.TransformPoint(new Vector3(-0.32f, 1.05f + shoulderDrop, 0.14f));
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

    private Vector3 ComputeMeleePalmLocalPos()
    {
        if (!isSwinging)
        {
            float speedNorm = humanController != null ? Mathf.Clamp01(humanController.CurrentSpeed / 6.2f) : 0f;
            bool sprinting = humanController != null && humanController.IsSprinting;
            float cadence = sprinting ? 13.5f : 9.0f;
            Vector3 sway = speedNorm > 0.05f
                ? new Vector3(
                    Mathf.Cos(Time.time * cadence * 0.5f) * 0.02f,
                    Mathf.Abs(Mathf.Sin(Time.time * cadence)) * 0.025f,
                    Mathf.Sin(Time.time * cadence) * 0.06f) * (currentMelee.TwoHanded ? 0.55f : 1.0f) * speedNorm
                : new Vector3(0f, Mathf.Sin(Time.time * 2.1f) * 0.008f, 0f);
            return currentMelee.ReadyRightPalmPos + sway;
        }

        float p = Mathf.Clamp01(swingElapsed / swingDuration);
        if (isHeavyAttack)
        {
            if (p < 0.35f)
            {
                float u = p / 0.35f;
                return Vector3.Lerp(currentMelee.ReadyRightPalmPos, new Vector3(0.16f, 1.56f, 0.14f), u);
            }
            float d = (p - 0.35f) / 0.65f;
            return Vector3.Lerp(new Vector3(0.16f, 1.56f, 0.14f), new Vector3(0.06f, 0.92f, 0.50f), Mathf.SmoothStep(0f, 1f, d));
        }

        if (p < 0.25f)
        {
            float u = p / 0.25f;
            return Vector3.Lerp(currentMelee.ReadyRightPalmPos, new Vector3(0.42f, 1.24f, 0.16f), u);
        }
        float s = (p - 0.25f) / 0.75f;
        Vector3 mid = new Vector3(0.08f, 1.18f, 0.50f);
        Vector3 end = new Vector3(-0.22f, 1.04f, 0.26f);
        return s < 0.5f
            ? Vector3.Lerp(new Vector3(0.42f, 1.24f, 0.16f), mid, s * 2f)
            : Vector3.Lerp(mid, end, (s - 0.5f) * 2f);
    }

    private Quaternion ComputeMeleeFrameRotation()
    {
        if (!isSwinging)
        {
            Quaternion readyLocal = currentMelee.TwoHanded
                ? Quaternion.Euler(40f, -18f, 22f)
                : Quaternion.Euler(36f, 10f, -10f);
            return transform.rotation * readyLocal;
        }

        float p = Mathf.Clamp01(swingElapsed / swingDuration);
        if (isHeavyAttack)
        {
            float angle = p < 0.35f
                ? Mathf.Lerp(36f, -25f, p / 0.35f)
                : Mathf.Lerp(-25f, 112f, (p - 0.35f) / 0.65f);
            return transform.rotation * Quaternion.Euler(angle, 0f, 0f);
        }

        float yawAngle = p < 0.25f
            ? Mathf.Lerp(15f, 65f, p / 0.25f)
            : Mathf.Lerp(65f, -75f, (p - 0.25f) / 0.75f);
        return transform.rotation * Quaternion.Euler(0f, yawAngle, -72f) * Quaternion.Euler(60f, 0f, 0f);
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

        float shoulderDrop = humanController != null ? humanController.ShoulderOffsetY : 0f;

        if (holdingFirearm)
        {
            ComputeFirearmCarryAxes(out _, out Vector3 aimDir3D, out Quaternion gunRot);
            Vector3 rightPalmWorld = GetRightPalmWorldPos(anchor);
            Vector3 targetPos = rightPalmWorld - gunRot * (currentFirearm.RightGripLocalPos * currentFirearm.DisplayScale);
            equipped.transform.rotation = Quaternion.Slerp(equipped.transform.rotation, gunRot, stanceWeight);
            equipped.transform.position = targetPos;

            if (currentFirearm.TwoHanded && stanceWeight > 0.01f)
            {
                Vector3 leftGripWorld = targetPos + equipped.transform.rotation * (currentFirearm.LeftGripLocalPos * currentFirearm.DisplayScale);
                Quaternion leftHandIKRot = ComputeFirearmLeftHandIKRotation(equipped.transform.rotation, aimDir3D, currentFirearm.IsPistolGrip);
                Vector3 desiredLeftWrist = leftGripWorld - leftHandIKRot * LeftWristToGripIK;
                SolveTwoBoneArmIK(
                    leftUpperArmBone,
                    leftLowerArmBone,
                    leftHandBone,
                    desiredLeftWrist,
                    GetFirearmLeftElbowHintWorld(shoulderDrop),
                    leftHandIKRot,
                    stanceWeight);
            }
        }
        else if (holdingMelee)
        {
            Quaternion swordFrameRot = ComputeMeleeFrameRotation();
            Quaternion weaponRot = swordFrameRot * MeleeMeshEdgeAlign;
            Vector3 rightPalmWorld = GetRightPalmWorldPos(anchor);
            Vector3 targetPos = rightPalmWorld - weaponRot * currentMelee.RightGripLocalPos;
            equipped.transform.rotation = Quaternion.Slerp(equipped.transform.rotation, weaponRot, stanceWeight);
            equipped.transform.position = targetPos;

            if (currentMelee.TwoHanded && stanceWeight > 0.01f)
            {
                Vector3 leftGripWorld = targetPos + equipped.transform.rotation * currentMelee.LeftGripLocalPos;
                Quaternion leftHandIKRot = swordFrameRot * Quaternion.LookRotation(Vector3.forward, Vector3.left);
                Vector3 desiredLeftWrist = leftGripWorld - leftHandIKRot * LeftWristToGripIK;
                SolveTwoBoneArmIK(
                    leftUpperArmBone,
                    leftLowerArmBone,
                    leftHandBone,
                    desiredLeftWrist,
                    GetMeleeLeftElbowHintWorld(shoulderDrop),
                    leftHandIKRot,
                    stanceWeight);
            }
        }
    }

    private Vector3 GetRightPalmWorldPos(Transform anchor)
    {
        if (rightHandPropBone != null)
        {
            return rightHandPropBone.position;
        }

        if (rightHandBone != null)
        {
            return rightHandBone.TransformPoint(rightBoneGripOffset);
        }

        return anchor.position;
    }

    private void SolveTwoBoneArmIK(
        Transform upperArm,
        Transform lowerArm,
        Transform hand,
        Vector3 targetWristPos,
        Vector3 elbowHintWorld,
        Quaternion targetHandIKRot,
        float weight)
    {
        if (upperArm == null || lowerArm == null || hand == null || weight <= 0.001f)
        {
            return;
        }

        Vector3 shoulderPos = upperArm.position;
        float upperLen = Vector3.Distance(shoulderPos, lowerArm.position);
        float lowerLen = Vector3.Distance(lowerArm.position, hand.position);
        if (upperLen < 0.01f || lowerLen < 0.01f)
        {
            return;
        }

        Vector3 toTarget = targetWristPos - shoulderPos;
        float rawDist = toTarget.magnitude;
        if (rawDist < 0.01f)
        {
            return;
        }

        float maxReach = (upperLen + lowerLen) * 0.995f;
        float minReach = Mathf.Abs(upperLen - lowerLen) + 0.01f;
        float clampedDist = Mathf.Clamp(rawDist, minReach, maxReach);
        Vector3 targetDir = toTarget / rawDist;

        float cosAngle = Mathf.Clamp((upperLen * upperLen + clampedDist * clampedDist - lowerLen * lowerLen) / (2f * upperLen * clampedDist), -1f, 1f);
        float upperAngleDeg = Mathf.Acos(cosAngle) * Mathf.Rad2Deg;

        Vector3 hintDir = elbowHintWorld - shoulderPos;
        Vector3 bendAxis = Vector3.Cross(targetDir, hintDir);
        if (bendAxis.sqrMagnitude < 1e-6f)
        {
            bendAxis = Vector3.Cross(targetDir, transform.up);
        }
        if (bendAxis.sqrMagnitude > 1e-6f)
        {
            bendAxis.Normalize();
            Vector3 desiredUpperDir = Quaternion.AngleAxis(upperAngleDeg, bendAxis) * targetDir;
            Vector3 currentUpperDir = (lowerArm.position - shoulderPos).normalized;
            Quaternion upperDelta = Quaternion.FromToRotation(currentUpperDir, desiredUpperDir);
            upperArm.rotation = Quaternion.Slerp(upperArm.rotation, upperDelta * upperArm.rotation, weight);
        }

        Vector3 currentLowerDir = (hand.position - lowerArm.position).normalized;
        Vector3 desiredLowerDir = (targetWristPos - lowerArm.position);
        if (desiredLowerDir.sqrMagnitude > 1e-6f)
        {
            Quaternion lowerDelta = Quaternion.FromToRotation(currentLowerDir, desiredLowerDir.normalized);
            lowerArm.rotation = Quaternion.Slerp(lowerArm.rotation, lowerDelta * lowerArm.rotation, weight);
        }

        Quaternion desiredBoneRot = targetHandIKRot * Quaternion.Inverse(leftBoneToIKFrame);
        hand.rotation = Quaternion.Slerp(hand.rotation, desiredBoneRot, weight);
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
    /// Handles picking up a world weapon: if the same firearm is already carried (equipped or holstered),
    /// adds its bullets directly instead of replacing a slot; otherwise equips the weapon with its starting bullets.
    /// </summary>
    public void CollectWeaponPickup(string weaponName, int pickupAmmo)
    {
        int ammo = Mathf.Max(0, pickupAmmo);
        if (IsFirearm(weaponName))
        {
            if (equipped != null && equippedName == weaponName)
            {
                equippedAmmo += ammo;
                GameAudio.PlayWeaponSwap(transform.position + Vector3.up * 1.2f);
                AmmoChanged?.Invoke();
                WeaponsChanged?.Invoke();
                return;
            }

            if (holstered != null && holsteredName == weaponName)
            {
                holsteredAmmo += ammo;
                GameAudio.PlayWeaponSwap(transform.position + Vector3.up * 1.2f);
                AmmoChanged?.Invoke();
                WeaponsChanged?.Invoke();
                return;
            }
        }

        Equip(weaponName, ammo);
    }

    /// <summary>
    /// Equips a weapon by name with the default starting bullet count (50 for firearms).
    /// </summary>
    public void Equip(string weaponName)
    {
        Equip(weaponName, DefaultStartingAmmo);
    }

    /// <summary>
    /// Equips a weapon by name with a specified bullet count. Moves the currently equipped weapon to the
    /// character's back if the back slot is empty, otherwise drops the active in-hand weapon onto the ground.
    /// </summary>
    public void Equip(string weaponName, int startingAmmo)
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

        equippedAmmo = IsFirearm(weaponName) ? Mathf.Max(0, startingAmmo) : 0;
        ActivateWeaponInstance(instance, weaponName);
        AmmoChanged?.Invoke();
    }

    /// <summary>
    /// Toggles or swaps weapons (Tab). With two weapons, swaps in-hand with back-holstered.
    /// With only one weapon equipped in hand, holsters it onto the character's back.
    /// With one weapon holstered on the back, draws it back into hand.
    /// </summary>
    public void SwapWeapons()
    {
        if (equipped == null && holstered == null)
        {
            return;
        }

        if (holstered == null)
        {
            GameAudio.PlayWeaponSwap(transform.position + Vector3.up * 1.2f);
            HolsterActiveWeapon();
            return;
        }

        GameAudio.PlayWeaponSwap(transform.position + Vector3.up * 1.2f);

        GameObject oldActive = equipped;
        string oldActiveName = equippedName;
        int oldActiveAmmo = equippedAmmo;

        GameObject newActive = holstered;
        string newActiveName = holsteredName;
        int newActiveAmmo = holsteredAmmo;

        holstered = null;
        holsteredName = null;
        holsteredAmmo = 0;
        equipped = null;
        equippedName = null;
        equippedAmmo = 0;

        if (oldActive != null)
        {
            AttachToBack(oldActive, oldActiveName);
            holstered = oldActive;
            holsteredName = oldActiveName;
            holsteredAmmo = oldActiveAmmo;
        }

        equippedAmmo = newActiveAmmo;
        ActivateWeaponInstance(newActive, newActiveName);
        AmmoChanged?.Invoke();
    }

    private void HolsterActiveWeapon()
    {
        if (equipped == null)
        {
            return;
        }

        holstered = equipped;
        holsteredName = equippedName;
        holsteredAmmo = equippedAmmo;
        AttachToBack(holstered, holsteredName);

        equipped = null;
        equippedName = null;
        equippedAmmo = 0;
        holdingFirearm = false;
        holdingMelee = false;
        isSwinging = false;
        stanceWeight = 0f;
        runCarryBlend = 0f;
        recoilOffset = 0f;
        SetHolding(false, false);
        WeaponsChanged?.Invoke();
        AmmoChanged?.Invoke();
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
            ComputeFirearmCarryAxes(out _, out _, out Quaternion gunRot);
            Vector3 palmPos = GetRightPalmWorldPos(handAnchor);
            Vector3 pos = palmPos - gunRot * (currentFirearm.RightGripLocalPos * currentFirearm.DisplayScale);
            equipped.transform.SetPositionAndRotation(pos, gunRot);
        }
        else if (holdingMelee)
        {
            equipped.transform.localScale = Vector3.one;
            stanceWeight = 1f;
            Quaternion weaponRot = ComputeMeleeFrameRotation() * MeleeMeshEdgeAlign;
            Vector3 palmPos = GetRightPalmWorldPos(handAnchor);
            Vector3 pos = palmPos - weaponRot * currentMelee.RightGripLocalPos;
            equipped.transform.SetPositionAndRotation(pos, weaponRot);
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

        // spine_02 rest axes in character space: +X = down (-Y_char), +Y = back (-Z_char), +Z = right (+X_char).
        Quaternion spineInChar = (back != transform && back.name == "spine_02")
            ? Quaternion.LookRotation(Vector3.right, Vector3.back)
            : Quaternion.identity;

        bool isGun = FirearmSpecs.TryGetValue(weaponName, out FirearmSpec gunSpec);
        if (isGun)
        {
            weaponObj.transform.localScale = Vector3.one * gunSpec.DisplayScale;
            // Strap firearm diagonally across the upper back (stock up-right, barrel down-left), flat to torso.
            Vector3 barrelDir = new Vector3(-0.55f, -0.83f, 0.0f).normalized;
            Vector3 sightsOut = new Vector3(-0.83f, 0.55f, 0.0f).normalized;
            Quaternion desiredInChar = Quaternion.LookRotation(-barrelDir, sightsOut);
            Vector3 offsetInChar = new Vector3(0.02f, 0.08f, -0.195f);

            weaponObj.transform.localRotation = Quaternion.Inverse(spineInChar) * desiredInChar;
            weaponObj.transform.localPosition = Quaternion.Inverse(spineInChar) * offsetInChar;
        }
        else
        {
            weaponObj.transform.localScale = Vector3.one;
            // Strap sword/axe diagonally across the back (hilt above right shoulder, blade down-left, flat to back).
            Vector3 bladeDir = new Vector3(-0.55f, -0.83f, 0.0f).normalized;
            Quaternion desiredInChar = Quaternion.LookRotation(Vector3.back, bladeDir);
            Vector3 offsetInChar = new Vector3(0.16f, 0.22f, -0.195f);

            weaponObj.transform.localRotation = Quaternion.Inverse(spineInChar) * desiredInChar;
            weaponObj.transform.localPosition = Quaternion.Inverse(spineInChar) * offsetInChar;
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
        WeaponPickup.Create(equippedName, dropSurface, holdingFirearm ? equippedAmmo : DefaultStartingAmmo);

        Destroy(equipped);
        equipped = null;
        equippedName = null;
        equippedAmmo = 0;
        holdingFirearm = false;
        holdingMelee = false;
        isSwinging = false;
        stanceWeight = 0f;
        recoilOffset = 0f;

        SetHolding(false, false);
        WeaponsChanged?.Invoke();
        AmmoChanged?.Invoke();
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

            leftUpperArmBone = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            leftLowerArmBone = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            leftHandBone = animator.GetBoneTransform(HumanBodyBones.LeftHand);

            rightBoneGripOffset = ComputeGripOffsetInHandBone(
                rightHandBone,
                animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal),
                animator.GetBoneTransform(HumanBodyBones.RightIndexProximal),
                animator.GetBoneTransform(HumanBodyBones.RightLittleProximal),
                isRightHand: true);

            leftBoneGripOffset = ComputeGripOffsetInHandBone(
                leftHandBone,
                animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal),
                animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal),
                animator.GetBoneTransform(HumanBodyBones.LeftLittleProximal),
                isRightHand: false);

            leftBoneToIKFrame = ComputeLeftHandBoneToIKFrame(
                leftHandBone,
                animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal),
                animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal),
                animator.GetBoneTransform(HumanBodyBones.LeftLittleProximal));

            backHolsterBone = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (backHolsterBone == null)
            {
                backHolsterBone = animator.GetBoneTransform(HumanBodyBones.Spine);
            }
        }
    }

    private static Vector3 ComputeGripOffsetInHandBone(
        Transform handBone,
        Transform middleProx,
        Transform indexProx,
        Transform littleProx,
        bool isRightHand)
    {
        if (handBone == null || middleProx == null)
        {
            return isRightHand ? new Vector3(0.072f, -0.034f, 0.006f) : new Vector3(-0.072f, 0.034f, -0.006f);
        }

        Vector3 fingerLocal = middleProx.localPosition.normalized;
        Vector3 across = (indexProx != null && littleProx != null)
            ? (indexProx.localPosition - littleProx.localPosition).normalized
            : (isRightHand ? Vector3.forward : -Vector3.forward);
        across = (across - fingerLocal * Vector3.Dot(across, fingerLocal)).normalized;

        Vector3 palmLocal = isRightHand
            ? Vector3.Cross(fingerLocal, across).normalized
            : Vector3.Cross(across, fingerLocal).normalized;

        return fingerLocal * 0.072f + palmLocal * 0.034f + across * 0.006f;
    }

    private static Quaternion ComputeLeftHandBoneToIKFrame(
        Transform handBone,
        Transform middleProx,
        Transform indexProx,
        Transform littleProx)
    {
        if (handBone == null || middleProx == null)
        {
            return Quaternion.LookRotation(Vector3.left, Vector3.down);
        }

        Vector3 fingerLocal = middleProx.localPosition.normalized;
        Vector3 across = (indexProx != null && littleProx != null)
            ? (indexProx.localPosition - littleProx.localPosition).normalized
            : -Vector3.forward;
        across = (across - fingerLocal * Vector3.Dot(across, fingerLocal)).normalized;
        Vector3 backOfHandLocal = -Vector3.Cross(across, fingerLocal).normalized;

        return Quaternion.LookRotation(fingerLocal, backOfHandLocal);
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
