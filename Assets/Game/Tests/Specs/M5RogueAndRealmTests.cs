using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Ports;
using Nindoryu.Application.Queries;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Clans;
using Nindoryu.Domain.Events;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.Rogue;
using Nindoryu.Domain.World;
using Nindoryu.Infrastructure.Config;
using Nindoryu.Infrastructure.Persistence;

namespace Nindoryu.TestSpecs
{
    /// <summary>
    /// M5-01 纯 C# 自动化测试套件：覆盖叛忍叛逃与权限回收、独立组织首领维护与袭扰、悬赏追剿胜负守恒、秘境探索、只读查询 DTO 与事件链及存读档确定性。
    /// </summary>
    public sealed class M5RogueAndRealmTests
    {
        private readonly string _configDirectory;

        public M5RogueAndRealmTests(string configDirectory)
        {
            _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));
        }

        public IReadOnlyList<TestCaseResult> RunAll()
        {
            List<KeyValuePair<string, Action>> cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(nameof(Defection_StripsClanVillage_RevokesPlayerOrgPermissions_AndJoinsRogueOrg), Defection_StripsClanVillage_RevokesPlayerOrgPermissions_AndJoinsRogueOrg),
                new KeyValuePair<string, Action>(nameof(RogueOrganization_LeaderMaintenance_AndMonthlyRaidReducesSecurity), RogueOrganization_LeaderMaintenance_AndMonthlyRaidReducesSecurity),
                new KeyValuePair<string, Action>(nameof(BountyHunt_VictoryKillsRogue_ConservesBounty_AndFailureRaisesBountyAndInjuresHunter), BountyHunt_VictoryKillsRogue_ConservesBounty_AndFailureRaisesBountyAndInjuresHunter),
                new KeyValuePair<string, Action>(nameof(SecretRealmExploration_ConsumesFatigue_AndProducesDeterministicRewardOrTrap), SecretRealmExploration_ConsumesFatigue_AndProducesDeterministicRewardOrTrap),
                new KeyValuePair<string, Action>(nameof(RogueAndBountyQueries_AndSecretRealmEventChain_WorkEndToEnd), RogueAndBountyQueries_AndSecretRealmEventChain_WorkEndToEnd),
                new KeyValuePair<string, Action>(nameof(RogueAndRealm_SaveLoadRoundtrip_PreservesDeterministicHash), RogueAndRealm_SaveLoadRoundtrip_PreservesDeterministicHash)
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

        public void Defection_StripsClanVillage_RevokesPlayerOrgPermissions_AndJoinsRogueOrg()
        {
            string tempSaves = CreateTempDir("m5_01_defect");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20262001);
                EntityId heroId = world.PlayerProfile.ControlledCharacterId;
                CharacterRecord hero = world.Characters[heroId];
                EntityId oldClanId = hero.ClanId;
                EntityId oldVillageId = hero.VillageId;

                world.PlayerProfile.GrantPermission(oldVillageId, PermissionScope.VillageFull);
                world.PlayerProfile.CurrentViewMode = PlayerViewMode.Clan;
                world.PlayerProfile.SelectedEntityId = oldClanId;

                List<EntityId> orgIds = WorldState.SortedKeys(world.Organizations);
                TestAssert.IsTrue(orgIds.Count >= 1, "World generator should seed at least one independent organization.");

                CommandResult ok = session.ExecuteCommand(new DefectCharacterCommand(heroId, orgIds[0]));
                TestAssert.IsTrue(ok.Success, ok.Message);

                TestAssert.IsTrue(hero.IsRogue, "Defector must be marked IsRogue.");
                TestAssert.IsTrue(hero.Bounty >= session.BalanceConfig.BaseRogueBounty, "Defector must receive a bounty.");
                TestAssert.AreEqual(EntityId.None, hero.ClanId, "Defector must be stripped of ClanId.");
                TestAssert.AreEqual(EntityId.None, hero.VillageId, "Defector must be stripped of VillageId.");
                TestAssert.AreEqual(orgIds[0], hero.OrganizationId, "Defector must join target organization.");
                TestAssert.AreEqual(heroId, world.Organizations[orgIds[0]].LeaderCharacterId, "First defector should become leader of empty org.");
                TestAssert.IsFalse(world.PlayerProfile.HasPermission(oldClanId, PermissionScope.ClanManagement), "Player clan permission must be revoked on defection.");
                TestAssert.IsFalse(world.PlayerProfile.HasPermission(oldVillageId, PermissionScope.VillageFull), "Player village permission must be revoked on defection.");
                TestAssert.AreEqual(PlayerViewMode.Personal, world.PlayerProfile.CurrentViewMode, "View mode must fall back to Personal on defection.");
                TestAssert.IsTrue(world.Clans[oldClanId].LeaderCharacterId != heroId, "Old clan must replace defected leader.");
                TestAssert.AreEqual(0, world.Index.ValidateIntegrity(world).Count, "World integrity must remain clean after defection.");
            }
            finally
            {
                CleanupDir(tempSaves);
            }
        }

        public void RogueOrganization_LeaderMaintenance_AndMonthlyRaidReducesSecurity()
        {
            string tempSaves = CreateTempDir("m5_01_org_raid");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20262002);

                EntityId hideoutId = WorldState.SortedKeys(world.Regions)[0];
                RogueOrganizationRecord emptyOrg = RogueAndRealmSystem.CreateOrganization(
                    world, "空壳结社", OrganizationKind.RogueSyndicate, hideoutId, EntityId.None, 200L, 60);
                int secBefore = world.Regions[hideoutId].Security;
                long treasuryBefore = emptyOrg.Treasury;

                // 空组织在月度结算时不得产生幽灵袭扰，但保持激活
                RogueAndRealmSystem.ProcessMonthlyRogueActivity(world, world.CurrentDate, session.BalanceConfig, session.EventBus);
                TestAssert.IsTrue(emptyOrg.IsActive, "Empty org must remain active to accept future defectors.");
                TestAssert.AreEqual(secBefore, world.Regions[hideoutId].Security, "Empty org must not raid hideout region.");
                TestAssert.AreEqual(treasuryBefore, emptyOrg.Treasury, "Empty org treasury must not grow from ghost raids.");

                // 挑选一名普通成年 NPC 叛逃加入该组织后再执行月度袭扰
                EntityId defectorId = FindNonLeaderAdultNpc(world, world.PlayerProfile.ControlledCharacterId);
                TestAssert.IsTrue(RogueAndRealmSystem.DefectCharacter(
                    world, defectorId, emptyOrg.Id, session.BalanceConfig, session.EventBus, out string err), err);
                TestAssert.AreEqual(defectorId, emptyOrg.LeaderCharacterId);

                RogueAndRealmSystem.ProcessMonthlyRogueActivity(world, world.CurrentDate, session.BalanceConfig, session.EventBus);
                TestAssert.IsTrue(world.Regions[hideoutId].Security < secBefore, "Active notorious org must reduce hideout region security.");
                TestAssert.IsTrue(emptyOrg.Treasury > treasuryBefore, "Active notorious org raid must increase org treasury.");

                // 验证低忠诚 + 野心 NPC 具备确定性月度叛逃触发能力（跨多个月检查）
                EntityId restlessId = FindNonLeaderAdultNpc(world, world.PlayerProfile.ControlledCharacterId);
                CharacterRecord restless = world.Characters[restlessId];
                restless.ClanLoyalty = 5;
                restless.Personality.AddTrait(PersonalityTrait.Ambitious);
                bool defected = false;
                for (int m = 0; m < 40 && !defected; m++)
                {
                    session.AdvanceDays(30);
                    defected = restless.IsRogue;
                }
                TestAssert.IsTrue(defected, "Low-loyalty ambitious NPC should eventually defect during monthly rogue ticks.");
            }
            finally
            {
                CleanupDir(tempSaves);
            }
        }

        public void BountyHunt_VictoryKillsRogue_ConservesBounty_AndFailureRaisesBountyAndInjuresHunter()
        {
            string tempSaves = CreateTempDir("m5_01_bounty");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20262003);
                EntityId heroId = world.PlayerProfile.ControlledCharacterId;
                CharacterRecord hero = world.Characters[heroId];
                ClanRecord heroClan = world.Clans[hero.ClanId];

                // 强力追剿者 vs 弱小叛忍（确保 100% 必胜分支）
                hero.Attributes = new CoreAttributes(90, 90, 90, 90, 90, 90);
                hero.Condition.Fatigue = 0;
                hero.Condition.InjurySeverity = 0;

                EntityId weakRogueId = FindNonLeaderAdultNpc(world, heroId);
                CharacterRecord weakRogue = world.Characters[weakRogueId];
                weakRogue.Attributes = new CoreAttributes(10, 10, 10, 10, 10, 10);
                weakRogue.LearnedSkills.Clear();
                TestAssert.IsTrue(RogueAndRealmSystem.DefectCharacter(
                    world, weakRogueId, EntityId.None, session.BalanceConfig, session.EventBus, out string err1), err1);

                long bounty = weakRogue.Bounty;
                long heroWealthBefore = hero.Wealth;
                long clanWealthBefore = heroClan.Wealth;
                int clanRepBefore = heroClan.Reputation;
                int expBefore = hero.CombatExperience;

                CommandResult huntOk = session.ExecuteCommand(new HuntRogueBountyCommand(heroId, weakRogueId, heroClan.Id));
                TestAssert.IsTrue(huntOk.Success, huntOk.Message);
                TestAssert.IsFalse(weakRogue.IsAlive, "Defeated rogue must be killed.");
                TestAssert.AreEqual(0L, weakRogue.Bounty, "Claimed rogue bounty must be zeroed.");
                TestAssert.AreEqual(
                    bounty,
                    (hero.Wealth - heroWealthBefore) + (heroClan.Wealth - clanWealthBefore),
                    "Total bounty distributed between hunter and clan must be strictly conserved.");
                TestAssert.AreEqual(clanRepBefore + 8, heroClan.Reputation);
                TestAssert.AreEqual(expBefore + 45, hero.CombatExperience);

                // 弱追剿者 vs 极强叛忍（确保 100% 必败分支）
                EntityId strongRogueId = FindNonLeaderAdultNpc(world, heroId);
                CharacterRecord strongRogue = world.Characters[strongRogueId];
                strongRogue.Attributes = new CoreAttributes(95, 95, 95, 95, 95, 95);
                TestAssert.IsTrue(RogueAndRealmSystem.DefectCharacter(
                    world, strongRogueId, EntityId.None, session.BalanceConfig, session.EventBus, out string err2), err2);

                EntityId weakHunterId = FindNonLeaderAdultNpc(world, heroId);
                CharacterRecord weakHunter = world.Characters[weakHunterId];
                weakHunter.Attributes = new CoreAttributes(8, 8, 8, 8, 8, 8);
                weakHunter.LearnedSkills.Clear();
                weakHunter.Condition.Fatigue = 0;
                weakHunter.Condition.InjurySeverity = 0;
                long strongBountyBefore = strongRogue.Bounty;

                TestAssert.IsTrue(RogueAndRealmSystem.ExecuteBountyHunt(
                    world, weakHunterId, strongRogueId, session.BalanceConfig, session.EventBus, out BountyHuntResult failRes, out string err3), err3);
                TestAssert.IsFalse(failRes.Succeeded, "Underpowered hunter must lose to vastly stronger rogue.");
                TestAssert.IsTrue(strongRogue.IsAlive, "Escaped rogue must remain alive.");
                TestAssert.AreEqual(strongBountyBefore + 150L, strongRogue.Bounty, "Failed hunt must raise rogue bounty by 150.");
                TestAssert.AreEqual(25, weakHunter.Condition.InjurySeverity, "Failed hunter must suffer injury.");
                TestAssert.AreEqual(0, world.Index.ValidateIntegrity(world).Count);
            }
            finally
            {
                CleanupDir(tempSaves);
            }
        }

        public void SecretRealmExploration_ConsumesFatigue_AndProducesDeterministicRewardOrTrap()
        {
            string tempA = CreateTempDir("m5_01_realm_a");
            string tempB = CreateTempDir("m5_01_realm_b");
            try
            {
                GameSession sessionA = CreateSession(tempA);
                WorldState worldA = sessionA.StartNewWorld(20262004);
                EntityId heroA = worldA.PlayerProfile.ControlledCharacterId;
                EntityId regionA = worldA.Characters[heroA].RegionId;
                int fatigueBefore = worldA.Characters[heroA].Condition.Fatigue;

                CommandResult resA = sessionA.ExecuteCommand(new ExploreSecretRealmCommand(heroA, regionA));
                TestAssert.IsTrue(resA.Success, resA.Message);
                TestAssert.AreEqual(
                    fatigueBefore + sessionA.BalanceConfig.SecretRealmExploreFatigueCost,
                    worldA.Characters[heroA].Condition.Fatigue,
                    "Secret realm exploration must consume configured fatigue.");

                // 同一初始种子重复执行必须得到 100% 相同的状态哈希
                GameSession sessionB = CreateSession(tempB);
                WorldState worldB = sessionB.StartNewWorld(20262004);
                EntityId heroB = worldB.PlayerProfile.ControlledCharacterId;
                EntityId regionB = worldB.Characters[heroB].RegionId;
                CommandResult resB = sessionB.ExecuteCommand(new ExploreSecretRealmCommand(heroB, regionB));
                TestAssert.IsTrue(resB.Success, resB.Message);

                TestAssert.AreEqual(resA.Message, resB.Message, "Same seed exploration outcome must match identically.");
                TestAssert.AreEqual(
                    worldA.ComputeDeterministicHash(),
                    worldB.ComputeDeterministicHash(),
                    "Same seed world state hash after secret realm exploration must match 100%.");
            }
            finally
            {
                CleanupDir(tempA);
                CleanupDir(tempB);
            }
        }

        public void RogueAndBountyQueries_AndSecretRealmEventChain_WorkEndToEnd()
        {
            string tempSaves = CreateTempDir("m5_01_query_evt");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20262005);
                EntityId heroId = world.PlayerProfile.ControlledCharacterId;
                CharacterRecord hero = world.Characters[heroId];

                EntityId rogueId = FindNonLeaderAdultNpc(world, heroId);
                TestAssert.IsTrue(RogueAndRealmSystem.DefectCharacter(
                    world, rogueId, EntityId.None, session.BalanceConfig, session.EventBus, out string err), err);

                IReadOnlyList<RogueOrganizationDto> orgs = session.Queries.GetOrganizations();
                TestAssert.IsTrue(orgs.Count >= 1, "GetOrganizations must return seeded organizations.");

                IReadOnlyList<BountyBoardEntryDto> board = session.Queries.GetBountyBoard();
                TestAssert.AreEqual(1, board.Count, "GetBountyBoard must list the active rogue ninja.");
                TestAssert.AreEqual(rogueId, board[0].CharacterId);
                TestAssert.IsTrue(board[0].Bounty > 0);

                CharacterSheetDto rogueSheet = session.Queries.GetCharacterSheet(rogueId);
                TestAssert.IsTrue(rogueSheet.IsRogue);
                TestAssert.AreEqual(board[0].Bounty, rogueSheet.Bounty);
                TestAssert.IsTrue(rogueSheet.OrganizationId.IsValid);
                TestAssert.IsTrue(!string.IsNullOrEmpty(rogueSheet.OrganizationName));

                // 秘境事件链触发与结算验证：evt_ancient_ruin_discovered -> evt_ruin_scroll_vault
                TestAssert.IsTrue(session.EventCatalog.TryGet("evt_ancient_ruin_discovered", out WorldEventTemplateConfig ruinTpl));
                ActiveWorldEventRecord ev = WorldEventSystem.TriggerEvent(
                    world, ruinTpl, hero.RegionId, hero.VillageId, hero.ClanId, heroId, session.EventBus);
                int scheduledBefore = world.ScheduledEvents.Count;
                CommandResult resolve1 = session.ExecuteCommand(new ResolveWorldEventCommand(ev.Id, "opt_enter_ruin"));
                TestAssert.IsTrue(resolve1.Success, resolve1.Message);
                TestAssert.AreEqual(scheduledBefore + 1, world.ScheduledEvents.Count, "Secret realm event must schedule follow-up vault event.");

                long progBefore = hero.TrainingProgress;
                session.AdvanceDays(4);
                IReadOnlyList<PendingWorldEventDto> pending = session.Queries.GetUnresolvedEvents();
                PendingWorldEventDto vaultEv = null;
                for (int i = 0; i < pending.Count; i++)
                {
                    if (pending[i].TemplateId == "evt_ruin_scroll_vault")
                    {
                        vaultEv = pending[i];
                        break;
                    }
                }
                TestAssert.IsTrue(vaultEv != null, "Follow-up secret realm vault event must trigger after delay.");

                CommandResult resolve2 = session.ExecuteCommand(new ResolveWorldEventCommand(vaultEv.EventId, "opt_claim_scroll"));
                TestAssert.IsTrue(resolve2.Success, resolve2.Message);
                TestAssert.IsTrue(hero.TrainingProgress >= progBefore + 400L, "Vault scroll option must boost training progress.");
            }
            finally
            {
                CleanupDir(tempSaves);
            }
        }

        public void RogueAndRealm_SaveLoadRoundtrip_PreservesDeterministicHash()
        {
            string tempCont = CreateTempDir("m5_01_roundtrip_cont");
            string tempReload = CreateTempDir("m5_01_roundtrip_reload");
            try
            {
                GameSession cont = CreateSession(tempCont);
                WorldState worldCont = cont.StartNewWorld(20262006);
                EntityId heroId = worldCont.PlayerProfile.ControlledCharacterId;
                EntityId rogueId = FindNonLeaderAdultNpc(worldCont, heroId);

                TestAssert.IsTrue(RogueAndRealmSystem.DefectCharacter(
                    worldCont, rogueId, EntityId.None, cont.BalanceConfig, cont.EventBus, out string err), err);
                TestAssert.IsTrue(cont.ExecuteCommand(new ExploreSecretRealmCommand(heroId, worldCont.Characters[heroId].RegionId)).Success);
                cont.AdvanceDays(35);

                string midHash = worldCont.ComputeDeterministicHash();
                cont.SaveToSlot("m5_mid");
                cont.AdvanceDays(60);
                string finalContHash = worldCont.ComputeDeterministicHash();

                GameSession reloaded = CreateSession(tempCont);
                SaveLoadResult loadRes = reloaded.LoadFromSlot("m5_mid");
                TestAssert.AreEqual(midHash, loadRes.World.ComputeDeterministicHash(), "Loaded hash must match saved hash identically.");
                TestAssert.AreEqual(0, loadRes.World.Index.ValidateIntegrity(loadRes.World).Count, "Loaded world must pass integrity check.");
                TestAssert.IsTrue(loadRes.World.Characters[rogueId].IsRogue, "Rogue status must persist across save/load.");
                TestAssert.IsTrue(loadRes.World.Characters[rogueId].OrganizationId.IsValid, "OrganizationId must persist across save/load.");

                reloaded.AdvanceDays(60);
                string finalReloadHash = reloaded.ActiveWorld.ComputeDeterministicHash();
                TestAssert.AreEqual(finalContHash, finalReloadHash, "Reloaded simulation must match continuous simulation 100%.");
            }
            finally
            {
                CleanupDir(tempCont);
                CleanupDir(tempReload);
            }
        }

        private static EntityId FindNonLeaderAdultNpc(WorldState world, EntityId excludeHeroId)
        {
            List<EntityId> charIds = WorldState.SortedKeys(world.Characters);
            for (int i = 0; i < charIds.Count; i++)
            {
                CharacterRecord ch = world.Characters[charIds[i]];
                if (!ch.IsAlive || ch.IsRogue || ch.Id == excludeHeroId) continue;
                if (!ch.ClanId.IsValid || !ch.VillageId.IsValid) continue;
                if (ch.ClanRole == ClanRole.Leader) continue;
                if (world.Villages[ch.VillageId].LeaderCharacterId == ch.Id) continue;
                if (world.CurrentDate.CalculateAgeYears(ch.BirthDay) < 16) continue;
                if (world.Index.IsCharacterOnMission(ch.Id)) continue;
                return ch.Id;
            }
            throw new InvalidOperationException("No eligible adult NPC found for test.");
        }

        private GameSession CreateSession(string savesDir)
        {
            return new GameSession(new JsonConfigProvider(_configDirectory), new FileSaveStorage(savesDir));
        }

        private static string CreateTempDir(string prefix)
        {
            string dir = Path.Combine(Path.GetTempPath(), "nindoryu_" + prefix + "_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static void CleanupDir(string dir)
        {
            try
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
            catch
            {
                // Ignore temp cleanup failure on Windows file locks
            }
        }
    }
}
