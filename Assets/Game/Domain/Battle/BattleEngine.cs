using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.World;

namespace Nindoryu.Domain.Battle
{
    public sealed class BattleLogEntry
    {
        public int Round { get; }
        public EntityId ActorId { get; }
        public string ActionType { get; }
        public string Summary { get; }

        public BattleLogEntry(int round, EntityId actorId, string actionType, string summary)
        {
            Round = round;
            ActorId = actorId;
            ActionType = actionType ?? string.Empty;
            Summary = summary ?? string.Empty;
        }
    }

    public sealed class BattleActionResult
    {
        public bool Success { get; set; }
        public string FailureReason { get; set; } = string.Empty;
        public SkillExecutionResult SkillResult { get; set; }
        public int CollisionDamageDealt { get; set; }
        public bool BattleEnded { get; set; }

        public static BattleActionResult Ok(SkillExecutionResult skillResult = null, int collisionDmg = 0, bool battleEnded = false)
        {
            return new BattleActionResult
            {
                Success = true,
                SkillResult = skillResult,
                CollisionDamageDealt = collisionDmg,
                BattleEnded = battleEnded
            };
        }

        public static BattleActionResult Fail(string reason)
        {
            return new BattleActionResult { Success = false, FailureReason = reason ?? "Unknown error" };
        }
    }

    /// <summary>
    /// 纯 C# 确定性 SRPG 战棋引擎：管理 CT 行动条、移动寻路、LOS、AOE、高地/掩体修正、击退碰撞、地形改造与胜负结算。
    /// </summary>
    public sealed class BattleEngine
    {
        private readonly Dictionary<EntityId, BattleUnit> _unitsById = new Dictionary<EntityId, BattleUnit>();
        private readonly List<EntityId> _sortedUnitIds = new List<EntityId>();
        private readonly List<BattleLogEntry> _logs = new List<BattleLogEntry>();
        private long _nextSummonSequence = 1L;

        public BattleGrid Grid { get; }
        public DeterministicRng Rng { get; }
        public GlobalBalanceConfig Balance { get; }
        public SkillCatalog Skills { get; }
        public TerrainCatalog Terrains { get; }
        public SummonCatalog Summons { get; }

        public BattleOutcome Outcome { get; private set; } = BattleOutcome.InProgress;
        public int CurrentRound { get; private set; } = 1;
        public int TotalTurnsElapsed { get; private set; }
        public EntityId ActiveUnitId { get; private set; } = EntityId.None;

        public IReadOnlyList<BattleLogEntry> Logs => _logs;

        public BattleEngine(
            BattleGrid grid,
            IReadOnlyList<BattleUnitPlacement> placements,
            int seed,
            GlobalBalanceConfig balance,
            SkillCatalog skillCatalog,
            TerrainCatalog terrainCatalog,
            SummonCatalog summonCatalog = null)
        {
            Grid = grid ?? throw new ArgumentNullException(nameof(grid));
            if (placements == null || placements.Count == 0)
                throw new ArgumentException("Battle requires at least one unit placement.", nameof(placements));
            Balance = balance ?? throw new ArgumentNullException(nameof(balance));
            Skills = skillCatalog ?? throw new ArgumentNullException(nameof(skillCatalog));
            Terrains = terrainCatalog ?? throw new ArgumentNullException(nameof(terrainCatalog));
            Summons = summonCatalog;
            Rng = new DeterministicRng(seed);

            for (int i = 0; i < placements.Count; i++)
            {
                BattleUnitPlacement p = placements[i];
                if (p == null) throw new ArgumentException("Null placement encountered.", nameof(placements));

                EntityId unitId = p.Character.Id;
                if (!unitId.IsValid) throw new ArgumentException("Unit Character.Id must be valid.");
                if (_unitsById.ContainsKey(unitId)) throw new InvalidOperationException("Duplicate unit ID in battle: " + unitId);
                if (!Grid.InBounds(p.StartPosition)) throw new ArgumentOutOfRangeException(nameof(placements), "StartPosition out of bounds: " + p.StartPosition);

                BattleCell cell = Grid.GetCell(p.StartPosition);
                TerrainConfig terrainCfg = Terrains.GetRequired(cell.Terrain);
                if (cell.IsObstacle || !terrainCfg.IsWalkable)
                    throw new InvalidOperationException("Cannot place unit " + unitId + " on unwalkable tile " + p.StartPosition);
                if (cell.OccupantUnitId.IsValid)
                    throw new InvalidOperationException("Tile " + p.StartPosition + " is already occupied by " + cell.OccupantUnitId);

                CombatActorState actor = CombatActorState.FromCharacter(p.Character, Balance);
                BattleUnit unit = new BattleUnit(unitId, p.Team, p.StartPosition, actor, p.Character.LearnedSkills, p.Character.SummonContractId);

                _unitsById[unitId] = unit;
                _sortedUnitIds.Add(unitId);
                cell.OccupantUnitId = unitId;
            }

            _sortedUnitIds.Sort();
            AdvanceToNextTurn();
        }

