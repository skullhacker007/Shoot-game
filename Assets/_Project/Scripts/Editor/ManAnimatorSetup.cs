#if UNITY_EDITOR
using System.IO;
using Conquerror.Interaction;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the animator controllers for the player and zombies, configures the player and enemy prefabs,
/// upgrades weapon materials to URP Lit, and keeps everything synced on Editor load or via Tools > Setup Man Animator.
/// </summary>
[InitializeOnLoad]
public static class ManAnimatorSetup
{
    private const string PlayerSourcePath = "Assets/Adventure_Character/Prefabs/Man_03.prefab";
    private const string AdventureMaterialsFolder = "Assets/Adventure_Character/Materials";
    private const string PrefabPath = "Assets/_Project/Resources/Characters/Adventure_Male.prefab";
    private const string FitMeshFolder = "Assets/_Project/Resources/Characters/Meshes/";
    private const string PulloverFitMeshPath = FitMeshFolder + "Man_Pullover_Fit.asset";
    private const string ArmsFitMeshPath = FitMeshFolder + "Man_Arms_Fit.asset";
    private const string PantsFitMeshPath = FitMeshFolder + "Man_Pants_Fit.asset";
    private const string LegacyRangerPrefabPath = "Assets/_Project/Resources/Characters/Ranger_Male.prefab";
    private const string ControllerPath = "Assets/_Project/Animations/Man.controller";
    private const string ZombieControllerPath = "Assets/_Project/Animations/Zombie.controller";

    private const string ShirtlessZombieSourcePath = "Assets/_Project/Characters/ShirtlessZombieFree/Prefabs/ShirtlessZombie_FREE_URP.prefab";
    private const string ZombieMaleSourcePath = "Assets/_Project/Characters/ZombieMale_AAB/Prefabs/URP/ZombieMale_AAB_URP.prefab";
    private const string ShirtlessZombieResourcePath = "Assets/_Project/Resources/Enemies/ShirtlessZombie.prefab";
    private const string ZombieMaleResourcePath = "Assets/_Project/Resources/Enemies/ZombieMale.prefab";
    private const string ZombieMaleBodyUrpMatPath = "Assets/_Project/Characters/ZombieMale_AAB/Model/Materials/URP/ZombieMale_Body_MAT_URP.mat";
    private const string RangerMaterialPath = "Assets/JC_StylizedModularCharacters/Materials/M_StylizedModularCharacter_Ranger_01.mat";
    private const string PlayerMaterialPath = "Assets/Kevin Iglesias/Human Animations/Unity Demo Scenes/Human Basic Motions/Materials/HumanBasicMotions_SceneDummy.mat";
    private const string FloodedGroundsMaterialsFolder = "Assets/Flooded_Grounds/Content/Materials";
    private const string FloodedGroundsTreesFolder = "Assets/Flooded_Grounds/Prefabs/Nature/Trees";

    private static readonly Color PlayerUniformColor = new Color(0.28f, 0.34f, 0.40f, 1f);
    private static readonly Color TreeBarkTintColor = new Color(0.76f, 0.71f, 0.66f, 1f);
    private static readonly Color TreeLeafTintColor = new Color(0.64f, 0.78f, 0.54f, 1f);
    private static readonly Color TreeBushTintColor = new Color(0.68f, 0.80f, 0.56f, 1f);

    private const string ResourceClipFolder = "Assets/_Project/Resources/Animations/Male/";
    private const string KevinAnimations = "Assets/Kevin Iglesias/Human Animations/Animations/";
    private const string UpperMaskPath = "Assets/Kevin Iglesias/Human Animations/Models/Avatar Masks/Human Body Upper Mask.mask";
    private const string RightHandMaskPath = "Assets/Kevin Iglesias/Human Animations/Models/Avatar Masks/Hands/Human Hand Right Mask.mask";
    private const string LeftHandMaskPath = "Assets/Kevin Iglesias/Human Animations/Models/Avatar Masks/Hands/Human Hand Left Mask.mask";

    private static readonly string[] WeaponMaterialPaths =
    {
        "Assets/ThirdParty/Low Poly Weapons VOL.1/Gun_MAT.mat",
        "Assets/ThirdParty/MYFG-Weapon Pack Lite/Materials/Axe01_D.mat",
        "Assets/ThirdParty/MYFG-Weapon Pack Lite/Materials/Sword01_D.mat",
        "Assets/ThirdParty/MYFG-Weapon Pack Lite/Materials/TH_Sword03_D.mat",
    };

    static ManAnimatorSetup()
    {
        EditorApplication.delayCall += EnsureSetupIfNeeded;
    }

