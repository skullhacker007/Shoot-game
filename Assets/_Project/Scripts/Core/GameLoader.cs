using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Controls the startup loading screen ("LOADING...") and runs all heavy initialization
/// asynchronously during loading: sound clip generation/decoding, zombie & weapon prefab preloading,
/// Scene_A background loading, environment conversion, and shader/PSO warmup.
/// Gameplay and zombie spawning start only after loading finishes.
/// </summary>
public class GameLoader : MonoBehaviour
{
    public const string LoaderSceneName = "LoaderScene";
    public const string LoaderScenePath = "Assets/_Project/Scenes/LoaderScene.unity";
    public const string SampleSceneName = "SampleScene";
    public const string SampleScenePath = "Assets/_Project/Scenes/SampleScene.unity";

    private static GameLoader instance;

    public static bool IsManagedLoading { get; private set; }
    public static bool IsLoadingComplete { get; private set; }
    public static bool IsGameplayStarted { get; private set; }

    private GameObject canvasObject;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        instance = null;
        IsManagedLoading = false;
        IsLoadingComplete = false;
        IsGameplayStarted = false;
    }

    /// <summary>Resets static loading flags before reloading the gameplay scene.</summary>
    public static void PrepareForSceneReload()
    {
        if (instance != null)
        {
            Destroy(instance.gameObject);
            instance = null;
        }

        IsManagedLoading = false;
        IsLoadingComplete = false;
        IsGameplayStarted = false;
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

        IsManagedLoading = true;
        IsLoadingComplete = false;
        IsGameplayStarted = false;

        BuildLoadingUI();
    }

    private IEnumerator Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = false;

        // Render at least one frame with the "LOADING..." overlay before doing work.
        yield return null;

        // 1. Generate and decode all sound clips during loading.
        yield return StartCoroutine(GameAudio.PreloadAllClipsRoutine(clipsPerFrame: 2));

        // 2. Preload zombie and player prefabs.
        yield return StartCoroutine(ZombieSpawner.PreloadPrefabsRoutine());
        yield return StartCoroutine(CharacterSpawner.PreloadPlayerPrefabRoutine());

        // 3. Preload weapon prefabs and bullet/spark pools.
        yield return StartCoroutine(WeaponPickup.PreloadWeaponsRoutine(PickupSpawner.PickupWeaponNames));
        Bullet.PrewarmPool(16, 8);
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
        CharacterSpawner.PrepareGameplayWorld(sampleScene, pauseGameplay: true);

        // 5. Load Scene_A asynchronously in background and convert environment in frame-budgeted chunks.
        yield return StartCoroutine(FloodedGroundsBackground.PrepareEnvironmentCoroutine(frameBudgetMs: 6f));

        // 6. Warm up shaders and URP pipeline states while "LOADING..." covers the screen.
        yield return StartCoroutine(WarmupShadersCoroutine());

        // 7. Mark loading finished and start gameplay (first 20 zombies spawn a few per frame).
        IsLoadingComplete = true;
        IsGameplayStarted = true;
        IsManagedLoading = false;

        CharacterSpawner.StartGameplay();

        for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
        {
            Scene loadedScene = SceneManager.GetSceneAt(i);
            if (!loadedScene.IsValid() || !loadedScene.isLoaded ||
                loadedScene.name == SampleSceneName ||
                loadedScene.name == "Scene_A" ||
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

        if (canvasObject != null)
        {
            Destroy(canvasObject);
        }
        Destroy(gameObject);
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
        foreach (Renderer r in clone.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }

    private void BuildLoadingUI()
    {
        if (canvasObject != null)
        {
            return;
        }

        canvasObject = new GameObject("LoaderCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 2000;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject bgObj = new GameObject("Background", typeof(RectTransform), typeof(Image));
        RectTransform bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.SetParent(canvasObject.transform, false);
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        Image bgImage = bgObj.GetComponent<Image>();
        bgImage.color = new Color(0.05f, 0.06f, 0.08f, 1f);
        bgImage.raycastTarget = false;

        GameObject labelObj = new GameObject("LoadingLabel", typeof(RectTransform));
        RectTransform labelRect = labelObj.GetComponent<RectTransform>();
        labelRect.SetParent(canvasObject.transform, false);
        labelRect.anchorMin = new Vector2(0.5f, 0.5f);
        labelRect.anchorMax = new Vector2(0.5f, 0.5f);
        labelRect.pivot = new Vector2(0.5f, 0.5f);
        labelRect.anchoredPosition = Vector2.zero;
        labelRect.sizeDelta = new Vector2(600f, 120f);

        TMP_Settings tmpSettings = Resources.Load<TMP_Settings>("TMP Settings");
        if (tmpSettings != null && TMP_Settings.defaultFontAsset != null)
        {
            TextMeshProUGUI tmp = labelObj.AddComponent<TextMeshProUGUI>();
            tmp.text = "LOADING...";
            tmp.fontSize = 56f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.95f, 0.96f, 0.98f, 1f);
            tmp.raycastTarget = false;
        }
        else
        {
            Text uiText = labelObj.AddComponent<Text>();
            uiText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            uiText.text = "LOADING...";
            uiText.fontSize = 54;
            uiText.fontStyle = FontStyle.Bold;
            uiText.alignment = TextAnchor.MiddleCenter;
            uiText.horizontalOverflow = HorizontalWrapMode.Overflow;
            uiText.verticalOverflow = VerticalWrapMode.Overflow;
            uiText.color = new Color(0.95f, 0.96f, 0.98f, 1f);
            uiText.raycastTarget = false;
        }
    }
}
