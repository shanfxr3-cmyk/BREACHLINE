using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using GTA.Mobile;

namespace TacticalFPS
{
    public enum SettingsCategory
    {
        Display = 0,
        Graphics = 1,
        Controls = 2,
        Audio = 3,
        Accessibility = 4
    }

    public enum TelemetryDisplayMode
    {
        Off = 0,
        GameplayOnly = 1,
        AlwaysOn = 2
    }

    /// <summary>
    /// Centralized persistent game settings covering Display, Graphics, Controls, Audio, and Accessibility.
    /// Automatically bootstraps before first scene load and pushes updates across engine subsystems.
    /// </summary>
    [DefaultExecutionOrder(-95)]
    public class GameSettingsManager : MonoBehaviour
    {
        public static GameSettingsManager Instance { get; private set; }

        public event Action OnSettingsChanged;

        // PlayerPrefs Keys
        private const string K_Initialized = "BL_SettingsInit_v1";
        private const string K_Preset = "GTA_GraphicsTier";
        private const string K_ResScale = "BL_ResScale";
        private const string K_TargetFps = "BL_TargetFps";
        private const string K_Brightness = "BL_BrightnessBias";
        private const string K_HudScale = "BL_HudScale";
        private const string K_Telemetry = "BL_TelemetryMode";

        private const string K_ShadowMode = "BL_ShadowMode";
        private const string K_AntiAliasing = "BL_AntiAliasing";
        private const string K_Fov = "BL_FieldOfView";
        private const string K_Bodycam = "TacticalFPS_BodycamIntensity";
        private const string K_FxDensity = "BL_FxDensity";

        private const string K_TouchSens = "BL_TouchSens";
        private const string K_AdsMult = "BL_AdsSensMult";
        private const string K_MouseSens = "BL_MouseSens";
        private const string K_GamepadSpeed = "BL_GamepadSpeed";
        private const string K_GyroEnabled = "TacticalFPS_GyroEnabled";
        private const string K_GyroSens = "BL_GyroSens";
        private const string K_InvertY = "BL_InvertY";
        private const string K_TouchAdsHold = "BL_TouchAdsHold";
        private const string K_AutoSprint = "BL_AutoSprint";

        private const string K_MasterVol = "BL_MasterVol";
        private const string K_SfxVol = "BL_SfxVol";
        private const string K_VoVol = "BL_VoVol";
        private const string K_AmbientVol = "BL_AmbientVol";
        private const string K_RadioFilter = "BL_RadioFilter";

        private const string K_MotionScale = "BL_MotionScale";
        private const string K_ReticleColor = "BL_ReticleColor";
        private const string K_ReticleScale = "BL_ReticleScale";
        private const string K_HighContrast = "BL_HighContrast";
        private const string K_SubMode = "BL_SubtitlesMode";
        private const string K_SubOpacity = "BL_SubOpacity";
        private const string K_Haptics = "TacticalFPS_HapticsIntensity";
        private const string K_StartWeapon = "BL_StartWeaponIndex";
        private const string K_Difficulty = "BL_DifficultyMode";

        // Display
        public float ResolutionScale { get; private set; } = 0.56f;
        public int TargetFps { get; private set; } = 30;
        public float BrightnessBias { get; private set; } = 0f;
        public float HudScale { get; private set; } = 1.0f;
        public TelemetryDisplayMode TelemetryMode { get; private set; } = TelemetryDisplayMode.GameplayOnly;

        // Graphics
        public GraphicsTier QualityPreset { get; private set; } = GraphicsTier.Low;
        public int ShadowMode { get; private set; } = 1; // 0=Off, 1=Hard, 2=Soft
        public int AntiAliasing { get; private set; } = 0; // 0=Off, 1=FXAA, 2=SMAA
        public float FieldOfView { get; private set; } = 68f;
        public float BodycamIntensity { get; private set; } = 0.75f;
        public int FxDensity { get; private set; } = 1; // 0=Reduced, 1=Standard, 2=High

        // Controls
        public float TouchSensitivity { get; private set; } = 0.22f;
        public float AdsSensMultiplier { get; private set; } = 0.55f;
        public float MouseSensitivity { get; private set; } = 0.14f;
        public float GamepadLookSpeed { get; private set; } = 165f;
        public bool GyroEnabled { get; private set; } = false;
        public float GyroSensitivity { get; private set; } = 32f;
        public bool InvertY { get; private set; } = false;
        public bool TouchAdsHold { get; private set; } = false;
        public bool AutoSprint { get; private set; } = false;