        public BattleUnit GetActiveUnit()
        {
            return ActiveUnitId.IsValid ? _unitsById[ActiveUnitId] : null;
        }

        public BattleUnit GetUnit(EntityId unitId)
        {
            return _unitsById.TryGetValue(unitId, out BattleUnit unit) ? unit : null;
        }

        public IReadOnlyList<BattleUnit> GetAliveUnits(BattleTeam? team = null)
        {
            List<BattleUnit> result = new List<BattleUnit>();
            for (int i = 0; i < _sortedUnitIds.Count; i++)
            {
                BattleUnit u = _unitsById[_sortedUnitIds[i]];
                if (!u.IsAlive) continue;
                if (team.HasValue && u.Team != team.Value) continue;
                result.Add(u);
            }

            return result;
        }

        public BattleTeam? ResolveOccupantTeam(EntityId unitId)
        {
            return _unitsById.TryGetValue(unitId, out BattleUnit unit) ? (BattleTeam?)unit.Team : null;
        }

        /// <summary>
        /// 无副作用预览未来 count 个行动单位顺序（用于战斗 UI 行动条与 AI 决策）。
        /// </summary>
        public IReadOnlyList<EntityId> GetTurnOrderPreview(int count)
        {
            List<EntityId> preview = new List<EntityId>();
            if (count <= 0 || Outcome != BattleOutcome.InProgress) return preview;

            Dictionary<EntityId, int> simCt = new Dictionary<EntityId, int>();
            Dictionary<EntityId, int> simSpeed = new Dictionary<EntityId, int>();
            List<EntityId> alive = new List<EntityId>();

            for (int i = 0; i < _sortedUnitIds.Count; i++)
            {
                BattleUnit u = _unitsById[_sortedUnitIds[i]];
                if (!u.IsAlive) continue;
                alive.Add(u.UnitId);
                simCt[u.UnitId] = u.ChargeTime;
                simSpeed[u.UnitId] = u.Actor.GetEffectiveStats(Balance).ActionSpeed;
            }

            if (alive.Count == 0) return preview;

            if (ActiveUnitId.IsValid && _unitsById[ActiveUnitId].IsAlive)
            {
                preview.Add(ActiveUnitId);
            }

            int safety = 0;
            while (preview.Count < count && safety < 2000)
            {
                safety++;
                EntityId next = EntityId.None;
                int bestCt = -1;
                int bestSpd = -1;

                for (int i = 0; i < alive.Count; i++)
                {
                    EntityId id = alive[i];
                    int ct = simCt[id];
                    int spd = simSpeed[id];
                    if (ct >= Balance.CtActionThreshold)
                    {
                        if (!next.IsValid ||
                            ct > bestCt ||
                            (ct == bestCt && spd > bestSpd) ||
                            (ct == bestCt && spd == bestSpd && id < next))
                        {
                            next = id;
                            bestCt = ct;
                            bestSpd = spd;
                        }
                    }
                }

                if (next.IsValid)
                {
                    simCt[next] -= Balance.CtActionThreshold;
                    preview.Add(next);
                }
                else
                {
                    for (int i = 0; i < alive.Count; i++)
                    {
                        EntityId id = alive[i];
                        simCt[id] += simSpeed[id];
                    }
                }
            }

            return preview;
        }

