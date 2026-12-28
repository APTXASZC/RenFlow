using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Queries;
using Nindoryu.Application.Services;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Events;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.World;
using Nindoryu.Infrastructure.Config;
using Nindoryu.Infrastructure.Persistence;

namespace Nindoryu.TestSpecs
{
    /// <summary>
    /// M2-04 纯 C# 自动化测试套件：覆盖只读 UI 查询层契约、2 游戏年垂直切片全链路验收、确定性复现与读档重绑定。
    /// </summary>
    public sealed class M2VerticalSliceTests
    {
        private readonly string _configDirectory;

        public M2VerticalSliceTests(string configDirectory)
        {
            _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));
        }

        public IReadOnlyList<TestCaseResult> RunAll()
        {
            List<KeyValuePair<string, Action>> cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(nameof(WorldQueryService_ReturnsCompleteDetachedDtos_ForHeroClanBoardAndEvents), WorldQueryService_ReturnsCompleteDetachedDtos_ForHeroClanBoardAndEvents),
                new KeyValuePair<string, Action>(nameof(MvpPlaythrough_TwoFullGameYears_ExercisesAllSystemsCleanlyWithZeroIntegrityErrors), MvpPlaythrough_TwoFullGameYears_ExercisesAllSystemsCleanlyWithZeroIntegrityErrors),
                new KeyValuePair<string, Action>(nameof(MvpPlaythrough_SameSeed_Produces100PercentIdentical1YearHash), MvpPlaythrough_SameSeed_Produces100PercentIdentical1YearHash),
                new KeyValuePair<string, Action>(nameof(GameSession_QueriesRebindCleanly_AfterSaveAndLoad), GameSession_QueriesRebindCleanly_AfterSaveAndLoad)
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

        public void WorldQueryService_ReturnsCompleteDetachedDtos_ForHeroClanBoardAndEvents()
        {
            string tempSaves = CreateTempDir("m2_04_queries");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261101);
                WorldSummaryDto summary = session.GetWorldSummary();

                TestAssert.IsTrue(session.Queries != null, "GameSession.Queries must be initialized after StartNewWorld.");

                CharacterSheetDto hero = session.Queries.GetCharacterSheet(summary.ControlledCharacterId);
                TestAssert.IsTrue(hero != null, "Hero CharacterSheetDto should not be null.");
                TestAssert.IsTrue(!string.IsNullOrEmpty(hero.Name), "Hero Name should be populated.");
                TestAssert.IsTrue(!string.IsNullOrEmpty(hero.ClanName), "Hero ClanName should be populated.");
                TestAssert.IsTrue(!string.IsNullOrEmpty(hero.VillageName), "Hero VillageName should be populated.");
                TestAssert.IsTrue(hero.MaxHp > 0 && hero.PowerScore > 0, "Hero derived combat stats and power score should be positive.");
                TestAssert.IsTrue(hero.Biography.Count > 0, "Hero biography should contain origin entry.");
                TestAssert.AreEqual(hero.Body + hero.Agility + hero.Mind + hero.Perception + hero.ChakraPool + hero.ChakraControl, hero.AttributeSum);

                // 确保集合只读且与领域状态解耦
                TestAssert.Throws<NotSupportedException>(() => ((IList<BiographyEntryDto>)hero.Biography).Clear());

                ClanDashboardDto clan = session.Queries.GetClanDashboard(hero.ClanId);
                TestAssert.IsTrue(clan != null, "ClanDashboardDto should not be null.");
                TestAssert.IsTrue(clan.AliveMemberCount > 0 && clan.Members.Count == clan.MemberCount, "Clan dashboard member counts must match.");
                TestAssert.Throws<NotSupportedException>(() => ((IList<CharacterBriefDto>)clan.Members).Clear());

                IReadOnlyList<MissionBoardItemDto> board = session.Queries.GetVillageMissionBoard(hero.VillageId);
                TestAssert.IsTrue(board.Count > 0, "Village mission board should contain generated missions.");

                // 验证待处理事件 DTO 查询
                EntityId regionId = WorldState.SortedKeys(world.Regions)[0];
                ActiveWorldEventRecord ev = WorldEventSystem.TriggerEvent(
                    world,
                    session.EventCatalog.GetRequired("evt_border_caravan_raid"),
                    regionId,
                    hero.VillageId,
                    hero.ClanId,
                    hero.Id,
                    session.EventBus);
                TestAssert.IsTrue(ev != null, "TriggerEvent should succeed.");

                IReadOnlyList<PendingWorldEventDto> events = session.Queries.GetUnresolvedEvents();
                TestAssert.AreEqual(1, events.Count, "Should return 1 unresolved world event.");
                TestAssert.AreEqual("evt_border_caravan_raid", events[0].TemplateId);
                TestAssert.IsTrue(events[0].Options.Count >= 2, "Pending event DTO should expose decision options.");
                TestAssert.IsTrue(events[0].Options[0].HasFollowUp, "Option 0 (opt_pursue) should indicate follow-up chain.");

                // 验证历史记录 DTO
                IReadOnlyList<HistoryEntryDto> history = session.Queries.GetRecentHistory(10);
                TestAssert.IsTrue(history.Count > 0, "Recent history should contain founding event.");

                // 未知 ID 安全返回 null
                TestAssert.IsTrue(session.Queries.GetCharacterSheet(EntityId.None) == null, "Unknown character ID should return null.");
                TestAssert.IsTrue(session.Queries.GetClanDashboard(EntityId.None) == null, "Unknown clan ID should return null.");
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void MvpPlaythrough_TwoFullGameYears_ExercisesAllSystemsCleanlyWithZeroIntegrityErrors()
        {
            string tempSaves = CreateTempDir("m2_04_mvp_2yr");
            try
            {
                MvpPlaythroughService service = new MvpPlaythroughService();
                MvpPlaythroughReport report = service.RunPlaythrough(
                    new JsonConfigProvider(_configDirectory),
                    new FileSaveStorage(tempSaves),
                    seed: 20261228,
                    years: 2,
                    verifyMidSaveReload: true);

                TestAssert.AreEqual(720, report.DaysSimulated, "Two-year playthrough must simulate 720 days.");
                TestAssert.AreEqual(0, report.IntegrityErrorCount, "World integrity must have zero errors after 2 years.");
                TestAssert.IsTrue(report.MidRunSaveReloadMatched, "Mid-run save/reload state hash must match 100%.");
                TestAssert.IsTrue(report.MissionsDispatched > 0, "Should dispatch missions during 2-year playthrough.");
                TestAssert.IsTrue(report.MissionsCompleted > 0, "Should complete missions during 2-year playthrough.");
                TestAssert.IsTrue(report.ManualBattlesPlayed > 0, "Should exercise manual SRPG mission battle pipeline.");
                TestAssert.IsTrue(report.TrainingTasksQueued > 0, "Should queue clan training tasks.");
                TestAssert.IsTrue(report.EventsResolved > 0, "Should resolve world events.");
                TestAssert.IsTrue(report.HeroEndAttrSum > report.HeroStartAttrSum, "Hero attributes should grow over 2 years.");
                TestAssert.IsTrue(report.HeroEndPowerScore > report.HeroStartPowerScore, "Hero power score should grow over 2 years.");
                TestAssert.IsTrue(report.HeroBiographyCount >= 2, "Hero biography should accumulate milestone entries.");
                TestAssert.IsTrue(report.WorldHistoryCount > 1, "World history log should record events over 2 years.");
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void MvpPlaythrough_SameSeed_Produces100PercentIdentical1YearHash()
        {
            string tempSavesA = CreateTempDir("m2_04_det_a");
            string tempSavesB = CreateTempDir("m2_04_det_b");
            try
            {
                MvpPlaythroughService service = new MvpPlaythroughService();
                MvpPlaythroughReport runA = service.RunPlaythrough(
                    new JsonConfigProvider(_configDirectory),
                    new FileSaveStorage(tempSavesA),
                    seed: 20261229,
                    years: 1,
                    verifyMidSaveReload: true);

                MvpPlaythroughReport runB = service.RunPlaythrough(
                    new JsonConfigProvider(_configDirectory),
                    new FileSaveStorage(tempSavesB),
                    seed: 20261229,
                    years: 1,
                    verifyMidSaveReload: false);

                TestAssert.IsTrue(runA.MidRunSaveReloadMatched, "Run A mid-run save/reload must match.");
                TestAssert.AreEqual(runA.FinalStateHash, runB.FinalStateHash, "Identical seed with vs without mid-run reload must produce identical 1-year state hash.");
                TestAssert.AreEqual(runA.MissionsCompleted, runB.MissionsCompleted);
                TestAssert.AreEqual(runA.EventsResolved, runB.EventsResolved);
                TestAssert.AreEqual(runA.HeroEndAttrSum, runB.HeroEndAttrSum);
            }
            finally
            {
                DeleteDirQuietly(tempSavesA);
                DeleteDirQuietly(tempSavesB);
            }
        }

        public void GameSession_QueriesRebindCleanly_AfterSaveAndLoad()
        {
            string tempSaves = CreateTempDir("m2_04_rebind");
            try
            {
                GameSession session = CreateSession(tempSaves);
                session.StartNewWorld(20261102);

                EntityId heroId = session.GetWorldSummary().ControlledCharacterId;
                CharacterSheetDto beforeHero = session.Queries.GetCharacterSheet(heroId);
                CommandResult trainRes = session.ExecuteCommand(
                    new EnqueueTrainingCommand(heroId, new TrainingTask(TrainingType.BodyConditioning, 2, TrainingIntensity.Normal), beforeHero.ClanId));
                TestAssert.IsTrue(trainRes.Success, "Should enqueue hero training.");
                session.AdvanceDays(5);

                string expectedHash = session.GetWorldSummary().StateHash;
                CharacterSheetDto afterAdvanceHero = session.Queries.GetCharacterSheet(heroId);
                session.SaveToSlot("rebind_slot");

                GameSession reloaded = CreateSession(tempSaves);
                TestAssert.IsTrue(reloaded.Queries == null, "New session without world should have null Queries.");

                reloaded.LoadFromSlot("rebind_slot");
                TestAssert.IsTrue(reloaded.Queries != null, "Queries must rebind automatically after LoadFromSlot.");

                CharacterSheetDto reloadedHero = reloaded.Queries.GetCharacterSheet(heroId);
                TestAssert.AreEqual(expectedHash, reloaded.GetWorldSummary().StateHash);
                TestAssert.AreEqual(afterAdvanceHero.Name, reloadedHero.Name);
                TestAssert.AreEqual(afterAdvanceHero.AttributeSum, reloadedHero.AttributeSum);
                TestAssert.AreEqual(afterAdvanceHero.Wealth, reloadedHero.Wealth);
                TestAssert.AreEqual(afterAdvanceHero.Biography.Count, reloadedHero.Biography.Count);
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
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
