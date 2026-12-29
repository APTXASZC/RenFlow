using System;
using System.Collections.Generic;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Presentation;
using Nindoryu.Application.Queries;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Clans;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.Villages;
using Nindoryu.Presentation.Battle;
using Nindoryu.Presentation.Bootstrap;
using Nindoryu.Presentation.Portraits;
using UnityEngine;
using UnityEngine.UI;

namespace Nindoryu.Presentation.UI
{
    /// <summary>
    /// 《忍道流 / 忍界模拟器》东方暗黑幻想策略 RPG 主界面外壳。
    /// 严格遵循分层规范：仅消费只读 DTO 快照，所有状态变更经 GameHudPresenter / CommandDispatcher 提交。
    /// </summary>
    [RequireComponent(typeof(GameBootstrap))]
    public sealed class NindoryuWafuShell : MonoBehaviour, IGameHudView
    {
        private enum ShellTab
        {
            Hero = 0,
            Missions = 1,
            Clan = 2,
            Village = 3,
            WorldMap = 4,
            Battle = 5,
            History = 6
        }

        private enum HeroAttrTab
        {
            Base = 0,
            Combat = 1,
            Potential = 2,
            Hidden = 3
        }

        private enum HeroRightTab
        {
            Ops = 0,
            Skills = 1,
            Summon = 2
        }

        private enum ChronicleTab
        {
            Bio = 0,
            Growth = 1,
            World = 2
        }

        private struct StatBaseline
        {
            public EntityId HeroId;
            public int Body;
            public int Agility;
            public int Mind;
            public int Perception;
            public int ChakraPool;
            public int ChakraControl;
            public int MaxHp;
            public int MaxChakra;
            public int PhysicalAttack;
            public int NinjutsuAttack;
            public int PhysicalDefense;
            public int NinjutsuDefense;
            public double PowerScore;
        }

        [SerializeField] private string quickSaveSlot = "wafu_quick";

        private GameBootstrap _bootstrap;
        private GameHudPresenter _presenter;
        private UnityPortraitBridge _portraitBridge;
        private UnityBattlePresentationBridge _battleSink;

        private WafuUiFactory _ui;
        private WafuArtLoader _art;
        private ProceduralPortraitRenderer _portraitRenderer;
        private RectTransform _canvasRoot;
        private WafuTooltipSystem _tooltipSystem;
        private WafuRadarChartGraphic _radarGraphic;

        // 顶部栏引用
        private Text _topWorldTitle;
        private Text _topScaleText;
        private Text _topDateText;
        private Text _topWealthText;
        private Text _topSaveStatus;
        private Button _spdPauseBtn;
        private Button _spd1xBtn;
        private Button _spd4xBtn;
        private WafuPulseGlow _notifPulse;
        private GameObject _notifBadgeGo;
        private Text _notifBadgeTxt;

        // 左侧导航引用
        private readonly Dictionary<ShellTab, Image> _navBg = new Dictionary<ShellTab, Image>();
        private readonly Dictionary<ShellTab, Image> _navBar = new Dictionary<ShellTab, Image>();
        private readonly Dictionary<ShellTab, Image> _navIcon = new Dictionary<ShellTab, Image>();
        private readonly Dictionary<ShellTab, Text> _navLabel = new Dictionary<ShellTab, Text>();
        private readonly Dictionary<ShellTab, GameObject> _navBadgeGo = new Dictionary<ShellTab, GameObject>();
        private readonly Dictionary<ShellTab, Text> _navBadgeTxt = new Dictionary<ShellTab, Text>();
        private Text _railPopText;

        // 视图主机
        private GameObject _heroCenterRoot;
        private WafuCanvasFade _heroFade;
        private ScrollRect _pageScroll;
        private WafuCanvasFade _pageFade;
        private RectTransform _pageContent;
        private ProceduralWorldMapView _worldMapView;
        private WafuBattleBoardView _battleBoardView;

        // 主角中枢子引用（持久化结构，避免打字/滚动失焦）
        private RawImage _heroPortraitRaw;
        private RectTransform _heroTopLeftBadges;
        private RectTransform _heroPowerCrest;
        private RectTransform _heroBottomOverlay;
        private RectTransform _attrTabRow;
        private RectTransform _attrListContent;
        private RectTransform _rightTabRow;
        private ScrollRect _rightOpsScroll;
        private RectTransform _rightOpsContent;
        private WafuSkillCodexView _skillCodex;
        private RectTransform _chronicleTabRow;
        private RectTransform _chronicleContent;

        // 底部反馈条
        private Image _feedbackDot;
        private Text _feedbackText;

        private ShellTab _activeTab = ShellTab.Hero;
        private HeroAttrTab _attrTab = HeroAttrTab.Base;
        private HeroRightTab _rightTab = HeroRightTab.Ops;
        private ChronicleTab _chronicleTab = ChronicleTab.Bio;

        private GameHudSnapshotDto _snapshot;
        private StatBaseline _baseline;
        private bool _hasBaseline;
        private string _lastFeedback = "已就绪 · 全部指令经 CommandDispatcher 执行，数据零伪造。";
        private bool _lastFeedbackOk = true;
        private string _saveStatusLabel = "未保存";
        private int _taxSliderValue = 100;

        private void Start()
        {
            _bootstrap = GetComponent<GameBootstrap>();
            _portraitBridge = GetComponent<UnityPortraitBridge>() ?? gameObject.AddComponent<UnityPortraitBridge>();
            _battleSink = GetComponent<UnityBattlePresentationBridge>() ?? gameObject.AddComponent<UnityBattlePresentationBridge>();

            UnityHudViewBridge oldBridge = GetComponent<UnityHudViewBridge>();
            if (oldBridge != null)
            {
                oldBridge.ShowDebugOverlay = false;
            }

            _ui = new WafuUiFactory();
            _art = new WafuArtLoader();
            _portraitRenderer = new ProceduralPortraitRenderer();

            BuildChrome();

            if (_bootstrap != null && _bootstrap.Session != null)
            {
                _worldMapView.Initialize(_ui, _bootstrap.Session, DispatchResultFeedback, _art.WorldMapParchmentTexture);
                _battleBoardView.Initialize(_ui, _bootstrap.Session, _battleSink, DispatchResultFeedback);
                _presenter = _bootstrap.CreateHudPresenter(this);
            }
        }

        private void OnDestroy()
        {
            if (_presenter != null)
            {
                _presenter.Dispose();
                _presenter = null;
            }
            if (_portraitRenderer != null)
            {
                _portraitRenderer.Dispose();
                _portraitRenderer = null;
            }
            if (_art != null)
            {
                _art.Dispose();
                _art = null;
            }
            if (_canvasRoot != null)
            {
                Destroy(_canvasRoot.gameObject);
                _canvasRoot = null;
            }
            if (_ui != null)
            {
                _ui.Dispose();
                _ui = null;
            }
        }

        public void Render(GameHudSnapshotDto snapshot)
        {
            _snapshot = snapshot;
            if (snapshot == null || _ui == null) return;

            if (snapshot.HeroPortrait != null)
            {
                if (_portraitBridge != null) _portraitBridge.Apply(snapshot.HeroPortrait);
                Texture2D pTex = _art != null
                    ? _art.ResolvePortrait(snapshot.HeroPortrait, _portraitRenderer)
                    : _portraitRenderer.RenderPortrait(snapshot.HeroPortrait);
                if (_heroPortraitRaw != null && pTex != null)
                {
                    _heroPortraitRaw.texture = pTex;
                    AspectRatioFitter arf = _heroPortraitRaw.GetComponent<AspectRatioFitter>();
                    if (arf != null && pTex.height > 0)
                    {
                        arf.aspectRatio = (float)pTex.width / pTex.height;
                    }
                }
            }
            if (snapshot.ManagedVillage != null)
            {
                _taxSliderValue = snapshot.ManagedVillage.TaxRatePermille;
            }

            if (snapshot.HeroSheet != null)
            {
                if (!_hasBaseline || _baseline.HeroId != snapshot.HeroSheet.Id)
                {
                    CaptureBaseline(snapshot.HeroSheet);
                }
            }

            UpdateChrome();
            RefreshCurrentView(playFade: false);
        }

        public void ShowCommandFeedback(CommandResult result)
        {
            _lastFeedbackOk = result.Success;
            _lastFeedback = result.Success
                ? "成功 · " + result.Message
                : "拒绝 (" + result.ErrorCode + ") · " + result.Message;
            UpdateFeedbackBar();
        }

        private void DispatchResultFeedback(CommandResult result)
        {
            ShowCommandFeedback(result);
            if (_presenter != null) _presenter.Refresh();
        }

        private void CaptureBaseline(CharacterSheetDto h)
        {
            _hasBaseline = true;
            _baseline = new StatBaseline
            {
                HeroId = h.Id,
                Body = h.Body,
                Agility = h.Agility,
                Mind = h.Mind,
                Perception = h.Perception,
                ChakraPool = h.ChakraPool,
                ChakraControl = h.ChakraControl,
                MaxHp = h.MaxHp,
                MaxChakra = h.MaxChakra,
                PhysicalAttack = h.PhysicalAttack,
                NinjutsuAttack = h.NinjutsuAttack,
                PhysicalDefense = h.PhysicalDefense,
                NinjutsuDefense = h.NinjutsuDefense,
                PowerScore = h.PowerScore
            };
        }

