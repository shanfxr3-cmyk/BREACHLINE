using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using GTA.Mobile;

namespace TacticalFPS
{
    public enum MenuPage
    {
        Home = 0,
        Campaign = 1,
        Armory = 2,
        Options = 3
    }

    /// <summary>
    /// AAA 3D Main Menu controller:
    /// - Drives live 3D safehouse operator diorama (Nathan Kane // AEGIS-1) & smooth camera stage transitions
    /// - Multi-tab Campaign Dossier Hub (Act I playable pilot + Acts II-V roadmap + Blackbook Ops + Difficulty)
    /// - Interactive 3D Armory Inspector (spin 3D weapon models, inspect ballistics, set primary weapon)
    /// - Shared 5-section TacticalOptionsUI + Encrypted Briefing Loader into TacticalCQB
    /// </summary>
    public class AAA3DMainMenu : MonoBehaviour
    {
        [Header("3D Stage References")]
        [SerializeField] private Camera menuCamera;
        [SerializeField] private Transform heroOperatorRoot;
        [SerializeField] private Animator heroAnimator;
        [SerializeField] private Transform weaponPivot;
        [SerializeField] private WeaponConfig[] arsenal;
        [SerializeField] private GameObject[] kinemationWeaponPrefabs;
        [SerializeField] private Material defaultWeaponMaterial;

        [Header("Camera Framing Anchors")]
        [SerializeField] private Vector3 homeCamPos = new Vector3(-1.65f, 1.48f, -2.55f);
        [SerializeField] private Vector3 homeCamLook = new Vector3(-0.15f, 1.18f, 0.35f);
        [SerializeField] private Vector3 campaignCamPos = new Vector3(1.10f, 1.72f, -1.25f);
        [SerializeField] private Vector3 campaignCamLook = new Vector3(1.35f, 0.88f, 0.85f);
        [SerializeField] private Vector3 armoryCamPos = new Vector3(4.40f, 1.46f, -0.82f);
        [SerializeField] private Vector3 armoryCamLook = new Vector3(4.40f, 1.22f, 0.90f);
        [SerializeField] private Vector3 optionsCamPos = new Vector3(-2.20f, 1.58f, -3.20f);
        [SerializeField] private Vector3 optionsCamLook = new Vector3(-0.20f, 1.25f, 0.50f);

        private MenuPage _page = MenuPage.Home;
        private Font _font;
        private TacticalAudioManager _audio;
        private TacticalOptionsUI _optionsUI;

        private GameObject _homePanel;
        private GameObject _campaignPanel;
        private GameObject _armoryPanel;
        private GameObject _loadingOverlay;
        private Text _loadingStatusText;
        private Image _loadingBarFill;
        private Text _topInputBadge;
        private Text _homeLoadoutSummary;

        // Top nav button visuals
        private readonly Dictionary<MenuPage, Image> _navImages = new Dictionary<MenuPage, Image>();

        // Armory runtime
        private int _inspectIndex = 2;
        private float _armoryYaw = 28f;
        private bool _previewSuppressed;
        private Text _armoryNameText;
        private Text _armoryMetaText;
        private Text _armoryEquippedBadge;
        private Image _barDamage, _barRpm, _barPen, _barMag;
        private Text _valDamage, _valRpm, _valPen, _valMag;
        private int _selectedEpisode = 0;
        private Text _dossierTitle, _dossierAct, _dossierSummary, _deployBtnText, _diffLabel;
        private Button _deployBtn;
        private bool _isLoadingScene;

        private static readonly Color AccentCyan = new Color(0.32f, 0.88f, 0.94f, 1f);
        private static readonly Color AccentAmber = new Color(0.96f, 0.72f, 0.24f, 1f);
        private static readonly Color AccentCrimson = new Color(0.92f, 0.24f, 0.22f, 1f);
        private static readonly Color PanelGlass = new Color(0.04f, 0.06f, 0.10f, 0.68f);
        private static readonly Color PanelRim = new Color(0.78f, 0.90f, 0.98f, 0.26f);

        private void Awake()
        {
            Time.timeScale = 1f;
            if (FPSInputHub.Instance != null)
                FPSInputHub.Instance.SetCursorUnlockedForUI(true);
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void Start()
        {
            if (menuCamera == null) menuCamera = Camera.main;
            _audio = FindFirstObjectByType<TacticalAudioManager>();
            EnsureArsenal();
            SetupHeroOperator();
            BuildMenuUI();

            _inspectIndex = GameSettingsManager.Instance != null
                ? Mathf.Clamp(GameSettingsManager.Instance.SelectedWeaponIndex, 0, Mathf.Max(0, arsenal.Length - 1))
                : 0;
            SpawnArmoryWeapon(_inspectIndex);
            SetPage(MenuPage.Home);

            if (FPSInputHub.Instance != null)
            {
                FPSInputHub.Instance.SetCursorUnlockedForUI(true);
                FPSInputHub.Instance.OnHardwareTopologyChanged += RefreshInputBadge;
                FPSInputHub.Instance.OnInputModeChanged += HandleInputModeChanged;
                FPSInputHub.Instance.OnPausePressed += HandleBackAction;
            }
            RefreshInputBadge();
            GameSettingsManager.Instance?.ApplyAll(false);
        }

        private void OnDestroy()
        {
            if (FPSInputHub.Instance != null)
            {
                FPSInputHub.Instance.OnHardwareTopologyChanged -= RefreshInputBadge;
                FPSInputHub.Instance.OnInputModeChanged -= HandleInputModeChanged;
                FPSInputHub.Instance.OnPausePressed -= HandleBackAction;
            }
        }

        private void HandleInputModeChanged(ActiveInputMode _) => RefreshInputBadge();

        private void HandleBackAction()
        {
            if (_isLoadingScene) return;
            if (_optionsUI != null && _optionsUI.IsOpen)
            {
                _optionsUI.Hide();
                SetPage(MenuPage.Home);
                return;
            }
            if (_page != MenuPage.Home)
                SetPage(MenuPage.Home);
        }

        private void EnsureArsenal()
        {
            if (arsenal != null && arsenal.Length > 0) return;
            arsenal = Resources.LoadAll<WeaponConfig>("Weapons");
        }

        private void SetupHeroOperator()
        {
            if (heroAnimator != null)
            {
                heroAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                heroAnimator.SetBool("OnGround", true);
                heroAnimator.SetBool("Carrying", true);
                heroAnimator.SetFloat("Forward", 0f);
            }

            if (heroOperatorRoot != null)
            {
                foreach (var r in heroOperatorRoot.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name == "AI_CarbineProp" || (r.transform.parent != null && r.transform.parent.name == "AI_CarbineProp"))
                        continue;
                    if (FPSController.IsJunkCharacterRenderer(r))
                        r.enabled = false;
                }
            }
        }

