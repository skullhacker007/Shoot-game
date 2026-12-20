using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Shared AAA post-apocalyptic survival theme tokens, TMP font loaders,
/// 9-sliced procedural UI panel sprites, gradients, and SDF vector icons
/// used across all three startup menu pages.
/// </summary>
public sealed class StartupMenuTheme : IDisposable
{
    private const string HeroFontResourcePath = "Fonts & Materials/Anton SDF";
    private const string DisplayFontResourcePath = "Fonts & Materials/Oswald Bold SDF";
    private const string BodyFontResourcePath = "Fonts & Materials/Roboto-Bold SDF";

    // Palette tokens: dark survival atmosphere (obsidian, storm slate, blood crimson, tactical amber)
    public static readonly Color VoidBackground = new Color(0.031f, 0.039f, 0.051f, 1f);
    public static readonly Color SurfaceDark = new Color(0.055f, 0.071f, 0.094f, 0.90f);
    public static readonly Color SurfaceCard = new Color(0.075f, 0.096f, 0.125f, 0.92f);
    public static readonly Color SurfaceCardSelected = new Color(0.105f, 0.132f, 0.172f, 0.96f);
    public static readonly Color SurfaceCardDisabled = new Color(0.052f, 0.064f, 0.082f, 0.78f);
    public static readonly Color SurfaceInput = new Color(0.045f, 0.058f, 0.078f, 0.96f);

    public static readonly Color PrimaryCrimson = new Color(0.73f, 0.16f, 0.14f, 1f);
    public static readonly Color PrimaryCrimsonHover = new Color(0.84f, 0.21f, 0.18f, 1f);
    public static readonly Color PrimaryCrimsonPressed = new Color(0.55f, 0.11f, 0.10f, 1f);
    public static readonly Color PrimaryCrimsonBorder = new Color(0.94f, 0.36f, 0.31f, 0.90f);

    public static readonly Color AccentAmber = new Color(0.90f, 0.61f, 0.16f, 1f);
    public static readonly Color AccentAmberSoft = new Color(0.90f, 0.61f, 0.16f, 0.22f);
    public static readonly Color AvailableGreen = new Color(0.22f, 0.76f, 0.45f, 1f);
    public static readonly Color AvailableGreenSoft = new Color(0.11f, 0.34f, 0.21f, 0.55f);

    public static readonly Color BorderSubtle = new Color(1f, 1f, 1f, 0.14f);
    public static readonly Color BorderHover = new Color(0.90f, 0.61f, 0.16f, 0.55f);
    public static readonly Color BorderDisabled = new Color(1f, 1f, 1f, 0.06f);

    public static readonly Color TextPrimary = new Color(0.95f, 0.96f, 0.97f, 1f);
    public static readonly Color TextSecondary = new Color(0.64f, 0.70f, 0.77f, 1f);
    public static readonly Color TextMuted = new Color(0.42f, 0.47f, 0.54f, 1f);
    public static readonly Color TextDisabled = new Color(0.36f, 0.40f, 0.46f, 1f);

    public TMP_FontAsset HeroFont { get; }
    public TMP_FontAsset DisplayFont { get; }
    public TMP_FontAsset BodyFont { get; }

    public Sprite RoundedPanelSprite { get; }
    public Sprite RoundedBorderSprite { get; }
    public Sprite PillSprite { get; }

    public Sprite SinglePlayerIcon { get; }
    public Sprite MultiplayerIcon { get; }
    public Sprite LockIcon { get; }
    public Sprite SurvivorTagIcon { get; }
    public Sprite PlayChevronIcon { get; }
    public Sprite BackChevronIcon { get; }
    public Sprite LoadingReticleIcon { get; }
    public Sprite ClawSlashIcon { get; }
    public Sprite BiohazardIcon { get; }
    public Sprite ExitDoorIcon { get; }
    public Sprite CheckIcon { get; }
    public Sprite RadioTowerIcon { get; }
    public Sprite CrosshairIcon { get; }

