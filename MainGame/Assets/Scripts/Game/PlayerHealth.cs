using UnityEngine;
using UnityEngine.UI;

namespace TacticalFPS
{
    /// <summary>
    /// Player health, brief vignette damage flash, and KIA trigger for the mission loop.
    /// </summary>
    public class PlayerHealth : MonoBehaviour, IDamageable
    {
        [SerializeField] private float maxHealth = 100f;

        private float _health;
        private bool _isDead;
        private Image _damageFlash;
        private Text _hpText;
        private float _flashAlpha;

        public float CurrentHealth => _health;
        public bool IsDead => _isDead;

        private void Awake()
        {
            _health = maxHealth;
            BuildHealthUI();
        }

        private void Update()
        {
            if (_flashAlpha > 0f && _damageFlash != null)
            {
                _flashAlpha = Mathf.MoveTowards(_flashAlpha, 0f, 1.8f * Time.deltaTime);
                _damageFlash.color = new Color(0.75f, 0.05f, 0.05f, _flashAlpha * 0.45f);
            }
        }

        public void ApplyDamage(float damage, Vector3 hitPoint, Vector3 hitNormal, Vector3 hitDirection, HitZoneType zone, GameObject attacker)
        {
            if (_isDead) return;
            _health = Mathf.Max(0f, _health - damage);
            _flashAlpha = 1f;
            RefreshLabel();

            if (_health <= 0f)
            {
                _isDead = true;
                MissionManager.Instance?.TriggerMissionFailed();
            }
        }

        private void RefreshLabel()
        {
            if (_hpText != null)
                _hpText.text = $"HP {Mathf.CeilToInt(_health):000}";
        }

        private void BuildHealthUI()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Font.CreateDynamicFontFromOSFont("sans-serif", 20);

            var canvasGo = new GameObject("Canvas_PlayerHealth", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;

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

            var hpGo = new GameObject("HealthLabel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            hpGo.transform.SetParent(canvasGo.transform, false);
            var hRt = hpGo.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 0f);
            hRt.anchorMax = new Vector2(0f, 0f);
            hRt.anchoredPosition = new Vector2(110f, 34f);
            hRt.sizeDelta = new Vector2(180f, 40f);
            _hpText = hpGo.GetComponent<Text>();
            _hpText.font = font;
            _hpText.fontSize = 24;
            _hpText.fontStyle = FontStyle.Bold;
            _hpText.alignment = TextAnchor.MiddleLeft;
            _hpText.color = new Color(0.88f, 0.96f, 0.90f, 0.95f);
            _hpText.raycastTarget = false;
            RefreshLabel();
        }
    }
}
