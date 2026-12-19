using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Manages pooled, endless, frame-budgeted zombie spawning around the player.
/// Eliminates runtime Instantiate/Destroy churn with per-archetype pools, caches component references
/// in ZombieEntry records, updates the O(1) spatial hash grid once per frame, uses a zero-alloc float
/// respawn queue instead of per-kill coroutines, and scales horde wave intensity smoothly over kills.
/// </summary>
public class ZombieSpawner : MonoBehaviour
{
    private struct ZombieEntry
    {
        public GameObject GameObject;
        public Transform Transform;
        public ZombieAI AI;
        public Health Health;
        public ArchetypeRef Archetype;
        public Action DeathHandler;
    }

    private sealed class ArchetypeRef
    {
        public string Id;
    }

    private const int KillsPerWave = 12;

    private static readonly Dictionary<string, GameObject> PreloadedPrefabs = new Dictionary<string, GameObject>();

    [Header("Cap & Pacing")]
    [SerializeField] private int baseMaxAnimatedZombies = 60;
    [SerializeField] private int hardMaxAnimatedZombies = 85;
    [SerializeField] private int spawnsPerFrame = 4;
    [SerializeField] private float respawnDelay = 2.5f;

    [Header("Spawn Band & Culling")]
    [SerializeField] private float minSpawnDistance = 18f;
    [SerializeField] private float maxSpawnDistance = 96f;
    [SerializeField] private float minCameraVisibleDistance = 40f;
    [SerializeField] private float despawnDistance = 120f;
    [SerializeField] private float cullCheckInterval = 0.35f;
    [SerializeField] private float minZombieSpacing = 5.5f;

    public static ZombieSpawner ActiveInstance { get; private set; }
    public static int SessionKillCount { get; private set; }
    public static int CurrentWave { get; private set; } = 1;
    public static event Action<int> KillsChanged;
    public static event Action<int> WaveChanged;

    private readonly List<ZombieEntry> activeEntries = new List<ZombieEntry>(96);
    private readonly List<ZombieEntry> corpseEntries = new List<ZombieEntry>(24);
    private readonly Dictionary<string, Stack<GameObject>> zombiePools = new Dictionary<string, Stack<GameObject>>();
    private readonly List<float> respawnTimers = new List<float>(32);
    private readonly Plane[] frustumPlanes = new Plane[6];
    private readonly ZombieSpatialGrid spatialGrid = new ZombieSpatialGrid(3.5f);

    private Transform playerTransform;
    private Camera cachedCam;
    private Transform poolRoot;
    private int spawnCounter;
    private float nextCullTime;
    private float nextRetrySpawnTime;
    private bool gameplayStarted;

    public int ActiveZombieCount => activeEntries.Count;
    public int MaxAnimatedZombies => Mathf.Min(hardMaxAnimatedZombies, baseMaxAnimatedZombies + (CurrentWave - 1) * 4);
    public float WaveSpeedMultiplier => Mathf.Min(1.45f, 1f + (CurrentWave - 1) * 0.06f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        PreloadedPrefabs.Clear();
        ActiveInstance = null;
        SessionKillCount = 0;
        CurrentWave = 1;
        KillsChanged = null;
        WaveChanged = null;
    }

    private void Awake()
    {
        GameObject root = new GameObject("ZombiePool");
        root.transform.SetParent(transform, false);
        poolRoot = root.transform;
    }

    private void OnEnable()
    {
        ActiveInstance = this;
        AttachAllDeathHandlers();
    }

    private void OnDisable()
    {
        DetachAllDeathHandlers();
        if (ActiveInstance == this)
        {
            ActiveInstance = null;
        }
    }

