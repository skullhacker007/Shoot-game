using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Runtime-built compact tactical HUD: top-left card containing health %, stance, health bar,
/// and three icon-based counters (Medical | Bullet | Zombie), top-right location minimap showing
/// player position and rideable bike locator, plus damage vignette and game-over overlay.
/// </summary>
public class PlayerHUD : MonoBehaviour
{
    private const string CleanFontResourcePath = "Fonts & Materials/Roboto-Bold SDF";
    private const float MinimapCardWidth = 212f;
    private const float MinimapCardHeight = 252f;
    private const float MinimapViewportSize = 188f;
    private const int MinimapTextureResolution = 256;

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

    [SerializeField] private float gameOverRestartDelay = 3f;

    private TMP_FontAsset hudFont;
    private TextMeshProUGUI healthText;
    private TextMeshProUGUI stanceText;
    private TextMeshProUGUI syringeCountText;
    private TextMeshProUGUI bulletCountText;
    private TextMeshProUGUI zombieKillCountText;
    private TextMeshProUGUI mapCoordsText;
    private TextMeshProUGUI bikeStatusText;
    private TextMeshProUGUI gameOverSubText;

    private UnityEngine.UI.Image medicalIconImage;
    private UnityEngine.UI.Image bulletIconImage;
    private UnityEngine.UI.Image zombieIconImage;
    private UnityEngine.UI.Image bikeFooterIconImage;
    private RectTransform healthFillRect;
    private UnityEngine.UI.Image healthFillImage;
    private UnityEngine.UI.Image healthAccentImage;
    private UnityEngine.UI.Image damageFlashOverlay;
    private GameObject gameOverPanel;

    private RawImage minimapImage;
    private RectTransform minimapSurfaceRect;
    private RectTransform playerMarkerRect;
    private RectTransform bikeMarkerRect;
    private UnityEngine.UI.Image bikeMarkerImage;
    private Texture2D minimapTexture;

    private Sprite medicalSprite;
    private Sprite bulletSprite;
    private Sprite zombieSprite;
    private Sprite playerArrowSprite;
    private Sprite bikePinSprite;
    private Sprite bikeBadgeSprite;

    private Health boundHealth;
    private PlayerInventory boundInventory;
    private PlayerWeapons boundWeapons;
    private HumanController boundController;
    private Transform boundPlayerTransform;
    private Camera cachedMainCamera;

    private Vector2 mapOriginXZ = Vector2.zero;
    private Vector2 mapSizeXZ = new Vector2(1024f, 1024f);
    private bool minimapBaked;
    private int lastCoordX = int.MinValue;
    private int lastCoordZ = int.MinValue;
    private int lastBikeMeters = int.MinValue;
    private int lastBikeOctant = -1;
    private int lastBikeState = -1; // 0 = missing, 1 = parked, 2 = occupied

    private float targetHealthRatio = 1f;
    private float displayedHealthRatio = 1f;
    private float lastHealthValue = -1f;
    private float damageFlashAlpha;
    private float statusRefreshTimer;
    private bool gameOver;

    private void Awake()
    {
        hudFont = Resources.Load<TMP_FontAsset>(CleanFontResourcePath);
        if (hudFont == null)
        {
            hudFont = TMP_Settings.defaultFontAsset;
        }

        BuildUI();
    }

    private void OnDestroy()
    {
        Unbind();
        DestroyGeneratedSprite(medicalSprite);
        DestroyGeneratedSprite(bulletSprite);
        DestroyGeneratedSprite(zombieSprite);
        DestroyGeneratedSprite(playerArrowSprite);
        DestroyGeneratedSprite(bikePinSprite);
        DestroyGeneratedSprite(bikeBadgeSprite);
        if (minimapTexture != null)
        {
            Destroy(minimapTexture);
            minimapTexture = null;
        }
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (healthFillRect != null)
        {
            displayedHealthRatio = Mathf.Lerp(displayedHealthRatio, targetHealthRatio, 1f - Mathf.Exp(-12f * dt));
            healthFillRect.anchorMax = new Vector2(Mathf.Clamp01(displayedHealthRatio), 1f);
        }

        if (damageFlashOverlay != null && damageFlashAlpha > 0f)
        {
            damageFlashAlpha = Mathf.Max(0f, damageFlashAlpha - dt * 1.8f);
            damageFlashOverlay.color = new Color(0.75f, 0.06f, 0.06f, damageFlashAlpha);
        }

        UpdateLocationMinimap();

        statusRefreshTimer -= dt;
        if (statusRefreshTimer <= 0f)
        {
            statusRefreshTimer = 0.1f;
            RefreshDynamicStatus();
        }
    }

    /// <summary>Connects the HUD to the player's health, inventory, weapons, and movement stance.</summary>
    public void Bind(GameObject player)
    {
        Unbind();
        if (player == null)
        {
            return;
        }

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
        OnKillsChanged(ZombieSpawner.SessionKillCount);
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
        Color barColor = GetHealthColor(targetHealthRatio);

        if (healthText != null)
        {
            healthText.text = $"{percent}%";
            healthText.color = barColor;
        }
        if (healthFillImage != null)
        {
            healthFillImage.color = barColor;
        }
        if (healthAccentImage != null)
        {
            healthAccentImage.color = barColor;
        }

        RefreshSyringeBadge();
    }

    private void OnSyringesChanged(int count)
    {
        RefreshSyringeBadge();
    }