    private static void EnsureSetupIfNeeded()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isUpdating)
        {
            return;
        }

        if (NeedsSetup())
        {
            Setup();
        }
    }

    private static bool NeedsSetup()
    {
        if (NeedsWeaponMaterialUpgrade() ||
            NeedsPlayerMaterialUpgrade() ||
            NeedsZombieMaleMaterialRepair() ||
            NeedsFloodedGroundsMaterialUpgrade() ||
            NeedsFloodedGroundsTreeRepair() ||
            NeedsSceneInBuildSettings(FloodedGroundsBackground.ScenePath))
        {
            return true;
        }

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null || controller.layers.Length < 4 || !controller.layers[0].iKPass)
        {
            return true;
        }

        AnimatorController zombieController = AssetDatabase.LoadAssetAtPath<AnimatorController>(ZombieControllerPath);
        if (zombieController == null || zombieController.layers.Length < 1 || !zombieController.layers[0].iKPass)
        {
            return true;
        }

        bool hasHoldingTwoHanded = false;
        bool hasMoveX = false;
        bool hasMoveZ = false;
        foreach (AnimatorControllerParameter param in controller.parameters)
        {
            if (param.name == "HoldingTwoHanded") hasHoldingTwoHanded = true;
            else if (param.name == "MoveX") hasMoveX = true;
            else if (param.name == "MoveZ") hasMoveZ = true;
        }
        if (!hasHoldingTwoHanded || !hasMoveX || !hasMoveZ)
        {
            return true;
        }

        bool hasValidLocomotionTree = false;
        foreach (ChildAnimatorState state in controller.layers[0].stateMachine.states)
        {
            if (state.state != null && state.state.name == "Locomotion" && state.state.motion is BlendTree tree)
            {
                bool usesSprintHunchClip = false;
                foreach (ChildMotion child in tree.children)
                {
                    if (child.motion != null && child.motion.name.Contains("Sprint01"))
                    {
                        usesSprintHunchClip = true;
                        break;
                    }
                }
                hasValidLocomotionTree = !usesSprintHunchClip && tree.blendType == BlendTreeType.FreeformDirectional2D && tree.children.Length >= 18;
                break;
            }
        }
        if (!hasValidLocomotionTree)
        {
            return true;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            return true;
        }

        if (NeedsFitMeshes(prefab))
        {
            return true;
        }

        Animator animator = prefab.GetComponent<Animator>();
        if (animator == null ||
            animator.runtimeAnimatorController != controller ||
            animator.applyRootMotion ||
            animator.cullingMode != AnimatorCullingMode.AlwaysAnimate)
        {
            return true;
        }

        if (prefab.GetComponent<CharacterController>() == null ||
            prefab.GetComponent<HumanController>() == null ||
            prefab.GetComponent<Interactor>() == null ||
            prefab.GetComponent<PlayerWeapons>() == null ||
            prefab.GetComponent<Health>() == null)
        {
            return true;
        }

        foreach (Collider col in prefab.GetComponentsInChildren<Collider>(true))
        {
            if (!(col is CharacterController))
            {
                return true;
            }
        }

        if (prefab.GetComponentInChildren<Rigidbody>(true) != null)
        {
            return true;
        }

        foreach (Renderer r in prefab.GetComponentsInChildren<Renderer>(true))
        {
            foreach (Material mat in r.sharedMaterials)
            {
                if (mat == null || mat.shader == null || !mat.shader.name.StartsWith("Universal Render Pipeline"))
                {
                    return true;
                }
            }
        }

        Health playerHealth = prefab != null ? prefab.GetComponent<Health>() : null;
        if (playerHealth == null)
        {
            return true;
        }

        SerializedObject serializedPlayerHealth = new SerializedObject(playerHealth);
        if (serializedPlayerHealth.FindProperty("healInPlaceOnZero").boolValue ||
            !Mathf.Approximately(serializedPlayerHealth.FindProperty("maxHealth").floatValue, 100f))
        {
            return true;
        }

        if (EnemyPrefabNeedsSetup(ShirtlessZombieResourcePath, zombieController) ||
            EnemyPrefabNeedsSetup(ZombieMaleResourcePath, zombieController))
        {
            return true;
        }

        return false;
    }

    private static bool EnemyPrefabNeedsSetup(string resourcePrefabPath, AnimatorController zombieController)
    {
        GameObject enemy = AssetDatabase.LoadAssetAtPath<GameObject>(resourcePrefabPath);
        if (enemy == null)
        {
            return true;
        }

        Animator anim = enemy.GetComponent<Animator>();
        if (anim == null || anim.runtimeAnimatorController != zombieController || anim.applyRootMotion)
        {
            return true;
        }

        foreach (Renderer r in enemy.GetComponentsInChildren<Renderer>(true))
        {
            foreach (Material mat in r.sharedMaterials)
            {
                if (mat == null || mat.shader == null || !mat.shader.name.StartsWith("Universal Render Pipeline"))
                {
                    return true;
                }
            }
        }

        return enemy.GetComponent<CharacterController>() == null ||
               enemy.GetComponent<Health>() == null ||
               enemy.GetComponent<ZombieAI>() == null;
    }

    private static bool NeedsSceneInBuildSettings(string scenePath)
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
        {
            return false;
        }

        foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
        {
            if (scene.path == scenePath && scene.enabled)
            {
                return false;
            }
        }

        return true;
    }

    private static bool NeedsFloodedGroundsMaterialUpgrade()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Flooded_Grounds"))
        {
            return false;
        }

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        Shader urpParticlesUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (urpLit == null)
        {
            return false;
        }

        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/Flooded_Grounds" });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null || mat.shader == null)
            {
                continue;
            }

            string shaderName = mat.shader.name;
            if (IsParticleMaterialAsset(path, shaderName))
            {
                if (urpParticlesUnlit != null && mat.shader != urpParticlesUnlit)
                {
                    return true;
                }
                continue;
            }

            if (ShouldSkipUrpMaterial(path, shaderName))
            {
                continue;
            }

            if (!shaderName.StartsWith("Universal Render Pipeline"))
            {
                return true;
            }

            if (IsBrokenFloodedGroundsUrpSurface(path, mat))
            {
                return true;
            }
        }

        return false;
    }

    private static bool NeedsPlayerMaterialUpgrade()
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
        {
            return false;
        }

        if (AssetDatabase.IsValidFolder(AdventureMaterialsFolder))
        {
            string[] advGuids = AssetDatabase.FindAssets("t:Material", new[] { AdventureMaterialsFolder });
            foreach (string guid in advGuids)
            {
                string advPath = AssetDatabase.GUIDToAssetPath(guid);
                Material advMat = AssetDatabase.LoadAssetAtPath<Material>(advPath);
                if (advMat != null && advMat.shader != urpLit)
                {
                    return true;
                }
            }
        }

        Material rangerMat = AssetDatabase.LoadAssetAtPath<Material>(RangerMaterialPath);
        if (rangerMat != null)
        {
            if (rangerMat.shader != urpLit)
            {
                return true;
            }

            if (rangerMat.HasProperty("_BaseMap") && rangerMat.GetTexture("_BaseMap") == null)
            {
                return true;
            }

            if (rangerMat.IsKeywordEnabled("_EMISSION") ||
                (rangerMat.HasProperty("_EmissionColor") && rangerMat.GetColor("_EmissionColor").maxColorComponent > 0.01f))
            {
                return true;
            }

            Color rangerColor = rangerMat.HasProperty("_BaseColor") ? rangerMat.GetColor("_BaseColor") : Color.white;
            if (!ColorsApproxEqual(rangerColor, Color.white))
            {
                return true;
            }
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(PlayerMaterialPath);
        if (mat == null)
        {
            return false;
        }

        if (mat.shader != urpLit)
        {
            return true;
        }

        if (mat.IsKeywordEnabled("_EMISSION") ||
            (mat.HasProperty("_EmissionColor") && mat.GetColor("_EmissionColor").maxColorComponent > 0.01f) ||
            (mat.HasProperty("_EmissionMap") && mat.GetTexture("_EmissionMap") != null))
        {
            return true;
        }

        Color current = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white;
        return !ColorsApproxEqual(current, PlayerUniformColor);
    }

    private static bool ColorsApproxEqual(Color a, Color b)
    {
        return Mathf.Abs(a.r - b.r) < 0.02f &&
               Mathf.Abs(a.g - b.g) < 0.02f &&
               Mathf.Abs(a.b - b.b) < 0.02f;
    }

    private static bool NeedsZombieMaleMaterialRepair()
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(ZombieMaleSourcePath);
        if (source == null)
        {
            return false;
        }

        foreach (Renderer r in source.GetComponentsInChildren<Renderer>(true))
        {
            foreach (Material mat in r.sharedMaterials)
            {
                if (mat == null || mat.shader == null || !mat.shader.name.StartsWith("Universal Render Pipeline"))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool NeedsFloodedGroundsTreeRepair()
    {
        if (!AssetDatabase.IsValidFolder(FloodedGroundsTreesFolder))
        {
            return false;
        }

        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { FloodedGroundsTreesFolder });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                continue;
            }

            if (prefab.GetComponent<Tree>() != null)
            {
                return true;
            }

            MeshFilter mf = prefab.GetComponent<MeshFilter>();
            MeshRenderer mr = prefab.GetComponent<MeshRenderer>();
            if (mf == null || mf.sharedMesh == null || mr == null)
            {
                return true;
            }

            foreach (Material mat in mr.sharedMaterials)
            {
                if (mat == null || mat.shader == null || !mat.shader.name.StartsWith("Universal Render Pipeline"))
                {
                    return true;
                }

                if (mat.HasProperty("_BaseColor"))
                {
                    Color expected = mat.name.IndexOf("Bark", System.StringComparison.OrdinalIgnoreCase) >= 0
                        ? TreeBarkTintColor
                        : GetTreeLeafTint(path);
                    if (!ColorsApproxEqual(mat.GetColor("_BaseColor"), expected))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static bool NeedsWeaponMaterialUpgrade()
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
        {
            return false;
        }

        if (AssetDatabase.IsValidFolder(AdventureMaterialsFolder))
        {
            string[] advGuids = AssetDatabase.FindAssets("t:Material", new[] { AdventureMaterialsFolder });
            foreach (string guid in advGuids)
            {
                string advPath = AssetDatabase.GUIDToAssetPath(guid);
                Material advMat = AssetDatabase.LoadAssetAtPath<Material>(advPath);
                if (advMat != null && advMat.shader != urpLit)
                {
                    return true;
                }
            }
        }

        foreach (string path in WeaponMaterialPaths)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null && mat.shader != urpLit)
            {
                return true;
            }
        }

        return false;
    }

    [MenuItem("Tools/Setup Man Animator")]
    public static void Setup()
    {
        UpgradeWeaponMaterialsToUrp();
        UpgradePlayerMaterialToUrp();
        RepairZombieMaleSourcePrefab();
        UpgradeFloodedGroundsMaterialsToUrp();
        RepairFloodedGroundsTrees();
        EnsureSceneInBuildSettings(FloodedGroundsBackground.ScenePath);

        AnimationClip idle = LoadClipWithFallback(ResourceClipFolder + "HumanM@Idle01.fbx", KevinAnimations + "Male/Idles/HumanM@Idle01.fbx");
        AnimationClip walk = LoadClipWithFallback(ResourceClipFolder + "HumanM@Walk01_Forward.fbx", KevinAnimations + "Male/Movement/Walk/HumanM@Walk01_Forward.fbx");
        AnimationClip run = LoadClipWithFallback(ResourceClipFolder + "HumanM@Run01_Forward.fbx", KevinAnimations + "Male/Movement/Run/HumanM@Run01_Forward.fbx");
        AnimationClip sprint = LoadClipWithFallback(ResourceClipFolder + "HumanM@Sprint01_Forward.fbx", KevinAnimations + "Male/Movement/Sprint/HumanM@Sprint01_Forward.fbx");
        AnimationClip jumpBegin = LoadClipWithFallback(KevinAnimations + "Male/Movement/Jump/HumanM@Jump01 - Begin.fbx", ResourceClipFolder + "HumanM@Jump01.fbx");
        AnimationClip fall = LoadClip(KevinAnimations + "Male/Movement/Jump/HumanM@Fall01.fbx");
        AnimationClip jumpLand = LoadClip(KevinAnimations + "Male/Movement/Jump/HumanM@Jump01 - Land.fbx");
        AnimationClip talk = LoadClip(KevinAnimations + "Male/Social/Conversation/HumanM@Talk01.fbx");
        AnimationClip grip = LoadClip(KevinAnimations + "Masked Poses/Human@ObjectGripHands01.fbx");
        AvatarMask upperMask = AssetDatabase.LoadAssetAtPath<AvatarMask>(UpperMaskPath);
        AvatarMask rightHandMask = AssetDatabase.LoadAssetAtPath<AvatarMask>(RightHandMaskPath);
        AvatarMask leftHandMask = AssetDatabase.LoadAssetAtPath<AvatarMask>(LeftHandMaskPath);

        if (idle == null || walk == null || run == null || sprint == null || jumpBegin == null ||
            talk == null || grip == null || upperMask == null || rightHandMask == null || leftHandMask == null)
        {
            Debug.LogWarning("ManAnimatorSetup: some Kevin Iglesias clips/masks are missing; keeping existing controllers and configuring prefabs.");
            AnimatorController existingPlayerController = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            AnimatorController existingZombieController = AssetDatabase.LoadAssetAtPath<AnimatorController>(ZombieControllerPath);
            ConfigurePlayerPrefab(existingPlayerController);
            if (existingZombieController != null)
            {
                ConfigureEnemyPrefab(ShirtlessZombieSourcePath, ShirtlessZombieResourcePath, existingZombieController);
                ConfigureEnemyPrefab(ZombieMaleSourcePath, ZombieMaleResourcePath, existingZombieController);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return;
        }

        AnimationClip attack = LoadClip(ResourceClipFolder + "Attack01.fbx");

        const string walkDir = KevinAnimations + "Male/Movement/Walk/";
        const string runDir = KevinAnimations + "Male/Movement/Run/";
        var playerLocomotionEntries = new (AnimationClip clip, Vector2 pos)[]
        {
            (idle, Vector2.zero),
            (walk, new Vector2(0f, 1.6f)),
            (LoadClip(walkDir + "HumanM@Walk01_Backward.fbx"), new Vector2(0f, -1.6f)),
            (LoadClip(walkDir + "HumanM@Walk01_Left.fbx"), new Vector2(-1.6f, 0f)),
            (LoadClip(walkDir + "HumanM@Walk01_Right.fbx"), new Vector2(1.6f, 0f)),
            (LoadClip(walkDir + "HumanM@Walk01_ForwardLeft.fbx"), new Vector2(-1.1314f, 1.1314f)),
            (LoadClip(walkDir + "HumanM@Walk01_ForwardRight.fbx"), new Vector2(1.1314f, 1.1314f)),
            (LoadClip(walkDir + "HumanM@Walk01_BackwardLeft.fbx"), new Vector2(-1.1314f, -1.1314f)),
            (LoadClip(walkDir + "HumanM@Walk01_BackwardRight.fbx"), new Vector2(1.1314f, -1.1314f)),
            (run, new Vector2(0f, 3.8f)),
            (LoadClip(runDir + "HumanM@Run01_Backward.fbx"), new Vector2(0f, -3.8f)),
            (LoadClip(runDir + "HumanM@Run01_Left.fbx"), new Vector2(-3.8f, 0f)),
            (LoadClip(runDir + "HumanM@Run01_Right.fbx"), new Vector2(3.8f, 0f)),
            (LoadClip(runDir + "HumanM@Run01_ForwardLeft.fbx"), new Vector2(-2.687f, 2.687f)),
            (LoadClip(runDir + "HumanM@Run01_ForwardRight.fbx"), new Vector2(2.687f, 2.687f)),
            (LoadClip(runDir + "HumanM@Run01_BackwardLeft.fbx"), new Vector2(-2.687f, -2.687f)),
            (LoadClip(runDir + "HumanM@Run01_BackwardRight.fbx"), new Vector2(2.687f, -2.687f)),
            // Use the natural upright Run01 clip at faster stride cadence for Sprint instead of the hunched Sprint01 clip.
            (run, new Vector2(0f, 6.2f)),
        };

        AnimatorController controller = BuildPlayerController(playerLocomotionEntries, jumpBegin, fall, jumpLand, talk, grip, upperMask, rightHandMask, leftHandMask, attack);
        AnimatorController zombieController = BuildZombieController(idle, walk, run, sprint, jumpBegin, fall, jumpLand);

        ConfigurePlayerPrefab(controller);
        ConfigureEnemyPrefab(ShirtlessZombieSourcePath, ShirtlessZombieResourcePath, zombieController);
        ConfigureEnemyPrefab(ZombieMaleSourcePath, ZombieMaleResourcePath, zombieController);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("ManAnimatorSetup: Player & Zombie controllers, prefabs, and URP weapon materials configured.");
    }

    private static AnimatorController BuildPlayerController(
        (AnimationClip clip, Vector2 pos)[] locomotionEntries,
        AnimationClip jumpBegin,
        AnimationClip fall,
        AnimationClip jumpLand,
        AnimationClip talk,
        AnimationClip grip,
        AvatarMask upperMask,
        AvatarMask rightHandMask,
        AvatarMask leftHandMask,
        AnimationClip attack)
    {
        EnsureDirectory(ControllerPath);
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
        {
            AssetDatabase.DeleteAsset(ControllerPath);
        }

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
        controller.AddParameter("MoveZ", AnimatorControllerParameterType.Float);
        controller.AddParameter(new AnimatorControllerParameter
        {
            name = "IsGrounded",
            type = AnimatorControllerParameterType.Bool,
            defaultBool = true
        });
        controller.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Talk", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Holding", AnimatorControllerParameterType.Bool);
        controller.AddParameter("HoldingTwoHanded", AnimatorControllerParameterType.Bool);

        BuildPlayerBaseLayer(controller, locomotionEntries, jumpBegin, fall, jumpLand);
        BuildUpperBodyLayer(controller, upperMask, talk, attack);
        BuildHandGripLayer(controller, "RightHandGrip", rightHandMask, grip, "Holding");
        BuildHandGripLayer(controller, "LeftHandGrip", leftHandMask, grip, "HoldingTwoHanded");
        return controller;
    }

    private static AnimatorController BuildZombieController(
        AnimationClip idle,
        AnimationClip walk,
        AnimationClip run,
        AnimationClip sprint,
        AnimationClip jumpBegin,
        AnimationClip fall,
        AnimationClip jumpLand)
    {
        EnsureDirectory(ZombieControllerPath);
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ZombieControllerPath) != null)
        {
            AssetDatabase.DeleteAsset(ZombieControllerPath);
        }

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ZombieControllerPath);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter(new AnimatorControllerParameter
        {
            name = "IsGrounded",
            type = AnimatorControllerParameterType.Bool,
            defaultBool = true
        });
        controller.AddParameter("Jump", AnimatorControllerParameterType.Trigger);

        BuildZombieBaseLayer(controller, idle, walk, run, sprint, jumpBegin, fall, jumpLand);
        return controller;
    }

    private static void ConfigurePlayerPrefab(AnimatorController controller)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(LegacyRangerPrefabPath) != null)
        {
            AssetDatabase.DeleteAsset(LegacyRangerPrefabPath);
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerSourcePath) != null)
        {
            EnsureDirectory(PrefabPath);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
            {
                AssetDatabase.DeleteAsset(PrefabPath);
            }

            if (!AssetDatabase.CopyAsset(PlayerSourcePath, PrefabPath))
            {
                Debug.LogError($"ManAnimatorSetup: failed to copy '{PlayerSourcePath}' to '{PrefabPath}'.");
                return;
            }
        }

        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(PrefabPath);
        if (prefabRoot == null)
        {
            Debug.LogError($"ManAnimatorSetup: could not load prefab '{PrefabPath}'.");
            return;
        }

        // Strip any source colliders/rigidbodies so only the CharacterController drives player physics and hit detection.
        foreach (Collider col in prefabRoot.GetComponentsInChildren<Collider>(true))
        {
            if (!(col is CharacterController))
            {
                Object.DestroyImmediate(col, true);
            }
        }

        foreach (Rigidbody rb in prefabRoot.GetComponentsInChildren<Rigidbody>(true))
        {
            Object.DestroyImmediate(rb, true);
        }

        Animator animator = prefabRoot.GetComponent<Animator>();
        if (animator != null)
        {
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        ConfigureCharacterComponents(prefabRoot);
        ApplyAthleticFitMeshes(prefabRoot);

        foreach (Renderer renderer in prefabRoot.GetComponentsInChildren<Renderer>(true))
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath);
        PrefabUtility.UnloadPrefabContents(prefabRoot);
    }

    private static bool NeedsFitMeshes(GameObject prefab)
    {
        Mesh pulloverFit = AssetDatabase.LoadAssetAtPath<Mesh>(PulloverFitMeshPath);
        Mesh armsFit = AssetDatabase.LoadAssetAtPath<Mesh>(ArmsFitMeshPath);
        Mesh pantsFit = AssetDatabase.LoadAssetAtPath<Mesh>(PantsFitMeshPath);
        if (pulloverFit == null || armsFit == null || pantsFit == null)
        {
            return true;
        }

        foreach (SkinnedMeshRenderer smr in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.name == "Man_Pullover_Mesh" && smr.sharedMesh != pulloverFit) return true;
            if (smr.name == "Man_Arms_Mesh" && smr.sharedMesh != armsFit) return true;
            if (smr.name == "Man_Pants_Mesh" && smr.sharedMesh != pantsFit) return true;
        }

        return false;
    }

    private static void ApplyAthleticFitMeshes(GameObject prefabRoot)
    {
        if (!Directory.Exists(FitMeshFolder))
        {
            Directory.CreateDirectory(FitMeshFolder);
        }

        foreach (SkinnedMeshRenderer smr in prefabRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            string targetPath = smr.name switch
            {
                "Man_Pullover_Mesh" => PulloverFitMeshPath,
                "Man_Arms_Mesh" => ArmsFitMeshPath,
                "Man_Pants_Mesh" => PantsFitMeshPath,
                _ => null,
            };

            if (string.IsNullOrEmpty(targetPath) || smr.sharedMesh == null)
            {
                continue;
            }

            Mesh sculpted = BuildFitMeshVariant(smr.sharedMesh, smr.bones, smr.name);
            if (AssetDatabase.LoadAssetAtPath<Mesh>(targetPath) != null)
            {
                AssetDatabase.DeleteAsset(targetPath);
            }

            AssetDatabase.CreateAsset(sculpted, targetPath);
            smr.sharedMesh = sculpted;
        }
    }

    private static Mesh BuildFitMeshVariant(Mesh sourceMesh, Transform[] bones, string meshName)
    {
        Mesh mesh = Object.Instantiate(sourceMesh);
        mesh.name = meshName + "_Fit";

        Vector3[] verts = mesh.vertices;
        BoneWeight[] weights = mesh.boneWeights;
        Matrix4x4[] bindposes = mesh.bindposes;

        if (bones == null || weights == null || weights.Length != verts.Length || bindposes == null || bindposes.Length != bones.Length)
        {
            return mesh;
        }

        var boneIndexByName = new System.Collections.Generic.Dictionary<string, int>();
        var boneBindPos = new Vector3[bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] != null && !boneIndexByName.ContainsKey(bones[i].name))
            {
                boneIndexByName[bones[i].name] = i;
            }
            boneBindPos[i] = bindposes[i].inverse.MultiplyPoint3x4(Vector3.zero);
        }

        int iSpine01 = GetBoneIdx(boneIndexByName, "spine_01");
        int iSpine02 = GetBoneIdx(boneIndexByName, "spine_02");
        int iSpine03 = GetBoneIdx(boneIndexByName, "spine_03");
        int iClavL = GetBoneIdx(boneIndexByName, "clavicle_l");
        int iClavR = GetBoneIdx(boneIndexByName, "clavicle_r");
        int iUpperArmL = GetBoneIdx(boneIndexByName, "upperarm_l");
        int iLowerArmL = GetBoneIdx(boneIndexByName, "lowerarm_l");
        int iLowerTwistL = GetBoneIdx(boneIndexByName, "lowerarm_twist_01_l");
        int iHandL = GetBoneIdx(boneIndexByName, "hand_l");
        int iUpperArmR = GetBoneIdx(boneIndexByName, "upperarm_r");
        int iLowerArmR = GetBoneIdx(boneIndexByName, "lowerarm_r");
        int iLowerTwistR = GetBoneIdx(boneIndexByName, "lowerarm_twist_01_r");
        int iHandR = GetBoneIdx(boneIndexByName, "hand_r");
        int iThighL = GetBoneIdx(boneIndexByName, "thigh_l");
        int iCalfL = GetBoneIdx(boneIndexByName, "calf_l");
        int iFootL = GetBoneIdx(boneIndexByName, "foot_l");
        int iThighR = GetBoneIdx(boneIndexByName, "thigh_r");
        int iCalfR = GetBoneIdx(boneIndexByName, "calf_r");
        int iFootR = GetBoneIdx(boneIndexByName, "foot_r");

        bool isPullover = meshName == "Man_Pullover_Mesh";
        bool isArms = meshName == "Man_Arms_Mesh";

        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 v = verts[i];
            BoneWeight bw = weights[i];

            // Keep chest/lat sculpting strictly below Man_Head_Mesh (min z = 1.436) so the collar & shoulder skin never pokes through.
            float wChest = SumBoneWeights(bw, iSpine03, iSpine02);
            if (wChest > 0.01f && v.z < 1.43f)
            {
                float zFade = Mathf.SmoothStep(1.22f, 1.31f, v.z) * (1f - Mathf.SmoothStep(1.37f, 1.43f, v.z));
                float mask = Mathf.Clamp01(wChest) * zFade;
                float cy = 0.02f;
                float dy = v.y - cy;
                v.x *= 1f + 0.055f * mask;
                v.y = cy + dy * (1f + (dy < 0f ? 0.08f : 0.05f) * mask);
            }

            float wWaist = SumBoneWeights(bw, iSpine01) + 0.55f * SumBoneWeights(bw, iSpine02);
            if (wWaist > 0.01f)
            {
                float zFade = Mathf.SmoothStep(1.07f, 1.14f, v.z) * (1f - Mathf.SmoothStep(1.22f, 1.29f, v.z));
                float mask = Mathf.Clamp01(wWaist) * zFade;
                float cy = 0.02f;
                v.x *= 1f - 0.042f * mask;
                v.y = cy + (v.y - cy) * (1f - 0.032f * mask);
            }

            float upperArmAmt = isPullover ? 0.115f : (isArms ? 0.085f : 0.095f);
            float upperArmMinT = isPullover ? 0.16f : 0f;
            float foreArmAmt = isPullover ? 0.105f : (isArms ? 0.090f : 0.085f);
            float foreArmMinT = isArms ? 0.12f : 0f;

            v = ExpandLimbMuscle(v, bw, boneBindPos, iUpperArmL, -1, iLowerArmL, upperArmAmt, 1f, 0f, upperArmMinT);
            v = ExpandLimbMuscle(v, bw, boneBindPos, iUpperArmR, -1, iLowerArmR, upperArmAmt, 1f, 0f, upperArmMinT);
            v = ExpandLimbMuscle(v, bw, boneBindPos, iLowerArmL, iLowerTwistL, iHandL, foreArmAmt, 0.72f, 0.88f, foreArmMinT);
            v = ExpandLimbMuscle(v, bw, boneBindPos, iLowerArmR, iLowerTwistR, iHandR, foreArmAmt, 0.72f, 0.88f, foreArmMinT);
            v = ExpandLimbMuscle(v, bw, boneBindPos, iThighL, -1, iCalfL, 0.045f, 1f, 0f, 0f);
            v = ExpandLimbMuscle(v, bw, boneBindPos, iThighR, -1, iCalfR, 0.045f, 1f, 0f, 0f);
            v = ExpandLimbMuscle(v, bw, boneBindPos, iCalfL, -1, iFootL, 0.045f, 0.70f, 0.92f, 0f);
            v = ExpandLimbMuscle(v, bw, boneBindPos, iCalfR, -1, iFootR, 0.045f, 0.70f, 0.92f, 0f);

            verts[i] = v;
        }

        mesh.vertices = verts;
        mesh.RecalculateBounds();
        return mesh;
    }

    private static int GetBoneIdx(System.Collections.Generic.Dictionary<string, int> map, string name)
    {
        return map.TryGetValue(name, out int idx) ? idx : -1;
    }

    private static float SumBoneWeights(BoneWeight bw, int b0, int b1 = -1, int b2 = -1)
    {
        float sum = 0f;
        if (bw.boneIndex0 == b0 || (b1 >= 0 && bw.boneIndex0 == b1) || (b2 >= 0 && bw.boneIndex0 == b2)) sum += bw.weight0;
        if (bw.boneIndex1 == b0 || (b1 >= 0 && bw.boneIndex1 == b1) || (b2 >= 0 && bw.boneIndex1 == b2)) sum += bw.weight1;
        if (bw.boneIndex2 == b0 || (b1 >= 0 && bw.boneIndex2 == b1) || (b2 >= 0 && bw.boneIndex2 == b2)) sum += bw.weight2;
        if (bw.boneIndex3 == b0 || (b1 >= 0 && bw.boneIndex3 == b1) || (b2 >= 0 && bw.boneIndex3 == b2)) sum += bw.weight3;
        return sum;
    }

    private static Vector3 ExpandLimbMuscle(
        Vector3 v,
        BoneWeight bw,
        Vector3[] boneBindPos,
        int startBone,
        int twistBone,
        int endBone,
        float radialAmount,
        float profilePower,
        float wristCutoffT,
        float minStartT)
    {
        if (startBone < 0 || endBone < 0)
        {
            return v;
        }

        float w = SumBoneWeights(bw, startBone, twistBone);
        if (w <= 0.01f)
        {
            return v;
        }

        Vector3 pA = boneBindPos[startBone];
        Vector3 pB = boneBindPos[endBone];
        Vector3 seg = pB - pA;
        float len = seg.magnitude;
        if (len < 0.02f)
        {
            return v;
        }

        Vector3 dir = seg / len;
        float t = Mathf.Clamp01(Vector3.Dot(v - pA, dir) / len);
        float belly = Mathf.Sin(Mathf.Pow(t, profilePower) * Mathf.PI);
        if (minStartT > 0.01f)
        {
            belly *= Mathf.SmoothStep(minStartT, minStartT + 0.14f, t);
        }
        if (wristCutoffT > 0.01f)
        {
            belly *= 1f - Mathf.SmoothStep(wristCutoffT - 0.22f, wristCutoffT, t);
        }

        if (belly <= 0.001f)
        {
            return v;
        }

        Vector3 centerOnAxis = pA + dir * (t * len);
        Vector3 radial = v - centerOnAxis;
        return v + radial * (radialAmount * w * belly);
    }

    private static void ConfigureEnemyPrefab(string sourcePath, string targetResourcePath, AnimatorController zombieController)
    {
        GameObject sourcePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
        if (sourcePrefab == null)
        {
            Debug.LogWarning($"ManAnimatorSetup: enemy source prefab not found at '{sourcePath}'.");
            return;
        }

        EnsureDirectory(targetResourcePath);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(targetResourcePath) != null)
        {
            AssetDatabase.DeleteAsset(targetResourcePath);
        }

        if (!AssetDatabase.CopyAsset(sourcePath, targetResourcePath))
        {
            Debug.LogError($"ManAnimatorSetup: failed to copy '{sourcePath}' to '{targetResourcePath}'.");
            return;
        }

        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(targetResourcePath);
        if (prefabRoot == null)
        {
            return;
        }

        Animator animator = prefabRoot.GetComponent<Animator>();
        if (animator != null)
        {
            animator.runtimeAnimatorController = zombieController;
            animator.applyRootMotion = false;
        }

        CharacterController cc = prefabRoot.GetComponent<CharacterController>();
        if (cc == null)
        {
            cc = prefabRoot.AddComponent<CharacterController>();
        }
        cc.height = 1.85f;
        cc.radius = 0.35f;
        cc.center = new Vector3(0f, 0.92f, 0f);
        cc.stepOffset = 0.3f;
        cc.skinWidth = 0.05f;

        Health health = prefabRoot.GetComponent<Health>();
        if (health == null)
        {
            health = prefabRoot.AddComponent<Health>();
        }
        SerializedObject serializedHealth = new SerializedObject(health);
        serializedHealth.FindProperty("maxHealth").floatValue = 100f;
        serializedHealth.FindProperty("respawnOnDeath").boolValue = false;
        serializedHealth.FindProperty("healInPlaceOnZero").boolValue = false;
        serializedHealth.ApplyModifiedPropertiesWithoutUndo();

        if (prefabRoot.GetComponent<ZombieAI>() == null)
        {
            prefabRoot.AddComponent<ZombieAI>();
        }

        PrefabUtility.SaveAsPrefabAsset(prefabRoot, targetResourcePath);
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

    private static void EnsureSceneInBuildSettings(string scenePath)
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
        {
            return;
        }

        var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        for (int i = 0; i < scenes.Count; i++)
        {
            if (scenes[i].path == scenePath)
            {
                if (!scenes[i].enabled)
                {
                    scenes[i] = new EditorBuildSettingsScene(scenePath, true);
                    EditorBuildSettings.scenes = scenes.ToArray();
                }
                return;
            }
        }

        scenes.Add(new EditorBuildSettingsScene(scenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    private static void UpgradeFloodedGroundsMaterialsToUrp()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Flooded_Grounds"))
        {
            return;
        }

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        Shader urpParticlesUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (urpLit == null)
        {
            return;
        }

        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/Flooded_Grounds" });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null || mat.shader == null)
            {
                continue;
            }

            string shaderName = mat.shader.name;
            if (IsParticleMaterialAsset(path, shaderName))
            {
                if (urpParticlesUnlit != null && mat.shader != urpParticlesUnlit)
                {
                    UpgradeParticleMaterialToUrp(mat, shaderName, urpParticlesUnlit);
                    EditorUtility.SetDirty(mat);
                }
                continue;
            }

            if (ShouldSkipUrpMaterial(path, shaderName))
            {
                continue;
            }

            if (mat.shader == urpLit)
            {
                if (IsBrokenFloodedGroundsUrpSurface(path, mat))
                {
                    RepairFloodedGroundsUrpSurface(mat);
                    EditorUtility.SetDirty(mat);
                }
                continue;
            }

            Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
            Vector2 mainScale = mat.HasProperty("_MainTex") ? mat.GetTextureScale("_MainTex") : Vector2.one;
            Vector2 mainOffset = mat.HasProperty("_MainTex") ? mat.GetTextureOffset("_MainTex") : Vector2.zero;
            Texture bumpTex = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap")
                : (mat.HasProperty("_BumpMap1") ? mat.GetTexture("_BumpMap1") : null);
            Color color = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
            float cutoff = mat.HasProperty("_Cutoff") ? mat.GetFloat("_Cutoff") : 0.5f;
            float mode = mat.HasProperty("_Mode") ? mat.GetFloat("_Mode") : 0f;
            bool wasCutout = Mathf.Approximately(mode, 1f) || mat.IsKeywordEnabled("_ALPHATEST_ON");
            bool isWater = shaderName.Contains("PBR_Water");

            mat.shader = urpLit;

            if (mainTex != null && mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", mainTex);
                mat.SetTextureScale("_BaseMap", mainScale);
                mat.SetTextureOffset("_BaseMap", mainOffset);
            }
            if (bumpTex != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", bumpTex);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (isWater)
            {
                if (mat.HasProperty("_BaseColor"))
                {
                    mat.SetColor("_BaseColor", new Color(0.10f, 0.24f, 0.26f, 0.85f));
                }
                if (mat.HasProperty("_Smoothness"))
                {
                    mat.SetFloat("_Smoothness", 0.9f);
                }
            }
            else
            {
                if (mat.HasProperty("_BaseColor"))
                {
                    mat.SetColor("_BaseColor", color);
                }
                if (mat.HasProperty("_Smoothness"))
                {
                    mat.SetFloat("_Smoothness", 0.25f);
                }
                if (mode >= 1.5f)
                {
                    ConfigureUrpTransparent(mat);
                }
                else if (wasCutout)
                {
                    ConfigureUrpCutout(mat, cutoff, CullMode.Back);
                }
                else
                {
                    ConfigureUrpOpaque(mat);
                }
            }

            EditorUtility.SetDirty(mat);
        }
    }

    private static bool IsParticleMaterialAsset(string assetPath, string shaderName)
    {
        return shaderName.Contains("Particle") ||
               (assetPath.Contains("ATM_") && !shaderName.Contains("Universal Render Pipeline"));
    }

    private static bool IsBrokenFloodedGroundsUrpSurface(string assetPath, Material mat)
    {
        string normalizedPath = assetPath.Replace('\\', '/');
        if (!normalizedPath.StartsWith(FloodedGroundsMaterialsFolder) || !TryGetSavedFloat(mat, "_Mode", out float mode))
        {
            return false;
        }

        float alphaClip = mat.HasProperty("_AlphaClip") ? mat.GetFloat("_AlphaClip") : 0f;
        float surface = mat.HasProperty("_Surface") ? mat.GetFloat("_Surface") : 0f;

        if (Mathf.Approximately(mode, 0f))
        {
            return alphaClip > 0.5f || mat.IsKeywordEnabled("_ALPHATEST_ON") || mat.renderQueue == (int)RenderQueue.AlphaTest;
        }

        if (mode >= 1.5f)
        {
            return surface < 0.5f || alphaClip > 0.5f || mat.renderQueue != (int)RenderQueue.Transparent;
        }

        return false;
    }

    private static void RepairFloodedGroundsUrpSurface(Material mat)
    {
        float mode = TryGetSavedFloat(mat, "_Mode", out float savedMode) ? savedMode : 0f;
        if (mode >= 1.5f)
        {
            ConfigureUrpTransparent(mat);
        }
        else if (Mathf.Approximately(mode, 1f))
        {
            float cutoff = mat.HasProperty("_Cutoff") ? mat.GetFloat("_Cutoff") : 0.5f;
            ConfigureUrpCutout(mat, cutoff, CullMode.Back);
        }
        else
        {
            ConfigureUrpOpaque(mat);
        }
    }

    private static bool TryGetSavedFloat(Material mat, string propName, out float value)
    {
        value = 0f;
        SerializedObject so = new SerializedObject(mat);
        SerializedProperty floats = so.FindProperty("m_SavedProperties.m_Floats");
        if (floats == null || !floats.isArray)
        {
            return false;
        }

        for (int i = 0; i < floats.arraySize; i++)
        {
            SerializedProperty entry = floats.GetArrayElementAtIndex(i);
            SerializedProperty key = entry.FindPropertyRelative("first");
            if (key != null && key.stringValue == propName)
            {
                SerializedProperty val = entry.FindPropertyRelative("second");
                if (val != null)
                {
                    value = val.floatValue;
                    return true;
                }
            }
        }

        return false;
    }

    private static void ConfigureUrpOpaque(Material mat)
    {
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
        if (mat.HasProperty("_AlphaToMask")) mat.SetFloat("_AlphaToMask", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.One);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.Zero);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 1f);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Back);
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Opaque");
        mat.renderQueue = -1;
        mat.enableInstancing = true;
    }

    private static void ConfigureUrpCutout(Material mat, float cutoff, CullMode cullMode)
    {
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
        if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", cutoff);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.One);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.Zero);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 1f);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)cullMode);
        mat.EnableKeyword("_ALPHATEST_ON");
        mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "TransparentCutout");
        mat.renderQueue = (int)RenderQueue.AlphaTest;
        mat.enableInstancing = true;
    }

    private static void ConfigureUrpTransparent(Material mat)
    {
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
        if (mat.HasProperty("_AlphaToMask")) mat.SetFloat("_AlphaToMask", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;
        mat.enableInstancing = true;
    }

    private static void UpgradeParticleMaterialToUrp(Material mat, string originalShaderName, Shader urpParticlesUnlit)
    {
        Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
        Vector2 mainScale = mat.HasProperty("_MainTex") ? mat.GetTextureScale("_MainTex") : Vector2.one;
        Vector2 mainOffset = mat.HasProperty("_MainTex") ? mat.GetTextureOffset("_MainTex") : Vector2.zero;
        Color tint = mat.HasProperty("_TintColor")
            ? mat.GetColor("_TintColor")
            : (mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white);
        bool isAdditive = originalShaderName.IndexOf("Additive", System.StringComparison.OrdinalIgnoreCase) >= 0;

        mat.shader = urpParticlesUnlit;

        if (mainTex != null && mat.HasProperty("_BaseMap"))
        {
            mat.SetTexture("_BaseMap", mainTex);
            mat.SetTextureScale("_BaseMap", mainScale);
            mat.SetTextureOffset("_BaseMap", mainOffset);
        }
        if (mat.HasProperty("_BaseColor"))
        {
            mat.SetColor("_BaseColor", tint);
        }
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_ColorMode")) mat.SetFloat("_ColorMode", 0f);
        if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", isAdditive ? 2f : 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(isAdditive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;
    }

    private static Color GetTreeLeafTint(string treeAssetPath)
    {
        bool isBushOrCrinkly = treeAssetPath.IndexOf("Bush", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                               treeAssetPath.IndexOf("Crinkly", System.StringComparison.OrdinalIgnoreCase) >= 0;
        return isBushOrCrinkly ? TreeBushTintColor : TreeLeafTintColor;
    }

    private static void UpgradePlayerMaterialToUrp()
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
        {
            return;
        }

        UpgradeRangerMaterialToUrp(urpLit);
        UpgradeAdventureMaterialsToUrp(urpLit);

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(PlayerMaterialPath);
        if (mat == null)
        {
            return;
        }

        if (mat.shader != urpLit)
        {
            Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
            Vector2 mainScale = mat.HasProperty("_MainTex") ? mat.GetTextureScale("_MainTex") : Vector2.one;
            Vector2 mainOffset = mat.HasProperty("_MainTex") ? mat.GetTextureOffset("_MainTex") : Vector2.zero;

            mat.shader = urpLit;
            if (mainTex != null && mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", mainTex);
                mat.SetTextureScale("_BaseMap", mainScale);
                mat.SetTextureOffset("_BaseMap", mainOffset);
            }
        }

        if (mat.HasProperty("_BaseColor"))
        {
            mat.SetColor("_BaseColor", PlayerUniformColor);
        }
        if (mat.HasProperty("_Smoothness"))
        {
            mat.SetFloat("_Smoothness", 0.22f);
        }
        if (mat.HasProperty("_Metallic"))
        {
            mat.SetFloat("_Metallic", 0.06f);
        }

        mat.DisableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        if (mat.HasProperty("_EmissionColor"))
        {
            mat.SetColor("_EmissionColor", Color.black);
        }
        if (mat.HasProperty("_EmissionMap"))
        {
            mat.SetTexture("_EmissionMap", null);
        }
        ConfigureUrpOpaque(mat);
        EditorUtility.SetDirty(mat);
    }

    private static void UpgradeRangerMaterialToUrp(Shader urpLit)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(RangerMaterialPath);
        if (mat == null)
        {
            return;
        }

        Texture albedo = GetMaterialTextureOrSaved(mat, "_BaseMap", "_MainTex", "_BaseColorMap");
        Texture normalMap = GetMaterialTextureOrSaved(mat, "_BumpMap", "_NormalMap");
        Texture occlusionMap = GetMaterialTextureOrSaved(mat, "_OcclusionMap");

        if (mat.shader != urpLit)
        {
            mat.shader = urpLit;
        }

        if (albedo != null && mat.HasProperty("_BaseMap"))
        {
            mat.SetTexture("_BaseMap", albedo);
            mat.SetTextureScale("_BaseMap", Vector2.one);
            mat.SetTextureOffset("_BaseMap", Vector2.zero);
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

        if (occlusionMap != null && mat.HasProperty("_OcclusionMap"))
        {
            mat.SetTexture("_OcclusionMap", occlusionMap);
            if (mat.HasProperty("_OcclusionStrength"))
            {
                mat.SetFloat("_OcclusionStrength", 1f);
            }
        }

        if (mat.HasProperty("_MetallicGlossMap"))
        {
            mat.SetTexture("_MetallicGlossMap", null);
        }
        mat.DisableKeyword("_METALLICSPECGLOSSMAP");

        if (mat.HasProperty("_BaseColor"))
        {
            mat.SetColor("_BaseColor", Color.white);
        }
        if (mat.HasProperty("_Metallic"))
        {
            mat.SetFloat("_Metallic", 0.08f);
        }
        if (mat.HasProperty("_Smoothness"))
        {
            mat.SetFloat("_Smoothness", 0.28f);
        }

        mat.DisableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        if (mat.HasProperty("_EmissionColor"))
        {
            mat.SetColor("_EmissionColor", Color.black);
        }
        if (mat.HasProperty("_EmissionMap"))
        {
            mat.SetTexture("_EmissionMap", null);
        }

        ConfigureUrpOpaque(mat);
        EditorUtility.SetDirty(mat);
    }

    private static void UpgradeAdventureMaterialsToUrp(Shader urpLit)
    {
        if (!AssetDatabase.IsValidFolder(AdventureMaterialsFolder))
        {
            return;
        }

        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { AdventureMaterialsFolder });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                continue;
            }

            Texture albedo = GetMaterialTextureOrSaved(mat, "_BaseMap", "_MainTex");
            Texture normalMap = GetMaterialTextureOrSaved(mat, "_BumpMap");
            Texture occlusionMap = GetMaterialTextureOrSaved(mat, "_OcclusionMap");

            if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            if (albedo != null && mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", albedo);
                mat.SetTextureScale("_BaseMap", Vector2.one);
                mat.SetTextureOffset("_BaseMap", Vector2.zero);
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

            if (occlusionMap != null && mat.HasProperty("_OcclusionMap"))
            {
                mat.SetTexture("_OcclusionMap", occlusionMap);
                if (mat.HasProperty("_OcclusionStrength"))
                {
                    mat.SetFloat("_OcclusionStrength", 1f);
                }
            }

            if (mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", null);
            }
            mat.DisableKeyword("_METALLICSPECGLOSSMAP");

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
                mat.SetFloat("_Smoothness", 0.25f);
            }

            mat.DisableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", Color.black);
            }

            ConfigureUrpOpaque(mat);
            EditorUtility.SetDirty(mat);
        }
    }

    private static Texture GetMaterialTextureOrSaved(Material mat, params string[] propNames)
    {
        foreach (string prop in propNames)
        {
            if (mat.HasProperty(prop))
            {
                Texture tex = mat.GetTexture(prop);
                if (tex != null)
                {
                    return tex;
                }
            }
        }

        SerializedObject serializedMat = new SerializedObject(mat);
        SerializedProperty texEnvs = serializedMat.FindProperty("m_SavedProperties.m_TexEnvs");
        if (texEnvs == null || !texEnvs.isArray)
        {
            return null;
        }

        foreach (string prop in propNames)
        {
            for (int i = 0; i < texEnvs.arraySize; i++)
            {
                SerializedProperty entry = texEnvs.GetArrayElementAtIndex(i);
                SerializedProperty nameProp = entry.FindPropertyRelative("first");
                if (nameProp != null && nameProp.stringValue == prop)
                {
                    SerializedProperty texProp = entry.FindPropertyRelative("second.m_Texture");
                    if (texProp != null && texProp.objectReferenceValue is Texture savedTex)
                    {
                        return savedTex;
                    }
                }
            }
        }

        return null;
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
                Material mat = mats[i];
                if (mat == null || mat.shader == null || !mat.shader.name.StartsWith("Universal Render Pipeline"))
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

    private static void RepairFloodedGroundsTrees()
    {
        if (!AssetDatabase.IsValidFolder(FloodedGroundsTreesFolder))
        {
            return;
        }

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
        {
            return;
        }

        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { FloodedGroundsTreesFolder });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(path);

            Mesh embeddedMesh = null;
            Material barkMat = null;
            Material leafMat = null;

            foreach (UnityEngine.Object obj in subAssets)
            {
                if (obj is Mesh mesh && embeddedMesh == null)
                {
                    embeddedMesh = mesh;
                }
                else if (obj is Material mat)
                {
                    if (mat.name.IndexOf("Bark", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        barkMat = mat;
                    }
                    else if (mat.name.IndexOf("Leaf", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        leafMat = mat;
                    }
                }
            }

            if (barkMat != null)
            {
                if (barkMat.shader != urpLit)
                {
                    Texture tex = barkMat.HasProperty("_MainTex") ? barkMat.GetTexture("_MainTex") : null;
                    barkMat.shader = urpLit;
                    if (tex != null && barkMat.HasProperty("_BaseMap")) barkMat.SetTexture("_BaseMap", tex);
                    ConfigureUrpOpaque(barkMat);
                }

                if (barkMat.HasProperty("_BaseColor")) barkMat.SetColor("_BaseColor", TreeBarkTintColor);
                if (barkMat.HasProperty("_Smoothness")) barkMat.SetFloat("_Smoothness", 0.08f);
                if (barkMat.HasProperty("_Metallic")) barkMat.SetFloat("_Metallic", 0f);
                EditorUtility.SetDirty(barkMat);
            }

            if (leafMat != null)
            {
                if (leafMat.shader != urpLit)
                {
                    Texture tex = leafMat.HasProperty("_MainTex") ? leafMat.GetTexture("_MainTex") : null;
                    float cutoff = leafMat.HasProperty("_Cutoff") ? leafMat.GetFloat("_Cutoff") : 0.45f;
                    leafMat.shader = urpLit;
                    if (tex != null && leafMat.HasProperty("_BaseMap")) leafMat.SetTexture("_BaseMap", tex);
                    ConfigureUrpCutout(leafMat, Mathf.Clamp(cutoff, 0.25f, 0.7f), CullMode.Off);
                }

                if (leafMat.HasProperty("_BaseColor")) leafMat.SetColor("_BaseColor", GetTreeLeafTint(path));
                if (leafMat.HasProperty("_Smoothness")) leafMat.SetFloat("_Smoothness", 0.05f);
                if (leafMat.HasProperty("_Metallic")) leafMat.SetFloat("_Metallic", 0f);
                EditorUtility.SetDirty(leafMat);
            }

            if (embeddedMesh == null)
            {
                continue;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            if (root == null)
            {
                continue;
            }

            Tree treeComp = root.GetComponent<Tree>();
            if (treeComp != null)
            {
                Object.DestroyImmediate(treeComp, true);
            }

            MeshFilter mf = root.GetComponent<MeshFilter>();
            if (mf == null)
            {
                mf = root.AddComponent<MeshFilter>();
            }
            mf.sharedMesh = embeddedMesh;

            MeshRenderer mr = root.GetComponent<MeshRenderer>();
            if (mr == null)
            {
                mr = root.AddComponent<MeshRenderer>();
            }

            int subMeshCount = Mathf.Max(1, embeddedMesh.subMeshCount);
            if (subMeshCount == 1)
            {
                mr.sharedMaterials = new[] { barkMat ?? leafMat };
            }
            else
            {
                SubMeshDescriptor s0 = embeddedMesh.GetSubMesh(0);
                SubMeshDescriptor s1 = embeddedMesh.GetSubMesh(1);
                bool firstIsBark = s0.bounds.min.y <= s1.bounds.min.y;
                Material[] mats = new Material[subMeshCount];
                mats[0] = firstIsBark ? (barkMat ?? leafMat) : (leafMat ?? barkMat);
                mats[1] = firstIsBark ? (leafMat ?? barkMat) : (barkMat ?? leafMat);
                for (int i = 2; i < subMeshCount; i++)
                {
                    mats[i] = leafMat ?? barkMat;
                }
                mr.sharedMaterials = mats;
            }

            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
    }

    private static bool ShouldSkipUrpMaterial(string assetPath, string shaderName)
    {
        return shaderName.Contains("Skybox") ||
               shaderName.Contains("Hidden/") ||
               assetPath.Contains("PostProcessing") ||
               assetPath.Contains("SrcMaterials") ||
               assetPath.Contains("SrcMeshes");
    }

    private static void UpgradeWeaponMaterialsToUrp()
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null)
        {
            return;
        }

        foreach (string path in WeaponMaterialPaths)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null || mat.shader == urpLit)
            {
                continue;
            }

            Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
            Color color = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
            if (path.Contains("MYFG-Weapon Pack Lite"))
            {
                color = Color.white;
            }

            mat.shader = urpLit;
            if (mainTex != null && mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", mainTex);
            }
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }
            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", 0.35f);
            }
            if (mat.HasProperty("_Metallic"))
            {
                mat.SetFloat("_Metallic", 0.1f);
            }

            EditorUtility.SetDirty(mat);
        }
    }

    private static void ConfigureCharacterComponents(GameObject prefabRoot)
    {
        CharacterController cc = prefabRoot.GetComponent<CharacterController>();
        if (cc == null)
        {
            cc = prefabRoot.AddComponent<CharacterController>();
        }
        cc.height = 1.8f;
        cc.radius = 0.3f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.stepOffset = 0.3f;
        cc.skinWidth = 0.05f;

        if (prefabRoot.GetComponent<KeyRing>() == null)
        {
            prefabRoot.AddComponent<KeyRing>();
        }

        Interactor interactor = prefabRoot.GetComponent<Interactor>();
        if (interactor == null)
        {
            interactor = prefabRoot.AddComponent<Interactor>();
        }

        SerializedObject serializedInteractor = new SerializedObject(interactor);
        serializedInteractor.FindProperty("mode").enumValueIndex = (int)DetectionMode.SphereClosestInFront;
        serializedInteractor.FindProperty("maxDistance").floatValue = 2.5f;
        serializedInteractor.FindProperty("sphereRadius").floatValue = 2.5f;
        serializedInteractor.FindProperty("viewAngle").floatValue = 140f;
        serializedInteractor.FindProperty("sphereOriginOffset").vector3Value = new Vector3(0f, 0.9f, 0f);
        serializedInteractor.FindProperty("requireLineOfSight").boolValue = false;
        serializedInteractor.FindProperty("triggerInteraction").enumValueIndex = (int)QueryTriggerInteraction.Collide;
        serializedInteractor.FindProperty("key").enumValueIndex = (int)InteractKey.E;
        serializedInteractor.ApplyModifiedPropertiesWithoutUndo();

        Health health = prefabRoot.GetComponent<Health>();
        if (health == null)
        {
            health = prefabRoot.AddComponent<Health>();
        }
        SerializedObject serializedHealth = new SerializedObject(health);
        serializedHealth.FindProperty("maxHealth").floatValue = 100f;
        serializedHealth.FindProperty("respawnOnDeath").boolValue = false;
        serializedHealth.FindProperty("healInPlaceOnZero").boolValue = false;
        serializedHealth.ApplyModifiedPropertiesWithoutUndo();

        if (prefabRoot.GetComponent<HumanController>() == null)
        {
            prefabRoot.AddComponent<HumanController>();
        }

        if (prefabRoot.GetComponent<PlayerWeapons>() == null)
        {
            prefabRoot.AddComponent<PlayerWeapons>();
        }
    }

    private static void BuildPlayerBaseLayer(
        AnimatorController controller,
        (AnimationClip clip, Vector2 pos)[] locomotionEntries,
        AnimationClip jumpBegin,
        AnimationClip fall,
        AnimationClip jumpLand)
    {
        AnimatorControllerLayer[] layers = controller.layers;
        layers[0].iKPass = true;
        controller.layers = layers;

        AnimatorStateMachine root = controller.layers[0].stateMachine;

        AnimatorState locomotion = root.AddState("Locomotion");
        BlendTree tree = new BlendTree
        {
            name = "Locomotion",
            blendType = BlendTreeType.FreeformDirectional2D,
            blendParameter = "MoveX",
            blendParameterY = "MoveZ",
        };
        AssetDatabase.AddObjectToAsset(tree, controller);

        foreach ((AnimationClip clip, Vector2 pos) in locomotionEntries)
        {
            if (clip != null)
            {
                tree.AddChild(clip, pos);
            }
        }

        ChildMotion[] children = tree.children;
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].position.y > 5.5f)
            {
                children[i].timeScale = 1.32f;
            }
        }
        tree.children = children;

        locomotion.motion = tree;
        root.defaultState = locomotion;

        BuildAirborneTransitions(root, locomotion, jumpBegin, fall, jumpLand);
    }

    private static void BuildZombieBaseLayer(
        AnimatorController controller,
        AnimationClip idle,
        AnimationClip walk,
        AnimationClip run,
        AnimationClip sprint,
        AnimationClip jumpBegin,
        AnimationClip fall,
        AnimationClip jumpLand)
    {
        AnimatorControllerLayer[] layers = controller.layers;
        layers[0].iKPass = true;
        controller.layers = layers;

        AnimatorStateMachine root = controller.layers[0].stateMachine;

        AnimatorState locomotion = root.AddState("Locomotion");
        BlendTree tree = new BlendTree
        {
            name = "Locomotion",
            blendType = BlendTreeType.Simple1D,
            blendParameter = "Speed",
            useAutomaticThresholds = false,
        };
        AssetDatabase.AddObjectToAsset(tree, controller);

        tree.AddChild(idle, 0f);
        tree.AddChild(walk, 1.5f);
        tree.AddChild(run, 3.5f);
        tree.AddChild(sprint, 6f);

        ChildMotion[] children = tree.children;
        if (children.Length == 4)
        {
            children[0].threshold = 0f;
            children[1].threshold = 1.5f;
            children[2].threshold = 3.5f;
            children[3].threshold = 6f;
            tree.children = children;
        }

        locomotion.motion = tree;
        root.defaultState = locomotion;

        BuildAirborneTransitions(root, locomotion, jumpBegin, fall, jumpLand);
    }

    private static void BuildAirborneTransitions(
        AnimatorStateMachine root,
        AnimatorState locomotion,
        AnimationClip jumpBegin,
        AnimationClip fall,
        AnimationClip jumpLand)
    {
        AnimatorState jumpState = root.AddState("JumpBegin");
        jumpState.motion = jumpBegin;

        AnimatorStateTransition toJump = root.AddAnyStateTransition(jumpState);
        toJump.hasExitTime = false;
        toJump.duration = 0.05f;
        toJump.canTransitionToSelf = false;
        toJump.AddCondition(AnimatorConditionMode.If, 0f, "Jump");

        if (fall != null)
        {
            AnimatorState fallState = root.AddState("Fall");
            fallState.motion = fall;

            AnimatorStateTransition jumpToFall = jumpState.AddTransition(fallState);
            jumpToFall.hasExitTime = true;
            jumpToFall.exitTime = 0.85f;
            jumpToFall.duration = 0.1f;
            jumpToFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");

            AnimatorStateTransition jumpToLocomotion = jumpState.AddTransition(locomotion);
            jumpToLocomotion.hasExitTime = true;
            jumpToLocomotion.exitTime = 0.5f;
            jumpToLocomotion.duration = 0.1f;
            jumpToLocomotion.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");

            AnimatorStateTransition locomotionToFall = locomotion.AddTransition(fallState);
            locomotionToFall.hasExitTime = false;
            locomotionToFall.duration = 0.15f;
            locomotionToFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");

            if (jumpLand != null)
            {
                AnimatorState landState = root.AddState("Land");
                landState.motion = jumpLand;

                AnimatorStateTransition fallToLand = fallState.AddTransition(landState);
                fallToLand.hasExitTime = false;
                fallToLand.duration = 0.08f;
                fallToLand.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");

                AnimatorStateTransition landToLocomotion = landState.AddTransition(locomotion);
                landToLocomotion.hasExitTime = true;
                landToLocomotion.exitTime = 0.65f;
                landToLocomotion.duration = 0.12f;

                AnimatorStateTransition landMoveInterrupt = landState.AddTransition(locomotion);
                landMoveInterrupt.hasExitTime = false;
                landMoveInterrupt.duration = 0.1f;
                landMoveInterrupt.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            }
            else
            {
                AnimatorStateTransition fallToLocomotion = fallState.AddTransition(locomotion);
                fallToLocomotion.hasExitTime = false;
                fallToLocomotion.duration = 0.1f;
                fallToLocomotion.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
            }
        }
        else
        {
            AnimatorStateTransition jumpOut = jumpState.AddTransition(locomotion);
            jumpOut.hasExitTime = true;
            jumpOut.exitTime = 0.85f;
            jumpOut.duration = 0.1f;
        }
    }

    private static void BuildUpperBodyLayer(AnimatorController controller, AvatarMask upperMask, AnimationClip talk, AnimationClip attack)
    {
        controller.AddLayer("UpperBody");

        int layerIndex = controller.layers.Length - 1;
        AnimatorControllerLayer[] layers = controller.layers;
        layers[layerIndex].defaultWeight = 1f;
        layers[layerIndex].avatarMask = upperMask;
        layers[layerIndex].blendingMode = AnimatorLayerBlendingMode.Override;
        controller.layers = layers;

        AnimatorStateMachine upper = controller.layers[layerIndex].stateMachine;
        AnimatorState empty = upper.AddState("Empty");
        upper.defaultState = empty;

        AnimatorState talkState = upper.AddState("Talk");
        talkState.motion = talk;

        AnimatorStateTransition toTalk = upper.AddAnyStateTransition(talkState);
        toTalk.hasExitTime = false;
        toTalk.duration = 0.1f;
        toTalk.canTransitionToSelf = false;
        toTalk.AddCondition(AnimatorConditionMode.If, 0f, "Talk");

        AnimatorStateTransition talkOut = talkState.AddTransition(empty);
        talkOut.hasExitTime = true;
        talkOut.exitTime = 0.9f;
        talkOut.duration = 0.15f;

        if (attack != null)
        {
            AnimatorState attackState = upper.AddState("Attack");
            attackState.motion = attack;

            AnimatorStateTransition toAttack = upper.AddAnyStateTransition(attackState);
            toAttack.hasExitTime = false;
            toAttack.duration = 0.05f;
            toAttack.canTransitionToSelf = false;
            toAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

            AnimatorStateTransition attackOut = attackState.AddTransition(empty);
            attackOut.hasExitTime = true;
            attackOut.exitTime = 0.9f;
            attackOut.duration = 0.1f;
        }
    }

    private static void BuildHandGripLayer(AnimatorController controller, string layerName, AvatarMask handMask, AnimationClip grip, string boolParam)
    {
        controller.AddLayer(layerName);

        int layerIndex = controller.layers.Length - 1;
        AnimatorControllerLayer[] layers = controller.layers;
        layers[layerIndex].defaultWeight = 1f;
        layers[layerIndex].avatarMask = handMask;
        layers[layerIndex].blendingMode = AnimatorLayerBlendingMode.Override;
        controller.layers = layers;

        AnimatorStateMachine gripMachine = controller.layers[layerIndex].stateMachine;
        AnimatorState empty = gripMachine.AddState("Empty");
        AnimatorState hold = gripMachine.AddState("Hold");
        hold.motion = grip;
        gripMachine.defaultState = empty;

        AnimatorStateTransition toHold = empty.AddTransition(hold);
        toHold.hasExitTime = false;
        toHold.duration = 0.1f;
        toHold.AddCondition(AnimatorConditionMode.If, 0f, boolParam);

        AnimatorStateTransition toEmpty = hold.AddTransition(empty);
        toEmpty.hasExitTime = false;
        toEmpty.duration = 0.1f;
        toEmpty.AddCondition(AnimatorConditionMode.IfNot, 0f, boolParam);
    }

    private static AnimationClip LoadClip(string path)
    {
        return AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
    }

    private static AnimationClip LoadClipWithFallback(params string[] paths)
    {
        foreach (string path in paths)
        {
            AnimationClip clip = LoadClip(path);
            if (clip != null)
            {
                return clip;
            }
        }

        return null;
    }
}
#endif
