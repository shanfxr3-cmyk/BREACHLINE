using System;
using UnityEngine;

namespace TacticalFPS
{
    /// <summary>
    /// Generates anti-aliased frosted-glass UI sprites, 1px hairline glass borders,
    /// double-halo rings, corner bodycam brackets, and crisp tactical vector icons once at runtime.
    /// </summary>
    public static class ProceduralUISprites
    {
        private static Sprite _roundedPill;
        private static Sprite _roundedPanel;
        private static Sprite _roundedPillBorder;
        private static Sprite _roundedPanelBorder;
        private static Sprite _circle;
        private static Sprite _circleBorder;
        private static Sprite _circleRing;
        private static Sprite _doubleHaloRing;
        private static Sprite _joystickDial;
        private static Sprite _crosshairReticle;
        private static Sprite _hitMarkerX;
        private static Sprite _cornerBracket;

        private static Sprite _iconBullet;
        private static Sprite _iconScope;
        private static Sprite _iconReload;
        private static Sprite _iconCrouch;
        private static Sprite _iconSprint;
        private static Sprite _iconShieldPlus;
        private static Sprite _iconSwap;
        private static Sprite _iconSuppressor;
        private static Sprite _iconGyro;

        private static Sprite _silSidearm;
        private static Sprite _silSmg;
        private static Sprite _silCarbine;
        private static Sprite _silShotgun;
        private static Sprite _silMarksman;

        public static Sprite RoundedPill => _roundedPill != null ? _roundedPill : (_roundedPill = CreateRoundedRect("UI_PillFill", 64, 24f, 0f, isBorderOnly: false));
        public static Sprite RoundedPanel => _roundedPanel != null ? _roundedPanel : (_roundedPanel = CreateRoundedRect("UI_PanelFill", 64, 14f, 0f, isBorderOnly: false));
        public static Sprite RoundedPillBorder => _roundedPillBorder != null ? _roundedPillBorder : (_roundedPillBorder = CreateRoundedRect("UI_PillBorder", 64, 24f, 1.4f, isBorderOnly: true));
        public static Sprite RoundedPanelBorder => _roundedPanelBorder != null ? _roundedPanelBorder : (_roundedPanelBorder = CreateRoundedRect("UI_PanelBorder", 64, 14f, 1.4f, isBorderOnly: true));

        public static Sprite Circle => _circle != null ? _circle : (_circle = CreateCircle("UI_Circle", 64, borderOnly: false));
        public static Sprite CircleBorder => _circleBorder != null ? _circleBorder : (_circleBorder = CreateCircle("UI_CircleBorder", 64, borderOnly: true));
        public static Sprite CircleRing => _circleRing != null ? _circleRing : (_circleRing = CreateRing("UI_Ring", 128, doubleRing: false));
        public static Sprite DoubleHaloRing => _doubleHaloRing != null ? _doubleHaloRing : (_doubleHaloRing = CreateRing("UI_DoubleHalo", 128, doubleRing: true));
        public static Sprite JoystickDial => _joystickDial != null ? _joystickDial : (_joystickDial = CreateJoystickDial("UI_JoyDial", 128));
        public static Sprite CrosshairReticle => _crosshairReticle != null ? _crosshairReticle : (_crosshairReticle = CreateReticle("UI_Reticle", 64));
        public static Sprite HitMarkerX => _hitMarkerX != null ? _hitMarkerX : (_hitMarkerX = CreateHitMarkerX("UI_HitMarkerX", 64));
        public static Sprite CornerBracket => _cornerBracket != null ? _cornerBracket : (_cornerBracket = CreateCornerBracket("UI_CornerBracket", 64));

