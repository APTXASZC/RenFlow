using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Ports;
using Nindoryu.Core.Common;
using Nindoryu.Core.EventBus;
using Nindoryu.Core.GameTime;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.World;
using Nindoryu.Infrastructure.Config;
using Nindoryu.Infrastructure.Persistence;
using Nindoryu.Infrastructure.Serialization;

namespace Nindoryu.TestSpecs
{
    public sealed class TestCaseResult
    {
        public string Name { get; }
        public bool Passed { get; }
        public long ElapsedMs { get; }
        public string ErrorMessage { get; }

        public TestCaseResult(string name, bool passed, long elapsedMs, string errorMessage)
        {
            Name = name;
            Passed = passed;
            ElapsedMs = elapsedMs;
            ErrorMessage = errorMessage ?? string.Empty;
        }
    }

    public static class TestAssert
    {
        public static void IsTrue(bool condition, string message = "Expected true.")
        {
            if (!condition) throw new Exception("Assertion failed: " + message);
        }

        public static void IsFalse(bool condition, string message = "Expected false.")
        {
            if (condition) throw new Exception("Assertion failed: " + message);
        }

        public static void AreEqual<T>(T expected, T actual, string message = "")
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new Exception(
                    "Assertion failed: " + message +
                    " Expected=<" + expected + ">, Actual=<" + actual + ">");
            }
        }

        public static void AreNotEqual<T>(T unexpected, T actual, string message = "")
        {
            if (EqualityComparer<T>.Default.Equals(unexpected, actual))
            {
                throw new Exception("Assertion failed: " + message + " Expected values to differ, both=<" + actual + ">");
            }
        }

        public static void Throws<TException>(Action action, string message = "") where TException : Exception
        {
            try
            {
                action();
            }
            catch (TException)
            {
                return;
            }
            catch (Exception ex)
            {
                throw new Exception(
                    "Assertion failed: " + message +
                    " Expected exception " + typeof(TException).Name + ", but got " + ex.GetType().Name + ": " + ex.Message);
            }

            throw new Exception("Assertion failed: " + message + " Expected exception " + typeof(TException).Name + ", but none was thrown.");
        }
    }

    /// <summary>
    /// M0 基础设施阶段纯 C# 自动化测试套件，由 HeadlessRunner 与 Unity EditMode 共同执行。
    /// </summary>
    public sealed class M0FoundationTests
    {
        private readonly string _configDirectory;

        public M0FoundationTests(string configDirectory)
        {
            _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));
        }

        public IReadOnlyList<TestCaseResult> RunAll()
        {
            List<KeyValuePair<string, Action>> cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(nameof(EntityId_RoundTrip_And_DeterministicOrdering), EntityId_RoundTrip_And_DeterministicOrdering),
                new KeyValuePair<string, Action>(nameof(GameDate_Calendar_And_TickScheduler_ExactCounts), GameDate_Calendar_And_TickScheduler_ExactCounts),
                new KeyValuePair<string, Action>(nameof(DeterministicRng_Reproducibility_Snapshot_And_SubStreams), DeterministicRng_Reproducibility_Snapshot_And_SubStreams),
                new KeyValuePair<string, Action>(nameof(EventBus_DispatchOrder_And_SafeUnsubscribeDuringPublish), EventBus_DispatchOrder_And_SafeUnsubscribeDuringPublish),
                new KeyValuePair<string, Action>(nameof(JsonDom_RoundTrip_Unicode_Int64_And_MalformedRejection), JsonDom_RoundTrip_Unicode_Int64_And_MalformedRejection),
                new KeyValuePair<string, Action>(nameof(JsonConfigProvider_LoadsAndValidatesProjectConfigs), JsonConfigProvider_LoadsAndValidatesProjectConfigs),
                new KeyValuePair<string, Action>(nameof(WorldGenerator_SameSeedIdentical_DifferentSeedDistinct_IntegrityValid), WorldGenerator_SameSeedIdentical_DifferentSeedDistinct_IntegrityValid),
                new KeyValuePair<string, Action>(nameof(CommandDispatcher_EnforcesPermissions_And_MutatesCleanly), CommandDispatcher_EnforcesPermissions_And_MutatesCleanly),
                new KeyValuePair<string, Action>(nameof(SaveAndLoad_360DayRoundtrip_MatchesContinuous720DayRun_ExactHash), SaveAndLoad_360DayRoundtrip_MatchesContinuous720DayRun_ExactHash),
                new KeyValuePair<string, Action>(nameof(SaveStorage_DetectsTampering_And_SupportsMigrationPipeline), SaveStorage_DetectsTampering_And_SupportsMigrationPipeline),
                new KeyValuePair<string, Action>(nameof(SaveStorage_AtomicOverwrite_ListsAndDeletesSlots), SaveStorage_AtomicOverwrite_ListsAndDeletesSlots)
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

        public void EntityId_RoundTrip_And_DeterministicOrdering()
        {
            IdGenerator gen = new IdGenerator();
            EntityId c1 = gen.Next(EntityKind.Character);
            EntityId c2 = gen.Next(EntityKind.Character);
            EntityId v1 = gen.Next(EntityKind.Village);

            TestAssert.AreEqual("CHR_000001", c1.ToString());
            TestAssert.AreEqual("CHR_000002", c2.ToString());
            TestAssert.AreEqual("VLG_000001", v1.ToString());
            TestAssert.AreEqual(c1, EntityId.Parse("CHR_000001"));
            TestAssert.AreEqual(EntityId.None, EntityId.Parse("NONE"));
            TestAssert.IsFalse(EntityId.TryParse("BAD_FORMAT", out _));
            TestAssert.IsTrue(v1 < c1, "Village kind should sort before Character kind.");
            TestAssert.IsTrue(c1 < c2, "Sequence 1 should sort before Sequence 2.");

            Dictionary<EntityKind, long> counters = gen.ExportCounters();
            IdGenerator restored = new IdGenerator();
            restored.RestoreCounters(counters);
            TestAssert.AreEqual("CHR_000003", restored.Next(EntityKind.Character).ToString());
        }

        public void GameDate_Calendar_And_TickScheduler_ExactCounts()
        {
            GameDate start = GameDate.FromYmd(1, 1, 1);
            TestAssert.AreEqual(0L, start.TotalDays);
            TestAssert.AreEqual("Y001-M01-D01", start.ToString());

            TickScheduler scheduler = new TickScheduler(start);
            int dailyCount = 0;
            int monthlyCount = 0;
            int yearlyCount = 0;
            List<string> orderTrace = new List<string>();

            scheduler.Register(new TestTickListener(20, TickGranularity.Daily, _ =>
            {
                dailyCount++;
                if (orderTrace.Count < 4) orderTrace.Add("D20");
            }));
            scheduler.Register(new TestTickListener(10, TickGranularity.Daily, _ =>
            {
                if (orderTrace.Count < 4) orderTrace.Add("D10");
            }));
            scheduler.Register(new TestTickListener(10, TickGranularity.Monthly, _ => monthlyCount++));
            scheduler.Register(new TestTickListener(10, TickGranularity.Yearly, _ => yearlyCount++));

            scheduler.AdvanceDays(360);

            TestAssert.AreEqual(360, dailyCount, "Daily ticks in 1 year");
            TestAssert.AreEqual(12, monthlyCount, "Monthly ticks in 1 year");
            TestAssert.AreEqual(1, yearlyCount, "Yearly ticks in 1 year");
            TestAssert.AreEqual("Y002-M01-D01", scheduler.CurrentDate.ToString());
            TestAssert.AreEqual("D10", orderTrace[0], "Lower Order must execute first.");
            TestAssert.AreEqual("D20", orderTrace[1], "Higher Order must execute second.");
        }

        public void DeterministicRng_Reproducibility_Snapshot_And_SubStreams()
        {
            DeterministicRng a = new DeterministicRng(123456);
            DeterministicRng b = new DeterministicRng(123456);

            for (int i = 0; i < 200; i++)
            {
                TestAssert.AreEqual(a.NextUInt64(), b.NextUInt64(), "Same seed must match at step " + i);
            }

            RngStateSnapshot snap = a.CaptureState();
            DeterministicRng restored = new DeterministicRng(snap);
            for (int i = 0; i < 200; i++)
            {
                TestAssert.AreEqual(a.NextInt(-100, 500), restored.NextInt(-100, 500), "Restored RNG must match at step " + i);
            }

            EntityId entityA = new EntityId(EntityKind.Character, 1);
            EntityId entityB = new EntityId(EntityKind.Character, 2);
            ulong bFirst = DeterministicRng.DeriveSubStream(999, entityB, 42, 77u).NextUInt64();
            ulong aSecond = DeterministicRng.DeriveSubStream(999, entityA, 42, 77u).NextUInt64();
            ulong aFirst = DeterministicRng.DeriveSubStream(999, entityA, 42, 77u).NextUInt64();
            ulong bSecond = DeterministicRng.DeriveSubStream(999, entityB, 42, 77u).NextUInt64();

            TestAssert.AreEqual(aFirst, aSecond, "Sub-stream must be order-independent for entityA");
            TestAssert.AreEqual(bFirst, bSecond, "Sub-stream must be order-independent for entityB");
            TestAssert.AreNotEqual(aFirst, bFirst, "Different entities must yield distinct sub-streams");
        }

        public void EventBus_DispatchOrder_And_SafeUnsubscribeDuringPublish()
        {
            EventBus bus = new EventBus();
            List<string> trace = new List<string>();
            IDisposable sub1 = null;

            sub1 = bus.Subscribe<DayAdvancedEvent>(_ =>
            {
                trace.Add("H1");
                sub1.Dispose();
            });
            bus.Subscribe<DayAdvancedEvent>(_ => trace.Add("H2"));

            bus.Publish(new DayAdvancedEvent(new GameDate(1)));
            bus.Publish(new DayAdvancedEvent(new GameDate(2)));

            TestAssert.AreEqual(3, trace.Count);
            TestAssert.AreEqual("H1", trace[0]);
            TestAssert.AreEqual("H2", trace[1]);
            TestAssert.AreEqual("H2", trace[2]);
        }

        public void JsonDom_RoundTrip_Unicode_Int64_And_MalformedRejection()
        {
            JsonObject obj = new JsonObject()
                .Set("title", "忍道流\n\"暗部\"\\测试")
                .Set("maxInt64", long.MaxValue)
                .Set("minInt64", long.MinValue)
                .Set("ratio", 1.15)
                .Set("flag", true)
                .Set("empty", JsonValue.Null)
                .Set("items", new List<JsonValue> { new JsonValue(1), new JsonValue("炎") });

            string serialized = obj.ToJsonString(true);
            JsonObject parsed = JsonValue.Parse(serialized).AsObject();

            TestAssert.AreEqual("忍道流\n\"暗部\"\\测试", parsed.GetRequiredString("title"));
            TestAssert.AreEqual(long.MaxValue, parsed.GetRequiredLong("maxInt64"));
            TestAssert.AreEqual(long.MinValue, parsed.GetRequiredLong("minInt64"));
            TestAssert.AreEqual(1.15, parsed.GetRequiredDouble("ratio"));
            TestAssert.IsTrue(parsed.GetRequiredBool("flag"));
            TestAssert.IsTrue(parsed["empty"].IsNull);
            TestAssert.AreEqual("炎", parsed.GetRequiredArray("items")[1].AsString());

            TestAssert.Throws<FormatException>(() => JsonValue.Parse("{bad json"));
            TestAssert.Throws<FormatException>(() => JsonValue.Parse("{\"a\": 1} trailing"));
        }

        public void JsonConfigProvider_LoadsAndValidatesProjectConfigs()
        {
            JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
            WorldGenerationConfig worldCfg = provider.LoadWorldGenerationConfig();
            GlobalBalanceConfig balanceCfg = provider.LoadGlobalBalanceConfig();

            TestAssert.AreEqual(1, worldCfg.SchemaVersion);
            TestAssert.IsTrue(worldCfg.VillageCount >= 1);
            TestAssert.AreEqual(100, balanceCfg.DefenseConstantC);
            TestAssert.AreEqual(30, balanceCfg.DaysPerMonth);

            string tempDir = CreateTempDir("cfg_bad_ver");
            try
            {
                File.WriteAllText(Path.Combine(tempDir, "world_defaults.json"), "{\"schemaVersion\": 99}", Encoding.UTF8);
                JsonConfigProvider badProvider = new JsonConfigProvider(tempDir);
                TestAssert.Throws<InvalidDataException>(() => badProvider.LoadWorldGenerationConfig());
            }
            finally
            {
                CleanupDir(tempDir);
            }
        }

        public void WorldGenerator_SameSeedIdentical_DifferentSeedDistinct_IntegrityValid()
        {
            JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
            WorldGenerationConfig worldCfg = provider.LoadWorldGenerationConfig();
            GlobalBalanceConfig balanceCfg = provider.LoadGlobalBalanceConfig();
            WorldGenerator generator = new WorldGenerator();

            WorldState w1 = generator.Generate(424242, worldCfg, balanceCfg);
            WorldState w2 = generator.Generate(424242, worldCfg, balanceCfg);
            WorldState w3 = generator.Generate(999999, worldCfg, balanceCfg);

            TestAssert.AreEqual(w1.ComputeDeterministicHash(), w2.ComputeDeterministicHash(), "Same seed must produce identical world hash");
            TestAssert.AreNotEqual(w1.ComputeDeterministicHash(), w3.ComputeDeterministicHash(), "Different seeds must diverge");
            TestAssert.AreEqual(0, w1.Index.ValidateIntegrity(w1).Count);

            int expectedChars = worldCfg.VillageCount * worldCfg.ClansPerVillage * worldCfg.InitialMembersPerClan;
            TestAssert.AreEqual(expectedChars, w1.Characters.Count);

            List<EntityId> clanIds = WorldState.SortedKeys(w1.Clans);
            TestAssert.AreEqual(worldCfg.InitialMembersPerClan, w1.Index.GetClanMembers(clanIds[0]).Count);
        }

        public void CommandDispatcher_EnforcesPermissions_And_MutatesCleanly()
        {
            string tempSaves = CreateTempDir("cmd_saves");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(777);

                List<EntityId> clanIds = WorldState.SortedKeys(world.Clans);
                List<EntityId> villageIds = WorldState.SortedKeys(world.Villages);
                EntityId ownClanId = clanIds[0];
                EntityId otherClanId = clanIds[1];
                EntityId villageId = villageIds[0];

                IReadOnlyList<EntityId> ownMembers = world.Index.GetClanMembers(ownClanId);
                EntityId ownMemberId = ownMembers[1];
                EntityId otherMemberId = world.Index.GetClanMembers(otherClanId)[0];

                long clanWealthBefore = world.Clans[ownClanId].Wealth;
                long memberWealthBefore = world.Characters[ownMemberId].Wealth;

                // 持有权限的家族命令应成功
                CommandResult okAllowance = session.ExecuteCommand(new GrantClanAllowanceCommand(ownClanId, ownMemberId, 200));
                TestAssert.IsTrue(okAllowance.Success, okAllowance.Message);
                TestAssert.AreEqual(clanWealthBefore - 200, world.Clans[ownClanId].Wealth);
                TestAssert.AreEqual(memberWealthBefore + 200, world.Characters[ownMemberId].Wealth);

                // 尝试给其他忍族发津贴 -> 必须被权限守卫拦截
                CommandResult deniedClan = session.ExecuteCommand(new GrantClanAllowanceCommand(otherClanId, otherMemberId, 100));
                TestAssert.IsFalse(deniedClan.Success);
                TestAssert.AreEqual("PERMISSION_DENIED", deniedClan.ErrorCode);

                // 尝试给非本族成员发津贴 -> 业务规则拒绝
                CommandResult wrongMember = session.ExecuteCommand(new GrantClanAllowanceCommand(ownClanId, otherMemberId, 100));
                TestAssert.IsFalse(wrongMember.Success);
                TestAssert.AreEqual("NOT_CLAN_MEMBER", wrongMember.ErrorCode);

                // 尝试切换到未获授权的忍村视角 -> 必须被拒绝
                CommandResult deniedVillageView = session.ExecuteCommand(new SwitchViewModeCommand(PlayerViewMode.Village, villageId));
                TestAssert.IsFalse(deniedVillageView.Success);
                TestAssert.AreEqual("PERMISSION_DENIED", deniedVillageView.ErrorCode);

                // 切换到个人视角 -> 成功且触发事件
                int viewEvents = 0;
                session.EventBus.Subscribe<ViewModeChangedEvent>(_ => viewEvents++);
                CommandResult okPersonalView = session.ExecuteCommand(
                    new SwitchViewModeCommand(PlayerViewMode.Personal, world.PlayerProfile.ControlledCharacterId));
                TestAssert.IsTrue(okPersonalView.Success);
                TestAssert.AreEqual(PlayerViewMode.Personal, world.PlayerProfile.CurrentViewMode);
                TestAssert.AreEqual(1, viewEvents);
            }
            finally
            {
                CleanupDir(tempSaves);
            }
        }

        public void SaveAndLoad_360DayRoundtrip_MatchesContinuous720DayRun_ExactHash()
        {
            string tempSaves = CreateTempDir("determinism_720");
            try
            {
                const int seed = 20261228;

                // 连续运行 720 天
                GameSession continuousSession = CreateSession(tempSaves);
                continuousSession.StartNewWorld(seed);
                continuousSession.AdvanceDays(720);
                string continuousHash = continuousSession.GetWorldSummary().StateHash;

                // 分段运行：360 天 -> 存档 -> 全新 Session 读档 -> 再跑 360 天
                GameSession splitSessionA = CreateSession(tempSaves);
                splitSessionA.StartNewWorld(seed);
                splitSessionA.AdvanceDays(360);
                SaveManifest savedManifest = splitSessionA.SaveToSlot("slot_year1");
                TestAssert.AreEqual(360L, savedManifest.CurrentDay);

                GameSession splitSessionB = CreateSession(tempSaves);
                SaveLoadResult loaded = splitSessionB.LoadFromSlot("slot_year1");
                TestAssert.AreEqual(savedManifest.StateHash, loaded.Manifest.StateHash);
                splitSessionB.AdvanceDays(360);
                string resumedHash = splitSessionB.GetWorldSummary().StateHash;

                TestAssert.AreEqual(continuousHash, resumedHash, "360d save + reload + 360d must exactly match continuous 720d hash.");
                TestAssert.AreEqual(continuousSession.ActiveWorld.HistoryLog.Count, splitSessionB.ActiveWorld.HistoryLog.Count);
            }
            finally
            {
                CleanupDir(tempSaves);
            }
        }

        public void SaveStorage_DetectsTampering_And_SupportsMigrationPipeline()
        {
            string tempSaves = CreateTempDir("tamper_migrate");
            try
            {
                GameSession session = CreateSession(tempSaves);
                session.StartNewWorld(8888);
                session.AdvanceDays(35);
                session.SaveToSlot("integrity_slot");

                // 1) 篡改实体存档，未改写 manifest hash -> 读档必须检测并抛出 InvalidDataException
                string entitiesPath = Path.Combine(tempSaves, "integrity_slot", "entities.json");
                JsonObject entitiesObj = JsonValue.Parse(File.ReadAllText(entitiesPath, Encoding.UTF8)).AsObject();
                entitiesObj.GetRequiredArray("clans")[0].AsObject().Set("wealth", 987654321L);
                File.WriteAllText(entitiesPath, entitiesObj.ToJsonString(true), new UTF8Encoding(false));

                FileSaveStorage storage = new FileSaveStorage(tempSaves);
                TestAssert.Throws<InvalidDataException>(() => storage.Load("integrity_slot"), "Tampered save must fail hash verification.");

                // 2) 测试版本迁移管线：模拟旧版 schemaVersion = 0 并注入迁移器 v0 -> v1
                session.SaveToSlot("migrate_slot");
                string manifestPath = Path.Combine(tempSaves, "migrate_slot", "manifest.json");
                JsonObject oldManifest = JsonValue.Parse(File.ReadAllText(manifestPath, Encoding.UTF8)).AsObject();
                oldManifest.Set("schemaVersion", 0);
                File.WriteAllText(manifestPath, oldManifest.ToJsonString(true), new UTF8Encoding(false));

                SaveMigrationPipeline pipeline = new SaveMigrationPipeline();
                bool migrationExecuted = false;
                pipeline.Register(new TestV0ToV1Migration(() => migrationExecuted = true));

                FileSaveStorage migratingStorage = new FileSaveStorage(tempSaves, pipeline);
                SaveLoadResult migratedResult = migratingStorage.Load("migrate_slot");
                TestAssert.IsTrue(migrationExecuted, "Migration v0 -> v1 should have executed.");
                TestAssert.AreEqual(0, migratedResult.MigratedFromVersion);
                TestAssert.AreEqual(SaveMigrationPipeline.CurrentSchemaVersion, migratedResult.Manifest.SchemaVersion);
            }
            finally
            {
                CleanupDir(tempSaves);
            }
        }

        public void SaveStorage_AtomicOverwrite_ListsAndDeletesSlots()
        {
            string tempSaves = CreateTempDir("atomic_slots");
            try
            {
                FileSaveStorage storage = new FileSaveStorage(tempSaves);
                GameSession session = new GameSession(new JsonConfigProvider(_configDirectory), storage);
                session.StartNewWorld(555);

                session.AdvanceDays(10);
                SaveManifest first = session.SaveToSlot("slot_a");
                session.AdvanceDays(20);
                SaveManifest second = session.SaveToSlot("slot_a");

                TestAssert.AreEqual(10L, first.CurrentDay);
                TestAssert.AreEqual(30L, second.CurrentDay);

                // 确认无残留 .staging / .backup 临时目录
                string[] allDirs = Directory.GetDirectories(tempSaves);
                TestAssert.AreEqual(1, allDirs.Length, "Atomic save must leave no leftover staging/backup directories.");

                IReadOnlyList<SaveManifest> slots = storage.ListSlots();
                TestAssert.AreEqual(1, slots.Count);
                TestAssert.AreEqual("slot_a", slots[0].SlotName);
                TestAssert.AreEqual(30L, slots[0].CurrentDay);

                TestAssert.IsTrue(storage.DeleteSlot("slot_a"));
                TestAssert.AreEqual(0, storage.ListSlots().Count);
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
            string path = Path.Combine(Path.GetTempPath(), "nindoryu_test_" + prefix + "_" + Guid.NewGuid().ToString("N"));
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

        private sealed class TestTickListener : ITickListener
        {
            private readonly Action<GameDate> _action;
            public int Order { get; }
            public TickGranularity Granularity { get; }

            public TestTickListener(int order, TickGranularity granularity, Action<GameDate> action)
            {
                Order = order;
                Granularity = granularity;
                _action = action;
            }

            public void OnTick(GameDate currentDate) => _action(currentDate);
        }

        private sealed class TestV0ToV1Migration : ISaveMigration
        {
            private readonly Action _onMigrate;
            public int FromVersion => 0;
            public int ToVersion => 1;

            public TestV0ToV1Migration(Action onMigrate)
            {
                _onMigrate = onMigrate;
            }

            public void Migrate(SaveDocumentBundle bundle)
            {
                _onMigrate();
            }
        }
    }
}
