using System;
using System.Collections.Generic;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.NinjaArts;

namespace Nindoryu.Domain.Battle
{
    /// <summary>
    /// 确定性三层战术战斗 AI：
    /// 1) 战术层（EvaluatePosture）决定整体进攻/防守/护卫/撤退策略；
    /// 2) 单位评分层（ChoosePlan）联合评估走位掩体、高地、击杀收益、期望伤害、元素联动、医疗救护与查克拉效率；
    /// 3) 执行层（ExecuteTurn）按顺序驱动 BattleEngine 完成移动、自由技与主技能。
    /// </summary>
    public static class BattleAiController
    {
        private const string StealthSkillId = "sk_shadow_stealth";
        private const string SubstitutionSkillId = "sk_body_substitution";

        public static TacticalPosture EvaluatePosture(BattleEngine engine, BattleUnit activeUnit)
        {
            if (engine == null) throw new ArgumentNullException(nameof(engine));
            if (activeUnit == null) throw new ArgumentNullException(nameof(activeUnit));

            BattleTeam enemyTeam = activeUnit.Team == BattleTeam.Player ? BattleTeam.Enemy : BattleTeam.Player;
            IReadOnlyList<BattleUnit> allies = engine.GetAliveUnits(activeUnit.Team);
            IReadOnlyList<BattleUnit> enemies = engine.GetAliveUnits(enemyTeam);

            if (allies.Count == 0 || enemies.Count == 0)
            {
                return TacticalPosture.Balanced;
            }

            double allyHpSum = 0.0;
            bool hasCriticallyWoundedAlly = false;
            for (int i = 0; i < allies.Count; i++)
            {
                double ratio = GetHpRatio(allies[i]);
                allyHpSum += ratio;
                if (ratio < engine.Balance.AiWoundedHpThreshold)
                {
                    hasCriticallyWoundedAlly = true;
                }
            }

            double enemyHpSum = 0.0;
            for (int i = 0; i < enemies.Count; i++)
            {
                enemyHpSum += GetHpRatio(enemies[i]);
            }

            double allyAvg = allyHpSum / allies.Count;
            double enemyAvg = enemyHpSum / enemies.Count;
            double selfHp = GetHpRatio(activeUnit);

            if (allies.Count > 1 && selfHp < 0.25 && allies.Count < enemies.Count)
            {
                return TacticalPosture.Retreat;
            }

            if (hasCriticallyWoundedAlly && HasSupportSkill(activeUnit, engine.Skills))
            {
                return TacticalPosture.ProtectWounded;
            }

            if (allies.Count > enemies.Count || allyAvg >= enemyAvg + 0.15)
            {
                return TacticalPosture.Aggressive;
            }

            if (allies.Count < enemies.Count && allyAvg < 0.55)
            {
                return TacticalPosture.Defensive;
            }

            return TacticalPosture.Balanced;
        }

