using System;
using UnityEngine;

/// <summary>
/// Builds and disposes procedural HUD icon sprites and minimap textures,
/// keeping PlayerHUD focused on live HUD state, pause menu, and game-over flow.
/// </summary>
public static class HudSpriteFactory
{
    public const int MinimapTextureResolution = 256;

    public static Sprite CreateMedicalIconSprite() => BuildIconSprite("MedicalIcon", 64, (x, y) =>
    {
        float dVert = SignedBox(x, y, 0.22f, 0.68f, 0.06f);
        float dHoriz = SignedBox(x, y, 0.68f, 0.22f, 0.06f);
        return Mathf.Min(dVert, dHoriz);
    });

    public static Sprite CreateBulletIconSprite() => BuildIconSprite("BulletIcon", 64, (x, y) =>
    {
        float ax = Mathf.Abs(x);
        float d = 1f;
        if (y >= 0.12f && y <= 0.78f)
        {
            float t = Mathf.Clamp01((y - 0.14f) / 0.62f);
            float halfW = 0.26f * Mathf.Pow(1f - t, 0.65f);
            float dy = Mathf.Max(0.14f - y, y - 0.76f);
            d = Mathf.Min(d, Mathf.Max(ax - halfW, dy));
        }
        d = Mathf.Min(d, SignedBox(x, y + 0.20f, 0.26f, 0.30f, 0.03f));
        d = Mathf.Min(d, SignedBox(x, y + 0.66f, 0.30f, 0.08f, 0.03f));
        return d;
    });

    public static Sprite CreateZombieIconSprite() => BuildIconSprite("ZombieIcon", 64, (x, y) =>
    {
        float cranium = Vector2.Distance(new Vector2(x, y), new Vector2(0f, 0.14f)) - 0.56f;
        float jaw = SignedBox(x, y + 0.28f, 0.35f, 0.32f, 0.08f);
        float head = Mathf.Min(cranium, jaw);
        head = Mathf.Max(head, -(Vector2.Distance(new Vector2(x, y), new Vector2(-0.21f, 0.12f)) - 0.14f));
        head = Mathf.Max(head, -(Vector2.Distance(new Vector2(x, y), new Vector2(0.21f, 0.12f)) - 0.14f));
        head = Mathf.Max(head, -(Vector2.Distance(new Vector2(x, y * 0.75f), new Vector2(0f, -0.09f)) - 0.075f));
        head = Mathf.Max(head, -SignedBox(x + 0.10f, y + 0.52f, 0.025f, 0.11f, 0f));
        head = Mathf.Max(head, -SignedBox(x, y + 0.52f, 0.025f, 0.11f, 0f));
        head = Mathf.Max(head, -SignedBox(x - 0.10f, y + 0.52f, 0.025f, 0.11f, 0f));
        return head;
    });

    public static Sprite CreatePlayerArrowSprite()
    {
        Vector2[] chevron =
        {
            new Vector2(0f, 0.72f),
            new Vector2(0.54f, -0.58f),
            new Vector2(0f, -0.24f),
            new Vector2(-0.54f, -0.58f),
        };
        return BuildFramedIconSprite("PlayerMapArrow", 64, 0.14f, (x, y) => SignedPolygonDistance(new Vector2(x, y), chevron));
    }

    public static Sprite CreateBikeStarSprite()
    {
        const int points = 5;
        Vector2[] star = new Vector2[points * 2];
        for (int i = 0; i < star.Length; i++)
        {
            float angle = Mathf.PI * 0.5f + i * (Mathf.PI / points);
            float radius = (i % 2 == 0) ? 0.72f : 0.30f;
            star[i] = new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
        }
        return BuildFramedIconSprite("BikeMapStar", 64, 0.14f, (x, y) => SignedPolygonDistance(new Vector2(x, y), star));
    }

