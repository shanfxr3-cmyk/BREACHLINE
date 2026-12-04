using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TacticalFPS
{
    /// <summary>
    /// Mobile tactical FPS touch HUD:
    /// left thumbstick, swipe look zone, fire, ADS toggle, reload, crouch, sprint,
    /// lean L/R, weapon swap, suppressor toggle, interact, gyro toggle, and bodycam slider.
    /// </summary>
    public class FPSTouchHUD : MonoBehaviour
    {
        public static FPSTouchHUD Instance { get; private set; }

        [SerializeField] private WeaponController weaponController;
        [SerializeField] private BodycamRigEffect bodycamEffect;

        private Text _weaponText;
        private Text _objectiveText;
        private Text _promptText;
        private Image _crosshairDot;
        private float _hitmarkerTimer;
        private Slider _bodycamSlider;
        private Text _bodycamSliderLabel;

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

        private void Update()
        {
            if (_hitmarkerTimer > 0f)
            {
                _hitmarkerTimer -= Time.deltaTime;
                if (_crosshairDot != null)
                    _crosshairDot.color = _hitmarkerTimer > 0f ? new Color(1f, 0.32f, 0.22f, 0.95f) : new Color(1f, 1f, 1f, 0.45f);
            }
        }

        public void ShowHitMarker() => _hitmarkerTimer = 0.12f;

        public void UpdateWeaponReadout(string weaponName, int mag, int reserve, bool suppressed, bool reloading)
        {
            if (_weaponText == null) return;
            string suppTag = suppressed ? " [SUPP]" : "";
            _weaponText.text = reloading
                ? $"{weaponName}{suppTag}  |  RELOADING..."
                : $"{weaponName}{suppTag}  |  {mag:00} / {reserve:000}";
        }

        public void UpdateObjectiveText(string text)
        {
            if (_objectiveText != null) _objectiveText.text = text;
        }

        public void SetInteractPrompt(string text)
        {
            if (_promptText != null)
            {
                _promptText.gameObject.SetActive(!string.IsNullOrEmpty(text));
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

            // Right-half swipe look zone
            var lookZoneGo = new GameObject("TouchLookZone", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(FPSTouchLookSurface));
            lookZoneGo.transform.SetParent(canvasGo.transform, false);
            var lzRt = lookZoneGo.GetComponent<RectTransform>();
            lzRt.anchorMin = new Vector2(0.38f, 0f);
            lzRt.anchorMax = Vector2.one;
            lzRt.offsetMin = Vector2.zero;
            lzRt.offsetMax = Vector2.zero;
            lookZoneGo.GetComponent<Image>().color = Color.clear;

            // Subtle center dot
            var dotGo = new GameObject("CenterDot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            dotGo.transform.SetParent(canvasGo.transform, false);
            var dotRt = dotGo.GetComponent<RectTransform>();
            dotRt.anchorMin = new Vector2(0.5f, 0.5f);
            dotRt.anchorMax = new Vector2(0.5f, 0.5f);
            dotRt.sizeDelta = new Vector2(6f, 6f);
            _crosshairDot = dotGo.GetComponent<Image>();
            _crosshairDot.color = new Color(1f, 1f, 1f, 0.45f);
            _crosshairDot.raycastTarget = false;

            // Left virtual stick
            CreateVirtualStick(canvasGo.transform, new Vector2(180f, 185f));

            // Top-center objective banner (kept strictly between x=595..1325 to clear PerfOverlay and WeaponReadout)
            _objectiveText = CreateLabel(canvasGo.transform, "ObjectiveText", font, 20, TextAnchor.UpperCenter, new Color(0.92f, 0.96f, 1f, 0.95f));
            var objRt = _objectiveText.rectTransform;
            objRt.anchorMin = new Vector2(0.31f, 1f);
            objRt.anchorMax = new Vector2(0.69f, 1f);
            objRt.pivot = new Vector2(0.5f, 1f);
            objRt.anchoredPosition = new Vector2(0f, -14f);
            objRt.sizeDelta = new Vector2(0f, 40f);

            // Center-lower interact prompt
            _promptText = CreateLabel(canvasGo.transform, "InteractPrompt", font, 24, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.3f, 1f));
            var prRt = _promptText.rectTransform;
            prRt.anchorMin = new Vector2(0.5f, 0.34f);
            prRt.anchorMax = new Vector2(0.5f, 0.34f);
            prRt.sizeDelta = new Vector2(520f, 52f);
            _promptText.gameObject.SetActive(false);

            // Top-right weapon & ammo readout
            _weaponText = CreateLabel(canvasGo.transform, "WeaponReadout", font, 23, TextAnchor.UpperRight, Color.white);
            var wRt = _weaponText.rectTransform;
            wRt.anchorMin = new Vector2(1f, 1f);
            wRt.anchorMax = new Vector2(1f, 1f);
            wRt.pivot = new Vector2(1f, 1f);
            wRt.anchoredPosition = new Vector2(-24f, -20f);
            wRt.sizeDelta = new Vector2(520f, 44f);

            // Bodycam intensity slider (top-right below weapon readout)
            CreateBodycamSlider(canvasGo.transform, font, new Vector2(-24f, -72f));

            // Action buttons (right cluster + left sprint/lean)
            CreateActionButton(canvasGo.transform, "Btn_Fire", font, "FIRE", new Vector2(1f, 0f), new Vector2(-145f, 155f), new Vector2(142f, 142f), new Color(0.68f, 0.16f, 0.14f, 0.78f),
                down => FPSInputHub.Instance?.SetFire(down), holdMode: true);

            CreateToggleButton(canvasGo.transform, "Btn_ADS", font, "ADS", new Vector2(1f, 0f), new Vector2(-300f, 250f), new Vector2(114f, 114f),
                toggled => FPSInputHub.Instance?.SetAim(toggled));

            CreateActionButton(canvasGo.transform, "Btn_Reload", font, "RLD", new Vector2(1f, 0f), new Vector2(-140f, 320f), new Vector2(98f, 98f), new Color(0.12f, 0.16f, 0.22f, 0.72f),
                down => { if (down) FPSInputHub.Instance?.TriggerReload(); }, holdMode: false);

            CreateToggleButton(canvasGo.transform, "Btn_Crouch", font, "CRCH", new Vector2(1f, 0f), new Vector2(-300f, 118f), new Vector2(104f, 104f),
                toggled => FPSInputHub.Instance?.SetCrouch(toggled));

            CreateToggleButton(canvasGo.transform, "Btn_Sprint", font, "SPRNT", new Vector2(0f, 0f), new Vector2(365f, 185f), new Vector2(104f, 104f),
                toggled => FPSInputHub.Instance?.SetSprint(toggled));

            CreateActionButton(canvasGo.transform, "Btn_LeanL", font, "L", new Vector2(0f, 0f), new Vector2(115f, 365f), new Vector2(88f, 82f), new Color(0.12f, 0.16f, 0.22f, 0.72f),
                down => FPSInputHub.Instance?.SetLean(down ? -1f : 0f), holdMode: true);

            CreateActionButton(canvasGo.transform, "Btn_LeanR", font, "R", new Vector2(0f, 0f), new Vector2(220f, 365f), new Vector2(88f, 82f), new Color(0.12f, 0.16f, 0.22f, 0.72f),
                down => FPSInputHub.Instance?.SetLean(down ? 1f : 0f), holdMode: true);

            CreateActionButton(canvasGo.transform, "Btn_Swap", font, "SWAP", new Vector2(1f, 0f), new Vector2(-430f, 118f), new Vector2(96f, 86f), new Color(0.14f, 0.18f, 0.24f, 0.72f),
                down => { if (down) FPSInputHub.Instance?.TriggerSwapWeapon(); }, holdMode: false);

            CreateActionButton(canvasGo.transform, "Btn_Supp", font, "SUPP", new Vector2(1f, 0f), new Vector2(-430f, 220f), new Vector2(96f, 86f), new Color(0.14f, 0.18f, 0.24f, 0.72f),
                down => { if (down) FPSInputHub.Instance?.TriggerSuppressor(); }, holdMode: false);

            CreateActionButton(canvasGo.transform, "Btn_Use", font, "USE", new Vector2(1f, 0f), new Vector2(-260f, 375f), new Vector2(98f, 78f), new Color(0.22f, 0.42f, 0.22f, 0.80f),
                down => { if (down) FPSInputHub.Instance?.TriggerInteract(); }, holdMode: false);

            CreateToggleButton(canvasGo.transform, "Btn_Gyro", font, "GYRO", new Vector2(1f, 1f), new Vector2(-95f, -150f), new Vector2(115f, 48f),
                _ => FPSInputHub.Instance?.ToggleGyro());
        }

        private void CreateVirtualStick(Transform parent, Vector2 pos)
        {
            var bg = new GameObject("LeftStick", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(FPSVirtualStick));
            bg.transform.SetParent(parent, false);
            var bgRt = bg.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.zero;
            bgRt.anchoredPosition = pos;
            bgRt.sizeDelta = new Vector2(210f, 210f);
            bg.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.16f);

            var knob = new GameObject("Knob", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            knob.transform.SetParent(bg.transform, false);
            var knobRt = knob.GetComponent<RectTransform>();
            knobRt.anchorMin = new Vector2(0.5f, 0.5f);
            knobRt.anchorMax = new Vector2(0.5f, 0.5f);
            knobRt.sizeDelta = new Vector2(88f, 88f);
            var knobImg = knob.GetComponent<Image>();
            knobImg.color = new Color(1f, 1f, 1f, 0.52f);
            knobImg.raycastTarget = false;

            bg.GetComponent<FPSVirtualStick>().Init(bgRt, knobRt, 72f);
        }

        private void CreateBodycamSlider(Transform parent, Font font, Vector2 pos)
        {
            var container = new GameObject("BodycamSliderBox", typeof(RectTransform));
            container.transform.SetParent(parent, false);
            var cRt = container.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(1f, 1f);
            cRt.anchoredPosition = pos;
            cRt.sizeDelta = new Vector2(310f, 48f);

            _bodycamSliderLabel = CreateLabel(container.transform, "CamLabel", font, 17, TextAnchor.MiddleLeft, new Color(0.86f, 0.9f, 0.95f, 0.92f));
            var lRt = _bodycamSliderLabel.rectTransform;
            lRt.anchorMin = new Vector2(0f, 0.5f);
            lRt.anchorMax = new Vector2(1f, 1f);
            lRt.offsetMin = Vector2.zero;
            lRt.offsetMax = Vector2.zero;
            _bodycamSliderLabel.text = "BODYCAM 75%";

            var sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(container.transform, false);
            var sRt = sliderGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(1f, 0.5f);
            sRt.offsetMin = Vector2.zero;
            sRt.offsetMax = Vector2.zero;

            var bgGo = new GameObject("BG", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bgGo.transform.SetParent(sliderGo.transform, false);
            var bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.25f);
            bgRt.anchorMax = new Vector2(1f, 0.75f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            bgGo.GetComponent<Image>().color = new Color(0.15f, 0.18f, 0.24f, 0.85f);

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
            hRt.sizeDelta = new Vector2(20f, 22f);
            var hImg = handleGo.GetComponent<Image>();
            hImg.color = new Color(0.95f, 0.7f, 0.2f, 1f);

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

        private static void CreateActionButton(
            Transform parent, string name, Font font, string label,
            Vector2 anchor, Vector2 pos, Vector2 size, Color bgColor,
            Action<bool> callback, bool holdMode)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(FPSTouchButtonProxy));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.color = bgColor;

            var txt = CreateLabel(go.transform, "Label", font, 19, TextAnchor.MiddleCenter, Color.white);
            txt.text = label;
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;

            go.GetComponent<FPSTouchButtonProxy>().Init(img, bgColor, new Color(0.95f, 0.65f, 0.18f, 0.92f), false, callback);
        }

        private static void CreateToggleButton(
            Transform parent, string name, Font font, string label,
            Vector2 anchor, Vector2 pos, Vector2 size, Action<bool> callback)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(FPSTouchButtonProxy));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Color normal = new Color(0.12f, 0.15f, 0.20f, 0.72f);
            var img = go.GetComponent<Image>();
            img.color = normal;

            var txt = CreateLabel(go.transform, "Label", font, 18, TextAnchor.MiddleCenter, Color.white);
            txt.text = label;
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;

            go.GetComponent<FPSTouchButtonProxy>().Init(img, normal, new Color(0.95f, 0.65f, 0.18f, 0.92f), true, callback);
        }
    }

    public class FPSTouchLookSurface : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private int _pointerId = -1;
        private Vector2 _lastPos;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_pointerId != -1) return;
            _pointerId = eventData.pointerId;
            _lastPos = eventData.position;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != _pointerId) return;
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
            if (_pointerId != -1) return;
            _pointerId = eventData.pointerId;
            UpdateStick(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId == _pointerId) UpdateStick(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _pointerId) return;
            ResetStick();
        }

        private void OnDisable() => ResetStick();
        private void OnApplicationFocus(bool hasFocus) { if (!hasFocus) ResetStick(); }

        private void ResetStick()
        {
            _pointerId = -1;
            if (_knob != null) _knob.anchoredPosition = Vector2.zero;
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
        private int _pointerId = -1;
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
            if (_pointerId != -1 && _pointerId != eventData.pointerId) return;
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
            _pointerId = -1;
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
            _pointerId = -1;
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
