using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Nindoryu.Application.Coordinators;
using Nindoryu.Core.Logging;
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

            Console.WriteLine("Usage:");
            Console.WriteLine("  Nindoryu.HeadlessRunner.exe --test");
            Console.WriteLine("  Nindoryu.HeadlessRunner.exe --simulate [--seed 20261228] [--days 360] [--save-dir <dir>]");
            return 2;
        }

        private static int RunTests(string configDir)
        {
            Console.WriteLine("=== Nindoryu Headless Automated Test Suite (M0 + M1) ===");
            Console.WriteLine("Config Dir: " + configDir);

            Stopwatch totalSw = Stopwatch.StartNew();
            int passed = 0;
            int failed = 0;

            PrintSuiteResults("M0 Foundation", new M0FoundationTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M1-01 Character & Damage", new M1CharacterAndDamageTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M1-02 Ninja Arts & Pipeline", new M1NinjaArtsTests(configDir).RunAll(), ref passed, ref failed);
            PrintSuiteResults("M1-03 SRPG Battle Engine", new M1BattleEngineTests(configDir).RunAll(), ref passed, ref failed);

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
