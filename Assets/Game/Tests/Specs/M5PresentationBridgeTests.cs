using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Ports;
using Nindoryu.Application.Presentation;
using Nindoryu.Application.Queries;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Battle;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.World;
using Nindoryu.Infrastructure.Config;
using Nindoryu.Infrastructure.Persistence;

namespace Nindoryu.TestSpecs
{
    /// <summary>
    /// M5-04 纯 C# 自动化测试套件：覆盖确定性纸娃娃立绘描述、GameHudPresenter 读写分离与退订、
    /// BattlePresentationBridge 演出指令队列及发布前综合自检。
    /// </summary>
    public sealed class M5PresentationBridgeTests
    {
        private sealed class FakeHudView : IGameHudView
        {
            public int RenderCount { get; private set; }
            public GameHudSnapshotDto LastSnapshot { get; private set; }
            public CommandResult LastFeedback { get; private set; }

            public void Render(GameHudSnapshotDto snapshot)
            {
                RenderCount++;
                LastSnapshot = snapshot;
            }

            public void ShowCommandFeedback(CommandResult result)
            {
                LastFeedback = result;
            }
        }

        private sealed class FakeBattleSink : IBattlePresentationSink
        {
            public List<BattlePresentationCue> Received { get; } = new List<BattlePresentationCue>();

            public void OnCue(BattlePresentationCue cue)
            {
                Received.Add(cue);
            }
        }

        private readonly string _configDirectory;

