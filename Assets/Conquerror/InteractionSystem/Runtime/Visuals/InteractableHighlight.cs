using UnityEngine;

namespace Conquerror.Interaction
{
    [RequireComponent(typeof(Interactable))]
    public class InteractableHighlight : MonoBehaviour
    {
        [SerializeField] Color highlightColor = new Color(1f, 0.85f, 0.3f, 1f);
        [SerializeField, Range(0f, 1f)] float strength = 0.45f;
        [SerializeField] Renderer[] renderers;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        Interactable interactable;
        MaterialPropertyBlock block;
        Renderer[] targets;

        void Awake()
        {
            interactable = GetComponent<Interactable>();
            block = new MaterialPropertyBlock();
            targets = renderers != null && renderers.Length > 0 ? renderers : GetComponentsInChildren<Renderer>();
        }

        void OnEnable()
        {
            interactable.FocusGained += HandleGained;
            interactable.FocusLost += HandleLost;
        }

        void OnDisable()
        {
            interactable.FocusGained -= HandleGained;
            interactable.FocusLost -= HandleLost;
            Apply(false);
        }

        void HandleGained(Interactor interactor)
        {
            Apply(true);
        }

        void HandleLost(Interactor interactor)
        {
            Apply(false);
        }

        void Apply(bool on)
        {
            if (targets == null) return;

            for (int r = 0; r < targets.Length; r++)
            {
                Renderer target = targets[r];
                if (target == null) continue;

                Material[] materials = target.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material material = materials[i];
                    if (material == null) continue;

                    if (!on)
                    {
                        target.GetPropertyBlock(block, i);
                        if (material.HasProperty(BaseColorId)) block.SetColor(BaseColorId, material.GetColor(BaseColorId));
                        if (material.HasProperty(ColorId)) block.SetColor(ColorId, material.GetColor(ColorId));
                        target.SetPropertyBlock(block, i);
                        continue;
                    }

                    target.GetPropertyBlock(block, i);
                    Tint(material, BaseColorId);
                    Tint(material, ColorId);
                    target.SetPropertyBlock(block, i);
                }
            }
        }

        void Tint(Material material, int propertyId)
        {
            if (!material.HasProperty(propertyId)) return;
            block.SetColor(propertyId, Color.Lerp(material.GetColor(propertyId), highlightColor, strength));
        }
    }
}
