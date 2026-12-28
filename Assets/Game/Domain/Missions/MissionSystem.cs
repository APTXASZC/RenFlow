using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Core.GameTime;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Battle;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.Relationships;
using Nindoryu.Domain.World;

namespace Nindoryu.Domain.Missions
{
    /// <summary>
    /// 任务全生命周期领域服务：动态任务板生成、小队派遣、同源 SRPG 战斗构建与统一战后结算（手动与自动完全同源）。
    /// </summary>
    public static class MissionSystem
    {
        private const uint NonCombatCheckSalt = 0x4D534E31u;
        private static readonly ChakraElement[] FiveElements = new ChakraElement[]
        {
            ChakraElement.Flame,
            ChakraElement.Gale,
            ChakraElement.Thunder,
            ChakraElement.Earth,
            ChakraElement.Tide
        };

        public static List<MissionRecord> GenerateVillageMissions(
            WorldState world,
            EntityId villageId,
            int targetAvailableCount,
            MissionCatalog catalog,
            DeterministicRng rng)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            List<MissionRecord> created = new List<MissionRecord>();
            if (!world.Villages.ContainsKey(villageId)) return created;

            int currentAvailable = 0;
            IReadOnlyList<EntityId> existing = world.Index.GetVillageMissions(villageId);
            for (int i = 0; i < existing.Count; i++)
            {
                if (world.Missions.TryGetValue(existing[i], out MissionRecord m) && m.Status == MissionStatus.Available)
                {
                    currentAvailable++;
                }
            }

            int need = targetAvailableCount - currentAvailable;
            if (need <= 0) return created;

            List<EntityId> regionIds = WorldState.SortedKeys(world.Regions);
            for (int i = 0; i < need; i++)
            {
                MissionTemplateConfig tpl = rng.Pick(catalog.AllTemplates);
                EntityId targetRegion = regionIds.Count > 0 ? rng.Pick(regionIds) : EntityId.None;

                // 轻微奖励波动（90% ~ 115%）
                int rewardFactor = rng.NextInt(90, 116);
                long wealthReward = Math.Max(10, (tpl.BaseWealthReward * rewardFactor) / 100);

                MissionRecord mission = new MissionRecord
                {
                    Id = world.IdGenerator.Next(EntityKind.Mission),
                    TemplateId = tpl.TemplateId,
                    Title = tpl.Title,
                    Type = tpl.Type,
                    Rank = tpl.Rank,
                    Status = MissionStatus.Available,
                    ResolutionMode = MissionResolutionMode.AutoResolve,
                    IssuerVillageId = villageId,
                    TargetRegionId = targetRegion,
                    AssignedClanId = EntityId.None,
                    PostedDay = world.CurrentDay,
                    ExpiryDay = world.CurrentDay + tpl.ExpiryDays,
                    RequiresBattle = tpl.RequiresBattle,
                    EnemyCount = tpl.EnemyCount,
                    EnemyBaseAttribute = tpl.EnemyBaseAttribute,
                    WealthReward = wealthReward,
                    ReputationReward = tpl.BaseReputationReward,
                    CombatExpReward = tpl.BaseCombatExpReward,
                    FatigueCost = tpl.FatigueCost,
                    BattleSeed = rng.NextInt(1, int.MaxValue)
                };

                world.Missions[mission.Id] = mission;
                world.Index.IndexMission(mission);
                created.Add(mission);
            }

            return created;
        }

