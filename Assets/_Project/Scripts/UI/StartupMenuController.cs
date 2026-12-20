using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Builds and drives the 3-page AAA startup menu for Zombie Hunter:
/// Page 1 – Main Menu / Cinematic Game Poster ("ZOMBIE HUNTER" + "PLAY NOW"),
/// Page 2 – Player Callsign & Game Mode Selection (Single Player available, Multiplayer disabled / Coming Soon),
/// Page 3 – Cinematic Game Launch & Progress Screen before entering gameplay.
/// </summary>
public class StartupMenuController : MonoBehaviour
{
    public enum StartupPage
    {
        Poster = 0,
        ModeSelect = 1,
        Loading = 2,
    }

    private const string PosterResourcePath = GameConstants.PosterResourcePath;
    private const string BackdropResourcePath = GameConstants.BackdropResourcePath;
    private const string MenuMusicResourcePath = "Audio/twd";
    private const float MenuMusicVolume = 0.18f;
    private const float PageTransitionDuration = 0.28f;

    private static readonly string[] SurvivalFieldTips =
    {
        "TIP: Hold Z to enter tactical shoulder zoom for tighter firearm accuracy.",
        "TIP: Press TAB to swap between your held weapon and the weapon holstered on your back.",
        "TIP: Press F to inject a healing syringe and restore 10% health.",
        "TIP: Zombies cannot pursue into deep water—use flooded channels to break contact.",
        "TIP: Search wooden houses and porches for rifles, shotguns, melee weapons, and syringes.",
    };

    private StartupMenuTheme theme;
    private GameObject canvasObject;
    private RectTransform canvasRect;
    private GameObject createdEventSystemObject;

    private Texture2D posterTexture;
    private Texture2D backdropTexture;
    private bool posterTextureFromResources;
    private bool backdropTextureFromResources;

    private RawImage posterArtImage;
    private RectTransform posterArtRect;
    private RawImage loadingArtImage;
    private RectTransform loadingArtRect;

    private CanvasGroup posterGroup;
    private RectTransform posterContainerRect;
    private CanvasGroup modeSelectGroup;
    private RectTransform modeSelectPanelRect;
    private CanvasGroup loadingGroup;
    private RectTransform loadingContainerRect;

    private TMP_InputField playerNameInput;
    private UnityEngine.UI.Image playerNameBoxBorder;
    private TextMeshProUGUI nameValidationText;
    private TextMeshProUGUI deploymentSummaryText;

    private UnityEngine.UI.Button playNowButton;
    private UnityEngine.UI.Button exitButton;
    private UnityEngine.UI.Button backButton;
    private UnityEngine.UI.Button singlePlayerButton;
    private UnityEngine.UI.Button multiplayerButton;
    private UnityEngine.UI.Button continueButton;

    private UnityEngine.UI.Image singlePlayerBg;
    private UnityEngine.UI.Image singlePlayerBorder;
    private UnityEngine.UI.Image singlePlayerAccentBar;
    private UnityEngine.UI.Image singlePlayerIcon;
    private TextMeshProUGUI singlePlayerFooterText;

    private TextMeshProUGUI loadingTitleText;
    private TextMeshProUGUI loadingModeBadgeText;
    private TextMeshProUGUI loadingPhaseText;
    private TextMeshProUGUI loadingDetailText;
    private TextMeshProUGUI loadingPercentText;
    private TextMeshProUGUI loadingTipText;
    private RectTransform loadingFillRect;
    private RectTransform loadingReticleRect;

    private AudioSource uiAudioSource;
    private AudioSource menuMusicSource;
    private AudioClip menuMusicClip;
    private AudioClip hoverTickClip;
    private AudioClip confirmClickClip;

    private Coroutine transitionRoutine;
    private Action launchRequestedCallback;

    private ZombieGameMode selectedMode = ZombieGameMode.SinglePlayer;
    private StartupPage currentPage = StartupPage.Poster;
    private float targetLoadingProgress;
    private float displayedLoadingProgress;
    private float tipTimer;
    private int tipIndex;
    private bool launchTriggered;
    private bool nameWarningActive;
    private Vector2 lastCanvasSize = new Vector2(-1f, -1f);

    public StartupPage CurrentPage => currentPage;
    public float DisplayedLoadingProgress => displayedLoadingProgress;
    public ZombieGameMode SelectedMode => selectedMode;

    public event Action OnPlayNowClicked;
    public event Action OnContinueClicked;
    public event Action<ZombieGameMode> OnModeSelected;

    /// <summary>Initializes the 3-page startup menu and optionally skips directly to the loading screen.</summary>
    public void Initialize(bool startOnLoadingPage, Action onLaunchRequested)
    {
        launchRequestedCallback = onLaunchRequested;
        selectedMode = ZombieGameMode.SinglePlayer;

        theme = new StartupMenuTheme();
        LoadMenuArtwork();
        EnsureEventSystem();
        BuildAudioFeedback();
        BuildMenuCanvas();

        if (startOnLoadingPage)
        {
            GameSessionConfig.InitializeSelectedMode();
            RefreshLoadingHeaderIdentity();
            SetLoadingProgress(0.02f, "PHASE 01 / 06", "Preparing quarantine zone...");
            ShowLoadingPage(immediate: true);
        }
        else
        {
            ShowPosterPage(immediate: true);
            StartMenuMusic();
        }
    }

    /// <summary>Transitions smoothly to Page 1 (Main Menu / Game Poster).</summary>
    public void ShowPosterPage(bool immediate = false)
    {
        SwitchToPage(StartupPage.Poster, immediate);
    }

    /// <summary>Transitions smoothly to Page 2 (Player & Game Mode Selection).</summary>
    public void ShowModeSelectPage(bool immediate = false)
    {
        RefreshModeSelectionVisuals();
        RefreshDeploymentSummary();
        SwitchToPage(StartupPage.ModeSelect, immediate);
    }

    /// <summary>Transitions smoothly to Page 3 (Cinematic Loading Screen).</summary>
    public void ShowLoadingPage(bool immediate = false)
    {
        RefreshLoadingHeaderIdentity();
        tipIndex = UnityEngine.Random.Range(0, SurvivalFieldTips.Length);
        tipTimer = 4.5f;
        if (loadingTipText != null)
        {
            loadingTipText.text = SurvivalFieldTips[tipIndex];
        }
        SwitchToPage(StartupPage.Loading, immediate);
    }

    /// <summary>Selects a game mode if available (Multiplayer remains locked and disabled).</summary>
    public void SelectGameMode(ZombieGameMode mode)
    {
        if (!GameSessionConfig.IsModeSelectable(mode))
        {
            return;
        }

        selectedMode = mode;
        RefreshModeSelectionVisuals();
        RefreshDeploymentSummary();
        PlayUiClick(confirm: false);
        OnModeSelected?.Invoke(selectedMode);
    }

    /// <summary>Updates target loading progress (0..1) and phase/status labels on Page 3.</summary>
    public void SetLoadingProgress(float normalizedProgress, string phaseLabel, string detailText = null)
    {
        targetLoadingProgress = Mathf.Clamp(normalizedProgress, targetLoadingProgress, 1f);

        if (loadingPhaseText != null && !string.IsNullOrEmpty(phaseLabel))
        {
            loadingPhaseText.text = phaseLabel;
        }

        if (loadingDetailText != null && !string.IsNullOrEmpty(detailText))
        {
            loadingDetailText.text = detailText;
        }
    }

    /// <summary>Fades out the entire startup canvas smoothly when entering live gameplay.</summary>
    public IEnumerator FadeOutAndCleanupRoutine(float duration = 0.35f)
    {
        if (canvasObject == null)
        {
            yield break;
        }

        CanvasGroup rootGroup = canvasObject.GetComponent<CanvasGroup>();
        if (rootGroup == null)
        {
            rootGroup = canvasObject.AddComponent<CanvasGroup>();
        }

        rootGroup.blocksRaycasts = false;
        rootGroup.interactable = false;

        float elapsed = 0f;
        float startAlpha = rootGroup.alpha;
        float startMusicVolume = menuMusicSource != null ? menuMusicSource.volume : 0f;
        while (elapsed < duration)
        {
            if (rootGroup == null || canvasObject == null)
            {
                Cleanup();
                yield break;
            }
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
            float smooth = t * t * (3f - 2f * t);
            rootGroup.alpha = Mathf.Lerp(startAlpha, 0f, smooth);
            if (menuMusicSource != null)
            {
                menuMusicSource.volume = Mathf.Lerp(startMusicVolume, 0f, smooth);
            }
            yield return null;
        }

        if (rootGroup != null) rootGroup.alpha = 0f;
        Cleanup();
    }

    /// <summary>Destroys the menu canvas, temporary EventSystem, and generated textures.</summary>
    public void Cleanup()
    {
        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
            transitionRoutine = null;
        }

        if (canvasObject != null)
        {
            Destroy(canvasObject);
            canvasObject = null;
        }

        if (createdEventSystemObject != null)
        {
            Destroy(createdEventSystemObject);
            createdEventSystemObject = null;
        }

        if (theme != null)
        {
            theme.Dispose();
            theme = null;
        }

        DestroyFallbackTexture(posterTexture, posterTextureFromResources);
        posterTexture = null;
        DestroyFallbackTexture(backdropTexture, backdropTextureFromResources);
        backdropTexture = null;

