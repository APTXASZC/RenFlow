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
}
#endif
