using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Responsive 360-degree third-person follow camera using GameInput and GameSettings.
/// Uses GameLayers.CameraCollisionMask so zombies/pickups/player never pull the camera inward.
/// </summary>
public class ThirdPersonCamera : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private float distance = 4.6f;
    [SerializeField] private float minDistance = 2.2f;
    [SerializeField] private float maxDistance = 9f;
    [SerializeField] private float heightOffset = 1.48f;
    [SerializeField] private float shoulderOffset = 0.42f;
    [SerializeField] private float pitch = 14f;
    [SerializeField] private float minPitch = -35f;
    [SerializeField] private float maxPitch = 65f;
    [SerializeField] private float zoomSensitivity = 0.5f;
    [SerializeField] private float followSmoothness = 22f;

    [Header("Hold Z to zoom")]
    [SerializeField] private float zoomFieldOfView = 34f;
    [SerializeField] private float zoomDistance = 2.4f;
    [SerializeField] private float zoomShoulderOffset = 0.7f;
    [SerializeField] private float zoomLookScale = 0.55f;
    [SerializeField] private float zoomSpeed = 10f;

    [Header("Underwater visuals")]
    [SerializeField] private Color underwaterFogColor = new Color(0.055f, 0.165f, 0.185f, 1f);
    [SerializeField] private float underwaterFogDensity = 0.085f;
    [SerializeField] private Color underwaterTintColor = new Color(0.04f, 0.22f, 0.26f, 0.36f);
    [SerializeField] private float underwaterBlendSpeed = 12f;

    private HumanController targetController;
    private Camera cam;
    private float yaw;
    private float currentDistance;
    private float currentHeightOffset;
    private float baseFieldOfView;
    private float zoomBlend;

    private bool isUnderwater;
    private float underwaterBlend;
    private bool savedFogState;
    private bool savedFogEnabled;
    private FogMode savedFogMode;
    private Color savedFogColor;
    private float savedFogDensity;
    private GameObject underwaterOverlayObject;
    private Image underwaterOverlayImage;

    public bool IsZoomed { get; private set; }
    public bool BlockInput { get; set; }

    private void Awake()
    {
        cam = GetComponent<Camera>();
        if (cam != null) baseFieldOfView = cam.fieldOfView;
        currentDistance = distance;
        currentHeightOffset = heightOffset;
        GameSettings.EnsureLoaded();
    }

    private void Start()
    {
        if (!BlockInput)
        {
            SetCursorLocked(true);
        }
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        targetController = newTarget != null ? newTarget.GetComponent<HumanController>() : null;
        if (target != null)
        {
            yaw = target.eulerAngles.y;
            SnapToTarget();
        }
    }

    private void LateUpdate()
    {
        if (target == null) return;

        float dt = Time.deltaTime;
        if (!BlockInput && GameInput.ToggleCursorPressed)
        {
            SetCursorLocked(Cursor.lockState != CursorLockMode.Locked);
        }

        IsZoomed = !BlockInput && GameInput.ZoomHeld;
        zoomBlend = Mathf.Lerp(zoomBlend, IsZoomed ? 1f : 0f, 1f - Mathf.Exp(-zoomSpeed * dt));

        if (!BlockInput)
        {
            Mouse mouse = Mouse.current;
            if (Cursor.lockState != CursorLockMode.Locked && mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                SetCursorLocked(true);
            }

            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 delta = GameInput.LookDelta;
                float sensitivity = GameSettings.MouseSensitivity * Mathf.Lerp(1f, zoomLookScale, zoomBlend);
                yaw += delta.x * sensitivity;
                pitch = Mathf.Clamp(pitch - delta.y * sensitivity, minPitch, maxPitch);
            }

            float scroll = GameInput.ScrollY;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                distance = Mathf.Clamp(distance - Mathf.Sign(scroll) * zoomSensitivity, minDistance, maxDistance);
            }
        }

        if (cam != null)
        {
            cam.fieldOfView = Mathf.Lerp(baseFieldOfView, zoomFieldOfView, zoomBlend);
        }

        float desiredHeight = targetController != null ? targetController.CameraFocusHeight : heightOffset;
        currentHeightOffset = Mathf.Lerp(currentHeightOffset, desiredHeight, 1f - Mathf.Exp(-12f * dt));

        float shoulder = Mathf.Lerp(shoulderOffset, zoomShoulderOffset, zoomBlend);
        float effectiveDistance = Mathf.Lerp(distance, Mathf.Min(distance, zoomDistance), zoomBlend);

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 focusPoint = target.position + Vector3.up * currentHeightOffset + rotation * Vector3.right * shoulder;
        Vector3 desiredDir = -(rotation * Vector3.forward);

        float safeDistance = effectiveDistance;
        if (Physics.CheckSphere(focusPoint, 0.18f, GameLayers.CameraCollisionMask, QueryTriggerInteraction.Ignore))
        {
            safeDistance = 0.8f;
        }
        else if (Physics.SphereCast(focusPoint, 0.22f, desiredDir, out RaycastHit wallHit, effectiveDistance, GameLayers.CameraCollisionMask, QueryTriggerInteraction.Ignore))
        {
            if (!wallHit.transform.IsChildOf(target))
            {
                safeDistance = Mathf.Max(0.8f, wallHit.distance - 0.1f);
            }
        }

        currentDistance = Mathf.Lerp(currentDistance, safeDistance, 1f - Mathf.Exp(-18f * dt));
        Vector3 desiredPosition = focusPoint + desiredDir * currentDistance;

        float t = 1f - Mathf.Exp(-followSmoothness * dt);
        transform.position = Vector3.Lerp(transform.position, desiredPosition, t);
        transform.rotation = rotation;

        UpdateUnderwaterVisuals(dt);
    }

    private void OnDisable()
    {
        RestoreFogIfSaved();
        if (underwaterOverlayObject != null)
        {
            underwaterOverlayObject.SetActive(false);
        }
        isUnderwater = false;
        underwaterBlend = 0f;
    }

    private void OnDestroy()
    {
        RestoreFogIfSaved();
        if (underwaterOverlayObject != null)
        {
            Destroy(underwaterOverlayObject);
            underwaterOverlayObject = null;
            underwaterOverlayImage = null;
        }
    }

    private void UpdateUnderwaterVisuals(float dt)
    {
        bool nowUnderwater = FloodedGroundsBackground.HasWater
                             && FloodedGroundsBackground.TryGetWaterSurfaceAt(transform.position, out float surfaceY)
                             && transform.position.y < surfaceY - 0.02f;

        if (nowUnderwater != isUnderwater)
        {
            isUnderwater = nowUnderwater;
            if (isUnderwater)
            {
                SaveCurrentFog();
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = underwaterFogColor;
                RenderSettings.fogDensity = underwaterFogDensity;
                EnsureUnderwaterOverlay();
            }
            else
            {
                RestoreFogIfSaved();
            }
        }

        float targetBlend = isUnderwater ? 1f : 0f;
        underwaterBlend = Mathf.MoveTowards(underwaterBlend, targetBlend, underwaterBlendSpeed * dt);

        if (isUnderwater)
        {
            RenderSettings.fogColor = Color.Lerp(savedFogColor, underwaterFogColor, underwaterBlend);
            RenderSettings.fogDensity = Mathf.Lerp(savedFogDensity, underwaterFogDensity, underwaterBlend);
        }

        if (underwaterOverlayImage != null)
        {
            bool showOverlay = underwaterBlend > 0.005f;
            if (underwaterOverlayObject.activeSelf != showOverlay)
            {
                underwaterOverlayObject.SetActive(showOverlay);
            }
            if (showOverlay)
            {
                Color c = underwaterTintColor;
                c.a = underwaterTintColor.a * underwaterBlend;
                underwaterOverlayImage.color = c;
            }
        }
    }

    private void SaveCurrentFog()
    {
        if (savedFogState) return;
        savedFogEnabled = RenderSettings.fog;
        savedFogMode = RenderSettings.fogMode;
        savedFogColor = RenderSettings.fogColor;
        savedFogDensity = RenderSettings.fogDensity;
        savedFogState = true;
    }

    private void RestoreFogIfSaved()
    {
        if (!savedFogState) return;
        RenderSettings.fog = savedFogEnabled;
        RenderSettings.fogMode = savedFogMode;
        RenderSettings.fogColor = savedFogColor;
        RenderSettings.fogDensity = savedFogDensity;
        savedFogState = false;
    }

    private void EnsureUnderwaterOverlay()
    {
        if (underwaterOverlayObject != null) return;

        underwaterOverlayObject = new GameObject("UnderwaterOverlayCanvas", typeof(RectTransform), typeof(Canvas));
        Canvas canvas = underwaterOverlayObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -100;

        GameObject imgObj = new GameObject("Tint", typeof(RectTransform), typeof(Image));
        imgObj.transform.SetParent(underwaterOverlayObject.transform, false);
        RectTransform rect = imgObj.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        underwaterOverlayImage = imgObj.GetComponent<Image>();
        underwaterOverlayImage.raycastTarget = false;
        Color c = underwaterTintColor;
        c.a = 0f;
        underwaterOverlayImage.color = c;
    }

    private void SnapToTarget()
    {
        float desiredHeight = targetController != null ? targetController.CameraFocusHeight : heightOffset;
        currentHeightOffset = desiredHeight;

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 focusPoint = target.position + Vector3.up * currentHeightOffset + rotation * Vector3.right * shoulderOffset;
        transform.position = focusPoint - rotation * Vector3.forward * distance;
        transform.rotation = rotation;
    }

    public static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