        private void Update()
        {
            UpdateCameraFraming();
            UpdateHeroSubtleBreath();

            if (_page == MenuPage.Armory && weaponPivot != null)
            {
                _armoryYaw += 18f * Time.deltaTime;
                weaponPivot.localRotation = Quaternion.Euler(8f, _armoryYaw, -4f);
            }
        }

        private void UpdateCameraFraming()
        {
            if (menuCamera == null) return;
            Vector3 targetPos = homeCamPos;
            Vector3 targetLook = homeCamLook;

            switch (_page)
            {
                case MenuPage.Campaign:
                    targetPos = campaignCamPos;
                    targetLook = campaignCamLook;
                    break;
                case MenuPage.Armory:
                    targetPos = armoryCamPos;
                    targetLook = armoryCamLook;
                    break;
                case MenuPage.Options:
                    targetPos = optionsCamPos;
                    targetLook = optionsCamLook;
                    break;
            }

            // Subtle breathing parallax on Menu Camera
            float t = Time.time * 0.45f;
            Vector3 drift = new Vector3(Mathf.Sin(t) * 0.035f, Mathf.Cos(t * 0.8f) * 0.020f, 0f);
            menuCamera.transform.position = Vector3.Lerp(menuCamera.transform.position, targetPos + drift, 5.5f * Time.deltaTime);
            Quaternion targetRot = Quaternion.LookRotation((targetLook - menuCamera.transform.position).normalized, Vector3.up);
            menuCamera.transform.rotation = Quaternion.Slerp(menuCamera.transform.rotation, targetRot, 6.2f * Time.deltaTime);
        }

        private void UpdateHeroSubtleBreath()
        {
            if (heroOperatorRoot == null) return;
            float idleSway = Mathf.Sin(Time.time * 1.15f) * 0.8f;
            heroOperatorRoot.localRotation = Quaternion.Euler(0f, 158f + idleSway, 0f);
        }

        private void PlayClick(float pitch = 1f)
        {
            _audio?.PlayUIClick(pitch);
            TacticalHapticsManager.Instance?.TriggerUIMicroClick();
        }

        public void SetPage(MenuPage page)
        {
            _page = page;
            if (_homePanel != null) _homePanel.SetActive(page == MenuPage.Home);
            if (_campaignPanel != null) _campaignPanel.SetActive(page == MenuPage.Campaign);
            if (_armoryPanel != null) _armoryPanel.SetActive(page == MenuPage.Armory);

            if (page == MenuPage.Options)
                _optionsUI?.Show(SettingsCategory.Display);
            else if (_optionsUI != null && _optionsUI.IsOpen)
                _optionsUI.Hide();

            foreach (var kv in _navImages)
                kv.Value.color = kv.Key == page ? new Color(0.14f, 0.28f, 0.36f, 0.86f) : new Color(0.05f, 0.08f, 0.13f, 0.54f);

            if (page == MenuPage.Home) RefreshHomeLoadoutLabel();
            if (page == MenuPage.Campaign) RefreshDossierView();
            if (page == MenuPage.Armory) RefreshArmoryStats();
        }

        private void BuildMenuUI()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("sans-serif", 20);

