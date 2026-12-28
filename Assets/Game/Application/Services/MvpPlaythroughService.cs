using System;
using System.Collections.Generic;
using System.Diagnostics;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Ports;
using Nindoryu.Application.Queries;
using Nindoryu.Core.Common;
using Nindoryu.Core.GameTime;
using Nindoryu.Domain.Battle;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Missions;

namespace Nindoryu.Application.Services
{
    /// <summary>
    /// M2 垂直切片全链路无头试玩验收报告。
    /// </summary>
    public sealed class MvpPlaythroughReport
    {
        public int Seed { get; set; }
        public int DaysSimulated { get; set; }
        public GameDate FinalDate { get; set; }
        public long ElapsedMs { get; set; }

        public int MissionsDispatched { get; set; }
        public int MissionsCompleted { get; set; }
        public int MissionsFailed { get; set; }
        public int ManualBattlesPlayed { get; set; }
        public int EventsResolved { get; set; }
        public int TrainingTasksQueued { get; set; }

        public double HeroStartPowerScore { get; set; }
        public double HeroEndPowerScore { get; set; }
        public PowerRank HeroStartRank { get; set; }
        public PowerRank HeroEndRank { get; set; }
        public int HeroStartAttrSum { get; set; }
        public int HeroEndAttrSum { get; set; }
        public int HeroBiographyCount { get; set; }
        public int HeroRelationshipCount { get; set; }

        public long ClanStartWealth { get; set; }
        public long ClanEndWealth { get; set; }
        public int ClanStartReputation { get; set; }
        public int ClanEndReputation { get; set; }

        public int WorldHistoryCount { get; set; }
        public int WorldRelationshipCount { get; set; }
        public int IntegrityErrorCount { get; set; }
        public bool MidRunSaveReloadMatched { get; set; }
        public string FinalStateHash { get; set; } = string.Empty;
    }

    /// <summary>
    /// M2 垂直切片自动化验收播放器：严格通过 GameSession.Queries、CommandDispatcher、战棋引擎与存档接口驱动完整游戏年。
    /// </summary>
    public sealed class MvpPlaythroughService
    {
        private static readonly TrainingType[] CoreTrainingCycle =
        {
            TrainingType.BodyConditioning,
            TrainingType.AgilityDrill,
            TrainingType.MentalFocus,
            TrainingType.SensoryTraining,
            TrainingType.ChakraRefining,
            TrainingType.ChakraControlPractice,
            TrainingType.CombatSparring
        };

        private const string TempMidpointSlotPrefix = "mvp_midpoint_";

