using UnityEngine;
using UnityEngine.Events;

namespace Conquerror.Interaction
{
    public class SwitchInteractable : Interactable
    {
        public enum SwitchMode
        {
            Toggle,
            Momentary
        }

        [SerializeField] SwitchMode mode = SwitchMode.Toggle;
        [SerializeField] bool startOn;
        [SerializeField, Min(0.05f)] float momentaryDuration = 1f;
        [SerializeField] string onPrompt = "Turn off";
        [SerializeField] string offPrompt = "Turn on";
        [SerializeField] Transform handle;
        [SerializeField] Vector3 offEuler = new Vector3(-30f, 0f, 0f);
        [SerializeField] Vector3 onEuler = new Vector3(30f, 0f, 0f);

        public UnityEvent onTurnedOn = new UnityEvent();
        public UnityEvent onTurnedOff = new UnityEvent();

        bool isOn;
        float releaseTime;

        public bool IsOn => isOn;

        void Awake()
        {
            isOn = startOn;
            ApplyVisual();
        }

        void Update()
        {
            if (mode == SwitchMode.Momentary && isOn && Time.time >= releaseTime) SetState(false);
        }

        public override string GetPrompt(Interactor interactor)
        {
            string basePrompt = base.GetPrompt(interactor);
            if (string.IsNullOrEmpty(basePrompt) || !KeySatisfied(interactor)) return basePrompt;
            if (mode == SwitchMode.Momentary) return basePrompt;
            return isOn ? onPrompt : offPrompt;
        }

        public void SetState(bool value)
        {
            if (isOn == value) return;
            isOn = value;
            ApplyVisual();
            if (value) onTurnedOn.Invoke();
            else onTurnedOff.Invoke();
        }

        protected override void HandleInteract(Interactor interactor)
        {
            if (mode == SwitchMode.Toggle)
            {
                SetState(!isOn);
                return;
            }

            releaseTime = Time.time + momentaryDuration;
            SetState(true);
        }

        void ApplyVisual()
        {
            if (handle != null) handle.localRotation = Quaternion.Euler(isOn ? onEuler : offEuler);
        }
    }
}
