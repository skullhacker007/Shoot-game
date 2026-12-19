using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ScriptableObject holding the full list of weapons available in Zombie Hunter.
/// </summary>
[CreateAssetMenu(menuName = "Zombie Hunter/Weapon Catalog", fileName = "WeaponCatalog")]
public class WeaponCatalogSO : ScriptableObject
{
    public List<WeaponConfigSO> weapons = new List<WeaponConfigSO>();
}