        public ReachableMap GetReachableCells(EntityId unitId)
        {
            BattleUnit unit = GetUnit(unitId);
            if (unit == null || !unit.IsAlive)
            {
                return new ReachableMap(new GridCoord(0, 0), new Dictionary<GridCoord, int>(), new Dictionary<GridCoord, GridCoord>());
            }

            int moveRange = unit.Actor.GetEffectiveStats(Balance).MoveRange;
            return GridPathfinder.ComputeReachable(Grid, unit.Position, moveRange, unit.Team, ResolveOccupantTeam, Terrains, Balance);
        }

        public IReadOnlyList<GridCoord> GetCastableTiles(EntityId unitId, string skillId)
        {
            BattleUnit unit = GetUnit(unitId);
            if (unit == null || !unit.IsAlive || !Skills.TryGet(skillId, out SkillConfig skill))
            {
                return new GridCoord[0];
            }

            IReadOnlyList<GridCoord> raw = SkillAreaCalculator.GetCastableTargetTiles(Grid, unit.Position, skill, Terrains, requireLineOfSight: true);
            if (!HasSummonEffect(skill))
            {
                return raw;
            }

            List<GridCoord> emptyWalkable = new List<GridCoord>(raw.Count);
            for (int i = 0; i < raw.Count; i++)
            {
                BattleCell cell = Grid.GetCell(raw[i]);
                TerrainConfig tc = Terrains.GetRequired(cell.Terrain);
                if (!cell.IsObstacle && tc.IsWalkable && !cell.OccupantUnitId.IsValid)
                {
                    emptyWalkable.Add(raw[i]);
                }
            }
            return emptyWalkable;
        }

        public BattleUnit GetActiveSummonOf(EntityId ownerUnitId)
        {
            for (int i = 0; i < _sortedUnitIds.Count; i++)
            {
                BattleUnit u = _unitsById[_sortedUnitIds[i]];
                if (u.IsAlive && u.IsSummon && u.OwnerUnitId == ownerUnitId)
                {
                    return u;
                }
            }
            return null;
        }

        public IReadOnlyList<GridCoord> GetAffectedCells(EntityId unitId, string skillId, GridCoord targetCell)
        {
            BattleUnit unit = GetUnit(unitId);
            if (unit == null || !Skills.TryGet(skillId, out SkillConfig skill))
            {
                return new GridCoord[0];
            }

            return SkillAreaCalculator.GetAffectedCells(Grid, unit.Position, targetCell, skill);
        }

        public BattleActionResult MoveActiveUnit(GridCoord destination)
        {
            if (Outcome != BattleOutcome.InProgress) return BattleActionResult.Fail("Battle has already ended.");
            BattleUnit unit = GetActiveUnit();
            if (unit == null || !unit.IsAlive) return BattleActionResult.Fail("No alive active unit.");
            if (unit.HasMovedThisTurn) return BattleActionResult.Fail("Unit has already moved this turn.");

            if (destination == unit.Position)
            {
                unit.HasMovedThisTurn = true;
                return BattleActionResult.Ok();
            }

            ReachableMap reachable = GetReachableCells(unit.UnitId);
            if (!reachable.CanStopAt(Grid, destination))
            {
                return BattleActionResult.Fail("Destination is unreachable or occupied.");
            }

            Grid.GetCell(unit.Position).OccupantUnitId = EntityId.None;
            unit.Position = destination;
            BattleCell destCell = Grid.GetCell(destination);
            destCell.OccupantUnitId = unit.UnitId;
            unit.HasMovedThisTurn = true;

            _logs.Add(new BattleLogEntry(CurrentRound, unit.UnitId, "Move", unit.Actor.Name + " 移动至 " + destination));

            if (destCell.IsBurning && Balance.BurningTileDamage > 0)
            {
                int hpLoss = ApplyRawDamageToUnit(unit, Balance.BurningTileDamage);
                _logs.Add(new BattleLogEntry(CurrentRound, unit.UnitId, "Hazard", unit.Actor.Name + " 踏入火地受到 " + hpLoss + " 伤害"));
                if (!unit.IsAlive)
                {
                    OnUnitDefeated(unit);
                }
            }

            CheckBattleOutcome();
            return BattleActionResult.Ok(battleEnded: Outcome != BattleOutcome.InProgress);
        }

