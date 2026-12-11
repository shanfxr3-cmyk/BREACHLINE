using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using GTA.Mobile;

namespace TacticalFPS
{
    /// <summary>
    /// Shared AAA tabbed Settings / Options overlay used cleanly by both the Main Menu
    /// and the In-Game Pause Menu. Organized into Display, Graphics, Controls, Audio, and Accessibility.
    /// </summary>
    public class TacticalOptionsUI : MonoBehaviour
    {
        private GameObject _root;
        private Font _font;
        private SettingsCategory _activeCategory = SettingsCategory.Display;
        private Transform _contentParent;
        private Text _headerSubtitle;
        private readonly Dictionary<SettingsCategory, Image> _tabBgs = new Dictionary<SettingsCategory, Image>();
        private readonly Dictionary<SettingsCategory, Image> _tabAccents = new Dictionary<SettingsCategory, Image>();
        private Action _onCloseCallback;

        private static readonly Color BgGlass = new Color(0.043f, 0.059f, 0.078f, 0.90f);      // #0B0F14
        private static readonly Color CardBg = new Color(0.078f, 0.106f, 0.137f, 0.72f);       // #141B23
        private static readonly Color CardRim = new Color(1f, 1f, 1f, 0.14f);                    // #FFFFFF @ 14%
        private static readonly Color TabIdleBg = new Color(0.078f, 0.106f, 0.137f, 0.65f);    // #141B23
        private static readonly Color TabActiveBg = new Color(0.122f, 0.165f, 0.212f, 0.90f);  // #1F2A36
        private static readonly Color AccentCyan = new Color(0.306f, 0.659f, 0.871f, 1f);      // #4EA8DE
        private static readonly Color AccentAmber = new Color(0.898f, 0.663f, 0.231f, 1f);     // #E5A93B
        private static readonly Color TextPrimary = new Color(0.941f, 0.957f, 0.973f, 1f);     // #F0F4F8
        private static readonly Color TextSecondary = new Color(0.545f, 0.596f, 0.651f, 1f);   // #8B98A6

        public bool IsOpen => _root != null && _root.activeSelf;

        public static TacticalOptionsUI Create(Transform canvasParent, Action onClose = null)
        {
            var go = new GameObject("TacticalOptionsUI", typeof(RectTransform), typeof(TacticalOptionsUI));
            go.transform.SetParent(canvasParent, false);
            var rt = go.GetComponent<RectTransform>();
            Stretch(rt, 0f, 0f);
            var ui = go.GetComponent<TacticalOptionsUI>();
            ui._onCloseCallback = onClose;
            ui.BuildLayout();
            ui.Hide();
            return ui;
        }

        public void Show(SettingsCategory startTab = SettingsCategory.Display)
        {
            if (_root == null) BuildLayout();
            _root.SetActive(true);
            SelectCategory(startTab);
        }

        public void Hide()
        {
            if (_root != null) _root.SetActive(false);
        }

        private void PlayClick(float pitch = 1f)
        {
            FindFirstObjectByType<TacticalAudioManager>()?.PlayUIClick(pitch);
            TacticalHapticsManager.Instance?.TriggerUIMicroClick();
        }

        private void BuildLayout()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("sans-serif", 20);

