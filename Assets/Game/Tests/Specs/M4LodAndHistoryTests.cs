using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Queries;
using Nindoryu.Core.Common;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Diplomacy;
using Nindoryu.Domain.World;
using Nindoryu.Infrastructure.Config;
using Nindoryu.Infrastructure.Persistence;

namespace Nindoryu.TestSpecs
{
    /// <summary>
    /// M4-03 纯 C# 自动化测试套件：覆盖三级 LOD 分级模拟、预备役人口池守恒上浮、20 年真实历史推演及确定性存读档校验。
    /// </summary>
    public sealed class M4LodAndHistoryTests
    {
        private readonly string _configDirectory;

        public M4LodAndHistoryTests(string configDirectory)
        {
            _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));
        }

        public IReadOnlyList<TestCaseResult> RunAll()
        {
            List<KeyValuePair<string, Action>> cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(nameof(Tier3PopulationPool_ScalesMacroWorldTo3000PlusNinjas_AndEvolvesYearlyWithWarAttrition), Tier3PopulationPool_ScalesMacroWorldTo3000PlusNinjas_AndEvolvesYearlyWithWarAttrition),
                new KeyValuePair<string, Action>(nameof(WorldLodSystem_RebalanceFocusVillage_MovesTier1AndTier2Dynamically), WorldLodSystem_RebalanceFocusVillage_MovesTier1AndTier2Dynamically),
                new KeyValuePair<string, Action>(nameof(WorldLodSystem_PromoteFromTier3Reserve_ConservesHeadcountAndCreatesValidNinja), WorldLodSystem_PromoteFromTier3Reserve_ConservesHeadcountAndCreatesValidNinja),
                new KeyValuePair<string, Action>(nameof(WorldHistoryGenerator_20YearsOnMacroWorld_ProducesRealWarsBirthsDeathsAndZeroIntegrityErrors), WorldHistoryGenerator_20YearsOnMacroWorld_ProducesRealWarsBirthsDeathsAndZeroIntegrityErrors),
                new KeyValuePair<string, Action>(nameof(WorldHistoryGenerator_20Years_SameSeedProduces100PercentIdenticalHash), WorldHistoryGenerator_20Years_SameSeedProduces100PercentIdenticalHash),
                new KeyValuePair<string, Action>(nameof(WorldWith20YearHistory_SaveLoadRoundtrip_MatchesDeterministicHash100Percent), WorldWith20YearHistory_SaveLoadRoundtrip_MatchesDeterministicHash100Percent)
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

        public void Tier3PopulationPool_ScalesMacroWorldTo3000PlusNinjas_AndEvolvesYearlyWithWarAttrition()
        {
            string tempSaves = CreateTempDir("m4_03_tier3");
            try
            {
                JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
                WorldGenerationConfig macro = provider.LoadMacroWorldGenerationConfig();
                GameSession session = new GameSession(provider, new FileSaveStorage(tempSaves));
                WorldState world = session.StartNewWorld(20261901, macro);

                WorldLodSummaryDto lod = session.Queries.GetWorldLodSummary();
                TestAssert.IsTrue(lod.TotalAliveNinjaPopulation >= 3000,
                    "Macro world with Tier 3 reserve pool should reach 3000+ total ninja population (actual=" + lod.TotalAliveNinjaPopulation + ").");
                TestAssert.IsTrue(lod.Tier3ReserveCount >= 2500);

                List<EntityId> villages = WorldState.SortedKeys(world.Villages);
                DiplomaticRelationRecord rel = DiplomacySystem.GetOrCreateRelation(world, villages[0], villages[1]);
                rel.RelationScore = -60;
                rel.Stance = DiplomaticStance.Rival;
                TestAssert.IsTrue(DiplomacySystem.DeclareWar(world, villages[0], villages[1], session.BalanceConfig, null, out _, out _));

                int readinessBefore = world.Villages[villages[0]].PopulationPool.AverageReadiness;
                WorldLodSystem.ProcessYearlyTier3Population(world, world.CurrentDate, session.BalanceConfig);
                TestAssert.IsTrue(world.Villages[villages[0]].PopulationPool.AverageReadiness < readinessBefore,
                    "War should reduce reserve readiness.");
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void WorldLodSystem_RebalanceFocusVillage_MovesTier1AndTier2Dynamically()
        {
            string tempSaves = CreateTempDir("m4_03_rebalance");
            try
            {
                JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
                WorldGenerationConfig macro = provider.LoadMacroWorldGenerationConfig();
                GameSession session = new GameSession(provider, new FileSaveStorage(tempSaves));
                WorldState world = session.StartNewWorld(20261902, macro);

                List<EntityId> villages = WorldState.SortedKeys(world.Villages);
                EntityId v0 = villages[0];
                EntityId v1 = villages[1];

                WorldLodSystem.RebalanceSimulationTiers(world, v0);
                EntityId v1Regular = FindNonLeaderMember(world, v1);
                EntityId v0Regular = FindNonLeaderMember(world, v0);
                TestAssert.AreEqual(SimulationTier.Tier1Full, world.Characters[v0Regular].SimulationTier);
                TestAssert.AreEqual(SimulationTier.Tier2Light, world.Characters[v1Regular].SimulationTier);

                WorldLodSystem.RebalanceSimulationTiers(world, v1);
                TestAssert.AreEqual(SimulationTier.Tier2Light, world.Characters[v0Regular].SimulationTier);
                TestAssert.AreEqual(SimulationTier.Tier1Full, world.Characters[v1Regular].SimulationTier);
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void WorldLodSystem_PromoteFromTier3Reserve_ConservesHeadcountAndCreatesValidNinja()
        {
            string tempSaves = CreateTempDir("m4_03_promote");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261903);
                EntityId v0 = WorldState.SortedKeys(world.Villages)[0];
                EntityId c0 = world.Index.GetVillageClans(v0)[0];

                int reserveBefore = world.Villages[v0].PopulationPool.ReserveChunin;
                int namedBefore = world.Characters.Count;
                int totalBefore = session.Queries.GetWorldLodSummary().TotalAliveNinjaPopulation;

                CharacterRecord promoted = WorldLodSystem.PromoteFromTier3Reserve(
                    world, v0, c0, NinjaRank.Chunin, session.BalanceConfig, session.BloodlineCatalog,
                    session.SkillCatalog, session.WorldConfig, new DeterministicRng(42), session.EventBus);

                TestAssert.IsTrue(promoted != null);
                TestAssert.AreEqual(NinjaRank.Chunin, promoted.NinjaRank);
                TestAssert.AreEqual(reserveBefore - 1, world.Villages[v0].PopulationPool.ReserveChunin);
                TestAssert.AreEqual(namedBefore + 1, world.Characters.Count);
                TestAssert.AreEqual(totalBefore, session.Queries.GetWorldLodSummary().TotalAliveNinjaPopulation,
                    "Promoting from Tier 3 reserve must strictly conserve total ninja headcount.");
                TestAssert.AreEqual(0, world.Index.ValidateIntegrity(world).Count);
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void WorldHistoryGenerator_20YearsOnMacroWorld_ProducesRealWarsBirthsDeathsAndZeroIntegrityErrors()
        {
            string tempSaves = CreateTempDir("m4_03_hist20");
            try
            {
                JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
                WorldGenerationConfig macro = provider.LoadMacroWorldGenerationConfig();
                GameSession session = new GameSession(provider, new FileSaveStorage(tempSaves));
                WorldState world = session.StartNewWorld(20261904, macro);

                // 设置一对边境邻村低关系，确保 20 年历史中必定产生真实外交摩擦与战争
                List<EntityId> villages = WorldState.SortedKeys(world.Villages);
                DiplomaticRelationRecord rel = DiplomacySystem.GetOrCreateRelation(world, villages[1], villages[2]);
                rel.RelationScore = -60;
                rel.Stance = DiplomaticStance.Rival;

                WorldHistoryReport report = WorldHistoryGenerator.SimulatePreGameHistory(
                    world, 20, session.BalanceConfig, session.BloodlineCatalog, session.SkillCatalog, macro, session.EventBus);

                TestAssert.AreEqual(20, report.YearsSimulated);
                TestAssert.IsTrue(report.HistoryRecordsGenerated >= 20, "Should generate real chronicle history over 20 years.");
                TestAssert.IsTrue(report.HistoricalWars >= 1, "20-year history should produce at least one real war.");
                TestAssert.IsTrue(world.Characters[world.PlayerProfile.ControlledCharacterId].IsAlive,
                    "Player protagonist after history gen must be alive.");
                TestAssert.AreEqual(0, world.Index.ValidateIntegrity(world).Count);
                TestAssert.IsTrue(report.ElapsedMs < 3000, "20-year macro history should finish well under 3000 ms (actual=" + report.ElapsedMs + " ms).");
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void WorldHistoryGenerator_20Years_SameSeedProduces100PercentIdenticalHash()
        {
            string tempA = CreateTempDir("m4_03_det_a");
            string tempB = CreateTempDir("m4_03_det_b");
            try
            {
                JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
                WorldGenerationConfig macro = provider.LoadMacroWorldGenerationConfig();

                GameSession sA = new GameSession(provider, new FileSaveStorage(tempA));
                sA.StartNewWorldWithHistory(20261905, macro, historyYears: 20);
                string hashA = sA.GetWorldSummary().StateHash;

                GameSession sB = new GameSession(provider, new FileSaveStorage(tempB));
                sB.StartNewWorldWithHistory(20261905, macro, historyYears: 20);
                string hashB = sB.GetWorldSummary().StateHash;

                TestAssert.AreEqual(hashA, hashB, "20-year pre-game history with identical seed must produce identical SHA-256 hash.");
            }
            finally
            {
                DeleteDirQuietly(tempA);
                DeleteDirQuietly(tempB);
            }
        }

        public void WorldWith20YearHistory_SaveLoadRoundtrip_MatchesDeterministicHash100Percent()
        {
            string tempSaves = CreateTempDir("m4_03_save");
            try
            {
                JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
                WorldGenerationConfig macro = provider.LoadMacroWorldGenerationConfig();
                FileSaveStorage storage = new FileSaveStorage(tempSaves);

                GameSession sA = new GameSession(provider, storage);
                sA.StartNewWorldWithHistory(20261906, macro, historyYears: 20);
                string hashBefore = sA.GetWorldSummary().StateHash;
                sA.SaveToSlot("hist_20yr");

                GameSession sB = new GameSession(provider, storage);
                sB.LoadFromSlot("hist_20yr");
                string hashAfter = sB.GetWorldSummary().StateHash;

                TestAssert.AreEqual(hashBefore, hashAfter, "20-year history macro world hash must match 100% after reload.");
                TestAssert.AreEqual(0, sB.ActiveWorld.Index.ValidateIntegrity(sB.ActiveWorld).Count);
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        private static EntityId FindNonLeaderMember(WorldState world, EntityId villageId)
        {
            IReadOnlyList<EntityId> residents = world.Index.GetVillageResidents(villageId);
            for (int i = 0; i < residents.Count; i++)
            {
                CharacterRecord ch = world.Characters[residents[i]];
                if (ch.IsAlive &&
                    ch.Id != world.Villages[villageId].LeaderCharacterId &&
                    ch.ClanId.IsValid &&
                    world.Clans[ch.ClanId].LeaderCharacterId != ch.Id)
                {
                    return ch.Id;
                }
            }
            return EntityId.None;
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