        public BattleActionResult UseSkill(string skillId, GridCoord targetCell)
        {
            if (Outcome != BattleOutcome.InProgress) return BattleActionResult.Fail("Battle has already ended.");
            BattleUnit caster = GetActiveUnit();
            if (caster == null || !caster.IsAlive) return BattleActionResult.Fail("No alive active unit.");
            if (!Skills.TryGet(skillId, out SkillConfig skill)) return BattleActionResult.Fail("Unknown skill: " + skillId);
            if (!caster.HasSkill(skillId)) return BattleActionResult.Fail("Unit does not know skill: " + skillId);

            if (skill.EndsTurn)
            {
                if (caster.HasActedThisTurn) return BattleActionResult.Fail("Unit has already used its main action this turn.");
            }
            else
            {
                if (caster.HasUsedFreeActionThisTurn) return BattleActionResult.Fail("Unit has already used its free action this turn.");
            }

            if (caster.HasMovedThisTurn && !skill.CanUseAfterMove)
            {
                return BattleActionResult.Fail("Skill cannot be used after moving.");
            }

            IReadOnlyList<GridCoord> castable = GetCastableTiles(caster.UnitId, skillId);
            if (!ContainsCoord(castable, targetCell))
            {
                return BattleActionResult.Fail("Target tile is out of range or blocked by line of sight.");
            }

            SummonConfig resolvedSummon = null;
            int resolvedSummonDuration = 0;
            if (HasSummonEffect(skill))
            {
                if (caster.IsSummon)
                {
                    return BattleActionResult.Fail("Summoned beasts cannot summon another beast.");
                }
                if (Summons == null)
                {
                    return BattleActionResult.Fail("Summon catalog is not configured for this battle.");
                }

                string summonId = string.Empty;
                for (int e = 0; e < skill.Effects.Count; e++)
                {
                    if (skill.Effects[e].Kind == SkillEffectKind.Summon)
                    {
                        summonId = !string.IsNullOrEmpty(skill.Effects[e].SummonId)
                            ? skill.Effects[e].SummonId
                            : caster.SummonContractId;
                        resolvedSummonDuration = skill.Effects[e].DurationTurns;
                        break;
                    }
                }

                if (string.IsNullOrEmpty(summonId) || !Summons.TryGet(summonId, out resolvedSummon))
                {
                    return BattleActionResult.Fail("Caster does not have a valid summon contract.");
                }
                if (resolvedSummonDuration <= 0)
                {
                    resolvedSummonDuration = resolvedSummon.DurationTurns;
                }
            }

            IReadOnlyList<GridCoord> affectedCells = SkillAreaCalculator.GetAffectedCells(Grid, caster.Position, targetCell, skill);
            List<CombatActorState> targetActors = new List<CombatActorState>();
            List<BattleUnit> targetUnits = new List<BattleUnit>();

            for (int i = 0; i < affectedCells.Count; i++)
            {
                EntityId occId = Grid.GetCell(affectedCells[i]).OccupantUnitId;
                if (!occId.IsValid) continue;
                BattleUnit occ = _unitsById[occId];
                if (!occ.IsAlive) continue;

                if (MatchesTargetRule(caster, occ, skill))
                {
                    targetActors.Add(occ.Actor);
                    targetUnits.Add(occ);
                }
            }

            BattleCell casterCell = Grid.GetCell(caster.Position);
            BattleCell centerCell = Grid.GetCell(targetCell);
            TerrainConfig centerTerrainCfg = Terrains.GetRequired(centerCell.Terrain);
            double elevationMod = ComputeElevationDamageModifier(casterCell.Elevation, centerCell.Elevation);

            SkillExecutionRequest execReq = new SkillExecutionRequest
            {
                Caster = caster.Actor,
                Targets = targetActors,
                Skill = skill,
                SkillLevel = caster.GetSkillLevel(skillId),
                TargetTerrain = centerCell.Terrain,
                TargetTileIsBurning = centerCell.IsBurning,
                ExtraDamageModifier = elevationMod,
                TargetTerrainDefenseBonus = centerTerrainCfg.DefenseBonus,
                TargetTerrainEvasionBonus = centerTerrainCfg.EvasionBonus
            };

            SkillExecutionResult execResult = SkillExecutionPipeline.Execute(execReq, Balance, Rng);
            if (!execResult.Success)
            {
                return BattleActionResult.Fail(execResult.FailureReason);
            }

            if (skill.EndsTurn)
            {
                caster.HasActedThisTurn = true;
            }
            else
            {
                caster.HasUsedFreeActionThisTurn = true;
            }

            _logs.Add(new BattleLogEntry(CurrentRound, caster.UnitId, "Skill", caster.Actor.Name + " 施放 " + skill.Name + " 于 " + targetCell));

            // 1) 应用地形改造
            for (int m = 0; m < execResult.TerrainMutations.Count; m++)
            {
                TerrainMutationRecord mut = execResult.TerrainMutations[m];
                for (int c = 0; c < affectedCells.Count; c++)
                {
                    Grid.SetTerrain(affectedCells[c], mut.NewTerrain, Terrains, updateElevation: true);
                }
            }

            // 2) 炎属性伤害技能点燃可燃地块
            if (skill.Element == ChakraElement.Flame && HasDamageEffect(skill))
            {
                for (int c = 0; c < affectedCells.Count; c++)
                {
                    Grid.IgniteCell(affectedCells[c], 2, Terrains);
                }
            }

            // 3) 处理击退与碰撞伤害
            int totalCollisionDmg = 0;
            for (int i = 0; i < execResult.Outcomes.Count; i++)
            {
                TargetSkillOutcome outcome = execResult.Outcomes[i];
                BattleUnit targetUnit = targetUnits[i];

                if (!targetUnit.IsAlive)
                {
                    OnUnitDefeated(targetUnit);
                    continue;
                }

                if (outcome.KnockbackTiles > 0 && !outcome.WasSubstituted)
                {
                    totalCollisionDmg += ApplyKnockback(caster.Position, targetUnit, outcome.KnockbackTiles);
                }
            }

            // 4) 处理通灵召唤
            if (execResult.SummonRequests.Count > 0 && resolvedSummon != null)
            {
                SpawnSummonUnit(caster, resolvedSummon, targetCell, resolvedSummonDuration);
            }

            CheckBattleOutcome();
            return BattleActionResult.Ok(execResult, totalCollisionDmg, Outcome != BattleOutcome.InProgress);
        }

