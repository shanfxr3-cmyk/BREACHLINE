using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TacticalFPS;

namespace GTA.Mobile
{
    /// <summary>
    /// Lightweight runtime performance overlay (FPS, ms, screen & internal resolution, tier)
    /// with a tier switcher button and deterministic Benchmark Mode for phone testing gates.
    /// </summary>
    public class PerformanceOverlay : MonoBehaviour
    {
        private const float SampleWindowSeconds = 0.25f;
        private const float BenchmarkDurationSeconds = 12f;
        private const int MaxBenchmarkSamples = 2048;

        public static PerformanceOverlay Instance { get; private set; }

        private GameObject _rootCanvasGo;
        private GameObject _panelGo;
        private GameObject _tierBtnGo;
        private GameObject _benchBtnGo;
        private Text _statsText;
        private Text _benchResultText;
        private Text _tierBtnText;
        private Text _benchBtnText;
        private Text _toggleHudText;
        private bool _statsVisible = true;
        private bool _overlayEnabled = true;

        private readonly StringBuilder _sb = new StringBuilder(256);
        private float _accumTime;
        private int _accumFrames;
        private float _displayFps;
        private float _displayMs;

        // Deterministic benchmark state (zero per-frame allocations)
        private bool _isBenchmarking;
        private float _benchElapsed;
        private int _lastBenchQuarter = -1;

        public bool IsBenchmarking => _isBenchmarking;
        private readonly float[] _benchFrameTimes = new float[MaxBenchmarkSamples];
        private readonly float[] _benchSortScratch = new float[MaxBenchmarkSamples];
        private int _benchSampleCount;
        private string _lastBenchSummary = string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            var existing = FindFirstObjectByType<PerformanceOverlay>();
            if (existing != null)
            {
                Instance = existing;
                return;
            }

            var go = new GameObject("PerformanceOverlay");
            DontDestroyOnLoad(go);
            go.AddComponent<PerformanceOverlay>();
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
            BuildOverlayUI();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            _accumTime += dt;
            _accumFrames++;

            if (_isBenchmarking)
            {
                UpdateBenchmark(dt);
            }

            if (_accumTime >= SampleWindowSeconds)
            {
                _displayFps = _accumFrames / _accumTime;
                _displayMs = (_accumTime / _accumFrames) * 1000f;
                _accumTime = 0f;
                _accumFrames = 0;
                RefreshOverlayText();
            }
        }

        private void BuildOverlayUI()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Font.CreateDynamicFontFromOSFont("sans-serif", 18);

