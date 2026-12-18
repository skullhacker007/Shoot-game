using Conquerror.Interaction;
using Gadd420;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Makes the Last Guns Bike_B motorcycle rideable. Pressing E near the bike mounts the player;
/// pressing E while on the bike dismounts. While ridden, the player is parented to a seat on the bike and
/// their on-foot controls are turned off, and the pack's BicycleVehicle drives from WASD (Input_Compat fallback,
/// since no Input_Manager is attached). When nobody rides, the bike is parked: its Rigidbody is kinematic
/// and BicycleVehicle is disabled.
/// </summary>
[RequireComponent(typeof(BicycleVehicle))]
public class MotorcycleInteractable : Interactable
{
    public const string ResourcePath = "Vehicles/P_RSG_Bike_B_Clean_URP";

    [Tooltip("How far to the side of the bike the player lands when dismounting.")]
    [SerializeField] private float dismountSideOffset = 1.2f;

    private BicycleVehicle vehicle;
    private Rigidbody body;
    private Transform seat;
    private GameObject rider;

    /// <summary>Active rideable motorcycle instance in the scene, if spawned.</summary>
    public static MotorcycleInteractable ActiveInstance { get; private set; }

    public bool IsOccupied => rider != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        ActiveInstance = null;
    }

    /// <summary>Creates a parked, rideable motorcycle at the given world surface position.</summary>
    public static MotorcycleInteractable Create(Vector3 surfacePosition, float yawDegrees = 0f)
    {
        GameObject prefab = Resources.Load<GameObject>(ResourcePath);
        if (prefab == null)
        {
            Debug.LogError($"MotorcycleInteractable: could not load '{ResourcePath}' from Resources.");
            return null;
        }

        GameObject bike = Instantiate(prefab, surfacePosition, Quaternion.Euler(0f, yawDegrees, 0f));
        bike.name = "Bike_B (rideable)";

        foreach (Renderer renderer in bike.GetComponentsInChildren<Renderer>(true))
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // Added before the first frame, so BicycleVehicle.Start never runs while the bike is parked.
        MotorcycleInteractable motorcycle = bike.AddComponent<MotorcycleInteractable>();
        motorcycle.Park();
        return motorcycle;
    }

    private void Awake()
    {
        ActiveInstance = this;
        vehicle = GetComponent<BicycleVehicle>();
        body = GetComponent<Rigidbody>();
        prompt = "Ride Bike";

        ComputeLocalBounds(out Vector3 min, out Vector3 max);
        Vector3 localCenter = (min + max) * 0.5f;

        // Seat sits low on the chassis; the rider's origin (feet) goes at this point.
        float seatY = Mathf.Lerp(min.y, max.y, 0.45f);
        seat = new GameObject("RiderSeat").transform;
        seat.SetParent(transform, false);
        seat.localPosition = new Vector3(localCenter.x, seatY, localCenter.z);
        seat.localRotation = Quaternion.identity;

        // Trigger box so the Interactor can focus the bike without changing its physics.
        BoxCollider box = gameObject.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = localCenter;
        box.size = max - min;
    }

    private void OnDestroy()
    {
        if (ActiveInstance == this)
        {
            ActiveInstance = null;
        }
    }

    protected override void HandleInteract(Interactor interactor)
    {
        if (interactor == null)
        {
            return;
        }

        GameObject player = interactor.gameObject;
        if (rider == null)
        {
            Mount(player);
        }
        else if (rider == player)
        {
            Dismount();
        }
    }

    private void Park()
    {
        if (vehicle != null)
        {
            vehicle.enabled = false;
        }

        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
        }

        prompt = "Ride Bike";
    }

    private void Mount(GameObject player)
    {
        rider = player;

        PlayerControls.SetCharacterControllerEnabled(player, false);
        player.transform.SetParent(seat, false);
        player.transform.localPosition = Vector3.zero;
        player.transform.localRotation = Quaternion.identity;
        PlayerControls.SetOnFootEnabled(player, false);

        if (body != null)
        {
            body.isKinematic = false;
        }

        if (vehicle != null)
        {
            vehicle.enabled = true;
        }

        prompt = "Get off bike";
    }

    private void Dismount()
    {
        GameObject player = rider;
        rider = null;
        Park();

        Vector3 exit = transform.position - transform.right * dismountSideOffset;
        Vector3 ground = FloodedGroundsBackground.SampleSurfaceBelow(exit);

        player.transform.SetParent(null, true);
        PlayerControls.Teleport(player, ground, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        PlayerControls.SetOnFootEnabled(player, true);
    }

    private void ComputeLocalBounds(out Vector3 min, out Vector3 max)
    {
        min = Vector3.one * float.MaxValue;
        max = Vector3.one * float.MinValue;

        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
        {
            Bounds world = renderer.bounds;
            Vector3 c = world.center;
            Vector3 e = world.extents;

            // Use the eight corners of each renderer's world AABB, converted to local space.
            for (int x = -1; x <= 1; x += 2)
            {
                for (int y = -1; y <= 1; y += 2)
                {
                    for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 local = transform.InverseTransformPoint(c + new Vector3(e.x * x, e.y * y, e.z * z));
                        min = Vector3.Min(min, local);
                        max = Vector3.Max(max, local);
                    }
                }
            }
        }

        if (min.x > max.x)
        {
            min = new Vector3(-0.5f, 0f, -1f);
            max = new Vector3(0.5f, 1f, 1f);
        }
    }
}