        public static Sprite IconBullet => _iconBullet != null ? _iconBullet : (_iconBullet = CreateBulletIcon());
        public static Sprite IconScope => _iconScope != null ? _iconScope : (_iconScope = CreateScopeIcon());
        public static Sprite IconReload => _iconReload != null ? _iconReload : (_iconReload = CreateReloadIcon());
        public static Sprite IconCrouch => _iconCrouch != null ? _iconCrouch : (_iconCrouch = CreateCrouchIcon());
        public static Sprite IconSprint => _iconSprint != null ? _iconSprint : (_iconSprint = CreateSprintIcon());
        public static Sprite IconShieldPlus => _iconShieldPlus != null ? _iconShieldPlus : (_iconShieldPlus = CreateShieldIcon());
        public static Sprite IconSwap => _iconSwap != null ? _iconSwap : (_iconSwap = CreateSwapIcon());
        public static Sprite IconSuppressor => _iconSuppressor != null ? _iconSuppressor : (_iconSuppressor = CreateSuppressorIcon());
        public static Sprite IconGyro => _iconGyro != null ? _iconGyro : (_iconGyro = CreateGyroIcon());

        public static Sprite GetWeaponSilhouette(WeaponCategory cat)
        {
            switch (cat)
            {
                case WeaponCategory.Sidearm: return _silSidearm != null ? _silSidearm : (_silSidearm = CreateWeaponSilhouette(WeaponCategory.Sidearm));
                case WeaponCategory.SMG: return _silSmg != null ? _silSmg : (_silSmg = CreateWeaponSilhouette(WeaponCategory.SMG));
                case WeaponCategory.Shotgun: return _silShotgun != null ? _silShotgun : (_silShotgun = CreateWeaponSilhouette(WeaponCategory.Shotgun));
                case WeaponCategory.Marksman: return _silMarksman != null ? _silMarksman : (_silMarksman = CreateWeaponSilhouette(WeaponCategory.Marksman));
                default: return _silCarbine != null ? _silCarbine : (_silCarbine = CreateWeaponSilhouette(WeaponCategory.Carbine));
            }
        }

