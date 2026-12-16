using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Immutable gameplay and prefab specification for a zombie enemy archetype.
/// Serves as the single source of truth for both Editor prefab generation (EnemySetup)
/// and runtime spawning (ZombieSpawner).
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
/// </summary>
public static class ZombieCatalog
{
    private static readonly ZombieArchetype[] Archetypes =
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

    private static readonly int[] WeightedSchedule = BuildWeightedSchedule();

    public static IReadOnlyList<ZombieArchetype> All => Archetypes;

    /// <summary>
    /// Selects an archetype for the given spawn sequence number, ensuring every type spawns
    /// early and continuing with a balanced weighted mix thereafter.
    /// </summary>
    public static ZombieArchetype PickForSpawnIndex(int spawnIndex)
    {
        if (spawnIndex >= 0 && spawnIndex < Archetypes.Length)
        {
            return Archetypes[spawnIndex];
        }

        int slot = Mathf.Abs(spawnIndex) % WeightedSchedule.Length;
        return Archetypes[WeightedSchedule[slot]];
    }

    private static int[] BuildWeightedSchedule()
    {
        var schedule = new List<int>();
        int remaining = 0;
        var counts = new int[Archetypes.Length];
        for (int i = 0; i < Archetypes.Length; i++)
        {
            counts[i] = Archetypes[i].SpawnWeight;
            remaining += counts[i];
        }

        // Round-robin interleave by remaining weight so types alternate smoothly without clumps.
        while (remaining > 0)
        {
            for (int i = 0; i < Archetypes.Length; i++)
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