        if (hoverTickClip != null)
        {
            Destroy(hoverTickClip);
            hoverTickClip = null;
        }
        if (menuMusicSource != null)
        {
            menuMusicSource.Stop();
            Destroy(menuMusicSource);
            menuMusicSource = null;
        }
        menuMusicClip = null;
        if (uiAudioSource != null)
        {
            Destroy(uiAudioSource);
            uiAudioSource = null;
        }
        if (confirmClickClip != null)
        {
            Destroy(confirmClickClip);
            confirmClickClip = null;
        }
    }

    private void OnDestroy()
    {
        Cleanup();
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float t = Time.unscaledTime;

        // Subtle atmospheric Ken Burns motion on background artwork
        if (posterArtRect != null && posterGroup != null && posterGroup.alpha > 0.01f)
        {
            float scale = 1.02f + Mathf.Sin(t * 0.22f) * 0.022f;
            posterArtRect.localScale = new Vector3(scale, scale, 1f);
        }

        if (loadingArtRect != null && ((modeSelectGroup != null && modeSelectGroup.alpha > 0.01f) || (loadingGroup != null && loadingGroup.alpha > 0.01f)))
        {
            float scale = 1.03f + Mathf.Cos(t * 0.18f) * 0.02f;
            loadingArtRect.localScale = new Vector3(scale, scale, 1f);
        }

        // Recompute responsive clamp for Page 2 only when viewport size changes.
        if (modeSelectPanelRect != null && canvasRect != null)
        {
            Vector2 size = canvasRect.rect.size;
            if ((size - lastCanvasSize).sqrMagnitude > 0.25f)
            {
                lastCanvasSize = size;
                float availW = Mathf.Max(320f, size.x - 72f);
                float availH = Mathf.Max(320f, size.y - 56f);
                float fitScale = Mathf.Min(1f, Mathf.Min(availW / 1140f, availH / 740f));
                modeSelectPanelRect.localScale = new Vector3(fitScale, fitScale, 1f);
            }
        }

        // Smooth loading bar & reticle animation on Page 3
        if (currentPage == StartupPage.Loading)
        {
            displayedLoadingProgress = Mathf.MoveTowards(displayedLoadingProgress, targetLoadingProgress, dt * 1.35f);
            if (loadingFillRect != null)
            {
                loadingFillRect.anchorMax = new Vector2(Mathf.Clamp01(displayedLoadingProgress), 1f);
            }
            if (loadingPercentText != null)
            {
                loadingPercentText.text = $"{Mathf.RoundToInt(displayedLoadingProgress * 100f)}%";
            }
            if (loadingReticleRect != null)
            {
                loadingReticleRect.Rotate(0f, 0f, -38f * dt);
            }

            tipTimer -= dt;
            if (tipTimer <= 0f)
            {
                tipTimer = 4.5f;
                tipIndex = (tipIndex + 1) % SurvivalFieldTips.Length;
                if (loadingTipText != null)
                {
                    loadingTipText.text = SurvivalFieldTips[tipIndex];
                }
            }
        }

        HandleKeyboardShortcuts();
    }

    private void HandleKeyboardShortcuts()
    {
        if (transitionRoutine != null)
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        if (currentPage == StartupPage.Poster)
        {
            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
            {
                HandlePlayNowClicked();
            }
        }
        else if (currentPage == StartupPage.ModeSelect)
        {
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                HandleBackClicked();
            }
            else if ((keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) &&
                     (playerNameInput == null || !playerNameInput.isFocused))
            {
                HandleContinueClicked();
            }
        }
    }

    private void HandlePlayNowClicked()
    {
        if (currentPage != StartupPage.Poster)
        {
            return;
        }

        PlayUiClick(confirm: true);
        OnPlayNowClicked?.Invoke();
        ShowModeSelectPage();
    }

    private void HandleExitClicked()
    {
        if (currentPage != StartupPage.Poster)
        {
            return;
        }

        PlayUiClick(confirm: false);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void HandleBackClicked()
    {
        if (currentPage != StartupPage.ModeSelect || launchTriggered)
        {
            return;
        }

        PlayUiClick(confirm: false);
        ShowPosterPage();
    }

    private void HandleContinueClicked()
    {
        if (currentPage != StartupPage.ModeSelect || launchTriggered)
        {
            return;
        }

        string rawName = playerNameInput != null ? playerNameInput.text : string.Empty;
        if (string.IsNullOrWhiteSpace(rawName))
        {
            SetNameWarning(true, "Enter a survivor callsign to deploy.");
            PlayUiClick(confirm: false);
            if (playerNameInput != null)
            {
                playerNameInput.ActivateInputField();
            }
            return;
        }

        if (!GameSessionConfig.IsModeSelectable(selectedMode))
        {
            selectedMode = ZombieGameMode.SinglePlayer;
        }

        launchTriggered = true;
        SetNameWarning(false, string.Empty);
        GameSessionConfig.Configure(rawName, selectedMode);

        PlayUiClick(confirm: true);
        OnContinueClicked?.Invoke();

        SetLoadingProgress(0.03f, "PHASE 01 / 06", $"Initializing {GameSessionConfig.GetModeDisplayName(selectedMode)} for {GameSessionConfig.PlayerName}...");
        ShowLoadingPage();
        launchRequestedCallback?.Invoke();
    }

    private void SwitchToPage(StartupPage targetPage, bool immediate)
    {
        currentPage = targetPage;

        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
            transitionRoutine = null;
        }

        if (immediate)
        {
            ApplyImmediatePageState(targetPage);
            return;
        }

        transitionRoutine = StartCoroutine(TransitionPagesRoutine(targetPage));
    }

    private void ApplyImmediatePageState(StartupPage activePage)
    {
        SetPageImmediate(posterGroup, posterContainerRect, activePage == StartupPage.Poster);
        SetPageImmediate(modeSelectGroup, modeSelectPanelRect, activePage == StartupPage.ModeSelect);
        SetPageImmediate(loadingGroup, loadingContainerRect, activePage == StartupPage.Loading);

        if (posterArtImage != null)
        {
            posterArtImage.gameObject.SetActive(activePage == StartupPage.Poster);
        }
        if (loadingArtImage != null)
        {
            loadingArtImage.gameObject.SetActive(activePage != StartupPage.Poster);
        }

        UpdateCursorForPage(activePage);
    }

    private static void SetPageImmediate(CanvasGroup group, RectTransform rect, bool visible)
    {
        if (group == null)
        {
            return;
        }

        group.gameObject.SetActive(visible);
        group.alpha = visible ? 1f : 0f;
        group.interactable = visible;
        group.blocksRaycasts = visible;

        if (rect != null && rect.name != "ModeSelectPanel")
        {
            rect.anchoredPosition = Vector2.zero;
        }
    }

    private IEnumerator TransitionPagesRoutine(StartupPage targetPage)
    {
        CanvasGroup incoming = GetPageGroup(targetPage);
        RectTransform incomingRect = GetPageMotionRect(targetPage);

        CanvasGroup[] allGroups = { posterGroup, modeSelectGroup, loadingGroup };
        RectTransform[] allRects = { posterContainerRect, modeSelectPanelRect, loadingContainerRect };

        bool showPosterArt = targetPage == StartupPage.Poster;
        if (posterArtImage != null) posterArtImage.gameObject.SetActive(true);
        if (loadingArtImage != null) loadingArtImage.gameObject.SetActive(true);

        for (int i = 0; i < allGroups.Length; i++)
        {
            if (allGroups[i] != null)
            {
                allGroups[i].interactable = false;
                allGroups[i].blocksRaycasts = false;
            }
        }

        if (incoming != null)
        {
            incoming.gameObject.SetActive(true);
            incoming.alpha = 0f;
        }

        float[] startAlphas = new float[allGroups.Length];
        for (int i = 0; i < allGroups.Length; i++)
        {
            startAlphas[i] = allGroups[i] != null ? allGroups[i].alpha : 0f;
        }

        float elapsed = 0f;
        while (elapsed < PageTransitionDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float linear = Mathf.Clamp01(elapsed / PageTransitionDuration);
            float eased = 1f - Mathf.Pow(1f - linear, 3f);

            for (int i = 0; i < allGroups.Length; i++)
            {
                CanvasGroup cg = allGroups[i];
                if (cg == null)
                {
                    continue;
                }

                if (cg == incoming)
                {
                    cg.alpha = eased;
                }
                else if (cg.gameObject.activeSelf)
                {
                    cg.alpha = Mathf.Lerp(startAlphas[i], 0f, eased);
                }
            }

            if (incomingRect != null && incomingRect != modeSelectPanelRect)
            {
                incomingRect.anchoredPosition = new Vector2(Mathf.Lerp(28f, 0f, eased), 0f);
            }

            yield return null;
        }

        for (int i = 0; i < allGroups.Length; i++)
        {
            CanvasGroup cg = allGroups[i];
            if (cg == null)
            {
                continue;
            }

            bool isTarget = cg == incoming;
            cg.alpha = isTarget ? 1f : 0f;
            cg.interactable = isTarget;
            cg.blocksRaycasts = isTarget;
            cg.gameObject.SetActive(isTarget);

            if (allRects[i] != null && allRects[i] != modeSelectPanelRect)
            {
                allRects[i].anchoredPosition = Vector2.zero;
            }
        }

        if (posterArtImage != null) posterArtImage.gameObject.SetActive(showPosterArt);
        if (loadingArtImage != null) loadingArtImage.gameObject.SetActive(!showPosterArt);

        UpdateCursorForPage(targetPage);
        transitionRoutine = null;
    }

    private static void UpdateCursorForPage(StartupPage page)
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = page != StartupPage.Loading;
    }

    private CanvasGroup GetPageGroup(StartupPage page)
    {
        return page switch
        {
            StartupPage.ModeSelect => modeSelectGroup,
            StartupPage.Loading => loadingGroup,
            _ => posterGroup,
        };
    }

    private RectTransform GetPageMotionRect(StartupPage page)
    {
        return page switch
        {
            StartupPage.ModeSelect => modeSelectPanelRect,
            StartupPage.Loading => loadingContainerRect,
            _ => posterContainerRect,
        };
    }

    private void LoadMenuArtwork()
    {
        posterTexture = Resources.Load<Texture2D>(PosterResourcePath);
        if (posterTexture != null)
        {
            posterTextureFromResources = true;
        }
        else
        {
            posterTexture = BuildFallbackAtmosphereTexture(new Color(0.06f, 0.08f, 0.11f), new Color(0.24f, 0.06f, 0.05f));
            posterTextureFromResources = false;
        }

        backdropTexture = Resources.Load<Texture2D>(BackdropResourcePath);
        if (backdropTexture != null)
        {
            backdropTextureFromResources = true;
        }
        else if (posterTextureFromResources)
        {
            backdropTexture = posterTexture;
            backdropTextureFromResources = true;
        }
        else
        {
            backdropTexture = BuildFallbackAtmosphereTexture(new Color(0.04f, 0.05f, 0.08f), new Color(0.18f, 0.12f, 0.06f));
            backdropTextureFromResources = false;
        }
    }

    private static Texture2D BuildFallbackAtmosphereTexture(Color sky, Color horizonGlow)
    {
        const int w = 256;
        const int h = 144;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };

        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = (float)y / (h - 1);
            for (int x = 0; x < w; x++)
            {
                float u = (float)x / (w - 1);
                float glow = Mathf.Exp(-Vector2.Distance(new Vector2(u, v), new Vector2(0.70f, 0.38f)) * 4.5f);
                Color c = Color.Lerp(StartupMenuTheme.VoidBackground, sky, Mathf.SmoothStep(0f, 0.85f, v));
                c = Color.Lerp(c, horizonGlow, glow * 0.65f);
                px[y * w + x] = c;
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return tex;
    }

    private static void DestroyFallbackTexture(Texture2D tex, bool fromResources)
    {
        if (tex != null && !fromResources)
        {
            Destroy(tex);
        }
    }

    private void EnsureEventSystem()
    {
        EventSystem existing = EventSystem.current;
        if (existing == null)
        {
            existing = FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include);
        }

        if (existing != null)
        {
            if (!existing.gameObject.activeInHierarchy)
            {
                existing.gameObject.SetActive(true);
            }
            if (existing.currentInputModule == null &&
                existing.GetComponent<InputSystemUIInputModule>() == null &&
                existing.GetComponent<UnityEngine.EventSystems.StandaloneInputModule>() == null)
            {
                existing.gameObject.AddComponent<InputSystemUIInputModule>();
            }
            return;
        }

        createdEventSystemObject = new GameObject("StartupMenuEventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        createdEventSystemObject.transform.SetParent(transform, false);
    }

    private void BuildAudioFeedback()
    {
        uiAudioSource = gameObject.AddComponent<AudioSource>();
        uiAudioSource.playOnAwake = false;
        uiAudioSource.spatialBlend = 0f;
        uiAudioSource.volume = 0.25f;
        uiAudioSource.ignoreListenerPause = true;

        hoverTickClip = SynthesizeUiTone("MenuHoverTick", 0.025f, 760f, 440f, 0.28f);
        confirmClickClip = SynthesizeUiTone("MenuConfirmClick", 0.065f, 340f, 110f, 0.52f);
    }

    private void StartMenuMusic()
    {
        if (menuMusicSource != null && menuMusicSource.isPlaying)
        {
            return;
        }

        if (menuMusicClip == null)
        {
            menuMusicClip = Resources.Load<AudioClip>(MenuMusicResourcePath);
        }

        if (menuMusicClip == null)
        {
            return;
        }

        if (menuMusicClip.loadState == AudioDataLoadState.Unloaded)
        {
            menuMusicClip.LoadAudioData();
        }

        if (menuMusicSource == null)
        {
            menuMusicSource = gameObject.AddComponent<AudioSource>();
            menuMusicSource.playOnAwake = false;
            menuMusicSource.loop = true;
            menuMusicSource.spatialBlend = 0f;
            menuMusicSource.ignoreListenerPause = true;
        }

        menuMusicSource.clip = menuMusicClip;
        menuMusicSource.volume = MenuMusicVolume;
        menuMusicSource.time = 0f;
        menuMusicSource.Play();
    }

    private void PlayUiClick(bool confirm)
    {
        if (uiAudioSource == null)
        {
            return;
        }

        AudioClip clip = confirm ? confirmClickClip : hoverTickClip;
        if (clip != null)
        {
            uiAudioSource.PlayOneShot(clip, confirm ? 0.36f : 0.16f);
        }
    }

    private static AudioClip SynthesizeUiTone(string clipName, float durationSeconds, float startFreq, float endFreq, float peakAmp)
    {
        const int sampleRate = 22050;
        int samples = Mathf.Max(64, Mathf.RoundToInt(durationSeconds * sampleRate));
        float[] data = new float[samples];
        float phase = 0f;

        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / samples;
            float freq = Mathf.Lerp(startFreq, endFreq, t);
            phase += (Mathf.PI * 2f * freq) / sampleRate;
            float env = Mathf.Sin(Mathf.Clamp01(t * 8f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - t, 2.2f);
            data[i] = Mathf.Sin(phase) * env * peakAmp;
        }

        AudioClip clip = AudioClip.Create(clipName, samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private void BuildMenuCanvas()
    {
        canvasObject = new GameObject(
            "StartupMenuCanvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster),
            typeof(CanvasGroup));
        canvasObject.transform.SetParent(transform, false);

        canvasRect = canvasObject.GetComponent<RectTransform>();

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 2000;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        // Solid obsidian base backing so no frame ever flashes through
        GameObject baseFill = CreateStretchObject("VoidBackdrop", canvasObject.transform);
        UnityEngine.UI.Image baseImg = baseFill.AddComponent<UnityEngine.UI.Image>();
        baseImg.color = StartupMenuTheme.VoidBackground;
        baseImg.raycastTarget = false;

        // Full-bleed aspect-preserving background artworks
        posterArtImage = CreateAspectBackdrop("PosterArtwork", canvasObject.transform, posterTexture, out posterArtRect);
        loadingArtImage = CreateAspectBackdrop("EnvironmentBackdrop", canvasObject.transform, backdropTexture, out loadingArtRect);
        loadingArtImage.color = new Color(0.86f, 0.90f, 0.96f, 1f);

        BuildPosterPage();
        BuildModeSelectPage();
        BuildLoadingPage();
    }

    private void BuildPosterPage()
    {
        GameObject pageObj = CreateStretchObject("Page1_Poster", canvasObject.transform);
        posterGroup = pageObj.AddComponent<CanvasGroup>();

        // Left-weighted cinematic gradient scrim so hero text & CTA read effortlessly over art
        GameObject scrimObj = CreateStretchObject("PosterScrim", pageObj.transform);
        RawImage scrimImg = scrimObj.AddComponent<RawImage>();
        scrimImg.texture = theme.PosterScrimTexture;
        scrimImg.color = Color.white;
        scrimImg.raycastTarget = false;

        // Content container (used for smooth slide transition)
        GameObject contentObj = CreateStretchObject("PosterContent", pageObj.transform);
        posterContainerRect = contentObj.GetComponent<RectTransform>();

        // Left-aligned hero stack
        GameObject heroObj = new GameObject("HeroColumn", typeof(RectTransform));
        heroObj.transform.SetParent(posterContainerRect, false);
        RectTransform heroRect = heroObj.GetComponent<RectTransform>();
        heroRect.anchorMin = new Vector2(0f, 0.5f);
        heroRect.anchorMax = new Vector2(0f, 0.5f);
        heroRect.pivot = new Vector2(0f, 0.5f);
        heroRect.anchoredPosition = new Vector2(96f, -18f);
        heroRect.sizeDelta = new Vector2(680f, 520f);

        // Top eyebrow badge: crimson accent stripe + label
        GameObject barObj = new GameObject("EyebrowStripe", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        barObj.transform.SetParent(heroRect, false);
        RectTransform barRect = barObj.GetComponent<RectTransform>();
        barRect.anchorMin = new Vector2(0f, 1f);
        barRect.anchorMax = new Vector2(0f, 1f);
        barRect.pivot = new Vector2(0f, 1f);
        barRect.anchoredPosition = new Vector2(0f, -14f);
        barRect.sizeDelta = new Vector2(44f, 4f);
        UnityEngine.UI.Image barImg = barObj.GetComponent<UnityEngine.UI.Image>();
        barImg.color = StartupMenuTheme.PrimaryCrimsonHover;
        barImg.raycastTarget = false;

        TextMeshProUGUI eyebrow = CreateText(
            heroRect,
            "EyebrowLabel",
            theme.BodyFont,
            15f,
            new Vector2(0f, 1f),
            new Vector2(58f, -6f),
            new Vector2(580f, 24f),
            TextAlignmentOptions.MidlineLeft);
        eyebrow.text = "SINGLE-PLAYER SURVIVAL GAME";
        eyebrow.characterSpacing = 6f;
        eyebrow.color = StartupMenuTheme.AccentAmber;

        // Main Hero Title: ZOMBIE HUNTER
        TextMeshProUGUI titleTop = CreateText(
            heroRect,
            "TitleLine1",
            theme.DisplayFont,
            106f,
            new Vector2(0f, 1f),
            new Vector2(-2f, -38f),
            new Vector2(660f, 108f),
            TextAlignmentOptions.MidlineLeft);
        titleTop.text = "ZOMBIE";
        titleTop.characterSpacing = 8f;
        titleTop.color = StartupMenuTheme.TextPrimary;
        titleTop.outlineWidth = 0.12f;
        titleTop.outlineColor = new Color(0f, 0f, 0f, 0.85f);

        TextMeshProUGUI titleBottom = CreateText(
            heroRect,
            "TitleLine2",
            theme.DisplayFont,
            106f,
            new Vector2(0f, 1f),
            new Vector2(-2f, -134f),
            new Vector2(660f, 108f),
            TextAlignmentOptions.MidlineLeft);
        titleBottom.text = "HUNTER";
        titleBottom.characterSpacing = 8f;
        titleBottom.color = StartupMenuTheme.PrimaryCrimsonHover;
        titleBottom.outlineWidth = 0.14f;
        titleBottom.outlineColor = new Color(0f, 0f, 0f, 0.90f);

        // Crisp subtle divider rule
        GameObject ruleObj = new GameObject("TitleDivider", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        ruleObj.transform.SetParent(heroRect, false);
        RectTransform ruleRect = ruleObj.GetComponent<RectTransform>();
        ruleRect.anchorMin = new Vector2(0f, 1f);
        ruleRect.anchorMax = new Vector2(0f, 1f);
        ruleRect.pivot = new Vector2(0f, 1f);
        ruleRect.anchoredPosition = new Vector2(0f, -258f);
        ruleRect.sizeDelta = new Vector2(460f, 2f);
        UnityEngine.UI.Image ruleImg = ruleObj.GetComponent<UnityEngine.UI.Image>();
        ruleImg.color = new Color(1f, 1f, 1f, 0.20f);
        ruleImg.raycastTarget = false;

        // Tagline
        TextMeshProUGUI tagline = CreateText(
            heroRect,
            "PosterTagline",
            theme.BodyFont,
            18f,
            new Vector2(0f, 1f),
            new Vector2(0f, -278f),
            new Vector2(560f, 64f),
            TextAlignmentOptions.TopLeft);
        tagline.text = "Flooded ruins. Endless infected hordes. Scavenge weapons, watch your ammunition, and outlast the outbreak.";
        tagline.textWrappingMode = TextWrappingModes.Normal;
        tagline.lineSpacing = 6f;
        tagline.color = StartupMenuTheme.TextSecondary;

        // Prominent PLAY NOW CTA button
        playNowButton = CreatePrimaryButton(
            heroRect,
            "PlayNowButton",
            "PLAY NOW",
            theme.PlayChevronIcon,
            new Vector2(0f, 1f),
            new Vector2(0f, -384f),
            new Vector2(340f, 70f),
            iconOnLeft: true,
            HandlePlayNowClicked);

        // Subtle atmospheric corner status tag (bottom-left, non-interactive, no links)
        TextMeshProUGUI zoneTag = CreateText(
            posterContainerRect,
            "ZoneStamp",
            theme.BodyFont,
            14f,
            new Vector2(0f, 0f),
            new Vector2(96f, 44f),
            new Vector2(560f, 22f),
            TextAlignmentOptions.MidlineLeft);
        zoneTag.text = "QUARANTINE SECTOR  •  FLOODED GROUNDS";
        zoneTag.characterSpacing = 4f;
        zoneTag.color = StartupMenuTheme.TextMuted;

        // Bottom-right EXIT button
        exitButton = CreateSubtleExitButton(posterContainerRect, new Vector2(-96f, 34f), HandleExitClicked);
    }

    private void BuildModeSelectPage()
    {
        GameObject pageObj = CreateStretchObject("Page2_ModeSelect", canvasObject.transform);
        modeSelectGroup = pageObj.AddComponent<CanvasGroup>();

        GameObject vignetteObj = CreateStretchObject("ModeSelectVignette", pageObj.transform);
        RawImage vignetteImg = vignetteObj.AddComponent<RawImage>();
        vignetteImg.texture = theme.RadialVignetteTexture;
        vignetteImg.color = Color.white;
        vignetteImg.raycastTarget = false;

        // Centered responsive container
        GameObject panelObj = new GameObject("ModeSelectPanel", typeof(RectTransform));
        panelObj.transform.SetParent(pageObj.transform, false);
        modeSelectPanelRect = panelObj.GetComponent<RectTransform>();
        modeSelectPanelRect.anchorMin = new Vector2(0.5f, 0.5f);
        modeSelectPanelRect.anchorMax = new Vector2(0.5f, 0.5f);
        modeSelectPanelRect.pivot = new Vector2(0.5f, 0.5f);
        modeSelectPanelRect.anchoredPosition = Vector2.zero;
        modeSelectPanelRect.sizeDelta = new Vector2(1140f, 740f);

        // Outer glass-obsidian frame
        UnityEngine.UI.Image outerBg = CreateSlicedImage(panelObj.transform, "PanelFrameBg", theme.RoundedPanelSprite, StartupMenuTheme.SurfaceDark, false);
        StretchFull(outerBg.rectTransform);
        UnityEngine.UI.Image outerBorder = CreateSlicedImage(panelObj.transform, "PanelFrameBorder", theme.RoundedBorderSprite, StartupMenuTheme.BorderSubtle, false);
        StretchFull(outerBorder.rectTransform);

        // Top crimson accent bar
        GameObject topAccent = new GameObject("TopAccent", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        topAccent.transform.SetParent(modeSelectPanelRect, false);
        RectTransform topAccentRect = topAccent.GetComponent<RectTransform>();
        topAccentRect.anchorMin = new Vector2(0f, 1f);
        topAccentRect.anchorMax = new Vector2(1f, 1f);
        topAccentRect.pivot = new Vector2(0.5f, 1f);
        topAccentRect.offsetMin = new Vector2(28f, -4f);
        topAccentRect.offsetMax = new Vector2(-28f, 0f);
        UnityEngine.UI.Image topAccentImg = topAccent.GetComponent<UnityEngine.UI.Image>();
        topAccentImg.color = StartupMenuTheme.PrimaryCrimsonHover;
        topAccentImg.raycastTarget = false;

        // Header Row: Back button + Title + Subtitle
        backButton = CreateSubtleBackButton(modeSelectPanelRect, new Vector2(44f, -38f), HandleBackClicked);

        TextMeshProUGUI headerTitle = CreateText(
            modeSelectPanelRect,
            "ModeSelectHeader",
            theme.DisplayFont,
            42f,
            new Vector2(0f, 1f),
            new Vector2(178f, -26f),
            new Vector2(720f, 48f),
            TextAlignmentOptions.MidlineLeft);
        headerTitle.text = "SURVIVOR DEPLOYMENT";
        headerTitle.characterSpacing = 5f;
        headerTitle.color = StartupMenuTheme.TextPrimary;

        TextMeshProUGUI headerSub = CreateText(
            modeSelectPanelRect,
            "ModeSelectSubtitle",
            theme.BodyFont,
            16f,
            new Vector2(0f, 1f),
            new Vector2(178f, -74f),
            new Vector2(760f, 24f),
            TextAlignmentOptions.MidlineLeft);
        headerSub.text = "Enter your survivor callsign and choose your survival mode.";
        headerSub.color = StartupMenuTheme.TextSecondary;

        // Player Name Input Card
        BuildPlayerNameSection(modeSelectPanelRect, yTop: -124f);

        // Section Label: GAME MODE
        TextMeshProUGUI modeSectionLabel = CreateText(
            modeSelectPanelRect,
            "GameModeSectionLabel",
            theme.BodyFont,
            14f,
            new Vector2(0f, 1f),
            new Vector2(44f, -244f),
            new Vector2(420f, 20f),
            TextAlignmentOptions.MidlineLeft);
        modeSectionLabel.text = "SELECT GAME MODE";
        modeSectionLabel.characterSpacing = 4f;
        modeSectionLabel.color = StartupMenuTheme.TextSecondary;

        // Two equal Game Mode Cards side by side
        const float cardWidth = 512f;
        const float cardHeight = 320f;
        const float cardsTop = -274f;

        BuildSinglePlayerCard(modeSelectPanelRect, new Vector2(44f, cardsTop), new Vector2(cardWidth, cardHeight));
        BuildMultiplayerCard(modeSelectPanelRect, new Vector2(1140f - 44f - cardWidth, cardsTop), new Vector2(cardWidth, cardHeight));

        // Footer Divider
        GameObject footDiv = new GameObject("FooterDivider", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        footDiv.transform.SetParent(modeSelectPanelRect, false);
        RectTransform footDivRect = footDiv.GetComponent<RectTransform>();
        footDivRect.anchorMin = new Vector2(0f, 0f);
        footDivRect.anchorMax = new Vector2(1f, 0f);
        footDivRect.pivot = new Vector2(0.5f, 0f);
        footDivRect.anchoredPosition = new Vector2(0f, 114f);
        footDivRect.sizeDelta = new Vector2(-88f, 1f);
        UnityEngine.UI.Image footDivImg = footDiv.GetComponent<UnityEngine.UI.Image>();
        footDivImg.color = StartupMenuTheme.BorderSubtle;
        footDivImg.raycastTarget = false;

        // Footer left summary readout
        deploymentSummaryText = CreateText(
            modeSelectPanelRect,
            "DeploymentSummary",
            theme.BodyFont,
            16f,
            new Vector2(0f, 0f),
            new Vector2(44f, 44f),
            new Vector2(640f, 36f),
            TextAlignmentOptions.MidlineLeft);
        deploymentSummaryText.color = StartupMenuTheme.TextSecondary;

        // Footer right CONTINUE button
        continueButton = CreatePrimaryButton(
            modeSelectPanelRect,
            "ContinueButton",
            "CONTINUE",
            theme.PlayChevronIcon,
            new Vector2(1f, 0f),
            new Vector2(-44f, 30f),
            new Vector2(310f, 64f),
            iconOnLeft: false,
            HandleContinueClicked);
    }

    private void BuildPlayerNameSection(RectTransform parent, float yTop)
    {
        GameObject sectionObj = new GameObject("PlayerNameSection", typeof(RectTransform));
        sectionObj.transform.SetParent(parent, false);
        RectTransform sectionRect = sectionObj.GetComponent<RectTransform>();
        sectionRect.anchorMin = new Vector2(0f, 1f);
        sectionRect.anchorMax = new Vector2(1f, 1f);
        sectionRect.pivot = new Vector2(0.5f, 1f);
        sectionRect.anchoredPosition = new Vector2(0f, yTop);
        sectionRect.sizeDelta = new Vector2(-88f, 102f);

        TextMeshProUGUI label = CreateText(
            sectionRect,
            "PlayerNameLabel",
            theme.BodyFont,
            14f,
            new Vector2(0f, 1f),
            new Vector2(0f, 0f),
            new Vector2(320f, 20f),
            TextAlignmentOptions.MidlineLeft);
        label.text = "PLAYER NAME";
        label.characterSpacing = 4f;
        label.color = StartupMenuTheme.TextSecondary;

        nameValidationText = CreateText(
            sectionRect,
            "NameValidationLabel",
            theme.BodyFont,
            14f,
            new Vector2(1f, 1f),
            new Vector2(0f, 0f),
            new Vector2(420f, 20f),
            TextAlignmentOptions.MidlineRight);
        nameValidationText.text = string.Empty;
        nameValidationText.color = StartupMenuTheme.AccentAmber;

        // Input Box Container
        GameObject inputBoxObj = new GameObject("PlayerNameInputBox", typeof(RectTransform));
        inputBoxObj.transform.SetParent(sectionRect, false);
        RectTransform inputBoxRect = inputBoxObj.GetComponent<RectTransform>();
        inputBoxRect.anchorMin = new Vector2(0f, 1f);
        inputBoxRect.anchorMax = new Vector2(1f, 1f);
        inputBoxRect.pivot = new Vector2(0.5f, 1f);
        inputBoxRect.anchoredPosition = new Vector2(0f, -28f);
        inputBoxRect.sizeDelta = new Vector2(0f, 64f);

        UnityEngine.UI.Image inputBg = CreateSlicedImage(inputBoxRect, "InputBg", theme.RoundedPanelSprite, StartupMenuTheme.SurfaceInput, true);
        StretchFull(inputBg.rectTransform);

        playerNameBoxBorder = CreateSlicedImage(inputBoxRect, "InputBorder", theme.RoundedBorderSprite, StartupMenuTheme.BorderSubtle, false);
        StretchFull(playerNameBoxBorder.rectTransform);

        // Survivor Tag Icon on left
        GameObject iconObj = new GameObject("InputIcon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        iconObj.transform.SetParent(inputBoxRect, false);
        RectTransform iconRect = iconObj.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0f, 0.5f);
        iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.anchoredPosition = new Vector2(18f, 0f);
        iconRect.sizeDelta = new Vector2(28f, 28f);
        UnityEngine.UI.Image iconImg = iconObj.GetComponent<UnityEngine.UI.Image>();
        iconImg.sprite = theme.SurvivorTagIcon;
        iconImg.color = StartupMenuTheme.AccentAmber;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        // TextArea viewport with RectMask2D
        GameObject textAreaObj = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
        textAreaObj.transform.SetParent(inputBoxRect, false);
        RectTransform textAreaRect = textAreaObj.GetComponent<RectTransform>();
        textAreaRect.anchorMin = Vector2.zero;
        textAreaRect.anchorMax = Vector2.one;
        textAreaRect.offsetMin = new Vector2(62f, 8f);
        textAreaRect.offsetMax = new Vector2(-18f, -8f);

        // Placeholder
        TextMeshProUGUI placeholderTmp = CreateText(
            textAreaRect,
            "Placeholder",
            theme.BodyFont,
            20f,
            new Vector2(0f, 0.5f),
            Vector2.zero,
            Vector2.zero,
            TextAlignmentOptions.MidlineLeft);
        StretchFull(placeholderTmp.rectTransform);
        placeholderTmp.text = "Enter survivor name...";
        placeholderTmp.color = StartupMenuTheme.TextMuted;
        placeholderTmp.fontStyle = FontStyles.Italic;

        // Actual Input Text
        TextMeshProUGUI inputTextTmp = CreateText(
            textAreaRect,
            "Text",
            theme.BodyFont,
            20f,
            new Vector2(0f, 0.5f),
            Vector2.zero,
            Vector2.zero,
            TextAlignmentOptions.MidlineLeft);
        StretchFull(inputTextTmp.rectTransform);
        inputTextTmp.color = StartupMenuTheme.TextPrimary;
        inputTextTmp.richText = false;

        // Wire TMP_InputField
        playerNameInput = inputBoxObj.AddComponent<TMP_InputField>();
        playerNameInput.targetGraphic = inputBg;
        playerNameInput.textViewport = textAreaRect;
        playerNameInput.textComponent = inputTextTmp;
        playerNameInput.placeholder = placeholderTmp;
        playerNameInput.fontAsset = theme.BodyFont;
        playerNameInput.pointSize = 20f;
        playerNameInput.characterLimit = GameSessionConfig.MaxPlayerNameLength;
        playerNameInput.customCaretColor = true;
        playerNameInput.caretColor = StartupMenuTheme.AccentAmber;
        playerNameInput.caretWidth = 2;
        playerNameInput.selectionColor = new Color(0.90f, 0.61f, 0.16f, 0.30f);
        playerNameInput.text = GameSessionConfig.LoadSavedPlayerName();

        playerNameInput.onValueChanged.AddListener(_ =>
        {
            SetNameWarning(false, string.Empty);
            RefreshDeploymentSummary();
        });
        playerNameInput.onSelect.AddListener(_ =>
        {
            if (playerNameBoxBorder != null && !nameWarningActive)
            {
                playerNameBoxBorder.color = StartupMenuTheme.AccentAmber;
            }
        });
        playerNameInput.onDeselect.AddListener(_ =>
        {
            if (playerNameBoxBorder != null && !nameWarningActive)
            {
                playerNameBoxBorder.color = StartupMenuTheme.BorderSubtle;
            }
        });
    }

    private void BuildSinglePlayerCard(RectTransform parent, Vector2 topLeftPos, Vector2 size)
    {
        GameObject cardObj = new GameObject("SinglePlayerCard", typeof(RectTransform));
        cardObj.transform.SetParent(parent, false);
        RectTransform rect = cardObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = topLeftPos;
        rect.sizeDelta = size;

        singlePlayerBg = CreateSlicedImage(rect, "CardBg", theme.RoundedPanelSprite, StartupMenuTheme.SurfaceCardSelected, true);
        StretchFull(singlePlayerBg.rectTransform);

        singlePlayerBorder = CreateSlicedImage(rect, "CardBorder", theme.RoundedBorderSprite, StartupMenuTheme.AccentAmber, false);
        StretchFull(singlePlayerBorder.rectTransform);

        // Top-left accent stripe (inset cleanly from rounded corners)
        GameObject stripeObj = new GameObject("SelectedStripe", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        stripeObj.transform.SetParent(rect, false);
        RectTransform stripeRect = stripeObj.GetComponent<RectTransform>();
        stripeRect.anchorMin = new Vector2(0f, 0f);
        stripeRect.anchorMax = new Vector2(0f, 1f);
        stripeRect.pivot = new Vector2(0f, 0.5f);
        stripeRect.offsetMin = new Vector2(2f, 22f);
        stripeRect.offsetMax = new Vector2(6f, -22f);
        singlePlayerAccentBar = stripeObj.GetComponent<UnityEngine.UI.Image>();
        singlePlayerAccentBar.color = StartupMenuTheme.AccentAmber;
        singlePlayerAccentBar.raycastTarget = false;

        // Status label (top-right): AVAILABLE
        CreateStatusPill(
            rect,
            "AvailablePill",
            "AVAILABLE",
            null,
            StartupMenuTheme.AvailableGreen,
            showDot: true);

        // Mode Icon Badge (top-left)
        GameObject iconBadge = new GameObject("ModeIconBadge", typeof(RectTransform));
        iconBadge.transform.SetParent(rect, false);
        RectTransform badgeRect = iconBadge.GetComponent<RectTransform>();
        badgeRect.anchorMin = new Vector2(0f, 1f);
        badgeRect.anchorMax = new Vector2(0f, 1f);
        badgeRect.pivot = new Vector2(0f, 1f);
        badgeRect.anchoredPosition = new Vector2(28f, -26f);
        badgeRect.sizeDelta = new Vector2(76f, 76f);

        UnityEngine.UI.Image badgeBg = CreateSlicedImage(badgeRect, "IconPlate", theme.RoundedPanelSprite, StartupMenuTheme.AccentAmberSoft, false);
        StretchFull(badgeBg.rectTransform);

        GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        iconObj.transform.SetParent(badgeRect, false);
        RectTransform iconRect = iconObj.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0.5f, 0.5f);
        iconRect.anchorMax = new Vector2(0.5f, 0.5f);
        iconRect.pivot = new Vector2(0.5f, 0.5f);
        iconRect.sizeDelta = new Vector2(48f, 48f);
        singlePlayerIcon = iconObj.GetComponent<UnityEngine.UI.Image>();
        singlePlayerIcon.sprite = theme.SinglePlayerIcon;
        singlePlayerIcon.color = StartupMenuTheme.AccentAmber;
        singlePlayerIcon.preserveAspect = true;
        singlePlayerIcon.raycastTarget = false;

        // Title & Description
        TextMeshProUGUI title = CreateText(
            rect,
            "CardTitle",
            theme.DisplayFont,
            30f,
            new Vector2(0f, 1f),
            new Vector2(28f, -122f),
            new Vector2(size.x - 56f, 36f),
            TextAlignmentOptions.MidlineLeft);
        title.text = "SINGLE PLAYER";
        title.characterSpacing = 4f;
        title.color = StartupMenuTheme.TextPrimary;

        TextMeshProUGUI desc = CreateText(
            rect,
            "CardDescription",
            theme.BodyFont,
            16f,
            new Vector2(0f, 1f),
            new Vector2(28f, -166f),
            new Vector2(size.x - 56f, 84f),
            TextAlignmentOptions.TopLeft);
        desc.text = "Deploy solo into Flooded Grounds. Scavenge firearms and melee weapons, manage medical syringes, and survive the relentless zombie horde.";
        desc.textWrappingMode = TextWrappingModes.Normal;
        desc.lineSpacing = 5f;
        desc.color = StartupMenuTheme.TextSecondary;

        // Footer state tag
        singlePlayerFooterText = CreateText(
            rect,
            "CardFooter",
            theme.BodyFont,
            14f,
            new Vector2(0f, 0f),
            new Vector2(28f, 22f),
            new Vector2(size.x - 56f, 22f),
            TextAlignmentOptions.MidlineLeft);
        singlePlayerFooterText.text = "SELECTED  •  OFFLINE SURVIVAL";
        singlePlayerFooterText.characterSpacing = 3f;
        singlePlayerFooterText.color = StartupMenuTheme.AccentAmber;

        singlePlayerButton = cardObj.AddComponent<UnityEngine.UI.Button>();
        singlePlayerButton.targetGraphic = singlePlayerBg;
        singlePlayerButton.transition = Selectable.Transition.None;
        singlePlayerButton.onClick.AddListener(() => SelectGameMode(ZombieGameMode.SinglePlayer));

        MenuButtonVisual visual = cardObj.AddComponent<MenuButtonVisual>();
        visual.Configure(singlePlayerButton, singlePlayerBg, singlePlayerBorder,
            StartupMenuTheme.SurfaceCardSelected, StartupMenuTheme.SurfaceCardSelected, StartupMenuTheme.SurfaceCard,
            StartupMenuTheme.AccentAmber, StartupMenuTheme.AccentAmber,
            hoverScale: 1.014f, pressScale: 0.99f,
            onHoverCue: () => PlayUiClick(confirm: false));
    }

    private void BuildMultiplayerCard(RectTransform parent, Vector2 topLeftPos, Vector2 size)
    {
        GameObject cardObj = new GameObject("MultiplayerCard", typeof(RectTransform));
        cardObj.transform.SetParent(parent, false);
        RectTransform rect = cardObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = topLeftPos;
        rect.sizeDelta = size;

        UnityEngine.UI.Image cardBg = CreateSlicedImage(rect, "CardBg", theme.RoundedPanelSprite, StartupMenuTheme.SurfaceCardDisabled, true);
        StretchFull(cardBg.rectTransform);

        UnityEngine.UI.Image cardBorder = CreateSlicedImage(rect, "CardBorder", theme.RoundedBorderSprite, StartupMenuTheme.BorderDisabled, false);
        StretchFull(cardBorder.rectTransform);

        // Status label (top-right): Lock Icon + COMING SOON
        CreateStatusPill(
            rect,
            "ComingSoonPill",
            "COMING SOON",
            theme.LockIcon,
            new Color(0.86f, 0.62f, 0.24f, 0.85f),
            showDot: false);

        // Mode Icon Badge (top-left, desaturated)
        GameObject iconBadge = new GameObject("ModeIconBadge", typeof(RectTransform));
        iconBadge.transform.SetParent(rect, false);
        RectTransform badgeRect = iconBadge.GetComponent<RectTransform>();
        badgeRect.anchorMin = new Vector2(0f, 1f);
        badgeRect.anchorMax = new Vector2(0f, 1f);
        badgeRect.pivot = new Vector2(0f, 1f);
        badgeRect.anchoredPosition = new Vector2(28f, -26f);
        badgeRect.sizeDelta = new Vector2(76f, 76f);

        UnityEngine.UI.Image badgeBg = CreateSlicedImage(badgeRect, "IconPlate", theme.RoundedPanelSprite, new Color(1f, 1f, 1f, 0.04f), false);
        StretchFull(badgeBg.rectTransform);

        GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        iconObj.transform.SetParent(badgeRect, false);
        RectTransform iconRect = iconObj.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0.5f, 0.5f);
        iconRect.anchorMax = new Vector2(0.5f, 0.5f);
        iconRect.pivot = new Vector2(0.5f, 0.5f);
        iconRect.sizeDelta = new Vector2(48f, 48f);
        UnityEngine.UI.Image iconImg = iconObj.GetComponent<UnityEngine.UI.Image>();
        iconImg.sprite = theme.MultiplayerIcon;
        iconImg.color = StartupMenuTheme.TextDisabled;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        // Title & Description (intentionally dimmed disabled state)
        TextMeshProUGUI title = CreateText(
            rect,
            "CardTitle",
            theme.DisplayFont,
            30f,
            new Vector2(0f, 1f),
            new Vector2(28f, -122f),
            new Vector2(size.x - 56f, 36f),
            TextAlignmentOptions.MidlineLeft);
        title.text = "MULTIPLAYER";
        title.characterSpacing = 4f;
        title.color = new Color(0.54f, 0.58f, 0.65f, 1f);

        TextMeshProUGUI desc = CreateText(
            rect,
            "CardDescription",
            theme.BodyFont,
            16f,
            new Vector2(0f, 1f),
            new Vector2(28f, -166f),
            new Vector2(size.x - 56f, 84f),
            TextAlignmentOptions.TopLeft);
        desc.text = "Squad co-op and competitive survival lobbies across quarantine zones. Multiplayer servers are currently in development.";
        desc.textWrappingMode = TextWrappingModes.Normal;
        desc.lineSpacing = 5f;
        desc.color = StartupMenuTheme.TextDisabled;

        TextMeshProUGUI footer = CreateText(
            rect,
            "CardFooter",
            theme.BodyFont,
            14f,
            new Vector2(0f, 0f),
            new Vector2(28f, 22f),
            new Vector2(size.x - 56f, 22f),
            TextAlignmentOptions.MidlineLeft);
        footer.text = "LOCKED  •  COMING IN A FUTURE UPDATE";
        footer.characterSpacing = 3f;
        footer.color = StartupMenuTheme.TextDisabled;

        // Visible, non-interactable button (strictly disabled)
        multiplayerButton = cardObj.AddComponent<UnityEngine.UI.Button>();
        multiplayerButton.targetGraphic = cardBg;
        multiplayerButton.transition = Selectable.Transition.None;
        multiplayerButton.interactable = false;
    }

    private void CreateStatusPill(
        RectTransform parent,
        string pillName,
        string text,
        Sprite iconSprite,
        Color foregroundColor,
        bool showDot)
    {
        GameObject pillObj = new GameObject(pillName, typeof(RectTransform));
        pillObj.transform.SetParent(parent, false);
        RectTransform pillRect = pillObj.GetComponent<RectTransform>();
        pillRect.anchorMin = new Vector2(1f, 1f);
        pillRect.anchorMax = new Vector2(1f, 1f);
        pillRect.pivot = new Vector2(1f, 1f);
        pillRect.anchoredPosition = new Vector2(-24f, -26f);
        pillRect.sizeDelta = new Vector2(iconSprite != null ? 168f : 140f, 32f);

        float textLeftOffset = 14f;
        if (iconSprite != null)
        {
            GameObject iconObj = new GameObject("PillIcon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            iconObj.transform.SetParent(pillRect, false);
            RectTransform iconRect = iconObj.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.anchoredPosition = new Vector2(12f, 0f);
            iconRect.sizeDelta = new Vector2(15f, 15f);
            UnityEngine.UI.Image iconImg = iconObj.GetComponent<UnityEngine.UI.Image>();
            iconImg.sprite = iconSprite;
            iconImg.color = foregroundColor;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            textLeftOffset = 34f;
        }
        else if (showDot)
        {
            GameObject dotObj = new GameObject("StatusDot", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            dotObj.transform.SetParent(pillRect, false);
            RectTransform dotRect = dotObj.GetComponent<RectTransform>();
            dotRect.anchorMin = new Vector2(0f, 0.5f);
            dotRect.anchorMax = new Vector2(0f, 0.5f);
            dotRect.pivot = new Vector2(0f, 0.5f);
            dotRect.anchoredPosition = new Vector2(14f, 0f);
            dotRect.sizeDelta = new Vector2(8f, 8f);
            UnityEngine.UI.Image dotImg = dotObj.GetComponent<UnityEngine.UI.Image>();
            dotImg.sprite = theme.PillSprite;
            dotImg.color = foregroundColor;
            dotImg.raycastTarget = false;
            textLeftOffset = 30f;
        }

        TextMeshProUGUI label = CreateText(
            pillRect,
            "PillLabel",
            theme.BodyFont,
            13f,
            new Vector2(0f, 0.5f),
            new Vector2(textLeftOffset, 0f),
            new Vector2(pillRect.sizeDelta.x - textLeftOffset - 12f, 24f),
            TextAlignmentOptions.MidlineLeft);
        label.text = text;
        label.characterSpacing = 2.5f;
        label.color = foregroundColor;
    }

    private void BuildLoadingPage()
    {
        GameObject pageObj = CreateStretchObject("Page3_Loading", canvasObject.transform);
        loadingGroup = pageObj.AddComponent<CanvasGroup>();

        GameObject scrimObj = CreateStretchObject("LoadingScrim", pageObj.transform);
        RawImage scrimImg = scrimObj.AddComponent<RawImage>();
        scrimImg.texture = theme.RadialVignetteTexture;
        scrimImg.color = new Color(1f, 1f, 1f, 0.96f);
        scrimImg.raycastTarget = false;

        GameObject containerObj = CreateStretchObject("LoadingContent", pageObj.transform);
        loadingContainerRect = containerObj.GetComponent<RectTransform>();

        // Top-left identity header
        loadingTitleText = CreateText(
            loadingContainerRect,
            "LoadingBrandTitle",
            theme.DisplayFont,
            30f,
            new Vector2(0f, 1f),
            new Vector2(72f, -44f),
            new Vector2(440f, 36f),
            TextAlignmentOptions.MidlineLeft);
        loadingTitleText.text = "ZOMBIE HUNTER";
        loadingTitleText.characterSpacing = 5f;
        loadingTitleText.color = StartupMenuTheme.TextPrimary;

        loadingModeBadgeText = CreateText(
            loadingContainerRect,
            "LoadingSessionBadge",
            theme.BodyFont,
            15f,
            new Vector2(0f, 1f),
            new Vector2(72f, -84f),
            new Vector2(760f, 24f),
            TextAlignmentOptions.MidlineLeft);
        loadingModeBadgeText.characterSpacing = 3f;
        loadingModeBadgeText.color = StartupMenuTheme.AccentAmber;

        // Center tactical reticle & deployment status
        GameObject centerGroup = new GameObject("CenterStatusGroup", typeof(RectTransform));
        centerGroup.transform.SetParent(loadingContainerRect, false);
        RectTransform centerRect = centerGroup.GetComponent<RectTransform>();
        centerRect.anchorMin = new Vector2(0.5f, 0.55f);
        centerRect.anchorMax = new Vector2(0.5f, 0.55f);
        centerRect.pivot = new Vector2(0.5f, 0.5f);
        centerRect.sizeDelta = new Vector2(920f, 272f);

        GameObject reticleObj = new GameObject("LoadingReticle", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        reticleObj.transform.SetParent(centerRect, false);
        loadingReticleRect = reticleObj.GetComponent<RectTransform>();
        loadingReticleRect.anchorMin = new Vector2(0.5f, 1f);
        loadingReticleRect.anchorMax = new Vector2(0.5f, 1f);
        loadingReticleRect.pivot = new Vector2(0.5f, 1f);
        loadingReticleRect.anchoredPosition = new Vector2(0f, 0f);
        loadingReticleRect.sizeDelta = new Vector2(84f, 84f);
        UnityEngine.UI.Image reticleImg = reticleObj.GetComponent<UnityEngine.UI.Image>();
        reticleImg.sprite = theme.LoadingReticleIcon;
        reticleImg.color = StartupMenuTheme.PrimaryCrimsonHover;
        reticleImg.preserveAspect = true;
        reticleImg.raycastTarget = false;

        TextMeshProUGUI launchHeading = CreateText(
            centerRect,
            "LaunchHeading",
            theme.DisplayFont,
            40f,
            new Vector2(0.5f, 1f),
            new Vector2(0f, -104f),
            new Vector2(880f, 48f),
            TextAlignmentOptions.Center);
        launchHeading.text = "DEPLOYING TO QUARANTINE ZONE";
        launchHeading.characterSpacing = 6f;
        launchHeading.color = StartupMenuTheme.TextPrimary;
        launchHeading.outlineWidth = 0.10f;
        launchHeading.outlineColor = new Color(0f, 0f, 0f, 0.85f);

        loadingDetailText = CreateText(
            centerRect,
            "LoadingDetail",
            theme.BodyFont,
            18f,
            new Vector2(0.5f, 1f),
            new Vector2(0f, -158f),
            new Vector2(820f, 28f),
            TextAlignmentOptions.Center);
        loadingDetailText.text = "Initializing survival session...";
        loadingDetailText.color = StartupMenuTheme.TextPrimary;
        loadingDetailText.outlineWidth = 0.08f;
        loadingDetailText.outlineColor = new Color(0f, 0f, 0f, 0.85f);

        loadingTipText = CreateText(
            centerRect,
            "SurvivalTip",
            theme.BodyFont,
            15f,
            new Vector2(0.5f, 1f),
            new Vector2(0f, -206f),
            new Vector2(860f, 44f),
            TextAlignmentOptions.Center);
        loadingTipText.textWrappingMode = TextWrappingModes.Normal;
        loadingTipText.color = new Color(0.76f, 0.82f, 0.89f, 0.96f);
        loadingTipText.outlineWidth = 0.08f;
        loadingTipText.outlineColor = new Color(0f, 0f, 0f, 0.85f);

        // Bottom responsive progress bar region
        GameObject barContainer = new GameObject("BottomProgressContainer", typeof(RectTransform));
        barContainer.transform.SetParent(loadingContainerRect, false);
        RectTransform barContainerRect = barContainer.GetComponent<RectTransform>();
        barContainerRect.anchorMin = new Vector2(0.06f, 0f);
        barContainerRect.anchorMax = new Vector2(0.94f, 0f);
        barContainerRect.pivot = new Vector2(0.5f, 0f);
        barContainerRect.anchoredPosition = new Vector2(0f, 56f);
        barContainerRect.sizeDelta = new Vector2(0f, 56f);

        loadingPhaseText = CreateText(
            barContainerRect,
            "PhaseLabel",
            theme.BodyFont,
            14f,
            new Vector2(0f, 1f),
            new Vector2(0f, 0f),
            new Vector2(680f, 24f),
            TextAlignmentOptions.MidlineLeft);
        loadingPhaseText.text = "PHASE 01 / 06";
        loadingPhaseText.characterSpacing = 3.5f;
        loadingPhaseText.color = StartupMenuTheme.TextSecondary;

        loadingPercentText = CreateText(
            barContainerRect,
            "ProgressPercent",
            theme.DisplayFont,
            26f,
            new Vector2(1f, 1f),
            new Vector2(0f, 4f),
            new Vector2(120f, 30f),
            TextAlignmentOptions.MidlineRight);
        loadingPercentText.text = "0%";
        loadingPercentText.color = StartupMenuTheme.TextPrimary;

        // Track with subtle 1px frame
        GameObject trackObj = new GameObject("ProgressTrack", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        trackObj.transform.SetParent(barContainerRect, false);
        RectTransform trackRect = trackObj.GetComponent<RectTransform>();
        trackRect.anchorMin = new Vector2(0f, 0f);
        trackRect.anchorMax = new Vector2(1f, 0f);
        trackRect.pivot = new Vector2(0.5f, 0f);
        trackRect.anchoredPosition = Vector2.zero;
        trackRect.sizeDelta = new Vector2(0f, 12f);
        UnityEngine.UI.Image trackImg = trackObj.GetComponent<UnityEngine.UI.Image>();
        trackImg.color = new Color(1f, 1f, 1f, 0.12f);
        trackImg.raycastTarget = false;

        // Fill
        GameObject fillObj = new GameObject("ProgressFill", typeof(RectTransform), typeof(RawImage));
        fillObj.transform.SetParent(trackRect, false);
        loadingFillRect = fillObj.GetComponent<RectTransform>();
        loadingFillRect.anchorMin = Vector2.zero;
        loadingFillRect.anchorMax = new Vector2(0f, 1f);
        loadingFillRect.offsetMin = Vector2.zero;
        loadingFillRect.offsetMax = Vector2.zero;
        RawImage fillImg = fillObj.GetComponent<RawImage>();
        fillImg.texture = theme.ProgressFillTexture;
        fillImg.color = Color.white;
        fillImg.raycastTarget = false;

        // Leading glowing pip on the progress bar
        GameObject pipObj = new GameObject("ProgressPip", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        pipObj.transform.SetParent(loadingFillRect, false);
        RectTransform pipRect = pipObj.GetComponent<RectTransform>();
        pipRect.anchorMin = new Vector2(1f, 0.5f);
        pipRect.anchorMax = new Vector2(1f, 0.5f);
        pipRect.pivot = new Vector2(1f, 0.5f);
        pipRect.anchoredPosition = Vector2.zero;
        pipRect.sizeDelta = new Vector2(6f, 18f);
        UnityEngine.UI.Image pipImg = pipObj.GetComponent<UnityEngine.UI.Image>();
        pipImg.color = new Color(1f, 0.88f, 0.52f, 0.95f);
        pipImg.raycastTarget = false;
    }

    private void RefreshModeSelectionVisuals()
    {
        bool singleSelected = selectedMode == ZombieGameMode.SinglePlayer;
        if (singlePlayerBg != null)
        {
            singlePlayerBg.color = singleSelected ? StartupMenuTheme.SurfaceCardSelected : StartupMenuTheme.SurfaceCard;
        }
        if (singlePlayerBorder != null)
        {
            singlePlayerBorder.color = singleSelected ? StartupMenuTheme.AccentAmber : StartupMenuTheme.BorderSubtle;
        }
        if (singlePlayerAccentBar != null)
        {
            singlePlayerAccentBar.color = singleSelected ? StartupMenuTheme.AccentAmber : StartupMenuTheme.BorderSubtle;
        }
        if (singlePlayerIcon != null)
        {
            singlePlayerIcon.color = singleSelected ? StartupMenuTheme.AccentAmber : StartupMenuTheme.TextSecondary;
        }
        if (singlePlayerFooterText != null)
        {
            singlePlayerFooterText.text = singleSelected ? "SELECTED  •  OFFLINE SURVIVAL" : "CLICK TO SELECT  •  OFFLINE SURVIVAL";
            singlePlayerFooterText.color = singleSelected ? StartupMenuTheme.AccentAmber : StartupMenuTheme.TextSecondary;
        }
    }

    private void RefreshDeploymentSummary()
    {
        if (deploymentSummaryText == null)
        {
            return;
        }

        string displayName = playerNameInput != null && !string.IsNullOrWhiteSpace(playerNameInput.text)
            ? playerNameInput.text.Trim()
            : GameSessionConfig.DefaultPlayerName;
        string modeLabel = GameSessionConfig.GetModeDisplayName(selectedMode);
        deploymentSummaryText.text = $"DEPLOYING AS <color=#F2F4F7>{displayName.ToUpperInvariant()}</color>   •   MODE: <color=#E59C29>{modeLabel}</color>";
    }

    private void RefreshLoadingHeaderIdentity()
    {
        if (loadingModeBadgeText == null)
        {
            return;
        }

        string modeName = GameSessionConfig.GetModeDisplayName(GameSessionConfig.SelectedMode);
        string playerName = string.IsNullOrWhiteSpace(GameSessionConfig.PlayerName)
            ? GameSessionConfig.DefaultPlayerName
            : GameSessionConfig.PlayerName;
        loadingModeBadgeText.text = $"{modeName}   •   SURVIVOR: {playerName.ToUpperInvariant()}";
    }

    private void SetNameWarning(bool active, string message)
    {
        nameWarningActive = active;
        if (nameValidationText != null)
        {
            nameValidationText.text = active ? message : string.Empty;
        }
        if (playerNameBoxBorder != null)
        {
            playerNameBoxBorder.color = active
                ? StartupMenuTheme.PrimaryCrimsonHover
                : (playerNameInput != null && playerNameInput.isFocused ? StartupMenuTheme.AccentAmber : StartupMenuTheme.BorderSubtle);
        }
    }

    private UnityEngine.UI.Button CreatePrimaryButton(
        RectTransform parent,
        string objectName,
        string labelText,
        Sprite iconSprite,
        Vector2 anchor,
        Vector2 position,
        Vector2 size,
        bool iconOnLeft,
        Action onClick)
    {
        GameObject btnObj = new GameObject(objectName, typeof(RectTransform));
        btnObj.transform.SetParent(parent, false);
        RectTransform rect = btnObj.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        UnityEngine.UI.Image bg = CreateSlicedImage(rect, "Background", theme.RoundedPanelSprite, StartupMenuTheme.PrimaryCrimson, true);
        StretchFull(bg.rectTransform);

        UnityEngine.UI.Image border = CreateSlicedImage(rect, "Border", theme.RoundedBorderSprite, StartupMenuTheme.PrimaryCrimsonBorder, false);
        StretchFull(border.rectTransform);

        if (iconSprite != null)
        {
            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            iconObj.transform.SetParent(rect, false);
            RectTransform iconRect = iconObj.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0.5f, 0.5f);
            iconRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = new Vector2(iconOnLeft ? -74f : 74f, 0f);
            iconRect.sizeDelta = new Vector2(18f, 18f);
            UnityEngine.UI.Image iconImg = iconObj.GetComponent<UnityEngine.UI.Image>();
            iconImg.sprite = iconSprite;
            iconImg.color = Color.white;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
        }

        TextMeshProUGUI label = CreateText(
            rect,
            "Label",
            theme.DisplayFont,
            26f,
            new Vector2(0.5f, 0.5f),
            new Vector2(iconSprite != null ? (iconOnLeft ? 14f : -14f) : 0f, 0f),
            new Vector2(size.x - 48f, size.y),
            TextAlignmentOptions.Center);
        label.text = labelText;
        label.characterSpacing = 5f;
        label.color = Color.white;

        UnityEngine.UI.Button button = btnObj.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = bg;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => onClick?.Invoke());

        MenuButtonVisual visual = btnObj.AddComponent<MenuButtonVisual>();
        visual.Configure(button, bg, border,
            StartupMenuTheme.PrimaryCrimson,
            StartupMenuTheme.PrimaryCrimsonHover,
            StartupMenuTheme.PrimaryCrimsonPressed,
            StartupMenuTheme.PrimaryCrimsonBorder,
            Color.white,
            hoverScale: 1.028f,
            pressScale: 0.98f,
            onHoverCue: () => PlayUiClick(confirm: false));

        return button;
    }

    private UnityEngine.UI.Button CreateSubtleBackButton(RectTransform parent, Vector2 position, Action onClick)
    {
        GameObject btnObj = new GameObject("BackButton", typeof(RectTransform));
        btnObj.transform.SetParent(parent, false);
        RectTransform rect = btnObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(114f, 44f);

        UnityEngine.UI.Image bg = CreateSlicedImage(rect, "Bg", theme.RoundedPanelSprite, new Color(0.09f, 0.11f, 0.15f, 0.92f), true);
        StretchFull(bg.rectTransform);
        UnityEngine.UI.Image border = CreateSlicedImage(rect, "Border", theme.RoundedBorderSprite, new Color(1f, 1f, 1f, 0.20f), false);
        StretchFull(border.rectTransform);

        GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        iconObj.transform.SetParent(rect, false);
        RectTransform iconRect = iconObj.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0f, 0.5f);
        iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.anchoredPosition = new Vector2(14f, 0f);
        iconRect.sizeDelta = new Vector2(16f, 16f);
        UnityEngine.UI.Image iconImg = iconObj.GetComponent<UnityEngine.UI.Image>();
        iconImg.sprite = theme.BackChevronIcon;
        iconImg.color = StartupMenuTheme.TextSecondary;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        TextMeshProUGUI label = CreateText(
            rect,
            "Label",
            theme.BodyFont,
            15f,
            new Vector2(0f, 0.5f),
            new Vector2(36f, 0f),
            new Vector2(70f, 36f),
            TextAlignmentOptions.MidlineLeft);
        label.text = "BACK";
        label.characterSpacing = 3f;
        label.color = StartupMenuTheme.TextSecondary;

        UnityEngine.UI.Button button = btnObj.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = bg;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => onClick?.Invoke());

        MenuButtonVisual visual = btnObj.AddComponent<MenuButtonVisual>();
        visual.Configure(button, bg, border,
            new Color(0.09f, 0.11f, 0.15f, 0.92f),
            new Color(0.14f, 0.18f, 0.24f, 0.98f),
            new Color(0.06f, 0.08f, 0.11f, 0.95f),
            new Color(1f, 1f, 1f, 0.20f),
            StartupMenuTheme.BorderHover,
            hoverScale: 1.03f,
            pressScale: 0.97f,
            onHoverCue: () => PlayUiClick(confirm: false));

        return button;
    }

    private UnityEngine.UI.Button CreateSubtleExitButton(RectTransform parent, Vector2 position, Action onClick)
    {
        GameObject btnObj = new GameObject("ExitButton", typeof(RectTransform));
        btnObj.transform.SetParent(parent, false);
        RectTransform rect = btnObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(148f, 48f);

        UnityEngine.UI.Image bg = CreateSlicedImage(rect, "Bg", theme.RoundedPanelSprite, new Color(0.08f, 0.10f, 0.14f, 0.90f), true);
        StretchFull(bg.rectTransform);
        UnityEngine.UI.Image border = CreateSlicedImage(rect, "Border", theme.RoundedBorderSprite, new Color(1f, 1f, 1f, 0.20f), false);
        StretchFull(border.rectTransform);

        TextMeshProUGUI label = CreateText(
            rect,
            "Label",
            theme.DisplayFont,
            20f,
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(132f, 40f),
            TextAlignmentOptions.Center);
        label.text = "EXIT";
        label.characterSpacing = 4f;
        label.color = StartupMenuTheme.TextPrimary;

        UnityEngine.UI.Button button = btnObj.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = bg;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => onClick?.Invoke());

        MenuButtonVisual visual = btnObj.AddComponent<MenuButtonVisual>();
        visual.Configure(button, bg, border,
            new Color(0.08f, 0.10f, 0.14f, 0.90f),
            new Color(0.45f, 0.12f, 0.12f, 0.95f),
            new Color(0.32f, 0.08f, 0.08f, 0.95f),
            new Color(1f, 1f, 1f, 0.20f),
            StartupMenuTheme.PrimaryCrimsonBorder,
            hoverScale: 1.03f,
            pressScale: 0.97f,
            onHoverCue: () => PlayUiClick(confirm: false));

        return button;
    }

    private static RawImage CreateAspectBackdrop(string objectName, Transform parent, Texture2D texture, out RectTransform imageRect)
    {
        GameObject holder = CreateStretchObject(objectName, parent);
        GameObject artObj = new GameObject("Image", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
        artObj.transform.SetParent(holder.transform, false);

        imageRect = artObj.GetComponent<RectTransform>();
        StretchFull(imageRect);

        RawImage raw = artObj.GetComponent<RawImage>();
        raw.texture = texture;
        raw.color = Color.white;
        raw.raycastTarget = false;

        AspectRatioFitter fitter = artObj.GetComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = texture != null && texture.height > 0
            ? (float)texture.width / texture.height
            : 16f / 9f;

        return raw;
    }

    private static GameObject CreateStretchObject(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        StretchFull(obj.GetComponent<RectTransform>());
        return obj;
    }

    private static void StretchFull(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);
    }

    private static UnityEngine.UI.Image CreateSlicedImage(Transform parent, string name, Sprite sprite, Color color, bool raycastTarget)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
        obj.transform.SetParent(parent, false);
        UnityEngine.UI.Image img = obj.GetComponent<UnityEngine.UI.Image>();
        img.sprite = sprite;
        img.type = UnityEngine.UI.Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = raycastTarget;
        return img;
    }

    private static TextMeshProUGUI CreateText(
        Transform parent,
        string objectName,
        TMP_FontAsset font,
        float fontSize,
        Vector2 anchor,
        Vector2 position,
        Vector2 size,
        TextAlignmentOptions alignment)
    {
        GameObject textObj = new GameObject(objectName, typeof(RectTransform));
        textObj.transform.SetParent(parent, false);

        RectTransform rect = textObj.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        TextMeshProUGUI text = textObj.AddComponent<TextMeshProUGUI>();
        if (font != null)
        {
            text.font = font;
        }
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = StartupMenuTheme.TextPrimary;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        return text;
    }

    /// <summary>Smoothly animates hover, press, and focus states on menu buttons and mode cards.</summary>
    private sealed class MenuButtonVisual : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler,
        ISelectHandler, IDeselectHandler
    {
        private UnityEngine.UI.Button targetButton;
        private UnityEngine.UI.Image bgImage;
        private UnityEngine.UI.Image borderImage;
        private Color normalBg;
        private Color hoverBg;
        private Color pressedBg;
        private Color normalBorder;
        private Color hoverBorder;
        private float hoverScale = 1.025f;
        private float pressScale = 0.98f;
        private Action hoverCue;

        private bool isHovered;
        private bool isPressed;
        private bool isSelected;
        private float currentScale = 1f;

        public void Configure(
            UnityEngine.UI.Button button,
            UnityEngine.UI.Image bg,
            UnityEngine.UI.Image border,
            Color normalBgColor,
            Color hoverBgColor,
            Color pressedBgColor,
            Color normalBorderColor,
            Color hoverBorderColor,
            float hoverScale,
            float pressScale,
            Action onHoverCue)
        {
            targetButton = button;
            bgImage = bg;
            borderImage = border;
            normalBg = normalBgColor;
            hoverBg = hoverBgColor;
            pressedBg = pressedBgColor;
            normalBorder = normalBorderColor;
            hoverBorder = hoverBorderColor;
            this.hoverScale = hoverScale;
            this.pressScale = pressScale;
            hoverCue = onHoverCue;
        }

        private void OnDisable()
        {
            isHovered = false;
            isPressed = false;
            isSelected = false;
            currentScale = 1f;
            transform.localScale = Vector3.one;
        }

        private void Update()
        {
            if (targetButton == null || !targetButton.interactable)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            float lerpFactor = 1f - Mathf.Exp(-18f * dt);

            bool highlighted = isHovered || isSelected;
            float targetScale = isPressed ? pressScale : (highlighted ? hoverScale : 1f);
            currentScale = Mathf.Lerp(currentScale, targetScale, lerpFactor);
            transform.localScale = new Vector3(currentScale, currentScale, 1f);

            if (bgImage != null)
            {
                Color targetBg = isPressed ? pressedBg : (highlighted ? hoverBg : normalBg);
                bgImage.color = Color.Lerp(bgImage.color, targetBg, lerpFactor);
            }

            if (borderImage != null)
            {
                Color targetBorder = highlighted || isPressed ? hoverBorder : normalBorder;
                borderImage.color = Color.Lerp(borderImage.color, targetBorder, lerpFactor);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (targetButton != null && targetButton.interactable)
            {
                isHovered = true;
                hoverCue?.Invoke();
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            isHovered = false;
            isPressed = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (targetButton != null && targetButton.interactable)
            {
                isPressed = true;
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            isPressed = false;
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (targetButton != null && targetButton.interactable)
            {
                isSelected = true;
            }
        }

        public void OnDeselect(BaseEventData eventData)
        {
            isSelected = false;
        }
    }
}
