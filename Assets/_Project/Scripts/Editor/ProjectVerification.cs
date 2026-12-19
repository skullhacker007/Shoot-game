#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Automated batchmode verification suite validating config generation, core math/pooling helpers,
/// layer setup, health events, and scene references after refactoring.
/// </summary>
public static class ProjectVerification
{
    public static void RunAll()
    {
        try
        {
            ConfigAssetSetup.GenerateAll();
            VerifyScenePaths();
            VerifyLayers();
            VerifyCatalogs();
            VerifySpatialGrid();
            VerifyHealthEvents();
            VerifyGameSettings();
            Debug.Log("PROJECT_VERIFICATION_PASS: All checks succeeded.");
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogError("PROJECT_VERIFICATION_FAIL: " + ex);
            EditorApplication.Exit(1);
        }
    }

    private static void VerifyScenePaths()
    {
        string[] scenes =
        {
            GameConstants.LoaderScenePath,
            GameConstants.SampleScenePath,
            GameConstants.FloodedGroundsScenePath,
        };
        foreach (string s in scenes)
        {
            if (!File.Exists(s))
                throw new InvalidOperationException($"Missing scene file: {s}");
        }
    }

    private static void VerifyLayers()
    {
        if (GameLayers.PlayerLayer < 0) throw new InvalidOperationException("Player layer missing from TagManager.");
        if (GameLayers.ZombieLayer < 0) throw new InvalidOperationException("Zombie layer missing from TagManager.");
        if (GameLayers.PickupLayer < 0) throw new InvalidOperationException("Pickup layer missing from TagManager.");
        if (GameLayers.VehicleLayer < 0) throw new InvalidOperationException("Vehicle layer missing from TagManager.");
        if (GameLayers.EnvironmentLayer < 0) throw new InvalidOperationException("Environment layer missing from TagManager.");

        if ((GameLayers.EnvironmentMask & (1 << GameLayers.PlayerLayer)) != 0)
            throw new InvalidOperationException("EnvironmentMask should exclude Player layer.");
        if ((GameLayers.EnvironmentMask & (1 << GameLayers.ZombieLayer)) != 0)
            throw new InvalidOperationException("EnvironmentMask should exclude Zombie layer.");
        if ((GameLayers.EnvironmentMask & (1 << GameLayers.PickupLayer)) != 0)
            throw new InvalidOperationException("EnvironmentMask should exclude Pickup layer.");
        if ((GameLayers.CombatHitMask & (1 << GameLayers.ZombieLayer)) == 0)
            throw new InvalidOperationException("CombatHitMask must include Zombie layer.");
    }

    private static void VerifyCatalogs()
    {
        if (ZombieCatalog.All.Count < 4)
            throw new InvalidOperationException("Expected at least 4 zombie archetypes.");
        if (WeaponCatalog.PickupWeaponNames.Count < 8)
            throw new InvalidOperationException("Expected at least 8 weapons.");
        if (!WeaponCatalog.TryGetFirearm("AK74", out FirearmSpec ak) || ak.MagazineSize <= 0 || ak.ReloadTime <= 0f)
            throw new InvalidOperationException("AK74 firearm spec invalid.");
        if (!WeaponCatalog.TryGetMelee("Sword01", out _))
            throw new InvalidOperationException("Sword01 melee spec missing.");
    }

    private static void VerifySpatialGrid()
    {
        var grid = new ZombieSpatialGrid(3.5f);
        grid.Clear();
        Vector3 sep = grid.ComputeSeparation(null, Vector3.zero, 2.5f);
        if (sep != Vector3.zero)
            throw new InvalidOperationException("Empty spatial grid returned non-zero separation.");
    }

    private static void VerifyHealthEvents()
    {
        GameObject go = new GameObject("TempHealthTest");
        try
        {
            Health h = go.AddComponent<Health>();
            int changedCount = 0;
            int damagedCount = 0;
            h.HealthChanged += (_, __) => changedCount++;
            h.Damaged += (_, __, ___) => damagedCount++;

            h.Configure(100f, false, false);
            h.TakeDamage(40f, Vector3.forward, isHeadshot: true);
            if (!Mathf.Approximately(h.CurrentHealth, 60f) || !h.LastHitWasHeadshot)
                throw new InvalidOperationException("Health damage/headshot state mismatch.");
            if (damagedCount != 1 || changedCount < 2)
                throw new InvalidOperationException("Health events did not fire as expected.");

            h.ResetForPool(120f);
            if (!Mathf.Approximately(h.CurrentHealth, 120f) || h.LastHitWasHeadshot)
                throw new InvalidOperationException("Health.ResetForPool did not reset properly.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    private static void VerifyGameSettings()
    {
        float origSens = GameSettings.MouseSensitivity;
        float origVol = GameSettings.MasterVolume;
        try
        {
            GameSettings.MouseSensitivity = 999f;
            if (GameSettings.MouseSensitivity > GameSettings.MaxSensitivity + 0.001f)
                throw new InvalidOperationException("MouseSensitivity failed to clamp.");

            GameSettings.MasterVolume = -5f;
            if (GameSettings.MasterVolume < 0f)
                throw new InvalidOperationException("MasterVolume failed to clamp.");
        }
        finally
        {
            GameSettings.MouseSensitivity = origSens;
            GameSettings.MasterVolume = origVol;
            GameSettings.Save();
        }
    }
}
#endif
