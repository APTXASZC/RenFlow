using System;
using System.Collections.Generic;
using System.Diagnostics;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Ports;
using Nindoryu.Application.Queries;
using Nindoryu.Core.Common;
using Nindoryu.Core.GameTime;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Clans;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.Villages;
using Nindoryu.Domain.World;

namespace Nindoryu.Application.Services
{
    /// <summary>
    /// M3 多年传代与多视角治理综合验收报告。
    /// </summary>
    public sealed class DynastyPlaythroughReport
    {
        public int Seed { get; set; }
        public int YearsSimulated { get; set; }
        public int DaysSimulated { get; set; }
        public GameDate FinalDate { get; set; }
        public long ElapsedMs { get; set; }

        public EntityId InitialHeroId { get; set; }
        public EntityId FinalHeroId { get; set; }
        public int GenerationsReached { get; set; }
        public int OffspringBorn { get; set; }
        public int DeathsRecorded { get; set; }
        public int CouncilMeetingsHeld { get; set; }
        public int VillageUpgradesCompleted { get; set; }
        public int DelegatedActionsExecuted { get; set; }
        public int VillageLedgerMonthsRecorded { get; set; }

        public long ClanEndWealth { get; set; }
        public long VillageEndTreasury { get; set; }
        public int IntegrityErrorCount { get; set; }
        public bool MidRunSaveReloadMatched { get; set; }
        public string FinalStateHash { get; set; } = string.Empty;
    }

    /// <summary>
    /// M3 多年传代自动化验收播放器：联动血统婚育、长老会政治、忍村五部门、多视角切换与 NPC 委任托管。
    /// </summary>
    public sealed class DynastyPlaythroughService
    {
        private const string TempMidpointSlotPrefix = "dynasty_midpoint_";

