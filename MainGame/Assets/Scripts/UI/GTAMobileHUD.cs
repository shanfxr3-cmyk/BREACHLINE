using UnityEngine;
using UnityEngine.UI;

namespace GTA.Mobile
{
    /// <summary>
    /// Controls the GTA-style mobile HUD: dynamic crosshair bloom, hitmarker feedback, and weapon readout.
    /// </summary>
    public class GTAMobileHUD : MonoBehaviour
    {
        [Header("Crosshair")]
        [SerializeField] private RectTransform crosshairRoot;
        [SerializeField] private Image crosshairImage;
        [SerializeField] private CanvasGroup crosshairGroup;
        [SerializeField] private float baseCrosshairSize = 36f;
        [SerializeField] private float aimCrosshairSize = 24f;
        [SerializeField] private float maxBloomSize = 68f;

        [Header("Readout")]
        [SerializeField] private Text ammoText;
        [SerializeField] private RectTransform ammoPanel;
        [SerializeField] private RectTransform[] labeledButtons;
        [SerializeField] private string[] buttonLabels = { "JUMP", "SPRINT", "AIM", "FIRE" };
        [SerializeField] private GTACharacterController characterController;
        [SerializeField] private GTAInputManager inputManager;

        private float _recoilBloom;
        private float _hitmarkerTimer;
        private float _currentSize;

        private void Awake()
        {
            _currentSize = baseCrosshairSize;
            EnsureHudLabels();
        }

        private void EnsureHudLabels()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (font == null) font = Font.CreateDynamicFontFromOSFont("sans-serif", 22);

            if (ammoText == null && ammoPanel != null)
            {
                var go = new GameObject("AmmoLabel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                go.transform.SetParent(ammoPanel, false);
                var rt = go.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(14f, 6f);
                rt.offsetMax = new Vector2(-14f, -6f);
                ammoText = go.GetComponent<Text>();
                ammoText.font = font;
                ammoText.fontSize = 24;
                ammoText.fontStyle = FontStyle.Bold;
                ammoText.alignment = TextAnchor.MiddleRight;
                ammoText.color = new Color(0.96f, 0.96f, 0.98f, 0.95f);
                ammoText.raycastTarget = false;
            }

            if (labeledButtons != null && buttonLabels != null)
            {
                int count = Mathf.Min(labeledButtons.Length, buttonLabels.Length);
                for (int i = 0; i < count; i++)
                {
                    if (labeledButtons[i] == null || labeledButtons[i].GetComponentInChildren<Text>() != null) continue;
                    var go = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                    go.transform.SetParent(labeledButtons[i], false);
                    var rt = go.GetComponent<RectTransform>();
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                    var txt = go.GetComponent<Text>();
                    txt.font = font;
                    txt.fontSize = 20;
                    txt.fontStyle = FontStyle.Bold;
                    txt.alignment = TextAnchor.MiddleCenter;
                    txt.text = buttonLabels[i];
                    txt.color = Color.white;
                    txt.raycastTarget = false;
                }
            }
        }

        private void Start()
        {
            if (inputManager == null) inputManager = GTAInputManager.Instance;
            if (characterController == null) characterController = FindFirstObjectByType<GTACharacterController>();
        }

        private void Update()
        {
            float moveFactor = characterController != null ? characterController.NormalizedSpeed : 0f;
            bool aiming = inputManager != null && (inputManager.IsAiming || inputManager.IsFiring);

            _recoilBloom = Mathf.Lerp(_recoilBloom, 0f, 10f * Time.deltaTime);
            float targetSize = (aiming ? aimCrosshairSize : baseCrosshairSize) + (moveFactor * 16f) + _recoilBloom;
            targetSize = Mathf.Clamp(targetSize, aimCrosshairSize, maxBloomSize);

            _currentSize = Mathf.Lerp(_currentSize, targetSize, 14f * Time.deltaTime);
            if (crosshairRoot != null)
                crosshairRoot.sizeDelta = new Vector2(_currentSize, _currentSize);

            if (crosshairGroup != null)
            {
                float targetAlpha = aiming ? 0.95f : 0.42f;
                crosshairGroup.alpha = Mathf.Lerp(crosshairGroup.alpha, targetAlpha, 12f * Time.deltaTime);
            }

            if (_hitmarkerTimer > 0f)
            {
                _hitmarkerTimer -= Time.deltaTime;
                if (crosshairImage != null)
                    crosshairImage.color = _hitmarkerTimer > 0f ? new Color(1f, 0.35f, 0.2f, 1f) : Color.white;
            }
        }

        public void AddRecoilBloom(float amount)
        {
            _recoilBloom = Mathf.Clamp(_recoilBloom + amount, 0f, 32f);
        }

        public void ShowHitMarker()
        {
            _hitmarkerTimer = 0.12f;
        }

        public void UpdateAmmo(int magAmmo, int reserveAmmo, bool reloading)
        {
            if (ammoText == null) return;
            ammoText.text = reloading ? "RELOADING..." : $"9MM PISTOL   {magAmmo:00} / {reserveAmmo:000}";
        }
    }
}