            _root = new GameObject("OptionsRoot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            _root.transform.SetParent(transform, false);
            Stretch(_root.GetComponent<RectTransform>(), 0f, 0f);
            var dim = _root.GetComponent<Image>();
            dim.color = new Color(0.027f, 0.039f, 0.055f, 0.72f); // #070A0E @ 72%

            // Main 90% x 86% frosted obsidian modal with 2px corners & 1px hairline border
            var modal = MakePanel(_root.transform, "ModalContainer",
                new Vector2(0.05f, 0.07f), new Vector2(0.95f, 0.93f), BgGlass, CardRim, pill: false);

            // Header strip
            var title = MakeLabel(modal.transform, "Title", 26, TextAnchor.MiddleLeft, TextPrimary);
            title.text = "SYSTEM OPTIONS  //  CONFIGURATION";
            var tRt = title.rectTransform;
            tRt.anchorMin = new Vector2(0f, 1f); tRt.anchorMax = new Vector2(0.60f, 1f);
            tRt.pivot = new Vector2(0f, 1f);
            tRt.anchoredPosition = new Vector2(28f, -14f); tRt.sizeDelta = new Vector2(0f, 34f);

            _headerSubtitle = MakeLabel(modal.transform, "LiveSummary", 13, TextAnchor.MiddleLeft, TextSecondary);
            var hsRt = _headerSubtitle.rectTransform;
            hsRt.anchorMin = new Vector2(0f, 1f); hsRt.anchorMax = new Vector2(0.60f, 1f);
            hsRt.pivot = new Vector2(0f, 1f);
            hsRt.anchoredPosition = new Vector2(28f, -44f); hsRt.sizeDelta = new Vector2(0f, 22f);

            // Top-right Input label + Square X close button
            var inputTxt = MakeLabel(modal.transform, "InputLabel", 12, TextAnchor.MiddleRight, TextSecondary);
            inputTxt.text = FPSInputHub.Instance != null ? $"INPUT: {FPSInputHub.Instance.ActiveTransportBadge}" : "INPUT: MOBILE TOUCH";
            var inRt = inputTxt.rectTransform;
            inRt.anchorMin = new Vector2(0.62f, 1f); inRt.anchorMax = new Vector2(1f, 1f);
            inRt.pivot = new Vector2(1f, 1f);
            inRt.anchoredPosition = new Vector2(-78f, -20f); inRt.sizeDelta = new Vector2(0f, 32f);

            var closeSq = MakePanel(modal.transform, "Btn_CloseX", new Vector2(0.955f, 0.915f), new Vector2(0.985f, 0.975f), CardBg, CardRim, pill: false);
            var xLbl = MakeLabel(closeSq.transform, "X", 18, TextAnchor.MiddleCenter, TextPrimary);
            xLbl.text = "✕";
            Stretch(xLbl.rectTransform, 0f, 0f);
            closeSq.AddComponent<Button>().onClick.AddListener(() =>
            {
                PlayClick(0.96f);
                GameSettingsManager.Instance?.SavePrefs();
                Hide();
                _onCloseCallback?.Invoke();
            });

            // Top thin divider
            var div = new GameObject("Divider", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            div.transform.SetParent(modal.transform, false);
            var dRt = div.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0f, 1f); dRt.anchorMax = new Vector2(1f, 1f);
            dRt.offsetMin = new Vector2(24f, -66f); dRt.offsetMax = new Vector2(-24f, -64f);
            div.GetComponent<Image>().color = new Color(0.80f, 0.90f, 1f, 0.16f);

            // Left Category Sidebar (24% width)
            var sidebar = new GameObject("CategorySidebar", typeof(RectTransform));
            sidebar.transform.SetParent(modal.transform, false);
            var sbRt = sidebar.GetComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(0f, 0f); sbRt.anchorMax = new Vector2(0.24f, 1f);
            sbRt.offsetMin = new Vector2(24f, 78f); sbRt.offsetMax = new Vector2(-8f, -82f);

            var categories = new[]
            {
                (SettingsCategory.Display, "DISPLAY", "Resolution, FPS, HUD"),
                (SettingsCategory.Graphics, "GRAPHICS", "Preset, Shadows, FOV"),
                (SettingsCategory.Controls, "CONTROLS", "Sensitivity, Gyro, ADS"),
                (SettingsCategory.Audio, "AUDIO", "Volume & Comms Mix"),
                (SettingsCategory.Accessibility, "ACCESSIBILITY", "Motion, Reticle, Text")
            };

            float stepY = 0.88f / categories.Length;
            for (int i = 0; i < categories.Length; i++)
            {
                var (cat, label, sub) = categories[i];
                CreateCategoryTab(sidebar.transform, cat, label, sub, 1f - (i + 1) * stepY, 1f - i * stepY);
            }

            // Sidebar bottom: side-by-side RESET SECTION and RESET ALL
            CreateFooterButton(modal.transform, "Btn_ResetTab", "RESET SECTION", new Vector2(0f, 0f), new Vector2(24f, 20f), new Vector2(180f, 44f),
                CardBg, CardRim, () =>
                {
                    PlayClick(0.88f);
                    GameSettingsManager.Instance?.ResetCategoryToDefaults(_activeCategory);
                    RebuildActiveTab();
                });

            CreateFooterButton(modal.transform, "Btn_ResetAll", "RESET ALL", new Vector2(0f, 0f), new Vector2(214f, 20f), new Vector2(148f, 44f),
                CardBg, CardRim, () =>
                {
                    PlayClick(0.80f);
                    GameSettingsManager.Instance?.ResetAllToDefaults(true);
                    RebuildActiveTab();
                });

            // Right Scrollable Settings Area
            var scrollGo = new GameObject("ScrollArea", typeof(RectTransform), typeof(ScrollRect), typeof(Image), typeof(Mask));
            scrollGo.transform.SetParent(modal.transform, false);
            var scRt = scrollGo.GetComponent<RectTransform>();
            scRt.anchorMin = new Vector2(0.25f, 0f); scRt.anchorMax = new Vector2(1f, 1f);
            scRt.offsetMin = new Vector2(8f, 78f); scRt.offsetMax = new Vector2(-24f, -82f);
            scrollGo.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.05f, 0.32f);
            scrollGo.GetComponent<Mask>().showMaskGraphic = true;

