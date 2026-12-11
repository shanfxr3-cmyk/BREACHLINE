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
        private readonly Dictionary<MenuPage, Image> _navUnderlines = new Dictionary<MenuPage, Image>();

        // Armory runtime
        private int _inspectIndex = 2;
        private float _armoryYaw = 28f;
        private bool _previewSuppressed;
        private bool _previewOpticAlt;
        private bool _previewGrip;
        private bool _previewExtMag;
        private Text _armoryNameText;
        private Text _armoryMetaText;
        private Text _armoryEquippedBadge;
        private Image[] _ticksDamage, _ticksRpm, _ticksPen, _ticksMag;
        private Text _valDamage, _valRpm, _valPen, _valMag;
        private Text _deltaDamage, _deltaRpm, _deltaPen, _deltaMag;
        private int _selectedEpisode = 0;
        private Text _dossierTitle, _dossierAct, _dossierSummary, _deployBtnText, _diffLabel;
        private Button _deployBtn;
        private bool _isLoadingScene;

        private static readonly Color BackdropObsidian = new Color(0.043f, 0.059f, 0.078f, 0.86f); // #0B0F14
        private static readonly Color CardDefault = new Color(0.078f, 0.106f, 0.137f, 0.72f);      // #141B23
        private static readonly Color CardSelected = new Color(0.122f, 0.165f, 0.212f, 0.88f);     // #1F2A36
        private static readonly Color HairlineBorder = new Color(1f, 1f, 1f, 0.14f);               // #FFFFFF @ 14%
        private static readonly Color TextPrimary = new Color(0.941f, 0.957f, 0.973f, 1f);         // #F0F4F8
        private static readonly Color TextSecondary = new Color(0.545f, 0.596f, 0.651f, 1f);       // #8B98A6
        private static readonly Color AccentAmber = new Color(0.898f, 0.663f, 0.231f, 1f);         // #E5A93B
        private static readonly Color AccentIce = new Color(0.306f, 0.659f, 0.871f, 1f);           // #4EA8DE
        private static readonly Color AccentCrimson = new Color(0.902f, 0.224f, 0.275f, 1f);       // #E63946
        private static readonly Color AccentPositive = new Color(0.298f, 0.686f, 0.314f, 1f);      // #4CAF50
        private static readonly Color AccentCyan = AccentIce;
        private static readonly Color PanelGlass = CardDefault;
        private static readonly Color PanelRim = HairlineBorder;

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
                kv.Value.color = kv.Key == page ? CardSelected : Color.clear;
            foreach (var kv in _navUnderlines)
            {
                kv.Value.enabled = kv.Key == page;
                kv.Value.color = page == MenuPage.Armory ? AccentIce : AccentAmber;
            }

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
            scaler.matchWidthOrHeight = 1.0f;

            // Smooth horizontal gradient vignette on left 50% (no hard shadow box)
            var leftScrim = new GameObject("LeftGradient", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            leftScrim.transform.SetParent(canvasGo.transform, false);
            var lsRt = leftScrim.GetComponent<RectTransform>();
            lsRt.anchorMin = new Vector2(0f, 0f); lsRt.anchorMax = new Vector2(0.50f, 1f);
            lsRt.offsetMin = Vector2.zero; lsRt.offsetMax = Vector2.zero;
            var lsImg = leftScrim.GetComponent<Image>();
            lsImg.sprite = ProceduralUISprites.HorizontalGradientLeft;
            lsImg.color = new Color(0.031f, 0.043f, 0.059f, 0.84f);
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
            var bar = new GameObject("TopNavBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bar.transform.SetParent(parent, false);
            var barRt = bar.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 1f); barRt.anchorMax = new Vector2(1f, 1f);
            barRt.pivot = new Vector2(0.5f, 1f);
            barRt.anchoredPosition = Vector2.zero; barRt.sizeDelta = new Vector2(0f, 88f);
            bar.GetComponent<Image>().color = BackdropObsidian;

            var bLine = new GameObject("BottomHairline", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bLine.transform.SetParent(bar.transform, false);
            var blRt = bLine.GetComponent<RectTransform>();
            blRt.anchorMin = new Vector2(0f, 0f); blRt.anchorMax = new Vector2(1f, 0f);
            blRt.offsetMin = Vector2.zero; blRt.offsetMax = new Vector2(0f, 1f);
            bLine.GetComponent<Image>().color = HairlineBorder;

            var brand = MakeText(bar.transform, "Brand", 24, TextAnchor.MiddleLeft, TextPrimary);
            brand.text = "BREACHLINE  <color=#8B98A6>//</color>  <color=#4EA8DE>AEGIS-1</color>";
            brand.supportRichText = true;
            var bRt = brand.rectTransform;
            bRt.anchorMin = new Vector2(0f, 0f); bRt.anchorMax = new Vector2(0.36f, 1f);
            bRt.offsetMin = new Vector2(36f, 0f); bRt.offsetMax = Vector2.zero;

            var navItems = new[]
            {
                (MenuPage.Home, "HOME", -210f),
                (MenuPage.Campaign, "CAMPAIGN", -70f),
                (MenuPage.Armory, "ARMORY", 70f),
                (MenuPage.Options, "OPTIONS", 210f)
            };

            for (int i = 0; i < navItems.Length; i++)
            {
                var (pg, lbl, xPos) = navItems[i];
                var tab = new GameObject($"Nav_{pg}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                tab.transform.SetParent(bar.transform, false);
                var tRt = tab.GetComponent<RectTransform>();
                tRt.anchorMin = new Vector2(0.5f, 0f); tRt.anchorMax = new Vector2(0.5f, 1f);
                tRt.pivot = new Vector2(0.5f, 0.5f);
                tRt.anchoredPosition = new Vector2(xPos, 0f); tRt.sizeDelta = new Vector2(134f, 0f);
                var img = tab.GetComponent<Image>();
                img.color = Color.clear;
                _navImages[pg] = img;

                var ul = new GameObject("Underline", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                ul.transform.SetParent(tab.transform, false);
                var uRt = ul.GetComponent<RectTransform>();
                uRt.anchorMin = new Vector2(0f, 0f); uRt.anchorMax = new Vector2(1f, 0f);
                uRt.offsetMin = Vector2.zero; uRt.offsetMax = new Vector2(0f, 3f);
                var uImg = ul.GetComponent<Image>();
                uImg.color = AccentAmber;
                uImg.raycastTarget = false;
                _navUnderlines[pg] = uImg;

                var txt = MakeText(tab.transform, "Lbl", 16, TextAnchor.MiddleCenter, TextPrimary);
                txt.text = lbl;
                Stretch(txt.rectTransform, 0f, 0f);
                tab.AddComponent<Button>().onClick.AddListener(() => { PlayClick(1.05f); SetPage(pg); });
            }

            _topInputBadge = MakeText(bar.transform, "InputBadge", 13, TextAnchor.MiddleRight, TextSecondary);
            var ibRt = _topInputBadge.rectTransform;
            ibRt.anchorMin = new Vector2(0.70f, 0f); ibRt.anchorMax = new Vector2(1f, 1f);
            ibRt.offsetMin = Vector2.zero; ibRt.offsetMax = new Vector2(-36f, 0f);
        }

        private void BuildHomePanel(Transform parent)
        {
            _homePanel = new GameObject("HomePanel", typeof(RectTransform));
            _homePanel.transform.SetParent(parent, false);
            Stretch(_homePanel.GetComponent<RectTransform>(), 0f, 0f);

            var heroTag = MakeText(_homePanel.transform, "HeroTag", 14, TextAnchor.UpperLeft, AccentAmber);
            heroTag.text = "CLASSIFIED FRANCHISE OPERATION  •  ACT I PILOT READY";
            SetLeftRect(heroTag.rectTransform, 64f, -138f, 640f, 24f);

            var mainTitle = MakeText(_homePanel.transform, "MainTitle", 64, TextAnchor.UpperLeft, TextPrimary);
            mainTitle.text = "THE ARCHITECT\nPROTOCOL";
            SetLeftRect(mainTitle.rectTransform, 62f, -166f, 680f, 152f);

            var opCard = MakeGlass(_homePanel.transform, "OperatorCard",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(64f, -334f), new Vector2(490f, 84f), CardDefault, HairlineBorder, pill: false);

            var opName = MakeText(opCard.transform, "OpName", 17, TextAnchor.UpperLeft, TextPrimary);
            opName.text = "OPERATIVE: NATHAN KANE (AEGIS-1)  •  LVL 1";
            opName.rectTransform.anchorMin = new Vector2(0f, 0.48f); opName.rectTransform.anchorMax = new Vector2(1f, 1f);
            opName.rectTransform.offsetMin = new Vector2(18f, 0f); opName.rectTransform.offsetMax = new Vector2(-14f, -10f);

            _homeLoadoutSummary = MakeText(opCard.transform, "LoadoutSub", 14, TextAnchor.UpperLeft, AccentIce);
            _homeLoadoutSummary.rectTransform.anchorMin = new Vector2(0f, 0f); _homeLoadoutSummary.rectTransform.anchorMax = new Vector2(1f, 0.50f);
            _homeLoadoutSummary.rectTransform.offsetMin = new Vector2(18f, 8f); _homeLoadoutSummary.rectTransform.offsetMax = new Vector2(-14f, 0f);

            // 4 Vertical Tactical Action Cards (10.5% height = ~112px / compact 74-82px spacing)
            CreateActionButton(_homePanel.transform, "Btn_QuickDeploy", "DEPLOY // OP-07: BLIND SPOT", "Enter Killhouse CQB Arena",
                new Vector2(64f, -438f), new Vector2(490f, 82f), CardSelected, HairlineBorder,
                () => { PlayClick(1.15f); BeginMissionDeploy("OP-07: BLIND SPOT"); }, leftAccent: AccentAmber);

            CreateActionButton(_homePanel.transform, "Btn_StoryHub", "STORY CAMPAIGN DOSSIERS", "5 Acts • Nathan Kane vs. The Architect",
                new Vector2(64f, -532f), new Vector2(490f, 76f), CardDefault, HairlineBorder,
                () => { PlayClick(1.04f); SetPage(MenuPage.Campaign); });

            CreateActionButton(_homePanel.transform, "Btn_Armory", "WEAPONS ARMORY (3D)", "Inspect 20 Weapons & Choose Primary",
                new Vector2(64f, -620f), new Vector2(490f, 76f), CardDefault, HairlineBorder,
                () => { PlayClick(1.04f); SetPage(MenuPage.Armory); });

            CreateActionButton(_homePanel.transform, "Btn_Options", "OPTIONS & SETTINGS", "Display, Graphics, Controls, Audio, Accessibility",
                new Vector2(64f, -708f), new Vector2(490f, 76f), CardDefault, HairlineBorder,
                () => { PlayClick(1.04f); SetPage(MenuPage.Options); });

            // Slim Bottom Bar (4.5% height)
            var footerBar = new GameObject("BottomFooterBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            footerBar.transform.SetParent(_homePanel.transform, false);
            var fbRt = footerBar.GetComponent<RectTransform>();
            fbRt.anchorMin = new Vector2(0f, 0f); fbRt.anchorMax = new Vector2(1f, 0f);
            fbRt.pivot = new Vector2(0.5f, 0f);
            fbRt.anchoredPosition = Vector2.zero; fbRt.sizeDelta = new Vector2(0f, 48f);
            footerBar.GetComponent<Image>().color = BackdropObsidian;

            var objFoot = MakeText(footerBar.transform, "ObjFoot", 12, TextAnchor.MiddleLeft, TextSecondary);
            objFoot.text = "CURRENT OBJECTIVE: SECURE BLACK-SITE INTEL";
            var ofRt = objFoot.rectTransform;
            ofRt.anchorMin = new Vector2(0f, 0f); ofRt.anchorMax = new Vector2(0.5f, 1f);
            ofRt.offsetMin = new Vector2(64f, 0f); ofRt.offsetMax = Vector2.zero;

            var footer = MakeText(footerBar.transform, "VerFooter", 12, TextAnchor.MiddleRight, TextSecondary);
            footer.text = $"UNITY {Application.unityVersion}  //  URP TACTICAL PIPELINE";
            var fRt = footer.rectTransform;
            fRt.anchorMin = new Vector2(0.5f, 0f); fRt.anchorMax = new Vector2(1f, 1f);
            fRt.offsetMin = Vector2.zero; fRt.offsetMax = new Vector2(-36f, 0f);
        }

        private void BuildCampaignPanel(Transform parent)
        {
            _campaignPanel = new GameObject("CampaignPanel", typeof(RectTransform));
            _campaignPanel.transform.SetParent(parent, false);
            Stretch(_campaignPanel.GetComponent<RectTransform>(), 0f, 0f);

            var card = MakeGlass(_campaignPanel.transform, "CampaignDossier",
                new Vector2(0.035f, 0.08f), new Vector2(0.555f, 0.89f), Vector2.zero,
                Vector2.zero, Vector2.zero, BackdropObsidian, HairlineBorder, pill: false);
            var cRt = card.GetComponent<RectTransform>();
            cRt.offsetMin = Vector2.zero; cRt.offsetMax = Vector2.zero;

            var hdr = MakeText(card.transform, "Hdr", 20, TextAnchor.UpperLeft, TextPrimary);
            hdr.text = "OPERATION CAMPAIGN  //  5-ACT THRILLER";
            hdr.rectTransform.anchorMin = new Vector2(0f, 1f); hdr.rectTransform.anchorMax = new Vector2(1f, 1f);
            hdr.rectTransform.pivot = new Vector2(0f, 1f);
            hdr.rectTransform.anchoredPosition = new Vector2(28f, -20f); hdr.rectTransform.sizeDelta = new Vector2(-56f, 32f);

            // Horizontal 5-Act Stepper connected by thin line
            var connLine = new GameObject("StepperLine", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            connLine.transform.SetParent(card.transform, false);
            var clRt = connLine.GetComponent<RectTransform>();
            clRt.anchorMin = new Vector2(0.08f, 0.81f); clRt.anchorMax = new Vector2(0.92f, 0.81f);
            clRt.offsetMin = Vector2.zero; clRt.offsetMax = new Vector2(0f, 1.5f);
            connLine.GetComponent<Image>().color = HairlineBorder;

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
                    new Vector2(i * btnW, 0.74f), new Vector2((i + 1) * btnW, 0.88f), Vector2.zero,
                    Vector2.zero, Vector2.zero,
                    unlocked ? new Color(0.11f, 0.24f, 0.34f, 0.88f) : CardDefault,
                    unlocked ? AccentIce : HairlineBorder, pill: false);
                var eRt = epBtn.GetComponent<RectTransform>();
                eRt.offsetMin = new Vector2(i == 0 ? 28f : 7f, 0f);
                eRt.offsetMax = new Vector2(i == episodes.Length - 1 ? -28f : -7f, 0f);
                var t = MakeText(epBtn.transform, "T", 13, TextAnchor.MiddleCenter, unlocked ? TextPrimary : TextSecondary);
                t.text = unlocked ? lbl : $"{lbl}\n[LOCKED]";
                Stretch(t.rectTransform, 4f, 4f);
                epBtn.AddComponent<Button>().onClick.AddListener(() => { PlayClick(); _selectedEpisode = idx; RefreshDossierView(); });
            }

            _dossierAct = MakeText(card.transform, "DosAct", 13, TextAnchor.UpperLeft, AccentAmber);
            _dossierAct.rectTransform.anchorMin = new Vector2(0f, 0.64f); _dossierAct.rectTransform.anchorMax = new Vector2(1f, 0.71f);
            _dossierAct.rectTransform.offsetMin = new Vector2(28f, 0f); _dossierAct.rectTransform.offsetMax = new Vector2(-28f, 0f);

            _dossierTitle = MakeText(card.transform, "DosTitle", 32, TextAnchor.UpperLeft, TextPrimary);
            _dossierTitle.rectTransform.anchorMin = new Vector2(0f, 0.54f); _dossierTitle.rectTransform.anchorMax = new Vector2(1f, 0.64f);
            _dossierTitle.rectTransform.offsetMin = new Vector2(28f, 0f); _dossierTitle.rectTransform.offsetMax = new Vector2(-28f, 0f);

            // Two-column brief: Left text, Right framed recon inset
            _dossierSummary = MakeText(card.transform, "DosSum", 15, TextAnchor.UpperLeft, new Color(0.863f, 0.890f, 0.918f, 0.94f));
            _dossierSummary.fontStyle = FontStyle.Normal;
            _dossierSummary.rectTransform.anchorMin = new Vector2(0f, 0.20f); _dossierSummary.rectTransform.anchorMax = new Vector2(0.60f, 0.53f);
            _dossierSummary.rectTransform.offsetMin = new Vector2(28f, 0f); _dossierSummary.rectTransform.offsetMax = new Vector2(-12f, 0f);

            var reconBox = MakeGlass(card.transform, "ReconInset",
                new Vector2(0.60f, 0.24f), new Vector2(1f, 0.53f), Vector2.zero,
                Vector2.zero, Vector2.zero, new Color(0.05f, 0.09f, 0.12f, 0.92f), HairlineBorder, pill: false);
            reconBox.GetComponent<RectTransform>().offsetMin = new Vector2(8f, 0f);
            reconBox.GetComponent<RectTransform>().offsetMax = new Vector2(-28f, 0f);
            var reconCoord = MakeText(reconBox.transform, "Coord", 11, TextAnchor.UpperLeft, AccentIce);
            reconCoord.text = "SAT-RECON // 47.61N 122.33W\nCOMPOUND GRID 04-BRAVO";
            Stretch(reconCoord.rectTransform, 10f, 10f);
            var topSecret = MakeGlass(reconBox.transform, "TopSecretTag",
                new Vector2(0.28f, 0.08f), new Vector2(0.94f, 0.24f), Vector2.zero,
                Vector2.zero, Vector2.zero, new Color(0.18f, 0.04f, 0.05f, 0.85f), AccentCrimson, pill: false);
            topSecret.GetComponent<RectTransform>().offsetMin = Vector2.zero; topSecret.GetComponent<RectTransform>().offsetMax = Vector2.zero;
            var tsTxt = MakeText(topSecret.transform, "TS", 10, TextAnchor.MiddleCenter, AccentCrimson);
            tsTxt.text = "TOP SECRET // AEGIS-1";
            Stretch(tsTxt.rectTransform, 2f, 0f);

            // Bottom row: 35% Difficulty, 62% Deploy CTA with corner ticks
            var diffPill = MakeGlass(card.transform, "Btn_Diff",
                new Vector2(0f, 0f), new Vector2(0.38f, 0.14f), Vector2.zero,
                Vector2.zero, Vector2.zero, CardDefault, HairlineBorder, pill: false);
            diffPill.GetComponent<RectTransform>().offsetMin = new Vector2(28f, 24f);
            diffPill.GetComponent<RectTransform>().offsetMax = new Vector2(-8f, -8f);
            _diffLabel = MakeText(diffPill.transform, "Lbl", 14, TextAnchor.MiddleCenter, AccentAmber);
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

            var depGo = MakeGlass(card.transform, "Btn_DeployOp",
                new Vector2(0.39f, 0f), new Vector2(1f, 0.14f), Vector2.zero,
                Vector2.zero, Vector2.zero, new Color(0.10f, 0.28f, 0.38f, 0.92f), AccentIce, pill: false);
            depGo.GetComponent<RectTransform>().offsetMin = new Vector2(8f, 24f);
            depGo.GetComponent<RectTransform>().offsetMax = new Vector2(-28f, -8f);
            AddCornerTicks(depGo.transform, AccentIce);
            _deployBtnText = MakeText(depGo.transform, "Lbl", 18, TextAnchor.MiddleCenter, TextPrimary);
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

            // 360-deg touch-drag zone on right 65%
            var dragZone = new GameObject("WeaponDragZone", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(ArmoryDragHandler));
            dragZone.transform.SetParent(_armoryPanel.transform, false);
            var dzRt = dragZone.GetComponent<RectTransform>();
            dzRt.anchorMin = new Vector2(0.34f, 0.14f); dzRt.anchorMax = new Vector2(0.98f, 0.88f);
            dzRt.offsetMin = Vector2.zero; dzRt.offsetMax = Vector2.zero;
            dragZone.GetComponent<Image>().color = Color.clear;
            dragZone.GetComponent<ArmoryDragHandler>().Init(deltaX => _armoryYaw -= deltaX * 0.45f);

            // Left Floating Stat Card (2px corners, 1px hairline border)
            var card = MakeGlass(_armoryPanel.transform, "ArmoryCard",
                new Vector2(0.035f, 0.25f), new Vector2(0.32f, 0.76f), Vector2.zero,
                Vector2.zero, Vector2.zero, BackdropObsidian, HairlineBorder, pill: false);
            card.GetComponent<RectTransform>().offsetMin = Vector2.zero;
            card.GetComponent<RectTransform>().offsetMax = Vector2.zero;

            _armoryNameText = MakeText(card.transform, "WepName", 32, TextAnchor.UpperLeft, TextPrimary);
            _armoryNameText.rectTransform.anchorMin = new Vector2(0f, 0.80f); _armoryNameText.rectTransform.anchorMax = new Vector2(1f, 0.94f);
            _armoryNameText.rectTransform.offsetMin = new Vector2(22f, 0f); _armoryNameText.rectTransform.offsetMax = new Vector2(-22f, 0f);

            _armoryMetaText = MakeText(card.transform, "WepMeta", 12, TextAnchor.UpperLeft, TextSecondary);
            _armoryMetaText.rectTransform.anchorMin = new Vector2(0f, 0.72f); _armoryMetaText.rectTransform.anchorMax = new Vector2(1f, 0.81f);
            _armoryMetaText.rectTransform.offsetMin = new Vector2(22f, 0f); _armoryMetaText.rectTransform.offsetMax = new Vector2(-22f, 0f);

            (_ticksDamage, _valDamage, _deltaDamage) = MakeTickStatRow(card.transform, "DAMAGE", 0.54f);
            (_ticksRpm, _valRpm, _deltaRpm) = MakeTickStatRow(card.transform, "FIRE RATE", 0.39f);
            (_ticksPen, _valPen, _deltaPen) = MakeTickStatRow(card.transform, "PENETRATION", 0.24f);
            (_ticksMag, _valMag, _deltaMag) = MakeTickStatRow(card.transform, "CAPACITY", 0.09f);

            // Attachment Callouts around 3D Weapon
            CreateAttachmentCallout(_armoryPanel.transform, "MUZZLE", "TACTICAL SUPPRESSOR", new Vector2(0.42f, 0.72f), () => { _previewSuppressed = !_previewSuppressed; RefreshArmoryStats(); });
            CreateAttachmentCallout(_armoryPanel.transform, "OPTIC", "REFLEX SIGHT", new Vector2(0.73f, 0.74f), () => { _previewOpticAlt = !_previewOpticAlt; RefreshArmoryStats(); });
            CreateAttachmentCallout(_armoryPanel.transform, "UNDERBARREL", "ANGLED GRIP", new Vector2(0.49f, 0.28f), () => { _previewGrip = !_previewGrip; RefreshArmoryStats(); });
            CreateAttachmentCallout(_armoryPanel.transform, "MAGAZINE", "30-ROUND PMAG", new Vector2(0.74f, 0.24f), () => { _previewExtMag = !_previewExtMag; RefreshArmoryStats(); });

            // Bottom-Left: < PREV WEAPON | NEXT WEAPON > (10% height, 3.5% inset)
            var prevW = MakeGlass(_armoryPanel.transform, "Btn_PrevWep", new Vector2(0.035f, 0.035f), new Vector2(0.165f, 0.135f), Vector2.zero, Vector2.zero, Vector2.zero, CardDefault, HairlineBorder, pill: false);
            prevW.GetComponent<RectTransform>().offsetMin = Vector2.zero; prevW.GetComponent<RectTransform>().offsetMax = Vector2.zero;
            Stretch(MakeText(prevW.transform, "T", 14, TextAnchor.MiddleCenter, TextPrimary).rectTransform, 0f, 0f);
            prevW.GetComponentInChildren<Text>().text = "< PREV WEAPON";
            prevW.AddComponent<Button>().onClick.AddListener(() => { PlayClick(0.95f); CycleArmoryWeapon(-1); });

            var nextW = MakeGlass(_armoryPanel.transform, "Btn_NextWep", new Vector2(0.175f, 0.035f), new Vector2(0.305f, 0.135f), Vector2.zero, Vector2.zero, Vector2.zero, CardDefault, HairlineBorder, pill: false);
            nextW.GetComponent<RectTransform>().offsetMin = Vector2.zero; nextW.GetComponent<RectTransform>().offsetMax = Vector2.zero;
            Stretch(MakeText(nextW.transform, "T", 14, TextAnchor.MiddleCenter, TextPrimary).rectTransform, 0f, 0f);
            nextW.GetComponentInChildren<Text>().text = "NEXT WEAPON >";
            nextW.AddComponent<Button>().onClick.AddListener(() => { PlayClick(1.06f); CycleArmoryWeapon(1); });

            // Bottom-Right: Drag Hint + PRIMARY EQUIPPED (ice-blue bottom accent)
            var dragHint = MakeText(_armoryPanel.transform, "DragHint", 12, TextAnchor.LowerRight, TextSecondary);
            dragHint.text = "DRAG TO ROTATE 3D MODEL [360°]";
            dragHint.rectTransform.anchorMin = new Vector2(0.68f, 0.145f); dragHint.rectTransform.anchorMax = new Vector2(0.965f, 0.185f);
            dragHint.rectTransform.offsetMin = Vector2.zero; dragHint.rectTransform.offsetMax = Vector2.zero;

            var eqBtn = MakeGlass(_armoryPanel.transform, "Btn_EquipPrimary", new Vector2(0.765f, 0.035f), new Vector2(0.965f, 0.135f), Vector2.zero, Vector2.zero, Vector2.zero,
                CardSelected, HairlineBorder, pill: false);
            eqBtn.GetComponent<RectTransform>().offsetMin = Vector2.zero; eqBtn.GetComponent<RectTransform>().offsetMax = Vector2.zero;
            var eqBar = new GameObject("BottomAccent", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            eqBar.transform.SetParent(eqBtn.transform, false);
            var ebRt = eqBar.GetComponent<RectTransform>();
            ebRt.anchorMin = Vector2.zero; ebRt.anchorMax = new Vector2(1f, 0f);
            ebRt.offsetMin = Vector2.zero; ebRt.offsetMax = new Vector2(0f, 3f);
            eqBar.GetComponent<Image>().color = AccentIce;
            eqBar.GetComponent<Image>().raycastTarget = false;

            _armoryEquippedBadge = MakeText(eqBtn.transform, "T", 15, TextAnchor.MiddleCenter, TextPrimary);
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

        private (Image[] ticks, Text val, Text delta) MakeTickStatRow(Transform parent, string label, float yMin)
        {
            var lbl = MakeText(parent, $"Stat_{label}", 12, TextAnchor.MiddleLeft, TextSecondary);
            lbl.text = label;
            lbl.rectTransform.anchorMin = new Vector2(0.06f, yMin + 0.06f); lbl.rectTransform.anchorMax = new Vector2(0.65f, yMin + 0.12f);
            lbl.rectTransform.offsetMin = Vector2.zero; lbl.rectTransform.offsetMax = Vector2.zero;

            var val = MakeText(parent, $"Val_{label}", 14, TextAnchor.MiddleRight, TextPrimary);
            val.rectTransform.anchorMin = new Vector2(0.62f, yMin + 0.06f); val.rectTransform.anchorMax = new Vector2(0.84f, yMin + 0.12f);
            val.rectTransform.offsetMin = Vector2.zero; val.rectTransform.offsetMax = Vector2.zero;

            var delta = MakeText(parent, $"Delta_{label}", 11, TextAnchor.MiddleRight, AccentPositive);
            delta.rectTransform.anchorMin = new Vector2(0.84f, yMin + 0.06f); delta.rectTransform.anchorMax = new Vector2(0.94f, yMin + 0.12f);
            delta.rectTransform.offsetMin = Vector2.zero; delta.rectTransform.offsetMax = Vector2.zero;

            const int segCount = 12;
            var ticks = new Image[segCount];
            var rowGo = new GameObject($"Ticks_{label}", typeof(RectTransform));
            rowGo.transform.SetParent(parent, false);
            var rRt = rowGo.GetComponent<RectTransform>();
            rRt.anchorMin = new Vector2(0.06f, yMin + 0.01f); rRt.anchorMax = new Vector2(0.94f, yMin + 0.045f);
            rRt.offsetMin = Vector2.zero; rRt.offsetMax = Vector2.zero;

            float step = 1f / segCount;
            for (int i = 0; i < segCount; i++)
            {
                var seg = new GameObject($"S{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                seg.transform.SetParent(rowGo.transform, false);
                var sRt = seg.GetComponent<RectTransform>();
                sRt.anchorMin = new Vector2(i * step, 0f); sRt.anchorMax = new Vector2((i + 1) * step, 1f);
                sRt.offsetMin = new Vector2(1.5f, 0f); sRt.offsetMax = new Vector2(-1.5f, 0f);
                var img = seg.GetComponent<Image>();
                img.color = new Color(1f, 1f, 1f, 0.14f);
                img.raycastTarget = false;
                ticks[i] = img;
            }
            return (ticks, val, delta);
        }

        private void CreateAttachmentCallout(Transform parent, string slot, string title, Vector2 anchor, Action onClick)
        {
            var go = new GameObject($"Callout_{slot}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor; rt.anchorMax = anchor;
            rt.pivot = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(180f, 38f);
            go.GetComponent<Image>().color = new Color(0.043f, 0.059f, 0.078f, 0.65f);
            var topTxt = MakeText(go.transform, "Slot", 10, TextAnchor.UpperLeft, TextSecondary);
            topTxt.text = $"{slot} //";
            topTxt.rectTransform.anchorMin = new Vector2(0f, 0.5f); topTxt.rectTransform.anchorMax = Vector2.one;
            topTxt.rectTransform.offsetMin = new Vector2(8f, 0f); topTxt.rectTransform.offsetMax = new Vector2(-4f, -3f);
            var botTxt = MakeText(go.transform, "Name", 12, TextAnchor.LowerLeft, TextPrimary);
            botTxt.text = title;
            botTxt.rectTransform.anchorMin = Vector2.zero; botTxt.rectTransform.anchorMax = new Vector2(1f, 0.55f);
            botTxt.rectTransform.offsetMin = new Vector2(8f, 3f); botTxt.rectTransform.offsetMax = new Vector2(-4f, 0f);
            go.AddComponent<Button>().onClick.AddListener(() => { PlayClick(1.08f); onClick(); });
        }

        private void CycleArmoryWeapon(int delta)
        {
            int count = (kinemationWeaponPrefabs != null && kinemationWeaponPrefabs.Length > 0)
                ? kinemationWeaponPrefabs.Length
                : (arsenal != null ? arsenal.Length : 0);
            if (count <= 0) return;
            _inspectIndex = (_inspectIndex + delta + count) % count;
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

        private static void SetTickFill(Image[] ticks, float norm, Color activeCol)
        {
            if (ticks == null) return;
            int lit = Mathf.Clamp(Mathf.RoundToInt(norm * ticks.Length), 0, ticks.Length);
            for (int i = 0; i < ticks.Length; i++)
            {
                if (ticks[i] != null)
                    ticks[i].color = i < lit ? activeCol : new Color(1f, 1f, 1f, 0.14f);
            }
        }

        private void RefreshArmoryStats()
        {
            if (_armoryNameText == null) return;
            WeaponConfig cfg = (arsenal != null && arsenal.Length > 0)
                ? arsenal[Mathf.Clamp(_inspectIndex, 0, arsenal.Length - 1)]
                : null;
            string kinName = (kinemationWeaponPrefabs != null && kinemationWeaponPrefabs.Length > 0 && kinemationWeaponPrefabs[Mathf.Abs(_inspectIndex) % kinemationWeaponPrefabs.Length] != null)
                ? kinemationWeaponPrefabs[Mathf.Abs(_inspectIndex) % kinemationWeaponPrefabs.Length].name.ToUpperInvariant()
                : null;

            string displayName = !string.IsNullOrEmpty(kinName) ? kinName : (cfg != null ? cfg.displayName : "M47-CARBINE");
            _armoryNameText.text = displayName;
            string suppLabel = _previewSuppressed ? " • SUPPRESSED" : "";
            string opticLabel = _previewOpticAlt ? "HOLO OPTIC" : "REFLEX OPTIC";
            _armoryMetaText.text = cfg != null
                ? $"{cfg.category.ToString().ToUpper()} • {cfg.fireMode.ToString().ToUpper()} • {opticLabel}{suppLabel}"
                : $"TACTICAL • AUTO • {opticLabel}{suppLabel}";

            float baseDmg = cfg != null ? cfg.baseDamage * Mathf.Max(1, cfg.pellets) : 78f;
            float dmg = baseDmg + (_previewSuppressed ? -4f : 0f) + (_previewOpticAlt ? 3f : 0f);
            float rpm = cfg != null ? cfg.rpm : 680f;
            int pen = cfg != null ? cfg.penetrationPower : 2;
            int mag = (cfg != null ? cfg.magazineSize : 30) + (_previewExtMag ? 15 : 0);

            SetTickFill(_ticksDamage, Mathf.Clamp01(dmg / 120f), TextPrimary);
            SetTickFill(_ticksRpm, Mathf.Clamp01(rpm / 900f), TextPrimary);
            SetTickFill(_ticksPen, Mathf.Clamp01(pen / 3f), TextPrimary);
            SetTickFill(_ticksMag, Mathf.Clamp01(mag / 45f), TextPrimary);

            if (_valDamage != null) _valDamage.text = $"{dmg:0}";
            if (_valRpm != null) _valRpm.text = $"{rpm:0} RPM";
            if (_valPen != null) _valPen.text = $"LVL {pen}";
            if (_valMag != null) _valMag.text = $"{mag} / {mag * 4}";

            if (_deltaDamage != null) _deltaDamage.text = _previewSuppressed ? "▼4" : (_previewOpticAlt ? "▲3" : "");
            if (_deltaDamage != null) _deltaDamage.color = _previewSuppressed ? AccentCrimson : AccentPositive;
            if (_deltaRpm != null) _deltaRpm.text = _previewGrip ? "▲9" : "";
            if (_deltaPen != null) _deltaPen.text = _previewSuppressed ? "▼1" : "";
            if (_deltaPen != null) _deltaPen.color = AccentCrimson;
            if (_deltaMag != null) _deltaMag.text = _previewExtMag ? "▲15" : "";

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
            Color bg, Color rimCol, Action onClick, Color? leftAccent = null)
        {
            var go = MakeGlass(parent, name, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size, bg, rimCol, pill: false);
            if (leftAccent.HasValue)
            {
                var bar = new GameObject("LeftAccent", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                bar.transform.SetParent(go.transform, false);
                var bRt = bar.GetComponent<RectTransform>();
                bRt.anchorMin = Vector2.zero; bRt.anchorMax = new Vector2(0f, 1f);
                bRt.offsetMin = Vector2.zero; bRt.offsetMax = new Vector2(3f, 0f);
                bar.GetComponent<Image>().color = leftAccent.Value;
                bar.GetComponent<Image>().raycastTarget = false;
            }
            var t = MakeText(go.transform, "Title", 20, TextAnchor.UpperLeft, TextPrimary);
            t.text = title;
            t.rectTransform.anchorMin = new Vector2(0f, 0.44f); t.rectTransform.anchorMax = new Vector2(1f, 1f);
            t.rectTransform.offsetMin = new Vector2(20f, 0f); t.rectTransform.offsetMax = new Vector2(-16f, -10f);

            var s = MakeText(go.transform, "Sub", 13, TextAnchor.UpperLeft, TextSecondary);
            s.text = sub;
            s.fontStyle = FontStyle.Normal;
            s.rectTransform.anchorMin = new Vector2(0f, 0f); s.rectTransform.anchorMax = new Vector2(1f, 0.48f);
            s.rectTransform.offsetMin = new Vector2(20f, 8f); s.rectTransform.offsetMax = new Vector2(-16f, 0f);

            go.AddComponent<Button>().onClick.AddListener(() => onClick());
        }

        private static void AddCornerTicks(Transform parent, Color col)
        {
            Vector2[] anchors = { new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), new Vector2(0f, 0f) };
            float[] rots = { 0f, -90f, 180f, 90f };
            for (int i = 0; i < 4; i++)
            {
                var go = new GameObject($"Tick_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(parent, false);
                var rt = go.GetComponent<RectTransform>();
                rt.anchorMin = anchors[i]; rt.anchorMax = anchors[i];
                rt.pivot = anchors[i];
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(10f, 10f);
                rt.localRotation = Quaternion.Euler(0f, 0f, rots[i]);
                var img = go.GetComponent<Image>();
                img.sprite = ProceduralUISprites.CornerBracket;
                img.color = col;
                img.raycastTarget = false;
            }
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
