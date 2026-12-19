using System;
using UnityEngine;
using UnityEngine.Events;

namespace Conquerror.Interaction
{
    [DisallowMultipleComponent]
    public class Interactable : MonoBehaviour, IInteractable
    {
        [SerializeField] protected string prompt = "Interact";
        [SerializeField] protected string lockedPrompt = "Locked";
        [SerializeField] protected Transform focusPoint;
        [SerializeField, Min(0f)] protected float maxDistance;
        [SerializeField, Min(0f)] protected float holdDuration;
        [SerializeField] protected bool oneShot;
        [SerializeField, Min(0f)] protected float cooldown;
        [SerializeField] protected string requiredKeyId;
        [SerializeField] protected bool consumeKey;

        public UnityEvent onInteract = new UnityEvent();
        public UnityEvent onFocus = new UnityEvent();
        public UnityEvent onUnfocus = new UnityEvent();
        public UnityEvent onInteractFailed = new UnityEvent();

        public event Action<Interactor> Interacted;
        public event Action<Interactor> InteractFailed;
        public event Action<Interactor> FocusGained;
        public event Action<Interactor> FocusLost;

        bool used;
        bool keyAccepted;
        float nextAllowedTime;

        public Interactor LastInteractor { get; private set; }
        public bool IsUsed => used;
        public Vector3 FocusPosition => focusPoint != null ? focusPoint.position : transform.position;
        public float MaxDistance => maxDistance;
        public float HoldDuration => holdDuration;

        public void ResetUsed()
        {
            used = false;
            nextAllowedTime = 0f;
        }

        public virtual bool CanInteract(Interactor interactor)
        {
            if (!isActiveAndEnabled) return false;
            if (oneShot && used) return false;
            if (Time.time < nextAllowedTime) return false;
            return KeySatisfied(interactor);
        }

        public virtual string GetPrompt(Interactor interactor)
        {
            if (!isActiveAndEnabled) return string.Empty;
            if (oneShot && used) return string.Empty;
            if (!KeySatisfied(interactor)) return lockedPrompt;
            return prompt;
        }

        public void Interact(Interactor interactor)
        {
            if (!CanInteract(interactor)) return;

            LastInteractor = interactor;
            HandleInteract(interactor);
            if (oneShot) used = true;
            nextAllowedTime = Time.time + cooldown;

            if (!string.IsNullOrEmpty(requiredKeyId) && !keyAccepted)
            {
                if (consumeKey && interactor != null && interactor.Keys != null) interactor.Keys.Remove(requiredKeyId);
                keyAccepted = true;
            }

            onInteract.Invoke();
            Interacted?.Invoke(interactor);
        }

        public virtual void OnFocus(Interactor interactor)
        {
            onFocus.Invoke();
            FocusGained?.Invoke(interactor);
        }

        public virtual void OnUnfocus(Interactor interactor)
        {
            onUnfocus.Invoke();
            FocusLost?.Invoke(interactor);
        }

        public virtual void OnInteractFailed(Interactor interactor)
        {
            onInteractFailed.Invoke();
            InteractFailed?.Invoke(interactor);
        }

        protected virtual void HandleInteract(Interactor interactor)
        {
        }

        protected bool KeySatisfied(Interactor interactor)
        {
            if (keyAccepted || string.IsNullOrEmpty(requiredKeyId)) return true;
            return interactor != null && interactor.Keys != null && interactor.Keys.Has(requiredKeyId);
        }
    }
}
