using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Coordinators;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Battle;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.World;
using Nindoryu.Infrastructure.Config;
using Nindoryu.Infrastructure.Persistence;

namespace Nindoryu.TestSpecs
{
    /// <summary>
    /// M2-02 纯 C# 自动化测试套件：覆盖 D~S 任务目录、任务板生成/过期/刷新、权限与忙碌锁、同源自动/手动战斗结算及存档确定性。
    /// </summary>
    public sealed class M2MissionSystemTests
    {
        private readonly string _configDirectory;

        public M2MissionSystemTests(string configDirectory)
        {
            _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));
        }

        public IReadOnlyList<TestCaseResult> RunAll()
        {
            List<KeyValuePair<string, Action>> cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(nameof(MissionCatalog_LoadsAndValidatesAllTemplates_DThroughS), MissionCatalog_LoadsAndValidatesAllTemplates_DThroughS),
                new KeyValuePair<string, Action>(nameof(MissionBoard_GeneratesOnWorldStart_ExpiresAndRefreshesDeterministically), MissionBoard_GeneratesOnWorldStart_ExpiresAndRefreshesDeterministically),
                new KeyValuePair<string, Action>(nameof(DispatchMissionCommand_EnforcesPermissions_BusyLock_AndInjuryChecks), DispatchMissionCommand_EnforcesPermissions_BusyLock_AndInjuryChecks),
                new KeyValuePair<string, Action>(nameof(MissionAutoResolve_CoSourcedBattle_SettlesRewardsFatigueAndInjuries), MissionAutoResolve_CoSourcedBattle_SettlesRewardsFatigueAndInjuries),
                new KeyValuePair<string, Action>(nameof(MissionManualBattle_PendingBattlePauses_AndSettlesIdenticallyToAutoResolve), MissionManualBattle_PendingBattlePauses_AndSettlesIdenticallyToAutoResolve),
                new KeyValuePair<string, Action>(nameof(MissionSystem_InProgressSaveLoadRoundtrip_MatchesContinuousHash), MissionSystem_InProgressSaveLoadRoundtrip_MatchesContinuousHash)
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

        public void MissionCatalog_LoadsAndValidatesAllTemplates_DThroughS()
        {
            MissionCatalog catalog = new JsonConfigProvider(_configDirectory).LoadMissionCatalog();
            TestAssert.IsTrue(catalog.AllTemplates.Count >= 8, "Expected at least 8 mission templates.");

            bool[] seenRanks = new bool[5];
            for (int i = 0; i < catalog.AllTemplates.Count; i++)
            {
                seenRanks[(int)catalog.AllTemplates[i].Rank] = true;
            }
            for (int r = 0; r < seenRanks.Length; r++)
            {
                TestAssert.IsTrue(seenRanks[r], "Missing template for mission rank " + (MissionRank)r);
            }

            TestAssert.IsTrue(catalog.TryGet("msn_d_forest_bandits", out MissionTemplateConfig bandits));
            TestAssert.IsTrue(bandits.RequiresBattle);
            TestAssert.AreEqual(MissionRank.D, bandits.Rank);
        }

        public void MissionBoard_GeneratesOnWorldStart_ExpiresAndRefreshesDeterministically()
        {
            string tempSaves = CreateTempDir("m2_02_board");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20260801);

                int expectedTotal = world.Villages.Count * session.BalanceConfig.MissionBoardTargetPerVillage;
                TestAssert.AreEqual(expectedTotal, world.Missions.Count);

                // 推进 65 天 -> 全部初始任务过期并在月末刷新补充
                session.AdvanceDays(65);
                int expiredCount = 0;
                int availableCount = 0;
                foreach (MissionRecord m in world.Missions.Values)
                {
                    if (m.Status == MissionStatus.Expired) expiredCount++;
                    else if (m.Status == MissionStatus.Available) availableCount++;
                }

                TestAssert.IsTrue(expiredCount > 0, "Stale missions must expire.");
                TestAssert.IsTrue(availableCount > 0, "Monthly refresh must replenish available missions.");
            }
            finally
            {
                CleanupDir(tempSaves);
            }
        }

        public void DispatchMissionCommand_EnforcesPermissions_BusyLock_AndInjuryChecks()
        {
            string tempSaves = CreateTempDir("m2_02_cmd");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20260802);

                List<EntityId> clanIds = WorldState.SortedKeys(world.Clans);
                EntityId ownClanId = clanIds[0];
                EntityId otherClanId = clanIds[1];
                IReadOnlyList<EntityId> ownMembers = world.Index.GetClanMembers(ownClanId);
                EntityId otherMemberId = world.Index.GetClanMembers(otherClanId)[0];

                List<EntityId> missionIds = WorldState.SortedKeys(world.Missions);
                EntityId missionA = missionIds[0];
                EntityId missionB = missionIds[1];

                // 强制设定 missionA 与 missionB 的小队规模范围兼容测试
                MissionRecord recA = world.Missions[missionA];
                MissionRecord recB = world.Missions[missionB];
                recA.TemplateId = "msn_d_forest_bandits";
                recB.TemplateId = "msn_d_village_patrol";

                // 1) 越权使用其他忍族身份派遣 -> PERMISSION_DENIED
                CommandResult deniedClan = session.ExecuteCommand(
                    new DispatchMissionCommand(missionA, new[] { otherMemberId }, MissionResolutionMode.AutoResolve, otherClanId));
                TestAssert.IsFalse(deniedClan.Success);
                TestAssert.AreEqual("PERMISSION_DENIED", deniedClan.ErrorCode);

                // 2) 个人视角尝试带队友 -> PERSONAL_SOLO_ONLY
                CommandResult soloDenied = session.ExecuteCommand(
                    new DispatchMissionCommand(missionA, new[] { ownMembers[0], ownMembers[1] }, MissionResolutionMode.AutoResolve));
                TestAssert.IsFalse(soloDenied.Success);
                TestAssert.AreEqual("PERSONAL_SOLO_ONLY", soloDenied.ErrorCode);

                // 3) 重伤队员不得出战
                world.Characters[ownMembers[2]].Condition.InjurySeverity = session.BalanceConfig.InjuryDisableThreshold + 10;
                CommandResult injuredDenied = session.ExecuteCommand(
                    new DispatchMissionCommand(missionA, new[] { ownMembers[2] }, MissionResolutionMode.AutoResolve, ownClanId));
                TestAssert.IsFalse(injuredDenied.Success);
                TestAssert.AreEqual("MISSION_DISPATCH_REJECTED", injuredDenied.ErrorCode);

                // 4) 正常派遣本族小队 -> 成功并上锁忙碌状态
                CommandResult okDispatch = session.ExecuteCommand(
                    new DispatchMissionCommand(missionA, new[] { ownMembers[0], ownMembers[1] }, MissionResolutionMode.AutoResolve, ownClanId));
                TestAssert.IsTrue(okDispatch.Success, okDispatch.Message);
                TestAssert.AreEqual(MissionStatus.InProgress, recA.Status);
                TestAssert.IsTrue(world.Index.IsCharacterOnMission(ownMembers[0]));
                TestAssert.IsTrue(world.Index.IsCharacterOnMission(ownMembers[1]));

                // 5) 重复派遣正在执行任务的成员 -> 被忙碌锁拦截
                CommandResult busyDenied = session.ExecuteCommand(
                    new DispatchMissionCommand(missionB, new[] { ownMembers[0] }, MissionResolutionMode.AutoResolve, ownClanId));
                TestAssert.IsFalse(busyDenied.Success);
                TestAssert.AreEqual("MISSION_DISPATCH_REJECTED", busyDenied.ErrorCode);
            }
            finally
            {
                CleanupDir(tempSaves);
            }
        }

        public void MissionAutoResolve_CoSourcedBattle_SettlesRewardsFatigueAndInjuries()
        {
            string tempSaves = CreateTempDir("m2_02_auto");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20260803);

                EntityId ownClanId = WorldState.SortedKeys(world.Clans)[0];
                IReadOnlyList<EntityId> members = world.Index.GetClanMembers(ownClanId);
                List<EntityId> squad = new List<EntityId> { members[0], members[1], members[2] };

                // 构造必胜 D 级战斗任务
                MissionRecord m = world.Missions[WorldState.SortedKeys(world.Missions)[0]];
                m.TemplateId = "msn_d_forest_bandits";
                m.Title = "清剿林盗";
                m.Rank = MissionRank.D;
                m.RequiresBattle = true;
                m.EnemyCount = 2;
                m.EnemyBaseAttribute = 12;
                m.WealthReward = 200;
                m.ReputationReward = 5;
                m.CombatExpReward = 30;
                m.FatigueCost = 18;
                m.Status = MissionStatus.Available;
                m.ExpiryDay = 30;

                long clanWealthBefore = world.Clans[ownClanId].Wealth;
                int clanRepBefore = world.Clans[ownClanId].Reputation;
                long memberWealthSumBefore = SumWealth(world, squad);
                int memberExpBefore = world.Characters[squad[0]].CombatExperience;

                int settledEvents = 0;
                session.EventBus.Subscribe<MissionSettledEvent>(ev =>
                {
                    if (ev.MissionId == m.Id) settledEvents++;
                });

                CommandResult ok = session.ExecuteCommand(
                    new DispatchMissionCommand(m.Id, squad, MissionResolutionMode.AutoResolve, ownClanId));
                TestAssert.IsTrue(ok.Success, ok.Message);

                // 推进 3 天 -> 自动构建并推演 SRPG 战斗 -> 统一结算并解锁小队
                session.AdvanceDays(3);

                TestAssert.AreEqual(1, settledEvents);
                TestAssert.AreEqual(MissionStatus.Completed, m.Status);
                TestAssert.IsFalse(world.Index.IsCharacterOnMission(squad[0]), "Mission completion must release character busy lock.");
                TestAssert.IsTrue(world.Characters[squad[0]].CombatExperience > memberExpBefore);
                TestAssert.IsTrue(world.Characters[squad[0]].Condition.Fatigue >= m.FatigueCost);

                // 精确赏金守恒验证（家族分成 + 队员分成 == 总赏金）
                long clanGain = world.Clans[ownClanId].Wealth - clanWealthBefore;
                long membersGain = SumWealth(world, squad) - memberWealthSumBefore;
                TestAssert.AreEqual(m.WealthReward, clanGain + membersGain, "Total reward gold must be conserved exactly.");
                TestAssert.AreEqual(clanRepBefore + m.ReputationReward, world.Clans[ownClanId].Reputation);
            }
            finally
            {
                CleanupDir(tempSaves);
            }
        }

        public void MissionManualBattle_PendingBattlePauses_AndSettlesIdenticallyToAutoResolve()
        {
            string tempSaves = CreateTempDir("m2_02_manual");
            try
            {
                const int seed = 20260804;

                // 会话 A：AutoResolve
                GameSession sAuto = CreateSession(tempSaves);
                WorldState wAuto = sAuto.StartNewWorld(seed);
                SetupGuaranteedCombatMission(wAuto, out EntityId missionId, out EntityId clanId, out List<EntityId> squad);
                sAuto.ExecuteCommand(new DispatchMissionCommand(missionId, squad, MissionResolutionMode.AutoResolve, clanId));
                sAuto.AdvanceDays(3);

                // 会话 B：ManualBattle -> 第 3 天停在 PendingBattle -> 取出同源战斗运行完 -> 提交结算命令
                GameSession sManual = CreateSession(tempSaves);
                WorldState wManual = sManual.StartNewWorld(seed);
                SetupGuaranteedCombatMission(wManual, out EntityId manualMissionId, out EntityId manualClanId, out List<EntityId> manualSquad);

                int pendingEvents = 0;
                sManual.EventBus.Subscribe<MissionBattlePendingEvent>(ev =>
                {
                    if (ev.MissionId == manualMissionId) pendingEvents++;
                });

                sManual.ExecuteCommand(new DispatchMissionCommand(manualMissionId, manualSquad, MissionResolutionMode.ManualBattle, manualClanId));
                sManual.AdvanceDays(3);

                TestAssert.AreEqual(1, pendingEvents);
                TestAssert.AreEqual(MissionStatus.PendingBattle, wManual.Missions[manualMissionId].Status);
                TestAssert.IsTrue(wManual.Index.IsCharacterOnMission(manualSquad[0]));

                BattleEngine manualBattle = sManual.CreateBattleForPendingMission(manualMissionId);
                BattleAiController.RunBattleToCompletion(manualBattle);

                CommandResult settleRes = sManual.ExecuteCommand(
                    new SettleManualMissionBattleCommand(manualMissionId, manualBattle, manualClanId));
                TestAssert.IsTrue(settleRes.Success, settleRes.Message);
                TestAssert.AreEqual(MissionStatus.Completed, wManual.Missions[manualMissionId].Status);
                TestAssert.IsFalse(wManual.Index.IsCharacterOnMission(manualSquad[0]));

                // 验证同源战斗在相同指令下产出的家族与队员最终赏金、经验与伤势 100% 一致
                TestAssert.AreEqual(wAuto.Clans[clanId].Wealth, wManual.Clans[manualClanId].Wealth);
                TestAssert.AreEqual(wAuto.Characters[squad[0]].CombatExperience, wManual.Characters[manualSquad[0]].CombatExperience);
                TestAssert.AreEqual(wAuto.Characters[squad[0]].Condition.InjurySeverity, wManual.Characters[manualSquad[0]].Condition.InjurySeverity);
            }
            finally
            {
                CleanupDir(tempSaves);
            }
        }

        public void MissionSystem_InProgressSaveLoadRoundtrip_MatchesContinuousHash()
        {
            string tempSaves = CreateTempDir("m2_02_save");
            try
            {
                const int seed = 20260805;

                // 连续运行 10 天
                GameSession sCont = CreateSession(tempSaves);
                WorldState wCont = sCont.StartNewWorld(seed);
                SetupGuaranteedCombatMission(wCont, out EntityId mCont, out EntityId cCont, out List<EntityId> sqCont);
                sCont.ExecuteCommand(new DispatchMissionCommand(mCont, sqCont, MissionResolutionMode.AutoResolve, cCont));
                sCont.AdvanceDays(10);
                string contHash = sCont.GetWorldSummary().StateHash;

                // 分段：第 2 天（任务进行中）存档 -> 新会话读档 -> 再跑 8 天
                GameSession sA = CreateSession(tempSaves);
                WorldState wA = sA.StartNewWorld(seed);
                SetupGuaranteedCombatMission(wA, out EntityId mA, out EntityId cA, out List<EntityId> sqA);
                sA.ExecuteCommand(new DispatchMissionCommand(mA, sqA, MissionResolutionMode.AutoResolve, cA));
                sA.AdvanceDays(2);
                TestAssert.AreEqual(MissionStatus.InProgress, wA.Missions[mA].Status);
                sA.SaveToSlot("m2_02_mid_mission");

                GameSession sB = CreateSession(tempSaves);
                sB.LoadFromSlot("m2_02_mid_mission");
                TestAssert.IsTrue(sB.ActiveWorld.Index.IsCharacterOnMission(sqA[0]), "WorldIndex must restore active mission lock on load.");
                sB.AdvanceDays(8);
                string resumedHash = sB.GetWorldSummary().StateHash;

                TestAssert.AreEqual(contHash, resumedHash, "In-progress mission save/load must match continuous run 100%.");
            }
            finally
            {
                CleanupDir(tempSaves);
            }
        }

        private static void SetupGuaranteedCombatMission(
            WorldState world, out EntityId missionId, out EntityId clanId, out List<EntityId> squad)
        {
            clanId = WorldState.SortedKeys(world.Clans)[0];
            IReadOnlyList<EntityId> members = world.Index.GetClanMembers(clanId);
            squad = new List<EntityId> { members[0], members[1], members[2] };

            missionId = WorldState.SortedKeys(world.Missions)[0];
            MissionRecord m = world.Missions[missionId];
            m.TemplateId = "msn_d_forest_bandits";
            m.Title = "清剿林盗";
            m.Rank = MissionRank.D;
            m.RequiresBattle = true;
            m.EnemyCount = 2;
            m.EnemyBaseAttribute = 12;
            m.WealthReward = 200;
            m.ReputationReward = 5;
            m.CombatExpReward = 30;
            m.FatigueCost = 18;
            m.Status = MissionStatus.Available;
            m.ExpiryDay = 30;
        }

        private static long SumWealth(WorldState world, List<EntityId> ids)
        {
            long sum = 0;
            for (int i = 0; i < ids.Count; i++) sum += world.Characters[ids[i]].Wealth;
            return sum;
        }

        private GameSession CreateSession(string savesDir)
        {
            return new GameSession(new JsonConfigProvider(_configDirectory), new FileSaveStorage(savesDir));
        }

        private static string CreateTempDir(string prefix)
        {
            string path = Path.Combine(Path.GetTempPath(), "nindoryu_" + prefix + "_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }

        private static void CleanupDir(string path)
        {
            if (Directory.Exists(path))
            {
                try { Directory.Delete(path, true); } catch { }
            }
        }
    }
}