        private void BuildChrome()
        {
            _canvasRoot = _ui.CreateCanvasRoot("[NindoryuWafuCanvas]");

            // 主背景：真实手绘隐村暗景 + 克制暗墨压暗层 + 宣纸纹理 + 漂浮暗金微尘
            Image baseFill = _ui.CreatePanel(_canvasRoot, "BackdropBase", WafuPalette.BgCanvas, _ui.SolidSprite, false, false);
            WafuUiFactory.StretchFill(baseFill.rectTransform);

            if (_art != null && _art.MainBackgroundTexture != null)
            {
                GameObject bgRawGo = new GameObject("SanctuaryBg", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
                bgRawGo.transform.SetParent(_canvasRoot, false);
                RawImage bgRaw = bgRawGo.GetComponent<RawImage>();
                bgRaw.texture = _art.MainBackgroundTexture;
                bgRaw.color = new Color(1f, 1f, 1f, 0.56f);
                bgRaw.raycastTarget = false;
                WafuUiFactory.StretchFill(bgRaw.rectTransform);
                AspectRatioFitter bgArf = bgRawGo.GetComponent<AspectRatioFitter>();
                bgArf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                bgArf.aspectRatio = (float)_art.MainBackgroundTexture.width / Mathf.Max(1, _art.MainBackgroundTexture.height);
            }

            Image veil = _ui.CreatePanel(_canvasRoot, "AtmosphericVeil", new Color(0.043f, 0.063f, 0.094f, 0.52f), _ui.SolidSprite, false, false);
            WafuUiFactory.StretchFill(veil.rectTransform);

            if (_art != null && _art.WashiGrainSprite != null)
            {
                Image grain = _ui.CreatePanel(_canvasRoot, "WashiGrain", new Color(1f, 1f, 1f, 0.65f), _art.WashiGrainSprite, false, false);
                grain.type = Image.Type.Tiled;
                WafuUiFactory.StretchFill(grain.rectTransform);
            }

            RectTransform motesLayer = _ui.CreateContainer(_canvasRoot, "AmbientMotes");
            WafuUiFactory.StretchFill(motesLayer);
            motesLayer.gameObject.AddComponent<WafuAmbientMotes>().Initialize(_ui, 24);

            // 顶部极细鎏金饰线
            Image topLine = _ui.CreatePanel(_canvasRoot, "TopAccentLine", WafuPalette.WithAlpha(WafuPalette.AccentGold, 0.72f), _ui.SolidSprite, false, false);
            topLine.rectTransform.anchorMin = new Vector2(0f, 1f);
            topLine.rectTransform.anchorMax = new Vector2(1f, 1f);
            topLine.rectTransform.pivot = new Vector2(0.5f, 1f);
            topLine.rectTransform.sizeDelta = new Vector2(0f, 2f);

            // 顶栏（56px）
            BuildTopBar();

            // 左侧导航栏（194px）
            BuildLeftRail();

            // 主工作区
            RectTransform workspace = _ui.CreateContainer(_canvasRoot, "Workspace");
            WafuUiFactory.StretchFill(workspace, left: 206f, bottom: 38f, right: 12f, top: 68f);

            // 1. 主角中枢持久化视图（零无意义空白，全屏比例自适应）
            RectTransform heroHost = _ui.CreateContainer(workspace, "HeroCommandCenter");
            WafuUiFactory.StretchFill(heroHost);
            _heroFade = heroHost.gameObject.AddComponent<WafuCanvasFade>();
            _heroCenterRoot = heroHost.gameObject;
            BuildHeroCommandCenterSkeleton(heroHost);

            // 2. 通用滚动页容器（Missions / Clan / Village / History）
            _pageScroll = _ui.CreateScrollView(workspace, "PageScroll", spacing: 12f, padding: 2);
            WafuUiFactory.StretchFill(_pageScroll.GetComponent<RectTransform>());
            _pageFade = _pageScroll.gameObject.AddComponent<WafuCanvasFade>();
            _pageContent = _pageScroll.content;
            _pageScroll.gameObject.SetActive(false);

            // 3. 大地图视图
            RectTransform mapHost = _ui.CreateContainer(workspace, "WorldMapViewHost");
            WafuUiFactory.StretchFill(mapHost);
            _worldMapView = mapHost.gameObject.AddComponent<ProceduralWorldMapView>();
            mapHost.gameObject.SetActive(false);

            // 4. SRPG 战棋视图
            RectTransform battleHost = _ui.CreateContainer(workspace, "BattleBoardViewHost");
            WafuUiFactory.StretchFill(battleHost);
            _battleBoardView = battleHost.gameObject.AddComponent<WafuBattleBoardView>();
            battleHost.gameObject.SetActive(false);

            // 底部轻量反馈状态条（28px）
            BuildFooterBar();

            // 全局悬浮提示系统（始终置于最顶层）
            RectTransform ttGo = _ui.CreateContainer(_canvasRoot, "TooltipLayer");
            _tooltipSystem = ttGo.gameObject.AddComponent<WafuTooltipSystem>();
            _tooltipSystem.Initialize(_ui, _canvasRoot);
        }

        private void BuildTopBar()
        {
            Image topBar = _ui.CreatePanel(_canvasRoot, "TopHeader", WafuPalette.BgSecondary, _ui.SolidSprite, false, false);
            topBar.rectTransform.anchorMin = new Vector2(0f, 1f);
            topBar.rectTransform.anchorMax = new Vector2(1f, 1f);
            topBar.rectTransform.pivot = new Vector2(0.5f, 1f);
            topBar.rectTransform.anchoredPosition = new Vector2(0f, -2f);
            topBar.rectTransform.sizeDelta = new Vector2(0f, 56f);

            Image bottomHair = _ui.CreatePanel(topBar.transform, "BottomHairline", WafuPalette.Hairline, _ui.SolidSprite, false, false);
            bottomHair.rectTransform.anchorMin = Vector2.zero;
            bottomHair.rectTransform.anchorMax = new Vector2(1f, 0f);
            bottomHair.rectTransform.pivot = new Vector2(0.5f, 0f);
            bottomHair.rectTransform.sizeDelta = new Vector2(0f, 1f);
            WafuUiFactory.IgnoreLayout(bottomHair.gameObject);

            HorizontalLayoutGroup hlg = _ui.AddHorizontalLayout(topBar.gameObject, 10f, new RectOffset(14, 14, 6, 6), TextAnchor.MiddleLeft, false, false);
            hlg.childForceExpandWidth = false;

            // 忍道朱砂方印 Logo
            Image seal = _ui.CreatePanel(topBar.transform, "Seal", WafuPalette.AccentVermilion, _ui.RoundedCardSprite, true, false);
            WafuUiFactory.SetLayout(seal.gameObject, minW: 36f, prefW: 36f, minH: 36f, prefH: 36f);
            Image sealBorder = _ui.CreatePanel(seal.transform, "B", WafuPalette.BorderGold, _ui.RoundedBorderSprite, true, false);
            WafuUiFactory.StretchFill(sealBorder.rectTransform);
            WafuUiFactory.IgnoreLayout(sealBorder.gameObject);
            Text sealTxt = _ui.CreateText(seal.transform, "G", "忍", 20, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleCenter, false);
            WafuUiFactory.StretchFill(sealTxt.rectTransform);

            RectTransform titleCol = _ui.CreateContainer(topBar.transform, "TitleBlock");
            _ui.AddVerticalLayout(titleCol.gameObject, 0f);
            _topWorldTitle = _ui.CreateText(titleCol, "WorldTitle", "忍道流 · 忍界模拟器", WafuType.H3, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            _topScaleText = _ui.CreateText(titleCol, "Scale", "加载中...", WafuType.Micro, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleLeft, false);
            WafuUiFactory.SetLayout(titleCol.gameObject, minW: 190f, prefW: 220f);

            // 日期读数（鎏金）
            Image dateBox = _ui.CreatePanel(topBar.transform, "DateBox", WafuPalette.BgInset, _ui.RoundedCardSprite, true, false);
            WafuUiFactory.SetLayout(dateBox.gameObject, minW: 120f, prefW: 132f, minH: 32f, prefH: 32f);
            _topDateText = _ui.CreateText(dateBox.transform, "DateTxt", "—", WafuType.Label, WafuPalette.AccentGold, FontStyle.Bold, TextAnchor.MiddleCenter, false);
            WafuUiFactory.StretchFill(_topDateText.rectTransform, 6f, 0f, 6f, 0f);

            // 实时倍速控制
            _spdPauseBtn = _ui.CreateButton(topBar.transform, "SpdPause", "暂停", WafuPalette.BgElevated, WafuPalette.TextPrimary, () => SetSimSpeed(0f), WafuType.Caption, 30f, 52f);
            _spd1xBtn = _ui.CreateButton(topBar.transform, "Spd1x", "1×", WafuPalette.BgElevated, WafuPalette.TextSecondary, () => SetSimSpeed(1f), WafuType.Caption, 30f, 44f);
            _spd4xBtn = _ui.CreateButton(topBar.transform, "Spd4x", "4×", WafuPalette.BgElevated, WafuPalette.TextSecondary, () => SetSimSpeed(4f), WafuType.Caption, 30f, 44f);

            _ui.CreateButton(topBar.transform, "Adv1", "+1日", WafuPalette.BgPanel, WafuPalette.TextSecondary, () => _presenter?.AdvanceDays(1), WafuType.Caption, 30f, 50f);
            _ui.CreateButton(topBar.transform, "Adv30", "+30日", WafuPalette.BgPanel, WafuPalette.TextSecondary, () => _presenter?.AdvanceDays(30), WafuType.Caption, 30f, 56f);
            _ui.CreateButton(topBar.transform, "Adv360", "+1年", WafuPalette.BgPanel, WafuPalette.AccentGold, () => _presenter?.AdvanceDays(360), WafuType.Caption, 30f, 50f);

            RectTransform spacer = _ui.CreateContainer(topBar.transform, "Spacer");
            WafuUiFactory.SetLayout(spacer.gameObject, flexW: 1f);

            // 资源条（个人 / 忍族 / 忍村）
            _topWealthText = _ui.CreateText(topBar.transform, "WealthStrip", "—", WafuType.Caption, WafuPalette.TextSecondary, FontStyle.Bold, TextAnchor.MiddleRight, false);
            WafuUiFactory.SetLayout(_topWealthText.gameObject, minW: 180f);

            // 通知徽章按钮（直达任务与事件）
            Image notifImg = _ui.CreatePanel(topBar.transform, "NotifBtn", WafuPalette.BgPanel, _ui.RoundedPillSprite, true, true);
            WafuUiFactory.SetLayout(notifImg.gameObject, minW: 72f, prefW: 76f, minH: 30f, prefH: 30f);
            _notifPulse = notifImg.gameObject.AddComponent<WafuPulseGlow>();
            _notifPulse.PulseEnabled = false;
            Button notifBtn = notifImg.gameObject.AddComponent<Button>();
            notifBtn.targetGraphic = notifImg;
            notifBtn.onClick.AddListener(() => SwitchTab(ShellTab.Missions));
            _ui.AddHorizontalLayout(notifImg.gameObject, 5f, new RectOffset(10, 10, 0, 0), TextAnchor.MiddleCenter, false, false);
            _ui.CreateIcon(notifImg.transform, _ui.Icons.Get(WafuIconId.Missions), WafuPalette.AccentGold, 14f);
            _notifBadgeTxt = _ui.CreateText(notifImg.transform, "Count", "0", WafuType.Caption, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleCenter, false);
            _notifBadgeGo = notifImg.gameObject;

            // 大世界切换 & 存读档
            _ui.CreateButton(topBar.transform, "MacroBtn", "五国大世界", WafuPalette.AccentVermilion, WafuPalette.TextPrimary, () => RestartWorld(20261228, true, 10), WafuType.Caption, 30f, 92f);
            _ui.CreateButton(topBar.transform, "SaveBtn", "存档", WafuPalette.BgElevated, WafuPalette.GoodJade, () =>
            {
                _presenter?.SaveSlot(quickSaveSlot);
                _saveStatusLabel = "已保存 " + DateTime.Now.ToString("HH:mm");
                UpdateChrome();
            }, WafuType.Caption, 30f, 52f);
            _ui.CreateButton(topBar.transform, "LoadBtn", "读档", WafuPalette.BgElevated, WafuPalette.ChakraBlue, () =>
            {
                try
                {
                    _bootstrap.LoadSlot(quickSaveSlot);
                    _hasBaseline = false;
                    RebindAfterWorldSwap();
                    _saveStatusLabel = "已读档 " + DateTime.Now.ToString("HH:mm");
                    ShowCommandFeedback(CommandResult.Ok("已读取存档槽位: " + quickSaveSlot));
                    UpdateChrome();
                }
                catch (Exception ex)
                {
                    ShowCommandFeedback(CommandResult.Fail("LOAD_FAILED", ex.Message));
                }
            }, WafuType.Caption, 30f, 52f);
            _topSaveStatus = _ui.CreateText(topBar.transform, "SaveState", _saveStatusLabel, WafuType.Micro, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleRight, false);
            WafuUiFactory.SetLayout(_topSaveStatus.gameObject, minW: 72f, prefW: 80f);
        }

        private void SetSimSpeed(float mult)
        {
            if (_bootstrap == null) return;
            _bootstrap.SetSimulationSpeed(mult);
            UpdateSpeedButtons();
        }

        private void UpdateSpeedButtons()
        {
            if (_bootstrap == null) return;
            bool paused = _bootstrap.IsPaused || _bootstrap.TimeScaleMultiplier <= 0.01f;
            bool fast = !paused && _bootstrap.TimeScaleMultiplier >= 2.5f;
            bool normal = !paused && !fast;

            StyleSpeedBtn(_spdPauseBtn, paused, WafuPalette.AccentGold);
            StyleSpeedBtn(_spd1xBtn, normal, WafuPalette.GoodJade);
            StyleSpeedBtn(_spd4xBtn, fast, WafuPalette.AccentVermilion);
        }

        private static void StyleSpeedBtn(Button btn, bool active, Color accent)
        {
            if (btn == null) return;
            Image img = btn.GetComponent<Image>();
            Color bg = active ? WafuPalette.WithAlpha(accent, 0.24f) : WafuPalette.BgElevated;
            ColorBlock cb = btn.colors;
            cb.normalColor = bg;
            cb.highlightedColor = Color.Lerp(bg, Color.white, 0.10f);
            btn.colors = cb;
            if (img != null) img.color = Color.white;
            Text t = btn.GetComponentInChildren<Text>();
            if (t != null) t.color = active ? accent : WafuPalette.TextSecondary;
        }

        private void BuildLeftRail()
        {
            Image rail = _ui.CreatePanel(_canvasRoot, "NavRail", WafuPalette.BgSecondary, _ui.SolidSprite, false, false);
            rail.rectTransform.anchorMin = new Vector2(0f, 0f);
            rail.rectTransform.anchorMax = new Vector2(0f, 1f);
            rail.rectTransform.pivot = new Vector2(0f, 0.5f);
            rail.rectTransform.offsetMin = new Vector2(0f, 28f);
            rail.rectTransform.offsetMax = new Vector2(194f, -58f);

            Image rightHair = _ui.CreatePanel(rail.transform, "RightHairline", WafuPalette.Hairline, _ui.SolidSprite, false, false);
            rightHair.rectTransform.anchorMin = new Vector2(1f, 0f);
            rightHair.rectTransform.anchorMax = new Vector2(1f, 1f);
            rightHair.rectTransform.pivot = new Vector2(1f, 0.5f);
            rightHair.rectTransform.sizeDelta = new Vector2(1f, 0f);
            WafuUiFactory.IgnoreLayout(rightHair.gameObject);

            VerticalLayoutGroup vlg = _ui.AddVerticalLayout(rail.gameObject, 4f, new RectOffset(10, 10, 16, 12), TextAnchor.UpperLeft, true, false);
            vlg.childForceExpandHeight = false;

            _ui.CreateText(rail.transform, "NavCat", "  忍界总览", WafuType.Micro, WafuPalette.TextMuted, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            CreateNavButton(rail.transform, ShellTab.Hero, "主角", WafuIconId.Hero);
            CreateNavButton(rail.transform, ShellTab.Missions, "任务与事件", WafuIconId.Missions);
            CreateNavButton(rail.transform, ShellTab.Clan, "忍族", WafuIconId.Clan);
            CreateNavButton(rail.transform, ShellTab.Village, "忍村", WafuIconId.Village);

            RectTransform gap = _ui.CreateContainer(rail.transform, "Gap");
            WafuUiFactory.SetLayout(gap.gameObject, minH: 10f, prefH: 10f);
            _ui.CreateText(rail.transform, "NavCat2", "  沙盘与典籍", WafuType.Micro, WafuPalette.TextMuted, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            CreateNavButton(rail.transform, ShellTab.WorldMap, "世界地图", WafuIconId.Map);
            CreateNavButton(rail.transform, ShellTab.Battle, "SRPG 战斗", WafuIconId.Battle);
            CreateNavButton(rail.transform, ShellTab.History, "历史档案", WafuIconId.History);

            RectTransform spacer = _ui.CreateContainer(rail.transform, "RailSpacer");
            WafuUiFactory.SetLayout(spacer.gameObject, flexH: 1f);

            RectTransform popCard = _ui.CreateCard(rail.transform, "WorldPopCard", WafuPalette.BgPanel, null, padding: 10, spacing: 3f);
            _ui.CreateText(popCard, "Lbl", "忍界动态规模", WafuType.Micro, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleLeft, false);
            _railPopText = _ui.CreateText(popCard, "Val", "—", WafuType.Caption, WafuPalette.AccentGold, FontStyle.Bold, TextAnchor.MiddleLeft, true);
        }

        private void CreateNavButton(Transform parent, ShellTab tab, string label, WafuIconId iconId)
        {
            Image bg = _ui.CreatePanel(parent, "Nav_" + tab, Color.clear, _ui.RoundedCardSprite, true, true);
            WafuUiFactory.SetLayout(bg.gameObject, minH: 40f, prefH: 40f);
            Button btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => SwitchTab(tab));
            bg.gameObject.AddComponent<WafuInteractiveFeedback>().HoverScale = 1.012f;

            Image activeBar = _ui.CreatePanel(bg.transform, "ActiveBar", WafuPalette.AccentGold, _ui.RoundedPillSprite, true, false);
            activeBar.rectTransform.anchorMin = new Vector2(0f, 0.22f);
            activeBar.rectTransform.anchorMax = new Vector2(0f, 0.78f);
            activeBar.rectTransform.pivot = new Vector2(0f, 0.5f);
            activeBar.rectTransform.anchoredPosition = new Vector2(2f, 0f);
            activeBar.rectTransform.sizeDelta = new Vector2(3f, 0f);
            WafuUiFactory.IgnoreLayout(activeBar.gameObject);

            HorizontalLayoutGroup hlg = _ui.AddHorizontalLayout(bg.gameObject, 10f, new RectOffset(14, 10, 0, 0), TextAnchor.MiddleLeft, false, false);
            hlg.childForceExpandWidth = false;

            Image ico = _ui.CreateIcon(bg.transform, _ui.Icons.Get(iconId), WafuPalette.TextMuted, 17f);
            Text lbl = _ui.CreateText(bg.transform, "Label", label, WafuType.Body, WafuPalette.TextSecondary, FontStyle.Normal, TextAnchor.MiddleLeft, false);
            WafuUiFactory.SetLayout(lbl.gameObject, flexW: 1f);

            Image badge = _ui.CreatePanel(bg.transform, "Badge", WafuPalette.AccentVermilion, _ui.RoundedPillSprite, true, false);
            WafuUiFactory.SetLayout(badge.gameObject, minW: 20f, prefW: 24f, minH: 18f, prefH: 18f);
            Text bTxt = _ui.CreateText(badge.transform, "Count", "0", 10, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleCenter, false);
            WafuUiFactory.StretchFill(bTxt.rectTransform);
            badge.gameObject.SetActive(false);

            _navBg[tab] = bg;
            _navBar[tab] = activeBar;
            _navIcon[tab] = ico;
            _navLabel[tab] = lbl;
            _navBadgeGo[tab] = badge.gameObject;
            _navBadgeTxt[tab] = bTxt;
        }

        private void BuildHeroCommandCenterSkeleton(RectTransform host)
        {
            VerticalLayoutGroup rootVlg = _ui.AddVerticalLayout(host.gameObject, 10f, null, TextAnchor.UpperLeft, true, false);
            rootVlg.childForceExpandHeight = false;

            // 上半部主区：左右黄金比例双栏（中央人物展示+属性 + 右侧战术操作台）
            RectTransform upperRow = _ui.CreateContainer(host, "UpperRow");
            WafuUiFactory.SetLayout(upperRow.gameObject, flexH: 1f, minH: 420f);
            HorizontalLayoutGroup uhlg = _ui.AddHorizontalLayout(upperRow.gameObject, 12f, null, TextAnchor.UpperLeft, false, true);
            uhlg.childForceExpandHeight = true;

            // —— 中央人物展示与属性柱 ——
            Image centerCol = _ui.CreatePanel(upperRow, "CharacterShowcase", WafuPalette.WithAlpha(WafuPalette.BgSecondary, 0.88f), _ui.RoundedCardSprite, true, false);
            WafuUiFactory.SetLayout(centerCol.gameObject, flexW: 0.49f, flexH: 1f, minW: 440f);
            VerticalLayoutGroup cVlg = _ui.AddVerticalLayout(centerCol.gameObject, 6f, new RectOffset(0, 0, 0, 8), TextAnchor.UpperLeft, true, false);
            cVlg.childForceExpandHeight = false;

            // 独立立绘舞台（完整半身像不裁切头顶 + 呼吸微动 + 鎏金角饰 + 底部渐隐承载人物名牌）
            Image stage = _ui.CreatePanel(centerCol.transform, "PortraitStage", WafuPalette.WithAlpha(WafuPalette.BgCanvas, 0.72f), _ui.RoundedCardSprite, true, false);
            WafuUiFactory.SetLayout(stage.gameObject, flexH: 0.59f, minH: 310f);
            stage.gameObject.AddComponent<RectMask2D>();

            GameObject rawGo = new GameObject("PortraitRaw", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter), typeof(WafuPortraitBreath));
            rawGo.transform.SetParent(stage.transform, false);
            _heroPortraitRaw = rawGo.GetComponent<RawImage>();
            _heroPortraitRaw.texture = _portraitRenderer.Texture;
            _heroPortraitRaw.raycastTarget = false;
            WafuUiFactory.StretchFill(_heroPortraitRaw.rectTransform, 0f, 0f, 0f, 0f);
            AspectRatioFitter pArf = rawGo.GetComponent<AspectRatioFitter>();
            pArf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            pArf.aspectRatio = 0.75f;

            // 精致鎏金和风四角饰纹
            if (_art != null && _art.CornerOrnamentSprite != null)
            {
                AddCornerOrnament(stage.transform, new Vector2(0f, 1f), new Vector2(8f, -8f), 0f);
                AddCornerOrnament(stage.transform, new Vector2(1f, 1f), new Vector2(-8f, -8f), -90f);
            }

            // 底部暗墨无缝渐隐层
            Image vig = _ui.CreatePanel(stage.transform, "BottomVignette", Color.white, _ui.BottomVignetteSprite, false, false);
            vig.rectTransform.anchorMin = new Vector2(0f, 0f);
            vig.rectTransform.anchorMax = new Vector2(1f, 0.42f);
            vig.rectTransform.offsetMin = Vector2.zero;
            vig.rectTransform.offsetMax = Vector2.zero;

            // 左上血统/属性角标
            _heroTopLeftBadges = _ui.CreateContainer(stage.transform, "TopLeftBadges");
            _heroTopLeftBadges.anchorMin = new Vector2(0f, 1f);
            _heroTopLeftBadges.anchorMax = new Vector2(0.7f, 1f);
            _heroTopLeftBadges.pivot = new Vector2(0f, 1f);
            _heroTopLeftBadges.anchoredPosition = new Vector2(14f, -12f);
            _heroTopLeftBadges.sizeDelta = new Vector2(0f, 30f);
            _ui.AddHorizontalLayout(_heroTopLeftBadges.gameObject, 6f, null, TextAnchor.MiddleLeft, false, false);

            // 右上实力评级印章
            _heroPowerCrest = _ui.CreateContainer(stage.transform, "PowerCrest");
            _heroPowerCrest.anchorMin = new Vector2(1f, 1f);
            _heroPowerCrest.anchorMax = new Vector2(1f, 1f);
            _heroPowerCrest.pivot = new Vector2(1f, 1f);
            _heroPowerCrest.anchoredPosition = new Vector2(-14f, -12f);
            _heroPowerCrest.sizeDelta = new Vector2(118f, 62f);

            // 底部浮层（名称 / 身份 / 忍族 / 当前状态 / 叛逃操作）
            _heroBottomOverlay = _ui.CreateContainer(stage.transform, "BottomOverlay");
            _heroBottomOverlay.anchorMin = new Vector2(0f, 0f);
            _heroBottomOverlay.anchorMax = new Vector2(1f, 0f);
            _heroBottomOverlay.pivot = new Vector2(0.5f, 0f);
            _heroBottomOverlay.anchoredPosition = new Vector2(0f, 8f);
            _heroBottomOverlay.sizeDelta = new Vector2(-28f, 108f);
            _ui.AddVerticalLayout(_heroBottomOverlay.gameObject, 4f, null, TextAnchor.LowerLeft, true, false);

            // 底部 4 标签属性区（紧凑零截断）
            _attrTabRow = _ui.CreateContainer(centerCol.transform, "AttrTabRow");
            _ui.AddHorizontalLayout(_attrTabRow.gameObject, 2f, new RectOffset(12, 12, 0, 0), TextAnchor.MiddleLeft, true, false);
            WafuUiFactory.SetLayout(_attrTabRow.gameObject, minH: 30f, prefH: 30f);

            ScrollRect attrScroll = _ui.CreateScrollView(centerCol.transform, "AttrScroll", spacing: 4f, padding: 10);
            WafuUiFactory.SetLayout(attrScroll.gameObject, flexH: 0.41f, minH: 195f);
            _attrListContent = attrScroll.content;

            // —— 右侧战术操作台（修炼与动态 / 忍术秘卷 / 通灵与血脉） ——
            Image rightCol = _ui.CreatePanel(upperRow, "TacticalDeck", WafuPalette.WithAlpha(WafuPalette.BgPanel, 0.88f), _ui.RoundedCardSprite, true, false);
            WafuUiFactory.SetLayout(rightCol.gameObject, flexW: 0.51f, flexH: 1f, minW: 430f);
            VerticalLayoutGroup rVlg = _ui.AddVerticalLayout(rightCol.gameObject, 8f, new RectOffset(14, 14, 10, 12), TextAnchor.UpperLeft, true, false);
            rVlg.childForceExpandHeight = false;

            _rightTabRow = _ui.CreateContainer(rightCol.transform, "RightTabRow");
            _ui.AddHorizontalLayout(_rightTabRow.gameObject, 2f, null, TextAnchor.MiddleLeft, true, false);
            WafuUiFactory.SetLayout(_rightTabRow.gameObject, minH: 34f, prefH: 34f);

            _rightOpsScroll = _ui.CreateScrollView(rightCol.transform, "RightOpsScroll", spacing: 10f, padding: 2);
            WafuUiFactory.SetLayout(_rightOpsScroll.gameObject, flexH: 1f, minH: 200f);
            _rightOpsContent = _rightOpsScroll.content;

            // 持久化忍术秘卷组件（保证输入搜索时绝不重建失焦）
            RectTransform codexHost = _ui.CreateContainer(rightCol.transform, "SkillCodexHost");
            WafuUiFactory.SetLayout(codexHost.gameObject, flexH: 1f, minH: 200f);
            _skillCodex = codexHost.gameObject.AddComponent<WafuSkillCodexView>();
            _skillCodex.Initialize(_ui, cmd => _presenter?.Dispatch(cmd));
            codexHost.gameObject.SetActive(false);

            // 底部紧凑编年史播报条（40px，消灭大面积空黑框，完整档案一键直达）
            Image dock = _ui.CreatePanel(host, "ChronicleTickerBar", WafuPalette.WithAlpha(WafuPalette.BgSecondary, 0.90f), _ui.RoundedCardSprite, true, false);
            WafuUiFactory.SetLayout(dock.gameObject, minH: 40f, prefH: 40f);
            Image dockHair = _ui.CreatePanel(dock.transform, "TopHair", WafuPalette.Hairline, _ui.SolidSprite, false, false);
            dockHair.rectTransform.anchorMin = new Vector2(0f, 1f);
            dockHair.rectTransform.anchorMax = new Vector2(1f, 1f);
            dockHair.rectTransform.pivot = new Vector2(0.5f, 1f);
            dockHair.rectTransform.sizeDelta = new Vector2(0f, 1f);
            WafuUiFactory.IgnoreLayout(dockHair.gameObject);

            HorizontalLayoutGroup dHlg = _ui.AddHorizontalLayout(dock.gameObject, 8f, new RectOffset(12, 12, 4, 4), TextAnchor.MiddleLeft, false, false);
            dHlg.childForceExpandWidth = false;

            _chronicleTabRow = _ui.CreateContainer(dock.transform, "ChronicleHeader");
            _ui.AddHorizontalLayout(_chronicleTabRow.gameObject, 2f, null, TextAnchor.MiddleLeft, false, false);
            WafuUiFactory.SetLayout(_chronicleTabRow.gameObject, minW: 196f, prefW: 204f, minH: 26f, prefH: 26f);

            _chronicleContent = _ui.CreateContainer(dock.transform, "ChronicleTickerText");
            _ui.AddHorizontalLayout(_chronicleContent.gameObject, 8f, null, TextAnchor.MiddleLeft, false, false);
            WafuUiFactory.SetLayout(_chronicleContent.gameObject, flexW: 1f, minH: 26f, prefH: 26f);

            _ui.CreateButton(dock.transform, "OpenHist", "完整档案 →", Color.clear, WafuPalette.AccentGold, () => SwitchTab(ShellTab.History), WafuType.Micro, 26f, 96f);
        }

        private void AddCornerOrnament(Transform parent, Vector2 anchor, Vector2 offset, float rotZ)
        {
            if (_art == null || _art.CornerOrnamentSprite == null) return;
            Image c = _ui.CreatePanel(parent, "Corner", WafuPalette.WithAlpha(WafuPalette.AccentGold, 0.72f), _art.CornerOrnamentSprite, false, false);
            RectTransform rt = c.rectTransform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = offset;
            rt.sizeDelta = new Vector2(26f, 26f);
            rt.localEulerAngles = new Vector3(0f, 0f, rotZ);
        }

        private void BuildFooterBar()
        {
            Image footer = _ui.CreatePanel(_canvasRoot, "FooterBar", WafuPalette.BgSecondary, _ui.SolidSprite, false, false);
            footer.rectTransform.anchorMin = new Vector2(0f, 0f);
            footer.rectTransform.anchorMax = new Vector2(1f, 0f);
            footer.rectTransform.pivot = new Vector2(0.5f, 0f);
            footer.rectTransform.sizeDelta = new Vector2(0f, 28f);

            Image fHair = _ui.CreatePanel(footer.transform, "TopHair", WafuPalette.Hairline, _ui.SolidSprite, false, false);
            fHair.rectTransform.anchorMin = new Vector2(0f, 1f);
            fHair.rectTransform.anchorMax = new Vector2(1f, 1f);
            fHair.rectTransform.pivot = new Vector2(0.5f, 1f);
            fHair.rectTransform.sizeDelta = new Vector2(0f, 1f);
            WafuUiFactory.IgnoreLayout(fHair.gameObject);

            _ui.AddHorizontalLayout(footer.gameObject, 8f, new RectOffset(16, 16, 2, 2), TextAnchor.MiddleLeft, false, false);
            _feedbackDot = _ui.CreatePanel(footer.transform, "Dot", WafuPalette.GoodJade, _ui.CircleSprite, false, false);
            WafuUiFactory.SetLayout(_feedbackDot.gameObject, minW: 8f, prefW: 8f, minH: 8f, prefH: 8f);
            _feedbackText = _ui.CreateText(footer.transform, "Feedback", _lastFeedback, WafuType.Micro, WafuPalette.GoodJade, FontStyle.Normal, TextAnchor.MiddleLeft, false);
            WafuUiFactory.SetLayout(_feedbackText.gameObject, flexW: 1f);
            _ui.CreateText(footer.transform, "ArchTag", "东方暗黑幻想设计体系 · 只读 DTO 驱动", WafuType.Micro, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleRight, false);
        }

        private void SwitchTab(ShellTab tab)
        {
            _activeTab = tab;
            UpdateNavHighlights();
            RefreshCurrentView(playFade: true);
        }

        private void RestartWorld(int seed, bool macroWorld, int historyYears)
        {
            if (_bootstrap == null) return;
            _bootstrap.StartNewWorldPreset(seed, macroWorld, historyYears);
            _hasBaseline = false;
            RebindAfterWorldSwap();
        }

        private void RebindAfterWorldSwap()
        {
            if (_presenter != null) _presenter.Dispose();
            if (_worldMapView != null) _worldMapView.RebindSession(_bootstrap.Session);
            if (_battleBoardView != null) _battleBoardView.RebindSession(_bootstrap.Session);
            _presenter = _bootstrap.CreateHudPresenter(this);
        }

        private void UpdateChrome()
        {
            if (_snapshot == null) return;
            WorldSummaryDto ws = _snapshot.WorldSummary;
            if (ws != null)
            {
                _topWorldTitle.text = ws.WorldName;
                _topDateText.text = ws.CurrentDate.ToString();
                _topScaleText.text = ws.CountryCount + "国 · " + ws.RegionCount + "域 · " + ws.VillageCount + "村 · " + ws.CharacterCount + "具名";
            }

            long heroW = _snapshot.HeroSheet != null ? _snapshot.HeroSheet.Wealth : 0;
            long clanW = _snapshot.ManagedClan != null ? _snapshot.ManagedClan.Wealth : 0;
            long vilW = _snapshot.ManagedVillage != null ? _snapshot.ManagedVillage.Treasury : 0;
            _topWealthText.text = "<color=#C5A56A>私</color> " + heroW.ToString("N0") + "   <color=#4F86C6>族</color> " + clanW.ToString("N0") + "   <color=#49A68A>村</color> " + vilW.ToString("N0");

            int notifTotal = _snapshot.PendingEventCount + _snapshot.PendingBattleCount;
            _notifBadgeTxt.text = notifTotal.ToString();
            _notifPulse.PulseEnabled = notifTotal > 0;
            _notifBadgeGo.GetComponent<Image>().color = notifTotal > 0 ? WafuPalette.AccentVermilionDim : WafuPalette.BgPanel;
            _notifBadgeTxt.color = notifTotal > 0 ? WafuPalette.AccentVermilion : WafuPalette.TextSecondary;

            if (_topSaveStatus != null) _topSaveStatus.text = _saveStatusLabel;

            if (_bootstrap != null && _bootstrap.Session != null && _bootstrap.Session.Queries != null)
            {
                WorldLodSummaryDto lod = _bootstrap.Session.Queries.GetWorldLodSummary();
                if (lod != null && _railPopText != null)
                {
                    _railPopText.text = "在世忍者 " + lod.TotalAliveNinjaPopulation.ToString("N0") + "\n焦点 " + lod.Tier1CharacterCount + " · 预备 " + lod.Tier3ReserveCount.ToString("N0");
                }
            }

            UpdateSpeedButtons();
            UpdateNavHighlights();
            UpdateFeedbackBar();
        }

        private void UpdateNavHighlights()
        {
            foreach (ShellTab tab in Enum.GetValues(typeof(ShellTab)))
            {
                bool active = tab == _activeTab;
                if (_navBg.TryGetValue(tab, out Image bg))
                {
                    bg.color = active ? WafuPalette.BgElevated : new Color(1f, 1f, 1f, 0f);
                }
                if (_navBar.TryGetValue(tab, out Image bar)) bar.enabled = active;
                if (_navIcon.TryGetValue(tab, out Image ico)) ico.color = active ? WafuPalette.AccentGold : WafuPalette.TextMuted;
                if (_navLabel.TryGetValue(tab, out Text lbl))
                {
                    lbl.color = active ? WafuPalette.TextPrimary : WafuPalette.TextSecondary;
                    lbl.fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
                }
            }

            if (_snapshot != null && _navBadgeGo.TryGetValue(ShellTab.Missions, out GameObject mBadge))
            {
                int total = _snapshot.PendingEventCount + _snapshot.PendingBattleCount;
                mBadge.SetActive(total > 0);
                _navBadgeTxt[ShellTab.Missions].text = total.ToString();
            }
            if (_navBadgeGo.TryGetValue(ShellTab.Battle, out GameObject bBadge))
            {
                bool activeBattle = _battleBoardView != null && _battleBoardView.HasActiveBattle;
                bBadge.SetActive(activeBattle);
                _navBadgeTxt[ShellTab.Battle].text = "战";
            }
        }

        private void UpdateFeedbackBar()
        {
            if (_feedbackDot == null || _feedbackText == null) return;
            Color col = _lastFeedbackOk ? WafuPalette.GoodJade : WafuPalette.AccentVermilion;
            _feedbackDot.color = col;
            _feedbackText.color = col;
            _feedbackText.text = _lastFeedback;
        }

        private void RefreshCurrentView(bool playFade)
        {
            if (_snapshot == null || _ui == null) return;

            bool isHero = _activeTab == ShellTab.Hero;
            bool isMap = _activeTab == ShellTab.WorldMap;
            bool isBattle = _activeTab == ShellTab.Battle;

            _heroCenterRoot.SetActive(isHero);
            _pageScroll.gameObject.SetActive(!isHero && !isMap && !isBattle);
            _worldMapView.gameObject.SetActive(isMap);
            _battleBoardView.gameObject.SetActive(isBattle);

            if (isHero)
            {
                if (playFade) _heroFade.PlayFadeIn();
                RefreshHeroCommandCenter();
                return;
            }
            if (isMap)
            {
                _worldMapView.RefreshView();
                return;
            }
            if (isBattle)
            {
                _battleBoardView.RefreshView();
                return;
            }

            if (playFade) _pageFade.PlayFadeIn();
            WafuUiFactory.ClearChildren(_pageContent);
            switch (_activeTab)
            {
                case ShellTab.Missions: BuildMissionsTab(); break;
                case ShellTab.Clan: BuildClanTab(); break;
                case ShellTab.Village: BuildVillageTab(); break;
                case ShellTab.History: BuildHistoryTab(); break;
            }
        }

        private void RefreshHeroCommandCenter()
        {
            CharacterSheetDto h = _snapshot.HeroSheet;
            if (h == null) return;

            // 左上：血继觉醒与属性徽标（100% 中文）
            WafuUiFactory.ClearChildren(_heroTopLeftBadges);
            Color elemCol = WafuPalette.GetElementColor(h.PrimaryElement);
            _ui.CreateBadge(_heroTopLeftBadges, WafuDisplayLocalization.Element(h.PrimaryElement), WafuPalette.WithAlpha(elemCol, 0.28f), WafuPalette.TextPrimary, 11);
            if (!string.IsNullOrEmpty(h.BloodlineName))
            {
                string blText = h.BloodlineName + " " + h.BloodlinePurity + "%" + (h.IsBloodlineAwakened ? " · 觉醒" : string.Empty);
                _ui.CreateBadge(_heroTopLeftBadges, blText, h.IsBloodlineAwakened ? WafuPalette.AccentGoldDim : WafuPalette.WithAlpha(WafuPalette.BgSecondary, 0.88f), h.IsBloodlineAwakened ? WafuPalette.AccentGold : WafuPalette.TextSecondary, 11);
            }

            // 右上：实力评级徽章
            WafuUiFactory.ClearChildren(_heroPowerCrest);
            Color rankCol = WafuPalette.GetPowerRankColor(h.PowerRank);
            Image crestBg = _ui.CreatePanel(_heroPowerCrest, "Crest", WafuPalette.WithAlpha(WafuPalette.BgCanvas, 0.78f), _ui.RoundedCardSprite, true, false);
            WafuUiFactory.StretchFill(crestBg.rectTransform);
            Image crestBorder = _ui.CreatePanel(crestBg.transform, "B", WafuPalette.WithAlpha(rankCol, 0.65f), _ui.RoundedBorderSprite, true, false);
            WafuUiFactory.StretchFill(crestBorder.rectTransform);
            WafuUiFactory.IgnoreLayout(crestBorder.gameObject);
            _ui.AddVerticalLayout(crestBg.gameObject, 0f, new RectOffset(8, 8, 4, 4), TextAnchor.MiddleCenter, true, false);
            _ui.CreateText(crestBg.transform, "R", h.PowerRank.ToString(), WafuType.H1, rankCol, FontStyle.Bold, TextAnchor.MiddleCenter, false);
            double scoreDelta = _hasBaseline ? h.PowerScore - _baseline.PowerScore : 0;
            string sLbl = "战力 " + h.PowerScore.ToString("F0") + (scoreDelta >= 1 ? " <color=#49A68A>+" + scoreDelta.ToString("F0") + "</color>" : string.Empty);
            _ui.CreateText(crestBg.transform, "S", sLbl, WafuType.Micro, WafuPalette.TextSecondary, FontStyle.Normal, TextAnchor.MiddleCenter, false);

            // 底部浮层：名称 + 身份 + 状态条 + 叛逃
            WafuUiFactory.ClearChildren(_heroBottomOverlay);
            RectTransform nameLine = _ui.CreateContainer(_heroBottomOverlay, "NameLine");
            _ui.AddHorizontalLayout(nameLine.gameObject, 10f, null, TextAnchor.MiddleLeft, false, false);
            Text nameT = _ui.CreateText(nameLine, "HeroName", h.Name, WafuType.H1, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            WafuUiFactory.SetLayout(nameT.gameObject, flexW: 1f);
            if (!h.IsRogue)
            {
                _ui.CreateButton(nameLine, "DefectBtn", "叛逃离村", WafuPalette.WithAlpha(WafuPalette.AccentVermilion, 0.24f), WafuPalette.AccentVermilion, () =>
                {
                    _presenter.Dispatch(new DefectCharacterCommand(h.Id));
                }, WafuType.Micro, 26f, 76f, WafuPalette.BorderVermilion);
            }

            string identity = h.IsRogue
                ? ("叛忍 · " + h.OrganizationName + " · 悬赏 " + h.Bounty + "两 · " + h.AgeYears + "岁")
                : (h.VillageName + " · " + h.ClanName + " · " + WafuDisplayLocalization.NinjaRank(h.NinjaRank) + " · " + h.AgeYears + "岁 (" + WafuDisplayLocalization.LifeStage(h.LifeStage) + ")");
            _ui.CreateText(_heroBottomOverlay, "Identity", identity, WafuType.Label, WafuPalette.TextSecondary, FontStyle.Normal, TextAnchor.MiddleLeft, false);

            RectTransform pills = _ui.CreateContainer(_heroBottomOverlay, "StatusPills");
            _ui.AddHorizontalLayout(pills.gameObject, 6f, null, TextAnchor.MiddleLeft, false, false);
            _ui.CreateBadge(pills, h.IsOnMission ? "任务中" : (h.CanTrain ? "可修炼" : "需休养"), h.CanTrain ? WafuPalette.GoodJadeDim : WafuPalette.AccentVermilionDim, h.CanTrain ? WafuPalette.GoodJade : WafuPalette.AccentVermilion, 10);
            _ui.CreateBadge(pills, "疲劳 " + h.Fatigue, WafuPalette.WithAlpha(WafuPalette.BgSecondary, 0.85f), h.Fatigue > 70 ? WafuPalette.AccentVermilion : WafuPalette.TextSecondary, 10);
            _ui.CreateBadge(pills, "伤势 " + h.InjurySeverity + "%", WafuPalette.WithAlpha(WafuPalette.BgSecondary, 0.85f), h.InjurySeverity > 25 ? WafuPalette.AccentVermilion : WafuPalette.TextSecondary, 10);
            _ui.CreateBadge(pills, "士气 " + h.Morale, WafuPalette.WithAlpha(WafuPalette.BgSecondary, 0.85f), WafuPalette.AccentGold, 10);
            if (!string.IsNullOrEmpty(h.SummonContractName))
            {
                _ui.CreateBadge(pills, "通灵·" + h.SummonContractName, WafuPalette.ChakraBlueDim, WafuPalette.ChakraBlue, 10);
            }

            RefreshAttrTabsAndList(h);
            RefreshRightDeck(h);
            RefreshChronicleDock(h);
        }

        private void RefreshAttrTabsAndList(CharacterSheetDto h)
        {
            WafuUiFactory.ClearChildren(_attrTabRow);
            AddAttrTab("基础属性", HeroAttrTab.Base, h);
            AddAttrTab("战斗属性", HeroAttrTab.Combat, h);
            AddAttrTab("成长潜力", HeroAttrTab.Potential, h);
            AddAttrTab("性格隐性", HeroAttrTab.Hidden, h);

            WafuUiFactory.ClearChildren(_attrListContent);
            switch (_attrTab)
            {
                case HeroAttrTab.Base:
                    RectTransform split = _ui.CreateContainer(_attrListContent, "BaseSplit");
                    HorizontalLayoutGroup shlg = _ui.AddHorizontalLayout(split.gameObject, 12f, null, TextAnchor.MiddleLeft, false, false);
                    shlg.childForceExpandHeight = false;

                    // 左侧矢量六维雷达图（一屏全显，一眼看出偏向）
                    RectTransform radarHost = _ui.CreateContainer(split, "RadarHost");
                    WafuUiFactory.SetLayout(radarHost.gameObject, minW: 162f, prefW: 168f, minH: 158f, prefH: 162f);
                    Image radarBg = _ui.CreatePanel(radarHost, "Bg", WafuPalette.WithAlpha(WafuPalette.BgCanvas, 0.42f), _ui.CircleSprite, false, false);
                    WafuUiFactory.StretchFill(radarBg.rectTransform, 6f, 6f, 6f, 6f);

                    GameObject chartGo = new GameObject("RadarChart", typeof(RectTransform), typeof(CanvasRenderer), typeof(WafuRadarChartGraphic));
                    chartGo.transform.SetParent(radarHost, false);
                    WafuUiFactory.StretchFill(chartGo.GetComponent<RectTransform>(), 8f, 8f, 8f, 8f);
                    _radarGraphic = chartGo.GetComponent<WafuRadarChartGraphic>();
                    _radarGraphic.SetValues(h.Body / 100f, h.Agility / 100f, h.Mind / 100f, h.Perception / 100f, h.ChakraPool / 100f, h.ChakraControl / 100f);

                    AddRadarVertexLabel(radarHost, "体", new Vector2(0.5f, 0.96f), WafuPalette.AccentVermilion);
                    AddRadarVertexLabel(radarHost, "敏", new Vector2(0.92f, 0.72f), WafuPalette.GoodJade);
                    AddRadarVertexLabel(radarHost, "精", new Vector2(0.92f, 0.28f), WafuPalette.MysticViolet);
                    AddRadarVertexLabel(radarHost, "感", new Vector2(0.5f, 0.04f), WafuPalette.AccentGold);
                    AddRadarVertexLabel(radarHost, "查", new Vector2(0.08f, 0.28f), WafuPalette.ChakraBlue);
                    AddRadarVertexLabel(radarHost, "控", new Vector2(0.08f, 0.72f), WafuPalette.Hex("#6EA8DC"));

                    // 右侧紧凑六维数值行（零裁切全显）
                    RectTransform statCol = _ui.CreateContainer(split, "StatStack");
                    WafuUiFactory.SetLayout(statCol.gameObject, flexW: 1f);
                    _ui.AddVerticalLayout(statCol.gameObject, 3f);
                    CreateCompactBaseStat(statCol, WafuIconId.Body, "体魄", h.Body, WafuPalette.AccentVermilion, "体魄 (力量与体质)", "影响生命上限、体术攻击、物理防御与高强度修炼耐受度。", Math.Max(0, h.Body - _baseline.Body));
                    CreateCompactBaseStat(statCol, WafuIconId.Agility, "敏捷", h.Agility, WafuPalette.GoodJade, "敏捷 (速度与灵巧)", "决定战棋 CT 行动条速度、闪避率与先手优势。", Math.Max(0, h.Agility - _baseline.Agility));
                    CreateCompactBaseStat(statCol, WafuIconId.Mind, "精神", h.Mind, WafuPalette.MysticViolet, "精神 (意志与悟性)", "提升忍术/幻术威力、精神防御与高阶通灵契约资格。", Math.Max(0, h.Mind - _baseline.Mind));
                    CreateCompactBaseStat(statCol, WafuIconId.Perception, "感知", h.Perception, WafuPalette.AccentGold, "感知", "影响命中率、暴击几率、潜行反制与秘境探索收益。", Math.Max(0, h.Perception - _baseline.Perception));
                    CreateCompactBaseStat(statCol, WafuIconId.Chakra, "查克拉", h.ChakraPool, WafuPalette.ChakraBlue, "查克拉量", "决定战斗查克拉上限与每回合自然回复量。", Math.Max(0, h.ChakraPool - _baseline.ChakraPool));
                    CreateCompactBaseStat(statCol, WafuIconId.Control, "控制力", h.ChakraControl, WafuPalette.Hex("#6EA8DC"), "查克拉控制力", "降低施术消耗、提升忍术精准度与 S 级忍术研习资格。", Math.Max(0, h.ChakraControl - _baseline.ChakraControl));
                    _ui.CreateText(_attrListContent, "SumNote", "六维总和 <color=#C5A56A>" + h.AttributeSum + "</color>   ·   综合天赋 <color=#E5E8ED>" + h.TalentGrade.ToDisplayName() + "</color>   ·   移动力 " + h.MoveRange + " 格", WafuType.Micro, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleCenter);
                    break;

                case HeroAttrTab.Combat:
                    _ui.CreateStatRow(_attrListContent, _ui.Icons.Get(WafuIconId.Body), "生命 HP", h.MaxHp.ToString(), h.MaxHp / 1200f, WafuPalette.GoodJade,
                        "生命上限", "由体魄与血继加成共同派生。", Math.Max(0, h.MaxHp - _baseline.MaxHp));
                    _ui.CreateStatRow(_attrListContent, _ui.Icons.Get(WafuIconId.Chakra), "查克拉 CK", h.MaxChakra + " (+" + h.ChakraRegenPerTurn + ")", h.MaxChakra / 600f, WafuPalette.ChakraBlue,
                        "查克拉上限", "每回合自动回复 " + h.ChakraRegenPerTurn + " 点查克拉。", Math.Max(0, h.MaxChakra - _baseline.MaxChakra));
                    _ui.CreateStatRow(_attrListContent, _ui.Icons.Get(WafuIconId.Attack), "物理攻击", h.PhysicalAttack.ToString(), h.PhysicalAttack / 220f, WafuPalette.AccentVermilion,
                        "物理攻击", "决定普通攻击与体术伤害。", Math.Max(0, h.PhysicalAttack - _baseline.PhysicalAttack));
                    _ui.CreateStatRow(_attrListContent, _ui.Icons.Get(WafuIconId.Scroll), "忍术攻击", h.NinjutsuAttack.ToString(), h.NinjutsuAttack / 220f, WafuPalette.MysticViolet,
                        "忍术攻击", "决定五行忍术与血继秘术伤害。", Math.Max(0, h.NinjutsuAttack - _baseline.NinjutsuAttack));
                    _ui.CreateStatRow(_attrListContent, _ui.Icons.Get(WafuIconId.Defense), "物理/忍术防", h.PhysicalDefense + " / " + h.NinjutsuDefense, (h.PhysicalDefense + h.NinjutsuDefense) / 360f, WafuPalette.AccentGold,
                        "双抗防御", "按比率减伤公式平滑降低敌方体术与忍术伤害。");
                    _ui.CreateStatRow(_attrListContent, _ui.Icons.Get(WafuIconId.Perception), "命中 / 闪避", (h.Accuracy * 100).ToString("F0") + "% / " + (h.Evasion * 100).ToString("F0") + "%", (float)h.Accuracy, WafuPalette.ChakraBlue,
                        "命中与闪避", "受感知与敏捷差值及地形遮蔽影响。");
                    _ui.CreateStatRow(_attrListContent, _ui.Icons.Get(WafuIconId.Thunder), "暴击 / 速度", (h.CritChance * 100).ToString("F1") + "% / " + h.ActionSpeed, (float)(h.CritChance * 2.0), WafuPalette.WarnAmber,
                        "暴击与行动速度", "行动速度决定 SRPG 战棋 CT 充能频率。");
                    break;

                case HeroAttrTab.Potential:
                    _ui.CreateStatRow(_attrListContent, _ui.Icons.Get(WafuIconId.Body), "身体潜力", h.BodyPotential.ToString(), h.BodyPotential / 100f, WafuPalette.AccentVermilion, "身体潜力", "影响体魄类修炼收益上限。");
                    _ui.CreateStatRow(_attrListContent, _ui.Icons.Get(WafuIconId.Chakra), "查克拉潜力", h.ChakraPotential.ToString(), h.ChakraPotential / 100f, WafuPalette.ChakraBlue, "查克拉潜力", "影响查克拉提炼效率。");
                    _ui.CreateStatRow(_attrListContent, _ui.Icons.Get(WafuIconId.Scroll), "忍术潜力", h.NinjutsuPotential.ToString(), h.NinjutsuPotential / 100f, WafuPalette.AccentGold, "忍术潜力", "影响五行忍术熟练度与觉醒。");
                    _ui.CreateStatRow(_attrListContent, _ui.Icons.Get(WafuIconId.Fist), "体术潜力", h.TaijutsuPotential.ToString(), h.TaijutsuPotential / 100f, WafuPalette.GoodJade, "体术潜力", "影响体术修炼与实战成长。");
                    _ui.CreateStatRow(_attrListContent, _ui.Icons.Get(WafuIconId.Illusion), "幻术潜力", h.GenjutsuPotential.ToString(), h.GenjutsuPotential / 100f, WafuPalette.MysticViolet, "幻术潜力", "影响精神凝聚与幻术抗性。");
                    _ui.CreateStatRow(_attrListContent, _ui.Icons.Get(WafuIconId.Battle), "悟性/战斗潜", h.CombatPotential.ToString(), h.CombatPotential / 100f, WafuPalette.WarnAmber, "实战悟性潜力", "综合评价 " + h.TalentAverageScore.ToString("F1") + " (" + h.TalentGrade.ToDisplayName() + ")。");
                    break;

                case HeroAttrTab.Hidden:
                    _ui.CreateStatRow(_attrListContent, _ui.Icons.Get(WafuIconId.Attack), "胆魄", h.Bravery.ToString(), h.Bravery / 100f, WafuPalette.AccentVermilion, "胆魄倾向", "影响 NPC 自主接取高阶任务倾向。");
                    _ui.CreateStatRow(_attrListContent, _ui.Icons.Get(WafuIconId.Perception), "野心", h.Ambition.ToString(), h.Ambition / 100f, WafuPalette.MysticViolet, "野心倾向", "影响家族政治角逐与政变风险。");
                    _ui.CreateStatRow(_attrListContent, _ui.Icons.Get(WafuIconId.Clan), "忠诚", h.Loyalty.ToString(), h.Loyalty / 100f, WafuPalette.GoodJade, "忠诚倾向", "决定对家族与忍村的稳定归属。");
                    _ui.CreateStatRow(_attrListContent, _ui.Icons.Get(WafuIconId.Hero), "交际", h.Sociability.ToString(), h.Sociability / 100f, WafuPalette.ChakraBlue, "社交倾向", "影响师徒、婚育与人际关系增速。");
                    _ui.CreateText(_attrListContent, "Lineage",
                        "第 <color=#C5A56A>" + h.Generation + "</color> 代 · 父: " + (string.IsNullOrEmpty(h.FatherName) ? "无" : h.FatherName) +
                        " · 母: " + (string.IsNullOrEmpty(h.MotherName) ? "无" : h.MotherName) +
                        "\n配偶: " + (string.IsNullOrEmpty(h.SpouseName) ? "未婚" : h.SpouseName) +
                        " · 子嗣: " + h.ChildrenIds.Count + " 人 · 实战经验: " + h.CombatExperience,
                        WafuType.Micro, WafuPalette.TextMuted);
                    if (h.Traits.Count > 0)
                    {
                        RectTransform trRow = _ui.CreateContainer(_attrListContent, "Traits");
                        _ui.AddHorizontalLayout(trRow.gameObject, 6f, null, TextAnchor.MiddleLeft, false, false);
                        for (int i = 0; i < h.Traits.Count; i++)
                        {
                            _ui.CreateBadge(trRow, WafuDisplayLocalization.PersonalityTrait(h.Traits[i]), WafuPalette.AccentGoldDim, WafuPalette.AccentGold, 10);
                        }
                    }
                    break;
            }
        }

        private void AddRadarVertexLabel(Transform host, string label, Vector2 anchor, Color col)
        {
            Text t = _ui.CreateText(host, "RV_" + label, label, 11, col, FontStyle.Bold, TextAnchor.MiddleCenter, false);
            RectTransform rt = t.rectTransform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(20f, 16f);
        }

        private void CreateCompactBaseStat(Transform parent, WafuIconId icon, string label, int value, Color color, string ttTitle, string ttBody, int delta)
        {
            RectTransform r = _ui.CreateStatRow(parent, _ui.Icons.Get(icon), label, value.ToString(), value / 100f, color, ttTitle, ttBody, delta);
            WafuUiFactory.SetLayout(r.gameObject, minH: 25f, prefH: 25f);
        }

        private void AddAttrTab(string label, HeroAttrTab tab, CharacterSheetDto h)
        {
            _ui.CreateSegmentedTabButton(_attrTabRow, "AT_" + tab, label, _attrTab == tab, () =>
            {
                _attrTab = tab;
                RefreshAttrTabsAndList(h);
            }, WafuType.Caption, 32f);
        }

        private void RefreshRightDeck(CharacterSheetDto h)
        {
            WafuUiFactory.ClearChildren(_rightTabRow);
            AddRightTab("修炼与动态", HeroRightTab.Ops, h);
            AddRightTab("忍术秘卷 (" + h.Skills.Count + ")", HeroRightTab.Skills, h);
            AddRightTab("通灵与血脉", HeroRightTab.Summon, h);

            bool showCodex = _rightTab == HeroRightTab.Skills;
            _rightOpsScroll.gameObject.SetActive(!showCodex);
            _skillCodex.gameObject.SetActive(showCodex);

            if (showCodex)
            {
                IReadOnlyList<LearnableSkillDto> learnable = _bootstrap.Session.Queries.GetLearnableSkills(h.Id);
                _skillCodex.BindData(h, learnable);
                return;
            }

            WafuUiFactory.ClearChildren(_rightOpsContent);
            if (_rightTab == HeroRightTab.Ops)
            {
                BuildRightOpsTab(h);
            }
            else
            {
                BuildRightSummonTab(h);
            }
        }

        private void AddRightTab(string label, HeroRightTab tab, CharacterSheetDto h)
        {
            _ui.CreateSegmentedTabButton(_rightTabRow, "RT_" + tab, label, _rightTab == tab, () =>
            {
                _rightTab = tab;
                RefreshRightDeck(h);
            }, WafuType.Label, 34f);
        }

        private void BuildRightOpsTab(CharacterSheetDto h)
        {
            // 修炼队列卡
            RectTransform trainCard = _ui.CreateCard(_rightOpsContent, "TrainCard", WafuPalette.BgSecondary, null, padding: 12, spacing: 8f);
            _ui.CreateSectionTitle(trainCard, "修炼日程队列", h.TrainingQueue.Count + " 项排队", WafuPalette.ChakraBlue);

            if (h.TrainingQueue.Count > 0)
            {
                int shown = Math.Min(3, h.TrainingQueue.Count);
                for (int i = 0; i < shown; i++)
                {
                    TrainingTaskDto t = h.TrainingQueue[i];
                    Image tRow = _ui.CreatePanel(trainCard, "Q_" + i, WafuPalette.BgPanel, _ui.RoundedCardSprite, true, false);
                    WafuUiFactory.SetLayout(tRow.gameObject, minH: 30f, prefH: 30f);
                    _ui.AddHorizontalLayout(tRow.gameObject, 8f, new RectOffset(10, 10, 2, 2), TextAnchor.MiddleLeft, false, false);
                    _ui.CreateBadge(tRow.transform, i == 0 ? "进行中" : "队列", i == 0 ? WafuPalette.GoodJadeDim : WafuPalette.BgInset, i == 0 ? WafuPalette.GoodJade : WafuPalette.TextMuted, 10);
                    Text tTxt = _ui.CreateText(tRow.transform, "N", WafuDisplayLocalization.TrainingType(t.Type) + " · " + WafuDisplayLocalization.TrainingIntensity(t.Intensity), WafuType.Caption, WafuPalette.TextPrimary, FontStyle.Normal, TextAnchor.MiddleLeft, false);
                    WafuUiFactory.SetLayout(tTxt.gameObject, flexW: 1f);
                    _ui.CreateText(tRow.transform, "D", "剩 " + t.RemainingDays + " 日", WafuType.Micro, WafuPalette.AccentGold, FontStyle.Bold, TextAnchor.MiddleRight, false);
                }
            }
            else
            {
                _ui.CreateText(trainCard, "EmptyQ", "暂无修炼计划，选择下方项目快速排入日程。", WafuType.Micro, WafuPalette.TextMuted);
            }

            RectTransform row1 = _ui.CreateContainer(trainCard, "Tr1");
            _ui.AddHorizontalLayout(row1.gameObject, 6f, null, TextAnchor.MiddleLeft, true, false);
            _ui.CreateButton(row1, "B1", "体魄 7日", WafuPalette.BgElevated, WafuPalette.TextPrimary, () => _presenter.Dispatch(new EnqueueTrainingCommand(h.Id, new TrainingTask(TrainingType.BodyConditioning, 7))), WafuType.Caption, 30f);
            _ui.CreateButton(row1, "B2", "精神 7日", WafuPalette.BgElevated, WafuPalette.TextPrimary, () => _presenter.Dispatch(new EnqueueTrainingCommand(h.Id, new TrainingTask(TrainingType.MentalFocus, 7))), WafuType.Caption, 30f);
            _ui.CreateButton(row1, "B3", "查克拉 7日", WafuPalette.BgElevated, WafuPalette.TextPrimary, () => _presenter.Dispatch(new EnqueueTrainingCommand(h.Id, new TrainingTask(TrainingType.ChakraRefining, 7))), WafuType.Caption, 30f);

            RectTransform row2 = _ui.CreateContainer(trainCard, "Tr2");
            _ui.AddHorizontalLayout(row2.gameObject, 6f, null, TextAnchor.MiddleLeft, true, false);
            _ui.CreateButton(row2, "B4", "控制 7日", WafuPalette.BgElevated, WafuPalette.TextPrimary, () => _presenter.Dispatch(new EnqueueTrainingCommand(h.Id, new TrainingTask(TrainingType.ChakraControlPractice, 7))), WafuType.Caption, 30f);
            _ui.CreateButton(row2, "B5", "休养 3日", WafuPalette.GoodJadeDim, WafuPalette.GoodJade, () => _presenter.Dispatch(new EnqueueTrainingCommand(h.Id, new TrainingTask(TrainingType.Rest, 3))), WafuType.Caption, 30f);
            _ui.CreateButton(row2, "B6", "清空队列", WafuPalette.BgInset, WafuPalette.TextMuted, () => _presenter.Dispatch(new ClearTrainingQueueCommand(h.Id)), WafuType.Caption, 30f);

            // 当前待办提醒与事件
            IReadOnlyList<PendingWorldEventDto> events = _bootstrap.Session.Queries.GetUnresolvedEvents();
            RectTransform evCard = _ui.CreateCard(_rightOpsContent, "EvQuickCard", WafuPalette.BgSecondary, events.Count > 0 ? WafuPalette.BorderGold : (Color?)null, padding: 12, spacing: 6f);
            _ui.CreateSectionTitle(evCard, "重要提醒与事件", events.Count + " 项待抉择", WafuPalette.AccentGold);
            if (events.Count == 0)
            {
                _ui.CreateText(evCard, "NoEv", "暂无待处理事件，推进时间或探索秘境可触发事件链。", WafuType.Micro, WafuPalette.TextMuted);
            }
            else
            {
                int maxEv = Math.Min(2, events.Count);
                for (int i = 0; i < maxEv; i++)
                {
                    PendingWorldEventDto ev = events[i];
                    _ui.CreateText(evCard, "ET_" + i, "【" + ev.Title + "】 " + ev.Description, WafuType.Caption, WafuPalette.TextPrimary);
                    RectTransform opts = _ui.CreateContainer(evCard, "EO_" + i);
                    _ui.AddHorizontalLayout(opts.gameObject, 6f, null, TextAnchor.MiddleLeft, true, false);
                    for (int o = 0; o < ev.Options.Count && o < 3; o++)
                    {
                        string oid = ev.Options[o].OptionId;
                        _ui.CreateButton(opts, "Opt_" + oid, ev.Options[o].Label, WafuPalette.AccentVermilion, WafuPalette.TextPrimary, () => _presenter.Dispatch(new ResolveWorldEventCommand(ev.EventId, oid)), WafuType.Micro, 28f);
                    }
                }
            }

            // 当前任务摘要
            RectTransform msCard = _ui.CreateCard(_rightOpsContent, "MsQuickCard", WafuPalette.BgSecondary, null, padding: 12, spacing: 6f);
            RectTransform msHead = _ui.CreateContainer(msCard, "Head");
            _ui.AddHorizontalLayout(msHead.gameObject, 6f, null, TextAnchor.MiddleLeft, false, false);
            _ui.CreateSectionTitle(msHead, "委托与战备", _snapshot.PendingBattleCount + " 场待战", WafuPalette.AccentVermilion);
            RectTransform msSp = _ui.CreateContainer(msHead, "Sp");
            WafuUiFactory.SetLayout(msSp.gameObject, flexW: 1f);
            _ui.CreateButton(msHead, "AllMs", "全部任务 →", WafuPalette.BgElevated, WafuPalette.AccentGold, () => SwitchTab(ShellTab.Missions), WafuType.Micro, 24f, 88f);

            if (h.VillageId.IsValid)
            {
                IReadOnlyList<MissionBoardItemDto> board = _bootstrap.Session.Queries.GetVillageMissionBoard(h.VillageId, false);
                EntityId clanId = _snapshot.PlayerDashboard != null ? _snapshot.PlayerDashboard.ManagedClanId : EntityId.None;
                int shownM = Math.Min(3, board.Count);
                for (int i = 0; i < shownM; i++)
                {
                    MissionBoardItemDto m = board[i];
                    Image mr = _ui.CreatePanel(msCard, "MQ_" + m.MissionId, WafuPalette.BgPanel, _ui.RoundedCardSprite, true, false);
                    WafuUiFactory.SetLayout(mr.gameObject, minH: 38f, prefH: 38f);
                    _ui.AddHorizontalLayout(mr.gameObject, 8f, new RectOffset(10, 8, 4, 4), TextAnchor.MiddleLeft, false, false);
                    _ui.CreateBadge(mr.transform, m.Rank.ToString(), WafuPalette.AccentVermilion, WafuPalette.TextPrimary, 10);
                    Text mt = _ui.CreateText(mr.transform, "T", m.Title + " <color=#9AA8BA>· " + m.WealthReward + "两</color>", WafuType.Caption, WafuPalette.TextPrimary, FontStyle.Normal, TextAnchor.MiddleLeft, false);
                    WafuUiFactory.SetLayout(mt.gameObject, flexW: 1f);
                    if (m.Status == MissionStatus.Available)
                    {
                        _ui.CreateButton(mr.transform, "Go", "派遣", WafuPalette.BgElevated, WafuPalette.TextPrimary, () => _presenter.Dispatch(new DispatchMissionCommand(m.MissionId, new[] { h.Id }, MissionResolutionMode.AutoResolve, clanId)), WafuType.Micro, 24f, 52f);
                    }
                    else if (m.Status == MissionStatus.PendingBattle)
                    {
                        _ui.CreateButton(mr.transform, "Fight", "开战", WafuPalette.AccentVermilion, WafuPalette.TextPrimary, () =>
                        {
                            _battleBoardView.StartMissionBattle(_bootstrap.Session, m.MissionId, _battleSink);
                            SwitchTab(ShellTab.Battle);
                        }, WafuType.Micro, 24f, 52f);
                    }
                }
            }

            // 忍界焦点与快捷导航（平衡右侧下方空间，呈现真实上下文）
            RectTransform focusCard = _ui.CreateCard(_rightOpsContent, "FocusCard", WafuPalette.BgSecondary, null, padding: 12, spacing: 8f);
            _ui.CreateSectionTitle(focusCard, "当前驻地与快捷调度", string.IsNullOrEmpty(h.RegionName) ? "忍界" : h.RegionName, WafuPalette.AccentGold);
            _ui.CreateText(focusCard, "FocusInfo",
                "所属忍村: <color=#E5E8ED>" + (string.IsNullOrEmpty(h.VillageName) ? "无" : h.VillageName) + "</color>   ·   家族忠诚: <color=#49A68A>" + h.ClanLoyalty + "</color>" +
                "\n已修忍术: <color=#C5A56A>" + h.Skills.Count + " 项</color>   ·   实战经验: <color=#E5E8ED>" + h.CombatExperience + "</color>",
                WafuType.Caption, WafuPalette.TextSecondary);
            RectTransform qLinks = _ui.CreateContainer(focusCard, "QLinks");
            _ui.AddHorizontalLayout(qLinks.gameObject, 8f, null, TextAnchor.MiddleLeft, true, false);
            _ui.CreateButton(qLinks, "ToMap", "查看大地图", WafuPalette.BgElevated, WafuPalette.ChakraBlue, () => SwitchTab(ShellTab.WorldMap), WafuType.Caption, 30f);
            _ui.CreateButton(qLinks, "ToBattle", "战棋演武场", WafuPalette.BgElevated, WafuPalette.AccentVermilion, () => SwitchTab(ShellTab.Battle), WafuType.Caption, 30f);
            _ui.CreateButton(qLinks, "ToSkills", "研习忍术", WafuPalette.BgElevated, WafuPalette.AccentGold, () =>
            {
                _rightTab = HeroRightTab.Skills;
                RefreshRightDeck(h);
            }, WafuType.Caption, 30f);
        }

        private void BuildRightSummonTab(CharacterSheetDto h)
        {
            RectTransform blCard = _ui.CreateCard(_rightOpsContent, "BlCard", WafuPalette.BgSecondary, WafuPalette.BorderGold, padding: 14, spacing: 6f);
            _ui.CreateSectionTitle(blCard, "血继传承与状态", h.IsBloodlineAwakened ? "已觉醒" : "未觉醒", WafuPalette.AccentGold);
            _ui.CreateText(blCard, "BlDesc",
                "主血统: <color=#E5E8ED>" + h.BloodlineName + "</color> (" + WafuDisplayLocalization.BloodlineTier(h.BloodlineTier) + ")   ·   纯度 <color=#C5A56A>" + h.BloodlinePurity + "%</color>" +
                (string.IsNullOrEmpty(h.RecessiveBloodlineId) ? string.Empty : "\n隐性血统: " + h.RecessiveBloodlineId),
                WafuType.Caption, WafuPalette.TextSecondary);

            RectTransform sumCard = _ui.CreateCard(_rightOpsContent, "SumCatalog", WafuPalette.BgSecondary, null, padding: 14, spacing: 8f);
            _ui.CreateSectionTitle(sumCard, "五属性通灵契约卷", "当前: " + (string.IsNullOrEmpty(h.SummonContractName) ? "未缔结" : h.SummonContractName), WafuPalette.ChakraBlue);

            IReadOnlyList<SummonEntryDto> summons = _bootstrap.Session.Queries.GetSummonCatalogSummary();
            for (int i = 0; i < summons.Count; i++)
            {
                SummonEntryDto s = summons[i];
                bool signed = string.Equals(h.SummonContractId, s.SummonId, StringComparison.Ordinal);
                Color ec = WafuPalette.GetElementColor(s.Element);
                Image row = _ui.CreatePanel(sumCard, "Sum_" + s.SummonId, signed ? WafuPalette.BgElevated : WafuPalette.BgPanel, _ui.RoundedCardSprite, true, false);
                WafuUiFactory.SetLayout(row.gameObject, minH: 52f, prefH: 52f);
                _ui.AddHorizontalLayout(row.gameObject, 10f, new RectOffset(12, 10, 6, 6), TextAnchor.MiddleLeft, false, false);
                _ui.CreateIcon(row.transform, _ui.Icons.GetForElement(s.Element), ec, 20f);
                RectTransform info = _ui.CreateContainer(row.transform, "Info");
                WafuUiFactory.SetLayout(info.gameObject, flexW: 1f);
                _ui.AddVerticalLayout(info.gameObject, 1f);
                _ui.CreateText(info, "N", s.Name + "  <color=#68778C>(" + s.Rank + " · 存在 " + s.DurationTurns + " 回)</color>", WafuType.Label, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
                _ui.CreateText(info, "R", "需 精神≥" + s.RequiredMind + " / 控制≥" + s.RequiredChakraControl + " · 费用 " + s.ContractFee, WafuType.Micro, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleLeft, false);
                _ui.CreateButton(row.transform, "Sign", signed ? "已缔结" : "缔结", signed ? WafuPalette.AccentGoldDim : WafuPalette.AccentVermilion, signed ? WafuPalette.AccentGold : WafuPalette.TextPrimary, () =>
                {
                    _presenter.Dispatch(new SignSummonContractCommand(h.Id, s.SummonId));
                }, WafuType.Caption, 28f, 70f);
            }
        }

        private void RefreshChronicleDock(CharacterSheetDto h)
        {
            WafuUiFactory.ClearChildren(_chronicleTabRow);
            AddChronicleTab("生平", ChronicleTab.Bio, h);
            AddChronicleTab("成长", ChronicleTab.Growth, h);
            AddChronicleTab("忍界", ChronicleTab.World, h);

            WafuUiFactory.ClearChildren(_chronicleContent);
            if (_chronicleTab == ChronicleTab.World)
            {
                IReadOnlyList<HistoryEntryDto> hist = _bootstrap.Session.Queries.GetRecentHistory(1);
                if (hist.Count > 0)
                {
                    CreateTimelineRow(_chronicleContent, hist[hist.Count - 1].OccurredDate.ToString(), hist[hist.Count - 1].Category, hist[hist.Count - 1].Summary, WafuPalette.AccentGold);
                }
                else
                {
                    _ui.CreateText(_chronicleContent, "Empty", "暂无忍界重大事件记录。", WafuType.Caption, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleLeft, false);
                }
            }
            else
            {
                bool found = false;
                for (int i = h.Biography.Count - 1; i >= 0; i--)
                {
                    BiographyEntryDto b = h.Biography[i];
                    if (_chronicleTab == ChronicleTab.Growth &&
                        b.Category.IndexOf("Train", StringComparison.OrdinalIgnoreCase) < 0 &&
                        b.Category.IndexOf("Skill", StringComparison.OrdinalIgnoreCase) < 0 &&
                        b.Category.IndexOf("Awaken", StringComparison.OrdinalIgnoreCase) < 0 &&
                        b.Summary.IndexOf("修炼", StringComparison.Ordinal) < 0 &&
                        b.Summary.IndexOf("突破", StringComparison.Ordinal) < 0 &&
                        b.Summary.IndexOf("习得", StringComparison.Ordinal) < 0)
                    {
                        continue;
                    }
                    CreateTimelineRow(_chronicleContent, b.OccurredDate.ToString(), b.Category, b.Summary, _chronicleTab == ChronicleTab.Growth ? WafuPalette.GoodJade : WafuPalette.ChakraBlue);
                    found = true;
                    break;
                }
                if (!found)
                {
                    _ui.CreateText(_chronicleContent, "EmptyBio", "暂无对应记录，继续修炼或推进时间以书写新的忍界传记。", WafuType.Caption, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleLeft, false);
                }
            }
        }

        private void AddChronicleTab(string label, ChronicleTab tab, CharacterSheetDto h)
        {
            Button btn = _ui.CreateSegmentedTabButton(_chronicleTabRow, "CT_" + tab, label, _chronicleTab == tab, () =>
            {
                _chronicleTab = tab;
                RefreshChronicleDock(h);
            }, WafuType.Micro, 26f);
            WafuUiFactory.SetLayout(btn.gameObject, minW: 56f, prefW: 62f, flexW: 0f);
        }

        private void CreateTimelineRow(Transform parent, string date, string category, string summary, Color tagCol)
        {
            RectTransform row = _ui.CreateContainer(parent, "TL_" + date);
            _ui.AddHorizontalLayout(row.gameObject, 8f, null, TextAnchor.MiddleLeft, false, false);
            Text dt = _ui.CreateText(row, "Date", date, WafuType.Micro, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleLeft, false);
            WafuUiFactory.SetLayout(dt.gameObject, minW: 86f, prefW: 88f);
            _ui.CreateBadge(row, WafuDisplayLocalization.BioCategory(category), WafuPalette.WithAlpha(tagCol, 0.20f), tagCol, 10);
            Text txt = _ui.CreateText(row, "Sum", summary, WafuType.Caption, WafuPalette.TextPrimary, FontStyle.Normal, TextAnchor.MiddleLeft, true);
            WafuUiFactory.SetLayout(txt.gameObject, flexW: 1f);
        }

        private void BuildMissionsTab()
        {
            EntityId villageId = _snapshot.HeroSheet != null ? _snapshot.HeroSheet.VillageId : EntityId.None;
            EntityId clanId = _snapshot.PlayerDashboard != null ? _snapshot.PlayerDashboard.ManagedClanId : EntityId.None;

            IReadOnlyList<PendingWorldEventDto> events = _bootstrap.Session.Queries.GetUnresolvedEvents();
            RectTransform evtCard = _ui.CreateCard(_pageContent, "EventsCard", WafuPalette.BgSecondary, events.Count > 0 ? WafuPalette.BorderGold : (Color?)null, padding: 16, spacing: 10f);
            _ui.CreateSectionTitle(evtCard, "待处理世界事件", events.Count + " 项待抉择", WafuPalette.AccentGold);
            if (events.Count == 0)
            {
                _ui.CreateText(evtCard, "None", "当前忍界风平浪静，推进时间可触发秘境与动态事件。", WafuType.Label, WafuPalette.TextMuted);
            }
            for (int i = 0; i < events.Count; i++)
            {
                PendingWorldEventDto ev = events[i];
                RectTransform sub = _ui.CreateCard(evtCard, "Ev_" + ev.EventId, WafuPalette.BgPanel, null, padding: 12, spacing: 8f);
                _ui.CreateText(sub, "Title", "【" + ev.Title + "】", WafuType.H3, WafuPalette.AccentGold, FontStyle.Bold);
                _ui.CreateText(sub, "Desc", ev.Description, WafuType.Label, WafuPalette.TextSecondary);
                RectTransform optRow = _ui.CreateContainer(sub, "Opts");
                _ui.AddHorizontalLayout(optRow.gameObject, 8f, null, TextAnchor.MiddleLeft, false, false);
                for (int o = 0; o < ev.Options.Count; o++)
                {
                    string optId = ev.Options[o].OptionId;
                    _ui.CreateButton(optRow, "Opt_" + optId, ev.Options[o].Label, WafuPalette.AccentVermilion, WafuPalette.TextPrimary, () =>
                    {
                        _presenter.Dispatch(new ResolveWorldEventCommand(ev.EventId, optId));
                    }, WafuType.Label, 32f, 150f);
                }
            }

            if (villageId.IsValid)
            {
                IReadOnlyList<MissionBoardItemDto> missions = _bootstrap.Session.Queries.GetVillageMissionBoard(villageId, false);
                RectTransform mCard = _ui.CreateCard(_pageContent, "MissionCard", WafuPalette.BgSecondary, null, padding: 16, spacing: 8f);
                _ui.CreateSectionTitle(mCard, "本村任务委托板", missions.Count + " 项委托", WafuPalette.ChakraBlue);
                for (int i = 0; i < missions.Count; i++)
                {
                    MissionBoardItemDto m = missions[i];
                    Image row = _ui.CreatePanel(mCard, "M_" + m.MissionId, WafuPalette.BgPanel, _ui.RoundedCardSprite, true, false);
                    WafuUiFactory.SetLayout(row.gameObject, minH: 46f, prefH: 46f);
                    _ui.AddHorizontalLayout(row.gameObject, 10f, new RectOffset(12, 12, 6, 6), TextAnchor.MiddleLeft, false, false);
                    _ui.CreateBadge(row.transform, m.Rank.ToString(), WafuPalette.AccentVermilion, WafuPalette.TextPrimary, 11);
                    Text titleT = _ui.CreateText(row.transform, "Title", m.Title + "  <color=#9AA8BA>· 赏金 " + m.WealthReward + " 两</color>", WafuType.Body, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
                    WafuUiFactory.SetLayout(titleT.gameObject, flexW: 1f);
                    _ui.CreateBadge(row.transform, WafuDisplayLocalization.MissionStatus(m.Status), WafuPalette.BgInset, WafuPalette.TextSecondary, 11);

                    if (m.Status == MissionStatus.Available && _snapshot.HeroSheet != null)
                    {
                        _ui.CreateButton(row.transform, "Auto", "自动派遣", WafuPalette.BgElevated, WafuPalette.TextPrimary, () =>
                        {
                            _presenter.Dispatch(new DispatchMissionCommand(m.MissionId, new[] { _snapshot.HeroSheet.Id }, MissionResolutionMode.AutoResolve, clanId));
                        }, WafuType.Caption, 30f, 84f);
                        if (m.RequiresBattle)
                        {
                            _ui.CreateButton(row.transform, "Man", "手动战棋", WafuPalette.ChakraBlueDim, WafuPalette.ChakraBlue, () =>
                            {
                                _presenter.Dispatch(new DispatchMissionCommand(m.MissionId, new[] { _snapshot.HeroSheet.Id }, MissionResolutionMode.ManualBattle, clanId));
                            }, WafuType.Caption, 30f, 84f);
                        }
                    }
                    else if (m.Status == MissionStatus.PendingBattle)
                    {
                        _ui.CreateButton(row.transform, "Enter", "进入战棋", WafuPalette.AccentVermilion, WafuPalette.TextPrimary, () =>
                        {
                            _battleBoardView.StartMissionBattle(_bootstrap.Session, m.MissionId, _battleSink);
                            SwitchTab(ShellTab.Battle);
                        }, WafuType.Caption, 30f, 88f);
                    }
                }
            }

            IReadOnlyList<BountyBoardEntryDto> bounties = _bootstrap.Session.Queries.GetBountyBoard();
            RectTransform bCard = _ui.CreateCard(_pageContent, "BountyCard", WafuPalette.BgSecondary, WafuPalette.BorderVermilion, padding: 16, spacing: 8f);
            _ui.CreateSectionTitle(bCard, "官方叛忍悬赏榜", bounties.Count + " 名通缉犯", WafuPalette.AccentVermilion);
            if (bounties.Count == 0) _ui.CreateText(bCard, "None", "当前暂无在榜通缉叛忍。", WafuType.Label, WafuPalette.TextMuted);
            for (int i = 0; i < bounties.Count; i++)
            {
                BountyBoardEntryDto b = bounties[i];
                Image row = _ui.CreatePanel(bCard, "B_" + b.CharacterId, WafuPalette.BgPanel, _ui.RoundedCardSprite, true, false);
                WafuUiFactory.SetLayout(row.gameObject, minH: 46f, prefH: 46f);
                _ui.AddHorizontalLayout(row.gameObject, 10f, new RectOffset(12, 12, 6, 6), TextAnchor.MiddleLeft, false, false);
                _ui.CreateBadge(row.transform, "通缉", WafuPalette.AccentVermilionDim, WafuPalette.AccentVermilion, 11);
                Text info = _ui.CreateText(row.transform, "Info", b.Name + "  <color=#68778C>(" + b.OrganizationName + " · 战力 " + b.PowerScore.ToString("F0") + ")</color>", WafuType.Body, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
                WafuUiFactory.SetLayout(info.gameObject, flexW: 1f);
                _ui.CreateBadge(row.transform, "赏金 " + b.Bounty, WafuPalette.AccentGoldDim, WafuPalette.AccentGold, 11);
                if (_snapshot.HeroSheet != null && !_snapshot.HeroSheet.IsRogue)
                {
                    _ui.CreateButton(row.transform, "Hunt", "追剿", WafuPalette.AccentVermilion, WafuPalette.TextPrimary, () =>
                    {
                        _presenter.Dispatch(new HuntRogueBountyCommand(_snapshot.HeroSheet.Id, b.CharacterId, clanId));
                    }, WafuType.Caption, 30f, 68f);
                }
            }

            IReadOnlyList<RogueOrganizationDto> orgs = _bootstrap.Session.Queries.GetOrganizations();
            if (orgs.Count > 0)
            {
                RectTransform oCard = _ui.CreateCard(_pageContent, "OrgsCard", WafuPalette.BgSecondary, null, padding: 14, spacing: 6f);
                _ui.CreateSectionTitle(oCard, "活跃叛忍与流浪组织", orgs.Count + " 个组织", WafuPalette.MysticViolet);
                for (int i = 0; i < orgs.Count; i++)
                {
                    RogueOrganizationDto o = orgs[i];
                    _ui.CreateText(oCard, "O_" + o.OrganizationId, "◆ " + o.Name + "  ·  恶名 " + o.Notoriety + "  ·  成员 " + o.MemberCount + "  ·  据点 " + o.HideoutRegionName, WafuType.Label, WafuPalette.TextSecondary);
                }
            }
        }

        private void BuildClanTab()
        {
            ClanDashboardDto clan = _snapshot.ManagedClan;
            if (clan == null)
            {
                RectTransform empty = _ui.CreateCard(_pageContent, "NoClan", WafuPalette.BgSecondary, null, padding: 24, spacing: 8f);
                _ui.CreateText(empty, "Msg", "当前无忍族管理权限（可切回个人视角或先加入忍族）。", WafuType.Body, WafuPalette.TextSecondary);
                return;
            }

            RectTransform kpiRow = _ui.CreateContainer(_pageContent, "ClanKpis");
            _ui.AddHorizontalLayout(kpiRow.gameObject, 12f, null, TextAnchor.MiddleLeft, true, false);
            _ui.CreateKpiTile(kpiRow, "忍族资金", clan.Wealth.ToString("N0"), WafuPalette.AccentGold);
            _ui.CreateKpiTile(kpiRow, "家族声望", clan.Reputation.ToString("N0"), WafuPalette.ChakraBlue);
            _ui.CreateKpiTile(kpiRow, "内部稳定度", clan.Stability + "%", clan.Stability >= 65 ? WafuPalette.GoodJade : WafuPalette.WarnAmber);
            _ui.CreateKpiTile(kpiRow, "在世族人", clan.AliveMemberCount.ToString(), WafuPalette.AccentVermilion);

            ClanPoliticsDto pol = _bootstrap.Session.Queries.GetClanPolitics(clan.ClanId);
            if (pol != null)
            {
                RectTransform polCard = _ui.CreateCard(_pageContent, "PolCard", WafuPalette.BgSecondary, WafuPalette.Hairline, padding: 16, spacing: 10f);
                _ui.CreateSectionTitle(polCard, clan.ClanName + " · 政治与继承法", "族长 " + pol.LeaderName + " · 继承人 " + pol.HeirName, WafuPalette.AccentGold);
                _ui.CreateText(polCard, "Law", "现行继承法: <color=#C5A56A>" + pol.SuccessionLawName + "</color>", WafuType.Body, WafuPalette.TextSecondary);
                RectTransform lawBtns = _ui.CreateContainer(polCard, "LawBtns");
                _ui.AddHorizontalLayout(lawBtns.gameObject, 10f, null, TextAnchor.MiddleLeft, true, false);
                _ui.CreateButton(lawBtns, "L1", "提议指定继承制", WafuPalette.BgElevated, WafuPalette.TextPrimary, () => _presenter.Dispatch(new ChangeSuccessionLawCommand(clan.ClanId, ClanSuccessionLaw.DesignatedHeir)), WafuType.Label, 34f);
                _ui.CreateButton(lawBtns, "L2", "提议择优继承制", WafuPalette.BgElevated, WafuPalette.TextPrimary, () => _presenter.Dispatch(new ChangeSuccessionLawCommand(clan.ClanId, ClanSuccessionLaw.Meritocracy)), WafuType.Label, 34f);
                _ui.CreateButton(lawBtns, "L3", "提议血统长幼制", WafuPalette.BgElevated, WafuPalette.TextPrimary, () => _presenter.Dispatch(new ChangeSuccessionLawCommand(clan.ClanId, ClanSuccessionLaw.BloodlineSeniority)), WafuType.Label, 34f);
            }

            RectTransform roster = _ui.CreateCard(_pageContent, "RosterCard", WafuPalette.BgSecondary, null, padding: 16, spacing: 8f);
            _ui.CreateSectionTitle(roster, "族人名录", clan.AliveMemberCount + " 人在世", WafuPalette.ChakraBlue);
            for (int i = 0; i < clan.Members.Count; i++)
            {
                CharacterBriefDto m = clan.Members[i];
                if (!m.IsAlive) continue;
                Image row = _ui.CreatePanel(roster, "Mem_" + m.Id, WafuPalette.BgPanel, _ui.RoundedCardSprite, true, false);
                WafuUiFactory.SetLayout(row.gameObject, minH: 48f, prefH: 48f);
                _ui.AddHorizontalLayout(row.gameObject, 10f, new RectOffset(12, 12, 6, 6), TextAnchor.MiddleLeft, false, false);
                _ui.CreateBadge(row.transform, WafuDisplayLocalization.ClanRole(m.ClanRole), m.ClanRole == ClanRole.Leader ? WafuPalette.AccentGoldDim : WafuPalette.BgInset, m.ClanRole == ClanRole.Leader ? WafuPalette.AccentGold : WafuPalette.TextSecondary, 11);
                Text n = _ui.CreateText(row.transform, "N", m.Name + "  <color=#68778C>" + m.AgeYears + "岁 · 战力 " + m.PowerRank + " · 忠诚 " + m.ClanLoyalty + "</color>", WafuType.Label, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
                WafuUiFactory.SetLayout(n.gameObject, flexW: 1f);
                _ui.CreateButton(row.transform, "Allow", "发100津贴", WafuPalette.BgElevated, WafuPalette.AccentGold, () => _presenter.Dispatch(new GrantClanAllowanceCommand(clan.ClanId, m.Id, 100)), WafuType.Caption, 30f, 84f);
                if (m.ClanRole != ClanRole.Elder)
                {
                    _ui.CreateButton(row.transform, "Appt", "任长老", WafuPalette.GoodJadeDim, WafuPalette.GoodJade, () => _presenter.Dispatch(new AppointClanElderCommand(clan.ClanId, m.Id)), WafuType.Caption, 30f, 66f);
                }
                else
                {
                    _ui.CreateButton(row.transform, "Dism", "罢长老", WafuPalette.AccentVermilionDim, WafuPalette.AccentVermilion, () => _presenter.Dispatch(new DismissClanElderCommand(clan.ClanId, m.Id)), WafuType.Caption, 30f, 66f);
                }
                if (_snapshot.HeroSheet != null && m.Id != _snapshot.HeroSheet.Id)
                {
                    _ui.CreateButton(row.transform, "Switch", "切主控", WafuPalette.ChakraBlueDim, WafuPalette.ChakraBlue, () => _presenter.Dispatch(new SwitchControlledCharacterCommand(_snapshot.HeroSheet.Id, m.Id)), WafuType.Caption, 30f, 66f);
                }
            }
        }

        private void BuildVillageTab()
        {
            EntityId vid = _snapshot.ManagedVillage != null
                ? _snapshot.ManagedVillage.VillageId
                : (_snapshot.HeroSheet != null ? _snapshot.HeroSheet.VillageId : EntityId.None);
            if (!vid.IsValid)
            {
                RectTransform empty = _ui.CreateCard(_pageContent, "NoVillage", WafuPalette.BgSecondary, null, padding: 24, spacing: 8f);
                _ui.CreateText(empty, "Msg", "当前角色无所属忍村。", WafuType.Body, WafuPalette.TextSecondary);
                return;
            }

            VillageDashboardDto v = _bootstrap.Session.Queries.GetVillageDashboard(vid, 6);
            VillageDiplomacyDto dip = _bootstrap.Session.Queries.GetVillageDiplomacy(vid);

            RectTransform kpiRow = _ui.CreateContainer(_pageContent, "VillageKpis");
            _ui.AddHorizontalLayout(kpiRow.gameObject, 12f, null, TextAnchor.MiddleLeft, true, false);
            _ui.CreateKpiTile(kpiRow, "村库资金", v.Treasury.ToString("N0"), WafuPalette.AccentGold);
            _ui.CreateKpiTile(kpiRow, "治安度", v.Security + "%", v.Security >= 75 ? WafuPalette.GoodJade : WafuPalette.WarnAmber);
            _ui.CreateKpiTile(kpiRow, "现行税率", (v.TaxRatePermille / 10f).ToString("F1") + "%", WafuPalette.ChakraBlue);
            _ui.CreateKpiTile(kpiRow, "预备役忍者", v.PopulationPool != null ? v.PopulationPool.TotalReserveNinjas.ToString("N0") : "0", WafuPalette.AccentVermilion);

            RectTransform taxCard = _ui.CreateCard(_pageContent, "TaxCard", WafuPalette.BgSecondary, null, padding: 16, spacing: 8f);
            _ui.CreateSectionTitle(taxCard, v.VillageName + " · 税政调控", "科研设施修炼加成 +" + (v.FacilityTrainingBonus * 100).ToString("F0") + "%", WafuPalette.AccentGold);
            RectTransform sliderRow = _ui.CreateContainer(taxCard, "SliderRow");
            _ui.AddHorizontalLayout(sliderRow.gameObject, 12f, null, TextAnchor.MiddleLeft, false, false);
            Text taxValTxt = _ui.CreateText(sliderRow, "Val", "税率: " + (_taxSliderValue / 10f).ToString("F1") + "%", WafuType.Body, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            WafuUiFactory.SetLayout(taxValTxt.gameObject, minW: 110f, prefW: 110f);
            Slider slider = CreateStyledSlider(sliderRow, 50f, 250f, _taxSliderValue, val =>
            {
                _taxSliderValue = Mathf.RoundToInt(val);
                taxValTxt.text = "税率: " + (_taxSliderValue / 10f).ToString("F1") + "%";
            });
            WafuUiFactory.SetLayout(slider.gameObject, flexW: 1f, minH: 24f, prefH: 24f);
            _ui.CreateButton(sliderRow, "ApplyTax", "应用税率", WafuPalette.AccentVermilion, WafuPalette.TextPrimary, () =>
            {
                _presenter.Dispatch(new SetVillageTaxRateCommand(vid, _taxSliderValue));
            }, WafuType.Label, 32f, 96f);

            RectTransform deptCard = _ui.CreateCard(_pageContent, "DeptCard", WafuPalette.BgSecondary, null, padding: 16, spacing: 8f);
            _ui.CreateSectionTitle(deptCard, "五大职能部门", "升级提升忍村综合效率", WafuPalette.ChakraBlue);
            for (int i = 0; i < v.Departments.Count; i++)
            {
                VillageDepartmentDto d = v.Departments[i];
                Image row = _ui.CreatePanel(deptCard, "Dept_" + d.DepartmentType, WafuPalette.BgPanel, _ui.RoundedCardSprite, true, false);
                WafuUiFactory.SetLayout(row.gameObject, minH: 54f, prefH: 54f);
                _ui.AddHorizontalLayout(row.gameObject, 12f, new RectOffset(14, 14, 8, 8), TextAnchor.MiddleLeft, false, false);
                _ui.CreateBadge(row.transform, "Lv." + d.Level, WafuPalette.ChakraBlueDim, WafuPalette.ChakraBlue, 11);
                RectTransform infoCol = _ui.CreateContainer(row.transform, "Info");
                WafuUiFactory.SetLayout(infoCol.gameObject, minW: 170f, prefW: 190f);
                _ui.AddVerticalLayout(infoCol.gameObject, 2f);
                _ui.CreateText(infoCol, "Name", d.DisplayName, WafuType.Body, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
                _ui.CreateText(infoCol, "Head", "部长: " + (string.IsNullOrEmpty(d.HeadName) ? "空缺" : d.HeadName), WafuType.Micro, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleLeft, false);
                RectTransform barWrap = _ui.CreateContainer(row.transform, "EffBar");
                WafuUiFactory.SetLayout(barWrap.gameObject, flexW: 1f);
                _ui.AddVerticalLayout(barWrap.gameObject, 0f);
                _ui.CreateProgressBar(barWrap, "部门效率", d.EfficiencyPercent / 150f, d.EfficiencyPercent + "%", WafuPalette.GoodJade, 7f, WafuType.Caption);
                _ui.CreateButton(row.transform, "Up", "升级 (" + d.NextUpgradeCost + ")", WafuPalette.BgElevated, WafuPalette.AccentGold, () =>
                {
                    _presenter.Dispatch(new UpgradeVillageDepartmentCommand(vid, d.DepartmentType));
                }, WafuType.Caption, 32f, 124f, WafuPalette.Hairline);
            }

            if (dip != null)
            {
                RectTransform dipCard = _ui.CreateCard(_pageContent, "DipCard", WafuPalette.BgSecondary, null, padding: 16, spacing: 8f);
                _ui.CreateSectionTitle(dipCard, "外交关系与战争", "本村军力 " + dip.MilitaryStrength, WafuPalette.AccentVermilion);
                for (int i = 0; i < dip.Relations.Count; i++)
                {
                    DiplomaticRelationDto r = dip.Relations[i];
                    Image row = _ui.CreatePanel(dipCard, "Rel_" + r.OtherVillageId, WafuPalette.BgPanel, _ui.RoundedCardSprite, true, false);
                    WafuUiFactory.SetLayout(row.gameObject, minH: 48f, prefH: 48f);
                    _ui.AddHorizontalLayout(row.gameObject, 10f, new RectOffset(14, 14, 6, 6), TextAnchor.MiddleLeft, false, false);
                    Text vn = _ui.CreateText(row.transform, "Name", r.OtherVillageName, WafuType.Body, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
                    WafuUiFactory.SetLayout(vn.gameObject, minW: 140f, prefW: 160f);
                    _ui.CreateBadge(row.transform, r.StanceName, r.RelationScore >= 20 ? WafuPalette.GoodJadeDim : (r.RelationScore <= -20 ? WafuPalette.AccentVermilionDim : WafuPalette.BgInset), r.RelationScore >= 20 ? WafuPalette.GoodJade : (r.RelationScore <= -20 ? WafuPalette.AccentVermilion : WafuPalette.TextSecondary), 11);
                    Text sc = _ui.CreateText(row.transform, "Score", "关系值 " + r.RelationScore, WafuType.Label, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleLeft, false);
                    WafuUiFactory.SetLayout(sc.gameObject, flexW: 1f);
                    _ui.CreateButton(row.transform, "Envoy", "遣使", WafuPalette.BgElevated, WafuPalette.TextPrimary, () => _presenter.Dispatch(new ImproveVillageRelationCommand(vid, r.OtherVillageId)), WafuType.Caption, 30f, 64f);
                    _ui.CreateButton(row.transform, "Ally", "结盟", WafuPalette.GoodJadeDim, WafuPalette.GoodJade, () => _presenter.Dispatch(new FormVillageAllianceCommand(vid, r.OtherVillageId)), WafuType.Caption, 30f, 64f);
                    _ui.CreateButton(row.transform, "War", "宣战", WafuPalette.AccentVermilionDim, WafuPalette.AccentVermilion, () => _presenter.Dispatch(new DeclareVillageWarCommand(vid, r.OtherVillageId)), WafuType.Caption, 30f, 64f);
                }
            }
        }

        private void BuildHistoryTab()
        {
            WorldLodSummaryDto lod = _bootstrap.Session.Queries.GetWorldLodSummary();
            if (lod != null)
            {
                RectTransform kpiRow = _ui.CreateContainer(_pageContent, "HistKpis");
                _ui.AddHorizontalLayout(kpiRow.gameObject, 12f, null, TextAnchor.MiddleLeft, true, false);
                _ui.CreateKpiTile(kpiRow, "在世忍者总数", lod.TotalAliveNinjaPopulation.ToString("N0"), WafuPalette.AccentGold);
                _ui.CreateKpiTile(kpiRow, "Tier1 焦点人物", lod.Tier1CharacterCount.ToString("N0"), WafuPalette.ChakraBlue);
                _ui.CreateKpiTile(kpiRow, "预备役储备", lod.Tier3ReserveCount.ToString("N0"), WafuPalette.GoodJade);
                _ui.CreateKpiTile(kpiRow, "忍界平民人口", lod.TotalCivilianPopulation.ToString("N0"), WafuPalette.MysticViolet);
            }

            if (_snapshot.ManagedClan != null)
            {
                ClanBloodlineArchiveDto arch = _bootstrap.Session.Queries.GetClanBloodlineArchive(_snapshot.ManagedClan.ClanId);
                if (arch != null)
                {
                    RectTransform blArch = _ui.CreateCard(_pageContent, "BlArchCard", WafuPalette.BgSecondary, WafuPalette.Hairline, padding: 16, spacing: 8f);
                    _ui.CreateSectionTitle(blArch, arch.ClanName + " · 血统与世代档案", "最高第 " + arch.MaxGeneration + " 代 · 觉醒 " + arch.AwakenedCount + " 人", WafuPalette.AccentGold);
                    int denom = Math.Max(1, arch.AliveCount + arch.DeceasedCount);
                    for (int i = 0; i < arch.Distribution.Count; i++)
                    {
                        BloodlineCountDto d = arch.Distribution[i];
                        _ui.CreateProgressBar(blArch, d.BloodlineName + " (" + WafuDisplayLocalization.BloodlineTier(d.Tier) + ")", (float)d.TotalCount / denom, d.TotalCount + " 人 (觉醒 " + d.AwakenedCount + ")", WafuPalette.MysticViolet, 7f, WafuType.Caption);
                    }
                }
            }

            RectTransform histCard = _ui.CreateCard(_pageContent, "WorldChronicleCard", WafuPalette.BgSecondary, null, padding: 16, spacing: 6f);
            IReadOnlyList<HistoryEntryDto> hist = _bootstrap.Session.Queries.GetRecentHistory(50);
            _ui.CreateSectionTitle(histCard, "忍界编年史", "近 " + hist.Count + " 条历史记录", WafuPalette.ChakraBlue);
            for (int i = hist.Count - 1; i >= 0; i--)
            {
                CreateTimelineRow(histCard, hist[i].OccurredDate.ToString(), hist[i].Category, hist[i].Summary, WafuPalette.AccentGold);
            }
        }

        private Slider CreateStyledSlider(Transform parent, float min, float max, float value, Action<float> onChanged)
        {
            GameObject go = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            go.transform.SetParent(parent, false);
            Slider slider = go.GetComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = true;

            Image track = _ui.CreatePanel(go.transform, "Background", WafuPalette.BgInset, _ui.RoundedPillSprite, true, false);
            RectTransform trRt = track.rectTransform;
            trRt.anchorMin = new Vector2(0f, 0.3f);
            trRt.anchorMax = new Vector2(1f, 0.7f);
            trRt.offsetMin = Vector2.zero;
            trRt.offsetMax = Vector2.zero;

            RectTransform fillArea = _ui.CreateContainer(go.transform, "Fill Area");
            fillArea.anchorMin = new Vector2(0f, 0.3f);
            fillArea.anchorMax = new Vector2(1f, 0.7f);
            fillArea.offsetMin = Vector2.zero;
            fillArea.offsetMax = Vector2.zero;
            Image fill = _ui.CreatePanel(fillArea, "Fill", WafuPalette.AccentGold, _ui.RoundedPillSprite, true, false);
            WafuUiFactory.StretchFill(fill.rectTransform);

            RectTransform handleArea = _ui.CreateContainer(go.transform, "Handle Slide Area");
            WafuUiFactory.StretchFill(handleArea, 8f, 0f, 8f, 0f);
            Image handle = _ui.CreatePanel(handleArea, "Handle", WafuPalette.TextPrimary, _ui.CircleSprite, false, true);
            handle.rectTransform.sizeDelta = new Vector2(18f, 18f);

            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.value = value;
            slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));
            return slider;
        }
    }
}
