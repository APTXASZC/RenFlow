using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Services;
using Nindoryu.Core.Logging;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.Battle;
using Nindoryu.Infrastructure.Config;
using Nindoryu.Infrastructure.Persistence;
using Nindoryu.TestSpecs;

namespace Nindoryu.HeadlessRunner
{
    internal static class Program
    {
        private sealed class ConsoleLogger : IGameLogger
        {
            public void Log(LogLevel level, string category, string message)
            {
                Console.WriteLine("[" + level + "][" + category + "] " + message);
            }
        }

        private static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            string repoRoot = LocateRepoRoot();
            string configDir = Path.Combine(repoRoot, "Assets", "Game", "Content", "Configs");

            if (args.Length == 0 || HasFlag(args, "--test"))
            {
                return RunTests(configDir);
            }

            if (HasFlag(args, "--simulate"))
            {
                int seed = ParseIntOption(args, "--seed", 20261228);
                int days = ParseIntOption(args, "--days", 360);
                string saveDir = ParseStringOption(args, "--save-dir", Path.Combine(repoRoot, "TestArtifacts", "HeadlessSaves"));
                return RunHeadlessSimulation(configDir, saveDir, seed, days);
            }

            if (HasFlag(args, "--battle-sim"))
            {
                int count = ParseIntOption(args, "--count", 1000);
                int seed = ParseIntOption(args, "--seed", 20260401);
                return RunBattleBenchmark(configDir, count, seed);
            }

            if (HasFlag(args, "--mvp-playthrough"))
            {
                int years = ParseIntOption(args, "--years", 2);
                int seed = ParseIntOption(args, "--seed", 20261228);
                return RunMvpPlaythrough(configDir, repoRoot, years, seed);
            }

            if (HasFlag(args, "--dynasty-playthrough"))
            {
                int years = ParseIntOption(args, "--years", 5);
                int seed = ParseIntOption(args, "--seed", 20261228);
                return RunDynastyPlaythrough(configDir, repoRoot, years, seed);
            }

            if (HasFlag(args, "--macro-benchmark"))
            {
                int historyYears = ParseIntOption(args, "--history", 20);
                int years = ParseIntOption(args, "--years", 10);
                int seed = ParseIntOption(args, "--seed", 20261228);
                return RunMacroBenchmark(configDir, repoRoot, historyYears, years, seed);
            }

            Console.WriteLine("Usage:");
            Console.WriteLine("  Nindoryu.HeadlessRunner.exe --test");
            Console.WriteLine("  Nindoryu.HeadlessRunner.exe --simulate [--seed 20261228] [--days 360] [--save-dir <dir>]");
            Console.WriteLine("  Nindoryu.HeadlessRunner.exe --battle-sim [--count 1000] [--seed 20260401]");
            Console.WriteLine("  Nindoryu.HeadlessRunner.exe --mvp-playthrough [--years 2] [--seed 20261228]");
            Console.WriteLine("  Nindoryu.HeadlessRunner.exe --dynasty-playthrough [--years 5] [--seed 20261228]");
            Console.WriteLine("  Nindoryu.HeadlessRunner.exe --macro-benchmark [--history 20] [--years 10] [--seed 20261228]");
            return 2;
        }

