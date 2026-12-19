#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Keeps LoaderScene at Build Settings index 0 followed by SampleScene and Scene_A,
/// and sets LoaderScene as the Play Mode start scene so the game always starts with the Main Menu.
/// </summary>
[InitializeOnLoad]
public static class LoaderSceneSetup
{
    static LoaderSceneSetup()
    {
        EditorApplication.delayCall += EnsureBuildSettingsOrder;
    }

    [MenuItem("Tools/Setup Loader Build Settings")]
    public static void EnsureBuildSettingsOrder()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isUpdating)
        {
            return;
        }

        SceneAsset loaderAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(GameLoader.LoaderScenePath);
        if (loaderAsset != null && EditorSceneManager.playModeStartScene != loaderAsset)
        {
            EditorSceneManager.playModeStartScene = loaderAsset;
        }

        string[] orderedPaths =
        {
            GameLoader.LoaderScenePath,
            GameLoader.SampleScenePath,
            FloodedGroundsBackground.ScenePath,
        };

        List<EditorBuildSettingsScene> desired = new List<EditorBuildSettingsScene>(orderedPaths.Length);
        for (int i = 0; i < orderedPaths.Length; i++)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(orderedPaths[i]) != null)
            {
                desired.Add(new EditorBuildSettingsScene(orderedPaths[i], true));
            }
        }

        if (desired.Count == 0)
        {
            return;
        }

        EditorBuildSettingsScene[] current = EditorBuildSettings.scenes;
        bool matches = current.Length >= desired.Count;
        if (matches)
        {
            for (int i = 0; i < desired.Count; i++)
            {
                if (current[i].path != desired[i].path || !current[i].enabled)
                {
                    matches = false;
                    break;
                }
            }
        }

        if (matches)
        {
            return;
        }

        // Preserve any additional scenes that might already exist after the first three.
        for (int i = 0; i < current.Length; i++)
        {
            bool alreadyIncluded = false;
            for (int j = 0; j < desired.Count; j++)
            {
                if (desired[j].path == current[i].path)
                {
                    alreadyIncluded = true;
                    break;
                }
            }

            if (!alreadyIncluded)
            {
                desired.Add(current[i]);
            }
        }

        EditorBuildSettings.scenes = desired.ToArray();
    }
}
#endif
