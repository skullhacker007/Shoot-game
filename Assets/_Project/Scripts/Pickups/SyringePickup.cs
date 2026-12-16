using Conquerror.Interaction;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Syringe with Water pickup. Pressing the interact key (E) near it adds one syringe to the player's
/// PlayerInventory. Loads the prefab from Resources/Items, which ResourceCopySetup copies in on editor load.
/// Placement and hover motion come from WorldPickup.
/// </summary>
public class SyringePickup : WorldPickup
{
    public const string ResourcePath = "Items/Syringe_With_Water";

    private static GameObject cachedPrefab;

    protected override float MinClearanceBelowPivot => 0.05f;
    protected override float BobAmplitude => 0.04f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        cachedPrefab = null;
    }

    private void Awake()
    {
        prompt = "Pick up Syringe";
        InitializeHover();
    }

    /// <summary>Creates a syringe pickup resting at the given world surface position.</summary>
    public static SyringePickup Create(Vector3 surfacePosition)
    {
        if (cachedPrefab == null)
        {
            cachedPrefab = Resources.Load<GameObject>(ResourcePath);
        }

        if (cachedPrefab == null)
        {
            Debug.LogError($"SyringePickup: could not load '{ResourcePath}' from Resources.");
            return null;
        }

        GameObject pickupObject = Instantiate(cachedPrefab, surfacePosition + Vector3.up * 0.4f, Quaternion.identity);
        pickupObject.name = "Syringe_With_Water (pickup)";

        foreach (Renderer renderer in pickupObject.GetComponentsInChildren<Renderer>(true))
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        SyringePickup pickup = pickupObject.AddComponent<SyringePickup>();
        pickup.PlaceOnSurface(surfacePosition);

        if (pickupObject.GetComponent<InteractableHighlight>() == null)
        {
            pickupObject.AddComponent<InteractableHighlight>();
        }

        return pickup;
    }

    protected override void HandleInteract(Interactor interactor)
    {
        PlayerInventory inventory = interactor != null ? interactor.GetComponentInParent<PlayerInventory>() : null;
        if (inventory == null)
        {
            return;
        }

        inventory.AddSyringes(1);
        Destroy(gameObject);
    }
}
