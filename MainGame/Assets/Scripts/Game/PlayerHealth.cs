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
        private Image _hpFillBar;
        private Canvas _hpCanvas;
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

        public void SetHudVisible(bool visible)
        {
            if (_hpCanvas != null) _hpCanvas.enabled = visible;
        }

        private void RefreshLabel()
        {
            float norm = Mathf.Clamp01(_health / Mathf.Max(1f, maxHealth));
            if (_hpText != null)
                _hpText.text = $"HP {Mathf.CeilToInt(_health)}";

            if (_hpFillBar != null)
            {
                _hpFillBar.fillAmount = norm;
                _hpFillBar.color = norm >= 0.30f
                    ? new Color(0.941f, 0.957f, 0.973f, 0.98f)  // #F0F4F8 crisp white
                    : new Color(0.902f, 0.224f, 0.275f, 0.98f); // #E63946 alert red <30%
            }
        }

        private void BuildHealthUI()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Font.CreateDynamicFontFromOSFont("sans-serif", 20);

            var canvasGo = new GameObject("Canvas_PlayerHealth", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            _hpCanvas = canvas;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 105;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1.0f;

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

            // Sharp 2px dark translucent box at bottom-left (Image 4: heart-pulse + HP 100 + solid white bar)
            var hpCard = new GameObject("HealthCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            hpCard.transform.SetParent(canvasGo.transform, false);
            var hRt = hpCard.GetComponent<RectTransform>();
            hRt.anchorMin = Vector2.zero;
            hRt.anchorMax = Vector2.zero;
            hRt.pivot = Vector2.zero;
            hRt.anchoredPosition = new Vector2(67f, 38f);
            hRt.sizeDelta = new Vector2(360f, 44f);
            var cardImg = hpCard.GetComponent<Image>();
            cardImg.sprite = ProceduralUISprites.RoundedPanel;
            cardImg.type = Image.Type.Sliced;
            cardImg.color = new Color(0.043f, 0.059f, 0.078f, 0.78f);
            cardImg.raycastTarget = false;

            var rimGo = new GameObject("Rim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rimGo.transform.SetParent(hpCard.transform, false);
            var rRt = rimGo.GetComponent<RectTransform>();
            rRt.anchorMin = Vector2.zero; rRt.anchorMax = Vector2.one;
            rRt.offsetMin = Vector2.zero; rRt.offsetMax = Vector2.zero;
            var rImg = rimGo.GetComponent<Image>();
            rImg.sprite = ProceduralUISprites.RoundedPanelBorder;
            rImg.type = Image.Type.Sliced;
            rImg.color = new Color(1f, 1f, 1f, 0.14f);
            rImg.raycastTarget = false;

            var iconGo = new GameObject("HeartIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconGo.transform.SetParent(hpCard.transform, false);
            var iRt = iconGo.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0f, 0.5f);
            iRt.anchorMax = new Vector2(0f, 0.5f);
            iRt.anchoredPosition = new Vector2(22f, 0f);
            iRt.sizeDelta = new Vector2(18f, 18f);
            var iImg = iconGo.GetComponent<Image>();
            iImg.sprite = ProceduralUISprites.IconHeartPulse;
            iImg.color = new Color(0.941f, 0.957f, 0.973f, 0.92f);
            iImg.raycastTarget = false;

            var hpGo = new GameObject("HealthLabel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Shadow));
            hpGo.transform.SetParent(hpCard.transform, false);
            var tRt = hpGo.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 0f);
            tRt.anchorMax = new Vector2(0f, 1f);
            tRt.pivot = new Vector2(0f, 0.5f);
            tRt.anchoredPosition = new Vector2(40f, 0f);
            tRt.sizeDelta = new Vector2(86f, 0f);
            _hpText = hpGo.GetComponent<Text>();
            _hpText.font = font;
            _hpText.fontSize = 18;
            _hpText.fontStyle = FontStyle.Bold;
            _hpText.alignment = TextAnchor.MiddleLeft;
            _hpText.color = new Color(0.941f, 0.957f, 0.973f, 0.98f);
            _hpText.raycastTarget = false;
            var sh = hpGo.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.75f);
            sh.effectDistance = new Vector2(0f, -1f);

            var barBg = new GameObject("HPBarBG", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            barBg.transform.SetParent(hpCard.transform, false);
            var bRt = barBg.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 0.5f);
            bRt.anchorMax = new Vector2(1f, 0.5f);
            bRt.offsetMin = new Vector2(130f, -5f);
            bRt.offsetMax = new Vector2(-14f, 5f);
            var bgImg = barBg.GetComponent<Image>();
            bgImg.color = new Color(1f, 1f, 1f, 0.16f);
            bgImg.raycastTarget = false;

            var fillGo = new GameObject("HPBarFill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fillGo.transform.SetParent(barBg.transform, false);
            var flRt = fillGo.GetComponent<RectTransform>();
            flRt.anchorMin = Vector2.zero; flRt.anchorMax = Vector2.one;
            flRt.offsetMin = Vector2.zero; flRt.offsetMax = Vector2.zero;
            _hpFillBar = fillGo.GetComponent<Image>();
            _hpFillBar.sprite = ProceduralUISprites.RoundedPanel;
            _hpFillBar.type = Image.Type.Filled;
            _hpFillBar.fillMethod = Image.FillMethod.Horizontal;
            _hpFillBar.color = new Color(0.941f, 0.957f, 0.973f, 0.98f);
            _hpFillBar.raycastTarget = false;
        }
    }
}
