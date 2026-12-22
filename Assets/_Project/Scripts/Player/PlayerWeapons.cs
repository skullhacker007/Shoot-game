using System.Collections.Generic;
using Conquerror.Interaction;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Manages dual-slot weapons (active in-hand + holstered on back), magazine & reserve ammo with
/// manual/auto reload (R), empty-click audio, combat input via GameInput, and delegated IK poses.
/// </summary>
[DefaultExecutionOrder(25)]
[RequireComponent(typeof(Interactor))]
public class PlayerWeapons : MonoBehaviour
{
    public const int DefaultStartingAmmo = WeaponCatalog.DefaultStartingAmmo;

    private static readonly RaycastHit[] AimHitBuffer = new RaycastHit[32];
    private static readonly Collider[] MeleeOverlapBuffer = new Collider[32];
    private static readonly int HoldingHash = Animator.StringToHash("Holding");
    private static readonly int HoldingTwoHandedHash = Animator.StringToHash("HoldingTwoHanded");

    [Tooltip("How fast the arms blend into weapon stance.")]
    [SerializeField] private float aimBlendSpeed = 14f;

    private readonly List<string> collectedItems = new List<string>();
    private readonly HashSet<Health> meleeHitSet = new HashSet<Health>();
    private readonly PlayerWeaponIK weaponIK = new PlayerWeaponIK();

    private Interactor interactor;
    private Animator animator;
    private HumanController humanController;
    private Camera cachedCam;
    private ThirdPersonCamera zoomCamera;
    private ShootingCrosshairUI crosshairUI;

    private GameObject equipped;
    private string equippedName;
    private int equippedMagAmmo;
    private int equippedReserveAmmo;
    private GameObject holstered;
    private string holsteredName;
    private int holsteredMagAmmo;
    private int holsteredReserveAmmo;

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

    private bool isReloading;
    private float reloadTimer;
    private float reloadDuration;

    private bool isSwinging;
    private bool isHeavyAttack;
    private float swingElapsed;
    private float swingDuration;
    private bool swingHitApplied;
    private bool disabledOnDeath;

    public static float GetDisplayScale(string weaponName) => WeaponCatalog.GetDisplayScale(weaponName);
    public static bool IsFirearm(string weaponName) => WeaponCatalog.IsFirearm(weaponName);

    public GameObject Equipped => equipped;
    public GameObject Holstered => holstered;
    public string EquippedName => equipped != null ? equippedName ?? string.Empty : string.Empty;
    public string HolsteredName => holstered != null ? holsteredName ?? string.Empty : string.Empty;
    public bool IsHoldingFirearm => equipped != null && holdingFirearm && !isStowedForSwim;
    public bool IsStowedForSwim => isStowedForSwim;
    public bool IsReloading => isReloading;
    public float ReloadProgress => isReloading && reloadDuration > 0f ? Mathf.Clamp01(1f - reloadTimer / reloadDuration) : 0f;

    public int EquippedMagAmmo => equipped != null && holdingFirearm ? equippedMagAmmo : 0;
    public int EquippedReserveAmmo => equipped != null && holdingFirearm ? equippedReserveAmmo : 0;
    public int EquippedAmmo => equipped != null && holdingFirearm ? (equippedMagAmmo + equippedReserveAmmo) : 0;
    public int HolsteredAmmo => holstered != null && IsFirearm(holsteredName) ? (holsteredMagAmmo + holsteredReserveAmmo) : 0;
    public int CurrentBulletCount => equipped != null && holdingFirearm ? EquippedAmmo : HolsteredAmmo;
    public bool HasAnyFirearm => (equipped != null && holdingFirearm) || (holstered != null && IsFirearm(holsteredName));

    public event System.Action WeaponsChanged;
    public event System.Action AmmoChanged;
    public event System.Action<bool, bool> MeleeEnemyHit;
    public event System.Action<Vector3, Vector3, string, float, int, float> ShotFired;
    public event System.Action<bool> MeleeSwung;