        public M5PresentationBridgeTests(string configDirectory)
        {
            _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));
        }

        public IReadOnlyList<TestCaseResult> RunAll()
        {
            List<KeyValuePair<string, Action>> cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(nameof(PortraitDescriptorBuilder_SynthesizesDeterministicPaperDoll_ForAwakenedBloodlinesAndRogues), PortraitDescriptorBuilder_SynthesizesDeterministicPaperDoll_ForAwakenedBloodlinesAndRogues),
                new KeyValuePair<string, Action>(nameof(GameHudPresenter_SubscribesToEventBus_RefreshesReadOnlySnapshot_AndDisposesCleanly), GameHudPresenter_SubscribesToEventBus_RefreshesReadOnlySnapshot_AndDisposesCleanly),
                new KeyValuePair<string, Action>(nameof(GameHudPresenter_DispatchesCommandsAndSurfacesPermissionFailuresToView), GameHudPresenter_DispatchesCommandsAndSurfacesPermissionFailuresToView),
                new KeyValuePair<string, Action>(nameof(BattlePresentationBridge_TranslatesMoveSkillSummonAndDefeat_IntoOrderedCues), BattlePresentationBridge_TranslatesMoveSkillSummonAndDefeat_IntoOrderedCues),
                new KeyValuePair<string, Action>(nameof(BattlePresentationBridge_AutoAiFullMatch_EmitsBattleEndedCue_AndMatchesEngineOutcome), BattlePresentationBridge_AutoAiFullMatch_EmitsBattleEndedCue_AndMatchesEngineOutcome),
                new KeyValuePair<string, Action>(nameof(ReleaseSelfCheck_AllCatalogsSaveMigrationAndFullPlaythroughContract_Pass), ReleaseSelfCheck_AllCatalogsSaveMigrationAndFullPlaythroughContract_Pass)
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

        public void PortraitDescriptorBuilder_SynthesizesDeterministicPaperDoll_ForAwakenedBloodlinesAndRogues()
        {
            CharacterSheetDto eyeSheet = new CharacterSheetDto
            {
                Id = new EntityId(EntityKind.Character, 42),
                Name = "星河·影",
                LifeStage = LifeStage.Prime,
                PrimaryElement = ChakraElement.Thunder,
                BloodlineId = "bl_void_eye",
                IsBloodlineAwakened = true,
                SummonContractId = "sum_thunder_wolf",
                VillageName = "雷鸣隐村",
                PowerRank = PowerRank.S,
                IsRogue = false
            };

            PortraitAppearanceDescriptor d1 = PortraitDescriptorBuilder.Build(eyeSheet);
            PortraitAppearanceDescriptor d2 = PortraitDescriptorBuilder.Build(eyeSheet);
            TestAssert.AreEqual(d1.VisualSeed, d2.VisualSeed, "VisualSeed must be strictly deterministic.");
            TestAssert.AreEqual("StarPupil", d1.EyeStyleTag);
            TestAssert.AreEqual("ThunderAura", d1.AuraEffectTag);
            TestAssert.AreEqual("bl_void_eye", d1.BloodlineCrestId);
            TestAssert.AreEqual("sum_thunder_wolf", d1.SummonBadgeId);
            TestAssert.AreEqual("雷鸣隐村", d1.HeadbandTag);

            eyeSheet.IsRogue = true;
            PortraitAppearanceDescriptor rogueDesc = PortraitDescriptorBuilder.Build(eyeSheet);
            TestAssert.AreEqual("RogueCloak", rogueDesc.OutfitTag);
            TestAssert.AreEqual("SlashedHeadband", rogueDesc.HeadbandTag);
        }

        public void GameHudPresenter_SubscribesToEventBus_RefreshesReadOnlySnapshot_AndDisposesCleanly()
        {
            string tempDir = CreateTempDir("m5_04_hud");
            try
            {
                GameSession session = CreateSession(tempDir);
                session.StartNewWorld(20262301);
                FakeHudView view = new FakeHudView();

                using (GameHudPresenter presenter = new GameHudPresenter(session, view))
                {
                    TestAssert.AreEqual(1, view.RenderCount, "Presenter should render immediately on attach.");
                    TestAssert.IsTrue(view.LastSnapshot.HeroSheet != null);
                    TestAssert.IsTrue(view.LastSnapshot.HeroPortrait != null);
                    TestAssert.IsTrue(view.LastSnapshot.ManagedClan != null);
                    TestAssert.IsTrue(view.LastSnapshot.OrganizationCount >= 1);

                    presenter.AdvanceDays(2);
                    TestAssert.AreEqual(3, view.RenderCount, "Each DayAdvancedEvent should refresh the view.");
                    TestAssert.AreEqual(2L, view.LastSnapshot.WorldSummary.CurrentDate.TotalDays);
                }

                int countAfterDispose = view.RenderCount;
                session.AdvanceDays(3);
                TestAssert.AreEqual(countAfterDispose, view.RenderCount, "Disposed presenter must stop receiving EventBus notifications.");
            }
            finally
            {
                CleanupDir(tempDir);
            }
        }

        public void GameHudPresenter_DispatchesCommandsAndSurfacesPermissionFailuresToView()
        {
            string tempDir = CreateTempDir("m5_04_cmd");
            try
            {
                GameSession session = CreateSession(tempDir);
                WorldState world = session.StartNewWorld(20262302);
                FakeHudView view = new FakeHudView();

                using (GameHudPresenter presenter = new GameHudPresenter(session, view))
                {
                    EntityId heroId = world.PlayerProfile.ControlledCharacterId;
                    CommandResult ok = presenter.Dispatch(new SwitchViewModeCommand(PlayerViewMode.Personal, heroId));
                    TestAssert.IsTrue(ok.Success);
                    TestAssert.IsTrue(view.LastFeedback.Success);
                    TestAssert.AreEqual(PlayerViewMode.Personal, view.LastSnapshot.PlayerDashboard.CurrentViewMode);

                    EntityId unauthorizedVillageId = WorldState.SortedKeys(world.Villages)[0];
                    CommandResult denied = presenter.Dispatch(new SwitchViewModeCommand(PlayerViewMode.Village, unauthorizedVillageId));
                    TestAssert.IsFalse(denied.Success);
                    TestAssert.AreEqual("PERMISSION_DENIED", denied.ErrorCode);
                    TestAssert.IsFalse(view.LastFeedback.Success);

                    SaveManifest saved = presenter.SaveSlot("hud_quick");
                    TestAssert.IsTrue(!string.IsNullOrEmpty(saved.StateHash));
                }
            }
            finally
            {
                CleanupDir(tempDir);
            }
        }

        public void BattlePresentationBridge_TranslatesMoveSkillSummonAndDefeat_IntoOrderedCues()
        {
            JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
            GlobalBalanceConfig balance = provider.LoadGlobalBalanceConfig();
            SkillCatalog skills = provider.LoadSkillCatalog();
            TerrainCatalog terrains = provider.LoadTerrainCatalog();
            SummonCatalog summons = provider.LoadSummonCatalog();

            BattleGrid grid = new BattleGrid(10, 10, terrains, TerrainType.Plain);
            CharacterRecord owner = MakeNinja(1, "炎帝", new CoreAttributes(50, 50, 60, 50, 60, 55), ChakraElement.Flame, skills, "sum_flame_salamander",
                "sk_basic_strike", "sk_summon_contract_beast", "sk_flame_fireball");
            CharacterRecord target = MakeNinja(2, "靶子", new CoreAttributes(10, 20, 20, 20, 20, 20), ChakraElement.Gale, skills, string.Empty,
                "sk_basic_strike");

            BattleEngine engine = new BattleEngine(
                grid,
                new[]
                {
                    new BattleUnitPlacement(owner, BattleTeam.Player, new GridCoord(2, 3)),
                    new BattleUnitPlacement(target, BattleTeam.Enemy, new GridCoord(4, 3))
                },
                seed: 20262303, balance, skills, terrains, summons);

            FakeBattleSink sink = new FakeBattleSink();
            BattlePresentationBridge bridge = new BattlePresentationBridge(engine, sink);

            BattleBoardSnapshotDto snap = bridge.CaptureBoardSnapshot();
            TestAssert.AreEqual(100, snap.Tiles.Count);
            TestAssert.AreEqual(2, snap.Units.Count);

            TestAssert.IsTrue(bridge.ExecuteMoveAndEmitCues(new GridCoord(3, 3)).Success);
            TestAssert.IsTrue(bridge.ExecuteSkillAndEmitCues("sk_summon_contract_beast", new GridCoord(3, 4)).Success);
            TestAssert.IsTrue(bridge.ExecuteEndTurnAndEmitCues().Success);

            TestAssert.IsTrue(HasCue(sink.Received, BattleCueKind.TurnStarted));
            TestAssert.IsTrue(HasCue(sink.Received, BattleCueKind.UnitMoved));
            TestAssert.IsTrue(HasCue(sink.Received, BattleCueKind.SummonSpawned));

            // 确认序号严格递增
            for (int i = 1; i < sink.Received.Count; i++)
            {
                TestAssert.IsTrue(sink.Received[i].SequenceNumber > sink.Received[i - 1].SequenceNumber);
            }
        }

        public void BattlePresentationBridge_AutoAiFullMatch_EmitsBattleEndedCue_AndMatchesEngineOutcome()
        {
            JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
            GlobalBalanceConfig balance = provider.LoadGlobalBalanceConfig();
            SkillCatalog skills = provider.LoadSkillCatalog();
            TerrainCatalog terrains = provider.LoadTerrainCatalog();
            SummonCatalog summons = provider.LoadSummonCatalog();

            BattleGrid grid = new BattleGrid(10, 10, terrains, TerrainType.Plain);
            CharacterRecord p1 = MakeNinja(1, "我方甲", new CoreAttributes(55, 50, 55, 50, 60, 55), ChakraElement.Flame, skills, string.Empty, "sk_basic_strike", "sk_flame_fireball");
            CharacterRecord e1 = MakeNinja(2, "敌方乙", new CoreAttributes(25, 30, 25, 25, 30, 25), ChakraElement.Gale, skills, string.Empty, "sk_basic_strike");

            BattleEngine engine = new BattleEngine(
                grid,
                new[]
                {
                    new BattleUnitPlacement(p1, BattleTeam.Player, new GridCoord(2, 4)),
                    new BattleUnitPlacement(e1, BattleTeam.Enemy, new GridCoord(5, 4))
                },
                seed: 20262304, balance, skills, terrains, summons);

            FakeBattleSink sink = new FakeBattleSink();
            BattlePresentationBridge bridge = new BattlePresentationBridge(engine, sink);

            int guard = 0;
            while (engine.Outcome == BattleOutcome.InProgress && guard++ < 60)
            {
                bridge.RunOneAiTurnAndEmitCues();
            }

            TestAssert.AreEqual(BattleOutcome.PlayerVictory, engine.Outcome);
            TestAssert.IsTrue(HasCue(sink.Received, BattleCueKind.DamagePopup));
            TestAssert.IsTrue(HasCue(sink.Received, BattleCueKind.UnitDefeated));
            TestAssert.IsTrue(HasCue(sink.Received, BattleCueKind.BattleEnded));
            TestAssert.AreEqual(sink.Received.Count, bridge.CueHistory.Count);
        }

        public void ReleaseSelfCheck_AllCatalogsSaveMigrationAndFullPlaythroughContract_Pass()
        {
            string tempDir = CreateTempDir("m5_04_release");
            try
            {
                JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
                TestAssert.IsTrue(provider.LoadSkillCatalog().AllSkills.Count >= 25);
                TestAssert.IsTrue(provider.LoadBloodlineCatalog().AllBloodlines.Count >= 8);
                TestAssert.IsTrue(provider.LoadSummonCatalog().AllSummons.Count >= 5);
                TestAssert.IsTrue(provider.LoadWorldEventCatalog().AllTemplates.Count >= 6);
                TestAssert.IsTrue(provider.LoadMissionCatalog().AllTemplates.Count >= 8);
                TestAssert.IsTrue(provider.LoadTerrainCatalog().AllTerrains.Count >= 10);
                TestAssert.AreEqual(2, SaveMigrationPipeline.CurrentSchemaVersion);

                FileSaveStorage gz = new FileSaveStorage(tempDir, compressPayloads: true, compactJson: true);
                GameSession session = new GameSession(provider, gz);
                WorldState world = session.StartNewWorldWithHistory(20261228, provider.LoadMacroWorldGenerationConfig(), 5);
                TestAssert.AreEqual(0, world.Index.ValidateIntegrity(world).Count);

                FakeHudView view = new FakeHudView();
                using (GameHudPresenter presenter = new GameHudPresenter(session, view))
                {
                    presenter.AdvanceDays(30);
                    SaveManifest manifest = presenter.SaveSlot("release_smoke_gz");
                    TestAssert.AreEqual(2, manifest.SchemaVersion);

                    GameSession reloaded = new GameSession(provider, new FileSaveStorage(tempDir));
                    SaveLoadResult res = reloaded.LoadFromSlot("release_smoke_gz");
                    TestAssert.AreEqual(manifest.StateHash, res.World.ComputeDeterministicHash());
                    TestAssert.AreEqual(0, res.World.Index.ValidateIntegrity(res.World).Count);
                }
            }
            finally
            {
                CleanupDir(tempDir);
            }
        }

        private static bool HasCue(IReadOnlyList<BattlePresentationCue> cues, BattleCueKind kind)
        {
            for (int i = 0; i < cues.Count; i++)
            {
                if (cues[i].Kind == kind) return true;
            }
            return false;
        }

        private static CharacterRecord MakeNinja(
            long seq,
            string name,
            CoreAttributes attrs,
            ChakraElement element,
            SkillCatalog skills,
            string summonContractId,
            params string[] skillIds)
        {
            CharacterRecord c = new CharacterRecord
            {
                Id = new EntityId(EntityKind.Character, seq),
                Name = name,
                IsAlive = true,
                Attributes = attrs,
                ChakraAffinities = new ChakraAffinities(element, 60, 60, 60, 60, 60),
                SummonContractId = summonContractId ?? string.Empty
            };
            for (int i = 0; i < skillIds.Length; i++)
            {
                if (skills.TryGet(skillIds[i], out SkillConfig cfg))
                {
                    SkillLearningService.LearnSkill(c, cfg, ignorePrerequisites: true);
                }
            }
            return c;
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
