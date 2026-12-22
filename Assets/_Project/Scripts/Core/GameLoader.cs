using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Controls the startup flow: displays the Dot Phoenix Solutions company splash screen first in LoaderScene,
/// then presents the 3-page startup menu (Page 1: Poster, Page 2: Player & Game Mode Selection, Page 3: Cinematic Loading Screen),
/// initializes the selected mode, and runs all heavy initialization asynchronously before gameplay starts.
/// When spawned directly inside SampleScene (e.g. Game Over restart), skips the splash and Pages 1-2 and goes straight to Page 3.
/// </summary>
public class GameLoader : MonoBehaviour
{
    public const string LoaderSceneName = GameConstants.LoaderSceneName;
    public const string LoaderScenePath = GameConstants.LoaderScenePath;
    public const string SampleSceneName = GameConstants.SampleSceneName;
    public const string SampleScenePath = GameConstants.SampleScenePath;

    private static GameLoader instance;

    public static bool IsManagedLoading { get; private set; }
    public static bool IsLoadingComplete { get; private set; }
    public static bool IsGameplayStarted { get; private set; }

    private StartupMenuController menuController;
    private CompanySplashScreen companySplash;
    private bool startedFromLoaderScene;
    private bool launchRequested;

    // Loading watchdog: if no loading progress for this long, restart the load automatically.
    private const float LoadStallTimeoutSeconds = 120f;
    private const int MaxLoadRetries = 3;
    private static int loadRetryCount;
    private float lastProgressRealtime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        instance = null;
        Time.timeScale = 1f;
        WorldBootstrap.ReleaseRuntimeMaterials();
        Bullet.ReleaseSharedMaterials();
        WorldMaterialUpgrader.ReleaseCreatedMaterials();
        IsManagedLoading = false;
        IsLoadingComplete = false;
        IsGameplayStarted = false;
        AudioListener.pause = false;
        loadRetryCount = 0;
    }

    /// <summary>Resets static loading flags before reloading the gameplay scene.</summary>
    public static void PrepareForSceneReload()
    {
        if (instance != null)
        {
            Destroy(instance.gameObject);
            instance = null;
        }

        Time.timeScale = 1f;
        AudioListener.pause = false;
        IsManagedLoading = false;
        IsLoadingComplete = false;
        IsGameplayStarted = false;
    }

    private static void ReleaseStaleRuntimeMaterials()
    {
        Scene sceneA = SceneManager.GetSceneByName(GameConstants.FloodedGroundsSceneName);
        if (sceneA.IsValid() && sceneA.isLoaded)
        {
            return;
        }

        WorldBootstrap.ReleaseRuntimeMaterials();
        Bullet.ReleaseSharedMaterials();
        WorldMaterialUpgrader.ReleaseCreatedMaterials();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

        // Release materials from any previous scene only after it has finished unloading
        // so water and upgraded world surfaces never flash pink during transitions.
        ReleaseStaleRuntimeMaterials();

        IsManagedLoading = true;
        IsLoadingComplete = false;
        IsGameplayStarted = false;

        startedFromLoaderScene = SceneManager.GetActiveScene().name == LoaderSceneName;
        launchRequested = !startedFromLoaderScene;

        if (startedFromLoaderScene)
        {
            // Show the Dot Phoenix Solutions company splash first; initialize the menu right as it finishes.
            companySplash = gameObject.AddComponent<CompanySplashScreen>();
        }
        else
        {
            InitializeStartupMenu(startOnLoadingPage: true);
        }
    }

    private void InitializeStartupMenu(bool startOnLoadingPage, AudioSource existingMenuMusicSource = null)
    {
        if (menuController != null)
        {
            return;
        }

        menuController = gameObject.AddComponent<StartupMenuController>();
        menuController.Initialize(
            startOnLoadingPage: startOnLoadingPage,
            onLaunchRequested: () => launchRequested = true,
            existingMenuMusicSource: existingMenuMusicSource);
    }

    private IEnumerator Start()
    {
        if (companySplash != null)
        {
            yield return StartCoroutine(companySplash.PlayRoutine(onComplete: () =>
            {
                AudioSource music = companySplash != null ? companySplash.TakeMusicSource() : null;
                InitializeStartupMenu(startOnLoadingPage: false, existingMenuMusicSource: music);
            }));
            Destroy(companySplash);
            companySplash = null;
        }

        // Wait on Pages 1 & 2 until the player clicks Continue on Mode Select (or immediately proceed on reload).
        while (!launchRequested)
        {
            yield return null;
        }

        lastProgressRealtime = Time.realtimeSinceStartup;
        StartCoroutine(StallWatchdogRoutine());
        yield return NestedRoutine(LoadPipelineRoutine());
    }

    private IEnumerator LoadPipelineRoutine()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = false;

        // Initialize the selected game mode (Single Player) before loading world assets.
        GameSessionConfig.InitializeSelectedMode();
        string modeLabel = GameSessionConfig.GetModeDisplayName(GameSessionConfig.SelectedMode);

        // Render at least one frame on Page 3 before starting heavy synchronous/async loading work.
        UpdateProgress(0.05f, "PHASE 01 / 06  •  INITIALIZING MODE", $"Initializing {modeLabel} for {GameSessionConfig.PlayerName}...");
        yield return null;

        // 1. Generate and decode all sound clips during loading.
        UpdateProgress(0.10f, "PHASE 01 / 06  •  AUDIO SYNTHESIS", "Synthesizing weapon, environment, and zombie audio...");
        yield return NestedRoutine(GameAudio.PreloadAllClipsRoutine(clipsPerFrame: 2));
        UpdateProgress(0.18f, "PHASE 02 / 06  •  SURVIVOR & HORDE ASSETS", "Staging infected horde and survivor rigs...");

        // 2. Preload zombie and player prefabs.
        yield return NestedRoutine(ZombieSpawner.PreloadPrefabsRoutine());
        UpdateProgress(0.26f, "PHASE 02 / 06  •  SURVIVOR & HORDE ASSETS", "Loading survivor character assets...");
        yield return NestedRoutine(CharacterSpawner.PreloadPlayerPrefabRoutine());

        // 3. Preload weapon prefabs and bullet/spark pools.
        UpdateProgress(0.32f, "PHASE 03 / 06  •  ARMORY & BALLISTICS", "Preloading firearms, melee weapons, and projectile pools...");
        yield return NestedRoutine(WeaponPickup.PreloadWeaponsRoutine(PickupSpawner.PickupWeaponNames));
        Bullet.PrewarmPool(16, 8);
        UpdateProgress(0.40f, "PHASE 04 / 06  •  QUARANTINE ZONE", "Loading gameplay scene...");
        yield return null;

        // 4. Ensure SampleScene is loaded and active.
        Scene sampleScene = SceneManager.GetSceneByName(SampleSceneName);
        if (!sampleScene.IsValid() || !sampleScene.isLoaded)
        {
            // If Play started from a stray/recovery scene (not LoaderScene), replace it with SampleScene cleanly.
            Scene currentActive = SceneManager.GetActiveScene();
            LoadSceneMode sampleLoadMode = currentActive.name == LoaderSceneName
                ? LoadSceneMode.Additive
                : LoadSceneMode.Single;

            AsyncOperation sampleLoad = SceneManager.LoadSceneAsync(SampleScenePath, sampleLoadMode);
            if (sampleLoad == null)
            {
                sampleLoad = SceneManager.LoadSceneAsync(SampleSceneName, sampleLoadMode);
            }

            if (sampleLoad != null)
            {
                while (!sampleLoad.isDone)
                {
                    float sceneT = Mathf.Clamp01(sampleLoad.progress / 0.9f);
                    UpdateProgress(Mathf.Lerp(0.40f, 0.54f, sceneT), "PHASE 04 / 06  •  QUARANTINE ZONE", "Streaming gameplay scene...");
                    yield return null;
                }
            }

            sampleScene = SceneManager.GetSceneByName(SampleSceneName);
        }

        if (sampleScene.IsValid() && sampleScene.isLoaded)
        {
            SceneManager.SetActiveScene(sampleScene);
            DisableOtherSceneCamerasAndListeners(sampleScene);
        }

        // Prepare player, camera, pickups, and spawner in a paused state until loading finishes.
        UpdateProgress(0.56f, "PHASE 05 / 06  •  FLOODED GROUNDS", "Preparing survivor spawn, pickups, and horde spawner...");
        CharacterSpawner.PrepareGameplayWorld(sampleScene, pauseGameplay: true);

        // 5. Load Scene_A asynchronously in background and convert environment in frame-budgeted chunks.
        UpdateProgress(0.62f, "PHASE 05 / 06  •  FLOODED GROUNDS", "Building Flooded Grounds terrain, water, and structures...");
        yield return NestedRoutine(FloodedGroundsBackground.PrepareEnvironmentCoroutine(frameBudgetMs: 6f));
        UpdateProgress(0.86f, "PHASE 06 / 06  •  SHADER WARMUP", "Compiling URP lighting, water, and foliage shaders...");

        // 6. Warm up shaders and URP pipeline states while the loading screen covers the viewport.
        yield return NestedRoutine(WarmupShadersCoroutine());
        UpdateProgress(1.0f, "DEPLOYMENT READY", $"Entering Quarantine Zone as {GameSessionConfig.PlayerName}...");

        // Let the progress bar glide smoothly to 100% before revealing gameplay.
        if (menuController != null)
        {
            float settleTimer = 0f;
            while (menuController.DisplayedLoadingProgress < 0.995f && settleTimer < 1.2f)
            {
                settleTimer += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.2f);
        }

        // 7. Mark loading finished and start gameplay.
        IsLoadingComplete = true;
        IsGameplayStarted = true;
        IsManagedLoading = false;
        loadRetryCount = 0;

        CharacterSpawner.StartGameplay();

        for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
        {
            Scene loadedScene = SceneManager.GetSceneAt(i);
            if (!loadedScene.IsValid() || !loadedScene.isLoaded ||
                loadedScene.name == SampleSceneName ||
                loadedScene.name == GameConstants.FloodedGroundsSceneName ||
                SceneManager.sceneCount <= 1)
            {
                continue;
            }

            AsyncOperation unloadOp = SceneManager.UnloadSceneAsync(loadedScene);
            if (unloadOp != null)
            {
                while (!unloadOp.isDone)
                {
                    yield return null;
                }
            }
        }

        if (menuController != null)
        {
            yield return StartCoroutine(menuController.FadeOutAndCleanupRoutine(0.35f));
        }

        Destroy(gameObject);
    }

    /// <summary>
    /// Runs a loading step. If the step throws, the load freezes here so the watchdog restarts it after the timeout.
    /// </summary>
    private IEnumerator NestedRoutine(IEnumerator inner)
    {
        while (true)
        {
            bool hasNext = false;
            bool failed = false;
            object current = null;
            try
            {
                hasNext = inner.MoveNext();
                if (hasNext)
                {
                    current = inner.Current;
                }
            }
            catch (System.Exception ex)
            {
                failed = true;
                Debug.LogError($"GameLoader: loading step failed, waiting for automatic restart. {ex}");
            }

            if (failed)
            {
                yield return new WaitForSecondsRealtime(1.0f);
                RestartLoad();
                yield break;
            }

            if (!hasNext)
            {
                yield break;
            }

            yield return current;
        }
    }

    /// <summary>Watches loading progress; if it stalls past the timeout, restarts the load automatically.</summary>
    private IEnumerator StallWatchdogRoutine()
    {
        while (true)
        {
            yield return new WaitForSecondsRealtime(1f);

            if (IsGameplayStarted)
            {
                yield break;
            }

            if (Time.realtimeSinceStartup - lastProgressRealtime > LoadStallTimeoutSeconds)
            {
                RestartLoad();
                yield break;
            }
        }
    }

    private void RestartLoad()
    {
        if (loadRetryCount >= MaxLoadRetries)
        {
            Debug.LogError("GameLoader: loading failed after the maximum number of automatic restarts. Please restart the game.");
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (menuController != null)
            {
                menuController.SetLoadingProgress(0f, "LOADING FAILED", "Unable to finish loading. Please restart the game.");
            }
            return;
        }

        loadRetryCount++;
        Debug.LogWarning($"GameLoader: loading stalled. Automatic restart {loadRetryCount}/{MaxLoadRetries}.");
        PrepareForSceneReload();
        SceneManager.LoadScene(GameConstants.SampleSceneName);
    }

    private void UpdateProgress(float normalizedProgress, string phaseLabel, string detailText)
    {
        lastProgressRealtime = Time.realtimeSinceStartup;
        if (menuController != null)
        {
            menuController.SetLoadingProgress(normalizedProgress, phaseLabel, detailText);
        }
    }

    private static void DisableOtherSceneCamerasAndListeners(Scene keepScene)
    {
        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            Scene scene = SceneManager.GetSceneAt(s);
            if (!scene.IsValid() || !scene.isLoaded || scene == keepScene)
            {
                continue;
            }

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                foreach (Camera cam in roots[i].GetComponentsInChildren<Camera>(true))
                {
                    cam.enabled = false;
                }
                foreach (AudioListener listener in roots[i].GetComponentsInChildren<AudioListener>(true))
                {
                    listener.enabled = false;
                }
            }
        }
    }

    private IEnumerator WarmupShadersCoroutine()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            yield break;
        }

        GameObject warmupRig = new GameObject("ShaderWarmupRig");
        warmupRig.transform.position = cam.transform.position + cam.transform.forward * 6f;

        List<GameObject> zombiePrefabs = new List<GameObject>();
        ZombieSpawner.CollectPreloadedPrefabs(zombiePrefabs);
        for (int i = 0; i < zombiePrefabs.Count; i++)
        {
            GameObject clone = Instantiate(zombiePrefabs[i], warmupRig.transform);
            clone.transform.localPosition = new Vector3((i - 0.5f) * 1.5f, -0.5f, 0f);
            DisableCloneBehaviour(clone);
        }

        List<GameObject> weaponPrefabs = new List<GameObject>();
        WeaponPickup.CollectPreloadedPrefabs(weaponPrefabs);
        for (int i = 0; i < weaponPrefabs.Count; i++)
        {
            GameObject clone = Instantiate(weaponPrefabs[i], warmupRig.transform);
            clone.transform.localPosition = new Vector3((i - weaponPrefabs.Count * 0.5f) * 0.4f, 0.5f, 0f);
            DisableCloneBehaviour(clone);
        }

        List<Material> warmupMats = new List<Material>(Bullet.GetWarmupMaterials());
        IReadOnlyList<Material> envMats = FloodedGroundsBackground.GetWarmupMaterials();
        int maxEnvMats = Mathf.Min(24, envMats.Count);
        for (int i = 0; i < maxEnvMats; i++)
        {
            if (envMats[i] != null)
            {
                warmupMats.Add(envMats[i]);
            }
        }

        for (int i = 0; i < warmupMats.Count; i++)
        {
            Material mat = warmupMats[i];
            if (mat == null)
            {
                continue;
            }

            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.transform.SetParent(warmupRig.transform, false);
            quad.transform.localPosition = new Vector3((i % 8 - 3.5f) * 0.35f, (i / 8) * 0.35f - 0.2f, 1.5f);
            quad.transform.localScale = Vector3.one * 0.25f;

            Collider col = quad.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            Renderer r = quad.GetComponent<Renderer>();
            if (r != null)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.sharedMaterial = mat;
            }
        }

        // Let URP render two real frames under the opaque "LOADING..." overlay to compile GPU PSOs.
        yield return null;
        yield return null;

        Destroy(warmupRig);
        yield return null;
    }

    private static void DisableCloneBehaviour(GameObject clone)
    {
        if (clone == null)
        {
            return;
        }

        foreach (ZombieAI ai in clone.GetComponentsInChildren<ZombieAI>(true))
        {
            ai.enabled = false;
        }
        foreach (CharacterController cc in clone.GetComponentsInChildren<CharacterController>(true))
        {
            cc.enabled = false;
        }
        foreach (Health h in clone.GetComponentsInChildren<Health>(true))
        {
            h.enabled = false;
        }
        foreach (Collider col in clone.GetComponentsInChildren<Collider>(true))
        {
            col.enabled = false;
        }
        foreach (Animator anim in clone.GetComponentsInChildren<Animator>(true))
        {
            anim.enabled = false;
        }
        foreach (AudioSource audio in clone.GetComponentsInChildren<AudioSource>(true))
        {
            audio.enabled = false;
        }
        foreach (Renderer r in clone.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }
}
