using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Lightweight contact blob shadow quad placed beneath characters and zombies
/// so actors stay visually grounded even when directional shadow maps are disabled.
/// Uses a single shared procedural texture and material across all instances.
/// </summary>
public sealed class BlobShadow : MonoBehaviour
{
    private static Material sharedMaterial;
    private static Texture2D sharedTexture;
    private static Mesh sharedQuadMesh;

    [SerializeField] private float radius = 0.55f;
    [SerializeField] private float maxProbeHeight = 2.6f;

    private Transform shadowTransform;
    private Renderer shadowRenderer;
    private float nextUpdateTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        if (sharedMaterial != null) { Destroy(sharedMaterial); }
        if (sharedTexture != null) { Destroy(sharedTexture); }
        sharedMaterial = null;
        sharedTexture = null;
        sharedQuadMesh = null;
    }

    public static BlobShadow Attach(GameObject target, float radius = 0.55f)
    {
        if (target == null)
        {
            return null;
        }

        BlobShadow existing = target.GetComponent<BlobShadow>();
        if (existing != null)
        {
            existing.radius = radius;
            return existing;
        }

        BlobShadow bs = target.AddComponent<BlobShadow>();
        bs.radius = radius;
        return bs;
    }

    private void Awake()
    {
        EnsureSharedResources();

        GameObject quad = new GameObject("BlobShadow");
        shadowTransform = quad.transform;
        shadowTransform.SetParent(transform, false);
        shadowTransform.localPosition = new Vector3(0f, 0.03f, 0f);
        shadowTransform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        shadowTransform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);

        MeshFilter mf = quad.AddComponent<MeshFilter>();
        mf.sharedMesh = sharedQuadMesh;

        shadowRenderer = quad.AddComponent<MeshRenderer>();
        shadowRenderer.sharedMaterial = sharedMaterial;
        shadowRenderer.shadowCastingMode = ShadowCastingMode.Off;
        shadowRenderer.receiveShadows = false;
        shadowRenderer.lightProbeUsage = LightProbeUsage.Off;
        shadowRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

        nextUpdateTime = Time.time + Random.Range(0f, 0.08f);
    }

    private void LateUpdate()
    {
        if (shadowTransform == null || shadowRenderer == null || Time.time < nextUpdateTime)
        {
            return;
        }

        nextUpdateTime = Time.time + 0.06f;
        Vector3 origin = transform.position + Vector3.up * 0.45f;
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, maxProbeHeight, GameLayers.EnvironmentMask, QueryTriggerInteraction.Ignore))
        {
            float height = Mathf.Max(0f, transform.position.y - hit.point.y);
            float scaleFactor = Mathf.Clamp(1f - height * 0.22f, 0.45f, 1f);
            shadowTransform.position = hit.point + hit.normal * 0.03f;
            Vector3 upHint = Mathf.Abs(Vector3.Dot(hit.normal, Vector3.forward)) > 0.95f ? Vector3.up : Vector3.forward;
            shadowTransform.rotation = Quaternion.LookRotation(-hit.normal, upHint);
            shadowTransform.localScale = new Vector3(radius * 2f * scaleFactor, radius * 2f * scaleFactor, 1f);
            if (!shadowRenderer.enabled)
            {
                shadowRenderer.enabled = true;
            }
        }
        else if (shadowRenderer.enabled)
        {
            shadowRenderer.enabled = false;
        }
    }

    private static void EnsureSharedResources()
    {
        if (sharedQuadMesh == null)
        {
            GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
            sharedQuadMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
        }

        if (sharedTexture == null)
        {
            const int size = 64;
            sharedTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "BlobShadowTex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };

            Color32[] px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(1f - d);
                    alpha = alpha * alpha * 0.42f;
                    px[y * size + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            sharedTexture.SetPixels32(px);
            sharedTexture.Apply(false, true);
        }

        if (sharedMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader == null)
            {
                return;
            }
            sharedMaterial = new Material(shader) { name = "SharedBlobShadowMat" };
            if (sharedMaterial.HasProperty("_BaseMap")) sharedMaterial.SetTexture("_BaseMap", sharedTexture);
            if (sharedMaterial.HasProperty("_MainTex")) sharedMaterial.SetTexture("_MainTex", sharedTexture);
            if (sharedMaterial.HasProperty("_BaseColor")) sharedMaterial.SetColor("_BaseColor", Color.white);
            if (sharedMaterial.HasProperty("_Surface")) sharedMaterial.SetFloat("_Surface", 1f);
            if (sharedMaterial.HasProperty("_Blend")) sharedMaterial.SetFloat("_Blend", 0f);
            if (sharedMaterial.HasProperty("_SrcBlend")) sharedMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (sharedMaterial.HasProperty("_DstBlend")) sharedMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (sharedMaterial.HasProperty("_ZWrite")) sharedMaterial.SetFloat("_ZWrite", 0f);
            sharedMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            sharedMaterial.renderQueue = (int)RenderQueue.Transparent - 10;
        }
    }
}
