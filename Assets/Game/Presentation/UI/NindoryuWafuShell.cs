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
    /// 《忍道流》和风暗墨朱金（Wafu Ink & Vermilion）主界面 UGUI 外壳。
    /// 纯 C# 零 Prefab 零美术资源即可在团结引擎 2022.3 LTS 中呈现出高 DPI、带纸娃娃立绘、Voronoi 大地图与 10×10 SRPG 战棋的完整商业级界面。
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
            Battle = 5
        }

        [SerializeField] private string quickSaveSlot = "wafu_quick";

        private GameBootstrap _bootstrap;
        private GameHudPresenter _presenter;
        private UnityPortraitBridge _portraitBridge;
        private UnityBattlePresentationBridge _battleSink;

        private WafuUiFactory _ui;
        private ProceduralPortraitRenderer _portraitRenderer;
        private RectTransform _canvasRoot;

        // 顶部栏引用
        private Text _topWorldTitle;
        private Text _topDateText;
        private Text _topScaleText;

        // 左侧导航引用
        private readonly Dictionary<ShellTab, Image> _navBg = new Dictionary<ShellTab, Image>();
        private readonly Dictionary<ShellTab, Image> _navBar = new Dictionary<ShellTab, Image>();
        private readonly Dictionary<ShellTab, Text> _navLabel = new Dictionary<ShellTab, Text>();
        private readonly Dictionary<ShellTab, GameObject> _navBadgeGo = new Dictionary<ShellTab, GameObject>();
        private readonly Dictionary<ShellTab, Text> _navBadgeTxt = new Dictionary<ShellTab, Text>();
        private Text _railHeroName;
        private Text _railHeroSub;
        private RawImage _railMiniPortrait;

        // 主内容容器
        private ScrollRect _pageScroll;
        private RectTransform _pageContent;
        private ProceduralWorldMapView _worldMapView;
        private WafuBattleBoardView _battleBoardView;

        // 底部状态栏
        private Image _feedbackDot;
        private Text _feedbackText;

        private ShellTab _activeTab = ShellTab.Hero;
        private GameHudSnapshotDto _snapshot;
        private string _lastFeedback = "已就绪 · 全部指令严格经 CommandDispatcher 执行，表现层零直接写 Domain。";
        private bool _lastFeedbackOk = true;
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
            _portraitRenderer = new ProceduralPortraitRenderer();

            BuildChrome();

            if (_bootstrap != null && _bootstrap.Session != null)
            {
                _worldMapView.Initialize(_ui, _bootstrap.Session, DispatchResultFeedback);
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
                if (_portraitRenderer != null) _portraitRenderer.RenderPortrait(snapshot.HeroPortrait);
            }
            if (snapshot.ManagedVillage != null)
            {
                _taxSliderValue = snapshot.ManagedVillage.TaxRatePermille;
            }

            UpdateChrome();
            RenderActiveTab();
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

        private void BuildChrome()
        {
            _canvasRoot = _ui.CreateCanvasRoot("[NindoryuWafuCanvas]");

            // 全屏暗墨渐变底图
            Image bg = _ui.CreatePanel(_canvasRoot, "Backdrop", Color.white, _ui.VerticalGradientSprite, false, false);
            WafuUiFactory.StretchFill(bg.rectTransform);

            // 顶部朱金饰线
            Image topLine = _ui.CreatePanel(_canvasRoot, "TopAccentLine", WafuPalette.AccentVermilion, _ui.SolidSprite, false, false);
            topLine.rectTransform.anchorMin = new Vector2(0f, 1f);
            topLine.rectTransform.anchorMax = new Vector2(1f, 1f);
            topLine.rectTransform.pivot = new Vector2(0.5f, 1f);
            topLine.rectTransform.sizeDelta = new Vector2(0f, 3f);

            // 顶栏（64px）
            Image topBar = _ui.CreatePanel(_canvasRoot, "TopHeader", WafuPalette.BgTopBar, _ui.SolidSprite, false, false);
            topBar.rectTransform.anchorMin = new Vector2(0f, 1f);
            topBar.rectTransform.anchorMax = new Vector2(1f, 1f);
            topBar.rectTransform.pivot = new Vector2(0.5f, 1f);
            topBar.rectTransform.anchoredPosition = new Vector2(0f, -3f);
            topBar.rectTransform.sizeDelta = new Vector2(0f, 62f);

            Image topDivider = _ui.CreatePanel(topBar.transform, "BottomBorder", WafuPalette.BorderSubtle, _ui.SolidSprite, false, false);
            topDivider.rectTransform.anchorMin = Vector2.zero;
            topDivider.rectTransform.anchorMax = new Vector2(1f, 0f);
            topDivider.rectTransform.pivot = new Vector2(0.5f, 0f);
            topDivider.rectTransform.sizeDelta = new Vector2(0f, 1f);
            WafuUiFactory.IgnoreLayout(topDivider.gameObject);

            HorizontalLayoutGroup topHlg = _ui.AddHorizontalLayout(topBar.gameObject, 10f, new RectOffset(18, 18, 8, 8), TextAnchor.MiddleLeft, false, false);
            topHlg.childForceExpandWidth = false;

            // 忍道印章
            Image seal = _ui.CreatePanel(topBar.transform, "Seal", WafuPalette.AccentVermilion, _ui.RoundedCardSprite, true, false);
            WafuUiFactory.SetLayout(seal.gameObject, minW: 40f, prefW: 40f, minH: 40f, prefH: 40f);
            Text sealTxt = _ui.CreateText(seal.transform, "Glyph", "忍", 22, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleCenter, false);
            WafuUiFactory.StretchFill(sealTxt.rectTransform);

            // 标题与日期
            RectTransform titleCol = _ui.CreateContainer(topBar.transform, "TitleBlock");
            _ui.AddVerticalLayout(titleCol.gameObject, 1f);
            _topWorldTitle = _ui.CreateText(titleCol, "WorldTitle", "忍道流 · NINDORYU", 18, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            _topScaleText = _ui.CreateText(titleCol, "Scale", "加载中...", 11, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleLeft, false);
            WafuUiFactory.SetLayout(titleCol.gameObject, minW: 250f, prefW: 300f);

            Image datePill = _ui.CreatePanel(topBar.transform, "DatePill", WafuPalette.AccentGoldDim, _ui.RoundedPillSprite, true, false);
            WafuUiFactory.SetLayout(datePill.gameObject, minW: 136f, prefW: 150f, minH: 32f, prefH: 32f);
            _topDateText = _ui.CreateText(datePill.transform, "DateTxt", "—", 13, WafuPalette.AccentGold, FontStyle.Bold, TextAnchor.MiddleCenter, false);
            WafuUiFactory.StretchFill(_topDateText.rectTransform, 8f, 0f, 8f, 0f);

            RectTransform topSpacer = _ui.CreateContainer(topBar.transform, "Spacer");
            WafuUiFactory.SetLayout(topSpacer.gameObject, flexW: 1f);

            // 时间与世界预设按钮组
            _ui.CreateButton(topBar.transform, "Adv1", "+1天", WafuPalette.BgCardElevated, WafuPalette.TextPrimary, () => _presenter?.AdvanceDays(1), 13, 34f, 64f, WafuPalette.BorderSubtle);
            _ui.CreateButton(topBar.transform, "Adv30", "+30天", WafuPalette.BgCardElevated, WafuPalette.TextPrimary, () => _presenter?.AdvanceDays(30), 13, 34f, 70f, WafuPalette.BorderSubtle);
            _ui.CreateButton(topBar.transform, "Adv360", "+360天", WafuPalette.BgCardElevated, WafuPalette.AccentGold, () => _presenter?.AdvanceDays(360), 13, 34f, 78f, WafuPalette.BorderGold);

            Image vSep = _ui.CreatePanel(topBar.transform, "Sep", WafuPalette.BorderSubtle, _ui.SolidSprite, false, false);
            WafuUiFactory.SetLayout(vSep.gameObject, minW: 1f, prefW: 1f, minH: 26f, prefH: 26f);

            _ui.CreateButton(topBar.transform, "MacroBtn", "5国100域·10年史", WafuPalette.AccentVermilion, WafuPalette.TextPrimary, () =>
            {
                RestartWorld(20261228, true, 10);
            }, 13, 34f, 146f, WafuPalette.BorderGold);

            _ui.CreateButton(topBar.transform, "SaveBtn", "存档", WafuPalette.BgCardElevated, WafuPalette.GoodJade, () => _presenter?.SaveSlot(quickSaveSlot), 13, 34f, 62f, WafuPalette.GoodJade);
            _ui.CreateButton(topBar.transform, "LoadBtn", "读档", WafuPalette.BgCardElevated, WafuPalette.ChakraBlue, () =>
            {
                try
                {
                    _bootstrap.LoadSlot(quickSaveSlot);
                    RebindAfterWorldSwap();
                    ShowCommandFeedback(CommandResult.Ok("已读取存档槽位: " + quickSaveSlot));
                }
                catch (Exception ex)
                {
                    ShowCommandFeedback(CommandResult.Fail("LOAD_FAILED", ex.Message));
                }
            }, 13, 34f, 62f, WafuPalette.ChakraBlue);

            // 左侧导航栏（224px）
            Image rail = _ui.CreatePanel(_canvasRoot, "NavRail", WafuPalette.BgRail, _ui.SolidSprite, false, false);
            WafuUiFactory.StretchFill(rail.rectTransform);
            rail.rectTransform.anchorMin = new Vector2(0f, 0f);
            rail.rectTransform.anchorMax = new Vector2(0f, 1f);
            rail.rectTransform.pivot = new Vector2(0f, 0.5f);
            rail.rectTransform.offsetMin = new Vector2(0f, 36f);
            rail.rectTransform.offsetMax = new Vector2(224f, -65f);

            Image railRightBorder = _ui.CreatePanel(rail.transform, "RightBorder", WafuPalette.BorderSubtle, _ui.SolidSprite, false, false);
            railRightBorder.rectTransform.anchorMin = new Vector2(1f, 0f);
            railRightBorder.rectTransform.anchorMax = new Vector2(1f, 1f);
            railRightBorder.rectTransform.pivot = new Vector2(1f, 0.5f);
            railRightBorder.rectTransform.sizeDelta = new Vector2(1f, 0f);
            WafuUiFactory.IgnoreLayout(railRightBorder.gameObject);

            VerticalLayoutGroup railVlg = _ui.AddVerticalLayout(rail.gameObject, 6f, new RectOffset(12, 12, 16, 14), TextAnchor.UpperLeft, true, false);
            railVlg.childForceExpandHeight = false;

            _ui.CreateText(rail.transform, "NavTitle", "  系统导航", 11, WafuPalette.TextMuted, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            CreateNavButton(rail.transform, ShellTab.Hero, "主角・修炼");
            CreateNavButton(rail.transform, ShellTab.Missions, "任务・事件");
            CreateNavButton(rail.transform, ShellTab.Clan, "忍族・政治");
            CreateNavButton(rail.transform, ShellTab.Village, "忍村・外交");
            CreateNavButton(rail.transform, ShellTab.WorldMap, "忍界大地图");
            CreateNavButton(rail.transform, ShellTab.Battle, "SRPG 战棋");

            RectTransform railSpacer = _ui.CreateContainer(rail.transform, "RailSpacer");
            WafuUiFactory.SetLayout(railSpacer.gameObject, flexH: 1f);

            // 侧边迷你主角卡
            RectTransform miniCard = _ui.CreateCard(rail.transform, "MiniHeroCard", WafuPalette.BgCard, WafuPalette.BorderSubtle, padding: 10, spacing: 6f);
            HorizontalLayoutGroup miniRow = _ui.AddHorizontalLayout(_ui.CreateContainer(miniCard, "Row").gameObject, 8f, null, TextAnchor.MiddleLeft, false, false);
            GameObject miniRawGo = new GameObject("MiniPortrait", typeof(RectTransform), typeof(RawImage));
            miniRawGo.transform.SetParent(miniRow.transform, false);
            _railMiniPortrait = miniRawGo.GetComponent<RawImage>();
            _railMiniPortrait.texture = _portraitRenderer.Texture;
            WafuUiFactory.SetLayout(miniRawGo, minW: 40f, prefW: 40f, minH: 50f, prefH: 50f);

            RectTransform miniTextCol = _ui.CreateContainer(miniRow.transform, "Info");
            WafuUiFactory.SetLayout(miniTextCol.gameObject, flexW: 1f);
            _ui.AddVerticalLayout(miniTextCol.gameObject, 2f);
            _railHeroName = _ui.CreateText(miniTextCol, "Name", "—", 14, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            _railHeroSub = _ui.CreateText(miniTextCol, "Sub", "—", 11, WafuPalette.AccentGold, FontStyle.Normal, TextAnchor.MiddleLeft, false);

            // 主内容区（位于顶栏、底栏与侧栏之间）
            RectTransform workspace = _ui.CreateContainer(_canvasRoot, "Workspace");
            WafuUiFactory.StretchFill(workspace, left: 240f, bottom: 48f, right: 16f, top: 79f);

            // 通用滚动页容器（用于 Hero / Missions / Clan / Village）
            _pageScroll = _ui.CreateScrollView(workspace, "PageScroll", spacing: 14f, padding: 4);
            WafuUiFactory.StretchFill(_pageScroll.GetComponent<RectTransform>());
            _pageContent = _pageScroll.content;

            // 大地图视图容器
            RectTransform mapHost = _ui.CreateContainer(workspace, "WorldMapViewHost");
            WafuUiFactory.StretchFill(mapHost);
            _worldMapView = mapHost.gameObject.AddComponent<ProceduralWorldMapView>();
            mapHost.gameObject.SetActive(false);

            // SRPG 战棋视图容器
            RectTransform battleHost = _ui.CreateContainer(workspace, "BattleBoardViewHost");
            WafuUiFactory.StretchFill(battleHost);
            _battleBoardView = battleHost.gameObject.AddComponent<WafuBattleBoardView>();
            battleHost.gameObject.SetActive(false);

            // 底部状态回显栏（36px）
            Image footer = _ui.CreatePanel(_canvasRoot, "FooterBar", WafuPalette.BgTopBar, _ui.SolidSprite, false, false);
            footer.rectTransform.anchorMin = new Vector2(0f, 0f);
            footer.rectTransform.anchorMax = new Vector2(1f, 0f);
            footer.rectTransform.pivot = new Vector2(0.5f, 0f);
            footer.rectTransform.sizeDelta = new Vector2(0f, 36f);

            Image fTopLine = _ui.CreatePanel(footer.transform, "TopBorder", WafuPalette.BorderSubtle, _ui.SolidSprite, false, false);
            fTopLine.rectTransform.anchorMin = new Vector2(0f, 1f);
            fTopLine.rectTransform.anchorMax = new Vector2(1f, 1f);
            fTopLine.rectTransform.pivot = new Vector2(0.5f, 1f);
            fTopLine.rectTransform.sizeDelta = new Vector2(0f, 1f);
            WafuUiFactory.IgnoreLayout(fTopLine.gameObject);

            _ui.AddHorizontalLayout(footer.gameObject, 10f, new RectOffset(18, 18, 4, 4), TextAnchor.MiddleLeft, false, false);
            _feedbackDot = _ui.CreatePanel(footer.transform, "Dot", WafuPalette.GoodJade, _ui.CircleSprite, false, false);
            WafuUiFactory.SetLayout(_feedbackDot.gameObject, minW: 10f, prefW: 10f, minH: 10f, prefH: 10f);
            _feedbackText = _ui.CreateText(footer.transform, "Feedback", _lastFeedback, 13, WafuPalette.GoodJade, FontStyle.Normal, TextAnchor.MiddleLeft, false);
            WafuUiFactory.SetLayout(_feedbackText.gameObject, flexW: 1f);
            _ui.CreateText(footer.transform, "ArchTag", "和风暗墨朱金 UGUI · 只读快照驱动 · CommandDispatcher", 11, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleRight, false);
        }

        private void CreateNavButton(Transform parent, ShellTab tab, string label)
        {
            Image bg = _ui.CreatePanel(parent, "Nav_" + tab, Color.clear, _ui.RoundedCardSprite, true, true);
            WafuUiFactory.SetLayout(bg.gameObject, minH: 44f, prefH: 44f);
            Button btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => SwitchTab(tab));

            Image activeBar = _ui.CreatePanel(bg.transform, "ActiveBar", WafuPalette.AccentVermilion, _ui.RoundedPillSprite, true, false);
            activeBar.rectTransform.anchorMin = new Vector2(0f, 0.16f);
            activeBar.rectTransform.anchorMax = new Vector2(0f, 0.84f);
            activeBar.rectTransform.pivot = new Vector2(0f, 0.5f);
            activeBar.rectTransform.anchoredPosition = new Vector2(2f, 0f);
            activeBar.rectTransform.sizeDelta = new Vector2(4f, 0f);
            WafuUiFactory.IgnoreLayout(activeBar.gameObject);

            HorizontalLayoutGroup hlg = _ui.AddHorizontalLayout(bg.gameObject, 8f, new RectOffset(16, 12, 0, 0), TextAnchor.MiddleLeft, false, false);
            hlg.childForceExpandWidth = false;

            Text lbl = _ui.CreateText(bg.transform, "Label", label, 15, WafuPalette.TextSecondary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            WafuUiFactory.SetLayout(lbl.gameObject, flexW: 1f);

            Image badge = _ui.CreatePanel(bg.transform, "Badge", WafuPalette.AccentVermilion, _ui.RoundedPillSprite, true, false);
            WafuUiFactory.SetLayout(badge.gameObject, minW: 24f, prefW: 28f, minH: 20f, prefH: 20f);
            Text bTxt = _ui.CreateText(badge.transform, "Count", "0", 11, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleCenter, false);
            WafuUiFactory.StretchFill(bTxt.rectTransform);
            badge.gameObject.SetActive(false);

            _navBg[tab] = bg;
            _navBar[tab] = activeBar;
            _navLabel[tab] = lbl;
            _navBadgeGo[tab] = badge.gameObject;
            _navBadgeTxt[tab] = bTxt;
        }

        private void SwitchTab(ShellTab tab)
        {
            _activeTab = tab;
            UpdateNavHighlights();
            RenderActiveTab();
        }

        private void RestartWorld(int seed, bool macroWorld, int historyYears)
        {
            if (_bootstrap == null) return;
            _bootstrap.StartNewWorldPreset(seed, macroWorld, historyYears);
            RebindAfterWorldSwap();
        }

        private void RebindAfterWorldSwap()
        {
            if (_presenter != null)
            {
                _presenter.Dispose();
            }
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
                _topWorldTitle.text = "忍道流 · " + ws.WorldName;
                _topDateText.text = ws.CurrentDate.ToString();
                _topScaleText.text = ws.CountryCount + "国 · " + ws.RegionCount + "域 · " + ws.VillageCount + "村 · " + ws.CharacterCount + "名忍者";
            }

            if (_snapshot.HeroSheet != null)
            {
                CharacterSheetDto h = _snapshot.HeroSheet;
                _railHeroName.text = h.Name;
                _railHeroSub.text = h.PowerRank + "级 · 战力 " + h.PowerScore.ToString("F0") + " · 银 " + h.Wealth;
            }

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
                    bg.color = active ? WafuPalette.BgCardElevated : new Color(1f, 1f, 1f, 0f);
                }
                if (_navBar.TryGetValue(tab, out Image bar))
                {
                    bar.enabled = active;
                }
                if (_navLabel.TryGetValue(tab, out Text lbl))
                {
                    lbl.color = active ? WafuPalette.TextPrimary : WafuPalette.TextSecondary;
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
            Color col = _lastFeedbackOk ? WafuPalette.GoodJade : WafuPalette.BadCrimson;
            _feedbackDot.color = col;
            _feedbackText.color = col;
            _feedbackText.text = _lastFeedback;
        }

        private void RenderActiveTab()
        {
            if (_snapshot == null || _ui == null) return;

            bool isMap = _activeTab == ShellTab.WorldMap;
            bool isBattle = _activeTab == ShellTab.Battle;

            _pageScroll.gameObject.SetActive(!isMap && !isBattle);
            _worldMapView.gameObject.SetActive(isMap);
            _battleBoardView.gameObject.SetActive(isBattle);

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

            WafuUiFactory.ClearChildren(_pageContent);
            switch (_activeTab)
            {
                case ShellTab.Hero: BuildHeroTab(); break;
                case ShellTab.Missions: BuildMissionsTab(); break;
                case ShellTab.Clan: BuildClanTab(); break;
                case ShellTab.Village: BuildVillageTab(); break;
            }
        }

        private void BuildHeroTab()
        {
            CharacterSheetDto h = _snapshot.HeroSheet;
            if (h == null) return;

            // 双栏布局：左侧立绘名片 + 右侧属性与修炼队列
            RectTransform row = _ui.CreateContainer(_pageContent, "HeroRow");
            HorizontalLayoutGroup hlg = _ui.AddHorizontalLayout(row.gameObject, 16f, null, TextAnchor.UpperLeft, false, false);
            hlg.childForceExpandHeight = false;

            // 左栏：立绘 + 身份摘要
            RectTransform leftCol = _ui.CreateContainer(row, "HeroLeft");
            WafuUiFactory.SetLayout(leftCol.gameObject, minW: 320f, prefW: 320f);
            _ui.AddVerticalLayout(leftCol.gameObject, 12f);

            RectTransform portraitCard = _ui.CreateCard(leftCol, "PortraitCard", WafuPalette.BgCard, WafuPalette.BorderGold, padding: 14, spacing: 10f);
            Image pFrame = _ui.CreatePanel(portraitCard, "Frame", WafuPalette.BgInset, _ui.RoundedCardSprite, true, false);
            WafuUiFactory.SetLayout(pFrame.gameObject, minH: 340f, prefH: 340f);
            GameObject rawGo = new GameObject("PortraitRaw", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            rawGo.transform.SetParent(pFrame.transform, false);
            RawImage raw = rawGo.GetComponent<RawImage>();
            raw.texture = _portraitRenderer.Texture;
            WafuUiFactory.StretchFill(raw.rectTransform, 6f, 6f, 6f, 6f);
            AspectRatioFitter pArf = rawGo.GetComponent<AspectRatioFitter>();
            pArf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            pArf.aspectRatio = (float)ProceduralPortraitRenderer.Width / ProceduralPortraitRenderer.Height;

            RectTransform nameRow = _ui.CreateContainer(portraitCard, "NameRow");
            _ui.AddHorizontalLayout(nameRow.gameObject, 8f, null, TextAnchor.MiddleLeft, false, false);
            Text nameT = _ui.CreateText(nameRow, "Name", h.Name, 22, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            WafuUiFactory.SetLayout(nameT.gameObject, flexW: 1f);
            _ui.CreateBadge(nameRow, h.PowerRank + " · " + h.PowerScore.ToString("F0"), WafuPalette.AccentVermilion, WafuPalette.TextPrimary, 12);

            _ui.CreateText(portraitCard, "AgeRank", h.AgeYears + "岁 · " + h.LifeStage + " · " + h.NinjaRank, 13, WafuPalette.TextSecondary);
            string affil = h.IsRogue
                ? ("叛忍组织: <color=#FF9E98>" + h.OrganizationName + "</color> · 悬赏 " + h.Bounty)
                : (h.VillageName + "  /  " + h.ClanName);
            _ui.CreateText(portraitCard, "Affil", affil, 13, WafuPalette.TextMuted);

            RectTransform tagRow = _ui.CreateContainer(portraitCard, "Tags");
            _ui.AddHorizontalLayout(tagRow.gameObject, 6f, null, TextAnchor.MiddleLeft, false, false);
            _ui.CreateBadge(tagRow, h.BloodlineName + " " + h.BloodlinePurity + "%", h.IsBloodlineAwakened ? WafuPalette.AccentGoldDim : WafuPalette.BgInset, h.IsBloodlineAwakened ? WafuPalette.AccentGold : WafuPalette.TextSecondary, 11);
            if (!string.IsNullOrEmpty(h.SummonContractName))
            {
                _ui.CreateBadge(tagRow, "契约·" + h.SummonContractName, WafuPalette.ChakraBlueDim, WafuPalette.ChakraBlue, 11);
            }

            if (!h.IsRogue)
            {
                _ui.CreateButton(portraitCard, "DefectBtn", "叛逃离村", WafuPalette.BadCrimsonDim, WafuPalette.Hex("#FFACA6"), () =>
                {
                    _presenter.Dispatch(new DefectCharacterCommand(h.Id));
                }, 13, 34f, -1f, WafuPalette.BorderVermilion);
            }

            // 右栏：六维属性、修炼、通灵契约、学技、传记
            RectTransform rightCol = _ui.CreateContainer(row, "HeroRight");
            WafuUiFactory.SetLayout(rightCol.gameObject, flexW: 1f);
            _ui.AddVerticalLayout(rightCol.gameObject, 12f);

            // 六维属性卡
            RectTransform attrCard = _ui.CreateCard(rightCol, "AttrsCard", WafuPalette.BgCard, WafuPalette.BorderSubtle, padding: 16, spacing: 10f);
            _ui.CreateSectionTitle(attrCard, "六维属性与状态", "综合天赋 " + h.TalentGrade + " · 主属性 " + h.PrimaryElement, WafuPalette.AccentGold);

            RectTransform gridRow1 = _ui.CreateContainer(attrCard, "G1");
            _ui.AddHorizontalLayout(gridRow1.gameObject, 16f, null, TextAnchor.MiddleLeft, true, false);
            _ui.CreateProgressBar(gridRow1, "体魄 Body", h.Body / 100f, h.Body.ToString(), WafuPalette.AccentVermilion, 9f, 13);
            _ui.CreateProgressBar(gridRow1, "敏捷 Agility", h.Agility / 100f, h.Agility.ToString(), WafuPalette.GoodJade, 9f, 13);
            _ui.CreateProgressBar(gridRow1, "精神 Mind", h.Mind / 100f, h.Mind.ToString(), WafuPalette.VioletMystic, 9f, 13);

            RectTransform gridRow2 = _ui.CreateContainer(attrCard, "G2");
            _ui.AddHorizontalLayout(gridRow2.gameObject, 16f, null, TextAnchor.MiddleLeft, true, false);
            _ui.CreateProgressBar(gridRow2, "感知 Perception", h.Perception / 100f, h.Perception.ToString(), WafuPalette.AccentGold, 9f, 13);
            _ui.CreateProgressBar(gridRow2, "查克拉量 Chakra", h.ChakraPool / 100f, h.ChakraPool.ToString(), WafuPalette.ChakraBlue, 9f, 13);
            _ui.CreateProgressBar(gridRow2, "控制力 Control", h.ChakraControl / 100f, h.ChakraControl.ToString(), WafuPalette.Hex("#38BDF8"), 9f, 13);

            RectTransform statusPills = _ui.CreateContainer(attrCard, "StatusRow");
            _ui.AddHorizontalLayout(statusPills.gameObject, 10f, null, TextAnchor.MiddleLeft, false, false);
            _ui.CreateBadge(statusPills, "疲劳 " + h.Fatigue + "/100", h.Fatigue > 70 ? WafuPalette.BadCrimsonDim : WafuPalette.BgInset, h.Fatigue > 70 ? WafuPalette.BadCrimson : WafuPalette.TextSecondary, 12);
            _ui.CreateBadge(statusPills, "伤势 " + h.InjurySeverity + "%", h.InjurySeverity > 30 ? WafuPalette.BadCrimsonDim : WafuPalette.BgInset, h.InjurySeverity > 30 ? WafuPalette.BadCrimson : WafuPalette.TextSecondary, 12);
            _ui.CreateBadge(statusPills, "士气 " + h.Morale, WafuPalette.GoodJadeDim, WafuPalette.GoodJade, 12);
            _ui.CreateBadge(statusPills, "财富 " + h.Wealth, WafuPalette.AccentGoldDim, WafuPalette.AccentGold, 12);

            // 修炼队列卡
            RectTransform trainCard = _ui.CreateCard(rightCol, "TrainCard", WafuPalette.BgCard, WafuPalette.BorderSubtle, padding: 16, spacing: 10f);
            _ui.CreateSectionTitle(trainCard, "修炼队列与日程", "当前排队 " + h.TrainingQueue.Count + " 项", WafuPalette.ChakraBlue);
            RectTransform trBtnRow = _ui.CreateContainer(trainCard, "Btns");
            _ui.AddHorizontalLayout(trBtnRow.gameObject, 8f, null, TextAnchor.MiddleLeft, true, false);
            _ui.CreateButton(trBtnRow, "T1", "体魄 7日", WafuPalette.BgCardElevated, WafuPalette.TextPrimary, () => _presenter.Dispatch(new EnqueueTrainingCommand(h.Id, new TrainingTask(TrainingType.BodyConditioning, 7))), 13, 36f, -1f, WafuPalette.BorderSubtle);
            _ui.CreateButton(trBtnRow, "T2", "精神 7日", WafuPalette.BgCardElevated, WafuPalette.TextPrimary, () => _presenter.Dispatch(new EnqueueTrainingCommand(h.Id, new TrainingTask(TrainingType.MentalFocus, 7))), 13, 36f, -1f, WafuPalette.BorderSubtle);
            _ui.CreateButton(trBtnRow, "T3", "查克拉 7日", WafuPalette.BgCardElevated, WafuPalette.TextPrimary, () => _presenter.Dispatch(new EnqueueTrainingCommand(h.Id, new TrainingTask(TrainingType.ChakraRefining, 7))), 13, 36f, -1f, WafuPalette.BorderSubtle);
            _ui.CreateButton(trBtnRow, "T4", "控制 7日", WafuPalette.BgCardElevated, WafuPalette.TextPrimary, () => _presenter.Dispatch(new EnqueueTrainingCommand(h.Id, new TrainingTask(TrainingType.ChakraControlPractice, 7))), 13, 36f, -1f, WafuPalette.BorderSubtle);
            _ui.CreateButton(trBtnRow, "T5", "休养 3日", WafuPalette.GoodJadeDim, WafuPalette.GoodJade, () => _presenter.Dispatch(new EnqueueTrainingCommand(h.Id, new TrainingTask(TrainingType.Rest, 3))), 13, 36f, -1f, WafuPalette.GoodJade);
            _ui.CreateButton(trBtnRow, "T6", "清空", WafuPalette.BgInset, WafuPalette.TextMuted, () => _presenter.Dispatch(new ClearTrainingQueueCommand(h.Id)), 13, 36f, -1f, WafuPalette.BorderSubtle);

            // 通灵契约卡
            RectTransform summonCard = _ui.CreateCard(rightCol, "SummonCard", WafuPalette.BgCard, WafuPalette.BorderSubtle, padding: 16, spacing: 8f);
            _ui.CreateSectionTitle(summonCard, "通灵契约卷轴", "当前: " + (string.IsNullOrEmpty(h.SummonContractName) ? "未缔结" : h.SummonContractName), WafuPalette.AccentGold);
            IReadOnlyList<SummonEntryDto> summons = _bootstrap.Session.Queries.GetSummonCatalogSummary();
            RectTransform sumRow = _ui.CreateContainer(summonCard, "SumRow");
            _ui.AddHorizontalLayout(sumRow.gameObject, 8f, null, TextAnchor.MiddleLeft, true, false);
            for (int i = 0; i < summons.Count; i++)
            {
                SummonEntryDto s = summons[i];
                bool signed = string.Equals(h.SummonContractId, s.SummonId, StringComparison.Ordinal);
                _ui.CreateButton(sumRow, "Sum_" + s.SummonId,
                    s.Name + (signed ? " ✓" : " (" + s.ContractFee + ")"),
                    signed ? WafuPalette.AccentGoldDim : WafuPalette.BgCardElevated,
                    signed ? WafuPalette.AccentGold : WafuPalette.TextPrimary,
                    () => _presenter.Dispatch(new SignSummonContractCommand(h.Id, s.SummonId)),
                    12, 36f, -1f, signed ? WafuPalette.BorderGold : WafuPalette.BorderSubtle);
            }

            // 可研习忍术卡
            RectTransform skillCard = _ui.CreateCard(rightCol, "SkillCard", WafuPalette.BgCard, WafuPalette.BorderSubtle, padding: 16, spacing: 6f);
            _ui.CreateSectionTitle(skillCard, "可研习忍术（含 A/S 与血继秘术）", "已学 " + h.Skills.Count + " 项", WafuPalette.AccentVermilion);
            IReadOnlyList<LearnableSkillDto> learnable = _bootstrap.Session.Queries.GetLearnableSkills(h.Id);
            int maxShown = Mathf.Min(10, learnable.Count);
            for (int i = 0; i < maxShown; i++)
            {
                LearnableSkillDto ls = learnable[i];
                Image item = _ui.CreatePanel(skillCard, "LS_" + ls.SkillId, WafuPalette.BgCardElevated, _ui.RoundedCardSprite, true, false);
                WafuUiFactory.SetLayout(item.gameObject, minH: 40f, prefH: 40f);
                _ui.AddHorizontalLayout(item.gameObject, 10f, new RectOffset(10, 10, 4, 4), TextAnchor.MiddleLeft, false, false);
                _ui.CreateBadge(item.transform, ls.Rank.ToString(), WafuPalette.BgInset, WafuPalette.AccentGold, 11);
                Text n = _ui.CreateText(item.transform, "N", ls.Name + "  <color=#7F8A9E>(" + ls.Element + ")</color>", 13, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
                WafuUiFactory.SetLayout(n.gameObject, flexW: 1f);
                _ui.CreateBadge(item.transform, ls.CanLearn ? "可研习" : "条件未足", ls.CanLearn ? WafuPalette.GoodJadeDim : WafuPalette.BgInset, ls.CanLearn ? WafuPalette.GoodJade : WafuPalette.TextMuted, 11);
                _ui.CreateButton(item.transform, "Learn", "学习", ls.CanLearn ? WafuPalette.AccentVermilion : WafuPalette.BgInset, WafuPalette.TextPrimary, () =>
                {
                    _presenter.Dispatch(new LearnNinjaSkillCommand(h.Id, ls.SkillId));
                }, 12, 28f, 68f, ls.CanLearn ? WafuPalette.BorderGold : WafuPalette.BorderSubtle);
            }

            // 传记时间轴
            RectTransform bioCard = _ui.CreateCard(rightCol, "BioCard", WafuPalette.BgCard, WafuPalette.BorderSubtle, padding: 16, spacing: 6f);
            _ui.CreateSectionTitle(bioCard, "生平传记", "共 " + h.Biography.Count + " 条记录", WafuPalette.TextMuted);
            int bioStart = Mathf.Max(0, h.Biography.Count - 8);
            for (int i = h.Biography.Count - 1; i >= bioStart; i--)
            {
                RectTransform bRow = _ui.CreateContainer(bioCard, "Bio_" + i);
                _ui.AddHorizontalLayout(bRow.gameObject, 10f, null, TextAnchor.MiddleLeft, false, false);
                _ui.CreateBadge(bRow, h.Biography[i].OccurredDate.ToString(), WafuPalette.BgInset, WafuPalette.AccentGold, 11);
                Text s = _ui.CreateText(bRow, "Sum", h.Biography[i].Summary, 13, WafuPalette.TextSecondary, FontStyle.Normal, TextAnchor.MiddleLeft, true);
                WafuUiFactory.SetLayout(s.gameObject, flexW: 1f);
            }
        }

        private void BuildMissionsTab()
        {
            EntityId villageId = _snapshot.HeroSheet != null ? _snapshot.HeroSheet.VillageId : EntityId.None;
            EntityId clanId = _snapshot.PlayerDashboard != null ? _snapshot.PlayerDashboard.ManagedClanId : EntityId.None;

            // 待处理世界事件
            IReadOnlyList<PendingWorldEventDto> events = _bootstrap.Session.Queries.GetUnresolvedEvents();
            RectTransform evtCard = _ui.CreateCard(_pageContent, "EventsCard", WafuPalette.BgCard, events.Count > 0 ? WafuPalette.BorderGold : WafuPalette.BorderSubtle, padding: 16, spacing: 10f);
            _ui.CreateSectionTitle(evtCard, "待处理世界事件", events.Count + " 项待抉择", WafuPalette.AccentGold);
            if (events.Count == 0)
            {
                _ui.CreateText(evtCard, "None", "当前忍界风平浪静，推进时间可触发秘境与动态事件。", 13, WafuPalette.TextMuted);
            }
            for (int i = 0; i < events.Count; i++)
            {
                PendingWorldEventDto ev = events[i];
                RectTransform sub = _ui.CreateCard(evtCard, "Ev_" + ev.EventId, WafuPalette.BgCardElevated, WafuPalette.BorderSubtle, padding: 12, spacing: 8f);
                _ui.CreateText(sub, "Title", "【" + ev.Title + "】", 15, WafuPalette.AccentGold, FontStyle.Bold);
                _ui.CreateText(sub, "Desc", ev.Description, 13, WafuPalette.TextSecondary);
                RectTransform optRow = _ui.CreateContainer(sub, "Opts");
                _ui.AddHorizontalLayout(optRow.gameObject, 8f, null, TextAnchor.MiddleLeft, false, false);
                for (int o = 0; o < ev.Options.Count; o++)
                {
                    string optId = ev.Options[o].OptionId;
                    _ui.CreateButton(optRow, "Opt_" + optId, ev.Options[o].Label, WafuPalette.AccentVermilion, WafuPalette.TextPrimary, () =>
                    {
                        _presenter.Dispatch(new ResolveWorldEventCommand(ev.EventId, optId));
                    }, 13, 32f, 150f, WafuPalette.BorderGold);
                }
            }

            // 本村任务板
            if (villageId.IsValid)
            {
                IReadOnlyList<MissionBoardItemDto> missions = _bootstrap.Session.Queries.GetVillageMissionBoard(villageId, false);
                RectTransform mCard = _ui.CreateCard(_pageContent, "MissionCard", WafuPalette.BgCard, WafuPalette.BorderSubtle, padding: 16, spacing: 8f);
                _ui.CreateSectionTitle(mCard, "本村任务委托板", missions.Count + " 项委托", WafuPalette.ChakraBlue);
                for (int i = 0; i < missions.Count; i++)
                {
                    MissionBoardItemDto m = missions[i];
                    Image row = _ui.CreatePanel(mCard, "M_" + m.MissionId, WafuPalette.BgCardElevated, _ui.RoundedCardSprite, true, false);
                    WafuUiFactory.SetLayout(row.gameObject, minH: 48f, prefH: 48f);
                    _ui.AddHorizontalLayout(row.gameObject, 10f, new RectOffset(12, 12, 6, 6), TextAnchor.MiddleLeft, false, false);
                    _ui.CreateBadge(row.transform, m.Rank.ToString(), WafuPalette.AccentVermilionDark, WafuPalette.AccentGold, 12);
                    Text titleT = _ui.CreateText(row.transform, "Title", m.Title + "  <color=#7F8A9E>· 赏金 " + m.WealthReward + "</color>", 14, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
                    WafuUiFactory.SetLayout(titleT.gameObject, flexW: 1f);
                    _ui.CreateBadge(row.transform, m.Status.ToString(), WafuPalette.BgInset, WafuPalette.TextSecondary, 11);

                    if (m.Status == MissionStatus.Available && _snapshot.HeroSheet != null)
                    {
                        _ui.CreateButton(row.transform, "Auto", "自动派遣", WafuPalette.BgCard, WafuPalette.TextPrimary, () =>
                        {
                            _presenter.Dispatch(new DispatchMissionCommand(m.MissionId, new[] { _snapshot.HeroSheet.Id }, MissionResolutionMode.AutoResolve, clanId));
                        }, 12, 30f, 84f, WafuPalette.BorderSubtle);
                        if (m.RequiresBattle)
                        {
                            _ui.CreateButton(row.transform, "Man", "手动战棋", WafuPalette.ChakraBlueDim, WafuPalette.ChakraBlue, () =>
                            {
                                _presenter.Dispatch(new DispatchMissionCommand(m.MissionId, new[] { _snapshot.HeroSheet.Id }, MissionResolutionMode.ManualBattle, clanId));
                            }, 12, 30f, 84f, WafuPalette.ChakraBlue);
                        }
                    }
                    else if (m.Status == MissionStatus.PendingBattle)
                    {
                        _ui.CreateButton(row.transform, "Enter", "进入战棋", WafuPalette.AccentVermilion, WafuPalette.TextPrimary, () =>
                        {
                            _battleBoardView.StartMissionBattle(_bootstrap.Session, m.MissionId, _battleSink);
                            SwitchTab(ShellTab.Battle);
                        }, 12, 30f, 88f, WafuPalette.BorderGold);
                    }
                }
            }

            // 悬赏榜与叛忍组织
            IReadOnlyList<BountyBoardEntryDto> bounties = _bootstrap.Session.Queries.GetBountyBoard();
            RectTransform bCard = _ui.CreateCard(_pageContent, "BountyCard", WafuPalette.BgCard, WafuPalette.BorderVermilion, padding: 16, spacing: 8f);
            _ui.CreateSectionTitle(bCard, "官方叛忍悬赏榜", bounties.Count + " 名通缉犯", WafuPalette.BadCrimson);
            if (bounties.Count == 0)
            {
                _ui.CreateText(bCard, "None", "当前暂无在榜通缉叛忍。", 13, WafuPalette.TextMuted);
            }
            for (int i = 0; i < bounties.Count; i++)
            {
                BountyBoardEntryDto b = bounties[i];
                Image row = _ui.CreatePanel(bCard, "B_" + b.CharacterId, WafuPalette.BgCardElevated, _ui.RoundedCardSprite, true, false);
                WafuUiFactory.SetLayout(row.gameObject, minH: 46f, prefH: 46f);
                _ui.AddHorizontalLayout(row.gameObject, 10f, new RectOffset(12, 12, 6, 6), TextAnchor.MiddleLeft, false, false);
                _ui.CreateBadge(row.transform, "通缉", WafuPalette.BadCrimsonDim, WafuPalette.BadCrimson, 11);
                Text info = _ui.CreateText(row.transform, "Info", b.Name + "  <color=#7F8A9E>(" + b.OrganizationName + " · 战力 " + b.PowerScore.ToString("F0") + ")</color>", 14, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
                WafuUiFactory.SetLayout(info.gameObject, flexW: 1f);
                _ui.CreateBadge(row.transform, "赏金 " + b.Bounty, WafuPalette.AccentGoldDim, WafuPalette.AccentGold, 12);
                if (_snapshot.HeroSheet != null && !_snapshot.HeroSheet.IsRogue)
                {
                    _ui.CreateButton(row.transform, "Hunt", "追剿", WafuPalette.AccentVermilion, WafuPalette.TextPrimary, () =>
                    {
                        _presenter.Dispatch(new HuntRogueBountyCommand(_snapshot.HeroSheet.Id, b.CharacterId, clanId));
                    }, 12, 30f, 68f, WafuPalette.BorderGold);
                }
            }

            IReadOnlyList<RogueOrganizationDto> orgs = _bootstrap.Session.Queries.GetOrganizations();
            if (orgs.Count > 0)
            {
                RectTransform oCard = _ui.CreateCard(_pageContent, "OrgsCard", WafuPalette.BgCard, WafuPalette.BorderSubtle, padding: 14, spacing: 6f);
                _ui.CreateSectionTitle(oCard, "活跃叛忍/流浪组织", orgs.Count + " 个组织", WafuPalette.VioletMystic);
                for (int i = 0; i < orgs.Count; i++)
                {
                    RogueOrganizationDto o = orgs[i];
                    _ui.CreateText(oCard, "O_" + o.OrganizationId, "◆ " + o.Name + "  ·  恶名 " + o.Notoriety + "  ·  成员 " + o.MemberCount + "  ·  据点 " + o.HideoutRegionName, 13, WafuPalette.TextSecondary);
                }
            }
        }

        private void BuildClanTab()
        {
            ClanDashboardDto clan = _snapshot.ManagedClan;
            if (clan == null)
            {
                RectTransform empty = _ui.CreateCard(_pageContent, "NoClan", WafuPalette.BgCard, WafuPalette.BorderSubtle, padding: 24, spacing: 8f);
                _ui.CreateText(empty, "Msg", "当前无忍族管理权限（可切回个人视角或先加入忍族）。", 15, WafuPalette.TextSecondary);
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
                RectTransform polCard = _ui.CreateCard(_pageContent, "PolCard", WafuPalette.BgCard, WafuPalette.BorderGold, padding: 16, spacing: 10f);
                _ui.CreateSectionTitle(polCard, clan.ClanName + " · 政治与继承法", "族长 " + pol.LeaderName + " · 继承人 " + pol.HeirName, WafuPalette.AccentGold);
                _ui.CreateText(polCard, "Law", "现行继承法: <color=#E0B366>" + pol.SuccessionLawName + "</color>", 14, WafuPalette.TextSecondary);
                RectTransform lawBtns = _ui.CreateContainer(polCard, "LawBtns");
                _ui.AddHorizontalLayout(lawBtns.gameObject, 10f, null, TextAnchor.MiddleLeft, true, false);
                _ui.CreateButton(lawBtns, "L1", "提议指定继承制", WafuPalette.BgCardElevated, WafuPalette.TextPrimary, () => _presenter.Dispatch(new ChangeSuccessionLawCommand(clan.ClanId, ClanSuccessionLaw.DesignatedHeir)), 13, 36f, -1f, WafuPalette.BorderSubtle);
                _ui.CreateButton(lawBtns, "L2", "提议择优继承制", WafuPalette.BgCardElevated, WafuPalette.TextPrimary, () => _presenter.Dispatch(new ChangeSuccessionLawCommand(clan.ClanId, ClanSuccessionLaw.Meritocracy)), 13, 36f, -1f, WafuPalette.BorderSubtle);
                _ui.CreateButton(lawBtns, "L3", "提议血统长幼制", WafuPalette.BgCardElevated, WafuPalette.TextPrimary, () => _presenter.Dispatch(new ChangeSuccessionLawCommand(clan.ClanId, ClanSuccessionLaw.BloodlineSeniority)), 13, 36f, -1f, WafuPalette.BorderSubtle);
            }

            RectTransform roster = _ui.CreateCard(_pageContent, "RosterCard", WafuPalette.BgCard, WafuPalette.BorderSubtle, padding: 16, spacing: 8f);
            _ui.CreateSectionTitle(roster, "族人名录", clan.AliveMemberCount + " 人在世", WafuPalette.ChakraBlue);
            for (int i = 0; i < clan.Members.Count; i++)
            {
                CharacterBriefDto m = clan.Members[i];
                if (!m.IsAlive) continue;
                Image row = _ui.CreatePanel(roster, "Mem_" + m.Id, WafuPalette.BgCardElevated, _ui.RoundedCardSprite, true, false);
                WafuUiFactory.SetLayout(row.gameObject, minH: 48f, prefH: 48f);
                _ui.AddHorizontalLayout(row.gameObject, 10f, new RectOffset(12, 12, 6, 6), TextAnchor.MiddleLeft, false, false);
                _ui.CreateBadge(row.transform, m.ClanRole.ToString(), m.ClanRole == ClanRole.Leader ? WafuPalette.AccentGoldDim : WafuPalette.BgInset, m.ClanRole == ClanRole.Leader ? WafuPalette.AccentGold : WafuPalette.TextSecondary, 11);
                Text n = _ui.CreateText(row.transform, "N", m.Name + "  <color=#7F8A9E>" + m.AgeYears + "岁 · 战力 " + m.PowerRank + " · 忠诚 " + m.ClanLoyalty + "</color>", 13, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
                WafuUiFactory.SetLayout(n.gameObject, flexW: 1f);

                _ui.CreateButton(row.transform, "Allow", "发100津贴", WafuPalette.BgCard, WafuPalette.AccentGold, () => _presenter.Dispatch(new GrantClanAllowanceCommand(clan.ClanId, m.Id, 100)), 12, 30f, 84f, WafuPalette.BorderSubtle);
                if (m.ClanRole != ClanRole.Elder)
                {
                    _ui.CreateButton(row.transform, "Appt", "任长老", WafuPalette.GoodJadeDim, WafuPalette.GoodJade, () => _presenter.Dispatch(new AppointClanElderCommand(clan.ClanId, m.Id)), 12, 30f, 66f, WafuPalette.GoodJade);
                }
                else
                {
                    _ui.CreateButton(row.transform, "Dism", "罢长老", WafuPalette.BadCrimsonDim, WafuPalette.BadCrimson, () => _presenter.Dispatch(new DismissClanElderCommand(clan.ClanId, m.Id)), 12, 30f, 66f, WafuPalette.BadCrimson);
                }
                if (_snapshot.HeroSheet != null && m.Id != _snapshot.HeroSheet.Id)
                {
                    _ui.CreateButton(row.transform, "Switch", "切主控", WafuPalette.ChakraBlueDim, WafuPalette.ChakraBlue, () => _presenter.Dispatch(new SwitchControlledCharacterCommand(_snapshot.HeroSheet.Id, m.Id)), 12, 30f, 66f, WafuPalette.ChakraBlue);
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
                RectTransform empty = _ui.CreateCard(_pageContent, "NoVillage", WafuPalette.BgCard, WafuPalette.BorderSubtle, padding: 24, spacing: 8f);
                _ui.CreateText(empty, "Msg", "当前角色无所属忍村。", 15, WafuPalette.TextSecondary);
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

            // 税率调节卡
            RectTransform taxCard = _ui.CreateCard(_pageContent, "TaxCard", WafuPalette.BgCard, WafuPalette.BorderSubtle, padding: 16, spacing: 8f);
            _ui.CreateSectionTitle(taxCard, v.VillageName + " · 税政调控", "科研设施修炼加成 +" + (v.FacilityTrainingBonus * 100).ToString("F0") + "%", WafuPalette.AccentGold);
            RectTransform sliderRow = _ui.CreateContainer(taxCard, "SliderRow");
            _ui.AddHorizontalLayout(sliderRow.gameObject, 12f, null, TextAnchor.MiddleLeft, false, false);
            Text taxValTxt = _ui.CreateText(sliderRow, "Val", "税率: " + (_taxSliderValue / 10f).ToString("F1") + "%", 14, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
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
            }, 13, 32f, 96f, WafuPalette.BorderGold);

            // 五大职能部门
            RectTransform deptCard = _ui.CreateCard(_pageContent, "DeptCard", WafuPalette.BgCard, WafuPalette.BorderSubtle, padding: 16, spacing: 8f);
            _ui.CreateSectionTitle(deptCard, "五大职能部门", "点击升级提升忍村综合效率", WafuPalette.ChakraBlue);
            for (int i = 0; i < v.Departments.Count; i++)
            {
                VillageDepartmentDto d = v.Departments[i];
                Image row = _ui.CreatePanel(deptCard, "Dept_" + d.DepartmentType, WafuPalette.BgCardElevated, _ui.RoundedCardSprite, true, false);
                WafuUiFactory.SetLayout(row.gameObject, minH: 56f, prefH: 56f);
                _ui.AddHorizontalLayout(row.gameObject, 12f, new RectOffset(14, 14, 8, 8), TextAnchor.MiddleLeft, false, false);
                _ui.CreateBadge(row.transform, "Lv." + d.Level, WafuPalette.ChakraBlueDim, WafuPalette.ChakraBlue, 12);
                RectTransform infoCol = _ui.CreateContainer(row.transform, "Info");
                WafuUiFactory.SetLayout(infoCol.gameObject, minW: 180f, prefW: 200f);
                _ui.AddVerticalLayout(infoCol.gameObject, 2f);
                _ui.CreateText(infoCol, "Name", d.DisplayName, 14, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
                _ui.CreateText(infoCol, "Head", "部长: " + (string.IsNullOrEmpty(d.HeadName) ? "空缺" : d.HeadName), 11, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleLeft, false);
                RectTransform barWrap = _ui.CreateContainer(row.transform, "EffBar");
                WafuUiFactory.SetLayout(barWrap.gameObject, flexW: 1f);
                _ui.AddVerticalLayout(barWrap.gameObject, 0f);
                _ui.CreateProgressBar(barWrap, "部门效率", d.EfficiencyPercent / 150f, d.EfficiencyPercent + "%", WafuPalette.GoodJade, 8f, 12);
                _ui.CreateButton(row.transform, "Up", "升级 (" + d.NextUpgradeCost + ")", WafuPalette.BgCard, WafuPalette.AccentGold, () =>
                {
                    _presenter.Dispatch(new UpgradeVillageDepartmentCommand(vid, d.DepartmentType));
                }, 12, 32f, 124f, WafuPalette.BorderGold);
            }

            // 外交关系与战争
            if (dip != null)
            {
                RectTransform dipCard = _ui.CreateCard(_pageContent, "DipCard", WafuPalette.BgCard, WafuPalette.BorderSubtle, padding: 16, spacing: 8f);
                _ui.CreateSectionTitle(dipCard, "外交关系与战争", "本村军力 " + dip.MilitaryStrength, WafuPalette.AccentVermilion);
                for (int i = 0; i < dip.Relations.Count; i++)
                {
                    DiplomaticRelationDto r = dip.Relations[i];
                    Image row = _ui.CreatePanel(dipCard, "Rel_" + r.OtherVillageId, WafuPalette.BgCardElevated, _ui.RoundedCardSprite, true, false);
                    WafuUiFactory.SetLayout(row.gameObject, minH: 48f, prefH: 48f);
                    _ui.AddHorizontalLayout(row.gameObject, 10f, new RectOffset(14, 14, 6, 6), TextAnchor.MiddleLeft, false, false);
                    Text vn = _ui.CreateText(row.transform, "Name", r.OtherVillageName, 14, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
                    WafuUiFactory.SetLayout(vn.gameObject, minW: 140f, prefW: 160f);
                    _ui.CreateBadge(row.transform, r.StanceName, r.RelationScore >= 20 ? WafuPalette.GoodJadeDim : (r.RelationScore <= -20 ? WafuPalette.BadCrimsonDim : WafuPalette.BgInset), r.RelationScore >= 20 ? WafuPalette.GoodJade : (r.RelationScore <= -20 ? WafuPalette.BadCrimson : WafuPalette.TextSecondary), 11);
                    Text sc = _ui.CreateText(row.transform, "Score", "关系值 " + r.RelationScore, 13, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleLeft, false);
                    WafuUiFactory.SetLayout(sc.gameObject, flexW: 1f);
                    _ui.CreateButton(row.transform, "Envoy", "遣使", WafuPalette.BgCard, WafuPalette.TextPrimary, () => _presenter.Dispatch(new ImproveVillageRelationCommand(vid, r.OtherVillageId)), 12, 30f, 64f, WafuPalette.BorderSubtle);
                    _ui.CreateButton(row.transform, "Ally", "结盟", WafuPalette.GoodJadeDim, WafuPalette.GoodJade, () => _presenter.Dispatch(new FormVillageAllianceCommand(vid, r.OtherVillageId)), 12, 30f, 64f, WafuPalette.GoodJade);
                    _ui.CreateButton(row.transform, "War", "宣战", WafuPalette.BadCrimsonDim, WafuPalette.BadCrimson, () => _presenter.Dispatch(new DeclareVillageWarCommand(vid, r.OtherVillageId)), 12, 30f, 64f, WafuPalette.BadCrimson);
                }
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
            handle.rectTransform.sizeDelta = new Vector2(20f, 20f);

            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.value = value;
            slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));
            return slider;
        }
    }
}
