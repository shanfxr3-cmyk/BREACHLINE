using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace TacticalFPS
{
    /// <summary>
    /// Modern frosted-glassmorphic HUD matching the 20:9 tactical reference layout:
    /// - Multi-touch independent stick + swipe look + thumb combat arc
    /// - 1px icy-steel hairline borders, weapon vector silhouettes, bullet/scope/reload/crouch/sprint icons
    /// - Adaptive Input Auto-Detection: 0.25s fade-out of touch controls when KBM/Gamepad active,
    ///   0.35s fade-back on disconnect or 3.0s idle + touch, plus contextual [RT]/[R-Click] prompts.
    /// </summary>
    public class FPSTouchHUD : MonoBehaviour
    {
        public static FPSTouchHUD Instance { get; private set; }

        [SerializeField] private WeaponController weaponController;
        [SerializeField] private BodycamRigEffect bodycamEffect;

        private Text _weaponNameText;
        private Text _weaponAmmoText;
        private Image _weaponSilhouette;
        private Text _objectiveText;
        private Text _promptText;
        private GameObject _promptPill;
        private Image _promptPillBg;
        private Text _interactKeyPrompt;
        private Text _reloadKeyPrompt;
        private Image _crosshairReticle;
        private Image _hitmarkerImg;
        private RectTransform _hitmarkerRt;
        private float _hitmarkerTimer;
        private bool _hitmarkerCritical;
        private float _crosshairKick;
        private FPSController _fpsController;
        private BreachlineKinemationPlayerBridge _kinemationBridge;

        private Slider _bodycamSlider;
        private Image _sliderFillImg;
        private Text _bodycamSliderLabel;

        // Settings & Pause Menu Integration
        private CanvasScaler _hudScaler;
        private GameObject _hudGameplayGroup;
        private Color _reticleTint = Color.white;
        private float _reticleScale = 1f;
        private bool _highContrastHud;
        private FPSTouchButtonProxy _adsBtnProxy;
        private GameObject _pauseOverlay;
        private TacticalOptionsUI _pauseOptionsUI;
        private bool _isPaused;

        // Dynamic HUD visibility groups
        private CanvasGroup _touchControlsGroup;
        private CanvasGroup _physicalPromptsGroup;
        private GameObject _hardwareChip;
        private Text _hardwareChipText;
        private Text _activeInputModeText;
        private Text _activeActionHintsText;

        // Direct per-finger multi-touch state
        private RectTransform _stickBgRt;
        private RectTransform _stickKnobRt;
        private const float StickRange = 72f;
        private int _moveTouchId = -1;
        private int _lookTouchId = -1;
        private Vector2 _lastLookPos;
        private PointerEventData _uiRayData;
        private readonly List<RaycastResult> _uiRayHits = new List<RaycastResult>(8);

        private void Awake()
        {
            Instance = this;
            BuildTouchHUD();
        }

        private void Start()
        {
            if (weaponController == null) weaponController = FindFirstObjectByType<WeaponController>();
            if (bodycamEffect == null) bodycamEffect = FindFirstObjectByType<BodycamRigEffect>();
            _fpsController = FindFirstObjectByType<FPSController>();
            _kinemationBridge = FindFirstObjectByType<BreachlineKinemationPlayerBridge>();

            if (_bodycamSlider != null && bodycamEffect != null)
            {
                _bodycamSlider.SetValueWithoutNotify(bodycamEffect.Intensity);
                UpdateSliderVisual(bodycamEffect.Intensity);
            }

            if (FPSInputHub.Instance != null)
            {
                FPSInputHub.Instance.OnInputModeChanged += HandleInputStateChanged;
                FPSInputHub.Instance.OnHardwareTopologyChanged += RefreshAdaptivePrompts;
                FPSInputHub.Instance.OnPausePressed += TogglePauseMenu;
            }
            RefreshAdaptivePrompts();
            GameSettingsManager.Instance?.ApplyAll(false);
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            if (FPSInputHub.Instance != null)
            {
                FPSInputHub.Instance.OnInputModeChanged -= HandleInputStateChanged;
                FPSInputHub.Instance.OnHardwareTopologyChanged -= RefreshAdaptivePrompts;
                FPSInputHub.Instance.OnPausePressed -= TogglePauseMenu;
            }
        }

        private void OnDisable() => ResetMultiTouch();
        private void OnApplicationFocus(bool hasFocus) { if (!hasFocus) ResetMultiTouch(); }
        private void OnApplicationPause(bool paused) { if (paused) ResetMultiTouch(); }

        private void HandleInputStateChanged(ActiveInputMode _) => RefreshAdaptivePrompts();

        private void Update()
        {
            if (_isPaused)
            {
                if (_moveTouchId != -1 || _lookTouchId != -1) ResetMultiTouch();
                return;
            }
            ProcessMultiTouch();
            UpdateDynamicVisibility();

            _crosshairKick = Mathf.MoveTowards(_crosshairKick, 0f, 2.8f * Time.deltaTime);

            if (_crosshairReticle != null)
            {
                float ads = _kinemationBridge != null ? _kinemationBridge.AdsBlend : (_fpsController != null ? _fpsController.AdsBlend : 0f);
                float tac = _kinemationBridge != null ? _kinemationBridge.TacSprintBlend : (_fpsController != null ? _fpsController.TacSprintBlend : 0f);
                float spd = _kinemationBridge != null ? _kinemationBridge.NormalizedMoveSpeed : (_fpsController != null ? _fpsController.NormalizedMoveSpeed : 0f);
                float adsHide = Mathf.Clamp01(1f - ads * 1.45f);
                float sprintHide = Mathf.Clamp01(1f - tac * 0.7f);
                float alpha = (_highContrastHud ? 0.92f : 0.65f) * adsHide * sprintHide;
                _crosshairReticle.color = new Color(_reticleTint.r, _reticleTint.g, _reticleTint.b, alpha);
                float moveExpand = spd * 0.32f;
                _crosshairReticle.rectTransform.localScale = Vector3.one * ((1f + moveExpand + _crosshairKick) * _reticleScale);
            }

            if (_hitmarkerImg != null)
            {
                if (_hitmarkerTimer > 0f)
                {
                    _hitmarkerTimer -= Time.deltaTime;
                    float t = Mathf.Clamp01(_hitmarkerTimer / 0.16f);
                    if (!_hitmarkerImg.enabled) _hitmarkerImg.enabled = true;
                    _hitmarkerImg.color = _hitmarkerCritical
                        ? new Color(1f, 0.24f, 0.18f, t)
                        : new Color(1f, 0.98f, 0.94f, t * 0.95f);
                    if (_hitmarkerRt != null)
                        _hitmarkerRt.localScale = Vector3.one * (Mathf.Lerp(0.94f, _hitmarkerCritical ? 1.48f : 1.28f, t) * _reticleScale);
                }
                else if (_hitmarkerImg.enabled)
                {
                    _hitmarkerImg.enabled = false;
                }
            }
        }

        private void UpdateDynamicVisibility()
        {
            if (_touchControlsGroup == null) return;
            ActiveInputMode mode = FPSInputHub.Instance != null ? FPSInputHub.Instance.CurrentMode : ActiveInputMode.Touch;
            bool showTouch = mode == ActiveInputMode.Touch;

            float targetAlpha = showTouch ? 1f : 0f;
            float fadeRate = showTouch ? (1f / 0.35f) : (1f / 0.25f);
            _touchControlsGroup.alpha = Mathf.MoveTowards(_touchControlsGroup.alpha, targetAlpha, fadeRate * Time.unscaledDeltaTime);

            bool touchInteractive = _touchControlsGroup.alpha > 0.15f && showTouch;
            _touchControlsGroup.interactable = touchInteractive;
            _touchControlsGroup.blocksRaycasts = touchInteractive;

            if (_physicalPromptsGroup != null)
                _physicalPromptsGroup.alpha = 1f - _touchControlsGroup.alpha;
        }

        private void RefreshAdaptivePrompts()
        {
            var hub = FPSInputHub.Instance;
            if (hub == null) return;

            bool physical = hub.CurrentMode != ActiveInputMode.Touch;
            if (_hardwareChip != null)
                _hardwareChip.SetActive(hub.HasKeyboardMouseConnected || hub.HasControllerConnected);
            if (_hardwareChipText != null)
                _hardwareChipText.text = $"{hub.ActiveTransportBadge}  •  ACTIVE";

            if (_activeInputModeText != null)
            {
                if (hub.CurrentMode == ActiveInputMode.KeyboardMouse)
                    _activeInputModeText.text = "INPUT: KBM DETECTED (ACTIVE)";
                else if (hub.CurrentMode == ActiveInputMode.Gamepad)
                    _activeInputModeText.text = $"INPUT: CONTROLLER ({FormatProto(hub.ActiveProtocol)}) ACTIVE";
                else
                    _activeInputModeText.text = "INPUT: MOBILE TOUCH";
            }

            if (_activeActionHintsText != null)
            {
                string fireTag = hub.GetPromptTag("fire");
                string adsTag = hub.GetPromptTag("ads");
                _activeActionHintsText.text = physical ? $"{fireTag}   •   {adsTag}" : string.Empty;
            }

            if (_reloadKeyPrompt != null)
            {
                _reloadKeyPrompt.gameObject.SetActive(physical);
                if (physical) _reloadKeyPrompt.text = hub.GetPromptTag("reload");
            }

            if (_interactKeyPrompt != null)
            {
                bool showPromptTag = physical && _promptPill != null && _promptPill.activeSelf;
                _interactKeyPrompt.gameObject.SetActive(showPromptTag);
                if (physical) _interactKeyPrompt.text = hub.GetPromptTag("interact");
            }
        }

        private static string FormatProto(ControllerProtocol p)
        {
            switch (p)
            {
                case ControllerProtocol.XInputXbox: return "XINPUT / XBOX";
                case ControllerProtocol.PlayStationDualSense: return "DUALSENSE";
                case ControllerProtocol.PlayStationDualShock: return "DUALSHOCK";
                case ControllerProtocol.NintendoSwitch: return "SWITCH";
                default: return "DINPUT / HID";
            }
        }

        private void ProcessMultiTouch()
        {
            Touchscreen ts = Touchscreen.current;
            if (ts == null) return;

            bool seenMove = false;
            bool seenLook = false;
            var touches = ts.touches;

            for (int i = 0; i < touches.Count; i++)
            {
                var touch = touches[i];
                TouchPhase phase = touch.phase.ReadValue();
                if (phase == TouchPhase.None) continue;

                if (phase == TouchPhase.Began)
                    FPSInputHub.Instance?.NotifyTouchActivity();

                // While touch controls are hidden in KBM/Gamepad mode, don't drive virtual stick/look
                if (_touchControlsGroup != null && _touchControlsGroup.alpha < 0.15f)
                    continue;

                int id = touch.touchId.ReadValue();
                Vector2 pos = touch.position.ReadValue();

                if (phase == TouchPhase.Began)
                {
                    if (!IsOverInteractiveUI(pos))
                    {
                        bool inStickArea = _stickBgRt != null && (pos.x < Screen.width * 0.34f || RectTransformUtility.RectangleContainsScreenPoint(_stickBgRt, pos, null));
                        if (_moveTouchId == -1 && inStickArea)
                        {
                            _moveTouchId = id;
                            seenMove = true;
                            ApplyStickScreenPos(pos);
                            continue;
                        }

                        if (_lookTouchId == -1 && pos.x >= Screen.width * 0.30f)
                        {
                            _lookTouchId = id;
                            _lastLookPos = pos;
                            seenLook = true;
                            continue;
                        }
                    }
                }

                if (id == _moveTouchId)
                {
                    if (phase == TouchPhase.Ended || phase == TouchPhase.Canceled)
                        ResetStickOnly();
                    else
                    {
                        seenMove = true;
                        ApplyStickScreenPos(pos);
                    }
                }
                else if (id == _lookTouchId)
                {
                    if (phase == TouchPhase.Ended || phase == TouchPhase.Canceled)
                        _lookTouchId = -1;
                    else
                    {
                        seenLook = true;
                        Vector2 delta = pos - _lastLookPos;
                        _lastLookPos = pos;
                        if (delta.sqrMagnitude < 160000f)
                            FPSInputHub.Instance?.AddTouchLookDelta(delta);
                    }
                }
            }

            if (_moveTouchId != -1 && !seenMove) ResetStickOnly();
            if (_lookTouchId != -1 && !seenLook) _lookTouchId = -1;
        }

        private bool IsOverInteractiveUI(Vector2 screenPos)
        {
            EventSystem es = EventSystem.current;
            if (es == null) return false;
            if (_uiRayData == null) _uiRayData = new PointerEventData(es);
            _uiRayData.position = screenPos;
            _uiRayHits.Clear();
            es.RaycastAll(_uiRayData, _uiRayHits);

            for (int i = 0; i < _uiRayHits.Count; i++)
            {
                GameObject go = _uiRayHits[i].gameObject;
                if (go == null) continue;
                if (go.GetComponentInParent<FPSTouchButtonProxy>() != null ||
                    go.GetComponentInParent<Slider>() != null ||
                    go.GetComponentInParent<Button>() != null)
                {
                    return true;
                }
            }
            return false;
        }

        private void ApplyStickScreenPos(Vector2 screenPos)
        {
            if (_stickBgRt == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_stickBgRt, screenPos, null, out Vector2 local))
            {
                Vector2 norm = local / StickRange;
                if (norm.magnitude > 1f) norm.Normalize();
                if (_stickKnobRt != null) _stickKnobRt.anchoredPosition = norm * StickRange;
                FPSInputHub.Instance?.SetJoystickMove(norm.magnitude < 0.12f ? Vector2.zero : norm);
            }
        }

        private void ResetStickOnly()
        {
            _moveTouchId = -1;
            if (_stickKnobRt != null) _stickKnobRt.anchoredPosition = Vector2.zero;
            FPSInputHub.Instance?.SetJoystickMove(Vector2.zero);
        }

        private void ResetMultiTouch()
        {
            ResetStickOnly();
            _lookTouchId = -1;
        }

        public void PulseCrosshairFire()
        {
            _crosshairKick = Mathf.Min(0.45f, _crosshairKick + 0.18f);
        }

        public void ShowHitMarker(bool critical = false)
        {
            _hitmarkerTimer = 0.16f;
            _hitmarkerCritical = critical;
        }

        public void UpdateWeaponReadout(string weaponName, int mag, int reserve, bool suppressed, bool reloading, WeaponCategory category = WeaponCategory.Sidearm)
        {
            if (_weaponSilhouette != null)
                _weaponSilhouette.sprite = ProceduralUISprites.GetWeaponSilhouette(category);

            if (_weaponNameText != null)
            {
                string suppTag = suppressed ? "  <color=#5CE1E6>[SUPP]</color>" : "";
                _weaponNameText.text = $"{weaponName}{suppTag}";
            }

            if (_weaponAmmoText != null)
            {
                _weaponAmmoText.text = reloading ? "RLD" : $"{mag:00} / {reserve:000}";
                if (reloading)
                    _weaponAmmoText.color = new Color(0.96f, 0.78f, 0.32f, 1f);
                else if (mag == 0)
                    _weaponAmmoText.color = new Color(0.98f, 0.28f, 0.24f, 1f);
                else if (mag <= 5)
                    _weaponAmmoText.color = new Color(0.98f, 0.70f, 0.24f, 1f);
                else
                    _weaponAmmoText.color = Color.white;
            }
        }

        public void UpdateObjectiveText(string text)
        {
            if (_objectiveText != null) _objectiveText.text = text;
        }

        public void SetInteractPrompt(string text)
        {
            if (_promptPill != null && _promptText != null)
            {
                bool visible = !string.IsNullOrEmpty(text);
                _promptPill.SetActive(visible);
                _promptText.text = text;
                RefreshAdaptivePrompts();
            }
        }

        private void BuildTouchHUD()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Font.CreateDynamicFontFromOSFont("sans-serif", 20);

            var canvasGo = new GameObject("Canvas_TacticalHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            _hudScaler = scaler;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1.0f;

            _hudGameplayGroup = new GameObject("HudGameplayGroup", typeof(RectTransform));
            _hudGameplayGroup.transform.SetParent(canvasGo.transform, false);
            StretchFull(_hudGameplayGroup.GetComponent<RectTransform>(), 0f, 0f);
            Transform hudParent = _hudGameplayGroup.transform;

            // Mouse-only editor fallback look surface (ignored when Touchscreen.current != null)
            var lookZoneGo = new GameObject("TouchLookZone", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(FPSTouchLookSurface));
            lookZoneGo.transform.SetParent(hudParent, false);
            var lzRt = lookZoneGo.GetComponent<RectTransform>();
            lzRt.anchorMin = new Vector2(0.36f, 0f);
            lzRt.anchorMax = Vector2.one;
            lzRt.offsetMin = Vector2.zero;
            lzRt.offsetMax = Vector2.zero;
            lookZoneGo.GetComponent<Image>().color = Color.clear;

            // ALWAYS-VISIBLE LAYER (Reticle, Objectives, Hardware Bridge Chip, Weapon Card, Interactive Prompt)
            var retGo = new GameObject("CenterReticle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            retGo.transform.SetParent(hudParent, false);
            var retRt = retGo.GetComponent<RectTransform>();
            retRt.anchorMin = new Vector2(0.5f, 0.5f);
            retRt.anchorMax = new Vector2(0.5f, 0.5f);
            retRt.sizeDelta = new Vector2(36f, 36f);
            _crosshairReticle = retGo.GetComponent<Image>();
            _crosshairReticle.sprite = ProceduralUISprites.CrosshairReticle;
            _crosshairReticle.color = new Color(1f, 1f, 1f, 0.72f);
            _crosshairReticle.raycastTarget = false;

            var hmGo = new GameObject("HitMarkerX", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            hmGo.transform.SetParent(hudParent, false);
            _hitmarkerRt = hmGo.GetComponent<RectTransform>();
            _hitmarkerRt.anchorMin = new Vector2(0.5f, 0.5f);
            _hitmarkerRt.anchorMax = new Vector2(0.5f, 0.5f);
            _hitmarkerRt.sizeDelta = new Vector2(54f, 54f);
            _hitmarkerImg = hmGo.GetComponent<Image>();
            _hitmarkerImg.sprite = ProceduralUISprites.HitMarkerX;
            _hitmarkerImg.color = Color.white;
            _hitmarkerImg.raycastTarget = false;
            _hitmarkerImg.enabled = false;

            // Top-Center Hardware Bridge Status Chip (USB-C OTG / BT / Wireless)
            _hardwareChip = CreateGlassCard(hudParent, "HardwareChip", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -2f), new Vector2(360f, 18f), new Color(0.043f, 0.059f, 0.078f, 0.78f), new Color(1f, 1f, 1f, 0.14f), pill: false);
            _hardwareChipText = CreateLabel(_hardwareChip.transform, "ChipText", font, 11, TextAnchor.MiddleCenter, new Color(0.306f, 0.659f, 0.871f, 0.96f));
            StretchFull(_hardwareChipText.rectTransform, 10f, 0f);
            _hardwareChip.SetActive(false);

            // Top-Center Minimal Sharp Objective Box (Image 4: 2px radius, hairline border)
            var objPill = CreateGlassCard(hudParent, "ObjectivePill", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -22f), new Vector2(620f, 36f), new Color(0.043f, 0.059f, 0.078f, 0.78f), new Color(1f, 1f, 1f, 0.14f), pill: false);
            _objectiveText = CreateLabel(objPill.transform, "ObjectiveText", font, 15, TextAnchor.MiddleCenter, new Color(0.941f, 0.957f, 0.973f, 0.96f));
            StretchFull(_objectiveText.rectTransform, 16f, 2f);

            // Lower-Center Amber-Rimmed Interact Capsule
            _promptPill = CreateGlassCard(hudParent, "PromptPill", new Vector2(0.5f, 0.33f), new Vector2(0.5f, 0.33f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(490f, 42f), new Color(0.078f, 0.106f, 0.137f, 0.85f), new Color(0.898f, 0.663f, 0.231f, 0.72f), pill: false);
            _promptPillBg = _promptPill.GetComponent<Image>();
            _promptText = CreateLabel(_promptPill.transform, "InteractPrompt", font, 17, TextAnchor.MiddleCenter, new Color(0.898f, 0.663f, 0.231f, 1f));
            StretchFull(_promptText.rectTransform, 18f, 4f);
            _promptPill.SetActive(false);

            _interactKeyPrompt = CreateLabel(hudParent, "InteractKeyPrompt", font, 14, TextAnchor.MiddleCenter, new Color(0.85f, 0.94f, 1f, 0.92f));
            var ikRt = _interactKeyPrompt.rectTransform;
            ikRt.anchorMin = new Vector2(0.5f, 0.28f);
            ikRt.anchorMax = new Vector2(0.5f, 0.28f);
            ikRt.sizeDelta = new Vector2(260f, 24f);
            _interactKeyPrompt.gameObject.SetActive(false);

            // Bottom-Right Compact Sharp Weapon/Ammo Bar (Image 4: M1911 [SEMI] | 07 / 028)
            var wepCard = CreateGlassCard(hudParent, "WeaponCard", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-67f, 38f), new Vector2(360f, 44f), new Color(0.043f, 0.059f, 0.078f, 0.78f), new Color(1f, 1f, 1f, 0.14f), pill: false);
            var wepCardImg = wepCard.GetComponent<Image>();
            wepCardImg.raycastTarget = true;
            wepCard.AddComponent<FPSTouchButtonProxy>().Init(
                wepCardImg,
                new Color(0.043f, 0.059f, 0.078f, 0.78f),
                new Color(0.122f, 0.165f, 0.212f, 0.88f),
                toggle: false,
                callback: down => { if (down) FPSInputHub.Instance?.TriggerInspect(); });

            var silGo = new GameObject("Silhouette", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            silGo.transform.SetParent(wepCard.transform, false);
            _weaponSilhouette = silGo.GetComponent<Image>();
            _weaponSilhouette.gameObject.SetActive(false);

            _weaponNameText = CreateLabel(wepCard.transform, "WeaponName", font, 16, TextAnchor.MiddleLeft, new Color(0.941f, 0.957f, 0.973f, 0.96f));
            _weaponNameText.supportRichText = true;
            var wnRt = _weaponNameText.rectTransform;
            wnRt.anchorMin = new Vector2(0f, 0f); wnRt.anchorMax = new Vector2(0.62f, 1f);
            wnRt.offsetMin = new Vector2(14f, 0f); wnRt.offsetMax = Vector2.zero;

            _weaponAmmoText = CreateLabel(wepCard.transform, "WeaponAmmo", font, 19, TextAnchor.MiddleRight, Color.white);
            var waRt = _weaponAmmoText.rectTransform;
            waRt.anchorMin = new Vector2(0.58f, 0f); waRt.anchorMax = new Vector2(1f, 1f);
            waRt.offsetMin = Vector2.zero; waRt.offsetMax = new Vector2(-14f, 0f);

            _reloadKeyPrompt = CreateLabel(wepCard.transform, "ReloadKeyPrompt", font, 11, TextAnchor.UpperRight, new Color(0.545f, 0.596f, 0.651f, 0.92f));
            var rpRt = _reloadKeyPrompt.rectTransform;
            rpRt.anchorMin = new Vector2(0f, 1f); rpRt.anchorMax = new Vector2(1f, 1f);
            rpRt.pivot = new Vector2(1f, 0f);
            rpRt.anchoredPosition = new Vector2(0f, 4f);
            rpRt.sizeDelta = new Vector2(0f, 18f);
            _reloadKeyPrompt.gameObject.SetActive(false);

            // TOUCH-EXCLUSIVE CONTROLS GROUP (Fades out smoothly when Controller or KBM active)
            var touchGroupGo = new GameObject("TouchControlsGroup", typeof(RectTransform), typeof(CanvasGroup));
            touchGroupGo.transform.SetParent(hudParent, false);
            var tgRt = touchGroupGo.GetComponent<RectTransform>();
            StretchFull(tgRt, 0f, 0f);
            _touchControlsGroup = touchGroupGo.GetComponent<CanvasGroup>();

            // Bottom-Left: Joystick (24% height = 256px) + Sprint (13% = 138px) + Lean L/R (10.5% = 112px)
            CreateVirtualStick(touchGroupGo.transform, font, new Vector2(204f, 232f));

            CreateCircleButton(touchGroupGo.transform, "Btn_Sprint", font, "SPRINT", ProceduralUISprites.IconSprint,
                new Vector2(0f, 0f), new Vector2(394f, 206f), 138f,
                new Color(0.722f, 0.478f, 0.169f, 0.65f), new Color(1f, 1f, 1f, 0.36f),
                toggled => FPSInputHub.Instance?.SetSprint(toggled), toggle: true);

            CreateCircleButton(touchGroupGo.transform, "Btn_LeanL", font, "LEAN L", null,
                new Vector2(0f, 0f), new Vector2(124f, 412f), 112f,
                new Color(0.078f, 0.106f, 0.137f, 0.58f), new Color(1f, 1f, 1f, 0.34f),
                down => FPSInputHub.Instance?.SetLean(down ? -1f : 0f), toggle: false);

            CreateCircleButton(touchGroupGo.transform, "Btn_LeanR", font, "LEAN R", null,
                new Vector2(0f, 0f), new Vector2(256f, 412f), 112f,
                new Color(0.078f, 0.106f, 0.137f, 0.58f), new Color(1f, 1f, 1f, 0.34f),
                down => FPSInputHub.Instance?.SetLean(down ? 1f : 0f), toggle: false);

            // Bottom-Right Ergonomic Combat Arc (Image 4: FIRE 20% = 215px, Core 13% = 138px, Sec 11% = 116px)
            CreateCircleButton(touchGroupGo.transform, "Btn_Fire", font, "FIRE", ProceduralUISprites.IconBullet,
                new Vector2(1f, 0f), new Vector2(-175f, 195f), 215f,
                new Color(0.078f, 0.106f, 0.137f, 0.66f), new Color(1f, 1f, 1f, 0.58f),
                down => FPSInputHub.Instance?.SetFire(down), toggle: false, withDoubleHalo: true);

            CreateCircleButton(touchGroupGo.transform, "Btn_Reload", font, "RLD", ProceduralUISprites.IconReload,
                new Vector2(1f, 0f), new Vector2(-170f, 382f), 138f,
                new Color(0.078f, 0.106f, 0.137f, 0.58f), new Color(1f, 1f, 1f, 0.34f),
                down => { if (down) FPSInputHub.Instance?.TriggerReload(); }, toggle: false);

            CreateCircleButton(touchGroupGo.transform, "Btn_Jump", font, "JMP", null,
                new Vector2(1f, 0f), new Vector2(-132f, 520f), 136f,
                new Color(0.078f, 0.106f, 0.137f, 0.58f), new Color(1f, 1f, 1f, 0.34f),
                down => { if (down) FPSInputHub.Instance?.TriggerJump(); }, toggle: false);

            CreateCircleButton(touchGroupGo.transform, "Btn_ADS", font, "ADS", ProceduralUISprites.IconScope,
                new Vector2(1f, 0f), new Vector2(-328f, 315f), 140f,
                new Color(0.078f, 0.106f, 0.137f, 0.58f), new Color(1f, 1f, 1f, 0.34f),
                toggled => FPSInputHub.Instance?.SetAim(toggled), toggle: true);
            _adsBtnProxy = touchGroupGo.transform.Find("Btn_ADS")?.GetComponent<FPSTouchButtonProxy>();

            CreateCircleButton(touchGroupGo.transform, "Btn_Crouch", font, "CRCH", ProceduralUISprites.IconCrouch,
                new Vector2(1f, 0f), new Vector2(-346f, 165f), 138f,
                new Color(0.078f, 0.106f, 0.137f, 0.58f), new Color(1f, 1f, 1f, 0.34f),
                toggled => FPSInputHub.Instance?.SetCrouch(toggled), toggle: true);

            CreateCircleButton(touchGroupGo.transform, "Btn_Use", font, "USE", null,
                new Vector2(1f, 0f), new Vector2(-432f, 424f), 116f,
                new Color(0.290f, 0.420f, 0.325f, 0.55f), new Color(1f, 1f, 1f, 0.34f),
                down => { if (down) FPSInputHub.Instance?.TriggerInteract(); }, toggle: false);

            CreateCircleButton(touchGroupGo.transform, "Btn_Grenade", font, "GRN", ProceduralUISprites.IconGrenade,
                new Vector2(1f, 0f), new Vector2(-282f, 476f), 116f,
                new Color(0.490f, 0.322f, 0.212f, 0.55f), new Color(1f, 1f, 1f, 0.34f),
                down => { if (down) FPSInputHub.Instance?.TriggerGrenade(); }, toggle: false);

            CreatePillButton(touchGroupGo.transform, "Btn_Supp", font, "SUPP", ProceduralUISprites.IconSuppressor,
                new Vector2(1f, 0f), new Vector2(-525f, 136f), new Vector2(120f, 60f),
                new Color(0.078f, 0.106f, 0.137f, 0.65f), new Color(1f, 1f, 1f, 0.22f),
                down => { if (down) FPSInputHub.Instance?.TriggerSuppressor(); }, toggle: false);
            var suppImg = touchGroupGo.transform.Find("Btn_Supp")?.GetComponent<Image>();
            if (suppImg != null) suppImg.raycastPadding = new Vector4(-16f, -16f, -16f, -16f);

            CreatePillButton(touchGroupGo.transform, "Btn_Swap", font, "SWAP", ProceduralUISprites.IconSwap,
                new Vector2(1f, 0f), new Vector2(-525f, 206f), new Vector2(120f, 60f),
                new Color(0.078f, 0.106f, 0.137f, 0.65f), new Color(1f, 1f, 1f, 0.22f),
                down => { if (down) FPSInputHub.Instance?.TriggerSwapWeapon(); }, toggle: false);
            var swapImg = touchGroupGo.transform.Find("Btn_Swap")?.GetComponent<Image>();
            if (swapImg != null) swapImg.raycastPadding = new Vector4(-16f, -16f, -16f, -16f);

            // CONTEXTUAL HARDWARE PROMPTS GROUP (shown when KBM/Gamepad active)
            var physGroupGo = new GameObject("PhysicalPromptsGroup", typeof(RectTransform), typeof(CanvasGroup));
            physGroupGo.transform.SetParent(hudParent, false);
            var pgRt = physGroupGo.GetComponent<RectTransform>();
            StretchFull(pgRt, 0f, 0f);
            _physicalPromptsGroup = physGroupGo.GetComponent<CanvasGroup>();
            _physicalPromptsGroup.interactable = false;
            _physicalPromptsGroup.blocksRaycasts = false;
            _physicalPromptsGroup.alpha = 0f;

            _activeInputModeText = CreateLabel(physGroupGo.transform, "ActiveInputMode", font, 16, TextAnchor.MiddleRight, new Color(0.45f, 0.94f, 0.68f, 0.96f));
            var amRt = _activeInputModeText.rectTransform;
            amRt.anchorMin = new Vector2(1f, 0.5f);
            amRt.anchorMax = new Vector2(1f, 0.5f);
            amRt.pivot = new Vector2(1f, 0.5f);
            amRt.anchoredPosition = new Vector2(-36f, 20f);
            amRt.sizeDelta = new Vector2(460f, 32f);

            _activeActionHintsText = CreateLabel(physGroupGo.transform, "ActionHints", font, 15, TextAnchor.MiddleRight, new Color(0.90f, 0.95f, 1f, 0.92f));
            var ahRt = _activeActionHintsText.rectTransform;
            ahRt.anchorMin = new Vector2(1f, 0f);
            ahRt.anchorMax = new Vector2(1f, 0f);
            ahRt.pivot = new Vector2(1f, 0f);
            ahRt.anchoredPosition = new Vector2(-36f, 44f);
            ahRt.sizeDelta = new Vector2(360f, 34f);

            BuildPauseOverlayAndButton(canvasGo.transform, font);
        }

        public void ApplyHudSettings(float hudScale, Color reticleColor, float reticleScale, bool touchAdsHold, bool highContrast, int subtitlesMode = 1, float subtitleBgOpacity = 0.65f)
        {
            if (_hudScaler != null)
            {
                float s = Mathf.Clamp(hudScale, 0.80f, 1.25f);
                _hudScaler.referenceResolution = new Vector2(1920f / s, 1080f / s);
            }
            _reticleTint = reticleColor;
            _reticleScale = Mathf.Clamp(reticleScale, 0.80f, 1.60f);
            _highContrastHud = highContrast;
            _adsBtnProxy?.SetToggleMode(!touchAdsHold);
            if (_promptText != null) _promptText.fontSize = subtitlesMode == 2 ? 21 : 18;
            if (_objectiveText != null) _objectiveText.fontSize = subtitlesMode == 2 ? 18 : 16;
            if (_promptPillBg != null) _promptPillBg.color = new Color(0.14f, 0.10f, 0.05f, Mathf.Clamp(subtitleBgOpacity, 0.20f, 0.95f));
        }

        private void BuildPauseOverlayAndButton(Transform canvasRoot, Font font)
        {
            // Minimal square || Pause button tucked cleanly below top-right REC stamp
            var pauseBtn = CreateGlassCard(_hudGameplayGroup.transform, "Btn_PauseMenu", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-67f, -58f), new Vector2(40f, 40f),
                new Color(0.043f, 0.059f, 0.078f, 0.72f), new Color(1f, 1f, 1f, 0.18f), pill: false);
            pauseBtn.GetComponent<Image>().raycastTarget = true;
            pauseBtn.GetComponent<Image>().raycastPadding = new Vector4(-12f, -12f, -12f, -12f);
            var pLbl = CreateLabel(pauseBtn.transform, "Lbl", font, 15, TextAnchor.MiddleCenter, Color.white);
            pLbl.text = "||";
            StretchFull(pLbl.rectTransform, 0f, 0f);
            pauseBtn.AddComponent<Button>().onClick.AddListener(TogglePauseMenu);

            _pauseOverlay = new GameObject("PauseMenuOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            _pauseOverlay.transform.SetParent(canvasRoot, false);
            StretchFull(_pauseOverlay.GetComponent<RectTransform>(), 0f, 0f);
            _pauseOverlay.GetComponent<Image>().color = new Color(0.027f, 0.039f, 0.055f, 0.74f); // #070A0E @ 74%

            var card = CreateGlassCard(_pauseOverlay.transform, "PauseCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(480f, 440f),
                new Color(0.043f, 0.059f, 0.078f, 0.90f), new Color(1f, 1f, 1f, 0.16f), pill: false);

            var hdr = CreateLabel(card.transform, "Title", font, 26, TextAnchor.MiddleCenter, new Color(0.941f, 0.957f, 0.973f, 1f));
            hdr.text = "MISSION PAUSED";
            hdr.rectTransform.anchorMin = new Vector2(0f, 1f); hdr.rectTransform.anchorMax = new Vector2(1f, 1f);
            hdr.rectTransform.pivot = new Vector2(0.5f, 1f);
            hdr.rectTransform.anchoredPosition = new Vector2(0f, -24f); hdr.rectTransform.sizeDelta = new Vector2(0f, 38f);

            var sub = CreateLabel(card.transform, "Sub", font, 13, TextAnchor.MiddleCenter, new Color(0.898f, 0.663f, 0.231f, 0.95f));
            sub.text = "AEGIS-1  //  OP-07: BLIND SPOT";
            sub.rectTransform.anchorMin = new Vector2(0f, 1f); sub.rectTransform.anchorMax = new Vector2(1f, 1f);
            sub.rectTransform.pivot = new Vector2(0.5f, 1f);
            sub.rectTransform.anchoredPosition = new Vector2(0f, -64f); sub.rectTransform.sizeDelta = new Vector2(0f, 22f);

            AddPauseAction(card.transform, font, "Btn_Resume", "RESUME OPERATION", -112f, new Color(0.122f, 0.165f, 0.212f, 0.90f),
                () => SetPaused(false), new Color(0.898f, 0.663f, 0.231f, 1f));
            AddPauseAction(card.transform, font, "Btn_Restart", "RESTART MISSION", -186f, new Color(0.078f, 0.106f, 0.137f, 0.80f),
                () => { Time.timeScale = 1f; SceneManager.LoadScene("TacticalCQB"); });
            AddPauseAction(card.transform, font, "Btn_PauseOptions", "OPTIONS & SETTINGS", -260f, new Color(0.078f, 0.106f, 0.137f, 0.80f),
                () =>
                {
                    if (_pauseOverlay != null) _pauseOverlay.SetActive(false);
                    _pauseOptionsUI?.Show(SettingsCategory.Display);
                });
            AddPauseAction(card.transform, font, "Btn_MainMenu", "EXIT TO MAIN MENU", -334f, new Color(0.078f, 0.106f, 0.137f, 0.80f),
                () => { Time.timeScale = 1f; SceneManager.LoadScene("MainMenu"); }, new Color(0.902f, 0.224f, 0.275f, 0.90f));

            _pauseOverlay.SetActive(false);
            _pauseOptionsUI = TacticalOptionsUI.Create(canvasRoot, onClose: () => { if (_pauseOverlay != null) _pauseOverlay.SetActive(true); });
        }

        private void AddPauseAction(Transform parent, Font font, string name, string label, float yPos, Color bg, Action onClick, Color? leftAccent = null)
        {
            var go = CreateGlassCard(parent, name, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, yPos), new Vector2(404f, 60f), bg, new Color(1f, 1f, 1f, 0.16f), pill: false);
            if (leftAccent.HasValue)
            {
                var bar = new GameObject("LeftAccent", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                bar.transform.SetParent(go.transform, false);
                var bRt = bar.GetComponent<RectTransform>();
                bRt.anchorMin = Vector2.zero; bRt.anchorMax = new Vector2(0f, 1f);
                bRt.offsetMin = Vector2.zero; bRt.offsetMax = new Vector2(3f, 0f);
                bar.GetComponent<Image>().color = leftAccent.Value;
                bar.GetComponent<Image>().raycastTarget = false;
            }
            go.GetComponent<Image>().raycastTarget = true;
            var txt = CreateLabel(go.transform, "Lbl", font, 16, TextAnchor.MiddleCenter, new Color(0.941f, 0.957f, 0.973f, 1f));
            txt.text = label;
            StretchFull(txt.rectTransform, 8f, 0f);
            go.AddComponent<Button>().onClick.AddListener(() =>
            {
                FindFirstObjectByType<TacticalAudioManager>()?.PlayUIClick();
                TacticalHapticsManager.Instance?.TriggerUIMicroClick();
                onClick();
            });
        }

        public void TogglePauseMenu()
        {
            if (_pauseOptionsUI != null && _pauseOptionsUI.IsOpen)
            {
                _pauseOptionsUI.Hide();
                if (_pauseOverlay != null) _pauseOverlay.SetActive(true);
                return;
            }
            SetPaused(!_isPaused);
        }

        public void SetPaused(bool paused)
        {
            _isPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            if (_hudGameplayGroup != null) _hudGameplayGroup.SetActive(!paused);
            GTA.Mobile.PerformanceOverlay.Instance?.SetPausedHidden(paused);
            FindFirstObjectByType<PlayerHealth>()?.SetHudVisible(!paused);
            bodycamEffect?.SetTimestampVisible(!paused);
            if (_pauseOverlay != null) _pauseOverlay.SetActive(paused);
            if (!paused && _pauseOptionsUI != null && _pauseOptionsUI.IsOpen) _pauseOptionsUI.Hide();
            ResetMultiTouch();
            FPSInputHub.Instance?.SetCursorUnlockedForUI(paused);
        }

        private static GameObject CreateGlassCard(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color fill, Color border, bool pill)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = pill ? ProceduralUISprites.RoundedPill : ProceduralUISprites.RoundedPanel;
            img.type = Image.Type.Sliced;
            img.color = fill;
            img.raycastTarget = false;

            var rim = new GameObject("Rim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rim.transform.SetParent(go.transform, false);
            StretchFull(rim.GetComponent<RectTransform>(), 0f, 0f);
            var rimImg = rim.GetComponent<Image>();
            rimImg.sprite = pill ? ProceduralUISprites.RoundedPillBorder : ProceduralUISprites.RoundedPanelBorder;
            rimImg.type = Image.Type.Sliced;
            rimImg.color = border;
            rimImg.raycastTarget = false;
            return go;
        }

        private static void StretchFull(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        private void CreateVirtualStick(Transform parent, Font font, Vector2 pos)
        {
            var bg = new GameObject("LeftStick", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(FPSVirtualStick));
            bg.transform.SetParent(parent, false);
            _stickBgRt = bg.GetComponent<RectTransform>();
            _stickBgRt.anchorMin = Vector2.zero;
            _stickBgRt.anchorMax = Vector2.zero;
            _stickBgRt.anchoredPosition = pos;
            _stickBgRt.sizeDelta = new Vector2(216f, 216f);
            var bgImg = bg.GetComponent<Image>();
            bgImg.sprite = ProceduralUISprites.JoystickDial;
            bgImg.color = new Color(0.86f, 0.93f, 0.99f, 0.56f);

            // N / S / W / E subtle dial markers matching Image 1
            CreateCardinalLabel(bg.transform, font, "N", new Vector2(0f, 82f));
            CreateCardinalLabel(bg.transform, font, "S", new Vector2(0f, -82f));
            CreateCardinalLabel(bg.transform, font, "W", new Vector2(-82f, 0f));
            CreateCardinalLabel(bg.transform, font, "E", new Vector2(82f, 0f));

            var knob = new GameObject("Knob", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            knob.transform.SetParent(bg.transform, false);
            _stickKnobRt = knob.GetComponent<RectTransform>();
            _stickKnobRt.anchorMin = new Vector2(0.5f, 0.5f);
            _stickKnobRt.anchorMax = new Vector2(0.5f, 0.5f);
            _stickKnobRt.sizeDelta = new Vector2(82f, 82f);
            var knobImg = knob.GetComponent<Image>();
            knobImg.sprite = ProceduralUISprites.Circle;
            knobImg.color = new Color(0.92f, 0.96f, 1f, 0.44f);
            knobImg.raycastTarget = false;

            bg.GetComponent<FPSVirtualStick>().Init(_stickBgRt, _stickKnobRt, StickRange);
        }

        private static void CreateCardinalLabel(Transform parent, Font font, string letter, Vector2 offset)
        {
            var txt = CreateLabel(parent, $"Dir_{letter}", font, 12, TextAnchor.MiddleCenter, new Color(0.85f, 0.92f, 0.98f, 0.55f));
            txt.text = letter;
            var rt = txt.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = offset;
            rt.sizeDelta = new Vector2(20f, 20f);
        }

        private void CreateBodycamSlider(Transform parent, Font font, Vector2 pos)
        {
            var container = CreateGlassCard(parent, "BodycamSliderBox", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                pos, new Vector2(340f, 44f), new Color(0.05f, 0.08f, 0.12f, 0.35f), new Color(0.84f, 0.92f, 0.98f, 0.25f), pill: true);

            _bodycamSliderLabel = CreateLabel(container.transform, "CamLabel", font, 14, TextAnchor.MiddleLeft, new Color(0.92f, 0.95f, 0.99f, 0.95f));
            var lRt = _bodycamSliderLabel.rectTransform;
            lRt.anchorMin = new Vector2(0f, 0f); lRt.anchorMax = new Vector2(0.46f, 1f);
            lRt.offsetMin = new Vector2(14f, 0f); lRt.offsetMax = Vector2.zero;
            _bodycamSliderLabel.text = "BODYCAM 75%";

            var sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(container.transform, false);
            var sRt = sliderGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.47f, 0f); sRt.anchorMax = new Vector2(1f, 1f);
            sRt.offsetMin = new Vector2(4f, 6f); sRt.offsetMax = new Vector2(-14f, -6f);

            var bgGo = new GameObject("BG", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bgGo.transform.SetParent(sliderGo.transform, false);
            var bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.35f); bgRt.anchorMax = new Vector2(1f, 0.65f);
            bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
            var bgImg = bgGo.GetComponent<Image>();
            bgImg.sprite = ProceduralUISprites.RoundedPill;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = new Color(0.24f, 0.30f, 0.38f, 0.55f);

            var fillArea = new GameObject("FillArea", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            var faRt = fillArea.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.35f); faRt.anchorMax = new Vector2(1f, 0.65f);
            faRt.offsetMin = Vector2.zero; faRt.offsetMax = Vector2.zero;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fillGo.transform.SetParent(fillArea.transform, false);
            StretchFull(fillGo.GetComponent<RectTransform>(), 0f, 0f);
            _sliderFillImg = fillGo.GetComponent<Image>();
            _sliderFillImg.sprite = ProceduralUISprites.RoundedPill;
            _sliderFillImg.type = Image.Type.Sliced;
            _sliderFillImg.color = new Color(0.96f, 0.72f, 0.24f, 0.90f);

            var slideArea = new GameObject("HandleSlideArea", typeof(RectTransform));
            slideArea.transform.SetParent(sliderGo.transform, false);
            StretchFull(slideArea.GetComponent<RectTransform>(), 8f, 0f);

            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            handleGo.transform.SetParent(slideArea.transform, false);
            var hRt = handleGo.GetComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(18f, 18f);
            var hImg = handleGo.GetComponent<Image>();
            hImg.sprite = ProceduralUISprites.Circle;
            hImg.color = new Color(0.98f, 0.76f, 0.28f, 1f);

            _bodycamSlider = sliderGo.GetComponent<Slider>();
            _bodycamSlider.targetGraphic = hImg;
            _bodycamSlider.fillRect = fillGo.GetComponent<RectTransform>();
            _bodycamSlider.handleRect = hRt;
            _bodycamSlider.minValue = 0f;
            _bodycamSlider.maxValue = 1f;
            _bodycamSlider.value = 0.75f;
            _bodycamSlider.onValueChanged.AddListener(v =>
            {
                bodycamEffect?.SetIntensity(v);
                UpdateSliderVisual(v);
            });
        }

        private void UpdateSliderVisual(float v)
        {
            if (_bodycamSliderLabel != null)
                _bodycamSliderLabel.text = $"BODYCAM {Mathf.RoundToInt(v * 100f)}%";
        }

        private static Text CreateLabel(Transform parent, string name, Font font, int size, TextAnchor anchor, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Shadow));
            go.transform.SetParent(parent, false);
            var txt = go.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = size;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = anchor;
            txt.color = color;
            txt.raycastTarget = false;
            var sh = go.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.55f);
            sh.effectDistance = new Vector2(1f, -1f);
            return txt;
        }

        private static void CreateCircleButton(
            Transform parent, string name, Font font, string label, Sprite icon,
            Vector2 anchor, Vector2 pos, float diameter, Color bgColor, Color rimColor,
            Action<bool> callback, bool toggle, bool withDoubleHalo = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(FPSTouchButtonProxy));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(diameter, diameter);

            var img = go.GetComponent<Image>();
            img.sprite = ProceduralUISprites.Circle;
            img.color = bgColor;

            var rimGo = new GameObject("Rim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rimGo.transform.SetParent(go.transform, false);
            StretchFull(rimGo.GetComponent<RectTransform>(), withDoubleHalo ? -6f : 0f, withDoubleHalo ? -6f : 0f);
            var rImg = rimGo.GetComponent<Image>();
            rImg.sprite = withDoubleHalo ? ProceduralUISprites.DoubleHaloRing : ProceduralUISprites.CircleBorder;
            rImg.color = rimColor;
            rImg.raycastTarget = false;

            if (icon != null)
            {
                var icGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                icGo.transform.SetParent(go.transform, false);
                var iRt = icGo.GetComponent<RectTransform>();
                iRt.anchorMin = new Vector2(0.5f, 0.62f);
                iRt.anchorMax = new Vector2(0.5f, 0.62f);
                iRt.sizeDelta = Vector2.one * (diameter * 0.36f);
                var iImg = icGo.GetComponent<Image>();
                iImg.sprite = icon;
                iImg.color = new Color(0.96f, 0.98f, 1f, 0.94f);
                iImg.raycastTarget = false;

                var txt = CreateLabel(go.transform, "Label", font, diameter > 120f ? 20 : 14, TextAnchor.MiddleCenter, Color.white);
                txt.text = label;
                var lRt = txt.rectTransform;
                lRt.anchorMin = new Vector2(0f, 0.12f); lRt.anchorMax = new Vector2(1f, 0.44f);
                lRt.offsetMin = Vector2.zero; lRt.offsetMax = Vector2.zero;
            }
            else
            {
                var txt = CreateLabel(go.transform, "Label", font, 16, TextAnchor.MiddleCenter, Color.white);
                txt.text = label;
                StretchFull(txt.rectTransform, 4f, 4f);
            }

            go.GetComponent<FPSTouchButtonProxy>().Init(img, bgColor, new Color(0.96f, 0.68f, 0.20f, 0.58f), toggle, callback);
        }

        private static void CreatePillButton(
            Transform parent, string name, Font font, string label, Sprite icon,
            Vector2 anchor, Vector2 pos, Vector2 size, Color bgColor, Color rimColor,
            Action<bool> callback, bool toggle)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(FPSTouchButtonProxy));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var img = go.GetComponent<Image>();
            img.sprite = ProceduralUISprites.RoundedPill;
            img.type = Image.Type.Sliced;
            img.color = bgColor;

            var rimGo = new GameObject("Rim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rimGo.transform.SetParent(go.transform, false);
            StretchFull(rimGo.GetComponent<RectTransform>(), 0f, 0f);
            var rImg = rimGo.GetComponent<Image>();
            rImg.sprite = ProceduralUISprites.RoundedPillBorder;
            rImg.type = Image.Type.Sliced;
            rImg.color = rimColor;
            rImg.raycastTarget = false;

            if (icon != null)
            {
                var icGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                icGo.transform.SetParent(go.transform, false);
                var iRt = icGo.GetComponent<RectTransform>();
                iRt.anchorMin = new Vector2(0f, 0.5f); iRt.anchorMax = new Vector2(0f, 0.5f);
                iRt.anchoredPosition = new Vector2(20f, 0f);
                iRt.sizeDelta = new Vector2(20f, 20f);
                var iImg = icGo.GetComponent<Image>();
                iImg.sprite = icon;
                iImg.color = new Color(0.95f, 0.97f, 1f, 0.92f);
                iImg.raycastTarget = false;

                var txt = CreateLabel(go.transform, "Label", font, 14, TextAnchor.MiddleCenter, Color.white);
                txt.text = label;
                var lRt = txt.rectTransform;
                lRt.anchorMin = new Vector2(0.28f, 0f); lRt.anchorMax = new Vector2(1f, 1f);
                lRt.offsetMin = Vector2.zero; lRt.offsetMax = new Vector2(-6f, 0f);
            }
            else
            {
                var txt = CreateLabel(go.transform, "Label", font, 14, TextAnchor.MiddleCenter, Color.white);
                txt.text = label;
                StretchFull(txt.rectTransform, 6f, 2f);
            }

            go.GetComponent<FPSTouchButtonProxy>().Init(img, bgColor, new Color(0.96f, 0.68f, 0.20f, 0.58f), toggle, callback);
        }
    }

    public class FPSTouchLookSurface : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private int _pointerId = -1;
        private Vector2 _lastPos;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (Touchscreen.current != null || _pointerId != -1) return;
            _pointerId = eventData.pointerId;
            _lastPos = eventData.position;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (Touchscreen.current != null || eventData.pointerId != _pointerId) return;
            Vector2 delta = eventData.position - _lastPos;
            _lastPos = eventData.position;
            FPSInputHub.Instance?.AddTouchLookDelta(delta);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == _pointerId) _pointerId = -1;
        }

        private void OnDisable() => _pointerId = -1;
    }

    public class FPSVirtualStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private RectTransform _bg;
        private RectTransform _knob;
        private float _range = 72f;
        private int _pointerId = -1;

        public void Init(RectTransform bg, RectTransform knob, float range)
        {
            _bg = bg;
            _knob = knob;
            _range = range;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (Touchscreen.current != null || _pointerId != -1) return;
            _pointerId = eventData.pointerId;
            UpdateStick(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (Touchscreen.current != null || eventData.pointerId != _pointerId) return;
            UpdateStick(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (Touchscreen.current != null || eventData.pointerId != _pointerId) return;
            ResetStick();
        }

        private void OnDisable() => ResetStick();
        private void OnApplicationFocus(bool hasFocus) { if (!hasFocus) ResetStick(); }

        private void ResetStick()
        {
            _pointerId = -1;
            if (_knob != null) _knob.anchoredPosition = Vector2.zero;
            if (Touchscreen.current == null)
                FPSInputHub.Instance?.SetJoystickMove(Vector2.zero);
        }

        private void UpdateStick(PointerEventData eventData)
        {
            if (_bg == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_bg, eventData.position, eventData.pressEventCamera, out Vector2 local))
            {
                Vector2 norm = local / _range;
                if (norm.magnitude > 1f) norm.Normalize();
                if (_knob != null) _knob.anchoredPosition = norm * _range;
                FPSInputHub.Instance?.SetJoystickMove(norm.magnitude < 0.12f ? Vector2.zero : norm);
            }
        }
    }

    public class FPSTouchButtonProxy : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private Image _img;
        private Color _normal;
        private Color _active;
        private bool _toggle;
        private bool _state;
        private int _pointerId = int.MinValue;
        private Action<bool> _callback;

        public void Init(Image img, Color normal, Color active, bool toggle, Action<bool> callback)
        {
            _img = img;
            _normal = normal;
            _active = active;
            _toggle = toggle;
            _callback = callback;
        }

        public void SetToggleMode(bool toggle)
        {
            _toggle = toggle;
            if (!toggle && _state)
            {
                _state = false;
                _callback?.Invoke(false);
                Refresh();
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_pointerId != int.MinValue && _pointerId != eventData.pointerId) return;
            _pointerId = eventData.pointerId;
            TacticalHapticsManager.Instance?.TriggerUIMicroClick();
            if (_toggle)
            {
                _state = !_state;
                _callback?.Invoke(_state);
            }
            else
            {
                _state = true;
                _callback?.Invoke(true);
            }
            Refresh();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _pointerId) return;
            _pointerId = int.MinValue;
            if (!_toggle)
            {
                _state = false;
                _callback?.Invoke(false);
            }
            Refresh();
        }

        private void OnDisable() => ReleaseIfHeld();
        private void OnApplicationFocus(bool hasFocus) { if (!hasFocus) ReleaseIfHeld(); }

        private void ReleaseIfHeld()
        {
            _pointerId = int.MinValue;
            if (!_toggle && _state)
            {
                _state = false;
                _callback?.Invoke(false);
                Refresh();
            }
        }

        private void Refresh()
        {
            if (_img != null) _img.color = _state ? _active : _normal;
        }
    }
}
