using System.Collections;
using System.Collections.Generic;
using Conquerror.Interaction;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// A weapon pickup. Pressing the interact key (E) equips the weapon or adds ammo if already carried.
/// </summary>
public class WeaponPickup : WorldPickup
{
    public const string ResourceFolder = GameConstants.WeaponsResourceFolder;

    private static readonly Dictionary<string, GameObject> PreloadedWeaponPrefabs = new Dictionary<string, GameObject>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        PreloadedWeaponPrefabs.Clear();
    }

    public static IEnumerator PreloadWeaponsRoutine(IReadOnlyList<string> weaponNames)
    {
        if (weaponNames == null)
        {
            yield break;
        }

        for (int i = 0; i < weaponNames.Count; i++)
        {
            string weaponName = weaponNames[i];
            if (string.IsNullOrEmpty(weaponName))
            {
                continue;
            }

            if (PreloadedWeaponPrefabs.TryGetValue(weaponName, out GameObject existing) && existing != null)
            {
                continue;
            }

            ResourceRequest req = Resources.LoadAsync<GameObject>(ResourceFolder + weaponName);
            while (!req.isDone)
            {
                yield return null;
            }

            GameObject loaded = req.asset as GameObject;
            if (loaded != null)
            {
                PreloadedWeaponPrefabs[weaponName] = loaded;
            }
        }
    }

    public static GameObject GetWeaponPrefab(string weaponName)
    {
        if (string.IsNullOrEmpty(weaponName))
        {
            return null;
        }

        if (PreloadedWeaponPrefabs.TryGetValue(weaponName, out GameObject cached) && cached != null)
        {
            return cached;
        }

        GameObject loaded = Resources.Load<GameObject>(ResourceFolder + weaponName);
        if (loaded != null)
        {
            PreloadedWeaponPrefabs[weaponName] = loaded;
        }

        return loaded;
    }

    public static void CollectPreloadedPrefabs(List<GameObject> results)
    {
        if (results == null)
        {
            return;
        }

        foreach (KeyValuePair<string, GameObject> kvp in PreloadedWeaponPrefabs)
        {
            if (kvp.Value != null)
            {
                results.Add(kvp.Value);
            }
        }
    }

    [SerializeField] private string weaponName;
    [SerializeField] private int ammoCount = WeaponCatalog.DefaultStartingAmmo;
    private bool collected;

    public string WeaponName => weaponName;
    public int AmmoCount => ammoCount;

    protected override float RestClearance => 0.34f;

    private void Awake()
    {
        if (string.IsNullOrEmpty(weaponName))
        {
            weaponName = gameObject.name.Replace(" (pickup)", string.Empty);
        }

        if (string.IsNullOrEmpty(prompt) || prompt == "Interact")
        {
            prompt = $"Pick up {weaponName}";
        }

        InitializeHover();
    }

    public static WeaponPickup Create(string weaponName, Vector3 surfacePosition, int ammoCount = WeaponCatalog.DefaultStartingAmmo)
    {
        GameObject prefab = GetWeaponPrefab(weaponName);
        if (prefab == null)
        {
            Debug.LogError($"WeaponPickup: could not load '{ResourceFolder}{weaponName}' from Resources.");
            return null;
        }

        GameObject pickupObject = Instantiate(prefab, surfacePosition + Vector3.up * 0.4f, Quaternion.identity);
        pickupObject.name = weaponName + " (pickup)";
        pickupObject.transform.localScale = Vector3.one * WeaponCatalog.GetDisplayScale(weaponName);

        foreach (Renderer renderer in pickupObject.GetComponentsInChildren<Renderer>(true))
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        WeaponPickup pickup = pickupObject.AddComponent<WeaponPickup>();
        int resolvedAmmo = WeaponCatalog.IsFirearm(weaponName) ? ammoCount : 0;
        pickup.Configure(weaponName, resolvedAmmo);
        pickup.PlaceOnSurface(surfacePosition);

        if (pickupObject.GetComponent<InteractableHighlight>() == null)
        {
            pickupObject.AddComponent<InteractableHighlight>();
        }

        return pickup;
    }

    public void Configure(string newWeaponName, int newAmmoCount = WeaponCatalog.DefaultStartingAmmo)
    {
        weaponName = newWeaponName;
        ammoCount = Mathf.Max(0, newAmmoCount);
        prompt = $"Pick up {weaponName}";
    }

    protected override void HandleInteract(Interactor interactor)
    {
        if (collected || interactor == null) return;
        Health playerHealth = interactor.GetComponentInParent<Health>();
        if (playerHealth != null && playerHealth.IsDead) return;

        PlayerWeapons weapons = interactor.GetComponentInParent<PlayerWeapons>();
        if (weapons == null) return;

        collected = true;
        weapons.CollectWeaponPickup(weaponName, ammoCount);
        Destroy(gameObject);
    }
}