        private static int RunTests(string configDir)
        {
            Console.WriteLine("=== Nindoryu Headless Automated Test Suite (M0 + M1 + M2 + M3 + M4 + M5) ===");
            Console.WriteLine("Config Dir: " + configDir);

            Stopwatch totalSw = Stopwatch.StartNew();
            int passed = 0;
            int failed = 0;

            PrintSuiteResults("M0 Foundation", new M0FoundationTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M1-01 Character & Damage", new M1CharacterAndDamageTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M1-02 Ninja Arts & Pipeline", new M1NinjaArtsTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M1-03 SRPG Battle Engine", new M1BattleEngineTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M1-04 Three-Tier Battle AI", new M1BattleAiTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M2-01 Training & Lifecycle", new M2TrainingLifecycleTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M2-02 Mission System", new M2MissionSystemTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M2-03 Social, AI & Events", new M2SocialAndEventsTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M2-04 Vertical Slice & Queries", new M2VerticalSliceTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M3-01 Bloodline & Lineage", new M3BloodlineAndLineageTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M3-02 Clan Politics & Council", new M3ClanPoliticsTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M3-03 Village Depts & Economy", new M3VillageEconomyTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M3-04 Multi-View & Delegation", new M3MultiViewDelegationTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M4-01 World Map & Topology", new M4WorldMapTopologyTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M4-02 Diplomacy & War", new M4DiplomacyAndWarTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M4-03 LOD & 20-Year History", new M4LodAndHistoryTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M4-04 Macro Benchmark & GZip", new M4MacroBenchmarkTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M5-01 Rogue & Secret Realm", new M5RogueAndRealmTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M5-02 Skills, Bloodlines & Summons", new M5ContentAndSummonTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M5-03 Mod Loader & v1->v2 Migration", new M5ModAndMigrationTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M5-04 Presentation Contracts & Bridges", new M5PresentationBridgeTests(configDir).RunAll(), ref passed, ref failed);

            totalSw.Stop();

            Console.WriteLine("---------------------------------------------------");
            Console.WriteLine("Summary: " + passed + " passed, " + failed + " failed, total " + totalSw.ElapsedMilliseconds + " ms.");
            return failed == 0 ? 0 : 1;
        }

        private static void PrintSuiteResults(string suiteName, IReadOnlyList<TestCaseResult> results, ref int passed, ref int failed)
        {
            Console.WriteLine("[" + suiteName + "]");
            for (int i = 0; i < results.Count; i++)
            {
                TestCaseResult r = results[i];
                if (r.Passed)
                {
                    passed++;
                    Console.WriteLine("  [PASS] " + r.Name + " (" + r.ElapsedMs + " ms)");
                }
                else
                {
                    failed++;
                    Console.WriteLine("  [FAIL] " + r.Name + " (" + r.ElapsedMs + " ms)");
                    Console.WriteLine("         " + r.ErrorMessage);
                }
            }
        }

        private static int RunHeadlessSimulation(string configDir, string saveDir, int seed, int days)
        {
            Console.WriteLine("=== Nindoryu Headless Simulation Smoke Run ===");
            Directory.CreateDirectory(saveDir);

            ConsoleLogger logger = new ConsoleLogger();
            GameSession session = new GameSession(new JsonConfigProvider(configDir), new FileSaveStorage(saveDir), logger);

            Stopwatch sw = Stopwatch.StartNew();
            session.StartNewWorld(seed);
            session.AdvanceDays(days);
            WorldSummaryDto summary = session.GetWorldSummary();
            session.SaveToSlot("headless_smoke");

            // 重启新会话校验读档一致性
            GameSession reloadSession = new GameSession(new JsonConfigProvider(configDir), new FileSaveStorage(saveDir));
            reloadSession.LoadFromSlot("headless_smoke");
            WorldSummaryDto reloadedSummary = reloadSession.GetWorldSummary();
            sw.Stop();

            bool hashMatch = string.Equals(summary.StateHash, reloadedSummary.StateHash, StringComparison.Ordinal);

            Console.WriteLine("World:       " + summary.WorldName + " (" + summary.WorldId + ")");
            Console.WriteLine("Date:        " + summary.CurrentDate + " (Days=" + days + ")");
            Console.WriteLine("Entities:    Regions=" + summary.RegionCount + ", Villages=" + summary.VillageCount +
                              ", Clans=" + summary.ClanCount + ", Characters=" + summary.CharacterCount +
                              ", History=" + summary.HistoryCount);
            Console.WriteLine("View/Player: " + summary.CurrentViewMode + " / " + summary.ControlledCharacterId);
            Console.WriteLine("StateHash:   " + summary.StateHash);
            Console.WriteLine("ReloadMatch: " + (hashMatch ? "OK (100% IDENTICAL)" : "MISMATCH!"));
            Console.WriteLine("Elapsed:     " + sw.ElapsedMilliseconds + " ms");

            return hashMatch ? 0 : 1;
        }

