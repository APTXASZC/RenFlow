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

    public sealed class M4DiplomacyAndWarEditModeTests
    {
        private M4DiplomacyAndWarTests _specs;

        [SetUp]
        public void SetUp()
        {
            string configDir = Path.Combine(UnityEngine.Application.dataPath, "Game", "Content", "Configs");
            _specs = new M4DiplomacyAndWarTests(configDir);
        }

        [Test] public void Diplomacy_EnvoyAndAlliance_EnforcePermissionsTreasuryAndRelationThresholds() => _specs.Diplomacy_EnvoyAndAlliance_EnforcePermissionsTreasuryAndRelationThresholds();
        [Test] public void WarDeclaration_EnforcesAlliedTruceAndRelationGuards_AndStartsActiveWar() => _specs.WarDeclaration_EnforcesAlliedTruceAndRelationGuards_AndStartsActiveWar();
        [Test] public void BorderWarSimulation_CapturesAdjacentNonHostRegion_SyncsCountryAndWorldIndex() => _specs.BorderWarSimulation_CapturesAdjacentNonHostRegion_SyncsCountryAndWorldIndex();
        [Test] public void MakePeace_TransfersConservedReparations_EnforcesTruceAndExpiresOnTime() => _specs.MakePeace_TransfersConservedReparations_EnforcesTruceAndExpiresOnTime();
        [Test] public void DiplomacyQueries_ReturnDetachedVillageDiplomacyAndActiveWarDtos() => _specs.DiplomacyQueries_ReturnDetachedVillageDiplomacyAndActiveWarDtos();
        [Test] public void MacroWorld_ActiveWarSimulation_SaveLoadRoundtrip_MatchesContinuousHash100Percent() => _specs.MacroWorld_ActiveWarSimulation_SaveLoadRoundtrip_MatchesContinuousHash100Percent();
    }

    public sealed class M4LodAndHistoryEditModeTests
    {
        private M4LodAndHistoryTests _specs;

        [SetUp]
        public void SetUp()
        {
            string configDir = Path.Combine(UnityEngine.Application.dataPath, "Game", "Content", "Configs");
            _specs = new M4LodAndHistoryTests(configDir);
        }

        [Test] public void Tier3PopulationPool_ScalesMacroWorldTo3000PlusNinjas_AndEvolvesYearlyWithWarAttrition() => _specs.Tier3PopulationPool_ScalesMacroWorldTo3000PlusNinjas_AndEvolvesYearlyWithWarAttrition();
        [Test] public void WorldLodSystem_RebalanceFocusVillage_MovesTier1AndTier2Dynamically() => _specs.WorldLodSystem_RebalanceFocusVillage_MovesTier1AndTier2Dynamically();
        [Test] public void WorldLodSystem_PromoteFromTier3Reserve_ConservesHeadcountAndCreatesValidNinja() => _specs.WorldLodSystem_PromoteFromTier3Reserve_ConservesHeadcountAndCreatesValidNinja();
        [Test] public void WorldHistoryGenerator_20YearsOnMacroWorld_ProducesRealWarsBirthsDeathsAndZeroIntegrityErrors() => _specs.WorldHistoryGenerator_20YearsOnMacroWorld_ProducesRealWarsBirthsDeathsAndZeroIntegrityErrors();
        [Test] public void WorldHistoryGenerator_20Years_SameSeedProduces100PercentIdenticalHash() => _specs.WorldHistoryGenerator_20Years_SameSeedProduces100PercentIdenticalHash();
        [Test] public void WorldWith20YearHistory_SaveLoadRoundtrip_MatchesDeterministicHash100Percent() => _specs.WorldWith20YearHistory_SaveLoadRoundtrip_MatchesDeterministicHash100Percent();
    }

    public sealed class M4MacroBenchmarkEditModeTests
    {
        private M4MacroBenchmarkTests _specs;

        [SetUp]
        public void SetUp()
        {
            string configDir = Path.Combine(UnityEngine.Application.dataPath, "Game", "Content", "Configs");
            _specs = new M4MacroBenchmarkTests(configDir);
        }

        [Test] public void FileSaveStorage_CompressedGzipMode_ShrinksMacroSaveSignificantly_AndLoadsIdenticallyToPlain() => _specs.FileSaveStorage_CompressedGzipMode_ShrinksMacroSaveSignificantly_AndLoadsIdenticallyToPlain();
        [Test] public void FileSaveStorage_TransparentLoader_ReadsBothPlainAndCompressedSlots() => _specs.FileSaveStorage_TransparentLoader_ReadsBothPlainAndCompressedSlots();
        [Test] public void MacroWorld_20YrHistoryPlus5YrLiveSim_PassesPerformanceIntegrityAndReloadBudgets() => _specs.MacroWorld_20YrHistoryPlus5YrLiveSim_PassesPerformanceIntegrityAndReloadBudgets();
        [Test] public void MacroWorld_SameSeed_Produces100PercentIdenticalMultiYearHash() => _specs.MacroWorld_SameSeed_Produces100PercentIdenticalMultiYearHash();
    }
}
#endif
