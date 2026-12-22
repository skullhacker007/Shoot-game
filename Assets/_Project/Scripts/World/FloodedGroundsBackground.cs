using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Loads Flooded Grounds (Scene_A) additively, strips legacy FPS/camera/blocker/duplicate-light
/// components via assembly-safe type lookup, upgrades materials via WorldMaterialUpgrader,
/// ensures walkable floor colliders, distributes pickups, and exposes fast spatial queries.
/// </summary>
public class FloodedGroundsBackground : MonoBehaviour
{
    public const string ScenePath = GameConstants.FloodedGroundsScenePath;
    private const string SceneName = GameConstants.FloodedGroundsSceneName;

    private struct WaterSurfaceInfo
    {
        public Bounds Bounds;
        public float SurfaceY;
    }

    private static readonly List<WaterSurfaceInfo> WaterSurfaces = new List<WaterSurfaceInfo>();
    private static float largestWaterArea;
    private static readonly List<Vector3> BuildingSpots = new List<Vector3>();
    private static readonly List<Vector3> GroundLevelBuildingSpots = new List<Vector3>();
    private static readonly List<Vector3> OpenGroundSpots = new List<Vector3>();
    private static readonly List<Material> WarmupMaterials = new List<Material>();
    private static readonly RaycastHit[] ProbeBuffer = new RaycastHit[64];

    private static readonly string[] BuildingTokens =
    {
        "BrickHouse", "Villa", "Cabin", "Church", "IndBuilding", "Porch", "Balcony", "Floor", "Roof", "Stairs", "Wood", "Bridge", "Platform", "Deck", "Dock"
    };
    private static readonly string[] ExcludedBuildingTokens =
    {
        "Window", "Glass", "Door", "Water", "Trigger", "Blocker", "Board", "Plank", "Debris", "Crate", "Stick", "Log"
    };
    private static readonly string[] WalkableSurfaceTokens =
    {
        "Floor", "Wood", "Deck", "Dock", "Bridge", "Porch", "Platform", "Stairs", "Roof"
    };
    private static readonly string[] SolidObstacleTokens =
    {
        "CobbleRock", "BGR_Pipe", "BGR_LargePipe", "BGR_Factory", "Struct_WoodPath"
    };

