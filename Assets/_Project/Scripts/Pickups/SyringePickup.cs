using Conquerror.Interaction;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Syringe with Water pickup. Pressing E adds one syringe to PlayerInventory.
/// </summary>
public class SyringePickup : WorldPickup
{
    public const string ResourcePath = GameConstants.SyringeResourcePath;

    private static GameObject cachedPrefab;
    private bool collected;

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
        if (collected || interactor == null) return;
        Health playerHealth = interactor.GetComponentInParent<Health>();
        if (playerHealth != null && playerHealth.IsDead) return;

        PlayerInventory inventory = interactor.GetComponentInParent<PlayerInventory>();
        if (inventory == null)
        {
            return;
        }

        collected = true;
        inventory.AddSyringes(1);
        Destroy(gameObject);
    }
}