        public MvpPlaythroughReport RunPlaythrough(
            IConfigProvider configProvider,
            ISaveStorage saveStorage,
            int seed,
            int years = 2,
            bool verifyMidSaveReload = true)
        {
            if (configProvider == null) throw new ArgumentNullException(nameof(configProvider));
            if (saveStorage == null) throw new ArgumentNullException(nameof(saveStorage));
            if (years < 1) throw new ArgumentOutOfRangeException(nameof(years), "Years must be >= 1.");

            Stopwatch sw = Stopwatch.StartNew();
            GameSession session = new GameSession(configProvider, saveStorage);
            session.StartNewWorld(seed);

            WorldSummaryDto startSummary = session.GetWorldSummary();
            EntityId heroId = startSummary.ControlledCharacterId;
            CharacterSheetDto startHero = session.Queries.GetCharacterSheet(heroId);
            if (startHero == null)
            {
                throw new InvalidOperationException("Controlled hero sheet not found: " + heroId);
            }

            EntityId clanId = startHero.ClanId;
            EntityId villageId = startHero.VillageId;
            ClanDashboardDto startClan = session.Queries.GetClanDashboard(clanId);
            if (startClan == null)
            {
                throw new InvalidOperationException("Hero clan dashboard not found: " + clanId);
            }

            int daysPerYear = session.BalanceConfig.DaysPerMonth * session.BalanceConfig.MonthsPerYear;
            if (daysPerYear <= 0) daysPerYear = 360;
            int totalDays = years * daysPerYear;
            int midpointDay = totalDays / 2;

            MvpPlaythroughReport report = new MvpPlaythroughReport
            {
                Seed = seed,
                DaysSimulated = totalDays,
                HeroStartPowerScore = startHero.PowerScore,
                HeroStartRank = startHero.PowerRank,
                HeroStartAttrSum = startHero.AttributeSum,
                ClanStartWealth = startClan.Wealth,
                ClanStartReputation = startClan.Reputation
            };

            HashSet<EntityId> dispatchedMissionIds = new HashSet<EntityId>();
            int combatDispatchToggle = 0;
            string tempSlotName = TempMidpointSlotPrefix + seed + "_" + years;

            try
            {
                for (int day = 1; day <= totalDays; day++)
                {
                    // 1) 处理待决策世界事件（优先选择选项 0，以触发商队遇袭 -> 流寇据点等后续事件链）
                    report.EventsResolved += ResolveAllPendingEvents(session);

                    // 2) 处理待手动指挥的任务战棋
                    report.ManualBattlesPlayed += SettleAllPendingBattles(session);

                    // 3) 为空闲且健康的族人安排修炼（尽量由空闲主控角色担任导师）
                    report.TrainingTasksQueued += QueueClanTraining(session, clanId, heroId, day);

                    // 4) 每 7 天检查任务板，派遣 2~3 人小队执行 D/C/B 级任务（手动/自动交替）
                    if (day == 1 || day % 7 == 0)
                    {
                        report.MissionsDispatched += TryDispatchClanMission(
                            session,
                            villageId,
                            clanId,
                            dispatchedMissionIds,
                            ref combatDispatchToggle);
                    }

                    // 5) 推进 1 游戏日
                    session.AdvanceDays(1);

                    // 6) 中途存档-重启-读档一致性校验
                    if (verifyMidSaveReload && day == midpointDay)
                    {
                        string beforeHash = session.GetWorldSummary().StateHash;
                        session.SaveToSlot(tempSlotName);

                        GameSession reloadedSession = new GameSession(configProvider, saveStorage);
                        reloadedSession.LoadFromSlot(tempSlotName);
                        string afterHash = reloadedSession.GetWorldSummary().StateHash;

                        report.MidRunSaveReloadMatched = string.Equals(beforeHash, afterHash, StringComparison.Ordinal);
                        session = reloadedSession;
                    }
                }

                // 结束前结算所有剩余待处理战斗与事件
                report.ManualBattlesPlayed += SettleAllPendingBattles(session);
                report.EventsResolved += ResolveAllPendingEvents(session);

                // 统计已派遣任务的最终状态
                IReadOnlyList<MissionBoardItemDto> boardHistory = session.Queries.GetVillageMissionBoard(villageId, includeHistorical: true);
                for (int i = 0; i < boardHistory.Count; i++)
                {
                    MissionBoardItemDto item = boardHistory[i];
                    if (!dispatchedMissionIds.Contains(item.MissionId)) continue;
                    if (item.Status == MissionStatus.Completed) report.MissionsCompleted++;
                    else if (item.Status == MissionStatus.Failed) report.MissionsFailed++;
                }

                WorldSummaryDto endSummary = session.GetWorldSummary();
                CharacterSheetDto endHero = session.Queries.GetCharacterSheet(heroId);
                ClanDashboardDto endClan = session.Queries.GetClanDashboard(clanId);

                report.FinalDate = endSummary.CurrentDate;
                report.FinalStateHash = endSummary.StateHash;
                report.WorldHistoryCount = endSummary.HistoryCount;

                report.HeroEndPowerScore = endHero.PowerScore;
                report.HeroEndRank = endHero.PowerRank;
                report.HeroEndAttrSum = endHero.AttributeSum;
                report.HeroBiographyCount = endHero.Biography.Count;
                report.HeroRelationshipCount = endHero.Relationships.Count;

                report.ClanEndWealth = endClan.Wealth;
                report.ClanEndReputation = endClan.Reputation;

                // 仅在验收结尾读取世界完整性指标与总关系数
                report.WorldRelationshipCount = session.ActiveWorld.Relationships.Count;
                report.IntegrityErrorCount = session.ActiveWorld.Index.ValidateIntegrity(session.ActiveWorld).Count;
            }
            finally
            {
                if (verifyMidSaveReload)
                {
                    saveStorage.DeleteSlot(tempSlotName);
                }

                sw.Stop();
                report.ElapsedMs = sw.ElapsedMilliseconds;
            }

            return report;
        }

        private static int ResolveAllPendingEvents(GameSession session)
        {
            int resolvedCount = 0;
            IReadOnlyList<PendingWorldEventDto> events = session.Queries.GetUnresolvedEvents();
            for (int i = 0; i < events.Count; i++)
            {
                PendingWorldEventDto ev = events[i];
                for (int o = 0; o < ev.Options.Count; o++)
                {
                    CommandResult result = session.ExecuteCommand(new ResolveWorldEventCommand(ev.EventId, ev.Options[o].OptionId));
                    if (result.Success)
                    {
                        resolvedCount++;
                        break;
                    }
                }
            }

            return resolvedCount;
        }