        public static bool AssignSquad(
            WorldState world,
            EntityId missionId,
            IReadOnlyList<EntityId> squadIds,
            EntityId assignedClanId,
            MissionResolutionMode resolutionMode,
            MissionCatalog catalog,
            GlobalBalanceConfig balance,
            out string error)
        {
            error = string.Empty;
            if (world == null || catalog == null || balance == null)
            {
                error = "Invalid arguments.";
                return false;
            }

            if (!world.Missions.TryGetValue(missionId, out MissionRecord mission))
            {
                error = "Mission not found.";
                return false;
            }

            if (mission.Status != MissionStatus.Available)
            {
                error = "Mission is no longer available.";
                return false;
            }

            if (squadIds == null || squadIds.Count == 0)
            {
                error = "Squad cannot be empty.";
                return false;
            }

            MissionTemplateConfig tpl = catalog.GetRequired(mission.TemplateId);
            if (squadIds.Count < tpl.MinSquadSize || squadIds.Count > tpl.MaxSquadSize)
            {
                error = "Squad size must be between " + tpl.MinSquadSize + " and " + tpl.MaxSquadSize + ".";
                return false;
            }

            HashSet<EntityId> unique = new HashSet<EntityId>();
            List<EntityId> sortedSquad = new List<EntityId>(squadIds.Count);

            for (int i = 0; i < squadIds.Count; i++)
            {
                EntityId cid = squadIds[i];
                if (!unique.Add(cid))
                {
                    error = "Duplicate character in squad: " + cid;
                    return false;
                }

                if (!world.Characters.TryGetValue(cid, out CharacterRecord ch) || !ch.IsAlive)
                {
                    error = "Character is missing or defeated: " + cid;
                    return false;
                }

                if (assignedClanId.IsValid && ch.ClanId != assignedClanId)
                {
                    error = "Character " + cid + " does not belong to clan " + assignedClanId;
                    return false;
                }

                if (!ch.Condition.CanTrain(balance))
                {
                    error = "Character " + ch.Name + " is too severely injured to deploy.";
                    return false;
                }

                if (world.Index.IsCharacterOnMission(cid))
                {
                    error = "Character " + ch.Name + " is already deployed on another mission.";
                    return false;
                }

                sortedSquad.Add(cid);
            }

            sortedSquad.Sort();
            mission.AssignedClanId = assignedClanId;
            mission.AssignedCharacterIds = sortedSquad;
            mission.ResolutionMode = resolutionMode;
            mission.Status = MissionStatus.InProgress;
            mission.StartDay = world.CurrentDay;
            mission.RemainingDays = tpl.DurationDays;

            world.Index.OnMissionStatusChanged(mission);
            return true;
        }

        /// <summary>
        /// 构建任务对应的确定性 SRPG 战斗实例（手动指挥与自动推演 100% 共用此入口）。
        /// </summary>
        public static BattleEngine CreateMissionBattle(
            WorldState world,
            EntityId missionId,
            GlobalBalanceConfig balance,
            SkillCatalog skills,
            TerrainCatalog terrains,
            SummonCatalog summons = null)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (skills == null) throw new ArgumentNullException(nameof(skills));
            if (terrains == null) throw new ArgumentNullException(nameof(terrains));

            if (!world.Missions.TryGetValue(missionId, out MissionRecord mission))
                throw new KeyNotFoundException("Mission not found: " + missionId);
            if (!mission.RequiresBattle)
                throw new InvalidOperationException("Mission " + missionId + " does not require battle.");
            if (mission.Status != MissionStatus.InProgress && mission.Status != MissionStatus.PendingBattle)
                throw new InvalidOperationException("Mission " + missionId + " is not ready for battle (Status=" + mission.Status + ").");

            DeterministicRng rng = new DeterministicRng(mission.BattleSeed);
            BattleGrid grid = new BattleGrid(10, 10, terrains, TerrainType.Plain);

            // 以目标区域地形点缀战棋地图（保持出生列 x=1 与 x=8 畅通）
            TerrainType theme = TerrainType.Forest;
            if (mission.TargetRegionId.IsValid && world.Regions.TryGetValue(mission.TargetRegionId, out RegionRecord region))
            {
                if (terrains.GetRequired(region.Terrain).IsWalkable)
                {
                    theme = region.Terrain;
                }
            }

            for (int i = 0; i < 6; i++)
            {
                int x = rng.NextInt(3, 7);
                int y = rng.NextInt(0, 10);
                grid.SetTerrain(new GridCoord(x, y), theme, terrains);
            }

            List<BattleUnitPlacement> placements = new List<BattleUnitPlacement>();
            int[] ySlots = new int[] { 2, 4, 6, 8, 1, 7 };

            for (int i = 0; i < mission.AssignedCharacterIds.Count; i++)
            {
                CharacterRecord ch = world.Characters[mission.AssignedCharacterIds[i]];
                if (!ch.IsAlive) continue;

                GridCoord pos = new GridCoord(1, ySlots[i % ySlots.Length]);
                grid.SetObstacle(pos, false);
                placements.Add(new BattleUnitPlacement(ch, BattleTeam.Player, pos));
            }

