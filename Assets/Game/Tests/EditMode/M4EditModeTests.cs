#if UNITY_INCLUDE_TESTS
using System.IO;
using Nindoryu.TestSpecs;
using NUnit.Framework;

namespace Nindoryu.Tests.EditMode
{
    public sealed class M4WorldMapTopologyEditModeTests
    {
        private M4WorldMapTopologyTests _specs;

        [SetUp]
        public void SetUp()
        {
            string configDir = Path.Combine(UnityEngine.Application.dataPath, "Game", "Content", "Configs");
            _specs = new M4WorldMapTopologyTests(configDir);
        }

        [Test] public void WorldConfig_LoadsDefaultAndMacroPresets_WithCountriesAnd100Regions() => _specs.WorldConfig_LoadsDefaultAndMacroPresets_WithCountriesAnd100Regions();
        [Test] public void MacroWorld_100Regions5Countries10Villages_GeneratesConnectedPlanarTopologyWithZeroIntegrityErrors() => _specs.MacroWorld_100Regions5Countries10Villages_GeneratesConnectedPlanarTopologyWithZeroIntegrityErrors();
        [Test] public void WorldMapTopology_DijkstraRoute_PrefersHighwaysOverWilderness_AndFindsBorderRegions() => _specs.WorldMapTopology_DijkstraRoute_PrefersHighwaysOverWilderness_AndFindsBorderRegions();
        [Test] public void WorldMapTopology_ContiguousCountries_And_VillageRegionOwnership_Consistent() => _specs.WorldMapTopology_ContiguousCountries_And_VillageRegionOwnership_Consistent();
        [Test] public void WorldQueryService_ReturnsDetachedWorldMapAndCountryDtos_WithRoutePlanning() => _specs.WorldQueryService_ReturnsDetachedWorldMapAndCountryDtos_WithRoutePlanning();
        [Test] public void MacroWorld_100Regions_SaveLoadRoundtrip_MatchesDeterministicHash100Percent() => _specs.MacroWorld_100Regions_SaveLoadRoundtrip_MatchesDeterministicHash100Percent();
    }
}
#endif