    private void OnDestroy()
    {
        DetachAllDeathHandlers();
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

    public void BeginGameplaySpawning()
    {
        SessionKillCount = 0;
        CurrentWave = 1;
        respawnTimers.Clear();
        KillsChanged?.Invoke(SessionKillCount);
        WaveChanged?.Invoke(CurrentWave);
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

        float dt = Time.deltaTime;
        TickRespawnTimers(dt);
        RecycleFinishedCorpses();
        RebuildSpatialGrid();

        if (cachedCam == null || !cachedCam.isActiveAndEnabled)
        {
            cachedCam = Camera.main;
        }

        if (Time.time >= nextCullTime)
        {
            nextCullTime = Time.time + cullCheckInterval;
            CullFarOutOfViewZombies(playerPos, cachedCam);
        }

        // No new spawns while the player is swimming in deep water; spawning resumes once they are back on land.
        if (FloodedGroundsBackground.IsDeepWaterAt(playerPos, out _))
        {
            return;
        }

        int cap = MaxAnimatedZombies;
        int totalAccounted = activeEntries.Count + respawnTimers.Count;
        if (totalAccounted >= cap || Time.time < nextRetrySpawnTime)
        {
            return;
        }

        int needed = cap - totalAccounted;
        int batch = Mathf.Min(Mathf.Max(1, spawnsPerFrame), needed);
        int spawnedThisFrame = 0;

        for (int i = 0; i < batch; i++)
        {
            if (activeEntries.Count + respawnTimers.Count >= cap)
            {
                break;
            }

            if (TrySpawnZombieAroundPlayer(playerPos, cachedCam))
            {
                spawnedThisFrame++;
            }
        }

        if (spawnedThisFrame == 0)
        {
            nextRetrySpawnTime = Time.time + 0.25f;
        }
    }

    private void TickRespawnTimers(float dt)
    {
        for (int i = respawnTimers.Count - 1; i >= 0; i--)
        {
            float remaining = respawnTimers[i] - dt;
            if (remaining <= 0f)
            {
                respawnTimers.RemoveAt(i);
            }
            else
            {
                respawnTimers[i] = remaining;
            }
        }
    }

    private void RebuildSpatialGrid()
    {
        spatialGrid.Clear();
        for (int i = activeEntries.Count - 1; i >= 0; i--)
        {
            ZombieEntry entry = activeEntries[i];
            if (entry.GameObject == null)
            {
                activeEntries.RemoveAt(i);
                continue;
            }

            if (entry.AI != null && entry.AI.IsAlive)
            {
                spatialGrid.Add(entry.AI, entry.Transform.position);
            }
        }
    }

    private void RecycleFinishedCorpses()
    {
        for (int i = corpseEntries.Count - 1; i >= 0; i--)
        {
            ZombieEntry entry = corpseEntries[i];
            if (entry.GameObject == null)
            {
                corpseEntries.RemoveAt(i);
                continue;
            }

            if (entry.AI == null || entry.AI.ReadyToReturnToPool)
            {
                corpseEntries.RemoveAt(i);
                ReturnToPool(entry.Archetype.Id, entry.GameObject);
            }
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

    private void CullFarOutOfViewZombies(Vector3 playerPos, Camera cam)
    {
        if (cam != null)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, frustumPlanes);
        }

        float despawnSq = despawnDistance * despawnDistance;

        for (int i = activeEntries.Count - 1; i >= 0; i--)
        {
            ZombieEntry entry = activeEntries[i];
            if (entry.GameObject == null)
            {
                activeEntries.RemoveAt(i);
                continue;
            }

            if (entry.Health != null && entry.Health.IsDead)
            {
                MoveEntryToCorpses(i);
                continue;
            }

            if (entry.AI != null && entry.AI.IsChasing)
            {
                continue;
            }

            Vector3 delta = entry.Transform.position - playerPos;
            delta.y = 0f;
            if (delta.sqrMagnitude <= despawnSq)
            {
                continue;
            }

            if (cam != null && IsPositionVisibleToCamera(cam, entry.Transform.position, 0.04f))
            {
                continue;
            }

            DetachDeathHandler(entry);
            activeEntries.RemoveAt(i);
            ReturnToPool(entry.Archetype.Id, entry.GameObject);
        }
    }

    private bool TrySpawnZombieAroundPlayer(Vector3 playerPos, Camera cam)
    {
        if (!TryFindSpawnPoint(playerPos, cam, out Vector3 spawnPos))
        {
            return false;
        }

        ZombieArchetype archetype = ZombieCatalog.PickForSpawnIndex(spawnCounter);
        GameObject zombie = RentFromPool(archetype);
        if (zombie == null)
        {
            return false;
        }

        spawnCounter++;

        Vector3 lookDir = playerPos - spawnPos;
        lookDir.y = 0f;
        Quaternion rotation = lookDir.sqrMagnitude > 0.01f
            ? Quaternion.LookRotation(lookDir.normalized) * Quaternion.Euler(0f, UnityEngine.Random.Range(-25f, 25f), 0f)
            : Quaternion.identity;

        zombie.name = archetype.Id + "_" + spawnCounter;
        ZombieAI ai = zombie.GetComponent<ZombieAI>();
        Health health = zombie.GetComponent<Health>();

        if (ai != null)
        {
            ai.SetSpatialGrid(spatialGrid);
            ai.ResetForPool(spawnPos, rotation, archetype, WaveSpeedMultiplier);
        }
        else
        {
            zombie.transform.SetPositionAndRotation(spawnPos, rotation);
            zombie.SetActive(true);
        }

        ArchetypeRef archRef = new ArchetypeRef { Id = archetype.Id };
        ZombieEntry entry = new ZombieEntry
        {
            GameObject = zombie,
            Transform = zombie.transform,
            AI = ai,
            Health = health,
            Archetype = archRef,
        };

        if (health != null)
        {
            Action onDied = () => HandleZombieDied(zombie);
            entry.DeathHandler = onDied;
            health.Died += onDied;
        }

        activeEntries.Add(entry);
        return true;
    }

    private GameObject RentFromPool(ZombieArchetype archetype)
    {
        if (zombiePools.TryGetValue(archetype.Id, out Stack<GameObject> pool))
        {
            while (pool.Count > 0)
            {
                GameObject pooled = pool.Pop();
                if (pooled != null)
                {
                    return pooled;
                }
            }
        }

        GameObject prefab = GetEnemyPrefab(archetype.ResourcePath);
        if (prefab == null)
        {
            Debug.LogWarning($"ZombieSpawner: could not load '{archetype.ResourcePath}' from Resources. Run Tools > Setup Enemies in Unity.");
            return null;
        }

        GameObject instance = Instantiate(prefab, poolRoot);
        GameLayers.SetLayerRecursively(instance, GameLayers.ZombieLayer);
        return instance;
    }

    private void ReturnToPool(string archetypeId, GameObject zombie)
    {
        if (zombie == null)
        {
            return;
        }

        zombie.SetActive(false);
        if (!zombiePools.TryGetValue(archetypeId, out Stack<GameObject> pool))
        {
            pool = new Stack<GameObject>(24);
            zombiePools[archetypeId] = pool;
        }
        pool.Push(zombie);
    }

    private void HandleZombieDied(GameObject zombie)
    {
        int idx = -1;
        for (int i = 0; i < activeEntries.Count; i++)
        {
            if (activeEntries[i].GameObject == zombie)
            {
                idx = i;
                break;
            }
        }

        if (idx >= 0)
        {
            MoveEntryToCorpses(idx);
        }

        SessionKillCount++;
        KillsChanged?.Invoke(SessionKillCount);

        int newWave = 1 + (SessionKillCount / KillsPerWave);
        if (newWave > CurrentWave)
        {
            CurrentWave = newWave;
            WaveChanged?.Invoke(CurrentWave);
        }

        respawnTimers.Add(respawnDelay);
    }

    private void MoveEntryToCorpses(int activeIndex)
    {
        ZombieEntry entry = activeEntries[activeIndex];
        DetachDeathHandler(entry);
        activeEntries.RemoveAt(activeIndex);
        corpseEntries.Add(entry);
    }

    private static void DetachDeathHandler(ZombieEntry entry)
    {
        if (entry.Health != null && entry.DeathHandler != null)
        {
            entry.Health.Died -= entry.DeathHandler;
        }
    }

    private void AttachAllDeathHandlers()
    {
        for (int i = 0; i < activeEntries.Count; i++)
        {
            ZombieEntry entry = activeEntries[i];
            if (entry.Health != null && entry.DeathHandler != null)
            {
                entry.Health.Died -= entry.DeathHandler;
                entry.Health.Died += entry.DeathHandler;
            }
        }
    }

    private void DetachAllDeathHandlers()
    {
        for (int i = 0; i < activeEntries.Count; i++)
        {
            DetachDeathHandler(activeEntries[i]);
        }
    }

    private bool TryFindSpawnPoint(Vector3 playerPos, Camera cam, out Vector3 spawnPos)
    {
        if (cam != null)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, frustumPlanes);
        }

