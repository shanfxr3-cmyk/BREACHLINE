using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TacticalFPS
{
    /// <summary>
    /// P7 Mission Game Loop:
    /// tracks Objectives (Secure Intel + Neutralize Hostiles + Extract),
    /// renders Mission End summary (time, accuracy, headshots, best time), and persists JSON save.
    /// </summary>
    public class MissionManager : MonoBehaviour
    {
        public static MissionManager Instance { get; private set; }

        private int _totalHostiles;
        private int _eliminatedHostiles;
        private bool _intelSecured;
        private bool _missionEnded;
        private float _elapsed;

        private int _shotsFired;
        private int _shotsHit;
        private int _headshots;

        private GameObject _endScreenRoot;
        private Text _endTitleText;
        private Text _endStatsText;
        private TacticalSaveData _saveData;
        private ObjectiveInteractable[] _cachedInteractables;
        private string _lastBannerText = string.Empty;

        public bool CanExtract => _intelSecured && _eliminatedHostiles >= _totalHostiles;

        private void Awake()
        {
            Instance = this;
            _saveData = SaveSystem.Load();
            BuildEndScreenUI();
        }

        private void Start()
        {
            _cachedInteractables = FindObjectsByType<ObjectiveInteractable>(FindObjectsSortMode.None);
            _totalHostiles = TacticalAI.ActiveHostiles.Count;
            UpdateObjectiveBanner();
        }

        private float _hudWaypointTimer;

        private void Update()
        {
            if (!_missionEnded)
            {
                _elapsed += Time.deltaTime;
                _hudWaypointTimer -= Time.deltaTime;
                if (_hudWaypointTimer <= 0f)
                {
                    _hudWaypointTimer = 0.20f;
                    UpdateObjectiveBanner();
                }
            }
        }

        public void RegisterShotFired() => _shotsFired++;

        public void RegisterHit(bool headshot)
        {
            _shotsHit++;
            if (headshot) _headshots++;
        }

        public void RegisterHostileEliminated()
        {
            _eliminatedHostiles++;
            UpdateObjectiveBanner();
        }

        public void NotifyIntelSecured()
        {
            _intelSecured = true;
            UpdateObjectiveBanner();
        }

        private void UpdateObjectiveBanner()
        {
            if (_missionEnded) return;

            string intelStatus = _intelSecured ? "[DONE] Intel" : "[ ] Secure Intel";
            string threatStatus = _eliminatedHostiles >= _totalHostiles
                ? $"[DONE] Hostiles ({_eliminatedHostiles}/{_totalHostiles})"
                : $"[ ] Hostiles ({_eliminatedHostiles}/{_totalHostiles})";
            string exfilStatus = CanExtract ? "  |  EXFIL NOW" : "";
            string navHint = BuildObjectiveDirectionHint();

            string banner = $"{intelStatus}  |  {threatStatus}{exfilStatus}{navHint}";
            if (banner != _lastBannerText)
            {
                _lastBannerText = banner;
                FPSTouchHUD.Instance?.UpdateObjectiveText(banner);
            }
        }

        private string BuildObjectiveDirectionHint()
        {
            Camera cam = Camera.main;
            if (cam == null) return string.Empty;

            Vector3? targetPos = null;
            string label = "INTEL";

            ObjectiveInteractable[] interactables = _cachedInteractables;
            ObjectiveKind wantKind = CanExtract ? ObjectiveKind.ExtractionZone : ObjectiveKind.IntelTerminal;
            if ((!_intelSecured || CanExtract) && interactables != null)
            {
                label = CanExtract ? "EXFIL" : "INTEL";
                for (int i = 0; i < interactables.Length; i++)
                {
                    if (interactables[i] != null && interactables[i].Kind == wantKind && !interactables[i].IsCompleted)
                    {
                        targetPos = interactables[i].transform.position;
                        break;
                    }
                }
            }
            else if (TacticalAI.ActiveHostiles.Count > 0)
            {
                label = "HOSTILE";
                float bestSq = float.MaxValue;
                for (int i = 0; i < TacticalAI.ActiveHostiles.Count; i++)
                {
                    var h = TacticalAI.ActiveHostiles[i];
                    if (h == null) continue;
                    float sq = (h.transform.position - cam.transform.position).sqrMagnitude;
                    if (sq < bestSq) { bestSq = sq; targetPos = h.transform.position; }
                }
            }

            if (!targetPos.HasValue) return string.Empty;

            Vector3 delta = targetPos.Value - cam.transform.position;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist < 1f) return $"  |  {label} HERE";

            Vector3 fwd = cam.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            float angle = Vector3.SignedAngle(fwd.normalized, delta / dist, Vector3.up);
            string arrow = Mathf.Abs(angle) <= 32f ? "^ AHEAD"
                         : (Mathf.Abs(angle) >= 135f ? "v BEHIND"
                         : (angle > 0f ? "> RIGHT" : "< LEFT"));
            return $"  |  {label} {Mathf.RoundToInt(dist)}m {arrow}";
        }

        public void TriggerMissionSuccess()
        {
            if (_missionEnded) return;
            _missionEnded = true;

            _saveData.missionsCompleted++;
            _saveData.totalEliminations += _eliminatedHostiles;
            _saveData.totalHeadshots += _headshots;
            if (_saveData.bestClearTimeSeconds <= 0f || _elapsed < _saveData.bestClearTimeSeconds)
                _saveData.bestClearTimeSeconds = _elapsed;
            SaveSystem.Save(_saveData);

            ShowEndScreen("OPERATION COMPLETE", new Color(0.28f, 0.92f, 0.48f, 1f));
        }

        public void TriggerMissionFailed()
        {
            if (_missionEnded) return;
            _missionEnded = true;
            ShowEndScreen("OPERATOR KIA", new Color(0.95f, 0.25f, 0.22f, 1f));
        }

        private void ShowEndScreen(string title, Color titleColor)
        {
            if (_endScreenRoot == null) return;
            _endScreenRoot.SetActive(true);
            FPSInputHub.Instance?.SetCursorUnlockedForUI(true);
            if (_endTitleText != null)
            {
                _endTitleText.text = title;
                _endTitleText.color = titleColor;
            }

            float acc = _shotsFired > 0 ? (_shotsHit * 100f / _shotsFired) : 0f;
            if (_endStatsText != null)
            {
                _endStatsText.text =
                    $"Time: {_elapsed:F1}s  (Best: {_saveData.bestClearTimeSeconds:F1}s)\n" +
                    $"Eliminations: {_eliminatedHostiles}/{_totalHostiles}   Headshots: {_headshots}\n" +
                    $"Accuracy: {acc:F0}% ({_shotsHit}/{_shotsFired})\n" +
                    $"Total Cleared Ops: {_saveData.missionsCompleted}";
            }
        }

        private void BuildEndScreenUI()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Font.CreateDynamicFontFromOSFont("sans-serif", 22);

            var canvasGo = new GameObject("Canvas_MissionEnd", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _endScreenRoot = new GameObject("EndPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            _endScreenRoot.transform.SetParent(canvasGo.transform, false);
            var pRt = _endScreenRoot.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.5f, 0.5f);
            pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = new Vector2(760f, 440f);
            var panelImg = _endScreenRoot.GetComponent<Image>();
            panelImg.sprite = ProceduralUISprites.RoundedPanel;
            panelImg.type = Image.Type.Sliced;
            panelImg.color = new Color(0.05f, 0.08f, 0.12f, 0.84f);

            _endTitleText = CreateText(_endScreenRoot.transform, "Title", font, 40, TextAnchor.MiddleCenter, Color.white);
            var tRt = _endTitleText.rectTransform;
            tRt.anchorMin = new Vector2(0f, 0.72f);
            tRt.anchorMax = new Vector2(1f, 0.95f);
            tRt.offsetMin = Vector2.zero;
            tRt.offsetMax = Vector2.zero;

            _endStatsText = CreateText(_endScreenRoot.transform, "Stats", font, 24, TextAnchor.MiddleCenter, new Color(0.9f, 0.94f, 0.98f, 1f));
            var sRt = _endStatsText.rectTransform;
            sRt.anchorMin = new Vector2(0.06f, 0.28f);
            sRt.anchorMax = new Vector2(0.94f, 0.72f);
            sRt.offsetMin = Vector2.zero;
            sRt.offsetMax = Vector2.zero;

            CreateButton(_endScreenRoot.transform, "Btn_Retry", font, "RETRY OP", new Vector2(-150f, -155f), () =>
            {
                Time.timeScale = 1f;
                FPSInputHub.Instance?.SetCursorUnlockedForUI(false);
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            });

            CreateButton(_endScreenRoot.transform, "Btn_MainMenu", font, "MAIN MENU", new Vector2(150f, -155f), () =>
            {
                Time.timeScale = 1f;
                FPSInputHub.Instance?.SetCursorUnlockedForUI(true);
                SceneManager.LoadScene("MainMenu");
            });

            _endScreenRoot.SetActive(false);
        }

        private static Text CreateText(Transform parent, string name, Font font, int size, TextAnchor anchor, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.alignment = anchor;
            t.color = color;
            return t;
        }

        private static void CreateButton(Transform parent, string name, Font font, string label, Vector2 pos, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(240f, 64f);
            var btnImg = go.GetComponent<Image>();
            btnImg.sprite = ProceduralUISprites.RoundedPill;
            btnImg.type = Image.Type.Sliced;
            btnImg.color = new Color(0.14f, 0.24f, 0.36f, 0.85f);
            go.GetComponent<Button>().onClick.AddListener(onClick);

            var txt = CreateText(go.transform, "Label", font, 22, TextAnchor.MiddleCenter, Color.white);
            txt.text = label;
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;
        }
    }
}
