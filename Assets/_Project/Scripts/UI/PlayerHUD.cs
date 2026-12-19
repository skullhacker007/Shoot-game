using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Compact tactical HUD with dirty-checked health bar (zero idle canvas rebuilds),
/// magazine/reserve ammo & reload readout, wave badge, minimap with bike locator,
/// keybind hint bar, Pause Menu (sensitivity/volume sliders), and Game Over screen
/// with manual Restart and Main Menu actions.
/// </summary>
public class PlayerHUD : MonoBehaviour
{
    private const float MinimapCardWidth = 212f;
    private const float MinimapCardHeight = 252f;
    private const float MinimapViewportSize = 188f;

    private static readonly Color PanelBgColor = new Color(0.06f, 0.08f, 0.11f, 0.78f);
    private static readonly Color DividerColor = new Color(1f, 1f, 1f, 0.16f);
    private static readonly Color BarTrackColor = new Color(0.14f, 0.17f, 0.22f, 0.92f);
    private static readonly Color HealthyBarColor = new Color(0.18f, 0.80f, 0.52f, 1f);
    private static readonly Color CautionBarColor = new Color(0.95f, 0.68f, 0.16f, 1f);
    private static readonly Color CriticalBarColor = new Color(0.92f, 0.22f, 0.20f, 1f);
    private static readonly Color MutedLabelColor = new Color(0.68f, 0.74f, 0.80f, 1f);
    private static readonly Color AccentCyanColor = new Color(0.32f, 0.78f, 0.96f, 1f);
    private static readonly Color AmmoActiveColor = new Color(0.96f, 0.79f, 0.30f, 1f);
    private static readonly Color ZombieIconColor = new Color(0.92f, 0.38f, 0.36f, 1f);
    private static readonly Color PlayerMarkerColor = new Color(0.34f, 0.92f, 1.00f, 1f);
    private static readonly string[] CompassOctants = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

    private TMP_FontAsset hudFont;
    private TMP_FontAsset displayFont;
    private TextMeshProUGUI healthText;
    private TextMeshProUGUI stanceText;
    private TextMeshProUGUI waveText;
    private TextMeshProUGUI syringeCountText;
    private TextMeshProUGUI bulletCountText;
    private TextMeshProUGUI zombieKillCountText;
    private TextMeshProUGUI reloadText;
    private TextMeshProUGUI mapCoordsText;
    private TextMeshProUGUI bikeStatusText;
    private TextMeshProUGUI gameOverSubText;
    private TextMeshProUGUI sensValueText;
    private TextMeshProUGUI volValueText;
    private TextMeshProUGUI pauseWaveText;
    private TextMeshProUGUI pauseKillsText;
    private TextMeshProUGUI pauseHealthText;
    private Slider sensSlider;
    private Slider volSlider;
    private CanvasGroup pauseCanvasGroup;
    private RectTransform pauseCardRect;
    private float pauseOpenAnim = 1f;

    private Image medicalIconImage;
    private Image bulletIconImage;
    private Image zombieIconImage;
    private Image bikeFooterIconImage;
    private RectTransform healthFillRect;
    private Image healthFillImage;
    private Image healthAccentImage;
    private Image damageFlashOverlay;
    private GameObject pausePanel;
    private GameObject gameOverPanel;
    private GameObject createdEventSystem;

    private RawImage minimapImage;
    private RectTransform minimapSurfaceRect;
    private RectTransform playerMarkerRect;
    private RectTransform bikeMarkerRect;
    private Image bikeMarkerImage;
    private Texture2D minimapTexture;

    private Sprite medicalSprite;
    private Sprite bulletSprite;
    private Sprite zombieSprite;
    private Sprite playerArrowSprite;
    private Sprite bikePinSprite;
    private Sprite bikeBadgeSprite;
    private Sprite pausePanelSprite;
    private Sprite pauseBorderSprite;
    private Sprite pausePillSprite;
    private Sprite pauseCircleSprite;
    private Sprite pausePlaySprite;
    private Sprite pauseRestartSprite;
    private Sprite pauseExitSprite;
    private Sprite pauseAimSprite;
    private Sprite pauseVolSprite;
    private Texture2D pauseVignetteTexture;

    private Health boundHealth;
    private PlayerInventory boundInventory;
    private PlayerWeapons boundWeapons;
    private HumanController boundController;
    private Transform boundPlayerTransform;
    private Camera cachedMainCamera;
    private ThirdPersonCamera cachedCamController;

    private Vector2 mapOriginXZ = Vector2.zero;
    private Vector2 mapSizeXZ = new Vector2(1024f, 1024f);
    private bool minimapBaked;
    private int lastCoordX = int.MinValue;
    private int lastCoordZ = int.MinValue;
    private int lastBikeMeters = int.MinValue;
    private int lastBikeOctant = -1;
    private int lastBikeState = -1;

    private float targetHealthRatio = 1f;
    private float displayedHealthRatio = 1f;
    private float lastAppliedFillRatio = -1f;
    private float lastHealthValue = -1f;
    private float damageFlashAlpha;
    private float statusRefreshTimer;
    private bool gameOver;
    private bool isPaused;

    public bool IsPaused => isPaused;

    private void Awake()
    {
        GameSettings.EnsureLoaded();
        hudFont = Resources.Load<TMP_FontAsset>(GameConstants.BodyFontResourcePath) ?? TMP_Settings.defaultFontAsset;
        displayFont = Resources.Load<TMP_FontAsset>(GameConstants.DisplayFontResourcePath) ?? hudFont;
        EnsureEventSystem();
        BuildUI();
    }

    private void OnDestroy()
    {
        if (isPaused)
        {
            Time.timeScale = 1f;
        }
        Unbind();
        HudSpriteFactory.DestroySprite(medicalSprite);
        HudSpriteFactory.DestroySprite(bulletSprite);
        HudSpriteFactory.DestroySprite(zombieSprite);
        HudSpriteFactory.DestroySprite(playerArrowSprite);
        HudSpriteFactory.DestroySprite(bikePinSprite);
        HudSpriteFactory.DestroySprite(bikeBadgeSprite);
        HudSpriteFactory.DestroySprite(pausePanelSprite);
        HudSpriteFactory.DestroySprite(pauseBorderSprite);
        HudSpriteFactory.DestroySprite(pausePillSprite);
        HudSpriteFactory.DestroySprite(pauseCircleSprite);
        HudSpriteFactory.DestroySprite(pausePlaySprite);
        HudSpriteFactory.DestroySprite(pauseRestartSprite);
        HudSpriteFactory.DestroySprite(pauseExitSprite);
        HudSpriteFactory.DestroySprite(pauseAimSprite);
        HudSpriteFactory.DestroySprite(pauseVolSprite);
        if (pauseVignetteTexture != null) { Destroy(pauseVignetteTexture); pauseVignetteTexture = null; }
        if (minimapTexture != null) { Destroy(minimapTexture); minimapTexture = null; }
        if (createdEventSystem != null) { Destroy(createdEventSystem); createdEventSystem = null; }
    }

    private void Update()
    {
        if (!gameOver && GameInput.PausePressed)
        {
            SetPaused(!isPaused);
        }

        float dt = Time.unscaledDeltaTime;

        if ((isPaused || gameOver) && EventSystem.current == null)
        {
            EnsureEventSystem();
        }

        if (isPaused && pauseOpenAnim < 1f)
        {
            pauseOpenAnim = Mathf.Min(1f, pauseOpenAnim + dt / 0.16f);
            float eased = 1f - Mathf.Pow(1f - pauseOpenAnim, 3f);
            if (pauseCanvasGroup != null) pauseCanvasGroup.alpha = eased;
            if (pauseCardRect != null)
            {
                float s = Mathf.Lerp(0.955f, 1f, eased);
                pauseCardRect.localScale = new Vector3(s, s, 1f);
            }
        }

        // Dirty-check fill bar so Canvas layout/mesh isn't rebuilt every idle frame.
        if (healthFillRect != null && Mathf.Abs(displayedHealthRatio - targetHealthRatio) > 0.0005f)
        {
            displayedHealthRatio = Mathf.Lerp(displayedHealthRatio, targetHealthRatio, 1f - Mathf.Exp(-12f * dt));
            if (Mathf.Abs(displayedHealthRatio - targetHealthRatio) <= 0.0005f)
            {
                displayedHealthRatio = targetHealthRatio;
            }
            if (Mathf.Abs(displayedHealthRatio - lastAppliedFillRatio) > 0.0005f)
            {
                lastAppliedFillRatio = displayedHealthRatio;
                healthFillRect.anchorMax = new Vector2(Mathf.Clamp01(displayedHealthRatio), 1f);
            }
        }

        if (damageFlashOverlay != null && damageFlashAlpha > 0f)
        {
            damageFlashAlpha = Mathf.Max(0f, damageFlashAlpha - dt * 1.8f);
            damageFlashOverlay.color = new Color(0.75f, 0.06f, 0.06f, damageFlashAlpha);
        }

        if (reloadText != null && boundWeapons != null)
        {
            bool reloading = boundWeapons.IsReloading && !isPaused && !gameOver;
            if (reloadText.gameObject.activeSelf != reloading) reloadText.gameObject.SetActive(reloading);
            if (reloading)
            {
                reloadText.text = $"RELOADING {Mathf.RoundToInt(boundWeapons.ReloadProgress * 100f)}%";
            }
        }

        UpdateLocationMinimap();

        statusRefreshTimer -= dt;
        if (statusRefreshTimer <= 0f)
        {
            statusRefreshTimer = 0.1f;
            RefreshDynamicStatus();
        }
    }