        private static Sprite FinalizeSprite(string name, int w, int h, float[] alpha, Vector4? border = null)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false);
            tex.name = name;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++)
                px[i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha[i]) * 255f));
            tex.SetPixels32(px);
            tex.Apply(false, false);

            if (border.HasValue)
                return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border.Value);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateRoundedRect(string name, int size, float radius, float borderThickness, bool isBorderOnly)
        {
            var a = new float[size * size];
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

                    if (isBorderOnly)
                    {
                        float d = Mathf.Abs(sdf + borderThickness * 0.5f);
                        a[y * size + x] = Mathf.Clamp01(1.0f - d / Mathf.Max(0.75f, borderThickness * 0.85f));
                    }
                    else
                    {
                        a[y * size + x] = Mathf.Clamp01(0.5f - sdf);
                    }
                }
            }

            int b = Mathf.CeilToInt(radius + 3f);
            return FinalizeSprite(name, size, size, a, new Vector4(b, b, b, b));
        }

        private static Sprite CreateCircle(string name, int size, bool borderOnly)
        {
            var a = new float[size * size];
            float half = (size - 1) * 0.5f;
            float radius = half - 1.5f;
            for (int y = 0; y < size; y++)
            {
                float dy = y - half;
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half;
                    float sdf = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    a[y * size + x] = borderOnly
                        ? Mathf.Clamp01(1.1f - Mathf.Abs(sdf + 0.7f))
                        : Mathf.Clamp01(0.5f - sdf);
                }
            }
            return FinalizeSprite(name, size, size, a);
        }

        private static Sprite CreateHitMarkerX(string name, int size)
        {
            var a = new float[size * size];
            float c = (size - 1) * 0.5f;
            const float inner = 7f;
            const float outer = 20f;
            DrawCapsule(a, size, size, new Vector2(c - outer, c - outer), new Vector2(c - inner, c - inner), 1.55f);
            DrawCapsule(a, size, size, new Vector2(c + outer, c + outer), new Vector2(c + inner, c + inner), 1.55f);
            DrawCapsule(a, size, size, new Vector2(c - outer, c + outer), new Vector2(c - inner, c + inner), 1.55f);
            DrawCapsule(a, size, size, new Vector2(c + outer, c - outer), new Vector2(c + inner, c - inner), 1.55f);
            return FinalizeSprite(name, size, size, a);
        }

        private static Sprite CreateRing(string name, int size, bool doubleRing)
        {
            var a = new float[size * size];
            float half = (size - 1) * 0.5f;
            float outerR = half - 2.5f;
            float innerR = doubleRing ? outerR - 8f : half * 0.48f;
            for (int y = 0; y < size; y++)
            {
                float dy = y - half;
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float r1 = Mathf.Clamp01(1.35f - Mathf.Abs(d - outerR));
                    float r2 = Mathf.Clamp01((doubleRing ? 1.15f : 0.9f) - Mathf.Abs(d - innerR)) * (doubleRing ? 0.8f : 0.25f);
                    a[y * size + x] = Mathf.Max(r1, r2);
                }
            }
            return FinalizeSprite(name, size, size, a);
        }

        private static Sprite CreateHitMarkerX(string name, int size)
        {
            var a = new float[size * size];
            float c = (size - 1) * 0.5f;
            const float inner = 7f;
            const float outer = 20f;
            DrawCapsule(a, size, size, new Vector2(c - outer, c - outer), new Vector2(c - inner, c - inner), 1.55f);
            DrawCapsule(a, size, size, new Vector2(c + outer, c + outer), new Vector2(c + inner, c + inner), 1.55f);
            DrawCapsule(a, size, size, new Vector2(c - outer, c + outer), new Vector2(c - inner, c + inner), 1.55f);
            DrawCapsule(a, size, size, new Vector2(c + outer, c - outer), new Vector2(c + inner, c - inner), 1.55f);
            return FinalizeSprite(name, size, size, a);
        }

        private static Sprite CreateJoystickDial(string name, int size)
        {
            var a = new float[size * size];
            float half = (size - 1) * 0.5f;
            float outerR = half - 2f;
            float midR = half * 0.48f;
            for (int y = 0; y < size; y++)
            {
                float dy = y - half;
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float disc = Mathf.Clamp01(0.5f - (d - outerR)) * 0.16f;
                    float outerRim = Mathf.Clamp01(1.3f - Mathf.Abs(d - outerR)) * 0.82f;
                    float innerGuide = Mathf.Clamp01(1.0f - Mathf.Abs(d - midR)) * 0.28f;
                    float tick = (d > outerR - 9f && d < outerR - 1f && (Mathf.Abs(dx) < 1.25f || Mathf.Abs(dy) < 1.25f)) ? 0.72f : 0f;
                    a[y * size + x] = Mathf.Max(disc, Mathf.Max(outerRim, Mathf.Max(innerGuide, tick)));
                }
            }
            return FinalizeSprite(name, size, size, a);
        }

        private static Sprite CreateHitMarkerX(string name, int size)
        {
            var a = new float[size * size];
            float c = (size - 1) * 0.5f;
            const float inner = 7f;
            const float outer = 20f;
            DrawCapsule(a, size, size, new Vector2(c - outer, c - outer), new Vector2(c - inner, c - inner), 1.55f);
            DrawCapsule(a, size, size, new Vector2(c + outer, c + outer), new Vector2(c + inner, c + inner), 1.55f);
            DrawCapsule(a, size, size, new Vector2(c - outer, c + outer), new Vector2(c - inner, c + inner), 1.55f);
            DrawCapsule(a, size, size, new Vector2(c + outer, c - outer), new Vector2(c + inner, c - inner), 1.55f);
            return FinalizeSprite(name, size, size, a);
        }

        private static Sprite CreateReticle(string name, int size)
        {
            var a = new float[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float dy = y - half;
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float dot = Mathf.Clamp01(2.0f - d);
                    float h = (Mathf.Abs(dy) < 1.0f && Mathf.Abs(dx) > 8.5f && Mathf.Abs(dx) < 18f) ? 0.85f : 0f;
                    float v = (Mathf.Abs(dx) < 1.0f && Mathf.Abs(dy) > 8.5f && Mathf.Abs(dy) < 18f) ? 0.85f : 0f;
                    a[y * size + x] = Mathf.Max(dot, Mathf.Max(h, v));
                }
            }
            return FinalizeSprite(name, size, size, a);
        }

        private static Sprite CreateHitMarkerX(string name, int size)
        {
            var a = new float[size * size];
            float c = (size - 1) * 0.5f;
            const float inner = 7f;
            const float outer = 20f;
            DrawCapsule(a, size, size, new Vector2(c - outer, c - outer), new Vector2(c - inner, c - inner), 1.55f);
            DrawCapsule(a, size, size, new Vector2(c + outer, c + outer), new Vector2(c + inner, c + inner), 1.55f);
            DrawCapsule(a, size, size, new Vector2(c - outer, c + outer), new Vector2(c - inner, c + inner), 1.55f);
            DrawCapsule(a, size, size, new Vector2(c + outer, c - outer), new Vector2(c + inner, c - inner), 1.55f);
            return FinalizeSprite(name, size, size, a);
        }

        private static Sprite CreateCornerBracket(string name, int size)
        {
            var a = new float[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Top-left L-shape bracket rotated per corner
                    bool topBar = y >= size - 4 && x <= 26;
                    bool leftBar = x <= 3 && y >= size - 27;
                    a[y * size + x] = (topBar || leftBar) ? 0.75f : 0f;
                }
            }
            return FinalizeSprite(name, size, size, a);
        }

        private static Sprite CreateHitMarkerX(string name, int size)
        {
            var a = new float[size * size];
            float c = (size - 1) * 0.5f;
            const float inner = 7f;
            const float outer = 20f;
            DrawCapsule(a, size, size, new Vector2(c - outer, c - outer), new Vector2(c - inner, c - inner), 1.55f);
            DrawCapsule(a, size, size, new Vector2(c + outer, c + outer), new Vector2(c + inner, c + inner), 1.55f);
            DrawCapsule(a, size, size, new Vector2(c - outer, c + outer), new Vector2(c - inner, c + inner), 1.55f);
            DrawCapsule(a, size, size, new Vector2(c + outer, c - outer), new Vector2(c + inner, c - inner), 1.55f);
            return FinalizeSprite(name, size, size, a);
        }

        private static void DrawCapsule(float[] buf, int w, int h, Vector2 p0, Vector2 p1, float r)
        {
            Vector2 ba = p1 - p0;
            float baSq = Mathf.Max(1e-5f, Vector2.Dot(ba, ba));
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Vector2 pa = new Vector2(x, y) - p0;
                    float t = Mathf.Clamp01(Vector2.Dot(pa, ba) / baSq);
                    float d = (pa - ba * t).magnitude - r;
                    buf[y * w + x] = Mathf.Max(buf[y * w + x], Mathf.Clamp01(0.75f - d));
                }
            }
        }

        private static void DrawCircleAA(float[] buf, int w, int h, Vector2 c, float r, float thickness = -1f)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float d = (new Vector2(x, y) - c).magnitude - r;
                    float val = thickness > 0f
                        ? Mathf.Clamp01(thickness - Mathf.Abs(d))
                        : Mathf.Clamp01(0.75f - d);
                    buf[y * w + x] = Mathf.Max(buf[y * w + x], val);
                }
            }
        }

        private static Sprite CreateBulletIcon()
        {
            const int s = 48;
            var a = new float[s * s];
            DrawCapsule(a, s, s, new Vector2(24, 10), new Vector2(24, 27), 5.5f);
            DrawCapsule(a, s, s, new Vector2(24, 28), new Vector2(24, 38), 3.0f);
            DrawCapsule(a, s, s, new Vector2(18, 8), new Vector2(30, 8), 1.6f);
            return FinalizeSprite("Icon_Bullet", s, s, a);
        }

        private static Sprite CreateScopeIcon()
        {
            const int s = 48;
            var a = new float[s * s];
            DrawCircleAA(a, s, s, new Vector2(24, 24), 14f, 1.8f);
            DrawCircleAA(a, s, s, new Vector2(24, 24), 2.2f);
            DrawCapsule(a, s, s, new Vector2(6, 24), new Vector2(16, 24), 1.3f);
            DrawCapsule(a, s, s, new Vector2(32, 24), new Vector2(42, 24), 1.3f);
            DrawCapsule(a, s, s, new Vector2(24, 6), new Vector2(24, 16), 1.3f);
            DrawCapsule(a, s, s, new Vector2(24, 32), new Vector2(24, 42), 1.3f);
            return FinalizeSprite("Icon_Scope", s, s, a);
        }

        private static Sprite CreateReloadIcon()
        {
            const int s = 48;
            var a = new float[s * s];
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = x - 24f, dy = y - 24f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                    if (Mathf.Abs(r - 13f) < 1.8f && (Mathf.Abs(ang) > 25f && Mathf.Abs(ang) < 155f))
                        a[y * s + x] = Mathf.Clamp01(1.8f - Mathf.Abs(r - 13f));
                }
            }
            // Arrowheads
            DrawCapsule(a, s, s, new Vector2(35, 31), new Vector2(37, 25), 1.6f);
            DrawCapsule(a, s, s, new Vector2(35, 31), new Vector2(29, 31), 1.6f);
            DrawCapsule(a, s, s, new Vector2(13, 17), new Vector2(11, 23), 1.6f);
            DrawCapsule(a, s, s, new Vector2(13, 17), new Vector2(19, 17), 1.6f);
            return FinalizeSprite("Icon_Reload", s, s, a);
        }

        private static Sprite CreateCrouchIcon()
        {
            const int s = 48;
            var a = new float[s * s];
            DrawCircleAA(a, s, s, new Vector2(26, 34), 3.6f);
            DrawCapsule(a, s, s, new Vector2(24, 29), new Vector2(21, 20), 2.8f);
            DrawCapsule(a, s, s, new Vector2(21, 20), new Vector2(29, 16), 2.3f);
            DrawCapsule(a, s, s, new Vector2(29, 16), new Vector2(27, 9), 2.1f);
            DrawCapsule(a, s, s, new Vector2(21, 20), new Vector2(14, 13), 2.2f);
            DrawCapsule(a, s, s, new Vector2(24, 26), new Vector2(33, 25), 1.8f);
            return FinalizeSprite("Icon_Crouch", s, s, a);
        }

        private static Sprite CreateSprintIcon()
        {
            const int s = 48;
            var a = new float[s * s];
            DrawCircleAA(a, s, s, new Vector2(29, 36), 3.4f);
            DrawCapsule(a, s, s, new Vector2(27, 31), new Vector2(22, 20), 2.6f);
            DrawCapsule(a, s, s, new Vector2(22, 20), new Vector2(31, 14), 2.1f);
            DrawCapsule(a, s, s, new Vector2(31, 14), new Vector2(34, 8), 1.9f);
            DrawCapsule(a, s, s, new Vector2(22, 20), new Vector2(13, 12), 2.1f);
            DrawCapsule(a, s, s, new Vector2(25, 28), new Vector2(35, 25), 1.7f);
            DrawCapsule(a, s, s, new Vector2(24, 27), new Vector2(14, 27), 1.7f);
            return FinalizeSprite("Icon_Sprint", s, s, a);
        }

        private static Sprite CreateShieldIcon()
        {
            const int s = 36;
            var a = new float[s * s];
            DrawCapsule(a, s, s, new Vector2(10, 28), new Vector2(26, 28), 2.2f);
            DrawCapsule(a, s, s, new Vector2(10, 28), new Vector2(11, 16), 2.2f);
            DrawCapsule(a, s, s, new Vector2(26, 28), new Vector2(25, 16), 2.2f);
            DrawCapsule(a, s, s, new Vector2(11, 16), new Vector2(18, 7), 2.4f);
            DrawCapsule(a, s, s, new Vector2(25, 16), new Vector2(18, 7), 2.4f);
            DrawCircleAA(a, s, s, new Vector2(18, 20), 6.2f);
            // Cut dark plus via direct pixel carving
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                    if ((Mathf.Abs(x - 18) < 2 && Mathf.Abs(y - 19) < 6) || (Mathf.Abs(y - 19) < 2 && Mathf.Abs(x - 18) < 6))
                        a[y * s + x] *= 0.15f;
            return FinalizeSprite("Icon_Shield", s, s, a);
        }

        private static Sprite CreateSwapIcon()
        {
            const int s = 40;
            var a = new float[s * s];
            DrawCapsule(a, s, s, new Vector2(9, 25), new Vector2(30, 25), 1.6f);
            DrawCapsule(a, s, s, new Vector2(30, 25), new Vector2(25, 30), 1.6f);
            DrawCapsule(a, s, s, new Vector2(30, 25), new Vector2(25, 20), 1.6f);
            DrawCapsule(a, s, s, new Vector2(31, 14), new Vector2(10, 14), 1.6f);
            DrawCapsule(a, s, s, new Vector2(10, 14), new Vector2(15, 19), 1.6f);
            DrawCapsule(a, s, s, new Vector2(10, 14), new Vector2(15, 9), 1.6f);
            return FinalizeSprite("Icon_Swap", s, s, a);
        }

        private static Sprite CreateSuppressorIcon()
        {
            const int s = 40;
            var a = new float[s * s];
            DrawCapsule(a, s, s, new Vector2(7, 20), new Vector2(15, 20), 2.2f);
            DrawCapsule(a, s, s, new Vector2(16, 20), new Vector2(33, 20), 4.0f);
            return FinalizeSprite("Icon_Supp", s, s, a);
        }

        private static Sprite CreateGyroIcon()
        {
            const int s = 36;
            var a = new float[s * s];
            DrawCircleAA(a, s, s, new Vector2(18, 18), 11f, 1.5f);
            DrawCircleAA(a, s, s, new Vector2(18, 18), 3f);
            DrawCapsule(a, s, s, new Vector2(6, 18), new Vector2(30, 18), 1.1f);
            DrawCapsule(a, s, s, new Vector2(18, 6), new Vector2(18, 30), 1.1f);
            return FinalizeSprite("Icon_Gyro", s, s, a);
        }

        private static Sprite CreateWeaponSilhouette(WeaponCategory cat)
        {
            const int w = 128, h = 48;
            var a = new float[w * h];
            if (cat == WeaponCategory.Sidearm)
            {
                DrawCapsule(a, w, h, new Vector2(36, 30), new Vector2(88, 30), 4.8f); // slide
                DrawCapsule(a, w, h, new Vector2(88, 30), new Vector2(98, 30), 2.2f); // muzzle
                DrawCapsule(a, w, h, new Vector2(40, 26), new Vector2(34, 10), 4.5f); // grip
                DrawCapsule(a, w, h, new Vector2(46, 22), new Vector2(56, 22), 1.6f); // trigger guard
            }
            else if (cat == WeaponCategory.Shotgun)
            {
                DrawCapsule(a, w, h, new Vector2(14, 18), new Vector2(36, 25), 4.2f); // stock
                DrawCapsule(a, w, h, new Vector2(34, 26), new Vector2(76, 27), 4.2f); // receiver
                DrawCapsule(a, w, h, new Vector2(76, 29), new Vector2(116, 29), 2.2f); // barrel
                DrawCapsule(a, w, h, new Vector2(70, 24), new Vector2(96, 24), 2.8f); // pump
            }
            else
            {
                // Stock, receiver, grip, curved mag, handguard/barrel, top optic
                DrawCapsule(a, w, h, new Vector2(14, 25), new Vector2(38, 26), 4.5f); // stock
                DrawCapsule(a, w, h, new Vector2(14, 16), new Vector2(14, 27), 2.8f); // buttpad
                DrawCapsule(a, w, h, new Vector2(38, 27), new Vector2(72, 27), 5.0f); // receiver
                DrawCapsule(a, w, h, new Vector2(44, 21), new Vector2(40, 9), 3.6f);  // grip
                DrawCapsule(a, w, h, new Vector2(60, 22), new Vector2(65, 8), 3.8f);  // curved mag
                DrawCapsule(a, w, h, new Vector2(72, 28), new Vector2(98, 28), 3.8f); // handguard
                DrawCapsule(a, w, h, new Vector2(98, 28), new Vector2(116, 28), 2.0f);// barrel
                DrawCapsule(a, w, h, new Vector2(52, 34), new Vector2(64, 34), 3.2f); // optic
            }
            return FinalizeSprite($"Sil_{cat}", w, h, a);
        }
    }
}
