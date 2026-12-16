using UnityEngine;

namespace Conquerror.Interaction
{
    public enum InteractKey
    {
        E,
        F,
        G,
        Q,
        R,
        T,
        X,
        Space,
        Enter,
        MouseLeft,
        MouseRight
    }

    public static class InteractKeyInfo
    {
        public static string GetLabel(InteractKey key)
        {
            switch (key)
            {
                case InteractKey.MouseLeft: return "LMB";
                case InteractKey.MouseRight: return "RMB";
                default: return key.ToString();
            }
        }

        public static KeyCode ToKeyCode(InteractKey key)
        {
            switch (key)
            {
                case InteractKey.E: return KeyCode.E;
                case InteractKey.F: return KeyCode.F;
                case InteractKey.G: return KeyCode.G;
                case InteractKey.Q: return KeyCode.Q;
                case InteractKey.R: return KeyCode.R;
                case InteractKey.T: return KeyCode.T;
                case InteractKey.X: return KeyCode.X;
                case InteractKey.Space: return KeyCode.Space;
                case InteractKey.Enter: return KeyCode.Return;
                case InteractKey.MouseLeft: return KeyCode.Mouse0;
                case InteractKey.MouseRight: return KeyCode.Mouse1;
                default: return KeyCode.E;
            }
        }
    }
}
