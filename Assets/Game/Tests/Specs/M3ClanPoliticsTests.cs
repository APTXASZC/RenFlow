using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Queries;
using Nindoryu.Core.Common;
using Nindoryu.Core.GameTime;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Clans;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.World;
using Nindoryu.Infrastructure.Config;
using Nindoryu.Infrastructure.Persistence;

namespace Nindoryu.TestSpecs
{
    /// <summary>
    /// M3-02 纯 C# 自动化测试套件：覆盖长老任免、继承法差异、长老会投票表决、派系忠诚与政变夺权、权限回收及存读档确定性。
    /// </summary>
    public sealed class M3ClanPoliticsTests
    {
        private readonly string _configDirectory;

        public M3ClanPoliticsTests(string configDirectory)
        {
            _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));
        }

        public IReadOnlyList<TestCaseResult> RunAll()
        {
            List<KeyValuePair<string, Action>> cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(nameof(ClanElders_AppointAndDismiss_EnforceLimitsAgePermissions_AndUpdateLoyalty), ClanElders_AppointAndDismiss_EnforceLimitsAgePermissions_AndUpdateLoyalty),
                new KeyValuePair<string, Action>(nameof(ClanSuccessionLaws_SelectDifferentSuccessors_ForDesignatedMeritocracyAndBloodline), ClanSuccessionLaws_SelectDifferentSuccessors_ForDesignatedMeritocracyAndBloodline),
                new KeyValuePair<string, Action>(nameof(ElderCouncil_VotesByFactionAndLoyalty_CanDistributeStipendAndChangeLaw), ElderCouncil_VotesByFactionAndLoyalty_CanDistributeStipendAndChangeLaw),
                new KeyValuePair<string, Action>(nameof(ClanPolitics_LowLoyaltyAndStability_TriggersChallengerFactionAndCoupOutcome), ClanPolitics_LowLoyaltyAndStability_TriggersChallengerFactionAndCoupOutcome),
                new KeyValuePair<string, Action>(nameof(ClanCoupAgainstPlayerLeader_RevokesClanManagementPermission_AndSwitchesToPersonalView), ClanCoupAgainstPlayerLeader_RevokesClanManagementPermission_AndSwitchesToPersonalView),
                new KeyValuePair<string, Action>(nameof(ClanPolitics_MonthlySimulation_SaveLoadRoundtrip_MatchesContinuousHash), ClanPolitics_MonthlySimulation_SaveLoadRoundtrip_MatchesContinuousHash)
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

        public void ClanElders_AppointAndDismiss_EnforceLimitsAgePermissions_AndUpdateLoyalty()
        {
            string tempSaves = CreateTempDir("m3_02_elders");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261401);
                EntityId clanId = world.Characters[world.PlayerProfile.ControlledCharacterId].ClanId;
                IReadOnlyList<EntityId> members = world.Index.GetClanMembers(clanId);

                // 确保有足够多成年普通成员用于测试人数上限（创世已有 1 名长老）
                for (int i = 3; i < 7; i++)
                {
                    world.Characters[members[i]].BirthDay = -(30L * GameDate.DaysPerYear);
                    world.Characters[members[i]].ClanRole = ClanRole.Member;
                    world.Characters[members[i]].ClanLoyalty = 60;
                }

                // 年龄不足被拒绝
                world.Characters[members[3]].BirthDay = -(15L * GameDate.DaysPerYear);
                CommandResult tooYoung = session.ExecuteCommand(new AppointClanElderCommand(clanId, members[3]));
                TestAssert.IsFalse(tooYoung.Success, "Underage member cannot be appointed elder.");
                world.Characters[members[3]].BirthDay = -(30L * GameDate.DaysPerYear);

                // 任命第 2 与第 3 名长老应成功并提升忠诚度
                int loyaltyBefore = world.Characters[members[3]].ClanLoyalty;
                TestAssert.IsTrue(session.ExecuteCommand(new AppointClanElderCommand(clanId, members[3])).Success);
                TestAssert.AreEqual(ClanRole.Elder, world.Characters[members[3]].ClanRole);
                TestAssert.AreEqual(loyaltyBefore + 12, world.Characters[members[3]].ClanLoyalty);

                TestAssert.IsTrue(session.ExecuteCommand(new AppointClanElderCommand(clanId, members[4])).Success);
                TestAssert.AreEqual(session.BalanceConfig.MaxClanElders, ClanPoliticsSystem.GetAliveElders(world, clanId).Count);

                // 超出长老上限被拒绝
                CommandResult fullRes = session.ExecuteCommand(new AppointClanElderCommand(clanId, members[5]));
                TestAssert.IsFalse(fullRes.Success, "Cannot exceed MaxClanElders.");

                // 无权操作他族被拒绝
                EntityId otherClanId = WorldState.SortedKeys(world.Clans)[1];
                IReadOnlyList<EntityId> otherMembers = world.Index.GetClanMembers(otherClanId);
                TestAssert.IsFalse(session.ExecuteCommand(new AppointClanElderCommand(otherClanId, otherMembers[3])).Success);

                // 罢免长老扣减忠诚与稳定度
                int stabBefore = world.Clans[clanId].Stability;
                int elderLoyaltyBefore = world.Characters[members[3]].ClanLoyalty;
                TestAssert.IsTrue(session.ExecuteCommand(new DismissClanElderCommand(clanId, members[3])).Success);
                TestAssert.AreEqual(ClanRole.Member, world.Characters[members[3]].ClanRole);
                TestAssert.AreEqual(elderLoyaltyBefore - 18, world.Characters[members[3]].ClanLoyalty);
                TestAssert.AreEqual(stabBefore - 5, world.Clans[clanId].Stability);

                // 发放津贴应提升忠诚度
                int lBeforeAllowance = world.Characters[members[3]].ClanLoyalty;
                TestAssert.IsTrue(session.ExecuteCommand(new GrantClanAllowanceCommand(clanId, members[3], 200)).Success);
                TestAssert.IsTrue(world.Characters[members[3]].ClanLoyalty > lBeforeAllowance, "GrantClanAllowance should raise member ClanLoyalty.");
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void ClanSuccessionLaws_SelectDifferentSuccessors_ForDesignatedMeritocracyAndBloodline()
        {
            string tempSaves = CreateTempDir("m3_02_laws");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261402);
                EntityId clanId = world.Characters[world.PlayerProfile.ControlledCharacterId].ClanId;
                ClanRecord clan = world.Clans[clanId];
                EntityId leaderId = clan.LeaderCharacterId;
                IReadOnlyList<EntityId> members = world.Index.GetClanMembers(clanId);

                // 候选 A：指定继承人（普通属性、凡脉）
                CharacterRecord heir = world.Characters[members[1]];
                heir.Attributes = new CoreAttributes(15, 15, 15, 15, 15, 15);
                heir.Bloodline = BloodlineSystem.CreateInitialBloodline(BloodlineCatalog.CommonBloodlineId, 100, false, 50);
                clan.HeirCharacterId = heir.Id;

                // 候选 B：实力最强（成年、高属性）
                CharacterRecord champion = world.Characters[members[3]];
                champion.BirthDay = -(28L * GameDate.DaysPerYear);
                champion.Attributes = new CoreAttributes(85, 85, 85, 85, 85, 85);
                champion.Bloodline = BloodlineSystem.CreateInitialBloodline(BloodlineCatalog.CommonBloodlineId, 100, false, 50);

                // 候选 C：族长嫡系子女 + 高纯度觉醒血统
                CharacterRecord bloodHeir = world.Characters[members[4]];
                bloodHeir.FatherId = leaderId;
                bloodHeir.Attributes = new CoreAttributes(25, 25, 25, 25, 25, 25);
                bloodHeir.Bloodline = BloodlineSystem.CreateInitialBloodline("bl_void_eye", 95, true, 90);
                world.RebuildIndex();

                clan.SuccessionLaw = ClanSuccessionLaw.DesignatedHeir;
                TestAssert.AreEqual(heir.Id, ClanPoliticsSystem.SelectSuccessorByLaw(world, clan, leaderId, session.BalanceConfig));

                clan.SuccessionLaw = ClanSuccessionLaw.Meritocracy;
                TestAssert.AreEqual(champion.Id, ClanPoliticsSystem.SelectSuccessorByLaw(world, clan, leaderId, session.BalanceConfig));

                clan.SuccessionLaw = ClanSuccessionLaw.BloodlineSeniority;
                TestAssert.AreEqual(bloodHeir.Id, ClanPoliticsSystem.SelectSuccessorByLaw(world, clan, leaderId, session.BalanceConfig));
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void ElderCouncil_VotesByFactionAndLoyalty_CanDistributeStipendAndChangeLaw()
        {
            string tempSaves = CreateTempDir("m3_02_council");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261403);
                EntityId clanId = world.Characters[world.PlayerProfile.ControlledCharacterId].ClanId;
                ClanRecord clan = world.Clans[clanId];
                IReadOnlyList<EntityId> members = world.Index.GetClanMembers(clanId);

                // 配置保守派占优的长老会：支持 BloodlineSeniority，反对 Meritocracy
                for (int i = 2; i <= 4; i++)
                {
                    CharacterRecord e = world.Characters[members[i]];
                    e.BirthDay = -(40L * GameDate.DaysPerYear);
                    e.ClanRole = ClanRole.Elder;
                    e.ClanFaction = ClanFactionType.Conservative;
                    e.ClanLoyalty = 70;
                }
                world.Characters[clan.HeirCharacterId].ClanFaction = ClanFactionType.Conservative;

                CommandResult meritRes = session.ExecuteCommand(new ChangeSuccessionLawCommand(clanId, ClanSuccessionLaw.Meritocracy));
                TestAssert.IsFalse(meritRes.Success, "Conservative elder council should reject Meritocracy.");
                TestAssert.AreEqual(ClanSuccessionLaw.DesignatedHeir, clan.SuccessionLaw);

                CommandResult bloodRes = session.ExecuteCommand(new ChangeSuccessionLawCommand(clanId, ClanSuccessionLaw.BloodlineSeniority));
                TestAssert.IsTrue(bloodRes.Success, "Conservative elder council should approve BloodlineSeniority.");
                TestAssert.AreEqual(ClanSuccessionLaw.BloodlineSeniority, clan.SuccessionLaw);

                // 全体发放津贴（严格财富守恒）
                clan.Wealth = 5000;
                long totalBefore = SumClanAndMemberWealth(world, clanId);
                CommandResult stipendRes = session.ExecuteCommand(
                    new ConveneClanCouncilCommand(clanId, clan.LeaderCharacterId, ClanCouncilProposalType.DistributeStipend));
                TestAssert.IsTrue(stipendRes.Success, "Council should approve stipend when treasury is sufficient.");
                TestAssert.AreEqual(totalBefore, SumClanAndMemberWealth(world, clanId), "Stipend distribution must conserve total wealth.");

                ClanPoliticsDto politics = session.Queries.GetClanPolitics(clanId);
                TestAssert.IsTrue(politics != null && politics.Elders.Count == 3 && politics.Factions.Count > 0);
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void ClanPolitics_LowLoyaltyAndStability_TriggersChallengerFactionAndCoupOutcome()
        {
            string tempSaves = CreateTempDir("m3_02_coup");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261404);
                EntityId clanId = world.Characters[world.PlayerProfile.ControlledCharacterId].ClanId;
                ClanRecord clan = world.Clans[clanId];
                EntityId prevLeaderId = clan.LeaderCharacterId;
                IReadOnlyList<EntityId> members = world.Index.GetClanMembers(clanId);

                // 制造弱势低稳定度族长与强势挑战派
                clan.Stability = 15;
                clan.Reputation = 10;
                CharacterRecord challenger = world.Characters[members[3]];
                challenger.BirthDay = -(30L * GameDate.DaysPerYear);
                challenger.Attributes = new CoreAttributes(90, 90, 90, 90, 90, 90);
                challenger.ClanLoyalty = 10;
                challenger.ClanFaction = ClanFactionType.Challenger;
                challenger.Personality.AddTrait(PersonalityTrait.Ambitious);

                // 低忠诚支持者加入挑战派
                for (int i = 4; i < members.Count; i++)
                {
                    world.Characters[members[i]].ClanLoyalty = 15;
                    world.Characters[members[i]].ClanFaction = ClanFactionType.Challenger;
                }

                ClanPoliticsDto beforePolitics = session.Queries.GetClanPolitics(clanId);
                TestAssert.IsTrue(beforePolitics.IsAtCoupRisk, "Clan should be flagged at coup risk.");

                ClanCoupResult result = ClanPoliticsSystem.TriggerLeadershipChallenge(
                    world, clanId, challenger.Id, session.BalanceConfig, session.EventBus);
                TestAssert.IsTrue(result.Succeeded, "Strong challenger with faction backing should win coup.");
                TestAssert.AreEqual(challenger.Id, clan.LeaderCharacterId);
                TestAssert.AreEqual(ClanRole.Leader, challenger.ClanRole);
                TestAssert.AreNotEqual(ClanRole.Leader, world.Characters[prevLeaderId].ClanRole);
                TestAssert.AreEqual(0, world.Index.ValidateIntegrity(world).Count);
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void ClanCoupAgainstPlayerLeader_RevokesClanManagementPermission_AndSwitchesToPersonalView()
        {
            string tempSaves = CreateTempDir("m3_02_player_coup");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261405);
                EntityId heroId = world.PlayerProfile.ControlledCharacterId;
                EntityId clanId = world.Characters[heroId].ClanId;
                ClanRecord clan = world.Clans[clanId];
                IReadOnlyList<EntityId> members = world.Index.GetClanMembers(clanId);

                world.PlayerProfile.CurrentViewMode = PlayerViewMode.Clan;
                world.PlayerProfile.SelectedEntityId = clanId;
                TestAssert.IsTrue(world.PlayerProfile.HasPermission(clanId, PermissionScope.ClanManagement));

                clan.Stability = 10;
                CharacterRecord challenger = world.Characters[members[3]];
                challenger.Attributes = new CoreAttributes(95, 95, 95, 95, 95, 95);
                challenger.ClanFaction = ClanFactionType.Challenger;
                challenger.ClanLoyalty = 5;
                for (int i = 4; i < members.Count; i++)
                {
                    world.Characters[members[i]].ClanFaction = ClanFactionType.Challenger;
                    world.Characters[members[i]].ClanLoyalty = 10;
                }

                ClanCoupResult coup = ClanPoliticsSystem.TriggerLeadershipChallenge(
                    world, clanId, challenger.Id, session.BalanceConfig, session.EventBus);
                TestAssert.IsTrue(coup.Succeeded);
                TestAssert.IsFalse(world.PlayerProfile.HasPermission(clanId, PermissionScope.ClanManagement),
                    "Deposed player leader must lose ClanManagement permission.");
                TestAssert.AreEqual(PlayerViewMode.Personal, world.PlayerProfile.CurrentViewMode,
                    "View mode should downgrade from Clan to Personal when deposed.");
                TestAssert.AreEqual(heroId, world.PlayerProfile.SelectedEntityId);

                // 被废黜后无法再下达家族命令
                CommandResult denied = session.ExecuteCommand(new AppointClanElderCommand(clanId, members[4]));
                TestAssert.IsFalse(denied.Success, "Deposed leader should be blocked by permission guard.");
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void ClanPolitics_MonthlySimulation_SaveLoadRoundtrip_MatchesContinuousHash()
        {
            string tempCont = CreateTempDir("m3_02_sim_cont");
            string tempSplit = CreateTempDir("m3_02_sim_split");
            try
            {
                const int seed = 20261406;
                GameSession contSession = CreateSession(tempCont);
                WorldState wCont = contSession.StartNewWorld(seed);
                EntityId clanId = wCont.Characters[wCont.PlayerProfile.ControlledCharacterId].ClanId;
                wCont.Clans[clanId].Stability = 30;
                wCont.Characters[wCont.Index.GetClanMembers(clanId)[3]].ClanLoyalty = 20;
                wCont.Characters[wCont.Index.GetClanMembers(clanId)[3]].Personality.AddTrait(PersonalityTrait.Ambitious);
                contSession.AdvanceDays(240);
                string contHash = wCont.ComputeDeterministicHash();

                GameSession splitA = CreateSession(tempSplit);
                WorldState wA = splitA.StartNewWorld(seed);
                wA.Clans[clanId].Stability = 30;
                wA.Characters[wA.Index.GetClanMembers(clanId)[3]].ClanLoyalty = 20;
                wA.Characters[wA.Index.GetClanMembers(clanId)[3]].Personality.AddTrait(PersonalityTrait.Ambitious);
                splitA.AdvanceDays(120);
                splitA.SaveToSlot("politics_mid");

                GameSession splitB = CreateSession(tempSplit);
                splitB.LoadFromSlot("politics_mid");
                splitB.AdvanceDays(120);
                string splitHash = splitB.ActiveWorld.ComputeDeterministicHash();

                TestAssert.AreEqual(contHash, splitHash, "Clan politics save/load roundtrip must match continuous hash 100%.");
                TestAssert.AreEqual(0, splitB.ActiveWorld.Index.ValidateIntegrity(splitB.ActiveWorld).Count);
            }
            finally
            {
                DeleteDirQuietly(tempCont);
                DeleteDirQuietly(tempSplit);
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
