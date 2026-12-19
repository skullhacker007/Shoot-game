using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ScriptableObject defining gameplay stats for a single firearm or melee weapon.
/// </summary>
[CreateAssetMenu(menuName = "Zombie Hunter/Weapon Config", fileName = "WeaponConfig")]
public class WeaponConfigSO : ScriptableObject
{
    public string weaponName;
    public bool isFirearm = true;
    public bool twoHanded = true;
    public bool isPistolGrip;
    public bool automatic;
    public float fireInterval = 0.1f;
    public float damage = 25f;
    public float heavyDamage = 60f;
    public float meleeRange = 2.2f;
    public int pellets = 1;
    public float spreadDegrees = 1f;
    public int magazineSize = 30;
    public float reloadTime = 1.6f;
    public int defaultStartingReserve = 60;
    public float displayScale = 1f;
    public Vector3 rightPalmLocalPos;
    public Vector3 rightGripLocalPos;
    public Vector3 leftGripLocalPos;
    public Vector3 muzzleLocalPos;
}

/// <summary>
/// Runtime weapon specification structs and registry backed by WeaponCatalogSO in Resources,
/// with deterministic code defaults so the game always boots cleanly.
/// </summary>
public readonly struct FirearmSpec
{
    public readonly bool TwoHanded;
    public readonly bool IsPistolGrip;
    public readonly bool Automatic;
    public readonly float FireInterval;
    public readonly float Damage;
    public readonly int Pellets;
    public readonly float SpreadDegrees;
    public readonly int MagazineSize;
    public readonly float ReloadTime;
    public readonly int DefaultStartingReserve;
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
        int magazineSize,
        float reloadTime,
        float displayScale,
        Vector3 rightPalmLocalPos,
        Vector3 rightGripLocalPos,
        Vector3 leftGripLocalPos,
        Vector3 muzzleLocalPos,
        int defaultStartingReserve = WeaponCatalog.DefaultStartingAmmo)
    {
        TwoHanded = twoHanded;
        IsPistolGrip = isPistolGrip;
        Automatic = automatic;
        FireInterval = fireInterval;
        Damage = damage;
        Pellets = pellets;
        SpreadDegrees = spreadDegrees;
        MagazineSize = magazineSize;
        ReloadTime = reloadTime;
        DefaultStartingReserve = defaultStartingReserve;
        DisplayScale = displayScale;
        RightPalmLocalPos = rightPalmLocalPos;
        RightGripLocalPos = rightGripLocalPos;
        LeftGripLocalPos = leftGripLocalPos;
        MuzzleLocalPos = muzzleLocalPos;
    }
}

public readonly struct MeleeSpec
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

public static class WeaponCatalog
{
    public const int DefaultStartingAmmo = 50;

