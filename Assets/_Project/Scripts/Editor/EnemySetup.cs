#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Prepares URP materials, URP source prefabs, and Resources/Enemies gameplay prefabs
/// for every archetype defined in ZombieCatalog.
/// Called automatically by ManAnimatorSetup and exposed via Tools > Setup Enemies.
/// </summary>
public static class EnemySetup
{
    private const string ZombieControllerPath = "Assets/_Project/Animations/Zombie.controller";

    private const string ZombieMaleSourcePath = "Assets/_Project/Characters/ZombieMale_AAB/Prefabs/URP/ZombieMale_AAB_URP.prefab";
    private const string ZombieMaleBodyUrpMatPath = "Assets/_Project/Characters/ZombieMale_AAB/Model/Materials/URP/ZombieMale_Body_MAT_URP.mat";

    private const string ZombieMutantRawPrefabPath = "Assets/_Project/Characters/ZombieMutant/prefab/SKM_Zombie_Mutant.prefab";
    private const string ZombieMutantUrpPrefabPath = "Assets/_Project/Characters/ZombieMutant/prefab/URP/SKM_Zombie_Mutant_URP.prefab";
    private const string ZombieMutantRawBodyMatPath = "Assets/_Project/Characters/ZombieMutant/material/M_Zombie_Mutant.mat";
    private const string ZombieMutantUrpBodyMatPath = "Assets/_Project/Characters/ZombieMutant/material/URP/M_Zombie_Mutant_URP.mat";
    private const string ZombieMutantUrpEyeMatPath = "Assets/_Project/Characters/ZombieMutant/material/URP/M_Zombie_Mutant_eye_URP.mat";
    private const string ZombieMutantEyeTexPath = "Assets/_Project/Characters/ZombieMutant/textures/eye/T_eye_BaseColor.png";

    private const string FatZombieRawPrefabPath = "Assets/_Project/Characters/FatZombie/Prefab/FatZombie.prefab";
    private const string FatZombieUrpPrefabPath = "Assets/_Project/Characters/FatZombie/Prefab/URP/FatZombie_URP.prefab";
    private const string FatZombieUrpMatPath = "Assets/_Project/Characters/FatZombie/Materials/URP/FatZombie_URP.mat";
    private const string FatZombieAlbedoPath = "Assets/_Project/Characters/FatZombie/Textures/FatZombie_AlbedoMap.png";
    private const string FatZombieNormalPath = "Assets/_Project/Characters/FatZombie/Textures/FatZombie_Normal.png";
    private const string FatZombieMetallicPath = "Assets/_Project/Characters/FatZombie/Textures/FatZombie_MetallicSmoothness.png";

    [MenuItem("Tools/Setup Enemies")]
    public static void SetupMenu()
    {
        AnimatorController zombieController = AssetDatabase.LoadAssetAtPath<AnimatorController>(ZombieControllerPath);
        if (zombieController == null)
        {
            ManAnimatorSetup.Setup();
            return;
        }

        SetupAllEnemies(zombieController);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("EnemySetup: All ZombieCatalog URP sources and Resources/Enemies prefabs configured.");
    }