    public static bool IsEnvironmentReady { get; private set; }
    public static bool HasWater { get; private set; }
    public static float WaterLevelY { get; private set; } = 15.6f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        IsEnvironmentReady = false;
        HasWater = false;
        WaterLevelY = 15.6f;
        largestWaterArea = 0f;
        WaterSurfaces.Clear();
        BuildingSpots.Clear();
        GroundLevelBuildingSpots.Clear();
        OpenGroundSpots.Clear();
        WarmupMaterials.Clear();
    }

    private void OnDestroy()
    {
        Scene sceneA = SceneManager.GetSceneByName(SceneName);
        if (!sceneA.IsValid() || !sceneA.isLoaded)
        {
            WorldMaterialUpgrader.ReleaseCreatedMaterials();
        }
    }

    public static IReadOnlyList<Material> GetWarmupMaterials() => WarmupMaterials;
    public static IReadOnlyList<Vector3> GetBuildingSpots() => BuildingSpots;

    public static bool TryGetTerrainBounds(out Vector3 origin, out Vector3 size)
    {
        // Union of every active terrain, so land beyond the first terrain is not treated as out of bounds.
        Terrain[] terrains = Terrain.activeTerrains;
        if (terrains != null && terrains.Length > 0)
        {
            bool any = false;
            Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain t = terrains[i];
                if (t == null || t.terrainData == null)
                {
                    continue;
                }

                Vector3 o = t.transform.position;
                Vector3 s = t.terrainData.size;
                min = Vector3.Min(min, o);
                max = Vector3.Max(max, o + s);
                any = true;
            }

            if (any)
            {
                origin = min;
                size = max - min;
                return true;
            }
        }

        origin = Vector3.zero;
        size = new Vector3(1024f, 0f, 1024f);
        return false;
    }

    /// <summary>Playable area = every terrain plus every water surface, so open water past the terrain edge is usable.</summary>
    public static bool TryGetPlayableBounds(out Vector3 origin, out Vector3 size)
    {
        bool hasTerrain = TryGetTerrainBounds(out Vector3 tOrigin, out Vector3 tSize);
        Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        bool any = false;

        if (hasTerrain)
        {
            min = tOrigin;
            max = tOrigin + tSize;
            any = true;
        }

        for (int i = 0; i < WaterSurfaces.Count; i++)
        {
            Bounds b = WaterSurfaces[i].Bounds;
            min = Vector3.Min(min, b.min);
            max = Vector3.Max(max, b.max);
            any = true;
        }

        if (!any)
        {
            origin = Vector3.zero;
            size = new Vector3(1024f, 0f, 1024f);
            return false;
        }

        origin = min;
        size = max - min;
        return true;
    }

    private IEnumerator Start()
    {
        if (GameLoader.IsManagedLoading)
        {
            yield break;
        }

        yield return PrepareEnvironmentCoroutine();
    }

    public static IEnumerator PrepareEnvironmentCoroutine(float frameBudgetMs = 6f)
    {
        IsEnvironmentReady = false;
        HasWater = false;
        largestWaterArea = 0f;
        WaterSurfaces.Clear();
        BuildingSpots.Clear();
        GroundLevelBuildingSpots.Clear();
        OpenGroundSpots.Clear();
        WarmupMaterials.Clear();
        WorldMaterialUpgrader.ReleaseCreatedMaterials();

        Scene existing = SceneManager.GetSceneByName(SceneName);
        if (!existing.IsValid())
        {
            AsyncOperation loadOp = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            if (loadOp == null)
            {
                loadOp = SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive);
            }

            if (loadOp == null)
            {
                UnityEngine.Debug.LogWarning("FloodedGroundsBackground: Scene_A could not be loaded. Make sure it is added to Build Settings.");
                yield break;
            }

            while (!loadOp.isDone)
            {
                yield return null;
            }

            existing = SceneManager.GetSceneByName(SceneName);
        }
        else if (!existing.isLoaded)
        {
            float waitStart = Time.realtimeSinceStartup;
            while (existing.IsValid() && !existing.isLoaded && Time.realtimeSinceStartup - waitStart < 30f)
            {
                yield return null;
                existing = SceneManager.GetSceneByName(SceneName);
            }
        }

        if (!existing.IsValid() || !existing.isLoaded)
        {
            yield break;
        }

        Vector3 spawnOrigin = StripLegacyAndBlockerObjects(existing);
        yield return null;
        yield return OptimizeEnvironmentAndLightingCoroutine(existing, frameBudgetMs);
        yield return ApplyEnvironmentSpawnCoroutine(existing, spawnOrigin, frameBudgetMs);
    }

    private static Vector3 StripLegacyAndBlockerObjects(Scene scene)
    {
        Vector3 spawnOrigin = new Vector3(115f, 20f, 115f);
        GameObject[] roots = scene.GetRootGameObjects();
        List<MonoBehaviour> behavioursBuffer = new List<MonoBehaviour>(64);

        for (int i = 0; i < roots.Length; i++)
        {
            GameObject root = roots[i];

            // Remove the demo scene's invisible barrier colliders so the whole map is walkable.
            foreach (Collider blockerCol in root.GetComponentsInChildren<Collider>(true))
            {
                if (blockerCol != null && blockerCol.gameObject.name.IndexOf("BLOCKERCUBE", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Destroy(blockerCol);
                }
            }

            // Remove all flying saucer props (bodies, animated props and variants) from the game.
            bool rootIsSaucer = root.name.IndexOf("FlyingSaucer", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (rootIsSaucer)
            {
                Destroy(root);
                continue;
            }

            foreach (Transform saucerCandidate in root.GetComponentsInChildren<Transform>(true))
            {
                if (saucerCandidate != null && saucerCandidate != root.transform &&
                    saucerCandidate.gameObject.name.IndexOf("FlyingSaucer", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Destroy(saucerCandidate.gameObject);
                }
            }

            foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true))
            {
                listener.enabled = false;
                Destroy(listener);
            }

            foreach (Camera cam in root.GetComponentsInChildren<Camera>(true))
            {
                cam.enabled = false;
                if (cam.CompareTag("MainCamera"))
                {
                    cam.tag = "Untagged";
                }
                Destroy(cam.gameObject);
            }

            behavioursBuffer.Clear();
            root.GetComponentsInChildren(true, behavioursBuffer);
            for (int b = 0; b < behavioursBuffer.Count; b++)
            {
                MonoBehaviour mb = behavioursBuffer[b];
                if (mb == null) continue;
                string typeName = mb.GetType().Name;
                if (typeName == "CharController_Motor")
                {
                    spawnOrigin = mb.transform.position;
                    Destroy(mb.gameObject);
                }
                else if (typeName == "FPSDisplay" || typeName == "PostProcessingBehaviour")
                {
                    Destroy(mb);
                }
                else if (typeName == "DisableRenderer")
                {
                    Destroy(mb.gameObject);
                }
                else if (typeName == "EventSystem")
                {
                    mb.enabled = false;
                    Destroy(mb.gameObject);
                }
            }

            foreach (Light light in root.GetComponentsInChildren<Light>(true))
            {
                if (light.type == LightType.Directional)
                {
                    light.gameObject.SetActive(false);
                }
                else
                {
                    light.shadows = LightShadows.None;
                }
            }
        }

        return spawnOrigin;
    }

    private static IEnumerator OptimizeEnvironmentAndLightingCoroutine(Scene scene, float frameBudgetMs)
    {
        Shader urpTerrain = Shader.Find("Universal Render Pipeline/Terrain/Lit");
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        Shader realisticWaterShader = Shader.Find("Shoot/FloodedWaterURP");
        Shader grassTopWindShader = Shader.Find("Shoot/GrassTopWindURP");

        Dictionary<Material, Material> materialCache = new Dictionary<Material, Material>();
        HashSet<Material> warmupSeen = new HashSet<Material>();
        Material sharedWaterMat = null;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.50f, 0.56f, 0.58f, 1f);
        RenderSettings.fogDensity = 0.0022f;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.42f, 0.49f, 0.56f, 1f);
        RenderSettings.ambientEquatorColor = new Color(0.31f, 0.35f, 0.34f, 1f);
        RenderSettings.ambientGroundColor = new Color(0.17f, 0.18f, 0.16f, 1f);

        foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (light != null && light.type == LightType.Directional && light.gameObject.activeInHierarchy)
            {
                light.intensity = 1.45f;
                light.color = new Color(1.0f, 0.96f, 0.90f);
            }
        }

        Stopwatch budget = Stopwatch.StartNew();
        long budgetTicks = (long)(frameBudgetMs * Stopwatch.Frequency / 1000.0);

        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            GameObject root = roots[i];

            foreach (WindZone windZone in root.GetComponentsInChildren<WindZone>(true))
            {
                windZone.windMain = 0f;
                windZone.windTurbulence = 0f;
                windZone.windPulseMagnitude = 0f;
                windZone.windPulseFrequency = 0f;
                windZone.gameObject.SetActive(false);
            }

            foreach (Terrain terrain in root.GetComponentsInChildren<Terrain>(true))
            {
                terrain.shadowCastingMode = ShadowCastingMode.Off;
                terrain.detailObjectDistance = 45f;
                terrain.detailObjectDensity = 0.48f;
                terrain.treeDistance = 140f;
                terrain.treeBillboardDistance = 2000f;
                terrain.treeMaximumFullLODCount = 300;
                terrain.heightmapPixelError = 12f;
                terrain.basemapDistance = 120f;
                if (terrain.terrainData != null)
                {
                    terrain.terrainData.wavingGrassStrength = 0f;
                    terrain.terrainData.wavingGrassSpeed = 0f;
                    terrain.terrainData.wavingGrassAmount = 0f;
                    EnsureTerrainTreeColliders(terrain);
                }

                if (urpTerrain != null && (terrain.materialTemplate == null || terrain.materialTemplate.shader != urpTerrain))
                {
                    terrain.materialTemplate = WorldMaterialUpgrader.CreateTerrainMaterial(urpTerrain);
                }

                if (terrain.materialTemplate != null && terrain.materialTemplate.HasProperty("_Smoothness"))
                {
                    terrain.materialTemplate.SetFloat("_Smoothness", 0.12f);
                }

                if (terrain.materialTemplate != null && warmupSeen.Add(terrain.materialTemplate))
                {
                    WarmupMaterials.Add(terrain.materialTemplate);
                }
            }

            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                if (WorldMaterialUpgrader.IsWaterObject(renderer))
                {
                    RegisterWaterSurface(renderer);
                    if (sharedWaterMat == null && realisticWaterShader != null)
                    {
                        sharedWaterMat = WorldMaterialUpgrader.BuildRealisticWaterMaterial(renderer.sharedMaterial, realisticWaterShader);
                    }
                    if (sharedWaterMat != null)
                    {
                        Material[] waterMats = renderer.sharedMaterials;
                        for (int m = 0; m < waterMats.Length; m++)
                        {
                            waterMats[m] = sharedWaterMat;
                        }
                        renderer.sharedMaterials = waterMats;
                        if (warmupSeen.Add(sharedWaterMat))
                        {
                            WarmupMaterials.Add(sharedWaterMat);
                        }
                    }
                    continue;
                }

                EnsureWalkableWoodOrFloorCollider(renderer);
                EnsureSolidObstacleCollider(renderer);

                Material[] mats = renderer.sharedMaterials;
                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null || mat.shader == null)
                    {
                        continue;
                    }

                    if (grassTopWindShader != null && WorldMaterialUpgrader.IsGrassMaterial(renderer.gameObject.name, mat.name))
                    {
                        if (!materialCache.TryGetValue(mat, out Material windGrass))
                        {
                            windGrass = WorldMaterialUpgrader.BuildTopWindGrassMaterial(mat, grassTopWindShader);
                            materialCache[mat] = windGrass;
                        }
                        mats[m] = windGrass;
                        changed = true;
                        if (warmupSeen.Add(windGrass))
                        {
                            WarmupMaterials.Add(windGrass);
                        }
                        continue;
                    }

                    string shaderName = mat.shader.name;
                    if (shaderName.StartsWith("Universal Render Pipeline") ||
                        shaderName.StartsWith("Shoot/") ||
                        shaderName.Contains("Skybox") ||
                        shaderName.Contains("Particle") ||
                        shaderName.Contains("Hidden/"))
                    {
                        if (warmupSeen.Add(mat) && WarmupMaterials.Count < 48)
                        {
                            WarmupMaterials.Add(mat);
                        }
                        continue;
                    }

                    if (urpLit == null)
                    {
                        continue;
                    }

                    if (!materialCache.TryGetValue(mat, out Material converted))
                    {
                        converted = WorldMaterialUpgrader.ConvertStandardToUrp(mat, urpLit);
                        materialCache[mat] = converted;
                    }

                    mats[m] = converted;
                    changed = true;
                    if (warmupSeen.Add(converted))
                    {
                        WarmupMaterials.Add(converted);
                    }
                }

                if (changed)
                {
                    renderer.sharedMaterials = mats;
                }

                if (budget.ElapsedTicks >= budgetTicks)
                {
                    yield return null;
                    budget.Restart();
                }
            }
        }
    }

    private static void EnsureWalkableWoodOrFloorCollider(Renderer renderer)
    {
        if (renderer == null)
        {
            return;
        }

        string objName = renderer.gameObject.name;
        if (!ContainsAny(objName, WalkableSurfaceTokens) ||
            ContainsAny(objName, ExcludedBuildingTokens) ||
            objName.IndexOf("_LOD1", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            objName.IndexOf("_LOD2", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            objName.IndexOf("_LOD3", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            objName.IndexOf("_LOD4", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return;
        }

        if (renderer.gameObject.GetComponent<Collider>() != null || renderer.bounds.size.x < 0.8f || renderer.bounds.size.z < 0.8f)
        {
            return;
        }

        MeshFilter mf = renderer.GetComponent<MeshFilter>();
        Mesh sharedMesh = mf != null ? mf.sharedMesh : null;
        if (sharedMesh == null)
        {
            return;
        }

        Vector3 lossy = renderer.transform.lossyScale;
        if (Mathf.Approximately(lossy.x, 0f) || Mathf.Approximately(lossy.y, 0f) || Mathf.Approximately(lossy.z, 0f))
        {
            return;
        }
        bool hasNegativeScale = lossy.x < 0f || lossy.y < 0f || lossy.z < 0f;
        bool isCombinedMesh = sharedMesh.name.IndexOf("Combined", System.StringComparison.OrdinalIgnoreCase) >= 0;

        if (!hasNegativeScale && !isCombinedMesh)
        {
            renderer.gameObject.AddComponent<BoxCollider>();
        }
        else if (sharedMesh.isReadable)
        {
            MeshCollider mc = renderer.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = sharedMesh;
        }
    }

    private static void EnsureSolidObstacleCollider(Renderer renderer)
    {
        if (renderer == null)
        {
            return;
        }

        string objName = renderer.gameObject.name;
        if (objName.IndexOf("_LOD1", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            objName.IndexOf("_LOD2", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            objName.IndexOf("_LOD3", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            objName.IndexOf("_LOD4", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return;
        }

        if (objName.IndexOf("TreeCreator_", System.StringComparison.OrdinalIgnoreCase) >= 0 &&
            objName.IndexOf("Bush", System.StringComparison.OrdinalIgnoreCase) < 0)
        {
            // Only an existing collider on the tree object itself counts; an unrelated parent collider must not block the trunk.
            if (renderer.gameObject.GetComponent<Collider>() != null)
            {
                return;
            }

            Vector3 lossy = renderer.transform.lossyScale;
            float scaleXZ = Mathf.Max(0.01f, Mathf.Max(Mathf.Abs(lossy.x), Mathf.Abs(lossy.z)));
            float scaleY = Mathf.Max(0.01f, Mathf.Abs(lossy.y));
            Bounds bounds = renderer.bounds;
            if (bounds.size.y < 1.2f)
            {
                return;
            }

            float worldRadius = Mathf.Clamp(Mathf.Min(bounds.size.x, bounds.size.z) * 0.10f, 0.45f, 1.10f);
            float worldHeight = Mathf.Clamp(bounds.size.y * 0.65f, 3.0f, 7.0f);

            CapsuleCollider trunk = renderer.gameObject.AddComponent<CapsuleCollider>();
            trunk.direction = 1;
            trunk.radius = worldRadius / scaleXZ;
            trunk.height = Mathf.Max(trunk.radius * 2f, worldHeight / scaleY);
            trunk.center = new Vector3(0f, trunk.height * 0.5f, 0f);
            return;
        }

        if (!ContainsAny(objName, SolidObstacleTokens))
        {
            return;
        }

        if (renderer.gameObject.GetComponent<Collider>() != null ||
            renderer.GetComponentInParent<Collider>() != null)
        {
            return;
        }

        Bounds b = renderer.bounds;
        if (b.size.y < 0.45f || Mathf.Max(b.size.x, b.size.z) < 0.7f)
        {
            return;
        }

        MeshFilter mf = renderer.GetComponent<MeshFilter>();
        Mesh sharedMesh = mf != null ? mf.sharedMesh : null;
        if (sharedMesh == null)
        {
            return;
        }

        Vector3 s = renderer.transform.lossyScale;
        if (Mathf.Approximately(s.x, 0f) || Mathf.Approximately(s.y, 0f) || Mathf.Approximately(s.z, 0f))
        {
            return;
        }

        bool negativeScale = s.x < 0f || s.y < 0f || s.z < 0f;
        bool combined = sharedMesh.name.IndexOf("Combined", System.StringComparison.OrdinalIgnoreCase) >= 0;
        if (!negativeScale && !combined)
        {
            renderer.gameObject.AddComponent<BoxCollider>();
        }
        else if (sharedMesh.isReadable)
        {
            MeshCollider mc = renderer.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = sharedMesh;
        }
    }

    private static void EnsureTerrainTreeColliders(Terrain terrain)
    {
        if (terrain == null || terrain.terrainData == null || terrain.terrainData.treeInstanceCount <= 0)
        {
            return;
        }

        const string holderName = "RuntimeTerrainTreeColliders";
        if (terrain.transform.Find(holderName) != null)
        {
            return;
        }

        TerrainData data = terrain.terrainData;
        TreePrototype[] prototypes = data.treePrototypes;
        if (prototypes == null || prototypes.Length == 0)
        {
            return;
        }

        bool[] needsCollider = new bool[prototypes.Length];
        float[] protoRadius = new float[prototypes.Length];
        float[] protoHeight = new float[prototypes.Length];
        bool anyNeeded = false;

        for (int i = 0; i < prototypes.Length; i++)
        {
            GameObject prefab = prototypes[i].prefab;
            if (prefab == null)
            {
                continue;
            }

            // Unity's terrain only honours a CapsuleCollider on the prefab root; any other collider is ignored,
            // so those trees still need the runtime trunk collider.
            if (prefab.name.IndexOf("Bush", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                prefab.GetComponent<CapsuleCollider>() != null)
            {
                continue;
            }

            needsCollider[i] = true;
            protoRadius[i] = 0.70f;
            protoHeight[i] = 6.0f;
            anyNeeded = true;
        }

        if (!anyNeeded)
        {
            return;
        }

        GameObject holder = new GameObject(holderName);
        holder.transform.SetParent(terrain.transform, false);
        int envLayer = GameLayers.EnvironmentLayer;
        if (envLayer >= 0)
        {
            holder.layer = envLayer;
        }

        Vector3 terrainSize = data.size;
        TreeInstance[] instances = data.treeInstances;
        for (int i = 0; i < instances.Length; i++)
        {
            TreeInstance inst = instances[i];
            int idx = inst.prototypeIndex;
            if (idx < 0 || idx >= needsCollider.Length || !needsCollider[idx])
            {
                continue;
            }

            Vector3 localPos = new Vector3(
                inst.position.x * terrainSize.x,
                inst.position.y * terrainSize.y,
                inst.position.z * terrainSize.z);

            GameObject trunkObj = new GameObject("TreeTrunkCollider");
            trunkObj.transform.SetParent(holder.transform, false);
            trunkObj.transform.localPosition = localPos;
            if (envLayer >= 0)
            {
                trunkObj.layer = envLayer;
            }

            CapsuleCollider cap = trunkObj.AddComponent<CapsuleCollider>();
            cap.direction = 1;
            cap.radius = Mathf.Clamp(protoRadius[idx] * Mathf.Max(0.5f, inst.widthScale), 0.45f, 1.30f);
            cap.height = Mathf.Clamp(protoHeight[idx] * Mathf.Max(0.5f, inst.heightScale), 3.0f, 9.0f);
            cap.center = new Vector3(0f, cap.height * 0.5f, 0f);
        }
    }

    private static void RegisterWaterSurface(Renderer renderer)
    {
        if (renderer.bounds.size.y > Mathf.Max(renderer.bounds.size.x, renderer.bounds.size.z) * 0.5f && renderer.bounds.size.y > 2f)
        {
            return;
        }

        float surfaceY = ReadWaterHeightComponent(renderer.gameObject, renderer.bounds.max.y);
        float area = renderer.bounds.size.x * renderer.bounds.size.z;

        if (!HasWater || area >= largestWaterArea)
        {
            HasWater = true;
            largestWaterArea = area;
            WaterLevelY = surfaceY;
        }

        WaterSurfaces.Add(new WaterSurfaceInfo
        {
            Bounds = renderer.bounds,
            SurfaceY = surfaceY,
        });

        foreach (Collider col in renderer.GetComponentsInChildren<Collider>(true))
        {
            col.isTrigger = true;
        }
    }

    private static float ReadWaterHeightComponent(GameObject go, float fallbackY)
    {
        Component waterFloat = go.GetComponent("WaterFloat");
        if (waterFloat == null)
        {
            return fallbackY;
        }

        FieldInfo field = waterFloat.GetType().GetField("WaterHeight", BindingFlags.Instance | BindingFlags.Public);
        if (field != null && field.FieldType == typeof(float))
        {
            return (float)field.GetValue(waterFloat);
        }

        return fallbackY;
    }

    private static IEnumerator ApplyEnvironmentSpawnCoroutine(Scene scene, Vector3 rawOrigin, float frameBudgetMs)
    {
        GameObject runtimeGround = GameObject.Find("RuntimeGround");
        if (runtimeGround != null)
        {
            Destroy(runtimeGround);
        }

        Vector3 groundedOrigin = SampleDrySpawnOrigin(rawOrigin);

        GameObject player = CharacterSpawner.SpawnedCharacter;
        if (player != null)
        {
            PlayerControls.Teleport(player, groundedOrigin, player.transform.rotation);

            // Never start inside solid geometry: move to the nearest clear spot so the player is free to move.
            CharacterController startCc = player.GetComponent<CharacterController>();
            if (startCc != null && ObstacleGuard.TryFindClearPosition(startCc, groundedOrigin, out Vector3 clearStart))
            {
                groundedOrigin = clearStart;
                PlayerControls.Teleport(player, groundedOrigin, player.transform.rotation);
            }
            UnityEngine.Debug.Log($"FloodedGroundsBackground: player placed at start point {groundedOrigin}.");

            Health playerHealth = player.GetComponent<Health>();
            if (playerHealth != null)
            {
                playerHealth.SetSpawnPoint(groundedOrigin, player.transform.rotation);
            }

            CharacterSpawner.EnsureCameraFollow(player.transform);
        }

        yield return CacheWorldCoverageSpotsCoroutine(scene, groundedOrigin, frameBudgetMs);
        PlaceWeaponsThroughoutScene(groundedOrigin);
        IsEnvironmentReady = true;

        if (!GameLoader.IsManagedLoading)
        {
            ZombieSpawner spawner = FindFirstObjectByType<ZombieSpawner>();
            if (spawner != null)
            {
                spawner.BeginGameplaySpawning();
            }
        }
    }

    private static IEnumerator CacheWorldCoverageSpotsCoroutine(Scene scene, Vector3 playerOrigin, float frameBudgetMs)
    {
        BuildingSpots.Clear();
        GroundLevelBuildingSpots.Clear();
        OpenGroundSpots.Clear();

        List<Vector3> prioritizedBuildingSpots = new List<Vector3>();
        GameObject[] roots = scene.GetRootGameObjects();
        Stopwatch budget = Stopwatch.StartNew();
        long budgetTicks = (long)(frameBudgetMs * Stopwatch.Frequency / 1000.0);

        for (int i = 0; i < roots.Length; i++)
        {
            Collider[] colliders = roots[i].GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < colliders.Length; c++)
            {
                Collider col = colliders[c];
                if (col == null || !col.enabled || col.isTrigger || col is TerrainCollider)
                {
                    continue;
                }

                string name = col.gameObject.name;
                if (!ContainsAny(name, BuildingTokens) || ContainsAny(name, ExcludedBuildingTokens))
                {
                    continue;
                }

                Bounds b = col.bounds;
                if (b.size.x < 1.1f || b.size.z < 1.1f || b.max.y < (HasWater ? WaterLevelY + 0.3f : -50f))
                {
                    continue;
                }

                Vector3[] candidates =
                {
                    new Vector3(b.center.x, b.max.y + 0.5f, b.center.z),
                    new Vector3(b.center.x + b.extents.x * 0.35f, b.max.y + 0.5f, b.center.z),
                    new Vector3(b.center.x, b.max.y + 0.5f, b.center.z + b.extents.z * 0.35f),
                };

                for (int k = 0; k < candidates.Length; k++)
                {
                    Ray ray = new Ray(candidates[k], Vector3.down);
                    if (!col.Raycast(ray, out RaycastHit hit, b.size.y + 1.5f)) continue;
                    if (hit.normal.y < 0.78f || (HasWater && hit.point.y < WaterLevelY + 0.35f)) continue;

                    float terrainY = SampleTerrainHeightOnly(hit.point);
                    if (hit.point.y - terrainY > 8.5f) continue;

                    if (Physics.Raycast(hit.point + Vector3.up * 0.25f, Vector3.up, 1.35f, GameLayers.EnvironmentMask, QueryTriggerInteraction.Ignore))
                    {
                        continue;
                    }

                    Renderer colRenderer = col.GetComponent<Renderer>();
                    float surfaceY = colRenderer != null ? Mathf.Max(hit.point.y, colRenderer.bounds.max.y - 0.04f) : hit.point.y;
                    Vector3 spot = new Vector3(hit.point.x, surfaceY, hit.point.z);

                    if (ContainsAny(name, WalkableSurfaceTokens)) prioritizedBuildingSpots.Add(spot);
                    else BuildingSpots.Add(spot);
                    break;
                }

                if (budget.ElapsedTicks >= budgetTicks)
                {
                    yield return null;
                    budget.Restart();
                }
            }
        }

        prioritizedBuildingSpots.Sort((a, b) => (a - playerOrigin).sqrMagnitude.CompareTo((b - playerOrigin).sqrMagnitude));
        BuildingSpots.Sort((a, b) => (a - playerOrigin).sqrMagnitude.CompareTo((b - playerOrigin).sqrMagnitude));

        List<Vector3> combined = new List<Vector3>(prioritizedBuildingSpots.Count + BuildingSpots.Count);
        FilterSpacedSpots(prioritizedBuildingSpots, combined, 7f);
        FilterSpacedSpots(BuildingSpots, combined, 8f);
        BuildingSpots.Clear();
        BuildingSpots.AddRange(combined);

        yield return CollectOpenTerrainGridSpotsCoroutine(playerOrigin, frameBudgetMs);
    }

    private static void FilterSpacedSpots(List<Vector3> source, List<Vector3> dest, float minSpacing)
    {
        float minSq = minSpacing * minSpacing;
        for (int i = 0; i < source.Count; i++)
        {
            bool tooClose = false;
            for (int d = 0; d < dest.Count; d++)
            {
                if ((dest[d] - source[i]).sqrMagnitude < minSq)
                {
                    tooClose = true;
                    break;
                }
            }
            if (!tooClose) dest.Add(source[i]);
        }
    }

    private static IEnumerator CollectOpenTerrainGridSpotsCoroutine(Vector3 origin, float frameBudgetMs)
    {
        Terrain terrain = Terrain.activeTerrain;
        float minX, maxX, minZ, maxZ;
        if (terrain != null && terrain.terrainData != null)
        {
            Vector3 tPos = terrain.transform.position;
            Vector3 tSize = terrain.terrainData.size;
            minX = tPos.x + 25f;
            maxX = tPos.x + tSize.x - 25f;
            minZ = tPos.z + 25f;
            maxZ = tPos.z + tSize.z - 25f;
        }
        else
        {
            minX = origin.x - 130f;
            maxX = origin.x + 130f;
            minZ = origin.z - 130f;
            maxZ = origin.z + 130f;
        }

        Stopwatch budget = Stopwatch.StartNew();
        long budgetTicks = (long)(frameBudgetMs * Stopwatch.Frequency / 1000.0);

        const float step = 18f;
        for (float x = minX; x <= maxX; x += step)
        {
            for (float z = minZ; z <= maxZ; z += step)
            {
                Vector3 candidate = new Vector3(x + UnityEngine.Random.Range(-6f, 6f), 0f, z + UnityEngine.Random.Range(-6f, 6f));
                float terrainY = SampleTerrainHeightOnly(candidate);
                if (HasWater && terrainY < WaterLevelY + 0.45f) continue;

                Vector3 surface = SampleSurfaceBelow(new Vector3(candidate.x, terrainY + 2.5f, candidate.z));
                if (Mathf.Abs(surface.y - terrainY) < 1.2f &&
                    !Physics.CheckSphere(surface + Vector3.up * 0.9f, 0.45f, GameLayers.EnvironmentMask, QueryTriggerInteraction.Ignore))
                {
                    OpenGroundSpots.Add(surface);
                }

                if (budget.ElapsedTicks >= budgetTicks)
                {
                    yield return null;
                    budget.Restart();
                }
            }
        }

        for (int i = OpenGroundSpots.Count - 1; i > 0; i--)
        {
            int swap = UnityEngine.Random.Range(0, i + 1);
            (OpenGroundSpots[i], OpenGroundSpots[swap]) = (OpenGroundSpots[swap], OpenGroundSpots[i]);
        }
    }

    private static void PlaceWeaponsThroughoutScene(Vector3 fallbackOrigin)
    {
        for (int i = 0; i < BuildingSpots.Count; i++)
        {
            Vector3 s = BuildingSpots[i];
            if (s.y - SampleTerrainHeightOnly(s) <= 2.2f)
            {
                GroundLevelBuildingSpots.Add(s);
            }
        }

        PlaceSyringesThroughoutScene(fallbackOrigin);

        WeaponPickup[] pickups = FindObjectsByType<WeaponPickup>(FindObjectsSortMode.None);
        if (pickups.Length == 0) return;

        int bIdx = 0, oIdx = 0;
        int buildingShare = Mathf.CeilToInt(pickups.Length * 0.68f);

        for (int i = 0; i < pickups.Length; i++)
        {
            Vector3 surfaceSpot;
            if (i < buildingShare && BuildingSpots.Count > 0)
            {
                int pickIndex = BuildingSpots.Count > buildingShare
                    ? (bIdx * Mathf.Max(1, BuildingSpots.Count / buildingShare)) % BuildingSpots.Count
                    : bIdx % BuildingSpots.Count;
                surfaceSpot = BuildingSpots[pickIndex];
                bIdx++;
            }
            else if (OpenGroundSpots.Count > 0)
            {
                surfaceSpot = OpenGroundSpots[oIdx++ % OpenGroundSpots.Count];
            }
            else if (BuildingSpots.Count > 0)
            {
                surfaceSpot = BuildingSpots[bIdx++ % BuildingSpots.Count];
            }
            else
            {
                float angle = Mathf.Deg2Rad * (360f * i / pickups.Length);
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (6f + (i / 8) * 14f);
                surfaceSpot = SampleGroundPosition(fallbackOrigin + offset);
            }

            pickups[i].PlaceOnSurface(surfaceSpot);
        }
    }

    private static void PlaceSyringesThroughoutScene(Vector3 fallbackOrigin)
    {
        SyringePickup[] syringes = FindObjectsByType<SyringePickup>(FindObjectsSortMode.None);
        int buildingShare = Mathf.CeilToInt(syringes.Length * 0.68f);
        int bIdx = 0, oIdx = 0;

        for (int i = 0; i < syringes.Length; i++)
        {
            Vector3 spot;
            if (i < buildingShare && BuildingSpots.Count > 0)
            {
                spot = BuildingSpots[(bIdx * 3) % BuildingSpots.Count];
                bIdx++;
            }
            else if (OpenGroundSpots.Count > 0)
            {
                spot = OpenGroundSpots[oIdx++ % OpenGroundSpots.Count];
            }
            else
            {
                spot = SampleGroundPosition(fallbackOrigin + new Vector3((i % 12) * 2f, 0f, (i / 12) * 2f));
            }

            syringes[i].PlaceOnSurface(spot);
        }
    }

    public static bool TryFindBuildingSpotInBand(
        Vector3 playerPos, float minDist, float maxDist, System.Func<Vector3, bool> isValidSpot, out Vector3 spot)
    {
        spot = Vector3.zero;
        int count = GroundLevelBuildingSpots.Count;
        if (count == 0) return false;

        float minSq = minDist * minDist;
        float maxSq = maxDist * maxDist;
        int start = UnityEngine.Random.Range(0, count);

        for (int i = 0; i < count; i++)
        {
            Vector3 candidate = GroundLevelBuildingSpots[(start + i) % count];
            Vector3 flat = candidate - playerPos;
            flat.y = 0f;
            float sq = flat.sqrMagnitude;
            if (sq < minSq || sq > maxSq) continue;

            Vector3 snapped = SnapToExactGround(candidate);
            if (HasWater && snapped.y < WaterLevelY + 0.45f) continue;

            if (isValidSpot == null || isValidSpot(snapped))
            {
                spot = snapped;
                return true;
            }
        }

        return false;
    }

    public static bool TrySampleDryZombiePoint(Vector3 candidateXZ, out Vector3 groundPos)
    {
        float terrainY = SampleTerrainHeightOnly(candidateXZ);
        bool hasTerrain = Terrain.activeTerrain != null;
        float probeStartY = hasTerrain ? terrainY + 8f : candidateXZ.y + 80f;
        float probeDistance = hasTerrain ? 24f : 200f;

        // EnvironmentMask excludes Player, Zombie, Pickup (weapons + syringes), Vehicle (motorcycle), and triggers.
        int hits = Physics.RaycastNonAlloc(
            new Vector3(candidateXZ.x, probeStartY, candidateXZ.z),
            Vector3.down,
            ProbeBuffer,
            probeDistance,
            GameLayers.EnvironmentMask,
            QueryTriggerInteraction.Ignore);

        float bestY = float.MinValue;
        bool found = false;

        for (int i = 0; i < hits; i++)
        {
            RaycastHit hit = ProbeBuffer[i];
            if (hit.collider == null || hit.normal.y < 0.72f) continue;
            if (hasTerrain && hit.point.y - terrainY > 3.5f) continue;

            if (hit.point.y > bestY)
            {
                bestY = hit.point.y;
                found = true;
            }
        }

        if (!found)
        {
            if (!hasTerrain)
            {
                groundPos = Vector3.zero;
                return false;
            }
            groundPos = new Vector3(candidateXZ.x, terrainY, candidateXZ.z);
        }
        else
        {
            groundPos = new Vector3(candidateXZ.x, bestY, candidateXZ.z);
        }

        if (HasWater && groundPos.y < WaterLevelY + 0.45f) return false;

        // Check the full zombie body, not one chest-height sphere: a zombie must never spawn inside a solid.
        if (ObstacleGuard.BodyBlockedAt(groundPos, 0.35f, 1.8f))
        {
            return false;
        }

        return true;
    }

    public static bool TryGetWaterSurfaceAt(Vector3 worldPos, out float waterSurfaceY)
    {
        waterSurfaceY = WaterLevelY;
        if (!HasWater) return false;

        const float seamMargin = 0.35f;
        bool matched = false;
        float bestSurfaceY = float.MinValue;

        for (int i = 0; i < WaterSurfaces.Count; i++)
        {
            Bounds b = WaterSurfaces[i].Bounds;
            if (worldPos.x >= b.min.x - seamMargin && worldPos.x <= b.max.x + seamMargin &&
                worldPos.z >= b.min.z - seamMargin && worldPos.z <= b.max.z + seamMargin)
            {
                if (!matched || WaterSurfaces[i].SurfaceY > bestSurfaceY)
                {
                    bestSurfaceY = WaterSurfaces[i].SurfaceY;
                    matched = true;
                }
            }
        }

        if (matched)
        {
            waterSurfaceY = bestSurfaceY;
            return true;
        }

        if (TryGetTerrainBounds(out Vector3 tOrigin, out Vector3 tSize) &&
            worldPos.x >= tOrigin.x && worldPos.x <= tOrigin.x + tSize.x &&
            worldPos.z >= tOrigin.z && worldPos.z <= tOrigin.z + tSize.z &&
            SampleTerrainHeightOnly(worldPos) < WaterLevelY - 0.35f)
        {
            waterSurfaceY = WaterLevelY;
            return true;
        }

        return false;
    }

    public static bool IsDeepWaterAt(Vector3 worldPos, out float waterSurfaceY)
    {
        if (!TryGetWaterSurfaceAt(worldPos, out waterSurfaceY)) return false;
        float groundBelow = SampleGroundBelowIgnoringActors(worldPos, 1.4f);
        return groundBelow < waterSurfaceY - 0.62f && worldPos.y <= waterSurfaceY + 0.30f;
    }

    public static bool IsInWater(Vector3 worldPos, out float waterSurfaceY, out float depth)
    {
        depth = 0f;
        if (!TryGetWaterSurfaceAt(worldPos, out waterSurfaceY)) return false;
        if (worldPos.y > waterSurfaceY + 0.35f) return false;

        float groundBelow = SampleGroundBelowIgnoringActors(worldPos, 1.4f);
        depth = waterSurfaceY - groundBelow;
        return depth > 0.05f;
    }

    public static float SampleTerrainHeightAt(Vector3 worldPos) => SampleTerrainHeightOnly(worldPos);

    public static bool TryFindDryGroundPoint(Vector3 center, float minRadius, float maxRadius, out Vector3 dryPoint)
    {
        for (int attempt = 0; attempt < 28; attempt++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float radius = Random.Range(minRadius, maxRadius);
            Vector3 candidate = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;

            float terrainY = SampleTerrainHeightOnly(candidate);
            if (HasWater && terrainY < WaterLevelY + 0.45f) continue;

            Vector3 surface = SampleSurfaceBelow(new Vector3(candidate.x, terrainY + 4f, candidate.z));
            if (Mathf.Abs(surface.y - terrainY) < 1.3f && (!HasWater || surface.y >= WaterLevelY + 0.45f))
            {
                dryPoint = surface;
                return true;
            }
        }

        dryPoint = SampleGroundPosition(center);
        return !HasWater || dryPoint.y >= WaterLevelY + 0.4f;
    }

    public static Vector3 SampleSurfaceBelow(Vector3 probePos)
    {
        // EnvironmentMask ignores Player, Zombie, WeaponPickup, SyringePickup, and MotorcycleInteractable.
        int hits = Physics.RaycastNonAlloc(
            new Vector3(probePos.x, probePos.y + 1.25f, probePos.z),
            Vector3.down,
            ProbeBuffer,
            40f,
            GameLayers.EnvironmentMask,
            QueryTriggerInteraction.Ignore);

        float bestY = float.MinValue;
        bool found = false;

        for (int i = 0; i < hits; i++)
        {
            if (ProbeBuffer[i].collider != null && ProbeBuffer[i].normal.y >= 0.5f && ProbeBuffer[i].point.y > bestY)
            {
                bestY = ProbeBuffer[i].point.y;
                found = true;
            }
        }

        return found ? new Vector3(probePos.x, bestY, probePos.z) : SampleGroundPosition(probePos);
    }

    private static float SampleGroundBelowIgnoringActors(Vector3 pos, float probeUp)
    {
        int hits = Physics.RaycastNonAlloc(
            new Vector3(pos.x, pos.y + probeUp, pos.z),
            Vector3.down,
            ProbeBuffer,
            80f,
            GameLayers.EnvironmentMask,
            QueryTriggerInteraction.Ignore);

        float maxValidY = pos.y + 0.35f;
        float bestY = SampleTerrainHeightOnly(pos);
        for (int i = 0; i < hits; i++)
        {
            RaycastHit hit = ProbeBuffer[i];
            if (hit.collider != null && hit.normal.y >= 0.5f && hit.point.y <= maxValidY && hit.point.y > bestY)
            {
                bestY = hit.point.y;
            }
        }

        return bestY;
    }

    private static Vector3 SnapToExactGround(Vector3 candidate)
    {
        if (Physics.Raycast(new Vector3(candidate.x, candidate.y + 1.0f, candidate.z), Vector3.down, out RaycastHit hit, 4.0f, GameLayers.EnvironmentMask, QueryTriggerInteraction.Ignore))
        {
            return hit.point;
        }
        return SampleGroundPosition(candidate);
    }

    private static Vector3 SampleDrySpawnOrigin(Vector3 rawOrigin)
    {
        float terrainY = SampleTerrainHeightOnly(rawOrigin);
        Vector3 direct = SampleSurfaceBelow(new Vector3(rawOrigin.x, Mathf.Max(rawOrigin.y, terrainY) + 1.5f, rawOrigin.z));
        if (!HasWater || direct.y >= WaterLevelY + 0.45f) return direct;
        return TryFindDryGroundPoint(rawOrigin, 2f, 45f, out Vector3 dryPos) ? dryPos : direct;
    }

    private static Terrain TerrainAt(Vector3 p)
    {
        Terrain[] terrains = Terrain.activeTerrains;
        if (terrains != null)
        {
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain t = terrains[i];
                if (t == null || t.terrainData == null)
                {
                    continue;
                }

                Vector3 o = t.transform.position;
                Vector3 s = t.terrainData.size;
                if (p.x >= o.x && p.x <= o.x + s.x && p.z >= o.z && p.z <= o.z + s.z)
                {
                    return t;
                }
            }
        }

        // Outside every terrain there is no ground: report none (height 0, i.e. open water) instead of the nearest edge.
        return (terrains == null || terrains.Length == 0) ? Terrain.activeTerrain : null;
    }

    private static float SampleTerrainHeightOnly(Vector3 position)
    {
        Terrain terrain = TerrainAt(position);
        return terrain != null ? terrain.SampleHeight(position) + terrain.transform.position.y : 0f;
    }

    public static Vector3 SampleGroundPosition(Vector3 position)
    {
        Terrain terrain = TerrainAt(position);
        if (terrain != null)
        {
            return new Vector3(position.x, terrain.SampleHeight(position) + terrain.transform.position.y, position.z);
        }

        if (Physics.Raycast(new Vector3(position.x, position.y + 150f, position.z), Vector3.down, out RaycastHit hit, 400f, GameLayers.EnvironmentMask, QueryTriggerInteraction.Ignore))
        {
            return hit.point;
        }

        return new Vector3(position.x, 0f, position.z);
    }

    private static bool ContainsAny(string source, string[] tokens)
    {
        for (int i = 0; i < tokens.Length; i++)
        {
            if (source.IndexOf(tokens[i], System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }
        return false;
    }
}
