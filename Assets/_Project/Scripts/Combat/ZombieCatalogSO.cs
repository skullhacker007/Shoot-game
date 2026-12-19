using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ScriptableObject registry of zombie archetypes loaded from Resources/Config/ZombieCatalog.
/// </summary>
[CreateAssetMenu(menuName = "Zombie Hunter/Zombie Catalog", fileName = "ZombieCatalog")]
public class ZombieCatalogSO : ScriptableObject
{
    public List<ZombieArchetypeSO> archetypes = new List<ZombieArchetypeSO>();
}
