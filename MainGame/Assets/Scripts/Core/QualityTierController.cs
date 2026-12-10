using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace GTA.Mobile
{
    public enum GraphicsTier
    {
        Low = 0,
        Medium = 1,
        High = 2
    }

    /// <summary>
    /// Manages LOW / MEDIUM / HIGH quality tiers at runtime:
    /// swaps URP quality levels, enforces FPS cap, HDR/MSAA, texture mip limit,
    /// anisotropic limits, shadow softness, and post-processing tier overrides.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class QualityTierController : MonoBehaviour
    {
        private const string PrefKeyTier = "GTA_GraphicsTier";

        public static QualityTierController Instance { get; private set; }

        public GraphicsTier CurrentTier { get; private set; } = GraphicsTier.Low;
        public int TargetFrameRate { get; private set; } = 30;
        private float _overrideRenderScale = -1f;
        private int _overrideShadowMode = -1; // -1=preset, 0=off, 1=hard, 2=soft
        private int _overrideAA = -1; // -1=preset, 0=none, 1=fxaa, 2=smaa
        public float CurrentRenderScale
        {
            get
            {
                var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                return urp != null ? urp.renderScale : 1f;
            }
        }

        public event Action<GraphicsTier> OnTierChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            var existing = FindFirstObjectByType<QualityTierController>();
            if (existing != null)
            {
                Instance = existing;
                return;
            }

            var go = new GameObject("QualityTierController");
            DontDestroyOnLoad(go);
            go.AddComponent<QualityTierController>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            int defaultTier = (int)DetectRecommendedTier();
            int saved = PlayerPrefs.GetInt(PrefKeyTier, defaultTier);
            GraphicsTier initial = (GraphicsTier)Mathf.Clamp(saved, 0, 2);

            ApplyTier(initial, save: false);
            EnforceAndroidImmersiveFullscreen();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus) EnforceAndroidImmersiveFullscreen();
        }

        private static void EnforceAndroidImmersiveFullscreen()
        {
            Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
            Screen.fullScreen = true;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (activity == null) return;
                    activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                    {
                        using (var window = activity.Call<AndroidJavaObject>("getWindow"))
                        using (var decor = window?.Call<AndroidJavaObject>("getDecorView"))
                        {
                            if (decor == null) return;
                            const int flags =
                                0x00001000 | // SYSTEM_UI_FLAG_IMMERSIVE_STICKY
                                0x00000004 | // SYSTEM_UI_FLAG_FULLSCREEN
                                0x00000002 | // SYSTEM_UI_FLAG_HIDE_NAVIGATION
                                0x00000400 | // SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN
                                0x00000200 | // SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION
                                0x00000100;  // SYSTEM_UI_FLAG_LAYOUT_STABLE
                            decor.Call("setSystemUiVisibility", flags);
                        }
                    }));
                }
            }
            catch { }
