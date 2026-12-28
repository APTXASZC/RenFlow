using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Queries;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Diplomacy;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.World;
using Nindoryu.Infrastructure.Config;
using Nindoryu.Infrastructure.Persistence;

namespace Nindoryu.TestSpecs
{
    /// <summary>
    /// M4-02 纯 C# 自动化测试套件：覆盖外交遣使/结盟、宣战守卫、边境领土夺取与索引同步、媾和赔款停战到期、只读 DTO 及大世界战争存读档确定性。
    /// </summary>
    public sealed class M4DiplomacyAndWarTests
    {
        private readonly string _configDirectory;

        public M4DiplomacyAndWarTests(string configDirectory)
        {
            _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));
        }

        public IReadOnlyList<TestCaseResult> RunAll()
        {
            List<KeyValuePair<string, Action>> cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(nameof(Diplomacy_EnvoyAndAlliance_EnforcePermissionsTreasuryAndRelationThresholds), Diplomacy_EnvoyAndAlliance_EnforcePermissionsTreasuryAndRelationThresholds),
                new KeyValuePair<string, Action>(nameof(WarDeclaration_EnforcesAlliedTruceAndRelationGuards_AndStartsActiveWar), WarDeclaration_EnforcesAlliedTruceAndRelationGuards_AndStartsActiveWar),
                new KeyValuePair<string, Action>(nameof(BorderWarSimulation_CapturesAdjacentNonHostRegion_SyncsCountryAndWorldIndex), BorderWarSimulation_CapturesAdjacentNonHostRegion_SyncsCountryAndWorldIndex),
                new KeyValuePair<string, Action>(nameof(MakePeace_TransfersConservedReparations_EnforcesTruceAndExpiresOnTime), MakePeace_TransfersConservedReparations_EnforcesTruceAndExpiresOnTime),
                new KeyValuePair<string, Action>(nameof(DiplomacyQueries_ReturnDetachedVillageDiplomacyAndActiveWarDtos), DiplomacyQueries_ReturnDetachedVillageDiplomacyAndActiveWarDtos),
                new KeyValuePair<string, Action>(nameof(MacroWorld_ActiveWarSimulation_SaveLoadRoundtrip_MatchesContinuousHash100Percent), MacroWorld_ActiveWarSimulation_SaveLoadRoundtrip_MatchesContinuousHash100Percent)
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

        public void Diplomacy_EnvoyAndAlliance_EnforcePermissionsTreasuryAndRelationThresholds()
        {
            string tempSaves = CreateTempDir("m4_02_alliance");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261801);
                List<EntityId> villages = WorldState.SortedKeys(world.Villages);
                EntityId v0 = villages[0];
                EntityId v1 = villages[1];

                // 未授权被拒绝
                TestAssert.IsFalse(session.ExecuteCommand(new ImproveVillageRelationCommand(v0, v1)).Success);
                world.PlayerProfile.GrantPermission(v0, PermissionScope.VillageFull);

                DiplomaticRelationRecord rel = DiplomacySystem.GetOrCreateRelation(world, v0, v1);
                rel.RelationScore = 30;
                rel.Stance = DiplomaticStance.Friendly;
                TestAssert.IsFalse(session.ExecuteCommand(new FormVillageAllianceCommand(v0, v1)).Success, "Alliance below threshold must fail.");

                long treasuryBefore = world.Villages[v0].Treasury;
                TestAssert.IsTrue(session.ExecuteCommand(new ImproveVillageRelationCommand(v0, v1)).Success);
                TestAssert.AreEqual(treasuryBefore - 200L, world.Villages[v0].Treasury);
                TestAssert.AreEqual(45, rel.RelationScore);

                TestAssert.IsTrue(session.ExecuteCommand(new ImproveVillageRelationCommand(v0, v1)).Success);
                TestAssert.AreEqual(60, rel.RelationScore);

                TestAssert.IsTrue(session.ExecuteCommand(new FormVillageAllianceCommand(v0, v1)).Success);
                TestAssert.AreEqual(DiplomaticStance.Allied, rel.Stance);
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void WarDeclaration_EnforcesAlliedTruceAndRelationGuards_AndStartsActiveWar()
        {
            string tempSaves = CreateTempDir("m4_02_declare");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261802);
                List<EntityId> villages = WorldState.SortedKeys(world.Villages);
                EntityId v0 = villages[0];
                EntityId v1 = villages[1];
                world.PlayerProfile.GrantPermission(v0, PermissionScope.VillageFull);

                DiplomaticRelationRecord rel = DiplomacySystem.GetOrCreateRelation(world, v0, v1);
                rel.Stance = DiplomaticStance.Allied;
                rel.RelationScore = 80;
                TestAssert.IsFalse(session.ExecuteCommand(new DeclareVillageWarCommand(v0, v1)).Success, "Cannot attack ally.");

                rel.Stance = DiplomaticStance.Truce;
                rel.TruceUntilDay = world.CurrentDay + 100;
                rel.RelationScore = -20;
                TestAssert.IsFalse(session.ExecuteCommand(new DeclareVillageWarCommand(v0, v1)).Success, "Cannot attack during truce.");

                rel.Stance = DiplomaticStance.Friendly;
                rel.TruceUntilDay = -1;
                rel.RelationScore = 40;
                TestAssert.IsFalse(session.ExecuteCommand(new DeclareVillageWarCommand(v0, v1)).Success, "Cannot attack when relation > cap.");

                rel.Stance = DiplomaticStance.Rival;
                rel.RelationScore = -30;
                CommandResult warRes = session.ExecuteCommand(new DeclareVillageWarCommand(v0, v1));
                TestAssert.IsTrue(warRes.Success, warRes.Message);
                TestAssert.AreEqual(DiplomaticStance.AtWar, rel.Stance);
                TestAssert.IsTrue(DiplomacySystem.IsVillageAtWar(world, v0));
                TestAssert.IsTrue(world.Wars.Count == 1);
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void BorderWarSimulation_CapturesAdjacentNonHostRegion_SyncsCountryAndWorldIndex()
        {
            string tempSaves = CreateTempDir("m4_02_capture");
            try
            {
                JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
                WorldGenerationConfig macro = provider.LoadMacroWorldGenerationConfig();
                GameSession session = new GameSession(provider, new FileSaveStorage(tempSaves));
                WorldState world = session.StartNewWorld(20261803, macro);

                List<EntityId> villages = WorldState.SortedKeys(world.Villages);
                EntityId attackerId = villages[0];
                EntityId defenderId = villages[1];
                EntityId targetRegion = DiplomacySystem.FindCapturableBorderRegion(world, defenderId, attackerId);
                TestAssert.IsTrue(targetRegion.IsValid, "Defender should have a capturable non-host region.");

                int attCountBefore = world.Index.GetVillageOwnedRegions(attackerId).Count;
                int defCountBefore = world.Index.GetVillageOwnedRegions(defenderId).Count;
                EntityId hostRegionOfDefender = world.Villages[defenderId].RegionId;

                // 主城受保护不可直接被吞并
                TestAssert.IsFalse(DiplomacySystem.TransferRegionOwnership(world, hostRegionOfDefender, attackerId, session.EventBus));

                // 占领边境非驻地辖区并校验双向索引与所属国家同步
                TestAssert.IsTrue(DiplomacySystem.TransferRegionOwnership(world, targetRegion, attackerId, session.EventBus));
                TestAssert.AreEqual(attackerId, world.Regions[targetRegion].OwnerVillageId);
                TestAssert.AreEqual(world.Villages[attackerId].CountryId, world.Regions[targetRegion].CountryId);
                TestAssert.AreEqual(attCountBefore + 1, world.Index.GetVillageOwnedRegions(attackerId).Count);
                TestAssert.AreEqual(defCountBefore - 1, world.Index.GetVillageOwnedRegions(defenderId).Count);
                TestAssert.AreEqual(0, world.Index.ValidateIntegrity(world).Count);
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void MakePeace_TransfersConservedReparations_EnforcesTruceAndExpiresOnTime()
        {
            string tempSaves = CreateTempDir("m4_02_peace");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261804);
                List<EntityId> villages = WorldState.SortedKeys(world.Villages);
                EntityId v0 = villages[0];
                EntityId v1 = villages[1];
                world.PlayerProfile.GrantPermission(v0, PermissionScope.VillageFull);

                DiplomaticRelationRecord rel = DiplomacySystem.GetOrCreateRelation(world, v0, v1);
                rel.RelationScore = -40;
                rel.Stance = DiplomaticStance.Rival;

                TestAssert.IsTrue(DiplomacySystem.DeclareWar(world, v0, v1, session.BalanceConfig, session.EventBus, out WarRecord war, out _));
                war.WarScore = 40;
                long totalTreasuryBefore = world.Villages[v0].Treasury + world.Villages[v1].Treasury;
                long v0Before = world.Villages[v0].Treasury;

                TestAssert.IsTrue(session.ExecuteCommand(new MakeVillagePeaceCommand(v0, war.Id)).Success);
                TestAssert.IsFalse(war.IsActive);
                TestAssert.AreEqual(DiplomaticStance.Truce, rel.Stance);
                TestAssert.IsTrue(world.Villages[v0].Treasury > v0Before, "Winner should receive reparations.");
                TestAssert.AreEqual(totalTreasuryBefore, world.Villages[v0].Treasury + world.Villages[v1].Treasury, "Reparations must conserve total treasury.");

                // 推进超过停战期验证自动解除停战
                session.AdvanceDays(session.BalanceConfig.TruceDurationDays + 30);
                TestAssert.AreNotEqual(DiplomaticStance.Truce, rel.Stance, "Truce should expire after TruceDurationDays.");
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void DiplomacyQueries_ReturnDetachedVillageDiplomacyAndActiveWarDtos()
        {
            string tempSaves = CreateTempDir("m4_02_queries");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261805);
                List<EntityId> villages = WorldState.SortedKeys(world.Villages);
                EntityId v0 = villages[0];
                EntityId v1 = villages[1];

                DiplomaticRelationRecord rel = DiplomacySystem.GetOrCreateRelation(world, v0, v1);
                rel.RelationScore = -50;
                rel.Stance = DiplomaticStance.Rival;
                TestAssert.IsTrue(DiplomacySystem.DeclareWar(world, v0, v1, session.BalanceConfig, session.EventBus, out _, out _));

                VillageDiplomacyDto dto = session.Queries.GetVillageDiplomacy(v0);
                TestAssert.IsTrue(dto != null && dto.IsAtWar && dto.MilitaryStrength > 0);
                TestAssert.AreEqual(1, dto.ActiveWars.Count);
                TestAssert.AreEqual(1, dto.Relations.Count);
                TestAssert.Throws<NotSupportedException>(() => ((IList<WarSummaryDto>)dto.ActiveWars).Clear());
                TestAssert.AreEqual(1, session.Queries.GetActiveWars().Count);
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void MacroWorld_ActiveWarSimulation_SaveLoadRoundtrip_MatchesContinuousHash100Percent()
        {
            string tempCont = CreateTempDir("m4_02_sim_cont");
            string tempSplit = CreateTempDir("m4_02_sim_split");
            try
            {
                const int seed = 20261806;
                JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
                WorldGenerationConfig macro = provider.LoadMacroWorldGenerationConfig();

                GameSession cont = new GameSession(provider, new FileSaveStorage(tempCont));
                WorldState wCont = cont.StartNewWorld(seed, macro);
                SeedWar(wCont, cont.BalanceConfig);
                cont.AdvanceDays(240);
                string contHash = wCont.ComputeDeterministicHash();

                GameSession splitA = new GameSession(provider, new FileSaveStorage(tempSplit));
                WorldState wA = splitA.StartNewWorld(seed, macro);
                SeedWar(wA, splitA.BalanceConfig);
                splitA.AdvanceDays(120);
                splitA.SaveToSlot("war_mid");

                GameSession splitB = new GameSession(provider, new FileSaveStorage(tempSplit));
                splitB.LoadFromSlot("war_mid");
                splitB.AdvanceDays(120);
                string splitHash = splitB.ActiveWorld.ComputeDeterministicHash();

                TestAssert.AreEqual(contHash, splitHash, "Active war simulation save/load roundtrip must match continuous hash 100%.");
                TestAssert.AreEqual(0, splitB.ActiveWorld.Index.ValidateIntegrity(splitB.ActiveWorld).Count);
            }
            finally
            {
                DeleteDirQuietly(tempCont);
                DeleteDirQuietly(tempSplit);
            }
        }

        private static void SeedWar(WorldState world, GlobalBalanceConfig balance)
        {
            List<EntityId> villages = WorldState.SortedKeys(world.Villages);
            DiplomaticRelationRecord rel = DiplomacySystem.GetOrCreateRelation(world, villages[0], villages[1]);
            rel.RelationScore = -60;
            rel.Stance = DiplomaticStance.Rival;
            DiplomacySystem.DeclareWar(world, villages[0], villages[1], balance, null, out _, out _);
        }

        private GameSession CreateSession(string saveDir)
        {
            return new GameSession(new JsonConfigProvider(_configDirectory), new FileSaveStorage(saveDir));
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