            if (placements.Count == 0)
                throw new InvalidOperationException("No alive squad members available for mission battle.");

            int enemyCount = Math.Max(1, mission.EnemyCount);
            for (int e = 0; e < enemyCount; e++)
            {
                ChakraElement el = FiveElements[rng.NextInt(0, FiveElements.Length)];
                int baseAttr = mission.EnemyBaseAttribute;
                CharacterRecord enemy = new CharacterRecord
                {
                    Id = new EntityId(EntityKind.Character, 900000 + e + 1),
                    Name = "叛忍·" + el.ToDisplayName() + (e + 1),
                    IsAlive = true,
                    Attributes = new CoreAttributes(
                        Math.Max(5, baseAttr + rng.NextInt(-3, 5)),
                        Math.Max(5, baseAttr + rng.NextInt(-3, 5)),
                        Math.Max(5, baseAttr + rng.NextInt(-3, 5)),
                        Math.Max(5, baseAttr + rng.NextInt(-3, 5)),
                        Math.Max(5, baseAttr + rng.NextInt(-3, 5)),
                        Math.Max(5, baseAttr + rng.NextInt(-3, 5))),
                    ChakraAffinities = new ChakraAffinities(el, 50, 40, 40, 40, 40)
                };

                if (skills.TryGet("sk_basic_strike", out SkillConfig basic))
                    SkillLearningService.LearnSkill(enemy, basic, ignorePrerequisites: true);

                if (mission.Rank >= MissionRank.C)
                {
                    IReadOnlyList<SkillConfig> elemSkills = skills.GetByElement(el);
                    for (int s = 0; s < elemSkills.Count; s++)
                    {
                        if (elemSkills[s].Rank <= SkillRank.C)
                        {
                            SkillLearningService.LearnSkill(enemy, elemSkills[s], ignorePrerequisites: true);
                            break;
                        }
                    }
                }

                GridCoord ePos = new GridCoord(8, ySlots[e % ySlots.Length]);
                grid.SetObstacle(ePos, false);
                placements.Add(new BattleUnitPlacement(enemy, BattleTeam.Enemy, ePos));
            }

