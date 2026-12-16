using UnityEngine;

namespace Conquerror.Interaction
{
    public interface IInteractable
    {
        Vector3 FocusPosition { get; }
        float MaxDistance { get; }
        float HoldDuration { get; }
        bool CanInteract(Interactor interactor);
        void Interact(Interactor interactor);
        string GetPrompt(Interactor interactor);
        void OnFocus(Interactor interactor);
        void OnUnfocus(Interactor interactor);
        void OnInteractFailed(Interactor interactor);
    }
}