    public void Bind(GameObject player)
    {
        Unbind();
        if (player == null) return;

        boundPlayerTransform = player.transform;
        boundController = player.GetComponent<HumanController>();

        boundHealth = player.GetComponent<Health>();
        if (boundHealth != null)
        {
            lastHealthValue = boundHealth.CurrentHealth;
            boundHealth.HealthChanged += OnHealthChanged;
            boundHealth.Died += OnDied;
            OnHealthChanged(boundHealth.CurrentHealth, boundHealth.MaxHealth);
        }

        boundInventory = player.GetComponent<PlayerInventory>();
        if (boundInventory != null)
        {
            boundInventory.SyringesChanged += OnSyringesChanged;
            OnSyringesChanged(boundInventory.SyringeCount);
        }

        boundWeapons = player.GetComponent<PlayerWeapons>();
        if (boundWeapons != null)
        {
            boundWeapons.WeaponsChanged += RefreshBulletCounter;
            boundWeapons.AmmoChanged += RefreshBulletCounter;
        }
        RefreshBulletCounter();

        ZombieSpawner.KillsChanged += OnKillsChanged;
        ZombieSpawner.WaveChanged += OnWaveChanged;
        OnKillsChanged(ZombieSpawner.SessionKillCount);
        OnWaveChanged(ZombieSpawner.CurrentWave);
        RefreshDynamicStatus();
        UpdateLocationMinimap();
    }

    private void Unbind()
    {
        if (boundHealth != null)
        {
            boundHealth.HealthChanged -= OnHealthChanged;
            boundHealth.Died -= OnDied;
            boundHealth = null;
        }
        if (boundInventory != null)
        {
            boundInventory.SyringesChanged -= OnSyringesChanged;
            boundInventory = null;
        }
        if (boundWeapons != null)
        {
            boundWeapons.WeaponsChanged -= RefreshBulletCounter;
            boundWeapons.AmmoChanged -= RefreshBulletCounter;
            boundWeapons = null;
        }

        boundController = null;
        boundPlayerTransform = null;
        lastCoordX = int.MinValue;
        lastCoordZ = int.MinValue;
        lastBikeState = -1;
        ZombieSpawner.KillsChanged -= OnKillsChanged;
        ZombieSpawner.WaveChanged -= OnWaveChanged;
    }

    public void SetPaused(bool paused)
    {
        if (gameOver) return;
        isPaused = paused;
        Time.timeScale = paused ? 0f : 1f;
        if (paused)
        {
            EnsureEventSystem();
            SyncPauseState();
            pauseOpenAnim = 0f;
            if (pauseCanvasGroup != null) pauseCanvasGroup.alpha = 0f;
            if (pauseCardRect != null) pauseCardRect.localScale = new Vector3(0.955f, 0.955f, 1f);
        }
        if (pausePanel != null) pausePanel.SetActive(paused);

        if (cachedCamController == null)
        {
            Camera cam = Camera.main;
            if (cam != null) cachedCamController = cam.GetComponent<ThirdPersonCamera>();
        }
        if (cachedCamController != null) cachedCamController.BlockInput = paused;

        ThirdPersonCamera.SetCursorLocked(!paused);
        if (!paused) GameSettings.Save();
    }

    private void RestartGameplay()
    {
        Time.timeScale = 1f;
        GameSettings.Save();
        GameLoader.PrepareForSceneReload();
        SceneManager.LoadScene(GameConstants.SampleSceneName);
    }

    private void ReturnToMainMenu()
    {
        Time.timeScale = 1f;
        GameSettings.Save();
        GameLoader.PrepareForSceneReload();
        ThirdPersonCamera.SetCursorLocked(false);
        SceneManager.LoadScene(GameConstants.LoaderSceneName);
    }

    private void OnHealthChanged(float current, float max)
    {
        targetHealthRatio = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        if (lastHealthValue < 0f)
        {
            displayedHealthRatio = targetHealthRatio;
        }
        else if (current < lastHealthValue - 0.1f)
        {
            damageFlashAlpha = Mathf.Max(damageFlashAlpha, 0.28f);
        }
        lastHealthValue = current;

        int percent = Mathf.RoundToInt(targetHealthRatio * 100f);
        Color barColor = targetHealthRatio > 0.55f ? HealthyBarColor : (targetHealthRatio > 0.25f ? CautionBarColor : CriticalBarColor);

        if (healthText != null) { healthText.text = $"{percent}%"; healthText.color = barColor; }
        if (healthFillImage != null) healthFillImage.color = barColor;
        if (healthAccentImage != null) healthAccentImage.color = barColor;
        RefreshSyringeBadge();
    }

    private void OnSyringesChanged(int count) => RefreshSyringeBadge();

    private void RefreshSyringeBadge()
    {
        if (syringeCountText == null) return;
        int count = boundInventory != null ? boundInventory.SyringeCount : 0;
        syringeCountText.text = count.ToString();
        syringeCountText.color = count > 0 ? (targetHealthRatio < 0.99f ? HealthyBarColor : Color.white) : MutedLabelColor;
        if (medicalIconImage != null) medicalIconImage.color = count > 0 ? HealthyBarColor : MutedLabelColor;
    }

    private void RefreshBulletCounter()
    {
        if (bulletCountText == null) return;

        bool hasAnyGun = boundWeapons != null && boundWeapons.HasAnyFirearm;
        bool holdingGun = boundWeapons != null && boundWeapons.IsHoldingFirearm;
        int total = boundWeapons != null ? boundWeapons.CurrentBulletCount : 0;

        if (holdingGun)
        {
            bulletCountText.text = $"{boundWeapons.EquippedMagAmmo}/{boundWeapons.EquippedReserveAmmo}";
        }
        else
        {
            bulletCountText.text = total.ToString();
        }

        if (!hasAnyGun)
        {
            bulletCountText.color = MutedLabelColor;
            if (bulletIconImage != null) bulletIconImage.color = MutedLabelColor;
        }
        else if (total <= 0)
        {
            bulletCountText.color = CriticalBarColor;
            if (bulletIconImage != null) bulletIconImage.color = CriticalBarColor;
        }
        else
        {
            bulletCountText.color = holdingGun ? Color.white : MutedLabelColor;
            if (bulletIconImage != null) bulletIconImage.color = holdingGun ? AmmoActiveColor : MutedLabelColor;
        }
    }

    private void OnKillsChanged(int kills)
    {
        if (zombieKillCountText != null)
        {
            zombieKillCountText.text = kills.ToString();
            zombieKillCountText.color = kills > 0 ? Color.white : MutedLabelColor;
        }
        if (zombieIconImage != null) zombieIconImage.color = ZombieIconColor;
    }

    private void OnWaveChanged(int wave)
    {
        if (waveText != null)
        {
            waveText.text = $"WAVE {wave}";
        }
    }

    private void RefreshDynamicStatus()
    {
        if (stanceText != null && boundController != null)
        {
            string stanceLabel = boundController.CurrentStance switch
            {
                HumanController.StanceMode.Crouching => "CROUCH",
                HumanController.StanceMode.Prone => "PRONE",
                HumanController.StanceMode.Swimming => "SWIMMING",
                _ => boundController.IsSprinting && boundController.CurrentSpeed > 4.2f ? "SPRINTING" : "STANDING",
            };
            stanceText.text = stanceLabel;
            stanceText.color = boundController.CurrentStance == HumanController.StanceMode.Standing
                ? AccentCyanColor
                : new Color(0.95f, 0.82f, 0.38f, 1f);
        }
    }

