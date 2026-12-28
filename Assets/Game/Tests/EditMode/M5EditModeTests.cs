#if UNITY_INCLUDE_TESTS
using System.IO;
using Nindoryu.TestSpecs;
using NUnit.Framework;

namespace Nindoryu.Tests.EditMode
{
    public sealed class M5RogueAndRealmEditModeTests
    {
        private M5RogueAndRealmTests _specs;

        [SetUp]
        public void SetUp()
        {
            string configDir = Path.Combine(UnityEngine.Application.dataPath, "Game", "Content", "Configs");
            _specs = new M5RogueAndRealmTests(configDir);
        }

        [Test] public void Defection_StripsClanVillage_RevokesPlayerOrgPermissions_AndJoinsRogueOrg() => _specs.Defection_StripsClanVillage_RevokesPlayerOrgPermissions_AndJoinsRogueOrg();
        [Test] public void RogueOrganization_LeaderMaintenance_AndMonthlyRaidReducesSecurity() => _specs.RogueOrganization_LeaderMaintenance_AndMonthlyRaidReducesSecurity();
        [Test] public void BountyHunt_VictoryKillsRogue_ConservesBounty_AndFailureRaisesBountyAndInjuresHunter() => _specs.BountyHunt_VictoryKillsRogue_ConservesBounty_AndFailureRaisesBountyAndInjuresHunter();
        [Test] public void SecretRealmExploration_ConsumesFatigue_AndProducesDeterministicRewardOrTrap() => _specs.SecretRealmExploration_ConsumesFatigue_AndProducesDeterministicRewardOrTrap();
        [Test] public void RogueAndBountyQueries_AndSecretRealmEventChain_WorkEndToEnd() => _specs.RogueAndBountyQueries_AndSecretRealmEventChain_WorkEndToEnd();
        [Test] public void RogueAndRealm_SaveLoadRoundtrip_PreservesDeterministicHash() => _specs.RogueAndRealm_SaveLoadRoundtrip_PreservesDeterministicHash();
    }

    public sealed class M5ContentAndSummonEditModeTests
    {
        private M5ContentAndSummonTests _specs;

        [SetUp]
        public void SetUp()
        {
            string configDir = Path.Combine(UnityEngine.Application.dataPath, "Game", "Content", "Configs");
            _specs = new M5ContentAndSummonTests(configDir);
        }

        [Test] public void ContentCatalogs_LoadExpandedSkillsBloodlinesAndSummons_AndValidateAll() => _specs.ContentCatalogs_LoadExpandedSkillsBloodlinesAndSummons_AndValidateAll();
        [Test] public void BloodlineSecretArts_EnforceAwakenedBloodlineGate_AndLearnThroughCommand() => _specs.BloodlineSecretArts_EnforceAwakenedBloodlineGate_AndLearnThroughCommand();
        [Test] public void SignSummonContractCommand_ValidatesPrerequisitesFee_AndAutoTeachesSummonSkill() => _specs.SignSummonContractCommand_ValidatesPrerequisitesFee_AndAutoTeachesSummonSkill();
        [Test] public void BattleEngine_SummonContractBeast_SpawnsActsExpiresAndDismissesOnOwnerDefeat() => _specs.BattleEngine_SummonContractBeast_SpawnsActsExpiresAndDismissesOnOwnerDefeat();
        [Test] public void BattleEngine_HighTierSkillsAndSummon_Preserve100PercentDeterministicBattleHash() => _specs.BattleEngine_HighTierSkillsAndSummon_Preserve100PercentDeterministicBattleHash();
        [Test] public void SummonContractAndHighTierSkills_SaveLoadRoundtrip_PreservesDeterministicHash() => _specs.SummonContractAndHighTierSkills_SaveLoadRoundtrip_PreservesDeterministicHash();
    }

    public sealed class M5ModAndMigrationEditModeTests
    {
        private M5ModAndMigrationTests _specs;

        [SetUp]
        public void SetUp()
        {
            string configDir = Path.Combine(UnityEngine.Application.dataPath, "Game", "Content", "Configs");
            _specs = new M5ModAndMigrationTests(configDir);
        }

        [Test] public void ModConfigProvider_MergesBalanceOverrides_AndRespectsLoadOrderAndEnabledFlag() => _specs.ModConfigProvider_MergesBalanceOverrides_AndRespectsLoadOrderAndEnabledFlag();
        [Test] public void ModConfigProvider_UpsertsAndExtendsSkillsBloodlinesSummons_AndRunsInGameSession() => _specs.ModConfigProvider_UpsertsAndExtendsSkillsBloodlinesSummons_AndRunsInGameSession();
        [Test] public void ModConfigProvider_RejectsDuplicateModIds_AndInvalidCoreRemovals() => _specs.ModConfigProvider_RejectsDuplicateModIds_AndInvalidCoreRemovals();
        [Test] public void SaveMigration_LegacyV1PlainSave_UpgradesCleanlyToV2_AndMatchesContinuousSimulation() => _specs.SaveMigration_LegacyV1PlainSave_UpgradesCleanlyToV2_AndMatchesContinuousSimulation();
        [Test] public void SaveMigration_LegacyV1CompressedGzipSave_MigratesTransparentlyToV2() => _specs.SaveMigration_LegacyV1CompressedGzipSave_MigratesTransparentlyToV2();
        [Test] public void SaveMigration_RejectsFutureVersion_AndStillDetectsTamperedV2Save() => _specs.SaveMigration_RejectsFutureVersion_AndStillDetectsTamperedV2Save();
    }
}
#endif