            return new BattleEngine(grid, placements, mission.BattleSeed ^ 0x1F2E3D4C, balance, skills, terrains, summons);
        }

        public static void SettleMissionBattleOutcome(
            WorldState world,
            EntityId missionId,
            BattleEngine completedBattle,
            GlobalBalanceConfig balance,
            IEventBus eventBus)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (completedBattle == null) throw new ArgumentNullException(nameof(completedBattle));
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (completedBattle.Outcome == BattleOutcome.InProgress)
                throw new InvalidOperationException("Cannot settle a battle that is still in progress.");

            MissionRecord mission = world.Missions[missionId];
            bool victory = completedBattle.Outcome == BattleOutcome.PlayerVictory;

            for (int i = 0; i < mission.AssignedCharacterIds.Count; i++)
            {
                EntityId cid = mission.AssignedCharacterIds[i];
                if (!world.Characters.TryGetValue(cid, out CharacterRecord ch)) continue;

                ch.Condition.Fatigue = Math.Min(balance.FatigueMax, ch.Condition.Fatigue + mission.FatigueCost);
                int expGain = victory ? mission.CombatExpReward : (mission.CombatExpReward * 4) / 10;
                ch.CombatExperience += expGain;

                BattleUnit bUnit = completedBattle.GetUnit(cid);
                if (bUnit != null)
                {
                    if (!bUnit.IsAlive)
                    {
                        ch.Condition.InjurySeverity = Math.Min(100, ch.Condition.InjurySeverity + 45);
                    }
                    else
                    {
                        double hpRatio = (double)bUnit.Actor.CurrentHp / Math.Max(1, bUnit.Actor.BaseStats.MaxHp);
                        if (hpRatio < 0.85)
                        {
                            int inj = (int)Math.Round((1.0 - hpRatio) * 45.0, MidpointRounding.AwayFromZero);
                            ch.Condition.InjurySeverity = Math.Min(100, ch.Condition.InjurySeverity + Math.Max(1, inj));
                        }
                    }
                }
            }

            long wealthDistributed = 0;
            if (victory)
            {
                mission.Status = MissionStatus.Completed;
                wealthDistributed = DistributeRewards(world, mission, balance);
                mission.OutcomeSummary = "任务成功（历时 " + completedBattle.CurrentRound + " 回合），获赏 " + wealthDistributed + " 两。";
                world.AddHistory("MissionCompleted", "小队圆满完成[" + mission.Rank + "]级任务：" + mission.Title, mission.Id, mission.AssignedClanId);
            }
            else
            {
                mission.Status = MissionStatus.Failed;
                ApplyFailurePenalty(world, mission);
                mission.OutcomeSummary = "任务失败（战斗结果：" + completedBattle.Outcome + "）。";
                world.AddHistory("MissionFailed", "[" + mission.Rank + "]级任务受挫：" + mission.Title, mission.Id, mission.AssignedClanId);
            }

            world.Index.OnMissionStatusChanged(mission);
            RecordSquadMissionBondsAndBiography(world, mission, victory, eventBus);
            eventBus?.Publish(new MissionSettledEvent(world.CurrentDay, mission.Id, mission.Status, wealthDistributed));
        }

        public static void ProcessDailyMissions(
            WorldState world,
            GameDate date,
            GlobalBalanceConfig balance,
            MissionCatalog missions,
            SkillCatalog skills,
            TerrainCatalog terrains,
            IEventBus eventBus)
        {
            List<EntityId> missionIds = WorldState.SortedKeys(world.Missions);
            for (int i = 0; i < missionIds.Count; i++)
            {
                MissionRecord mission = world.Missions[missionIds[i]];

                if (mission.Status == MissionStatus.Available)
                {
                    if (date.TotalDays >= mission.ExpiryDay)
                    {
                        mission.Status = MissionStatus.Expired;
                        world.Index.OnMissionStatusChanged(mission);
                    }
                    continue;
                }

                if (mission.Status != MissionStatus.InProgress)
                {
                    continue;
                }

                mission.RemainingDays--;
                if (mission.RemainingDays > 0)
                {
                    continue;
                }

                mission.RemainingDays = 0;

                if (!mission.RequiresBattle)
                {
                    ResolveNonCombatMission(world, mission, date, balance, eventBus);
                    continue;
                }

                if (mission.ResolutionMode == MissionResolutionMode.ManualBattle)
                {
                    mission.Status = MissionStatus.PendingBattle;
                    eventBus?.Publish(new MissionBattlePendingEvent(date.TotalDays, mission.Id));
                }
                else
                {
                    BattleEngine battle = CreateMissionBattle(world, mission.Id, balance, skills, terrains);
                    BattleAiController.RunBattleToCompletion(battle);
                    SettleMissionBattleOutcome(world, mission.Id, battle, balance, eventBus);
                }
            }
        }

        private static void ResolveNonCombatMission(
            WorldState world,
            MissionRecord mission,
            GameDate date,
            GlobalBalanceConfig balance,
            IEventBus eventBus)
        {
            double squadScoreSum = 0.0;
            int aliveCount = 0;
            for (int i = 0; i < mission.AssignedCharacterIds.Count; i++)
            {
                if (!world.Characters.TryGetValue(mission.AssignedCharacterIds[i], out CharacterRecord ch) || !ch.IsAlive) continue;
                squadScoreSum += (ch.Attributes.Perception + ch.Attributes.Agility + ch.Attributes.Mind) / 3.0;
                ch.Condition.Fatigue = Math.Min(balance.FatigueMax, ch.Condition.Fatigue + mission.FatigueCost);
                aliveCount++;
            }

            double avgScore = aliveCount > 0 ? squadScoreSum / aliveCount : 0.0;
            double threshold = GetRankDifficultyThreshold(mission.Rank);
            double successChance = 0.55 + ((avgScore - threshold) * 0.025);
            if (successChance < 0.15) successChance = 0.15;
            if (successChance > 0.98) successChance = 0.98;

            DeterministicRng rng = DeterministicRng.DeriveSubStream(world.Seed, mission.Id, date.TotalDays, NonCombatCheckSalt);
            bool success = rng.Chance(successChance);

            long wealthDistributed = 0;
            if (success)
            {
                mission.Status = MissionStatus.Completed;
                for (int i = 0; i < mission.AssignedCharacterIds.Count; i++)
                {
                    if (world.Characters.TryGetValue(mission.AssignedCharacterIds[i], out CharacterRecord ch))
                    {
                        ch.CombatExperience += mission.CombatExpReward;
                    }
                }
                wealthDistributed = DistributeRewards(world, mission, balance);
                mission.OutcomeSummary = "顺利完成[" + mission.Rank + "]级非战斗任务，获赏 " + wealthDistributed + " 两。";
                world.AddHistory("MissionCompleted", "小队完成[" + mission.Rank + "]级任务：" + mission.Title, mission.Id, mission.AssignedClanId);
            }
            else
            {
                mission.Status = MissionStatus.Failed;
                ApplyFailurePenalty(world, mission);
                mission.OutcomeSummary = "非战斗任务执行受阻，未能达成目标。";
                world.AddHistory("MissionFailed", "[" + mission.Rank + "]级任务失败：" + mission.Title, mission.Id, mission.AssignedClanId);
            }

            world.Index.OnMissionStatusChanged(mission);
            RecordSquadMissionBondsAndBiography(world, mission, success, eventBus);
            eventBus?.Publish(new MissionSettledEvent(date.TotalDays, mission.Id, mission.Status, wealthDistributed));
        }

        private static void RecordSquadMissionBondsAndBiography(
            WorldState world,
            MissionRecord mission,
            bool victory,
            IEventBus eventBus)
        {
            string resultLabel = victory ? "完成" : "受挫于";
            for (int i = 0; i < mission.AssignedCharacterIds.Count; i++)
            {
                if (world.Characters.TryGetValue(mission.AssignedCharacterIds[i], out CharacterRecord ch))
                {
                    ch.AddBiography(world.CurrentDay, "Mission", resultLabel + "[" + mission.Rank + "]级任务「" + mission.Title + "」", mission.Id);
                }
            }

            int affinityDelta = victory ? 6 : 3;
            for (int i = 0; i < mission.AssignedCharacterIds.Count; i++)
            {
                for (int j = i + 1; j < mission.AssignedCharacterIds.Count; j++)
                {
                    RelationshipSystem.ModifyAffinity(
                        world,
                        mission.AssignedCharacterIds[i],
                        mission.AssignedCharacterIds[j],
                        affinityDelta,
                        world.CurrentDay,
                        "同队执行任务「" + mission.Title + "」",
                        eventBus);
                }
            }
        }

        private static long DistributeRewards(WorldState world, MissionRecord mission, GlobalBalanceConfig balance)
        {
            long total = mission.WealthReward;
            long remaining = total;

            if (mission.AssignedClanId.IsValid && world.Clans.TryGetValue(mission.AssignedClanId, out ClanRecord clan))
            {
                long clanShare = (long)Math.Round(total * balance.ClanMissionRewardShare, MidpointRounding.AwayFromZero);
                clan.Wealth += clanShare;
                clan.Reputation += mission.ReputationReward;
                remaining -= clanShare;
            }

            int count = mission.AssignedCharacterIds.Count;
            if (count > 0 && remaining > 0)
            {
                long each = remaining / count;
                long remainder = remaining - (each * count);
                for (int i = 0; i < count; i++)
                {
                    if (world.Characters.TryGetValue(mission.AssignedCharacterIds[i], out CharacterRecord ch))
                    {
                        ch.Wealth += each + (i == 0 ? remainder : 0);
                    }
                }
            }

            return total;
        }

        private static void ApplyFailurePenalty(WorldState world, MissionRecord mission)
        {
            if (mission.AssignedClanId.IsValid && world.Clans.TryGetValue(mission.AssignedClanId, out ClanRecord clan))
            {
                clan.Reputation = Math.Max(0, clan.Reputation - (mission.ReputationReward / 3));
            }
        }

        private static double GetRankDifficultyThreshold(MissionRank rank)
        {
            switch (rank)
            {
                case MissionRank.D: return 12.0;
                case MissionRank.C: return 20.0;
                case MissionRank.B: return 30.0;
                case MissionRank.A: return 42.0;
                case MissionRank.S: return 55.0;
                default: return 20.0;
            }
        }
    }
}