    /// <summary>Returns true if any enemy URP source or generated resource prefab is missing or out of sync.</summary>
    public static bool NeedsEnemySetup(AnimatorController zombieController)
    {
        if (zombieController == null)
        {
            return true;
        }

        if (NeedsSourceMaterialRepair(ZombieMaleSourcePath) ||
            AssetDatabase.LoadAssetAtPath<GameObject>(ZombieMutantUrpPrefabPath) == null ||
            NeedsSourceMaterialRepair(ZombieMutantUrpPrefabPath) ||
            AssetDatabase.LoadAssetAtPath<GameObject>(FatZombieUrpPrefabPath) == null ||
            NeedsSourceMaterialRepair(FatZombieUrpPrefabPath))
        {
            return true;
        }

        IReadOnlyList<ZombieArchetype> archetypes = ZombieCatalog.All;
        for (int i = 0; i < archetypes.Count; i++)
        {
            if (EnemyPrefabNeedsSetup(archetypes[i], zombieController))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Ensures all URP enemy sources exist and rebuilds every Resources/Enemies prefab.</summary>
    public static void SetupAllEnemies(AnimatorController zombieController)
    {
        if (zombieController == null)
        {
            return;
        }

        RepairZombieMaleSourcePrefab();
        EnsureZombieMutantUrpSource();
        EnsureFatZombieUrpSource();

        IReadOnlyList<ZombieArchetype> archetypes = ZombieCatalog.All;
        for (int i = 0; i < archetypes.Count; i++)
        {
            ConfigureEnemyPrefab(archetypes[i], zombieController);
        }
    }

    public static bool IsUrpCompatibleMaterial(Material mat)
    {
        if (mat == null || mat.shader == null)
        {
            return false;
        }

        string shaderName = mat.shader.name;
        return shaderName.StartsWith("Universal Render Pipeline", StringComparison.Ordinal) ||
               shaderName.StartsWith("Shader Graphs/", StringComparison.Ordinal);
    }

    private static bool NeedsSourceMaterialRepair(string sourcePath)
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
        if (source == null)
        {
            return false;
        }

        foreach (Renderer r in source.GetComponentsInChildren<Renderer>(true))
        {
            foreach (Material mat in r.sharedMaterials)
            {
                if (!IsUrpCompatibleMaterial(mat))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool EnemyPrefabNeedsSetup(ZombieArchetype archetype, AnimatorController zombieController)
    {
        GameObject enemy = AssetDatabase.LoadAssetAtPath<GameObject>(archetype.ResourcePrefabPath);
        if (enemy == null)
        {
            return true;
        }

        Animator anim = enemy.GetComponent<Animator>();
        if (anim == null ||
            anim.runtimeAnimatorController != zombieController ||
            anim.applyRootMotion ||
            anim.cullingMode != AnimatorCullingMode.CullUpdateTransforms)
        {
            return true;
        }

        foreach (Renderer r in enemy.GetComponentsInChildren<Renderer>(true))
        {
            foreach (Material mat in r.sharedMaterials)
            {
                if (!IsUrpCompatibleMaterial(mat))
                {
                    return true;
                }
            }
        }

        CharacterController cc = enemy.GetComponent<CharacterController>();
        Health health = enemy.GetComponent<Health>();
        ZombieAI ai = enemy.GetComponent<ZombieAI>();
        if (cc == null || health == null || ai == null)
        {
            return true;
        }

        if (!Mathf.Approximately(cc.height, archetype.ColliderHeight) ||
            !Mathf.Approximately(cc.radius, archetype.ColliderRadius))
        {
            return true;
        }

        SerializedObject serializedHealth = new SerializedObject(health);
        if (!Mathf.Approximately(serializedHealth.FindProperty("maxHealth").floatValue, archetype.MaxHealth))
        {
            return true;
        }

        SerializedObject serializedAi = new SerializedObject(ai);
        return !Mathf.Approximately(serializedAi.FindProperty("moveSpeed").floatValue, archetype.MoveSpeed) ||
               !Mathf.Approximately(serializedAi.FindProperty("attackDamagePercent").floatValue, archetype.AttackDamagePercent);
    }

    private static void RepairZombieMaleSourcePrefab()
    {
        Material bodyUrpMat = AssetDatabase.LoadAssetAtPath<Material>(ZombieMaleBodyUrpMatPath);
        if (bodyUrpMat == null)
        {
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(ZombieMaleSourcePath);
        if (root == null)
        {
            return;
        }

        bool modified = false;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            bool rendererChanged = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (!IsUrpCompatibleMaterial(mats[i]))
                {
                    mats[i] = bodyUrpMat;
                    rendererChanged = true;
                }
            }

            if (rendererChanged)
            {
                r.sharedMaterials = mats;
                modified = true;
            }
        }

        if (modified)
        {
            PrefabUtility.SaveAsPrefabAsset(root, ZombieMaleSourcePath);
        }
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static void EnsureZombieMutantUrpSource()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ZombieMutantRawPrefabPath) == null)
        {
            return;
        }

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
        {
            return;
        }

        Material bodyUrp = EnsureZombieMutantBodyMaterial();
        Material eyeUrp = EnsureZombieMutantEyeMaterial(urpLit);

        if (AssetDatabase.LoadAssetAtPath<GameObject>(ZombieMutantUrpPrefabPath) == null)
        {
            EnsureDirectory(ZombieMutantUrpPrefabPath);
            if (!AssetDatabase.CopyAsset(ZombieMutantRawPrefabPath, ZombieMutantUrpPrefabPath))
            {
                Debug.LogError($"EnemySetup: failed to copy '{ZombieMutantRawPrefabPath}' to '{ZombieMutantUrpPrefabPath}'.");
                return;
            }
        }

        GameObject root = PrefabUtility.LoadPrefabContents(ZombieMutantUrpPrefabPath);
        if (root == null)
        {
            return;
        }

        bool modified = false;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            bool rendererChanged = false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material current = mats[i];
                bool isEye = current != null && current.name.IndexOf("eye", StringComparison.OrdinalIgnoreCase) >= 0;
                Material target = isEye ? eyeUrp : bodyUrp;
                if (target != null && current != target)
                {
                    mats[i] = target;
                    rendererChanged = true;
                }
            }

            if (rendererChanged)
            {
                r.sharedMaterials = mats;
                modified = true;
            }
        }

