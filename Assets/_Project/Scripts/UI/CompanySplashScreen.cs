using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Clean, minimal, centered company splash screen for Dot Phoenix Solutions,
/// displayed as the first screen when launching from LoaderScene.
/// Renders the animated Phoenix emblem (with smooth procedural wing-mesh motion)
/// and crisp company typography directly on a plain dark backdrop—no card,
/// border, or progress bar.
/// </summary>
public class CompanySplashScreen : MonoBehaviour
{
    private const string CompanyName = "DOT PHOENIX SOLUTIONS";
    private const string CompanyTagline = "Powering the World\u2019s Digital Evolution";

    private const float ReferenceWidth = 1920f;
    private const float ReferenceHeight = 1080f;
    private const int CanvasSortingOrder = 250;

    // Neutral matte dark backdrop with crisp off-white typography and phoenix accent
    private static readonly Color BackdropColor = new Color(0.035f, 0.039f, 0.047f, 1f);
    private static readonly Color AccentColor = new Color(0.90f, 0.36f, 0.14f, 1f);
    private static readonly Color TitleColor = new Color(0.95f, 0.96f, 0.97f, 1f);
    private static readonly Color TaglineColor = new Color(0.64f, 0.68f, 0.74f, 1f);

    private const string MenuMusicResourcePath = "Audio/twd";
    private const float MenuMusicVolume = 0.18f;

    [Header("Timing (seconds)")]
    [SerializeField, Tooltip("Minimum elapsed time before the player can skip the splash.")]
    private float minSkipTime = 0.35f;

    [SerializeField, Tooltip("Total display duration before fading out automatically.")]
    private float totalDuration = 7.0f;

    [SerializeField, Tooltip("Duration of the content fade-out transition.")]
    private float fadeOutDuration = 0.70f;

    [SerializeField, Tooltip("Duration of the dark veil fade revealing the next page.")]
    private float revealFadeDuration = 0.65f;

    private GameObject canvasObject;
    private CanvasGroup rootGroup;
    private CanvasGroup contentGroup;
    private RectTransform contentRect;
    private CanvasGroup logoGroup;
    private CanvasGroup textGroup;
    private PhoenixWingGraphic phoenixGraphic;

    private Texture2D logoTexture;
    private AudioSource menuMusicSource;
    private AudioClip menuMusicClip;

    private bool skipRequested;
    private bool isFinished;

    public bool IsFinished => isFinished;

    /// <summary>Transfers ownership of the already-playing menu music AudioSource to the caller.</summary>
    public AudioSource TakeMusicSource()
    {
        AudioSource src = menuMusicSource;
        menuMusicSource = null;
        return src;
    }

    /// <summary>
    /// Builds the centered splash emblem and plays its intro sequence until completion or skip.
    /// Invokes <paramref name="onComplete"/> while the opaque backdrop is still up so the
    /// transition into the main menu is seamless.
    /// </summary>
    public IEnumerator PlayRoutine(Action onComplete = null)
    {
        isFinished = false;
        skipRequested = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = false;

        LoadAndBuildAssets();
        BuildCanvas();
        StartMenuMusic();

        float elapsed = 0f;

        while (elapsed < totalDuration)
        {
            if (elapsed >= minSkipTime && WasSkipPressed())
            {
                skipRequested = true;
                break;
            }

            elapsed += Time.unscaledDeltaTime;

            // Subtle upward settle for the entire centered lockup
            float lockupT = EaseOutCubic(Mathf.InverseLerp(0.05f, 0.75f, elapsed));
            if (contentRect != null)
            {
                contentRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(-10f, 0f, lockupT));
            }

            // Phoenix emblem fades in smoothly and flaps its wings continuously
            float logoT = EaseOutCubic(Mathf.InverseLerp(0.15f, 0.95f, elapsed));
            if (logoGroup != null)
            {
                logoGroup.alpha = logoT;
            }
            if (phoenixGraphic != null)
            {
                phoenixGraphic.SetAnimationTime(elapsed, Mathf.Lerp(0.65f, 1f, logoT));
            }

            // Typography lockup follows calmly beneath the phoenix
            float textT = EaseOutCubic(Mathf.InverseLerp(0.45f, 1.25f, elapsed));
            if (textGroup != null)
            {
                textGroup.alpha = textT;
            }

            yield return null;
        }