        public static BattleAiPlan ChoosePlan(BattleEngine engine, BattleUnit unit)
        {
            if (engine == null) throw new ArgumentNullException(nameof(engine));
            if (unit == null) throw new ArgumentNullException(nameof(unit));

            GlobalBalanceConfig balance = engine.Balance;
            TacticalPosture posture = EvaluatePosture(engine, unit);

            BattleTeam enemyTeam = unit.Team == BattleTeam.Player ? BattleTeam.Enemy : BattleTeam.Player;
            IReadOnlyList<BattleUnit> allies = engine.GetAliveUnits(unit.Team);
            IReadOnlyList<BattleUnit> enemies = engine.GetAliveUnits(enemyTeam);

            ReachableMap reachable = engine.GetReachableCells(unit.UnitId);
            IReadOnlyList<GridCoord> moveCandidates = unit.HasMovedThisTurn
                ? new[] { unit.Position }
                : reachable.GetStoppableCells(engine.Grid);

            List<SkillConfig> usableMainSkills = new List<SkillConfig>();
            bool canStealthPreAction = false;
            int stealthCost = 0;
            bool canSubPostAction = false;
            int subCost = 0;

            if (!unit.HasUsedFreeActionThisTurn)
            {
                if (unit.HasSkill(StealthSkillId) &&
                    !unit.Actor.HasStatus(StatusEffectType.Stealth) &&
                    unit.Actor.GetCooldown(StealthSkillId) == 0 &&
                    engine.Skills.TryGet(StealthSkillId, out SkillConfig stCfg))
                {
                    stealthCost = unit.Actor.GetEffectiveChakraCost(stCfg, balance);
                    if (unit.Actor.CurrentChakra >= stealthCost)
                    {
                        canStealthPreAction = true;
                    }
                }

                if (unit.HasSkill(SubstitutionSkillId) &&
                    !unit.Actor.HasStatus(StatusEffectType.Substitution) &&
                    unit.Actor.GetCooldown(SubstitutionSkillId) == 0 &&
                    engine.Skills.TryGet(SubstitutionSkillId, out SkillConfig subCfg))
                {
                    subCost = unit.Actor.GetEffectiveChakraCost(subCfg, balance);
                    if (unit.Actor.CurrentChakra >= subCost)
                    {
                        canSubPostAction = true;
                    }
                }
            }

            if (!unit.HasActedThisTurn)
            {
                for (int i = 0; i < unit.Skills.Count; i++)
                {
                    string id = unit.Skills[i].SkillId;
                    if (!engine.Skills.TryGet(id, out SkillConfig cfg)) continue;
                    if (!cfg.EndsTurn) continue;
                    if (unit.Actor.GetCooldown(id) > 0) continue;
                    int cost = unit.Actor.GetEffectiveChakraCost(cfg, balance);
                    if (unit.Actor.CurrentChakra < cost) continue;
                    usableMainSkills.Add(cfg);
                }
            }

            BattleAiPlan bestPlan = null;
            List<GridCoord> targetCandidates = new List<GridCoord>(8);

            for (int m = 0; m < moveCandidates.Count; m++)
            {
                GridCoord movePos = moveCandidates[m];
                double posScore = EvaluatePositionScore(engine, unit, movePos, posture, enemies);

                // 基线：仅移动/待机
                BattleAiPlan waitPlan = new BattleAiPlan
                {
                    Posture = posture,
                    MoveDestination = movePos,
                    ShouldMove = movePos != unit.Position,
                    HasMainAction = false,
                    TotalScore = posScore - 10.0
                };
                if (IsBetterPlan(waitPlan, bestPlan))
                {
                    bestPlan = waitPlan;
                }

                for (int s = 0; s < usableMainSkills.Count; s++)
                {
                    SkillConfig skill = usableMainSkills[s];
                    if (movePos != unit.Position && !skill.CanUseAfterMove) continue;

                    CollectCandidateTargets(engine, movePos, skill, allies, enemies, targetCandidates);
                    int skillCost = unit.Actor.GetEffectiveChakraCost(skill, balance);
                    bool useStealthBonus = canStealthPreAction &&
                                           IsOffensiveSkill(skill) &&
                                           unit.Actor.CurrentChakra >= (stealthCost + skillCost);

                    for (int t = 0; t < targetCandidates.Count; t++)
                    {
                        GridCoord targetCell = targetCandidates[t];
                        double actionScore = EvaluateSkillScore(
                            engine,
                            unit,
                            movePos,
                            skill,
                            targetCell,
                            posture,
                            allies,
                            enemies,
                            useStealthBonus);

                        if (actionScore <= 0.0)
                        {
                            continue;
                        }

                        BattleAiPlan candidate = new BattleAiPlan
                        {
                            Posture = posture,
                            MoveDestination = movePos,
                            ShouldMove = movePos != unit.Position,
                            MainSkillId = skill.SkillId,
                            MainTargetCell = targetCell,
                            HasMainAction = true,
                            TotalScore = posScore + actionScore
                        };

                        if (IsBetterPlan(candidate, bestPlan))
                        {
                            bestPlan = candidate;
                        }
                    }
                }
            }

            if (bestPlan == null)
            {
                bestPlan = new BattleAiPlan
                {
                    Posture = posture,
                    MoveDestination = unit.Position,
                    ShouldMove = false,
                    HasMainAction = false,
                    TotalScore = double.NegativeInfinity
                };
            }

            // 自由行动决策：进攻前优先考虑潜行奇袭，否则在暴露范围内挂替身术
            if (bestPlan.HasMainAction && engine.Skills.TryGet(bestPlan.MainSkillId, out SkillConfig chosenSkill))
            {
                int chosenCost = unit.Actor.GetEffectiveChakraCost(chosenSkill, balance);
                if (canStealthPreAction &&
                    IsOffensiveSkill(chosenSkill) &&
                    unit.Actor.CurrentChakra >= (stealthCost + chosenCost))
                {
                    bestPlan.PreActionFreeSkillId = StealthSkillId;
                }
                else if (canSubPostAction &&
                         unit.Actor.CurrentChakra >= (subCost + chosenCost) &&
                         IsAnyEnemyWithinRange(enemies, bestPlan.MoveDestination, 4))
                {
                    bestPlan.PostActionFreeSkillId = SubstitutionSkillId;
                }
            }
            else if (canSubPostAction && IsAnyEnemyWithinRange(enemies, bestPlan.MoveDestination, 4))
            {
                bestPlan.PostActionFreeSkillId = SubstitutionSkillId;
            }

            return bestPlan;
        }

