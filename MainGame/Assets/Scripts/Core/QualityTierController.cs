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

            // Adreno 610-618 (e.g. Galaxy A71 4G SD730) or low RAM -> LOW
            if (gpu.Contains("adreno (tm) 61") && !gpu.Contains("619") ||
                gpu.Contains("adreno (tm) 5") ||
                gpu.Contains("mali-g5") ||
                ramMb <= 5600)
            {
                return GraphicsTier.Low;
            }

            // Mid-range Adreno 619/620/64x or Mali-G6x/G76/G77 (e.g. Poco M6 Pro 5G) -> MEDIUM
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
                TargetFrameRate = tier == GraphicsTier.Low ? 30 : 60;
            Application.targetFrameRate = TargetFrameRate;

            // Preserve full-resolution crisp textures across ALL tiers (ASTC 6x6 already keeps VRAM low)
            QualitySettings.globalTextureMipmapLimit = 0;
            QualitySettings.maximumLODLevel = 0;
            QualitySettings.skinWeights = SkinWeights.TwoBones;
            QualitySettings.softParticles = true;
            QualitySettings.anisotropicFiltering = tier == GraphicsTier.Low ? AnisotropicFiltering.Disable : AnisotropicFiltering.Enable;
            int maxAniso = tier == GraphicsTier.Low ? 0 : (tier == GraphicsTier.Medium ? 4 : 8);
            int minAniso = tier == GraphicsTier.Low ? 0 : -1;
            Texture.SetGlobalAnisotropicFilteringLimits(minAniso, maxAniso);

            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null && _overrideRenderScale > 0.1f)
                urp.renderScale = _overrideRenderScale;
            bool hdr = urp != null ? urp.supportsHDR : true;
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