        // Audio
        public float MasterVolume { get; private set; } = 0.92f;
        public float SfxVolume { get; private set; } = 0.90f;
        public float VoiceVolume { get; private set; } = 1.00f;
        public float AmbientVolume { get; private set; } = 0.75f;
        public bool RadioFilterFx { get; private set; } = true;

        // Accessibility
        public float CameraMotionScale { get; private set; } = 1.0f;
        public int ReticleColorIndex { get; private set; } = 0;
        public float ReticleScale { get; private set; } = 1.0f;
        public bool HighContrastIndicators { get; private set; } = false;
        public int SubtitlesMode { get; private set; } = 1; // 0=Off, 1=Standard, 2=Large
        public float SubtitleBgOpacity { get; private set; } = 0.65f;
        public float HapticsIntensity { get; private set; } = 0.85f;

        // Campaign / Loadout State
        public int SelectedWeaponIndex { get; set; } = 2; // M47-Carbine default
        public int DifficultyIndex { get; set; } = 1; // 0=Operative, 1=Veteran, 2=Realism

        private string _capturedSceneName = string.Empty;
        private float _sceneBaseAmbient = 0.8f;
        private float _sceneBaseSun = 1.2f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            var existing = FindFirstObjectByType<GameSettingsManager>();
            if (existing != null)
            {
                Instance = existing;
                return;
            }
            var go = new GameObject("GameSettingsManager");
            DontDestroyOnLoad(go);
            go.AddComponent<GameSettingsManager>();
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
            LoadOrInitializeDefaults();
        }

