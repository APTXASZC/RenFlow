using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Battle;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.World;

namespace Nindoryu.Domain.NinjaArts
{
    public sealed class SkillExecutionRequest
    {
        public CombatActorState Caster { get; set; }
        public IReadOnlyList<CombatActorState> Targets { get; set; }
        public SkillConfig Skill { get; set; }
        public int SkillLevel { get; set; } = 1;
        public TerrainType TargetTerrain { get; set; } = TerrainType.Plain;
        public bool TargetTileIsBurning { get; set; }
        public double ExtraDamageModifier { get; set; } = 1.0;
        public int TargetTerrainDefenseBonus { get; set; }
        public double TargetTerrainEvasionBonus { get; set; }
    }

    public sealed class TargetSkillOutcome
    {
        public EntityId TargetId { get; set; }
        public bool WasSubstituted { get; set; }
        public int TotalHpDamage { get; set; }
        public int TotalShieldAbsorbed { get; set; }
        public int TotalHealed { get; set; }
        public int ShieldGranted { get; set; }
        public int KnockbackTiles { get; set; }
        public int DispelledDebuffCount { get; set; }
        public bool MissedAnyHit { get; set; }
        public bool AnyCrit { get; set; }
        public List<StatusEffectType> AppliedStatuses { get; } = new List<StatusEffectType>();
    }

    public sealed class TerrainMutationRecord
    {
        public TerrainType NewTerrain { get; }
        public EntityId SourceActorId { get; }
        public string SkillId { get; }

        public TerrainMutationRecord(TerrainType newTerrain, EntityId sourceActorId, string skillId)
        {
            NewTerrain = newTerrain;
            SourceActorId = sourceActorId;
            SkillId = skillId;
        }
    }

    public sealed class SummonRequestRecord
    {
        public string SummonId { get; }
        public EntityId SourceActorId { get; }
        public string SkillId { get; }
        public int DurationTurns { get; }

        public SummonRequestRecord(string summonId, EntityId sourceActorId, string skillId, int durationTurns)
        {
            SummonId = summonId ?? string.Empty;
            SourceActorId = sourceActorId;
            SkillId = skillId ?? string.Empty;
            DurationTurns = durationTurns;
        }
    }

    public sealed class SkillExecutionResult
    {
        public bool Success { get; set; }
        public string FailureReason { get; set; } = string.Empty;
        public int ChakraSpent { get; set; }
        public bool BrokeStealth { get; set; }
        public List<TargetSkillOutcome> Outcomes { get; } = new List<TargetSkillOutcome>();
        public List<TerrainMutationRecord> TerrainMutations { get; } = new List<TerrainMutationRecord>();
        public List<SummonRequestRecord> SummonRequests { get; } = new List<SummonRequestRecord>();

        public static SkillExecutionResult Fail(string reason)
        {
            return new SkillExecutionResult { Success = false, FailureReason = reason ?? "Unknown error" };
        }
    }

    /// <summary>
    /// 模块化技能效果执行管线：统一处理查克拉消耗、冷却、隐匿奇袭、替身拦截、伤害、治疗、护盾、状态、净化、击退与地形变更钩子。
    /// </summary>
    public static class SkillExecutionPipeline
    {
        public static SkillExecutionResult Execute(
            SkillExecutionRequest request,
            GlobalBalanceConfig balance,
            DeterministicRng rng)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            CombatActorState caster = request.Caster;
            SkillConfig skill = request.Skill;

            if (caster == null || skill == null)
            {
                return SkillExecutionResult.Fail("Caster or skill is null.");
            }

            if (!caster.IsAlive)
            {
                return SkillExecutionResult.Fail("Caster is defeated.");
            }

            if (caster.GetCooldown(skill.SkillId) > 0)
            {
                return SkillExecutionResult.Fail("Skill is on cooldown.");
            }

            int effectiveCost = caster.GetEffectiveChakraCost(skill, balance);
            if (caster.CurrentChakra < effectiveCost)
            {
                return SkillExecutionResult.Fail("Insufficient chakra.");
            }

            caster.CurrentChakra -= effectiveCost;
            if (skill.Cooldown > 0)
            {
                caster.SetCooldown(skill.SkillId, skill.Cooldown);
            }

            SkillExecutionResult result = new SkillExecutionResult
            {
                Success = true,
                ChakraSpent = effectiveCost
            };

            bool isOffensive = IsOffensiveSkill(skill);
            bool stealthAmbush = caster.HasStatus(StatusEffectType.Stealth) && isOffensive;
            DerivedCombatStats casterStats = caster.GetEffectiveStats(balance);

