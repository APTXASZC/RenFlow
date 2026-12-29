using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Battle;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.World;

namespace Nindoryu.Application.Presentation
{
    public enum BattleCueKind
    {
        TurnStarted = 0,
        UnitMoved = 1,
        SkillCast = 2,
        DamagePopup = 3,
        HealPopup = 4,
        StatusApplied = 5,
        TerrainChanged = 6,
        SummonSpawned = 7,
        SummonDismissed = 8,
        UnitDefeated = 9,
        BattleEnded = 10
    }

    /// <summary>
    /// 纯 C# 战棋演出指令：解耦纯逻辑帧与 Unity 动画/飘字/特效播放节奏。
    /// </summary>
    public sealed class BattlePresentationCue
    {
        public int SequenceNumber { get; set; }
        public int Round { get; set; }
        public BattleCueKind Kind { get; set; }
        public EntityId ActorId { get; set; }
        public EntityId TargetId { get; set; }
        public string SkillId { get; set; } = string.Empty;
        public GridCoord FromCoord { get; set; }
        public GridCoord ToCoord { get; set; }
        public int Amount { get; set; }
        public string Tag { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
    }

    public sealed class BattleUnitViewDto
    {
        public EntityId UnitId { get; set; }
        public string Name { get; set; } = string.Empty;
        public BattleTeam Team { get; set; }
        public ChakraElement PrimaryElement { get; set; }
        public GridCoord Position { get; set; }
        public int CurrentHp { get; set; }
        public int MaxHp { get; set; }
        public int CurrentChakra { get; set; }
        public int MaxChakra { get; set; }
        public int CurrentShield { get; set; }
        public int ChargeTime { get; set; }
        public bool IsAlive { get; set; }
        public bool IsSummon { get; set; }
        public EntityId OwnerUnitId { get; set; }
        public int RemainingSummonTurns { get; set; }
        public bool HasMovedThisTurn { get; set; }
        public bool HasActedThisTurn { get; set; }
        public IReadOnlyList<StatusEffectType> Statuses { get; set; } = new StatusEffectType[0];
        public IReadOnlyList<string> SkillIds { get; set; } = new string[0];
    }

    public sealed class BattleTileViewDto
    {
        public GridCoord Coord { get; set; }
        public TerrainType Terrain { get; set; }
        public int Elevation { get; set; }
        public bool IsObstacle { get; set; }
        public int BurningRemainingTurns { get; set; }
        public EntityId OccupantUnitId { get; set; }
    }

    public sealed class BattleBoardSnapshotDto
    {
        public int Width { get; set; }
        public int Height { get; set; }
        public int CurrentRound { get; set; }
        public int TotalTurnsElapsed { get; set; }
        public BattleOutcome Outcome { get; set; }
        public EntityId ActiveUnitId { get; set; }
        public IReadOnlyList<BattleTileViewDto> Tiles { get; set; } = new BattleTileViewDto[0];
        public IReadOnlyList<BattleUnitViewDto> Units { get; set; } = new BattleUnitViewDto[0];
        public IReadOnlyList<EntityId> TurnOrderPreview { get; set; } = new EntityId[0];
    }

    /// <summary>
    /// 战棋表现接收端接口（由 UnityBattlePresentationBridge 或测试桩实现）。
    /// </summary>
    public interface IBattlePresentationSink
    {
        void OnCue(BattlePresentationCue cue);
    }

    /// <summary>
    /// 战棋引擎表现桥接器：拦截执行动作前后差异，生成严格有序的 BattlePresentationCue 序列与只读棋盘快照。
    /// </summary>
    public sealed class BattlePresentationBridge
    {
        private readonly BattleEngine _engine;
        private readonly IBattlePresentationSink _sink;
        private readonly List<BattlePresentationCue> _history = new List<BattlePresentationCue>();
        private int _nextSeq = 1;

        public IReadOnlyList<BattlePresentationCue> CueHistory => _history.AsReadOnly();

        public BattlePresentationBridge(BattleEngine engine, IBattlePresentationSink sink = null)
        {
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
            _sink = sink;
            if (_engine.ActiveUnitId.IsValid && _engine.Outcome == BattleOutcome.InProgress)
            {
                Emit(BattleCueKind.TurnStarted, _engine.ActiveUnitId, EntityId.None, string.Empty,
                    default, default, 0, string.Empty, "战斗开始，当前行动：" + _engine.ActiveUnitId);
            }
        }

