using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Queries;
using Nindoryu.Application.Services;
using Nindoryu.Core.Common;
using Nindoryu.Core.GameTime;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.Villages;
using Nindoryu.Domain.World;
using Nindoryu.Infrastructure.Config;
using Nindoryu.Infrastructure.Persistence;

namespace Nindoryu.TestSpecs
{
    /// <summary>
    /// M3-04 纯 C# 自动化测试套件：覆盖四视角无缝切换、NPC 委任托管与性格差异、主控角色切换及 5 游戏年传代验收。
    /// </summary>
    public sealed class M3MultiViewDelegationTests
    {
        private readonly string _configDirectory;

        public M3MultiViewDelegationTests(string configDirectory)
        {
            _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));
        }

        public IReadOnlyList<TestCaseResult> RunAll()
        {
            List<KeyValuePair<string, Action>> cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(nameof(MultiView_SeamlessSwitching_BetweenPersonalClanVillageAndObserver_EnforcesPermissions), MultiView_SeamlessSwitching_BetweenPersonalClanVillageAndObserver_EnforcesPermissions),
                new KeyValuePair<string, Action>(nameof(Delegation_AssignAndReclaim_EnforcesOwnership_AndAutoReclaimsOnDelegateDeath), Delegation_AssignAndReclaim_EnforcesOwnership_AndAutoReclaimsOnDelegateDeath),
                new KeyValuePair<string, Action>(nameof(NpcDelegate_ClanSteward_AutonomouslyTrainsDispatchesAndSkimsWhenSelfish), NpcDelegate_ClanSteward_AutonomouslyTrainsDispatchesAndSkimsWhenSelfish),
                new KeyValuePair<string, Action>(nameof(NpcDelegate_VillageRegent_AutonomouslyAdjustsTaxFillsVacantHeadsAndUpgrades), NpcDelegate_VillageRegent_AutonomouslyAdjustsTaxFillsVacantHeadsAndUpgrades),
                new KeyValuePair<string, Action>(nameof(SwitchControlledCharacter_TransfersPersonalControlToHeir_AndUpdatesPlayerDashboardDto), SwitchControlledCharacter_TransfersPersonalControlToHeir_AndUpdatesPlayerDashboardDto),
                new KeyValuePair<string, Action>(nameof(M3DynastyPlaythrough_FiveYears_ExercisesBloodlinePoliticsVillageDelegationAndExactReloadHash), M3DynastyPlaythrough_FiveYears_ExercisesBloodlinePoliticsVillageDelegationAndExactReloadHash)
            };

            List<TestCaseResult> results = new List<TestCaseResult>(cases.Count);
            for (int i = 0; i < cases.Count; i++)
            {
                Stopwatch sw = Stopwatch.StartNew();
                try
                {
                    cases[i].Value();
                    sw.Stop();
                    results.Add(new TestCaseResult(cases[i].Key, true, sw.ElapsedMilliseconds, string.Empty));
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    results.Add(new TestCaseResult(cases[i].Key, false, sw.ElapsedMilliseconds, ex.ToString()));
                }
            }

            return results;
        }

        public void MultiView_SeamlessSwitching_BetweenPersonalClanVillageAndObserver_EnforcesPermissions()
        {
            string tempSaves = CreateTempDir("m3_04_views");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261601);
                EntityId heroId = world.PlayerProfile.ControlledCharacterId;
                EntityId clanId = world.Characters[heroId].ClanId;
                EntityId villageId = world.Characters[heroId].VillageId;

                PlayerDashboardDto initialDash = session.Queries.GetPlayerDashboard();
                TestAssert.IsTrue(initialDash.CanAccessPersonalView && initialDash.CanAccessClanView);
                TestAssert.IsFalse(initialDash.CanAccessVillageView);

                // 未授权忍村视角被拒绝
                TestAssert.IsFalse(session.ExecuteCommand(new SwitchViewModeCommand(PlayerViewMode.Village, villageId)).Success);

                // 观察者视角无条件可达
                TestAssert.IsTrue(session.ExecuteCommand(new SwitchViewModeCommand(PlayerViewMode.WorldObserver, world.WorldId)).Success);
                TestAssert.AreEqual(PlayerViewMode.WorldObserver, session.Queries.GetPlayerDashboard().CurrentViewMode);

                // 个人视角
                TestAssert.IsTrue(session.ExecuteCommand(new SwitchViewModeCommand(PlayerViewMode.Personal, heroId)).Success);
                TestAssert.AreEqual(PlayerViewMode.Personal, session.Queries.GetPlayerDashboard().CurrentViewMode);

                // 授予忍村全权后无缝切换
                world.PlayerProfile.GrantPermission(villageId, PermissionScope.VillageFull);
                TestAssert.IsTrue(session.Queries.GetPlayerDashboard().CanAccessVillageView);
                TestAssert.IsTrue(session.ExecuteCommand(new SwitchViewModeCommand(PlayerViewMode.Village, villageId)).Success);
                TestAssert.AreEqual(PlayerViewMode.Village, world.PlayerProfile.CurrentViewMode);
                TestAssert.IsTrue(session.ExecuteCommand(new SwitchViewModeCommand(PlayerViewMode.Clan, clanId)).Success);
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void Delegation_AssignAndReclaim_EnforcesOwnership_AndAutoReclaimsOnDelegateDeath()
        {
            string tempSaves = CreateTempDir("m3_04_delegate");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261602);
                EntityId heroId = world.PlayerProfile.ControlledCharacterId;
                EntityId clanId = world.Characters[heroId].ClanId;
                EntityId otherClanId = WorldState.SortedKeys(world.Clans)[1];
                EntityId stewardId = world.Index.GetClanMembers(clanId)[1];
                EntityId outsiderId = world.Index.GetClanMembers(otherClanId)[1];

                // 不能委任个人控制权或委任给外族人/自己
                TestAssert.IsFalse(session.ExecuteCommand(new DelegatePermissionCommand(heroId, PermissionScope.PersonalControl, stewardId)).Success);
                TestAssert.IsFalse(session.ExecuteCommand(new DelegatePermissionCommand(clanId, PermissionScope.ClanManagement, outsiderId)).Success);
                TestAssert.IsFalse(session.ExecuteCommand(new DelegatePermissionCommand(clanId, PermissionScope.ClanManagement, heroId)).Success);

                // 合法委任
                TestAssert.IsTrue(session.ExecuteCommand(new DelegatePermissionCommand(clanId, PermissionScope.ClanManagement, stewardId)).Success);
                TestAssert.AreEqual(1, session.Queries.GetPlayerDashboard().ActiveDelegationCount);

                // 主动收回
                TestAssert.IsTrue(session.ExecuteCommand(new ReclaimDelegatedPermissionCommand(clanId, PermissionScope.ClanManagement, "测试收回")).Success);
                TestAssert.AreEqual(0, session.Queries.GetPlayerDashboard().ActiveDelegationCount);

                // 再次委任后受托人辞世 -> 自动回收
                TestAssert.IsTrue(session.ExecuteCommand(new DelegatePermissionCommand(clanId, PermissionScope.ClanManagement, stewardId)).Success);
                LineageSystem.KillCharacter(world, stewardId, "遇袭身亡", session.BalanceConfig, session.EventBus);
                TestAssert.AreEqual(0, session.Queries.GetPlayerDashboard().ActiveDelegationCount,
                    "Delegation must auto-reclaim when delegate dies.");
                TestAssert.AreEqual(0, world.Index.ValidateIntegrity(world).Count);
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void NpcDelegate_ClanSteward_AutonomouslyTrainsDispatchesAndSkimsWhenSelfish()
        {
            string tempSaves = CreateTempDir("m3_04_steward");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261603);
                EntityId heroId = world.PlayerProfile.ControlledCharacterId;
                EntityId clanId = world.Characters[heroId].ClanId;
                ClanRecord clan = world.Clans[clanId];
                IReadOnlyList<EntityId> members = world.Index.GetClanMembers(clanId);
                CharacterRecord steward = world.Characters[members[1]];

                // 设置自私且低忠诚管家 + 低家族稳定度
                steward.Personality.AddTrait(PersonalityTrait.Selfish);
                steward.ClanLoyalty = 35;
                long stewardWealthBefore = steward.Wealth;
                clan.Wealth = 2000;
                clan.Stability = 45;

                // 确保玩家主控队列为空且验证管家不会覆盖玩家队列
                world.Characters[heroId].TrainingQueue.Clear();
                for (int i = 2; i < members.Count; i++)
                {
                    world.Characters[members[i]].TrainingQueue.Clear();
                    world.Characters[members[i]].Condition.Fatigue = 0;
                    world.Characters[members[i]].Condition.InjurySeverity = 0;
                }

                int delegatedCount = 0;
                bool sawSkim = false;
                session.EventBus.Subscribe<DelegatedActionExecutedEvent>(ev =>
                {
                    delegatedCount++;
                    if (ev.ActionSummary.Contains("克扣")) sawSkim = true;
                });

                TestAssert.IsTrue(session.ExecuteCommand(new DelegatePermissionCommand(clanId, PermissionScope.ClanManagement, steward.Id)).Success);
                long totalWealthBefore = SumClanAndMemberWealth(world, clanId);

                DelegationSystem.ProcessMonthlyDelegatedGovernance(world, world.CurrentDate, session.BalanceConfig, session.MissionCatalog, session.EventBus);

                TestAssert.IsTrue(delegatedCount >= 2, "Steward should execute autonomous governance actions.");
                TestAssert.IsTrue(sawSkim, "Selfish low-loyalty steward should skim clan funds.");
                TestAssert.IsTrue(steward.Wealth > stewardWealthBefore);
                TestAssert.AreEqual(totalWealthBefore, SumClanAndMemberWealth(world, clanId), "Delegated skimming and stipend must conserve total wealth.");
                TestAssert.AreEqual(0, world.Characters[heroId].TrainingQueue.Count, "Steward must not override player protagonist training queue.");
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void NpcDelegate_VillageRegent_AutonomouslyAdjustsTaxFillsVacantHeadsAndUpgrades()
        {
            string tempSaves = CreateTempDir("m3_04_regent");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261604);
                EntityId heroId = world.PlayerProfile.ControlledCharacterId;
                EntityId villageId = world.Characters[heroId].VillageId;
                VillageRecord village = world.Villages[villageId];
                EntityId regentId = world.Index.GetVillageResidents(villageId)[1];

                world.PlayerProfile.GrantPermission(villageId, PermissionScope.VillageFull);
                TestAssert.IsTrue(session.ExecuteCommand(new DelegatePermissionCommand(villageId, PermissionScope.VillageFull, regentId)).Success);

                // 清空科研部部长并给予充裕村库，验证自动补任部长与升级设施
                village.GetDepartment(VillageDepartmentType.Research).HeadCharacterId = EntityId.None;
                village.Treasury = 25000;
                int taxBefore = village.TaxRatePermille;
                world.Characters[regentId].Personality.AddTrait(PersonalityTrait.Gentle);

                DelegationSystem.ProcessMonthlyDelegatedGovernance(world, world.CurrentDate, session.BalanceConfig, session.MissionCatalog, session.EventBus);

                TestAssert.IsTrue(village.GetDepartment(VillageDepartmentType.Research).HeadCharacterId.IsValid,
                    "Admin regent should refill vacant department head.");
                TestAssert.IsTrue(village.GetDepartment(VillageDepartmentType.Economy).Level >= 2 ||
                                  village.GetDepartment(VillageDepartmentType.Research).Level >= 2,
                    "Affluent village regent should upgrade departments.");
                TestAssert.IsTrue(village.TaxRatePermille <= taxBefore, "Gentle regent should lower tax when treasury is overflowing.");
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void SwitchControlledCharacter_TransfersPersonalControlToHeir_AndUpdatesPlayerDashboardDto()
        {
            string tempSaves = CreateTempDir("m3_04_switch_hero");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261605);
                EntityId prevHeroId = world.PlayerProfile.ControlledCharacterId;
                EntityId clanId = world.Characters[prevHeroId].ClanId;
                EntityId heirId = world.Clans[clanId].HeirCharacterId;

                // 不能切换至外族无关角色
                EntityId otherClanId = WorldState.SortedKeys(world.Clans)[1];
                EntityId outsiderId = world.Index.GetClanMembers(otherClanId)[1];
                TestAssert.IsFalse(session.ExecuteCommand(new SwitchControlledCharacterCommand(prevHeroId, outsiderId)).Success);

                // 切换至个人视角后再切换主控角色至本族继承人
                TestAssert.IsTrue(session.ExecuteCommand(new SwitchViewModeCommand(PlayerViewMode.Personal, prevHeroId)).Success);
                TestAssert.IsTrue(session.ExecuteCommand(new SwitchControlledCharacterCommand(prevHeroId, heirId)).Success);

                PlayerDashboardDto dash = session.Queries.GetPlayerDashboard();
                TestAssert.AreEqual(heirId, dash.ControlledCharacterId);
                TestAssert.AreEqual(heirId, dash.SelectedEntityId);
                TestAssert.IsTrue(world.PlayerProfile.HasPermission(heirId, PermissionScope.PersonalControl));
                TestAssert.IsFalse(world.PlayerProfile.HasPermission(prevHeroId, PermissionScope.PersonalControl));
                TestAssert.IsTrue(dash.CanAccessClanView, "Clan management permission must remain after voluntary hero switch.");
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void M3DynastyPlaythrough_FiveYears_ExercisesBloodlinePoliticsVillageDelegationAndExactReloadHash()
        {
            string tempSaves = CreateTempDir("m3_04_dynasty_5yr");
            try
            {
                DynastyPlaythroughService service = new DynastyPlaythroughService();
                DynastyPlaythroughReport report = service.RunDynastyPlaythrough(
                    new JsonConfigProvider(_configDirectory),
                    new FileSaveStorage(tempSaves),
                    seed: 20261228,
                    years: 5,
                    verifyMidSaveReload: true);

                TestAssert.AreEqual(1800, report.DaysSimulated);
                TestAssert.AreEqual(0, report.IntegrityErrorCount, "5-year dynasty run must have zero integrity errors.");
                TestAssert.IsTrue(report.MidRunSaveReloadMatched, "Midpoint save/reload hash must match 100%.");
                TestAssert.IsTrue(report.CouncilMeetingsHeld >= 1, "Should convene elder council.");
                TestAssert.IsTrue(report.VillageUpgradesCompleted >= 1, "Should upgrade village department.");
                TestAssert.IsTrue(report.DelegatedActionsExecuted >= 1, "NPC delegates should execute governance actions.");
                TestAssert.AreEqual(24, report.VillageLedgerMonthsRecorded, "Ledger should cap and retain latest 24 monthly entries.");
                TestAssert.AreNotEqual(report.InitialHeroId, report.FinalHeroId, "Should voluntarily switch hero to heir during dynasty run.");
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        private static long SumClanAndMemberWealth(WorldState world, EntityId clanId)
        {
            long sum = world.Clans[clanId].Wealth;
            IReadOnlyList<EntityId> members = world.Index.GetClanMembers(clanId);
            for (int i = 0; i < members.Count; i++)
            {
                sum += world.Characters[members[i]].Wealth;
            }
            return sum;
        }

        private GameSession CreateSession(string saveDir)
        {
            return new GameSession(new JsonConfigProvider(_configDirectory), new FileSaveStorage(saveDir));
        }

        private static string CreateTempDir(string prefix)
        {
            string dir = Path.Combine(Path.GetTempPath(), "NindoryuTests", prefix + "_" + DateTime.UtcNow.Ticks);
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static void DeleteDirQuietly(string dir)
        {
            if (Directory.Exists(dir))
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }
    }
}
