using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Core.GameTime;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.Relationships;
using Nindoryu.Domain.World;

namespace Nindoryu.Domain.Characters
{
    public enum NpcActionKind
    {
        Rest = 0,
        Train = 1,
        TakeMission = 2,
        Socialize = 3
    }

    public sealed class NpcDecisionResult
    {
        public NpcActionKind Action { get; set; }
        public double Score { get; set; }
        public TrainingType ChosenTraining { get; set; } = TrainingType.BodyConditioning;
        public TrainingIntensity ChosenIntensity { get; set; } = TrainingIntensity.Normal;
        public EntityId TargetMissionId { get; set; } = EntityId.None;
        public EntityId SocialPartnerId { get; set; } = EntityId.None;
    }

    /// <summary>
    /// 基于性格倾向轴与特质标签的 NPC 效用评分决策引擎（U(a) = Σ w_i * score_i(a)）。
    /// </summary>
    public static class NpcUtilityAi
    {
        public static NpcDecisionResult EvaluateDecision(
            WorldState world,
            CharacterRecord npc,
            GameDate date,
            GlobalBalanceConfig balance,
            MissionCatalog missions,
            DeterministicRng subRng)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (npc == null) throw new ArgumentNullException(nameof(npc));
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (subRng == null) throw new ArgumentNullException(nameof(subRng));

            PersonalityProfile p = npc.Personality ?? new PersonalityProfile();
            bool isCautious = p.HasTrait(PersonalityTrait.Cautious);
            bool isBrave = p.HasTrait(PersonalityTrait.Brave);
            bool isAmbitious = p.HasTrait(PersonalityTrait.Ambitious);
            bool isCompetitive = p.HasTrait(PersonalityTrait.Competitive);
            bool isGentle = p.HasTrait(PersonalityTrait.Gentle);

            // 1) 休养效用
            double restScore = 0.0;
            if (!npc.Condition.CanTrain(balance))
            {
                restScore = 1000.0;
            }
            else
            {
                if (npc.Condition.Fatigue > 35)
                {
                    restScore += (npc.Condition.Fatigue - 35) * (isCautious ? 2.2 : 1.5);
                }
                if (npc.Condition.InjurySeverity > 0)
                {
                    restScore += npc.Condition.InjurySeverity * (isCautious ? 2.0 : 1.2);
                }
                restScore += (100 - p.Bravery) * 0.15;
            }

            // 2) 修炼效用
            int ageYears = date.CalculateAgeYears(npc.BirthDay);
            LifeStage stage = LifeStageRules.ResolveStage(ageYears);
            double stageMult = LifeStageRules.GetLearningMultiplier(stage, balance);
            double trainScore = 38.0 + (p.Ambition * 0.35) + (stageMult * 15.0)
                + (isAmbitious ? 12.0 : 0.0) + (isCompetitive ? 10.0 : 0.0)
                - (npc.Condition.Fatigue * 0.45);

            TrainingType chosenTraining = (TrainingType)subRng.NextInt(1, 7);
            TrainingIntensity chosenIntensity = (isBrave || isCompetitive) && npc.Condition.Fatigue < 30
                ? TrainingIntensity.Intense
                : (isCautious && npc.Condition.Fatigue > 40 ? TrainingIntensity.Light : TrainingIntensity.Normal);

            // 3) 自主接取任务效用（仅限空闲、健康、单人可接且非主控角色）
            double missionScore = double.NegativeInfinity;
            EntityId bestMissionId = EntityId.None;

            if (missions != null &&
                npc.Id != world.PlayerProfile.ControlledCharacterId &&
                npc.Condition.CanTrain(balance) &&
                npc.Condition.Fatigue < balance.FatigueWarningThreshold &&
                !world.Index.IsCharacterOnMission(npc.Id) &&
                npc.VillageId.IsValid)
            {
                IReadOnlyList<EntityId> villageMissions = world.Index.GetVillageMissions(npc.VillageId);
                for (int i = 0; i < villageMissions.Count; i++)
                {
                    if (!world.Missions.TryGetValue(villageMissions[i], out MissionRecord m)) continue;
                    if (m.Status != MissionStatus.Available) continue;
                    if (!missions.TryGet(m.TemplateId, out MissionTemplateConfig tpl)) continue;
                    if (tpl.MinSquadSize > 1) continue;

                    double rewardValue = Math.Min(60.0, m.WealthReward / 10.0) + (m.ReputationReward * 1.5);
                    double riskPenalty = ((int)m.Rank + 1) * (isCautious ? 22.0 : (isBrave ? 5.0 : 12.0));
                    double score = 20.0 + rewardValue + (p.Bravery * 0.45) + (p.Ambition * 0.25) - riskPenalty;
                    if (isBrave) score += 20.0;
                    if (isCautious) score -= 18.0;

                    if (score > missionScore || (Math.Abs(score - missionScore) < 1e-9 && (!bestMissionId.IsValid || m.Id < bestMissionId)))
                    {
                        missionScore = score;
                        bestMissionId = m.Id;
                    }
                }
            }