    public IReadOnlyList<string> CollectedItems => collectedItems;

    private void Awake()
    {
        interactor = GetComponent<Interactor>();
        animator = GetComponent<Animator>();
        humanController = GetComponent<HumanController>();
        weaponIK.Initialize(transform, animator, humanController);
    }

    private void OnDisable()
    {
        if (interactor != null) interactor.ItemPickedUp -= OnItemPickedUp;
        isSwinging = false;
        CancelReload();
        if (equipped != null) equipped.SetActive(false);
    }

    private void OnEnable()
    {
        if (interactor == null) interactor = GetComponent<Interactor>();
        if (interactor != null) interactor.ItemPickedUp += OnItemPickedUp;
        if (!disabledOnDeath && equipped != null) equipped.SetActive(true);
    }

    /// <summary>Disables and hides all carried weapons (active and holstered) on death.</summary>
    public void DisableAllWeapons()
    {
        disabledOnDeath = true;
        isSwinging = false;
        CancelReload();
        holdingFirearm = false;
        holdingMelee = false;
        stanceWeight = 0f;
        runCarryBlend = 0f;
        recoilOffset = 0f;
        currentAimPitch = 0f;
        SetHolding(false, false);

        if (equipped != null)
        {
            equipped.SetActive(false);
        }
        if (holstered != null)
        {
            holstered.SetActive(false);
        }

        WeaponsChanged?.Invoke();
        AmmoChanged?.Invoke();
        enabled = false;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        bool swimming = humanController != null && humanController.IsSwimming;
        UpdateSwimStowState(swimming);

        float targetWeight = !swimming && ((equipped != null && (holdingFirearm || holdingMelee)) || isSwinging) ? 1f : 0f;
        stanceWeight = Mathf.MoveTowards(stanceWeight, targetWeight, aimBlendSpeed * dt);
        recoilOffset = Mathf.MoveTowards(recoilOffset, 0f, 0.35f * dt);

        UpdateAimPitch(dt);
        UpdateRunCarryBlend(dt);
        UpdateReload(dt);

        if (!swimming && Cursor.lockState == CursorLockMode.Locked)
        {
            if (GameInput.SwapWeaponPressed) SwapWeapons();
            if (GameInput.DropWeaponPressed) Drop();
            if (GameInput.ReloadPressed && holdingFirearm && !isReloading) TryStartReload();
        }

        UpdateSwing(dt);
        if (!swimming) HandleCombatInput();
    }

    private Camera GetMainCamera()
    {
        if (cachedCam == null || !cachedCam.isActiveAndEnabled)
        {
            cachedCam = Camera.main;
            zoomCamera = cachedCam != null ? cachedCam.GetComponent<ThirdPersonCamera>() : null;
        }
        return cachedCam;
    }

    private void UpdateSwimStowState(bool swimming)
    {
        if (swimming && !isStowedForSwim)
        {
            isStowedForSwim = true;
            isSwinging = false;
            CancelReload();
            if (equipped != null)
            {
                weaponIK.AttachToBack(equipped, equippedName);
                SetHolding(false, false);
            }
            WeaponsChanged?.Invoke();
        }
        else if (!swimming && isStowedForSwim)
        {
            isStowedForSwim = false;
            if (equipped != null) ActivateWeaponInstance(equipped, equippedName);
            else WeaponsChanged?.Invoke();
        }
    }

    private void UpdateRunCarryBlend(float dt)
    {
        if (!holdingFirearm || isStowedForSwim || (humanController != null && humanController.IsProne))
        {
            runCarryBlend = Mathf.MoveTowards(runCarryBlend, 0f, 12f * dt);
            return;
        }

        float speed = humanController != null ? humanController.CurrentSpeed : 0f;
        bool sprinting = humanController != null && humanController.IsSprinting;
        bool recentlyFired = Time.time <= lastFireTime + 0.45f || isSwinging || isReloading;

        float targetBlend = 0f;
        if (!recentlyFired && speed > 1.85f)
        {
            targetBlend = sprinting ? 1f : Mathf.InverseLerp(1.85f, 4.0f, speed) * 0.65f;
        }

        float rate = recentlyFired ? 22f : 8.5f;
        runCarryBlend = Mathf.MoveTowards(runCarryBlend, targetBlend, rate * dt);
    }