        public static void ExecuteTurn(BattleEngine engine)
        {
            if (engine == null) throw new ArgumentNullException(nameof(engine));
            if (engine.Outcome != BattleOutcome.InProgress) return;

            BattleUnit active = engine.GetActiveUnit();
            if (active == null || !active.IsAlive)
            {
                engine.EndTurn();
                return;
            }

            BattleAiPlan plan = ChoosePlan(engine, active);

            if (!string.IsNullOrEmpty(plan.PreActionFreeSkillId) &&
                engine.Outcome == BattleOutcome.InProgress &&
                active.IsAlive &&
                !active.HasUsedFreeActionThisTurn)
            {
                engine.UseSkill(plan.PreActionFreeSkillId, active.Position);
            }

            if (plan.ShouldMove &&
                engine.Outcome == BattleOutcome.InProgress &&
                active.IsAlive &&
                !active.HasMovedThisTurn)
            {
                engine.MoveActiveUnit(plan.MoveDestination);
            }

            if (plan.HasMainAction &&
                engine.Outcome == BattleOutcome.InProgress &&
                active.IsAlive &&
                !active.HasActedThisTurn)
            {
                engine.UseSkill(plan.MainSkillId, plan.MainTargetCell);
            }

            if (!string.IsNullOrEmpty(plan.PostActionFreeSkillId) &&
                engine.Outcome == BattleOutcome.InProgress &&
                active.IsAlive &&
                !active.HasUsedFreeActionThisTurn)
            {
                engine.UseSkill(plan.PostActionFreeSkillId, active.Position);
            }

            if (engine.Outcome == BattleOutcome.InProgress)
            {
                engine.EndTurn();
            }
        }

        public static AutoBattleSummary RunBattleToCompletion(BattleEngine engine, int maxTurns = 1000)
        {
            if (engine == null) throw new ArgumentNullException(nameof(engine));

            int steps = 0;
            while (engine.Outcome == BattleOutcome.InProgress && steps < maxTurns)
            {
                steps++;
                ExecuteTurn(engine);
            }

            return new AutoBattleSummary
            {
                Outcome = engine.Outcome,
                Rounds = engine.CurrentRound,
                TurnsElapsed = engine.TotalTurnsElapsed,
                PlayerSurvivors = engine.GetAliveUnits(BattleTeam.Player).Count,
                EnemySurvivors = engine.GetAliveUnits(BattleTeam.Enemy).Count,
                FinalHash = engine.ComputeDeterministicHash()
            };
        }

        private static double EvaluatePositionScore(
            BattleEngine engine,
            BattleUnit unit,
            GridCoord pos,
            TacticalPosture posture,
            IReadOnlyList<BattleUnit> enemies)
        {
            GlobalBalanceConfig balance = engine.Balance;
            BattleCell cell = engine.Grid.GetCell(pos);
            TerrainConfig terrain = engine.Terrains.GetRequired(cell.Terrain);

            double coverMult = (posture == TacticalPosture.Defensive || posture == TacticalPosture.ProtectWounded) ? 1.5 : 1.0;
            double score = (terrain.DefenseBonus + (terrain.EvasionBonus * 0.5)) * balance.AiTerrainCoverWeight * 0.2 * coverMult;
            score += cell.Elevation * balance.AiElevationWeight;

            if (cell.IsBurning)
            {
                score -= balance.AiBurningTilePenalty;
            }

            if (enemies.Count > 0)
            {
                int nearestDist = int.MaxValue;
                for (int i = 0; i < enemies.Count; i++)
                {
                    int d = pos.ManhattanDistance(enemies[i].Position);
                    if (d < nearestDist) nearestDist = d;
                }

                if (posture == TacticalPosture.Retreat)
                {
                    score += nearestDist * 4.0;
                }
                else if (posture == TacticalPosture.Defensive)
                {
                    score -= nearestDist * 1.5;
                }
                else
                {
                    score -= nearestDist * 3.0;
                }
            }

            return score;
        }