            var canvasGo = new GameObject("MainMenuCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Subtle Left Atmospheric Vignette Scrim (keeps left menu column readable against 3D stage)
            var leftScrim = new GameObject("LeftGradient", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            leftScrim.transform.SetParent(canvasGo.transform, false);
            var lsRt = leftScrim.GetComponent<RectTransform>();
            lsRt.anchorMin = new Vector2(0f, 0f); lsRt.anchorMax = new Vector2(0.45f, 1f);
            lsRt.offsetMin = Vector2.zero; lsRt.offsetMax = Vector2.zero;
            var lsImg = leftScrim.GetComponent<Image>();
            lsImg.color = new Color(0.02f, 0.03f, 0.05f, 0.56f);
            lsImg.raycastTarget = false;

            BuildTopNavigationBar(canvasGo.transform);
            BuildHomePanel(canvasGo.transform);
            BuildCampaignPanel(canvasGo.transform);
            BuildArmoryPanel(canvasGo.transform);
            BuildLoadingOverlay(canvasGo.transform);

            _optionsUI = TacticalOptionsUI.Create(canvasGo.transform, onClose: () => SetPage(MenuPage.Home));
        }

        private void BuildTopNavigationBar(Transform parent)
        {
            var bar = MakeGlass(parent, "TopNavBar",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -18f), new Vector2(-72f, 64f), PanelGlass, PanelRim, pill: false);

            var brand = MakeText(bar.transform, "Brand", 24, TextAnchor.MiddleLeft, Color.white);
            brand.text = "BREACHLINE  <color=#5CE1E6>//  AEGIS-1</color>";
            brand.supportRichText = true;
            var bRt = brand.rectTransform;
            bRt.anchorMin = new Vector2(0f, 0f); bRt.anchorMax = new Vector2(0.36f, 1f);
            bRt.offsetMin = new Vector2(24f, 0f); bRt.offsetMax = Vector2.zero;

            var navItems = new[]
            {
                (MenuPage.Home, "HOME", -240f),
                (MenuPage.Campaign, "CAMPAIGN", -80f),
                (MenuPage.Armory, "ARMORY", 80f),
                (MenuPage.Options, "OPTIONS", 240f)
            };

            for (int i = 0; i < navItems.Length; i++)
            {
                var (pg, lbl, xPos) = navItems[i];
                var tab = MakeGlass(bar.transform, $"Nav_{pg}",
                    new Vector2(0.52f, 0.5f), new Vector2(0.52f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(xPos, 0f), new Vector2(148f, 40f), PanelGlass, PanelRim, pill: true);
                var img = tab.GetComponent<Image>();
                _navImages[pg] = img;
                var txt = MakeText(tab.transform, "Lbl", 14, TextAnchor.MiddleCenter, Color.white);
                txt.text = lbl;
                Stretch(txt.rectTransform, 0f, 0f);
                tab.AddComponent<Button>().onClick.AddListener(() => { PlayClick(1.05f); SetPage(pg); });
            }

            _topInputBadge = MakeText(bar.transform, "InputBadge", 13, TextAnchor.MiddleRight, AccentCyan);
            var ibRt = _topInputBadge.rectTransform;
            ibRt.anchorMin = new Vector2(0.75f, 0f); ibRt.anchorMax = new Vector2(1f, 1f);
            ibRt.offsetMin = Vector2.zero; ibRt.offsetMax = new Vector2(-22f, 0f);
        }

        private void BuildHomePanel(Transform parent)
        {
            _homePanel = new GameObject("HomePanel", typeof(RectTransform));
            _homePanel.transform.SetParent(parent, false);
            Stretch(_homePanel.GetComponent<RectTransform>(), 0f, 0f);

            // Hero Title Block
            var heroTag = MakeText(_homePanel.transform, "HeroTag", 14, TextAnchor.UpperLeft, AccentAmber);
            heroTag.text = "CLASSIFIED FRANCHISE OPERATION  •  ACT I PILOT READY";
            SetLeftRect(heroTag.rectTransform, 54f, -134f, 640f, 26f);

            var mainTitle = MakeText(_homePanel.transform, "MainTitle", 62, TextAnchor.UpperLeft, Color.white);
            mainTitle.text = "THE ARCHITECT\nPROTOCOL";
            SetLeftRect(mainTitle.rectTransform, 52f, -162f, 680f, 150f);

            var opCard = MakeGlass(_homePanel.transform, "OperatorCard",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(54f, -330f), new Vector2(460f, 88f), PanelGlass, new Color(0.96f, 0.72f, 0.24f, 0.42f), pill: false);

            var opName = MakeText(opCard.transform, "OpName", 17, TextAnchor.UpperLeft, Color.white);
            opName.text = "OPERATIVE: NATHAN KANE (AEGIS-1)";
            opName.rectTransform.anchorMin = new Vector2(0f, 0.48f); opName.rectTransform.anchorMax = new Vector2(1f, 1f);
            opName.rectTransform.offsetMin = new Vector2(18f, 0f); opName.rectTransform.offsetMax = new Vector2(-14f, -10f);

            _homeLoadoutSummary = MakeText(opCard.transform, "LoadoutSub", 14, TextAnchor.UpperLeft, AccentCyan);
            _homeLoadoutSummary.rectTransform.anchorMin = new Vector2(0f, 0f); _homeLoadoutSummary.rectTransform.anchorMax = new Vector2(1f, 0.50f);
            _homeLoadoutSummary.rectTransform.offsetMin = new Vector2(18f, 8f); _homeLoadoutSummary.rectTransform.offsetMax = new Vector2(-14f, 0f);

            // Main Menu Vertical GTA-Style Action Stack
            CreateActionButton(_homePanel.transform, "Btn_QuickDeploy", "DEPLOY // OP-07: BLIND SPOT", "Enter Killhouse CQB Arena",
                new Vector2(54f, -445f), new Vector2(460f, 76f), new Color(0.10f, 0.34f, 0.40f, 0.90f), AccentCyan,
                () => { PlayClick(1.15f); BeginMissionDeploy("OP-07: BLIND SPOT"); });

            CreateActionButton(_homePanel.transform, "Btn_StoryHub", "STORY CAMPAIGN DOSSIERS", "5 Acts • Nathan Kane vs. The Architect",
                new Vector2(54f, -536f), new Vector2(460f, 68f), PanelGlass, PanelRim,
                () => { PlayClick(1.04f); SetPage(MenuPage.Campaign); });

            CreateActionButton(_homePanel.transform, "Btn_Armory", "WEAPONS ARMORY (3D)", "Inspect 5 Weapons & Choose Primary",
                new Vector2(54f, -618f), new Vector2(460f, 68f), PanelGlass, PanelRim,
                () => { PlayClick(1.04f); SetPage(MenuPage.Armory); });

            CreateActionButton(_homePanel.transform, "Btn_Options", "OPTIONS & SETTINGS", "Display, Graphics, Controls, Audio, Accessibility",
                new Vector2(54f, -700f), new Vector2(460f, 68f), PanelGlass, PanelRim,
                () => { PlayClick(1.04f); SetPage(MenuPage.Options); });

            // Bottom-Right System Footer
            var footer = MakeText(_homePanel.transform, "VerFooter", 13, TextAnchor.LowerRight, new Color(0.75f, 0.84f, 0.92f, 0.78f));
            footer.text = $"UNITY {Application.unityVersion}  •  URP TACTICAL ENGINE READY";
            var fRt = footer.rectTransform;
            fRt.anchorMin = new Vector2(1f, 0f); fRt.anchorMax = new Vector2(1f, 0f);
            fRt.pivot = new Vector2(1f, 0f);
            fRt.anchoredPosition = new Vector2(-42f, 22f); fRt.sizeDelta = new Vector2(540f, 28f);
        }

        private void BuildCampaignPanel(Transform parent)
        {
            _campaignPanel = new GameObject("CampaignPanel", typeof(RectTransform));
            _campaignPanel.transform.SetParent(parent, false);
            Stretch(_campaignPanel.GetComponent<RectTransform>(), 0f, 0f);

            var card = MakeGlass(_campaignPanel.transform, "CampaignDossier",
                new Vector2(0.04f, 0.08f), new Vector2(0.56f, 0.88f), Vector2.zero,
                Vector2.zero, Vector2.zero, new Color(0.04f, 0.06f, 0.10f, 0.84f), PanelRim, pill: false);
            var cRt = card.GetComponent<RectTransform>();
            cRt.offsetMin = Vector2.zero; cRt.offsetMax = Vector2.zero;

            var hdr = MakeText(card.transform, "Hdr", 24, TextAnchor.UpperLeft, Color.white);
            hdr.text = "OPERATION CAMPAIGN // 5-ACT THRILLER";
            hdr.rectTransform.anchorMin = new Vector2(0f, 1f); hdr.rectTransform.anchorMax = new Vector2(1f, 1f);
            hdr.rectTransform.pivot = new Vector2(0f, 1f);
            hdr.rectTransform.anchoredPosition = new Vector2(24f, -18f); hdr.rectTransform.sizeDelta = new Vector2(-48f, 36f);

            // Episode / Act Selector Row
            var episodes = new[]
            {
                ("ACT I\nOP-07", true),
                ("ACT II\nOP-10", false),
                ("ACT III\nOP-13", false),
                ("ACT IV\nOP-16", false),
                ("ACT V\nOP-21", false)
            };
            float btnW = 1f / episodes.Length;
            for (int i = 0; i < episodes.Length; i++)
            {
                int idx = i;
                var (lbl, unlocked) = episodes[i];
                var epBtn = MakeGlass(card.transform, $"Ep_{i}",
                    new Vector2(i * btnW, 0.72f), new Vector2((i + 1) * btnW, 0.86f), Vector2.zero,
                    Vector2.zero, Vector2.zero,
                    unlocked ? new Color(0.10f, 0.28f, 0.34f, 0.86f) : new Color(0.07f, 0.09f, 0.12f, 0.65f),
                    unlocked ? AccentCyan : new Color(0.4f, 0.45f, 0.5f, 0.3f), pill: false);
                var eRt = epBtn.GetComponent<RectTransform>();
                eRt.offsetMin = new Vector2(i == 0 ? 22f : 6f, 0f);
                eRt.offsetMax = new Vector2(i == episodes.Length - 1 ? -22f : -6f, 0f);
                var t = MakeText(epBtn.transform, "T", 13, TextAnchor.MiddleCenter, unlocked ? Color.white : new Color(0.6f, 0.65f, 0.7f, 0.75f));
                t.text = unlocked ? lbl : $"{lbl}\n[LOCKED]";
                Stretch(t.rectTransform, 4f, 4f);
                epBtn.AddComponent<Button>().onClick.AddListener(() => { PlayClick(); _selectedEpisode = idx; RefreshDossierView(); });
            }

            _dossierAct = MakeText(card.transform, "DosAct", 14, TextAnchor.UpperLeft, AccentAmber);
            _dossierAct.rectTransform.anchorMin = new Vector2(0f, 0.60f); _dossierAct.rectTransform.anchorMax = new Vector2(1f, 0.69f);
            _dossierAct.rectTransform.offsetMin = new Vector2(24f, 0f); _dossierAct.rectTransform.offsetMax = new Vector2(-24f, 0f);

            _dossierTitle = MakeText(card.transform, "DosTitle", 30, TextAnchor.UpperLeft, Color.white);
            _dossierTitle.rectTransform.anchorMin = new Vector2(0f, 0.50f); _dossierTitle.rectTransform.anchorMax = new Vector2(1f, 0.61f);
            _dossierTitle.rectTransform.offsetMin = new Vector2(24f, 0f); _dossierTitle.rectTransform.offsetMax = new Vector2(-24f, 0f);

            _dossierSummary = MakeText(card.transform, "DosSum", 16, TextAnchor.UpperLeft, new Color(0.84f, 0.90f, 0.96f, 0.92f));
            _dossierSummary.fontStyle = FontStyle.Normal;
            _dossierSummary.rectTransform.anchorMin = new Vector2(0f, 0.24f); _dossierSummary.rectTransform.anchorMax = new Vector2(1f, 0.50f);
            _dossierSummary.rectTransform.offsetMin = new Vector2(24f, 0f); _dossierSummary.rectTransform.offsetMax = new Vector2(-24f, 0f);

            // Difficulty cycler
            var diffPill = MakeGlass(card.transform, "Btn_Diff",
                new Vector2(0f, 0f), new Vector2(0.48f, 0.16f), Vector2.zero,
                Vector2.zero, Vector2.zero, PanelGlass, AccentAmber, pill: true);
            diffPill.GetComponent<RectTransform>().offsetMin = new Vector2(24f, 22f);
            diffPill.GetComponent<RectTransform>().offsetMax = new Vector2(-8f, -12f);
            _diffLabel = MakeText(diffPill.transform, "Lbl", 15, TextAnchor.MiddleCenter, AccentAmber);
            Stretch(_diffLabel.rectTransform, 8f, 0f);
            diffPill.AddComponent<Button>().onClick.AddListener(() =>
            {
                PlayClick(1.04f);
                if (GameSettingsManager.Instance != null)
                {
                    GameSettingsManager.Instance.DifficultyIndex = (GameSettingsManager.Instance.DifficultyIndex + 1) % 3;
                    GameSettingsManager.Instance.SavePrefs();
                }
                RefreshDossierView();
            });

            // Deploy button
            var depGo = MakeGlass(card.transform, "Btn_DeployOp",
                new Vector2(0.50f, 0f), new Vector2(1f, 0.16f), Vector2.zero,
                Vector2.zero, Vector2.zero, new Color(0.10f, 0.36f, 0.42f, 0.92f), AccentCyan, pill: true);
            depGo.GetComponent<RectTransform>().offsetMin = new Vector2(8f, 22f);
            depGo.GetComponent<RectTransform>().offsetMax = new Vector2(-24f, -12f);
            _deployBtnText = MakeText(depGo.transform, "Lbl", 18, TextAnchor.MiddleCenter, Color.white);
            Stretch(_deployBtnText.rectTransform, 8f, 0f);
            _deployBtn = depGo.AddComponent<Button>();
            _deployBtn.onClick.AddListener(() =>
            {
                if (_selectedEpisode == 0)
                {
                    PlayClick(1.16f);
                    BeginMissionDeploy("OP-07: BLIND SPOT");
                }
            });
        }

        private void BuildArmoryPanel(Transform parent)
        {
            _armoryPanel = new GameObject("ArmoryPanel", typeof(RectTransform));
            _armoryPanel.transform.SetParent(parent, false);
            Stretch(_armoryPanel.GetComponent<RectTransform>(), 0f, 0f);

            // Drag zone on right 55% to manually rotate 3D weapon cleanly
            var dragZone = new GameObject("WeaponDragZone", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(ArmoryDragHandler));
            dragZone.transform.SetParent(_armoryPanel.transform, false);
            var dzRt = dragZone.GetComponent<RectTransform>();
            dzRt.anchorMin = new Vector2(0.45f, 0.12f); dzRt.anchorMax = new Vector2(0.98f, 0.88f);
            dzRt.offsetMin = Vector2.zero; dzRt.offsetMax = Vector2.zero;
            dragZone.GetComponent<Image>().color = Color.clear;
            dragZone.GetComponent<ArmoryDragHandler>().Init(deltaX => _armoryYaw -= deltaX * 0.45f);

            var card = MakeGlass(_armoryPanel.transform, "ArmoryCard",
                new Vector2(0.04f, 0.10f), new Vector2(0.44f, 0.87f), Vector2.zero,
                Vector2.zero, Vector2.zero, new Color(0.04f, 0.06f, 0.10f, 0.84f), PanelRim, pill: false);
            card.GetComponent<RectTransform>().offsetMin = Vector2.zero;
            card.GetComponent<RectTransform>().offsetMax = Vector2.zero;

            var hdr = MakeText(card.transform, "Hdr", 13, TextAnchor.UpperLeft, AccentAmber);
            hdr.text = "AEGIS-1 ARMORY  //  DRAG RIGHT TO ROTATE 3D MODEL";
            hdr.rectTransform.anchorMin = new Vector2(0f, 0.90f); hdr.rectTransform.anchorMax = new Vector2(1f, 1f);
            hdr.rectTransform.offsetMin = new Vector2(22f, 0f); hdr.rectTransform.offsetMax = new Vector2(-22f, -14f);

            _armoryNameText = MakeText(card.transform, "WepName", 34, TextAnchor.UpperLeft, Color.white);
            _armoryNameText.rectTransform.anchorMin = new Vector2(0f, 0.78f); _armoryNameText.rectTransform.anchorMax = new Vector2(1f, 0.90f);
            _armoryNameText.rectTransform.offsetMin = new Vector2(22f, 0f); _armoryNameText.rectTransform.offsetMax = new Vector2(-22f, 0f);

            _armoryMetaText = MakeText(card.transform, "WepMeta", 14, TextAnchor.UpperLeft, AccentCyan);
            _armoryMetaText.rectTransform.anchorMin = new Vector2(0f, 0.71f); _armoryMetaText.rectTransform.anchorMax = new Vector2(1f, 0.79f);
            _armoryMetaText.rectTransform.offsetMin = new Vector2(22f, 0f); _armoryMetaText.rectTransform.offsetMax = new Vector2(-22f, 0f);

            // Prev / Next weapon buttons
            var prevW = MakeGlass(card.transform, "Btn_PrevWep", new Vector2(0.04f, 0.59f), new Vector2(0.48f, 0.69f), Vector2.zero, Vector2.zero, Vector2.zero, PanelGlass, PanelRim, pill: true);
            Stretch(MakeText(prevW.transform, "T", 15, TextAnchor.MiddleCenter, Color.white).rectTransform, 0f, 0f);
            prevW.GetComponentInChildren<Text>().text = "< PREV WEAPON";
            prevW.AddComponent<Button>().onClick.AddListener(() => { PlayClick(0.95f); CycleArmoryWeapon(-1); });

            var nextW = MakeGlass(card.transform, "Btn_NextWep", new Vector2(0.52f, 0.59f), new Vector2(0.96f, 0.69f), Vector2.zero, Vector2.zero, Vector2.zero, PanelGlass, PanelRim, pill: true);
            Stretch(MakeText(nextW.transform, "T", 15, TextAnchor.MiddleCenter, Color.white).rectTransform, 0f, 0f);
            nextW.GetComponentInChildren<Text>().text = "NEXT WEAPON >";
            nextW.AddComponent<Button>().onClick.AddListener(() => { PlayClick(1.06f); CycleArmoryWeapon(1); });

            // 4 Stat Bars
            (_barDamage, _valDamage) = MakeStatBar(card.transform, "DAMAGE", 0.49f);
            (_barRpm, _valRpm) = MakeStatBar(card.transform, "FIRE RATE", 0.40f);
            (_barPen, _valPen) = MakeStatBar(card.transform, "PENETRATION", 0.31f);
            (_barMag, _valMag) = MakeStatBar(card.transform, "CAPACITY", 0.22f);

            // Bottom buttons: Toggle Suppressor + Set As Primary
            var suppBtn = MakeGlass(card.transform, "Btn_PreviewSupp", new Vector2(0.04f, 0.04f), new Vector2(0.46f, 0.16f), Vector2.zero, Vector2.zero, Vector2.zero, PanelGlass, PanelRim, pill: true);
            Stretch(MakeText(suppBtn.transform, "T", 14, TextAnchor.MiddleCenter, AccentCyan).rectTransform, 0f, 0f);
            suppBtn.GetComponentInChildren<Text>().text = "SUPPRESSOR";
            suppBtn.AddComponent<Button>().onClick.AddListener(() =>
            {
                PlayClick(1.12f);
                _previewSuppressed = !_previewSuppressed;
            });

            var eqBtn = MakeGlass(card.transform, "Btn_EquipPrimary", new Vector2(0.50f, 0.04f), new Vector2(0.96f, 0.16f), Vector2.zero, Vector2.zero, Vector2.zero,
                new Color(0.10f, 0.34f, 0.40f, 0.90f), AccentCyan, pill: true);
            _armoryEquippedBadge = MakeText(eqBtn.transform, "T", 14, TextAnchor.MiddleCenter, Color.white);
            Stretch(_armoryEquippedBadge.rectTransform, 4f, 0f);
            eqBtn.AddComponent<Button>().onClick.AddListener(() =>
            {
                PlayClick(1.18f);
                if (GameSettingsManager.Instance != null)
                {
                    GameSettingsManager.Instance.SelectedWeaponIndex = _inspectIndex;
                    GameSettingsManager.Instance.SavePrefs();
                }
                RefreshArmoryStats();
            });
        }

        private (Image fill, Text val) MakeStatBar(Transform parent, string label, float yMin)
        {
            var lbl = MakeText(parent, $"Stat_{label}", 13, TextAnchor.MiddleLeft, new Color(0.78f, 0.86f, 0.92f, 0.90f));
            lbl.text = label;
            lbl.rectTransform.anchorMin = new Vector2(0.05f, yMin); lbl.rectTransform.anchorMax = new Vector2(0.38f, yMin + 0.07f);
            lbl.rectTransform.offsetMin = Vector2.zero; lbl.rectTransform.offsetMax = Vector2.zero;

            var bg = MakeGlass(parent, $"Bar_{label}", new Vector2(0.38f, yMin + 0.02f), new Vector2(0.82f, yMin + 0.05f),
                Vector2.zero, Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.12f), new Color(1f, 1f, 1f, 0.12f), pill: true);
            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fillGo.transform.SetParent(bg.transform, false);
            var fRt = fillGo.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero; fRt.offsetMax = Vector2.zero;
            var fImg = fillGo.GetComponent<Image>();
            fImg.sprite = ProceduralUISprites.RoundedPill;
            fImg.type = Image.Type.Filled;
            fImg.fillMethod = Image.FillMethod.Horizontal;
            fImg.color = AccentCyan;

            var val = MakeText(parent, $"Val_{label}", 14, TextAnchor.MiddleRight, Color.white);
            val.rectTransform.anchorMin = new Vector2(0.83f, yMin); val.rectTransform.anchorMax = new Vector2(0.95f, yMin + 0.07f);
            val.rectTransform.offsetMin = Vector2.zero; val.rectTransform.offsetMax = Vector2.zero;
            return (fImg, val);
        }

