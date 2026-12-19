using Conquerror.Interaction;
using UnityEngine;

/// <summary>
/// Shared base for world pickups (weapons, syringes). Owns the trigger collider, layer assignment,
/// surface placement, and distance-culled spin/bob hover animation.
/// </summary>
public abstract class WorldPickup : Interactable
{
    private const float HoverCullDistanceSq = 55f * 55f;

    [SerializeField] private float spinSpeed = 60f;

    private static Camera cachedCam;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        cachedCam = null;
    }

    private float hoverBaseY;
    private float bobPhase;
    private bool hasHoverBase;

    protected virtual float RestClearance => 0.12f;
    protected virtual float MinClearanceBelowPivot => 0.18f;
    protected virtual float BobAmplitude => 0.055f;

    protected void InitializeHover()
    {
        bobPhase = Random.Range(0f, Mathf.PI * 2f);
        MakeTriggerCollider(gameObject);
        GameLayers.SetLayerRecursively(gameObject, GameLayers.PickupLayer);
    }

    public void PlaceOnSurface(Vector3 surfacePoint)
    {
        float clearance = RestClearance;
        transform.position = surfacePoint + Vector3.up * clearance;

        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        if (renderers.Length > 0)
        {
            Bounds combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                combined.Encapsulate(renderers[i].bounds);
            }

            float minOffsetBelowPivot = transform.position.y - combined.min.y;
            float targetY = surfacePoint.y + Mathf.Max(MinClearanceBelowPivot, minOffsetBelowPivot) + clearance;
            transform.position = new Vector3(surfacePoint.x, targetY, surfacePoint.z);
        }

        hoverBaseY = transform.position.y;
        hasHoverBase = true;
    }

    protected static void MakeTriggerCollider(GameObject target)
    {
        Collider[] colliders = target.GetComponentsInChildren<Collider>(true);
        if (colliders.Length == 0)
        {
            SphereCollider sphere = target.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = 0.72f;
            return;
        }

        foreach (Collider collider in colliders)
        {
            collider.isTrigger = true;
        }
    }

    private void Update()
    {
        if (cachedCam == null || !cachedCam.isActiveAndEnabled)
        {
            cachedCam = Camera.main;
        }

        if (cachedCam != null && (cachedCam.transform.position - transform.position).sqrMagnitude > HoverCullDistanceSq)
        {
            return;
        }

        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
        if (hasHoverBase)
        {
            Vector3 p = transform.position;
            p.y = hoverBaseY + Mathf.Sin(Time.time * 2.2f + bobPhase) * BobAmplitude;
            transform.position = p;
        }
    }
}