    public static Sprite CreateBikeBadgeSprite() => BuildIconSprite("BikeBadgeIcon", 64, (x, y) =>
    {
        float rearWheel = Mathf.Abs(Vector2.Distance(new Vector2(x, y), new Vector2(-0.46f, -0.28f)) - 0.23f) - 0.065f;
        float frontWheel = Mathf.Abs(Vector2.Distance(new Vector2(x, y), new Vector2(0.48f, -0.28f)) - 0.23f) - 0.065f;
        float d = Mathf.Min(rearWheel, frontWheel);
        d = Mathf.Min(d, SignedCapsule(x, y, new Vector2(-0.46f, -0.28f), new Vector2(0.05f, -0.14f), 0.06f));
        d = Mathf.Min(d, SignedCapsule(x, y, new Vector2(-0.34f, 0.10f), new Vector2(0.18f, 0.16f), 0.09f));
        d = Mathf.Min(d, SignedCapsule(x, y, new Vector2(0.14f, 0.14f), new Vector2(0.48f, -0.28f), 0.055f));
        d = Mathf.Min(d, SignedCapsule(x, y, new Vector2(0.16f, 0.16f), new Vector2(0.28f, 0.40f), 0.05f));
        d = Mathf.Min(d, SignedCapsule(x, y, new Vector2(0.22f, 0.40f), new Vector2(0.06f, 0.44f), 0.045f));
        return d;
    });

    /// <summary>Razor-sharp 128px group-of-people silhouette icon for the unified minimap footer.</summary>
    public static Sprite CreateGroupIconSprite() => BuildIconSprite("GroupPeopleIcon", 128, (x, y) =>
    {
        // Center foreground person
        float centerHead = Vector2.Distance(new Vector2(x, y), new Vector2(0f, 0.30f)) - 0.19f;
        float centerBody = Mathf.Max(SignedBox(x, y + 0.24f, 0.28f, 0.24f, 0.18f), -(y + 0.44f));
        float center = Mathf.Min(centerHead, centerBody);

        // Clean cutout halo around center person so side figures separate crisply at 20px
        float centerHalo = center - 0.06f;

        // Left background person
        float leftHead = Vector2.Distance(new Vector2(x, y), new Vector2(-0.54f, 0.18f)) - 0.145f;
        float leftBody = Mathf.Max(SignedBox(x + 0.54f, y + 0.28f, 0.20f, 0.18f, 0.14f), -(y + 0.44f));
        float left = Mathf.Max(Mathf.Min(leftHead, leftBody), -centerHalo);

        // Right background person
        float rightHead = Vector2.Distance(new Vector2(x, y), new Vector2(0.54f, 0.18f)) - 0.145f;
        float rightBody = Mathf.Max(SignedBox(x - 0.54f, y + 0.28f, 0.20f, 0.18f, 0.14f), -(y + 0.44f));
        float right = Mathf.Max(Mathf.Min(rightHead, rightBody), -centerHalo);

        return Mathf.Min(center, Mathf.Min(left, right));
    });

    public static Sprite CreateRoundedRectSprite(string name, int size, float cornerRadiusPx, float strokePx, bool borderOnly)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = name + "Tex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };

        Color32[] pixels = new Color32[size * size];
        float half = size * 0.5f;
        float radius = Mathf.Min(cornerRadiusPx, half - 2f);