        private void CycleArmoryWeapon(int delta)
        {
            if (arsenal == null || arsenal.Length == 0) return;
            _inspectIndex = (_inspectIndex + delta + arsenal.Length) % arsenal.Length;
            SpawnArmoryWeapon(_inspectIndex);
            RefreshArmoryStats();
        }

        private void SpawnArmoryWeapon(int index)
        {
            if (weaponPivot == null) return;
            for (int i = weaponPivot.childCount - 1; i >= 0; i--)
                Destroy(weaponPivot.GetChild(i).gameObject);

            if (kinemationWeaponPrefabs != null && kinemationWeaponPrefabs.Length > 0)
            {
                GameObject prefab = kinemationWeaponPrefabs[Mathf.Abs(index) % kinemationWeaponPrefabs.Length];
                if (prefab != null)
                {
                    var inst = Instantiate(prefab, weaponPivot);
                    inst.SetActive(true);
                    foreach (var mb in inst.GetComponentsInChildren<MonoBehaviour>(true))
                        mb.enabled = false;
                    foreach (var anim in inst.GetComponentsInChildren<Animator>(true))
                        anim.enabled = false;
                    foreach (var aud in inst.GetComponentsInChildren<AudioSource>(true))
                        aud.enabled = false;
                    inst.transform.localPosition = Vector3.zero;
                    inst.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    inst.transform.localScale = Vector3.one * 1.65f;
                }
            }

            if (arsenal != null && arsenal.Length > 0)
            {
                WeaponConfig cfg = arsenal[Mathf.Clamp(index, 0, arsenal.Length - 1)];
                if (cfg != null)
                    _previewSuppressed = cfg.supportsSuppressor && cfg.startSuppressed;
            }
        }

