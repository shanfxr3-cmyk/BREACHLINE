using System;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using GTA.Mobile;

namespace TacticalFPS
{
    /// <summary>
    /// Cheap handheld bodycam look:
    /// lens distortion, vignette, film grain, handheld sway, exposure lag,
    /// blinking timestamp HUD overlay, and intensity slider (0..1).
    /// Respects QualityTierController (no Bloom/CA/expensive grain on LOW).
    /// </summary>
    public class BodycamRigEffect : MonoBehaviour
    {
        private const string PrefIntensity = "TacticalFPS_BodycamIntensity";

        [Header("References")]
        [SerializeField] private FPSController fpsController;
        [SerializeField] private Volume postProcessVolume;

        [Header("Tuning")]
        [SerializeField, Range(0f, 1f)] private float intensity = 0.75f;
        [SerializeField] private string unitTag = "TAC-REC // OP-07";

        private LensDistortion _lens;
        private Vignette _vignette;
        private FilmGrain _grain;
        private ColorAdjustments _colorAdj;
        private Bloom _bloom;
        private ChromaticAberration _chromatic;
        private ShadowsMidtonesHighlights _smh;
        private WhiteBalance _whiteBalance;
        private Tonemapping _tonemapping;

        private float _noiseSeed;
        private float _currentExposure = 0.25f;
        private float _targetExposure = 0.25f;
        private float _exposureTimer;
        private float _clockTimer;
        private bool _recDotVisible = true;

        private Text _timestampText;
        private Image _recDotImage;
        private readonly StringBuilder _sb = new StringBuilder(64);
        private BreachlineKinemationPlayerBridge _kinBridge;

        public float Intensity => intensity;
        public Vector3 CurrentPositionOffset { get; private set; }
        public Vector3 CurrentRotationOffset { get; private set; }

        private void Awake()
        {
            intensity = PlayerPrefs.GetFloat(PrefIntensity, intensity);
            _noiseSeed = UnityEngine.Random.Range(10f, 99f);
            BuildTimestampOverlay();
        }

        private void Start()
        {
            if (fpsController == null) fpsController = GetComponentInParent<FPSController>();
            if (fpsController == null) fpsController = FindFirstObjectByType<FPSController>();
            if (_kinBridge == null) _kinBridge = GetComponentInParent<BreachlineKinemationPlayerBridge>();
            if (_kinBridge == null) _kinBridge = FindFirstObjectByType<BreachlineKinemationPlayerBridge>();
            EnsureVolumeOverrides();

            if (QualityTierController.Instance != null)
                QualityTierController.Instance.OnTierChanged += HandleTierChanged;

            ApplyPostSettings();
        }

        private void OnDestroy()
        {
            if (QualityTierController.Instance != null)
                QualityTierController.Instance.OnTierChanged -= HandleTierChanged;
        }

        private void HandleTierChanged(GTA.Mobile.GraphicsTier _) => ApplyPostSettings();

        public void SetIntensity(float value)
        {
            intensity = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(PrefIntensity, intensity);
            ApplyPostSettings();
        }

        private void Update()
        {
            UpdateHandheldSway();
            UpdateExposureLag();
            UpdateTimestampClock();
        }

        private void UpdateHandheldSway()
        {
            float moveNorm = _kinBridge != null ? _kinBridge.NormalizedMoveSpeed : (fpsController != null ? fpsController.NormalizedMoveSpeed : 0f);
            float adsReduce = _kinBridge != null ? Mathf.Lerp(1f, 0.35f, _kinBridge.AdsBlend) : (fpsController != null ? Mathf.Lerp(1f, 0.35f, fpsController.AdsBlend) : 1f);
            float amp = intensity * adsReduce;

            float t = Time.time + _noiseSeed;
            float freq = Mathf.Lerp(1.8f, 6.2f, moveNorm);

            float nx = (Mathf.PerlinNoise(t * freq, 1.3f) - 0.5f) * 2f;
            float ny = (Mathf.PerlinNoise(2.7f, t * freq) - 0.5f) * 2f;
            float nr = (Mathf.PerlinNoise(t * freq * 0.8f, 5.1f) - 0.5f) * 2f;

            float posScale = Mathf.Lerp(0.003f, 0.012f, moveNorm) * amp;
            float rotScale = Mathf.Lerp(0.35f, 1.35f, moveNorm) * amp;

            CurrentPositionOffset = new Vector3(nx * posScale, ny * posScale, 0f);
            CurrentRotationOffset = new Vector3(ny * rotScale, nx * rotScale * 0.8f, nr * rotScale * 1.4f);
        }