        public BattleActionResult EndTurn()
        {
            if (Outcome != BattleOutcome.InProgress) return BattleActionResult.Fail("Battle has already ended.");
            AdvanceToNextTurn();
            return BattleActionResult.Ok(battleEnded: Outcome != BattleOutcome.InProgress);
        }

        public string ComputeDeterministicHash()
        {
            using (DeterministicHasher hasher = new DeterministicHasher())
            {
                hasher.Write((int)Outcome);
                hasher.Write(CurrentRound);
                hasher.Write(TotalTurnsElapsed);
                hasher.Write(ActiveUnitId);
                hasher.Write(_nextSummonSequence);

                Grid.WriteToHash(hasher);

                hasher.Write(_sortedUnitIds.Count);
                for (int i = 0; i < _sortedUnitIds.Count; i++)
                {
                    _unitsById[_sortedUnitIds[i]].WriteToHash(hasher);
                }

                RngStateSnapshot rng = Rng.CaptureState();
                hasher.Write(rng.S0);
                hasher.Write(rng.S1);
                hasher.Write(rng.S2);
                hasher.Write(rng.S3);

                return hasher.ComputeHexHash();
            }
        }

        private void AdvanceToNextTurn()
        {
            int safety = 0;
            while (safety < 10000)
            {
                safety++;
                CheckBattleOutcome();
                if (Outcome != BattleOutcome.InProgress)
                {
                    ActiveUnitId = EntityId.None;
                    return;
                }

                IReadOnlyList<BattleUnit> alive = GetAliveUnits();
                BattleUnit next = PickNextReadyUnit(alive);
                while (next == null)
                {
                    for (int i = 0; i < alive.Count; i++)
                    {
                        alive[i].ChargeTime += alive[i].Actor.GetEffectiveStats(Balance).ActionSpeed;
                    }
                    next = PickNextReadyUnit(alive);
                }

                next.ChargeTime -= Balance.CtActionThreshold;
                TotalTurnsElapsed++;

                if (TotalTurnsElapsed > 1 && ((TotalTurnsElapsed - 1) % Math.Max(1, alive.Count)) == 0)
                {
                    CurrentRound++;
                    Grid.TickTileHazards();
                    if (CurrentRound > Balance.MaxBattleRounds)
                    {
                        Outcome = BattleOutcome.DrawTimeout;
                        ActiveUnitId = EntityId.None;
                        _logs.Add(new BattleLogEntry(CurrentRound, EntityId.None, "Timeout", "达到最大回合上限，战斗平局结束。"));
                        return;
                    }
                }

                next.HasMovedThisTurn = false;
                next.HasActedThisTurn = false;
                next.HasUsedFreeActionThisTurn = false;
                ActiveUnitId = next.UnitId;

                if (next.IsSummon)
                {
                    if (next.RemainingSummonTurns <= 0)
                    {
                        DismissSummon(next, "契约时限已至退场");
                        continue;
                    }
                    next.RemainingSummonTurns--;
                }

                TurnStartReport report = StatusEffectProcessor.ProcessTurnStart(next.Actor, Balance, Rng);
                if (report.BurnDamageTaken > 0)
                {
                    _logs.Add(new BattleLogEntry(CurrentRound, next.UnitId, "Status", next.Actor.Name + " 受到灼烧伤害 " + report.BurnDamageTaken));
                }

                BattleCell cell = Grid.GetCell(next.Position);
                if (next.IsAlive && cell.IsBurning && Balance.BurningTileDamage > 0)
                {
                    int fireLoss = ApplyRawDamageToUnit(next, Balance.BurningTileDamage);
                    _logs.Add(new BattleLogEntry(CurrentRound, next.UnitId, "Hazard", next.Actor.Name + " 受到火地灼烤 " + fireLoss));
                }

                if (!next.IsAlive)
                {
                    OnUnitDefeated(next);
                    continue;
                }

                if (report.SkippedTurnDueToParalyze)
                {
                    _logs.Add(new BattleLogEntry(CurrentRound, next.UnitId, "Paralyze", next.Actor.Name + " 因麻痹无法行动"));
                    continue;
                }

                return;
            }

            Outcome = BattleOutcome.DrawTimeout;
            ActiveUnitId = EntityId.None;
        }

