using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Runtime-built tactical HUD: top-left vitals card (animated health bar, %, syringe heal badge, stance),
/// top-right survival stats (eliminations), damage vignette flash, and game-over overlay.
/// </summary>
public class PlayerHUD : MonoBehaviour
{
    private static readonly Color PanelBgColor = new Color(0.06f, 0.08f, 0.11f, 0.78f);
    private static readonly Color BarTrackColor = new Color(0.14f, 0.17f, 0.22f, 0.92f);
    private static readonly Color HealthyBarColor = new Color(0.18f, 0.80f, 0.52f, 1f);
    private static readonly Color CautionBarColor = new Color(0.95f, 0.68f, 0.16f, 1f);
    private static readonly Color CriticalBarColor = new Color(0.92f, 0.22f, 0.20f, 1f);
    private static readonly Color MutedLabelColor = new Color(0.68f, 0.74f, 0.80f, 1f);
    private static readonly Color AccentCyanColor = new Color(0.32f, 0.78f, 0.96f, 1f);

    [SerializeField] private float gameOverRestartDelay = 3f;

    private TextMeshProUGUI healthText;
    private TextMeshProUGUI syringeText;
    private TextMeshProUGUI stanceText;
    private TextMeshProUGUI killsText;
    private TextMeshProUGUI gameOverSubText;

    private RectTransform healthFillRect;
    private Image healthFillImage;
    private Image healthAccentImage;
    private Image damageFlashOverlay;
    private GameObject gameOverPanel;

    private Health boundHealth;
    private PlayerInventory boundInventory;
    private HumanController boundController;

    private float targetHealthRatio = 1f;
    private float displayedHealthRatio = 1f;
    private float lastHealthValue = -1f;
    private float damageFlashAlpha;
    private float statusRefreshTimer;
    private bool gameOver;

    private void Awake()
    {
        BuildUI();
    }

    private void OnDestroy()
    {
        Unbind();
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

        statusRefreshTimer -= dt;
        if (statusRefreshTimer <= 0f)
        {
            statusRefreshTimer = 0.1f;
            RefreshDynamicStatus();
        }
    }

    /// <summary>Connects the HUD to the player's health, inventory, and movement stance.</summary>
    public void Bind(GameObject player)
    {
        Unbind();
        if (player == null)
        {
            return;
        }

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

        ZombieSpawner.KillsChanged += OnKillsChanged;
        OnKillsChanged(ZombieSpawner.SessionKillCount);
        RefreshDynamicStatus();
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

        boundController = null;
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
        if (healthText != null)
        {
            healthText.text = $"{percent}%";
            healthText.color = GetHealthColor(targetHealthRatio);
        }

        Color barColor = GetHealthColor(targetHealthRatio);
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
        if (syringeText == null)
        {
            return;
        }

        int count = boundInventory != null ? boundInventory.SyringeCount : 0;
        bool lowHp = targetHealthRatio < 0.99f;
        syringeText.text = $"SYRINGES  x{count}";
        syringeText.color = count > 0
            ? (lowHp ? HealthyBarColor : Color.white)
            : MutedLabelColor;
    }

