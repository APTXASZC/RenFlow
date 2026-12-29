using System;
using System.Collections.Generic;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Presentation;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Battle;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.World;
using UnityEngine;
using UnityEngine.UI;

namespace Nindoryu.Presentation.UI
{
    /// <summary>
    /// 和风暗墨朱金 UGUI 10×10 SRPG 战棋视图。
    /// 使用 100 个复用格子按钮（零点击 GC）、顶部 CT 行动条、技能卡片与色彩分级战况演出队列。
    /// 全部规则推演均走纯 C# BattlePresentationBridge / BattleEngine。
    /// </summary>
    public sealed class WafuBattleBoardView : MonoBehaviour
    {
        private sealed class TileCellWidgets
        {
            public GridCoord Coord;
            public Image Bg;
            public Image HighlightBorder;
            public Text Glyph;
            public Text ElevTag;
            public GameObject UnitBadge;
            public Image UnitBadgeBg;
            public Image ActiveRing;
            public Text UnitName;
            public GameObject SummonDot;
            public RectTransform HpFill;
            public RectTransform CkFill;
        }

        private WafuUiFactory _ui;
        private GameSession _session;
        private IBattlePresentationSink _sink;
        private Action<CommandResult> _onCommandResult;

        private BattleEngine _engine;
        private BattlePresentationBridge _bridge;
        private EntityId _activeMissionId = EntityId.None;
        private string _selectedSkillId = string.Empty;
        private bool _inMoveMode = true;

        private GameObject _emptyStateRoot;
        private GameObject _activeBattleRoot;
        private RectTransform _topBarRow;
        private RectTransform _turnOrderRow;
        private RectTransform _boardGridContainer;
        private RectTransform _sideActiveUnitCard;
        private RectTransform _skillListContent;
        private RectTransform _cueListContent;

        private readonly Dictionary<GridCoord, TileCellWidgets> _tilePool = new Dictionary<GridCoord, TileCellWidgets>();
        private readonly HashSet<GridCoord> _reachableSet = new HashSet<GridCoord>();
        private readonly HashSet<GridCoord> _castableSet = new HashSet<GridCoord>();
        private BattleUnitViewDto _currentActiveUnit;

        public bool HasActiveBattle => _engine != null && _bridge != null;

        public void Initialize(WafuUiFactory ui, GameSession session, IBattlePresentationSink sink, Action<CommandResult> onCommandResult)
        {
            _ui = ui;
            _session = session;
            _sink = sink;
            _onCommandResult = onCommandResult;
            BuildShell();
            RefreshView();
        }

        public void RebindSession(GameSession session)
        {
            _session = session;
            _engine = null;
            _bridge = null;
            _activeMissionId = EntityId.None;
            RefreshView();
        }

        public void StartMissionBattle(GameSession session, EntityId missionId, IBattlePresentationSink sink)
        {
            if (session == null || !missionId.IsValid) return;
            _session = session;
            _sink = sink;
            _engine = session.CreateBattleForPendingMission(missionId);
            _bridge = new BattlePresentationBridge(_engine, sink);
            _activeMissionId = missionId;
            _inMoveMode = true;
            _selectedSkillId = string.Empty;
            RefreshView();
        }