        private BattleUnit PickNextReadyUnit(IReadOnlyList<BattleUnit> alive)
        {
            BattleUnit best = null;
            int bestCt = -1;
            int bestSpd = -1;

            for (int i = 0; i < alive.Count; i++)
            {
                BattleUnit u = alive[i];
                if (u.ChargeTime < Balance.CtActionThreshold) continue;

                int spd = u.Actor.GetEffectiveStats(Balance).ActionSpeed;
                if (best == null ||
                    u.ChargeTime > bestCt ||
                    (u.ChargeTime == bestCt && spd > bestSpd) ||
                    (u.ChargeTime == bestCt && spd == bestSpd && u.UnitId < best.UnitId))
                {
                    best = u;
                    bestCt = u.ChargeTime;
                    bestSpd = spd;
                }
            }

            return best;
        }

        private int ApplyKnockback(GridCoord casterPos, BattleUnit target, int tiles)
        {
            GridCoord dir = SkillAreaCalculator.ResolveCardinalDirection(casterPos, target.Position);
            int totalCollision = 0;

            for (int step = 0; step < tiles; step++)
            {
                GridCoord next = target.Position + dir;
                bool blocked = false;
                BattleUnit collidedUnit = null;

                if (!Grid.InBounds(next))
                {
                    blocked = true;
                }
                else
                {
                    BattleCell nextCell = Grid.GetCell(next);
                    TerrainConfig nextTerrain = Terrains.GetRequired(nextCell.Terrain);
                    if (nextCell.IsObstacle || !nextTerrain.IsWalkable)
                    {
                        blocked = true;
                    }
                    else if (nextCell.OccupantUnitId.IsValid)
                    {
                        blocked = true;
                        collidedUnit = _unitsById[nextCell.OccupantUnitId];
                    }
                }

                if (blocked)
                {
                    if (Balance.KnockbackCollisionDamage > 0)
                    {
                        totalCollision += ApplyRawDamageToUnit(target, Balance.KnockbackCollisionDamage);
                        if (!target.IsAlive) OnUnitDefeated(target);

                        if (collidedUnit != null && collidedUnit.IsAlive)
                        {
                            totalCollision += ApplyRawDamageToUnit(collidedUnit, Balance.KnockbackCollisionDamage);
                            if (!collidedUnit.IsAlive) OnUnitDefeated(collidedUnit);
                        }

                        _logs.Add(new BattleLogEntry(CurrentRound, target.UnitId, "Collision", target.Actor.Name + " 击退碰撞受创"));
                    }
                    break;
                }

                Grid.GetCell(target.Position).OccupantUnitId = EntityId.None;
                target.Position = next;
                Grid.GetCell(next).OccupantUnitId = target.UnitId;
            }

            return totalCollision;
        }

