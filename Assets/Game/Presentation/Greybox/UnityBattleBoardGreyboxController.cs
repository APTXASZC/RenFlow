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

namespace Nindoryu.Presentation.Greybox
{
    /// <summary>
    /// 2D 10×10 SRPG 战棋零美术灰盒控制器：通过 BattlePresentationBridge 驱动纯 C# BattleEngine，
    /// 支持任务待战接入、沙盒演武、移动/技能高亮、通灵召唤、AI 代打与战后结算。
    /// </summary>
    public sealed class UnityBattleBoardGreyboxController
    {
        private BattleEngine _engine;
        private BattlePresentationBridge _bridge;
        private EntityId _activeMissionId = EntityId.None;
        private string _selectedSkillId = string.Empty;
        private bool _inMoveMode = true;
        private Vector2 _logScroll;
        private Vector2 _skillScroll;

        public bool HasActiveBattle => _engine != null && _bridge != null;

        public void StartMissionBattle(GameSession session, EntityId missionId, IBattlePresentationSink sink)
        {
            if (session == null || !missionId.IsValid) return;
            _engine = session.CreateBattleForPendingMission(missionId);
            _bridge = new BattlePresentationBridge(_engine, sink);
            _activeMissionId = missionId;
            _inMoveMode = true;
            _selectedSkillId = string.Empty;
        }

        public void StartSandboxDuel(GameSession session, IBattlePresentationSink sink)
        {
            if (session == null) return;
            BattleGrid grid = new BattleGrid(10, 10, session.TerrainCatalog, TerrainType.Plain);
            grid.SetTerrain(new GridCoord(4, 3), TerrainType.River, session.TerrainCatalog);
            grid.SetTerrain(new GridCoord(4, 4), TerrainType.River, session.TerrainCatalog);
            grid.SetTerrain(new GridCoord(5, 4), TerrainType.River, session.TerrainCatalog);
            grid.SetTerrain(new GridCoord(3, 2), TerrainType.Forest, session.TerrainCatalog);
            grid.SetTerrain(new GridCoord(6, 6), TerrainType.Forest, session.TerrainCatalog);
            grid.SetTerrain(new GridCoord(2, 5), TerrainType.Mountain, session.TerrainCatalog, updateElevation: true);
            grid.SetTerrain(new GridCoord(7, 4), TerrainType.Mountain, session.TerrainCatalog, updateElevation: true);
            grid.SetObstacle(new GridCoord(3, 6), true);
            grid.SetObstacle(new GridCoord(6, 3), true);

            SkillCatalog sk = session.SkillCatalog;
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

            _engine = new BattleEngine(grid, placements, Environment.TickCount & 0x7FFFFFFF, session.BalanceConfig, sk, session.TerrainCatalog, session.SummonCatalog);
            _bridge = new BattlePresentationBridge(_engine, sink);
            _activeMissionId = EntityId.None;
            _inMoveMode = true;
            _selectedSkillId = string.Empty;
        }