    private void OnDied()
    {
        if (gameOver) return;
        gameOver = true;
        isPaused = false;
        Time.timeScale = 1f;
        if (pausePanel != null) pausePanel.SetActive(false);

        if (MotorcycleInteractable.ActiveInstance != null)
        {
            MotorcycleInteractable.ActiveInstance.ForceDismountOnDeath();
        }

        if (boundHealth != null)
        {
            PlayerControls.SetOnFootEnabled(boundHealth.gameObject, false);
            PlayerControls.SetInteractionEnabled(boundHealth.gameObject, false);
        }

        if (cachedCamController == null && Camera.main != null)
        {
            cachedCamController = Camera.main.GetComponent<ThirdPersonCamera>();
        }
        if (cachedCamController != null) cachedCamController.BlockInput = true;
        ThirdPersonCamera.SetCursorLocked(false);
        EnsureEventSystem();

        if (gameOverSubText != null)
        {
            gameOverSubText.text = $"Eliminations: {ZombieSpawner.SessionKillCount}   •   Wave Reached: {ZombieSpawner.CurrentWave}";
        }
        if (gameOverPanel != null) gameOverPanel.SetActive(true);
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
            if (existing.currentInputModule == null && existing.GetComponent<InputSystemUIInputModule>() == null)
            {
                existing.gameObject.AddComponent<InputSystemUIInputModule>();
            }
            return;
        }

        createdEventSystem = new GameObject("HudEventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        createdEventSystem.transform.SetParent(transform, false);
    }

