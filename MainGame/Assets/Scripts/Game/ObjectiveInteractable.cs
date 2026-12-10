using UnityEngine;

namespace TacticalFPS
{
    public enum ObjectiveKind { IntelTerminal, ExtractionZone }

    /// <summary>
    /// Interactive tactical objective node (Intel Terminal hold-to-secure or Extraction Zone trigger).
    /// </summary>
    public class ObjectiveInteractable : MonoBehaviour
    {
        [SerializeField] private ObjectiveKind kind = ObjectiveKind.IntelTerminal;
        [SerializeField] private float interactRadius = 2.6f;
        [SerializeField] private float holdDuration = 2.0f;

        private Transform _player;
        private float _progress;
        private bool _completed;
        private bool _showingExfilHint;

        public ObjectiveKind Kind => kind;
        public bool IsCompleted => _completed;

        public void Configure(ObjectiveKind objectiveKind, float radius = 2.6f, float duration = 2.0f)
        {
            kind = objectiveKind;
            interactRadius = radius;
            holdDuration = duration;
        }

        private static Transform ResolvePlayerTransform()
        {
            var kin = FindFirstObjectByType<BreachlineKinemationPlayerBridge>();
            if (kin != null) return kin.transform;
            var tagged = GameObject.FindWithTag("Player");
            if (tagged != null) return tagged.transform;
            var fps = FindFirstObjectByType<FPSController>();
            return fps != null ? fps.transform : null;
        }

        private void Start()
        {
            _player = ResolvePlayerTransform();
            if (FPSInputHub.Instance != null)
                FPSInputHub.Instance.OnInteractPressed += HandleInteractPressed;
        }

        private void OnDestroy()
        {
            if (FPSInputHub.Instance != null)
                FPSInputHub.Instance.OnInteractPressed -= HandleInteractPressed;
        }

        private void HandleInteractPressed()
        {
            if (_completed || _player == null || kind != ObjectiveKind.IntelTerminal) return;
            if (Vector3.Distance(_player.position, transform.position) <= interactRadius)
                _progress = Mathf.Max(_progress, 0.45f);
        }

        private void Update()
        {
            if (_completed) return;
            if (_player == null)
            {
                _player = ResolvePlayerTransform();
                if (_player == null) return;
            }

            float dist = Vector3.Distance(_player.position, transform.position);
            bool inRange = dist <= interactRadius;

            if (kind == ObjectiveKind.IntelTerminal)
            {
                if (inRange)
                {
                    _progress += Time.deltaTime / Mathf.Max(0.25f, holdDuration);
                    int pct = Mathf.Clamp(Mathf.RoundToInt(_progress * 100f), 0, 100);
                    FPSTouchHUD.Instance?.SetInteractPrompt($"SECURING INTEL TERMINAL... {pct}%");
                    if (_progress >= 1f)
                    {
                        _completed = true;
                        FPSTouchHUD.Instance?.SetInteractPrompt(string.Empty);
                        MissionManager.Instance?.NotifyIntelSecured();
                    }
                }
                else if (_progress > 0f && _progress < 1f)
                {
                    _progress = Mathf.Max(0f, _progress - Time.deltaTime * 0.5f);
                    FPSTouchHUD.Instance?.SetInteractPrompt(string.Empty);
                }
            }
            else if (kind == ObjectiveKind.ExtractionZone)
            {
                if (MissionManager.Instance != null && MissionManager.Instance.CanExtract)
                {
                    if (inRange)
                    {
                        _completed = true;
                        FPSTouchHUD.Instance?.SetInteractPrompt(string.Empty);
                        MissionManager.Instance.TriggerMissionSuccess();
                    }
                }
                else if (inRange)
                {
                    _showingExfilHint = true;
                    FPSTouchHUD.Instance?.SetInteractPrompt("EXFIL ZONE — SECURE INTEL & CLEAR HOSTILES FIRST");
                }
                else if (_showingExfilHint)
                {
                    _showingExfilHint = false;
                    FPSTouchHUD.Instance?.SetInteractPrompt(string.Empty);
                }
            }
        }
    }
}