        public IReadOnlyList<EntityId> PreviewTurnOrder(int count)
        {
            return _engine.GetTurnOrderPreview(count);
        }

        public BattleBoardSnapshotDto CaptureBoardSnapshot()
        {
            List<BattleTileViewDto> tiles = new List<BattleTileViewDto>(_engine.Grid.Width * _engine.Grid.Height);
            for (int y = 0; y < _engine.Grid.Height; y++)
            {
                for (int x = 0; x < _engine.Grid.Width; x++)
                {
                    BattleCell cell = _engine.Grid.GetCell(new GridCoord(x, y));
                    tiles.Add(new BattleTileViewDto
                    {
                        Coord = cell.Coord,
                        Terrain = cell.Terrain,
                        Elevation = cell.Elevation,
                        IsObstacle = cell.IsObstacle,
                        BurningRemainingTurns = cell.BurningRemainingTurns,
                        OccupantUnitId = cell.OccupantUnitId
                    });
                }
            }

            IReadOnlyList<BattleUnit> alive = _engine.GetAliveUnits();
            List<BattleUnitViewDto> units = new List<BattleUnitViewDto>(alive.Count);
            for (int i = 0; i < alive.Count; i++)
            {
                BattleUnit u = alive[i];
                List<StatusEffectType> statuses = new List<StatusEffectType>(u.Actor.ActiveStatuses.Count);
                for (int s = 0; s < u.Actor.ActiveStatuses.Count; s++)
                {
                    statuses.Add(u.Actor.ActiveStatuses[s].Type);
                }

                List<string> skillIds = new List<string>(u.Skills.Count);
                for (int k = 0; k < u.Skills.Count; k++)
                {
                    skillIds.Add(u.Skills[k].SkillId);
                }

                units.Add(new BattleUnitViewDto
                {
                    UnitId = u.UnitId,
                    Name = u.Actor.Name,
                    Team = u.Team,
                    PrimaryElement = u.Actor.PrimaryElement,
                    Position = u.Position,
                    CurrentHp = u.Actor.CurrentHp,
                    MaxHp = u.Actor.BaseStats.MaxHp,
                    CurrentChakra = u.Actor.CurrentChakra,
                    MaxChakra = u.Actor.BaseStats.MaxChakra,
                    CurrentShield = u.Actor.CurrentShield,
                    ChargeTime = u.ChargeTime,
                    IsAlive = u.IsAlive,
                    IsSummon = u.IsSummon,
                    OwnerUnitId = u.OwnerUnitId,
                    RemainingSummonTurns = u.RemainingSummonTurns,
                    HasMovedThisTurn = u.HasMovedThisTurn,
                    HasActedThisTurn = u.HasActedThisTurn,
                    Statuses = statuses.AsReadOnly(),
                    SkillIds = skillIds.AsReadOnly()
                });
            }

            return new BattleBoardSnapshotDto
            {
                Width = _engine.Grid.Width,
                Height = _engine.Grid.Height,
                CurrentRound = _engine.CurrentRound,
                TotalTurnsElapsed = _engine.TotalTurnsElapsed,
                Outcome = _engine.Outcome,
                ActiveUnitId = _engine.ActiveUnitId,
                Tiles = tiles.AsReadOnly(),
                Units = units.AsReadOnly(),
                TurnOrderPreview = _engine.GetTurnOrderPreview(8)
            };
        }

        public BattleActionResult ExecuteMoveAndEmitCues(GridCoord destination)
        {
            BattleUnit active = _engine.GetActiveUnit();
            EntityId actorId = active != null ? active.UnitId : EntityId.None;
            GridCoord from = active != null ? active.Position : default;
            int hpBefore = active != null ? active.Actor.CurrentHp : 0;
            HashSet<EntityId> aliveBefore = SnapshotAliveUnitIds();

            BattleActionResult result = _engine.MoveActiveUnit(destination);
            if (!result.Success) return result;

            Emit(BattleCueKind.UnitMoved, actorId, EntityId.None, string.Empty,
                from, destination, 0, string.Empty, actorId + " 移动至 " + destination);

            if (active != null && active.Actor.CurrentHp < hpBefore)
            {
                Emit(BattleCueKind.DamagePopup, actorId, actorId, string.Empty,
                    destination, destination, hpBefore - active.Actor.CurrentHp, "Hazard", "火地灼烤");
            }

            EmitDefeatedAndSummonDismissDiff(aliveBefore, actorId);
            if (result.BattleEnded)
            {
                EmitBattleEnded();
            }
            return result;
        }

