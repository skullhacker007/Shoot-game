using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Loads Flooded Grounds (Scene_A) additively as the playable world background,
/// strips legacy FPS/camera/blocker/duplicate-light components, upgrades water & top-only grass wind shaders,
/// ensures wood floors & porches have solid colliders, distributes weapons across buildings and open ground,
/// and exposes building/ground/water spatial queries for player and zombie AI.
/// </summary>
public class FloodedGroundsBackground : MonoBehaviour
{
    public const string ScenePath = "Assets/Flooded_Grounds/Scenes/Scene_A.unity";
    private const string SceneName = "Scene_A";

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
    private static readonly RaycastHit[] ProbeBuffer = new RaycastHit[12];

    private static readonly string[] BuildingTokens =
    {
        "BrickHouse", "Villa", "Cabin", "Church", "IndBuilding", "Porch", "Balcony", "Floor", "Roof", "Stairs", "Wood", "Bridge", "Platform", "Deck", "Dock"
    };
    private static readonly string[] ExcludedBuildingTokens =
    {
        "Window", "Glass", "Door", "Water", "Trigger", "Blocker"
    };
    private static readonly string[] WalkableSurfaceTokens =
    {
        "Floor", "Wood", "Deck", "Dock", "Bridge", "Porch", "Platform", "Stairs", "Roof"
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

    public static IReadOnlyList<Material> GetWarmupMaterials() => WarmupMaterials;

    /// <summary>Returns cached walkable building positions across Scene_A for map/navigation overlays.</summary>
    public static IReadOnlyList<Vector3> GetBuildingSpots() => BuildingSpots;

    /// <summary>Returns the world-space XZ origin and total size of the active terrain, if loaded.</summary>
    public static bool TryGetTerrainBounds(out Vector3 origin, out Vector3 size)
    {
        Terrain terrain = Terrain.activeTerrain;
        if (terrain != null && terrain.terrainData != null)
        {
            origin = terrain.transform.position;
            size = terrain.terrainData.size;
            return true;
        }

        origin = Vector3.zero;
        size = new Vector3(1024f, 0f, 1024f);
        return false;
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

        for (int i = 0; i < roots.Length; i++)
        {
            GameObject root = roots[i];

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

            CharController_Motor motor = root.GetComponentInChildren<CharController_Motor>(true);
            if (motor != null)
            {
                spawnOrigin = motor.transform.position;
                Destroy(motor.gameObject);
                continue;
            }

            foreach (FPSDisplay fps in root.GetComponentsInChildren<FPSDisplay>(true))
            {
                Destroy(fps);
            }

            foreach (UnityEngine.PostProcessing.PostProcessingBehaviour pp in root.GetComponentsInChildren<UnityEngine.PostProcessing.PostProcessingBehaviour>(true))
            {
                Destroy(pp);
            }

            // Remove Flooded Grounds invisible boundary blocker cubes so the player can travel freely.
            foreach (DisableRenderer blocker in root.GetComponentsInChildren<DisableRenderer>(true))
            {
                Destroy(blocker.gameObject);
            }

            // Disable duplicate directional lights in Scene_A; SampleScene provides the single directional light.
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

                if (urpTerrain != null && (terrain.materialTemplate == null || terrain.materialTemplate.shader != urpTerrain))
                {
                    terrain.materialTemplate = new Material(urpTerrain);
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

                if (IsWaterObject(renderer))
                {
                    RegisterWaterSurface(renderer);
                    sharedWaterMat ??= BuildRealisticWaterMaterial(renderer.sharedMaterial, realisticWaterShader);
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

                Material[] mats = renderer.sharedMaterials;
                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null || mat.shader == null)
                    {
                        continue;
                    }

                    if (grassTopWindShader != null && IsGrassMaterial(renderer.gameObject.name, mat.name))
                    {
                        if (!materialCache.TryGetValue(mat, out Material windGrass))
                        {
                            windGrass = BuildTopWindGrassMaterial(mat, grassTopWindShader);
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
                        converted = ConvertStandardToUrp(mat, urpLit);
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
        bool hasNegativeScale = lossy.x <= 0f || lossy.y <= 0f || lossy.z <= 0f;
        bool isCombinedMesh = sharedMesh.name.IndexOf("Combined", System.StringComparison.OrdinalIgnoreCase) >= 0;

        // Guarantee wood paths, porches, and decks have solid collision without BoxCollider scale/combined-mesh warnings.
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

    private static bool IsWaterObject(Renderer renderer)
    {
        string objName = renderer.gameObject.name;
        if (objName.IndexOf("Water", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return true;
        }

        Material[] mats = renderer.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] != null && mats[i].name.IndexOf("Water", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    private static void RegisterWaterSurface(Renderer renderer)
    {
        WaterFloat waterFloat = renderer.GetComponent<WaterFloat>();
        float surfaceY = waterFloat != null ? waterFloat.WaterHeight : renderer.bounds.max.y;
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

    private static Material BuildRealisticWaterMaterial(Material sourceMat, Shader waterShader)
    {
        if (waterShader == null)
        {
            return sourceMat;
        }

        Material mat = new Material(waterShader) { name = "FloodedWater_URP" };
        if (sourceMat != null)
        {
            if (sourceMat.HasProperty("_BumpMap") && sourceMat.GetTexture("_BumpMap") != null)
            {
                mat.SetTexture("_BumpMap", sourceMat.GetTexture("_BumpMap"));
            }
            if (sourceMat.HasProperty("_BumpMap2") && sourceMat.GetTexture("_BumpMap2") != null)
            {
                mat.SetTexture("_BumpMap2", sourceMat.GetTexture("_BumpMap2"));
            }
            else if (sourceMat.HasProperty("_BumpMap") && sourceMat.GetTexture("_BumpMap") != null)
            {
                mat.SetTexture("_BumpMap2", sourceMat.GetTexture("_BumpMap"));
            }
        }

        return mat;
    }

    private static bool IsGrassMaterial(string objectName, string materialName)
    {
        return materialName.IndexOf("Grass", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               objectName.IndexOf("Grass", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static Material BuildTopWindGrassMaterial(Material sourceMat, Shader grassShader)
    {
        Material windMat = new Material(grassShader)
        {
            name = sourceMat.name + "_TopWindURP",
            enableInstancing = true
        };

        Texture baseTex = sourceMat.HasProperty("_BaseMap") ? sourceMat.GetTexture("_BaseMap") : null;
        if (baseTex == null && sourceMat.HasProperty("_MainTex"))
        {
            baseTex = sourceMat.GetTexture("_MainTex");
        }
        if (baseTex != null)
        {
            windMat.SetTexture("_BaseMap", baseTex);
        }

        Color tint = sourceMat.HasProperty("_BaseColor")
            ? sourceMat.GetColor("_BaseColor")
            : (sourceMat.HasProperty("_Color") ? sourceMat.GetColor("_Color") : Color.white);
        tint = Color.Lerp(tint, new Color(0.66f, 0.79f, 0.52f, 1f), 0.35f);
        windMat.SetColor("_BaseColor", tint);

        float cutoff = sourceMat.HasProperty("_Cutoff") ? sourceMat.GetFloat("_Cutoff") : 0.45f;
        windMat.SetFloat("_Cutoff", Mathf.Clamp(cutoff, 0.25f, 0.65f));
        return windMat;
    }

    private static Material ConvertStandardToUrp(Material mat, Shader urpLit)
    {
        Material converted = new Material(urpLit)
        {
            name = mat.name + "_URP",
            enableInstancing = true
        };

        if (mat.HasProperty("_MainTex"))
        {
            converted.SetTexture("_BaseMap", mat.GetTexture("_MainTex"));
            converted.SetTextureScale("_BaseMap", mat.GetTextureScale("_MainTex"));
            converted.SetTextureOffset("_BaseMap", mat.GetTextureOffset("_MainTex"));
        }
        if (mat.HasProperty("_BumpMap"))
        {
            Texture bump = mat.GetTexture("_BumpMap");
            if (bump != null)
            {
                converted.SetTexture("_BumpMap", bump);
                converted.EnableKeyword("_NORMALMAP");
            }
        }
        if (mat.HasProperty("_Color"))
        {
            converted.SetColor("_BaseColor", mat.GetColor("_Color"));
        }

        float mode = mat.HasProperty("_Mode") ? mat.GetFloat("_Mode") : 0f;
        bool isCutout = Mathf.Approximately(mode, 1f) || mat.IsKeywordEnabled("_ALPHATEST_ON");
        bool isTransparent = mode >= 1.5f;

        if (isTransparent)
        {
            converted.SetFloat("_Surface", 1f);
            converted.SetFloat("_Blend", 0f);
            converted.SetFloat("_AlphaClip", 0f);
            converted.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            converted.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            converted.SetFloat("_ZWrite", 0f);
            converted.DisableKeyword("_ALPHATEST_ON");
            converted.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            converted.SetOverrideTag("RenderType", "Transparent");
            converted.renderQueue = (int)RenderQueue.Transparent;
        }
        else if (isCutout && mat.HasProperty("_Cutoff"))
        {
            converted.SetFloat("_AlphaClip", 1f);
            converted.SetFloat("_Cutoff", mat.GetFloat("_Cutoff"));
            converted.EnableKeyword("_ALPHATEST_ON");
            converted.SetOverrideTag("RenderType", "TransparentCutout");
            converted.renderQueue = (int)RenderQueue.AlphaTest;
        }
        else
        {
            converted.SetFloat("_AlphaClip", 0f);
            converted.DisableKeyword("_ALPHATEST_ON");
        }

        return converted;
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
            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.transform.position = groundedOrigin;
            if (cc != null) cc.enabled = true;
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

                // Sample center + 2 interior offsets directly against THIS collider so ceilings above never hide interior wood floors.
                Vector3[] candidates =
                {
                    new Vector3(b.center.x, b.max.y + 0.5f, b.center.z),
                    new Vector3(b.center.x + b.extents.x * 0.35f, b.max.y + 0.5f, b.center.z),
                    new Vector3(b.center.x, b.max.y + 0.5f, b.center.z + b.extents.z * 0.35f),
                };

                for (int k = 0; k < candidates.Length; k++)
                {
                    Ray ray = new Ray(candidates[k], Vector3.down);
                    if (!col.Raycast(ray, out RaycastHit hit, b.size.y + 1.5f))
                    {
                        continue;
                    }

                    if (hit.normal.y < 0.78f || (HasWater && hit.point.y < WaterLevelY + 0.35f))
                    {
                        continue;
                    }

                    float terrainY = SampleTerrainHeightOnly(hit.point);
                    if (hit.point.y - terrainY > 8.5f)
                    {
                        continue;
                    }

                    if (Physics.Raycast(hit.point + Vector3.up * 0.25f, Vector3.up, 1.35f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        continue;
                    }

                    // Ensure we stay above any underlying renderer bounds of thin planks.
                    Renderer colRenderer = col.GetComponent<Renderer>();
                    float surfaceY = colRenderer != null ? Mathf.Max(hit.point.y, colRenderer.bounds.max.y - 0.04f) : hit.point.y;
                    Vector3 spot = new Vector3(hit.point.x, surfaceY, hit.point.z);

                    bool isPreferredWoodFloor = ContainsAny(name, WalkableSurfaceTokens);
                    if (isPreferredWoodFloor)
                    {
                        prioritizedBuildingSpots.Add(spot);
                    }
                    else
                    {
                        BuildingSpots.Add(spot);
                    }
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

        // Combine wood/floor spots first with general building spots, keeping clean >= 7m separation.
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

            if (!tooClose)
            {
                dest.Add(source[i]);
            }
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
                if (HasWater && terrainY < WaterLevelY + 0.45f)
                {
                    continue;
                }

                Vector3 surface = SampleSurfaceBelow(new Vector3(candidate.x, terrainY + 2.5f, candidate.z));
                if (Mathf.Abs(surface.y - terrainY) < 1.2f && !Physics.CheckSphere(surface + Vector3.up * 0.9f, 0.45f, ~0, QueryTriggerInteraction.Ignore))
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

        // Shuffle open ground spots so every region of the map gets coverage evenly.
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
            float tY = SampleTerrainHeightOnly(s);
            if (s.y - tY <= 2.2f)
            {
                GroundLevelBuildingSpots.Add(s);
            }
        }

        PlaceSyringesThroughoutScene(fallbackOrigin);
        PlaceMotorcycleOnOpenGround(fallbackOrigin);

        WeaponPickup[] pickups = FindObjectsByType<WeaponPickup>(FindObjectsSortMode.None);
        if (pickups.Length == 0)
        {
            return;
        }

        int bIdx = 0;
        int oIdx = 0;
        int buildingShare = Mathf.CeilToInt(pickups.Length * 0.68f);

        for (int i = 0; i < pickups.Length; i++)
        {
            Vector3 surfaceSpot;
            if (i < buildingShare && BuildingSpots.Count > 0)
            {
                // Stride across all distinct buildings throughout the scene instead of clustering only on nearby ones.
                int pickIndex = BuildingSpots.Count > buildingShare
                    ? (bIdx * Mathf.Max(1, BuildingSpots.Count / buildingShare)) % BuildingSpots.Count
                    : bIdx % BuildingSpots.Count;
                surfaceSpot = BuildingSpots[pickIndex];
                bIdx++;
            }
            else if (OpenGroundSpots.Count > 0)
            {
                surfaceSpot = OpenGroundSpots[oIdx % OpenGroundSpots.Count];
                oIdx++;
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

    /// <summary>Places the single rideable motorcycle on open ground well away from the player's spawn.</summary>
    private static void PlaceMotorcycleOnOpenGround(Vector3 fallbackOrigin)
    {
        const float minDistance = 60f;
        float minSq = minDistance * minDistance;

        Vector3 spot = SampleGroundPosition(fallbackOrigin + Vector3.forward * minDistance);
        for (int i = 0; i < OpenGroundSpots.Count; i++)
        {
            if ((OpenGroundSpots[i] - fallbackOrigin).sqrMagnitude >= minSq)
            {
                spot = OpenGroundSpots[i];
                break;
            }
        }

        MotorcycleInteractable.Create(spot);
    }

    /// <summary>Spreads syringe pickups over buildings and open ground, mirroring the weapon distribution.</summary>
    private static void PlaceSyringesThroughoutScene(Vector3 fallbackOrigin)
    {
        SyringePickup[] syringes = FindObjectsByType<SyringePickup>(FindObjectsSortMode.None);
        int buildingShare = Mathf.CeilToInt(syringes.Length * 0.68f);
        int bIdx = 0;
        int oIdx = 0;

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
                spot = OpenGroundSpots[oIdx % OpenGroundSpots.Count];
                oIdx++;
            }
            else
            {
                spot = SampleGroundPosition(fallbackOrigin + new Vector3((i % 12) * 2f, 0f, (i / 12) * 2f));
            }

            syringes[i].PlaceOnSurface(spot);
        }
    }

    public static bool TryFindBuildingSpotInBand(
        Vector3 playerPos,
        float minDist,
        float maxDist,
        System.Func<Vector3, bool> isValidSpot,
        out Vector3 spot)
    {
        spot = Vector3.zero;
        int count = GroundLevelBuildingSpots.Count;
        if (count == 0)
        {
            return false;
        }

        float minSq = minDist * minDist;
        float maxSq = maxDist * maxDist;
        int start = UnityEngine.Random.Range(0, count);

        for (int i = 0; i < count; i++)
        {
            Vector3 candidate = GroundLevelBuildingSpots[(start + i) % count];
            Vector3 flat = candidate - playerPos;
            flat.y = 0f;
            float sq = flat.sqrMagnitude;
            if (sq < minSq || sq > maxSq)
            {
                continue;
            }

            Vector3 snapped = SnapToExactGround(candidate);
            if (HasWater && snapped.y < WaterLevelY + 0.45f)
            {
                continue;
            }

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

        int hits = Physics.RaycastNonAlloc(
            new Vector3(candidateXZ.x, probeStartY, candidateXZ.z),
            Vector3.down,
            ProbeBuffer,
            probeDistance,
            ~0,
            QueryTriggerInteraction.Ignore);

        float bestY = float.MinValue;
        bool found = false;

        for (int i = 0; i < hits; i++)
        {
            RaycastHit hit = ProbeBuffer[i];
            Collider col = hit.collider;
            if (col == null ||
                col.GetComponentInParent<HumanController>() != null ||
                col.GetComponentInParent<ZombieAI>() != null ||
                col.GetComponentInParent<WeaponPickup>() != null)
            {
                continue;
            }

            if (hit.normal.y < 0.72f)
            {
                continue;
            }

            if (hasTerrain && hit.point.y - terrainY > 3.5f)
            {
                continue;
            }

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

        if (HasWater && groundPos.y < WaterLevelY + 0.45f)
        {
            return false;
        }

        if (Physics.CheckSphere(groundPos + Vector3.up * 1.05f, 0.38f, ~0, QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        return true;
    }

    public static Vector3 GetZombieSpawnPoint(int slotIndex, Vector3 avoidCenter, float minDistFromCenter = 12f)
    {
        float minDistSq = minDistFromCenter * minDistFromCenter;

        // Place ~35% of zombies at grounded building entrances/porches/floors (<= 2.2m above terrain so none fall from high roofs)
        if (slotIndex % 3 == 0 && GroundLevelBuildingSpots.Count > 0)
        {
            for (int probe = 0; probe < GroundLevelBuildingSpots.Count; probe++)
            {
                int idx = (slotIndex * 5 + probe) % GroundLevelBuildingSpots.Count;
                Vector3 spot = GroundLevelBuildingSpots[idx];
                if ((spot - avoidCenter).sqrMagnitude >= minDistSq)
                {
                    return SnapToExactGround(spot);
                }
            }
        }

        // Place ~65% across all empty open ground areas throughout the entire Flooded Grounds terrain.
        if (OpenGroundSpots.Count > 0)
        {
            for (int probe = 0; probe < OpenGroundSpots.Count; probe++)
            {
                int idx = (slotIndex * 7 + probe) % OpenGroundSpots.Count;
                Vector3 open = OpenGroundSpots[idx];
                if ((open - avoidCenter).sqrMagnitude >= minDistSq)
                {
                    return SnapToExactGround(open);
                }
            }
        }

        int band = slotIndex % 3;
        float minR = Mathf.Max(minDistFromCenter, band == 0 ? 14f : (band == 1 ? 35f : 68f));
        float maxR = Mathf.Max(minR + 12f, band == 0 ? 32f : (band == 1 ? 65f : 135f));
        if (TryFindDryGroundPoint(avoidCenter, minR, maxR, out Vector3 dryPos))
        {
            return SnapToExactGround(dryPos);
        }

        float angle = Mathf.Deg2Rad * (29f * slotIndex);
        return SnapToExactGround(SampleGroundPosition(avoidCenter + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Random.Range(minR, maxR)));
    }

    private static Vector3 SnapToExactGround(Vector3 candidate)
    {
        if (Physics.Raycast(new Vector3(candidate.x, candidate.y + 1.0f, candidate.z), Vector3.down, out RaycastHit hit, 4.0f, ~0, QueryTriggerInteraction.Ignore))
        {
            return hit.point;
        }
        return SampleGroundPosition(candidate);
    }

    private static bool ContainsAny(string source, string[] tokens)
    {
        for (int i = 0; i < tokens.Length; i++)
        {
            if (source.IndexOf(tokens[i], System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }
        return false;
    }

    private static Vector3 SampleDrySpawnOrigin(Vector3 rawOrigin)
    {
        float terrainY = SampleTerrainHeightOnly(rawOrigin);
        Vector3 probeStart = new Vector3(rawOrigin.x, Mathf.Max(rawOrigin.y, terrainY) + 1.5f, rawOrigin.z);
        Vector3 direct = SampleSurfaceBelow(probeStart);
        if (!HasWater || direct.y >= WaterLevelY + 0.45f)
        {
            return direct;
        }

        return TryFindDryGroundPoint(rawOrigin, 2f, 45f, out Vector3 dryPos) ? dryPos : direct;
    }

    /// <summary>Returns true if a water surface covers the given XZ point and outputs its surface elevation.</summary>
    public static bool TryGetWaterSurfaceAt(Vector3 worldPos, out float waterSurfaceY)
    {
        waterSurfaceY = WaterLevelY;
        if (!HasWater)
        {
            return false;
        }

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

        // Cover small gaps between water meshes when terrain itself sits below the main basin waterline.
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
        if (!TryGetWaterSurfaceAt(worldPos, out waterSurfaceY))
        {
            return false;
        }

        float groundBelow = SampleGroundBelowIgnoringCharacters(worldPos, 1.4f);
        return groundBelow < waterSurfaceY - 0.62f && worldPos.y <= waterSurfaceY + 0.30f;
    }

    /// <summary>Returns true when standing or wading in water, along with water surface Y and depth below surface.</summary>
    public static bool IsInWater(Vector3 worldPos, out float waterSurfaceY, out float depth)
    {
        depth = 0f;
        if (!TryGetWaterSurfaceAt(worldPos, out waterSurfaceY))
        {
            return false;
        }

        if (worldPos.y > waterSurfaceY + 0.35f)
        {
            return false;
        }

        float groundBelow = SampleGroundBelowIgnoringCharacters(worldPos, 1.4f);
        depth = waterSurfaceY - groundBelow;
        return depth > 0.05f;
    }

    /// <summary>Returns the terrain height directly at worldPos XZ (ignoring characters and meshes).</summary>
    public static float SampleTerrainHeightAt(Vector3 worldPos) => SampleTerrainHeightOnly(worldPos);

    public static bool TryFindDryGroundPoint(Vector3 center, float minRadius, float maxRadius, out Vector3 dryPoint)
    {
        for (int attempt = 0; attempt < 28; attempt++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float radius = Random.Range(minRadius, maxRadius);
            Vector3 candidate = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;

            float terrainY = SampleTerrainHeightOnly(candidate);
            if (HasWater && terrainY < WaterLevelY + 0.45f)
            {
                continue;
            }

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

    /// <summary>Samples the exact highest solid floor, wood deck, porch, or ground surface below probePos.</summary>
    public static Vector3 SampleSurfaceBelow(Vector3 probePos)
    {
        int hits = Physics.RaycastNonAlloc(new Vector3(probePos.x, probePos.y + 1.25f, probePos.z), Vector3.down, ProbeBuffer, 40f, ~0, QueryTriggerInteraction.Ignore);
        float bestY = float.MinValue;
        bool found = false;

        for (int i = 0; i < hits; i++)
        {
            Collider col = ProbeBuffer[i].collider;
            if (col == null ||
                col.GetComponentInParent<HumanController>() != null ||
                col.GetComponentInParent<ZombieAI>() != null ||
                col.GetComponentInParent<WeaponPickup>() != null)
            {
                continue;
            }

            if (ProbeBuffer[i].normal.y >= 0.5f && ProbeBuffer[i].point.y > bestY)
            {
                bestY = ProbeBuffer[i].point.y;
                found = true;
            }
        }

        if (found)
        {
            return new Vector3(probePos.x, bestY, probePos.z);
        }

        return SampleGroundPosition(probePos);
    }

    private static float SampleGroundBelowIgnoringCharacters(Vector3 pos, float probeUp)
    {
        int hits = Physics.RaycastNonAlloc(new Vector3(pos.x, pos.y + probeUp, pos.z), Vector3.down, ProbeBuffer, 80f, ~0, QueryTriggerInteraction.Ignore);
        float bestY = SampleTerrainHeightOnly(pos);

        for (int i = 0; i < hits; i++)
        {
            Collider col = ProbeBuffer[i].collider;
            if (col == null || col.GetComponentInParent<HumanController>() != null || col.GetComponentInParent<ZombieAI>() != null)
            {
                continue;
            }

            if (ProbeBuffer[i].point.y > bestY)
            {
                bestY = ProbeBuffer[i].point.y;
            }
        }

        return bestY;
    }

    private static float SampleTerrainHeightOnly(Vector3 position)
    {
        Terrain terrain = Terrain.activeTerrain;
        if (terrain != null)
        {
            return terrain.SampleHeight(position) + terrain.transform.position.y;
        }
        return 0f;
    }

    public static Vector3 SampleGroundPosition(Vector3 position)
    {
        Terrain terrain = Terrain.activeTerrain;
        if (terrain != null)
        {
            float y = terrain.SampleHeight(position) + terrain.transform.position.y;
            return new Vector3(position.x, y, position.z);
        }

        if (Physics.Raycast(new Vector3(position.x, position.y + 150f, position.z), Vector3.down, out RaycastHit hit, 400f, ~0, QueryTriggerInteraction.Ignore))
        {
            return hit.point;
        }

        return new Vector3(position.x, 0f, position.z);
    }
}