        private void RefreshArmoryStats()
        {
            if (arsenal == null || arsenal.Length == 0 || _armoryNameText == null) return;
            WeaponConfig cfg = arsenal[Mathf.Clamp(_inspectIndex, 0, arsenal.Length - 1)];
            if (cfg == null) return;

            _armoryNameText.text = cfg.displayName;
            _armoryMetaText.text = $"{cfg.category.ToString().ToUpper()}  •  {cfg.fireMode.ToString().ToUpper()}  •  {cfg.opticType.ToString().ToUpper()} OPTIC";
            float dmg = cfg.baseDamage * Mathf.Max(1, cfg.pellets);
            if (_barDamage != null) _barDamage.fillAmount = Mathf.Clamp01(dmg / 145f);
            if (_valDamage != null) _valDamage.text = cfg.pellets > 1 ? $"{cfg.baseDamage:0}x{cfg.pellets}" : $"{cfg.baseDamage:0}";
            if (_barRpm != null) _barRpm.fillAmount = Mathf.Clamp01(cfg.rpm / 850f);
            if (_valRpm != null) _valRpm.text = $"{cfg.rpm:0}";
            if (_barPen != null) _barPen.fillAmount = Mathf.Clamp01(cfg.penetrationPower / 3f);
            if (_valPen != null) _valPen.text = $"LVL {cfg.penetrationPower}";
            if (_barMag != null) _barMag.fillAmount = Mathf.Clamp01(cfg.magazineSize / 35f);
            if (_valMag != null) _valMag.text = $"{cfg.magazineSize}";

            bool isSelected = GameSettingsManager.Instance == null || GameSettingsManager.Instance.SelectedWeaponIndex == _inspectIndex;
            if (_armoryEquippedBadge != null)
                _armoryEquippedBadge.text = isSelected ? "PRIMARY EQUIPPED" : "SET AS PRIMARY";
        }

