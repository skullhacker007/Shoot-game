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
    private const string TitleLogoResourcePath = "UI/ZombieHunterTitle";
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
    private Texture2D titleLogoTexture;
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
    private TextMeshProUGUI deploymentModeSummaryText;

    private UnityEngine.UI.Button playNowButton;
    private UnityEngine.UI.Button exitButton;
    private UnityEngine.UI.Button backButton;
    private UnityEngine.UI.Button singlePlayerButton;
    private UnityEngine.UI.Button multiplayerButton;
    private UnityEngine.UI.Button continueButton;

    private UnityEngine.UI.Image singlePlayerBg;
    private UnityEngine.UI.Image singlePlayerBorder;
    private UnityEngine.UI.Image singlePlayerSelectedBadgeBg;
    private UnityEngine.UI.Image singlePlayerSelectedBadgeIcon;
    private UnityEngine.UI.Image singlePlayerIcon;
    private RectTransform singlePlayerIconRect;
    private TextMeshProUGUI singlePlayerFooterText;

    // Animated 3D hero title & creative atmospheric elements (Pages 1 & 2)
    private RectTransform title3DRigRect;
    private RawImage titleLogoFaceImage;
    private TextMeshProUGUI titleHunterFaceText;
    private RectTransform posterClawSlashRect;
    private UnityEngine.UI.Image posterClawSlashImage;
    private UnityEngine.UI.Image posterBiohazardImage;
    private RectTransform posterAccentRuleFillRect;
    private RectTransform headerClawSlashRect;
    private UnityEngine.UI.Image headerClawSlashImage;
    private RectTransform modeSelectAccentSweepRect;
    private float titleCurrentPitch;
    private float titleCurrentYaw;

    private struct EmberParticle
    {
        public RectTransform Rect;
        public UnityEngine.UI.Image Image;
        public float Speed;
        public float DriftAmp;
        public float DriftFreq;
        public float Phase;
        public float BaseX;
        public float BaseAlpha;
        public Color BaseColor;
    }

    private EmberParticle[] posterEmbers;
    private EmberParticle[] modeSelectEmbers;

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
        titleLogoTexture = null;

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

        // Keep Page 1 artwork steady (no zoom in/out)
        if (posterArtRect != null && posterGroup != null && posterGroup.alpha > 0.01f)
        {
            posterArtRect.localScale = Vector3.one;
        }

        if (loadingArtRect != null && ((modeSelectGroup != null && modeSelectGroup.alpha > 0.01f) || (loadingGroup != null && loadingGroup.alpha > 0.01f)))
        {
            float scale = 1.03f + Mathf.Cos(t * 0.18f) * 0.02f;
            loadingArtRect.localScale = new Vector3(scale, scale, 1f);
        }

        UpdatePosterCreativeAnimations(t, dt);
        UpdateModeSelectCreativeAnimations(t, dt);

        // Recompute responsive clamp for Page 2 only when viewport size changes.
        if (modeSelectPanelRect != null && canvasRect != null)
        {
            Vector2 size = canvasRect.rect.size;
            if ((size - lastCanvasSize).sqrMagnitude > 0.25f)
            {
                lastCanvasSize = size;
                float availW = Mathf.Max(320f, size.x - 72f);
                float availH = Mathf.Max(320f, size.y - 56f);
                float fitScale = Mathf.Min(1f, Mathf.Min(availW / 1180f, availH / 740f));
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

        titleLogoTexture = Resources.Load<Texture2D>(TitleLogoResourcePath);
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

        // Left-aligned hero stack (clean, balanced full-width column)
        GameObject heroObj = new GameObject("HeroColumn", typeof(RectTransform));
        heroObj.transform.SetParent(posterContainerRect, false);
        RectTransform heroRect = heroObj.GetComponent<RectTransform>();
        heroRect.anchorMin = new Vector2(0f, 0.5f);
        heroRect.anchorMax = new Vector2(0f, 0.5f);
        heroRect.pivot = new Vector2(0f, 0.5f);
        heroRect.anchoredPosition = new Vector2(88f, 24f);
        heroRect.sizeDelta = new Vector2(620f, 610f);

        // Floating embers rendered cleanly behind the hero stack
        posterEmbers = BuildEmberLayer(posterContainerRect, "PosterEmbers", 12, new Vector2(1920f, 1080f));
        if (posterEmbers != null && posterEmbers.Length > 0 && posterEmbers[0].Rect != null)
        {
            posterEmbers[0].Rect.parent.SetAsFirstSibling();
        }

        // Animated 3D Title Rig: distressed logo artwork with extruded 3D depth layers (falls back to 3D text)
        GameObject rigObj = new GameObject("Title3DRig", typeof(RectTransform));
        rigObj.transform.SetParent(heroRect, false);
        title3DRigRect = rigObj.GetComponent<RectTransform>();
        title3DRigRect.anchorMin = new Vector2(0f, 1f);
        title3DRigRect.anchorMax = new Vector2(0f, 1f);
        title3DRigRect.pivot = new Vector2(0.45f, 0.5f);
        title3DRigRect.anchoredPosition = new Vector2(268f, -182f);
        title3DRigRect.sizeDelta = new Vector2(610f, 384f);

        if (titleLogoTexture != null)
        {
            BuildExtruded3DTitleImage(
                title3DRigRect,
                titleLogoTexture,
                layers: 7,
                stepOffset: new Vector2(-2.2f, -2.0f),
                out titleLogoFaceImage);
        }
        else
        {
            BuildExtruded3DTitle(
                title3DRigRect,
                "TitleLine1",
                "ZOMBIE",
                fontSize: 120f,
                anchoredPos: new Vector2(12f, -6f),
                size: new Vector2(490f, 122f),
                faceColor: StartupMenuTheme.TextPrimary,
                extrudeNearColor: new Color(0.46f, 0.50f, 0.56f, 0.95f),
                extrudeFarColor: new Color(0.06f, 0.07f, 0.09f, 0.96f),
                layers: 7,
                stepOffset: new Vector2(-1.8f, -1.5f),
                out _);

            if (theme.ClawSlashIcon != null)
            {
                GameObject slashObj = new GameObject("TitleClawSlashes", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                slashObj.transform.SetParent(title3DRigRect, false);
                posterClawSlashRect = slashObj.GetComponent<RectTransform>();
                posterClawSlashRect.anchorMin = new Vector2(0f, 1f);
                posterClawSlashRect.anchorMax = new Vector2(0f, 1f);
                posterClawSlashRect.pivot = new Vector2(0.5f, 0.5f);
                posterClawSlashRect.anchoredPosition = new Vector2(495f, -62f);
                posterClawSlashRect.sizeDelta = new Vector2(74f, 78f);
                posterClawSlashImage = slashObj.GetComponent<UnityEngine.UI.Image>();
                posterClawSlashImage.sprite = theme.ClawSlashIcon;
                posterClawSlashImage.color = new Color(0.95f, 0.16f, 0.13f, 0.96f);
                posterClawSlashImage.preserveAspect = true;
                posterClawSlashImage.raycastTarget = false;
            }

            BuildExtruded3DTitle(
                title3DRigRect,
                "TitleLine2",
                "HUNTER",
                fontSize: 128f,
                anchoredPos: new Vector2(12f, -112f),
                size: new Vector2(640f, 128f),
                faceColor: new Color(0.92f, 0.18f, 0.15f, 1f),
                extrudeNearColor: new Color(0.52f, 0.06f, 0.06f, 0.98f),
                extrudeFarColor: new Color(0.10f, 0.01f, 0.02f, 0.98f),
                layers: 8,
                stepOffset: new Vector2(-2.0f, -1.7f),
                out titleHunterFaceText);
        }

        posterAccentRuleFillRect = null;

        // Tactical brief block with vertical crimson accent stripe (no redundant double line)
        const float colLeft = 10f;
        const float colWidth = 564f;

        GameObject briefBlock = new GameObject("HeroBriefBlock", typeof(RectTransform));
        briefBlock.transform.SetParent(heroRect, false);
        RectTransform briefRect = briefBlock.GetComponent<RectTransform>();
        briefRect.anchorMin = new Vector2(0f, 1f);
        briefRect.anchorMax = new Vector2(0f, 1f);
        briefRect.pivot = new Vector2(0f, 1f);
        briefRect.anchoredPosition = new Vector2(colLeft, -396f);
        briefRect.sizeDelta = new Vector2(colWidth, 92f);

        GameObject briefStripe = new GameObject("BriefAccentStripe", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        briefStripe.transform.SetParent(briefRect, false);
        RectTransform stripeRt = briefStripe.GetComponent<RectTransform>();
        stripeRt.anchorMin = new Vector2(0f, 0f);
        stripeRt.anchorMax = new Vector2(0f, 1f);
        stripeRt.pivot = new Vector2(0f, 0.5f);
        stripeRt.offsetMin = new Vector2(0f, 4f);
        stripeRt.offsetMax = new Vector2(3f, -4f);
        UnityEngine.UI.Image stripeImg = briefStripe.GetComponent<UnityEngine.UI.Image>();
        stripeImg.color = new Color(0.84f, 0.18f, 0.16f, 0.95f);
        stripeImg.raycastTarget = false;

        TextMeshProUGUI leadTagline = CreateText(
            briefRect,
            "PosterLeadTagline",
            theme.DisplayFont,
            16f,
            new Vector2(0f, 1f),
            new Vector2(18f, 0f),
            new Vector2(colWidth - 20f, 24f),
            TextAlignmentOptions.MidlineLeft);
        leadTagline.text = "SURVIVE THE OUTBREAK";
        leadTagline.characterSpacing = 3.5f;
        leadTagline.color = new Color(0.96f, 0.72f, 0.30f, 0.95f);

        TextMeshProUGUI tagline = CreateText(
            briefRect,
            "PosterTagline",
            theme.BodyFont,
            17.5f,
            new Vector2(0f, 1f),
            new Vector2(18f, -28f),
            new Vector2(colWidth - 20f, 64f),
            TextAlignmentOptions.TopLeft);
        tagline.text = "Explore flooded towns, scavenge weapons and medical supplies, and fight to stay alive against waves of zombies.";
        tagline.textWrappingMode = TextWrappingModes.Normal;
        tagline.lineSpacing = 6f;
        tagline.color = new Color(0.83f, 0.86f, 0.90f, 0.95f);

        // Clean primary PLAY NOW button
        playNowButton = CreatePrimaryButton(
            heroRect,
            "PlayNowButton",
            "PLAY NOW",
            theme.PlayChevronIcon,
            new Vector2(0f, 1f),
            new Vector2(colLeft, -516f),
            new Vector2(280f, 64f),
            iconOnLeft: true,
            HandlePlayNowClicked);

        // Bottom-left location stamp aligned with hero column
        if (theme.BiohazardIcon != null)
        {
            GameObject bioObj = new GameObject("BiohazardIcon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            bioObj.transform.SetParent(posterContainerRect, false);
            RectTransform bioRect = bioObj.GetComponent<RectTransform>();
            bioRect.anchorMin = new Vector2(0f, 0f);
            bioRect.anchorMax = new Vector2(0f, 0f);
            bioRect.pivot = new Vector2(0f, 0f);
            bioRect.anchoredPosition = new Vector2(98f, 40f);
            bioRect.sizeDelta = new Vector2(22f, 22f);
            posterBiohazardImage = bioObj.GetComponent<UnityEngine.UI.Image>();
            posterBiohazardImage.sprite = theme.BiohazardIcon;
            posterBiohazardImage.color = new Color(0.84f, 0.20f, 0.17f, 0.88f);
            posterBiohazardImage.preserveAspect = true;
            posterBiohazardImage.raycastTarget = false;
        }

        TextMeshProUGUI zoneTag = CreateText(
            posterContainerRect,
            "ZoneStamp",
            theme.DisplayFont,
            14.5f,
            new Vector2(0f, 0f),
            new Vector2(130f, 39f),
            new Vector2(460f, 24f),
            TextAlignmentOptions.MidlineLeft);
        zoneTag.text = "FLOODED GROUNDS  •  QUARANTINE ZONE";
        zoneTag.characterSpacing = 3.2f;
        zoneTag.color = new Color(0.68f, 0.73f, 0.79f, 0.85f);

        // Bottom-right EXIT GAME button
        exitButton = CreateSubtleExitButton(posterContainerRect, new Vector2(-96f, 36f), HandleExitClicked);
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

        // Floating atmospheric embers behind the deployment dossier panel
        modeSelectEmbers = BuildEmberLayer(pageObj.transform, "ModeSelectEmbers", 14, new Vector2(1920f, 1080f));

        // Centered responsive container
        GameObject panelObj = new GameObject("ModeSelectPanel", typeof(RectTransform));
        panelObj.transform.SetParent(pageObj.transform, false);
        modeSelectPanelRect = panelObj.GetComponent<RectTransform>();
        modeSelectPanelRect.anchorMin = new Vector2(0.5f, 0.5f);
        modeSelectPanelRect.anchorMax = new Vector2(0.5f, 0.5f);
        modeSelectPanelRect.pivot = new Vector2(0.5f, 0.5f);
        modeSelectPanelRect.anchoredPosition = Vector2.zero;
        modeSelectPanelRect.sizeDelta = new Vector2(1180f, 740f);

        // Outer clean obsidian frame
        UnityEngine.UI.Image outerBg = CreateSlicedImage(panelObj.transform, "PanelFrameBg", theme.RoundedPanelSprite, new Color(0.055f, 0.068f, 0.084f, 0.94f), false);
        StretchFull(outerBg.rectTransform);
        UnityEngine.UI.Image outerBorder = CreateSlicedImage(panelObj.transform, "PanelFrameBorder", theme.RoundedBorderSprite, new Color(1f, 1f, 1f, 0.18f), false);
        StretchFull(outerBorder.rectTransform);

        // Clean static crimson accent bar at top of panel (no sliding sweep, no scratches)
        GameObject topAccent = new GameObject("TopAccent", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        topAccent.transform.SetParent(modeSelectPanelRect, false);
        RectTransform topAccentRect = topAccent.GetComponent<RectTransform>();
        topAccentRect.anchorMin = new Vector2(0f, 1f);
        topAccentRect.anchorMax = new Vector2(1f, 1f);
        topAccentRect.pivot = new Vector2(0.5f, 1f);
        topAccentRect.offsetMin = new Vector2(18f, -3f);
        topAccentRect.offsetMax = new Vector2(-18f, 0f);
        UnityEngine.UI.Image topAccentImg = topAccent.GetComponent<UnityEngine.UI.Image>();
        topAccentImg.color = new Color(0.78f, 0.18f, 0.16f, 0.90f);
        topAccentImg.raycastTarget = false;
        modeSelectAccentSweepRect = null;

        // Header Row: Back button + Title + Subtitle
        backButton = CreateSubtleBackButton(modeSelectPanelRect, new Vector2(44f, -38f), HandleBackClicked);

        TextMeshProUGUI headerTitle = CreateText(
            modeSelectPanelRect,
            "ModeSelectHeader",
            theme.HeroFont,
            44f,
            new Vector2(0f, 1f),
            new Vector2(188f, -24f),
            new Vector2(620f, 52f),
            TextAlignmentOptions.MidlineLeft);
        headerTitle.text = "CHOOSE YOUR MODE";
        headerTitle.characterSpacing = 2.2f;
        headerTitle.color = StartupMenuTheme.TextPrimary;
        headerClawSlashRect = null;
        headerClawSlashImage = null;

        TextMeshProUGUI headerSub = CreateText(
            modeSelectPanelRect,
            "ModeSelectSubtitle",
            theme.BodyFont,
            16.5f,
            new Vector2(0f, 1f),
            new Vector2(188f, -78f),
            new Vector2(780f, 24f),
            TextAlignmentOptions.MidlineLeft);
        headerSub.text = "Enter your player name and select a game mode to begin.";
        headerSub.color = new Color(0.72f, 0.76f, 0.82f, 0.95f);

        // Player Name Input Card
        BuildPlayerNameSection(modeSelectPanelRect, yTop: -126f);

        // Section Label: GAME MODE
        TextMeshProUGUI modeSectionLabel = CreateText(
            modeSelectPanelRect,
            "GameModeSectionLabel",
            theme.DisplayFont,
            16f,
            new Vector2(0f, 1f),
            new Vector2(44f, -244f),
            new Vector2(420f, 22f),
            TextAlignmentOptions.MidlineLeft);
        modeSectionLabel.text = "GAME MODE";
        modeSectionLabel.characterSpacing = 3.5f;
        modeSectionLabel.color = new Color(0.84f, 0.87f, 0.91f, 0.94f);

        // Two equal Game Mode Cards side by side
        const float cardWidth = 532f;
        const float cardHeight = 316f;
        const float cardsTop = -272f;

        BuildSinglePlayerCard(modeSelectPanelRect, new Vector2(44f, cardsTop), new Vector2(cardWidth, cardHeight));
        BuildMultiplayerCard(modeSelectPanelRect, new Vector2(1180f - 44f - cardWidth, cardsTop), new Vector2(cardWidth, cardHeight));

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
        footDivImg.color = new Color(1f, 1f, 1f, 0.16f);
        footDivImg.raycastTarget = false;

        // Footer left readouts with icons and vertical separator
        if (theme.RadioTowerIcon != null)
        {
            GameObject towerObj = new GameObject("RadioTowerIcon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            towerObj.transform.SetParent(modeSelectPanelRect, false);
            RectTransform towerRect = towerObj.GetComponent<RectTransform>();
            towerRect.anchorMin = new Vector2(0f, 0f);
            towerRect.anchorMax = new Vector2(0f, 0f);
            towerRect.pivot = new Vector2(0f, 0.5f);
            towerRect.anchoredPosition = new Vector2(44f, 60f);
            towerRect.sizeDelta = new Vector2(28f, 28f);
            UnityEngine.UI.Image towerImg = towerObj.GetComponent<UnityEngine.UI.Image>();
            towerImg.sprite = theme.RadioTowerIcon;
            towerImg.color = new Color(0.84f, 0.87f, 0.90f, 0.9f);
            towerImg.preserveAspect = true;
            towerImg.raycastTarget = false;
        }

        deploymentSummaryText = CreateText(
            modeSelectPanelRect,
            "DeploymentSummary",
            theme.DisplayFont,
            16f,
            new Vector2(0f, 0f),
            new Vector2(82f, 42f),
            new Vector2(286f, 36f),
            TextAlignmentOptions.MidlineLeft);
        deploymentSummaryText.characterSpacing = 1.6f;
        deploymentSummaryText.color = StartupMenuTheme.TextSecondary;

        GameObject footSep = new GameObject("FooterVerticalSep", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        footSep.transform.SetParent(modeSelectPanelRect, false);
        RectTransform footSepRect = footSep.GetComponent<RectTransform>();
        footSepRect.anchorMin = new Vector2(0f, 0f);
        footSepRect.anchorMax = new Vector2(0f, 0f);
        footSepRect.pivot = new Vector2(0f, 0.5f);
        footSepRect.anchoredPosition = new Vector2(376f, 60f);
        footSepRect.sizeDelta = new Vector2(1f, 34f);
        UnityEngine.UI.Image footSepImg = footSep.GetComponent<UnityEngine.UI.Image>();
        footSepImg.color = new Color(1f, 1f, 1f, 0.22f);
        footSepImg.raycastTarget = false;

        if (theme.CrosshairIcon != null)
        {
            GameObject crossObj = new GameObject("CrosshairIcon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            crossObj.transform.SetParent(modeSelectPanelRect, false);
            RectTransform crossRect = crossObj.GetComponent<RectTransform>();
            crossRect.anchorMin = new Vector2(0f, 0f);
            crossRect.anchorMax = new Vector2(0f, 0f);
            crossRect.pivot = new Vector2(0f, 0.5f);
            crossRect.anchoredPosition = new Vector2(400f, 60f);
            crossRect.sizeDelta = new Vector2(26f, 26f);
            UnityEngine.UI.Image crossImg = crossObj.GetComponent<UnityEngine.UI.Image>();
            crossImg.sprite = theme.CrosshairIcon;
            crossImg.color = new Color(0.84f, 0.87f, 0.90f, 0.9f);
            crossImg.preserveAspect = true;
            crossImg.raycastTarget = false;
        }

        deploymentModeSummaryText = CreateText(
            modeSelectPanelRect,
            "DeploymentModeSummary",
            theme.DisplayFont,
            16f,
            new Vector2(0f, 0f),
            new Vector2(436f, 42f),
            new Vector2(300f, 36f),
            TextAlignmentOptions.MidlineLeft);
        deploymentModeSummaryText.characterSpacing = 1.6f;
        deploymentModeSummaryText.color = StartupMenuTheme.TextSecondary;

        // Footer right START GAME button
        continueButton = CreatePrimaryButton(
            modeSelectPanelRect,
            "ContinueButton",
            "START GAME",
            theme.PlayChevronIcon,
            new Vector2(1f, 0f),
            new Vector2(-44f, 28f),
            new Vector2(300f, 62f),
            iconOnLeft: true,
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
            theme.DisplayFont,
            16f,
            new Vector2(0f, 1f),
            new Vector2(0f, 0f),
            new Vector2(320f, 22f),
            TextAlignmentOptions.MidlineLeft);
        label.text = "PLAYER NAME";
        label.characterSpacing = 3.5f;
        label.color = new Color(0.84f, 0.87f, 0.91f, 0.94f);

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
        placeholderTmp.text = "Enter your name...";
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

        singlePlayerBg = CreateSlicedImage(rect, "CardBg", theme.RoundedPanelSprite, new Color(0.055f, 0.068f, 0.088f, 0.94f), true);
        StretchFull(singlePlayerBg.rectTransform);

        // Masked inner artwork & warm amber atmospheric glow
        GameObject artMaskObj = new GameObject("CardArtMask", typeof(RectTransform), typeof(RectMask2D));
        artMaskObj.transform.SetParent(rect, false);
        RectTransform artMaskRect = artMaskObj.GetComponent<RectTransform>();
        StretchFull(artMaskRect);
        artMaskRect.offsetMin = new Vector2(2f, 2f);
        artMaskRect.offsetMax = new Vector2(-2f, -2f);

        if (backdropTexture != null)
        {
            GameObject cardArtObj = new GameObject("CardBackdropArt", typeof(RectTransform), typeof(RawImage));
            cardArtObj.transform.SetParent(artMaskRect, false);
            StretchFull(cardArtObj.GetComponent<RectTransform>());
            RawImage cardArtImg = cardArtObj.GetComponent<RawImage>();
            cardArtImg.texture = backdropTexture;
            cardArtImg.uvRect = new Rect(0.18f, 0.12f, 0.68f, 0.68f);
            cardArtImg.color = new Color(0.55f, 0.64f, 0.72f, 0.36f);
            cardArtImg.raycastTarget = false;
        }

        if (theme.SoloCardAmberGlowTexture != null)
        {
            GameObject glowObj = new GameObject("AmberGlowLayer", typeof(RectTransform), typeof(RawImage));
            glowObj.transform.SetParent(artMaskRect, false);
            StretchFull(glowObj.GetComponent<RectTransform>());
            RawImage glowImg = glowObj.GetComponent<RawImage>();
            glowImg.texture = theme.SoloCardAmberGlowTexture;
            glowImg.color = Color.white;
            glowImg.raycastTarget = false;
        }

        GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        iconObj.transform.SetParent(artMaskRect, false);
        singlePlayerIconRect = iconObj.GetComponent<RectTransform>();
        singlePlayerIconRect.anchorMin = new Vector2(0f, 0.5f);
        singlePlayerIconRect.anchorMax = new Vector2(0f, 0.5f);
        singlePlayerIconRect.pivot = new Vector2(0f, 0.5f);
        singlePlayerIconRect.anchoredPosition = new Vector2(18f, 10f);
        singlePlayerIconRect.sizeDelta = new Vector2(118f, 118f);
        singlePlayerIcon = iconObj.GetComponent<UnityEngine.UI.Image>();
        singlePlayerIcon.sprite = theme.SinglePlayerIcon;
        singlePlayerIcon.color = new Color(0.08f, 0.06f, 0.04f, 0.88f);
        singlePlayerIcon.preserveAspect = true;
        singlePlayerIcon.raycastTarget = false;

        singlePlayerBorder = CreateSlicedImage(rect, "CardBorder", theme.RoundedBorderSprite, StartupMenuTheme.AccentAmber, false);
        StretchFull(singlePlayerBorder.rectTransform);

        // Status label (top-right): AVAILABLE
        CreateStatusPill(
            rect,
            "AvailablePill",
            "AVAILABLE",
            null,
            StartupMenuTheme.AvailableGreen,
            showDot: true);

        // Title & Description (positioned right of the amber silhouette)
        float textX = 148f;
        float textW = size.x - textX - 28f;

        TextMeshProUGUI title = CreateText(
            rect,
            "CardTitle",
            theme.HeroFont,
            35f,
            new Vector2(0f, 1f),
            new Vector2(textX, -56f),
            new Vector2(textW, 42f),
            TextAlignmentOptions.MidlineLeft);
        title.text = "SINGLE PLAYER";
        title.characterSpacing = 2.0f;
        title.color = StartupMenuTheme.TextPrimary;

        TextMeshProUGUI desc = CreateText(
            rect,
            "CardDescription",
            theme.BodyFont,
            15.5f,
            new Vector2(0f, 1f),
            new Vector2(textX, -104f),
            new Vector2(textW, 134f),
            TextAlignmentOptions.TopLeft);
        desc.text = "Play solo in Flooded Grounds.\nSearch abandoned houses for weapons and syringes, and survive as long as you can.";
        desc.textWrappingMode = TextWrappingModes.Normal;
        desc.lineSpacing = 6f;
        desc.color = new Color(0.84f, 0.87f, 0.90f, 0.94f);

        // Bottom-left selected amber badge
        GameObject badgeObj = new GameObject("SelectedBadge", typeof(RectTransform));
        badgeObj.transform.SetParent(rect, false);
        RectTransform badgeRect = badgeObj.GetComponent<RectTransform>();
        badgeRect.anchorMin = new Vector2(0f, 0f);
        badgeRect.anchorMax = new Vector2(0f, 0f);
        badgeRect.pivot = new Vector2(0f, 0f);
        badgeRect.anchoredPosition = new Vector2(24f, 20f);
        badgeRect.sizeDelta = new Vector2(148f, 34f);

        singlePlayerSelectedBadgeBg = CreateSlicedImage(badgeRect, "BadgeBg", theme.RoundedPanelSprite, StartupMenuTheme.AccentAmber, false);
        StretchFull(singlePlayerSelectedBadgeBg.rectTransform);

        GameObject checkObj = new GameObject("BadgeCheck", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        checkObj.transform.SetParent(badgeRect, false);
        RectTransform checkRect = checkObj.GetComponent<RectTransform>();
        checkRect.anchorMin = new Vector2(0f, 0.5f);
        checkRect.anchorMax = new Vector2(0f, 0.5f);
        checkRect.pivot = new Vector2(0f, 0.5f);
        checkRect.anchoredPosition = new Vector2(14f, 0f);
        checkRect.sizeDelta = new Vector2(15f, 15f);
        singlePlayerSelectedBadgeIcon = checkObj.GetComponent<UnityEngine.UI.Image>();
        singlePlayerSelectedBadgeIcon.sprite = theme.CheckIcon;
        singlePlayerSelectedBadgeIcon.color = new Color(0.08f, 0.06f, 0.04f, 1f);
        singlePlayerSelectedBadgeIcon.preserveAspect = true;
        singlePlayerSelectedBadgeIcon.raycastTarget = false;

        singlePlayerFooterText = CreateText(
            badgeRect,
            "CardFooter",
            theme.DisplayFont,
            14.5f,
            new Vector2(0f, 0.5f),
            new Vector2(36f, 0f),
            new Vector2(102f, 24f),
            TextAlignmentOptions.MidlineLeft);
        singlePlayerFooterText.text = "SELECTED";
        singlePlayerFooterText.characterSpacing = 1.6f;
        singlePlayerFooterText.color = new Color(0.08f, 0.06f, 0.04f, 1f);

        singlePlayerButton = cardObj.AddComponent<UnityEngine.UI.Button>();
        singlePlayerButton.targetGraphic = singlePlayerBg;
        singlePlayerButton.transition = Selectable.Transition.None;
        singlePlayerButton.onClick.AddListener(() => SelectGameMode(ZombieGameMode.SinglePlayer));

        MenuButtonVisual visual = cardObj.AddComponent<MenuButtonVisual>();
        visual.Configure(singlePlayerButton, singlePlayerBg, singlePlayerBorder,
            new Color(0.055f, 0.068f, 0.088f, 0.94f), new Color(0.075f, 0.095f, 0.125f, 0.98f), new Color(0.045f, 0.055f, 0.072f, 0.98f),
            StartupMenuTheme.AccentAmber, new Color(1f, 0.78f, 0.30f, 1f),
            hoverScale: 1.0f, pressScale: 0.995f,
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

        UnityEngine.UI.Image cardBg = CreateSlicedImage(rect, "CardBg", theme.RoundedPanelSprite, new Color(0.052f, 0.062f, 0.076f, 0.84f), true);
        StretchFull(cardBg.rectTransform);

        UnityEngine.UI.Image cardBorder = CreateSlicedImage(rect, "CardBorder", theme.RoundedBorderSprite, new Color(1f, 1f, 1f, 0.12f), false);
        StretchFull(cardBorder.rectTransform);

        // Status label (top-right): Lock Icon + COMING SOON
        CreateStatusPill(
            rect,
            "ComingSoonPill",
            "COMING SOON",
            theme.LockIcon,
            new Color(0.88f, 0.62f, 0.22f, 0.88f),
            showDot: false);

        // Dimmed squad silhouette on left (clean, no box plate)
        GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        iconObj.transform.SetParent(rect, false);
        RectTransform iconRect = iconObj.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0f, 0.5f);
        iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.anchoredPosition = new Vector2(26f, 18f);
        iconRect.sizeDelta = new Vector2(104f, 104f);
        UnityEngine.UI.Image iconImg = iconObj.GetComponent<UnityEngine.UI.Image>();
        iconImg.sprite = theme.MultiplayerIcon;
        iconImg.color = new Color(0.46f, 0.50f, 0.56f, 0.72f);
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        // Title & Description (intentionally dimmed disabled state)
        float textX = 148f;
        float textW = size.x - textX - 28f;

        TextMeshProUGUI title = CreateText(
            rect,
            "CardTitle",
            theme.HeroFont,
            35f,
            new Vector2(0f, 1f),
            new Vector2(textX, -56f),
            new Vector2(textW, 42f),
            TextAlignmentOptions.MidlineLeft);
        title.text = "MULTIPLAYER";
        title.characterSpacing = 2.0f;
        title.color = new Color(0.68f, 0.72f, 0.78f, 0.90f);

        TextMeshProUGUI desc = CreateText(
            rect,
            "CardDescription",
            theme.BodyFont,
            15.5f,
            new Vector2(0f, 1f),
            new Vector2(textX, -104f),
            new Vector2(textW, 134f),
            TextAlignmentOptions.TopLeft);
        desc.text = "Play online with friends in co-op and survival matches.\nThis mode is currently in development and coming in a future update.";
        desc.textWrappingMode = TextWrappingModes.Normal;
        desc.lineSpacing = 6f;
        desc.color = new Color(0.54f, 0.59f, 0.66f, 0.90f);

        TextMeshProUGUI footer = CreateText(
            rect,
            "CardFooter",
            theme.DisplayFont,
            14.5f,
            new Vector2(0f, 0f),
            new Vector2(28f, 26f),
            new Vector2(size.x - 56f, 22f),
            TextAlignmentOptions.MidlineLeft);
        footer.text = "NOT AVAILABLE YET";
        footer.characterSpacing = 2.2f;
        footer.color = new Color(0.46f, 0.50f, 0.56f, 0.85f);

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
            singlePlayerBg.color = singleSelected ? new Color(0.055f, 0.068f, 0.088f, 0.94f) : StartupMenuTheme.SurfaceCard;
        }
        if (singlePlayerBorder != null)
        {
            singlePlayerBorder.color = singleSelected ? StartupMenuTheme.AccentAmber : StartupMenuTheme.BorderSubtle;
        }
        if (singlePlayerSelectedBadgeBg != null)
        {
            singlePlayerSelectedBadgeBg.color = singleSelected ? StartupMenuTheme.AccentAmber : new Color(1f, 1f, 1f, 0.08f);
        }
        if (singlePlayerSelectedBadgeIcon != null)
        {
            singlePlayerSelectedBadgeIcon.color = singleSelected ? new Color(0.08f, 0.06f, 0.04f, 1f) : StartupMenuTheme.TextSecondary;
        }
        if (singlePlayerFooterText != null)
        {
            singlePlayerFooterText.text = singleSelected ? "SELECTED" : "SELECT";
            singlePlayerFooterText.color = singleSelected ? new Color(0.08f, 0.06f, 0.04f, 1f) : StartupMenuTheme.TextSecondary;
        }
    }

    private void RefreshDeploymentSummary()
    {
        string displayName = playerNameInput != null && !string.IsNullOrWhiteSpace(playerNameInput.text)
            ? playerNameInput.text.Trim()
            : GameSessionConfig.DefaultPlayerName;
        if (deploymentSummaryText != null)
        {
            deploymentSummaryText.text = $"PLAYER: <color=#F2F4F7><b>{displayName.ToUpperInvariant()}</b></color>";
        }
        if (deploymentModeSummaryText != null)
        {
            deploymentModeSummaryText.text = "MODE: <color=#E59C29><b>SINGLE PLAYER</b></color>";
        }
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

        if (theme.CrimsonButtonTexture != null)
        {
            GameObject sheenObj = new GameObject("GradientSheen", typeof(RectTransform), typeof(RawImage));
            sheenObj.transform.SetParent(rect, false);
            RectTransform sheenRect = sheenObj.GetComponent<RectTransform>();
            StretchFull(sheenRect);
            sheenRect.offsetMin = new Vector2(2f, 2f);
            sheenRect.offsetMax = new Vector2(-2f, -2f);
            RawImage sheenImg = sheenObj.GetComponent<RawImage>();
            sheenImg.texture = theme.CrimsonButtonTexture;
            sheenImg.color = new Color(0.86f, 0.78f, 0.78f, 0.70f);
            sheenImg.raycastTarget = false;
        }

        UnityEngine.UI.Image border = CreateSlicedImage(rect, "Border", theme.RoundedBorderSprite, StartupMenuTheme.PrimaryCrimsonBorder, false);
        StretchFull(border.rectTransform);

        // Auto-centered icon + label row so text never overlaps icon regardless of string length
        GameObject contentRow = new GameObject("ContentRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        contentRow.transform.SetParent(rect, false);
        RectTransform rowRect = contentRow.GetComponent<RectTransform>();
        StretchFull(rowRect);
        HorizontalLayoutGroup hlg = contentRow.GetComponent<HorizontalLayoutGroup>();
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.spacing = 14f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        Action addIcon = () =>
        {
            if (iconSprite == null) return;
            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(LayoutElement));
            iconObj.transform.SetParent(rowRect, false);
            LayoutElement iconLayout = iconObj.GetComponent<LayoutElement>();
            iconLayout.preferredWidth = 18f;
            iconLayout.preferredHeight = 18f;
            UnityEngine.UI.Image iconImg = iconObj.GetComponent<UnityEngine.UI.Image>();
            iconImg.sprite = iconSprite;
            iconImg.color = Color.white;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
        };

        if (iconOnLeft) addIcon();

        GameObject labelObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelObj.transform.SetParent(rowRect, false);
        TextMeshProUGUI label = labelObj.GetComponent<TextMeshProUGUI>();
        if (theme.HeroFont != null) label.font = theme.HeroFont;
        label.fontSize = 26f;
        label.alignment = TextAlignmentOptions.Center;
        label.text = labelText;
        label.characterSpacing = 2.6f;
        label.color = Color.white;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;

        if (!iconOnLeft) addIcon();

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
            hoverScale: 1.0f,
            pressScale: 0.99f,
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
        rect.sizeDelta = new Vector2(128f, 44f);

        UnityEngine.UI.Image bg = CreateSlicedImage(rect, "Bg", theme.RoundedPanelSprite, new Color(0.08f, 0.10f, 0.13f, 0.92f), true);
        StretchFull(bg.rectTransform);
        UnityEngine.UI.Image border = CreateSlicedImage(rect, "Border", theme.RoundedBorderSprite, new Color(1f, 1f, 1f, 0.24f), false);
        StretchFull(border.rectTransform);

        GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        iconObj.transform.SetParent(rect, false);
        RectTransform iconRect = iconObj.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0f, 0.5f);
        iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.anchoredPosition = new Vector2(14f, 0f);
        iconRect.sizeDelta = new Vector2(14f, 14f);
        UnityEngine.UI.Image iconImg = iconObj.GetComponent<UnityEngine.UI.Image>();
        iconImg.sprite = theme.BackChevronIcon;
        iconImg.color = StartupMenuTheme.TextPrimary;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        TextMeshProUGUI label = CreateText(
            rect,
            "Label",
            theme.BodyFont,
            14f,
            new Vector2(0f, 0.5f),
            new Vector2(36f, 0f),
            new Vector2(82f, 36f),
            TextAlignmentOptions.MidlineLeft);
        label.text = "BACK";
        label.characterSpacing = 2.8f;
        label.color = StartupMenuTheme.TextPrimary;

        UnityEngine.UI.Button button = btnObj.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = bg;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => onClick?.Invoke());

        MenuButtonVisual visual = btnObj.AddComponent<MenuButtonVisual>();
        visual.Configure(button, bg, border,
            new Color(0.08f, 0.10f, 0.13f, 0.92f),
            new Color(0.14f, 0.18f, 0.24f, 0.98f),
            new Color(0.06f, 0.08f, 0.11f, 0.95f),
            new Color(1f, 1f, 1f, 0.24f),
            StartupMenuTheme.BorderHover,
            hoverScale: 1.0f,
            pressScale: 0.99f,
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
        rect.sizeDelta = new Vector2(152f, 48f);

        UnityEngine.UI.Image bg = CreateSlicedImage(rect, "Bg", theme.RoundedPanelSprite, new Color(0.07f, 0.09f, 0.12f, 0.88f), true);
        StretchFull(bg.rectTransform);
        UnityEngine.UI.Image border = CreateSlicedImage(rect, "Border", theme.RoundedBorderSprite, new Color(1f, 1f, 1f, 0.28f), false);
        StretchFull(border.rectTransform);

        GameObject rowObj = new GameObject("ContentRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        rowObj.transform.SetParent(rect, false);
        RectTransform rowRect = rowObj.GetComponent<RectTransform>();
        StretchFull(rowRect);
        HorizontalLayoutGroup hlg = rowObj.GetComponent<HorizontalLayoutGroup>();
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.spacing = 10f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        if (theme.ExitDoorIcon != null)
        {
            GameObject iconObj = new GameObject("ExitIcon", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(LayoutElement));
            iconObj.transform.SetParent(rowRect, false);
            LayoutElement iconLayout = iconObj.GetComponent<LayoutElement>();
            iconLayout.preferredWidth = 18f;
            iconLayout.preferredHeight = 18f;
            UnityEngine.UI.Image iconImg = iconObj.GetComponent<UnityEngine.UI.Image>();
            iconImg.sprite = theme.ExitDoorIcon;
            iconImg.color = StartupMenuTheme.TextPrimary;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
        }

        GameObject labelObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelObj.transform.SetParent(rowRect, false);
        TextMeshProUGUI label = labelObj.GetComponent<TextMeshProUGUI>();
        if (theme.DisplayFont != null) label.font = theme.DisplayFont;
        label.fontSize = 20f;
        label.alignment = TextAlignmentOptions.Center;
        label.text = "EXIT";
        label.characterSpacing = 3.5f;
        label.color = StartupMenuTheme.TextPrimary;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;

        UnityEngine.UI.Button button = btnObj.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = bg;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => onClick?.Invoke());

        MenuButtonVisual visual = btnObj.AddComponent<MenuButtonVisual>();
        visual.Configure(button, bg, border,
            new Color(0.07f, 0.09f, 0.12f, 0.88f),
            new Color(0.45f, 0.12f, 0.12f, 0.95f),
            new Color(0.32f, 0.08f, 0.08f, 0.95f),
            new Color(1f, 1f, 1f, 0.28f),
            StartupMenuTheme.PrimaryCrimsonBorder,
            hoverScale: 1.0f,
            pressScale: 0.99f,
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

    private static void BuildExtruded3DTitleImage(
        RectTransform parent,
        Texture2D logoTexture,
        int layers,
        Vector2 stepOffset,
        out RawImage frontFace)
    {
        for (int i = layers; i >= 1; i--)
        {
            float depthT = (float)(i - 1) / Mathf.Max(1, layers - 1);
            GameObject depthObj = new GameObject($"TitleLogo_Depth{i}", typeof(RectTransform), typeof(RawImage));
            depthObj.transform.SetParent(parent, false);
            RectTransform rt = depthObj.GetComponent<RectTransform>();
            StretchFull(rt);
            Vector2 offset = stepOffset * i;
            rt.offsetMin = offset;
            rt.offsetMax = offset;

            RawImage raw = depthObj.GetComponent<RawImage>();
            raw.texture = logoTexture;
            raw.color = Color.Lerp(new Color(0.24f, 0.04f, 0.04f, 0.72f), new Color(0.02f, 0.01f, 0.02f, 0.90f), depthT);
            raw.raycastTarget = false;
        }

        GameObject faceObj = new GameObject("TitleLogo_Face", typeof(RectTransform), typeof(RawImage));
        faceObj.transform.SetParent(parent, false);
        StretchFull(faceObj.GetComponent<RectTransform>());
        frontFace = faceObj.GetComponent<RawImage>();
        frontFace.texture = logoTexture;
        frontFace.color = Color.white;
        frontFace.raycastTarget = false;
    }

    private void BuildExtruded3DTitle(
        RectTransform parent,
        string baseName,
        string labelText,
        float fontSize,
        Vector2 anchoredPos,
        Vector2 size,
        Color faceColor,
        Color extrudeNearColor,
        Color extrudeFarColor,
        int layers,
        Vector2 stepOffset,
        out TextMeshProUGUI frontFace)
    {
        // Build back-to-front extruded depth stack for a sculpted 3D cinema logo look
        for (int i = layers; i >= 1; i--)
        {
            float depthT = (float)(i - 1) / Mathf.Max(1, layers - 1);
            Vector2 layerPos = anchoredPos + stepOffset * i;
            TextMeshProUGUI depthTmp = CreateText(
                parent,
                $"{baseName}_Depth{i}",
                theme.DisplayFont,
                fontSize,
                new Vector2(0f, 1f),
                layerPos,
                size,
                TextAlignmentOptions.MidlineLeft);
            depthTmp.text = labelText;
            depthTmp.fontStyle = FontStyles.Bold | FontStyles.Italic;
            depthTmp.characterSpacing = 7f;
            depthTmp.color = Color.Lerp(extrudeNearColor, extrudeFarColor, depthT);
            depthTmp.outlineWidth = 0.08f;
            depthTmp.outlineColor = new Color(0f, 0f, 0f, 0.85f);
        }

        frontFace = CreateText(
            parent,
            $"{baseName}_Face",
            theme.DisplayFont,
            fontSize,
            new Vector2(0f, 1f),
            anchoredPos,
            size,
            TextAlignmentOptions.MidlineLeft);
        frontFace.text = labelText;
        frontFace.fontStyle = FontStyles.Bold | FontStyles.Italic;
        frontFace.characterSpacing = 7f;
        frontFace.color = faceColor;
        frontFace.outlineWidth = 0.14f;
        frontFace.outlineColor = new Color(0.03f, 0.01f, 0.01f, 0.96f);

        Shadow dropShadow = frontFace.gameObject.AddComponent<Shadow>();
        dropShadow.effectColor = new Color(0f, 0f, 0f, 0.78f);
        dropShadow.effectDistance = new Vector2(-3f, -4f);
    }

    private EmberParticle[] BuildEmberLayer(Transform parent, string layerName, int count, Vector2 span)
    {
        GameObject holder = CreateStretchObject(layerName, parent);
        EmberParticle[] particles = new EmberParticle[count];
        System.Random rng = new System.Random(layerName.GetHashCode());

        for (int i = 0; i < count; i++)
        {
            GameObject dot = new GameObject($"Ember_{i}", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            dot.transform.SetParent(holder.transform, false);
            RectTransform rt = dot.GetComponent<RectTransform>();
            float size = 3f + (float)rng.NextDouble() * 5.5f;
            rt.sizeDelta = new Vector2(size, size);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);

            float baseX = ((float)rng.NextDouble() - 0.5f) * span.x;
            float baseY = ((float)rng.NextDouble() - 0.5f) * span.y;
            rt.anchoredPosition = new Vector2(baseX, baseY);

            UnityEngine.UI.Image img = dot.GetComponent<UnityEngine.UI.Image>();
            img.sprite = theme.PillSprite;
            img.raycastTarget = false;

            bool warmAmber = rng.NextDouble() < 0.65;
            Color col = warmAmber
                ? new Color(1.0f, 0.58f + (float)rng.NextDouble() * 0.22f, 0.16f, 1f)
                : new Color(0.95f, 0.22f, 0.16f, 1f);
            float baseAlpha = 0.22f + (float)rng.NextDouble() * 0.42f;
            img.color = new Color(col.r, col.g, col.b, baseAlpha);

            particles[i] = new EmberParticle
            {
                Rect = rt,
                Image = img,
                Speed = 24f + (float)rng.NextDouble() * 44f,
                DriftAmp = 14f + (float)rng.NextDouble() * 26f,
                DriftFreq = 0.55f + (float)rng.NextDouble() * 0.85f,
                Phase = (float)rng.NextDouble() * Mathf.PI * 2f,
                BaseX = baseX,
                BaseAlpha = baseAlpha,
                BaseColor = col,
            };
        }

        return particles;
    }

    private static void AddCornerBrackets(RectTransform parent, Color color, float armLength, float thickness, float inset)
    {
        Vector2[] anchors =
        {
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
        };
        float[] sx = { 1f, -1f, 1f, -1f };
        float[] sy = { -1f, -1f, 1f, 1f };

        for (int i = 0; i < 4; i++)
        {
            GameObject hObj = new GameObject($"CornerH_{i}", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            hObj.transform.SetParent(parent, false);
            RectTransform hRt = hObj.GetComponent<RectTransform>();
            hRt.anchorMin = anchors[i];
            hRt.anchorMax = anchors[i];
            hRt.pivot = anchors[i];
            hRt.anchoredPosition = new Vector2(-sx[i] * inset, -sy[i] * inset);
            hRt.sizeDelta = new Vector2(armLength, thickness);
            UnityEngine.UI.Image hImg = hObj.GetComponent<UnityEngine.UI.Image>();
            hImg.color = color;
            hImg.raycastTarget = false;

            GameObject vObj = new GameObject($"CornerV_{i}", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            vObj.transform.SetParent(parent, false);
            RectTransform vRt = vObj.GetComponent<RectTransform>();
            vRt.anchorMin = anchors[i];
            vRt.anchorMax = anchors[i];
            vRt.pivot = anchors[i];
            vRt.anchoredPosition = new Vector2(-sx[i] * inset, -sy[i] * inset);
            vRt.sizeDelta = new Vector2(thickness, armLength);
            UnityEngine.UI.Image vImg = vObj.GetComponent<UnityEngine.UI.Image>();
            vImg.color = color;
            vImg.raycastTarget = false;
        }
    }

    private void UpdatePosterCreativeAnimations(float t, float dt)
    {
        if (posterGroup == null || posterGroup.alpha <= 0.01f)
        {
            return;
        }

        // Keep the 3D extruded title completely stationary
        if (title3DRigRect != null)
        {
            title3DRigRect.localRotation = Quaternion.identity;
            title3DRigRect.localScale = Vector3.one;
        }

        // Subtle warm crimson pulse on the logo artwork face (when image logo is active)
        if (titleLogoFaceImage != null)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 2.0f);
            float lum = Mathf.Lerp(0.94f, 1.0f, pulse);
            titleLogoFaceImage.color = new Color(1f, lum, lum, 1f);
        }

        // Emissive blood-red pulse on HUNTER face (text fallback)
        if (titleHunterFaceText != null)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 2.1f);
            titleHunterFaceText.color = Color.Lerp(
                new Color(0.84f, 0.14f, 0.12f, 1f),
                new Color(1.0f, 0.28f, 0.20f, 1f),
                pulse);
        }

        // Pulsing diagonal crimson claw slashes beside ZOMBIE
        if (posterClawSlashRect != null && posterClawSlashImage != null)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 2.4f + 0.7f);
            float sc = Mathf.Lerp(0.96f, 1.07f, pulse);
            posterClawSlashRect.localScale = new Vector3(sc, sc, 1f);
            posterClawSlashImage.color = new Color(0.96f, 0.18f, 0.14f, Mathf.Lerp(0.76f, 1.0f, pulse));
        }

        // Sliding crimson sheen along the divider line beneath the title
        if (posterAccentRuleFillRect != null)
        {
            float sweep = Mathf.Repeat(t * 0.36f, 1f);
            posterAccentRuleFillRect.anchoredPosition = new Vector2(Mathf.Lerp(-70f, 610f, sweep), 0f);
        }

        // Gentle biohazard warning pulse
        if (posterBiohazardImage != null)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 1.8f);
            posterBiohazardImage.color = new Color(0.90f, 0.18f, 0.15f, Mathf.Lerp(0.68f, 1.0f, pulse));
        }

        UpdateEmberLayer(posterEmbers, t, dt, 1080f);
    }

    private void UpdateModeSelectCreativeAnimations(float t, float dt)
    {
        if (modeSelectGroup == null || modeSelectGroup.alpha <= 0.01f)
        {
            return;
        }

        if (modeSelectAccentSweepRect != null)
        {
            float sweep = Mathf.Repeat(t * 0.28f, 1f);
            modeSelectAccentSweepRect.anchoredPosition = new Vector2(Mathf.Lerp(-120f, 1260f, sweep), 0f);
        }

        if (headerClawSlashRect != null && headerClawSlashImage != null)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 2.2f);
            float sc = Mathf.Lerp(0.96f, 1.06f, pulse);
            headerClawSlashRect.localScale = new Vector3(sc, sc, 1f);
            headerClawSlashImage.color = new Color(0.94f, 0.18f, 0.14f, Mathf.Lerp(0.76f, 1.0f, pulse));
        }

        if (singlePlayerIconRect != null)
        {
            singlePlayerIconRect.anchoredPosition = new Vector2(18f, 10f);
        }

        UpdateEmberLayer(modeSelectEmbers, t, dt, 1080f);
    }

    private static void UpdateEmberLayer(EmberParticle[] particles, float t, float dt, float spanHeight)
    {
        if (particles == null)
        {
            return;
        }

        float halfH = spanHeight * 0.5f + 24f;
        for (int i = 0; i < particles.Length; i++)
        {
            EmberParticle p = particles[i];
            if (p.Rect == null) continue;

            Vector2 pos = p.Rect.anchoredPosition;
            pos.y += p.Speed * dt;
            if (pos.y > halfH)
            {
                pos.y = -halfH;
            }
            pos.x = p.BaseX + Mathf.Sin(t * p.DriftFreq + p.Phase) * p.DriftAmp;
            p.Rect.anchoredPosition = pos;

            if (p.Image != null)
            {
                float normY = Mathf.InverseLerp(-halfH, halfH, pos.y);
                float fadeEdge = Mathf.Clamp01(normY * 4f) * Mathf.Clamp01((1f - normY) * 2.4f);
                float flicker = 0.72f + 0.28f * Mathf.Sin(t * 3.6f + p.Phase);
                Color c = p.BaseColor;
                c.a = p.BaseAlpha * fadeEdge * flicker;
                p.Image.color = c;
            }
        }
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