        private static int RunBattleBenchmark(string configDir, int count, int seed)
        {
            Console.WriteLine("=== Nindoryu 4v4 SRPG Battle AI Benchmark ===");
            Console.WriteLine("Matches: " + count + ", BaseSeed: " + seed);

            JsonConfigProvider provider = new JsonConfigProvider(configDir);
            GlobalBalanceConfig balance = provider.LoadGlobalBalanceConfig();
            SkillCatalog skills = provider.LoadSkillCatalog();
            TerrainCatalog terrains = provider.LoadTerrainCatalog();

            BattleBenchmarkService service = new BattleBenchmarkService();
            BattleBenchmarkReport report = service.Run4v4Benchmark(count, seed, balance, skills, terrains);

            Console.WriteLine("Player Wins:   " + report.PlayerWins + " (" + (report.PlayerWinRate * 100.0).ToString("F2") + "%)");
            Console.WriteLine("Enemy Wins:    " + report.EnemyWins + " (" + ((double)report.EnemyWins / report.TotalMatches * 100.0).ToString("F2") + "%)");
            Console.WriteLine("Draw/Timeouts: " + report.DrawTimeouts + " (" + (report.DrawRate * 100.0).ToString("F2") + "%)");
            Console.WriteLine("Rounds:        Avg=" + report.AverageRounds.ToString("F2") +
                              ", Min=" + report.MinRounds + ", Max=" + report.MaxRounds);
            Console.WriteLine("Elapsed:       " + report.ElapsedMs + " ms (" +
                              ((double)report.ElapsedMs / report.TotalMatches).ToString("F2") + " ms/match)");
            Console.WriteLine("--- Element Win Rates ---");
            for (int i = 0; i < report.ElementStats.Count; i++)
            {
                ElementWinStats st = report.ElementStats[i];
                Console.WriteLine("  " + st.Element.ToDisplayName() + " (" + st.Element + "): " +
                                  st.Wins + "/" + st.Appearances + " (" + (st.WinRate * 100.0).ToString("F2") + "%)");
            }

            return 0;
        }

        private static int RunMvpPlaythrough(string configDir, string repoRoot, int years, int seed)
        {
            Console.WriteLine("=== Nindoryu M2 Vertical Slice MVP Playthrough ===");
            Console.WriteLine("Years: " + years + ", Seed: " + seed);

            string tempSaveDir = Path.Combine(repoRoot, "TestArtifacts", "MvpPlaythroughSaves_" + seed);
            try
            {
                MvpPlaythroughService service = new MvpPlaythroughService();
                MvpPlaythroughReport report = service.RunPlaythrough(
                    new JsonConfigProvider(configDir),
                    new FileSaveStorage(tempSaveDir),
                    seed,
                    years,
                    verifyMidSaveReload: true);

                Console.WriteLine("FinalDate:     " + report.FinalDate + " (Days=" + report.DaysSimulated + ")");
                Console.WriteLine("Elapsed:       " + report.ElapsedMs + " ms");
                Console.WriteLine("Missions:      Dispatched=" + report.MissionsDispatched +
                                  ", Completed=" + report.MissionsCompleted +
                                  ", Failed=" + report.MissionsFailed +
                                  ", ManualBattles=" + report.ManualBattlesPlayed);
                Console.WriteLine("Events/Train:  EventsResolved=" + report.EventsResolved +
                                  ", TrainingTasksQueued=" + report.TrainingTasksQueued);
                Console.WriteLine("Hero Growth:   Power " + report.HeroStartPowerScore.ToString("F1") + " (" + report.HeroStartRank + ") -> " +
                                  report.HeroEndPowerScore.ToString("F1") + " (" + report.HeroEndRank + ")" +
                                  ", AttrSum " + report.HeroStartAttrSum + " -> " + report.HeroEndAttrSum);
                Console.WriteLine("Hero Social:   Biography=" + report.HeroBiographyCount +
                                  ", Relationships=" + report.HeroRelationshipCount);
                Console.WriteLine("Clan Finance:  Wealth " + report.ClanStartWealth + " -> " + report.ClanEndWealth +
                                  ", Reputation " + report.ClanStartReputation + " -> " + report.ClanEndReputation);
                Console.WriteLine("World Stats:   History=" + report.WorldHistoryCount +
                                  ", Relationships=" + report.WorldRelationshipCount +
                                  ", IntegrityErrors=" + report.IntegrityErrorCount);
                Console.WriteLine("MidReload:     " + (report.MidRunSaveReloadMatched ? "OK (100% IDENTICAL)" : "MISMATCH!"));
                Console.WriteLine("FinalHash:     " + report.FinalStateHash);

                return (report.IntegrityErrorCount == 0 && report.MidRunSaveReloadMatched) ? 0 : 1;
            }
            finally
            {
                if (Directory.Exists(tempSaveDir))
                {
                    try { Directory.Delete(tempSaveDir, true); } catch { }
                }
            }
        }

