using UnityEngine;
using UnityEngine.UI;

namespace TacticalFPS
{
    /// <summary>
    /// Player health, damage screen flash, frosted-glass 10-segment HP bar (bottom-left),
    /// and &lt;30% HP left-motor tactical heartbeat integration.
    /// </summary>
    public class PlayerHealth : MonoBehaviour, IDamageable
    {
        private const int SegmentCount = 10;
        private const float RegenDelaySeconds = 4.5f;
        private const float RegenRatePerSecond = 12f;

        [SerializeField] private float maxHealth = 100f;

        private float _health;
        private bool _isDead;
        private Image _damageFlash;
        private Text _hpText;
        private readonly Image[] _segments = new Image[SegmentCount];
        private float _flashAlpha;
        private float _lastDamageTime = -100f;
        private int _lastDisplayedHealth = -1;
        private FPSController _fpsController;

        public float CurrentHealth => _health;
        public bool IsDead => _isDead;

        private void Awake()
        {
            _health = maxHealth;
            _lastDisplayedHealth = Mathf.CeilToInt(_health);
            _fpsController = GetComponent<FPSController>();
            BuildHealthUI();
            RefreshLabel();
        }

        private void OnDestroy()
        {
            TacticalHapticsManager.Instance?.SetHealthNormalized(1f);
        }

        private void Update()
        {
            if (_flashAlpha > 0f && _damageFlash != null)
            {
                _flashAlpha = Mathf.MoveTowards(_flashAlpha, 0f, 1.8f * Time.deltaTime);
                _damageFlash.color = new Color(0.75f, 0.05f, 0.05f, _flashAlpha * 0.45f);
            }

            if (!_isDead && _health < maxHealth && !TacticalAI.CeasefireInspectMode &&
                Time.time - _lastDamageTime >= RegenDelaySeconds)
            {
                _health = Mathf.Min(maxHealth, _health + RegenRatePerSecond * Time.deltaTime);
                int rounded = Mathf.CeilToInt(_health);
                if (rounded != _lastDisplayedHealth)
                {
                    _lastDisplayedHealth = rounded;
                    RefreshLabel();
                    TacticalHapticsManager.Instance?.SetHealthNormalized(_health / Mathf.Max(1f, maxHealth));
                }
            }
        }

        public void ApplyDamage(float damage, Vector3 hitPoint, Vector3 hitNormal, Vector3 hitDirection, HitZoneType zone, GameObject attacker)
        {
            if (TacticalAI.CeasefireInspectMode || _isDead) return;
            if (GTA.Mobile.PerformanceOverlay.Instance != null && GTA.Mobile.PerformanceOverlay.Instance.IsBenchmarking) return;
            _lastDamageTime = Time.time;
            _health = Mathf.Max(0f, _health - damage);
            _lastDisplayedHealth = Mathf.CeilToInt(_health);
            _flashAlpha = 1f;
            RefreshLabel();
            _fpsController?.AddRecoilImpulse(
                new Vector3(0f, -0.012f, -0.022f),
                new Vector3(Random.Range(1.8f, 3.6f), Random.Range(-2.5f, 2.5f), Random.Range(-3.2f, 3.2f)));
            TacticalHapticsManager.Instance?.SetHealthNormalized(_health / Mathf.Max(1f, maxHealth));
            TacticalHapticsManager.Instance?.TriggerLandingOrExplosion(Mathf.Clamp01(damage / 45f));

            if (_health <= 0f)
            {
                _isDead = true;
                TacticalHapticsManager.Instance?.SetHealthNormalized(1f);
                MissionManager.Instance?.TriggerMissionFailed();
            }
        }

        private void RefreshLabel()
        {
            float norm = Mathf.Clamp01(_health / Mathf.Max(1f, maxHealth));
            if (_hpText != null)
                _hpText.text = $"HP {Mathf.CeilToInt(_health):000}";

            Color activeCol = norm > 0.55f
                ? new Color(0.28f, 0.90f, 0.52f, 0.95f)
                : (norm >= 0.30f ? new Color(0.96f, 0.72f, 0.22f, 0.95f) : new Color(0.96f, 0.24f, 0.22f, 0.98f));

            for (int i = 0; i < SegmentCount; i++)
            {
                if (_segments[i] == null) continue;
                float threshold = (i + 0.5f) / SegmentCount;
                _segments[i].color = norm >= threshold ? activeCol : new Color(0.35f, 0.42f, 0.48f, 0.25f);
            }
        }

        private void BuildHealthUI()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Font.CreateDynamicFontFromOSFont("sans-serif", 20);

