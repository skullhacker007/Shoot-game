using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Scatters the scene-wide pickups (weapons and syringes) in rings around the origin.
/// FloodedGroundsBackground moves them onto buildings and open ground once the environment is ready.
/// </summary>
public static class PickupSpawner
{
    private const int SceneWidePickupCopies = 6;

    public static IReadOnlyList<string> PickupWeaponNames => WeaponCatalog.PickupWeaponNames;

    public static void SpawnAll()
    {
        IReadOnlyList<string> weapons = PickupWeaponNames;
        for (int copy = 0; copy < SceneWidePickupCopies; copy++)
        {
            float ringRadius = 6f + copy * 6f;

            for (int i = 0; i < weapons.Count; i++)
            {
                float angle = Mathf.Deg2Rad * ((360f * i / weapons.Count) + copy * 22f);
                Vector3 position = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * ringRadius;
                WeaponPickup.Create(weapons[i], position);
            }

            for (int i = 0; i < weapons.Count; i++)
            {
                float angle = Mathf.Deg2Rad * ((360f * i / weapons.Count) + copy * 22f + 11f);
                Vector3 position = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (ringRadius + 2f);
                SyringePickup.Create(position);
            }
        }
    }
}