#endif
        }

        /// <summary>
        /// P8 Device Auto-Tier: classifies Android GPUs & memory (A71 4G -> LOW, mid-tier -> MED, flagship -> HIGH).
        /// </summary>
        public static GraphicsTier DetectRecommendedTier()
        {
            if (!Application.isMobilePlatform)
                return GraphicsTier.High;

            string gpu = (SystemInfo.graphicsDeviceName ?? string.Empty).ToLowerInvariant();
            int ramMb = SystemInfo.systemMemorySize;

            // Adreno 610-618 (Galaxy A71) / Mali-G5x / <=5.5 GB RAM -> LOW (fast 45-60 FPS); mid -> MEDIUM; flagship/PC -> HIGH
            if (gpu.Contains("adreno (tm) 61") && !gpu.Contains("619") ||
                gpu.Contains("adreno (tm) 5") ||
                gpu.Contains("mali-g5") ||
                ramMb <= 5600)
            {
                return GraphicsTier.Low;
            }

            if (gpu.Contains("619") || gpu.Contains("620") || gpu.Contains("640") || gpu.Contains("642") ||
                gpu.Contains("mali-g6") || gpu.Contains("mali-g76") || gpu.Contains("mali-g77") ||
                ramMb <= 8200)
            {
                return GraphicsTier.Medium;
            }

            return GraphicsTier.High;
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ApplyTier(CurrentTier, save: false);
        }

        public void CycleTier()
        {
            int next = ((int)CurrentTier + 1) % 3;
            var preset = (GraphicsTier)next;
            if (TacticalFPS.GameSettingsManager.Instance != null)
            {
                TacticalFPS.GameSettingsManager.Instance.ApplyGraphicsPreset(preset, save: true);
                return;
            }
            _overrideRenderScale = -1f;
            _overrideShadowMode = -1;
            _overrideAA = -1;
            ApplyTier(preset, save: true);
        }

        public void ApplyCustomOverrides(GraphicsTier tier, float renderScale, int targetFps, int shadowMode, int aaMode)
        {
            _overrideRenderScale = Mathf.Clamp(renderScale, 0.50f, 1.00f);
            TargetFrameRate = targetFps >= 120 ? 120 : Mathf.Clamp(targetFps, 30, 120);
            _overrideShadowMode = Mathf.Clamp(shadowMode, 0, 2);
            _overrideAA = Mathf.Clamp(aaMode, 0, 2);
            ApplyTier(tier, save: false, enforceOverrides: true);
        }

        public void ApplyTier(GraphicsTier tier, bool save = true, bool enforceOverrides = false)
        {
            CurrentTier = tier;

            int maxLevel = Mathf.Max(0, QualitySettings.names.Length - 1);
            int targetLevel = Mathf.Clamp((int)tier, 0, maxLevel);
            if (QualitySettings.GetQualityLevel() != targetLevel)
                QualitySettings.SetQualityLevel(targetLevel, true);

            QualitySettings.vSyncCount = 0;
            if (!enforceOverrides && _overrideShadowMode < 0)
                TargetFrameRate = 60;
            Application.targetFrameRate = TargetFrameRate;

            // Preserve full-resolution crisp textures and 4-bone skinning across ALL tiers
            QualitySettings.globalTextureMipmapLimit = 0;
            QualitySettings.maximumLODLevel = 0;
            QualitySettings.skinWeights = tier == GraphicsTier.Low ? SkinWeights.TwoBones : SkinWeights.FourBones;
            QualitySettings.softParticles = tier != GraphicsTier.Low;
            QualitySettings.realtimeReflectionProbes = tier == GraphicsTier.High;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
            int maxAniso = tier == GraphicsTier.Low ? 2 : (tier == GraphicsTier.Medium ? 8 : 16);
            Texture.SetGlobalAnisotropicFilteringLimits(1, maxAniso);

            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                float defaultScale = tier == GraphicsTier.Low ? 0.75f : (tier == GraphicsTier.Medium ? 0.88f : 1.00f);
                urp.renderScale = _overrideRenderScale > 0.1f ? _overrideRenderScale : defaultScale;
                urp.supportsHDR = tier != GraphicsTier.Low;
                urp.msaaSampleCount = tier == GraphicsTier.High ? 4 : (tier == GraphicsTier.Medium ? 2 : 1);
                urp.shadowDistance = tier == GraphicsTier.High ? 120f : (tier == GraphicsTier.Medium ? 90f : 45f);
                urp.shadowCascadeCount = tier == GraphicsTier.High ? 4 : (tier == GraphicsTier.Medium ? 2 : 1);
                urp.supportsCameraDepthTexture = tier != GraphicsTier.Low;
                urp.supportsCameraOpaqueTexture = tier != GraphicsTier.Low;
                SetUrpProp(urp, "mainLightShadowmapResolution", tier == GraphicsTier.High ? 2048 : (tier == GraphicsTier.Medium ? 1024 : 512));
                SetUrpProp(urp, "additionalLightsShadowmapResolution", tier == GraphicsTier.High ? 1024 : 512);
                SetUrpProp(urp, "supportsSoftShadows", tier != GraphicsTier.Low);
            }
            bool hdr = urp != null ? urp.supportsHDR : (tier != GraphicsTier.Low);
            bool msaa = urp != null ? urp.msaaSampleCount > 1 : (tier != GraphicsTier.Low);

            AntialiasingMode aa = tier == GraphicsTier.High
                ? AntialiasingMode.SubpixelMorphologicalAntiAliasing
                : (tier == GraphicsTier.Medium ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None);
            if (_overrideAA >= 0)
            {
                aa = _overrideAA == 2
                    ? AntialiasingMode.SubpixelMorphologicalAntiAliasing
                    : (_overrideAA == 1 ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None);
            }

            var cameras = FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Camera cam in cameras)
            {
                if (cam == null) continue;
                cam.allowHDR = hdr;
                cam.allowMSAA = msaa;

                var camData = cam.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    camData.renderPostProcessing = true;
                    camData.antialiasing = aa;
                    camData.antialiasingQuality = aa == AntialiasingMode.SubpixelMorphologicalAntiAliasing
                        ? AntialiasingQuality.Medium
                        : AntialiasingQuality.Low;
                }
            }

            if (RenderSettings.sun != null)
            {
                if (_overrideShadowMode == 0) RenderSettings.sun.shadows = LightShadows.None;
                else if (_overrideShadowMode == 1) RenderSettings.sun.shadows = LightShadows.Hard;
                else if (_overrideShadowMode == 2) RenderSettings.sun.shadows = LightShadows.Soft;
                else RenderSettings.sun.shadows = tier == GraphicsTier.Low ? LightShadows.Hard : LightShadows.Soft;
            }

            if (save)
            {
                PlayerPrefs.SetInt(PrefKeyTier, (int)tier);
                PlayerPrefs.Save();
            }

            OnTierChanged?.Invoke(tier);
            Debug.Log($"[QualityTierController] Tier={tier}, TargetFPS={TargetFrameRate}, RenderScale={CurrentRenderScale:F2}, HDR={hdr}, MSAA={msaa}");
        }

        private static void SetUrpProp(UniversalRenderPipelineAsset urp, string propName, object value)
        {
            var p = typeof(UniversalRenderPipelineAsset).GetProperty(propName,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            if (p != null && p.CanWrite)
                p.SetValue(urp, value);
        }

        public static string GetShortLabel(GraphicsTier tier)
        {
            switch (tier)
            {
                case GraphicsTier.Low: return "LOW";
                case GraphicsTier.Medium: return "MED";
                default: return "HIGH";
            }
        }
    }
}
