using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Queries;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.World;
using Nindoryu.Infrastructure.Config;
using Nindoryu.Infrastructure.Persistence;

namespace Nindoryu.TestSpecs
{
    /// <summary>
    /// M4-01 纯 C# 自动化测试套件：覆盖国家实体、100 区域大地图拓扑、单连通性、Dijkstra 路线规划、查询 DTO 与存读档确定性。
    /// </summary>
    public sealed class M4WorldMapTopologyTests
    {
        private readonly string _configDirectory;

        public M4WorldMapTopologyTests(string configDirectory)
        {
            _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));
        }

        public IReadOnlyList<TestCaseResult> RunAll()
        {
            List<KeyValuePair<string, Action>> cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(nameof(WorldConfig_LoadsDefaultAndMacroPresets_WithCountriesAnd100Regions), WorldConfig_LoadsDefaultAndMacroPresets_WithCountriesAnd100Regions),
                new KeyValuePair<string, Action>(nameof(MacroWorld_100Regions5Countries10Villages_GeneratesConnectedPlanarTopologyWithZeroIntegrityErrors), MacroWorld_100Regions5Countries10Villages_GeneratesConnectedPlanarTopologyWithZeroIntegrityErrors),
                new KeyValuePair<string, Action>(nameof(WorldMapTopology_DijkstraRoute_PrefersHighwaysOverWilderness_AndFindsBorderRegions), WorldMapTopology_DijkstraRoute_PrefersHighwaysOverWilderness_AndFindsBorderRegions),
                new KeyValuePair<string, Action>(nameof(WorldMapTopology_ContiguousCountries_And_VillageRegionOwnership_Consistent), WorldMapTopology_ContiguousCountries_And_VillageRegionOwnership_Consistent),
                new KeyValuePair<string, Action>(nameof(WorldQueryService_ReturnsDetachedWorldMapAndCountryDtos_WithRoutePlanning), WorldQueryService_ReturnsDetachedWorldMapAndCountryDtos_WithRoutePlanning),
                new KeyValuePair<string, Action>(nameof(MacroWorld_100Regions_SaveLoadRoundtrip_MatchesDeterministicHash100Percent), MacroWorld_100Regions_SaveLoadRoundtrip_MatchesDeterministicHash100Percent)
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

        public void WorldConfig_LoadsDefaultAndMacroPresets_WithCountriesAnd100Regions()
        {
            JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
            WorldGenerationConfig def = provider.LoadWorldGenerationConfig();
            WorldGenerationConfig macro = provider.LoadMacroWorldGenerationConfig();

            TestAssert.AreEqual(2, def.CountryCount);
            TestAssert.AreEqual(6, def.RegionCount);
            TestAssert.AreEqual(2, def.VillageCount);

            TestAssert.AreEqual(5, macro.CountryCount);
            TestAssert.AreEqual(100, macro.RegionCount);
            TestAssert.AreEqual(10, macro.VillageCount);
            TestAssert.AreEqual(4, macro.ClansPerVillage);
        }

        public void MacroWorld_100Regions5Countries10Villages_GeneratesConnectedPlanarTopologyWithZeroIntegrityErrors()
        {
            string tempSaves = CreateTempDir("m4_01_macro");
            try
            {
                JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
                WorldGenerationConfig macro = provider.LoadMacroWorldGenerationConfig();
                GameSession session = new GameSession(provider, new FileSaveStorage(tempSaves));
                WorldState world = session.StartNewWorld(20261701, macro);

                TestAssert.AreEqual(5, world.Countries.Count);
                TestAssert.AreEqual(100, world.Regions.Count);
                TestAssert.AreEqual(10, world.Villages.Count);
                TestAssert.AreEqual(40, world.Clans.Count);
                TestAssert.AreEqual(320, world.Characters.Count);
                TestAssert.IsTrue(world.RegionLinks.Count >= 99, "100-region connected graph must have at least 99 edges.");
                TestAssert.IsTrue(WorldMapTopology.IsGraphConnected(world), "Macro world map must be fully single-connected.");
                TestAssert.AreEqual(0, world.Index.ValidateIntegrity(world).Count, "Macro world must pass integrity check.");
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void WorldMapTopology_DijkstraRoute_PrefersHighwaysOverWilderness_AndFindsBorderRegions()
        {
            WorldState world = new WorldState(123);
            EntityId rA = world.IdGenerator.Next(EntityKind.Region);
            EntityId rB = world.IdGenerator.Next(EntityKind.Region);
            EntityId rC = world.IdGenerator.Next(EntityKind.Region);

            world.Regions[rA] = new RegionRecord { Id = rA, Name = "A", Terrain = TerrainType.Plain };
            world.Regions[rB] = new RegionRecord { Id = rB, Name = "B", Terrain = TerrainType.Plain };
            world.Regions[rC] = new RegionRecord { Id = rC, Name = "C", Terrain = TerrainType.Plain };

            // A -> C 直连荒野（距离 200，荒野倍率 145% -> 290）
            string keyAC = RegionLinkRecord.BuildPairKey(rA, rC, out EntityId l1, out EntityId h1);
            world.RegionLinks[keyAC] = new RegionLinkRecord { PairKey = keyAC, RegionAId = l1, RegionBId = h1, Distance = 200, RoadTier = RoadTier.Wilderness };

            // A -> B -> C 驿道（各 110，驿道倍率 55% -> 60 + 60 = 120）
            string keyAB = RegionLinkRecord.BuildPairKey(rA, rB, out EntityId l2, out EntityId h2);
            world.RegionLinks[keyAB] = new RegionLinkRecord { PairKey = keyAB, RegionAId = l2, RegionBId = h2, Distance = 110, RoadTier = RoadTier.PostRoad };
            string keyBC = RegionLinkRecord.BuildPairKey(rB, rC, out EntityId l3, out EntityId h3);
            world.RegionLinks[keyBC] = new RegionLinkRecord { PairKey = keyBC, RegionAId = l3, RegionBId = h3, Distance = 110, RoadTier = RoadTier.PostRoad };

            world.RebuildIndex();
            WorldRouteResult route = WorldMapTopology.FindShortestRoute(world, rA, rC);
            TestAssert.IsTrue(route.IsReachable);
            TestAssert.AreEqual(3, route.RegionPath.Count, "Dijkstra should prefer faster A->B->C post road over direct wilderness A->C.");
            TestAssert.AreEqual(rB, route.RegionPath[1]);
        }

        public void WorldMapTopology_ContiguousCountries_And_VillageRegionOwnership_Consistent()
        {
            string tempSaves = CreateTempDir("m4_01_ownership");
            try
            {
                JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
                WorldGenerationConfig macro = provider.LoadMacroWorldGenerationConfig();
                GameSession session = new GameSession(provider, new FileSaveStorage(tempSaves));
                WorldState world = session.StartNewWorld(20261702, macro);

                foreach (EntityId cId in WorldState.SortedKeys(world.Countries))
                {
                    CountryRecord c = world.Countries[cId];
                    TestAssert.IsTrue(world.Index.GetCountryRegions(cId).Count > 0, "Every country must hold regions.");
                    TestAssert.IsTrue(world.Index.GetCountryVillages(cId).Count > 0, "Every country must hold villages.");
                    TestAssert.IsTrue(WorldMapTopology.GetBorderRegions(world, cId).Count > 0, "Each country should border at least one other country.");
                    TestAssert.IsTrue(WorldMapTopology.GetNeighborCountryIds(world, cId).Count > 0, "Each country should have neighbors.");
                    TestAssert.AreEqual(cId, world.Regions[c.CapitalRegionId].CountryId, "Capital region must belong to its country.");
                }

                foreach (EntityId vId in WorldState.SortedKeys(world.Villages))
                {
                    VillageRecord v = world.Villages[vId];
                    TestAssert.IsTrue(world.Index.GetVillageOwnedRegions(vId).Count >= 1, "Each village must own at least its host region.");
                    TestAssert.AreEqual(v.CountryId, world.Regions[v.RegionId].CountryId, "Village host region country must match village country.");
                }
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void WorldQueryService_ReturnsDetachedWorldMapAndCountryDtos_WithRoutePlanning()
        {
            string tempSaves = CreateTempDir("m4_01_query");
            try
            {
                JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
                WorldGenerationConfig macro = provider.LoadMacroWorldGenerationConfig();
                GameSession session = new GameSession(provider, new FileSaveStorage(tempSaves));
                WorldState world = session.StartNewWorld(20261703, macro);

                WorldMapDto map = session.Queries.GetWorldMap();
                TestAssert.IsTrue(map.IsConnected);
                TestAssert.AreEqual(5, map.Countries.Count);
                TestAssert.AreEqual(100, map.Regions.Count);
                TestAssert.AreEqual(world.RegionLinks.Count, map.Links.Count);
                TestAssert.Throws<NotSupportedException>(() => ((IList<RegionMapNodeDto>)map.Regions).Clear());

                List<EntityId> countryIds = WorldState.SortedKeys(world.Countries);
                CountrySummaryDto c0 = session.Queries.GetCountrySummary(countryIds[0]);
                CountrySummaryDto c1 = session.Queries.GetCountrySummary(countryIds[1]);
                TestAssert.IsTrue(c0 != null && c1 != null);

                WorldRouteDto route = session.Queries.FindRegionRoute(c0.CapitalRegionId, c1.CapitalRegionId);
                TestAssert.IsTrue(route.IsReachable);
                TestAssert.IsTrue(route.CrossesNationalBorder);
                TestAssert.IsTrue(route.EstimatedTravelDays >= 1);
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void MacroWorld_100Regions_SaveLoadRoundtrip_MatchesDeterministicHash100Percent()
        {
            string tempSaves = CreateTempDir("m4_01_save");
            try
            {
                JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
                WorldGenerationConfig macro = provider.LoadMacroWorldGenerationConfig();
                FileSaveStorage storage = new FileSaveStorage(tempSaves);

                GameSession sessionA = new GameSession(provider, storage);
                sessionA.StartNewWorld(20261704, macro);
                string hashBefore = sessionA.GetWorldSummary().StateHash;
                sessionA.SaveToSlot("macro_100");

                GameSession sessionB = new GameSession(provider, storage);
                sessionB.LoadFromSlot("macro_100");
                WorldSummaryDto summaryB = sessionB.GetWorldSummary();

                TestAssert.AreEqual(hashBefore, summaryB.StateHash, "100-region macro world hash must match 100% after reload.");
                TestAssert.AreEqual(5, summaryB.CountryCount);
                TestAssert.AreEqual(100, summaryB.RegionCount);
                TestAssert.IsTrue(WorldMapTopology.IsGraphConnected(sessionB.ActiveWorld));
                TestAssert.AreEqual(0, sessionB.ActiveWorld.Index.ValidateIntegrity(sessionB.ActiveWorld).Count);
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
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
