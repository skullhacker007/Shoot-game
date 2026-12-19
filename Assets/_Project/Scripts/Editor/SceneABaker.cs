#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor-time optimizer for Scene_A: disables legacy shadow casters, ensures walkable floor/porch
/// colliders, and disables duplicate directional lights offline so runtime load times are faster.
/// </summary>
public static class SceneABaker
{
    private static readonly string[] WalkableTokens =
    {
        "Floor", "Wood", "Deck", "Dock", "Bridge", "Porch", "Platform", "Stairs", "Roof"
    };
    private static readonly string[] ExcludedTokens =
    {
        "Window", "Glass", "Door", "Water", "Trigger", "Blocker", "Board", "Plank", "Debris", "Crate", "Stick", "Log", "_LOD1", "_LOD2", "_LOD3", "_LOD4"
    };

    [MenuItem("Tools/Bake Scene_A Optimization")]
    public static void BakeSceneA()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        Scene previousScene = SceneManager.GetActiveScene();
        string previousPath = previousScene.IsValid() ? previousScene.path : string.Empty;

        Scene scene = EditorSceneManager.OpenScene(GameConstants.FloodedGroundsScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
        {
            Debug.LogError("SceneABaker: could not open " + GameConstants.FloodedGroundsScenePath);
            return;
        }

        int collidersAdded = 0;
        int lightsAdjusted = 0;
        int renderersUpdated = 0;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Light light in root.GetComponentsInChildren<Light>(true))
            {
                if (light.type == LightType.Directional && light.gameObject.activeSelf)
                {
                    light.gameObject.SetActive(false);
                    lightsAdjusted++;
                }
                else if (light.shadows != LightShadows.None)
                {
                    light.shadows = LightShadows.None;
                    lightsAdjusted++;
                }
            }

            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.shadowCastingMode != ShadowCastingMode.Off || r.receiveShadows)
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    renderersUpdated++;
                }

                string n = r.gameObject.name;
                if (ContainsAny(n, WalkableTokens) && !ContainsAny(n, ExcludedTokens) &&
                    r.gameObject.GetComponent<Collider>() == null &&
                    r.bounds.size.x >= 0.8f && r.bounds.size.z >= 0.8f)
                {
                    MeshFilter mf = r.GetComponent<MeshFilter>();
                    Vector3 lossy = r.transform.lossyScale;
                    if (mf != null && mf.sharedMesh != null &&
                        lossy.x > 0f && lossy.y > 0f && lossy.z > 0f &&
                        mf.sharedMesh.name.IndexOf("Combined", System.StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        r.gameObject.AddComponent<BoxCollider>();
                        collidersAdded++;
                    }
                }
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
        {
            Debug.LogError("SceneABaker: failed to save " + GameConstants.FloodedGroundsScenePath);
        }
        Debug.Log($"SceneABaker: Done. Renderers={renderersUpdated}, Lights={lightsAdjusted}, BoxCollidersAdded={collidersAdded}.");
        if (!string.IsNullOrEmpty(previousPath) && previousPath != GameConstants.FloodedGroundsScenePath)
        {
            EditorSceneManager.OpenScene(previousPath, OpenSceneMode.Single);
        }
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
#endif