    private void OnKillsChanged(int kills)
    {
        if (killsText != null)
        {
            killsText.text = $"KILLS  {kills}";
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
        GameObject flashObj = new GameObject("DamageFlashOverlay", typeof(RectTransform), typeof(Image));
        flashObj.transform.SetParent(canvasObj.transform, false);
        RectTransform flashRect = flashObj.GetComponent<RectTransform>();
        flashRect.anchorMin = Vector2.zero;
        flashRect.anchorMax = Vector2.one;
        flashRect.offsetMin = Vector2.zero;
        flashRect.offsetMax = Vector2.zero;
        damageFlashOverlay = flashObj.GetComponent<Image>();
        damageFlashOverlay.color = new Color(0.75f, 0.06f, 0.06f, 0f);
        damageFlashOverlay.raycastTarget = false;

        // Top-Left: Vitals & Stance Card
        RectTransform vitalsCard = CreatePanel(canvasObj.transform, "VitalsCard", new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(360f, 122f), HealthyBarColor, out healthAccentImage);
        TextMeshProUGUI healthLabel = CreateText(vitalsCard, "HealthLabel", 18f, new Vector2(0f, 1f), new Vector2(20f, -14f), new Vector2(140f, 26f), TextAlignmentOptions.TopLeft);
        healthLabel.text = "HEALTH";
        healthLabel.color = MutedLabelColor;

        healthText = CreateText(vitalsCard, "HealthValue", 34f, new Vector2(1f, 1f), new Vector2(-18f, -8f), new Vector2(150f, 40f), TextAlignmentOptions.TopRight);
        healthText.text = "100%";
        healthText.color = HealthyBarColor;

        // Health bar track & dynamic fill
        GameObject trackObj = new GameObject("HealthBarTrack", typeof(RectTransform), typeof(Image));
        trackObj.transform.SetParent(vitalsCard, false);
        RectTransform trackRect = trackObj.GetComponent<RectTransform>();
        trackRect.anchorMin = new Vector2(0f, 1f);
        trackRect.anchorMax = new Vector2(1f, 1f);
        trackRect.pivot = new Vector2(0.5f, 1f);
        trackRect.offsetMin = new Vector2(20f, -66f);
        trackRect.offsetMax = new Vector2(-18f, -52f);
        Image trackImage = trackObj.GetComponent<Image>();
        trackImage.color = BarTrackColor;
        trackImage.raycastTarget = false;

        GameObject fillObj = new GameObject("HealthBarFill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(trackObj.transform, false);
        healthFillRect = fillObj.GetComponent<RectTransform>();
        healthFillRect.anchorMin = Vector2.zero;
        healthFillRect.anchorMax = Vector2.one;
        healthFillRect.offsetMin = Vector2.zero;
        healthFillRect.offsetMax = Vector2.zero;
        healthFillImage = fillObj.GetComponent<Image>();
        healthFillImage.color = HealthyBarColor;
        healthFillImage.raycastTarget = false;

        syringeText = CreateText(vitalsCard, "SyringeText", 20f, new Vector2(0f, 0f), new Vector2(20f, 14f), new Vector2(180f, 28f), TextAlignmentOptions.BottomLeft);
        syringeText.text = "SYRINGES  x0";
        syringeText.color = MutedLabelColor;

        stanceText = CreateText(vitalsCard, "StanceText", 17f, new Vector2(1f, 0f), new Vector2(-18f, 15f), new Vector2(130f, 26f), TextAlignmentOptions.BottomRight);
        stanceText.text = "STANDING";
        stanceText.color = AccentCyanColor;

        // Top-Right: Survival Kills Card
        RectTransform statsCard = CreatePanel(canvasObj.transform, "SurvivalCard", new Vector2(1f, 1f), new Vector2(-28f, -24f), new Vector2(190f, 52f), AccentCyanColor, out _);
        killsText = CreateText(statsCard, "KillsText", 26f, new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(154f, 34f), TextAlignmentOptions.MidlineLeft);
        killsText.text = "KILLS  0";

        // Centered Game Over Overlay
        gameOverPanel = new GameObject("GameOverPanel", typeof(RectTransform), typeof(Image));
        gameOverPanel.transform.SetParent(canvasObj.transform, false);
        RectTransform goRect = gameOverPanel.GetComponent<RectTransform>();
        goRect.anchorMin = Vector2.zero;
        goRect.anchorMax = Vector2.one;
        goRect.offsetMin = Vector2.zero;
        goRect.offsetMax = Vector2.zero;
        Image goBg = gameOverPanel.GetComponent<Image>();
        goBg.color = new Color(0.05f, 0.02f, 0.02f, 0.74f);
        goBg.raycastTarget = false;

        TextMeshProUGUI goTitle = CreateText(gameOverPanel.transform, "GameOverTitle", 104f, new Vector2(0.5f, 0.5f), new Vector2(0f, 28f), new Vector2(1200f, 140f), TextAlignmentOptions.Center);
        goTitle.text = "GAME OVER";
        goTitle.color = CriticalBarColor;

        gameOverSubText = CreateText(gameOverPanel.transform, "GameOverSub", 28f, new Vector2(0.5f, 0.5f), new Vector2(0f, -54f), new Vector2(900f, 50f), TextAlignmentOptions.Center);
        gameOverSubText.text = "Restarting...";
        gameOverSubText.color = Color.white;

        gameOverPanel.SetActive(false);
    }

    private static RectTransform CreatePanel(
        Transform parent,
        string objectName,
        Vector2 anchor,
        Vector2 anchoredPosition,
        Vector2 size,
        Color accentColor,
        out Image accentImage)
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
        accentRect.anchorMin = new Vector2(0f, 0f);
        accentRect.anchorMax = new Vector2(0f, 1f);
        accentRect.pivot = new Vector2(0f, 0.5f);
        accentRect.anchoredPosition = Vector2.zero;
        accentRect.sizeDelta = new Vector2(5f, 0f);

        accentImage = accentObj.GetComponent<Image>();
        accentImage.color = accentColor;
        accentImage.raycastTarget = false;

        return rect;
    }

    private static TextMeshProUGUI CreateText(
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
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.fontStyle = FontStyles.Bold;
        text.outlineWidth = 0.18f;
        text.outlineColor = new Color(0f, 0f, 0f, 0.85f);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        return text;
    }
}
