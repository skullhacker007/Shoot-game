using System;
using UnityEngine;

namespace Conquerror.Interaction
{
    public static class InteractionInputProvider
    {
        const string InputSystemTypeName = "Conquerror.Interaction.InputSystemInteractionInput, Conquerror.Interaction.InputSystem";

        public static IInteractionInput Create(InteractKey key)
        {
            Type inputSystemType = Type.GetType(InputSystemTypeName, false);
            if (inputSystemType != null) return (IInteractionInput)Activator.CreateInstance(inputSystemType, key);

#if ENABLE_LEGACY_INPUT_MANAGER
            return new LegacyInteractionInput(key);
#else
            Debug.LogError("Interaction System: no input backend available. Enable the Input System package or the legacy Input Manager, or call Interactor.SetInput with your own IInteractionInput.");
            return null;
#endif
        }
    }
}
