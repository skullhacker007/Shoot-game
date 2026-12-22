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
        private float borderDropBelowWater = 1.5f;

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
            using (new EditorGUI.DisabledScope(!slopeOuterTerrainBorders))
            {
                borderDropBelowWater = EditorGUILayout.Slider("Border Drop Below Water (m)", borderDropBelowWater, 0.2f, 6f);
            }

            if (GUILayout.Button("Flatten Land Edges Into Water"))
            {
                FlattenLandEdges();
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
            float borderTargetNorm = Mathf.Clamp01((waterY - borderDropBelowWater - baseY) / sizeY);

            Undo.RecordObject(data, "Flatten Land Edges Into Water");

            float[,] heights = data.GetHeights(0, 0, res, res);
            int[,] dist = new int[res, res];
            var queue = new Queue<Vector2Int>(res * 8);

            const int INF = 1_000_000;
            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    bool isWater = heights[z, x] <= waterNorm;
                    bool isOuterBorder = slopeOuterTerrainBorders &&
                                         (x == 0 || z == 0 || x == res - 1 || z == res - 1);
                    if (isWater || isOuterBorder)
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
            int modified = 0;

            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    float h = heights[z, x];
                    int d = dist[z, x];
                    if (d <= 0 || d > blendWidthSamples) continue;

                    // Only soften low-lying coastal edges near the water surface.
                    bool nearOuterBorder = slopeOuterTerrainBorders &&
                                           (x < blendWidthSamples || z < blendWidthSamples ||
                                            x >= res - blendWidthSamples || z >= res - blendWidthSamples);

                    if (!nearOuterBorder && h > maxShoreNorm) continue;

                    float t = Mathf.Clamp01((float)d / blendWidthSamples);
                    float smooth = t * t * (3f - 2f * t);

                    float target = nearOuterBorder && h <= maxShoreNorm
                        ? Mathf.Lerp(borderTargetNorm, waterNorm, 0.35f)
                        : waterNorm;

                    float blended = Mathf.Lerp(target, h, smooth);
                    if (blended < h)
                    {
                        output[z, x] = blended;
                        modified++;
                    }
                }
            }

            data.SetHeights(0, 0, output);
            data.SyncHeightmap();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log($"[FactoryAndCoastline] Flattened {modified} shoreline heightmap sample(s) into water (WaterY={waterY:F2}, Blend={blendWidthSamples}).");
        }
    }
}
#endif
