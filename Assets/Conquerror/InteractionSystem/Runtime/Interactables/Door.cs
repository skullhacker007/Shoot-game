using UnityEngine;
using UnityEngine.Events;

namespace Conquerror.Interaction
{
    public class Door : Interactable
    {
        public enum Style
        {
            Rotate,
            Slide
        }

        [SerializeField] Transform movingPart;
        [SerializeField] Style style = Style.Rotate;
        [SerializeField] Vector3 openRotation = new Vector3(0f, 90f, 0f);
        [SerializeField] Vector3 openOffset = new Vector3(1f, 0f, 0f);
        [SerializeField, Min(0.05f)] float duration = 0.6f;
        [SerializeField] bool startOpen;
        [SerializeField] string openPrompt = "Open door";
        [SerializeField] string closePrompt = "Close door";

        public UnityEvent onOpened = new UnityEvent();
        public UnityEvent onClosed = new UnityEvent();

        Vector3 closedPosition;
        Quaternion closedRotation;
        float amount;
        float goal;

        public bool IsOpen => goal > 0.5f;

        void Awake()
        {
            if (movingPart == null) movingPart = transform;
            closedPosition = movingPart.localPosition;
            closedRotation = movingPart.localRotation;

            if (startOpen)
            {
                amount = 1f;
                goal = 1f;
                Apply();
            }
        }

        void Update()
        {
            if (Mathf.Approximately(amount, goal)) return;
            amount = Mathf.MoveTowards(amount, goal, Time.deltaTime / duration);
            Apply();
        }

        public override string GetPrompt(Interactor interactor)
        {
            string basePrompt = base.GetPrompt(interactor);
            if (string.IsNullOrEmpty(basePrompt) || !KeySatisfied(interactor)) return basePrompt;
            return IsOpen ? closePrompt : openPrompt;
        }

        public void SetOpen(bool open)
        {
            if (open == IsOpen) return;
            goal = open ? 1f : 0f;
            if (open) onOpened.Invoke();
            else onClosed.Invoke();
        }

        public void Toggle()
        {
            SetOpen(!IsOpen);
        }

        protected override void HandleInteract(Interactor interactor)
        {
            Toggle();
        }

        void Apply()
        {
            float t = Mathf.SmoothStep(0f, 1f, amount);

            if (style == Style.Rotate) movingPart.localRotation = closedRotation * Quaternion.Euler(openRotation * t);
            else movingPart.localPosition = closedPosition + openOffset * t;
        }
    }
}
