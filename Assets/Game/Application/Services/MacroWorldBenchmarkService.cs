using System;
using System.Diagnostics;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Ports;
using Nindoryu.Application.Queries;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.World;

namespace Nindoryu.Application.Services
{
    /// <summary>
    /// 宏观大世界性能、存储压缩与多年动态模拟验收报告。
    /// </summary>
    public sealed class MacroWorldBenchmarkReport
    {
        public int Seed { get; set; }
        public int PreGameHistoryYears { get; set; }
        public int SimulatedYears { get; set; }
        public int TotalDaysSimulated { get; set; }

        public int CountryCount { get; set; }
        public int RegionCount { get; set; }
        public int RegionLinkCount { get; set; }
        public int VillageCount { get; set; }
        public int ClanCount { get; set; }
        public int NamedCharacterCount { get; set; }
        public int Tier1Count { get; set; }
        public int Tier2Count { get; set; }
        public int Tier3ReserveCount { get; set; }
        public int TotalAliveNinjaPopulation { get; set; }
        public long TotalCivilianPopulation { get; set; }

        public int TotalWarsRecorded { get; set; }
        public int ActiveWarsAtEnd { get; set; }
        public int HistoryCount { get; set; }

        public long WorldGenAndHistoryMs { get; set; }
        public long SimulationElapsedMs { get; set; }
        public double MsPerSimulatedYear { get; set; }

        public long PlainSaveMs { get; set; }
        public long CompressedSaveMs { get; set; }
        public long CompressedLoadMs { get; set; }
        public long PlainSaveBytes { get; set; }
        public long CompressedSaveBytes { get; set; }
        public double CompressionRatio { get; set; }

        public bool MidRunReloadMatched { get; set; }
        public bool CompressedReloadMatched { get; set; }
        public bool MapStillConnected { get; set; }
        public int IntegrityErrorCount { get; set; }
        public string FinalStateHash { get; set; } = string.Empty;
    }

    /// <summary>
    /// 大世界性能压测与存储优化验收服务（严格仅依赖应用层端口）。
    /// </summary>
    public sealed class MacroWorldBenchmarkService
    {
        private const string TempMidSlot = "macro_bench_mid";
        private const string TempPlainSlot = "macro_bench_plain";
        private const string TempGzipSlot = "macro_bench_gzip";