    private static readonly Dictionary<string, FirearmSpec> Firearms = new Dictionary<string, FirearmSpec>();
    private static readonly Dictionary<string, MeleeSpec> Melees = new Dictionary<string, MeleeSpec>();
    private static readonly List<string> AllWeaponNames = new List<string>();
    private static bool initialized;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Firearms.Clear();
        Melees.Clear();
        AllWeaponNames.Clear();
        initialized = false;
    }

    private static void EnsureInitialized()
    {
        if (initialized)
        {
            return;
        }

        initialized = true;
        WeaponCatalogSO catalog = Resources.Load<WeaponCatalogSO>(GameConstants.WeaponCatalogResourcePath);
        if (catalog != null && catalog.weapons != null && catalog.weapons.Count > 0)
        {
            Firearms.Clear();
            Melees.Clear();
            AllWeaponNames.Clear();

            for (int i = 0; i < catalog.weapons.Count; i++)
            {
                WeaponConfigSO cfg = catalog.weapons[i];
                if (cfg == null || string.IsNullOrEmpty(cfg.weaponName))
                {
                    continue;
                }

                if (cfg.isFirearm)
                {
                    Firearms[cfg.weaponName] = new FirearmSpec(
                        cfg.twoHanded, cfg.isPistolGrip, cfg.automatic, cfg.fireInterval,
                        cfg.damage, Mathf.Max(1, cfg.pellets), cfg.spreadDegrees,
                        Mathf.Max(1, cfg.magazineSize), Mathf.Max(0.2f, cfg.reloadTime),
                        cfg.displayScale, cfg.rightPalmLocalPos, cfg.rightGripLocalPos,
                        cfg.leftGripLocalPos, cfg.muzzleLocalPos,
                        Mathf.Max(0, cfg.defaultStartingReserve));
                }
                else
                {
                    Melees[cfg.weaponName] = new MeleeSpec(
                        cfg.twoHanded, cfg.damage, cfg.heavyDamage, cfg.meleeRange,
                        cfg.rightPalmLocalPos, cfg.rightGripLocalPos, cfg.leftGripLocalPos);
                }

                if (!AllWeaponNames.Contains(cfg.weaponName))
                {
                    AllWeaponNames.Add(cfg.weaponName);
                }
            }

            if (AllWeaponNames.Count == 0)
            {
                LoadDefaults();
            }
        }
        else
        {
            LoadDefaults();
        }
    }

    private static void LoadDefaults()
    {
        // All Low Poly Weapons VOL.1 meshes point barrel-forward along local -Z and sights along +Y.
        Firearms["M1911"] = new FirearmSpec(
            twoHanded: true, isPistolGrip: true, automatic: false, fireInterval: 0.20f, damage: 30f, pellets: 1, spreadDegrees: 0.7f,
            magazineSize: 12, reloadTime: 1.25f, displayScale: 1.22f,
            rightPalmLocalPos: new Vector3(0.09f, 1.38f, 0.36f),
            rightGripLocalPos: new Vector3(0f, -0.045f, 0.030f),
            leftGripLocalPos: new Vector3(0.022f, -0.045f, 0.025f),
            muzzleLocalPos: new Vector3(0f, 0.024f, -0.151f));

        Firearms["Uzi"] = new FirearmSpec(
            twoHanded: true, isPistolGrip: false, automatic: true, fireInterval: 0.075f, damage: 20f, pellets: 1, spreadDegrees: 1.6f,
            magazineSize: 32, reloadTime: 1.55f, displayScale: 1.15f,
            rightPalmLocalPos: new Vector3(0.12f, 1.36f, 0.27f),
            rightGripLocalPos: new Vector3(0f, -0.050f, 0.016f),
            leftGripLocalPos: new Vector3(0f, -0.020f, -0.105f),
            muzzleLocalPos: new Vector3(0f, 0.026f, -0.219f));

        Firearms["AK74"] = new FirearmSpec(
            twoHanded: true, isPistolGrip: false, automatic: true, fireInterval: 0.10f, damage: 26f, pellets: 1, spreadDegrees: 0.9f,
            magazineSize: 30, reloadTime: 1.85f, displayScale: 1.10f,
            rightPalmLocalPos: new Vector3(0.12f, 1.35f, 0.22f),
            rightGripLocalPos: new Vector3(0f, -0.064f, 0.072f),
            leftGripLocalPos: new Vector3(0f, -0.032f, -0.120f),
            muzzleLocalPos: new Vector3(0f, 0.025f, -0.448f));

        Firearms["M4_8"] = new FirearmSpec(
            twoHanded: true, isPistolGrip: false, automatic: true, fireInterval: 0.09f, damage: 25f, pellets: 1, spreadDegrees: 0.8f,
            magazineSize: 30, reloadTime: 1.70f, displayScale: 1.12f,
            rightPalmLocalPos: new Vector3(0.12f, 1.35f, 0.21f),
            rightGripLocalPos: new Vector3(0f, -0.042f, 0.120f),
            leftGripLocalPos: new Vector3(0f, -0.010f, -0.085f),
            muzzleLocalPos: new Vector3(0f, 0.042f, -0.338f));

        Firearms["Bennelli_M4"] = new FirearmSpec(
            twoHanded: true, isPistolGrip: false, automatic: false, fireInterval: 0.60f, damage: 18f, pellets: 5, spreadDegrees: 3.2f,
            magazineSize: 8, reloadTime: 2.10f, displayScale: 1.08f,
            rightPalmLocalPos: new Vector3(0.12f, 1.35f, 0.20f),
            rightGripLocalPos: new Vector3(0f, -0.068f, 0.175f),
            leftGripLocalPos: new Vector3(0f, -0.025f, -0.025f),
            muzzleLocalPos: new Vector3(0f, 0.022f, -0.478f));

        // MYFG-Weapon Pack Lite meshes extend blade/head along +Y and cutting edge along +X from origin.
        Melees["Sword01"] = new MeleeSpec(
            twoHanded: false, lightDamage: 35f, heavyDamage: 60f, range: 2.3f,
            readyRightPalmPos: new Vector3(0.26f, 1.02f, 0.20f),
            rightGripLocalPos: new Vector3(0f, -0.075f, 0f),
            leftGripLocalPos: Vector3.zero);

        Melees["Axe01"] = new MeleeSpec(
            twoHanded: false, lightDamage: 40f, heavyDamage: 68f, range: 2.2f,
            readyRightPalmPos: new Vector3(0.26f, 1.00f, 0.20f),
            rightGripLocalPos: new Vector3(0f, -0.135f, 0f),
            leftGripLocalPos: Vector3.zero);

        Melees["TH_Sword03"] = new MeleeSpec(
            twoHanded: true, lightDamage: 48f, heavyDamage: 78f, range: 2.7f,
            readyRightPalmPos: new Vector3(0.13f, 1.12f, 0.28f),
            rightGripLocalPos: new Vector3(0f, -0.065f, 0f),
            leftGripLocalPos: new Vector3(0f, -0.195f, 0f));

        AllWeaponNames.AddRange(new[] { "AK74", "M4_8", "Uzi", "M1911", "Bennelli_M4", "Sword01", "Axe01", "TH_Sword03" });
    }

    public static IReadOnlyList<string> PickupWeaponNames
    {
        get { EnsureInitialized(); return AllWeaponNames; }
    }

    public static bool TryGetFirearm(string weaponName, out FirearmSpec spec)
    {
        EnsureInitialized();
        if (string.IsNullOrEmpty(weaponName))
        {
            spec = default;
            return false;
        }
        return Firearms.TryGetValue(weaponName, out spec);
    }

    public static bool TryGetMelee(string weaponName, out MeleeSpec spec)
    {
        EnsureInitialized();
        if (string.IsNullOrEmpty(weaponName))
        {
            spec = default;
            return false;
        }
        return Melees.TryGetValue(weaponName, out spec);
    }

    public static bool IsFirearm(string weaponName)
    {
        EnsureInitialized();
        return !string.IsNullOrEmpty(weaponName) && Firearms.ContainsKey(weaponName);
    }

    public static int GetStartingAmmo(string weaponName)
    {
        return TryGetFirearm(weaponName, out FirearmSpec spec) && spec.DefaultStartingReserve > 0
            ? spec.DefaultStartingReserve
            : (IsFirearm(weaponName) ? DefaultStartingAmmo : 0);
    }

    public static float GetDisplayScale(string weaponName)
    {
        return TryGetFirearm(weaponName, out FirearmSpec spec) ? spec.DisplayScale : 1f;
    }

    public static IReadOnlyDictionary<string, FirearmSpec> GetDefaultFirearms()
    {
        EnsureInitialized();
        return Firearms;
    }

    public static IReadOnlyDictionary<string, MeleeSpec> GetDefaultMelees()
    {
        EnsureInitialized();
        return Melees;
    }
}
