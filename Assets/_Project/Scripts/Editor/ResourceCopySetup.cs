#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Copies pickup and vehicle prefabs into Assets/_Project/Resources so runtime code can load them
/// with Resources.Load. Same pattern as ManAnimatorSetup's zombie copies. Existing copies are left alone.
/// </summary>
[InitializeOnLoad]
public static class ResourceCopySetup
{
    private static readonly (string source, string target)[] Copies =
    {
        (
            "Assets/Syringe_With_Water/Prefabs/Syringe_With_Water.prefab",
            "Assets/_Project/Resources/Items/Syringe_With_Water.prefab"
        ),
        (
            "Assets/RetroStyleGames/LastGuns/URP/Bike_B/Prefabs/P_RSG_Bike_B_Clean_URP.prefab",
            "Assets/_Project/Resources/Vehicles/P_RSG_Bike_B_Clean_URP.prefab"
        ),
    };

    static ResourceCopySetup()
    {
        EditorApplication.delayCall += EnsureCopies;
    }

    [MenuItem("Tools/Setup Pickup and Vehicle Resources")]
    private static void MenuSetup()
    {
        EnsureCopies();
    }

    private static void EnsureCopies()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isUpdating)
        {
            return;
        }

        bool changed = false;
        foreach ((string source, string target) in Copies)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(target) != null)
            {
                continue;
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>(source) == null)
            {
                Debug.LogWarning($"ResourceCopySetup: source prefab not found at {source}.");
                continue;
            }

            EnsureFolder(Path.GetDirectoryName(target).Replace('\\', '/'));
            if (AssetDatabase.CopyAsset(source, target))
            {
                changed = true;
            }
            else
            {
                Debug.LogError($"ResourceCopySetup: failed to copy '{source}' to '{target}'.");
            }
        }

        if (changed)
        {
            AssetDatabase.SaveAssets();
        }
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder))
        {
            return;
        }

        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
#endif
