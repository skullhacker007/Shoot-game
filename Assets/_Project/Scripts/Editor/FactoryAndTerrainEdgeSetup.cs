#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Shoot.EditorTools
{
    public class FactoryAndTerrainEdgeWindow : EditorWindow
    {
        private const string ScenePath = "Assets/Flooded_Grounds/Scenes/Scene_A.unity";
        private const string FactoryPrefabPath = "Assets/Flooded_Grounds/Prefabs/Backgrounds/BGR_Factory_A.prefab";
        private const string GroupName = "Random_BGR_Factory_A";

        private int factoryCount = 8;
        private float minSpacing = 55f;
        private float minHeightAboveWater = 2.5f;
        private float maxSlopeDegrees = 14f;
        private float groundSinkOffset = 0.25f;
        private float borderMargin = 40f;
        private int seed = 12345;

        private float waterLevelY = 15.6f;
        private bool autoDetectWater = true;
        private float maxShoreHeightAboveWater = 4.0f;
        private int blendWidthSamples = 18;
        private bool slopeOuterTerrainBorders = true;
        private float uniformWaterDepth = 3.0f;
        private float shoreClearanceAboveWater = 0.25f;
        private bool removeSmallWaterSpikes = true;
        private int minIslandAreaSamples = 2500;
        private int outerBorderSubmergeSamples = 12;
        private int shorelineSmoothPasses = 3;

        private bool autoGroundAfterReshape = true;
        private float floatGapTolerance = 0.15f;
        private float baseEmbedDepth = 0.08f;

        private float islandRadiusMeters = 360f;
        private float coastTransitionMeters = 60f;
        private float plateauHeightAboveWater = 2.5f;
        private float edgeOrganicVariation = 0.0f;
        private int islandSmoothPasses = 0;

        [MenuItem("Tools/Scene_A/Factory & Coastline Tool")]
        public static void OpenWindow()
        {
            var win = GetWindow<FactoryAndTerrainEdgeWindow>("Factory & Coastline");
            win.minSize = new Vector2(360f, 380f);
            win.Show();
        }

        [MenuItem("Tools/Scene_A/Place Random BGR_Factory_A")]
        public static void QuickPlaceFactories()
        {
            var win = CreateInstance<FactoryAndTerrainEdgeWindow>();
            win.PlaceRandomFactories();
            DestroyImmediate(win);
        }

        [MenuItem("Tools/Scene_A/Flatten Land Edges Into Water")]
        public static void QuickFlattenEdges()
        {
            var win = CreateInstance<FactoryAndTerrainEdgeWindow>();
            win.FlattenLandEdges();
            DestroyImmediate(win);
        }

        [MenuItem("Tools/Scene_A/Ground Floating Items")]
        public static void QuickGroundFloatingItems()
        {
            var win = CreateInstance<FactoryAndTerrainEdgeWindow>();
            win.GroundFloatingItems();
            DestroyImmediate(win);
        }

        [MenuItem("Tools/Scene_A/Shape Circular Island")]
        public static void QuickShapeCircularIsland()
        {
            var win = CreateInstance<FactoryAndTerrainEdgeWindow>();
            win.ShapeCircularIsland();
            DestroyImmediate(win);
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("BGR_Factory_A Placement", EditorStyles.boldLabel);
            factoryCount = EditorGUILayout.IntSlider("Factory Count", factoryCount, 1, 40);
            minSpacing = EditorGUILayout.Slider("Min Spacing (m)", minSpacing, 15f, 150f);
            minHeightAboveWater = EditorGUILayout.Slider("Min Height Above Water (m)", minHeightAboveWater, 0.5f, 15f);
            maxSlopeDegrees = EditorGUILayout.Slider("Max Slope (deg)", maxSlopeDegrees, 3f, 35f);
            groundSinkOffset = EditorGUILayout.Slider("Ground Sink Offset (m)", groundSinkOffset, 0f, 3f);
            borderMargin = EditorGUILayout.Slider("Terrain Border Margin (m)", borderMargin, 0f, 150f);
            seed = EditorGUILayout.IntField("Random Seed", seed);

            if (GUILayout.Button("Place Random BGR_Factory_A"))
            {
                PlaceRandomFactories();
            }

            if (GUILayout.Button("Clear Placed Random BGR_Factory_A"))
            {
                ClearRandomFactories();
            }

            EditorGUILayout.Space(12f);
            EditorGUILayout.LabelField("Land Edges Into Water", EditorStyles.boldLabel);
            autoDetectWater = EditorGUILayout.Toggle("Auto-Detect Water Y", autoDetectWater);
            using (new EditorGUI.DisabledScope(autoDetectWater))
            {
                waterLevelY = EditorGUILayout.FloatField("Water Level Y", waterLevelY);
            }
            maxShoreHeightAboveWater = EditorGUILayout.Slider("Max Shore Height (m)", maxShoreHeightAboveWater, 0.5f, 12f);
            blendWidthSamples = EditorGUILayout.IntSlider("Blend Width (samples)", blendWidthSamples, 4, 64);
            slopeOuterTerrainBorders = EditorGUILayout.Toggle("Slope Outer Borders Into Water", slopeOuterTerrainBorders);
            uniformWaterDepth = EditorGUILayout.Slider("Uniform Water Depth (m)", uniformWaterDepth, 0.5f, 12f);
            shoreClearanceAboveWater = EditorGUILayout.Slider("Shore Overlap Clearance (m)", shoreClearanceAboveWater, 0f, 1.5f);
            removeSmallWaterSpikes = EditorGUILayout.Toggle("Remove Small Water Spikes", removeSmallWaterSpikes);
            using (new EditorGUI.DisabledScope(!removeSmallWaterSpikes))
            {
                minIslandAreaSamples = EditorGUILayout.IntSlider("Min Island Area (samples)", minIslandAreaSamples, 200, 10000);
            }
            outerBorderSubmergeSamples = EditorGUILayout.IntSlider("Outer Border Submerge (samples)", outerBorderSubmergeSamples, 4, 48);
            shorelineSmoothPasses = EditorGUILayout.IntSlider("Shoreline Smooth Passes", shorelineSmoothPasses, 0, 8);

            if (GUILayout.Button("Flatten Land Edges Into Water"))
            {
                FlattenLandEdges();
            }

            EditorGUILayout.Space(12f);
            EditorGUILayout.LabelField("Grounding / Support (No Floating Items)", EditorStyles.boldLabel);
            autoGroundAfterReshape = EditorGUILayout.Toggle("Auto-Ground After Reshape", autoGroundAfterReshape);
            floatGapTolerance = EditorGUILayout.Slider("Float Gap Tolerance (m)", floatGapTolerance, 0.02f, 1.0f);
            baseEmbedDepth = EditorGUILayout.Slider("Base Embed Depth (m)", baseEmbedDepth, 0f, 0.5f);

            if (GUILayout.Button("Ground Floating Items (No Sky Items)"))
            {
                GroundFloatingItems();
            }

            EditorGUILayout.Space(12f);
            EditorGUILayout.LabelField("Circular Island Shape", EditorStyles.boldLabel);
            islandRadiusMeters = EditorGUILayout.Slider("Island Radius (m)", islandRadiusMeters, 150f, 470f);
            coastTransitionMeters = EditorGUILayout.Slider("Coast Transition Width (m)", coastTransitionMeters, 12f, 120f);
            plateauHeightAboveWater = EditorGUILayout.Slider("Plateau Height Above Water (m)", plateauHeightAboveWater, 0.5f, 15f);
            edgeOrganicVariation = EditorGUILayout.Slider("Organic Edge Variation", edgeOrganicVariation, 0f, 0.12f);
            islandSmoothPasses = EditorGUILayout.IntSlider("Coast Smooth Passes", islandSmoothPasses, 0, 6);

            if (GUILayout.Button("Shape Circular Island (Center of Water)", GUILayout.Height(26f)))
            {
                ShapeCircularIsland();
            }

            EditorGUILayout.Space(8f);
            if (GUILayout.Button("Run Both & Save Scene_A", GUILayout.Height(28f)))
            {
                FlattenLandEdges();
                PlaceRandomFactories();
            }
        }

        private Scene EnsureSceneAOpen()
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (scene.IsValid() && scene.isLoaded)
            {
                return scene;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return default;
            }

            return EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        private Terrain FindTerrain(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                Terrain t = root.GetComponentInChildren<Terrain>(true);
                if (t != null && t.terrainData != null)
                {
                    return t;
                }
            }
            return null;
        }

        private float ResolveWaterY(Scene scene)
        {
            if (!autoDetectWater)
            {
                return waterLevelY;
            }

            float bestArea = 0f;
            float bestY = 15.6f;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    string n = r.gameObject.name;
                    if (n.IndexOf("Water", System.StringComparison.OrdinalIgnoreCase) < 0) continue;

                    float area = r.bounds.size.x * r.bounds.size.z;
                    if (area > bestArea)
                    {
                        bestArea = area;
                        bestY = r.bounds.max.y;

                        Component wf = r.GetComponent("WaterFloat");
                        if (wf != null)
                        {
                            var f = wf.GetType().GetField("WaterHeight");
                            if (f != null && f.FieldType == typeof(float))
                            {
                                bestY = (float)f.GetValue(wf);
                            }
                        }
                    }
                }
            }

            waterLevelY = bestY;
            return bestY;
        }

        private void ClearRandomFactories()
        {
            Scene scene = EnsureSceneAOpen();
            if (!scene.IsValid()) return;

            int removed = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == GroupName)
                {
                    Undo.DestroyObjectImmediate(root);
                    removed++;
                }
            }

            if (removed > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            Debug.Log($"[FactoryAndCoastline] Cleared {removed} '{GroupName}' group(s).");
        }

        private void PlaceRandomFactories()
        {
            Scene scene = EnsureSceneAOpen();
            if (!scene.IsValid()) return;

            Terrain terrain = FindTerrain(scene);
            if (terrain == null)
            {
                Debug.LogError("[FactoryAndCoastline] No Terrain found in Scene_A.");
                return;
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FactoryPrefabPath);
            if (prefab == null)
            {
                Debug.LogError($"[FactoryAndCoastline] Prefab not found at {FactoryPrefabPath}.");
                return;
            }

            float waterY = ResolveWaterY(scene);
            TerrainData data = terrain.terrainData;
            Vector3 tPos = terrain.transform.position;
            Vector3 tSize = data.size;

            GameObject group = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == GroupName)
                {
                    group = root;
                    break;
                }
            }
            if (group == null)
            {
                group = new GameObject(GroupName);
                Undo.RegisterCreatedObjectUndo(group, "Create Random_BGR_Factory_A Group");
                SceneManager.MoveGameObjectToScene(group, scene);
            }

            var existingPositions = new List<Vector3>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t != null && t.name.IndexOf("BGR_Factory", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        existingPositions.Add(t.position);
                    }
                }
            }

            var rng = new System.Random(seed);
            int placed = 0;
            int maxAttempts = factoryCount * 150;

            float minX = tPos.x + borderMargin;
            float maxX = tPos.x + tSize.x - borderMargin;
            float minZ = tPos.z + borderMargin;
            float maxZ = tPos.z + tSize.z - borderMargin;

            for (int attempt = 0; attempt < maxAttempts && placed < factoryCount; attempt++)
            {
                float x = Mathf.Lerp(minX, maxX, (float)rng.NextDouble());
                float z = Mathf.Lerp(minZ, maxZ, (float)rng.NextDouble());
                float y = terrain.SampleHeight(new Vector3(x, 0f, z)) + tPos.y;

                if (y < waterY + minHeightAboveWater)
                {
                    continue;
                }

                float nx = Mathf.InverseLerp(tPos.x, tPos.x + tSize.x, x);
                float nz = Mathf.InverseLerp(tPos.z, tPos.z + tSize.z, z);
                Vector3 normal = data.GetInterpolatedNormal(nx, nz);
                float slope = Vector3.Angle(normal, Vector3.up);
                if (slope > maxSlopeDegrees)
                {
                    continue;
                }

                Vector3 candidate = new Vector3(x, y - groundSinkOffset, z);

                bool tooClose = false;
                for (int i = 0; i < existingPositions.Count; i++)
                {
                    Vector3 diff = existingPositions[i] - candidate;
                    diff.y = 0f;
                    if (diff.sqrMagnitude < minSpacing * minSpacing)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose)
                {
                    continue;
                }

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                Undo.RegisterCreatedObjectUndo(instance, "Place BGR_Factory_A");
                instance.transform.SetParent(group.transform, true);
                instance.transform.position = candidate;
                instance.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                instance.name = $"BGR_Factory_A_Rand_{placed + 1}";

                existingPositions.Add(candidate);
                placed++;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[FactoryAndCoastline] Placed {placed}/{factoryCount} BGR_Factory_A instance(s) in Scene_A (WaterY={waterY:F2}).");
        }

        private void FlattenLandEdges()
        {
            Scene scene = EnsureSceneAOpen();
            if (!scene.IsValid()) return;

            Terrain terrain = FindTerrain(scene);
            if (terrain == null)
            {
                Debug.LogError("[FactoryAndCoastline] No Terrain found in Scene_A.");
                return;
            }

            float waterY = ResolveWaterY(scene);
            TerrainData data = terrain.terrainData;
            int res = data.heightmapResolution;
            float baseY = terrain.transform.position.y;
            float sizeY = data.size.y;

            float waterNorm = Mathf.Clamp01((waterY - baseY) / sizeY);
            float maxShoreNorm = Mathf.Clamp01((waterY + maxShoreHeightAboveWater - baseY) / sizeY);
            float seabedNorm = Mathf.Clamp01((waterY - uniformWaterDepth - baseY) / sizeY);
            float overlapNorm = Mathf.Clamp01((waterY + shoreClearanceAboveWater - baseY) / sizeY);
            float minDryNorm = Mathf.Clamp01((waterY + Mathf.Max(shoreClearanceAboveWater + 0.1f, 0.35f) - baseY) / sizeY);

            Undo.RecordObject(data, "Flatten Land Edges & Uniform Seabed");

            float[,] heights = data.GetHeights(0, 0, res, res);
            int[,] dist = new int[res, res];
            var queue = new Queue<Vector2Int>(res * 8);

            const int INF = 1_000_000;
            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    bool isWaterOrOverlap = heights[z, x] <= overlapNorm;
                    bool isOuterBorder = slopeOuterTerrainBorders &&
                                         (x == 0 || z == 0 || x == res - 1 || z == res - 1);
                    if (isWaterOrOverlap || isOuterBorder)
                    {
                        dist[z, x] = 0;
                        queue.Enqueue(new Vector2Int(x, z));
                    }
                    else
                    {
                        dist[z, x] = INF;
                    }
                }
            }

            int[] dx = { -1, 1, 0, 0 };
            int[] dz = { 0, 0, -1, 1 };

            while (queue.Count > 0)
            {
                Vector2Int p = queue.Dequeue();
                int nextD = dist[p.y, p.x] + 1;
                if (nextD > blendWidthSamples) continue;

                for (int k = 0; k < 4; k++)
                {
                    int nx = p.x + dx[k];
                    int nz = p.y + dz[k];
                    if (nx < 0 || nz < 0 || nx >= res || nz >= res) continue;
                    if (nextD < dist[nz, nx])
                    {
                        dist[nz, nx] = nextD;
                        queue.Enqueue(new Vector2Int(nx, nz));
                    }
                }
            }

            float[,] output = (float[,])heights.Clone();
            int submergedFlattened = 0;
            int shoreAdjusted = 0;
            int outerSubmerged = 0;
            int spikesRemoved = 0;
            const float EPS = 1e-6f;

            // Pass 1: Flatten all water-covered areas, near-surface overlap bands, and outer border strips.
            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    float h = output[z, x];
                    bool inHardOuterBorder = slopeOuterTerrainBorders &&
                                             (x < outerBorderSubmergeSamples || z < outerBorderSubmergeSamples ||
                                              x >= res - outerBorderSubmergeSamples || z >= res - outerBorderSubmergeSamples);

                    if (inHardOuterBorder)
                    {
                        if (Mathf.Abs(h - seabedNorm) > EPS)
                        {
                            output[z, x] = seabedNorm;
                            outerSubmerged++;
                        }
                        continue;
                    }

                    if (h <= overlapNorm)
                    {
                        if (Mathf.Abs(h - seabedNorm) > EPS)
                        {
                            output[z, x] = seabedNorm;
                            submergedFlattened++;
                        }
                    }
                }
            }

            // Pass 2: Remove small disconnected terrain spikes/slivers poking out of open water.
            if (removeSmallWaterSpikes)
            {
                bool[,] visited = new bool[res, res];
                var comp = new List<Vector2Int>(512);
                var bfs = new Queue<Vector2Int>(512);

                for (int z = 0; z < res; z++)
                {
                    for (int x = 0; x < res; x++)
                    {
                        if (visited[z, x] || output[z, x] <= overlapNorm) continue;

                        comp.Clear();
                        bfs.Clear();
                        visited[z, x] = true;
                        bfs.Enqueue(new Vector2Int(x, z));

                        while (bfs.Count > 0)
                        {
                            Vector2Int p = bfs.Dequeue();
                            comp.Add(p);

                            for (int k = 0; k < 4; k++)
                            {
                                int nx = p.x + dx[k];
                                int nz = p.y + dz[k];
                                if (nx < 0 || nz < 0 || nx >= res || nz >= res) continue;
                                if (visited[nz, nx] || output[nz, nx] <= overlapNorm) continue;
                                visited[nz, nx] = true;
                                bfs.Enqueue(new Vector2Int(nx, nz));
                            }
                        }

                        if (comp.Count < minIslandAreaSamples)
                        {
                            for (int i = 0; i < comp.Count; i++)
                            {
                                Vector2Int p = comp[i];
                                output[p.y, p.x] = seabedNorm;
                                spikesRemoved++;
                            }
                        }
                    }
                }
            }

            // Pass 3: Gently shape dry shoreline cells above the overlap band.
            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    float h = output[z, x];
                    if (h <= overlapNorm) continue;

                    int d = dist[z, x];
                    if (d > 0 && d <= blendWidthSamples && h <= maxShoreNorm)
                    {
                        float t = Mathf.Clamp01((float)d / blendWidthSamples);
                        float smooth = t * t * (3f - 2f * t);
                        float blended = Mathf.Lerp(minDryNorm, h, smooth);
                        if (blended < h)
                        {
                            output[z, x] = Mathf.Max(blended, minDryNorm);
                            shoreAdjusted++;
                        }
                    }
                }
            }

            // Pass 4: Smooth jagged sawtooth edges along the coastline transition without creating flat coplanar overlap.
            if (shorelineSmoothPasses > 0)
            {
                float[,] scratch = new float[res, res];
                for (int pass = 0; pass < shorelineSmoothPasses; pass++)
                {
                    System.Array.Copy(output, scratch, output.Length);
                    for (int z = 1; z < res - 1; z++)
                    {
                        for (int x = 1; x < res - 1; x++)
                        {
                            float center = output[z, x];
                            // Only smooth cells right on the coastline bevel (near dry/submerged boundary).
                            if (center <= seabedNorm + EPS &&
                                output[z, x - 1] <= seabedNorm + EPS &&
                                output[z, x + 1] <= seabedNorm + EPS &&
                                output[z - 1, x] <= seabedNorm + EPS &&
                                output[z + 1, x] <= seabedNorm + EPS)
                            {
                                continue;
                            }

                            int d = dist[z, x];
                            if (d > blendWidthSamples &&
                                x >= outerBorderSubmergeSamples + 4 && x < res - outerBorderSubmergeSamples - 4 &&
                                z >= outerBorderSubmergeSamples + 4 && z < res - outerBorderSubmergeSamples - 4)
                            {
                                continue;
                            }

                            float avg = (
                                center * 4f +
                                output[z, x - 1] + output[z, x + 1] +
                                output[z - 1, x] + output[z + 1, x]
                            ) / 8f;

                            // Push any value inside the narrow z-fighting band cleanly below or above water.
                            if (avg > seabedNorm && avg <= waterNorm + 0.0002f)
                            {
                                avg = Mathf.Min(avg, seabedNorm);
                            }

                            scratch[z, x] = avg;
                        }
                    }
                    System.Array.Copy(scratch, output, output.Length);
                }
            }

            data.SetHeights(0, 0, output);
            data.SyncHeightmap();
            terrain.heightmapPixelError = 2f;
            terrain.heightmapMaximumLOD = 0;
            EditorUtility.SetDirty(terrain);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            float seabedWorldY = baseY + seabedNorm * sizeY;
            Debug.Log($"[FactoryAndCoastline] Uniform seabed complete: WaterY={waterY:F2}, SeabedY={seabedWorldY:F2} (Depth={uniformWaterDepth:F2}m), " +
                      $"SubmergedFlattened={submergedFlattened}, OuterSubmerged={outerSubmerged}, SpikesRemoved={spikesRemoved}, " +
                      $"ShoreAdjusted={shoreAdjusted}, SmoothPasses={shorelineSmoothPasses}, Blend={blendWidthSamples}.");

            if (autoGroundAfterReshape)
            {
                GroundFloatingItemsInScene(scene, terrain);
            }
        }

        private void GroundFloatingItems()
        {
            Scene scene = EnsureSceneAOpen();
            if (!scene.IsValid()) return;

            Terrain terrain = FindTerrain(scene);
            if (terrain == null)
            {
                Debug.LogError("[FactoryAndCoastline] No Terrain found in Scene_A.");
                return;
            }

            GroundFloatingItemsInScene(scene, terrain);
        }

        private Vector3 ResolveWaterCenter(Scene scene, Terrain terrain)
        {
            Vector3 tPos = terrain.transform.position;
            Vector3 tSize = terrain.terrainData.size;
            Vector3 fallback = new Vector3(tPos.x + tSize.x * 0.5f, waterLevelY, tPos.z + tSize.z * 0.5f);

            float bestArea = 0f;
            Vector3 bestCenter = fallback;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    if (r.gameObject.name.IndexOf("Water", System.StringComparison.OrdinalIgnoreCase) < 0) continue;

                    float area = r.bounds.size.x * r.bounds.size.z;
                    if (area > bestArea)
                    {
                        bestArea = area;
                        bestCenter = new Vector3(r.bounds.center.x, r.bounds.max.y, r.bounds.center.z);
                    }
                }
            }

            return bestCenter;
        }

        private void ShapeCircularIsland()
        {
            Scene scene = EnsureSceneAOpen();
            if (!scene.IsValid()) return;

            Terrain terrain = FindTerrain(scene);
            if (terrain == null)
            {
                Debug.LogError("[FactoryAndCoastline] No Terrain found in Scene_A.");
                return;
            }

            float waterY = ResolveWaterY(scene);
            Vector3 waterCenter = ResolveWaterCenter(scene, terrain);
            TerrainData data = terrain.terrainData;
            int res = data.heightmapResolution;
            Vector3 tPos = terrain.transform.position;
            Vector3 tSize = data.size;
            float baseY = tPos.y;
            float sizeY = tSize.y;

            float waterNorm = Mathf.Clamp01((waterY - baseY) / sizeY);
            float seabedNorm = Mathf.Clamp01((waterY - uniformWaterDepth - baseY) / sizeY);
            float plateauNorm = Mathf.Clamp01((waterY + plateauHeightAboveWater - baseY) / sizeY);

            Undo.RecordObject(data, "Shape Raised Flat Circular Island");

            float[,] output = new float[res, res];

            int waterCells = 0;
            int coastCells = 0;
            int plateauCells = 0;

            float cellStepX = tSize.x / (res - 1);
            float cellStepZ = tSize.z / (res - 1);

            for (int z = 0; z < res; z++)
            {
                float worldZ = tPos.z + z * cellStepZ;
                float dz = worldZ - waterCenter.z;

                for (int x = 0; x < res; x++)
                {
                    float worldX = tPos.x + x * cellStepX;
                    float dx = worldX - waterCenter.x;

                    float dist = Mathf.Sqrt(dx * dx + dz * dz);
                    float angle = Mathf.Atan2(dz, dx);

                    float organic = 0f;
                    if (edgeOrganicVariation > 0f)
                    {
                        organic = edgeOrganicVariation * (
                            0.55f * Mathf.Sin(angle * 3f + 0.7f) +
                            0.30f * Mathf.Sin(angle * 5f - 1.2f) +
                            0.15f * Mathf.Cos(angle * 7f + 2.1f)
                        );
                    }

                    float outerRadius = islandRadiusMeters * (1f + organic);
                    float innerRadius = Mathf.Max(10f, outerRadius - coastTransitionMeters);

                    if (dist >= outerRadius)
                    {
                        // Surrounding water body: 100% uniform seabed depth, zero spikes or overlaps.
                        output[z, x] = seabedNorm;
                        waterCells++;
                    }
                    else if (dist > innerRadius)
                    {
                        // Perfectly smooth quintic S-curve transition from flat raised plateau into uniform seabed.
                        float u = Mathf.Clamp01((dist - innerRadius) / (outerRadius - innerRadius));
                        float smoother = u * u * u * (u * (u * 6f - 15f) + 10f);
                        output[z, x] = Mathf.Lerp(plateauNorm, seabedNorm, smoother);
                        coastCells++;
                    }
                    else
                    {
                        // Continuous, unbroken, completely flat and uniform raised island surface.
                        output[z, x] = plateauNorm;
                        plateauCells++;
                    }
                }
            }

            // Optional extra smoothing passes on the coastal ring only.
            if (islandSmoothPasses > 0)
            {
                float[,] scratch = new float[res, res];
                float smoothInnerPad = coastTransitionMeters + 12f;
                float smoothOuterPad = 10f;

                for (int pass = 0; pass < islandSmoothPasses; pass++)
                {
                    System.Array.Copy(output, scratch, output.Length);
                    for (int z = 1; z < res - 1; z++)
                    {
                        float worldZ = tPos.z + z * cellStepZ;
                        float dz = worldZ - waterCenter.z;

                        for (int x = 1; x < res - 1; x++)
                        {
                            float worldX = tPos.x + x * cellStepX;
                            float dx = worldX - waterCenter.x;
                            float dist = Mathf.Sqrt(dx * dx + dz * dz);

                            if (dist < islandRadiusMeters * (1f - edgeOrganicVariation) - smoothInnerPad ||
                                dist > islandRadiusMeters * (1f + edgeOrganicVariation) + smoothOuterPad)
                            {
                                continue;
                            }

                            scratch[z, x] = (
                                output[z, x] * 4f +
                                output[z, x - 1] + output[z, x + 1] +
                                output[z - 1, x] + output[z + 1, x]
                            ) / 8f;
                        }
                    }
                    System.Array.Copy(scratch, output, output.Length);
                }
            }

            data.SetHeights(0, 0, output);
            data.SyncHeightmap();
            terrain.heightmapPixelError = 2f;
            terrain.heightmapMaximumLOD = 0;
            EditorUtility.SetDirty(terrain);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            float plateauWorldY = baseY + plateauNorm * sizeY;
            float seabedWorldY = baseY + seabedNorm * sizeY;
            Debug.Log($"[FactoryAndCoastline] Raised flat circular island complete: Center=({waterCenter.x:F1}, {waterCenter.z:F1}), " +
                      $"Radius={islandRadiusMeters:F1}m, Transition={coastTransitionMeters:F1}m, Organic={edgeOrganicVariation:F3}, " +
                      $"PlateauY={plateauWorldY:F2} (+{plateauHeightAboveWater:F2}m), WaterY={waterY:F2}, SeabedY={seabedWorldY:F2} (-{uniformWaterDepth:F2}m), " +
                      $"PlateauCells={plateauCells}, CoastCells={coastCells}, WaterCells={waterCells}.");

            if (autoGroundAfterReshape)
            {
                GroundFloatingItemsInScene(scene, terrain);
            }
        }

        private void GroundFloatingItemsInScene(Scene scene, Terrain terrain)
        {
            TerrainData data = terrain.terrainData;
            Vector3 tPos = terrain.transform.position;
            Vector3 tSize = data.size;

            var candidates = new List<Transform>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == null || !root.activeInHierarchy) continue;
                CollectGroundingTargets(root.transform, candidates);
            }

            int groundedCount = 0;
            int gravityEnabledCount = 0;
            var hitBuffer = new RaycastHit[32];

            foreach (Transform t in candidates)
            {
                if (t == null || ShouldSkipGrounding(t)) continue;

                // Ensure any non-kinematic Rigidbody obeys gravity.
                Rigidbody rb = t.GetComponent<Rigidbody>();
                if (rb != null && !rb.isKinematic && !rb.useGravity)
                {
                    Undo.RecordObject(rb, "Enable Gravity");
                    rb.useGravity = true;
                    EditorUtility.SetDirty(rb);
                    gravityEnabledCount++;
                }

                if (!TryGetSolidBounds(t.gameObject, out Bounds bounds)) continue;

                float supportY = FindLowestCornerSupportY(t, bounds, terrain, tPos, tSize, hitBuffer);
                if (float.IsNaN(supportY)) continue;

                float gap = bounds.min.y - supportY;
                if (gap > floatGapTolerance || gap < -0.5f)
                {
                    Undo.RecordObject(t, "Ground Or Lift Item");
                    Vector3 pos = t.position;
                    pos.y -= (gap + baseEmbedDepth);
                    t.position = pos;
                    EditorUtility.SetDirty(t);
                    groundedCount++;
                }
            }

            if (groundedCount > 0 || gravityEnabledCount > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }

            Debug.Log($"[FactoryAndCoastline] Grounding pass complete: Grounded={groundedCount}, GravityEnabled={gravityEnabledCount}, Checked={candidates.Count}.");
        }

        private static void CollectGroundingTargets(Transform node, List<Transform> results)
        {
            if (node.name == GroupName)
            {
                for (int i = 0; i < node.childCount; i++)
                {
                    results.Add(node.GetChild(i));
                }
                return;
            }

            if (node.GetComponent<Terrain>() != null) return;

            if (PrefabUtility.IsAnyPrefabInstanceRoot(node.gameObject) ||
                node.GetComponent<Renderer>() != null ||
                node.GetComponent<Collider>() != null ||
                node.GetComponent<Rigidbody>() != null)
            {
                results.Add(node);
                return;
            }

            // Empty organizer group — recurse into its children.
            for (int i = 0; i < node.childCount; i++)
            {
                CollectGroundingTargets(node.GetChild(i), results);
            }
        }

        private static bool ShouldSkipGrounding(Transform t)
        {
            string n = t.name;
            if (t.GetComponent<Terrain>() != null) return true;
            if (t.GetComponent<Light>() != null || t.GetComponent<Camera>() != null || t.GetComponent<ReflectionProbe>() != null) return true;
            if (t.GetComponent<Canvas>() != null) return true;

            if (n.IndexOf("Water", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Ship", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Boat", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Sky", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Cloud", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Fog", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Trigger", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Blocker", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Bridge", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Dock", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Pier", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Buoy", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;

            return false;
        }

        private static bool TryGetSolidBounds(GameObject go, out Bounds bounds)
        {
            bounds = default;
            bool hasAny = false;

            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;

                if (!hasAny)
                {
                    bounds = r.bounds;
                    hasAny = true;
                }
                else
                {
                    bounds.Encapsulate(r.bounds);
                }
            }

            if (hasAny) return true;

            foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
            {
                if (c == null || !c.enabled || c.isTrigger) continue;

                if (!hasAny)
                {
                    bounds = c.bounds;
                    hasAny = true;
                }
                else
                {
                    bounds.Encapsulate(c.bounds);
                }
            }

            return hasAny;
        }

        private static float FindLowestCornerSupportY(
            Transform target,
            Bounds bounds,
            Terrain terrain,
            Vector3 tPos,
            Vector3 tSize,
            RaycastHit[] hitBuffer)
        {
            Vector3 c = bounds.center;
            Vector3 e = bounds.extents * 0.8f;

            Vector2[] samplePoints =
            {
                new Vector2(c.x, c.z),
                new Vector2(c.x - e.x, c.z - e.z),
                new Vector2(c.x + e.x, c.z - e.z),
                new Vector2(c.x - e.x, c.z + e.z),
                new Vector2(c.x + e.x, c.z + e.z)
            };

            float rayStartY = bounds.max.y + 0.5f;
            float rayDistance = bounds.size.y + 500f;
            float highestSupport = float.NaN;
            bool foundAny = false;

            for (int i = 0; i < samplePoints.Length; i++)
            {
                float sx = samplePoints[i].x;
                float sz = samplePoints[i].y;
                float pointSupport = float.NegativeInfinity;

                if (sx >= tPos.x && sx <= tPos.x + tSize.x && sz >= tPos.z && sz <= tPos.z + tSize.z)
                {
                    pointSupport = terrain.SampleHeight(new Vector3(sx, 0f, sz)) + tPos.y;
                }

                int hitCount = Physics.RaycastNonAlloc(
                    new Vector3(sx, rayStartY, sz),
                    Vector3.down,
                    hitBuffer,
                    rayDistance,
                    ~0,
                    QueryTriggerInteraction.Ignore);

                for (int h = 0; h < hitCount; h++)
                {
                    Collider col = hitBuffer[h].collider;
                    if (col == null) continue;
                    if (col.transform == target || col.transform.IsChildOf(target)) continue;
                    if (col.name.IndexOf("Water", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;

                    if (hitBuffer[h].point.y <= bounds.min.y + 0.5f && hitBuffer[h].point.y > pointSupport)
                    {
                        pointSupport = hitBuffer[h].point.y;
                    }
                }

                if (pointSupport > float.NegativeInfinity)
                {
                    // Take the lowest valid support across the footprint so no corner hangs in mid-air.
                    if (!foundAny || pointSupport < highestSupport)
                    {
                        highestSupport = pointSupport;
                        foundAny = true;
                    }
                }
            }

            return foundAny ? highestSupport : float.NaN;
        }
    }
}
#endif