        public void StartSandboxDuel()
        {
            if (_session == null) return;
            BattleGrid grid = new BattleGrid(10, 10, _session.TerrainCatalog, TerrainType.Plain);
            grid.SetTerrain(new GridCoord(4, 3), TerrainType.River, _session.TerrainCatalog);
            grid.SetTerrain(new GridCoord(4, 4), TerrainType.River, _session.TerrainCatalog);
            grid.SetTerrain(new GridCoord(5, 4), TerrainType.River, _session.TerrainCatalog);
            grid.SetTerrain(new GridCoord(3, 2), TerrainType.Forest, _session.TerrainCatalog);
            grid.SetTerrain(new GridCoord(6, 6), TerrainType.Forest, _session.TerrainCatalog);
            grid.SetTerrain(new GridCoord(2, 5), TerrainType.Mountain, _session.TerrainCatalog, updateElevation: true);
            grid.SetTerrain(new GridCoord(7, 4), TerrainType.Mountain, _session.TerrainCatalog, updateElevation: true);
            grid.SetObstacle(new GridCoord(3, 6), true);
            grid.SetObstacle(new GridCoord(6, 3), true);

            SkillCatalog sk = _session.SkillCatalog;
            List<BattleUnitPlacement> placements = new List<BattleUnitPlacement>
            {
                new BattleUnitPlacement(MakeSandboxUnit(800001, "炎帝", new CoreAttributes(48, 46, 66, 54, 70, 62), ChakraElement.Flame, sk, "sum_flame_salamander", "sk_basic_strike", "sk_flame_fireball", "sk_bl_crimson_phoenix", "sk_summon_contract_beast"), BattleTeam.Player, new GridCoord(1, 2)),
                new BattleUnitPlacement(MakeSandboxUnit(800002, "星瞳", new CoreAttributes(42, 58, 60, 60, 62, 60), ChakraElement.Thunder, sk, string.Empty, "sk_basic_strike", "sk_thunder_arc", "sk_bl_void_star_gaze", "sk_body_substitution"), BattleTeam.Player, new GridCoord(1, 4)),
                new BattleUnitPlacement(MakeSandboxUnit(800003, "铁骨", new CoreAttributes(66, 44, 36, 42, 52, 44), ChakraElement.Earth, sk, string.Empty, "sk_basic_strike", "sk_bl_steel_diamond_fist", "sk_body_substitution"), BattleTeam.Player, new GridCoord(2, 6)),
                new BattleUnitPlacement(MakeSandboxUnit(800004, "碧潮", new CoreAttributes(44, 42, 54, 48, 66, 58), ChakraElement.Tide, sk, "sum_tide_slug", "sk_basic_strike", "sk_tide_surge", "sk_medical_palm", "sk_summon_contract_beast"), BattleTeam.Player, new GridCoord(1, 7)),
                new BattleUnitPlacement(MakeSandboxUnit(800101, "赤牙", new CoreAttributes(48, 44, 54, 46, 56, 50), ChakraElement.Flame, sk, string.Empty, "sk_basic_strike", "sk_flame_fireball"), BattleTeam.Enemy, new GridCoord(8, 2)),
                new BattleUnitPlacement(MakeSandboxUnit(800102, "苍岚", new CoreAttributes(42, 56, 50, 48, 54, 48), ChakraElement.Gale, sk, string.Empty, "sk_basic_strike", "sk_gale_blade"), BattleTeam.Enemy, new GridCoord(8, 4)),
                new BattleUnitPlacement(MakeSandboxUnit(800103, "玄雷", new CoreAttributes(44, 50, 56, 50, 56, 52), ChakraElement.Thunder, sk, string.Empty, "sk_basic_strike", "sk_thunder_arc"), BattleTeam.Enemy, new GridCoord(8, 6)),
                new BattleUnitPlacement(MakeSandboxUnit(800104, "岩卫", new CoreAttributes(60, 36, 40, 40, 48, 42), ChakraElement.Earth, sk, string.Empty, "sk_basic_strike", "sk_earth_rampart"), BattleTeam.Enemy, new GridCoord(7, 7))
            };

            _engine = new BattleEngine(grid, placements, Environment.TickCount & 0x7FFFFFFF, _session.BalanceConfig, sk, _session.TerrainCatalog, _session.SummonCatalog);
            _bridge = new BattlePresentationBridge(_engine, _sink);
            _activeMissionId = EntityId.None;
            _inMoveMode = true;
            _selectedSkillId = string.Empty;
            RefreshView();
        }