    public Texture2D PosterScrimTexture { get; }
    public Texture2D RadialVignetteTexture { get; }
    public Texture2D ProgressFillTexture { get; }
    public Texture2D CrimsonButtonTexture { get; }
    public Texture2D SoloCardAmberGlowTexture { get; }

    private readonly List<UnityEngine.Object> ownedAssets = new List<UnityEngine.Object>();

    public StartupMenuTheme()
    {
        DisplayFont = Resources.Load<TMP_FontAsset>(DisplayFontResourcePath)
            ?? Resources.Load<TMP_FontAsset>(BodyFontResourcePath)
            ?? TMP_Settings.defaultFontAsset;

        HeroFont = Resources.Load<TMP_FontAsset>(HeroFontResourcePath)
            ?? DisplayFont;

        BodyFont = Resources.Load<TMP_FontAsset>(BodyFontResourcePath)
            ?? TMP_Settings.defaultFontAsset
            ?? DisplayFont;

        RoundedPanelSprite = BuildSlicedRoundedRect("MenuRoundedPanel", 64, 10f, 0f, false);
        RoundedBorderSprite = BuildSlicedRoundedRect("MenuRoundedBorder", 64, 10f, 2.2f, true);
        PillSprite = BuildSlicedRoundedRect("MenuPill", 48, 22f, 0f, false);

        SinglePlayerIcon = BuildIconSprite("IconSinglePlayer", 128, EvaluateSinglePlayerIcon);
        MultiplayerIcon = BuildIconSprite("IconMultiplayer", 128, EvaluateMultiplayerIcon);
        LockIcon = BuildIconSprite("IconLock", 64, EvaluateLockIcon);
        SurvivorTagIcon = BuildIconSprite("IconSurvivorTag", 64, EvaluateSurvivorTagIcon);
        PlayChevronIcon = BuildIconSprite("IconPlayChevron", 64, EvaluatePlayChevronIcon);
        BackChevronIcon = BuildIconSprite("IconBackChevron", 64, EvaluateBackChevronIcon);
        LoadingReticleIcon = BuildIconSprite("IconLoadingReticle", 128, EvaluateLoadingReticleIcon);
        ClawSlashIcon = BuildIconSprite("IconClawSlash", 128, EvaluateClawSlashIcon);
        BiohazardIcon = BuildIconSprite("IconBiohazard", 96, EvaluateBiohazardIcon);
        ExitDoorIcon = BuildIconSprite("IconExitDoor", 64, EvaluateExitDoorIcon);
        CheckIcon = BuildIconSprite("IconCheck", 64, EvaluateCheckIcon);
        RadioTowerIcon = BuildIconSprite("IconRadioTower", 64, EvaluateRadioTowerIcon);
        CrosshairIcon = BuildIconSprite("IconCrosshair", 64, EvaluateCrosshairIcon);

        PosterScrimTexture = BuildPosterScrimTexture(512, 256);
        RadialVignetteTexture = BuildRadialVignetteTexture(256, 256);
        ProgressFillTexture = BuildProgressGradientTexture(256, 8);
        CrimsonButtonTexture = BuildCrimsonButtonTexture(64, 64);
        SoloCardAmberGlowTexture = BuildSoloCardGlowTexture(256, 128);
    }

    public void Dispose()
    {
        for (int i = 0; i < ownedAssets.Count; i++)
        {
            if (ownedAssets[i] != null)
            {
                UnityEngine.Object.Destroy(ownedAssets[i]);
            }
        }
        ownedAssets.Clear();
    }

    private T Track<T>(T asset) where T : UnityEngine.Object
    {
        if (asset != null)
        {
            ownedAssets.Add(asset);
        }
        return asset;
    }