        private void RefreshHomeLoadoutLabel()
        {
            if (_homeLoadoutSummary == null || arsenal == null || arsenal.Length == 0) return;
            int idx = GameSettingsManager.Instance != null
                ? Mathf.Clamp(GameSettingsManager.Instance.SelectedWeaponIndex, 0, arsenal.Length - 1)
                : 0;
            WeaponConfig cfg = arsenal[idx];
            string[] diffs = { "OPERATIVE", "VETERAN", "REALISM BODYCAM" };
            int d = GameSettingsManager.Instance != null ? Mathf.Clamp(GameSettingsManager.Instance.DifficultyIndex, 0, 2) : 1;
            _homeLoadoutSummary.text = cfg != null ? $"PRIMARY: {cfg.displayName}  •  DIFFICULTY: {diffs[d]}" : "";
        }

        private void RefreshDossierView()
        {
            string[] diffs = { "DIFFICULTY: OPERATIVE", "DIFFICULTY: VETERAN", "DIFFICULTY: REALISM BODYCAM" };
            int d = GameSettingsManager.Instance != null ? Mathf.Clamp(GameSettingsManager.Instance.DifficultyIndex, 0, 2) : 1;
            if (_diffLabel != null) _diffLabel.text = diffs[d];

            switch (_selectedEpisode)
            {
                case 0:
                    if (_dossierAct != null) _dossierAct.text = "ACT I — BURN NOTICE  •  AVAILABLE NOW";
                    if (_dossierTitle != null) _dossierTitle.text = "OP-07: BLIND SPOT";
                    if (_dossierSummary != null) _dossierSummary.text =
                        "Breach the Command Shoot-House with Cruz (Crossbow) and Maya (Spectre-2) to recover an encrypted black-site drive.\n\n" +
                        "THREAT BRIEF: Hostile OPFOR entrenched behind concrete barriers and wallbangable drywall. Intercept Intel & reach North Exfil.";
                    if (_deployBtnText != null) _deployBtnText.text = "DEPLOY OP-07";
                    if (_deployBtn != null) _deployBtn.interactable = true;
                    break;
                case 1:
                    if (_dossierAct != null) _dossierAct.text = "ACT II — FALSE WITNESS  •  UPCOMING CAMPAIGN ARC";
                    if (_dossierTitle != null) _dossierTitle.text = "OP-10: LIGHTS OUT";
                    if (_dossierSummary != null) _dossierSummary.text =
                        "Off-grid Night Ops infiltration inside a blackout warehouse. The Architect begins cloning squad voices over radio to fracture trust while Aegis-1 fights to extract Sora.";
                    if (_deployBtnText != null) _deployBtnText.text = "COMING IN ACT II";
                    if (_deployBtn != null) _deployBtn.interactable = false;
                    break;
                case 2:
                    if (_dossierAct != null) _dossierAct.text = "ACT III — THE PROXY WAR  •  UPCOMING CAMPAIGN ARC";
                    if (_dossierTitle != null) _dossierTitle.text = "OP-13: PAPER TIGER";
                    if (_dossierSummary != null) _dossierSummary.text =
                        "The Architect blackmails cartels and rogue hunter cells trained on Nathan Kane's combat patterns. Defuse proximity breach timers and out-think the algorithm.";
                    if (_deployBtnText != null) _deployBtnText.text = "COMING IN ACT III";
                    if (_deployBtn != null) _deployBtn.interactable = false;
                    break;
                case 3:
                    if (_dossierAct != null) _dossierAct.text = "ACT IV — ANALOG PROTOCOL  •  UPCOMING CAMPAIGN ARC";
                    if (_dossierTitle != null) _dossierTitle.text = "OP-16: GHOST FREQUENCY";
                    if (_dossierSummary != null) _dossierSummary.text =
                        "Cut all networked HUD telemetry and survive a live bodycam hijack while storming Director Hale's command relay.";
                    if (_deployBtnText != null) _deployBtnText.text = "COMING IN ACT IV";
                    if (_deployBtn != null) _deployBtn.interactable = false;
                    break;
                default:
                    if (_dossierAct != null) _dossierAct.text = "ACT V — DEAD RECKONING  •  FINALE & BLACKBOOK UNLOCK";
                    if (_dossierTitle != null) _dossierTitle.text = "OP-21: ZERO HOUR";
                    if (_dossierSummary != null) _dossierSummary.text =
                        "Storm The Architect's offline Arctic core under impossible countdown pressure. Clearing OP-21 unlocks endless Blackbook Ops.";
                    if (_deployBtnText != null) _deployBtnText.text = "COMING IN ACT V";
                    if (_deployBtn != null) _deployBtn.interactable = false;
                    break;
            }
        }

