using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Renders a crisp center-screen shooting target dot that turns red when aiming at a zombie
/// and pulses subtly when firing. Throttles reticle raycast to 20 Hz for zero lag.
/// </summary>
public class ShootingCrosshairUI : MonoBehaviour
{
    [SerializeField] private float dotSize = 10f;
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color enemyColor = new Color(1f, 0.22f, 0.2f, 1f);

    private Image dotImage;
    private RectTransform dotRect;
    private Texture2D dotTexture;
    private Sprite dotSprite;
    private PlayerWeapons playerWeapons;
    private float pulseTimer;
    private float nextTargetCheckTime;
    private bool aimingAtEnemy;

    public void TriggerPulse()
    {
        pulseTimer = 0.07f;
    }

    private void Awake()
    {
        BuildUI();
    }

    private void OnDestroy()
    {
        if (dotSprite != null)
        {
            Destroy(dotSprite);
            dotSprite = null;
        }

        if (dotTexture != null)
        {
            Destroy(dotTexture);
            dotTexture = null;
        }
    }

    private void Update()
    {
        if (dotImage == null)
        {
            return;
        }

        if (playerWeapons == null)
        {
            playerWeapons = FindFirstObjectByType<PlayerWeapons>();
        }

        if (playerWeapons != null && Time.time >= nextTargetCheckTime)
        {
            nextTargetCheckTime = Time.time + 0.05f;
            playerWeapons.GetAimTargetPoint(out aimingAtEnemy);
        }

        dotImage.color = aimingAtEnemy ? enemyColor : normalColor;

        if (pulseTimer > 0f)
        {
            pulseTimer -= Time.deltaTime;
            float scale = 1f + Mathf.Clamp01(pulseTimer / 0.07f) * 0.45f;
            dotRect.localScale = Vector3.one * scale;
        }
        else
        {
            dotRect.localScale = Vector3.one;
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

        dotTexture.Apply();
        dotSprite = Sprite.Create(dotTexture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
        return dotSprite;
    }
}
