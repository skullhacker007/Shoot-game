using UnityEngine;

namespace Conquerror.Interaction.Demo
{
    public class DemoNpc : MonoBehaviour
    {
        public DemoToast toast;
        [TextArea] public string line = "NPC: Hello! A dialogue system would start here.";

        public void Talk()
        {
            if (toast != null) toast.Show(line);
        }
    }
}
