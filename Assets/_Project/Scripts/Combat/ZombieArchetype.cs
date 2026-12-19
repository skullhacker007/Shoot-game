using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Immutable gameplay and prefab specification for a zombie enemy archetype.
/// </summary>
public sealed class ZombieArchetype
{
    public string Id { get; }
    public string DisplayName { get; }
    public string ResourcePath { get; }
    public string SourcePrefabPath { get; }
    public int SpawnWeight { get; }
    public float MaxHealth { get; }
    public float MoveSpeed { get; }
    public float PatrolSpeed { get; }
    public float ChaseRange { get; }
    public float AttackRange { get; }
    public float AttackHitRadius { get; }
    public float AttackDamagePercent { get; }
    public float AttackCooldown { get; }
    public float ColliderHeight { get; }
    public float ColliderRadius { get; }

    public string ResourcePrefabPath => "Assets/_Project/Resources/" + ResourcePath + ".prefab";

    public ZombieArchetype(
        string id,
        string displayName,
        string resourcePath,
        string sourcePrefabPath,
        int spawnWeight,
        float maxHealth,
        float moveSpeed,
        float patrolSpeed,
        float chaseRange,
        float attackRange,
        float attackHitRadius,
        float attackDamagePercent,
        float attackCooldown,
        float colliderHeight,
        float colliderRadius)
    {
        Id = id;
        DisplayName = displayName;
        ResourcePath = resourcePath;
        SourcePrefabPath = sourcePrefabPath;
        SpawnWeight = Mathf.Max(1, spawnWeight);
        MaxHealth = maxHealth;
        MoveSpeed = moveSpeed;
        PatrolSpeed = patrolSpeed;
        ChaseRange = chaseRange;
        AttackRange = attackRange;
        AttackHitRadius = attackHitRadius;
        AttackDamagePercent = attackDamagePercent;
        AttackCooldown = attackCooldown;
        ColliderHeight = colliderHeight;
        ColliderRadius = colliderRadius;
    }
}

/// <summary>
/// Central registry of all zombie enemy archetypes active in the game.
/// Loads from Resources/Config/ZombieCatalog when available, with deterministic defaults otherwise.
/// </summary>
public static class ZombieCatalog
{
    private static readonly ZombieArchetype[] DefaultArchetypes =
    {
        new ZombieArchetype(
            id: "ShirtlessZombie",
            displayName: "Shirtless Zombie",
            resourcePath: "Enemies/ShirtlessZombie",
            sourcePrefabPath: "Assets/_Project/Characters/ShirtlessZombieFree/Prefabs/ShirtlessZombie_FREE_URP.prefab",
            spawnWeight: 3,
            maxHealth: 100f,
            moveSpeed: 2.45f,
            patrolSpeed: 1.15f,
            chaseRange: 38f,
            attackRange: 1.75f,
            attackHitRadius: 2.10f,
            attackDamagePercent: 1.0f,
            attackCooldown: 1.30f,
            colliderHeight: 1.85f,
            colliderRadius: 0.35f),

        new ZombieArchetype(
            id: "ZombieMale",
            displayName: "Infected Male",
            resourcePath: "Enemies/ZombieMale",
            sourcePrefabPath: "Assets/_Project/Characters/ZombieMale_AAB/Prefabs/URP/ZombieMale_AAB_URP.prefab",
            spawnWeight: 3,
            maxHealth: 100f,
            moveSpeed: 2.20f,
            patrolSpeed: 1.10f,
            chaseRange: 38f,
            attackRange: 1.75f,
            attackHitRadius: 2.10f,
            attackDamagePercent: 1.0f,
            attackCooldown: 1.35f,
            colliderHeight: 1.85f,
            colliderRadius: 0.35f),

        new ZombieArchetype(
            id: "ZombieMutant",
            displayName: "Zombie Mutant",
            resourcePath: "Enemies/ZombieMutant",
            sourcePrefabPath: "Assets/_Project/Characters/ZombieMutant/prefab/URP/SKM_Zombie_Mutant_URP.prefab",
            spawnWeight: 2,
            maxHealth: 180f,
            moveSpeed: 2.60f,
            patrolSpeed: 1.25f,
            chaseRange: 44f,
            attackRange: 2.00f,
            attackHitRadius: 2.40f,
            attackDamagePercent: 2.0f,
            attackCooldown: 1.20f,
            colliderHeight: 2.00f,
            colliderRadius: 0.45f),

        new ZombieArchetype(
            id: "FatZombie",
            displayName: "Fat Zombie",
            resourcePath: "Enemies/FatZombie",
            sourcePrefabPath: "Assets/_Project/Characters/FatZombie/Prefab/URP/FatZombie_URP.prefab",
            spawnWeight: 2,
            maxHealth: 220f,
            moveSpeed: 1.65f,
            patrolSpeed: 0.85f,
            chaseRange: 34f,
            attackRange: 1.95f,
            attackHitRadius: 2.35f,
            attackDamagePercent: 2.5f,
            attackCooldown: 1.65f,
            colliderHeight: 1.85f,
            colliderRadius: 0.50f),
    };

    private static ZombieArchetype[] activeArchetypes;
    private static int[] weightedSchedule;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        activeArchetypes = null;
        weightedSchedule = null;
    }

    private static void EnsureInitialized()
    {
        if (activeArchetypes != null)
        {
            return;
        }

        ZombieCatalogSO asset = Resources.Load<ZombieCatalogSO>(GameConstants.ZombieCatalogResourcePath);
        if (asset != null && asset.archetypes != null && asset.archetypes.Count > 0)
        {
            var list = new List<ZombieArchetype>(asset.archetypes.Count);
            for (int i = 0; i < asset.archetypes.Count; i++)
            {
                if (asset.archetypes[i] != null && !string.IsNullOrEmpty(asset.archetypes[i].id))
                {
                    list.Add(asset.archetypes[i].ToRuntime());
                }
            }
            activeArchetypes = list.Count > 0 ? list.ToArray() : DefaultArchetypes;
        }
        else
        {
            activeArchetypes = DefaultArchetypes;
        }

        weightedSchedule = BuildWeightedSchedule(activeArchetypes);
    }

    public static IReadOnlyList<ZombieArchetype> All
    {
        get { EnsureInitialized(); return activeArchetypes; }
    }

    public static ZombieArchetype PickForSpawnIndex(int spawnIndex)
    {
        EnsureInitialized();
        if (spawnIndex >= 0 && spawnIndex < activeArchetypes.Length)
        {
            return activeArchetypes[spawnIndex];
        }

        int slot = Mathf.Abs(spawnIndex) % weightedSchedule.Length;
        return activeArchetypes[weightedSchedule[slot]];
    }

    private static int[] BuildWeightedSchedule(ZombieArchetype[] archetypes)
    {
        var schedule = new List<int>();
        int remaining = 0;
        var counts = new int[archetypes.Length];
        for (int i = 0; i < archetypes.Length; i++)
        {
            counts[i] = archetypes[i].SpawnWeight;
            remaining += counts[i];
        }

        while (remaining > 0)
        {
            for (int i = 0; i < archetypes.Length; i++)
            {
                if (counts[i] <= 0)
                {
                    continue;
                }

                schedule.Add(i);
                counts[i]--;
                remaining--;
            }
        }

        return schedule.ToArray();
    }
}