        public DynastyPlaythroughReport RunDynastyPlaythrough(
            IConfigProvider configProvider,
            ISaveStorage saveStorage,
            int seed,
            int years = 5,
            bool verifyMidSaveReload = true)
        {
            if (configProvider == null) throw new ArgumentNullException(nameof(configProvider));
            if (saveStorage == null) throw new ArgumentNullException(nameof(saveStorage));
            if (years < 1) throw new ArgumentOutOfRangeException(nameof(years), "Years must be >= 1.");

            Stopwatch sw = Stopwatch.StartNew();
            GameSession session = new GameSession(configProvider, saveStorage);
            session.StartNewWorld(seed);

            int delegatedActions = 0;
            int offspringBorn = 0;
            int deathsRecorded = 0;
            int councilMeetings = 0;
            int villageUpgrades = 0;

            Action<GameSession> bindCounters = s =>
            {
                s.EventBus.Subscribe<DelegatedActionExecutedEvent>(_ => delegatedActions++);
                s.EventBus.Subscribe<CharacterBornEvent>(_ => offspringBorn++);
                s.EventBus.Subscribe<CharacterDiedEvent>(_ => deathsRecorded++);
                s.EventBus.Subscribe<ClanCouncilConvenedEvent>(_ => councilMeetings++);
                s.EventBus.Subscribe<VillageDepartmentUpgradedEvent>(_ => villageUpgrades++);
            };
            bindCounters(session);

            WorldSummaryDto startSummary = session.GetWorldSummary();
            EntityId initialHeroId = startSummary.ControlledCharacterId;
            CharacterSheetDto heroSheet = session.Queries.GetCharacterSheet(initialHeroId);
            EntityId clanId = heroSheet.ClanId;
            EntityId villageId = heroSheet.VillageId;

            // 赋予忍村全权以演示四视角无缝切换与忍村治理
            session.ActiveWorld.PlayerProfile.GrantPermission(villageId, PermissionScope.VillageFull);

            // 1) 为主角安排联姻以开启传代
            ClanDashboardDto startClan = session.Queries.GetClanDashboard(clanId);
            List<EntityId> allClans = WorldState.SortedKeys(session.ActiveWorld.Clans);
            EntityId otherClanId = allClans.Count > 1 ? allClans[1] : clanId;
            ClanDashboardDto otherClan = session.Queries.GetClanDashboard(otherClanId);
            for (int i = 0; i < otherClan.Members.Count; i++)
            {
                CharacterBriefDto cand = otherClan.Members[i];
                if (cand.Id == initialHeroId || cand.AgeYears < session.BalanceConfig.MinMarriageAge) continue;
                CommandResult marryRes = session.ExecuteCommand(new ArrangeMarriageCommand(initialHeroId, cand.Id, clanId, clanId));
                if (marryRes.Success) break;
            }

            // 2) 召集一次长老会议发放津贴
            session.ExecuteCommand(new ConveneClanCouncilCommand(clanId, initialHeroId, ClanCouncilProposalType.DistributeStipend));

            // 3) 切换视角至忍村，升级科研部并委任 NPC 托管忍族与经济部
            session.ExecuteCommand(new SwitchViewModeCommand(PlayerViewMode.Village, villageId));
            session.ExecuteCommand(new UpgradeVillageDepartmentCommand(villageId, VillageDepartmentType.Research));
            session.ExecuteCommand(new SwitchViewModeCommand(PlayerViewMode.WorldObserver, session.ActiveWorld.WorldId));

            EntityId clanStewardId = PickStewardCandidate(startClan, initialHeroId);
            if (clanStewardId.IsValid)
            {
                session.ExecuteCommand(new DelegatePermissionCommand(clanId, PermissionScope.ClanManagement, clanStewardId));
            }
            EntityId econRegentId = PickVillageRegentCandidate(session, villageId, initialHeroId, clanStewardId);
            if (econRegentId.IsValid)
            {
                session.ExecuteCommand(new DelegatePermissionCommand(villageId, PermissionScope.VillageEconomy, econRegentId));
            }

            int daysPerYear = session.BalanceConfig.DaysPerMonth * session.BalanceConfig.MonthsPerYear;
            if (daysPerYear <= 0) daysPerYear = 360;
            int totalDays = years * daysPerYear;
            int midpointDay = totalDays / 2;
            string tempSlotName = TempMidpointSlotPrefix + seed + "_" + years;
            bool midReloadMatched = !verifyMidSaveReload;
            bool switchedHero = false;

            try
            {
                for (int day = 1; day <= totalDays; day++)
                {
                    session.AdvanceDays(1);

                    if (day == 360)
                    {
                        // 收回代理并切回忍族视角再重新切至个人视角
                        if (clanStewardId.IsValid)
                        {
                            session.ExecuteCommand(new ReclaimDelegatedPermissionCommand(clanId, PermissionScope.ClanManagement, "年度述职收回"));
                        }
                        if (econRegentId.IsValid)
                        {
                            session.ExecuteCommand(new ReclaimDelegatedPermissionCommand(villageId, PermissionScope.VillageEconomy, "年度述职收回"));
                        }
                        session.ExecuteCommand(new SwitchViewModeCommand(PlayerViewMode.Clan, clanId));
                    }

                    if (!switchedHero && day == 720)
                    {
                        // 主动将主控角色切换至本族继承人（体验传代视角转换）
                        ClanDashboardDto midClan = session.Queries.GetClanDashboard(clanId);
                        EntityId curHeroId = session.GetWorldSummary().ControlledCharacterId;
                        if (midClan.HeirCharacterId.IsValid && midClan.HeirCharacterId != curHeroId)
                        {
                            CommandResult swRes = session.ExecuteCommand(new SwitchControlledCharacterCommand(curHeroId, midClan.HeirCharacterId));
                            if (swRes.Success)
                            {
                                switchedHero = true;
                                session.ExecuteCommand(new SwitchViewModeCommand(PlayerViewMode.Personal, midClan.HeirCharacterId));
                            }
                        }
                    }

                    if (verifyMidSaveReload && day == midpointDay)
                    {
                        string beforeHash = session.GetWorldSummary().StateHash;
                        session.SaveToSlot(tempSlotName);

                        GameSession reloaded = new GameSession(configProvider, saveStorage);
                        reloaded.LoadFromSlot(tempSlotName);
                        bindCounters(reloaded);
                        string afterHash = reloaded.GetWorldSummary().StateHash;

                        midReloadMatched = string.Equals(beforeHash, afterHash, StringComparison.Ordinal);
                        session = reloaded;
                    }
                }

                WorldSummaryDto endSummary = session.GetWorldSummary();
                ClanDashboardDto endClan = session.Queries.GetClanDashboard(clanId);
                ClanBloodlineArchiveDto archive = session.Queries.GetClanBloodlineArchive(clanId);
                VillageDashboardDto endVillage = session.Queries.GetVillageDashboard(villageId, maxLedgerMonths: 24);

                return new DynastyPlaythroughReport
                {
                    Seed = seed,
                    YearsSimulated = years,
                    DaysSimulated = totalDays,
                    FinalDate = endSummary.CurrentDate,
                    ElapsedMs = sw.ElapsedMilliseconds,
                    InitialHeroId = initialHeroId,
                    FinalHeroId = endSummary.ControlledCharacterId,
                    GenerationsReached = archive != null ? archive.MaxGeneration : 1,
                    OffspringBorn = offspringBorn,
                    DeathsRecorded = deathsRecorded,
                    CouncilMeetingsHeld = councilMeetings,
                    VillageUpgradesCompleted = villageUpgrades,
                    DelegatedActionsExecuted = delegatedActions,
                    VillageLedgerMonthsRecorded = endVillage != null ? endVillage.RecentLedger.Count : 0,
                    ClanEndWealth = endClan != null ? endClan.Wealth : 0L,
                    VillageEndTreasury = endVillage != null ? endVillage.Treasury : 0L,
                    IntegrityErrorCount = session.ActiveWorld.Index.ValidateIntegrity(session.ActiveWorld).Count,
                    MidRunSaveReloadMatched = midReloadMatched,
                    FinalStateHash = endSummary.StateHash
                };
            }
            finally
            {
                if (verifyMidSaveReload)
                {
                    saveStorage.DeleteSlot(tempSlotName);
                }
                sw.Stop();
            }
        }

        private static EntityId PickStewardCandidate(ClanDashboardDto clan, EntityId excludeId)
        {
            for (int i = 0; i < clan.Members.Count; i++)
            {
                CharacterBriefDto m = clan.Members[i];
                if (m.IsAlive && m.Id != excludeId && m.AgeYears >= 18) return m.Id;
            }
            return EntityId.None;
        }

        private static EntityId PickVillageRegentCandidate(GameSession session, EntityId villageId, EntityId excludeA, EntityId excludeB)
        {
            IReadOnlyList<EntityId> residents = session.ActiveWorld.Index.GetVillageResidents(villageId);
            for (int i = 0; i < residents.Count; i++)
            {
                EntityId id = residents[i];
                if (id == excludeA || id == excludeB) continue;
                CharacterRecord ch = session.ActiveWorld.Characters[id];
                if (ch.IsAlive && session.ActiveWorld.CurrentDate.CalculateAgeYears(ch.BirthDay) >= 18) return id;
            }
            return EntityId.None;
        }
    }
}
