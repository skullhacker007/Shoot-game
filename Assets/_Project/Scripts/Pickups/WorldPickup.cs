using Conquerror.Interaction;
using UnityEngine;

/// <summary>
/// Shared base for world pickups (weapons, syringes). Owns the trigger collider, resting the pickup on a
/// surface using renderer bounds, and the spin and bob hover motion. Subclasses decide what happens on interact.
/// </summary>
public abstract class WorldPickup : Interactable
{
    [SerializeField] private float spinSpeed = 60f;

    private float hoverBaseY;
    private float bobPhase;
    private bool hasHoverBase;

    /// <summary>Default gap between the surface and the pickup's pivot, in metres.</summary>
    protected virtual float RestClearance => 0.12f;

    /// <summary>Smallest distance the pickup's lowest point may sit below its pivot, in metres.</summary>
    protected virtual float MinClearanceBelowPivot => 0.18f;

    /// <summary>Vertical bob amplitude, in metres.</summary>
    protected virtual float BobAmplitude => 0.055f;

    /// <summary>Call from the subclass Awake after its own setup.</summary>
    protected void InitializeHover()
    {
        bobPhase = Random.Range(0f, Mathf.PI * 2f);
        MakeTriggerCollider(gameObject);
    }

    /// <summary>Rests the pickup so its lowest renderer bound sits at the surface point plus the rest clearance.</summary>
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

    /// <summary>Turns every collider on the object into a trigger, or adds a trigger sphere when there is none.</summary>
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
        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
        if (hasHoverBase)
        {
            Vector3 p = transform.position;
            p.y = hoverBaseY + Mathf.Sin(Time.time * 2.2f + bobPhase) * BobAmplitude;
            transform.position = p;
        }
    }
}