        private static int SettleAllPendingBattles(GameSession session)
        {
            int settledCount = 0;
            IReadOnlyList<MissionBoardItemDto> pendingBattles = session.Queries.GetPendingBattleMissions();
            for (int i = 0; i < pendingBattles.Count; i++)
            {
                MissionBoardItemDto mission = pendingBattles[i];
                BattleEngine battle = session.CreateBattleForPendingMission(mission.MissionId);
                BattleAiController.RunBattleToCompletion(battle);
                CommandResult result = session.ExecuteCommand(
                    new SettleManualMissionBattleCommand(mission.MissionId, battle, mission.AssignedClanId));
                if (result.Success)
                {
                    settledCount++;
                }
            }

            return settledCount;
        }

        private static int QueueClanTraining(GameSession session, EntityId clanId, EntityId heroId, int day)
        {
            ClanDashboardDto clan = session.Queries.GetClanDashboard(clanId);
            if (clan == null) return 0;

            bool heroAvailableAsMentor = false;
            for (int i = 0; i < clan.Members.Count; i++)
            {
                CharacterBriefDto m = clan.Members[i];
                if (m.Id == heroId && m.IsAlive && !m.IsOnMission && m.CanTrain)
                {
                    heroAvailableAsMentor = true;
                    break;
                }
            }

            int queued = 0;
            for (int i = 0; i < clan.Members.Count; i++)
            {
                CharacterBriefDto member = clan.Members[i];
                if (!member.IsAlive || member.IsOnMission || !member.CanTrain || member.Fatigue >= 55 || member.TrainingQueueCount > 0)
                {
                    continue;
                }

                TrainingType trainingType = CoreTrainingCycle[(day + i) % CoreTrainingCycle.Length];
                EntityId mentorId = (heroAvailableAsMentor && member.Id != heroId) ? heroId : EntityId.None;
                TrainingTask task = new TrainingTask(trainingType, 3, TrainingIntensity.Normal, mentorId);
                CommandResult result = session.ExecuteCommand(new EnqueueTrainingCommand(member.Id, task, clanId));
                if (result.Success)
                {
                    queued++;
                }
            }

            return queued;
        }

        private static int TryDispatchClanMission(
            GameSession session,
            EntityId villageId,
            EntityId clanId,
            HashSet<EntityId> dispatchedMissionIds,
            ref int combatDispatchToggle)
        {
            ClanDashboardDto clan = session.Queries.GetClanDashboard(clanId);
            if (clan == null) return 0;

            List<EntityId> availableSquad = new List<EntityId>();
            for (int i = 0; i < clan.Members.Count; i++)
            {
                CharacterBriefDto m = clan.Members[i];
                if (m.IsAlive && !m.IsOnMission && m.CanTrain && m.Fatigue < 55)
                {
                    availableSquad.Add(m.Id);
                    if (availableSquad.Count >= 3) break;
                }
            }

            if (availableSquad.Count < 2)
            {
                return 0;
            }

            IReadOnlyList<MissionBoardItemDto> board = session.Queries.GetVillageMissionBoard(villageId);
            for (int i = 0; i < board.Count; i++)
            {
                MissionBoardItemDto m = board[i];
                if (m.Status != MissionStatus.Available || m.Rank > MissionRank.B) continue;
                if (availableSquad.Count < m.MinSquadSize) continue;

                int takeCount = Math.Min(availableSquad.Count, m.MaxSquadSize);
                List<EntityId> squad = availableSquad.GetRange(0, takeCount);
                MissionResolutionMode mode = MissionResolutionMode.AutoResolve;
                if (m.RequiresBattle)
                {
                    mode = (combatDispatchToggle % 2 == 0)
                        ? MissionResolutionMode.ManualBattle
                        : MissionResolutionMode.AutoResolve;
                }

                CommandResult result = session.ExecuteCommand(new DispatchMissionCommand(m.MissionId, squad, mode, clanId));
                if (result.Success)
                {
                    dispatchedMissionIds.Add(m.MissionId);
                    if (m.RequiresBattle) combatDispatchToggle++;
                    return 1;
                }
            }

            return 0;
        }
    }
}