        // Fade out emblem and text while keeping the dark backdrop opaque for a clean handoff
        float fadeTime = skipRequested ? Mathf.Min(0.28f, fadeOutDuration) : fadeOutDuration;
        float fadeElapsed = 0f;
        float startContentAlpha = contentGroup != null ? contentGroup.alpha : 1f;

        while (fadeElapsed < fadeTime)
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt;
            fadeElapsed += dt;

            float t = Mathf.Clamp01(fadeElapsed / Mathf.Max(0.01f, fadeTime));
            float smooth = t * t * (3f - 2f * t);

            if (contentGroup != null)
            {
                contentGroup.alpha = Mathf.Lerp(startContentAlpha, 0f, smooth);
            }
            if (phoenixGraphic != null)
            {
                phoenixGraphic.SetAnimationTime(elapsed, 1f);
            }

            yield return null;
        }

        if (contentGroup != null)
        {
            contentGroup.alpha = 0f;
        }

        // Initialize the next menu screen underneath while the backdrop still covers the frame
        onComplete?.Invoke();

        // Let the next screen build and lay out for one frame before revealing it smoothly
        yield return null;

        // Lift the matte backdrop smoothly to reveal the main menu
        float veilElapsed = 0f;
        float veilDuration = Mathf.Max(0.05f, revealFadeDuration);
        float startRootAlpha = rootGroup != null ? rootGroup.alpha : 1f;
        while (veilElapsed < veilDuration)
        {
            veilElapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(veilElapsed / veilDuration);
            float smooth = t * t * (3f - 2f * t);
            if (rootGroup != null)
            {
                rootGroup.alpha = Mathf.Lerp(startRootAlpha, 0f, smooth);
            }
            yield return null;
        }

        isFinished = true;
        Cleanup();
    }

    private void OnDestroy()
    {
        Cleanup();
    }

    private void Cleanup()
    {
        if (canvasObject != null)
        {
            Destroy(canvasObject);
            canvasObject = null;
        }

        logoTexture = null;
        phoenixGraphic = null;

        if (menuMusicSource != null)
        {
            menuMusicSource.Stop();
            Destroy(menuMusicSource);
            menuMusicSource = null;
        }
        menuMusicClip = null;
    }

    private void LoadAndBuildAssets()
    {
        logoTexture = Resources.Load<Texture2D>(GameConstants.CompanyLogoResourcePath);
        menuMusicClip = Resources.Load<AudioClip>(MenuMusicResourcePath);
    }

    private void BuildCanvas()
    {
        canvasObject = new GameObject("CompanySplashCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = CanvasSortingOrder;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        rootGroup = canvasObject.AddComponent<CanvasGroup>();
        rootGroup.alpha = 1f;
        rootGroup.blocksRaycasts = true;
        rootGroup.interactable = false;

        // Plain dark backdrop so the empty LoaderScene camera never shows through
        GameObject bgObj = CreateUiObject("SplashBackdrop", canvasObject.transform);
        StretchFull(bgObj.GetComponent<RectTransform>());
        Image bgImage = bgObj.AddComponent<Image>();
        bgImage.color = BackdropColor;
        bgImage.raycastTarget = true;

        // Centered content stack directly on the backdrop (no card, border, or progress bar)
        GameObject stackObj = CreateUiObject("ContentStack", canvasObject.transform);
        contentRect = stackObj.GetComponent<RectTransform>();
        StretchFull(contentRect);
        contentGroup = stackObj.AddComponent<CanvasGroup>();
        contentGroup.alpha = 1f;

        VerticalLayoutGroup layout = stackObj.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(40, 40, 40, 40);
        layout.spacing = 0f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        // Load project TMP fonts (consistent with StartupMenuTheme)
        TMP_FontAsset displayFont = Resources.Load<TMP_FontAsset>(GameConstants.DisplayFontResourcePath)
            ?? Resources.Load<TMP_FontAsset>(GameConstants.BodyFontResourcePath)
            ?? TMP_Settings.defaultFontAsset;

        TMP_FontAsset bodyFont = Resources.Load<TMP_FontAsset>(GameConstants.BodyFontResourcePath)
            ?? TMP_Settings.defaultFontAsset
            ?? displayFont;

        // 1. Slightly larger, taller Phoenix emblem with smooth procedural wing-mesh animation
        GameObject logoSlot = CreateLayoutItem("LogoSlot", stackObj.transform, 780f, 525f);
        logoGroup = logoSlot.AddComponent<CanvasGroup>();
        logoGroup.alpha = 0f;

        GameObject logoObj = CreateUiObject("PhoenixLogo", logoSlot.transform);
        StretchFull(logoObj.GetComponent<RectTransform>());

        phoenixGraphic = logoObj.AddComponent<PhoenixWingGraphic>();
        phoenixGraphic.texture = logoTexture;
        phoenixGraphic.color = Color.white;
        phoenixGraphic.raycastTarget = false;

        // Balanced spacing between emblem and company title
        CreateLayoutSpacer("SpacerAfterLogo", stackObj.transform, 24f);

        // 2. Typography lockup (preserved font family, size, tracking, and balanced spacing)
        GameObject textLockup = CreateLayoutItem("TextLockup", stackObj.transform, 1120f, 146f);
        textGroup = textLockup.AddComponent<CanvasGroup>();
        textGroup.alpha = 0f;

        VerticalLayoutGroup textLayout = textLockup.AddComponent<VerticalLayoutGroup>();
        textLayout.padding = new RectOffset(0, 0, 0, 0);
        textLayout.spacing = 16f;
        textLayout.childAlignment = TextAnchor.MiddleCenter;
        textLayout.childControlWidth = true;
        textLayout.childControlHeight = true;
        textLayout.childForceExpandWidth = false;
        textLayout.childForceExpandHeight = false;

        // Company Name
        GameObject titleObj = CreateLayoutItem("CompanyNameText", textLockup.transform, 1120f, 72f);
        TextMeshProUGUI titleText = titleObj.AddComponent<TextMeshProUGUI>();
        titleText.font = displayFont;
        titleText.text = CompanyName;
        titleText.fontSize = 62f;
        titleText.fontStyle = FontStyles.Bold;
        titleText.characterSpacing = 8f;
        titleText.alignment = TextAlignmentOptions.Center;
        titleText.textWrappingMode = TextWrappingModes.NoWrap;
        titleText.color = TitleColor;
        titleText.raycastTarget = false;

        // Clean hairline divider
        GameObject ruleObj = CreateLayoutItem("DividerLine", textLockup.transform, 220f, 3f);
        Image ruleImg = ruleObj.AddComponent<Image>();
        ruleImg.color = new Color(AccentColor.r, AccentColor.g, AccentColor.b, 0.85f);
        ruleImg.raycastTarget = false;

        // Tagline
        GameObject tagObj = CreateLayoutItem("CompanyTaglineText", textLockup.transform, 1120f, 38f);
        TextMeshProUGUI taglineText = tagObj.AddComponent<TextMeshProUGUI>();
        taglineText.font = bodyFont;
        taglineText.text = CompanyTagline;
        taglineText.fontSize = 26f;
        taglineText.characterSpacing = 2.5f;
        taglineText.alignment = TextAlignmentOptions.Center;
        taglineText.textWrappingMode = TextWrappingModes.NoWrap;
        taglineText.color = TaglineColor;
        taglineText.raycastTarget = false;
    }

    private static GameObject CreateLayoutItem(string name, Transform parent, float preferredWidth, float preferredHeight)
    {
        GameObject obj = CreateUiObject(name, parent);
        LayoutElement le = obj.AddComponent<LayoutElement>();
        le.preferredWidth = preferredWidth;
        le.preferredHeight = preferredHeight;
        le.minWidth = preferredWidth;
        le.minHeight = preferredHeight;
        return obj;
    }

    private static void CreateLayoutSpacer(string name, Transform parent, float height)
    {
        GameObject obj = CreateUiObject(name, parent);
        LayoutElement le = obj.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        le.minHeight = height;
    }

    private void StartMenuMusic()
    {
        if (menuMusicClip == null)
        {
            return;
        }

        if (menuMusicClip.loadState == AudioDataLoadState.Unloaded)
        {
            menuMusicClip.LoadAudioData();
        }

        menuMusicSource = gameObject.AddComponent<AudioSource>();
        menuMusicSource.playOnAwake = false;
        menuMusicSource.loop = true;
        menuMusicSource.spatialBlend = 0f;
        menuMusicSource.ignoreListenerPause = true;
        menuMusicSource.clip = menuMusicClip;
        menuMusicSource.volume = MenuMusicVolume;
        menuMusicSource.time = 0f;
        menuMusicSource.Play();
    }

    private static bool WasSkipPressed()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.anyKey.wasPressedThisFrame))
        {
            return true;
        }

        Mouse mouse = Mouse.current;
        if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
        {
            return true;
        }

        Gamepad pad = Gamepad.current;
        if (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame))
        {
            return true;
        }

        return false;
    }

    private static GameObject CreateUiObject(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        return obj;
    }

    private static void StretchFull(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static float EaseOutCubic(float t)
    {
        t = Mathf.Clamp01(t);
        float inv = 1f - t;
        return 1f - inv * inv * inv;
    }

    /// <summary>
    /// Subdivided RawImage that smoothly bends the outstretched phoenix wings
    /// around the rigid central body with natural feather-tip phase lag and
    /// gentle body counter-lift. Zero extra shaders or textures required.
    /// </summary>
    private sealed class PhoenixWingGraphic : RawImage
    {
        private const int GridColumns = 36;
        private const int GridRows = 10;

        // Inner body stays rigid so head, chest, tail, and orb never distort.
        private const float BodyHalfWidth = 0.14f;
        private const float FlapFrequencyRad = 2.65f; // Calm, majestic slow wingbeat
        private const float VerticalSweepRatio = 0.085f;
        private const float HorizontalPullRatio = 0.028f;
        private const float BodyLiftRatio = 0.015f;
        private const float TipPhaseLag = 0.72f;

        private float animTime;
        private float animStrength = 1f;

        public void SetAnimationTime(float timeSeconds, float strength)
        {
            animTime = timeSeconds;
            animStrength = Mathf.Clamp01(strength);
            SetVerticesDirty();
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            Texture tex = mainTexture;
            if (tex == null)
            {
                return;
            }

            Rect r = GetPixelAdjustedRect();
            float w = r.width;
            float h = r.height;
            if (w <= 0.01f || h <= 0.01f)
            {
                return;
            }

            float phase = animTime * FlapFrequencyRad;
            // Subtle upward counter-lift when the wings sweep downward
            float bodyLift = -Mathf.Sin(phase - 0.55f) * (h * BodyLiftRatio * animStrength);
            Color32 vertColor = color;

            int rowStride = GridColumns + 1;
            for (int iy = 0; iy <= GridRows; iy++)
            {
                float v = (float)iy / GridRows;
                // Keep lower tail feathers calmer than upper primary flight feathers
                float upperWeight = SmoothStep01(0.18f, 0.92f, v);
                float baseY = r.yMin + v * h;

                for (int ix = 0; ix <= GridColumns; ix++)
                {
                    float u = (float)ix / GridColumns;
                    float nx = u * 2f - 1f; // -1 left wingtip .. 0 center .. +1 right wingtip
                    float absX = Mathf.Abs(nx);
                    float wingFactor = SmoothStep01(BodyHalfWidth, 1.0f, absX);
                    float bend = wingFactor * wingFactor; // Smooth curved arc, zero kink at shoulder

                    // Travelling wave from shoulder to wingtip for fluid feather motion
                    float localWave = Mathf.Sin(phase - wingFactor * TipPhaseLag);
                    float localWaveAbs = localWave * localWave;

                    float dy = bodyLift + localWave * (h * VerticalSweepRatio * bend * upperWeight * animStrength);
                    // Gentle horizontal foreshortening at the peak of each up/down stroke
                    float dx = -Mathf.Sign(nx) * localWaveAbs * (w * HorizontalPullRatio * bend * upperWeight * animStrength);

                    float baseX = r.xMin + u * w;
                    vh.AddVert(new Vector3(baseX + dx, baseY + dy, 0f), vertColor, new Vector4(u, v, 0f, 0f));
                }
            }

            for (int iy = 0; iy < GridRows; iy++)
            {
                for (int ix = 0; ix < GridColumns; ix++)
                {
                    int i0 = iy * rowStride + ix;
                    int i1 = i0 + 1;
                    int i2 = i0 + rowStride;
                    int i3 = i2 + 1;

                    // Matches Unity RawImage winding order (BL, TL, TR) and (TR, BR, BL)
                    vh.AddTriangle(i0, i2, i3);
                    vh.AddTriangle(i3, i1, i0);
                }
            }
        }
    }
}
