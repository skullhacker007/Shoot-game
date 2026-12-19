using System.Collections.Generic;
using Conquerror.Interaction;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Makes the Last Guns Bike_B motorcycle rideable without coupling Shoot.Runtime to third-party assemblies.
/// Supports safe dismount on player death and ramming/collision damage against zombies at speed.
/// </summary>
public class MotorcycleInteractable : Interactable
{
    public const string ResourcePath = GameConstants.MotorcycleResourcePath;

    [Tooltip("How far to the side of the bike the player lands when dismounting.")]
    [SerializeField] private float dismountSideOffset = 1.2f;
    [SerializeField] private float ramMinSpeed = 4.5f;
    [SerializeField] private float ramBaseDamage = 85f;

    private static readonly Collider[] RamHitBuffer = new Collider[16];
    private readonly HashSet<Health> rammedTargets = new HashSet<Health>();
    private readonly Dictionary<Health, float> ramTargetCooldowns = new Dictionary<Health, float>();

    private Behaviour vehicleBehaviour;
    private Rigidbody body;
    private Transform seat;
    private GameObject rider;

    public static MotorcycleInteractable ActiveInstance { get; private set; }
    public bool IsOccupied => rider != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        ActiveInstance = null;
    }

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

        MotorcycleInteractable motorcycle = bike.AddComponent<MotorcycleInteractable>();
        motorcycle.Park();
        return motorcycle;
    }

    private void Awake()
    {
        ActiveInstance = this;
        vehicleBehaviour = GetComponent("BicycleVehicle") as Behaviour;
        body = GetComponent<Rigidbody>();
        prompt = "Ride Bike";

        ComputeLocalBounds(out Vector3 min, out Vector3 max);
        Vector3 localCenter = (min + max) * 0.5f;

        float seatY = Mathf.Lerp(min.y, max.y, 0.45f);
        seat = new GameObject("RiderSeat").transform;
        seat.SetParent(transform, false);
        seat.localPosition = new Vector3(localCenter.x, seatY, localCenter.z);
        seat.localRotation = Quaternion.identity;

        BoxCollider box = gameObject.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = localCenter;
        box.size = max - min;

        GameLayers.SetLayerRecursively(gameObject, GameLayers.VehicleLayer);
    }

    private void OnDestroy()
    {
        if (rider != null)
        {
            Dismount(restoreOnFootControls: true);
        }

        if (ActiveInstance == this)
        {
            ActiveInstance = null;
        }
    }

    private void FixedUpdate()
    {
        if (rider == null || body == null)
        {
            return;
        }

        float speed = body.linearVelocity.magnitude;
        if (speed < ramMinSpeed)
        {
            return;
        }

        // Ram check ahead of the front wheel to knock back and damage zombies cleanly (per-target cooldown).
        Vector3 probePos = transform.position + transform.forward * 1.15f + Vector3.up * 0.7f;
        int hitCount = Physics.OverlapSphereNonAlloc(probePos, 0.95f, RamHitBuffer, GameLayers.MeleeHitMask, QueryTriggerInteraction.Ignore);
        if (hitCount == 0)
        {
            return;
        }

        float now = Time.time;
        float dmg = ramBaseDamage * Mathf.Clamp(speed / 8f, 0.6f, 2.2f);
        rammedTargets.Clear();

        for (int i = 0; i < hitCount; i++)
        {
            Collider col = RamHitBuffer[i];
            if (col == null) continue;
            Health target = col.GetComponentInParent<Health>();
            if (target == null || target.IsDead || target.gameObject == rider || !rammedTargets.Add(target))
            {
                continue;
            }

            if (ramTargetCooldowns.TryGetValue(target, out float readyAt) && now < readyAt)
            {
                continue;
            }

            ramTargetCooldowns[target] = now + 0.45f;
            target.TakeDamage(dmg, transform.forward, false);
            GameAudio.PlayMeleeHit(true, target.transform.position + Vector3.up * 1.0f);
            GameAudio.PlayHitmarker(target.IsDead, false);
        }

        if (ramTargetCooldowns.Count > 32)
        {
            ramTargetCooldowns.Clear();
        }
    }

    protected override void HandleInteract(Interactor interactor)
    {
        if (interactor == null) return;

        GameObject player = interactor.gameObject;
        Health playerHealth = player.GetComponent<Health>();
        if (playerHealth != null && playerHealth.IsDead) return;

        if (rider == null) Mount(player);
        else if (rider == player) Dismount(restoreOnFootControls: true);
    }

    /// <summary>Forces the rider off the bike and parks it (used on player death).</summary>
    public void ForceDismountOnDeath()
    {
        if (rider != null)
        {
            Dismount(restoreOnFootControls: false);
        }
        else
        {
            Park();
        }
    }

    private void Park()
    {
        if (vehicleBehaviour != null) vehicleBehaviour.enabled = false;
        if (body != null)
        {
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.isKinematic = true;
        }
        prompt = "Ride Bike";
    }

    private void Mount(GameObject player)
    {
        rider = player;

        HumanController hc = player.GetComponent<HumanController>();
        if (hc != null) hc.ResetForMount();

        PlayerControls.SetCharacterControllerEnabled(player, false);
        player.transform.SetParent(seat, false);
        player.transform.localPosition = Vector3.zero;
        player.transform.localRotation = Quaternion.identity;
        PlayerControls.SetOnFootEnabled(player, false);

        if (body != null) body.isKinematic = false;
        if (vehicleBehaviour != null) vehicleBehaviour.enabled = true;
        prompt = "Get off bike";
    }

    private void Dismount(bool restoreOnFootControls)
    {
        GameObject player = rider;
        rider = null;
        Park();

        if (player == null) return;

        Vector3 exit = ResolveSafeDismountPosition(player);
        Vector3 ground = FloodedGroundsBackground.SampleSurfaceBelow(exit);

        player.transform.SetParent(null, true);
        PlayerControls.Teleport(player, ground, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));

        Health h = player.GetComponent<Health>();
        bool alive = h == null || !h.IsDead;
        if (restoreOnFootControls && alive)
        {
            PlayerControls.SetOnFootEnabled(player, true);
        }
    }

    private Vector3 ResolveSafeDismountPosition(GameObject player)
    {
        Vector3[] offsets =
        {
            -transform.right * dismountSideOffset,
            transform.right * dismountSideOffset,
            -transform.forward * (dismountSideOffset + 0.5f),
            transform.forward * (dismountSideOffset + 0.5f),
        };

        for (int i = 0; i < offsets.Length; i++)
        {
            Vector3 candidate = transform.position + offsets[i];
            Vector3 origin = transform.position + Vector3.up * 0.9f;
            Vector3 target = candidate + Vector3.up * 0.9f;
            Vector3 dir = target - origin;
            float dist = dir.magnitude;
            if (dist > 0.01f && Physics.Raycast(origin, dir / dist, dist, GameLayers.EnvironmentMask, QueryTriggerInteraction.Ignore))
            {
                continue;
            }
            if (Physics.CheckSphere(candidate + Vector3.up * 0.9f, 0.32f, GameLayers.EnvironmentMask, QueryTriggerInteraction.Ignore))
            {
                continue;
            }
            if (FloodedGroundsBackground.IsDeepWaterAt(candidate, out _))
            {
                continue;
            }
            return candidate;
        }

        return transform.position + Vector3.up * 0.25f;
    }

    private void ComputeLocalBounds(out Vector3 min, out Vector3 max)
    {
        min = Vector3.one * float.MaxValue;
        max = Vector3.one * float.MinValue;

        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(false))
        {
            if (!renderer.enabled) continue;
            Bounds world = renderer.bounds;
            Vector3 c = world.center;
            Vector3 e = world.extents;

            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 local = transform.InverseTransformPoint(c + new Vector3(e.x * x, e.y * y, e.z * z));
                        min = Vector3.Min(min, local);
                        max = Vector3.Max(max, local);
                    }
        }

        if (min.x > max.x)
        {
            min = new Vector3(-0.5f, 0f, -1f);
            max = new Vector3(0.5f, 1f, 1f);
        }
    }
}