        public void Draw(Rect area, GameSession session, IBattlePresentationSink sink, GreyboxGuiStyles styles, Action<CommandResult> onCommandResult)
        {
            if (_engine == null || _bridge == null)
            {
                GUILayout.BeginArea(area, styles.CardStyle);
                GUILayout.Label("尚未开启战棋对局", styles.HeaderStyle);
                GUILayout.Label("可在此直接开启 4v4 沙盒演武（含通灵契约与血继秘术），或在「任务・事件・悬赏」页签选择待战任务进入实战。", styles.MutedStyle);
                GUILayout.Space(8);
                if (GUILayout.Button("开启 4v4 沙盒演武", styles.ActiveButtonStyle, GUILayout.Width(200)))
                {
                    StartSandboxDuel(session, sink);
                }
                GUILayout.EndArea();
                return;
            }

            BattleBoardSnapshotDto snap = _bridge.CaptureBoardSnapshot();
            float boardSide = Mathf.Min(area.height - 46f, area.width - 310f);
            boardSide = Mathf.Max(260f, boardSide);

            Rect topBar = new Rect(area.x, area.y, area.width, 30f);
            GUILayout.BeginArea(topBar);
            GUILayout.BeginHorizontal();
            GUILayout.Label("第 " + snap.CurrentRound + " 回合 · 状态: " + snap.Outcome + (_activeMissionId.IsValid ? " [任务实战]" : " [沙盒演武]"), styles.SubHeaderStyle);
            GUILayout.FlexibleSpace();
            if (snap.Outcome == BattleOutcome.InProgress)
            {
                if (GUILayout.Button("AI 代打一回合", styles.SmallButtonStyle)) _bridge.RunOneAiTurnAndEmitCues();
                if (GUILayout.Button("自动打完", styles.SmallButtonStyle))
                {
                    int guard = 0;
                    while (_engine.Outcome == BattleOutcome.InProgress && guard++ < 150) _bridge.RunOneAiTurnAndEmitCues();
                }
            }
            else if (_activeMissionId.IsValid)
            {
                if (GUILayout.Button("结算任务战果", styles.ActiveButtonStyle))
                {
                    CommandResult settle = session.ExecuteCommand(new SettleManualMissionBattleCommand(_activeMissionId, _engine));
                    onCommandResult?.Invoke(settle);
                    _activeMissionId = EntityId.None;
                }
            }
            if (GUILayout.Button("重开沙盒演武", styles.SmallButtonStyle)) StartSandboxDuel(session, sink);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            // 棋盘绘制
            float cellSize = boardSide / snap.Width;
            Rect boardOrigin = new Rect(area.x, area.y + 36f, boardSide, boardSide);
            styles.DrawSolidRect(boardOrigin, styles.BgInset);

            Dictionary<GridCoord, BattleUnitViewDto> unitByCoord = new Dictionary<GridCoord, BattleUnitViewDto>();
            BattleUnitViewDto activeUnit = null;
            for (int i = 0; i < snap.Units.Count; i++)
            {
                BattleUnitViewDto u = snap.Units[i];
                unitByCoord[u.Position] = u;
                if (u.UnitId == snap.ActiveUnitId) activeUnit = u;
            }

            HashSet<GridCoord> reachableSet = new HashSet<GridCoord>();
            HashSet<GridCoord> castableSet = new HashSet<GridCoord>();
            if (snap.Outcome == BattleOutcome.InProgress && activeUnit != null)
            {
                if (_inMoveMode && !activeUnit.HasMovedThisTurn)
                {
                    ReachableMap reach = _engine.GetReachableCells(activeUnit.UnitId);
                    IReadOnlyList<GridCoord> stoppable = reach.GetStoppableCells(_engine.Grid);
                    for (int i = 0; i < stoppable.Count; i++) reachableSet.Add(stoppable[i]);
                }
                else if (!string.IsNullOrEmpty(_selectedSkillId) && !activeUnit.HasActedThisTurn)
                {
                    IReadOnlyList<GridCoord> castable = _engine.GetCastableTiles(activeUnit.UnitId, _selectedSkillId);
                    for (int i = 0; i < castable.Count; i++) castableSet.Add(castable[i]);
                }
            }

            for (int i = 0; i < snap.Tiles.Count; i++)
            {
                BattleTileViewDto tile = snap.Tiles[i];
                Rect cellRect = new Rect(
                    boardOrigin.x + tile.Coord.X * cellSize + 1f,
                    boardOrigin.y + tile.Coord.Y * cellSize + 1f,
                    cellSize - 2f,
                    cellSize - 2f);

                Color bg = ResolveTileColor(tile, styles);
                styles.DrawSolidRect(cellRect, bg);

                if (castableSet.Contains(tile.Coord))
                {
                    styles.DrawOutlineRect(cellRect, styles.AccentWarm, 2.2f);
                }
                else if (reachableSet.Contains(tile.Coord))
                {
                    styles.DrawOutlineRect(cellRect, styles.Accent, 2.2f);
                }

                if (unitByCoord.TryGetValue(tile.Coord, out BattleUnitViewDto u))
                {
                    Color unitCol = u.Team == BattleTeam.Player ? styles.Accent : styles.Bad;
                    Rect badgeRect = new Rect(cellRect.x + 3f, cellRect.y + 3f, cellRect.width - 6f, cellRect.height - 12f);
                    styles.DrawSolidRect(badgeRect, unitCol);
                    if (u.UnitId == snap.ActiveUnitId)
                    {
                        styles.DrawOutlineRect(badgeRect, Color.white, 2f);
                    }
                    string shortName = u.Name.Length > 2 ? u.Name.Substring(0, 2) : u.Name;
                    GUI.Label(badgeRect, shortName, styles.LabelStyle);
                    float hpRatio = u.MaxHp > 0 ? (float)u.CurrentHp / u.MaxHp : 0f;
                    styles.DrawBar(new Rect(cellRect.x + 3f, cellRect.yMax - 7f, cellRect.width - 6f, 4f), hpRatio, u.Team == BattleTeam.Player ? styles.Good : styles.AccentWarm);
                }
                else
                {
                    string lbl = tile.IsObstacle ? "岩" : (tile.BurningRemainingTurns > 0 ? "炎" : tile.Terrain.ToString().Substring(0, 1));
                    GUI.Label(cellRect, lbl, styles.MutedStyle);
                }

                if (GUI.Button(cellRect, GUIContent.none, GUIStyle.none))
                {
                    OnCellClicked(tile.Coord, activeUnit, reachableSet, castableSet);
                }
            }

            // 右侧操作与日志面板
            Rect sideRect = new Rect(area.x + boardSide + 12f, area.y + 36f, Mathf.Max(220f, area.width - boardSide - 12f), area.height - 36f);
            GUILayout.BeginArea(sideRect, styles.CardStyle);
            if (activeUnit != null)
            {
                GUILayout.Label("当前行动: " + activeUnit.Name + " (" + activeUnit.Team + ")", styles.SubHeaderStyle);
                GUILayout.Label("HP " + activeUnit.CurrentHp + "/" + activeUnit.MaxHp + " · CK " + activeUnit.CurrentChakra + "/" + activeUnit.MaxChakra, styles.LabelStyle);
                if (activeUnit.IsSummon)
                {
                    GUILayout.Label("通灵兽 · 剩余 " + activeUnit.RemainingSummonTurns + " 回合", styles.MutedStyle);
                }

                GUILayout.Space(4);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("移动", _inMoveMode ? styles.ActiveButtonStyle : styles.SmallButtonStyle))
                {
                    _inMoveMode = true;
                    _selectedSkillId = string.Empty;
                }
                if (GUILayout.Button("结束回合", styles.ActiveButtonStyle))
                {
                    _bridge.ExecuteEndTurnAndEmitCues();
                    _inMoveMode = true;
                    _selectedSkillId = string.Empty;
                }
                GUILayout.EndHorizontal();

                GUILayout.Space(4);
                GUILayout.Label("可用忍术:", styles.MutedStyle);
                _skillScroll = GUILayout.BeginScrollView(_skillScroll, GUILayout.Height(130));
                for (int i = 0; i < activeUnit.SkillIds.Count; i++)
                {
                    string sid = activeUnit.SkillIds[i];
                    string sName = session.SkillCatalog.TryGet(sid, out SkillConfig cfg)
                        ? cfg.Name + " (CK " + cfg.ChakraCost + ")"
                        : sid;
                    GUIStyle st = (!_inMoveMode && _selectedSkillId == sid) ? styles.ActiveButtonStyle : styles.SmallButtonStyle;
                    if (GUILayout.Button(sName, st))
                    {
                        _inMoveMode = false;
                        _selectedSkillId = sid;
                    }
                }
                GUILayout.EndScrollView();
            }

