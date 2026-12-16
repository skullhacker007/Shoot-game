using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Manages endless, frame-budgeted zombie spawning around the traveling player:
/// maintains a dense horde of 75 zombies across all ZombieCatalog archetypes,
/// spawns in a 18-96 m band around the player (out of close camera view),
/// removes far-away out-of-view non-chasing zombies, and fills the world smoothly across frames.
/// </summary>
public class ZombieSpawner : MonoBehaviour
{
    private static readonly Dictionary<string, GameObject> PreloadedPrefabs = new Dictionary<string, GameObject>();

    [Header("Cap & Pacing")]
    [SerializeField] private int maxAnimatedZombies = 75;
    [SerializeField] private int spawnsPerFrame = 4;
    [SerializeField] private float respawnDelay = 2.5f;

    [Header("Spawn Band & Culling")]
    [SerializeField] private float minSpawnDistance = 18f;
    [SerializeField] private float maxSpawnDistance = 96f;
    [SerializeField] private float minCameraVisibleDistance = 40f;
    [SerializeField] private float despawnDistance = 120f;
    [SerializeField] private float cullCheckInterval = 0.25f;
    [SerializeField] private float minZombieSpacing = 5.5f;

    public static ZombieSpawner ActiveInstance { get; private set; }
    public static int SessionKillCount { get; private set; }
    public static event Action<int> KillsChanged;

    private readonly List<GameObject> activeZombies = new List<GameObject>();
    private readonly Dictionary<GameObject, Action> deathHandlers = new Dictionary<GameObject, Action>();
    private readonly Plane[] frustumPlanes = new Plane[6];

    private Transform playerTransform;
    private int spawnCounter;
    private int pendingDeathRespawns;
    private float nextCullTime;
    private float nextRetrySpawnTime;
    private bool gameplayStarted;