        for (int py = 0; py < size; py++)
        {
            float y = (py + 0.5f) - half;
            for (int px = 0; px < size; px++)
            {
                float x = (px + 0.5f) - half;
                float d = SignedBox(x, y, half - 1f, half - 1f, radius);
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

        int border = Mathf.Clamp(Mathf.CeilToInt(cornerRadiusPx + 4f), 4, size / 2 - 2);
        Sprite sprite = Sprite.Create(
            tex,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            100f,
            0u,
            SpriteMeshType.FullRect,
            new Vector4(border, border, border, border));
        sprite.name = name;
        return sprite;
    }

    public static Sprite CreateCircleSprite(string name, int size = 64) => BuildIconSprite(name, size, (x, y) =>
        Vector2.Distance(new Vector2(x, y), Vector2.zero) - 0.92f);

    public static Sprite CreatePlayIconSprite()
    {
        Vector2[] tri =
        {
            new Vector2(-0.36f, 0.56f),
            new Vector2(0.54f, 0f),
            new Vector2(-0.36f, -0.56f),
        };
        return BuildIconSprite("PausePlayIcon", 64, (x, y) => SignedPolygonDistance(new Vector2(x, y), tri));
    }

    public static Sprite CreateRestartIconSprite() => BuildIconSprite("PauseRestartIcon", 64, (x, y) =>
    {
        float ring = Mathf.Abs(Vector2.Distance(new Vector2(x, y), Vector2.zero) - 0.54f) - 0.10f;
        float angle = Mathf.Atan2(y, x) * Mathf.Rad2Deg;
        bool inGap = angle > 20f && angle < 95f;
        float arc = inGap ? 1f : ring;
        Vector2[] head =
        {
            new Vector2(0.24f, 0.72f),
            new Vector2(0.24f, 0.24f),
            new Vector2(-0.18f, 0.50f),
        };
        float arrow = SignedPolygonDistance(new Vector2(x, y), head);
        return Mathf.Min(arc, arrow);
    });

    public static Sprite CreateExitIconSprite() => BuildIconSprite("PauseExitIcon", 64, (x, y) =>
    {
        float leftBar = SignedCapsule(x, y, new Vector2(-0.56f, -0.56f), new Vector2(-0.56f, 0.56f), 0.085f);
        float topBar = SignedCapsule(x, y, new Vector2(-0.56f, 0.56f), new Vector2(0.02f, 0.56f), 0.085f);
        float botBar = SignedCapsule(x, y, new Vector2(-0.56f, -0.56f), new Vector2(0.02f, -0.56f), 0.085f);
        float shaft = SignedCapsule(x, y, new Vector2(-0.14f, 0f), new Vector2(0.56f, 0f), 0.085f);
        float tipTop = SignedCapsule(x, y, new Vector2(0.24f, 0.32f), new Vector2(0.58f, 0f), 0.085f);
        float tipBot = SignedCapsule(x, y, new Vector2(0.24f, -0.32f), new Vector2(0.58f, 0f), 0.085f);
        return Mathf.Min(Mathf.Min(leftBar, Mathf.Min(topBar, botBar)), Mathf.Min(shaft, Mathf.Min(tipTop, tipBot)));
    });

    public static Sprite CreateAimIconSprite() => BuildIconSprite("PauseAimIcon", 64, (x, y) =>
    {
        float ring = Mathf.Abs(Vector2.Distance(new Vector2(x, y), Vector2.zero) - 0.46f) - 0.08f;
        float top = SignedCapsule(x, y, new Vector2(0f, 0.34f), new Vector2(0f, 0.72f), 0.065f);
        float bot = SignedCapsule(x, y, new Vector2(0f, -0.34f), new Vector2(0f, -0.72f), 0.065f);
        float left = SignedCapsule(x, y, new Vector2(-0.72f, 0f), new Vector2(-0.34f, 0f), 0.065f);
        float right = SignedCapsule(x, y, new Vector2(0.34f, 0f), new Vector2(0.72f, 0f), 0.065f);
        float dot = Vector2.Distance(new Vector2(x, y), Vector2.zero) - 0.13f;
        return Mathf.Min(Mathf.Min(ring, dot), Mathf.Min(Mathf.Min(top, bot), Mathf.Min(left, right)));
    });

    public static Sprite CreateVolumeIconSprite() => BuildIconSprite("PauseVolumeIcon", 64, (x, y) =>
    {
        float body = SignedBox(x + 0.42f, y, 0.18f, 0.24f, 0.04f);
        Vector2[] cone =
        {
            new Vector2(-0.32f, 0.22f),
            new Vector2(0.08f, 0.56f),
            new Vector2(0.08f, -0.56f),
            new Vector2(-0.32f, -0.22f),
        };
        float horn = SignedPolygonDistance(new Vector2(x, y), cone);
        float w1 = Mathf.Abs(Vector2.Distance(new Vector2(x, y), new Vector2(0.02f, 0f)) - 0.34f) - 0.065f;
        float w2 = Mathf.Abs(Vector2.Distance(new Vector2(x, y), new Vector2(0.02f, 0f)) - 0.60f) - 0.065f;
        float waveMask = -(x - 0.22f);
        float waves = Mathf.Max(Mathf.Min(w1, w2), waveMask);
        return Mathf.Min(Mathf.Min(body, horn), waves);
    });

    public static Texture2D BuildPauseVignetteTexture(int width = 256, int height = 256)
    {
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "PauseVignetteTex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };

        Color32[] pixels = new Color32[width * height];
        for (int py = 0; py < height; py++)
        {
            float ny = ((py + 0.5f) / height) * 2f - 1f;
            for (int px = 0; px < width; px++)
            {
                float nx = ((px + 0.5f) / width) * 2f - 1f;
                float dist = Mathf.Sqrt(nx * nx * 0.78f + ny * ny);
                float alpha = Mathf.Clamp01(0.56f + Mathf.SmoothStep(0.18f, 1.32f, dist) * 0.36f);
                pixels[py * width + px] = new Color32(5, 7, 11, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    public static Texture2D BuildPlaceholderMapTexture()
    {
        const int res = 128;
        Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false)
        {
            name = "MinimapPlaceholderTex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };

        Color32[] pixels = new Color32[res * res];
        Color32 baseCol = new Color32(18, 25, 34, 255);
        Color32 gridCol = new Color32(34, 52, 66, 255);

        for (int py = 0; py < res; py++)
        {
            bool lineY = py > 0 && py % 32 == 0;
            for (int px = 0; px < res; px++)
            {
                bool lineX = px > 0 && px % 32 == 0;
                pixels[py * res + px] = (lineY || lineX) ? gridCol : baseCol;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    public static Texture2D BakeTerrainMapTexture()
    {
        Terrain terrain = Terrain.activeTerrain;
        if (terrain == null || terrain.terrainData == null)
        {
            return null;
        }

        TerrainData terrainData = terrain.terrainData;
        Vector3 terrainPos = terrain.transform.position;
        Vector3 terrainSize = terrainData.size;
        bool hasWater = FloodedGroundsBackground.HasWater;
        float waterY = FloodedGroundsBackground.WaterLevelY;
        Vector3 sunDir = new Vector3(-0.55f, 0.74f, 0.38f).normalized;

        const int res = MinimapTextureResolution;
        Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false)
        {
            name = "MinimapTerrainTex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };

        Color32[] pixels = new Color32[res * res];
        Color shallowWater = new Color(0.14f, 0.31f, 0.38f, 1f);
        Color deepWater = new Color(0.06f, 0.14f, 0.21f, 1f);
        Color lowLand = new Color(0.21f, 0.29f, 0.21f, 1f);
        Color midLand = new Color(0.35f, 0.40f, 0.29f, 1f);
        Color highLand = new Color(0.49f, 0.50f, 0.43f, 1f);
        Color shoreTint = new Color(0.46f, 0.44f, 0.34f, 1f);

        float elevRange = Mathf.Max(8f, terrainSize.y * 0.65f);
        float elevBase = hasWater ? waterY : terrainPos.y;

        for (int py = 0; py < res; py++)
        {
            float v = (py + 0.5f) / res;
            bool gridY = py > 0 && py % 64 == 0;

            for (int px = 0; px < res; px++)
            {
                float u = (px + 0.5f) / res;
                float worldY = terrainPos.y + terrainData.GetInterpolatedHeight(u, v);

                Color c;
                if (hasWater && worldY <= waterY + 0.08f)
                {
                    float depth = Mathf.Clamp01((waterY - worldY) / 4.2f);
                    c = Color.Lerp(shallowWater, deepWater, depth);
                }
                else
                {
                    Vector3 normal = terrainData.GetInterpolatedNormal(u, v);
                    float shade = 0.78f + 0.34f * Mathf.Clamp01(Vector3.Dot(normal, sunDir));
                    float elevT = Mathf.Clamp01((worldY - elevBase) / elevRange);
                    c = elevT < 0.5f
                        ? Color.Lerp(lowLand, midLand, elevT * 2f)
                        : Color.Lerp(midLand, highLand, (elevT - 0.5f) * 2f);

                    if (hasWater && worldY - waterY < 0.45f)
                    {
                        float bank = 1f - Mathf.Clamp01((worldY - waterY) / 0.45f);
                        c = Color.Lerp(c, shoreTint, bank * 0.55f);
                    }

                    c *= shade;
                    c.a = 1f;
                }

                if (gridY || (px > 0 && px % 64 == 0))
                {
                    c = Color.Lerp(c, new Color(0.55f, 0.72f, 0.80f, 1f), 0.14f);
                }

                pixels[py * res + px] = c;
            }
        }

        var buildings = FloodedGroundsBackground.GetBuildingSpots();
        Color32 structurePad = new Color32(28, 34, 38, 255);
        Color32 structureRoof = new Color32(198, 192, 174, 255);
        for (int i = 0; i < buildings.Count; i++)
        {
            Vector3 b = buildings[i];
            int bx = Mathf.Clamp(Mathf.RoundToInt(((b.x - terrainPos.x) / terrainSize.x) * (res - 1)), 2, res - 3);
            int by = Mathf.Clamp(Mathf.RoundToInt(((b.z - terrainPos.z) / terrainSize.z) * (res - 1)), 2, res - 3);
            for (int oy = -2; oy <= 2; oy++)
            {
                for (int ox = -2; ox <= 2; ox++)
                {
                    bool inner = Mathf.Abs(ox) <= 1 && Mathf.Abs(oy) <= 1;
                    pixels[(by + oy) * res + (bx + ox)] = inner ? structureRoof : structurePad;
                }
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    public static void DestroySprite(Sprite sprite)
    {
        if (sprite == null) return;
        if (sprite.texture != null) UnityEngine.Object.Destroy(sprite.texture);
        UnityEngine.Object.Destroy(sprite);
    }

    private static float SignedBox(float x, float y, float halfW, float halfH, float radius)
    {
        float dx = Mathf.Abs(x) - (halfW - radius);
        float dy = Mathf.Abs(y) - (halfH - radius);
        float outDist = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f));
        float inDist = Mathf.Min(Mathf.Max(dx, dy), 0f);
        return outDist + inDist - radius;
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
            if ((c0 && c1 && c2) || (!c0 && !c1 && !c2)) sign = -sign;
        }
        return sign * Mathf.Sqrt(minDistSq);
    }

    private static float SignedCapsule(float x, float y, Vector2 a, Vector2 b, float radius)
    {
        Vector2 pa = new Vector2(x, y) - a;
        Vector2 ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(1e-6f, Vector2.Dot(ba, ba)));
        return (pa - ba * h).magnitude - radius;
    }

    private static Sprite BuildFramedIconSprite(string spriteName, int size, float outlineWidth, Func<float, float, float> signedDist)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = spriteName + "Tex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };

        Color32[] pixels = new Color32[size * size];
        float aa = 2.4f / size;
        for (int py = 0; py < size; py++)
        {
            float ny = ((py + 0.5f) / size) * 2f - 1f;
            for (int px = 0; px < size; px++)
            {
                float nx = ((px + 0.5f) / size) * 2f - 1f;
                float d = signedDist(nx, ny);
                float outerAlpha = Mathf.Clamp01(0.5f - (d - outlineWidth) / aa);
                float innerFill = Mathf.Clamp01(0.5f - d / aa);
                byte rgb = (byte)Mathf.RoundToInt(Mathf.Lerp(20f, 255f, innerFill));
                byte alpha = (byte)Mathf.RoundToInt(outerAlpha * 255f);
                pixels[py * size + px] = new Color32(rgb, rgb, rgb, alpha);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        sprite.name = spriteName;
        return sprite;
    }

    private static Sprite BuildIconSprite(string spriteName, int size, Func<float, float, float> signedDist)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = spriteName + "Tex",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };

        Color32[] pixels = new Color32[size * size];
        float aa = 2.4f / size;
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
        Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        sprite.name = spriteName;
        return sprite;
    }
}