            IReadOnlyList<CombatActorState> targets = request.Targets ?? new CombatActorState[0];
            bool recordedTerrainMutations = false;
            bool recordedSummonRequests = false;

            for (int t = 0; t < targets.Count; t++)
            {
                CombatActorState target = targets[t];
                if (target == null)
                {
                    continue;
                }

                TargetSkillOutcome outcome = new TargetSkillOutcome { TargetId = target.ActorId };
                result.Outcomes.Add(outcome);

                if (isOffensive && target.HasStatus(StatusEffectType.Substitution))
                {
                    target.ConsumeStatus(StatusEffectType.Substitution);
                    outcome.WasSubstituted = true;
                    continue;
                }

                bool targetWasWet = target.HasStatus(StatusEffectType.Wet);
                bool tileOrTargetBurning = request.TargetTileIsBurning || target.HasStatus(StatusEffectType.Burn);
                bool hitAnyDamage = false;
                bool hasParalyzeEffectInSkill = false;

                DerivedCombatStats targetStats = target.GetEffectiveStats(balance);

                for (int e = 0; e < skill.Effects.Count; e++)
                {
                    SkillEffectConfig effect = skill.Effects[e];
                    double scaledMult = SkillLearningService.GetEffectiveSkillMultiplier(effect.PowerMultiplier, request.SkillLevel, balance);

                    switch (effect.Kind)
                    {
                        case SkillEffectKind.Damage:
                        {
                            int effAttack = effect.DamageCategory == DamageCategory.Physical
                                ? casterStats.PhysicalAttack
                                : casterStats.NinjutsuAttack;

                            int effDefense = effect.DamageCategory == DamageCategory.Physical
                                ? targetStats.PhysicalDefense
                                : (effect.DamageCategory == DamageCategory.TrueDamage ? 0 : targetStats.NinjutsuDefense);
                            if (effect.DamageCategory != DamageCategory.TrueDamage)
                            {
                                effDefense += Math.Max(0, request.TargetTerrainDefenseBonus);
                            }

                            ElementAffinityMatch elementMatch = ElementRules.EvaluateMatch(skill.Element, target.PrimaryElement);
                            double terrainMod = ElementRules.GetTerrainSynergyMultiplier(
                                skill.Element, request.TargetTerrain, targetWasWet, tileOrTargetBurning, balance)
                                * Math.Max(0.0, request.ExtraDamageModifier);
                            double statusMod = stealthAmbush ? balance.StealthAttackDamageBonus : 1.0;

                            DamageRequest dmgReq = new DamageRequest
                            {
                                Category = effect.DamageCategory,
                                EffectiveAttack = effAttack,
                                EffectiveDefense = effDefense,
                                SkillMultiplier = scaledMult,
                                ElementMatch = elementMatch,
                                TerrainModifier = terrainMod,
                                StatusModifier = statusMod,
                                AttackerAccuracy = casterStats.Accuracy,
                                DefenderEvasion = targetStats.Evasion + Math.Max(0.0, request.TargetTerrainEvasionBonus),
                                CritChance = casterStats.CritChance,
                                TargetShield = target.CurrentShield,
                                CanMiss = effect.DamageCategory != DamageCategory.TrueDamage,
                                CanCrit = effect.DamageCategory != DamageCategory.TrueDamage
                            };

                            DamageResult dmgRes = DamageCalculator.Compute(dmgReq, balance, rng);
                            if (!dmgRes.IsHit)
                            {
                                outcome.MissedAnyHit = true;
                                break;
                            }

                            hitAnyDamage = true;
                            if (dmgRes.IsCrit) outcome.AnyCrit = true;

                            target.CurrentShield = Math.Max(0, target.CurrentShield - dmgRes.ShieldAbsorbed);
                            target.CurrentHp = Math.Max(0, target.CurrentHp - dmgRes.FinalHpDamage);
                            outcome.TotalShieldAbsorbed += dmgRes.ShieldAbsorbed;
                            outcome.TotalHpDamage += dmgRes.FinalHpDamage;
                            break;
                        }

                        case SkillEffectKind.Heal:
                        {
                            if (!target.IsAlive) break;
                            int healAmt = Math.Max(1, RoundInt(casterStats.NinjutsuAttack * scaledMult));
                            int beforeHp = target.CurrentHp;
                            target.CurrentHp = Math.Min(target.BaseStats.MaxHp, target.CurrentHp + healAmt);
                            outcome.TotalHealed += (target.CurrentHp - beforeHp);
                            break;
                        }

                        case SkillEffectKind.Shield:
                        {
                            if (!target.IsAlive) break;
                            int shieldAmt = Math.Max(1, RoundInt(casterStats.NinjutsuAttack * scaledMult));
                            target.CurrentShield += shieldAmt;
                            outcome.ShieldGranted += shieldAmt;
                            break;
                        }

                        case SkillEffectKind.ApplyStatus:
                        {
                            if (!target.IsAlive) break;
                            if (isOffensive && !hitAnyDamage && HasDamageEffect(skill) && outcome.MissedAnyHit)
                            {
                                break;
                            }

                            double chance = effect.TriggerChance;
                            if (skill.Element == ChakraElement.Thunder &&
                                effect.StatusType == StatusEffectType.Paralyze)
                            {
                                hasParalyzeEffectInSkill = true;
                                if (targetWasWet)
                                {
                                    chance = Math.Min(1.0, chance + balance.WetThunderParalyzeBonus);
                                }
                            }

                            if (rng.Chance(chance))
                            {
                                target.ApplyOrRefreshStatus(effect.StatusType, effect.DurationTurns, effect.Magnitude, caster.ActorId);
                                outcome.AppliedStatuses.Add(effect.StatusType);
                            }
                            break;
                        }

                        case SkillEffectKind.DispelDebuffs:
                        {
                            outcome.DispelledDebuffCount += target.RemoveDebuffs();
                            break;
                        }

                        case SkillEffectKind.Knockback:
                        {
                            if (!outcome.MissedAnyHit)
                            {
                                outcome.KnockbackTiles += effect.Magnitude;
                            }
                            break;
                        }

                        case SkillEffectKind.ChangeTerrain:
                        {
                            if (!recordedTerrainMutations)
                            {
                                result.TerrainMutations.Add(new TerrainMutationRecord(effect.TargetTerrain, caster.ActorId, skill.SkillId));
                                recordedTerrainMutations = true;
                            }
                            break;
                        }

                        case SkillEffectKind.Summon:
                        {
                            if (!recordedSummonRequests)
                            {
                                result.SummonRequests.Add(new SummonRequestRecord(effect.SummonId, caster.ActorId, skill.SkillId, effect.DurationTurns));
                                recordedSummonRequests = true;
                            }
                            break;
                        }
                    }
                }

                // 潮湿目标受到未自带麻痹效果的霆属性伤害时，依然触发导电麻痹联动
                if (hitAnyDamage &&
                    target.IsAlive &&
                    skill.Element == ChakraElement.Thunder &&
                    targetWasWet &&
                    !hasParalyzeEffectInSkill &&
                    rng.Chance(balance.WetThunderParalyzeBonus))
                {
                    target.ApplyOrRefreshStatus(StatusEffectType.Paralyze, 1, 0, caster.ActorId);
                    outcome.AppliedStatuses.Add(StatusEffectType.Paralyze);
                }
            }