        public BattleActionResult ExecuteSkillAndEmitCues(string skillId, GridCoord targetCell)
        {
            BattleUnit active = _engine.GetActiveUnit();
            EntityId actorId = active != null ? active.UnitId : EntityId.None;
            GridCoord from = active != null ? active.Position : default;
            HashSet<EntityId> aliveBefore = SnapshotAliveUnitIds();

            BattleActionResult result = _engine.UseSkill(skillId, targetCell);
            if (!result.Success) return result;

            Emit(BattleCueKind.SkillCast, actorId, EntityId.None, skillId,
                from, targetCell, 0, string.Empty, actorId + " 施放 " + skillId);

            if (result.SkillResult != null)
            {
                for (int i = 0; i < result.SkillResult.Outcomes.Count; i++)
                {
                    TargetSkillOutcome o = result.SkillResult.Outcomes[i];
                    if (o.TotalHpDamage > 0)
                    {
                        Emit(BattleCueKind.DamagePopup, actorId, o.TargetId, skillId,
                            from, targetCell, o.TotalHpDamage, o.AnyCrit ? "Crit" : string.Empty, "造成伤害 " + o.TotalHpDamage);
                    }
                    if (o.TotalHealed > 0)
                    {
                        Emit(BattleCueKind.HealPopup, actorId, o.TargetId, skillId,
                            from, targetCell, o.TotalHealed, string.Empty, "恢复生命 " + o.TotalHealed);
                    }
                    for (int s = 0; s < o.AppliedStatuses.Count; s++)
                    {
                        Emit(BattleCueKind.StatusApplied, actorId, o.TargetId, skillId,
                            from, targetCell, 0, o.AppliedStatuses[s].ToString(), "附加状态 " + o.AppliedStatuses[s]);
                    }
                }

                for (int m = 0; m < result.SkillResult.TerrainMutations.Count; m++)
                {
                    TerrainMutationRecord mut = result.SkillResult.TerrainMutations[m];
                    Emit(BattleCueKind.TerrainChanged, actorId, EntityId.None, skillId,
                        targetCell, targetCell, 0, mut.NewTerrain.ToString(), "地形变为 " + mut.NewTerrain);
                }
            }

            if (result.CollisionDamageDealt > 0)
            {
                Emit(BattleCueKind.DamagePopup, actorId, EntityId.None, skillId,
                    from, targetCell, result.CollisionDamageDealt, "Collision", "击退碰撞伤害 " + result.CollisionDamageDealt);
            }

            EmitSpawnedSummonsDiff(aliveBefore, actorId, skillId);
            EmitDefeatedAndSummonDismissDiff(aliveBefore, actorId);

            if (result.BattleEnded)
            {
                EmitBattleEnded();
            }
            return result;
        }

        public BattleActionResult ExecuteEndTurnAndEmitCues()
        {
            HashSet<EntityId> aliveBefore = SnapshotAliveUnitIds();
            BattleActionResult result = _engine.EndTurn();
            if (!result.Success) return result;

            EmitDefeatedAndSummonDismissDiff(aliveBefore, EntityId.None);
            if (result.BattleEnded)
            {
                EmitBattleEnded();
            }
            else if (_engine.ActiveUnitId.IsValid)
            {
                Emit(BattleCueKind.TurnStarted, _engine.ActiveUnitId, EntityId.None, string.Empty,
                    default, default, 0, string.Empty, "轮到 " + _engine.ActiveUnitId);
            }
            return result;
        }

