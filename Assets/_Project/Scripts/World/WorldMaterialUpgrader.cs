using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Converts legacy Built-in materials in Flooded Grounds to URP equivalents (Lit, top-wind grass,
/// and water shaders) and tracks runtime-created materials for safe cleanup on reload/exit.
/// </summary>
public static class WorldMaterialUpgrader
{
    private static readonly List<Material> CreatedMaterials = new List<Material>(64);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        CreatedMaterials.Clear();
    }

    public static void ReleaseCreatedMaterials()
    {
        for (int i = 0; i < CreatedMaterials.Count; i++)
        {
            if (CreatedMaterials[i] != null)
            {
                Object.Destroy(CreatedMaterials[i]);
            }
        }
        CreatedMaterials.Clear();
    }

    private static Material Track(Material mat)
    {
        if (mat != null)
        {
            CreatedMaterials.Add(mat);
        }
        return mat;
    }

    public static bool IsWaterObject(Renderer renderer)
    {
        if (renderer == null)
        {
            return false;
        }

        string objName = renderer.gameObject.name;
        if (objName.IndexOf("Syringe", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            objName.IndexOf("Bottle", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            objName.IndexOf("Tank", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            objName.IndexOf("Tower", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            objName.IndexOf("Well", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            objName.IndexOf("Barrel", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return false;
        }

        if (objName.IndexOf("WaterPlane", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            objName.IndexOf("WaterSurface", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return true;
        }

        Material[] mats = renderer.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
        {
            Material m = mats[i];
            if (m == null) continue;
            if (m.shader != null && m.shader.name.IndexOf("Water", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            if (m.name.IndexOf("WaterPlane", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                m.name.IndexOf("PBR_Water", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                m.name.IndexOf("FloodedWater", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsGrassMaterial(string objectName, string materialName)
    {
        return materialName.IndexOf("Grass", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    public static Material BuildRealisticWaterMaterial(Material sourceMat, Shader waterShader)
    {
        if (waterShader == null)
        {
            return null;
        }

        Material mat = Track(new Material(waterShader) { name = "FloodedWater_URP" });
        if (sourceMat != null)
        {
            if (sourceMat.HasProperty("_BumpMap") && sourceMat.GetTexture("_BumpMap") != null)
            {
                mat.SetTexture("_BumpMap", sourceMat.GetTexture("_BumpMap"));
            }
            if (sourceMat.HasProperty("_BumpMap2") && sourceMat.GetTexture("_BumpMap2") != null)
            {
                mat.SetTexture("_BumpMap2", sourceMat.GetTexture("_BumpMap2"));
            }
            else if (sourceMat.HasProperty("_BumpMap") && sourceMat.GetTexture("_BumpMap") != null)
            {
                mat.SetTexture("_BumpMap2", sourceMat.GetTexture("_BumpMap"));
            }
        }

        return mat;
    }

    public static Material BuildTopWindGrassMaterial(Material sourceMat, Shader grassShader)
    {
        if (sourceMat == null || grassShader == null)
        {
            return sourceMat;
        }

        Material windMat = Track(new Material(grassShader)
        {
            name = sourceMat.name + "_TopWindURP",
            enableInstancing = true
        });

        Texture baseTex = sourceMat.HasProperty("_BaseMap") ? sourceMat.GetTexture("_BaseMap") : null;
        if (baseTex == null && sourceMat.HasProperty("_MainTex"))
        {
            baseTex = sourceMat.GetTexture("_MainTex");
        }
        if (baseTex != null)
        {
            windMat.SetTexture("_BaseMap", baseTex);
        }

        Color tint = sourceMat.HasProperty("_BaseColor")
            ? sourceMat.GetColor("_BaseColor")
            : (sourceMat.HasProperty("_Color") ? sourceMat.GetColor("_Color") : Color.white);
        tint = Color.Lerp(tint, new Color(0.66f, 0.79f, 0.52f, 1f), 0.35f);
        windMat.SetColor("_BaseColor", tint);

        float cutoff = sourceMat.HasProperty("_Cutoff") ? sourceMat.GetFloat("_Cutoff") : 0.45f;
        windMat.SetFloat("_Cutoff", Mathf.Clamp(cutoff, 0.25f, 0.65f));
        return windMat;
    }

    public static Material ConvertStandardToUrp(Material mat, Shader urpLit)
    {
        if (mat == null || urpLit == null)
        {
            return mat;
        }

        Material converted = Track(new Material(urpLit)
        {
            name = mat.name + "_URP",
            enableInstancing = true
        });

        if (mat.HasProperty("_MainTex"))
        {
            converted.SetTexture("_BaseMap", mat.GetTexture("_MainTex"));
            converted.SetTextureScale("_BaseMap", mat.GetTextureScale("_MainTex"));
            converted.SetTextureOffset("_BaseMap", mat.GetTextureOffset("_MainTex"));
        }
        if (mat.HasProperty("_BumpMap"))
        {
            Texture bump = mat.GetTexture("_BumpMap");
            if (bump != null)
            {
                converted.SetTexture("_BumpMap", bump);
                converted.EnableKeyword("_NORMALMAP");
            }
        }
        if (mat.HasProperty("_MetallicGlossMap"))
        {
            Texture mg = mat.GetTexture("_MetallicGlossMap");
            if (mg != null)
            {
                converted.SetTexture("_MetallicGlossMap", mg);
                converted.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
        }
        if (mat.HasProperty("_OcclusionMap"))
        {
            Texture occ = mat.GetTexture("_OcclusionMap");
            if (occ != null)
            {
                converted.SetTexture("_OcclusionMap", occ);
                converted.EnableKeyword("_OCCLUSIONMAP");
            }
        }
        if (mat.HasProperty("_Metallic"))
        {
            converted.SetFloat("_Metallic", mat.GetFloat("_Metallic"));
        }
        if (mat.HasProperty("_Glossiness"))
        {
            converted.SetFloat("_Smoothness", mat.GetFloat("_Glossiness"));
        }
        if (mat.HasProperty("_Color"))
        {
            converted.SetColor("_BaseColor", mat.GetColor("_Color"));
        }
        if (mat.HasProperty("_Cull"))
        {
            converted.SetFloat("_Cull", mat.GetFloat("_Cull"));
        }
        if (mat.IsKeywordEnabled("_EMISSION") && mat.HasProperty("_EmissionColor"))
        {
            converted.EnableKeyword("_EMISSION");
            converted.SetColor("_EmissionColor", mat.GetColor("_EmissionColor"));
            if (mat.HasProperty("_EmissionMap") && mat.GetTexture("_EmissionMap") != null)
            {
                converted.SetTexture("_EmissionMap", mat.GetTexture("_EmissionMap"));
            }
        }

        float mode = mat.HasProperty("_Mode") ? mat.GetFloat("_Mode") : 0f;
        bool isCutout = Mathf.Approximately(mode, 1f) || mat.IsKeywordEnabled("_ALPHATEST_ON");
        bool isTransparent = mode >= 1.5f;

        if (isTransparent)
        {
            converted.SetFloat("_Surface", 1f);
            converted.SetFloat("_Blend", 0f);
            converted.SetFloat("_AlphaClip", 0f);
            converted.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            converted.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            converted.SetFloat("_ZWrite", 0f);
            converted.DisableKeyword("_ALPHATEST_ON");
            converted.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            converted.SetOverrideTag("RenderType", "Transparent");
            converted.renderQueue = (int)RenderQueue.Transparent;
        }
        else if (isCutout)
        {
            float cutoff = mat.HasProperty("_Cutoff") ? mat.GetFloat("_Cutoff") : 0.45f;
            converted.SetFloat("_AlphaClip", 1f);
            converted.SetFloat("_Cutoff", cutoff);
            converted.EnableKeyword("_ALPHATEST_ON");
            converted.SetOverrideTag("RenderType", "TransparentCutout");
            converted.renderQueue = (int)RenderQueue.AlphaTest;
        }
        else
        {
            converted.SetFloat("_AlphaClip", 0f);
            converted.DisableKeyword("_ALPHATEST_ON");
        }

        return converted;
    }

    public static Material CreateTerrainMaterial(Shader urpTerrain)
    {
        return Track(new Material(urpTerrain) { name = "FloodedTerrain_URP" });
    }
}
