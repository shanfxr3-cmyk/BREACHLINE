using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TacticalFPS
{
    public enum HapticBackendMode { None, DualMotorGamepad, LegacyPulse }

    /// <summary>
    /// Dual-motor controller haptics manager:
    /// - Left motor (low frequency): heavy recoil, landings, proximity blasts, and low-HP (&lt;30%) tactical heartbeat.
    /// - Right motor (high frequency): RPM-modulated trigger snap, suppressor clicks, ADS target lock, UI micro-rumble.
    /// Graceful pulse fallback on legacy controllers and instant motor zeroing on pause/disconnect.
    /// </summary>
    [DefaultExecutionOrder(-85)]
    public class TacticalHapticsManager : MonoBehaviour
    {
        private const string PrefIntensity = "TacticalFPS_HapticsIntensity";

        public static TacticalHapticsManager Instance { get; private set; }

        [Range(0f, 1f)]
        [SerializeField] private float globalIntensity = 0.85f;

        private float _leftBurst;
        private float _leftDecay;
        private float _rightBurst;
        private float _rightDecay;
        private float _heartbeatNormalizedLowHp;
        private float _heartbeatPhase;

        private float _lastSentLow;
        private float _lastSentHigh;
        private bool _motorsActive;
        private Gamepad _cachedGamepad;
        private bool _cachedIsStandardDual;

        public float GlobalIntensity => globalIntensity;
        public float LeftMotorLevel { get; private set; }
        public float RightMotorLevel { get; private set; }
        public HapticBackendMode ActiveBackend { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            var existing = FindFirstObjectByType<TacticalHapticsManager>();
            if (existing != null)
            {
                Instance = existing;
                return;
            }

            var go = new GameObject("TacticalHapticsManager");
            DontDestroyOnLoad(go);
            go.AddComponent<TacticalHapticsManager>();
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
            globalIntensity = PlayerPrefs.GetFloat(PrefIntensity, globalIntensity);
        }

        private void OnDisable() => StopAllMotors();
        private void OnDestroy() => StopAllMotors();
        private void OnApplicationFocus(bool hasFocus) { if (!hasFocus) StopAllMotors(); }
        private void OnApplicationPause(bool paused) { if (paused) StopAllMotors(); }

        public void SetIntensity(float value)
        {
            globalIntensity = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(PrefIntensity, globalIntensity);
            PlayerPrefs.Save();
            if (globalIntensity <= 0.01f) StopAllMotors();
        }

        public void TriggerWeaponFire(WeaponCategory category, bool suppressed, float rpm)
        {
            float scale = suppressed ? 0.52f : 1f;
            float left, right, lDecay, rDecay;

            switch (category)
            {
                case WeaponCategory.Shotgun:
                    left = 0.88f; right = 0.72f; lDecay = 5.5f; rDecay = 10f;
                    break;
                case WeaponCategory.Marksman:
                    left = 0.78f; right = 0.68f; lDecay = 6.5f; rDecay = 11f;
                    break;
                case WeaponCategory.Carbine:
                    left = 0.44f; right = 0.62f; lDecay = 9.0f; rDecay = Mathf.Clamp(rpm / 45f, 10f, 22f);
                    break;
                case WeaponCategory.SMG:
                    left = 0.24f; right = 0.54f; lDecay = 12.0f; rDecay = Mathf.Clamp(rpm / 40f, 14f, 26f);
                    break;
                default:
                    left = 0.34f; right = 0.58f; lDecay = 10.5f; rDecay = 16f;
                    break;
            }

            AddPulse(left * scale, right * scale, lDecay, rDecay);
        }

        public void TriggerSuppressorClick() => AddPulse(0.08f, 0.42f, 18f, 24f);
        public void TriggerReloadBeat() => AddPulse(0.28f, 0.36f, 9f, 14f);
        public void TriggerADSEnter(bool heavyWeapon) => AddPulse(heavyWeapon ? 0.16f : 0.08f, 0.24f, 15f, 20f);
        public void TriggerHitConfirm(bool headshot) => AddPulse(headshot ? 0.22f : 0.06f, headshot ? 0.68f : 0.34f, 14f, 20f);
        public void TriggerLandingOrExplosion(float intensity01) => AddPulse(Mathf.Clamp01(intensity01), Mathf.Clamp01(intensity01 * 0.45f), 4.5f, 8f);
        public void TriggerUIMicroClick() => AddPulse(0f, 0.18f, 20f, 30f);

        /// <summary>Drives left-motor tactical heartbeat pulse when player HP drops below 30%.</summary>
        public void SetHealthNormalized(float hpNormalized)
        {
            if (hpNormalized <= 0f || hpNormalized >= 0.30f)
            {
                _heartbeatNormalizedLowHp = 0f;
                return;
            }
            _heartbeatNormalizedLowHp = Mathf.Clamp01((0.30f - hpNormalized) / 0.30f);
        }

        private void AddPulse(float left, float right, float leftDecay, float rightDecay)
        {
            if (globalIntensity <= 0.01f) return;
            if (left > _leftBurst) { _leftBurst = left; _leftDecay = leftDecay; }
            else _leftBurst = Mathf.Clamp01(_leftBurst + left * 0.35f);

            if (right > _rightBurst) { _rightBurst = right; _rightDecay = rightDecay; }
            else _rightBurst = Mathf.Clamp01(_rightBurst + right * 0.35f);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _leftBurst = Mathf.MoveTowards(_leftBurst, 0f, Mathf.Max(4f, _leftDecay) * dt);
            _rightBurst = Mathf.MoveTowards(_rightBurst, 0f, Mathf.Max(6f, _rightDecay) * dt);

            float heartPulse = 0f;
            if (_heartbeatNormalizedLowHp > 0.01f)
            {
                float bpmHz = Mathf.Lerp(1.1f, 2.0f, _heartbeatNormalizedLowHp);
                _heartbeatPhase = (_heartbeatPhase + dt * bpmHz) % 1f;
                // Double "lub-dub" cardiac envelope
                bool lub = _heartbeatPhase < 0.12f;
                bool dub = _heartbeatPhase > 0.22f && _heartbeatPhase < 0.32f;
                if (lub) heartPulse = Mathf.Lerp(0.18f, 0.46f, _heartbeatNormalizedLowHp);
                else if (dub) heartPulse = Mathf.Lerp(0.10f, 0.28f, _heartbeatNormalizedLowHp);
            }

            float targetLow = Mathf.Clamp01(Mathf.Max(_leftBurst, heartPulse) * globalIntensity);
            float targetHigh = Mathf.Clamp01(_rightBurst * globalIntensity);

            LeftMotorLevel = targetLow;
            RightMotorLevel = targetHigh;

            Gamepad gp = Gamepad.current;
            if (gp == null)
            {
                ActiveBackend = HapticBackendMode.None;
                _motorsActive = false;
                return;
            }

            if (gp != _cachedGamepad)
            {
                _cachedGamepad = gp;
                string desc = ((gp.layout ?? string.Empty) + " " + (gp.description.interfaceName ?? string.Empty) + " " + (gp.description.product ?? string.Empty)).ToLowerInvariant();
                _cachedIsStandardDual = desc.Contains("xinput") || desc.Contains("xbox") || desc.Contains("dual") || desc.Contains("sony") || desc.Contains("switch");
                ActiveBackend = _cachedIsStandardDual ? HapticBackendMode.DualMotorGamepad : HapticBackendMode.LegacyPulse;
            }
            bool isStandardDual = _cachedIsStandardDual;

            // Legacy pulse shaping: quantize faint levels cleanly so older wrappers trigger motors crisply
            if (!isStandardDual)
            {
                if (targetLow > 0.01f && targetLow < 0.25f) targetLow = 0.25f;
                if (targetHigh > 0.01f && targetHigh < 0.25f) targetHigh = 0.25f;
            }

            if (targetLow > 0.005f || targetHigh > 0.005f)
            {
                if (Mathf.Abs(targetLow - _lastSentLow) > 0.02f || Mathf.Abs(targetHigh - _lastSentHigh) > 0.02f || !_motorsActive)
                {
                    ApplyMotorSpeeds(gp, targetLow, targetHigh);
                }
            }
            else if (_motorsActive)
            {
                ApplyMotorSpeeds(gp, 0f, 0f);
                _motorsActive = false;
            }
        }

        private void ApplyMotorSpeeds(Gamepad gp, float low, float high)
        {
            try
            {
                gp.SetMotorSpeeds(low, high);
                _lastSentLow = low;
                _lastSentHigh = high;
                _motorsActive = low > 0.005f || high > 0.005f;
            }
            catch (Exception)
            {
                ActiveBackend = HapticBackendMode.None;
                _motorsActive = false;
            }
        }

        public void StopAllMotors()
        {
            _leftBurst = 0f;
            _rightBurst = 0f;
            LeftMotorLevel = 0f;
            RightMotorLevel = 0f;
            _lastSentLow = 0f;
            _lastSentHigh = 0f;
            _motorsActive = false;

            if (Gamepad.current != null)
            {
                try { Gamepad.current.SetMotorSpeeds(0f, 0f); }
                catch (Exception) { }
            }
        }
    }
}