        if (modified)
        {
            PrefabUtility.SaveAsPrefabAsset(root, ZombieMutantUrpPrefabPath);
        }
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static Material EnsureZombieMutantBodyMaterial()
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(ZombieMutantUrpBodyMatPath);
        if (existing != null && IsUrpCompatibleMaterial(existing))
        {
            return existing;
        }

        EnsureDirectory(ZombieMutantUrpBodyMatPath);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(ZombieMutantUrpBodyMatPath);
        }

        if (AssetDatabase.LoadAssetAtPath<Material>(ZombieMutantRawBodyMatPath) != null)
        {
            AssetDatabase.CopyAsset(ZombieMutantRawBodyMatPath, ZombieMutantUrpBodyMatPath);
            return AssetDatabase.LoadAssetAtPath<Material>(ZombieMutantUrpBodyMatPath);
        }

        return null;
    }

    private static Material EnsureZombieMutantEyeMaterial(Shader urpLit)
    {
        EnsureDirectory(ZombieMutantUrpEyeMatPath);
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(ZombieMutantUrpEyeMatPath);
        if (mat == null)
        {
            mat = new Material(urpLit) { name = "M_Zombie_Mutant_eye_URP" };
            AssetDatabase.CreateAsset(mat, ZombieMutantUrpEyeMatPath);
        }
        else if (mat.shader != urpLit)
        {
            mat.shader = urpLit;
        }

        Texture eyeTex = AssetDatabase.LoadAssetAtPath<Texture>(ZombieMutantEyeTexPath);
        if (eyeTex != null && mat.HasProperty("_BaseMap"))
        {
            mat.SetTexture("_BaseMap", eyeTex);
        }
        if (mat.HasProperty("_BaseColor"))
        {
            mat.SetColor("_BaseColor", Color.white);
        }
        if (mat.HasProperty("_Metallic"))
        {
            mat.SetFloat("_Metallic", 0f);
        }
        if (mat.HasProperty("_Smoothness"))
        {
            mat.SetFloat("_Smoothness", 0.35f);
        }
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void EnsureFatZombieUrpSource()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(FatZombieRawPrefabPath) == null)
        {
            return;
        }

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
        {
            return;
        }

        Material fatUrp = EnsureFatZombieUrpMaterial(urpLit);

        if (AssetDatabase.LoadAssetAtPath<GameObject>(FatZombieUrpPrefabPath) == null)
        {
            EnsureDirectory(FatZombieUrpPrefabPath);
            if (!AssetDatabase.CopyAsset(FatZombieRawPrefabPath, FatZombieUrpPrefabPath))
            {
                Debug.LogError($"EnemySetup: failed to copy '{FatZombieRawPrefabPath}' to '{FatZombieUrpPrefabPath}'.");
                return;
            }
        }

        GameObject root = PrefabUtility.LoadPrefabContents(FatZombieUrpPrefabPath);
        if (root == null)
        {
            return;
        }

        bool modified = false;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            bool rendererChanged = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != fatUrp)
                {
                    mats[i] = fatUrp;
                    rendererChanged = true;
                }
            }

            if (rendererChanged)
            {
                r.sharedMaterials = mats;
                modified = true;
            }
        }

        if (modified)
        {
            PrefabUtility.SaveAsPrefabAsset(root, FatZombieUrpPrefabPath);
        }
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static Material EnsureFatZombieUrpMaterial(Shader urpLit)
    {
        EnsureDirectory(FatZombieUrpMatPath);
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(FatZombieUrpMatPath);
        if (mat == null)
        {
            mat = new Material(urpLit) { name = "FatZombie_URP" };
            AssetDatabase.CreateAsset(mat, FatZombieUrpMatPath);
        }
        else if (mat.shader != urpLit)
        {
            mat.shader = urpLit;
        }

        Texture albedo = AssetDatabase.LoadAssetAtPath<Texture>(FatZombieAlbedoPath);
        Texture normalMap = AssetDatabase.LoadAssetAtPath<Texture>(FatZombieNormalPath);
        Texture metallicGloss = AssetDatabase.LoadAssetAtPath<Texture>(FatZombieMetallicPath);

        if (albedo != null && mat.HasProperty("_BaseMap"))
        {
            mat.SetTexture("_BaseMap", albedo);
        }
        if (normalMap != null && mat.HasProperty("_BumpMap"))
        {
            mat.SetTexture("_BumpMap", normalMap);
            if (mat.HasProperty("_BumpScale"))
            {
                mat.SetFloat("_BumpScale", 1f);
            }
            mat.EnableKeyword("_NORMALMAP");
        }
        if (metallicGloss != null && mat.HasProperty("_MetallicGlossMap"))
        {
            mat.SetTexture("_MetallicGlossMap", metallicGloss);
            mat.EnableKeyword("_METALLICGLOSSMAP");
        }
        if (mat.HasProperty("_BaseColor"))
        {
            mat.SetColor("_BaseColor", Color.white);
        }
        if (mat.HasProperty("_Metallic"))
        {
            mat.SetFloat("_Metallic", 0f);
        }
        if (mat.HasProperty("_Smoothness"))
        {
            mat.SetFloat("_Smoothness", 0.5f);
        }
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void ConfigureEnemyPrefab(ZombieArchetype archetype, AnimatorController zombieController)
    {
        GameObject sourcePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(archetype.SourcePrefabPath);
        if (sourcePrefab == null)
        {
            Debug.LogWarning($"EnemySetup: source prefab for '{archetype.Id}' not found at '{archetype.SourcePrefabPath}'.");
            return;
        }

        EnsureDirectory(archetype.ResourcePrefabPath);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(archetype.ResourcePrefabPath) != null)
        {
            // Overwrite prefab contents in place to preserve existing .meta GUID.
            File.Copy(archetype.SourcePrefabPath, archetype.ResourcePrefabPath, overwrite: true);
            AssetDatabase.ImportAsset(archetype.ResourcePrefabPath, ImportAssetOptions.ForceUpdate);
        }
        else if (!AssetDatabase.CopyAsset(archetype.SourcePrefabPath, archetype.ResourcePrefabPath))
        {
            Debug.LogError($"EnemySetup: failed to copy '{archetype.SourcePrefabPath}' to '{archetype.ResourcePrefabPath}'.");
            return;
        }

        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(archetype.ResourcePrefabPath);
        if (prefabRoot == null)
        {
            return;
        }

        // Strip any source colliders/rigidbodies so only the CharacterController drives movement and hit detection.
        foreach (Collider col in prefabRoot.GetComponentsInChildren<Collider>(true))
        {
            if (!(col is CharacterController))
            {
                UnityEngine.Object.DestroyImmediate(col, true);
            }
        }
        foreach (Rigidbody rb in prefabRoot.GetComponentsInChildren<Rigidbody>(true))
        {
            UnityEngine.Object.DestroyImmediate(rb, true);
        }

        Animator animator = prefabRoot.GetComponent<Animator>();
        if (animator != null)
        {
            animator.runtimeAnimatorController = zombieController;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        }

        CharacterController cc = prefabRoot.GetComponent<CharacterController>();
        if (cc == null)
        {
            cc = prefabRoot.AddComponent<CharacterController>();
        }
        cc.height = archetype.ColliderHeight;
        cc.radius = archetype.ColliderRadius;
        cc.center = new Vector3(0f, archetype.ColliderHeight * 0.5f, 0f);
        cc.stepOffset = 0.3f;
        cc.skinWidth = 0.05f;

        Health health = prefabRoot.GetComponent<Health>();
        if (health == null)
        {
            health = prefabRoot.AddComponent<Health>();
        }
        SerializedObject serializedHealth = new SerializedObject(health);
        SerializedProperty maxHealthProp = serializedHealth.FindProperty("maxHealth");
        SerializedProperty respawnProp = serializedHealth.FindProperty("respawnOnDeath");
        SerializedProperty healInPlaceProp = serializedHealth.FindProperty("healInPlaceOnZero");
        SerializedProperty enableRegenProp = serializedHealth.FindProperty("enableRegen");
        if (maxHealthProp != null) maxHealthProp.floatValue = archetype.MaxHealth;
        if (respawnProp != null) respawnProp.boolValue = false;
        if (healInPlaceProp != null) healInPlaceProp.boolValue = false;
        if (enableRegenProp != null) enableRegenProp.boolValue = false;
        serializedHealth.ApplyModifiedPropertiesWithoutUndo();

        ZombieAI ai = prefabRoot.GetComponent<ZombieAI>();
        if (ai == null)
        {
            ai = prefabRoot.AddComponent<ZombieAI>();
        }
        SerializedObject serializedAi = new SerializedObject(ai);
        void SetFloat(string propName, float val)
        {
            SerializedProperty prop = serializedAi.FindProperty(propName);
            if (prop != null) prop.floatValue = val;
        }
        SetFloat("moveSpeed", archetype.MoveSpeed);
        SetFloat("patrolSpeed", archetype.PatrolSpeed);
        SetFloat("chaseRange", archetype.ChaseRange);
        SetFloat("attackRange", archetype.AttackRange);
        SetFloat("attackHitRadius", archetype.AttackHitRadius);
        SetFloat("attackDamagePercent", archetype.AttackDamagePercent);
        SetFloat("attackCooldown", archetype.AttackCooldown);
        serializedAi.ApplyModifiedPropertiesWithoutUndo();

        foreach (Renderer renderer in prefabRoot.GetComponentsInChildren<Renderer>(true))
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        PrefabUtility.SaveAsPrefabAsset(prefabRoot, archetype.ResourcePrefabPath);
        PrefabUtility.UnloadPrefabContents(prefabRoot);
    }

    private static void EnsureDirectory(string assetPath)
    {
        string dir = Path.GetDirectoryName(assetPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }
}
#endif
