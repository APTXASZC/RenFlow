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

    public sealed class M2MissionSystemEditModeTests
    {
        private M2MissionSystemTests _specs;

        [SetUp]
        public void SetUp()
        {
            string configDir = Path.Combine(UnityEngine.Application.dataPath, "Game", "Content", "Configs");
            _specs = new M2MissionSystemTests(configDir);
        }

        [Test] public void MissionCatalog_LoadsAndValidatesAllTemplates_DThroughS() => _specs.MissionCatalog_LoadsAndValidatesAllTemplates_DThroughS();
        [Test] public void MissionBoard_GeneratesOnWorldStart_ExpiresAndRefreshesDeterministically() => _specs.MissionBoard_GeneratesOnWorldStart_ExpiresAndRefreshesDeterministically();
        [Test] public void DispatchMissionCommand_EnforcesPermissions_BusyLock_AndInjuryChecks() => _specs.DispatchMissionCommand_EnforcesPermissions_BusyLock_AndInjuryChecks();
        [Test] public void MissionAutoResolve_CoSourcedBattle_SettlesRewardsFatigueAndInjuries() => _specs.MissionAutoResolve_CoSourcedBattle_SettlesRewardsFatigueAndInjuries();
        [Test] public void MissionManualBattle_PendingBattlePauses_AndSettlesIdenticallyToAutoResolve() => _specs.MissionManualBattle_PendingBattlePauses_AndSettlesIdenticallyToAutoResolve();
        [Test] public void MissionSystem_InProgressSaveLoadRoundtrip_MatchesContinuousHash() => _specs.MissionSystem_InProgressSaveLoadRoundtrip_MatchesContinuousHash();
    }

    public sealed class M2SocialAndEventsEditModeTests
    {
        private M2SocialAndEventsTests _specs;

        [SetUp]
        public void SetUp()
        {
            string configDir = Path.Combine(UnityEngine.Application.dataPath, "Game", "Content", "Configs");
            _specs = new M2SocialAndEventsTests(configDir);
        }

        [Test] public void Personality_And_NpcUtilityAi_DifferentiatesBraveVsCautiousDecisions() => _specs.Personality_And_NpcUtilityAi_DifferentiatesBraveVsCautiousDecisions();
        [Test] public void RelationshipSystem_SingleSourceOfTruth_AffinityPromotion_And_Integrity() => _specs.RelationshipSystem_SingleSourceOfTruth_AffinityPromotion_And_Integrity();
        [Test] public void CharacterBiography_RecordsMilestonesFromMissionsAndRelationships() => _specs.CharacterBiography_RecordsMilestonesFromMissionsAndRelationships();
        [Test] public void WorldEventCatalog_LoadsAndValidatesAllEventTemplatesAndChains() => _specs.WorldEventCatalog_LoadsAndValidatesAllEventTemplatesAndChains();
        [Test] public void WorldEventChain_CaravanRaid_OptionReallyMutatesWorldAndTriggersFollowUp() => _specs.WorldEventChain_CaravanRaid_OptionReallyMutatesWorldAndTriggersFollowUp();
        [Test] public void M2SocialAndEvents_SaveLoadRoundtrip_MatchesContinuousHash() => _specs.M2SocialAndEvents_SaveLoadRoundtrip_MatchesContinuousHash();
    }

    public sealed class M2VerticalSliceEditModeTests
    {
        private M2VerticalSliceTests _specs;

        [SetUp]
        public void SetUp()
        {
            string configDir = Path.Combine(UnityEngine.Application.dataPath, "Game", "Content", "Configs");
            _specs = new M2VerticalSliceTests(configDir);
        }

        [Test] public void WorldQueryService_ReturnsCompleteDetachedDtos_ForHeroClanBoardAndEvents() => _specs.WorldQueryService_ReturnsCompleteDetachedDtos_ForHeroClanBoardAndEvents();
        [Test] public void MvpPlaythrough_TwoFullGameYears_ExercisesAllSystemsCleanlyWithZeroIntegrityErrors() => _specs.MvpPlaythrough_TwoFullGameYears_ExercisesAllSystemsCleanlyWithZeroIntegrityErrors();
        [Test] public void MvpPlaythrough_SameSeed_Produces100PercentIdentical1YearHash() => _specs.MvpPlaythrough_SameSeed_Produces100PercentIdentical1YearHash();
        [Test] public void GameSession_QueriesRebindCleanly_AfterSaveAndLoad() => _specs.GameSession_QueriesRebindCleanly_AfterSaveAndLoad();
    }
}
#endif