        public BattleActionResult RunOneAiTurnAndEmitCues()
        {
            if (_engine.Outcome != BattleOutcome.InProgress)
            {
                return BattleActionResult.Fail("Battle has already ended.");
            }

            BattleUnit active = _engine.GetActiveUnit();
            if (active == null || !active.IsAlive)
            {
                return ExecuteEndTurnAndEmitCues();
            }

            BattleAiPlan plan = BattleAiController.ChoosePlan(_engine, active);
            BattleActionResult last = BattleActionResult.Ok();

            if (!string.IsNullOrEmpty(plan.PreActionFreeSkillId))
            {
                ExecuteSkillAndEmitCues(plan.PreActionFreeSkillId, active.Position);
            }

            if (_engine.Outcome == BattleOutcome.InProgress && plan.ShouldMove && !active.HasMovedThisTurn)
            {
                last = ExecuteMoveAndEmitCues(plan.MoveDestination);
            }

            if (_engine.Outcome == BattleOutcome.InProgress && plan.HasMainAction && !string.IsNullOrEmpty(plan.MainSkillId))
            {
                last = ExecuteSkillAndEmitCues(plan.MainSkillId, plan.MainTargetCell);
            }

            if (_engine.Outcome == BattleOutcome.InProgress && !string.IsNullOrEmpty(plan.PostActionFreeSkillId))
            {
                ExecuteSkillAndEmitCues(plan.PostActionFreeSkillId, active.Position);
            }

            if (_engine.Outcome == BattleOutcome.InProgress)
            {
                last = ExecuteEndTurnAndEmitCues();
            }

            return last;
        }

        private HashSet<EntityId> SnapshotAliveUnitIds()
        {
            HashSet<EntityId> set = new HashSet<EntityId>();
            IReadOnlyList<BattleUnit> alive = _engine.GetAliveUnits();
            for (int i = 0; i < alive.Count; i++)
            {
                set.Add(alive[i].UnitId);
            }
            return set;
        }

        private void EmitSpawnedSummonsDiff(HashSet<EntityId> aliveBefore, EntityId actorId, string skillId)
        {
            IReadOnlyList<BattleUnit> aliveNow = _engine.GetAliveUnits();
            for (int i = 0; i < aliveNow.Count; i++)
            {
                BattleUnit u = aliveNow[i];
                if (!aliveBefore.Contains(u.UnitId) && u.IsSummon)
                {
                    Emit(BattleCueKind.SummonSpawned, actorId, u.UnitId, skillId,
                        u.Position, u.Position, u.RemainingSummonTurns, u.SummonContractId,
                        "通灵召唤 " + u.Actor.Name);
                }
            }
        }

        private void EmitDefeatedAndSummonDismissDiff(HashSet<EntityId> aliveBefore, EntityId actorId)
        {
            List<EntityId> lost = new List<EntityId>();
            foreach (EntityId id in aliveBefore)
            {
                BattleUnit u = _engine.GetUnit(id);
                if (u == null || !u.IsAlive)
                {
                    lost.Add(id);
                }
            }
            lost.Sort();

            for (int i = 0; i < lost.Count; i++)
            {
                BattleUnit u = _engine.GetUnit(lost[i]);
                bool isSummon = u != null && u.IsSummon;
                Emit(isSummon ? BattleCueKind.SummonDismissed : BattleCueKind.UnitDefeated,
                    actorId, lost[i], string.Empty,
                    u != null ? u.Position : default, default, 0,
                    isSummon ? "SummonDismiss" : "Defeated",
                    (u != null ? u.Actor.Name : lost[i].ToString()) + (isSummon ? " 退场" : " 倒下"));
            }
        }

        private void EmitBattleEnded()
        {
            Emit(BattleCueKind.BattleEnded, EntityId.None, EntityId.None, string.Empty,
                default, default, 0, _engine.Outcome.ToString(), "战斗结束：" + _engine.Outcome);
        }

        private void Emit(
            BattleCueKind kind,
            EntityId actorId,
            EntityId targetId,
            string skillId,
            GridCoord from,
            GridCoord to,
            int amount,
            string tag,
            string message)
        {
            BattlePresentationCue cue = new BattlePresentationCue
            {
                SequenceNumber = _nextSeq++,
                Round = _engine.CurrentRound,
                Kind = kind,
                ActorId = actorId,
                TargetId = targetId,
                SkillId = skillId ?? string.Empty,
                FromCoord = from,
                ToCoord = to,
                Amount = amount,
                Tag = tag ?? string.Empty,
                Message = message ?? string.Empty
            };
            _history.Add(cue);
            _sink?.OnCue(cue);
        }
    }
}