            var viewportContent = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            viewportContent.transform.SetParent(scrollGo.transform, false);
            var vcRt = viewportContent.GetComponent<RectTransform>();
            vcRt.anchorMin = new Vector2(0f, 1f); vcRt.anchorMax = new Vector2(1f, 1f);
            vcRt.pivot = new Vector2(0.5f, 1f);
            vcRt.offsetMin = new Vector2(12f, 0f); vcRt.offsetMax = new Vector2(-12f, 0f);

            var vlg = viewportContent.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.padding = new RectOffset(8, 8, 12, 16);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = viewportContent.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.content = vcRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 28f;
            sr.movementType = ScrollRect.MovementType.Clamped;
            _contentParent = viewportContent.transform;

            // Footer Right: Solid Tactical Amber SAVE & BACK button with dark #0B0F14 bold text
            CreateFooterButton(modal.transform, "Btn_Close", "SAVE & BACK", new Vector2(1f, 0f), new Vector2(-24f, 18f), new Vector2(220f, 46f),
                AccentAmber, AccentAmber, () =>
                {
                    PlayClick(1.12f);
                    GameSettingsManager.Instance?.SavePrefs();
                    Hide();
                    _onCloseCallback?.Invoke();
                }, pivotRight: true, darkText: true);
        }

        private void CreateCategoryTab(Transform parent, SettingsCategory cat, string title, string subtitle, float minY, float maxY)
        {
            var go = new GameObject($"Tab_{cat}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, minY);
            rt.anchorMax = new Vector2(1f, maxY);
            rt.offsetMin = new Vector2(0f, 5f);
            rt.offsetMax = new Vector2(0f, -5f);

            var img = go.GetComponent<Image>();
            img.sprite = ProceduralUISprites.RoundedPanel;
            img.type = Image.Type.Sliced;
            img.color = TabIdleBg;
            _tabBgs[cat] = img;

            var accent = new GameObject("Accent", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            accent.transform.SetParent(go.transform, false);
            var aRt = accent.GetComponent<RectTransform>();
            aRt.anchorMin = new Vector2(0f, 0.14f); aRt.anchorMax = new Vector2(0f, 0.86f);
            aRt.pivot = new Vector2(0f, 0.5f);
            aRt.anchoredPosition = new Vector2(4f, 0f); aRt.sizeDelta = new Vector2(5f, 0f);
            var aImg = accent.GetComponent<Image>();
            aImg.color = AccentAmber;
            aImg.raycastTarget = false;
            _tabAccents[cat] = aImg;

            var tLbl = MakeLabel(go.transform, "Lbl", 18, TextAnchor.UpperLeft, Color.white);
            tLbl.text = title;
            var tlRt = tLbl.rectTransform;
            tlRt.anchorMin = new Vector2(0f, 0.45f); tlRt.anchorMax = new Vector2(1f, 1f);
            tlRt.offsetMin = new Vector2(18f, 0f); tlRt.offsetMax = new Vector2(-10f, -10f);

            var sLbl = MakeLabel(go.transform, "Sub", 12, TextAnchor.UpperLeft, new Color(0.72f, 0.80f, 0.88f, 0.82f));
            sLbl.text = subtitle;
            sLbl.fontStyle = FontStyle.Normal;
            var slRt = sLbl.rectTransform;
            slRt.anchorMin = new Vector2(0f, 0f); slRt.anchorMax = new Vector2(1f, 0.48f);
            slRt.offsetMin = new Vector2(18f, 8f); slRt.offsetMax = new Vector2(-10f, 0f);

            go.GetComponent<Button>().onClick.AddListener(() =>
            {
                PlayClick(1.04f);
                SelectCategory(cat);
            });
        }

        public void SelectCategory(SettingsCategory cat)
        {
            _activeCategory = cat;
            foreach (var kv in _tabBgs)
                kv.Value.color = kv.Key == cat ? TabActiveBg : TabIdleBg;
            foreach (var kv in _tabAccents)
                kv.Value.enabled = kv.Key == cat;
            RebuildActiveTab();
        }

        private void RebuildActiveTab()
        {
            if (_contentParent == null) return;
            for (int i = _contentParent.childCount - 1; i >= 0; i--)
                Destroy(_contentParent.GetChild(i).gameObject);

            var s = GameSettingsManager.Instance;
            if (s == null) return;

            switch (_activeCategory)
            {
                case SettingsCategory.Display:
                    AddSectionBanner("DISPLAY & OUTPUT");
                    AddSliderRow("Render Resolution Scale", "Lower values boost Adreno FPS; 0.56x recommended for Galaxy A71", 0.50f, 1.00f, v => $"{v:F2}x",
                        () => s.ResolutionScale, v => s.SetResolutionScale(v));
                    AddStepperRow("Target Frame Rate Cap", "Balances battery thermal stability vs smoothness",
                        new[] { "30 FPS", "45 FPS", "60 FPS", "120 FPS" },
                        () => s.TargetFps >= 120 ? 3 : (s.TargetFps >= 60 ? 2 : (s.TargetFps >= 45 ? 1 : 0)),
                        idx => s.SetTargetFps(idx == 3 ? 120 : (idx == 2 ? 60 : (idx == 1 ? 45 : 30))));
                    AddSliderRow("Brightness / EV Bias", "Adjust overall scene & shadow visibility", -0.50f, 0.50f, v => v >= 0 ? $"+{v:F2}" : $"{v:F2}",
                        () => s.BrightnessBias, v => s.SetBrightnessBias(v));
                    AddSliderRow("HUD Scale", "Scale on-screen buttons, radar, and tactical telemetry", 0.80f, 1.25f, v => $"{Mathf.RoundToInt(v * 100f)}%",
                        () => s.HudScale, v => s.SetHudScale(v));
                    AddStepperRow("FPS & Telemetry Overlay", "Show live frame times and internal render resolution",
                        new[] { "OFF", "GAMEPLAY ONLY", "ALWAYS ON" },
                        () => (int)s.TelemetryMode, idx => s.SetTelemetryMode((TelemetryDisplayMode)idx));
                    break;

                case SettingsCategory.Graphics:
                    AddSectionBanner("GRAPHICS PIPELINE");
                    AddStepperRow("Master Quality Preset", "One-tap LOW (A71 30fps), MEDIUM (Mid-tier), or HIGH preset",
                        new[] { "LOW", "MEDIUM", "HIGH" },
                        () => (int)s.QualityPreset, idx => { s.ApplyGraphicsPreset((GraphicsTier)idx); RebuildActiveTab(); });
                    AddStepperRow("Directional Sun Shadows", "Hard shadows maximize mobile frame rates",
                        new[] { "OFF", "HARD", "SOFT" },
                        () => s.ShadowMode, idx => s.SetShadowMode(idx));
                    AddStepperRow("Anti-Aliasing", "FXAA / SMAA edge smoothing (adds GPU load on Low devices)",
                        new[] { "OFF", "FXAA", "SMAA" },
                        () => s.AntiAliasing, idx => s.SetAntiAliasing(idx));
                    AddSliderRow("Bodycam Lens & Post-FX", "Lens curvature, film grain, vignette & handheld look", 0f, 1f, v => $"{Mathf.RoundToInt(v * 100f)}%",
                        () => s.BodycamIntensity, v => s.SetBodycamIntensity(v));
                    AddSliderRow("Field of View (FOV)", "Horizontal hip-fire tactical camera angle", 58f, 88f, v => $"{Mathf.RoundToInt(v)}°",
                        () => s.FieldOfView, v => s.SetFieldOfView(v));
                    AddStepperRow("Combat Particle & Casing FX", "Controls brass shell ejection & spark density",
                        new[] { "REDUCED", "STANDARD", "HIGH" },
                        () => s.FxDensity, idx => s.SetFxDensity(idx));
                    break;

                case SettingsCategory.Controls:
                    AddSectionBanner("AIMING & INPUT");
                    AddSliderRow("Touch Look Sensitivity", "Right-thumb swipe turn speed", 0.08f, 0.55f, v => $"{v:F2}",
                        () => s.TouchSensitivity, v => s.SetTouchSensitivity(v));
                    AddSliderRow("ADS Aim Sensitivity Multiplier", "Precision slowdown while aiming down sights", 0.30f, 1.00f, v => $"{Mathf.RoundToInt(v * 100f)}%",
                        () => s.AdsSensMultiplier, v => s.SetAdsSensMultiplier(v));
                    AddSliderRow("Mouse Sensitivity (OTG/PC)", "External USB/Bluetooth mouse look multiplier", 0.04f, 0.45f, v => $"{v:F2}",
                        () => s.MouseSensitivity, v => s.SetMouseSensitivity(v));
                    AddSliderRow("Controller Look Speed", "Right-stick angular velocity for Xbox / DualSense pads", 80f, 300f, v => $"{Mathf.RoundToInt(v)}°/s",
                        () => s.GamepadLookSpeed, v => s.SetGamepadLookSpeed(v));
                    AddToggleRow("Gyroscope Micro-Aim", "Tilt phone smoothly to fine-tune headshots while firing",
                        () => s.GyroEnabled, v => s.SetGyroEnabled(v));
                    AddSliderRow("Gyroscope Sensitivity", "Motion aim response multiplier when Gyro is enabled", 10f, 64f, v => $"{Mathf.RoundToInt(v)}",
                        () => s.GyroSensitivity, v => s.SetGyroSensitivity(v));
                    AddToggleRow("Invert Y-Axis", "Flip vertical pitch up/down direction",
                        () => s.InvertY, v => s.SetInvertY(v));
                    AddStepperRow("Touch ADS Behavior", "Toggle taps once to stay aimed; Hold aims while pressed",
                        new[] { "TOGGLE", "HOLD" },
                        () => s.TouchAdsHold ? 1 : 0, idx => s.SetTouchAdsHold(idx == 1));
                    AddToggleRow("Auto Tactical Sprint", "Automatically sprint when pushing left stick full forward",
                        () => s.AutoSprint, v => s.SetAutoSprint(v));
                    break;

                case SettingsCategory.Audio:
                    AddSectionBanner("MIXER & RADIO COMMS");
                    AddSliderRow("Master Volume", "Global output level across gameplay & menus", 0f, 1f, v => $"{Mathf.RoundToInt(v * 100f)}%",
                        () => s.MasterVolume, v => s.SetMasterVolume(v));
                    AddSliderRow("Weapons & Combat SFX", "Gunshots, suppressors, casings, reloads, footsteps", 0f, 1f, v => $"{Mathf.RoundToInt(v * 100f)}%",
                        () => s.SfxVolume, v => s.SetSfxVolume(v));
                    AddSliderRow("Voiceover & Squad Comms", "Nathan Kane, Squadmates, and The Architect transmissions", 0f, 1f, v => $"{Mathf.RoundToInt(v * 100f)}%",
                        () => s.VoiceVolume, v => s.SetVoiceVolume(v));
                    AddSliderRow("Ambient & Environmental Audio", "Compound acoustics and tactical drones", 0f, 1f, v => $"{Mathf.RoundToInt(v * 100f)}%",
                        () => s.AmbientVolume, v => s.SetAmbientVolume(v));
                    AddToggleRow("Tactical Headset Radio Filter", "Applies authentic squelch & bandpass comms EQ to radio voices",
                        () => s.RadioFilterFx, v => s.SetRadioFilterFx(v));
                    break;

                case SettingsCategory.Accessibility:
                    AddSectionBanner("COMFORT & VISUAL CLARITY");
                    AddSliderRow("Camera Shake & Motion Bob", "Set lower (or 0%) to eliminate handheld camera motion", 0f, 1f, v => $"{Mathf.RoundToInt(v * 100f)}%",
                        () => s.CameraMotionScale, v => s.SetCameraMotionScale(v));
                    AddStepperRow("Reticle Color Preset", "High-visibility tint for crosshair & ADS cues",
                        new[] { "CLASSIC WHITE", "TACTICAL GREEN", "HIGH-VIS CYAN", "AMBER GOLD" },
                        () => s.ReticleColorIndex, idx => s.SetReticleColorIndex(idx));
                    AddSliderRow("Reticle & Hitmarker Size", "Scale center aim reticle and hit markers", 0.80f, 1.60f, v => $"{Mathf.RoundToInt(v * 100f)}%",
                        () => s.ReticleScale, v => s.SetReticleScale(v));
                    AddToggleRow("High-Contrast Indicators", "Boost reticle, prompt, and objective pill border contrast",
                        () => s.HighContrastIndicators, v => s.SetHighContrastIndicators(v));
                    AddStepperRow("Dialogue Subtitles & Captions", "Display radio transmissions with speaker callsigns",
                        new[] { "OFF", "STANDARD", "LARGE TEXT" },
                        () => s.SubtitlesMode, idx => s.SetSubtitlesMode(idx));
                    AddSliderRow("Subtitle Backdrop Opacity", "Darken caption background for maximum readability", 0.20f, 0.95f, v => $"{Mathf.RoundToInt(v * 100f)}%",
                        () => s.SubtitleBgOpacity, v => s.SetSubtitleBgOpacity(v));
                    AddSliderRow("Controller Haptics Intensity", "Dual-motor rumble feedback on Gamepad / trigger clicks", 0f, 1f, v => $"{Mathf.RoundToInt(v * 100f)}%",
                        () => s.HapticsIntensity, v => s.SetHapticsIntensity(v));
                    break;
            }

            RefreshHeaderSummary();
        }

        private void RefreshHeaderSummary()
        {
            var s = GameSettingsManager.Instance;
            if (_headerSubtitle == null || s == null) return;
            int rw = Mathf.RoundToInt(Screen.width * s.ResolutionScale);
            int rh = Mathf.RoundToInt(Screen.height * s.ResolutionScale);
            string fpsLabel = s.TargetFps >= 120 ? "MAX FPS" : $"{s.TargetFps} FPS CAP";
            _headerSubtitle.text = $"PRESET: {s.QualityPreset.ToString().ToUpper()}  |  {rw}x{rh} ({s.ResolutionScale:F2}x)  |  {fpsLabel}";
        }

        private void AddSectionBanner(string heading)
        {
            var go = new GameObject("SecBanner", typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(_contentParent, false);
            go.GetComponent<LayoutElement>().preferredHeight = 28f;
            var txt = MakeLabel(go.transform, "Txt", 13, TextAnchor.LowerLeft, AccentAmber);
            txt.text = heading;
            Stretch(txt.rectTransform, 6f, 0f);
        }

        private GameObject CreateRowCard(string name, float height)
        {
            var card = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            card.transform.SetParent(_contentParent, false);
            card.GetComponent<LayoutElement>().preferredHeight = height;
            var img = card.GetComponent<Image>();
            img.sprite = ProceduralUISprites.RoundedPanel;
            img.type = Image.Type.Sliced;
            img.color = CardBg;

            var rim = new GameObject("Rim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rim.transform.SetParent(card.transform, false);
            Stretch(rim.GetComponent<RectTransform>(), 0f, 0f);
            var rImg = rim.GetComponent<Image>();
            rImg.sprite = ProceduralUISprites.RoundedPanelBorder;
            rImg.type = Image.Type.Sliced;
            rImg.color = CardRim;
            rImg.raycastTarget = false;
            return card;
        }

        private void AddRowTitleDesc(Transform card, string label, string desc)
        {
            var t = MakeLabel(card, "Title", 16, TextAnchor.MiddleLeft, Color.white);
            t.text = label;
            var tRt = t.rectTransform;
            tRt.anchorMin = new Vector2(0f, 0.45f); tRt.anchorMax = new Vector2(0.54f, 1f);
            tRt.offsetMin = new Vector2(16f, 0f); tRt.offsetMax = new Vector2(0f, -6f);

            var d = MakeLabel(card, "Desc", 12, TextAnchor.UpperLeft, new Color(0.74f, 0.82f, 0.90f, 0.78f));
            d.text = desc;
            d.fontStyle = FontStyle.Normal;
            var dRt = d.rectTransform;
            dRt.anchorMin = new Vector2(0f, 0f); dRt.anchorMax = new Vector2(0.54f, 0.48f);
            dRt.offsetMin = new Vector2(16f, 6f); dRt.offsetMax = Vector2.zero;
        }

        private void AddSliderRow(string label, string desc, float min, float max, Func<float, string> fmt, Func<float> getter, Action<float> setter)
        {
            var card = CreateRowCard($"Row_{label}", 66f);
            AddRowTitleDesc(card.transform, label, desc);

            var valLbl = MakeLabel(card.transform, "Value", 16, TextAnchor.MiddleRight, AccentCyan);
            var vRt = valLbl.rectTransform;
            vRt.anchorMin = new Vector2(0.86f, 0f); vRt.anchorMax = new Vector2(1f, 1f);
            vRt.offsetMin = Vector2.zero; vRt.offsetMax = new Vector2(-16f, 0f);
            valLbl.text = fmt(getter());

            var sGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            sGo.transform.SetParent(card.transform, false);
            var sRt = sGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.56f, 0.22f); sRt.anchorMax = new Vector2(0.85f, 0.78f);
            sRt.offsetMin = Vector2.zero; sRt.offsetMax = Vector2.zero;

            var bg = new GameObject("Bg", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bg.transform.SetParent(sGo.transform, false);
            var bgRt = bg.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.36f); bgRt.anchorMax = new Vector2(1f, 0.64f);
            bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
            var bgImg = bg.GetComponent<Image>();
            bgImg.sprite = ProceduralUISprites.RoundedPill;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = new Color(1f, 1f, 1f, 0.16f);

            var fillArea = new GameObject("FillArea", typeof(RectTransform));
            fillArea.transform.SetParent(sGo.transform, false);
            var faRt = fillArea.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.36f); faRt.anchorMax = new Vector2(1f, 0.64f);
            faRt.offsetMin = Vector2.zero; faRt.offsetMax = Vector2.zero;

            var fill = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fill.transform.SetParent(fillArea.transform, false);
            Stretch(fill.GetComponent<RectTransform>(), 0f, 0f);
            var fImg = fill.GetComponent<Image>();
            fImg.sprite = ProceduralUISprites.RoundedPill;
            fImg.type = Image.Type.Sliced;
            fImg.color = AccentCyan;

            var handle = new GameObject("Handle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            handle.transform.SetParent(sGo.transform, false);
            var hRt = handle.GetComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(22f, 22f);
            var hImg = handle.GetComponent<Image>();
            hImg.sprite = ProceduralUISprites.Circle;
            hImg.color = Color.white;

            var slider = sGo.GetComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = hRt;
            slider.targetGraphic = hImg;
            slider.SetValueWithoutNotify(getter());
            slider.onValueChanged.AddListener(v =>
            {
                setter(v);
                valLbl.text = fmt(v);
                RefreshHeaderSummary();
            });
        }

        private void AddToggleRow(string label, string desc, Func<bool> getter, Action<bool> setter)
        {
            var card = CreateRowCard($"Row_{label}", 66f);
            AddRowTitleDesc(card.transform, label, desc);

            var btn = MakePanel(card.transform, "TogglePill", new Vector2(0.78f, 0.18f), new Vector2(0.97f, 0.82f),
                Color.clear, CardRim, pill: true);
            var btnComp = btn.AddComponent<Button>();
            var btnImg = btn.GetComponent<Image>();
            var lbl = MakeLabel(btn.transform, "Lbl", 15, TextAnchor.MiddleCenter, Color.white);
            Stretch(lbl.rectTransform, 4f, 0f);

            void Refresh()
            {
                bool on = getter();
                lbl.text = on ? "ENABLED" : "DISABLED";
                lbl.color = on ? AccentCyan : new Color(0.75f, 0.78f, 0.82f, 0.85f);
                btnImg.color = on ? new Color(0.10f, 0.30f, 0.36f, 0.85f) : new Color(0.08f, 0.10f, 0.14f, 0.72f);
            }
            Refresh();

            btnComp.onClick.AddListener(() =>
            {
                PlayClick(1.06f);
                setter(!getter());
                Refresh();
                RefreshHeaderSummary();
            });
        }

        private void AddStepperRow(string label, string desc, string[] options, Func<int> getter, Action<int> setter)
        {
            var card = CreateRowCard($"Row_{label}", 66f);
            AddRowTitleDesc(card.transform, label, desc);

            var valueBox = MakePanel(card.transform, "ValBox", new Vector2(0.65f, 0.18f), new Vector2(0.90f, 0.82f),
                new Color(0.04f, 0.06f, 0.09f, 0.72f), CardRim, pill: true);
            var valText = MakeLabel(valueBox.transform, "Val", 14, TextAnchor.MiddleCenter, AccentCyan);
            Stretch(valText.rectTransform, 6f, 0f);

            void Refresh() => valText.text = options[Mathf.Clamp(getter(), 0, options.Length - 1)];
            Refresh();

            void Step(int delta)
            {
                PlayClick(delta > 0 ? 1.08f : 0.94f);
                int next = (getter() + delta + options.Length) % options.Length;
                setter(next);
                Refresh();
                RefreshHeaderSummary();
            }

            CreateMiniStepButton(card.transform, "Prev", "<", new Vector2(0.57f, 0.18f), new Vector2(0.64f, 0.82f), () => Step(-1));
            CreateMiniStepButton(card.transform, "Next", ">", new Vector2(0.91f, 0.18f), new Vector2(0.98f, 0.82f), () => Step(1));
        }

        private void CreateMiniStepButton(Transform parent, string name, string text, Vector2 aMin, Vector2 aMax, Action onClick)
        {
            var go = MakePanel(parent, name, aMin, aMax, new Color(0.10f, 0.15f, 0.22f, 0.80f), CardRim, pill: true);
            var lbl = MakeLabel(go.transform, "Txt", 16, TextAnchor.MiddleCenter, Color.white);
            lbl.text = text;
            Stretch(lbl.rectTransform, 0f, 0f);
            go.AddComponent<Button>().onClick.AddListener(() => onClick());
        }

        private void CreateFooterButton(Transform parent, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size,
            Color bg, Color rimCol, Action onClick, bool pivotRight = false, bool darkText = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor; rt.anchorMax = anchor;
            rt.pivot = new Vector2(pivotRight ? 1f : 0f, 0f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = ProceduralUISprites.RoundedPill;
            img.type = Image.Type.Sliced;
            img.color = bg;

            var rim = new GameObject("Rim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rim.transform.SetParent(go.transform, false);
            Stretch(rim.GetComponent<RectTransform>(), 0f, 0f);
            var rImg = rim.GetComponent<Image>();
            rImg.sprite = ProceduralUISprites.RoundedPillBorder;
            rImg.type = Image.Type.Sliced;
            rImg.color = rimCol;
            rImg.raycastTarget = false;

            var lbl = MakeLabel(go.transform, "Lbl", 15, TextAnchor.MiddleCenter, darkText ? new Color(0.043f, 0.059f, 0.078f, 1f) : TextPrimary);
            lbl.text = label;
            Stretch(lbl.rectTransform, 8f, 0f);

            go.GetComponent<Button>().onClick.AddListener(() => onClick());
        }

        private GameObject MakePanel(Transform parent, string name, Vector2 aMin, Vector2 aMax, Color fill, Color rimCol, bool pill)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.sprite = pill ? ProceduralUISprites.RoundedPill : ProceduralUISprites.RoundedPanel;
            img.type = Image.Type.Sliced;
            img.color = fill;

            var rim = new GameObject("Rim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rim.transform.SetParent(go.transform, false);
            Stretch(rim.GetComponent<RectTransform>(), 0f, 0f);
            var rImg = rim.GetComponent<Image>();
            rImg.sprite = pill ? ProceduralUISprites.RoundedPillBorder : ProceduralUISprites.RoundedPanelBorder;
            rImg.type = Image.Type.Sliced;
            rImg.color = rimCol;
            rImg.raycastTarget = false;
            return go;
        }

        private Text MakeLabel(Transform parent, string name, int size, TextAnchor anchor, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Shadow));
            go.transform.SetParent(parent, false);
            var txt = go.GetComponent<Text>();
            txt.font = _font;
            txt.fontSize = size;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = anchor;
            txt.color = color;
            txt.raycastTarget = false;
            var sh = go.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.72f);
            sh.effectDistance = new Vector2(1f, -1f);
            return txt;
        }

        private static void Stretch(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }
    }
}
