using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Scatters the scene-wide pickups (weapons and syringes) in rings around the origin.
/// FloodedGroundsBackground moves them onto buildings and open ground once the environment is ready.
/// </summary>
public static class PickupSpawner
{
    private const int SceneWidePickupCopies = 6;

    private static readonly string[] PickupWeapons =
    {
        "AK74",
        "M4_8",
        "Uzi",
        "M1911",
        "Bennelli_M4",
        "Sword01",
        "Axe01",
        "TH_Sword03",
    };

    public static IReadOnlyList<string> PickupWeaponNames => PickupWeapons;

    /// <summary>Spawns every weapon and syringe pickup on its ring.</summary>
    public static void SpawnAll()
    {
        for (int copy = 0; copy < SceneWidePickupCopies; copy++)
        {
            float ringRadius = 6f + copy * 6f;

            for (int i = 0; i < PickupWeapons.Length; i++)
            {
                float angle = Mathf.Deg2Rad * ((360f * i / PickupWeapons.Length) + copy * 22f);
                Vector3 position = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * ringRadius;
                WeaponPickup.Create(PickupWeapons[i], position);
            }

            // One syringe per weapon slot, on a ring just outside the weapon ring.
            for (int i = 0; i < PickupWeapons.Length; i++)
            {
                float angle = Mathf.Deg2Rad * ((360f * i / PickupWeapons.Length) + copy * 22f + 11f);
                Vector3 position = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (ringRadius + 2f);
                SyringePickup.Create(position);
            }
        }
    }
}