    private void UpdateAimPitch(float dt)
    {
        Camera cam = GetMainCamera();
        if (!holdingFirearm || cam == null)
        {
            currentAimPitch = Mathf.MoveTowards(currentAimPitch, 0f, 180f * dt);
            return;
        }

        float camPitch = cam.transform.eulerAngles.x;
        if (camPitch > 180f) camPitch -= 360f;
        currentAimPitch = Mathf.Clamp(camPitch, -35f, 40f);
    }

    private void TryStartReload()
    {
        if (!holdingFirearm || equipped == null || isReloading) return;
        if (equippedMagAmmo >= currentFirearm.MagazineSize || equippedReserveAmmo <= 0) return;

        isReloading = true;
        reloadDuration = currentFirearm.ReloadTime;
        reloadTimer = reloadDuration;
        GameAudio.PlayReload(transform.position + Vector3.up * 1.2f);
        AmmoChanged?.Invoke();
    }

    private void CancelReload()
    {
        if (!isReloading) return;
        isReloading = false;
        reloadTimer = 0f;
        AmmoChanged?.Invoke();
    }

    private void UpdateReload(float dt)
    {
        if (!isReloading) return;

        reloadTimer -= dt;
        if (reloadTimer > 0f) return;

        isReloading = false;
        reloadTimer = 0f;
        int needed = Mathf.Max(0, currentFirearm.MagazineSize - equippedMagAmmo);
        int taken = Mathf.Min(needed, equippedReserveAmmo);
        equippedMagAmmo += taken;
        equippedReserveAmmo -= taken;
        AmmoChanged?.Invoke();
    }

