using UnityEngine;

/// <summary>
/// Centralized scene names, resource paths, and gameplay constants to eliminate scattered magic strings.
/// </summary>
public static class GameConstants
{
    public const string LoaderSceneName = "LoaderScene";
    public const string LoaderScenePath = "Assets/_Project/Scenes/LoaderScene.unity";
    public const string SampleSceneName = "SampleScene";
    public const string SampleScenePath = "Assets/_Project/Scenes/SampleScene.unity";
    public const string FloodedGroundsSceneName = "Scene_A";
    public const string FloodedGroundsScenePath = "Assets/Flooded_Grounds/Scenes/Scene_A.unity";

    public const string PlayerPrefabResourcePath = "Characters/Adventure_Male";
    public const string FallbackPlayerPrefabResourcePath = "Characters/Human_BasicMotionsDummy_M";
    public const string WeaponsResourceFolder = "Weapons/";
    public const string SyringeResourcePath = "Items/Syringe_With_Water";
    public const string MotorcycleResourcePath = "Vehicles/P_RSG_Bike_B_Clean_URP";
    public const string ZombieCatalogResourcePath = "Config/ZombieCatalog";
    public const string WeaponCatalogResourcePath = "Config/WeaponCatalog";
    public const string DefaultWeaponName = "AK74";

    public const string DisplayFontResourcePath = "Fonts & Materials/Oswald Bold SDF";
    public const string BodyFontResourcePath = "Fonts & Materials/Roboto-Bold SDF";
    public const string PosterResourcePath = "UI/ZombieHunterPoster";
    public const string BackdropResourcePath = "UI/ZombieHunterBackdrop";
    public const string CompanyLogoResourcePath = "UI/DotPhoenixLogo";
    public const string ProjectConfigAssetFolder = "Assets/_Project/Resources/Config";
}

/// <summary>
/// Cached physics layer indices and LayerMasks aligned with ProjectSettings/TagManager.asset.
/// </summary>
public static class GameLayers
{
    public const string PlayerLayerName = "Player";
    public const string ZombieLayerName = "Zombie";
    public const string PickupLayerName = "Pickup";
    public const string VehicleLayerName = "Vehicle";
    public const string EnvironmentLayerName = "Environment";

    private static bool initialized;
    private static int playerLayer = -1;
    private static int zombieLayer = -1;
    private static int pickupLayer = -1;
    private static int vehicleLayer = -1;
    private static int environmentLayer = -1;

    private static int environmentMask = ~0;
    private static int solidWorldMask = ~0;
    private static int combatHitMask = ~0;
    private static int meleeHitMask = ~0;
    private static int cameraCollisionMask = ~0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        initialized = false;
    }

    private static void EnsureInitialized()
    {
        if (initialized)
        {
            return;
        }

        initialized = true;
        playerLayer = LayerMask.NameToLayer(PlayerLayerName);
        zombieLayer = LayerMask.NameToLayer(ZombieLayerName);
        pickupLayer = LayerMask.NameToLayer(PickupLayerName);
        vehicleLayer = LayerMask.NameToLayer(VehicleLayerName);
        environmentLayer = LayerMask.NameToLayer(EnvironmentLayerName);

        int ignoreRaycastBit = LayerMask.GetMask("Ignore Raycast");
        int waterBit = LayerMask.GetMask("Water");
        int uiBit = LayerMask.GetMask("UI");
        int playerBit = LayerBit(playerLayer);
        int zombieBit = LayerBit(zombieLayer);
        int pickupBit = LayerBit(pickupLayer);
        int vehicleBit = LayerBit(vehicleLayer);

        // World ground/buildings only: excludes characters, pickups, triggers, UI, water, vehicles.
        environmentMask = ~(ignoreRaycastBit | waterBit | uiBit | playerBit | zombieBit | pickupBit | vehicleBit);
        // Same as environment but includes solid vehicle chassis.
        solidWorldMask = ~(ignoreRaycastBit | waterBit | uiBit | playerBit | zombieBit | pickupBit);
        // Combat rays hit world + zombies + vehicles (ignore player/pickups/UI/water).
        combatHitMask = ~(ignoreRaycastBit | waterBit | uiBit | playerBit | pickupBit);
        // Melee overlaps check zombies primarily (with fallback if layer not configured).
        meleeHitMask = zombieBit != 0 ? zombieBit : combatHitMask;
        // Camera pulls in only on world geometry (never on player, zombies, or pickups).
        cameraCollisionMask = environmentMask;
    }

    private static int LayerBit(int layer) => layer >= 0 ? (1 << layer) : 0;

    public static int PlayerLayer { get { EnsureInitialized(); return playerLayer; } }
    public static int ZombieLayer { get { EnsureInitialized(); return zombieLayer; } }
    public static int PickupLayer { get { EnsureInitialized(); return pickupLayer; } }
    public static int VehicleLayer { get { EnsureInitialized(); return vehicleLayer; } }
    public static int EnvironmentLayer { get { EnsureInitialized(); return environmentLayer; } }

    public static int EnvironmentMask { get { EnsureInitialized(); return environmentMask; } }
    public static int SolidWorldMask { get { EnsureInitialized(); return solidWorldMask; } }
    public static int CombatHitMask { get { EnsureInitialized(); return combatHitMask; } }
    public static int MeleeHitMask { get { EnsureInitialized(); return meleeHitMask; } }
    public static int CameraCollisionMask { get { EnsureInitialized(); return cameraCollisionMask; } }

    /// <summary>Assigns a layer recursively if the named layer exists in TagManager.</summary>
    public static void SetLayerRecursively(GameObject root, int layer)
    {
        if (root == null || layer < 0)
        {
            return;
        }

        root.layer = layer;
        Transform t = root.transform;
        int childCount = t.childCount;
        for (int i = 0; i < childCount; i++)
        {
            SetLayerRecursively(t.GetChild(i).gameObject, layer);
        }
    }
}