        private static int RunDynastyPlaythrough(string configDir, string repoRoot, int years, int seed)
        {
            Console.WriteLine("=== Nindoryu M3 Multi-Year Dynasty Playthrough ===");
            Console.WriteLine("Years: " + years + ", Seed: " + seed);

            string tempSaveDir = Path.Combine(repoRoot, "TestArtifacts", "DynastySaves_" + seed);
            try
            {
                DynastyPlaythroughService service = new DynastyPlaythroughService();
                DynastyPlaythroughReport report = service.RunDynastyPlaythrough(
                    new JsonConfigProvider(configDir),
                    new FileSaveStorage(tempSaveDir),
                    seed,
                    years,
                    verifyMidSaveReload: true);

                Console.WriteLine("FinalDate:     " + report.FinalDate + " (Days=" + report.DaysSimulated + ")");
                Console.WriteLine("Elapsed:       " + report.ElapsedMs + " ms");
                Console.WriteLine("HeroSwitch:    " + report.InitialHeroId + " -> " + report.FinalHeroId +
                                  ", MaxGen=" + report.GenerationsReached);
                Console.WriteLine("Lifecycle:     Born=" + report.OffspringBorn + ", Deaths=" + report.DeathsRecorded);
                Console.WriteLine("Governance:    Council=" + report.CouncilMeetingsHeld +
                                  ", Upgrades=" + report.VillageUpgradesCompleted +
                                  ", DelegatedActions=" + report.DelegatedActionsExecuted +
                                  ", LedgerMonths=" + report.VillageLedgerMonthsRecorded);
                Console.WriteLine("Economy:       ClanWealth=" + report.ClanEndWealth +
                                  ", VillageTreasury=" + report.VillageEndTreasury);
                Console.WriteLine("IntegrityErr:  " + report.IntegrityErrorCount);
                Console.WriteLine("MidReload:     " + (report.MidRunSaveReloadMatched ? "OK (100% IDENTICAL)" : "MISMATCH!"));
                Console.WriteLine("FinalHash:     " + report.FinalStateHash);

                return (report.IntegrityErrorCount == 0 && report.MidRunSaveReloadMatched) ? 0 : 1;
            }
            finally
            {
                if (Directory.Exists(tempSaveDir))
                {
                    try { Directory.Delete(tempSaveDir, true); } catch { }
                }
            }
        }