        private void BuildLoadingOverlay(Transform parent)
        {
            _loadingOverlay = new GameObject("EncryptedLoader", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            _loadingOverlay.transform.SetParent(parent, false);
            Stretch(_loadingOverlay.GetComponent<RectTransform>(), 0f, 0f);
            _loadingOverlay.GetComponent<Image>().color = new Color(0.01f, 0.02f, 0.03f, 0.98f);

            var tag = MakeText(_loadingOverlay.transform, "Tag", 14, TextAnchor.MiddleCenter, AccentCyan);
            tag.text = "TAC-REC // ENCRYPTED TACTICAL UPLINK ESTABLISHED";
            tag.rectTransform.anchorMin = new Vector2(0.15f, 0.56f); tag.rectTransform.anchorMax = new Vector2(0.85f, 0.64f);
            tag.rectTransform.offsetMin = Vector2.zero; tag.rectTransform.offsetMax = Vector2.zero;

            _loadingStatusText = MakeText(_loadingOverlay.transform, "OpTitle", 40, TextAnchor.MiddleCenter, Color.white);
            _loadingStatusText.rectTransform.anchorMin = new Vector2(0.10f, 0.44f); _loadingStatusText.rectTransform.anchorMax = new Vector2(0.90f, 0.56f);
            _loadingStatusText.rectTransform.offsetMin = Vector2.zero; _loadingStatusText.rectTransform.offsetMax = Vector2.zero;

            var barBg = MakeGlass(_loadingOverlay.transform, "LoadBarBg", new Vector2(0.28f, 0.36f), new Vector2(0.72f, 0.385f),
                Vector2.zero, Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.14f), AccentCyan, pill: true);
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fill.transform.SetParent(barBg.transform, false);
            Stretch(fill.GetComponent<RectTransform>(), 0f, 0f);
            _loadingBarFill = fill.GetComponent<Image>();
            _loadingBarFill.sprite = ProceduralUISprites.RoundedPill;
            _loadingBarFill.type = Image.Type.Filled;
            _loadingBarFill.fillMethod = Image.FillMethod.Horizontal;
            _loadingBarFill.color = AccentCyan;

            _loadingOverlay.SetActive(false);
        }

