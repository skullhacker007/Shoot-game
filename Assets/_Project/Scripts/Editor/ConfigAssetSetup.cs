#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Generates ScriptableObject config assets in Resources/Config for zombies and weapons
/// so balancing and stats can be tuned directly in the Unity Inspector without editing code.
/// </summary>
public static class ConfigAssetSetup
{
    private const string ConfigFolder = GameConstants.ProjectConfigAssetFolder;
    private const string ZombieCatalogPath = ConfigFolder + "/ZombieCatalog.asset";
    private const string WeaponCatalogPath = ConfigFolder + "/WeaponCatalog.asset";

    [MenuItem("Tools/Generate Config Assets")]
    public static void GenerateAll()
    {
        RunGeneration(overwriteExisting: false);
    }

    [MenuItem("Tools/Reset Config Assets to Defaults")]
    public static void ResetAllToDefaults()
    {
        RunGeneration(overwriteExisting: true);
    }

    private static void RunGeneration(bool overwriteExisting)
    {
        EnsureFolder(ConfigFolder);
        GenerateZombieCatalogAsset(overwriteExisting);
        GenerateWeaponCatalogAsset(overwriteExisting);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"ConfigAssetSetup: {(overwriteExisting ? "Reset" : "Ensured")} ZombieCatalog and WeaponCatalog ScriptableObjects in {ConfigFolder}");
    }

    private static void GenerateZombieCatalogAsset(bool overwriteExisting)
    {
        ZombieCatalogSO catalog = AssetDatabase.LoadAssetAtPath<ZombieCatalogSO>(ZombieCatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<ZombieCatalogSO>();
            AssetDatabase.CreateAsset(catalog, ZombieCatalogPath);
        }

        if (catalog.archetypes == null || overwriteExisting)
        {
            catalog.archetypes = new List<ZombieArchetypeSO>();
        }
        IReadOnlyList<ZombieArchetype> defaults = ZombieCatalog.All;
        for (int i = 0; i < defaults.Count; i++)
        {
            ZombieArchetype d = defaults[i];
            string path = $"{ConfigFolder}/Zombie_{d.Id}.asset";
            ZombieArchetypeSO asset = AssetDatabase.LoadAssetAtPath<ZombieArchetypeSO>(path);
            bool isNew = asset == null;
            if (isNew)
            {
                asset = ScriptableObject.CreateInstance<ZombieArchetypeSO>();
                AssetDatabase.CreateAsset(asset, path);
            }

            if (isNew || overwriteExisting)
            {
                asset.id = d.Id;
                asset.displayName = d.DisplayName;
                asset.resourcePath = d.ResourcePath;
                asset.sourcePrefabPath = d.SourcePrefabPath;
                asset.spawnWeight = d.SpawnWeight;
                asset.maxHealth = d.MaxHealth;
                asset.moveSpeed = d.MoveSpeed;
                asset.patrolSpeed = d.PatrolSpeed;
                asset.chaseRange = d.ChaseRange;
                asset.attackRange = d.AttackRange;
                asset.attackHitRadius = d.AttackHitRadius;
                asset.attackDamagePercent = d.AttackDamagePercent;
                asset.attackCooldown = d.AttackCooldown;
                asset.colliderHeight = d.ColliderHeight;
                asset.colliderRadius = d.ColliderRadius;
                EditorUtility.SetDirty(asset);
            }
            if (!catalog.archetypes.Contains(asset))
            {
                catalog.archetypes.Add(asset);
            }
        }

        EditorUtility.SetDirty(catalog);
    }

    private static void GenerateWeaponCatalogAsset(bool overwriteExisting)
    {
        WeaponCatalogSO catalog = AssetDatabase.LoadAssetAtPath<WeaponCatalogSO>(WeaponCatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<WeaponCatalogSO>();
            AssetDatabase.CreateAsset(catalog, WeaponCatalogPath);
        }

        if (catalog.weapons == null || overwriteExisting)
        {
            catalog.weapons = new List<WeaponConfigSO>();
        }
        foreach (var kvp in WeaponCatalog.GetDefaultFirearms())
        {
            string path = $"{ConfigFolder}/Weapon_{kvp.Key}.asset";
            WeaponConfigSO asset = AssetDatabase.LoadAssetAtPath<WeaponConfigSO>(path);
            bool isNew = asset == null;
            if (isNew)
            {
                asset = ScriptableObject.CreateInstance<WeaponConfigSO>();
                AssetDatabase.CreateAsset(asset, path);
            }

            if (isNew || overwriteExisting)
            {
                FirearmSpec s = kvp.Value;
                asset.weaponName = kvp.Key;
                asset.isFirearm = true;
                asset.twoHanded = s.TwoHanded;
                asset.isPistolGrip = s.IsPistolGrip;
                asset.automatic = s.Automatic;
                asset.fireInterval = s.FireInterval;
                asset.damage = s.Damage;
                asset.pellets = s.Pellets;
                asset.spreadDegrees = s.SpreadDegrees;
                asset.magazineSize = s.MagazineSize;
                asset.reloadTime = s.ReloadTime;
                asset.defaultStartingReserve = s.DefaultStartingReserve > 0 ? s.DefaultStartingReserve : WeaponCatalog.DefaultStartingAmmo;
                asset.displayScale = s.DisplayScale;
                asset.rightPalmLocalPos = s.RightPalmLocalPos;
                asset.rightGripLocalPos = s.RightGripLocalPos;
                asset.leftGripLocalPos = s.LeftGripLocalPos;
                asset.muzzleLocalPos = s.MuzzleLocalPos;
                EditorUtility.SetDirty(asset);
            }
            if (!catalog.weapons.Contains(asset))
            {
                catalog.weapons.Add(asset);
            }
        }

        foreach (var kvp in WeaponCatalog.GetDefaultMelees())
        {
            string path = $"{ConfigFolder}/Weapon_{kvp.Key}.asset";
            WeaponConfigSO asset = AssetDatabase.LoadAssetAtPath<WeaponConfigSO>(path);
            bool isNew = asset == null;
            if (isNew)
            {
                asset = ScriptableObject.CreateInstance<WeaponConfigSO>();
                AssetDatabase.CreateAsset(asset, path);
            }

            if (isNew || overwriteExisting)
            {
                MeleeSpec m = kvp.Value;
                asset.weaponName = kvp.Key;
                asset.isFirearm = false;
                asset.twoHanded = m.TwoHanded;
                asset.damage = m.LightDamage;
                asset.heavyDamage = m.HeavyDamage;
                asset.meleeRange = m.Range;
                asset.defaultStartingReserve = 0;
                asset.rightPalmLocalPos = m.ReadyRightPalmPos;
                asset.rightGripLocalPos = m.RightGripLocalPos;
                asset.leftGripLocalPos = m.LeftGripLocalPos;
                EditorUtility.SetDirty(asset);
            }
            if (!catalog.weapons.Contains(asset))
            {
                catalog.weapons.Add(asset);
            }
        }

        EditorUtility.SetDirty(catalog);
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
#endif