    private void BuildUI()
    {
        GameObject canvasObj = new GameObject("PlayerHUDCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObj.transform.SetParent(transform, false);

        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;

        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject flashObj = new GameObject("DamageFlashOverlay", typeof(RectTransform), typeof(Image));
        flashObj.transform.SetParent(canvasObj.transform, false);
        StretchFull(flashObj.GetComponent<RectTransform>());
        damageFlashOverlay = flashObj.GetComponent<Image>();
        damageFlashOverlay.color = new Color(0.75f, 0.06f, 0.06f, 0f);
        damageFlashOverlay.raycastTarget = false;

        // Top-Left Vitals Card
        RectTransform vitalsCard = CreatePanel(canvasObj.transform, "VitalsCard", new Vector2(0f, 1f), new Vector2(24f, -20f), new Vector2(304f, 88f), HealthyBarColor, out healthAccentImage);

        var healthLabel = CreateText(vitalsCard, "HealthLabel", 11f, new Vector2(0f, 1f), new Vector2(16f, -9f), new Vector2(56f, 18f), TextAlignmentOptions.MidlineLeft);
        healthLabel.text = "HEALTH";
        healthLabel.characterSpacing = 3f;
        healthLabel.color = MutedLabelColor;

        stanceText = CreateText(vitalsCard, "StanceText", 11f, new Vector2(0f, 1f), new Vector2(76f, -9f), new Vector2(92f, 18f), TextAlignmentOptions.MidlineLeft);
        stanceText.text = "STANDING";
        stanceText.characterSpacing = 2.5f;
        stanceText.color = AccentCyanColor;

        waveText = CreateText(vitalsCard, "WaveText", 11f, new Vector2(1f, 1f), new Vector2(-74f, -9f), new Vector2(68f, 18f), TextAlignmentOptions.MidlineRight);
        waveText.text = "WAVE 1";
        waveText.characterSpacing = 2f;
        waveText.color = AmmoActiveColor;

        healthText = CreateText(vitalsCard, "HealthValue", 18f, new Vector2(1f, 1f), new Vector2(-12f, -6f), new Vector2(62f, 22f), TextAlignmentOptions.MidlineRight);
        healthText.text = "100%";
        healthText.color = HealthyBarColor;

        GameObject trackObj = new GameObject("HealthBarTrack", typeof(RectTransform), typeof(Image));
        trackObj.transform.SetParent(vitalsCard, false);
        RectTransform trackRect = trackObj.GetComponent<RectTransform>();
        trackRect.anchorMin = new Vector2(0f, 1f);
        trackRect.anchorMax = new Vector2(1f, 1f);
        trackRect.pivot = new Vector2(0.5f, 1f);
        trackRect.offsetMin = new Vector2(16f, -39f);
        trackRect.offsetMax = new Vector2(-12f, -32f);
        trackObj.GetComponent<Image>().color = BarTrackColor;
        trackObj.GetComponent<Image>().raycastTarget = false;

        GameObject fillObj = new GameObject("HealthBarFill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(trackObj.transform, false);
        healthFillRect = fillObj.GetComponent<RectTransform>();
        StretchFull(healthFillRect);
        healthFillImage = fillObj.GetComponent<Image>();
        healthFillImage.color = HealthyBarColor;
        healthFillImage.raycastTarget = false;

        medicalSprite = HudSpriteFactory.CreateMedicalIconSprite();
        bulletSprite = HudSpriteFactory.CreateBulletIconSprite();
        zombieSprite = HudSpriteFactory.CreateZombieIconSprite();

        CreateMetricSlot(vitalsCard, "MedicalSlot", 16f, 66f, medicalSprite, HealthyBarColor, "0", out medicalIconImage, out syringeCountText);
        CreateVerticalDivider(vitalsCard, "Divider1", 86f, -62f);
        CreateMetricSlot(vitalsCard, "BulletSlot", 94f, 118f, bulletSprite, AmmoActiveColor, "30/20", out bulletIconImage, out bulletCountText);
        CreateVerticalDivider(vitalsCard, "Divider2", 216f, -62f);
        CreateMetricSlot(vitalsCard, "ZombieSlot", 224f, 70f, zombieSprite, ZombieIconColor, "0", out zombieIconImage, out zombieKillCountText);

        // Reload indicator near center-bottom of reticle
        reloadText = CreateText(canvasObj.transform, "ReloadIndicator", 14f, new Vector2(0.5f, 0.5f), new Vector2(0f, -38f), new Vector2(200f, 24f), TextAlignmentOptions.Center);
        reloadText.color = AmmoActiveColor;
        reloadText.characterSpacing = 3f;
        reloadText.gameObject.SetActive(false);

        // Bottom Keybind Hint Strip
        GameObject hintBar = new GameObject("KeybindHintBar", typeof(RectTransform), typeof(Image));
        hintBar.transform.SetParent(canvasObj.transform, false);
        RectTransform hintRect = hintBar.GetComponent<RectTransform>();
        hintRect.anchorMin = new Vector2(0.5f, 0f);
        hintRect.anchorMax = new Vector2(0.5f, 0f);
        hintRect.pivot = new Vector2(0.5f, 0f);
        hintRect.anchoredPosition = new Vector2(0f, 14f);
        hintRect.sizeDelta = new Vector2(860f, 28f);
        Image hintBg = hintBar.GetComponent<Image>();
        hintBg.color = new Color(0.04f, 0.06f, 0.09f, 0.58f);
        hintBg.raycastTarget = false;

        var hintText = CreateText(hintRect, "HintText", 12f, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(840f, 24f), TextAlignmentOptions.Center);
        hintText.text = "[E] Interact   [TAB] Swap   [R] Reload   [F] Heal   [Z] Zoom   [C/X] Crouch/Prone   [Q] Drop   [ESC] Pause";
        hintText.color = new Color(0.84f, 0.89f, 0.94f, 0.88f);
        hintText.characterSpacing = 1.5f;

        BuildLocationMinimap(canvasObj.transform);
        BuildPauseMenu(canvasObj.transform);
        BuildGameOverPanel(canvasObj.transform);
    }

    private void SyncPauseState()
    {
        GameSettings.EnsureLoaded();
        if (sensSlider != null)
        {
            sensSlider.SetValueWithoutNotify(GameSettings.MouseSensitivity);
        }
        if (sensValueText != null)
        {
            sensValueText.text = GameSettings.MouseSensitivity.ToString("0.00");
        }
        if (volSlider != null)
        {
            volSlider.SetValueWithoutNotify(GameSettings.MasterVolume);
        }
        if (volValueText != null)
        {
            volValueText.text = $"{Mathf.RoundToInt(GameSettings.MasterVolume * 100f)}%";
        }
        if (pauseWaveText != null)
        {
            pauseWaveText.text = ZombieSpawner.CurrentWave.ToString();
        }
        if (pauseKillsText != null)
        {
            pauseKillsText.text = ZombieSpawner.SessionKillCount.ToString();
        }
        if (pauseHealthText != null)
        {
            float ratio = boundHealth != null && boundHealth.MaxHealth > 0f
                ? Mathf.Clamp01(boundHealth.CurrentHealth / boundHealth.MaxHealth)
                : targetHealthRatio;
            pauseHealthText.text = $"{Mathf.RoundToInt(ratio * 100f)}%";
            pauseHealthText.color = ratio > 0.55f ? HealthyBarColor : (ratio > 0.25f ? CautionBarColor : CriticalBarColor);
        }
    }

    private void BuildPauseMenu(Transform canvasParent)
    {
        pausePanelSprite = HudSpriteFactory.CreateRoundedRectSprite("PausePanelRounded", 128, 18f, 0f, false);
        pauseBorderSprite = HudSpriteFactory.CreateRoundedRectSprite("PausePanelBorder", 128, 18f, 1.5f, true);
        pausePillSprite = HudSpriteFactory.CreateRoundedRectSprite("PausePill", 64, 28f, 0f, false);
        pauseCircleSprite = HudSpriteFactory.CreateCircleSprite("PauseCircle", 64);
        pausePlaySprite = HudSpriteFactory.CreatePlayIconSprite();
        pauseRestartSprite = HudSpriteFactory.CreateRestartIconSprite();
        pauseExitSprite = HudSpriteFactory.CreateExitIconSprite();
        pauseAimSprite = HudSpriteFactory.CreateAimIconSprite();
        pauseVolSprite = HudSpriteFactory.CreateVolumeIconSprite();
        pauseVignetteTexture = HudSpriteFactory.BuildPauseVignetteTexture();

        Color obsidianGlass = new Color(0.047f, 0.059f, 0.078f, 0.94f);
        Color subtleTile = new Color(1f, 1f, 1f, 0.04f);
        Color hairline = new Color(1f, 1f, 1f, 0.11f);
        Color softHairline = new Color(1f, 1f, 1f, 0.065f);
        Color amber = new Color(0.94f, 0.66f, 0.19f, 1f);
        Color inkLight = new Color(0.95f, 0.96f, 0.98f, 1f);
        Color inkSecondary = new Color(0.66f, 0.71f, 0.78f, 1f);
        Color inkMuted = new Color(0.46f, 0.52f, 0.60f, 0.85f);

        // Full-screen atmospheric vignette backdrop
        pausePanel = new GameObject("PausePanel", typeof(RectTransform), typeof(RawImage), typeof(CanvasGroup));
        pausePanel.transform.SetParent(canvasParent, false);
        StretchFull(pausePanel.GetComponent<RectTransform>());
        RawImage scrim = pausePanel.GetComponent<RawImage>();
        scrim.texture = pauseVignetteTexture;
        scrim.color = Color.white;
        scrim.raycastTarget = true;
        pauseCanvasGroup = pausePanel.GetComponent<CanvasGroup>();
        pauseCanvasGroup.alpha = 1f;

        const float cardWidth = 500f;
        const float cardHeight = 560f;
        const float padX = 36f;
        const float innerWidth = cardWidth - padX * 2f;

        // Soft ambient drop shadow
        GameObject shadowObj = new GameObject("PauseCardShadow", typeof(RectTransform), typeof(Image));
        shadowObj.transform.SetParent(pausePanel.transform, false);
        RectTransform shadowRect = shadowObj.GetComponent<RectTransform>();
        shadowRect.anchorMin = new Vector2(0.5f, 0.5f);
        shadowRect.anchorMax = new Vector2(0.5f, 0.5f);
        shadowRect.pivot = new Vector2(0.5f, 0.5f);
        shadowRect.anchoredPosition = new Vector2(0f, -12f);
        shadowRect.sizeDelta = new Vector2(cardWidth + 52f, cardHeight + 52f);
        Image shadowImg = shadowObj.GetComponent<Image>();
        shadowImg.sprite = pausePanelSprite;
        shadowImg.type = Image.Type.Sliced;
        shadowImg.color = new Color(0f, 0f, 0f, 0.58f);
        shadowImg.raycastTarget = false;

        // Main glass card
        GameObject cardObj = new GameObject("PauseCard", typeof(RectTransform), typeof(Image));
        cardObj.transform.SetParent(pausePanel.transform, false);
        pauseCardRect = cardObj.GetComponent<RectTransform>();
        pauseCardRect.anchorMin = new Vector2(0.5f, 0.5f);
        pauseCardRect.anchorMax = new Vector2(0.5f, 0.5f);
        pauseCardRect.pivot = new Vector2(0.5f, 0.5f);
        pauseCardRect.anchoredPosition = Vector2.zero;
        pauseCardRect.sizeDelta = new Vector2(cardWidth, cardHeight);
        Image cardBg = cardObj.GetComponent<Image>();
        cardBg.sprite = pausePanelSprite;
        cardBg.type = Image.Type.Sliced;
        cardBg.color = obsidianGlass;
        cardBg.raycastTarget = true;

        CreateSlicedBorder(pauseCardRect, "PauseCardBorder", pauseBorderSprite, hairline);

        // Top glass specular edge highlight
        CreateHorizontalDivider(pauseCardRect, "TopHighlight", -1f, innerWidth + 16f, new Color(1f, 1f, 1f, 0.16f));

        // Left-aligned modern header: status dot + eyebrow + oversized condensed title
        GameObject dotObj = new GameObject("StatusDot", typeof(RectTransform), typeof(Image));
        dotObj.transform.SetParent(pauseCardRect, false);
        RectTransform dotRect = dotObj.GetComponent<RectTransform>();
        dotRect.anchorMin = new Vector2(0f, 1f);
        dotRect.anchorMax = new Vector2(0f, 1f);
        dotRect.pivot = new Vector2(0f, 0.5f);
        dotRect.anchoredPosition = new Vector2(padX, -35f);
        dotRect.sizeDelta = new Vector2(7f, 7f);
        Image dotImg = dotObj.GetComponent<Image>();
        dotImg.sprite = pauseCircleSprite;
        dotImg.color = amber;
        dotImg.raycastTarget = false;

        var eyebrow = CreateText(pauseCardRect, "PauseEyebrow", 11f, new Vector2(0f, 1f), new Vector2(padX + 15f, -26f), new Vector2(240f, 18f), TextAlignmentOptions.MidlineLeft);
        eyebrow.text = "SESSION PAUSED";
        eyebrow.characterSpacing = 4f;
        eyebrow.color = amber;

        var title = CreateText(pauseCardRect, "PauseTitle", 54f, new Vector2(0f, 1f), new Vector2(padX, -42f), new Vector2(300f, 60f), TextAlignmentOptions.MidlineLeft);
        if (displayFont != null) title.font = displayFont;
        title.text = "PAUSED";
        title.characterSpacing = 5f;
        title.color = inkLight;
        title.outlineWidth = 0f;

        // Right-aligned ESC keycap hint
        GameObject keycapObj = new GameObject("EscKeycap", typeof(RectTransform), typeof(Image));
        keycapObj.transform.SetParent(pauseCardRect, false);
        RectTransform keycapRect = keycapObj.GetComponent<RectTransform>();
        keycapRect.anchorMin = new Vector2(1f, 1f);
        keycapRect.anchorMax = new Vector2(1f, 1f);
        keycapRect.pivot = new Vector2(1f, 1f);
        keycapRect.anchoredPosition = new Vector2(-padX, -46f);
        keycapRect.sizeDelta = new Vector2(54f, 26f);
        Image keycapImg = keycapObj.GetComponent<Image>();
        keycapImg.sprite = pausePillSprite;
        keycapImg.type = Image.Type.Sliced;
        keycapImg.color = new Color(1f, 1f, 1f, 0.08f);
        keycapImg.raycastTarget = false;
        var keycapText = CreateText(keycapRect, "Text", 11f, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54f, 26f), TextAlignmentOptions.Center);
        keycapText.text = "ESC";
        keycapText.characterSpacing = 2f;
        keycapText.color = inkLight;
        keycapText.outlineWidth = 0f;

        var keycapHint = CreateText(pauseCardRect, "EscCaption", 10f, new Vector2(1f, 1f), new Vector2(-padX, -76f), new Vector2(72f, 14f), TextAlignmentOptions.MidlineRight);
        keycapHint.text = "RESUME";
        keycapHint.characterSpacing = 2f;
        keycapHint.color = inkMuted;
        keycapHint.outlineWidth = 0f;

        // Compact 3-tile live session stats strip
        const float statGap = 10f;
        float tileW = (innerWidth - statGap * 2f) / 3f;
        pauseWaveText = CreatePauseStatTile(pauseCardRect, "StatWave", padX, -114f, tileW, "WAVE", "1", amber, subtleTile, softHairline);
        pauseKillsText = CreatePauseStatTile(pauseCardRect, "StatKills", padX + tileW + statGap, -114f, tileW, "KILLS", "0", inkLight, subtleTile, softHairline);
        pauseHealthText = CreatePauseStatTile(pauseCardRect, "StatHealth", padX + (tileW + statGap) * 2f, -114f, tileW, "HEALTH", "100%", HealthyBarColor, subtleTile, softHairline);

        CreateHorizontalDivider(pauseCardRect, "DividerTop", -184f, innerWidth, hairline);

        // Settings section (borderless, razor-slim modern sliders)
        sensSlider = CreatePauseSettingSlider(
            pauseCardRect,
            "Mouse Sensitivity",
            pauseAimSprite,
            padX,
            -200f,
            innerWidth,
            GameSettings.MinSensitivity,
            GameSettings.MaxSensitivity,
            GameSettings.MouseSensitivity,
            amber,
            inkLight,
            inkSecondary,
            out sensValueText,
            v =>
            {
                GameSettings.MouseSensitivity = v;
                sensValueText.text = v.ToString("0.00");
            });
        sensValueText.text = GameSettings.MouseSensitivity.ToString("0.00");

        CreateHorizontalDivider(pauseCardRect, "DividerMid", -262f, innerWidth, softHairline);

        volSlider = CreatePauseSettingSlider(
            pauseCardRect,
            "Master Volume",
            pauseVolSprite,
            padX,
            -276f,
            innerWidth,
            0f,
            1f,
            GameSettings.MasterVolume,
            amber,
            inkLight,
            inkSecondary,
            out volValueText,
            v =>
            {
                GameSettings.MasterVolume = v;
                volValueText.text = $"{Mathf.RoundToInt(v * 100f)}%";
            });
        volValueText.text = $"{Mathf.RoundToInt(GameSettings.MasterVolume * 100f)}%";

        CreateHorizontalDivider(pauseCardRect, "DividerButtons", -340f, innerWidth, hairline);

        // Modern AAA typographic button hierarchy
        CreatePauseMenuButton(
            pauseCardRect,
            "ResumeBtn",
            "RESUME",
            pausePlaySprite,
            -356f,
            innerWidth,
            52f,
            new Color(0.93f, 0.95f, 0.97f, 1f),
            new Color(1f, 1f, 1f, 1f),
            new Color(0.80f, 0.84f, 0.88f, 1f),
            new Color(1f, 1f, 1f, 0.35f),
            new Color(0.05f, 0.07f, 0.10f, 1f),
            new Color(0.05f, 0.07f, 0.10f, 1f),
            () => SetPaused(false),
            rightBadge: "ESC");

        CreatePauseMenuButton(
            pauseCardRect,
            "RestartBtn",
            "RESTART MATCH",
            pauseRestartSprite,
            -420f,
            innerWidth,
            46f,
            new Color(1f, 1f, 1f, 0.06f),
            new Color(0.94f, 0.66f, 0.19f, 0.18f),
            new Color(0.94f, 0.66f, 0.19f, 0.28f),
            new Color(1f, 1f, 1f, 0.14f),
            inkLight,
            amber,
            RestartGameplay);

        CreatePauseMenuButton(
            pauseCardRect,
            "MenuBtn",
            "MAIN MENU",
            pauseExitSprite,
            -476f,
            innerWidth,
            46f,
            new Color(0.86f, 0.20f, 0.19f, 0.11f),
            new Color(0.86f, 0.20f, 0.19f, 0.28f),
            new Color(0.70f, 0.15f, 0.14f, 0.38f),
            new Color(0.95f, 0.36f, 0.33f, 0.38f),
            new Color(0.98f, 0.72f, 0.70f, 1f),
            new Color(0.95f, 0.38f, 0.34f, 1f),
            ReturnToMainMenu);

        // Minimal footer
        var footer = CreateText(pauseCardRect, "PauseFooter", 10f, new Vector2(0.5f, 1f), new Vector2(0f, -533f), new Vector2(innerWidth, 16f), TextAlignmentOptions.Center);
        footer.text = "SETTINGS SAVE AUTOMATICALLY";
        footer.characterSpacing = 3f;
        footer.color = inkMuted;
        footer.outlineWidth = 0f;

        pausePanel.SetActive(false);
    }

    private TextMeshProUGUI CreatePauseStatTile(Transform parent, string name, float xLeft, float yTop, float width, string labelStr, string initialVal, Color valueColor, Color bgColor, Color borderColor)
    {
        GameObject tileObj = new GameObject(name, typeof(RectTransform), typeof(Image));
        tileObj.transform.SetParent(parent, false);
        RectTransform tr = tileObj.GetComponent<RectTransform>();
        tr.anchorMin = new Vector2(0f, 1f);
        tr.anchorMax = new Vector2(0f, 1f);
        tr.pivot = new Vector2(0f, 1f);
        tr.anchoredPosition = new Vector2(xLeft, yTop);
        tr.sizeDelta = new Vector2(width, 54f);
        Image bg = tileObj.GetComponent<Image>();
        bg.sprite = pausePillSprite;
        bg.type = Image.Type.Sliced;
        bg.color = bgColor;
        bg.raycastTarget = false;
        CreateSlicedBorder(tr, "Border", pauseBorderSprite, borderColor);

        var label = CreateText(tr, "Label", 10f, new Vector2(0.5f, 1f), new Vector2(0f, -9f), new Vector2(width - 12f, 14f), TextAlignmentOptions.Center);
        label.text = labelStr;
        label.characterSpacing = 2.5f;
        label.color = new Color(0.58f, 0.64f, 0.72f, 1f);
        label.outlineWidth = 0f;

        var val = CreateText(tr, "Value", 20f, new Vector2(0.5f, 0f), new Vector2(0f, 7f), new Vector2(width - 12f, 26f), TextAlignmentOptions.Center);
        if (displayFont != null) val.font = displayFont;
        val.text = initialVal;
        val.characterSpacing = 1f;
        val.color = valueColor;
        val.outlineWidth = 0f;
        return val;
    }

    private Slider CreatePauseSettingSlider(
        Transform parent,
        string labelStr,
        Sprite iconSprite,
        float xLeft,
        float yTop,
        float width,
        float min,
        float max,
        float initial,
        Color fillColor,
        Color valueColor,
        Color labelColor,
        out TextMeshProUGUI valueLabel,
        System.Action<float> onChanged)
    {
        // Mini icon
        GameObject iconObj = new GameObject(labelStr + "Icon", typeof(RectTransform), typeof(Image));
        iconObj.transform.SetParent(parent, false);
        RectTransform iconR = iconObj.GetComponent<RectTransform>();
        iconR.anchorMin = new Vector2(0f, 1f);
        iconR.anchorMax = new Vector2(0f, 1f);
        iconR.pivot = new Vector2(0f, 0.5f);
        iconR.anchoredPosition = new Vector2(xLeft, yTop - 10f);
        iconR.sizeDelta = new Vector2(15f, 15f);
        Image iconImg = iconObj.GetComponent<Image>();
        iconImg.sprite = iconSprite;
        iconImg.color = fillColor;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        var label = CreateText(parent, labelStr + "Label", 12f, new Vector2(0f, 1f), new Vector2(xLeft + 24f, yTop), new Vector2(260f, 20f), TextAlignmentOptions.MidlineLeft);
        label.text = labelStr.ToUpperInvariant();
        label.characterSpacing = 2.2f;
        label.color = labelColor;
        label.outlineWidth = 0f;

        valueLabel = CreateText(parent, labelStr + "Val", 14f, new Vector2(1f, 1f), new Vector2(-xLeft, yTop), new Vector2(72f, 20f), TextAlignmentOptions.MidlineRight);
        valueLabel.color = valueColor;
        valueLabel.outlineWidth = 0f;

        // Slider root (generous 28px interactive height)
        GameObject sliderObj = new GameObject(labelStr + "Slider", typeof(RectTransform), typeof(Slider));
        sliderObj.transform.SetParent(parent, false);
        RectTransform sr = sliderObj.GetComponent<RectTransform>();
        sr.anchorMin = new Vector2(0.5f, 1f);
        sr.anchorMax = new Vector2(0.5f, 1f);
        sr.pivot = new Vector2(0.5f, 1f);
        sr.anchoredPosition = new Vector2(0f, yTop - 25f);
        sr.sizeDelta = new Vector2(width, 28f);

        // Ultra-slim 4px rounded track
        GameObject bg = new GameObject("TrackBg", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(sr, false);
        RectTransform bgR = bg.GetComponent<RectTransform>();
        bgR.anchorMin = new Vector2(0f, 0.5f);
        bgR.anchorMax = new Vector2(1f, 0.5f);
        bgR.pivot = new Vector2(0.5f, 0.5f);
        bgR.offsetMin = new Vector2(0f, -2f);
        bgR.offsetMax = new Vector2(0f, 2f);
        Image bgImg = bg.GetComponent<Image>();
        bgImg.sprite = pausePillSprite;
        bgImg.type = Image.Type.Sliced;
        bgImg.color = new Color(1f, 1f, 1f, 0.14f);
        bgImg.raycastTarget = true;

        // FillArea exactly matches the 4px track height
        GameObject fillArea = new GameObject("FillArea", typeof(RectTransform));
        fillArea.transform.SetParent(sr, false);
        RectTransform fillAreaR = fillArea.GetComponent<RectTransform>();
        fillAreaR.anchorMin = new Vector2(0f, 0.5f);
        fillAreaR.anchorMax = new Vector2(1f, 0.5f);
        fillAreaR.pivot = new Vector2(0.5f, 0.5f);
        fillAreaR.offsetMin = new Vector2(0f, -2f);
        fillAreaR.offsetMax = new Vector2(0f, 2f);

        GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(fillAreaR, false);
        RectTransform fillR = fill.GetComponent<RectTransform>();
        StretchFull(fillR);
        Image fillImg = fill.GetComponent<Image>();
        fillImg.sprite = pausePillSprite;
        fillImg.type = Image.Type.Sliced;
        fillImg.color = fillColor;
        fillImg.raycastTarget = false;

        // HandleSlideArea inset 9px each side so the 18x18 circular knob never clips
        GameObject handleArea = new GameObject("HandleSlideArea", typeof(RectTransform));
        handleArea.transform.SetParent(sr, false);
        RectTransform handleAreaR = handleArea.GetComponent<RectTransform>();
        handleAreaR.anchorMin = new Vector2(0f, 0.5f);
        handleAreaR.anchorMax = new Vector2(1f, 0.5f);
        handleAreaR.pivot = new Vector2(0.5f, 0.5f);
        handleAreaR.offsetMin = new Vector2(9f, -9f);
        handleAreaR.offsetMax = new Vector2(-9f, 9f);

        GameObject handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        handle.transform.SetParent(handleAreaR, false);
        RectTransform hR = handle.GetComponent<RectTransform>();
        hR.anchorMin = new Vector2(0f, 0f);
        hR.anchorMax = new Vector2(0f, 1f);
        hR.pivot = new Vector2(0.5f, 0.5f);
        hR.sizeDelta = new Vector2(18f, 0f);
        Image handleImg = handle.GetComponent<Image>();
        handleImg.sprite = pauseCircleSprite;
        handleImg.color = Color.white;
        handleImg.raycastTarget = true;

        GameObject handleDot = new GameObject("HandleDot", typeof(RectTransform), typeof(Image));
        handleDot.transform.SetParent(hR, false);
        RectTransform dotR = handleDot.GetComponent<RectTransform>();
        dotR.anchorMin = new Vector2(0.5f, 0.5f);
        dotR.anchorMax = new Vector2(0.5f, 0.5f);
        dotR.pivot = new Vector2(0.5f, 0.5f);
        dotR.sizeDelta = new Vector2(6f, 6f);
        Image dotImg = handleDot.GetComponent<Image>();
        dotImg.sprite = pauseCircleSprite;
        dotImg.color = new Color(0.05f, 0.07f, 0.10f, 1f);
        dotImg.raycastTarget = false;

        Slider slider = sliderObj.GetComponent<Slider>();
        slider.minValue = min;
        slider.maxValue = max;
        slider.fillRect = fillR;
        slider.handleRect = hR;
        slider.targetGraphic = handleImg;
        slider.transition = Selectable.Transition.ColorTint;
        ColorBlock cb = slider.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1f, 0.94f, 0.80f, 1f);
        cb.pressedColor = fillColor;
        cb.selectedColor = Color.white;
        cb.fadeDuration = 0.08f;
        slider.colors = cb;
        slider.SetValueWithoutNotify(initial);
        slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));
        return slider;
    }

    private void CreatePauseMenuButton(
        Transform parent,
        string name,
        string text,
        Sprite iconSprite,
        float yTop,
        float width,
        float height,
        Color normalColor,
        Color hoverColor,
        Color pressedColor,
        Color borderColor,
        Color textColor,
        Color iconColor,
        System.Action onClick,
        string rightBadge = null)
    {
        GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        btnObj.transform.SetParent(parent, false);
        RectTransform rect = btnObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, yTop);
        rect.sizeDelta = new Vector2(width, height);

        Image bg = btnObj.GetComponent<Image>();
        bg.sprite = pausePillSprite;
        bg.type = Image.Type.Sliced;
        bg.color = Color.white;

        CreateSlicedBorder(rect, "Border", pauseBorderSprite, borderColor);

        // Left-aligned vector icon
        GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconObj.transform.SetParent(rect, false);
        RectTransform iconR = iconObj.GetComponent<RectTransform>();
        iconR.anchorMin = new Vector2(0f, 0.5f);
        iconR.anchorMax = new Vector2(0f, 0.5f);
        iconR.pivot = new Vector2(0f, 0.5f);
        iconR.anchoredPosition = new Vector2(20f, 0f);
        iconR.sizeDelta = new Vector2(16f, 16f);
        Image iconImg = iconObj.GetComponent<Image>();
        iconImg.sprite = iconSprite;
        iconImg.color = iconColor;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        var label = CreateText(rect, "Label", 14f, new Vector2(0f, 0.5f), new Vector2(48f, 0f), new Vector2(width - 108f, height), TextAlignmentOptions.MidlineLeft);
        label.text = text;
        label.characterSpacing = 3.5f;
        label.color = textColor;
        label.outlineWidth = 0f;

        if (!string.IsNullOrEmpty(rightBadge))
        {
            var badge = CreateText(rect, "KeyBadge", 10f, new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(48f, 18f), TextAlignmentOptions.MidlineRight);
            badge.text = rightBadge;
            badge.characterSpacing = 2f;
            badge.color = new Color(textColor.r, textColor.g, textColor.b, 0.52f);
            badge.outlineWidth = 0f;
        }

        Button btn = btnObj.GetComponent<Button>();
        btn.targetGraphic = bg;
        btn.transition = Selectable.Transition.ColorTint;
        ColorBlock cb = btn.colors;
        cb.normalColor = normalColor;
        cb.highlightedColor = hoverColor;
        cb.pressedColor = pressedColor;
        cb.selectedColor = hoverColor;
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
        btn.onClick.AddListener(() => onClick?.Invoke());
    }

    private static void CreateSlicedBorder(Transform parent, string name, Sprite borderSprite, Color color)
    {
        GameObject borderObj = new GameObject(name, typeof(RectTransform), typeof(Image));
        borderObj.transform.SetParent(parent, false);
        StretchFull(borderObj.GetComponent<RectTransform>());
        Image borderImg = borderObj.GetComponent<Image>();
        borderImg.sprite = borderSprite;
        borderImg.type = Image.Type.Sliced;
        borderImg.color = color;
        borderImg.raycastTarget = false;
    }

    private static void CreateHorizontalDivider(Transform parent, string name, float yTop, float width, Color color)
    {
        GameObject divObj = new GameObject(name, typeof(RectTransform), typeof(Image));
        divObj.transform.SetParent(parent, false);
        RectTransform divRect = divObj.GetComponent<RectTransform>();
        divRect.anchorMin = new Vector2(0.5f, 1f);
        divRect.anchorMax = new Vector2(0.5f, 1f);
        divRect.pivot = new Vector2(0.5f, 1f);
        divRect.anchoredPosition = new Vector2(0f, yTop);
        divRect.sizeDelta = new Vector2(width, 1f);
        Image img = divObj.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
    }

    private void BuildGameOverPanel(Transform canvasParent)
    {
        gameOverPanel = new GameObject("GameOverPanel", typeof(RectTransform), typeof(Image));
        gameOverPanel.transform.SetParent(canvasParent, false);
        StretchFull(gameOverPanel.GetComponent<RectTransform>());
        gameOverPanel.GetComponent<Image>().color = new Color(0.05f, 0.02f, 0.02f, 0.80f);

        var goTitle = CreateText(gameOverPanel.transform, "GameOverTitle", 76f, new Vector2(0.5f, 0.5f), new Vector2(0f, 92f), new Vector2(900f, 100f), TextAlignmentOptions.Center);
        goTitle.text = "GAME OVER";
        goTitle.color = CriticalBarColor;

        gameOverSubText = CreateText(gameOverPanel.transform, "GameOverSub", 22f, new Vector2(0.5f, 0.5f), new Vector2(0f, 18f), new Vector2(760f, 40f), TextAlignmentOptions.Center);
        gameOverSubText.color = Color.white;

        CreateOverlayButton(gameOverPanel.transform, "GoRestartBtn", "RESTART", new Vector2(-126f, -64f), HealthyBarColor, RestartGameplay, new Vector2(228f, 52f));
        CreateOverlayButton(gameOverPanel.transform, "GoMenuBtn", "MAIN MENU", new Vector2(126f, -64f), CriticalBarColor, ReturnToMainMenu, new Vector2(228f, 52f));

        gameOverPanel.SetActive(false);
    }

    private void CreateOverlayButton(Transform parent, string name, string text, Vector2 pos, Color accent, System.Action onClick, Vector2? customSize = null)
    {
        Vector2 size = customSize ?? new Vector2(360f, 48f);
        bool centerAnchor = customSize.HasValue;
        GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        btnObj.transform.SetParent(parent, false);
        RectTransform rect = btnObj.GetComponent<RectTransform>();
        rect.anchorMin = centerAnchor ? new Vector2(0.5f, 0.5f) : new Vector2(0.5f, 1f);
        rect.anchorMax = rect.anchorMin;
        rect.pivot = new Vector2(0.5f, centerAnchor ? 0.5f : 1f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;

        Image bg = btnObj.GetComponent<Image>();
        bg.color = new Color(accent.r * 0.35f, accent.g * 0.35f, accent.b * 0.35f, 0.92f);

        GameObject bar = new GameObject("Accent", typeof(RectTransform), typeof(Image));
        bar.transform.SetParent(rect, false);
        RectTransform br = bar.GetComponent<RectTransform>();
        br.anchorMin = new Vector2(0f, 0f);
        br.anchorMax = new Vector2(0f, 1f);
        br.pivot = new Vector2(0f, 0.5f);
        br.sizeDelta = new Vector2(4f, 0f);
        bar.GetComponent<Image>().color = accent;
        bar.GetComponent<Image>().raycastTarget = false;

        var label = CreateText(rect, "Label", 18f, new Vector2(0.5f, 0.5f), Vector2.zero, size, TextAlignmentOptions.Center);
        label.text = text;
        label.characterSpacing = 4f;
        label.color = Color.white;

        Button btn = btnObj.GetComponent<Button>();
        btn.targetGraphic = bg;
        btn.onClick.AddListener(() => onClick?.Invoke());
    }

    private void CreateMetricSlot(Transform parent, string slotName, float xOffset, float width, Sprite iconSprite, Color iconColor, string initialValue, out Image iconImage, out TextMeshProUGUI countText)
    {
        GameObject slotObj = new GameObject(slotName, typeof(RectTransform));
        slotObj.transform.SetParent(parent, false);
        RectTransform slotRect = slotObj.GetComponent<RectTransform>();
        slotRect.anchorMin = new Vector2(0f, 1f);
        slotRect.anchorMax = new Vector2(0f, 1f);
        slotRect.pivot = new Vector2(0f, 0.5f);
        slotRect.anchoredPosition = new Vector2(xOffset, -62f);
        slotRect.sizeDelta = new Vector2(width, 24f);

        GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconObj.transform.SetParent(slotRect, false);
        RectTransform iconRect = iconObj.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0f, 0.5f);
        iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.anchoredPosition = Vector2.zero;
        iconRect.sizeDelta = new Vector2(18f, 18f);

        iconImage = iconObj.GetComponent<Image>();
        iconImage.sprite = iconSprite;
        iconImage.color = iconColor;
        iconImage.preserveAspect = true;
        iconImage.raycastTarget = false;

        countText = CreateText(slotRect, "Value", 15f, new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(width - 24f, 22f), TextAlignmentOptions.MidlineLeft);
        countText.text = initialValue;
        countText.color = Color.white;
    }

    private static void CreateVerticalDivider(Transform parent, string name, float xOffset, float yCenter)
    {
        GameObject divObj = new GameObject(name, typeof(RectTransform), typeof(Image));
        divObj.transform.SetParent(parent, false);
        RectTransform divRect = divObj.GetComponent<RectTransform>();
        divRect.anchorMin = new Vector2(0f, 1f);
        divRect.anchorMax = new Vector2(0f, 1f);
        divRect.pivot = new Vector2(0.5f, 0.5f);
        divRect.anchoredPosition = new Vector2(xOffset, yCenter);
        divRect.sizeDelta = new Vector2(1f, 14f);
        Image img = divObj.GetComponent<Image>();
        img.color = DividerColor;
        img.raycastTarget = false;
    }

    private static RectTransform CreatePanel(Transform parent, string objectName, Vector2 anchor, Vector2 anchoredPosition, Vector2 size, Color accentColor, out Image accentImage, bool accentOnRight = false)
    {
        GameObject panelObj = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        panelObj.transform.SetParent(parent, false);
        RectTransform rect = panelObj.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
        Image bg = panelObj.GetComponent<Image>();
        bg.color = PanelBgColor;
        bg.raycastTarget = false;

        GameObject accentObj = new GameObject("AccentBar", typeof(RectTransform), typeof(Image));
        accentObj.transform.SetParent(panelObj.transform, false);
        RectTransform accentRect = accentObj.GetComponent<RectTransform>();
        float edgeX = accentOnRight ? 1f : 0f;
        accentRect.anchorMin = new Vector2(edgeX, 0f);
        accentRect.anchorMax = new Vector2(edgeX, 1f);
        accentRect.pivot = new Vector2(edgeX, 0.5f);
        accentRect.sizeDelta = new Vector2(4f, 0f);
        accentImage = accentObj.GetComponent<Image>();
        accentImage.color = accentColor;
        accentImage.raycastTarget = false;
        return rect;
    }

    private static void StretchFull(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private TextMeshProUGUI CreateText(Transform parent, string objectName, float fontSize, Vector2 anchor, Vector2 position, Vector2 size, TextAlignmentOptions alignment)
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
        if (hudFont != null) text.font = hudFont;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.outlineWidth = 0.06f;
        text.outlineColor = new Color(0f, 0f, 0f, 0.72f);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private void BuildLocationMinimap(Transform canvasParent)
    {
        RectTransform mapCard = CreatePanel(canvasParent, "LocationMapCard", new Vector2(1f, 1f), new Vector2(-24f, -20f), new Vector2(MinimapCardWidth, MinimapCardHeight), AccentCyanColor, out _, accentOnRight: true);

        var titleLabel = CreateText(mapCard, "MapLabel", 11f, new Vector2(0f, 1f), new Vector2(10f, -8f), new Vector2(92f, 18f), TextAlignmentOptions.MidlineLeft);
        titleLabel.text = "LOCATION";
        titleLabel.characterSpacing = 3f;
        titleLabel.color = MutedLabelColor;

        mapCoordsText = CreateText(mapCard, "MapCoords", 11f, new Vector2(1f, 1f), new Vector2(-14f, -8f), new Vector2(92f, 18f), TextAlignmentOptions.MidlineRight);
        mapCoordsText.text = "--, --";
        mapCoordsText.color = AccentCyanColor;

        GameObject frameObj = new GameObject("MapFrame", typeof(RectTransform), typeof(Image));
        frameObj.transform.SetParent(mapCard, false);
        RectTransform frameRect = frameObj.GetComponent<RectTransform>();
        frameRect.anchorMin = new Vector2(0f, 1f);
        frameRect.anchorMax = new Vector2(0f, 1f);
        frameRect.pivot = new Vector2(0f, 1f);
        frameRect.anchoredPosition = new Vector2(10f, -28f);
        frameRect.sizeDelta = new Vector2(MinimapViewportSize, MinimapViewportSize);
        frameObj.GetComponent<Image>().color = DividerColor;
        frameObj.GetComponent<Image>().raycastTarget = false;

        GameObject surfaceObj = new GameObject("MapSurface", typeof(RectTransform), typeof(RectMask2D));
        surfaceObj.transform.SetParent(frameRect, false);
        minimapSurfaceRect = surfaceObj.GetComponent<RectTransform>();
        minimapSurfaceRect.anchorMin = Vector2.zero;
        minimapSurfaceRect.anchorMax = Vector2.one;
        minimapSurfaceRect.offsetMin = new Vector2(1f, 1f);
        minimapSurfaceRect.offsetMax = new Vector2(-1f, -1f);

        GameObject rawObj = new GameObject("MapTerrainImage", typeof(RectTransform), typeof(RawImage));
        rawObj.transform.SetParent(minimapSurfaceRect, false);
        StretchFull(rawObj.GetComponent<RectTransform>());
        minimapTexture = HudSpriteFactory.BuildPlaceholderMapTexture();
        minimapImage = rawObj.GetComponent<RawImage>();
        minimapImage.texture = minimapTexture;
        minimapImage.raycastTarget = false;

        bikePinSprite = HudSpriteFactory.CreateBikeStarSprite();
        GameObject bikeMarkerObj = new GameObject("BikeMarker", typeof(RectTransform), typeof(Image));
        bikeMarkerObj.transform.SetParent(minimapSurfaceRect, false);
        bikeMarkerRect = bikeMarkerObj.GetComponent<RectTransform>();
        bikeMarkerRect.sizeDelta = new Vector2(13f, 13f);
        bikeMarkerImage = bikeMarkerObj.GetComponent<Image>();
        bikeMarkerImage.sprite = bikePinSprite;
        bikeMarkerImage.color = AmmoActiveColor;
        bikeMarkerImage.preserveAspect = true;
        bikeMarkerImage.raycastTarget = false;
        bikeMarkerObj.SetActive(false);

        playerArrowSprite = HudSpriteFactory.CreatePlayerArrowSprite();
        GameObject playerMarkerObj = new GameObject("PlayerMarker", typeof(RectTransform), typeof(Image));
        playerMarkerObj.transform.SetParent(minimapSurfaceRect, false);
        playerMarkerRect = playerMarkerObj.GetComponent<RectTransform>();
        playerMarkerRect.sizeDelta = new Vector2(18f, 18f);
        Image playerMarkerImg = playerMarkerObj.GetComponent<Image>();
        playerMarkerImg.sprite = playerArrowSprite;
        playerMarkerImg.color = PlayerMarkerColor;
        playerMarkerImg.preserveAspect = true;
        playerMarkerImg.raycastTarget = false;

        GameObject northBgObj = new GameObject("NorthBadge", typeof(RectTransform), typeof(Image));
        northBgObj.transform.SetParent(minimapSurfaceRect, false);
        RectTransform northBgRect = northBgObj.GetComponent<RectTransform>();
        northBgRect.anchorMin = new Vector2(0.5f, 1f);
        northBgRect.anchorMax = new Vector2(0.5f, 1f);
        northBgRect.pivot = new Vector2(0.5f, 1f);
        northBgRect.anchoredPosition = new Vector2(0f, -2f);
        northBgRect.sizeDelta = new Vector2(18f, 14f);
        northBgObj.GetComponent<Image>().color = new Color(0.05f, 0.07f, 0.10f, 0.78f);
        northBgObj.GetComponent<Image>().raycastTarget = false;
        var northText = CreateText(northBgRect, "NText", 10f, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 14f), TextAlignmentOptions.Center);
        northText.text = "N";
        northText.color = AccentCyanColor;

        bikeBadgeSprite = HudSpriteFactory.CreateBikeBadgeSprite();
        GameObject bikeIconObj = new GameObject("BikeFooterIcon", typeof(RectTransform), typeof(Image));
        bikeIconObj.transform.SetParent(mapCard, false);
        RectTransform bikeIconRect = bikeIconObj.GetComponent<RectTransform>();
        bikeIconRect.anchorMin = new Vector2(0f, 1f);
        bikeIconRect.anchorMax = new Vector2(0f, 1f);
        bikeIconRect.pivot = new Vector2(0f, 0.5f);
        bikeIconRect.anchoredPosition = new Vector2(10f, -234f);
        bikeIconRect.sizeDelta = new Vector2(18f, 18f);
        bikeFooterIconImage = bikeIconObj.GetComponent<Image>();
        bikeFooterIconImage.sprite = bikeBadgeSprite;
        bikeFooterIconImage.color = MutedLabelColor;
        bikeFooterIconImage.preserveAspect = true;
        bikeFooterIconImage.raycastTarget = false;

        bikeStatusText = CreateText(mapCard, "BikeStatusText", 13f, new Vector2(0f, 1f), new Vector2(34f, -225f), new Vector2(MinimapCardWidth - 48f, 18f), TextAlignmentOptions.MidlineLeft);
        bikeStatusText.text = "BIKE  SCANNING";
        bikeStatusText.color = MutedLabelColor;
    }

    private void UpdateLocationMinimap()
    {
        if (minimapSurfaceRect == null || playerMarkerRect == null) return;

        if (!minimapBaked && FloodedGroundsBackground.IsEnvironmentReady && FloodedGroundsBackground.TryGetTerrainBounds(out Vector3 tOrigin, out Vector3 tSize))
        {
            mapOriginXZ = new Vector2(tOrigin.x, tOrigin.z);
            mapSizeXZ = new Vector2(Mathf.Max(1f, tSize.x), Mathf.Max(1f, tSize.z));
            Texture2D baked = HudSpriteFactory.BakeTerrainMapTexture();
            if (baked != null)
            {
                Texture2D prev = minimapTexture;
                minimapTexture = baked;
                if (minimapImage != null) minimapImage.texture = minimapTexture;
                if (prev != null) Destroy(prev);
            }
            minimapBaked = true;
        }

        if (boundPlayerTransform == null) return;

        Vector3 playerPos = boundPlayerTransform.position;
        playerMarkerRect.anchoredPosition = WorldToMapLocal(playerPos);

        MotorcycleInteractable bike = MotorcycleInteractable.ActiveInstance;
        bool ridingBike = bike != null && bike.IsOccupied;

        float headingYaw;
        if (ridingBike)
        {
            headingYaw = bike.transform.eulerAngles.y;
        }
        else
        {
            if (cachedMainCamera == null || !cachedMainCamera.isActiveAndEnabled) cachedMainCamera = Camera.main;
            Vector3 fwd = cachedMainCamera != null ? cachedMainCamera.transform.forward : boundPlayerTransform.forward;
            fwd.y = 0f;
            headingYaw = fwd.sqrMagnitude > 0.0001f ? Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg : boundPlayerTransform.eulerAngles.y;
        }
        playerMarkerRect.localRotation = Quaternion.Euler(0f, 0f, -headingYaw);

        int ix = Mathf.RoundToInt(playerPos.x);
        int iz = Mathf.RoundToInt(playerPos.z);
        if (ix != lastCoordX || iz != lastCoordZ)
        {
            lastCoordX = ix; lastCoordZ = iz;
            if (mapCoordsText != null) mapCoordsText.text = $"{ix}, {iz}";
        }

        if (bike == null)
        {
            if (bikeMarkerRect != null && bikeMarkerRect.gameObject.activeSelf) bikeMarkerRect.gameObject.SetActive(false);
            if (lastBikeState != 0)
            {
                lastBikeState = 0;
                if (bikeFooterIconImage != null) bikeFooterIconImage.color = MutedLabelColor;
                if (bikeStatusText != null) { bikeStatusText.text = "BIKE  SCANNING"; bikeStatusText.color = MutedLabelColor; }
            }
            return;
        }

        if (ridingBike)
        {
            if (bikeMarkerRect != null && bikeMarkerRect.gameObject.activeSelf) bikeMarkerRect.gameObject.SetActive(false);
            if (lastBikeState != 2)
            {
                lastBikeState = 2;
                if (bikeFooterIconImage != null) bikeFooterIconImage.color = HealthyBarColor;
                if (bikeStatusText != null) { bikeStatusText.text = "ON BIKE"; bikeStatusText.color = HealthyBarColor; }
            }
            return;
        }

        Vector3 bikePos = bike.transform.position;
        if (bikeMarkerRect != null)
        {
            if (!bikeMarkerRect.gameObject.activeSelf) bikeMarkerRect.gameObject.SetActive(true);
            bikeMarkerRect.anchoredPosition = WorldToMapLocal(bikePos);
        }

        Vector2 deltaXZ = new Vector2(bikePos.x - playerPos.x, bikePos.z - playerPos.z);
        int meters = Mathf.RoundToInt(deltaXZ.magnitude);
        int octant = GetCompassOctantIndex(deltaXZ);
        if (lastBikeState != 1 || meters != lastBikeMeters || octant != lastBikeOctant)
        {
            lastBikeState = 1; lastBikeMeters = meters; lastBikeOctant = octant;
            if (bikeFooterIconImage != null) bikeFooterIconImage.color = AmmoActiveColor;
            if (bikeStatusText != null) { bikeStatusText.text = $"BIKE  {meters}m {CompassOctants[octant]}"; bikeStatusText.color = Color.white; }
        }
    }

    private Vector2 WorldToMapLocal(Vector3 worldPos)
    {
        float u = Mathf.Clamp01((worldPos.x - mapOriginXZ.x) / mapSizeXZ.x);
        float v = Mathf.Clamp01((worldPos.z - mapOriginXZ.y) / mapSizeXZ.y);
        Rect rect = minimapSurfaceRect.rect;
        float w = rect.width > 1f ? rect.width : (MinimapViewportSize - 2f);
        float h = rect.height > 1f ? rect.height : (MinimapViewportSize - 2f);
        return new Vector2((u - 0.5f) * w, (v - 0.5f) * h);
    }

    private static int GetCompassOctantIndex(Vector2 deltaXZ)
    {
        if (deltaXZ.sqrMagnitude < 0.01f) return 0;
        float angle = Mathf.Atan2(deltaXZ.x, deltaXZ.y) * Mathf.Rad2Deg;
        if (angle < 0f) angle += 360f;
        return Mathf.RoundToInt(angle / 45f) % 8;
    }
}