        private void BuildShell()
        {
            WafuUiFactory.ClearChildren(transform);
            _tilePool.Clear();

            // 空状态卡片
            RectTransform emptyWrap = _ui.CreateContainer(transform, "EmptyState");
            WafuUiFactory.StretchFill(emptyWrap);
            _emptyStateRoot = emptyWrap.gameObject;

            RectTransform emptyCard = _ui.CreateCard(emptyWrap, "EmptyCard", WafuPalette.BgCard, WafuPalette.BorderGold, padding: 36, spacing: 14f, autoFitHeight: false);
            RectTransform ecRt = emptyCard;
            ecRt.anchorMin = new Vector2(0.5f, 0.5f);
            ecRt.anchorMax = new Vector2(0.5f, 0.5f);
            ecRt.pivot = new Vector2(0.5f, 0.5f);
            ecRt.sizeDelta = new Vector2(600f, 260f);

            Image seal = _ui.CreatePanel(emptyCard, "Seal", WafuPalette.AccentVermilion, _ui.RoundedCardSprite, true, false);
            WafuUiFactory.SetLayout(seal.gameObject, minW: 54f, prefW: 54f, minH: 54f, prefH: 54f);
            Text sealTxt = _ui.CreateText(seal.transform, "T", "战", 28, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleCenter, false);
            WafuUiFactory.StretchFill(sealTxt.rectTransform);

            _ui.CreateText(emptyCard, "Title", "SRPG 忍界战棋演武场", 24, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft);
            _ui.CreateText(emptyCard, "Desc", "基于纯 C# 确定性 BattleEngine 驱动（10×10 地形高差 / A* 寻路 / CT 行动条 / 血继秘术 / 通灵召唤）。可立即开启 4v4 沙盒演武，或在「任务・事件」页签接入待战任务。", 14, WafuPalette.TextSecondary, FontStyle.Normal, TextAnchor.MiddleLeft);
            _ui.CreateButton(emptyCard, "StartSandboxBtn", "开启 4v4 沙盒演武（含通灵与血继秘术）", WafuPalette.AccentVermilion, WafuPalette.TextPrimary, StartSandboxDuel, 15, 44f, 320f, WafuPalette.BorderGold);

            // 激活战斗根容器
            RectTransform activeWrap = _ui.CreateContainer(transform, "ActiveBattleRoot");
            WafuUiFactory.StretchFill(activeWrap);
            _activeBattleRoot = activeWrap.gameObject;
            VerticalLayoutGroup mainVlg = _ui.AddVerticalLayout(activeWrap.gameObject, 10f, null, TextAnchor.UpperLeft, true, false);
            mainVlg.childForceExpandHeight = false;

            // 顶部控制栏
            Image topBar = _ui.CreatePanel(activeWrap, "BattleTopBar", WafuPalette.BgCard, _ui.RoundedCardSprite, true, false);
            WafuUiFactory.SetLayout(topBar.gameObject, minH: 48f, prefH: 48f);
            _topBarRow = topBar.rectTransform;
            _ui.AddHorizontalLayout(topBar.gameObject, 10f, new RectOffset(14, 14, 6, 6), TextAnchor.MiddleLeft, false, false);

            // CT 行动条
            Image ctBar = _ui.CreatePanel(activeWrap, "CtStrip", WafuPalette.BgInset, _ui.RoundedCardSprite, true, false);
            WafuUiFactory.SetLayout(ctBar.gameObject, minH: 44f, prefH: 44f);
            _turnOrderRow = ctBar.rectTransform;
            _ui.AddHorizontalLayout(ctBar.gameObject, 8f, new RectOffset(12, 12, 6, 6), TextAnchor.MiddleLeft, false, false);

            // 主体双栏：棋盘 + 右侧战术板
            RectTransform bodyRow = _ui.CreateContainer(activeWrap, "BattleBody");
            WafuUiFactory.SetLayout(bodyRow.gameObject, flexW: 1f, flexH: 1f);
            HorizontalLayoutGroup bodyHlg = _ui.AddHorizontalLayout(bodyRow.gameObject, 14f, null, TextAnchor.UpperLeft, false, true);
            bodyHlg.childForceExpandHeight = true;

            // 左侧棋盘框
            Image boardFrame = _ui.CreatePanel(bodyRow, "BoardFrame", WafuPalette.BgInset, _ui.RoundedCardSprite, true, false);
            WafuUiFactory.SetLayout(boardFrame.gameObject, flexW: 1f, flexH: 1f, minH: 420f);
            Image boardBorder = _ui.CreatePanel(boardFrame.transform, "Border", WafuPalette.Hairline, _ui.RoundedBorderSprite, true, false);
            WafuUiFactory.StretchFill(boardBorder.rectTransform);
            WafuUiFactory.IgnoreLayout(boardBorder.gameObject);

            RectTransform aspectHolder = _ui.CreateContainer(boardFrame.transform, "BoardAspect");
            WafuUiFactory.StretchFill(aspectHolder, 10f, 10f, 10f, 10f);
            AspectRatioFitter arf = aspectHolder.gameObject.AddComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            arf.aspectRatio = 1f;

            _boardGridContainer = _ui.CreateContainer(aspectHolder, "Grid10x10");
            WafuUiFactory.StretchFill(_boardGridContainer);
            GridLayoutGroup grid = _boardGridContainer.gameObject.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 10;
            grid.spacing = new Vector2(4f, 4f);
            grid.childAlignment = TextAnchor.MiddleCenter;
            grid.cellSize = new Vector2(68f, 68f);

            // 右侧战术与日志面板
            Image sideFrame = _ui.CreatePanel(bodyRow, "TacticalPanel", WafuPalette.BgSecondary, _ui.RoundedCardSprite, true, false);
            WafuUiFactory.SetLayout(sideFrame.gameObject, minW: 360f, prefW: 360f, flexH: 1f);
            Image sideBorder = _ui.CreatePanel(sideFrame.transform, "Border", WafuPalette.Hairline, _ui.RoundedBorderSprite, true, false);
            WafuUiFactory.StretchFill(sideBorder.rectTransform);
            WafuUiFactory.IgnoreLayout(sideBorder.gameObject);

            VerticalLayoutGroup sideVlg = _ui.AddVerticalLayout(sideFrame.gameObject, 10f, new RectOffset(12, 12, 12, 12), TextAnchor.UpperLeft, true, false);
            sideVlg.childForceExpandHeight = false;

            _sideActiveUnitCard = _ui.CreateCard(sideFrame.transform, "ActiveUnitCard", WafuPalette.BgCardElevated, WafuPalette.BorderGold, padding: 12, spacing: 6f);

            _ui.CreateSectionTitle(sideFrame.transform, "可用忍术", "点击选中施放目标格", WafuPalette.ChakraBlue);
            ScrollRect skillScroll = _ui.CreateScrollView(sideFrame.transform, "SkillScroll", spacing: 6f, padding: 2);
            WafuUiFactory.SetLayout(skillScroll.gameObject, minH: 170f, prefH: 200f, flexH: 0.45f);
            _skillListContent = skillScroll.content;

            _ui.CreateSectionTitle(sideFrame.transform, "战况演出队列", "BattlePresentationBridge", WafuPalette.AccentGold);
            ScrollRect cueScroll = _ui.CreateScrollView(sideFrame.transform, "CueScroll", spacing: 4f, padding: 2);
            WafuUiFactory.SetLayout(cueScroll.gameObject, minH: 140f, flexH: 0.55f);
            _cueListContent = cueScroll.content;
        }

