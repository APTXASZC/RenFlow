#if UNITY_INCLUDE_TESTS
using System.IO;
using Nindoryu.TestSpecs;
using NUnit.Framework;
using UnityEngine;

namespace Nindoryu.Tests.EditMode
{
    public sealed class M0EditModeTests
    {
        private M0FoundationTests _specs;

        [SetUp]
        public void SetUp()
        {
            string configDir = Path.Combine(UnityEngine.Application.dataPath, "Game", "Content", "Configs");
            _specs = new M0FoundationTests(configDir);
        }

        [Test] public void EntityId_RoundTrip_And_DeterministicOrdering() => _specs.EntityId_RoundTrip_And_DeterministicOrdering();
        [Test] public void GameDate_Calendar_And_TickScheduler_ExactCounts() => _specs.GameDate_Calendar_And_TickScheduler_ExactCounts();
        [Test] public void DeterministicRng_Reproducibility_Snapshot_And_SubStreams() => _specs.DeterministicRng_Reproducibility_Snapshot_And_SubStreams();
        [Test] public void EventBus_DispatchOrder_And_SafeUnsubscribeDuringPublish() => _specs.EventBus_DispatchOrder_And_SafeUnsubscribeDuringPublish();
        [Test] public void JsonDom_RoundTrip_Unicode_Int64_And_MalformedRejection() => _specs.JsonDom_RoundTrip_Unicode_Int64_And_MalformedRejection();
        [Test] public void JsonConfigProvider_LoadsAndValidatesProjectConfigs() => _specs.JsonConfigProvider_LoadsAndValidatesProjectConfigs();
        [Test] public void WorldGenerator_SameSeedIdentical_DifferentSeedDistinct_IntegrityValid() => _specs.WorldGenerator_SameSeedIdentical_DifferentSeedDistinct_IntegrityValid();
        [Test] public void CommandDispatcher_EnforcesPermissions_And_MutatesCleanly() => _specs.CommandDispatcher_EnforcesPermissions_And_MutatesCleanly();
        [Test] public void SaveAndLoad_360DayRoundtrip_MatchesContinuous720DayRun_ExactHash() => _specs.SaveAndLoad_360DayRoundtrip_MatchesContinuous720DayRun_ExactHash();
        [Test] public void SaveStorage_DetectsTampering_And_SupportsMigrationPipeline() => _specs.SaveStorage_DetectsTampering_And_SupportsMigrationPipeline();
        [Test] public void SaveStorage_AtomicOverwrite_ListsAndDeletesSlots() => _specs.SaveStorage_AtomicOverwrite_ListsAndDeletesSlots();
    }
}
#endif