        private void UpdateExposureLag()
        {
            if (_colorAdj == null) return;

            _exposureTimer -= Time.deltaTime;
            if (_exposureTimer <= 0f)
            {
                _exposureTimer = 0.16f;
                Camera cam = _kinBridge != null && _kinBridge.FPSCamera != null
                    ? _kinBridge.FPSCamera
                    : (fpsController != null ? fpsController.FPSCamera : Camera.main);
                if (cam != null)
                {
                    // Subtle bodycam iris adaptation without blowing out sunlit highlights
                    float baseExp = 0.38f;
                    if (Physics.Raycast(cam.transform.position, cam.transform.forward, out RaycastHit hit, 14f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        float distFactor = 1f - Mathf.Clamp01(hit.distance / 14f);
                        baseExp = Mathf.Lerp(0.38f, 0.52f, distFactor);
                    }
                    else
                    {
                        baseExp = 0.38f;
                    }
                    _targetExposure = Mathf.Lerp(0.32f, baseExp, intensity);
                }
            }

            // Realistic bodycam iris adaptation lag
            _currentExposure = Mathf.Lerp(_currentExposure, _targetExposure, 2.4f * Time.deltaTime);
            _colorAdj.postExposure.Override(_currentExposure);
        }

        private void UpdateTimestampClock()
        {
            _clockTimer -= Time.unscaledDeltaTime;
            if (_clockTimer > 0f) return;
            _clockTimer = 0.5f;

            _recDotVisible = !_recDotVisible;
            if (_recDotImage != null)
                _recDotImage.enabled = _recDotVisible && intensity > 0.01f;

            if (_timestampText != null)
            {
                _timestampText.gameObject.SetActive(intensity > 0.01f);
                DateTime now = DateTime.Now;
                _sb.Clear();
                _sb.Append("REC  ")
                   .Append(now.Year).Append('-')
                   .Append(now.Month.ToString("00")).Append('-')
                   .Append(now.Day.ToString("00")).Append(' ')
                   .Append(now.Hour.ToString("00")).Append(':')
                   .Append(now.Minute.ToString("00")).Append(':')
                   .Append(now.Second.ToString("00"))
                   .Append("  |  ").Append(unitTag);
                _timestampText.text = _sb.ToString();
            }
        }

        private void EnsureVolumeOverrides()
        {
            if (postProcessVolume == null)
                postProcessVolume = FindFirstObjectByType<Volume>();

            if (postProcessVolume == null)
            {
                var volGo = new GameObject("BodycamVolume", typeof(Volume));
                volGo.transform.SetParent(transform, false);
                postProcessVolume = volGo.GetComponent<Volume>();
                postProcessVolume.isGlobal = true;
            }

            VolumeProfile profile = Application.isPlaying ? postProcessVolume.profile : postProcessVolume.sharedProfile;
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                if (Application.isPlaying) postProcessVolume.profile = profile;
                else postProcessVolume.sharedProfile = profile;
            }

            if (!profile.TryGet(out _lens)) _lens = profile.Add<LensDistortion>(true);
            if (!profile.TryGet(out _vignette)) _vignette = profile.Add<Vignette>(true);
            if (!profile.TryGet(out _grain)) _grain = profile.Add<FilmGrain>(true);
            if (!profile.TryGet(out _colorAdj)) _colorAdj = profile.Add<ColorAdjustments>(true);

            if (!profile.TryGet(out _bloom)) _bloom = profile.Add<Bloom>(true);
            _bloom.active = true;
            _bloom.threshold.Override(1.05f);
            _bloom.intensity.Override(0.28f);
            _bloom.scatter.Override(0.66f);
            _bloom.clamp.Override(2.4f);
            _bloom.highQualityFiltering.Override(true);

            if (!profile.TryGet(out _chromatic)) _chromatic = profile.Add<ChromaticAberration>(true);
            _chromatic.active = true;
            _chromatic.intensity.Override(0.055f);

            if (!profile.TryGet(out _smh)) _smh = profile.Add<ShadowsMidtonesHighlights>(true);
            _smh.active = true;
            _smh.shadows.Override(new Vector4(1.00f, 1.00f, 1.02f, 0.02f));
            _smh.midtones.Override(new Vector4(1.00f, 1.00f, 1.00f, 0.00f));
            _smh.highlights.Override(new Vector4(1.04f, 1.02f, 0.98f, 0.03f));

            if (!profile.TryGet(out _whiteBalance)) _whiteBalance = profile.Add<WhiteBalance>(true);
            _whiteBalance.active = true;
            _whiteBalance.temperature.Override(-4f);
            _whiteBalance.tint.Override(2f);

            if (!profile.TryGet(out SplitToning split)) split = profile.Add<SplitToning>(true);
            split.active = true;
            split.shadows.Override(new Color(0.74f, 0.84f, 0.96f, 1f));
            split.highlights.Override(new Color(1.06f, 0.94f, 0.78f, 1f));
            split.balance.Override(-10f);

            if (!profile.TryGet(out LiftGammaGain lgg)) lgg = profile.Add<LiftGammaGain>(true);
            lgg.active = true;
            lgg.lift.Override(new Vector4(1.01f, 1.01f, 1.02f, 0.015f));
            lgg.gamma.Override(new Vector4(1f, 1f, 1f, 0f));
            lgg.gain.Override(new Vector4(1.02f, 1.00f, 0.97f, 0.01f));

            if (!profile.TryGet(out _tonemapping)) _tonemapping = profile.Add<Tonemapping>(true);
            _tonemapping.active = true;
            _tonemapping.mode.Override(TonemappingMode.Neutral);
        }

