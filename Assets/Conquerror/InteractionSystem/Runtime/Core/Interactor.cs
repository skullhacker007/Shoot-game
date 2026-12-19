using System;
using UnityEngine;

namespace Conquerror.Interaction
{
    public enum DetectionMode
    {
        CameraRaycast,
        SphereClosestInFront
    }

    [DisallowMultipleComponent]
    public class Interactor : MonoBehaviour
    {
        [SerializeField] Camera viewCamera;
        [SerializeField] DetectionMode mode = DetectionMode.CameraRaycast;
        [SerializeField, Min(0.1f)] float maxDistance = 3f;
        [SerializeField, Min(0f)] float castRadius;
        [SerializeField, Min(0.1f)] float sphereRadius = 3f;
        [SerializeField, Range(1f, 180f)] float viewAngle = 60f;
        [SerializeField] Vector3 sphereOriginOffset = new Vector3(0f, 1f, 0f);
        [SerializeField] bool requireLineOfSight = true;
        [SerializeField] LayerMask layerMask = ~0;
        [SerializeField] QueryTriggerInteraction triggerInteraction = QueryTriggerInteraction.Collide;
        [SerializeField] InteractKey key = InteractKey.E;
        [SerializeField] KeyRing keyRing;

        const int BufferSize = 64;

        readonly Collider[] overlapBuffer = new Collider[BufferSize];

        IInteractionInput input;
        IInteractable focused;
        Collider cachedCollider;
        IInteractable cachedTarget;
        bool holding;
        float holdTimer;
        float holdProgress;

        public event Action<IInteractable> FocusChanged;
        public event Action<IInteractable> Interacted;
        public event Action<IInteractable> InteractFailed;
        public event Action<float> HoldProgressChanged;
        public event Action<string, Pickup> ItemPickedUp;

        public DetectionMode Mode { get => mode; set => mode = value; }
        public float MaxDistance { get => maxDistance; set => maxDistance = Mathf.Max(0.1f, value); }
        public LayerMask LayerMask { get => layerMask; set => layerMask = value; }
        public Camera ViewCamera { get => viewCamera; set => viewCamera = value; }
        public KeyRing Keys => keyRing;
        public float HoldProgress => holdProgress;
        public IInteractable Focused => IsUsable(focused) ? focused : null;
        public string InteractLabel => input != null ? input.InteractLabel : InteractKeyInfo.GetLabel(key);

        Transform ViewTransform => viewCamera != null ? viewCamera.transform : transform;

        public void SetInput(IInteractionInput custom)
        {
            input = custom;
        }

        void Awake()
        {
            if (viewCamera == null) viewCamera = GetComponentInChildren<Camera>();
            if (viewCamera == null) viewCamera = Camera.main;
            if (keyRing == null) keyRing = GetComponentInParent<KeyRing>();
            if (keyRing == null) keyRing = gameObject.AddComponent<KeyRing>();
        }

        void OnEnable()
        {
            if (input == null) input = InteractionInputProvider.Create(key);
        }

        void OnDisable()
        {
            CancelHold();
            SetFocus(null);
        }

        void Update()
        {
            if (input == null || Time.timeScale <= 0f)
            {
                CancelHold();
                return;
            }
            if (viewCamera == null) viewCamera = Camera.main;
            SetFocus(mode == DetectionMode.CameraRaycast ? DetectRaycast() : DetectSphere());
            HandleInput();
        }

        IInteractable DetectRaycast()
        {
            Transform view = ViewTransform;
            Ray ray = new Ray(view.position, view.forward);
            RaycastHit info;
            bool hit = castRadius > 0.001f
                ? Physics.SphereCast(ray, castRadius, out info, maxDistance, layerMask, triggerInteraction)
                : Physics.Raycast(ray, out info, maxDistance, layerMask, triggerInteraction);

            if (!hit) return null;

            IInteractable target = ResolveCached(info.collider);
            if (target == null) return null;

            float limit = target.MaxDistance > 0f ? Mathf.Min(target.MaxDistance, maxDistance) : maxDistance;
            return info.distance <= limit ? target : null;
        }

        IInteractable DetectSphere()
        {
            Vector3 origin = transform.TransformPoint(sphereOriginOffset);
            Vector3 forward = transform.forward;
            int count = Physics.OverlapSphereNonAlloc(origin, sphereRadius, overlapBuffer, layerMask, triggerInteraction);

            IInteractable best = null;
            float bestDistance = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                Collider col = overlapBuffer[i];
                if (col == null) continue;

                IInteractable target = col.GetComponentInParent<IInteractable>();
                if (!IsUsable(target) || ReferenceEquals(target, best)) continue;

                Vector3 toTarget = target.FocusPosition - origin;
                float distance = toTarget.magnitude;
                float limit = target.MaxDistance > 0f ? Mathf.Min(target.MaxDistance, sphereRadius) : sphereRadius;
                if (distance > limit || distance >= bestDistance) continue;
                if (distance > 0.0001f && Vector3.Angle(forward, toTarget) > viewAngle) continue;
                if (requireLineOfSight && !HasLineOfSight(origin, target)) continue;

                best = target;
                bestDistance = distance;
            }

