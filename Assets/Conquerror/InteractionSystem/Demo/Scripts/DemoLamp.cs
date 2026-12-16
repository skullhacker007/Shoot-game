using UnityEngine;

namespace Conquerror.Interaction.Demo
{
    public class DemoLamp : MonoBehaviour
    {
        public Light lamp;
        public Renderer bulb;
        public Color onColor = new Color(1f, 0.9f, 0.5f, 1f);
        public Color offColor = new Color(0.25f, 0.25f, 0.25f, 1f);

        void Start()
        {
            SetOn(lamp != null && lamp.enabled);
        }

        public void SetOn(bool on)
        {
            if (lamp != null) lamp.enabled = on;
            if (bulb != null) bulb.material.color = on ? onColor : offColor;
        }
    }
}