            var canvasGo = new GameObject("PerfOverlayCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _rootCanvasGo = canvasGo;
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 999;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Top-left compact translucent glass card with 1px icy-steel hairline rim
            var panelGo = new GameObject("PerfPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            _panelGo = panelGo;
            panelGo.transform.SetParent(canvasGo.transform, false);
            var panelRt = panelGo.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0f, 1f);
            panelRt.anchorMax = new Vector2(0f, 1f);
            panelRt.pivot = new Vector2(0f, 1f);
            panelRt.anchoredPosition = new Vector2(36f, -18f);
            panelRt.sizeDelta = new Vector2(430f, 88f);

            var panelImg = panelGo.GetComponent<Image>();
            panelImg.sprite = ProceduralUISprites.RoundedPanel;
            panelImg.type = Image.Type.Sliced;
            panelImg.color = new Color(0.05f, 0.08f, 0.12f, 0.24f);
            panelImg.raycastTarget = false;

            var rimGo = new GameObject("Rim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rimGo.transform.SetParent(panelGo.transform, false);
            var rRt = rimGo.GetComponent<RectTransform>();
            rRt.anchorMin = Vector2.zero; rRt.anchorMax = Vector2.one;
            rRt.offsetMin = Vector2.zero; rRt.offsetMax = Vector2.zero;
            var rImg = rimGo.GetComponent<Image>();
            rImg.sprite = ProceduralUISprites.RoundedPanelBorder;
            rImg.type = Image.Type.Sliced;
            rImg.color = new Color(0.84f, 0.92f, 0.98f, 0.26f);
            rImg.raycastTarget = false;

            // Stats label
            _statsText = CreateText(panelGo.transform, "StatsText", font, 16, TextAnchor.UpperLeft, new Color(0.95f, 0.97f, 1f, 0.98f));
            var statsRt = _statsText.rectTransform;
            statsRt.anchorMin = new Vector2(0f, 0.40f);
            statsRt.anchorMax = new Vector2(1f, 1f);
            statsRt.offsetMin = new Vector2(14f, 2f);
            statsRt.offsetMax = new Vector2(-14f, -8f);

            // Benchmark status / result label
            _benchResultText = CreateText(panelGo.transform, "BenchText", font, 14, TextAnchor.UpperLeft, new Color(0.96f, 0.72f, 0.25f, 0.98f));
            var benchRt = _benchResultText.rectTransform;
            benchRt.anchorMin = new Vector2(0f, 0f);
            benchRt.anchorMax = new Vector2(1f, 0.40f);
            benchRt.offsetMin = new Vector2(14f, 4f);
            benchRt.offsetMax = new Vector2(-14f, -2f);
            _benchResultText.text = "BENCH: Ready (12s sweep)";

            // Sleek glass pill buttons row directly below the card + subtle toggle to hide debug stats cleanly
            _tierBtnText = CreateButton(canvasGo.transform, "Btn_Tier", font, new Vector2(36f, -112f), new Vector2(144f, 34f),
                new Color(0.05f, 0.08f, 0.12f, 0.28f), new Color(0.84f, 0.92f, 0.98f, 0.24f), OnTierButtonClicked);
            _tierBtnGo = _tierBtnText.transform.parent.gameObject;
            _benchBtnText = CreateButton(canvasGo.transform, "Btn_Bench", font, new Vector2(188f, -112f), new Vector2(158f, 34f),
                new Color(0.24f, 0.15f, 0.07f, 0.32f), new Color(0.96f, 0.72f, 0.25f, 0.40f), OnBenchButtonClicked);
            _benchBtnGo = _benchBtnText.transform.parent.gameObject;
            _toggleHudText = CreateButton(canvasGo.transform, "Btn_ToggleStats", font, new Vector2(474f, -18f), new Vector2(88f, 30f),
                new Color(0.05f, 0.08f, 0.12f, 0.24f), new Color(0.84f, 0.92f, 0.98f, 0.20f), ToggleStatsVisibility);
            _toggleHudText.text = "CLEAN";

            RefreshOverlayText();
            if (!_overlayEnabled && _rootCanvasGo != null)
                _rootCanvasGo.SetActive(false);
        }

        public void SetOverlayEnabled(bool enabled)
        {
            _overlayEnabled = enabled;
            if (!enabled && _isBenchmarking)
                StopBenchmark(completed: false);
            if (_rootCanvasGo != null && _rootCanvasGo.activeSelf != enabled)
                _rootCanvasGo.SetActive(enabled);
        }

        private static Text CreateText(Transform parent, string name, Font font, int size, TextAnchor anchor, Color color)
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
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            var sh = go.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.55f);
            sh.effectDistance = new Vector2(1f, -1f);
            return txt;
        }

        private static Text CreateButton(
            Transform parent,
            string name,
            Font font,
            Vector2 anchoredPos,
            Vector2 size,
            Color bgColor,
            Color rimColor,
            UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var img = go.GetComponent<Image>();
            img.sprite = ProceduralUISprites.RoundedPill;
            img.type = Image.Type.Sliced;
            img.color = bgColor;

            var rim = new GameObject("Rim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rim.transform.SetParent(go.transform, false);
            var rRt = rim.GetComponent<RectTransform>();
            rRt.anchorMin = Vector2.zero; rRt.anchorMax = Vector2.one;
            rRt.offsetMin = Vector2.zero; rRt.offsetMax = Vector2.zero;
            var rImg = rim.GetComponent<Image>();
            rImg.sprite = ProceduralUISprites.RoundedPillBorder;
            rImg.type = Image.Type.Sliced;
            rImg.color = rimColor;
            rImg.raycastTarget = false;

            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(onClick);

            var label = CreateText(go.transform, "Label", font, 14, TextAnchor.MiddleCenter, Color.white);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = Vector2.zero;
            label.rectTransform.offsetMax = Vector2.zero;
            return label;
        }

        private void ToggleStatsVisibility()
        {
            _statsVisible = !_statsVisible;
            if (_panelGo != null) _panelGo.SetActive(_statsVisible);
            if (_tierBtnGo != null) _tierBtnGo.SetActive(_statsVisible);
            if (_benchBtnGo != null) _benchBtnGo.SetActive(_statsVisible);
            if (_toggleHudText != null) _toggleHudText.text = _statsVisible ? "CLEAN" : "STATS";
        }

        private void OnTierButtonClicked()
        {
            if (_isBenchmarking)
                StopBenchmark(completed: false);

            if (QualityTierController.Instance != null)
            {
                QualityTierController.Instance.CycleTier();
                RefreshOverlayText();
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && _isBenchmarking)
                StopBenchmark(completed: false);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && _isBenchmarking)
                StopBenchmark(completed: false);
        }

        private void OnBenchButtonClicked()
        {
            if (_isBenchmarking)
                StopBenchmark(completed: false);
            else
                StartBenchmark();
        }

        public void StartBenchmark()
        {
            _isBenchmarking = true;
            _benchElapsed = 0f;
            _lastBenchQuarter = -1;
            _benchSampleCount = 0;
            _lastBenchSummary = string.Empty;
            if (_benchBtnText != null) _benchBtnText.text = "STOP BENCH";
            if (_benchResultText != null) _benchResultText.text = $"BENCH RUNNING... 0 / {BenchmarkDurationSeconds:0}s";
        }

        public void StopBenchmark(bool completed)
        {
            _isBenchmarking = false;
            TacticalFPS.FPSInputHub.Instance?.SetBenchmarkInput(false, Vector2.zero, Vector2.zero, false);
            if (_benchBtnText != null) _benchBtnText.text = "BENCH 12s";

            if (!completed || _benchSampleCount == 0)
            {
                _lastBenchSummary = "BENCH: Cancelled";
                if (_benchResultText != null) _benchResultText.text = _lastBenchSummary;
                return;
            }

            float total = 0f;
            float maxFrame = 0f;
            for (int i = 0; i < _benchSampleCount; i++)
            {
                float s = _benchFrameTimes[i];
                total += s;
                if (s > maxFrame) maxFrame = s;
                _benchSortScratch[i] = s;
            }

            Array.Sort(_benchSortScratch, 0, _benchSampleCount);
            int p99Index = Mathf.Clamp(Mathf.FloorToInt((_benchSampleCount - 1) * 0.99f), 0, _benchSampleCount - 1);
            float p99Frame = _benchSortScratch[p99Index];

            float avgMs = (total / _benchSampleCount) * 1000f;
            float avgFps = total > 0f ? _benchSampleCount / total : 0f;
            float onePercentLowFps = p99Frame > 0f ? 1f / p99Frame : 0f;
            float minFps = maxFrame > 0f ? 1f / maxFrame : 0f;

            var tierCtrl = QualityTierController.Instance;
            string tierName = tierCtrl != null ? QualityTierController.GetShortLabel(tierCtrl.CurrentTier) : "UNK";
            float scale = tierCtrl != null ? tierCtrl.CurrentRenderScale : 1f;
            int rw = Mathf.RoundToInt(Screen.width * scale);
            int rh = Mathf.RoundToInt(Screen.height * scale);

            _lastBenchSummary = $"[{tierName} {rw}x{rh}@{scale:F2}x] Avg {avgFps:F1}fps ({avgMs:F1}ms) | 1% {onePercentLowFps:F1} | Min {minFps:F1}";
            if (_benchResultText != null) _benchResultText.text = _lastBenchSummary;
            Debug.Log($"[PerformanceOverlay] BENCHMARK DONE -> {_lastBenchSummary} (samples={_benchSampleCount})");
        }

        private void UpdateBenchmark(float dt)
        {
            _benchElapsed += dt;
            if (_benchSampleCount < MaxBenchmarkSamples)
                _benchFrameTimes[_benchSampleCount++] = dt;

            // Deterministic street-sweep path: walk gently + continuous smooth yaw orbit + brief aim
            float phase = _benchElapsed / BenchmarkDurationSeconds;
            Vector2 move = new Vector2(Mathf.Sin(phase * Mathf.PI * 2f) * 0.35f, 0.55f);
            Vector2 look = new Vector2(48f * dt, Mathf.Sin(phase * Mathf.PI * 4f) * 12f * dt);
            bool aim = phase > 0.45f && phase < 0.70f;
            TacticalFPS.FPSInputHub.Instance?.SetBenchmarkInput(true, move, look, aim);

            int qStep = Mathf.FloorToInt(_benchElapsed * 4f);
            if (_benchResultText != null && qStep != _lastBenchQuarter)
            {
                _lastBenchQuarter = qStep;
                _benchResultText.text = $"BENCH RUNNING... {_benchElapsed:F1} / {BenchmarkDurationSeconds:0}s";
            }

            if (_benchElapsed >= BenchmarkDurationSeconds)
                StopBenchmark(completed: true);
        }

        private int _lastTenMs = -1;
        private GraphicsTier _lastTierShown = (GraphicsTier)(-1);
        private int _lastWidthShown = -1;

        private void RefreshOverlayText()
        {
            var tierCtrl = QualityTierController.Instance;
            GraphicsTier tier = tierCtrl != null ? tierCtrl.CurrentTier : GraphicsTier.Low;
            int tenMs = Mathf.RoundToInt(_displayMs * 10f);
            if (tenMs == _lastTenMs && tier == _lastTierShown && Screen.width == _lastWidthShown)
                return;
            _lastTenMs = tenMs;
            _lastTierShown = tier;
            _lastWidthShown = Screen.width;

            string tierName = QualityTierController.GetShortLabel(tier);
            int cap = tierCtrl != null ? tierCtrl.TargetFrameRate : Application.targetFrameRate;
            float scale = tierCtrl != null ? tierCtrl.CurrentRenderScale : 1f;

            int screenW = Screen.width;
            int screenH = Screen.height;
            int internalW = Mathf.RoundToInt(screenW * scale);
            int internalH = Mathf.RoundToInt(screenH * scale);

            _sb.Clear();
            _sb.Append("FPS: ").Append(_displayFps.ToString("F1"))
               .Append("  (").Append(_displayMs.ToString("F1")).Append(" ms)")
               .Append("   TIER: ").Append(tierName).Append(" (").Append(cap).Append(" cap)\n")
               .Append("RES: ").Append(internalW).Append('x').Append(internalH)
               .Append(" (").Append(scale.ToString("F2")).Append("x of ")
               .Append(screenW).Append('x').Append(screenH).Append(')');

            if (_statsText != null) _statsText.text = _sb.ToString();
            if (_tierBtnText != null) _tierBtnText.text = $"TIER: {tierName}";
            if (_benchBtnText != null && !_isBenchmarking) _benchBtnText.text = "BENCH 12s";
        }
    }
}