        public void ApplyPostSettings()
        {
            if (_lens == null || _vignette == null || _grain == null || _colorAdj == null) return;

            bool active = intensity > 0.02f;
            bool isMedOrHigh = QualityTierController.Instance == null || QualityTierController.Instance.CurrentTier != GTA.Mobile.GraphicsTier.Low;

            _lens.active = false;

            if (_bloom != null)
            {
                _bloom.active = isMedOrHigh;
                _bloom.highQualityFiltering.Override(isMedOrHigh);
            }

            if (_chromatic != null)
            {
                _chromatic.active = active && isMedOrHigh;
                _chromatic.intensity.Override(0.055f * intensity);
            }

            if (_smh != null) _smh.active = isMedOrHigh;
            if (_whiteBalance != null) _whiteBalance.active = isMedOrHigh;
            if (_tonemapping != null)
            {
                _tonemapping.active = true;
                _tonemapping.mode.Override(isMedOrHigh ? TonemappingMode.ACES : TonemappingMode.Neutral);
            }

            _vignette.active = active;
            _vignette.color.Override(new Color(0.02f, 0.02f, 0.03f, 1f));
            _vignette.intensity.Override(0.10f * intensity);
            _vignette.smoothness.Override(0.45f);
            _vignette.rounded.Override(true);

            _grain.active = isMedOrHigh && active;
            _grain.type.Override(FilmGrainLookup.Medium3);
            _grain.intensity.Override(0.08f * intensity);
            _grain.response.Override(0.8f);

            _colorAdj.active = true;
            _colorAdj.postExposure.Override(0.38f);
            _colorAdj.contrast.Override(Mathf.Lerp(4f, 7f, intensity));
            _colorAdj.saturation.Override(Mathf.Lerp(4f, 0f, intensity));
        }