            // 4) 社交互动效用
            double socialScore = double.NegativeInfinity;
            EntityId partnerId = EntityId.None;
            if (npc.ClanId.IsValid)
            {
                IReadOnlyList<EntityId> clanMembers = world.Index.GetClanMembers(npc.ClanId);
                List<EntityId> eligible = new List<EntityId>();
                for (int i = 0; i < clanMembers.Count; i++)
                {
                    EntityId mid = clanMembers[i];
                    if (mid == npc.Id) continue;
                    if (world.Characters.TryGetValue(mid, out CharacterRecord other) && other.IsAlive)
                    {
                        eligible.Add(mid);
                    }
                }

                if (eligible.Count > 0)
                {
                    partnerId = subRng.Pick(eligible);
                    socialScore = 15.0 + (p.Sociability * 0.42) + (isGentle ? 14.0 : 0.0) + subRng.NextInt(0, 12);
                }
            }

            // 选择最高效用行为（确定性优先级打破平局）
            NpcDecisionResult best = new NpcDecisionResult { Action = NpcActionKind.Rest, Score = restScore };

            if (trainScore > best.Score)
            {
                best = new NpcDecisionResult
                {
                    Action = NpcActionKind.Train,
                    Score = trainScore,
                    ChosenTraining = chosenTraining,
                    ChosenIntensity = chosenIntensity
                };
            }

            if (bestMissionId.IsValid && missionScore > best.Score)
            {
                best = new NpcDecisionResult
                {
                    Action = NpcActionKind.TakeMission,
                    Score = missionScore,
                    TargetMissionId = bestMissionId
                };
            }

            if (partnerId.IsValid && socialScore > best.Score)
            {
                best = new NpcDecisionResult
                {
                    Action = NpcActionKind.Socialize,
                    Score = socialScore,
                    SocialPartnerId = partnerId
                };
            }

            return best;
        }

        public static void ExecuteDecision(
            WorldState world,
            CharacterRecord npc,
            NpcDecisionResult decision,
            GameDate date,
            GlobalBalanceConfig balance,
            MissionCatalog missions,
            DeterministicRng subRng,
            IEventBus eventBus = null)
        {
            if (decision == null || npc == null || !npc.IsAlive) return;

            switch (decision.Action)
            {
                case NpcActionKind.Train:
                    if (npc.TrainingQueue.Count == 0)
                    {
                        npc.TrainingQueue.Add(new TrainingTask(decision.ChosenTraining, 12, decision.ChosenIntensity));
                    }
                    break;

                case NpcActionKind.TakeMission:
                    if (decision.TargetMissionId.IsValid && missions != null)
                    {
                        MissionSystem.AssignSquad(
                            world,
                            decision.TargetMissionId,
                            new[] { npc.Id },
                            npc.ClanId,
                            MissionResolutionMode.AutoResolve,
                            missions,
                            balance,
                            out _);
                    }
                    break;

                case NpcActionKind.Socialize:
                    if (decision.SocialPartnerId.IsValid && world.Characters.TryGetValue(decision.SocialPartnerId, out CharacterRecord partner))
                    {
                        int delta = npc.Personality.HasTrait(PersonalityTrait.Gentle)
                            ? subRng.NextInt(6, 14)
                            : (npc.Personality.HasTrait(PersonalityTrait.Vengeful) ? subRng.NextInt(-8, 8) : subRng.NextInt(2, 10));
                        RelationshipSystem.ModifyAffinity(world, npc.Id, partner.Id, delta, date.TotalDays, "日常切磋与交流", eventBus);
                    }
                    break;

                case NpcActionKind.Rest:
                default:
                    break;
            }
        }
    }
}
