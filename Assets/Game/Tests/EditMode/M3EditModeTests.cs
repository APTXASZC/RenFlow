#if UNITY_INCLUDE_TESTS
using System.IO;
using Nindoryu.TestSpecs;
using NUnit.Framework;

namespace Nindoryu.Tests.EditMode
{
    public sealed class M3BloodlineAndLineageEditModeTests
    {
        private M3BloodlineAndLineageTests _specs;

        [SetUp]
        public void SetUp()
        {
            string configDir = Path.Combine(UnityEngine.Application.dataPath, "Game", "Content", "Configs");
            _specs = new M3BloodlineAndLineageTests(configDir);
        }

        [Test] public void BloodlineCatalog_LoadsAllTiers_AndValidatesRules() => _specs.BloodlineCatalog_LoadsAllTiers_AndValidatesRules();
        [Test] public void BloodlineInheritance_HandlesSameMixedDecayAtavism_WithoutStacking() => _specs.BloodlineInheritance_HandlesSameMixedDecayAtavism_WithoutStacking();
        [Test] public void BloodlineAwakening_AppliesCombatAndTrainingBonuses_AndRecordsBiography() => _specs.BloodlineAwakening_AppliesCombatAndTrainingBonuses_AndRecordsBiography();
        [Test] public void MarriageAndOffspring_CommandsEnforceRules_InheritTalentsAffinities_AndMaintainSingleSourceOfTruth() => _specs.MarriageAndOffspring_CommandsEnforceRules_InheritTalentsAffinities_AndMaintainSingleSourceOfTruth();
        [Test] public void MortalityAndSuccession_TransfersWealthClanAndPlayerControl_Seamlessly() => _specs.MortalityAndSuccession_TransfersWealthClanAndPlayerControl_Seamlessly();
        [Test] public void MultiYearGenerationalSimulation_SaveLoadRoundtrip_MatchesContinuousHash() => _specs.MultiYearGenerationalSimulation_SaveLoadRoundtrip_MatchesContinuousHash();
    }
}
#endif
