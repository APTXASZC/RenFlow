using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Services;
using Nindoryu.Domain.Configs;
using Nindoryu.Infrastructure.Config;
using Nindoryu.Infrastructure.Persistence;

namespace Nindoryu.TestSpecs
{
    /// <summary>
    /// M4-04 纯 C# 自动化测试套件：覆盖 GZip 紧凑存档压缩与透明读取、大世界性能/完整性压测及跨年确定性。
    /// </summary>
    public sealed class M4MacroBenchmarkTests
    {
        private readonly string _configDirectory;

        public M4MacroBenchmarkTests(string configDirectory)
        {
            _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));
        }

        public IReadOnlyList<TestCaseResult> RunAll()
        {
            List<KeyValuePair<string, Action>> cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(nameof(FileSaveStorage_CompressedGzipMode_ShrinksMacroSaveSignificantly_AndLoadsIdenticallyToPlain), FileSaveStorage_CompressedGzipMode_ShrinksMacroSaveSignificantly_AndLoadsIdenticallyToPlain),
                new KeyValuePair<string, Action>(nameof(FileSaveStorage_TransparentLoader_ReadsBothPlainAndCompressedSlots), FileSaveStorage_TransparentLoader_ReadsBothPlainAndCompressedSlots),
                new KeyValuePair<string, Action>(nameof(MacroWorld_20YrHistoryPlus5YrLiveSim_PassesPerformanceIntegrityAndReloadBudgets), MacroWorld_20YrHistoryPlus5YrLiveSim_PassesPerformanceIntegrityAndReloadBudgets),
                new KeyValuePair<string, Action>(nameof(MacroWorld_SameSeed_Produces100PercentIdenticalMultiYearHash), MacroWorld_SameSeed_Produces100PercentIdenticalMultiYearHash)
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

        public void FileSaveStorage_CompressedGzipMode_ShrinksMacroSaveSignificantly_AndLoadsIdenticallyToPlain()
        {
            string plainDir = CreateTempDir("m4_04_plain");
            string gzipDir = CreateTempDir("m4_04_gzip");
            try
            {
                JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
                WorldGenerationConfig macro = provider.LoadMacroWorldGenerationConfig();
                FileSaveStorage plainStorage = new FileSaveStorage(plainDir);
                FileSaveStorage gzipStorage = new FileSaveStorage(gzipDir, compressPayloads: true, compactJson: true);

                GameSession session = new GameSession(provider, plainStorage);
                session.StartNewWorldWithHistory(20262001, macro, historyYears: 5);
                string expectedHash = session.GetWorldSummary().StateHash;

                plainStorage.Save("slot_plain", session.ActiveWorld, GameSession.CurrentGameVersion);
                gzipStorage.Save("slot_gzip", session.ActiveWorld, GameSession.CurrentGameVersion);

                long plainBytes = plainStorage.GetSlotSizeBytes("slot_plain");
                long gzipBytes = gzipStorage.GetSlotSizeBytes("slot_gzip");
                double savingsRatio = 1.0 - ((double)gzipBytes / plainBytes);

                TestAssert.IsTrue(plainBytes > 0 && gzipBytes > 0);
                TestAssert.IsTrue(savingsRatio >= 0.60,
                    "GZip compact save should shrink macro save by at least 60% (actual=" + (savingsRatio * 100.0).ToString("F1") + "%).");

                GameSession reloaded = new GameSession(provider, gzipStorage);
                reloaded.LoadFromSlot("slot_gzip");
                TestAssert.AreEqual(expectedHash, reloaded.GetWorldSummary().StateHash);
            }
            finally
            {
                DeleteDirQuietly(plainDir);
                DeleteDirQuietly(gzipDir);
            }
        }

        public void FileSaveStorage_TransparentLoader_ReadsBothPlainAndCompressedSlots()
        {
            string mixedDir = CreateTempDir("m4_04_mixed");
            try
            {
                JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
                FileSaveStorage plainWriter = new FileSaveStorage(mixedDir, compressPayloads: false);
                FileSaveStorage gzipWriter = new FileSaveStorage(mixedDir, compressPayloads: true, compactJson: true);

                GameSession session = new GameSession(provider, plainWriter);
                session.StartNewWorld(20262002);
                string expectedHash = session.GetWorldSummary().StateHash;

                plainWriter.Save("plain_slot", session.ActiveWorld, GameSession.CurrentGameVersion);
                gzipWriter.Save("gzip_slot", session.ActiveWorld, GameSession.CurrentGameVersion);

                TestAssert.AreEqual(expectedHash, gzipWriter.Load("plain_slot").Manifest.StateHash,
                    "Compressed storage instance must transparently load legacy plain JSON slot.");
                TestAssert.AreEqual(expectedHash, plainWriter.Load("gzip_slot").Manifest.StateHash,
                    "Plain storage instance must transparently load GZip JSON slot.");
                TestAssert.AreEqual(2, plainWriter.ListSlots().Count);
            }
            finally
            {
                DeleteDirQuietly(mixedDir);
            }
        }

        public void MacroWorld_20YrHistoryPlus5YrLiveSim_PassesPerformanceIntegrityAndReloadBudgets()
        {
            string plainDir = CreateTempDir("m4_04_bench_p");
            string gzipDir = CreateTempDir("m4_04_bench_g");
            try
            {
                FileSaveStorage plainStorage = new FileSaveStorage(plainDir);
                FileSaveStorage gzipStorage = new FileSaveStorage(gzipDir, compressPayloads: true, compactJson: true);

                MacroWorldBenchmarkService service = new MacroWorldBenchmarkService();
                MacroWorldBenchmarkReport report = service.RunMacroWorldAcceptance(
                    new JsonConfigProvider(_configDirectory),
                    plainStorage,
                    gzipStorage,
                    slot => plainStorage.GetSlotSizeBytes(slot),
                    slot => gzipStorage.GetSlotSizeBytes(slot),
                    seed: 20261228,
                    preGameHistoryYears: 20,
                    simulatedYears: 5);

                TestAssert.AreEqual(5, report.CountryCount);
                TestAssert.AreEqual(100, report.RegionCount);
                TestAssert.IsTrue(report.TotalAliveNinjaPopulation >= 3000);
                TestAssert.IsTrue(report.MidRunReloadMatched, "Midpoint reload hash must match 100%.");
                TestAssert.IsTrue(report.CompressedReloadMatched, "Compressed reload hash must match 100%.");
                TestAssert.IsTrue(report.MapStillConnected, "Macro world must remain single-connected.");
                TestAssert.AreEqual(0, report.IntegrityErrorCount);
                TestAssert.IsTrue(report.CompressionRatio >= 0.60, "GZip compression should save at least 60%.");
            }
            finally
            {
                DeleteDirQuietly(plainDir);
                DeleteDirQuietly(gzipDir);
            }
        }

        public void MacroWorld_SameSeed_Produces100PercentIdenticalMultiYearHash()
        {
            string dirA = CreateTempDir("m4_04_det_a");
            string dirB = CreateTempDir("m4_04_det_b");
            try
            {
                JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
                WorldGenerationConfig macro = provider.LoadMacroWorldGenerationConfig();

                GameSession sA = new GameSession(provider, new FileSaveStorage(dirA, compressPayloads: true, compactJson: true));
                sA.StartNewWorldWithHistory(20262003, macro, historyYears: 5);
                sA.AdvanceDays(360);
                string hashA = sA.GetWorldSummary().StateHash;

                GameSession sB = new GameSession(provider, new FileSaveStorage(dirB, compressPayloads: false));
                sB.StartNewWorldWithHistory(20262003, macro, historyYears: 5);
                sB.AdvanceDays(360);
                string hashB = sB.GetWorldSummary().StateHash;

                TestAssert.AreEqual(hashA, hashB, "Identical seed must produce identical macro multi-year hash regardless of save storage mode.");
            }
            finally
            {
                DeleteDirQuietly(dirA);
                DeleteDirQuietly(dirB);
            }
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
