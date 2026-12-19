using UnityEngine;

/// <summary>
/// ScriptableObject definition for a zombie enemy archetype.
/// </summary>
[CreateAssetMenu(menuName = "Zombie Hunter/Zombie Archetype", fileName = "ZombieArchetype")]
public class ZombieArchetypeSO : ScriptableObject
{
    public string id;
    public string displayName;
    public string resourcePath;
    public string sourcePrefabPath;
    public int spawnWeight = 2;
    public float maxHealth = 100f;
    public float moveSpeed = 2.2f;
    public float patrolSpeed = 1.1f;
    public float chaseRange = 38f;
    public float attackRange = 1.75f;
    public float attackHitRadius = 2.1f;
    public float attackDamagePercent = 1f;
    public float attackCooldown = 1.35f;
    public float colliderHeight = 1.85f;
    public float colliderRadius = 0.35f;

    public ZombieArchetype ToRuntime() => new ZombieArchetype(
        id, displayName, resourcePath, sourcePrefabPath, spawnWeight, maxHealth,
        moveSpeed, patrolSpeed, chaseRange, attackRange, attackHitRadius,
        attackDamagePercent, attackCooldown, colliderHeight, colliderRadius);
}