        private static void CollectCandidateTargets(
            BattleEngine engine,
            GridCoord fromPos,
            SkillConfig skill,
            IReadOnlyList<BattleUnit> allies,
            IReadOnlyList<BattleUnit> enemies,
            List<GridCoord> outTargets)
        {
            outTargets.Clear();

            if (skill.AreaShape == AreaShape.Self || skill.TargetRule == SkillTargetRule.Self)
            {
                outTargets.Add(fromPos);
                return;
            }

            IReadOnlyList<BattleUnit> pool = skill.TargetRule == SkillTargetRule.Ally ? allies : enemies;
            for (int i = 0; i < pool.Count; i++)
            {
                GridCoord pos = pool[i].Position;
                int dist = fromPos.ManhattanDistance(pos);
                if (dist < skill.MinRange || dist > skill.MaxRange) continue;
                if (dist > 1 && !engine.Grid.HasLineOfSight(fromPos, pos, engine.Terrains)) continue;

                bool exists = false;
                for (int j = 0; j < outTargets.Count; j++)
                {
                    if (outTargets[j] == pos)
                    {
                        exists = true;
                        break;
                    }
                }
                if (!exists) outTargets.Add(pos);
            }

            outTargets.Sort();
        }

        private static double EvaluateSkillScore(
            BattleEngine engine,
            BattleUnit caster,
            GridCoord fromPos,
            SkillConfig skill,
            GridCoord targetCell,
            TacticalPosture posture,
            IReadOnlyList<BattleUnit> allies,
            IReadOnlyList<BattleUnit> enemies,
            bool stealthAmbushExpected)
        {
            GlobalBalanceConfig balance = engine.Balance;
            IReadOnlyList<GridCoord> affectedCells = SkillAreaCalculator.GetAffectedCells(engine.Grid, fromPos, targetCell, skill);
            DerivedCombatStats casterStats = caster.Actor.GetEffectiveStats(balance);
            int skillLevel = caster.GetSkillLevel(skill.SkillId);

            BattleCell fromCell = engine.Grid.GetCell(fromPos);
            BattleCell centerCell = engine.Grid.GetCell(targetCell);
            double elevMod = ComputeElevationModifier(fromCell.Elevation, centerCell.Elevation, balance);
            TerrainConfig centerTerrainCfg = engine.Terrains.GetRequired(centerCell.Terrain);

            double score = 0.0;
            bool isOffensive = IsOffensiveSkill(skill);

            if (isOffensive)
            {
                for (int i = 0; i < enemies.Count; i++)
                {
                    BattleUnit enemy = enemies[i];
                    if (!ContainsCoord(affectedCells, enemy.Position)) continue;

                    if (enemy.Actor.HasStatus(StatusEffectType.Substitution))
                    {
                        // 偏好用低耗普攻破替身，避免高耗大招浪费
                        int cost = caster.Actor.GetEffectiveChakraCost(skill, balance);
                        score += (cost == 0 ? 30.0 : 5.0 - (cost * 0.4));
                        continue;
                    }

                    DerivedCombatStats enemyStats = enemy.Actor.GetEffectiveStats(balance);
                    bool targetWet = enemy.Actor.HasStatus(StatusEffectType.Wet);
                    bool targetBurning = centerCell.IsBurning || enemy.Actor.HasStatus(StatusEffectType.Burn);
                    double elementTerrainMod = ElementRules.GetTerrainSynergyMultiplier(
                        skill.Element, centerCell.Terrain, targetWet, targetBurning, balance) * elevMod;
                    double statusMod = (caster.Actor.HasStatus(StatusEffectType.Stealth) || stealthAmbushExpected)
                        ? balance.StealthAttackDamageBonus
                        : 1.0;

                    bool predictedKill = false;
                    for (int e = 0; e < skill.Effects.Count; e++)
                    {
                        SkillEffectConfig eff = skill.Effects[e];
                        double scaledMult = SkillLearningService.GetEffectiveSkillMultiplier(eff.PowerMultiplier, skillLevel, balance);

                        switch (eff.Kind)
                        {
                            case SkillEffectKind.Damage:
                            {
                                int effAtk = eff.DamageCategory == DamageCategory.Physical
                                    ? casterStats.PhysicalAttack
                                    : casterStats.NinjutsuAttack;
                                int effDef = eff.DamageCategory == DamageCategory.Physical
                                    ? enemyStats.PhysicalDefense
                                    : (eff.DamageCategory == DamageCategory.TrueDamage ? 0 : enemyStats.NinjutsuDefense + centerTerrainCfg.DefenseBonus);

                                DamageRequest req = new DamageRequest
                                {
                                    Category = eff.DamageCategory,
                                    EffectiveAttack = effAtk,
                                    EffectiveDefense = effDef,
                                    SkillMultiplier = scaledMult,
                                    ElementMatch = ElementRules.EvaluateMatch(skill.Element, enemy.Actor.PrimaryElement),
                                    TerrainModifier = elementTerrainMod,
                                    StatusModifier = statusMod,
                                    AttackerAccuracy = casterStats.Accuracy,
                                    DefenderEvasion = enemyStats.Evasion + centerTerrainCfg.EvasionBonus,
                                    CritChance = casterStats.CritChance,
                                    CanMiss = eff.DamageCategory != DamageCategory.TrueDamage,
                                    CanCrit = eff.DamageCategory != DamageCategory.TrueDamage
                                };

                                double expectedDmg = DamageCalculator.EstimateExpectedDamage(req, balance);
                                score += Math.Min(enemy.Actor.CurrentHp, expectedDmg);

                                if (expectedDmg >= enemy.Actor.CurrentHp)
                                {
                                    predictedKill = true;
                                    score += balance.AiKillBonus;
                                }
                                break;
                            }
                            case SkillEffectKind.ApplyStatus:
                            {
                                if (predictedKill) break;
                                double chance = eff.TriggerChance;
                                if (skill.Element == ChakraElement.Thunder && eff.StatusType == StatusEffectType.Paralyze && targetWet)
                                {
                                    chance = Math.Min(1.0, chance + balance.WetThunderParalyzeBonus);
                                }

                                if (eff.StatusType == StatusEffectType.Paralyze) score += 35.0 * chance;
                                else if (eff.StatusType == StatusEffectType.Burn) score += 20.0 * chance;
                                else if (eff.StatusType == StatusEffectType.Wet) score += 15.0 * chance;
                                else if (eff.StatusType == StatusEffectType.SpeedDown) score += 15.0 * chance;
                                break;
                            }
                            case SkillEffectKind.Knockback:
                            {
                                if (predictedKill) break;
                                GridCoord dir = SkillAreaCalculator.ResolveCardinalDirection(fromPos, enemy.Position);
                                GridCoord pushed = enemy.Position + dir;
                                if (!engine.Grid.InBounds(pushed) ||
                                    engine.Grid.GetCell(pushed).IsObstacle ||
                                    !engine.Terrains.GetRequired(engine.Grid.GetCell(pushed).Terrain).IsWalkable ||
                                    engine.Grid.GetCell(pushed).OccupantUnitId.IsValid)
                                {
                                    score += 20.0;
                                }
                                break;
                            }
                        }
                    }

                    if (posture == TacticalPosture.Aggressive) score *= 1.1;
                }
            }
            else
            {
                for (int i = 0; i < allies.Count; i++)
                {
                    BattleUnit ally = allies[i];
                    if (!ContainsCoord(affectedCells, ally.Position)) continue;

                    double hpRatio = GetHpRatio(ally);
                    int missingHp = ally.Actor.BaseStats.MaxHp - ally.Actor.CurrentHp;

                    for (int e = 0; e < skill.Effects.Count; e++)
                    {
                        SkillEffectConfig eff = skill.Effects[e];
                        double scaledMult = SkillLearningService.GetEffectiveSkillMultiplier(eff.PowerMultiplier, skillLevel, balance);

                        switch (eff.Kind)
                        {
                            case SkillEffectKind.Heal:
                            {
                                if (missingHp <= 0) break;
                                double healAmount = Math.Max(1.0, casterStats.NinjutsuAttack * scaledMult);
                                double effectiveHeal = Math.Min(missingHp, healAmount);
                                double urgency = 1.0 + (1.0 - hpRatio);
                                double healScore = effectiveHeal * balance.AiHealWeight * urgency;
                                if (hpRatio < balance.AiWoundedHpThreshold)
                                {
                                    healScore += balance.AiKillBonus * 0.5;
                                }
                                if (posture == TacticalPosture.ProtectWounded)
                                {
                                    healScore *= 1.4;
                                }
                                score += healScore;
                                break;
                            }
                            case SkillEffectKind.DispelDebuffs:
                            {
                                int debuffs = CountDebuffs(ally);
                                if (debuffs > 0)
                                {
                                    score += debuffs * 25.0;
                                }
                                break;
                            }
                            case SkillEffectKind.Shield:
                            {
                                if (ally.Actor.CurrentShield > 0) break;
                                if (hpRatio < 0.75 || IsAnyEnemyWithinRange(enemies, ally.Position, 4))
                                {
                                    double shieldAmount = Math.Max(1.0, casterStats.NinjutsuAttack * scaledMult);
                                    double shieldScore = shieldAmount * 0.55;
                                    if (posture == TacticalPosture.ProtectWounded && hpRatio < balance.AiWoundedHpThreshold)
                                    {
                                        shieldScore *= 1.3;
                                    }
                                    score += shieldScore;
                                }
                                break;
                            }
                            case SkillEffectKind.ApplyStatus:
                            {
                                if (eff.StatusType == StatusEffectType.DefenseUp &&
                                    !ally.Actor.HasStatus(StatusEffectType.DefenseUp) &&
                                    (hpRatio < 0.75 || IsAnyEnemyWithinRange(enemies, ally.Position, 4)))
                                {
                                    score += 15.0;
                                }
                                break;
                            }
                        }
                    }
                }
            }

            if (score > 0.0)
            {
                int effectiveCost = caster.Actor.GetEffectiveChakraCost(skill, balance);
                score -= effectiveCost * balance.AiChakraCostPenalty;
            }

            return score;
        }