        private void EnsureTilePoolBuilt(int width, int height)
        {
            if (_tilePool.Count == width * height) return;
            WafuUiFactory.ClearChildren(_boardGridContainer);
            _tilePool.Clear();

            Rect boardRect = _boardGridContainer.rect;
            GridLayoutGroup grid = _boardGridContainer.GetComponent<GridLayoutGroup>();
            float side = Mathf.Max(360f, Mathf.Min(boardRect.width, boardRect.height));
            float cellSz = (side - 4f * (width - 1)) / width;
            grid.cellSize = new Vector2(cellSz, cellSz);
            grid.constraintCount = width;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    GridCoord coord = new GridCoord(x, y);
                    Image bg = _ui.CreatePanel(_boardGridContainer, "Cell_" + x + "_" + y, WafuPalette.BgCard, _ui.RoundedCardSprite, true, true);
                    Button btn = bg.gameObject.AddComponent<Button>();
                    btn.targetGraphic = bg;
                    btn.onClick.AddListener(() => OnCellClicked(coord));

                    Image hl = _ui.CreatePanel(bg.transform, "HL", Color.clear, _ui.RoundedBorderSprite, true, false);
                    WafuUiFactory.StretchFill(hl.rectTransform);
                    hl.enabled = false;

                    Text glyph = _ui.CreateText(bg.transform, "Glyph", string.Empty, 16, new Color(1f, 1f, 1f, 0.25f), FontStyle.Bold, TextAnchor.MiddleCenter, false);
                    WafuUiFactory.StretchFill(glyph.rectTransform);

                    Text elev = _ui.CreateText(bg.transform, "Elev", string.Empty, 10, WafuPalette.AccentGold, FontStyle.Bold, TextAnchor.UpperRight, false);
                    WafuUiFactory.StretchFill(elev.rectTransform, 2f, 2f, 4f, 2f);

                    // 单位徽章
                    Image unitBg = _ui.CreatePanel(bg.transform, "UnitBadge", WafuPalette.ChakraBlue, _ui.RoundedCardSprite, true, false);
                    WafuUiFactory.StretchFill(unitBg.rectTransform, 4f, 4f, 4f, 4f);

                    Image activeRing = _ui.CreatePanel(unitBg.transform, "ActiveRing", WafuPalette.AccentGold, _ui.RoundedBorderSprite, true, false);
                    WafuUiFactory.StretchFill(activeRing.rectTransform, -1f, -1f, -1f, -1f);
                    activeRing.enabled = false;

                    Text uName = _ui.CreateText(unitBg.transform, "Name", string.Empty, 14, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleCenter, false);
                    WafuUiFactory.StretchFill(uName.rectTransform, 2f, 14f, 2f, 4f);

                    Image sumDot = _ui.CreatePanel(unitBg.transform, "SummonTag", WafuPalette.AccentGold, _ui.CircleSprite, false, false);
                    RectTransform sumRt = sumDot.rectTransform;
                    sumRt.anchorMin = new Vector2(0f, 1f);
                    sumRt.anchorMax = new Vector2(0f, 1f);
                    sumRt.pivot = new Vector2(0f, 1f);
                    sumRt.anchoredPosition = new Vector2(3f, -3f);
                    sumRt.sizeDelta = new Vector2(15f, 15f);
                    Text sumTxt = _ui.CreateText(sumDot.transform, "S", "灵", 9, WafuPalette.BgCanvas, FontStyle.Bold, TextAnchor.MiddleCenter, false);
                    WafuUiFactory.StretchFill(sumTxt.rectTransform);

                    // HP / CK 双条
                    Image hpTrack = _ui.CreatePanel(unitBg.transform, "HpTrack", new Color(0f, 0f, 0f, 0.55f), _ui.SolidSprite, false, false);
                    RectTransform hpTrRt = hpTrack.rectTransform;
                    hpTrRt.anchorMin = new Vector2(0.08f, 0f);
                    hpTrRt.anchorMax = new Vector2(0.92f, 0f);
                    hpTrRt.pivot = new Vector2(0.5f, 0f);
                    hpTrRt.anchoredPosition = new Vector2(0f, 8f);
                    hpTrRt.sizeDelta = new Vector2(0f, 5f);
                    Image hpFill = _ui.CreatePanel(hpTrack.transform, "Fill", WafuPalette.GoodJade, _ui.SolidSprite, false, false);

                    Image ckTrack = _ui.CreatePanel(unitBg.transform, "CkTrack", new Color(0f, 0f, 0f, 0.55f), _ui.SolidSprite, false, false);
                    RectTransform ckTrRt = ckTrack.rectTransform;
                    ckTrRt.anchorMin = new Vector2(0.08f, 0f);
                    ckTrRt.anchorMax = new Vector2(0.92f, 0f);
                    ckTrRt.pivot = new Vector2(0.5f, 0f);
                    ckTrRt.anchoredPosition = new Vector2(0f, 3f);
                    ckTrRt.sizeDelta = new Vector2(0f, 3f);
                    Image ckFill = _ui.CreatePanel(ckTrack.transform, "Fill", WafuPalette.ChakraBlue, _ui.SolidSprite, false, false);

                    unitBg.gameObject.SetActive(false);

                    _tilePool[coord] = new TileCellWidgets
                    {
                        Coord = coord,
                        Bg = bg,
                        HighlightBorder = hl,
                        Glyph = glyph,
                        ElevTag = elev,
                        UnitBadge = unitBg.gameObject,
                        UnitBadgeBg = unitBg,
                        ActiveRing = activeRing,
                        UnitName = uName,
                        SummonDot = sumDot.gameObject,
                        HpFill = hpFill.rectTransform,
                        CkFill = ckFill.rectTransform
                    };
                }
            }
        }

        private void LateUpdate()
        {
            // 动态适配窗口尺寸缩放时同步 10×10 格大小
            if (_activeBattleRoot != null && _activeBattleRoot.activeInHierarchy && _boardGridContainer != null && _engine != null)
            {
                Rect r = _boardGridContainer.rect;
                if (r.width > 100f && r.height > 100f)
                {
                    GridLayoutGroup grid = _boardGridContainer.GetComponent<GridLayoutGroup>();
                    int w = _engine.Grid.Width;
                    float target = (Mathf.Min(r.width, r.height) - 4f * (w - 1)) / w;
                    if (Mathf.Abs(grid.cellSize.x - target) > 1.5f)
                    {
                        grid.cellSize = new Vector2(target, target);
                    }
                }
            }
        }

        public void RefreshView()
        {
            if (_ui == null) return;
            bool hasBattle = _engine != null && _bridge != null;
            _emptyStateRoot.SetActive(!hasBattle);
            _activeBattleRoot.SetActive(hasBattle);
            if (!hasBattle) return;

            BattleBoardSnapshotDto snap = _bridge.CaptureBoardSnapshot();
            EnsureTilePoolBuilt(snap.Width, snap.Height);

            Dictionary<EntityId, BattleUnitViewDto> unitById = new Dictionary<EntityId, BattleUnitViewDto>();
            Dictionary<GridCoord, BattleUnitViewDto> unitByCoord = new Dictionary<GridCoord, BattleUnitViewDto>();
            _currentActiveUnit = null;
            for (int i = 0; i < snap.Units.Count; i++)
            {
                BattleUnitViewDto u = snap.Units[i];
                unitById[u.UnitId] = u;
                unitByCoord[u.Position] = u;
                if (u.UnitId == snap.ActiveUnitId) _currentActiveUnit = u;
            }

            _reachableSet.Clear();
            _castableSet.Clear();
            if (snap.Outcome == BattleOutcome.InProgress && _currentActiveUnit != null)
            {
                if (_inMoveMode && !_currentActiveUnit.HasMovedThisTurn)
                {
                    ReachableMap reach = _engine.GetReachableCells(_currentActiveUnit.UnitId);
                    IReadOnlyList<GridCoord> stoppable = reach.GetStoppableCells(_engine.Grid);
                    for (int i = 0; i < stoppable.Count; i++) _reachableSet.Add(stoppable[i]);
                }
                else if (!string.IsNullOrEmpty(_selectedSkillId) && !_currentActiveUnit.HasActedThisTurn)
                {
                    IReadOnlyList<GridCoord> castable = _engine.GetCastableTiles(_currentActiveUnit.UnitId, _selectedSkillId);
                    for (int i = 0; i < castable.Count; i++) _castableSet.Add(castable[i]);
                }
            }

            RebuildTopBar(snap);
            RebuildCtStrip(snap, unitById);
            UpdateBoardCells(snap, unitByCoord);
            RebuildSidePanel(snap);
        }

        private void RebuildTopBar(BattleBoardSnapshotDto snap)
        {
            WafuUiFactory.ClearChildren(_topBarRow);
            _ui.CreateBadge(_topBarRow, "第 " + snap.CurrentRound + " 回合", WafuPalette.AccentGoldDim, WafuPalette.AccentGold, 13);

            string outcomeText = snap.Outcome == BattleOutcome.InProgress ? "战斗进行中" : ("终局: " + snap.Outcome);
            Color outcomeBg = snap.Outcome == BattleOutcome.InProgress ? WafuPalette.ChakraBlueDim : (snap.Outcome == BattleOutcome.PlayerVictory ? WafuPalette.GoodJadeDim : WafuPalette.BadCrimsonDim);
            Color outcomeFg = snap.Outcome == BattleOutcome.InProgress ? WafuPalette.ChakraBlue : (snap.Outcome == BattleOutcome.PlayerVictory ? WafuPalette.GoodJade : WafuPalette.BadCrimson);
            _ui.CreateBadge(_topBarRow, outcomeText, outcomeBg, outcomeFg, 13);
            _ui.CreateBadge(_topBarRow, _activeMissionId.IsValid ? "任务实战" : "沙盒演武", WafuPalette.BgInset, WafuPalette.TextSecondary, 12);

            RectTransform sp = _ui.CreateContainer(_topBarRow, "Spacer");
            WafuUiFactory.SetLayout(sp.gameObject, flexW: 1f);

            if (snap.Outcome == BattleOutcome.InProgress)
            {
                _ui.CreateButton(_topBarRow, "AiStep", "AI 代打一回合", WafuPalette.BgCardElevated, WafuPalette.TextPrimary, () =>
                {
                    _bridge.RunOneAiTurnAndEmitCues();
                    RefreshView();
                }, 13, 32f, 122f, WafuPalette.BorderSubtle);

                _ui.CreateButton(_topBarRow, "AutoEnd", "自动打完", WafuPalette.BgCardElevated, WafuPalette.AccentGold, () =>
                {
                    int guard = 0;
                    while (_engine.Outcome == BattleOutcome.InProgress && guard++ < 150) _bridge.RunOneAiTurnAndEmitCues();
                    RefreshView();
                }, 13, 32f, 96f, WafuPalette.BorderGold);
            }
            else if (_activeMissionId.IsValid)
            {
                _ui.CreateButton(_topBarRow, "SettleBtn", "结算任务战果", WafuPalette.AccentVermilion, WafuPalette.TextPrimary, () =>
                {
                    CommandResult settle = _session.ExecuteCommand(new SettleManualMissionBattleCommand(_activeMissionId, _engine));
                    _onCommandResult?.Invoke(settle);
                    _activeMissionId = EntityId.None;
                    RefreshView();
                }, 13, 32f, 124f, WafuPalette.BorderGold);
            }

            _ui.CreateButton(_topBarRow, "RestartBtn", "重开沙盒演武", WafuPalette.BgCardElevated, WafuPalette.TextSecondary, StartSandboxDuel, 13, 32f, 120f, WafuPalette.BorderSubtle);
        }

        private void RebuildCtStrip(BattleBoardSnapshotDto snap, Dictionary<EntityId, BattleUnitViewDto> unitById)
        {
            WafuUiFactory.ClearChildren(_turnOrderRow);
            _ui.CreateText(_turnOrderRow, "CtLbl", "行动序:", 12, WafuPalette.TextMuted, FontStyle.Bold, TextAnchor.MiddleLeft, false);

            for (int i = 0; i < snap.TurnOrderPreview.Count; i++)
            {
                if (!unitById.TryGetValue(snap.TurnOrderPreview[i], out BattleUnitViewDto u)) continue;
                bool isCurrent = i == 0;
                Color bg = isCurrent
                    ? (u.Team == BattleTeam.Player ? WafuPalette.ChakraBlue : WafuPalette.AccentVermilion)
                    : WafuPalette.BgCard;
                Color border = isCurrent ? WafuPalette.AccentGold : (u.Team == BattleTeam.Player ? WafuPalette.ChakraBlueDim : WafuPalette.BadCrimsonDim);
                Image chip = _ui.CreatePanel(_turnOrderRow, "CT_" + i, bg, _ui.RoundedPillSprite, true, false);
                WafuUiFactory.SetLayout(chip.gameObject, minW: 78f, prefW: 86f, minH: 28f, prefH: 28f);
                Image b = _ui.CreatePanel(chip.transform, "Border", border, _ui.RoundedPillBorderSprite, true, false);
                WafuUiFactory.StretchFill(b.rectTransform);
                Text t = _ui.CreateText(chip.transform, "N", (u.IsSummon ? "灵·" : string.Empty) + u.Name, 12, isCurrent ? WafuPalette.TextPrimary : WafuPalette.TextSecondary, isCurrent ? FontStyle.Bold : FontStyle.Normal, TextAnchor.MiddleCenter, false);
                WafuUiFactory.StretchFill(t.rectTransform, 6f, 0f, 6f, 0f);
            }
        }

        private void UpdateBoardCells(BattleBoardSnapshotDto snap, Dictionary<GridCoord, BattleUnitViewDto> unitByCoord)
        {
            for (int i = 0; i < snap.Tiles.Count; i++)
            {
                BattleTileViewDto tile = snap.Tiles[i];
                if (!_tilePool.TryGetValue(tile.Coord, out TileCellWidgets w)) continue;

                w.Bg.color = ResolveTileColor(tile);
                if (_castableSet.Contains(tile.Coord))
                {
                    w.HighlightBorder.enabled = true;
                    w.HighlightBorder.color = WafuPalette.AccentGold;
                }
                else if (_reachableSet.Contains(tile.Coord))
                {
                    w.HighlightBorder.enabled = true;
                    w.HighlightBorder.color = WafuPalette.ChakraBlue;
                }
                else
                {
                    w.HighlightBorder.enabled = false;
                }

                w.ElevTag.text = tile.Elevation > 0 ? "+" + tile.Elevation : string.Empty;

                if (unitByCoord.TryGetValue(tile.Coord, out BattleUnitViewDto u))
                {
                    w.Glyph.text = string.Empty;
                    w.UnitBadge.SetActive(true);
                    w.UnitBadgeBg.color = u.Team == BattleTeam.Player ? WafuPalette.Hex("#1E4E8C") : WafuPalette.Hex("#8C2D28");
                    w.ActiveRing.enabled = u.UnitId == snap.ActiveUnitId;
                    w.UnitName.text = u.Name.Length > 3 ? u.Name.Substring(0, 3) : u.Name;
                    w.SummonDot.SetActive(u.IsSummon);

                    float hpRatio = u.MaxHp > 0 ? Mathf.Clamp01((float)u.CurrentHp / u.MaxHp) : 0f;
                    w.HpFill.anchorMin = Vector2.zero;
                    w.HpFill.anchorMax = new Vector2(hpRatio, 1f);
                    w.HpFill.offsetMin = Vector2.zero;
                    w.HpFill.offsetMax = Vector2.zero;
                    w.HpFill.GetComponent<Image>().color = u.Team == BattleTeam.Player ? WafuPalette.GoodJade : WafuPalette.WarnAmber;

                    float ckRatio = u.MaxChakra > 0 ? Mathf.Clamp01((float)u.CurrentChakra / u.MaxChakra) : 0f;
                    w.CkFill.anchorMin = Vector2.zero;
                    w.CkFill.anchorMax = new Vector2(ckRatio, 1f);
                    w.CkFill.offsetMin = Vector2.zero;
                    w.CkFill.offsetMax = Vector2.zero;
                }
                else
                {
                    w.UnitBadge.SetActive(false);
                    w.Glyph.text = tile.IsObstacle ? "岩" : (tile.BurningRemainingTurns > 0 ? "炎" : TerrainGlyph(tile.Terrain));
                    w.Glyph.color = tile.BurningRemainingTurns > 0 ? WafuPalette.Hex("#FF9B5E") : new Color(1f, 1f, 1f, 0.22f);
                }
            }
        }

        private void RebuildSidePanel(BattleBoardSnapshotDto snap)
        {
            WafuUiFactory.ClearChildren(_sideActiveUnitCard);
            WafuUiFactory.ClearChildren(_skillListContent);
            WafuUiFactory.ClearChildren(_cueListContent);

            if (_currentActiveUnit != null)
            {
                BattleUnitViewDto u = _currentActiveUnit;
                _ui.CreateSectionTitle(_sideActiveUnitCard, u.Name, u.Team == BattleTeam.Player ? "我方" : "敌方", u.Team == BattleTeam.Player ? WafuPalette.ChakraBlue : WafuPalette.BadCrimson);

                RectTransform statusRow = _ui.CreateContainer(_sideActiveUnitCard, "StatusPills");
                _ui.AddHorizontalLayout(statusRow.gameObject, 6f, null, TextAnchor.MiddleLeft, false, false);
                _ui.CreateBadge(statusRow, u.PrimaryElement.ToString(), WafuPalette.BgInset, WafuPalette.AccentGold, 11);
                _ui.CreateBadge(statusRow, u.HasMovedThisTurn ? "已移动" : "可移动", u.HasMovedThisTurn ? WafuPalette.BgInset : WafuPalette.ChakraBlueDim, u.HasMovedThisTurn ? WafuPalette.TextMuted : WafuPalette.ChakraBlue, 11);
                _ui.CreateBadge(statusRow, u.HasActedThisTurn ? "已行动" : "可施术", u.HasActedThisTurn ? WafuPalette.BgInset : WafuPalette.GoodJadeDim, u.HasActedThisTurn ? WafuPalette.TextMuted : WafuPalette.GoodJade, 11);
                if (u.IsSummon)
                {
                    _ui.CreateBadge(statusRow, "通灵·剩" + u.RemainingSummonTurns + "回", WafuPalette.AccentGoldDim, WafuPalette.AccentGold, 11);
                }

                float hpRatio = u.MaxHp > 0 ? (float)u.CurrentHp / u.MaxHp : 0f;
                float ckRatio = u.MaxChakra > 0 ? (float)u.CurrentChakra / u.MaxChakra : 0f;
                _ui.CreateProgressBar(_sideActiveUnitCard, "HP 生命", hpRatio, u.CurrentHp + "/" + u.MaxHp, WafuPalette.GoodJade, 8f, 12);
                _ui.CreateProgressBar(_sideActiveUnitCard, "CK 查克拉", ckRatio, u.CurrentChakra + "/" + u.MaxChakra, WafuPalette.ChakraBlue, 8f, 12);

                RectTransform actRow = _ui.CreateContainer(_sideActiveUnitCard, "ActionBtns");
                _ui.AddHorizontalLayout(actRow.gameObject, 8f, null, TextAnchor.MiddleCenter, true, false);
                _ui.CreateButton(actRow, "MoveBtn", "移动模式", _inMoveMode ? WafuPalette.ChakraBlue : WafuPalette.BgCard, WafuPalette.TextPrimary, () =>
                {
                    _inMoveMode = true;
                    _selectedSkillId = string.Empty;
                    RefreshView();
                }, 13, 34f, -1f, _inMoveMode ? WafuPalette.AccentGold : WafuPalette.BorderSubtle);

                _ui.CreateButton(actRow, "EndTurnBtn", "结束回合", WafuPalette.AccentVermilion, WafuPalette.TextPrimary, () =>
                {
                    _bridge.ExecuteEndTurnAndEmitCues();
                    _inMoveMode = true;
                    _selectedSkillId = string.Empty;
                    RefreshView();
                }, 13, 34f, -1f, WafuPalette.BorderGold);

                // 技能卡片列表
                for (int i = 0; i < u.SkillIds.Count; i++)
                {
                    string sid = u.SkillIds[i];
                    bool selected = !_inMoveMode && _selectedSkillId == sid;
                    string sName = sid;
                    string meta = string.Empty;
                    string rank = "C";
                    if (_session.SkillCatalog.TryGet(sid, out SkillConfig cfg))
                    {
                        sName = cfg.Name;
                        rank = cfg.Rank.ToString();
                        meta = cfg.Element + "  ·  CK " + cfg.ChakraCost + "  ·  射程 " + (cfg.MinRange > 0 ? cfg.MinRange + "~" : string.Empty) + cfg.MaxRange;
                    }

                    Image card = _ui.CreatePanel(_skillListContent, "Sk_" + sid, selected ? WafuPalette.Hex("#28344A") : WafuPalette.BgCardElevated, _ui.RoundedCardSprite, true, true);
                    WafuUiFactory.SetLayout(card.gameObject, minH: 48f, prefH: 48f);
                    Image border = _ui.CreatePanel(card.transform, "Border", selected ? WafuPalette.BorderGold : WafuPalette.BorderSubtle, _ui.RoundedBorderSprite, true, false);
                    WafuUiFactory.StretchFill(border.rectTransform);
                    WafuUiFactory.IgnoreLayout(border.gameObject);
                    Button btn = card.gameObject.AddComponent<Button>();
                    btn.targetGraphic = card;
                    btn.onClick.AddListener(() =>
                    {
                        _inMoveMode = false;
                        _selectedSkillId = sid;
                        RefreshView();
                    });

                    HorizontalLayoutGroup hlg = _ui.AddHorizontalLayout(card.gameObject, 8f, new RectOffset(10, 10, 6, 6), TextAnchor.MiddleLeft, false, false);
                    hlg.childForceExpandWidth = false;
                    _ui.CreateBadge(card.transform, rank, selected ? WafuPalette.AccentVermilion : WafuPalette.BgInset, WafuPalette.AccentGold, 11);

                    RectTransform col = _ui.CreateContainer(card.transform, "Info");
                    WafuUiFactory.SetLayout(col.gameObject, flexW: 1f);
                    _ui.AddVerticalLayout(col.gameObject, 1f);
                    _ui.CreateText(col, "Name", sName, 13, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
                    _ui.CreateText(col, "Meta", meta, 11, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleLeft, false);
                }
            }

            // 演出日志
            int start = Math.Max(0, _bridge.CueHistory.Count - 20);
            for (int i = _bridge.CueHistory.Count - 1; i >= start; i--)
            {
                BattlePresentationCue cue = _bridge.CueHistory[i];
                Color col = ResolveCueColor(cue.Kind);
                _ui.CreateText(_cueListContent, "Cue_" + cue.SequenceNumber, "[R" + cue.Round + "] " + cue.Message, 12, col, FontStyle.Normal, TextAnchor.MiddleLeft, true);
            }
        }

        private void OnCellClicked(GridCoord coord)
        {
            if (_engine == null || _bridge == null || _engine.Outcome != BattleOutcome.InProgress || _currentActiveUnit == null) return;
            if (_inMoveMode && !_currentActiveUnit.HasMovedThisTurn && _reachableSet.Contains(coord))
            {
                _bridge.ExecuteMoveAndEmitCues(coord);
                RefreshView();
            }
            else if (!_inMoveMode && !string.IsNullOrEmpty(_selectedSkillId) && !_currentActiveUnit.HasActedThisTurn && _castableSet.Contains(coord))
            {
                _bridge.ExecuteSkillAndEmitCues(_selectedSkillId, coord);
                RefreshView();
            }
        }

        private static Color ResolveTileColor(BattleTileViewDto tile)
        {
            if (tile.IsObstacle) return WafuPalette.Hex("#2F333E");
            if (tile.BurningRemainingTurns > 0) return WafuPalette.Hex("#6B261C");
            switch (tile.Terrain)
            {
                case TerrainType.Forest: return WafuPalette.Hex("#173324");
                case TerrainType.Mountain: return WafuPalette.Hex("#362F2A");
                case TerrainType.River:
                case TerrainType.Lake: return WafuPalette.Hex("#163252");
                default: return WafuPalette.Hex("#1A202D");
            }
        }

        private static string TerrainGlyph(TerrainType terrain)
        {
            switch (terrain)
            {
                case TerrainType.Forest: return "林";
                case TerrainType.Mountain: return "山";
                case TerrainType.River:
                case TerrainType.Lake: return "川";
                default: return string.Empty;
            }
        }

        private static Color ResolveCueColor(BattleCueKind kind)
        {
            switch (kind)
            {
                case BattleCueKind.DamagePopup: return WafuPalette.Hex("#FF8F88");
                case BattleCueKind.HealPopup: return WafuPalette.GoodJade;
                case BattleCueKind.SummonSpawned:
                case BattleCueKind.BattleEnded: return WafuPalette.AccentGold;
                case BattleCueKind.UnitDefeated: return WafuPalette.BadCrimson;
                default: return WafuPalette.TextSecondary;
            }
        }

        private static CharacterRecord MakeSandboxUnit(
            long seq,
            string name,
            CoreAttributes attrs,
            ChakraElement element,
            SkillCatalog catalog,
            string summonContractId,
            params string[] skillIds)
        {
            CharacterRecord c = new CharacterRecord
            {
                Id = new EntityId(EntityKind.Character, seq),
                Name = name,
                IsAlive = true,
                Attributes = attrs,
                ChakraAffinities = new ChakraAffinities(element, 60, 60, 60, 60, 60),
                SummonContractId = summonContractId ?? string.Empty
            };
            for (int i = 0; i < skillIds.Length; i++)
            {
                if (catalog.TryGet(skillIds[i], out SkillConfig cfg))
                {
                    SkillLearningService.LearnSkill(c, cfg, ignorePrerequisites: true);
                }
            }
            return c;
        }
    }
}