    public int ActiveZombieCount => activeZombies.Count;
    public int MaxAnimatedZombies => maxAnimatedZombies;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        PreloadedPrefabs.Clear();
        ActiveInstance = null;
        SessionKillCount = 0;
        KillsChanged = null;
    }

    private void OnEnable()
    {
        ActiveInstance = this;
    }

    private void OnDisable()
    {
        if (ActiveInstance == this)
        {
            ActiveInstance = null;
        }
    }

    public static IEnumerator PreloadPrefabsRoutine()
    {
        IReadOnlyList<ZombieArchetype> archetypes = ZombieCatalog.All;
        for (int i = 0; i < archetypes.Count; i++)
        {
            string path = archetypes[i].ResourcePath;
            if (PreloadedPrefabs.TryGetValue(path, out GameObject cached) && cached != null)
            {
                continue;
            }

            ResourceRequest req = Resources.LoadAsync<GameObject>(path);
            while (!req.isDone)
            {
                yield return null;
            }

            GameObject loaded = req.asset as GameObject;
            if (loaded != null)
            {
                PreloadedPrefabs[path] = loaded;
            }
        }
    }

    public static void CollectPreloadedPrefabs(List<GameObject> results)
    {
        if (results == null)
        {
            return;
        }

        IReadOnlyList<ZombieArchetype> archetypes = ZombieCatalog.All;
        for (int i = 0; i < archetypes.Count; i++)
        {
            GameObject prefab = GetEnemyPrefab(archetypes[i].ResourcePath);
            if (prefab != null)
            {
                results.Add(prefab);
            }
        }
    }

    private static GameObject GetEnemyPrefab(string path)
    {
        if (PreloadedPrefabs.TryGetValue(path, out GameObject cached) && cached != null)
        {
            return cached;
        }

        GameObject loaded = Resources.Load<GameObject>(path);
        if (loaded != null)
        {
            PreloadedPrefabs[path] = loaded;
        }
        return loaded;
    }

    /// <summary>Called once loading finishes so zombies begin spreading across the map a few per frame.</summary>
    public void BeginGameplaySpawning()
    {
        SessionKillCount = 0;
        KillsChanged?.Invoke(SessionKillCount);
        gameplayStarted = true;
        nextCullTime = Time.time + cullCheckInterval;
        nextRetrySpawnTime = 0f;
    }

    private void Update()
    {
        if (!gameplayStarted || !FloodedGroundsBackground.IsEnvironmentReady)
        {
            return;
        }

        if (!TryResolvePlayer(out Vector3 playerPos))
        {
            return;
        }

        Camera cam = Camera.main;

        if (Time.time >= nextCullTime)
        {
            nextCullTime = Time.time + cullCheckInterval;
            CullFarOutOfViewZombies(playerPos, cam);
        }

        PruneNullOrDeadZombies();

        int totalAccounted = activeZombies.Count + pendingDeathRespawns;
        if (totalAccounted >= maxAnimatedZombies || Time.time < nextRetrySpawnTime)
        {
            return;
        }

        int needed = maxAnimatedZombies - totalAccounted;
        int batch = Mathf.Min(Mathf.Max(1, spawnsPerFrame), needed);
        int spawnedThisFrame = 0;

        for (int i = 0; i < batch; i++)
        {
            if (activeZombies.Count + pendingDeathRespawns >= maxAnimatedZombies)
            {
                break;
            }

            if (TrySpawnZombieAroundPlayer(playerPos, cam))
            {
                spawnedThisFrame++;
            }
        }

        if (spawnedThisFrame == 0)
        {
            // Back off briefly if the player is in a spot with no dry out-of-view ground (e.g. middle of deep water).
            nextRetrySpawnTime = Time.time + 0.25f;
        }
    }

    private bool TryResolvePlayer(out Vector3 playerPos)
    {
        if (playerTransform == null)
        {
            if (CharacterSpawner.SpawnedCharacter != null)
            {
                playerTransform = CharacterSpawner.SpawnedCharacter.transform;
            }
            else
            {
                HumanController hc = FindFirstObjectByType<HumanController>();
                if (hc != null)
                {
                    playerTransform = hc.transform;
                }
            }
        }

        if (playerTransform == null)
        {
            playerPos = Vector3.zero;
            return false;
        }

        playerPos = playerTransform.position;
        return true;
    }

    private void PruneNullOrDeadZombies()
    {
        for (int i = activeZombies.Count - 1; i >= 0; i--)
        {
            GameObject zombie = activeZombies[i];
            if (zombie == null)
            {
                activeZombies.RemoveAt(i);
                continue;
            }

            Health health = zombie.GetComponent<Health>();
            if (health != null && health.IsDead)
            {
                DetachDeathHandler(zombie, health);
                activeZombies.RemoveAt(i);
            }
        }
    }

    private void CullFarOutOfViewZombies(Vector3 playerPos, Camera cam)
    {
        if (cam != null)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, frustumPlanes);
        }

        float despawnSq = despawnDistance * despawnDistance;

        for (int i = activeZombies.Count - 1; i >= 0; i--)
        {
            GameObject zombie = activeZombies[i];
            if (zombie == null)
            {
                activeZombies.RemoveAt(i);
                continue;
            }

            Health health = zombie.GetComponent<Health>();
            if (health != null && health.IsDead)
            {
                DetachDeathHandler(zombie, health);
                activeZombies.RemoveAt(i);
                continue;
            }

            ZombieAI ai = zombie.GetComponent<ZombieAI>();
            if (ai != null && ai.IsChasing)
            {
                // Never remove zombies that are chasing the player.
                continue;
            }

            Vector3 delta = zombie.transform.position - playerPos;
            delta.y = 0f;
            if (delta.sqrMagnitude <= despawnSq)
            {
                continue;
            }

            if (cam != null && IsPositionVisibleToCamera(cam, zombie.transform.position, 0.04f))
            {
                // Keep zombies visible in the camera view even if far away.
                continue;
            }

            DetachDeathHandler(zombie, health);
            activeZombies.RemoveAt(i);
            Destroy(zombie);
        }
    }

    private bool TrySpawnZombieAroundPlayer(Vector3 playerPos, Camera cam)
    {
        if (!TryFindSpawnPoint(playerPos, cam, out Vector3 spawnPos))
        {
            return false;
        }

        ZombieArchetype archetype = ZombieCatalog.PickForSpawnIndex(spawnCounter);
        spawnCounter++;

        GameObject prefab = GetEnemyPrefab(archetype.ResourcePath);
        if (prefab == null)
        {
            Debug.LogWarning($"ZombieSpawner: could not load '{archetype.ResourcePath}' from Resources. Run Tools > Setup Enemies in Unity.");
            return false;
        }

        Vector3 lookDir = playerPos - spawnPos;
        lookDir.y = 0f;
        Quaternion rotation = lookDir.sqrMagnitude > 0.01f
            ? Quaternion.LookRotation(lookDir.normalized) * Quaternion.Euler(0f, UnityEngine.Random.Range(-25f, 25f), 0f)
            : Quaternion.identity;

        GameObject zombie = Instantiate(prefab, spawnPos, rotation);
        zombie.name = prefab.name + "_" + spawnCounter;
        activeZombies.Add(zombie);

        CharacterController cc = zombie.GetComponent<CharacterController>();
        if (cc != null)
        {
            cc.enabled = false;
            zombie.transform.position = spawnPos;
            cc.enabled = true;
        }

        ZombieAI ai = zombie.GetComponent<ZombieAI>();
        if (ai != null)
        {
            ai.SetHomePoint(spawnPos);
        }

        Health health = zombie.GetComponent<Health>();
        if (health != null)
        {
            Action onDied = null;
            onDied = () =>
            {
                health.Died -= onDied;
                deathHandlers.Remove(zombie);
                activeZombies.Remove(zombie);
                SessionKillCount++;
                KillsChanged?.Invoke(SessionKillCount);
                if (this != null && gameObject.activeInHierarchy)
                {
                    StartCoroutine(ReleaseDeathRespawnSlotAfterDelay());
                }
            };
            deathHandlers[zombie] = onDied;
            health.Died += onDied;
        }

        return true;
    }

    private void DetachDeathHandler(GameObject zombie, Health health)
    {
        if (zombie == null)
        {
            return;
        }

        if (deathHandlers.TryGetValue(zombie, out Action handler))
        {
            if (health != null)
            {
                health.Died -= handler;
            }
            deathHandlers.Remove(zombie);
        }
    }

    private IEnumerator ReleaseDeathRespawnSlotAfterDelay()
    {
        pendingDeathRespawns++;
        yield return new WaitForSeconds(respawnDelay);
        pendingDeathRespawns = Mathf.Max(0, pendingDeathRespawns - 1);
    }

    private bool TryFindSpawnPoint(Vector3 playerPos, Camera cam, out Vector3 spawnPos)
    {
        if (cam != null)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, frustumPlanes);
        }

        Vector3 baseForward = GetCameraFlatForward(cam, playerTransform);

        // Occasional building/porch ambush spot within valid spacing.
        if (spawnCounter % 5 == 0 && FloodedGroundsBackground.TryFindBuildingSpotInBand(
                playerPos,
                minSpawnDistance,
                maxSpawnDistance,
                candidate => IsValidSpawnCandidate(playerPos, cam, candidate, minZombieSpacing),
                out spawnPos))
        {
            return true;
        }

        // Golden-angle spiral (137.508 deg) scatters spawns uniformly around 360 degrees and across depth bands.
        float goldenAngle = (spawnCounter * 137.508f) % 360f;
        for (int attempt = 0; attempt < 24; attempt++)
        {
            float spacing = attempt < 16 ? minZombieSpacing : minZombieSpacing * 0.6f;
            float angleDeg = attempt == 0
                ? goldenAngle + UnityEngine.Random.Range(-14f, 14f)
                : (goldenAngle + attempt * 53f + UnityEngine.Random.Range(-22f, 22f)) % 360f;

            int band = (spawnCounter + attempt) % 3;
            float bandMin = band == 0 ? minSpawnDistance : (band == 1 ? 46f : 66f);
            float bandMax = band == 0 ? 46f : (band == 1 ? 66f : maxSpawnDistance);
            float radius = UnityEngine.Random.Range(bandMin, bandMax);

            Vector3 dir = Quaternion.Euler(0f, angleDeg, 0f) * baseForward;
            Vector3 candidateXZ = playerPos + dir * radius;

            if (FloodedGroundsBackground.TrySampleDryZombiePoint(candidateXZ, out spawnPos) &&
                IsValidSpawnCandidate(playerPos, cam, spawnPos, spacing))
            {
                return true;
            }
        }

        spawnPos = Vector3.zero;
        return false;
    }

    private bool IsValidSpawnCandidate(Vector3 playerPos, Camera cam, Vector3 groundPos, float requiredSpacing)
    {
        Vector3 flatDelta = groundPos - playerPos;
        flatDelta.y = 0f;
        float distSq = flatDelta.sqrMagnitude;
        if (distSq < minSpawnDistance * minSpawnDistance || distSq > maxSpawnDistance * maxSpawnDistance)
        {
            return false;
        }

        // Keep close spawns behind/outside camera view, while letting distant ambient zombies roam ahead naturally.
        if (cam != null && distSq < minCameraVisibleDistance * minCameraVisibleDistance && IsPositionVisibleToCamera(cam, groundPos, 0.08f))
        {
            return false;
        }

        float minSpacingSq = requiredSpacing * requiredSpacing;
        for (int i = 0; i < activeZombies.Count; i++)
        {
            GameObject existing = activeZombies[i];
            if (existing == null)
            {
                continue;
            }

            Vector3 d = existing.transform.position - groundPos;
            d.y = 0f;
            if (d.sqrMagnitude < minSpacingSq)
            {
                return false;
            }
        }

        return true;
    }

    private bool IsPositionVisibleToCamera(Camera cam, Vector3 groundPos, float viewportMargin)
    {
        Bounds bounds = new Bounds(groundPos + Vector3.up * 0.95f, new Vector3(1.6f, 2.2f, 1.6f));
        if (GeometryUtility.TestPlanesAABB(frustumPlanes, bounds))
        {
            return true;
        }

        return IsPointInViewport(cam, groundPos, viewportMargin) ||
               IsPointInViewport(cam, groundPos + Vector3.up * 0.95f, viewportMargin) ||
               IsPointInViewport(cam, groundPos + Vector3.up * 1.9f, viewportMargin);
    }

    private static bool IsPointInViewport(Camera cam, Vector3 worldPos, float margin)
    {
        Vector3 vp = cam.WorldToViewportPoint(worldPos);
        return vp.z > 0f &&
               vp.x >= -margin && vp.x <= 1f + margin &&
               vp.y >= -margin && vp.y <= 1f + margin;
    }

    private static Vector3 GetCameraFlatForward(Camera cam, Transform fallbackTarget)
    {
        if (cam != null)
        {
            Vector3 fwd = cam.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude > 0.001f)
            {
                return fwd.normalized;
            }
        }

        if (fallbackTarget != null)
        {
            Vector3 fwd = fallbackTarget.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude > 0.001f)
            {
                return fwd.normalized;
            }
        }

        return Vector3.forward;
    }
}
