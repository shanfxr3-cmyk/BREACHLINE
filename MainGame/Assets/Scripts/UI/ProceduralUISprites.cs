using UnityEngine;

namespace TacticalFPS
{
    /// <summary>
    /// Generates smooth anti-aliased SDF UI sprites (rounded frosted-glass 9-slice pills,
    /// soft circles, tactile joystick ring, and precision reticle) once and caches them.
    /// Zero external PNG dependency and zero per-frame allocations.
    /// </summary>
    public static class ProceduralUISprites
    {
        private static Sprite _roundedPill;
        private static Sprite _roundedPanel;
        private static Sprite _circle;
        private static Sprite _circleRing;
        private static Sprite _crosshairReticle;

        /// <summary>9-slice pill/button with generous corner radius and hairline frosted border.</summary>
        public static Sprite RoundedPill => _roundedPill != null ? _roundedPill : (_roundedPill = CreateRoundedRectSprite("UI_RoundedPill", 64, 18f, 1.5f, 0.28f));

        /// <summary>9-slice panel card with softer radius and subtle glass rim.</summary>
        public static Sprite RoundedPanel => _roundedPanel != null ? _roundedPanel : (_roundedPanel = CreateRoundedRectSprite("UI_RoundedPanel", 64, 14f, 1.25f, 0.22f));

        /// <summary>Anti-aliased solid filled circle (joystick knob, circular pads, REC dot).</summary>
        public static Sprite Circle => _circle != null ? _circle : (_circle = CreateCircleSprite("UI_Circle", 64, 1.25f, 0.25f));

        /// <summary>Translucent tactical ring with cardinal tick marks (joystick base / fire halo).</summary>
        public static Sprite CircleRing => _circleRing != null ? _circleRing : (_circleRing = CreateRingSprite("UI_CircleRing", 128));

        /// <summary>Delicate 4-tick tactical reticle with subtle center dot.</summary>
        public static Sprite CrosshairReticle => _crosshairReticle != null ? _crosshairReticle : (_crosshairReticle = CreateReticleSprite("UI_Reticle", 64));

        private static Sprite CreateRoundedRectSprite(string name, int size, float radius, float borderWidth, float borderBoostAlpha)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            tex.name = name;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            var pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            float maxExtent = half - 1.5f - radius;

            for (int y = 0; y < size; y++)
            {
                float dy = Mathf.Abs(y - half) - maxExtent;
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - half) - maxExtent;
                    float qx = Mathf.Max(dx, 0f);
                    float qy = Mathf.Max(dy, 0f);
                    float sdf = Mathf.Sqrt(qx * qx + qy * qy) + Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;

                    // Outer AA mask
                    float fillMask = Mathf.Clamp01(0.5f - sdf);
                    // Subtle frosted inner rim near outer edge
                    float rimMask = Mathf.Clamp01(1f - Mathf.Abs(sdf + borderWidth * 0.5f) / Mathf.Max(0.75f, borderWidth));

                    float alpha = Mathf.Clamp01(fillMask * (0.86f + rimMask * borderBoostAlpha));
                    // Rim is slightly brighter white so tinting dark colors preserves a crisp glass edge
                    float lum = Mathf.Lerp(0.84f, 1.0f, rimMask * fillMask);
                    byte c = (byte)Mathf.RoundToInt(lum * 255f);
                    byte a = (byte)Mathf.RoundToInt(alpha * fillMask * 255f);
                    pixels[y * size + x] = new Color32(c, c, c, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            int b = Mathf.CeilToInt(radius + 3f);
            return Sprite.Create(
                tex,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(b, b, b, b));
        }

        private static Sprite CreateCircleSprite(string name, int size, float borderWidth, float rimBoost)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            tex.name = name;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            var pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            float radius = half - 1.5f;

            for (int y = 0; y < size; y++)
            {
                float dy = y - half;
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float sdf = dist - radius;
                    float fillMask = Mathf.Clamp01(0.5f - sdf);
                    float rim = Mathf.Clamp01(1f - Mathf.Abs(sdf + borderWidth * 0.5f) / Mathf.Max(0.75f, borderWidth));

                    float lum = Mathf.Lerp(0.88f, 1.0f, rim);
                    byte c = (byte)Mathf.RoundToInt(lum * 255f);
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(fillMask * (0.90f + rim * rimBoost)) * fillMask * 255f);
                    pixels[y * size + x] = new Color32(c, c, c, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateRingSprite(string name, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            tex.name = name;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            var pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            float outerR = half - 3f;
            float innerR = half * 0.48f;

            for (int y = 0; y < size; y++)
            {
                float dy = y - half;
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    // Faint interior glass disc
                    float disc = Mathf.Clamp01(0.5f - (dist - outerR)) * 0.14f;
                    // Crisp outer rim
                    float outerRing = Mathf.Clamp01(1.3f - Mathf.Abs(dist - (outerR - 1f))) * 0.72f;
                    // Subtle inner guide ring
                    float innerRing = Mathf.Clamp01(1.0f - Mathf.Abs(dist - innerR)) * 0.25f;

                    // Cardinal directional micro-ticks along outer ring
                    float tick = 0f;
                    if (dist > outerR - 8f && dist < outerR - 1f)
                    {
                        if (Mathf.Abs(dx) < 1.2f || Mathf.Abs(dy) < 1.2f)
                            tick = 0.55f;
                    }

                    float alpha = Mathf.Clamp01(Mathf.Max(disc, Mathf.Max(outerRing, Mathf.Max(innerRing, tick))));
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateReticleSprite(string name, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            tex.name = name;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            var pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                float dy = y - half;
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    // Center dot (r = 2.2px)
                    float dot = Mathf.Clamp01(2.2f - dist);
                    // 4 delicate outer stadia ticks (r = 8..16px)
                    float hTick = (Mathf.Abs(dy) < 1.05f && Mathf.Abs(dx) > 8.5f && Mathf.Abs(dx) < 16f) ? 0.85f : 0f;
                    float vTick = (Mathf.Abs(dx) < 1.05f && Mathf.Abs(dy) > 8.5f && Mathf.Abs(dy) < 16f) ? 0.85f : 0f;

                    float alpha = Mathf.Clamp01(Mathf.Max(dot, Mathf.Max(hTick, vTick)));
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
