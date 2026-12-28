#if UNITY_INCLUDE_TESTS
using System.IO;
using Nindoryu.TestSpecs;
using NUnit.Framework;

namespace Nindoryu.Tests.EditMode
{
    public sealed class M2TrainingLifecycleEditModeTests
    {
        private M2TrainingLifecycleTests _specs;

        [SetUp]
        public void SetUp()
        {
            string configDir = Path.Combine(UnityEngine.Application.dataPath, "Game", "Content", "Configs");
            _specs = new M2TrainingLifecycleTests(configDir);
        }

        [Test] public void LifeStage_MapsAgesAndLearningMultipliers_Accurately() => _specs.LifeStage_MapsAgesAndLearningMultipliers_Accurately();
        [Test] public void TrainingSystem_DiminishingReturns_TalentAndMentorBonus_ScaleGrowth() => _specs.TrainingSystem_DiminishingReturns_TalentAndMentorBonus_ScaleGrowth();
        [Test] public void TrainingSystem_FatigueAndInjuryRisk_ForcesRecoveryOnSevereInjury() => _specs.TrainingSystem_FatigueAndInjuryRisk_ForcesRecoveryOnSevereInjury();
        [Test] public void TrainingSystem_SkillProficiency_And_CombatSparring_AdvanceSkillAndExp() => _specs.TrainingSystem_SkillProficiency_And_CombatSparring_AdvanceSkillAndExp();
        [Test] public void TrainingCommands_EnforcePersonalAndClanPermissions_AndRunThroughSession() => _specs.TrainingCommands_EnforcePersonalAndClanPermissions_AndRunThroughSession();
        [Test] public void WorldSimulation_TrainingQueue_SaveLoadRoundtrip_ExactDeterminism() => _specs.WorldSimulation_TrainingQueue_SaveLoadRoundtrip_ExactDeterminism();
    }
}
#endif
