using System.Collections;
using Conquerror.Interaction;
using Conquerror.Interaction.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Spawns and manages the player character and the gameplay start gate when SampleScene loads.
/// The world, pickups, and UI are delegated to WorldBootstrap, PickupSpawner, and HudBootstrap.
/// Skips auto-spawning if a player controller or Interactor already exists in the scene.
/// </summary>
public static class CharacterSpawner
{
    private const string CharacterResourcePath = GameConstants.PlayerPrefabResourcePath;
    private const string FallbackCharacterResourcePath = GameConstants.FallbackPlayerPrefabResourcePath;
    private const string DefaultWeapon = GameConstants.DefaultWeaponName;

    private static GameObject spawnedCharacter;
    private static GameObject preloadedCharacterPrefab;
    private static Material runtimeUniformMaterial;
    private static bool sceneLoadedSubscribed;

    /// <summary>The spawned character, or null if none is active.</summary>
    public static GameObject SpawnedCharacter => spawnedCharacter;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        spawnedCharacter = null;
        preloadedCharacterPrefab = null;
        if (runtimeUniformMaterial != null)
        {
            Object.Destroy(runtimeUniformMaterial);
            runtimeUniformMaterial = null;
        }
        if (sceneLoadedSubscribed)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            sceneLoadedSubscribed = false;
        }
    }

    public static IEnumerator PreloadPlayerPrefabRoutine()
    {
        if (preloadedCharacterPrefab != null)
        {
            yield break;
        }

        ResourceRequest req = Resources.LoadAsync<GameObject>(CharacterResourcePath);
        while (!req.isDone)
        {
            yield return null;
        }

        preloadedCharacterPrefab = req.asset as GameObject;
        if (preloadedCharacterPrefab == null)
        {
            ResourceRequest fallbackReq = Resources.LoadAsync<GameObject>(FallbackCharacterResourcePath);
            while (!fallbackReq.isDone)
            {
                yield return null;
            }
            preloadedCharacterPrefab = fallbackReq.asset as GameObject;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void SpawnOnSceneLoad()
    {
        if (!sceneLoadedSubscribed)
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            sceneLoadedSubscribed = true;
        }

        HandleSceneLoaded(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene loadedScene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
        {
            return;
        }

        HandleSceneLoaded(loadedScene);
    }

    private static void HandleSceneLoaded(Scene activeScene)
    {
        // Respect scenes that already provide their own player/interactor (e.g. Conquerror InteractionDemo).
        if (Object.FindFirstObjectByType<HumanController>() != null || Object.FindFirstObjectByType<Interactor>() != null)
        {
            return;
        }

        // Do not spawn inside Scene_A or LoaderScene when opened directly.
        if (activeScene.name == GameConstants.FloodedGroundsSceneName ||
            activeScene.name == GameLoader.LoaderSceneName ||
            Object.FindFirstObjectByType<GameLoader>() != null)
        {
            return;
        }

        // If the developer pressed Play directly inside SampleScene (or reloaded it), run the full async loader first.
        if (!GameLoader.IsGameplayStarted)
        {
            GameObject loaderObj = new GameObject("GameLoader");
            loaderObj.AddComponent<GameLoader>();
            return;
        }

        PrepareGameplayWorld(activeScene, pauseGameplay: false);
        StartGameplay();
    }

    public static void PrepareGameplayWorld(Scene activeScene, bool pauseGameplay)
    {
        GameSettings.EnsureLoaded();
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 1;

        WorldBootstrap.EnsureLightingAndGround();

        GameObject character = Spawn(Vector3.zero, Quaternion.identity);
        if (character == null)
        {
            return;
        }

        DisableShadows(character);
        HudBootstrap.EnsureAll(character);
        EnsureCameraFollow(character.transform);
        PickupSpawner.SpawnAll();
        WorldBootstrap.EnsureSpawnersAndBackground(activeScene);

        PlayerWeapons weapons = character.GetComponent<PlayerWeapons>();
        if (weapons != null && weapons.Equipped == null)
        {
            weapons.Equip(DefaultWeapon);
        }

        if (pauseGameplay)
        {
            SetGameplayActive(false);
        }
    }

    public static void StartGameplay()
    {
        SetGameplayActive(true);

        ZombieSpawner spawner = Object.FindFirstObjectByType<ZombieSpawner>();
        if (spawner != null)
        {
            spawner.BeginGameplaySpawning();
        }
    }

    private static void SetGameplayActive(bool active)
    {
        if (spawnedCharacter != null)
        {
            PlayerControls.SetOnFootEnabled(spawnedCharacter, active);
            PlayerControls.SetInteractionEnabled(spawnedCharacter, active);
        }

        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            ThirdPersonCamera camController = mainCam.GetComponent<ThirdPersonCamera>();
            if (camController != null)
            {
                camController.enabled = active;
            }
        }

        InteractionPromptUI promptUI = Object.FindFirstObjectByType<InteractionPromptUI>(FindObjectsInactive.Include);
        if (promptUI != null)
        {
            promptUI.gameObject.SetActive(active);
        }

        ShootingCrosshairUI crosshairUI = Object.FindFirstObjectByType<ShootingCrosshairUI>(FindObjectsInactive.Include);
        if (crosshairUI != null)
        {
            crosshairUI.gameObject.SetActive(active);
        }
    }

    /// <summary>Spawns the character at the given position. Returns the existing one if already spawned.</summary>
    public static GameObject Spawn(Vector3 position, Quaternion rotation)
    {
        if (spawnedCharacter != null)
        {
            return spawnedCharacter;
        }

        GameObject prefab = preloadedCharacterPrefab != null
            ? preloadedCharacterPrefab
            : Resources.Load<GameObject>(CharacterResourcePath);
        if (prefab == null)
        {
            Debug.LogWarning($"CharacterSpawner: could not load '{CharacterResourcePath}'; falling back to '{FallbackCharacterResourcePath}'.");
            prefab = Resources.Load<GameObject>(FallbackCharacterResourcePath);
        }

        if (prefab == null)
        {
            Debug.LogError($"CharacterSpawner: could not load '{CharacterResourcePath}' or '{FallbackCharacterResourcePath}' from Resources.");
            return null;
        }

        preloadedCharacterPrefab = prefab;

        spawnedCharacter = Object.Instantiate(prefab, position, rotation);
        spawnedCharacter.name = "Man";

        if (spawnedCharacter.GetComponent<CharacterController>() == null)
        {
            CharacterController cc = spawnedCharacter.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.3f;
            cc.skinWidth = 0.05f;
        }

        if (spawnedCharacter.GetComponent<KeyRing>() == null)
        {
            spawnedCharacter.AddComponent<KeyRing>();
        }

        Interactor interactor = spawnedCharacter.GetComponent<Interactor>();
        if (interactor == null)
        {
            interactor = spawnedCharacter.AddComponent<Interactor>();
        }
        interactor.Mode = DetectionMode.SphereClosestInFront;
        interactor.MaxDistance = 2.5f;

        Health health = spawnedCharacter.GetComponent<Health>();
        if (health == null)
        {
            health = spawnedCharacter.AddComponent<Health>();
        }
        // 100% health by default. Reaching zero is game over (see PlayerHUD), so no in-place recovery or regen.
        health.Configure(100f, false, false);

        if (spawnedCharacter.GetComponent<PlayerInventory>() == null)
        {
            spawnedCharacter.AddComponent<PlayerInventory>();
        }

        if (spawnedCharacter.GetComponent<HumanController>() == null)
        {
            spawnedCharacter.AddComponent<HumanController>();
        }

        if (spawnedCharacter.GetComponent<PlayerWeapons>() == null)
        {
            spawnedCharacter.AddComponent<PlayerWeapons>();
        }

        EnsureTacticalUniformMaterial(spawnedCharacter);
        return spawnedCharacter;
    }

    private static void EnsureTacticalUniformMaterial(GameObject target)
    {
        Color uniformColor = new Color(0.28f, 0.34f, 0.40f, 1f);
        foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
        {
            Material mat = renderer.sharedMaterial;
            if (mat == null || mat.name.IndexOf("SceneDummy", System.StringComparison.OrdinalIgnoreCase) < 0)
            {
                continue;
            }

            if (runtimeUniformMaterial == null)
            {
                runtimeUniformMaterial = new Material(mat) { name = "RuntimePlayerUniformMat" };
                runtimeUniformMaterial.DisableKeyword("_EMISSION");
                runtimeUniformMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                if (runtimeUniformMaterial.HasProperty("_EmissionColor")) runtimeUniformMaterial.SetColor("_EmissionColor", Color.black);
                if (runtimeUniformMaterial.HasProperty("_EmissionMap")) runtimeUniformMaterial.SetTexture("_EmissionMap", null);
                if (runtimeUniformMaterial.HasProperty("_BaseColor")) runtimeUniformMaterial.SetColor("_BaseColor", uniformColor);
                if (runtimeUniformMaterial.HasProperty("_Smoothness")) runtimeUniformMaterial.SetFloat("_Smoothness", 0.22f);
                if (runtimeUniformMaterial.HasProperty("_Metallic")) runtimeUniformMaterial.SetFloat("_Metallic", 0.06f);
            }
            renderer.sharedMaterial = runtimeUniformMaterial;
        }
    }

    private static void DisableShadows(GameObject target)
    {
        foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
    }

    /// <summary>Ensures a single active Main Camera and AudioListener follow the player target.</summary>
    public static void EnsureCameraFollow(Transform target)
    {
        Scene targetScene = target != null ? target.gameObject.scene : SceneManager.GetActiveScene();
        Camera[] allCameras = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Camera primaryCam = null;

        for (int i = 0; i < allCameras.Length; i++)
        {
            Camera candidate = allCameras[i];
            if (candidate == null)
            {
                continue;
            }

            if (candidate.gameObject.scene == targetScene && candidate.CompareTag("MainCamera"))
            {
                primaryCam = candidate;
                break;
            }
        }

        if (primaryCam == null)
        {
            for (int i = 0; i < allCameras.Length; i++)
            {
                if (allCameras[i] != null && allCameras[i].gameObject.scene == targetScene)
                {
                    primaryCam = allCameras[i];
                    break;
                }
            }
        }

        if (primaryCam == null)
        {
            primaryCam = Camera.main;
        }

        if (primaryCam == null)
        {
            GameObject camObj = new GameObject("Main Camera");
            primaryCam = camObj.AddComponent<Camera>();
            camObj.AddComponent<AudioListener>();
        }

        primaryCam.gameObject.SetActive(true);
        primaryCam.enabled = true;
        primaryCam.tag = "MainCamera";

        for (int i = 0; i < allCameras.Length; i++)
        {
            Camera other = allCameras[i];
            if (other == null || other == primaryCam)
            {
                continue;
            }

            other.enabled = false;
            if (other.CompareTag("MainCamera"))
            {
                other.tag = "Untagged";
            }
        }

        AudioListener primaryListener = primaryCam.GetComponent<AudioListener>();
        if (primaryListener == null)
        {
            primaryListener = primaryCam.gameObject.AddComponent<AudioListener>();
        }
        primaryListener.enabled = true;

        AudioListener[] allListeners = Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allListeners.Length; i++)
        {
            AudioListener otherListener = allListeners[i];
            if (otherListener != null && otherListener != primaryListener)
            {
                otherListener.enabled = false;
            }
        }

        ThirdPersonCamera camController = primaryCam.GetComponent<ThirdPersonCamera>();
        if (camController == null)
        {
            camController = primaryCam.gameObject.AddComponent<ThirdPersonCamera>();
        }

        camController.SetTarget(target);
    }

    /// <summary>Removes the character from the scene.</summary>
    public static void Despawn()
    {
        if (spawnedCharacter != null)
        {
            Object.Destroy(spawnedCharacter);
        }
        spawnedCharacter = null;
        if (runtimeUniformMaterial != null)
        {
            Object.Destroy(runtimeUniformMaterial);
            runtimeUniformMaterial = null;
        }
    }
}