    private void RefreshSyringeBadge()
    {
        if (syringeCountText == null)
        {
            return;
        }

        int count = boundInventory != null ? boundInventory.SyringeCount : 0;
        bool lowHp = targetHealthRatio < 0.99f;
        syringeCountText.text = count.ToString();

        Color valueColor = count > 0
            ? (lowHp ? HealthyBarColor : Color.white)
            : MutedLabelColor;
        syringeCountText.color = valueColor;

        if (medicalIconImage != null)
        {
            medicalIconImage.color = count > 0 ? HealthyBarColor : MutedLabelColor;
        }
    }

    private void RefreshBulletCounter()
    {
        if (bulletCountText == null)
        {
            return;
        }

        int bullets = boundWeapons != null ? boundWeapons.CurrentBulletCount : 0;
        bool hasAnyGun = boundWeapons != null && boundWeapons.HasAnyFirearm;
        bool holdingGun = boundWeapons != null && boundWeapons.IsHoldingFirearm;

        bulletCountText.text = bullets.ToString();

        if (!hasAnyGun)
        {
            bulletCountText.color = MutedLabelColor;
            if (bulletIconImage != null) bulletIconImage.color = MutedLabelColor;
        }
        else if (bullets <= 0)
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

        if (zombieIconImage != null)
        {
            zombieIconImage.color = ZombieIconColor;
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

    private static Color GetHealthColor(float ratio)
    {
        if (ratio > 0.55f)
        {
            return HealthyBarColor;
        }
        if (ratio > 0.25f)
        {
            return CautionBarColor;
        }
        return CriticalBarColor;
    }

    private void OnDied()
    {
        if (gameOver)
        {
            return;
        }

        gameOver = true;
        if (gameOverSubText != null)
        {
            gameOverSubText.text = $"Eliminations: {ZombieSpawner.SessionKillCount}   •   Restarting...";
        }
        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
        }

        if (boundHealth != null)
        {
            PlayerControls.SetOnFootEnabled(boundHealth.gameObject, false);
            PlayerControls.SetInteractionEnabled(boundHealth.gameObject, false);
        }

        StartCoroutine(RestartAfterDelay());
    }

    private IEnumerator RestartAfterDelay()
    {
        yield return new WaitForSeconds(gameOverRestartDelay);
        GameLoader.PrepareForSceneReload();
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void BuildUI()
    {
        GameObject canvasObj = new GameObject("PlayerHUDCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasObj.transform.SetParent(transform, false);

        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;

        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Subtle red edge flash overlay when taking damage.
        GameObject flashObj = new GameObject("DamageFlashOverlay", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        flashObj.transform.SetParent(canvasObj.transform, false);
        RectTransform flashRect = flashObj.GetComponent<RectTransform>();
        flashRect.anchorMin = Vector2.zero;
        flashRect.anchorMax = Vector2.one;
        flashRect.offsetMin = Vector2.zero;
        flashRect.offsetMax = Vector2.zero;
        damageFlashOverlay = flashObj.GetComponent<UnityEngine.UI.Image>();
        damageFlashOverlay.color = new Color(0.75f, 0.06f, 0.06f, 0f);
        damageFlashOverlay.raycastTarget = false;

        // Top-Left: Unified Compact Vitals, Stance & Icon Counters Card
        RectTransform vitalsCard = CreatePanel(canvasObj.transform, "VitalsCard", new Vector2(0f, 1f), new Vector2(24f, -20f), new Vector2(276f, 84f), HealthyBarColor, out healthAccentImage);

        TextMeshProUGUI healthLabel = CreateText(vitalsCard, "HealthLabel", 12f, new Vector2(0f, 1f), new Vector2(16f, -10f), new Vector2(64f, 18f), TextAlignmentOptions.MidlineLeft);
        healthLabel.text = "HEALTH";
        healthLabel.characterSpacing = 4f;
        healthLabel.color = MutedLabelColor;

        stanceText = CreateText(vitalsCard, "StanceText", 11f, new Vector2(0f, 1f), new Vector2(82f, -10f), new Vector2(100f, 18f), TextAlignmentOptions.MidlineLeft);
        stanceText.text = "STANDING";
        stanceText.characterSpacing = 3f;
        stanceText.color = AccentCyanColor;

        healthText = CreateText(vitalsCard, "HealthValue", 18f, new Vector2(1f, 1f), new Vector2(-12f, -7f), new Vector2(68f, 22f), TextAlignmentOptions.MidlineRight);
        healthText.text = "100%";
        healthText.color = HealthyBarColor;

        // Slim health progress bar track & smooth animated fill
        GameObject trackObj = new GameObject("HealthBarTrack", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        trackObj.transform.SetParent(vitalsCard, false);
        RectTransform trackRect = trackObj.GetComponent<RectTransform>();
        trackRect.anchorMin = new Vector2(0f, 1f);
        trackRect.anchorMax = new Vector2(1f, 1f);
        trackRect.pivot = new Vector2(0.5f, 1f);
        trackRect.offsetMin = new Vector2(16f, -39f);
        trackRect.offsetMax = new Vector2(-12f, -32f);
        UnityEngine.UI.Image trackImage = trackObj.GetComponent<UnityEngine.UI.Image>();
        trackImage.color = BarTrackColor;
        trackImage.raycastTarget = false;

        GameObject fillObj = new GameObject("HealthBarFill", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        fillObj.transform.SetParent(trackObj.transform, false);
        healthFillRect = fillObj.GetComponent<RectTransform>();
        healthFillRect.anchorMin = Vector2.zero;
        healthFillRect.anchorMax = Vector2.one;
        healthFillRect.offsetMin = Vector2.zero;
        healthFillRect.offsetMax = Vector2.zero;
        healthFillImage = fillObj.GetComponent<UnityEngine.UI.Image>();
        healthFillImage.color = HealthyBarColor;
        healthFillImage.raycastTarget = false;

        // Bottom row below health bar: Medical Icon | Bullet Icon | Zombie Icon
        medicalSprite = CreateMedicalIconSprite();
        bulletSprite = CreateBulletIconSprite();
        zombieSprite = CreateZombieIconSprite();

        CreateMetricSlot(vitalsCard, "MedicalSlot", 16f, 74f, medicalSprite, HealthyBarColor, "0", out medicalIconImage, out syringeCountText);
        CreateVerticalDivider(vitalsCard, "Divider1", 96f, -60f);
        CreateMetricSlot(vitalsCard, "BulletSlot", 103f, 76f, bulletSprite, AmmoActiveColor, "50", out bulletIconImage, out bulletCountText);
        CreateVerticalDivider(vitalsCard, "Divider2", 185f, -60f);
        CreateMetricSlot(vitalsCard, "ZombieSlot", 192f, 72f, zombieSprite, ZombieIconColor, "0", out zombieIconImage, out zombieKillCountText);

        // Top-Right: Compact Map Location & Bike Locator Card
        BuildLocationMinimap(canvasObj.transform);

        // Centered Game Over Overlay
        gameOverPanel = new GameObject("GameOverPanel", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        gameOverPanel.transform.SetParent(canvasObj.transform, false);
        RectTransform goRect = gameOverPanel.GetComponent<RectTransform>();
        goRect.anchorMin = Vector2.zero;
        goRect.anchorMax = Vector2.one;
        goRect.offsetMin = Vector2.zero;
        goRect.offsetMax = Vector2.zero;
        UnityEngine.UI.Image goBg = gameOverPanel.GetComponent<UnityEngine.UI.Image>();
        goBg.color = new Color(0.05f, 0.02f, 0.02f, 0.74f);
        goBg.raycastTarget = false;

        TextMeshProUGUI goTitle = CreateText(gameOverPanel.transform, "GameOverTitle", 76f, new Vector2(0.5f, 0.5f), new Vector2(0f, 24f), new Vector2(900f, 100f), TextAlignmentOptions.Center);
        goTitle.text = "GAME OVER";
        goTitle.color = CriticalBarColor;

        gameOverSubText = CreateText(gameOverPanel.transform, "GameOverSub", 20f, new Vector2(0.5f, 0.5f), new Vector2(0f, -42f), new Vector2(720f, 40f), TextAlignmentOptions.Center);
        gameOverSubText.text = "Restarting...";
        gameOverSubText.color = Color.white;

        gameOverPanel.SetActive(false);
    }

    private void CreateMetricSlot(
        Transform parent,
        string slotName,
        float xOffset,
        float width,
        Sprite iconSprite,
        Color iconColor,
        string initialValue,
        out UnityEngine.UI.Image iconImage,
        out TextMeshProUGUI countText)
    {
        GameObject slotObj = new GameObject(slotName, typeof(RectTransform));
        slotObj.transform.SetParent(parent, false);
        RectTransform slotRect = slotObj.GetComponent<RectTransform>();
        slotRect.anchorMin = new Vector2(0f, 1f);
        slotRect.anchorMax = new Vector2(0f, 1f);
        slotRect.pivot = new Vector2(0f, 0.5f);
        slotRect.anchoredPosition = new Vector2(xOffset, -60f);
        slotRect.sizeDelta = new Vector2(width, 24f);

        GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        iconObj.transform.SetParent(slotRect, false);
        RectTransform iconRect = iconObj.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0f, 0.5f);
        iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.anchoredPosition = Vector2.zero;
        iconRect.sizeDelta = new Vector2(18f, 18f);

        iconImage = iconObj.GetComponent<UnityEngine.UI.Image>();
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
        GameObject divObj = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
        divObj.transform.SetParent(parent, false);
        RectTransform divRect = divObj.GetComponent<RectTransform>();
        divRect.anchorMin = new Vector2(0f, 1f);
        divRect.anchorMax = new Vector2(0f, 1f);
        divRect.pivot = new Vector2(0.5f, 0.5f);
        divRect.anchoredPosition = new Vector2(xOffset, yCenter);
        divRect.sizeDelta = new Vector2(1f, 14f);

        UnityEngine.UI.Image img = divObj.GetComponent<UnityEngine.UI.Image>();
        img.color = DividerColor;
        img.raycastTarget = false;
    }

    private static RectTransform CreatePanel(
        Transform parent,
        string objectName,
        Vector2 anchor,
        Vector2 anchoredPosition,
        Vector2 size,
        Color accentColor,
        out UnityEngine.UI.Image accentImage,
        bool accentOnRight = false)
    {
        GameObject panelObj = new GameObject(objectName, typeof(RectTransform), typeof(UnityEngine.UI.Image));
        panelObj.transform.SetParent(parent, false);

        RectTransform rect = panelObj.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;

        UnityEngine.UI.Image bg = panelObj.GetComponent<UnityEngine.UI.Image>();
        bg.color = PanelBgColor;
        bg.raycastTarget = false;

        GameObject accentObj = new GameObject("AccentBar", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        accentObj.transform.SetParent(panelObj.transform, false);
        RectTransform accentRect = accentObj.GetComponent<RectTransform>();
        float edgeX = accentOnRight ? 1f : 0f;
        accentRect.anchorMin = new Vector2(edgeX, 0f);
        accentRect.anchorMax = new Vector2(edgeX, 1f);
        accentRect.pivot = new Vector2(edgeX, 0.5f);
        accentRect.anchoredPosition = Vector2.zero;
        accentRect.sizeDelta = new Vector2(4f, 0f);

        accentImage = accentObj.GetComponent<UnityEngine.UI.Image>();
        accentImage.color = accentColor;
        accentImage.raycastTarget = false;

        return rect;
    }

    private TextMeshProUGUI CreateText(
        Transform parent,
        string objectName,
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
        if (hudFont != null)
        {
            text.font = hudFont;
        }
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.fontStyle = FontStyles.Normal;
        text.outlineWidth = 0.06f;
        text.outlineColor = new Color(0f, 0f, 0f, 0.72f);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static Sprite CreateMedicalIconSprite()
    {
        const int size = 64;
        return BuildIconSprite("MedicalIcon", size, (x, y) =>
        {
            float dVert = SignedBox(x, y, 0.22f, 0.68f, 0.06f);
            float dHoriz = SignedBox(x, y, 0.68f, 0.22f, 0.06f);
            return Mathf.Min(dVert, dHoriz);
        });
    }

    private static Sprite CreateBulletIconSprite()
    {
        const int size = 64;
        return BuildIconSprite("BulletIcon", size, (x, y) =>
        {
            float ax = Mathf.Abs(x);
            float d = 1f;

            // Pointed ogive tip (y: 0.14 .. 0.76)
            if (y >= 0.12f && y <= 0.78f)
            {
                float t = Mathf.Clamp01((y - 0.14f) / 0.62f);
                float halfW = 0.26f * Mathf.Pow(1f - t, 0.65f);
                float dy = Mathf.Max(0.14f - y, y - 0.76f);
                d = Mathf.Min(d, Mathf.Max(ax - halfW, dy));
            }

            // Main brass casing (y: -0.50 .. 0.10)
            float casing = SignedBox(x, y + 0.20f, 0.26f, 0.30f, 0.03f);
            d = Mathf.Min(d, casing);

            // Base rim below extractor groove (y: -0.74 .. -0.58)
            float rim = SignedBox(x, y + 0.66f, 0.30f, 0.08f, 0.03f);
            d = Mathf.Min(d, rim);

            return d;
        });
    }

    private static Sprite CreateZombieIconSprite()
    {
        const int size = 64;
        return BuildIconSprite("ZombieIcon", size, (x, y) =>
        {
            // Cranium + jaw silhouette
            float cranium = Vector2.Distance(new Vector2(x, y), new Vector2(0f, 0.14f)) - 0.56f;
            float jaw = SignedBox(x, y + 0.28f, 0.35f, 0.32f, 0.08f);
            float head = Mathf.Min(cranium, jaw);

            // Hollow zombie eyes
            float leftEye = Vector2.Distance(new Vector2(x, y), new Vector2(-0.21f, 0.12f)) - 0.14f;
            float rightEye = Vector2.Distance(new Vector2(x, y), new Vector2(0.21f, 0.12f)) - 0.14f;
            head = Mathf.Max(head, -leftEye);
            head = Mathf.Max(head, -rightEye);

            // Nasal cavity
            float nose = Vector2.Distance(new Vector2(x, y * 0.75f), new Vector2(0f, -0.09f)) - 0.075f;
            head = Mathf.Max(head, -nose);

            // Gritted teeth slits along the lower jaw
            float toothSlitLeft = SignedBox(x + 0.10f, y + 0.52f, 0.025f, 0.11f, 0f);
            float toothSlitCenter = SignedBox(x, y + 0.52f, 0.025f, 0.11f, 0f);
            float toothSlitRight = SignedBox(x - 0.10f, y + 0.52f, 0.025f, 0.11f, 0f);
            head = Mathf.Max(head, -toothSlitLeft);
            head = Mathf.Max(head, -toothSlitCenter);
            head = Mathf.Max(head, -toothSlitRight);

            return head;
        });
    }

    private static float SignedBox(float x, float y, float halfW, float halfH, float radius)
    {
        float dx = Mathf.Abs(x) - (halfW - radius);
        float dy = Mathf.Abs(y) - (halfH - radius);
        float outDist = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f));
        float inDist = Mathf.Min(Mathf.Max(dx, dy), 0f);
        return outDist + inDist - radius;
    }

    private void BuildLocationMinimap(Transform canvasParent)
    {
        RectTransform mapCard = CreatePanel(
            canvasParent,
            "LocationMapCard",
            new Vector2(1f, 1f),
            new Vector2(-24f, -20f),
            new Vector2(MinimapCardWidth, MinimapCardHeight),
            AccentCyanColor,
            out _,
            accentOnRight: true);

        TextMeshProUGUI titleLabel = CreateText(mapCard, "MapLabel", 11f, new Vector2(0f, 1f), new Vector2(10f, -8f), new Vector2(92f, 18f), TextAlignmentOptions.MidlineLeft);
        titleLabel.text = "LOCATION";
        titleLabel.characterSpacing = 3f;
        titleLabel.color = MutedLabelColor;

        mapCoordsText = CreateText(mapCard, "MapCoords", 11f, new Vector2(1f, 1f), new Vector2(-14f, -8f), new Vector2(92f, 18f), TextAlignmentOptions.MidlineRight);
        mapCoordsText.text = "--, --";
        mapCoordsText.color = AccentCyanColor;

        // Crisp 1px outer frame for the 188x188 map viewport.
        GameObject frameObj = new GameObject("MapFrame", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        frameObj.transform.SetParent(mapCard, false);
        RectTransform frameRect = frameObj.GetComponent<RectTransform>();
        frameRect.anchorMin = new Vector2(0f, 1f);
        frameRect.anchorMax = new Vector2(0f, 1f);
        frameRect.pivot = new Vector2(0f, 1f);
        frameRect.anchoredPosition = new Vector2(10f, -28f);
        frameRect.sizeDelta = new Vector2(MinimapViewportSize, MinimapViewportSize);
        UnityEngine.UI.Image frameImg = frameObj.GetComponent<UnityEngine.UI.Image>();
        frameImg.color = DividerColor;
        frameImg.raycastTarget = false;

        // Inner clipped surface displaying the top-down map texture and live markers.
        GameObject surfaceObj = new GameObject("MapSurface", typeof(RectTransform), typeof(RectMask2D));
        surfaceObj.transform.SetParent(frameRect, false);
        minimapSurfaceRect = surfaceObj.GetComponent<RectTransform>();
        minimapSurfaceRect.anchorMin = Vector2.zero;
        minimapSurfaceRect.anchorMax = Vector2.one;
        minimapSurfaceRect.offsetMin = new Vector2(1f, 1f);
        minimapSurfaceRect.offsetMax = new Vector2(-1f, -1f);

        GameObject rawObj = new GameObject("MapTerrainImage", typeof(RectTransform), typeof(RawImage));
        rawObj.transform.SetParent(minimapSurfaceRect, false);
        RectTransform rawRect = rawObj.GetComponent<RectTransform>();
        rawRect.anchorMin = Vector2.zero;
        rawRect.anchorMax = Vector2.one;
        rawRect.offsetMin = Vector2.zero;
        rawRect.offsetMax = Vector2.zero;

        minimapTexture = BuildPlaceholderMapTexture();
        minimapImage = rawObj.GetComponent<RawImage>();
        minimapImage.texture = minimapTexture;
        minimapImage.color = Color.white;
        minimapImage.raycastTarget = false;

        // Small star marker showing the parked bike position on the map.
        bikePinSprite = CreateBikeStarSprite();
        GameObject bikeMarkerObj = new GameObject("BikeMarker", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        bikeMarkerObj.transform.SetParent(minimapSurfaceRect, false);
        bikeMarkerRect = bikeMarkerObj.GetComponent<RectTransform>();
        bikeMarkerRect.anchorMin = new Vector2(0.5f, 0.5f);
        bikeMarkerRect.anchorMax = new Vector2(0.5f, 0.5f);
        bikeMarkerRect.pivot = new Vector2(0.5f, 0.5f);
        bikeMarkerRect.sizeDelta = new Vector2(13f, 13f);
        bikeMarkerImage = bikeMarkerObj.GetComponent<UnityEngine.UI.Image>();
        bikeMarkerImage.sprite = bikePinSprite;
        bikeMarkerImage.color = AmmoActiveColor;
        bikeMarkerImage.preserveAspect = true;
        bikeMarkerImage.raycastTarget = false;
        bikeMarkerObj.SetActive(false);

        // Player directional chevron marker (drawn above the bike star marker).
        playerArrowSprite = CreatePlayerArrowSprite();
        GameObject playerMarkerObj = new GameObject("PlayerMarker", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        playerMarkerObj.transform.SetParent(minimapSurfaceRect, false);
        playerMarkerRect = playerMarkerObj.GetComponent<RectTransform>();
        playerMarkerRect.anchorMin = new Vector2(0.5f, 0.5f);
        playerMarkerRect.anchorMax = new Vector2(0.5f, 0.5f);
        playerMarkerRect.pivot = new Vector2(0.5f, 0.5f);
        playerMarkerRect.sizeDelta = new Vector2(18f, 18f);
        UnityEngine.UI.Image playerMarkerImg = playerMarkerObj.GetComponent<UnityEngine.UI.Image>();
        playerMarkerImg.sprite = playerArrowSprite;
        playerMarkerImg.color = PlayerMarkerColor;
        playerMarkerImg.preserveAspect = true;
        playerMarkerImg.raycastTarget = false;

        // Compact North cardinal tag pinned at top-center of map.
        GameObject northBgObj = new GameObject("NorthBadge", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        northBgObj.transform.SetParent(minimapSurfaceRect, false);
        RectTransform northBgRect = northBgObj.GetComponent<RectTransform>();
        northBgRect.anchorMin = new Vector2(0.5f, 1f);
        northBgRect.anchorMax = new Vector2(0.5f, 1f);
        northBgRect.pivot = new Vector2(0.5f, 1f);
        northBgRect.anchoredPosition = new Vector2(0f, -2f);
        northBgRect.sizeDelta = new Vector2(18f, 14f);
        UnityEngine.UI.Image northBg = northBgObj.GetComponent<UnityEngine.UI.Image>();
        northBg.color = new Color(0.05f, 0.07f, 0.10f, 0.78f);
        northBg.raycastTarget = false;

        TextMeshProUGUI northText = CreateText(northBgRect, "NText", 10f, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 14f), TextAlignmentOptions.Center);
        northText.text = "N";
        northText.color = AccentCyanColor;

        // Footer row showing bike icon + live distance/bearing (or ON BIKE when riding).
        bikeBadgeSprite = CreateBikeBadgeSprite();
        GameObject bikeIconObj = new GameObject("BikeFooterIcon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        bikeIconObj.transform.SetParent(mapCard, false);
        RectTransform bikeIconRect = bikeIconObj.GetComponent<RectTransform>();
        bikeIconRect.anchorMin = new Vector2(0f, 1f);
        bikeIconRect.anchorMax = new Vector2(0f, 1f);
        bikeIconRect.pivot = new Vector2(0f, 0.5f);
        bikeIconRect.anchoredPosition = new Vector2(10f, -234f);
        bikeIconRect.sizeDelta = new Vector2(18f, 18f);
        bikeFooterIconImage = bikeIconObj.GetComponent<UnityEngine.UI.Image>();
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
        if (minimapSurfaceRect == null || playerMarkerRect == null)
        {
            return;
        }

        if (!minimapBaked && FloodedGroundsBackground.IsEnvironmentReady && FloodedGroundsBackground.TryGetTerrainBounds(out Vector3 tOrigin, out Vector3 tSize))
        {
            mapOriginXZ = new Vector2(tOrigin.x, tOrigin.z);
            mapSizeXZ = new Vector2(Mathf.Max(1f, tSize.x), Mathf.Max(1f, tSize.z));
            BakeTerrainMapTexture();
            minimapBaked = true;
        }

        if (boundPlayerTransform == null)
        {
            return;
        }

        Vector3 playerPos = boundPlayerTransform.position;
        Vector2 playerLocal = WorldToMapLocal(playerPos);
        playerMarkerRect.anchoredPosition = playerLocal;

        MotorcycleInteractable bike = MotorcycleInteractable.ActiveInstance;
        bool ridingBike = bike != null && bike.IsOccupied;

        float headingYaw;
        if (ridingBike)
        {
            headingYaw = bike.transform.eulerAngles.y;
        }
        else
        {
            if (cachedMainCamera == null || !cachedMainCamera.isActiveAndEnabled)
            {
                cachedMainCamera = Camera.main;
            }

            Vector3 fwd = cachedMainCamera != null ? cachedMainCamera.transform.forward : boundPlayerTransform.forward;
            fwd.y = 0f;
            headingYaw = fwd.sqrMagnitude > 0.0001f
                ? Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg
                : boundPlayerTransform.eulerAngles.y;
        }

        playerMarkerRect.localRotation = Quaternion.Euler(0f, 0f, -headingYaw);

        int ix = Mathf.RoundToInt(playerPos.x);
        int iz = Mathf.RoundToInt(playerPos.z);
        if (ix != lastCoordX || iz != lastCoordZ)
        {
            lastCoordX = ix;
            lastCoordZ = iz;
            if (mapCoordsText != null)
            {
                mapCoordsText.text = $"{ix}, {iz}";
            }
        }

        if (bike == null)
        {
            if (bikeMarkerRect != null && bikeMarkerRect.gameObject.activeSelf)
            {
                bikeMarkerRect.gameObject.SetActive(false);
            }
            if (lastBikeState != 0)
            {
                lastBikeState = 0;
                if (bikeFooterIconImage != null) bikeFooterIconImage.color = MutedLabelColor;
                if (bikeStatusText != null)
                {
                    bikeStatusText.text = "BIKE  SCANNING";
                    bikeStatusText.color = MutedLabelColor;
                }
            }
            return;
        }

        if (ridingBike)
        {
            if (bikeMarkerRect != null && bikeMarkerRect.gameObject.activeSelf)
            {
                bikeMarkerRect.gameObject.SetActive(false);
            }
            if (lastBikeState != 2)
            {
                lastBikeState = 2;
                if (bikeFooterIconImage != null) bikeFooterIconImage.color = HealthyBarColor;
                if (bikeStatusText != null)
                {
                    bikeStatusText.text = "ON BIKE";
                    bikeStatusText.color = HealthyBarColor;
                }
            }
            return;
        }

        Vector3 bikePos = bike.transform.position;
        Vector2 bikeLocal = WorldToMapLocal(bikePos);
        if (bikeMarkerRect != null)
        {
            if (!bikeMarkerRect.gameObject.activeSelf)
            {
                bikeMarkerRect.gameObject.SetActive(true);
            }
            bikeMarkerRect.anchoredPosition = bikeLocal;
        }

        Vector2 deltaXZ = new Vector2(bikePos.x - playerPos.x, bikePos.z - playerPos.z);
        int meters = Mathf.RoundToInt(deltaXZ.magnitude);
        int octant = GetCompassOctantIndex(deltaXZ);

        if (lastBikeState != 1 || meters != lastBikeMeters || octant != lastBikeOctant)
        {
            lastBikeState = 1;
            lastBikeMeters = meters;
            lastBikeOctant = octant;

            if (bikeFooterIconImage != null)
            {
                bikeFooterIconImage.color = AmmoActiveColor;
            }
            if (bikeStatusText != null)
            {
                bikeStatusText.text = $"BIKE  {meters}m {CompassOctants[octant]}";
                bikeStatusText.color = Color.white;
            }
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
        if (deltaXZ.sqrMagnitude < 0.01f)
        {
            return 0;
        }

        float angle = Mathf.Atan2(deltaXZ.x, deltaXZ.y) * Mathf.Rad2Deg;
        if (angle < 0f)
        {
            angle += 360f;
        }
        return Mathf.RoundToInt(angle / 45f) % 8;
    }

    private void BakeTerrainMapTexture()
    {
        Terrain terrain = Terrain.activeTerrain;
        if (terrain == null || terrain.terrainData == null)
        {
            return;
        }

        TerrainData terrainData = terrain.terrainData;
        Vector3 terrainPos = terrain.transform.position;
        Vector3 terrainSize = terrainData.size;
        bool hasWater = FloodedGroundsBackground.HasWater;
        float waterY = FloodedGroundsBackground.WaterLevelY;
        Vector3 sunDir = new Vector3(-0.55f, 0.74f, 0.38f).normalized;

        const int res = MinimapTextureResolution;
        Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false)
        {
            name = "MinimapTerrainTex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };

        Color32[] pixels = new Color32[res * res];
        Color shallowWater = new Color(0.14f, 0.31f, 0.38f, 1f);
        Color deepWater = new Color(0.06f, 0.14f, 0.21f, 1f);
        Color lowLand = new Color(0.21f, 0.29f, 0.21f, 1f);
        Color midLand = new Color(0.35f, 0.40f, 0.29f, 1f);
        Color highLand = new Color(0.49f, 0.50f, 0.43f, 1f);
        Color shoreTint = new Color(0.46f, 0.44f, 0.34f, 1f);

        float elevRange = Mathf.Max(8f, terrainSize.y * 0.65f);
        float elevBase = hasWater ? waterY : terrainPos.y;

        for (int py = 0; py < res; py++)
        {
            float v = (py + 0.5f) / res;
            bool gridY = py > 0 && py % 64 == 0;

            for (int px = 0; px < res; px++)
            {
                float u = (px + 0.5f) / res;
                float worldY = terrainPos.y + terrainData.GetInterpolatedHeight(u, v);

                Color c;
                if (hasWater && worldY <= waterY + 0.08f)
                {
                    float depth = Mathf.Clamp01((waterY - worldY) / 4.2f);
                    c = Color.Lerp(shallowWater, deepWater, depth);
                }
                else
                {
                    Vector3 normal = terrainData.GetInterpolatedNormal(u, v);
                    float shade = 0.78f + 0.34f * Mathf.Clamp01(Vector3.Dot(normal, sunDir));
                    float elevT = Mathf.Clamp01((worldY - elevBase) / elevRange);
                    c = elevT < 0.5f
                        ? Color.Lerp(lowLand, midLand, elevT * 2f)
                        : Color.Lerp(midLand, highLand, (elevT - 0.5f) * 2f);

                    if (hasWater && worldY - waterY < 0.45f)
                    {
                        float bank = 1f - Mathf.Clamp01((worldY - waterY) / 0.45f);
                        c = Color.Lerp(c, shoreTint, bank * 0.55f);
                    }

                    c *= shade;
                    c.a = 1f;
                }

                if (gridY || (px > 0 && px % 64 == 0))
                {
                    c = Color.Lerp(c, new Color(0.55f, 0.72f, 0.80f, 1f), 0.14f);
                }

                pixels[py * res + px] = c;
            }
        }

        // Stamp subtle building footprints so towns/compounds read clearly on the map.
        var buildings = FloodedGroundsBackground.GetBuildingSpots();
        Color32 structurePad = new Color32(28, 34, 38, 255);
        Color32 structureRoof = new Color32(198, 192, 174, 255);
        for (int i = 0; i < buildings.Count; i++)
        {
            Vector3 b = buildings[i];
            int bx = Mathf.Clamp(Mathf.RoundToInt(((b.x - terrainPos.x) / terrainSize.x) * (res - 1)), 2, res - 3);
            int by = Mathf.Clamp(Mathf.RoundToInt(((b.z - terrainPos.z) / terrainSize.z) * (res - 1)), 2, res - 3);

            for (int oy = -2; oy <= 2; oy++)
            {
                for (int ox = -2; ox <= 2; ox++)
                {
                    bool inner = Mathf.Abs(ox) <= 1 && Mathf.Abs(oy) <= 1;
                    pixels[(by + oy) * res + (bx + ox)] = inner ? structureRoof : structurePad;
                }
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);

        Texture2D previous = minimapTexture;
        minimapTexture = tex;
        if (minimapImage != null)
        {
            minimapImage.texture = minimapTexture;
        }
        if (previous != null)
        {
            Destroy(previous);
        }
    }

    private static Texture2D BuildPlaceholderMapTexture()
    {
        const int res = 128;
        Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false)
        {
            name = "MinimapPlaceholderTex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };

        Color32[] pixels = new Color32[res * res];
        Color32 baseCol = new Color32(18, 25, 34, 255);
        Color32 gridCol = new Color32(34, 52, 66, 255);

        for (int py = 0; py < res; py++)
        {
            bool lineY = py > 0 && py % 32 == 0;
            for (int px = 0; px < res; px++)
            {
                bool lineX = px > 0 && px % 32 == 0;
                pixels[py * res + px] = (lineY || lineX) ? gridCol : baseCol;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static Sprite CreatePlayerArrowSprite()
    {
        const int size = 64;
        Vector2[] chevron =
        {
            new Vector2(0f, 0.72f),
            new Vector2(0.54f, -0.58f),
            new Vector2(0f, -0.24f),
            new Vector2(-0.54f, -0.58f),
        };

        return BuildFramedIconSprite("PlayerMapArrow", size, 0.14f, (x, y) => SignedPolygonDistance(new Vector2(x, y), chevron));
    }

    private static Sprite CreateBikeStarSprite()
    {
        const int size = 64;
        const int points = 5;
        const float outerRadius = 0.72f;
        const float innerRadius = 0.30f;

        Vector2[] star = new Vector2[points * 2];
        for (int i = 0; i < star.Length; i++)
        {
            float angle = Mathf.PI * 0.5f + i * (Mathf.PI / points);
            float radius = (i % 2 == 0) ? outerRadius : innerRadius;
            star[i] = new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
        }

        return BuildFramedIconSprite("BikeMapStar", size, 0.14f, (x, y) => SignedPolygonDistance(new Vector2(x, y), star));
    }

    private static Sprite CreateBikeBadgeSprite()
    {
        const int size = 64;
        return BuildIconSprite("BikeBadgeIcon", size, (x, y) =>
        {
            // Rear and front wheels (ring silhouettes)
            float rearWheel = Mathf.Abs(Vector2.Distance(new Vector2(x, y), new Vector2(-0.46f, -0.28f)) - 0.23f) - 0.065f;
            float frontWheel = Mathf.Abs(Vector2.Distance(new Vector2(x, y), new Vector2(0.48f, -0.28f)) - 0.23f) - 0.065f;
            float d = Mathf.Min(rearWheel, frontWheel);

            // Chassis / engine block + seat + tank + front fork
            d = Mathf.Min(d, SignedCapsule(x, y, new Vector2(-0.46f, -0.28f), new Vector2(0.05f, -0.14f), 0.06f));
            d = Mathf.Min(d, SignedCapsule(x, y, new Vector2(-0.34f, 0.10f), new Vector2(0.18f, 0.16f), 0.09f));
            d = Mathf.Min(d, SignedCapsule(x, y, new Vector2(0.14f, 0.14f), new Vector2(0.48f, -0.28f), 0.055f));
            d = Mathf.Min(d, SignedCapsule(x, y, new Vector2(0.16f, 0.16f), new Vector2(0.28f, 0.40f), 0.05f));
            d = Mathf.Min(d, SignedCapsule(x, y, new Vector2(0.22f, 0.40f), new Vector2(0.06f, 0.44f), 0.045f));
            return d;
        });
    }

    private static float SignedPolygonDistance(Vector2 p, Vector2[] poly)
    {
        float minDistSq = Vector2.Dot(p - poly[0], p - poly[0]);
        float sign = 1f;

        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i, i++)
        {
            Vector2 e = poly[j] - poly[i];
            Vector2 w = p - poly[i];
            Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Mathf.Max(1e-6f, Vector2.Dot(e, e)));
            minDistSq = Mathf.Min(minDistSq, Vector2.Dot(b, b));

            bool c0 = p.y >= poly[i].y;
            bool c1 = p.y < poly[j].y;
            bool c2 = e.x * w.y > e.y * w.x;
            if ((c0 && c1 && c2) || (!c0 && !c1 && !c2))
            {
                sign = -sign;
            }
        }

        return sign * Mathf.Sqrt(minDistSq);
    }

    private static float SignedCapsule(float x, float y, Vector2 a, Vector2 b, float radius)
    {
        Vector2 pa = new Vector2(x, y) - a;
        Vector2 ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(1e-6f, Vector2.Dot(ba, ba)));
        return (pa - ba * h).magnitude - radius;
    }

    private static Sprite BuildFramedIconSprite(string spriteName, int size, float outlineWidth, System.Func<float, float, float> signedDist)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = spriteName + "Tex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };

        Color32[] pixels = new Color32[size * size];
        float aa = 2.4f / size;

        for (int py = 0; py < size; py++)
        {
            float ny = ((py + 0.5f) / size) * 2f - 1f;
            for (int px = 0; px < size; px++)
            {
                float nx = ((px + 0.5f) / size) * 2f - 1f;
                float d = signedDist(nx, ny);
                float outerAlpha = Mathf.Clamp01(0.5f - (d - outlineWidth) / aa);
                float innerFill = Mathf.Clamp01(0.5f - d / aa);

                // Dark halo blends smoothly into bright white core so tint colors stay readable over any background.
                byte rgb = (byte)Mathf.RoundToInt(Mathf.Lerp(20f, 255f, innerFill));
                byte alpha = (byte)Mathf.RoundToInt(outerAlpha * 255f);
                pixels[py * size + px] = new Color32(rgb, rgb, rgb, alpha);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);

        Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        sprite.name = spriteName;
        return sprite;
    }

    private static Sprite BuildIconSprite(string spriteName, int size, System.Func<float, float, float> signedDist)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = spriteName + "Tex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };

        Color32[] pixels = new Color32[size * size];
        float aa = 2.4f / size;

        for (int py = 0; py < size; py++)
        {
            float ny = ((py + 0.5f) / size) * 2f - 1f;
            for (int px = 0; px < size; px++)
            {
                float nx = ((px + 0.5f) / size) * 2f - 1f;
                float d = signedDist(nx, ny);
                float alpha = Mathf.Clamp01(0.5f - d / aa);
                pixels[py * size + px] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);

        Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        sprite.name = spriteName;
        return sprite;
    }

    private static void DestroyGeneratedSprite(Sprite sprite)
    {
        if (sprite == null)
        {
            return;
        }

        if (sprite.texture != null)
        {
            Destroy(sprite.texture);
        }
        Destroy(sprite);
    }
}