        private void BuildTimestampOverlay()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Font.CreateDynamicFontFromOSFont("monospace", 18);

            var canvasGo = new GameObject("Canvas_BodycamTimestamp", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 95;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var barGo = new GameObject("TimestampBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            barGo.transform.SetParent(canvasGo.transform, false);
            var barRt = barGo.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0.5f, 1f);
            barRt.anchorMax = new Vector2(0.5f, 1f);
            barRt.pivot = new Vector2(0.5f, 1f);
            barRt.anchoredPosition = new Vector2(0f, -66f);
            barRt.sizeDelta = new Vector2(400f, 28f);
            var barImg = barGo.GetComponent<Image>();
            barImg.sprite = ProceduralUISprites.RoundedPill;
            barImg.type = Image.Type.Sliced;
            barImg.color = new Color(0.05f, 0.08f, 0.12f, 0.34f);
            barImg.raycastTarget = false;

            var rimGo = new GameObject("Rim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rimGo.transform.SetParent(barGo.transform, false);
            var rimRt = rimGo.GetComponent<RectTransform>();
            rimRt.anchorMin = Vector2.zero; rimRt.anchorMax = Vector2.one;
            rimRt.offsetMin = Vector2.zero; rimRt.offsetMax = Vector2.zero;
            var rimImg = rimGo.GetComponent<Image>();
            rimImg.sprite = ProceduralUISprites.RoundedPillBorder;
            rimImg.type = Image.Type.Sliced;
            rimImg.color = new Color(0.84f, 0.92f, 0.98f, 0.22f);
            rimImg.raycastTarget = false;

            // Delicate bodycam corner framing L-brackets
            CreateCornerBracket(canvasGo.transform, new Vector2(0f, 1f), new Vector2(14f, -14f), 0f);
            CreateCornerBracket(canvasGo.transform, new Vector2(1f, 1f), new Vector2(-14f, -14f), -90f);
            CreateCornerBracket(canvasGo.transform, new Vector2(1f, 0f), new Vector2(-14f, 14f), 180f);
            CreateCornerBracket(canvasGo.transform, new Vector2(0f, 0f), new Vector2(14f, 14f), 90f);

            var dotGo = new GameObject("RecDot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            dotGo.transform.SetParent(barGo.transform, false);
            var dotRt = dotGo.GetComponent<RectTransform>();
            dotRt.anchorMin = new Vector2(0f, 0.5f);
            dotRt.anchorMax = new Vector2(0f, 0.5f);
            dotRt.anchoredPosition = new Vector2(18f, 0f);
            dotRt.sizeDelta = new Vector2(13f, 13f);
            _recDotImage = dotGo.GetComponent<Image>();
            _recDotImage.sprite = ProceduralUISprites.Circle;
            _recDotImage.color = new Color(0.98f, 0.20f, 0.16f, 1f);
            _recDotImage.raycastTarget = false;

            var txtGo = new GameObject("TimestampText", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            txtGo.transform.SetParent(barGo.transform, false);
            var txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(36f, 0f);
            txtRt.offsetMax = new Vector2(-12f, 0f);
            _timestampText = txtGo.GetComponent<Text>();
            _timestampText.font = font;
            _timestampText.fontSize = 15;
            _timestampText.fontStyle = FontStyle.Bold;
            _timestampText.alignment = TextAnchor.MiddleLeft;
            _timestampText.color = new Color(0.95f, 0.97f, 1f, 0.88f);
            _timestampText.raycastTarget = false;
        }

        private static void CreateCornerBracket(Transform parent, Vector2 anchor, Vector2 pos, float rotZ)
        {
            var go = new GameObject("CornerBracket", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(28f, 28f);
            rt.localRotation = Quaternion.Euler(0f, 0f, rotZ);
            var img = go.GetComponent<Image>();
            img.sprite = ProceduralUISprites.CornerBracket;
            img.color = new Color(0.86f, 0.94f, 1f, 0.38f);
            img.raycastTarget = false;
        }
    }
}
