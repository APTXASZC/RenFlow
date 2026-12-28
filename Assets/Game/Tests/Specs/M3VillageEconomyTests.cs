using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Queries;
using Nindoryu.Core.Common;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.Villages;
using Nindoryu.Domain.World;
using Nindoryu.Infrastructure.Config;
using Nindoryu.Infrastructure.Persistence;

namespace Nindoryu.TestSpecs
{
    /// <summary>
    /// M3-03 纯 C# 自动化测试套件：覆盖忍村五部门、部长任免、设施升级与科研修炼加成、税率治安、守恒收支账本、赤字欠薪及存读档确定性。
    /// </summary>
    public sealed class M3VillageEconomyTests
    {
        private readonly string _configDirectory;

        public M3VillageEconomyTests(string configDirectory)
        {
            _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));
        }

        public IReadOnlyList<TestCaseResult> RunAll()
        {
            List<KeyValuePair<string, Action>> cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(nameof(VillageDepartments_InitializeAllFive_AppointHeadAndUpgrade_EnforcePermissionsAndTreasury), VillageDepartments_InitializeAllFive_AppointHeadAndUpgrade_EnforcePermissionsAndTreasury),
                new KeyValuePair<string, Action>(nameof(VillageTaxRate_ValidatesBounds_AffectsTaxRevenueAndRegionSecurity), VillageTaxRate_ValidatesBounds_AffectsTaxRevenueAndRegionSecurity),
                new KeyValuePair<string, Action>(nameof(VillageMonthlyEconomy_RecordsExactConservedLedger_AndTracksDeficitUnpaidSalaries), VillageMonthlyEconomy_RecordsExactConservedLedger_AndTracksDeficitUnpaidSalaries),
                new KeyValuePair<string, Action>(nameof(VillageResearchDepartment_UpgradeIncreasesVillageTrainingFacilityBonus), VillageResearchDepartment_UpgradeIncreasesVillageTrainingFacilityBonus),
                new KeyValuePair<string, Action>(nameof(VillageEconomy_DeadDepartmentHead_ClearedOnDeathAndValidatesIntegrity), VillageEconomy_DeadDepartmentHead_ClearedOnDeathAndValidatesIntegrity),
                new KeyValuePair<string, Action>(nameof(VillageEconomy_MultiMonthSimulation_SaveLoadRoundtrip_MatchesContinuousHash), VillageEconomy_MultiMonthSimulation_SaveLoadRoundtrip_MatchesContinuousHash)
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

        public void VillageDepartments_InitializeAllFive_AppointHeadAndUpgrade_EnforcePermissionsAndTreasury()
        {
            string tempSaves = CreateTempDir("m3_03_depts");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261501);
                EntityId villageId = WorldState.SortedKeys(world.Villages)[0];
                VillageRecord village = world.Villages[villageId];
                VillageDashboardDto dash = session.Queries.GetVillageDashboard(villageId);

                TestAssert.IsTrue(dash != null && dash.Departments.Count == 5, "Village must initialize all 5 departments.");

                IReadOnlyList<EntityId> residents = world.Index.GetVillageResidents(villageId);
                EntityId candidateId = residents[residents.Count - 1];

                // 未授权被拒绝
                TestAssert.IsFalse(session.ExecuteCommand(
                    new AppointDepartmentHeadCommand(villageId, VillageDepartmentType.Administration, candidateId)).Success);
                TestAssert.IsFalse(session.ExecuteCommand(
                    new UpgradeVillageDepartmentCommand(villageId, VillageDepartmentType.Research)).Success);

                // 授予村务全权
                world.PlayerProfile.GrantPermission(villageId, PermissionScope.VillageFull);
                CommandResult appointRes = session.ExecuteCommand(
                    new AppointDepartmentHeadCommand(villageId, VillageDepartmentType.Administration, candidateId));
                TestAssert.IsTrue(appointRes.Success, appointRes.Message);
                TestAssert.AreEqual(candidateId, village.GetDepartment(VillageDepartmentType.Administration).HeadCharacterId);

                // 再次任命至经济部应自动卸任行政部（防兼任）
                TestAssert.IsTrue(session.ExecuteCommand(
                    new AppointDepartmentHeadCommand(villageId, VillageDepartmentType.Economy, candidateId)).Success);
                TestAssert.AreEqual(EntityId.None, village.GetDepartment(VillageDepartmentType.Administration).HeadCharacterId);
                TestAssert.AreEqual(candidateId, village.GetDepartment(VillageDepartmentType.Economy).HeadCharacterId);

                // 升级校验村库扣款
                village.Treasury = 500;
                TestAssert.IsFalse(session.ExecuteCommand(
                    new UpgradeVillageDepartmentCommand(villageId, VillageDepartmentType.Military)).Success,
                    "Upgrade must fail when treasury is insufficient.");

                village.Treasury = 5000;
                TestAssert.IsTrue(session.ExecuteCommand(
                    new UpgradeVillageDepartmentCommand(villageId, VillageDepartmentType.Military)).Success);
                TestAssert.AreEqual(2, village.GetDepartment(VillageDepartmentType.Military).Level);
                TestAssert.AreEqual(5000L - session.BalanceConfig.DepartmentUpgradeBaseCost, village.Treasury);
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void VillageTaxRate_ValidatesBounds_AffectsTaxRevenueAndRegionSecurity()
        {
            string tempSaves = CreateTempDir("m3_03_tax");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261502);
                EntityId villageId = WorldState.SortedKeys(world.Villages)[0];
                world.PlayerProfile.GrantPermission(villageId, PermissionScope.VillageEconomy);

                TestAssert.IsFalse(session.ExecuteCommand(new SetVillageTaxRateCommand(villageId, 10)).Success, "Tax below min must fail.");
                TestAssert.IsFalse(session.ExecuteCommand(new SetVillageTaxRateCommand(villageId, 500)).Success, "Tax above max must fail.");

                // 找出该村归属区域记录初始治安
                RegionRecord ownedRegion = null;
                foreach (EntityId rId in WorldState.SortedKeys(world.Regions))
                {
                    if (world.Regions[rId].OwnerVillageId == villageId)
                    {
                        ownedRegion = world.Regions[rId];
                        break;
                    }
                }
                TestAssert.IsTrue(ownedRegion != null);
                int secBefore = ownedRegion.Security;

                // 低税结算
                TestAssert.IsTrue(session.ExecuteCommand(new SetVillageTaxRateCommand(villageId, 60)).Success);
                VillageEconomySystem.ProcessMonthlyVillageEconomy(world, world.CurrentDate, session.BalanceConfig, session.EventBus);
                long lowTax = world.Villages[villageId].MonthlyLedger[world.Villages[villageId].MonthlyLedger.Count - 1].TaxIncome;

                // 高税结算（税收提高且治安下降）
                ownedRegion.Security = secBefore;
                TestAssert.IsTrue(session.ExecuteCommand(new SetVillageTaxRateCommand(villageId, 220)).Success);
                VillageEconomySystem.ProcessMonthlyVillageEconomy(world, world.CurrentDate, session.BalanceConfig, session.EventBus);
                long highTax = world.Villages[villageId].MonthlyLedger[world.Villages[villageId].MonthlyLedger.Count - 1].TaxIncome;

                TestAssert.IsTrue(highTax > lowTax, "Higher tax rate must yield higher tax revenue.");
                TestAssert.IsTrue(ownedRegion.Security < secBefore, "Excessive tax rate should lower region security.");
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void VillageMonthlyEconomy_RecordsExactConservedLedger_AndTracksDeficitUnpaidSalaries()
        {
            string tempSaves = CreateTempDir("m3_03_ledger");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261503);
                EntityId villageId = WorldState.SortedKeys(world.Villages)[0];
                VillageRecord village = world.Villages[villageId];

                long startTreasury = village.Treasury;
                session.AdvanceDays(30);

                VillageDashboardDto dash = session.Queries.GetVillageDashboard(villageId);
                TestAssert.IsTrue(dash.RecentLedger.Count == 1, "One month should record exactly one ledger entry.");

                VillageLedgerEntryDto entry = dash.RecentLedger[0];
                long expectedNet = (entry.TaxIncome + entry.TradeIncome) - (entry.SalaryExpense + entry.DepartmentUpkeepExpense);
                TestAssert.AreEqual(expectedNet, entry.NetBalance, "Ledger NetBalance must equal income minus expenses.");
                TestAssert.AreEqual(startTreasury + entry.NetBalance, entry.EndingTreasury, "EndingTreasury must exactly match Starting + Net.");
                TestAssert.AreEqual(village.Treasury, entry.EndingTreasury);

                // 人为制造严重财政赤字：清空村库并将居民设为低治安零税收测试欠薪与士气下跌
                village.Treasury = 0;
                foreach (EntityId rId in WorldState.SortedKeys(world.Regions))
                {
                    if (world.Regions[rId].OwnerVillageId == villageId)
                    {
                        world.Regions[rId].CivilianPopulation = 0;
                    }
                }
                village.GetDepartment(VillageDepartmentType.Economy).Level = 0;
                EntityId firstRes = world.Index.GetVillageResidents(villageId)[0];
                int moraleBefore = world.Characters[firstRes].Condition.Morale;

                VillageEconomySystem.ProcessMonthlyVillageEconomy(world, world.CurrentDate, session.BalanceConfig, session.EventBus);
                VillageLedgerEntry deficitEntry = village.MonthlyLedger[village.MonthlyLedger.Count - 1];
                TestAssert.IsTrue(deficitEntry.UnpaidSalariesCount > 0, "Deficit month must report unpaid salaries.");
                TestAssert.IsTrue(world.Characters[firstRes].Condition.Morale < moraleBefore, "Unpaid salary should lower morale.");
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void VillageResearchDepartment_UpgradeIncreasesVillageTrainingFacilityBonus()
        {
            string tempSaves = CreateTempDir("m3_03_research");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261504);
                EntityId heroId = world.PlayerProfile.ControlledCharacterId;
                CharacterRecord hero = world.Characters[heroId];
                EntityId villageId = hero.VillageId;
                VillageRecord village = world.Villages[villageId];
                world.PlayerProfile.GrantPermission(villageId, PermissionScope.VillageFull);

                double bonusLv1 = VillageEconomySystem.GetVillageFacilityTrainingBonus(world, villageId, session.BalanceConfig);
                TestAssert.AreEqual(0.0, bonusLv1);

                village.Treasury = 10000;
                TestAssert.IsTrue(session.ExecuteCommand(
                    new UpgradeVillageDepartmentCommand(villageId, VillageDepartmentType.Research)).Success);
                TestAssert.IsTrue(session.ExecuteCommand(
                    new UpgradeVillageDepartmentCommand(villageId, VillageDepartmentType.Research)).Success);

                double bonusLv3 = VillageEconomySystem.GetVillageFacilityTrainingBonus(world, villageId, session.BalanceConfig);
                TestAssert.AreEqual(2 * session.BalanceConfig.FacilityBonusPerLevel, bonusLv3);

                // 验证修炼收益因设施加成显著提升
                hero.Condition.Fatigue = 0;
                hero.Condition.InjurySeverity = 0;
                hero.TrainingQueue.Clear();
                hero.TrainingQueue.Add(new TrainingTask(TrainingType.ChakraRefining, 2, TrainingIntensity.Normal));
                CharacterRecord clone = new CharacterRecord
                {
                    Id = hero.Id,
                    Name = hero.Name,
                    BirthDay = hero.BirthDay,
                    IsAlive = true,
                    Attributes = new CoreAttributes(hero.Attributes.Body, hero.Attributes.Agility, hero.Attributes.Mind, hero.Attributes.Perception, hero.Attributes.ChakraPool, hero.Attributes.ChakraControl),
                    Talents = new CharacterTalents(hero.Talents.BodyPotential, hero.Talents.ChakraPotential, hero.Talents.NinjutsuPotential, hero.Talents.TaijutsuPotential, hero.Talents.GenjutsuPotential, hero.Talents.CombatPotential),
                    Bloodline = hero.Bloodline,
                    TrainingQueue = new List<TrainingTask> { new TrainingTask(TrainingType.ChakraRefining, 2, TrainingIntensity.Normal) }
                };

                DailyTrainingReport boosted = TrainingSystem.ProcessDailyTraining(
                    hero, world, world.CurrentDate, session.BalanceConfig, session.SkillCatalog, new DeterministicRng(42), facilityBonus: bonusLv3, bloodlineCatalog: session.BloodlineCatalog);
                DailyTrainingReport baseline = TrainingSystem.ProcessDailyTraining(
                    clone, world, world.CurrentDate, session.BalanceConfig, session.SkillCatalog, new DeterministicRng(42), facilityBonus: 0.0, bloodlineCatalog: session.BloodlineCatalog);

                TestAssert.IsTrue(boosted.ProgressGained > baseline.ProgressGained, "Upgraded research facility must boost training progress.");
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void VillageEconomy_DeadDepartmentHead_ClearedOnDeathAndValidatesIntegrity()
        {
            string tempSaves = CreateTempDir("m3_03_dead_head");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261505);
                EntityId villageId = WorldState.SortedKeys(world.Villages)[0];
                VillageDepartmentState dept = world.Villages[villageId].GetDepartment(VillageDepartmentType.Intelligence);
                EntityId headId = dept.HeadCharacterId;
                TestAssert.IsTrue(headId.IsValid, "Starter village should have appointed department heads.");

                LineageSystem.KillCharacter(world, headId, "病逝", session.BalanceConfig, session.EventBus);
                TestAssert.AreEqual(EntityId.None, dept.HeadCharacterId, "Deceased head must be cleared immediately.");
                TestAssert.AreEqual(0, world.Index.ValidateIntegrity(world).Count);
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void VillageEconomy_MultiMonthSimulation_SaveLoadRoundtrip_MatchesContinuousHash()
        {
            string tempCont = CreateTempDir("m3_03_sim_cont");
            string tempSplit = CreateTempDir("m3_03_sim_split");
            try
            {
                const int seed = 20261506;
                GameSession contSession = CreateSession(tempCont);
                WorldState wCont = contSession.StartNewWorld(seed);
                EntityId vId = WorldState.SortedKeys(wCont.Villages)[0];
                wCont.PlayerProfile.GrantPermission(vId, PermissionScope.VillageFull);
                contSession.ExecuteCommand(new UpgradeVillageDepartmentCommand(vId, VillageDepartmentType.Economy));
                contSession.ExecuteCommand(new SetVillageTaxRateCommand(vId, 130));
                contSession.AdvanceDays(240);
                string contHash = wCont.ComputeDeterministicHash();

                GameSession splitA = CreateSession(tempSplit);
                WorldState wA = splitA.StartNewWorld(seed);
                wA.PlayerProfile.GrantPermission(vId, PermissionScope.VillageFull);
                splitA.ExecuteCommand(new UpgradeVillageDepartmentCommand(vId, VillageDepartmentType.Economy));
                splitA.ExecuteCommand(new SetVillageTaxRateCommand(vId, 130));
                splitA.AdvanceDays(120);
                splitA.SaveToSlot("village_mid");

                GameSession splitB = CreateSession(tempSplit);
                splitB.LoadFromSlot("village_mid");
                splitB.AdvanceDays(120);
                string splitHash = splitB.ActiveWorld.ComputeDeterministicHash();

                TestAssert.AreEqual(contHash, splitHash, "Village economy save/load roundtrip must match continuous hash 100%.");
                TestAssert.IsTrue(splitB.ActiveWorld.Villages[vId].MonthlyLedger.Count == 8, "Should have 8 monthly ledger records.");
                TestAssert.AreEqual(0, splitB.ActiveWorld.Index.ValidateIntegrity(splitB.ActiveWorld).Count);
            }
            finally
            {
                DeleteDirQuietly(tempCont);
                DeleteDirQuietly(tempSplit);
            }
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