            return best;
        }

        bool HasLineOfSight(Vector3 from, IInteractable target)
        {
            RaycastHit info;
            if (!Physics.Linecast(from, target.FocusPosition, out info, layerMask, triggerInteraction)) return true;
            IInteractable blocker = info.collider.GetComponentInParent<IInteractable>();
            return ReferenceEquals(blocker, target);
        }

        IInteractable ResolveCached(Collider col)
        {
            if (col == null) return null;
            if (col != cachedCollider)
            {
                cachedCollider = col;
                cachedTarget = col.GetComponentInParent<IInteractable>();
            }
            return IsUsable(cachedTarget) ? cachedTarget : null;
        }

        void SetFocus(IInteractable next)
        {
            IInteractable current = IsUsable(focused) ? focused : null;
            if (current != null && ReferenceEquals(current, next)) return;
            if (current == null && focused == null && next == null) return;

            CancelHold();
            if (current != null) current.OnUnfocus(this);
            focused = next;
            if (next != null) next.OnFocus(this);
            FocusChanged?.Invoke(next);
        }

        void HandleInput()
        {
            IInteractable target = Focused;
            if (target == null)
            {
                CancelHold();
                return;
            }

            float duration = target.HoldDuration;

            if (duration <= 0f)
            {
                if (input.InteractPressed) Perform(target);
                return;
            }

            if (holding)
            {
                if (!input.InteractHeld || !target.CanInteract(this))
                {
                    CancelHold();
                    return;
                }

                holdTimer += Time.deltaTime;
                SetProgress(Mathf.Clamp01(holdTimer / duration));

                if (holdTimer >= duration)
                {
                    holding = false;
                    holdTimer = 0f;
                    SetProgress(0f);
                    Perform(target);
                }
                return;
            }

            if (!input.InteractPressed) return;

            if (target.CanInteract(this))
            {
                holding = true;
                holdTimer = 0f;
            }
            else
            {
                Fail(target);
            }
        }

        void Perform(IInteractable target)
        {
            if (!target.CanInteract(this))
            {
                Fail(target);
                return;
            }

            target.Interact(this);
            Interacted?.Invoke(target);
        }

        void Fail(IInteractable target)
        {
            target.OnInteractFailed(this);
            InteractFailed?.Invoke(target);
        }

        void CancelHold()
        {
            holding = false;
            holdTimer = 0f;
            SetProgress(0f);
        }

        void SetProgress(float value)
        {
            if (Mathf.Approximately(value, holdProgress)) return;
            holdProgress = value;
            HoldProgressChanged?.Invoke(value);
        }

        static bool IsUsable(IInteractable target)
        {
            if (target == null) return false;
            UnityEngine.Object unityObject = target as UnityEngine.Object;
            if (!ReferenceEquals(unityObject, null) && unityObject == null) return false;
            Behaviour behaviour = target as Behaviour;
            if (behaviour != null && !behaviour.isActiveAndEnabled) return false;
            return true;
        }

        internal void RaiseItemPickedUp(string itemId, Pickup pickup)
        {
            ItemPickedUp?.Invoke(itemId, pickup);
        }

        void OnValidate()
        {
            maxDistance = Mathf.Max(0.1f, maxDistance);
            sphereRadius = Mathf.Max(0.1f, sphereRadius);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;

            if (mode == DetectionMode.CameraRaycast)
            {
                Transform view = ViewTransform;
                Gizmos.DrawLine(view.position, view.position + view.forward * maxDistance);
                Gizmos.DrawWireSphere(view.position + view.forward * maxDistance, Mathf.Max(castRadius, 0.03f));
                return;
            }

            Vector3 origin = transform.TransformPoint(sphereOriginOffset);
            Gizmos.DrawWireSphere(origin, sphereRadius);
            Vector3 left = Quaternion.AngleAxis(-viewAngle, transform.up) * transform.forward;
            Vector3 right = Quaternion.AngleAxis(viewAngle, transform.up) * transform.forward;
            Gizmos.DrawLine(origin, origin + left * sphereRadius);
            Gizmos.DrawLine(origin, origin + right * sphereRadius);
        }
    }
}
