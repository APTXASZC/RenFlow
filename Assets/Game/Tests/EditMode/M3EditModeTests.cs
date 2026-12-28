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

    public sealed class M3ClanPoliticsEditModeTests
    {
        private M3ClanPoliticsTests _specs;

        [SetUp]
        public void SetUp()
        {
            string configDir = Path.Combine(UnityEngine.Application.dataPath, "Game", "Content", "Configs");
            _specs = new M3ClanPoliticsTests(configDir);
        }

        [Test] public void ClanElders_AppointAndDismiss_EnforceLimitsAgePermissions_AndUpdateLoyalty() => _specs.ClanElders_AppointAndDismiss_EnforceLimitsAgePermissions_AndUpdateLoyalty();
        [Test] public void ClanSuccessionLaws_SelectDifferentSuccessors_ForDesignatedMeritocracyAndBloodline() => _specs.ClanSuccessionLaws_SelectDifferentSuccessors_ForDesignatedMeritocracyAndBloodline();
        [Test] public void ElderCouncil_VotesByFactionAndLoyalty_CanDistributeStipendAndChangeLaw() => _specs.ElderCouncil_VotesByFactionAndLoyalty_CanDistributeStipendAndChangeLaw();
        [Test] public void ClanPolitics_LowLoyaltyAndStability_TriggersChallengerFactionAndCoupOutcome() => _specs.ClanPolitics_LowLoyaltyAndStability_TriggersChallengerFactionAndCoupOutcome();
        [Test] public void ClanCoupAgainstPlayerLeader_RevokesClanManagementPermission_AndSwitchesToPersonalView() => _specs.ClanCoupAgainstPlayerLeader_RevokesClanManagementPermission_AndSwitchesToPersonalView();
        [Test] public void ClanPolitics_MonthlySimulation_SaveLoadRoundtrip_MatchesContinuousHash() => _specs.ClanPolitics_MonthlySimulation_SaveLoadRoundtrip_MatchesContinuousHash();
    }

    public sealed class M3VillageEconomyEditModeTests
    {
        private M3VillageEconomyTests _specs;

        [SetUp]
        public void SetUp()
        {
            string configDir = Path.Combine(UnityEngine.Application.dataPath, "Game", "Content", "Configs");
            _specs = new M3VillageEconomyTests(configDir);
        }

        [Test] public void VillageDepartments_InitializeAllFive_AppointHeadAndUpgrade_EnforcePermissionsAndTreasury() => _specs.VillageDepartments_InitializeAllFive_AppointHeadAndUpgrade_EnforcePermissionsAndTreasury();
        [Test] public void VillageTaxRate_ValidatesBounds_AffectsTaxRevenueAndRegionSecurity() => _specs.VillageTaxRate_ValidatesBounds_AffectsTaxRevenueAndRegionSecurity();
        [Test] public void VillageMonthlyEconomy_RecordsExactConservedLedger_AndTracksDeficitUnpaidSalaries() => _specs.VillageMonthlyEconomy_RecordsExactConservedLedger_AndTracksDeficitUnpaidSalaries();
        [Test] public void VillageResearchDepartment_UpgradeIncreasesVillageTrainingFacilityBonus() => _specs.VillageResearchDepartment_UpgradeIncreasesVillageTrainingFacilityBonus();
        [Test] public void VillageEconomy_DeadDepartmentHead_ClearedOnDeathAndValidatesIntegrity() => _specs.VillageEconomy_DeadDepartmentHead_ClearedOnDeathAndValidatesIntegrity();
        [Test] public void VillageEconomy_MultiMonthSimulation_SaveLoadRoundtrip_MatchesContinuousHash() => _specs.VillageEconomy_MultiMonthSimulation_SaveLoadRoundtrip_MatchesContinuousHash();
    }

    public sealed class M3MultiViewDelegationEditModeTests
    {
        private M3MultiViewDelegationTests _specs;

        [SetUp]
        public void SetUp()
        {
            string configDir = Path.Combine(UnityEngine.Application.dataPath, "Game", "Content", "Configs");
            _specs = new M3MultiViewDelegationTests(configDir);
        }

        [Test] public void MultiView_SeamlessSwitching_BetweenPersonalClanVillageAndObserver_EnforcesPermissions() => _specs.MultiView_SeamlessSwitching_BetweenPersonalClanVillageAndObserver_EnforcesPermissions();
        [Test] public void Delegation_AssignAndReclaim_EnforcesOwnership_AndAutoReclaimsOnDelegateDeath() => _specs.Delegation_AssignAndReclaim_EnforcesOwnership_AndAutoReclaimsOnDelegateDeath();
        [Test] public void NpcDelegate_ClanSteward_AutonomouslyTrainsDispatchesAndSkimsWhenSelfish() => _specs.NpcDelegate_ClanSteward_AutonomouslyTrainsDispatchesAndSkimsWhenSelfish();
        [Test] public void NpcDelegate_VillageRegent_AutonomouslyAdjustsTaxFillsVacantHeadsAndUpgrades() => _specs.NpcDelegate_VillageRegent_AutonomouslyAdjustsTaxFillsVacantHeadsAndUpgrades();
        [Test] public void SwitchControlledCharacter_TransfersPersonalControlToHeir_AndUpdatesPlayerDashboardDto() => _specs.SwitchControlledCharacter_TransfersPersonalControlToHeir_AndUpdatesPlayerDashboardDto();
        [Test] public void M3DynastyPlaythrough_FiveYears_ExercisesBloodlinePoliticsVillageDelegationAndExactReloadHash() => _specs.M3DynastyPlaythrough_FiveYears_ExercisesBloodlinePoliticsVillageDelegationAndExactReloadHash();
    }
}
#endif