        public MacroWorldBenchmarkReport RunMacroWorldAcceptance(
            IConfigProvider configProvider,
            ISaveStorage plainStorage,
            ISaveStorage compressedStorage,
            Func<string, long> plainSizeProvider,
            Func<string, long> compressedSizeProvider,
            int seed,
            int preGameHistoryYears = 20,
            int simulatedYears = 10)
        {
            if (configProvider == null) throw new ArgumentNullException(nameof(configProvider));
            if (plainStorage == null) throw new ArgumentNullException(nameof(plainStorage));
            if (compressedStorage == null) throw new ArgumentNullException(nameof(compressedStorage));
            if (simulatedYears < 1) throw new ArgumentOutOfRangeException(nameof(simulatedYears), "SimulatedYears must be >= 1.");

            WorldGenerationConfig macroConfig = configProvider.LoadMacroWorldGenerationConfig();
            GameSession session = new GameSession(configProvider, compressedStorage);

            try
            {
                Stopwatch genSw = Stopwatch.StartNew();
                session.StartNewWorldWithHistory(seed, macroConfig, preGameHistoryYears);
                genSw.Stop();

                int daysPerYear = session.BalanceConfig.DaysPerMonth * session.BalanceConfig.MonthsPerYear;
                if (daysPerYear <= 0) daysPerYear = 360;
                int totalDays = simulatedYears * daysPerYear;
                int midDays = totalDays / 2;

                Stopwatch simSw = Stopwatch.StartNew();
                session.AdvanceDays(midDays);
                string midHashBefore = session.GetWorldSummary().StateHash;
                session.SaveToSlot(TempMidSlot);

                GameSession midReloaded = new GameSession(configProvider, compressedStorage);
                midReloaded.LoadFromSlot(TempMidSlot);
                string midHashAfter = midReloaded.GetWorldSummary().StateHash;
                bool midMatched = string.Equals(midHashBefore, midHashAfter, StringComparison.Ordinal);

                midReloaded.AdvanceDays(totalDays - midDays);
                simSw.Stop();

                WorldState finalWorld = midReloaded.ActiveWorld;
                string finalHash = finalWorld.ComputeDeterministicHash();

                // 明文存档基准
                Stopwatch plainSaveSw = Stopwatch.StartNew();
                plainStorage.Save(TempPlainSlot, finalWorld, GameSession.CurrentGameVersion);
                plainSaveSw.Stop();
                long plainBytes = plainSizeProvider != null ? plainSizeProvider(TempPlainSlot) : 0L;

                // GZip 紧凑压缩存档基准
                Stopwatch gzipSaveSw = Stopwatch.StartNew();
                compressedStorage.Save(TempGzipSlot, finalWorld, GameSession.CurrentGameVersion);
                gzipSaveSw.Stop();
                long gzipBytes = compressedSizeProvider != null ? compressedSizeProvider(TempGzipSlot) : 0L;

                // GZip 读档完整性校验
                Stopwatch gzipLoadSw = Stopwatch.StartNew();
                SaveLoadResult loaded = compressedStorage.Load(TempGzipSlot);
                gzipLoadSw.Stop();
                bool gzipMatched = string.Equals(finalHash, loaded.Manifest.StateHash, StringComparison.Ordinal);

                WorldSummaryDto summary = midReloaded.GetWorldSummary();
                WorldLodSummaryDto lod = midReloaded.Queries.GetWorldLodSummary();

                double ratio = plainBytes > 0 ? 1.0 - ((double)gzipBytes / plainBytes) : 0.0;

                return new MacroWorldBenchmarkReport
                {
                    Seed = seed,
                    PreGameHistoryYears = preGameHistoryYears,
                    SimulatedYears = simulatedYears,
                    TotalDaysSimulated = totalDays,

                    CountryCount = summary.CountryCount,
                    RegionCount = summary.RegionCount,
                    RegionLinkCount = summary.RegionLinkCount,
                    VillageCount = summary.VillageCount,
                    ClanCount = summary.ClanCount,
                    NamedCharacterCount = summary.CharacterCount,
                    Tier1Count = lod.Tier1CharacterCount,
                    Tier2Count = lod.Tier2CharacterCount,
                    Tier3ReserveCount = lod.Tier3ReserveCount,
                    TotalAliveNinjaPopulation = lod.TotalAliveNinjaPopulation,
                    TotalCivilianPopulation = lod.TotalCivilianPopulation,

                    TotalWarsRecorded = finalWorld.Wars.Count,
                    ActiveWarsAtEnd = midReloaded.Queries.GetActiveWars().Count,
                    HistoryCount = summary.HistoryCount,

                    WorldGenAndHistoryMs = genSw.ElapsedMilliseconds,
                    SimulationElapsedMs = simSw.ElapsedMilliseconds,
                    MsPerSimulatedYear = (double)simSw.ElapsedMilliseconds / simulatedYears,

                    PlainSaveMs = plainSaveSw.ElapsedMilliseconds,
                    CompressedSaveMs = gzipSaveSw.ElapsedMilliseconds,
                    CompressedLoadMs = gzipLoadSw.ElapsedMilliseconds,
                    PlainSaveBytes = plainBytes,
                    CompressedSaveBytes = gzipBytes,
                    CompressionRatio = ratio,

                    MidRunReloadMatched = midMatched,
                    CompressedReloadMatched = gzipMatched,
                    MapStillConnected = WorldMapTopology.IsGraphConnected(loaded.World),
                    IntegrityErrorCount = loaded.World.Index.ValidateIntegrity(loaded.World).Count,
                    FinalStateHash = finalHash
                };
            }
            finally
            {
                try { compressedStorage.DeleteSlot(TempMidSlot); } catch { }
                try { compressedStorage.DeleteSlot(TempGzipSlot); } catch { }
                try { plainStorage.DeleteSlot(TempPlainSlot); } catch { }
            }
        }
    }
}