            GUILayout.Space(6);
            GUILayout.Label("战况演出队列 (" + _bridge.CueHistory.Count + ")", styles.SubHeaderStyle);
            _logScroll = GUILayout.BeginScrollView(_logScroll);
            int start = Math.Max(0, _bridge.CueHistory.Count - 16);
            for (int i = _bridge.CueHistory.Count - 1; i >= start; i--)
            {
                BattlePresentationCue cue = _bridge.CueHistory[i];
                GUILayout.Label("[R" + cue.Round + "] " + cue.Message, styles.MutedStyle);
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void OnCellClicked(GridCoord coord, BattleUnitViewDto activeUnit, HashSet<GridCoord> reachable, HashSet<GridCoord> castable)
        {
            if (_engine == null || _bridge == null || _engine.Outcome != BattleOutcome.InProgress || activeUnit == null) return;
            if (_inMoveMode && !activeUnit.HasMovedThisTurn && reachable.Contains(coord))
            {
                _bridge.ExecuteMoveAndEmitCues(coord);
            }
            else if (!_inMoveMode && !string.IsNullOrEmpty(_selectedSkillId) && !activeUnit.HasActedThisTurn && castable.Contains(coord))
            {
                _bridge.ExecuteSkillAndEmitCues(_selectedSkillId, coord);
            }
        }

        private static Color ResolveTileColor(BattleTileViewDto tile, GreyboxGuiStyles styles)
        {
            if (tile.IsObstacle) return new Color(0.24f, 0.24f, 0.27f, 1.0f);
            if (tile.BurningRemainingTurns > 0) return new Color(0.55f, 0.20f, 0.14f, 1.0f);
            switch (tile.Terrain)
            {
                case TerrainType.Forest: return new Color(0.14f, 0.28f, 0.19f, 1.0f);
                case TerrainType.Mountain: return new Color(0.27f, 0.25f, 0.24f, 1.0f);
                case TerrainType.River:
                case TerrainType.Lake: return new Color(0.14f, 0.26f, 0.42f, 1.0f);
                default: return new Color(0.16f, 0.18f, 0.22f, 1.0f);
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