            var canvasGo = new GameObject("Canvas_PlayerHealth", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 105;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var flashGo = new GameObject("DamageFlash", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            flashGo.transform.SetParent(canvasGo.transform, false);
            var fRt = flashGo.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            _damageFlash = flashGo.GetComponent<Image>();
            _damageFlash.color = new Color(0.75f, 0.05f, 0.05f, 0f);
            _damageFlash.raycastTarget = false;

            // Sleek frosted pill card at bottom-left
            var hpCard = new GameObject("HealthCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            hpCard.transform.SetParent(canvasGo.transform, false);
            var hRt = hpCard.GetComponent<RectTransform>();
            hRt.anchorMin = Vector2.zero;
            hRt.anchorMax = Vector2.zero;
            hRt.pivot = Vector2.zero;
            hRt.anchoredPosition = new Vector2(36f, 24f);
            hRt.sizeDelta = new Vector2(315f, 44f);
            var cardImg = hpCard.GetComponent<Image>();
            cardImg.sprite = ProceduralUISprites.RoundedPill;
            cardImg.type = Image.Type.Sliced;
            cardImg.color = new Color(0.05f, 0.08f, 0.12f, 0.36f);
            cardImg.raycastTarget = false;

            // Hairline emerald-tinted glass border
            var rimGo = new GameObject("Rim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rimGo.transform.SetParent(hpCard.transform, false);
            var rRt = rimGo.GetComponent<RectTransform>();
            rRt.anchorMin = Vector2.zero; rRt.anchorMax = Vector2.one;
            rRt.offsetMin = Vector2.zero; rRt.offsetMax = Vector2.zero;
            var rImg = rimGo.GetComponent<Image>();
            rImg.sprite = ProceduralUISprites.RoundedPillBorder;
            rImg.type = Image.Type.Sliced;
            rImg.color = new Color(0.45f, 0.90f, 0.65f, 0.32f);
            rImg.raycastTarget = false;

            // Shield glyph
            var iconGo = new GameObject("ShieldIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconGo.transform.SetParent(hpCard.transform, false);
            var iRt = iconGo.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0f, 0.5f);
            iRt.anchorMax = new Vector2(0f, 0.5f);
            iRt.anchoredPosition = new Vector2(24f, 0f);
            iRt.sizeDelta = new Vector2(22f, 22f);
            var iImg = iconGo.GetComponent<Image>();
            iImg.sprite = ProceduralUISprites.IconShieldPlus;
            iImg.color = new Color(0.40f, 0.92f, 0.58f, 0.95f);
            iImg.raycastTarget = false;

            // HP Text
            var hpGo = new GameObject("HealthLabel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Shadow));
            hpGo.transform.SetParent(hpCard.transform, false);
            var tRt = hpGo.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 0f);
            tRt.anchorMax = new Vector2(0f, 1f);
            tRt.pivot = new Vector2(0f, 0.5f);
            tRt.anchoredPosition = new Vector2(42f, 0f);
            tRt.sizeDelta = new Vector2(96f, 0f);
            _hpText = hpGo.GetComponent<Text>();
            _hpText.font = font;
            _hpText.fontSize = 19;
            _hpText.fontStyle = FontStyle.Bold;
            _hpText.alignment = TextAnchor.MiddleLeft;
            _hpText.color = new Color(0.92f, 0.97f, 0.94f, 0.98f);
            _hpText.raycastTarget = false;
            var sh = hpGo.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.55f);
            sh.effectDistance = new Vector2(1f, -1f);

            // 10-segment rounded pip bar
            var segRoot = new GameObject("Segments", typeof(RectTransform));
            segRoot.transform.SetParent(hpCard.transform, false);
            var srRt = segRoot.GetComponent<RectTransform>();
            srRt.anchorMin = new Vector2(0f, 0.5f);
            srRt.anchorMax = new Vector2(1f, 0.5f);
            srRt.offsetMin = new Vector2(140f, -9f);
            srRt.offsetMax = new Vector2(-16f, 9f);

            for (int i = 0; i < SegmentCount; i++)
            {
                var pip = new GameObject($"Pip_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                pip.transform.SetParent(segRoot.transform, false);
                var pRt = pip.GetComponent<RectTransform>();
                float minX = (float)i / SegmentCount;
                float maxX = (float)(i + 1) / SegmentCount;
                pRt.anchorMin = new Vector2(minX, 0f);
                pRt.anchorMax = new Vector2(maxX, 1f);
                pRt.offsetMin = new Vector2(1.5f, 0f);
                pRt.offsetMax = new Vector2(-1.5f, 0f);
                var pImg = pip.GetComponent<Image>();
                pImg.sprite = ProceduralUISprites.RoundedPanel;
                pImg.type = Image.Type.Sliced;
                pImg.raycastTarget = false;
                _segments[i] = pImg;
            }
        }
    }
}
