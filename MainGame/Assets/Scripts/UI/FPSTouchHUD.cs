using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace TacticalFPS
{
    /// <summary>
    /// Mobile tactical FPS translucent glassmorphic HUD with independent multi-touch:
    /// left thumbstick + right swipe look + fire/ADS/lean buttons all work simultaneously.
    /// </summary>
    public class FPSTouchHUD : MonoBehaviour
    {
        public static FPSTouchHUD Instance { get; private set; }

        [SerializeField] private WeaponController weaponController;
        [SerializeField] private BodycamRigEffect bodycamEffect;

        private Text _weaponText;
        private Text _objectiveText;
        private Text _promptText;
        private Image _crosshairReticle;
        private float _hitmarkerTimer;
        private Slider _bodycamSlider;
        private Text _bodycamSliderLabel;

        // Direct multi-touch state (independent per-finger IDs so walk + look + fire never block each other)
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
            if (_bodycamSlider != null && bodycamEffect != null)
            {
                _bodycamSlider.SetValueWithoutNotify(bodycamEffect.Intensity);
                UpdateSliderLabel(bodycamEffect.Intensity);
            }
        }

        private void OnDisable() => ResetMultiTouch();
        private void OnApplicationFocus(bool hasFocus) { if (!hasFocus) ResetMultiTouch(); }
        private void OnApplicationPause(bool paused) { if (paused) ResetMultiTouch(); }

        private void Update()
        {
            ProcessMultiTouch();

            if (_hitmarkerTimer > 0f)
            {
                _hitmarkerTimer -= Time.deltaTime;
                if (_crosshairReticle != null)
                    _crosshairReticle.color = _hitmarkerTimer > 0f ? new Color(1f, 0.32f, 0.22f, 0.95f) : new Color(1f, 1f, 1f, 0.58f);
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
                    {
                        ResetStickOnly();
                    }
                    else
                    {
                        seenMove = true;
                        ApplyStickScreenPos(pos);
                    }
                }
                else if (id == _lookTouchId)
                {
                    if (phase == TouchPhase.Ended || phase == TouchPhase.Canceled)
                    {
                        _lookTouchId = -1;
                    }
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

            if (_moveTouchId != -1 && !seenMove)
                ResetStickOnly();
            if (_lookTouchId != -1 && !seenLook)
                _lookTouchId = -1;
        }

        private bool IsOverInteractiveUI(Vector2 screenPos)
        {
            EventSystem es = EventSystem.current;
            if (es == null) return false;

            if (_uiRayData == null)
                _uiRayData = new PointerEventData(es);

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

        public void ShowHitMarker() => _hitmarkerTimer = 0.12f;

        public void UpdateWeaponReadout(string weaponName, int mag, int reserve, bool suppressed, bool reloading)
        {
            if (_weaponText == null) return;
            string suppTag = suppressed ? " [SUPP]" : "";
            _weaponText.text = reloading
                ? $"{weaponName}{suppTag}  •  RELOAD"
                : $"{weaponName}{suppTag}  •  {mag:00} / {reserve:000}";
        }

        public void UpdateObjectiveText(string text)
        {
            if (_objectiveText != null) _objectiveText.text = text;
        }

        public void SetInteractPrompt(string text)
        {
            if (_promptText != null && _promptText.transform.parent != null)
            {
                bool visible = !string.IsNullOrEmpty(text);
                _promptText.transform.parent.gameObject.SetActive(visible);
                _promptText.text = text;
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
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Mouse-only editor fallback look surface (ignored when Touchscreen.current != null)
            var lookZoneGo = new GameObject("TouchLookZone", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(FPSTouchLookSurface));
            lookZoneGo.transform.SetParent(canvasGo.transform, false);
            var lzRt = lookZoneGo.GetComponent<RectTransform>();
            lzRt.anchorMin = new Vector2(0.36f, 0f);
            lzRt.anchorMax = Vector2.one;
            lzRt.offsetMin = Vector2.zero;
            lzRt.offsetMax = Vector2.zero;
            lookZoneGo.GetComponent<Image>().color = Color.clear;

            // Subtle smooth anti-aliased reticle
            var retGo = new GameObject("CenterReticle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            retGo.transform.SetParent(canvasGo.transform, false);
            var retRt = retGo.GetComponent<RectTransform>();
            retRt.anchorMin = new Vector2(0.5f, 0.5f);
            retRt.anchorMax = new Vector2(0.5f, 0.5f);
            retRt.sizeDelta = new Vector2(36f, 36f);
            _crosshairReticle = retGo.GetComponent<Image>();
            _crosshairReticle.sprite = ProceduralUISprites.CrosshairReticle;
            _crosshairReticle.color = new Color(1f, 1f, 1f, 0.58f);
            _crosshairReticle.raycastTarget = false;

            // Floating translucent glassmorphic virtual stick
            CreateVirtualStick(canvasGo.transform, new Vector2(190f, 200f));

            // Top-center translucent glass objective pill (clears left PerfOverlay & right WeaponReadout)
            var objPill = CreateGlassCard(canvasGo.transform, "ObjectivePill", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(680f, 40f), new Color(0.05f, 0.08f, 0.12f, 0.36f));
            _objectiveText = CreateLabel(objPill.transform, "ObjectiveText", font, 17, TextAnchor.MiddleCenter, new Color(0.92f, 0.96f, 1f, 0.94f));
            StretchFull(_objectiveText.rectTransform, 14f, 4f);

            // Center-lower glass prompt pill
            var promptPill = CreateGlassCard(canvasGo.transform, "PromptPill", new Vector2(0.5f, 0.34f), new Vector2(0.5f, 0.34f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 46f), new Color(0.07f, 0.09f, 0.13f, 0.44f));
            _promptText = CreateLabel(promptPill.transform, "InteractPrompt", font, 20, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.34f, 1f));
            StretchFull(_promptText.rectTransform, 16f, 4f);
            promptPill.SetActive(false);

            // Top-right glass weapon readout pill
            var wepPill = CreateGlassCard(canvasGo.transform, "WeaponPill", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -12f), new Vector2(400f, 42f), new Color(0.05f, 0.08f, 0.12f, 0.38f));
            _weaponText = CreateLabel(wepPill.transform, "WeaponReadout", font, 20, TextAnchor.MiddleCenter, Color.white);
            StretchFull(_weaponText.rectTransform, 14f, 4f);

            // Bodycam intensity glass slider pill (top-right below weapon pill)
            CreateBodycamSlider(canvasGo.transform, font, new Vector2(-18f, -62f));

            // Smooth circular translucent action controls (right cluster + left sprint/lean)
            CreateCircleButton(canvasGo.transform, "Btn_Fire", font, "FIRE", new Vector2(1f, 0f), new Vector2(-150f, 165f), 144f, new Color(0.76f, 0.18f, 0.15f, 0.40f),
                down => FPSInputHub.Instance?.SetFire(down), toggle: false, withHaloRing: true);

            CreateCircleButton(canvasGo.transform, "Btn_ADS", font, "ADS", new Vector2(1f, 0f), new Vector2(-315f, 255f), 110f, new Color(0.07f, 0.10f, 0.15f, 0.34f),
                toggled => FPSInputHub.Instance?.SetAim(toggled), toggle: true);

            CreateCircleButton(canvasGo.transform, "Btn_Reload", font, "RLD", new Vector2(1f, 0f), new Vector2(-145f, 330f), 94f, new Color(0.07f, 0.10f, 0.15f, 0.34f),
                down => { if (down) FPSInputHub.Instance?.TriggerReload(); }, toggle: false);

            CreateCircleButton(canvasGo.transform, "Btn_Crouch", font, "CRCH", new Vector2(1f, 0f), new Vector2(-315f, 122f), 98f, new Color(0.07f, 0.10f, 0.15f, 0.34f),
                toggled => FPSInputHub.Instance?.SetCrouch(toggled), toggle: true);

            CreateCircleButton(canvasGo.transform, "Btn_Sprint", font, "SPRNT", new Vector2(0f, 0f), new Vector2(360f, 185f), 98f, new Color(0.07f, 0.10f, 0.15f, 0.34f),
                toggled => FPSInputHub.Instance?.SetSprint(toggled), toggle: true);

            CreatePillButton(canvasGo.transform, "Btn_LeanL", font, "LEAN L", new Vector2(0f, 0f), new Vector2(118f, 365f), new Vector2(104f, 56f), new Color(0.07f, 0.10f, 0.15f, 0.34f),
                down => FPSInputHub.Instance?.SetLean(down ? -1f : 0f), toggle: false);

            CreatePillButton(canvasGo.transform, "Btn_LeanR", font, "LEAN R", new Vector2(0f, 0f), new Vector2(236f, 365f), new Vector2(104f, 56f), new Color(0.07f, 0.10f, 0.15f, 0.34f),
                down => FPSInputHub.Instance?.SetLean(down ? 1f : 0f), toggle: false);

            CreatePillButton(canvasGo.transform, "Btn_Swap", font, "SWAP", new Vector2(1f, 0f), new Vector2(-445f, 118f), new Vector2(104f, 56f), new Color(0.07f, 0.10f, 0.15f, 0.34f),
                down => { if (down) FPSInputHub.Instance?.TriggerSwapWeapon(); }, toggle: false);

            CreatePillButton(canvasGo.transform, "Btn_Supp", font, "SUPP", new Vector2(1f, 0f), new Vector2(-445f, 190f), new Vector2(104f, 56f), new Color(0.07f, 0.10f, 0.15f, 0.34f),
                down => { if (down) FPSInputHub.Instance?.TriggerSuppressor(); }, toggle: false);

            CreateCircleButton(canvasGo.transform, "Btn_Use", font, "USE", new Vector2(1f, 0f), new Vector2(-270f, 380f), 90f, new Color(0.16f, 0.44f, 0.24f, 0.42f),
                down => { if (down) FPSInputHub.Instance?.TriggerInteract(); }, toggle: false);

            CreatePillButton(canvasGo.transform, "Btn_Gyro", font, "GYRO", new Vector2(1f, 1f), new Vector2(-74f, -148f), new Vector2(112f, 40f), new Color(0.07f, 0.10f, 0.15f, 0.34f),
                _ => FPSInputHub.Instance?.ToggleGyro(), toggle: true);
        }

        private static GameObject CreateGlassCard(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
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
            img.sprite = ProceduralUISprites.RoundedPill;
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            return go;
        }

        private static void StretchFull(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        private void CreateVirtualStick(Transform parent, Vector2 pos)
        {
            var bg = new GameObject("LeftStick", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(FPSVirtualStick));
            bg.transform.SetParent(parent, false);
            _stickBgRt = bg.GetComponent<RectTransform>();
            _stickBgRt.anchorMin = Vector2.zero;
            _stickBgRt.anchorMax = Vector2.zero;
            _stickBgRt.anchoredPosition = pos;
            _stickBgRt.sizeDelta = new Vector2(214f, 214f);
            var bgImg = bg.GetComponent<Image>();
            bgImg.sprite = ProceduralUISprites.CircleRing;
            bgImg.color = new Color(0.88f, 0.94f, 1f, 0.52f);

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

        private void CreateBodycamSlider(Transform parent, Font font, Vector2 pos)
        {
            var container = CreateGlassCard(parent, "BodycamSliderBox", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), pos, new Vector2(310f, 52f), new Color(0.05f, 0.08f, 0.12f, 0.34f));

            _bodycamSliderLabel = CreateLabel(container.transform, "CamLabel", font, 15, TextAnchor.MiddleLeft, new Color(0.88f, 0.93f, 0.98f, 0.92f));
            var lRt = _bodycamSliderLabel.rectTransform;
            lRt.anchorMin = new Vector2(0f, 0.5f);
            lRt.anchorMax = new Vector2(1f, 1f);
            lRt.offsetMin = new Vector2(14f, 0f);
            lRt.offsetMax = new Vector2(-14f, -2f);
            _bodycamSliderLabel.text = "BODYCAM 75%";

            var sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(container.transform, false);
            var sRt = sliderGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(1f, 0.5f);
            sRt.offsetMin = new Vector2(12f, 4f);
            sRt.offsetMax = new Vector2(-12f, -2f);

            var bgGo = new GameObject("BG", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bgGo.transform.SetParent(sliderGo.transform, false);
            var bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.25f);
            bgRt.anchorMax = new Vector2(1f, 0.75f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            var bgImg = bgGo.GetComponent<Image>();
            bgImg.sprite = ProceduralUISprites.RoundedPill;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = new Color(0.16f, 0.22f, 0.30f, 0.52f);

            var slideArea = new GameObject("HandleSlideArea", typeof(RectTransform));
            slideArea.transform.SetParent(sliderGo.transform, false);
            var saRt = slideArea.GetComponent<RectTransform>();
            saRt.anchorMin = Vector2.zero;
            saRt.anchorMax = Vector2.one;
            saRt.offsetMin = new Vector2(10f, 0f);
            saRt.offsetMax = new Vector2(-10f, 0f);

            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            handleGo.transform.SetParent(slideArea.transform, false);
            var hRt = handleGo.GetComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(20f, 20f);
            var hImg = handleGo.GetComponent<Image>();
            hImg.sprite = ProceduralUISprites.Circle;
            hImg.color = new Color(0.98f, 0.74f, 0.24f, 0.95f);

            _bodycamSlider = sliderGo.GetComponent<Slider>();
            _bodycamSlider.targetGraphic = hImg;
            _bodycamSlider.handleRect = hRt;
            _bodycamSlider.minValue = 0f;
            _bodycamSlider.maxValue = 1f;
            _bodycamSlider.value = 0.75f;
            _bodycamSlider.onValueChanged.AddListener(v =>
            {
                bodycamEffect?.SetIntensity(v);
                UpdateSliderLabel(v);
            });
        }

        private void UpdateSliderLabel(float v)
        {
            if (_bodycamSliderLabel != null)
                _bodycamSliderLabel.text = $"BODYCAM {Mathf.RoundToInt(v * 100f)}%";
        }

        private static Text CreateLabel(Transform parent, string name, Font font, int size, TextAnchor anchor, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            var txt = go.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = size;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = anchor;
            txt.color = color;
            txt.raycastTarget = false;
            return txt;
        }

        private static void CreateCircleButton(
            Transform parent, string name, Font font, string label,
            Vector2 anchor, Vector2 pos, float diameter, Color bgColor,
            Action<bool> callback, bool toggle, bool withHaloRing = false)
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

            if (withHaloRing)
            {
                var ringGo = new GameObject("Ring", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                ringGo.transform.SetParent(go.transform, false);
                var rRt = ringGo.GetComponent<RectTransform>();
                StretchFull(rRt, -4f, -4f);
                var rImg = ringGo.GetComponent<Image>();
                rImg.sprite = ProceduralUISprites.CircleRing;
                rImg.color = new Color(1f, 0.45f, 0.40f, 0.65f);
                rImg.raycastTarget = false;
            }

            var txt = CreateLabel(go.transform, "Label", font, diameter > 120f ? 22 : 17, TextAnchor.MiddleCenter, Color.white);
            txt.text = label;
            StretchFull(txt.rectTransform, 4f, 4f);

            go.GetComponent<FPSTouchButtonProxy>().Init(img, bgColor, new Color(0.95f, 0.65f, 0.18f, 0.56f), toggle, callback);
        }

        private static void CreatePillButton(
            Transform parent, string name, Font font, string label,
            Vector2 anchor, Vector2 pos, Vector2 size, Color bgColor,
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

            var txt = CreateLabel(go.transform, "Label", font, 16, TextAnchor.MiddleCenter, Color.white);
            txt.text = label;
            StretchFull(txt.rectTransform, 6f, 2f);

            go.GetComponent<FPSTouchButtonProxy>().Init(img, bgColor, new Color(0.95f, 0.65f, 0.18f, 0.56f), toggle, callback);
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

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_pointerId != int.MinValue && _pointerId != eventData.pointerId) return;
            _pointerId = eventData.pointerId;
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