    private void HandleCombatInput()
    {
        // Properly guard ALL combat input when cursor is unlocked (fixes missing parentheses bug).
        if (Cursor.lockState != CursorLockMode.Locked)
        {
            return;
        }

        if (holdingFirearm && equipped != null)
        {
            bool wantsFire = currentFirearm.Automatic ? GameInput.FireHeld : GameInput.FirePressed;

            if (wantsFire && Time.time >= nextFireTime && !isSwinging)
            {
                if (isReloading)
                {
                    return;
                }

                if (equippedMagAmmo > 0)
                {
                    nextFireTime = Time.time + currentFirearm.FireInterval;
                    Fire();
                }
                else if (equippedReserveAmmo > 0)
                {
                    TryStartReload();
                }
                else
                {
                    nextFireTime = Time.time + 0.30f;
                    GameAudio.PlayEmptyClick(transform.position + Vector3.up * 1.25f);
                }
            }

            if (GameInput.HeavyAttackPressed && !isSwinging)
            {
                CancelReload();
                StartAttackSwing(heavy: true, duration: 0.28f);
            }

            return;
        }

        if (humanController != null && humanController.IsProne && !holdingFirearm) return;

        if (!isSwinging)
        {
            if (GameInput.FirePressed) StartAttackSwing(heavy: false, duration: 0.28f);
            else if (GameInput.HeavyAttackPressed) StartAttackSwing(heavy: true, duration: 0.36f);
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
        MeleeSwung?.Invoke(heavy);
    }

    private void UpdateSwing(float dt)
    {
        if (!isSwinging) return;

        swingElapsed += dt;
        float t = Mathf.Clamp01(swingElapsed / swingDuration);
        if (!swingHitApplied && t >= 0.42f)
        {
            swingHitApplied = true;
            ApplyMeleeHit();
        }

        if (t >= 1f) isSwinging = false;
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
        int hitCount = Physics.OverlapSphereNonAlloc(
            origin + transform.forward * (range * 0.45f),
            range * 0.75f,
            MeleeOverlapBuffer,
            GameLayers.MeleeHitMask,
            QueryTriggerInteraction.Ignore);

        meleeHitSet.Clear();
        for (int i = 0; i < hitCount; i++)
        {
            Collider col = MeleeOverlapBuffer[i];
            if (col == null || col.transform.IsChildOf(transform)) continue;

            Health targetHealth = col.GetComponentInParent<Health>();
            if (targetHealth == null || targetHealth.IsDead || meleeHitSet.Contains(targetHealth)) continue;

            Vector3 toTarget = targetHealth.transform.position - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;
            if (dist > range) continue;
            if (dist > 0.01f && Vector3.Dot(transform.forward, toTarget / dist) < minDot) continue;

            // Block melee strikes through solid walls/doors.
            Vector3 targetCenter = col.bounds.center;
            Vector3 losDir = targetCenter - origin;
            float losDist = losDir.magnitude;
            if (losDist > 0.05f && Physics.Raycast(origin, losDir / losDist, losDist, GameLayers.EnvironmentMask, QueryTriggerInteraction.Ignore))
            {
                continue;
            }

            meleeHitSet.Add(targetHealth);
            targetHealth.TakeDamage(damage, transform.forward, false);
            bool killed = targetHealth.IsDead;
            MeleeEnemyHit?.Invoke(killed, false);
            GameAudio.PlayHitmarker(killed, false);
            GameAudio.PlayMeleeHit(isHeavyAttack, targetHealth.transform.position + Vector3.up * 1.1f);
        }
    }

    public Vector3 GetAimTargetPoint(out bool aimingAtEnemy)
    {
        aimingAtEnemy = false;
        Camera cam = GetMainCamera();
        if (cam == null)
        {
            return transform.position + Vector3.up * 1.35f + transform.forward * 60f;
        }

        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        int hitCount = Physics.RaycastNonAlloc(ray, AimHitBuffer, 150f, GameLayers.CombatHitMask, QueryTriggerInteraction.Ignore);
        float closestDist = float.MaxValue;
        RaycastHit? bestHit = null;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = AimHitBuffer[i];
            if (hit.transform.IsChildOf(transform)) continue;
            if (Vector3.Dot(hit.point - transform.position, ray.direction) < -0.15f) continue;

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
        Camera cam = GetMainCamera();
        if (cam == null) return;

        Vector3 camForward = cam.transform.forward;
        camForward.y = 0f;
        if (camForward.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(camForward.normalized);
        }
    }

    private void Fire()
    {
        if (equippedMagAmmo <= 0) return;

        equippedMagAmmo = Mathf.Max(0, equippedMagAmmo - 1);
        AmmoChanged?.Invoke();

        FaceCameraDirection();
        lastFireTime = Time.time;
        runCarryBlend = 0f;

        Vector3 muzzlePos = equipped.transform.TransformPoint(currentFirearm.MuzzleLocalPos);
        Vector3 chestPos = transform.position + Vector3.up * 1.32f;
        Vector3 toMuzzle = muzzlePos - chestPos;
        float muzzleDist = toMuzzle.magnitude;
        if (muzzleDist > 0.05f && Physics.Raycast(chestPos, toMuzzle / muzzleDist, out RaycastHit muzzleObstruct, muzzleDist, GameLayers.CombatHitMask, QueryTriggerInteraction.Ignore) && !muzzleObstruct.transform.IsChildOf(transform))
        {
            muzzlePos = chestPos + (toMuzzle / muzzleDist) * Mathf.Max(0.05f, muzzleObstruct.distance - 0.04f);
        }

        Vector3 targetPoint = GetAimTargetPoint(out _);
        Vector3 aimForward = targetPoint - muzzlePos;
        if (aimForward.sqrMagnitude < 0.01f || Vector3.Dot(aimForward.normalized, transform.forward) < 0.1f)
        {
            aimForward = Quaternion.AngleAxis(currentAimPitch, transform.right) * transform.forward;
        }
        else
        {
            aimForward.Normalize();
        }

        Bullet.SpawnMuzzleFlash(muzzlePos, aimForward);
        GameAudio.PlayGunshot(equippedName, muzzlePos);

        float spread = currentFirearm.SpreadDegrees * GetAccuracyScale();
        for (int i = 0; i < currentFirearm.Pellets; i++)
        {
            Vector3 shotDirection = ApplySpread(aimForward, spread);
            Bullet.Spawn(muzzlePos, shotDirection, transform, currentFirearm.Damage);
        }
        ShotFired?.Invoke(muzzlePos, aimForward, equippedName, currentFirearm.Damage, currentFirearm.Pellets, spread);

        if (crosshairUI == null) crosshairUI = ShootingCrosshairUI.ActiveInstance;
        if (crosshairUI != null) crosshairUI.TriggerPulse();

        recoilOffset = Mathf.Min(recoilOffset + 0.035f, 0.06f);
        if (equippedMagAmmo == 0 && equippedReserveAmmo > 0)
        {
            TryStartReload();
        }
    }

    private float GetAccuracyScale()
    {
        GetMainCamera();
        return zoomCamera != null && zoomCamera.IsZoomed ? 0.35f : 1f;
    }

    private static Vector3 ApplySpread(Vector3 forward, float spreadDegrees)
    {
        if (spreadDegrees <= 0.01f) return forward;
        Vector2 randomCone = Random.insideUnitCircle * spreadDegrees;
        return (Quaternion.LookRotation(forward) * Quaternion.Euler(randomCone.y, randomCone.x, 0f)) * Vector3.forward;
    }

    private float GetReloadDropAmount()
    {
        if (!isReloading || reloadDuration <= 0.001f) return 0f;
        return Mathf.Sin(ReloadProgress * Mathf.PI);
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (layerIndex != 0 || animator == null || isStowedForSwim || stanceWeight <= 0.001f) return;

        if (holdingFirearm && equipped != null)
        {
            weaponIK.ApplyFirearmIK(
                currentFirearm, stanceWeight, currentAimPitch, runCarryBlend, recoilOffset,
                isSwinging, swingElapsed, swingDuration, GetReloadDropAmount());
        }
        else if (holdingMelee && equipped != null)
        {
            weaponIK.ApplyMeleeIK(currentMelee, stanceWeight, isSwinging, isHeavyAttack, swingElapsed, swingDuration);
        }
        else if (isSwinging)
        {
            weaponIK.ApplyUnarmedPunchIK(isHeavyAttack, swingElapsed, swingDuration);
        }
    }

    private void LateUpdate()
    {
        if (equipped == null || isStowedForSwim) return;

        if (holdingFirearm)
        {
            weaponIK.ApplyFirearmLateUpdate(
                equipped.transform, currentFirearm, stanceWeight, currentAimPitch, runCarryBlend, recoilOffset,
                isSwinging, swingElapsed, swingDuration, GetReloadDropAmount());
        }
        else if (holdingMelee)
        {
            weaponIK.ApplyMeleeLateUpdate(
                equipped.transform, currentMelee, stanceWeight, isSwinging, isHeavyAttack, swingElapsed, swingDuration);
        }
    }

    private void OnItemPickedUp(string itemId, Pickup pickup)
    {
        if (string.IsNullOrEmpty(itemId)) return;

        GameObject weaponPrefab = WeaponPickup.GetWeaponPrefab(itemId);
        if (weaponPrefab != null)
        {
            // Bug fix: route through CollectWeaponPickup so owning the gun adds ammo instead of dropping it.
            CollectWeaponPickup(itemId, WeaponCatalog.GetStartingAmmo(itemId));
            return;
        }

        collectedItems.Add(itemId);
    }

    public void CollectWeaponPickup(string weaponName, int pickupAmmo)
    {
        int ammo = Mathf.Max(0, pickupAmmo);
        if (IsFirearm(weaponName))
        {
            if (equipped != null && equippedName == weaponName)
            {
                equippedReserveAmmo += ammo;
                GameAudio.PlayWeaponSwap(transform.position + Vector3.up * 1.2f);
                AmmoChanged?.Invoke();
                WeaponsChanged?.Invoke();
                return;
            }

            if (holstered != null && holsteredName == weaponName)
            {
                holsteredReserveAmmo += ammo;
                GameAudio.PlayWeaponSwap(transform.position + Vector3.up * 1.2f);
                AmmoChanged?.Invoke();
                WeaponsChanged?.Invoke();
                return;
            }
        }
        else
        {
            // Ignore duplicate melee pickups already carried.
            if ((equipped != null && equippedName == weaponName) || (holstered != null && holsteredName == weaponName))
            {
                return;
            }
        }

        Equip(weaponName, ammo);
    }

    public void Equip(string weaponName)
    {
        Equip(weaponName, WeaponCatalog.GetStartingAmmo(weaponName));
    }

    public void Equip(string weaponName, int startingAmmo)
    {
        GameObject prefab = WeaponPickup.GetWeaponPrefab(weaponName);
        if (prefab == null)
        {
            Debug.LogError($"PlayerWeapons: could not load '{WeaponPickup.ResourceFolder}{weaponName}' from Resources.");
            return;
        }

        CancelReload();
        if (equipped != null)
        {
            if (holstered == null) HolsterActiveWeapon(notify: false);
            else Drop();
        }

        Transform parent = weaponIK.GetHandAnchor();
        GameObject instance = Instantiate(prefab, parent);
        instance.name = weaponName;
        DisableShadows(instance);

        if (WeaponCatalog.TryGetFirearm(weaponName, out FirearmSpec spec))
        {
            int total = Mathf.Max(0, startingAmmo);
            equippedMagAmmo = Mathf.Min(spec.MagazineSize, total);
            equippedReserveAmmo = Mathf.Max(0, total - equippedMagAmmo);
        }
        else
        {
            equippedMagAmmo = 0;
            equippedReserveAmmo = 0;
        }

        if (isStowedForSwim)
        {
            equipped = instance;
            equippedName = weaponName;
            weaponIK.AttachToBack(equipped, equippedName);
            holdingFirearm = WeaponCatalog.TryGetFirearm(weaponName, out currentFirearm);
            holdingMelee = !holdingFirearm && WeaponCatalog.TryGetMelee(weaponName, out currentMelee);
            SetHolding(false, false);
            WeaponsChanged?.Invoke();
        }
        else
        {
            ActivateWeaponInstance(instance, weaponName);
        }
        AmmoChanged?.Invoke();
    }

    public void SwapWeapons()
    {
        if (equipped == null && holstered == null) return;
        CancelReload();

        if (holstered == null)
        {
            GameAudio.PlayWeaponSwap(transform.position + Vector3.up * 1.2f);
            HolsterActiveWeapon();
            return;
        }

        GameAudio.PlayWeaponSwap(transform.position + Vector3.up * 1.2f);

        GameObject oldActive = equipped;
        string oldActiveName = equippedName;
        int oldActiveMag = equippedMagAmmo;
        int oldActiveReserve = equippedReserveAmmo;

        GameObject newActive = holstered;
        string newActiveName = holsteredName;
        int newActiveMag = holsteredMagAmmo;
        int newActiveReserve = holsteredReserveAmmo;

        holstered = null; holsteredName = null; holsteredMagAmmo = 0; holsteredReserveAmmo = 0;
        equipped = null; equippedName = null; equippedMagAmmo = 0; equippedReserveAmmo = 0;

        if (oldActive != null)
        {
            weaponIK.AttachToBack(oldActive, oldActiveName);
            holstered = oldActive;
            holsteredName = oldActiveName;
            holsteredMagAmmo = oldActiveMag;
            holsteredReserveAmmo = oldActiveReserve;
        }

        equippedMagAmmo = newActiveMag;
        equippedReserveAmmo = newActiveReserve;
        ActivateWeaponInstance(newActive, newActiveName);
        AmmoChanged?.Invoke();
    }

    private void HolsterActiveWeapon(bool notify = true)
    {
        if (equipped == null) return;
        CancelReload();

        holstered = equipped;
        holsteredName = equippedName;
        holsteredMagAmmo = equippedMagAmmo;
        holsteredReserveAmmo = equippedReserveAmmo;
        weaponIK.AttachToBack(holstered, holsteredName);

        equipped = null; equippedName = null; equippedMagAmmo = 0; equippedReserveAmmo = 0;
        holdingFirearm = false; holdingMelee = false; isSwinging = false;
        stanceWeight = 0f; runCarryBlend = 0f; recoilOffset = 0f;
        SetHolding(false, false);
        if (notify)
        {
            WeaponsChanged?.Invoke();
            AmmoChanged?.Invoke();
        }
    }

    private void ActivateWeaponInstance(GameObject weaponObj, string weaponName)
    {
        Transform handAnchor = weaponIK.GetHandAnchor();
        weaponObj.transform.SetParent(handAnchor, false);

        equipped = weaponObj;
        equippedName = weaponName;
        holdingFirearm = WeaponCatalog.TryGetFirearm(weaponName, out currentFirearm);
        holdingMelee = !holdingFirearm && WeaponCatalog.TryGetMelee(weaponName, out currentMelee);
        isSwinging = false;

        if (holdingFirearm)
        {
            equipped.transform.localScale = Vector3.one * currentFirearm.DisplayScale;
            stanceWeight = 1f;
            weaponIK.ComputeFirearmCarryAxes(currentFirearm, currentAimPitch, runCarryBlend, recoilOffset, false, 0f, 0f, 0f, out _, out _, out Quaternion gunRot);
            Vector3 palmPos = weaponIK.GetRightPalmWorldPos(handAnchor);
            Vector3 pos = palmPos - gunRot * (currentFirearm.RightGripLocalPos * currentFirearm.DisplayScale);
            equipped.transform.SetPositionAndRotation(pos, gunRot);
        }
        else if (holdingMelee)
        {
            equipped.transform.localScale = Vector3.one;
            stanceWeight = 1f;
            Quaternion weaponRot = weaponIK.ComputeMeleeFrameRotation(currentMelee, false, false, 0f, 0f) * PlayerWeaponIK.MeleeMeshEdgeAlign;
            Vector3 palmPos = weaponIK.GetRightPalmWorldPos(handAnchor);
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

    public void Drop()
    {
        if (equipped == null) return;
        CancelReload();

        Vector3 dropOrigin = transform.position + Vector3.up * 0.6f;
        float dropDist = 1.15f;
        if (Physics.Raycast(dropOrigin, transform.forward, out RaycastHit wallHit, dropDist, GameLayers.EnvironmentMask, QueryTriggerInteraction.Ignore))
        {
            dropDist = Mathf.Max(0.25f, wallHit.distance - 0.25f);
        }
        Vector3 dropProbe = dropOrigin + transform.forward * dropDist;
        Vector3 dropSurface = FloodedGroundsBackground.SampleSurfaceBelow(dropProbe);
        // Bug fix: melee weapons drop with 0 ammo instead of DefaultStartingAmmo.
        int dropAmmo = holdingFirearm ? (equippedMagAmmo + equippedReserveAmmo) : 0;
        if (WeaponPickup.Create(equippedName, dropSurface, dropAmmo) == null)
        {
            return;
        }

        Destroy(equipped);
        equipped = null; equippedName = null; equippedMagAmmo = 0; equippedReserveAmmo = 0;
        holdingFirearm = false; holdingMelee = false; isSwinging = false;
        stanceWeight = 0f; runCarryBlend = 0f; currentAimPitch = 0f; recoilOffset = 0f;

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
}