        private static int RunMacroBenchmark(string configDir, string repoRoot, int historyYears, int years, int seed)
        {
            Console.WriteLine("=== Nindoryu M4 Macro World Benchmark & Acceptance ===");
            Console.WriteLine("PreGameHistory: " + historyYears + " yrs, LiveSim: " + years + " yrs, Seed: " + seed);

            string plainDir = Path.Combine(repoRoot, "TestArtifacts", "MacroBenchPlain_" + seed);
            string gzipDir = Path.Combine(repoRoot, "TestArtifacts", "MacroBenchGzip_" + seed);
            try
            {
                FileSaveStorage plainStorage = new FileSaveStorage(plainDir, compressPayloads: false);
                FileSaveStorage gzipStorage = new FileSaveStorage(gzipDir, compressPayloads: true, compactJson: true);

                MacroWorldBenchmarkService service = new MacroWorldBenchmarkService();
                MacroWorldBenchmarkReport r = service.RunMacroWorldAcceptance(
                    new JsonConfigProvider(configDir),
                    plainStorage,
                    gzipStorage,
                    slot => plainStorage.GetSlotSizeBytes(slot),
                    slot => gzipStorage.GetSlotSizeBytes(slot),
                    seed,
                    historyYears,
                    years);

                Console.WriteLine("WorldScale:    Countries=" + r.CountryCount + ", Regions=" + r.RegionCount +
                                  ", Links=" + r.RegionLinkCount + ", Villages=" + r.VillageCount +
                                  ", Clans=" + r.ClanCount);
                Console.WriteLine("Population:    Named=" + r.NamedCharacterCount +
                                  " (Tier1=" + r.Tier1Count + ", Tier2=" + r.Tier2Count + ")" +
                                  ", Tier3Reserve=" + r.Tier3ReserveCount +
                                  ", TotalNinja=" + r.TotalAliveNinjaPopulation +
                                  ", Civilians=" + r.TotalCivilianPopulation);
                Console.WriteLine("History/Wars:  History=" + r.HistoryCount +
                                  ", TotalWars=" + r.TotalWarsRecorded +
                                  ", ActiveWars=" + r.ActiveWarsAtEnd);
                Console.WriteLine("Performance:   Gen+" + r.PreGameHistoryYears + "y=" + r.WorldGenAndHistoryMs + " ms" +
                                  ", Sim " + r.SimulatedYears + "y=" + r.SimulationElapsedMs + " ms" +
                                  " (" + r.MsPerSimulatedYear.ToString("F1") + " ms/yr)");
                Console.WriteLine("SaveStorage:   Plain=" + (r.PlainSaveBytes / 1024.0).ToString("F1") + " KB (" + r.PlainSaveMs + " ms)" +
                                  ", GZip=" + (r.CompressedSaveBytes / 1024.0).ToString("F1") + " KB (" + r.CompressedSaveMs + " ms / Load " + r.CompressedLoadMs + " ms)" +
                                  ", Saved=" + (r.CompressionRatio * 100.0).ToString("F1") + "%");
                Console.WriteLine("Integrity:     Errors=" + r.IntegrityErrorCount +
                                  ", Connected=" + r.MapStillConnected +
                                  ", MidReload=" + (r.MidRunReloadMatched ? "OK" : "FAIL") +
                                  ", GZipReload=" + (r.CompressedReloadMatched ? "OK" : "FAIL"));
                Console.WriteLine("FinalHash:     " + r.FinalStateHash);

                return (r.IntegrityErrorCount == 0 && r.MapStillConnected && r.MidRunReloadMatched && r.CompressedReloadMatched) ? 0 : 1;
            }
            finally
            {
                if (Directory.Exists(plainDir)) { try { Directory.Delete(plainDir, true); } catch { } }
                if (Directory.Exists(gzipDir)) { try { Directory.Delete(gzipDir, true); } catch { } }
            }
        }

        private static string LocateRepoRoot()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
            {
                if (Directory.Exists(Path.Combine(dir, "Assets", "Game", "Content", "Configs")))
                {
                    return dir;
                }

                DirectoryInfo parent = Directory.GetParent(dir);
                dir = parent != null ? parent.FullName : null;
            }

            if (Directory.Exists(Path.Combine(Environment.CurrentDirectory, "Assets", "Game", "Content", "Configs")))
            {
                return Environment.CurrentDirectory;
            }

            throw new DirectoryNotFoundException("Could not locate repository root containing Assets/Game/Content/Configs.");
        }

        private static bool HasFlag(string[] args, string flag)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static int ParseIntOption(string[] args, string name, int fallback)
        {
            string raw = ParseStringOption(args, name, null);
            return raw != null && int.TryParse(raw, out int value) ? value : fallback;
        }

        private static string ParseStringOption(string[] args, string name, string fallback)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }
            return fallback;
        }
    }
}
