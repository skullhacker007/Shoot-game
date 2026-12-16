#if ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine;

namespace Conquerror.Interaction
{
    public sealed class LegacyInteractionInput : IInteractionInput
    {
        readonly InteractKey key;
        readonly KeyCode code;

        public LegacyInteractionInput(InteractKey key)
        {
            this.key = key;
            code = InteractKeyInfo.ToKeyCode(key);
        }

        public bool InteractPressed => Input.GetKeyDown(code);
        public bool InteractHeld => Input.GetKey(code);
        public string InteractLabel => InteractKeyInfo.GetLabel(key);
    }
}
#endif