        Vector3 baseForward = GetCameraFlatForward(cam, playerTransform);

        float goldenAngle = (spawnCounter * 137.508f) % 360f;
        for (int attempt = 0; attempt < 24; attempt++)
        {
            float spacing = attempt < 16 ? minZombieSpacing : minZombieSpacing * 0.6f;
            float angleDeg = attempt == 0
                ? goldenAngle + UnityEngine.Random.Range(-14f, 14f)
                : (goldenAngle + attempt * 53f + UnityEngine.Random.Range(-22f, 22f)) % 360f;

            int band = (spawnCounter + attempt) % 3;
            float span = Mathf.Max(1f, maxSpawnDistance - minSpawnDistance);
            float band1End = minSpawnDistance + span * 0.36f;
            float band2End = minSpawnDistance + span * 0.62f;
            float bandMin = band == 0 ? minSpawnDistance : (band == 1 ? band1End : band2End);
            float bandMax = band == 0 ? band1End : (band == 1 ? band2End : maxSpawnDistance);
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

        // Never spawn over water, on the water surface, or submerged ground.
        // TryGetWaterSurfaceAt matches X/Z across the entire water plane (including under dry land),
        // so verify the point or terrain beneath it is actually at or below the water level.
        if (FloodedGroundsBackground.TryGetWaterSurfaceAt(groundPos, out float waterY))
        {
            bool onOrBelowWater = groundPos.y < waterY + 0.45f;
            bool overSubmergedTerrain = Terrain.activeTerrain != null &&
                                        FloodedGroundsBackground.SampleTerrainHeightAt(groundPos) < waterY + 0.45f;
            if (onOrBelowWater || overSubmergedTerrain)
            {
                return false;
            }
        }

        // Land only: reject points on roofs, bridges or other raised surfaces (no sky spawns).
        if (Terrain.activeTerrain != null &&
            groundPos.y > FloodedGroundsBackground.SampleTerrainHeightAt(groundPos) + 1.0f)
        {
            return false;
        }

        if (cam != null && distSq < minCameraVisibleDistance * minCameraVisibleDistance && IsPositionVisibleToCamera(cam, groundPos, 0.08f))
        {
            return false;
        }

        float minSpacingSq = requiredSpacing * requiredSpacing;
        for (int i = 0; i < activeEntries.Count; i++)
        {
            Transform existing = activeEntries[i].Transform;
            if (existing == null)
            {
                continue;
            }

            Vector3 d = existing.position - groundPos;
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