        private void BeginMissionDeploy(string opTitle)
        {
            if (_isLoadingScene) return;
            _isLoadingScene = true;
            if (_loadingOverlay != null) _loadingOverlay.SetActive(true);
            if (_loadingStatusText != null) _loadingStatusText.text = opTitle;
            if (_loadingBarFill != null) _loadingBarFill.fillAmount = 0.05f;
            StartCoroutine(LoadSceneAsyncRoutine());
        }

        private IEnumerator LoadSceneAsyncRoutine()
        {
            float elapsed = 0f;
            AsyncOperation op = SceneManager.LoadSceneAsync("TacticalCQB");
            if (op == null) yield break;
            op.allowSceneActivation = false;

            while (!op.isDone)
            {
                elapsed += Time.unscaledDeltaTime;
                float prog = Mathf.Clamp01(Mathf.Min(op.progress / 0.9f, elapsed / 0.85f));
                if (_loadingBarFill != null) _loadingBarFill.fillAmount = prog;
                if (op.progress >= 0.9f && elapsed >= 0.85f)
                    op.allowSceneActivation = true;
                yield return null;
            }
        }

        private void RefreshInputBadge()
        {
            if (_topInputBadge == null) return;
            var hub = FPSInputHub.Instance;
            _topInputBadge.text = hub != null ? $"INPUT: {hub.ActiveTransportBadge}" : "INPUT: TOUCH";
        }

        private void CreateActionButton(Transform parent, string name, string title, string sub, Vector2 pos, Vector2 size,
            Color bg, Color rimCol, Action onClick)
        {
            var go = MakeGlass(parent, name, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size, bg, rimCol, pill: false);
            var t = MakeText(go.transform, "Title", 20, TextAnchor.UpperLeft, Color.white);
            t.text = title;
            t.rectTransform.anchorMin = new Vector2(0f, 0.44f); t.rectTransform.anchorMax = new Vector2(1f, 1f);
            t.rectTransform.offsetMin = new Vector2(20f, 0f); t.rectTransform.offsetMax = new Vector2(-16f, -10f);

            var s = MakeText(go.transform, "Sub", 13, TextAnchor.UpperLeft, new Color(0.80f, 0.88f, 0.95f, 0.82f));
            s.text = sub;
            s.fontStyle = FontStyle.Normal;
            s.rectTransform.anchorMin = new Vector2(0f, 0f); s.rectTransform.anchorMax = new Vector2(1f, 0.48f);
            s.rectTransform.offsetMin = new Vector2(20f, 8f); s.rectTransform.offsetMax = new Vector2(-16f, 0f);

            go.AddComponent<Button>().onClick.AddListener(() => onClick());
        }

        private GameObject MakeGlass(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size,
            Color bg, Color rimCol, bool pill)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = pill ? ProceduralUISprites.RoundedPill : ProceduralUISprites.RoundedPanel;
            img.type = Image.Type.Sliced;
            img.color = bg;

            var rim = new GameObject("Rim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rim.transform.SetParent(go.transform, false);
            Stretch(rim.GetComponent<RectTransform>(), 0f, 0f);
            var rImg = rim.GetComponent<Image>();
            rImg.sprite = pill ? ProceduralUISprites.RoundedPillBorder : ProceduralUISprites.RoundedPanelBorder;
            rImg.type = Image.Type.Sliced;
            rImg.color = rimCol;
            rImg.raycastTarget = false;
            return go;
        }

        private Text MakeText(Transform parent, string name, int size, TextAnchor anchor, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Shadow));
            go.transform.SetParent(parent, false);
            var txt = go.GetComponent<Text>();
            txt.font = _font;
            txt.fontSize = size;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = anchor;
            txt.color = col;
            txt.raycastTarget = false;
            var sh = go.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.72f);
            sh.effectDistance = new Vector2(1f, -1f);
            return txt;
        }

        private static void SetLeftRect(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(w, h);
        }

        private static void Stretch(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY); rt.offsetMax = new Vector2(-padX, -padY);
        }
    }

    internal sealed class ArmoryDragHandler : MonoBehaviour, IDragHandler
    {
        private Action<float> _onDragX;
        public void Init(Action<float> onDragX) => _onDragX = onDragX;
        public void OnDrag(PointerEventData eventData) => _onDragX?.Invoke(eventData.delta.x);
    }
}
