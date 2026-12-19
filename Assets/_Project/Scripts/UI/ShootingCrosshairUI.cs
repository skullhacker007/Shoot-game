using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Renders a crisp center-screen shooting dot that turns red on enemy aim, pulses when firing,
/// displays X-shaped hitmarkers (white hit, gold headshot, red kill), and skips raycasts
/// when the player is unarmed, swimming, riding a bike, paused, or dead.
/// </summary>
public class ShootingCrosshairUI : MonoBehaviour
{
    [SerializeField] private float dotSize = 10f;
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color enemyColor = new Color(1f, 0.22f, 0.2f, 1f);

    private Image dotImage;
    private RectTransform dotRect;
    private CanvasGroup hitmarkerGroup;
    private RectTransform hitmarkerRect;
    private Image[] hitmarkerLines;

    private Texture2D dotTexture;
    private Sprite dotSprite;
    private PlayerWeapons playerWeapons;
    private Health playerHealth;
    private HumanController playerController;

    private float pulseTimer;
    private float hitmarkerTimer;
    private float hitmarkerDuration = 0.14f;
    private float nextTargetCheckTime;
    private bool aimingAtEnemy;

    public static ShootingCrosshairUI ActiveInstance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        ActiveInstance = null;
    }

    public void TriggerPulse()
    {
        pulseTimer = 0.07f;
    }

    public void TriggerHitmarker(bool kill, bool headshot)
    {
        hitmarkerDuration = kill ? 0.22f : 0.13f;
        hitmarkerTimer = hitmarkerDuration;
        Color c = headshot
            ? new Color(1f, 0.85f, 0.18f, 1f)
            : (kill ? new Color(1f, 0.20f, 0.18f, 1f) : Color.white);

        if (hitmarkerLines != null)
        {
            for (int i = 0; i < hitmarkerLines.Length; i++)
            {
                if (hitmarkerLines[i] != null) hitmarkerLines[i].color = c;
            }
        }
        if (hitmarkerRect != null)
        {
            hitmarkerRect.localScale = Vector3.one * (kill ? 1.25f : 1.0f);
        }
    }

    private void Awake()
    {
        BuildUI();
    }

    private void OnEnable()
    {
        ActiveInstance = this;
        Bullet.EnemyHit += TriggerHitmarker;
        if (playerWeapons != null)
        {
            playerWeapons.MeleeEnemyHit -= TriggerHitmarker;
            playerWeapons.MeleeEnemyHit += TriggerHitmarker;
        }
    }

    private void OnDisable()
    {
        if (ActiveInstance == this) ActiveInstance = null;
        Bullet.EnemyHit -= TriggerHitmarker;
        if (playerWeapons != null)
        {
            playerWeapons.MeleeEnemyHit -= TriggerHitmarker;
        }
    }

    private void OnDestroy()
    {
        if (dotSprite != null) { Destroy(dotSprite); dotSprite = null; }
        if (dotTexture != null) { Destroy(dotTexture); dotTexture = null; }
    }

    private float nextPlayerSearchTime;

    private void Update()
    {
        if (dotImage == null) return;

        if (playerWeapons == null && Time.unscaledTime >= nextPlayerSearchTime)
        {
            nextPlayerSearchTime = Time.unscaledTime + 0.5f;
            playerWeapons = FindFirstObjectByType<PlayerWeapons>();
            if (playerWeapons != null)
            {
                playerHealth = playerWeapons.GetComponent<Health>();
                playerController = playerWeapons.GetComponent<HumanController>();
                playerWeapons.MeleeEnemyHit -= TriggerHitmarker;
                playerWeapons.MeleeEnemyHit += TriggerHitmarker;
            }
        }

        bool canRaycast = playerWeapons != null &&
                          playerWeapons.IsHoldingFirearm &&
                          (playerHealth == null || !playerHealth.IsDead) &&
                          (playerController == null || !playerController.IsSwimming) &&
                          (MotorcycleInteractable.ActiveInstance == null || !MotorcycleInteractable.ActiveInstance.IsOccupied) &&
                          Cursor.lockState == CursorLockMode.Locked &&
                          Time.timeScale > 0f;

        if (canRaycast)
        {
            if (Time.time >= nextTargetCheckTime)
            {
                nextTargetCheckTime = Time.time + 0.05f;
                playerWeapons.GetAimTargetPoint(out aimingAtEnemy);
            }
        }
        else
        {
            aimingAtEnemy = false;
        }

        dotImage.color = aimingAtEnemy ? enemyColor : normalColor;

        if (pulseTimer > 0f)
        {
            pulseTimer -= Time.unscaledDeltaTime;
            float scale = 1f + Mathf.Clamp01(pulseTimer / 0.07f) * 0.45f;
            dotRect.localScale = Vector3.one * scale;
        }
        else if (dotRect.localScale != Vector3.one)
        {
            dotRect.localScale = Vector3.one;
        }

        if (hitmarkerGroup != null)
        {
            if (hitmarkerTimer > 0f)
            {
                hitmarkerTimer -= Time.unscaledDeltaTime;
                hitmarkerGroup.alpha = Mathf.Clamp01(hitmarkerTimer / hitmarkerDuration);
            }
            else if (hitmarkerGroup.alpha > 0f)
            {
                hitmarkerGroup.alpha = 0f;
            }
        }
    }

    private void BuildUI()
    {
        GameObject canvasObj = new GameObject("ShootingCrosshairCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasObj.transform.SetParent(transform, false);

        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 105;

        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject dotObj = new GameObject("TargetDot", typeof(RectTransform), typeof(Image));
        dotRect = dotObj.GetComponent<RectTransform>();
        dotRect.SetParent(canvasObj.transform, false);
        dotRect.anchorMin = new Vector2(0.5f, 0.5f);
        dotRect.anchorMax = new Vector2(0.5f, 0.5f);
        dotRect.pivot = new Vector2(0.5f, 0.5f);
        dotRect.anchoredPosition = Vector2.zero;
        dotRect.sizeDelta = new Vector2(dotSize, dotSize);

        dotImage = dotObj.GetComponent<Image>();
        dotImage.sprite = CreateTargetDotSprite();
        dotImage.color = normalColor;
        dotImage.raycastTarget = false;

        // X-shaped hitmarker container around the reticle dot.
        GameObject hmObj = new GameObject("Hitmarker", typeof(RectTransform), typeof(CanvasGroup));
        hitmarkerRect = hmObj.GetComponent<RectTransform>();
        hitmarkerRect.SetParent(canvasObj.transform, false);
        hitmarkerRect.anchorMin = new Vector2(0.5f, 0.5f);
        hitmarkerRect.anchorMax = new Vector2(0.5f, 0.5f);
        hitmarkerRect.pivot = new Vector2(0.5f, 0.5f);
        hitmarkerRect.sizeDelta = new Vector2(36f, 36f);
        hitmarkerGroup = hmObj.GetComponent<CanvasGroup>();
        hitmarkerGroup.alpha = 0f;
        hitmarkerGroup.blocksRaycasts = false;
        hitmarkerGroup.interactable = false;

        hitmarkerLines = new Image[4];
        Vector2[] dirs = { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1) };
        float[] angles = { 45f, -45f, -45f, 45f };
        for (int i = 0; i < 4; i++)
        {
            GameObject line = new GameObject("Tick_" + i, typeof(RectTransform), typeof(Image));
            RectTransform lr = line.GetComponent<RectTransform>();
            lr.SetParent(hitmarkerRect, false);
            lr.anchorMin = new Vector2(0.5f, 0.5f);
            lr.anchorMax = new Vector2(0.5f, 0.5f);
            lr.pivot = new Vector2(0.5f, 0.5f);
            lr.anchoredPosition = dirs[i] * 10f;
            lr.sizeDelta = new Vector2(10f, 2.5f);
            lr.localRotation = Quaternion.Euler(0f, 0f, angles[i]);

            Image img = line.GetComponent<Image>();
            img.color = Color.white;
            img.raycastTarget = false;
            hitmarkerLines[i] = img;
        }
    }

    private Sprite CreateTargetDotSprite()
    {
        const int size = 32;
        dotTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        float center = (size - 1) * 0.5f;
        float outerRadius = size * 0.45f;
        float innerRadius = size * 0.28f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                Color pixel = Color.clear;

                if (dist <= innerRadius)
                {
                    pixel = Color.white;
                }
                else if (dist <= outerRadius)
                {
                    float alpha = 1f - Mathf.InverseLerp(outerRadius - 1.5f, outerRadius, dist);
                    pixel = new Color(0f, 0f, 0f, alpha * 0.85f);
                }

                dotTexture.SetPixel(x, y, pixel);
            }
        }

        dotTexture.Apply(false, true);
        dotSprite = Sprite.Create(dotTexture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
        return dotSprite;
    }
}