        private static int ApplyRawDamageToUnit(BattleUnit unit, int damage)
        {
            int dmg = Math.Max(0, damage);
            int shieldAbsorbed = Math.Min(Math.Max(0, unit.Actor.CurrentShield), dmg);
            unit.Actor.CurrentShield -= shieldAbsorbed;
            int hpLoss = dmg - shieldAbsorbed;
            unit.Actor.CurrentHp = Math.Max(0, unit.Actor.CurrentHp - hpLoss);
            return hpLoss;
        }

        private void OnUnitDefeated(BattleUnit unit)
        {
            BattleCell cell = Grid.GetCell(unit.Position);
            if (cell.OccupantUnitId == unit.UnitId)
            {
                cell.OccupantUnitId = EntityId.None;
            }

            _logs.Add(new BattleLogEntry(CurrentRound, unit.UnitId, "Defeated", unit.Actor.Name + " 已退出战斗"));

            if (!unit.IsSummon)
            {
                DismissSummonsOf(unit.UnitId);
            }
        }

        private void SpawnSummonUnit(BattleUnit owner, SummonConfig summonCfg, GridCoord spawnPos, int durationTurns)
        {
            DismissSummonsOf(owner.UnitId);

            EntityId summonEntityId = new EntityId(EntityKind.Character, 950000L + _nextSummonSequence++);
            Nindoryu.Domain.Characters.DerivedCombatStats stats = Nindoryu.Domain.Characters.CharacterStatCalculator.Calculate(
                summonCfg.ToCoreAttributes(), Balance);
            CombatActorState actor = new CombatActorState(summonEntityId, "通灵·" + summonCfg.Name, summonCfg.Element, stats);

            List<CharacterSkillState> summonSkills = new List<CharacterSkillState>();
            if (summonCfg.SkillIds != null)
            {
                for (int i = 0; i < summonCfg.SkillIds.Count; i++)
                {
                    string sid = summonCfg.SkillIds[i];
                    if (Skills.TryGet(sid, out _))
                    {
                        summonSkills.Add(new CharacterSkillState(sid, 1, 0));
                    }
                }
            }

            BattleUnit summonUnit = new BattleUnit(
                summonEntityId,
                owner.Team,
                spawnPos,
                actor,
                summonSkills,
                summonContractId: summonCfg.SummonId,
                isSummon: true,
                ownerUnitId: owner.UnitId,
                remainingSummonTurns: Math.Max(1, durationTurns));

            _unitsById[summonEntityId] = summonUnit;
            _sortedUnitIds.Add(summonEntityId);
            _sortedUnitIds.Sort();
            Grid.GetCell(spawnPos).OccupantUnitId = summonEntityId;

            _logs.Add(new BattleLogEntry(
                CurrentRound,
                owner.UnitId,
                "Summon",
                owner.Actor.Name + " 召唤了 " + summonUnit.Actor.Name + " 于 " + spawnPos));
        }

