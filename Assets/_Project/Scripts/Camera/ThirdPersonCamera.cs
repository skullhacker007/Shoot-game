using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Responsive 360-degree third-person follow camera with mouse-look orbit, wall collision pull-in,
/// and scroll zoom. Hold Z to zoom in: narrower field of view, closer shoulder camera, and slower mouse look.
/// Locks cursor in Play Mode (press Escape or Left Alt to unlock, Left Click to re-lock).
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
    [SerializeField] private float lookSensitivity = 0.16f;
    [SerializeField] private float zoomSensitivity = 0.5f;
    [SerializeField] private float followSmoothness = 22f;

    [Header("Hold Z to zoom")]
    [Tooltip("Field of view while zoomed. The default camera FOV is used when not zooming.")]
    [SerializeField] private float zoomFieldOfView = 34f;
    [Tooltip("Camera distance behind the player while zoomed.")]
    [SerializeField] private float zoomDistance = 2.4f;
    [Tooltip("Shoulder offset while zoomed, so the view sits over the gun.")]
    [SerializeField] private float zoomShoulderOffset = 0.7f;
    [Tooltip("Mouse look is multiplied by this while zoomed, for steadier aim.")]
    [SerializeField] private float zoomLookScale = 0.55f;
    [Tooltip("How fast the zoom blends in and out.")]
    [SerializeField] private float zoomSpeed = 10f;

    private HumanController targetController;
    private Camera cam;
    private float yaw;
    private float currentDistance;
    private float currentHeightOffset;
    private float baseFieldOfView;
    private float zoomBlend;

    /// <summary>True while the zoom key is held. Weapons read this to tighten their spread.</summary>
    public bool IsZoomed { get; private set; }

    private void Awake()
    {
        cam = GetComponent<Camera>();
        if (cam != null)
        {
            baseFieldOfView = cam.fieldOfView;
        }

        currentDistance = distance;
        currentHeightOffset = heightOffset;
    }

    private void Start()
    {
        SetCursorLocked(true);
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
        if (target == null)
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;

        if (keyboard != null && (keyboard.escapeKey.wasPressedThisFrame || keyboard.leftAltKey.wasPressedThisFrame))
        {
            SetCursorLocked(Cursor.lockState != CursorLockMode.Locked);
        }

        IsZoomed = keyboard != null && keyboard.zKey.isPressed;
        zoomBlend = Mathf.Lerp(zoomBlend, IsZoomed ? 1f : 0f, 1f - Mathf.Exp(-zoomSpeed * Time.deltaTime));

        if (mouse != null)
        {
            if (Cursor.lockState != CursorLockMode.Locked && mouse.leftButton.wasPressedThisFrame)
            {
                SetCursorLocked(true);
            }

            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 delta = mouse.delta.ReadValue();
                float sensitivity = lookSensitivity * Mathf.Lerp(1f, zoomLookScale, zoomBlend);
                yaw += delta.x * sensitivity;
                pitch = Mathf.Clamp(pitch - delta.y * sensitivity, minPitch, maxPitch);
            }

            float scroll = mouse.scroll.ReadValue().y;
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
        currentHeightOffset = Mathf.Lerp(currentHeightOffset, desiredHeight, 1f - Mathf.Exp(-12f * Time.deltaTime));

        float shoulder = Mathf.Lerp(shoulderOffset, zoomShoulderOffset, zoomBlend);
        float effectiveDistance = Mathf.Lerp(distance, Mathf.Min(distance, zoomDistance), zoomBlend);

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 focusPoint = target.position + Vector3.up * currentHeightOffset + rotation * Vector3.right * shoulder;
        Vector3 desiredDir = -(rotation * Vector3.forward);

        float safeDistance = effectiveDistance;
        if (Physics.SphereCast(focusPoint, 0.22f, desiredDir, out RaycastHit wallHit, effectiveDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!wallHit.transform.IsChildOf(target))
            {
                safeDistance = Mathf.Max(0.8f, wallHit.distance - 0.1f);
            }
        }

        currentDistance = Mathf.Lerp(currentDistance, safeDistance, 1f - Mathf.Exp(-18f * Time.deltaTime));
        Vector3 desiredPosition = focusPoint + desiredDir * currentDistance;

        float t = 1f - Mathf.Exp(-followSmoothness * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, desiredPosition, t);
        transform.rotation = rotation;
    }

    private void SnapToTarget()
    {
        float desiredHeight = targetController != null ? targetController.CameraFocusHeight : heightOffset;
        currentHeightOffset = Mathf.Lerp(currentHeightOffset, desiredHeight, 1f - Mathf.Exp(-12f * Time.deltaTime));

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 focusPoint = target.position + Vector3.up * currentHeightOffset + rotation * Vector3.right * shoulderOffset;
        transform.position = focusPoint - rotation * Vector3.forward * distance;
        transform.rotation = rotation;
    }

    private static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