        private static bool IsBetterPlan(BattleAiPlan candidate, BattleAiPlan currentBest)
        {
            if (currentBest == null) return true;

            const double eps = 1e-9;
            if (candidate.TotalScore > currentBest.TotalScore + eps) return true;
            if (currentBest.TotalScore > candidate.TotalScore + eps) return false;

            int moveCmp = candidate.MoveDestination.CompareTo(currentBest.MoveDestination);
            if (moveCmp != 0) return moveCmp < 0;

            if (candidate.HasMainAction != currentBest.HasMainAction)
            {
                return candidate.HasMainAction;
            }

            int targetCmp = candidate.MainTargetCell.CompareTo(currentBest.MainTargetCell);
            if (targetCmp != 0) return targetCmp < 0;

            return string.CompareOrdinal(candidate.MainSkillId ?? string.Empty, currentBest.MainSkillId ?? string.Empty) < 0;
        }

        private static bool HasSupportSkill(BattleUnit unit, SkillCatalog catalog)
        {
            for (int i = 0; i < unit.Skills.Count; i++)
            {
                if (!catalog.TryGet(unit.Skills[i].SkillId, out SkillConfig cfg)) continue;
                for (int e = 0; e < cfg.Effects.Count; e++)
                {
                    if (cfg.Effects[e].Kind == SkillEffectKind.Heal || cfg.Effects[e].Kind == SkillEffectKind.Shield)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static bool IsOffensiveSkill(SkillConfig skill)
        {
            if (skill.TargetRule == SkillTargetRule.Enemy) return true;
            for (int i = 0; i < skill.Effects.Count; i++)
            {
                if (skill.Effects[i].Kind == SkillEffectKind.Damage) return true;
            }
            return false;
        }

        private static double GetHpRatio(BattleUnit unit)
        {
            return unit.Actor.BaseStats.MaxHp > 0
                ? (double)unit.Actor.CurrentHp / unit.Actor.BaseStats.MaxHp
                : 0.0;
        }

        private static int CountDebuffs(BattleUnit unit)
        {
            int count = 0;
            for (int i = 0; i < unit.Actor.ActiveStatuses.Count; i++)
            {
                if (unit.Actor.ActiveStatuses[i].IsDebuff) count++;
            }
            return count;
        }

        private static bool IsAnyEnemyWithinRange(IReadOnlyList<BattleUnit> enemies, GridCoord pos, int maxDist)
        {
            for (int i = 0; i < enemies.Count; i++)
            {
                if (pos.ManhattanDistance(enemies[i].Position) <= maxDist) return true;
            }
            return false;
        }

        private static double ComputeElevationModifier(int casterElevation, int targetElevation, GlobalBalanceConfig balance)
        {
            int diff = casterElevation - targetElevation;
            if (diff > 0) return 1.0 + Math.Min(balance.HighGroundMaxBonus, diff * balance.HighGroundDamageBonusPerLevel);
            if (diff < 0) return 1.0 - Math.Min(balance.LowGroundMaxPenalty, (-diff) * balance.LowGroundDamagePenaltyPerLevel);
            return 1.0;
        }

        private static bool ContainsCoord(IReadOnlyList<GridCoord> list, GridCoord coord)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == coord) return true;
            }
            return false;
        }
    }
}