        private void DismissSummonsOf(EntityId ownerUnitId)
        {
            for (int i = 0; i < _sortedUnitIds.Count; i++)
            {
                BattleUnit u = _unitsById[_sortedUnitIds[i]];
                if (u.IsAlive && u.IsSummon && u.OwnerUnitId == ownerUnitId)
                {
                    DismissSummon(u, "召唤者离场，契约解除");
                }
            }
        }

        private void DismissSummon(BattleUnit summon, string reason)
        {
            summon.Actor.CurrentHp = 0;
            BattleCell cell = Grid.GetCell(summon.Position);
            if (cell.OccupantUnitId == summon.UnitId)
            {
                cell.OccupantUnitId = EntityId.None;
            }
            _logs.Add(new BattleLogEntry(CurrentRound, summon.UnitId, "SummonDismiss", summon.Actor.Name + "：" + reason));
        }

        private void CheckBattleOutcome()
        {
            if (Outcome != BattleOutcome.InProgress) return;

            bool anyPlayer = false;
            bool anyEnemy = false;
            for (int i = 0; i < _sortedUnitIds.Count; i++)
            {
                BattleUnit u = _unitsById[_sortedUnitIds[i]];
                if (!u.IsAlive) continue;
                if (u.Team == BattleTeam.Player) anyPlayer = true;
                else anyEnemy = true;
            }

            if (!anyEnemy && anyPlayer) Outcome = BattleOutcome.PlayerVictory;
            else if (!anyPlayer && anyEnemy) Outcome = BattleOutcome.EnemyVictory;
            else if (!anyPlayer && !anyEnemy) Outcome = BattleOutcome.DrawTimeout;
        }

        private double ComputeElevationDamageModifier(int casterElevation, int targetElevation)
        {
            int diff = casterElevation - targetElevation;
            if (diff > 0)
            {
                double bonus = Math.Min(Balance.HighGroundMaxBonus, diff * Balance.HighGroundDamageBonusPerLevel);
                return 1.0 + bonus;
            }

            if (diff < 0)
            {
                double penalty = Math.Min(Balance.LowGroundMaxPenalty, (-diff) * Balance.LowGroundDamagePenaltyPerLevel);
                return 1.0 - penalty;
            }

            return 1.0;
        }

        private static bool MatchesTargetRule(BattleUnit caster, BattleUnit candidate, SkillConfig skill)
        {
            switch (skill.TargetRule)
            {
                case SkillTargetRule.Enemy: return candidate.Team != caster.Team;
                case SkillTargetRule.Ally: return candidate.Team == caster.Team;
                case SkillTargetRule.Self: return candidate.UnitId == caster.UnitId;
                case SkillTargetRule.AnyTile:
                    return skill.AreaShape == AreaShape.Self || candidate.UnitId != caster.UnitId;
                default: return false;
            }
        }

        private static bool HasDamageEffect(SkillConfig skill)
        {
            for (int i = 0; i < skill.Effects.Count; i++)
            {
                if (skill.Effects[i].Kind == SkillEffectKind.Damage) return true;
            }
            return false;
        }

        private static bool HasSummonEffect(SkillConfig skill)
        {
            for (int i = 0; i < skill.Effects.Count; i++)
            {
                if (skill.Effects[i].Kind == SkillEffectKind.Summon) return true;
            }
            return false;
        }

        private static bool ContainsCoord(IReadOnlyList<GridCoord> list, GridCoord target)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == target) return true;
            }
            return false;
        }
    }
}
