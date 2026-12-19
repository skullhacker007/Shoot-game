using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.Scripting;

[assembly: AlwaysLinkAssembly]

namespace Conquerror.Interaction
{
    [Preserve]
    public sealed class InputSystemInteractionInput : IInteractionInput
    {
        readonly InteractKey key;

        [Preserve]
        public InputSystemInteractionInput(InteractKey key)
        {
            this.key = key;
        }

        public string InteractLabel => InteractKeyInfo.GetLabel(key);

        public bool InteractPressed
        {
            get
            {
                ButtonControl control = GetControl();
                if (control != null && control.wasPressedThisFrame) return true;
                Gamepad pad = Gamepad.current;
                return pad != null && pad.buttonNorth.wasPressedThisFrame;
            }
        }

        public bool InteractHeld
        {
            get
            {
                ButtonControl control = GetControl();
                if (control != null && control.isPressed) return true;
                Gamepad pad = Gamepad.current;
                return pad != null && pad.buttonNorth.isPressed;
            }
        }

        ButtonControl GetControl()
        {
            if (key == InteractKey.MouseLeft) return Mouse.current != null ? Mouse.current.leftButton : null;
            if (key == InteractKey.MouseRight) return Mouse.current != null ? Mouse.current.rightButton : null;

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return null;

            switch (key)
            {
                case InteractKey.E: return keyboard.eKey;
                case InteractKey.F: return keyboard.fKey;
                case InteractKey.G: return keyboard.gKey;
                case InteractKey.Q: return keyboard.qKey;
                case InteractKey.R: return keyboard.rKey;
                case InteractKey.T: return keyboard.tKey;
                case InteractKey.X: return keyboard.xKey;
                case InteractKey.Space: return keyboard.spaceKey;
                case InteractKey.Enter: return keyboard.enterKey;
                default: return keyboard.eKey;
            }
        }
    }
}
