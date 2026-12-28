using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Coordinators;
using Nindoryu.Core.Common;
using Nindoryu.Core.GameTime;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Events;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.Relationships;
using Nindoryu.Domain.World;
using Nindoryu.Infrastructure.Config;
using Nindoryu.Infrastructure.Persistence;

namespace Nindoryu.TestSpecs
{
    /// <summary>
    /// M2-03 纯 C# 自动化测试套件：覆盖性格效用 AI、单一事实来源关系、角色传记、事件链与存档确定性。
    /// </summary>
    public sealed class M2SocialAndEventsTests
    {
        private readonly string _configDirectory;

        public M2SocialAndEventsTests(string configDirectory)
        {
            _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));
        }

        public IReadOnlyList<TestCaseResult> RunAll()
        {
            List<KeyValuePair<string, Action>> cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(nameof(Personality_And_NpcUtilityAi_DifferentiatesBraveVsCautiousDecisions), Personality_And_NpcUtilityAi_DifferentiatesBraveVsCautiousDecisions),
                new KeyValuePair<string, Action>(nameof(RelationshipSystem_SingleSourceOfTruth_AffinityPromotion_And_Integrity), RelationshipSystem_SingleSourceOfTruth_AffinityPromotion_And_Integrity),
                new KeyValuePair<string, Action>(nameof(CharacterBiography_RecordsMilestonesFromMissionsAndRelationships), CharacterBiography_RecordsMilestonesFromMissionsAndRelationships),
                new KeyValuePair<string, Action>(nameof(WorldEventCatalog_LoadsAndValidatesAllEventTemplatesAndChains), WorldEventCatalog_LoadsAndValidatesAllEventTemplatesAndChains),
                new KeyValuePair<string, Action>(nameof(WorldEventChain_CaravanRaid_OptionReallyMutatesWorldAndTriggersFollowUp), WorldEventChain_CaravanRaid_OptionReallyMutatesWorldAndTriggersFollowUp),
                new KeyValuePair<string, Action>(nameof(M2SocialAndEvents_SaveLoadRoundtrip_MatchesContinuousHash), M2SocialAndEvents_SaveLoadRoundtrip_MatchesContinuousHash)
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

        public void Personality_And_NpcUtilityAi_DifferentiatesBraveVsCautiousDecisions()
        {
            string tempSaves = CreateTempDir("m2_03_ai");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20260901);

                EntityId clanId = WorldState.SortedKeys(world.Clans)[0];
                IReadOnlyList<EntityId> members = world.Index.GetClanMembers(clanId);
                CharacterRecord npc = world.Characters[members[1]]; // 非主控 NPC
                npc.Condition.Fatigue = 0;
                npc.Condition.InjurySeverity = 0;

                // 配置一个可单人接取的 B 级高赏金任务
                EntityId mId = WorldState.SortedKeys(world.Missions)[0];
                MissionRecord m = world.Missions[mId];
                m.TemplateId = "msn_d_forest_bandits";
                m.Rank = MissionRank.B;
                m.IssuerVillageId = npc.VillageId;
                m.WealthReward = 500;
                m.ReputationReward = 15;
                m.Status = MissionStatus.Available;

                // 1) 勇敢 + 野心型 -> 积极接任务
                npc.Personality = new PersonalityProfile { Bravery = 95, Ambition = 90, Loyalty = 60, Sociability = 20 };
                npc.Personality.AddTrait(PersonalityTrait.Brave);
                npc.Personality.AddTrait(PersonalityTrait.Ambitious);
                NpcDecisionResult braveDecision = NpcUtilityAi.EvaluateDecision(world, npc, world.CurrentDate, session.BalanceConfig, session.MissionCatalog, new DeterministicRng(100));
                TestAssert.AreEqual(NpcActionKind.TakeMission, braveDecision.Action, "Brave ambitious NPC should take lucrative mission.");

                // 2) 谨慎 + 高疲劳 -> 选择休养
                npc.Personality = new PersonalityProfile { Bravery = 15, Ambition = 30, Loyalty = 70, Sociability = 15 };
                npc.Personality.AddTrait(PersonalityTrait.Cautious);
                npc.Condition.Fatigue = 60;
                NpcDecisionResult cautiousDecision = NpcUtilityAi.EvaluateDecision(world, npc, world.CurrentDate, session.BalanceConfig, session.MissionCatalog, new DeterministicRng(100));
                TestAssert.AreEqual(NpcActionKind.Rest, cautiousDecision.Action, "Cautious fatigued NPC should choose Rest.");
            }
            finally
            {
                CleanupDir(tempSaves);
            }
        }

        public void RelationshipSystem_SingleSourceOfTruth_AffinityPromotion_And_Integrity()
        {
            string tempSaves = CreateTempDir("m2_03_rel");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20260902);

                List<EntityId> charIds = WorldState.SortedKeys(world.Characters);
                EntityId a = charIds[0];
                EntityId b = charIds[2];
                EntityId c = charIds[3];

                // 反向调用 (a, b) 与 (b, a) 必须指向唯一同一条 RelationshipRecord
                RelationshipRecord r1 = RelationshipSystem.ModifyAffinity(world, a, b, 25, 1, "并肩训练");
                RelationshipRecord r2 = RelationshipSystem.ModifyAffinity(world, b, a, 20, 2, "同队任务");
                TestAssert.AreEqual(r1.PairKey, r2.PairKey);
                TestAssert.AreEqual(45, r2.Affinity);
                TestAssert.AreEqual(RelationshipKind.Friend, r2.Kind, "Affinity >= 40 must promote Acquaintance to Friend.");

                // 负好感度晋升为仇敌
                RelationshipRecord rEnemy = RelationshipSystem.ModifyAffinity(world, a, c, -50, 3, "利益冲突");
                TestAssert.AreEqual(RelationshipKind.Enemy, rEnemy.Kind);

                // WorldIndex 反向查询对称一致
                IReadOnlyList<RelationshipRecord> relsOfA = world.Index.GetCharacterRelationships(world, a);
                IReadOnlyList<RelationshipRecord> relsOfB = world.Index.GetCharacterRelationships(world, b);
                TestAssert.IsTrue(relsOfA.Count >= 2);
                TestAssert.IsTrue(relsOfB.Count >= 1);
                TestAssert.AreEqual(0, world.Index.ValidateIntegrity(world).Count);
            }
            finally
            {
                CleanupDir(tempSaves);
            }
        }

        public void CharacterBiography_RecordsMilestonesFromMissionsAndRelationships()
        {
            string tempSaves = CreateTempDir("m2_03_bio");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20260903);

                EntityId clanId = WorldState.SortedKeys(world.Clans)[0];
                IReadOnlyList<EntityId> members = world.Index.GetClanMembers(clanId);
                List<EntityId> squad = new List<EntityId> { members[0], members[1] };

                // 开局即有 Origin 传记
                TestAssert.IsTrue(world.Characters[squad[0]].Biography.Count >= 1);
                int bioBefore = world.Characters[squad[0]].Biography.Count;

                // 完成一次非战斗巡逻任务 -> 增写传记并提升队员间好感
                MissionRecord m = world.Missions[WorldState.SortedKeys(world.Missions)[0]];
                m.TemplateId = "msn_d_village_patrol";
                m.Title = "村域巡逻";
                m.Rank = MissionRank.D;
                m.RequiresBattle = false;
                m.Status = MissionStatus.Available;
                m.ExpiryDay = 30;

                RelationshipRecord bondBefore = RelationshipSystem.GetOrCreate(world, squad[0], squad[1], 0);
                int affinityBefore = bondBefore.Affinity;

                CommandResult ok = session.ExecuteCommand(
                    new DispatchMissionCommand(m.Id, squad, MissionResolutionMode.AutoResolve, clanId));
                TestAssert.IsTrue(ok.Success, ok.Message);
                session.AdvanceDays(3);

                TestAssert.IsTrue(world.Characters[squad[0]].Biography.Count > bioBefore, "Mission completion must append biography entry.");
                TestAssert.IsTrue(bondBefore.Affinity > affinityBefore, "Shared mission must increase squadmate affinity.");
            }
            finally
            {
                CleanupDir(tempSaves);
            }
        }

        public void WorldEventCatalog_LoadsAndValidatesAllEventTemplatesAndChains()
        {
            WorldEventCatalog catalog = new JsonConfigProvider(_configDirectory).LoadWorldEventCatalog();
            TestAssert.IsTrue(catalog.AllTemplates.Count >= 4);
            TestAssert.IsTrue(catalog.TryGet("evt_border_caravan_raid", out WorldEventTemplateConfig raid));
            TestAssert.AreEqual(4, raid.Options.Count);
            TestAssert.AreEqual("evt_bandit_hideout_found", raid.Options[0].FollowUpTemplateId);

            // 悬空后续事件引用必须校验报错
            WorldEventTemplateConfig broken = new WorldEventTemplateConfig
            {
                TemplateId = "evt_broken",
                Title = "Broken",
                Options = new List<EventOptionConfig>
                {
                    new EventOptionConfig { OptionId = "o1", Label = "L", FollowUpTemplateId = "evt_missing", FollowUpDelayDays = 3 }
                }
            };
            TestAssert.Throws<InvalidOperationException>(() => new WorldEventCatalog(1, new[] { broken }));
        }

        public void WorldEventChain_CaravanRaid_OptionReallyMutatesWorldAndTriggersFollowUp()
        {
            string tempSaves = CreateTempDir("m2_03_evt");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20260904);

                EntityId heroId = world.PlayerProfile.ControlledCharacterId;
                CharacterRecord hero = world.Characters[heroId];
                ClanRecord clan = world.Clans[hero.ClanId];
                RegionRecord region = world.Regions[hero.RegionId];

                long wealthBefore = clan.Wealth;
                int repBefore = clan.Reputation;
                int secBefore = region.Security;

                WorldEventTemplateConfig raidTpl = session.EventCatalog.GetRequired("evt_border_caravan_raid");
                ActiveWorldEventRecord raid = WorldEventSystem.TriggerEvent(world, raidTpl, region.Id, hero.VillageId, clan.Id, hero.Id, session.EventBus);

                // 选择追查选项 (clanWealth -120, security +4, rep +5, 5天后触发流寇据点后续事件)
                CommandResult res = session.ExecuteCommand(new ResolveWorldEventCommand(raid.Id, "opt_pursue"));
                TestAssert.IsTrue(res.Success, res.Message);
                TestAssert.IsTrue(raid.IsResolved);
                TestAssert.AreEqual(wealthBefore - 120, clan.Wealth);
                TestAssert.AreEqual(repBefore + 5, clan.Reputation);
                TestAssert.AreEqual(Math.Min(100, secBefore + 4), region.Security);
                TestAssert.AreEqual(1, world.ScheduledEvents.Count);

                // 重复选择必须拒绝
                CommandResult dup = session.ExecuteCommand(new ResolveWorldEventCommand(raid.Id, "opt_ignore"));
                TestAssert.IsFalse(dup.Success);

                // 推进 5 天 -> 后续事件 evt_bandit_hideout_found 必须自动触发
                session.AdvanceDays(5);
                ActiveWorldEventRecord followUp = null;
                foreach (ActiveWorldEventRecord ev in world.ActiveEvents.Values)
                {
                    if (ev.TemplateId == "evt_bandit_hideout_found") followUp = ev;
                }
                TestAssert.IsTrue(followUp != null, "Follow-up event evt_bandit_hideout_found must trigger after 5 days.");

                // 执行夜袭缴获选项 -> 真实增加家族财富 +480、声望 +12、实战经验 +45
                long wealthBeforeRaid = clan.Wealth;
                int expBeforeRaid = hero.CombatExperience;
                CommandResult raidRes = session.ExecuteCommand(new ResolveWorldEventCommand(followUp.Id, "opt_raid"));
                TestAssert.IsTrue(raidRes.Success, raidRes.Message);
                TestAssert.AreEqual(wealthBeforeRaid + 480, clan.Wealth);
                TestAssert.AreEqual(expBeforeRaid + 45, hero.CombatExperience);
            }
            finally
            {
                CleanupDir(tempSaves);
            }
        }

        public void M2SocialAndEvents_SaveLoadRoundtrip_MatchesContinuousHash()
        {
            string tempSaves = CreateTempDir("m2_03_save");
            try
            {
                const int seed = 20260905;

                // 连续运行 40 天（中途触发事件链并保留预约事件）
                GameSession sCont = CreateSession(tempSaves);
                WorldState wCont = sCont.StartNewWorld(seed);
                EntityId heroIdC = wCont.PlayerProfile.ControlledCharacterId;
                CharacterRecord heroC = wCont.Characters[heroIdC];
                ActiveWorldEventRecord evC = WorldEventSystem.TriggerEvent(
                    wCont, sCont.EventCatalog.GetRequired("evt_border_caravan_raid"), heroC.RegionId, heroC.VillageId, heroC.ClanId, heroC.Id, sCont.EventBus);
                sCont.ExecuteCommand(new ResolveWorldEventCommand(evC.Id, "opt_pursue"));
                sCont.AdvanceDays(40);
                string contHash = sCont.GetWorldSummary().StateHash;

                // 分段：第 2 天存档（含未触发的预约事件、关系、性格、传记） -> 新会话读档 -> 再跑 38 天
                GameSession sA = CreateSession(tempSaves);
                WorldState wA = sA.StartNewWorld(seed);
                EntityId heroIdA = wA.PlayerProfile.ControlledCharacterId;
                CharacterRecord heroA = wA.Characters[heroIdA];
                ActiveWorldEventRecord evA = WorldEventSystem.TriggerEvent(
                    wA, sA.EventCatalog.GetRequired("evt_border_caravan_raid"), heroA.RegionId, heroA.VillageId, heroA.ClanId, heroA.Id, sA.EventBus);
                sA.ExecuteCommand(new ResolveWorldEventCommand(evA.Id, "opt_pursue"));
                sA.AdvanceDays(2);
                sA.SaveToSlot("m2_03_roundtrip");

                GameSession sB = CreateSession(tempSaves);
                sB.LoadFromSlot("m2_03_roundtrip");
                TestAssert.AreEqual(1, sB.ActiveWorld.ScheduledEvents.Count);
                TestAssert.IsTrue(sB.ActiveWorld.Relationships.Count > 0);
                sB.AdvanceDays(38);
                string resumedHash = sB.GetWorldSummary().StateHash;

                TestAssert.AreEqual(contHash, resumedHash, "M2-03 social/events save/load must match continuous run 100%.");
            }
            finally
            {
                CleanupDir(tempSaves);
            }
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