    private Sprite BuildSlicedRoundedRect(string spriteName, int size, float cornerRadiusPx, float strokePx, bool borderOnly)
    {
        Texture2D tex = Track(new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = spriteName + "Tex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        });

        Color32[] pixels = new Color32[size * size];
        float half = size * 0.5f;
        float radius = Mathf.Min(cornerRadiusPx, half - 2f);

        for (int py = 0; py < size; py++)
        {
            float y = (py + 0.5f) - half;
            for (int px = 0; px < size; px++)
            {
                float x = (px + 0.5f) - half;
                float d = SignedBoxPx(x, y, half - 1f, half - 1f, radius);
                float alpha;
                if (borderOnly)
                {
                    float outer = Mathf.Clamp01(0.5f - d);
                    float inner = Mathf.Clamp01(0.5f - (d + strokePx));
                    alpha = Mathf.Clamp01(outer - inner);
                }
                else
                {
                    alpha = Mathf.Clamp01(0.5f - d);
                }

                pixels[py * size + px] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);

        int border = Mathf.Clamp(Mathf.CeilToInt(cornerRadiusPx + 4f), 8, size / 2 - 2);
        Sprite sprite = Track(Sprite.Create(
            tex,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            100f,
            0u,
            SpriteMeshType.FullRect,
            new Vector4(border, border, border, border)));
        sprite.name = spriteName;
        return sprite;
    }

    private Sprite BuildIconSprite(string spriteName, int size, Func<float, float, float> signedDist)
    {
        Texture2D tex = Track(new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = spriteName + "Tex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        });

        Color32[] pixels = new Color32[size * size];
        float aa = 2.6f / size;

        for (int py = 0; py < size; py++)
        {
            float ny = ((py + 0.5f) / size) * 2f - 1f;
            for (int px = 0; px < size; px++)
            {
                float nx = ((px + 0.5f) / size) * 2f - 1f;
                float d = signedDist(nx, ny);
                float alpha = Mathf.Clamp01(0.5f - d / aa);
                pixels[py * size + px] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);

        Sprite sprite = Track(Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f));
        sprite.name = spriteName;
        return sprite;
    }

    private Texture2D BuildPosterScrimTexture(int width, int height)
    {
        Texture2D tex = Track(new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "PosterScrimTex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        });

        Color32[] pixels = new Color32[width * height];
        for (int py = 0; py < height; py++)
        {
            float v = (py + 0.5f) / height;
            float bottomFade = Mathf.Pow(1f - Mathf.Clamp01(v / 0.42f), 1.6f) * 0.65f;
            float topFade = Mathf.Pow(Mathf.Clamp01((v - 0.78f) / 0.22f), 1.5f) * 0.45f;

            for (int px = 0; px < width; px++)
            {
                float u = (px + 0.5f) / width;
                float leftFade = Mathf.Pow(1f - Mathf.Clamp01(u / 0.58f), 1.35f) * 0.88f;
                float rightEdge = Mathf.Pow(Mathf.Clamp01((u - 0.82f) / 0.18f), 1.6f) * 0.35f;

                float alpha = Mathf.Clamp01(Mathf.Max(leftFade, Mathf.Max(bottomFade, Mathf.Max(topFade, rightEdge))));
                pixels[py * width + px] = new Color32(7, 9, 13, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private Texture2D BuildRadialVignetteTexture(int width, int height)
    {
        Texture2D tex = Track(new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "MenuVignetteTex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        });

        Color32[] pixels = new Color32[width * height];
        for (int py = 0; py < height; py++)
        {
            float ny = ((py + 0.5f) / height) * 2f - 1f;
            for (int px = 0; px < width; px++)
            {
                float nx = ((px + 0.5f) / width) * 2f - 1f;
                float dist = Mathf.Sqrt(nx * nx * 0.72f + ny * ny);
                float bottomDarken = Mathf.Pow(1f - Mathf.Clamp01(py / (height * 0.38f)), 1.5f) * 0.55f;
                float alpha = Mathf.Clamp01(Mathf.Max(0.34f + Mathf.SmoothStep(0.30f, 1.25f, dist) * 0.54f, bottomDarken));
                pixels[py * width + px] = new Color32(7, 9, 13, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private Texture2D BuildProgressGradientTexture(int width, int height)
    {
        Texture2D tex = Track(new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "LoadingProgressGradientTex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        });

        Color32[] pixels = new Color32[width * height];
        for (int px = 0; px < width; px++)
        {
            float t = (px + 0.5f) / width;
            Color c = Color.Lerp(PrimaryCrimson, AccentAmber, Mathf.SmoothStep(0.15f, 1f, t));
            Color32 c32 = c;
            for (int py = 0; py < height; py++)
            {
                pixels[py * width + px] = c32;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private Texture2D BuildCrimsonButtonTexture(int width, int height)
    {
        Texture2D tex = Track(new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "CrimsonButtonGradientTex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        });

        Color32[] pixels = new Color32[width * height];
        Color topColor = new Color(0.92f, 0.24f, 0.20f, 1f);
        Color bottomColor = new Color(0.58f, 0.11f, 0.10f, 1f);

        for (int py = 0; py < height; py++)
        {
            float v = (py + 0.5f) / height;
            Color row = Color.Lerp(bottomColor, topColor, Mathf.SmoothStep(0f, 1f, v));
            if (v > 0.88f)
            {
                row = Color.Lerp(row, new Color(1f, 0.56f, 0.48f, 1f), (v - 0.88f) * 2.5f);
            }
            Color32 c32 = row;
            for (int px = 0; px < width; px++)
            {
                pixels[py * width + px] = c32;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private Texture2D BuildSoloCardGlowTexture(int width, int height)
    {
        Texture2D tex = Track(new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "SoloCardAmberGlowTex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        });

        Color32[] pixels = new Color32[width * height];
        for (int py = 0; py < height; py++)
        {
            float v = (py + 0.5f) / height;
            for (int px = 0; px < width; px++)
            {
                float u = (px + 0.5f) / width;
                float dist = Vector2.Distance(new Vector2(u * 1.15f, v * 0.9f), new Vector2(0.16f, 0.50f));
                float glow = Mathf.Exp(-dist * 3.1f);
                float leftDark = Mathf.Lerp(0.92f, 0.96f, u);
                Color baseCol = new Color(0.055f, 0.072f, 0.095f, leftDark);
                Color amber = new Color(0.94f, 0.62f, 0.14f, 0.85f);
                Color c = Color.Lerp(baseCol, amber, glow * 0.58f);
                c.a = Mathf.Clamp01(Mathf.Lerp(0.92f, 0.78f, u) + glow * 0.12f);
                pixels[py * width + px] = c;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static float EvaluateSinglePlayerIcon(float x, float y)
    {
        // Outer tactical frame ring with cardinal notches
        float ring = Mathf.Abs(Vector2.Distance(new Vector2(x, y), Vector2.zero) - 0.80f) - 0.045f;
        float gapH = SignedBox(x, y, 0.95f, 0.14f, 0f);
        float gapV = SignedBox(x, y, 0.14f, 0.95f, 0f);
        ring = Mathf.Max(ring, -Mathf.Min(gapH, gapV));

        // Lone survivor silhouette (head + tactical torso)
        float head = Vector2.Distance(new Vector2(x, y), new Vector2(0f, 0.28f)) - 0.19f;
        float torso = SignedBox(x, y + 0.25f, 0.34f, 0.27f, 0.16f);
        float clipBottom = -(y + 0.50f);
        torso = Mathf.Max(torso, clipBottom);

        return Mathf.Min(ring, Mathf.Min(head, torso));
    }

    private static float EvaluateMultiplayerIcon(float x, float y)
    {
        // Left & right squad silhouettes + foreground lead survivor
        float leadHead = Vector2.Distance(new Vector2(x, y), new Vector2(0f, 0.20f)) - 0.16f;
        float leadTorso = Mathf.Max(SignedBox(x, y + 0.26f, 0.27f, 0.24f, 0.13f), -(y + 0.48f));

        float leftHead = Vector2.Distance(new Vector2(x, y), new Vector2(-0.44f, 0.08f)) - 0.125f;
        float leftTorso = Mathf.Max(SignedBox(x + 0.44f, y + 0.30f, 0.20f, 0.19f, 0.10f), -(y + 0.48f));

        float rightHead = Vector2.Distance(new Vector2(x, y), new Vector2(0.44f, 0.08f)) - 0.125f;
        float rightTorso = Mathf.Max(SignedBox(x - 0.44f, y + 0.30f, 0.20f, 0.19f, 0.10f), -(y + 0.48f));

        // Subtle network signal arcs overhead
        float arc1 = Mathf.Abs(Vector2.Distance(new Vector2(x, y), new Vector2(0f, 0.20f)) - 0.46f) - 0.032f;
        float arc2 = Mathf.Abs(Vector2.Distance(new Vector2(x, y), new Vector2(0f, 0.20f)) - 0.64f) - 0.032f;
        float arcMask = Mathf.Max(-(y - 0.44f), Mathf.Abs(x) - 0.42f);
        float arcs = Mathf.Max(Mathf.Min(arc1, arc2), arcMask);

        float figures = Mathf.Min(Mathf.Min(leadHead, leadTorso), Mathf.Min(Mathf.Min(leftHead, leftTorso), Mathf.Min(rightHead, rightTorso)));
        return Mathf.Min(figures, arcs);
    }

    private static float EvaluateLockIcon(float x, float y)
    {
        float body = SignedBox(x, y + 0.22f, 0.46f, 0.34f, 0.09f);
        float shackleOuter = Vector2.Distance(new Vector2(x, y - 0.16f), Vector2.zero) - 0.32f;
        float shackleInner = Vector2.Distance(new Vector2(x, y - 0.16f), Vector2.zero) - 0.18f;
        float shackle = Mathf.Max(Mathf.Max(shackleOuter, -shackleInner), -(y - 0.10f));
        float stemL = SignedBox(x + 0.25f, y - 0.02f, 0.07f, 0.16f, 0.02f);
        float stemR = SignedBox(x - 0.25f, y - 0.02f, 0.07f, 0.16f, 0.02f);
        float keyhole = Vector2.Distance(new Vector2(x, y + 0.20f), Vector2.zero) - 0.085f;
        return Mathf.Max(Mathf.Min(body, Mathf.Min(shackle, Mathf.Min(stemL, stemR))), -keyhole);
    }

    private static float EvaluateSurvivorTagIcon(float x, float y)
    {
        float card = SignedBox(x, y, 0.72f, 0.50f, 0.10f);
        float cardHollow = SignedBox(x, y, 0.60f, 0.38f, 0.06f);
        float frame = Mathf.Max(card, -cardHollow);

        float head = Vector2.Distance(new Vector2(x + 0.26f, y - 0.07f), Vector2.zero) - 0.11f;
        float shoulders = SignedBox(x + 0.26f, y + 0.16f, 0.17f, 0.10f, 0.06f);
        float line1 = SignedBox(x - 0.18f, y - 0.10f, 0.24f, 0.045f, 0.02f);
        float line2 = SignedBox(x - 0.14f, y + 0.10f, 0.20f, 0.045f, 0.02f);

        return Mathf.Min(frame, Mathf.Min(Mathf.Min(head, shoulders), Mathf.Min(line1, line2)));
    }

    private static float EvaluatePlayChevronIcon(float x, float y)
    {
        Vector2[] tri =
        {
            new Vector2(-0.34f, 0.56f),
            new Vector2(0.52f, 0f),
            new Vector2(-0.34f, -0.56f),
        };
        return SignedPolygonDistance(new Vector2(x, y), tri);
    }

    private static float EvaluateBackChevronIcon(float x, float y)
    {
        float armTop = SignedCapsule(x, y, new Vector2(0.24f, 0.44f), new Vector2(-0.26f, 0f), 0.09f);
        float armBot = SignedCapsule(x, y, new Vector2(-0.26f, 0f), new Vector2(0.24f, -0.44f), 0.09f);
        return Mathf.Min(armTop, armBot);
    }

    private static float EvaluateLoadingReticleIcon(float x, float y)
    {
        float outerRing = Mathf.Abs(Vector2.Distance(new Vector2(x, y), Vector2.zero) - 0.80f) - 0.04f;
        float gapH = SignedBox(x, y, 0.95f, 0.16f, 0f);
        float gapV = SignedBox(x, y, 0.16f, 0.95f, 0f);
        outerRing = Mathf.Max(outerRing, -Mathf.Min(gapH, gapV));

        float innerRing = Mathf.Abs(Vector2.Distance(new Vector2(x, y), Vector2.zero) - 0.48f) - 0.028f;
        float dot = Vector2.Distance(new Vector2(x, y), Vector2.zero) - 0.09f;
        return Mathf.Min(outerRing, Mathf.Min(innerRing, dot));
    }

    private static float EvaluateClawSlashIcon(float x, float y)
    {
        float s1 = SignedTaperedSlash(x, y, new Vector2(-0.70f, -0.58f), new Vector2(-0.18f, 0.72f), 0.075f);
        float s2 = SignedTaperedSlash(x, y, new Vector2(-0.28f, -0.78f), new Vector2(0.32f, 0.82f), 0.095f);
        float s3 = SignedTaperedSlash(x, y, new Vector2(0.24f, -0.66f), new Vector2(0.76f, 0.56f), 0.072f);
        return Mathf.Min(s1, Mathf.Min(s2, s3));
    }

    private static float SignedTaperedSlash(float x, float y, Vector2 a, Vector2 b, float maxHalfWidth)
    {
        Vector2 pa = new Vector2(x, y) - a;
        Vector2 ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(1e-6f, Vector2.Dot(ba, ba)));
        float taper = Mathf.Sin(h * Mathf.PI);
        float r = maxHalfWidth * taper;
        return (pa - ba * h).magnitude - r;
    }

    private static float EvaluateBiohazardIcon(float x, float y)
    {
        float d = 10f;
        Vector2 p = new Vector2(x, y);
        for (int i = 0; i < 3; i++)
        {
            float ang = Mathf.PI * 0.5f + i * (Mathf.PI * 2f / 3f);
            Vector2 outerC = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 0.42f;
            Vector2 innerC = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 0.56f;
            float lobe = Vector2.Distance(p, outerC) - 0.36f;
            float cutout = Vector2.Distance(p, innerC) - 0.28f;
            float crescent = Mathf.Max(lobe, -cutout);
            d = Mathf.Min(d, crescent);
        }
        float centerRing = Mathf.Abs(p.magnitude - 0.26f) - 0.055f;
        float centerHole = p.magnitude - 0.14f;
        d = Mathf.Max(Mathf.Min(d, centerRing), -centerHole);
        return d;
    }

    private static float EvaluateExitDoorIcon(float x, float y)
    {
        float frame = Mathf.Max(SignedBox(x + 0.16f, y, 0.52f, 0.68f, 0.08f), -SignedBox(x + 0.16f, y, 0.38f, 0.54f, 0.04f));
        float openCut = SignedBox(x - 0.36f, y, 0.18f, 0.34f, 0f);
        frame = Mathf.Max(frame, -openCut);
        float shaft = SignedCapsule(x, y, new Vector2(-0.08f, 0f), new Vector2(0.58f, 0f), 0.075f);
        float tipTop = SignedCapsule(x, y, new Vector2(0.32f, 0.26f), new Vector2(0.62f, 0f), 0.075f);
        float tipBot = SignedCapsule(x, y, new Vector2(0.32f, -0.26f), new Vector2(0.62f, 0f), 0.075f);
        return Mathf.Min(frame, Mathf.Min(shaft, Mathf.Min(tipTop, tipBot)));
    }

    private static float EvaluateCheckIcon(float x, float y)
    {
        float a = SignedCapsule(x, y, new Vector2(-0.56f, 0.02f), new Vector2(-0.14f, -0.40f), 0.13f);
        float b = SignedCapsule(x, y, new Vector2(-0.14f, -0.40f), new Vector2(0.58f, 0.44f), 0.13f);
        return Mathf.Min(a, b);
    }

    private static float EvaluateRadioTowerIcon(float x, float y)
    {
        Vector2 p = new Vector2(x, y);
        float center = Vector2.Distance(p, new Vector2(0f, 0.18f)) - 0.11f;
        float legL = SignedCapsule(x, y, new Vector2(0f, 0.18f), new Vector2(-0.32f, -0.72f), 0.055f);
        float legR = SignedCapsule(x, y, new Vector2(0f, 0.18f), new Vector2(0.32f, -0.72f), 0.055f);
        float bar = SignedCapsule(x, y, new Vector2(-0.18f, -0.34f), new Vector2(0.18f, -0.34f), 0.045f);
        float wave1 = Mathf.Abs(Vector2.Distance(p, new Vector2(0f, 0.18f)) - 0.36f) - 0.045f;
        float wave2 = Mathf.Abs(Vector2.Distance(p, new Vector2(0f, 0.18f)) - 0.62f) - 0.045f;
        float sideCut = -(Mathf.Abs(x) - 0.16f);
        float topCut = -(y + 0.14f);
        float waves = Mathf.Max(Mathf.Min(wave1, wave2), Mathf.Max(sideCut, topCut));
        return Mathf.Min(Mathf.Min(center, waves), Mathf.Min(legL, Mathf.Min(legR, bar)));
    }

    private static float EvaluateCrosshairIcon(float x, float y)
    {
        float ring = Mathf.Abs(Vector2.Distance(new Vector2(x, y), Vector2.zero) - 0.54f) - 0.06f;
        float tickT = SignedCapsule(x, y, new Vector2(0f, 0.36f), new Vector2(0f, 0.80f), 0.055f);
        float tickB = SignedCapsule(x, y, new Vector2(0f, -0.36f), new Vector2(0f, -0.80f), 0.055f);
        float tickL = SignedCapsule(x, y, new Vector2(-0.36f, 0f), new Vector2(-0.80f, 0f), 0.055f);
        float tickR = SignedCapsule(x, y, new Vector2(0.36f, 0f), new Vector2(0.80f, 0f), 0.055f);
        float dot = Vector2.Distance(new Vector2(x, y), Vector2.zero) - 0.11f;
        return Mathf.Min(Mathf.Min(ring, dot), Mathf.Min(Mathf.Min(tickT, tickB), Mathf.Min(tickL, tickR)));
    }

    private static float SignedBox(float x, float y, float halfW, float halfH, float radius)
    {
        float dx = Mathf.Abs(x) - (halfW - radius);
        float dy = Mathf.Abs(y) - (halfH - radius);
        float outDist = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f));
        float inDist = Mathf.Min(Mathf.Max(dx, dy), 0f);
        return outDist + inDist - radius;
    }

    private static float SignedBoxPx(float x, float y, float halfW, float halfH, float radius)
    {
        return SignedBox(x, y, halfW, halfH, radius);
    }

    private static float SignedCapsule(float x, float y, Vector2 a, Vector2 b, float radius)
    {
        Vector2 pa = new Vector2(x, y) - a;
        Vector2 ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(1e-6f, Vector2.Dot(ba, ba)));
        return (pa - ba * h).magnitude - radius;
    }

    private static float SignedPolygonDistance(Vector2 p, Vector2[] poly)
    {
        float minDistSq = Vector2.Dot(p - poly[0], p - poly[0]);
        float sign = 1f;

        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i, i++)
        {
            Vector2 e = poly[j] - poly[i];
            Vector2 w = p - poly[i];
            Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Mathf.Max(1e-6f, Vector2.Dot(e, e)));
            minDistSq = Mathf.Min(minDistSq, Vector2.Dot(b, b));

            bool c0 = p.y >= poly[i].y;
            bool c1 = p.y < poly[j].y;
            bool c2 = e.x * w.y > e.y * w.x;
            if ((c0 && c1 && c2) || (!c0 && !c1 && !c2))
            {
                sign = -sign;
            }
        }

        return sign * Mathf.Sqrt(minDistSq);
    }
}