        private void OnEnable() => SceneManager.sceneLoaded += HandleSceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= HandleSceneLoaded;

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != _capturedSceneName)
            {
                _capturedSceneName = scene.name;
                _sceneBaseAmbient = RenderSettings.ambientIntensity;
                _sceneBaseSun = RenderSettings.sun != null ? RenderSettings.sun.intensity : 1.15f;
            }
            ApplyAll(save: false);
        }

        public void LoadOrInitializeDefaults()
        {
            if (PlayerPrefs.GetInt(K_Initialized, 0) == 0)
            {
                ResetAllToDefaults(save: true);
                return;
            }

            QualityPreset = (GraphicsTier)Mathf.Clamp(PlayerPrefs.GetInt(K_Preset, (int)QualityTierController.DetectRecommendedTier()), 0, 2);
            ResolutionScale = Mathf.Clamp(PlayerPrefs.GetFloat(K_ResScale, GetPresetRenderScale(QualityPreset)), 0.50f, 1.00f);
            TargetFps = PlayerPrefs.GetInt(K_TargetFps, QualityPreset == GraphicsTier.Low ? 30 : 60);
            BrightnessBias = Mathf.Clamp(PlayerPrefs.GetFloat(K_Brightness, 0f), -0.50f, 0.50f);
            HudScale = Mathf.Clamp(PlayerPrefs.GetFloat(K_HudScale, 1.0f), 0.80f, 1.25f);
            TelemetryMode = (TelemetryDisplayMode)Mathf.Clamp(PlayerPrefs.GetInt(K_Telemetry, 1), 0, 2);

            ShadowMode = Mathf.Clamp(PlayerPrefs.GetInt(K_ShadowMode, QualityPreset == GraphicsTier.Low ? 1 : 2), 0, 2);
            AntiAliasing = Mathf.Clamp(PlayerPrefs.GetInt(K_AntiAliasing, QualityPreset == GraphicsTier.High ? 2 : (QualityPreset == GraphicsTier.Medium ? 1 : 0)), 0, 2);
            FieldOfView = Mathf.Clamp(PlayerPrefs.GetFloat(K_Fov, 68f), 58f, 88f);
            BodycamIntensity = Mathf.Clamp01(PlayerPrefs.GetFloat(K_Bodycam, 0.75f));
            FxDensity = Mathf.Clamp(PlayerPrefs.GetInt(K_FxDensity, QualityPreset == GraphicsTier.Low ? 1 : 2), 0, 2);

            TouchSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(K_TouchSens, 0.22f), 0.08f, 0.55f);
            AdsSensMultiplier = Mathf.Clamp(PlayerPrefs.GetFloat(K_AdsMult, 0.55f), 0.30f, 1.00f);
            MouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(K_MouseSens, 0.14f), 0.04f, 0.45f);
            GamepadLookSpeed = Mathf.Clamp(PlayerPrefs.GetFloat(K_GamepadSpeed, 165f), 80f, 300f);
            GyroEnabled = PlayerPrefs.GetInt(K_GyroEnabled, 0) == 1;
            GyroSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(K_GyroSens, 32f), 10f, 64f);
            InvertY = PlayerPrefs.GetInt(K_InvertY, 0) == 1;
            TouchAdsHold = PlayerPrefs.GetInt(K_TouchAdsHold, 0) == 1;
            AutoSprint = PlayerPrefs.GetInt(K_AutoSprint, 0) == 1;

            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(K_MasterVol, 0.92f));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(K_SfxVol, 0.90f));
            VoiceVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(K_VoVol, 1.00f));
            AmbientVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(K_AmbientVol, 0.75f));
            RadioFilterFx = PlayerPrefs.GetInt(K_RadioFilter, 1) == 1;

            CameraMotionScale = Mathf.Clamp01(PlayerPrefs.GetFloat(K_MotionScale, 1.0f));
            ReticleColorIndex = Mathf.Clamp(PlayerPrefs.GetInt(K_ReticleColor, 0), 0, 3);
            ReticleScale = Mathf.Clamp(PlayerPrefs.GetFloat(K_ReticleScale, 1.0f), 0.80f, 1.60f);
            HighContrastIndicators = PlayerPrefs.GetInt(K_HighContrast, 0) == 1;
            SubtitlesMode = Mathf.Clamp(PlayerPrefs.GetInt(K_SubMode, 1), 0, 2);
            SubtitleBgOpacity = Mathf.Clamp(PlayerPrefs.GetFloat(K_SubOpacity, 0.65f), 0.20f, 0.95f);
            HapticsIntensity = Mathf.Clamp01(PlayerPrefs.GetFloat(K_Haptics, 0.85f));

            SelectedWeaponIndex = PlayerPrefs.GetInt(K_StartWeapon, 2);
            DifficultyIndex = Mathf.Clamp(PlayerPrefs.GetInt(K_Difficulty, 1), 0, 2);

            ApplyAll(save: false);
        }

        public void ResetCategoryToDefaults(SettingsCategory cat)
        {
            switch (cat)
            {
                case SettingsCategory.Display:
                    ResolutionScale = GetPresetRenderScale(QualityPreset);
                    TargetFps = QualityPreset == GraphicsTier.Low ? 30 : 60;
                    BrightnessBias = 0f;
                    HudScale = 1.0f;
                    TelemetryMode = TelemetryDisplayMode.GameplayOnly;
                    break;
                case SettingsCategory.Graphics:
                    ApplyGraphicsPreset(QualityTierController.DetectRecommendedTier(), save: false);
                    FieldOfView = 68f;
                    BodycamIntensity = 0.75f;
                    break;
                case SettingsCategory.Controls:
                    TouchSensitivity = 0.22f;
                    AdsSensMultiplier = 0.55f;
                    MouseSensitivity = 0.14f;
                    GamepadLookSpeed = 165f;
                    GyroEnabled = false;
                    GyroSensitivity = 32f;
                    InvertY = false;
                    TouchAdsHold = false;
                    AutoSprint = false;
                    break;
                case SettingsCategory.Audio:
                    MasterVolume = 0.92f;
                    SfxVolume = 0.90f;
                    VoiceVolume = 1.00f;
                    AmbientVolume = 0.75f;
                    RadioFilterFx = true;
                    break;
                case SettingsCategory.Accessibility:
                    CameraMotionScale = 1.0f;
                    ReticleColorIndex = 0;
                    ReticleScale = 1.0f;
                    HighContrastIndicators = false;
                    SubtitlesMode = 1;
                    SubtitleBgOpacity = 0.65f;
                    HapticsIntensity = 0.85f;
                    break;
            }
            ApplyAll(save: true);
        }

        public void ResetAllToDefaults(bool save = true)
        {
            GraphicsTier rec = QualityTierController.DetectRecommendedTier();
            QualityPreset = rec;
            ResolutionScale = GetPresetRenderScale(rec);
            TargetFps = rec == GraphicsTier.Low ? 30 : 60;
            BrightnessBias = 0f;
            HudScale = 1.0f;
            TelemetryMode = TelemetryDisplayMode.GameplayOnly;

            ShadowMode = rec == GraphicsTier.Low ? 1 : 2;
            AntiAliasing = rec == GraphicsTier.High ? 2 : (rec == GraphicsTier.Medium ? 1 : 0);
            FieldOfView = 68f;
            BodycamIntensity = 0.75f;
            FxDensity = rec == GraphicsTier.Low ? 1 : 2;

            TouchSensitivity = 0.22f;
            AdsSensMultiplier = 0.55f;
            MouseSensitivity = 0.14f;
            GamepadLookSpeed = 165f;
            GyroEnabled = false;
            GyroSensitivity = 32f;
            InvertY = false;
            TouchAdsHold = false;
            AutoSprint = false;

            MasterVolume = 0.92f;
            SfxVolume = 0.90f;
            VoiceVolume = 1.00f;
            AmbientVolume = 0.75f;
            RadioFilterFx = true;

            CameraMotionScale = 1.0f;
            ReticleColorIndex = 0;
            ReticleScale = 1.0f;
            HighContrastIndicators = false;
            SubtitlesMode = 1;
            SubtitleBgOpacity = 0.65f;
            HapticsIntensity = 0.85f;

            ApplyAll(save);
        }

        public static float GetPresetRenderScale(GraphicsTier tier)
        {
            switch (tier)
            {
                case GraphicsTier.Low: return 0.56f;
                case GraphicsTier.Medium: return 0.85f;
                default: return 1.00f;
            }
        }

        public void ApplyGraphicsPreset(GraphicsTier tier, bool save = true)
        {
            QualityPreset = tier;
            ResolutionScale = GetPresetRenderScale(tier);
            TargetFps = tier == GraphicsTier.Low ? 30 : 60;
            ShadowMode = tier == GraphicsTier.Low ? 1 : 2;
            AntiAliasing = tier == GraphicsTier.High ? 2 : (tier == GraphicsTier.Medium ? 1 : 0);
            FxDensity = tier == GraphicsTier.Low ? 1 : 2;
            ApplyAll(save);
        }

        // Individual Setters for live UI bindings
        public void SetResolutionScale(float val) { ResolutionScale = Mathf.Clamp(val, 0.50f, 1.00f); ApplyAll(true); }
        public void SetTargetFps(int fps) { TargetFps = fps; ApplyAll(true); }
        public void SetBrightnessBias(float val) { BrightnessBias = Mathf.Clamp(val, -0.50f, 0.50f); ApplyAll(true); }
        public void SetHudScale(float val) { HudScale = Mathf.Clamp(val, 0.80f, 1.25f); ApplyAll(true); }
        public void SetTelemetryMode(TelemetryDisplayMode mode) { TelemetryMode = mode; ApplyAll(true); }

        public void SetShadowMode(int mode) { ShadowMode = Mathf.Clamp(mode, 0, 2); ApplyAll(true); }
        public void SetAntiAliasing(int mode) { AntiAliasing = Mathf.Clamp(mode, 0, 2); ApplyAll(true); }
        public void SetFieldOfView(float fov) { FieldOfView = Mathf.Clamp(fov, 58f, 88f); ApplyAll(true); }
        public void SetBodycamIntensity(float val) { BodycamIntensity = Mathf.Clamp01(val); ApplyAll(true); }
        public void SetFxDensity(int density) { FxDensity = Mathf.Clamp(density, 0, 2); ApplyAll(true); }

        public void SetTouchSensitivity(float val) { TouchSensitivity = Mathf.Clamp(val, 0.08f, 0.55f); ApplyAll(true); }
        public void SetAdsSensMultiplier(float val) { AdsSensMultiplier = Mathf.Clamp(val, 0.30f, 1.00f); ApplyAll(true); }
        public void SetMouseSensitivity(float val) { MouseSensitivity = Mathf.Clamp(val, 0.04f, 0.45f); ApplyAll(true); }
        public void SetGamepadLookSpeed(float val) { GamepadLookSpeed = Mathf.Clamp(val, 80f, 300f); ApplyAll(true); }
        public void SetGyroEnabled(bool enabled) { GyroEnabled = enabled; ApplyAll(true); }
        public void SetGyroSensitivity(float val) { GyroSensitivity = Mathf.Clamp(val, 10f, 64f); ApplyAll(true); }
        public void SetInvertY(bool inv) { InvertY = inv; ApplyAll(true); }
        public void SetTouchAdsHold(bool hold) { TouchAdsHold = hold; ApplyAll(true); }
        public void SetAutoSprint(bool auto) { AutoSprint = auto; ApplyAll(true); }

        public void SetMasterVolume(float val) { MasterVolume = Mathf.Clamp01(val); ApplyAll(true); }
        public void SetSfxVolume(float val) { SfxVolume = Mathf.Clamp01(val); ApplyAll(true); }
        public void SetVoiceVolume(float val) { VoiceVolume = Mathf.Clamp01(val); ApplyAll(true); }
        public void SetAmbientVolume(float val) { AmbientVolume = Mathf.Clamp01(val); ApplyAll(true); }
        public void SetRadioFilterFx(bool on) { RadioFilterFx = on; ApplyAll(true); }

        public void SetCameraMotionScale(float val) { CameraMotionScale = Mathf.Clamp01(val); ApplyAll(true); }
        public void SetReticleColorIndex(int idx) { ReticleColorIndex = Mathf.Clamp(idx, 0, 3); ApplyAll(true); }
        public void SetReticleScale(float val) { ReticleScale = Mathf.Clamp(val, 0.80f, 1.60f); ApplyAll(true); }
        public void SetHighContrastIndicators(bool on) { HighContrastIndicators = on; ApplyAll(true); }
        public void SetSubtitlesMode(int mode) { SubtitlesMode = Mathf.Clamp(mode, 0, 2); ApplyAll(true); }
        public void SetSubtitleBgOpacity(float val) { SubtitleBgOpacity = Mathf.Clamp(val, 0.20f, 0.95f); ApplyAll(true); }
        public void SetHapticsIntensity(float val) { HapticsIntensity = Mathf.Clamp01(val); ApplyAll(true); }

        public Color GetReticleColor()
        {
            switch (ReticleColorIndex)
            {
                case 1: return new Color(0.32f, 1.0f, 0.45f, 1f);
                case 2: return new Color(0.28f, 0.92f, 1.0f, 1f);
                case 3: return new Color(1.0f, 0.72f, 0.22f, 1f);
                default: return Color.white;
            }
        }

        public void SavePrefs()
        {
            PlayerPrefs.SetInt(K_Initialized, 1);
            PlayerPrefs.SetInt(K_Preset, (int)QualityPreset);
            PlayerPrefs.SetFloat(K_ResScale, ResolutionScale);
            PlayerPrefs.SetInt(K_TargetFps, TargetFps);
            PlayerPrefs.SetFloat(K_Brightness, BrightnessBias);
            PlayerPrefs.SetFloat(K_HudScale, HudScale);
            PlayerPrefs.SetInt(K_Telemetry, (int)TelemetryMode);

            PlayerPrefs.SetInt(K_ShadowMode, ShadowMode);
            PlayerPrefs.SetInt(K_AntiAliasing, AntiAliasing);
            PlayerPrefs.SetFloat(K_Fov, FieldOfView);
            PlayerPrefs.SetFloat(K_Bodycam, BodycamIntensity);
            PlayerPrefs.SetInt(K_FxDensity, FxDensity);

            PlayerPrefs.SetFloat(K_TouchSens, TouchSensitivity);
            PlayerPrefs.SetFloat(K_AdsMult, AdsSensMultiplier);
            PlayerPrefs.SetFloat(K_MouseSens, MouseSensitivity);
            PlayerPrefs.SetFloat(K_GamepadSpeed, GamepadLookSpeed);
            PlayerPrefs.SetInt(K_GyroEnabled, GyroEnabled ? 1 : 0);
            PlayerPrefs.SetFloat(K_GyroSens, GyroSensitivity);
            PlayerPrefs.SetInt(K_InvertY, InvertY ? 1 : 0);
            PlayerPrefs.SetInt(K_TouchAdsHold, TouchAdsHold ? 1 : 0);
            PlayerPrefs.SetInt(K_AutoSprint, AutoSprint ? 1 : 0);

            PlayerPrefs.SetFloat(K_MasterVol, MasterVolume);
            PlayerPrefs.SetFloat(K_SfxVol, SfxVolume);
            PlayerPrefs.SetFloat(K_VoVol, VoiceVolume);
            PlayerPrefs.SetFloat(K_AmbientVol, AmbientVolume);
            PlayerPrefs.SetInt(K_RadioFilter, RadioFilterFx ? 1 : 0);

            PlayerPrefs.SetFloat(K_MotionScale, CameraMotionScale);
            PlayerPrefs.SetInt(K_ReticleColor, ReticleColorIndex);
            PlayerPrefs.SetFloat(K_ReticleScale, ReticleScale);
            PlayerPrefs.SetInt(K_HighContrast, HighContrastIndicators ? 1 : 0);
            PlayerPrefs.SetInt(K_SubMode, SubtitlesMode);
            PlayerPrefs.SetFloat(K_SubOpacity, SubtitleBgOpacity);
            PlayerPrefs.SetFloat(K_Haptics, HapticsIntensity);

            PlayerPrefs.SetInt(K_StartWeapon, SelectedWeaponIndex);
            PlayerPrefs.SetInt(K_Difficulty, DifficultyIndex);
            PlayerPrefs.Save();
        }

        public void ApplyAll(bool save = true)
        {
            if (save) SavePrefs();

            // Audio Master
            AudioListener.volume = MasterVolume;
            var audioMgr = FindFirstObjectByType<TacticalAudioManager>();
            if (audioMgr != null)
                audioMgr.ApplyAudioSettings(SfxVolume, VoiceVolume, AmbientVolume, RadioFilterFx);

            // Quality & Display Pipeline
            if (QualityTierController.Instance != null)
                QualityTierController.Instance.ApplyCustomOverrides(QualityPreset, ResolutionScale, TargetFps, ShadowMode, AntiAliasing);
            else
                Application.targetFrameRate = TargetFps >= 120 ? 120 : TargetFps;

            // Brightness / EV Bias applied cleanly across active lighting
            float evMult = Mathf.Pow(2f, BrightnessBias * 0.65f);
            if (!string.IsNullOrEmpty(_capturedSceneName))
            {
                RenderSettings.ambientIntensity = Mathf.Clamp(_sceneBaseAmbient * evMult, 0.35f, 1.85f);
                if (RenderSettings.sun != null)
                    RenderSettings.sun.intensity = Mathf.Clamp(_sceneBaseSun * evMult, 0.45f, 2.25f);
            }

            // Bodycam Post-FX & Brightness
            var bodycam = FindFirstObjectByType<BodycamRigEffect>();
            if (bodycam != null && Mathf.Abs(bodycam.Intensity - BodycamIntensity) > 0.005f)
                bodycam.SetIntensity(BodycamIntensity);

            // Input & Controls
            if (FPSInputHub.Instance != null)
                FPSInputHub.Instance.ApplyControlSettings(TouchSensitivity, MouseSensitivity, GamepadLookSpeed, GyroEnabled, GyroSensitivity, InvertY, AutoSprint);

            // Camera FOV & Accessibility Motion Scale
            var fps = FindFirstObjectByType<FPSController>();
            if (fps != null)
                fps.ApplyVisualSettings(FieldOfView, CameraMotionScale, AdsSensMultiplier);

            // Haptics
            if (TacticalHapticsManager.Instance != null)
                TacticalHapticsManager.Instance.SetIntensity(HapticsIntensity);

            // HUD Scale, Reticle Accessibility & ADS Hold/Toggle
            if (FPSTouchHUD.Instance != null)
                FPSTouchHUD.Instance.ApplyHudSettings(HudScale, GetReticleColor(), ReticleScale, TouchAdsHold, HighContrastIndicators, SubtitlesMode, SubtitleBgOpacity);

            // Telemetry Visibility (Main Menu stays clean by default in GameplayOnly mode)
            if (PerformanceOverlay.Instance != null)
            {
                bool isMenu = SceneManager.GetActiveScene().name == "MainMenu";
                bool showOverlay = TelemetryMode == TelemetryDisplayMode.AlwaysOn ||
                                   (TelemetryMode == TelemetryDisplayMode.GameplayOnly && !isMenu);
                PerformanceOverlay.Instance.SetOverlayEnabled(showOverlay);
            }

            OnSettingsChanged?.Invoke();
        }
    }
}