            // 对空地块施放地形改造或通灵召唤技能时同样记录请求
            if (targets.Count == 0)
            {
                for (int e = 0; e < skill.Effects.Count; e++)
                {
                    if (skill.Effects[e].Kind == SkillEffectKind.ChangeTerrain)
                    {
                        result.TerrainMutations.Add(new TerrainMutationRecord(skill.Effects[e].TargetTerrain, caster.ActorId, skill.SkillId));
                    }
                    else if (skill.Effects[e].Kind == SkillEffectKind.Summon && !recordedSummonRequests)
                    {
                        result.SummonRequests.Add(new SummonRequestRecord(skill.Effects[e].SummonId, caster.ActorId, skill.SkillId, skill.Effects[e].DurationTurns));
                        recordedSummonRequests = true;
                    }
                }
            }

            if (stealthAmbush)
            {
                caster.ConsumeStatus(StatusEffectType.Stealth);
                result.BrokeStealth = true;
            }

            return result;
        }

        private static bool IsOffensiveSkill(SkillConfig skill)
        {
            return skill.TargetRule == SkillTargetRule.Enemy || HasDamageEffect(skill);
        }

        private static bool HasDamageEffect(SkillConfig skill)
        {
            for (int i = 0; i < skill.Effects.Count; i++)
            {
                if (skill.Effects[i].Kind == SkillEffectKind.Damage)
                {
                    return true;
                }
            }

            return false;
        }

        private static int RoundInt(double value)
        {
            return (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }
    }
}
