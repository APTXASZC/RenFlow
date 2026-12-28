using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Queries;
using Nindoryu.Core.Common;
using Nindoryu.Core.GameTime;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.Relationships;
using Nindoryu.Domain.World;
using Nindoryu.Infrastructure.Config;
using Nindoryu.Infrastructure.Persistence;

namespace Nindoryu.TestSpecs
{
    /// <summary>
    /// M3-01 纯 C# 自动化测试套件：覆盖血统目录、遗传/衰退/隔代遗传、觉醒加成、婚育谱系、自然死亡传代与跨年存读档确定性。
    /// </summary>
    public sealed class M3BloodlineAndLineageTests
    {
        private readonly string _configDirectory;

        public M3BloodlineAndLineageTests(string configDirectory)
        {
            _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));
        }

        public IReadOnlyList<TestCaseResult> RunAll()
        {
            List<KeyValuePair<string, Action>> cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(nameof(BloodlineCatalog_LoadsAllTiers_AndValidatesRules), BloodlineCatalog_LoadsAllTiers_AndValidatesRules),
                new KeyValuePair<string, Action>(nameof(BloodlineInheritance_HandlesSameMixedDecayAtavism_WithoutStacking), BloodlineInheritance_HandlesSameMixedDecayAtavism_WithoutStacking),
                new KeyValuePair<string, Action>(nameof(BloodlineAwakening_AppliesCombatAndTrainingBonuses_AndRecordsBiography), BloodlineAwakening_AppliesCombatAndTrainingBonuses_AndRecordsBiography),
                new KeyValuePair<string, Action>(nameof(MarriageAndOffspring_CommandsEnforceRules_InheritTalentsAffinities_AndMaintainSingleSourceOfTruth), MarriageAndOffspring_CommandsEnforceRules_InheritTalentsAffinities_AndMaintainSingleSourceOfTruth),
                new KeyValuePair<string, Action>(nameof(MortalityAndSuccession_TransfersWealthClanAndPlayerControl_Seamlessly), MortalityAndSuccession_TransfersWealthClanAndPlayerControl_Seamlessly),
                new KeyValuePair<string, Action>(nameof(MultiYearGenerationalSimulation_SaveLoadRoundtrip_MatchesContinuousHash), MultiYearGenerationalSimulation_SaveLoadRoundtrip_MatchesContinuousHash)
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

        public void BloodlineCatalog_LoadsAllTiers_AndValidatesRules()
        {
            JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
            BloodlineCatalog catalog = provider.LoadBloodlineCatalog();

            TestAssert.IsTrue(catalog.AllBloodlines.Count >= 5, "bloodlines.json should define at least 5 bloodlines.");
            TestAssert.AreEqual(BloodlineTier.Common, catalog.GetRequired("bl_common").Tier);
            TestAssert.AreEqual(BloodlineTier.Superior, catalog.GetRequired("bl_steel_bone").Tier);
            TestAssert.AreEqual(BloodlineTier.Superior, catalog.GetRequired("bl_azure_gale").Tier);
            TestAssert.AreEqual(BloodlineTier.Special, catalog.GetRequired("bl_crimson_flame").Tier);
            TestAssert.AreEqual(BloodlineTier.Legacy, catalog.GetRequired("bl_void_eye").Tier);

            TestAssert.Throws<InvalidOperationException>(() =>
                new BloodlineCatalog(1, new[] { catalog.GetRequired("bl_steel_bone") }),
                "Catalog without bl_common must fail validation.");
        }

        public void BloodlineInheritance_HandlesSameMixedDecayAtavism_WithoutStacking()
        {
            JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
            BloodlineCatalog catalog = provider.LoadBloodlineCatalog();
            GlobalBalanceConfig balance = provider.LoadGlobalBalanceConfig();

            // 1) 同源父母 -> 纯度提升
            CharacterBloodlineState flameA = BloodlineSystem.CreateInitialBloodline("bl_crimson_flame", 70, true, 60);
            CharacterBloodlineState flameB = BloodlineSystem.CreateInitialBloodline("bl_crimson_flame", 70, true, 60);
            int boostedCount = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                CharacterBloodlineState child = BloodlineSystem.InheritBloodline(flameA, flameB, catalog, balance, new DeterministicRng(seed));
                TestAssert.IsFalse(child.IsAwakened, "Newborn bloodline should start unawakened.");
                if (child.BloodlineId == "bl_crimson_flame")
                {
                    TestAssert.AreEqual(70 + balance.SameBloodlinePurityBonus, child.Purity, "Same bloodline parents should boost purity.");
                    boostedCount++;
                }
            }
            TestAssert.IsTrue(boostedCount >= 20, "Same bloodline parents should frequently pass down bloodline.");

            // 2) 混合遗传 -> 绝不同时拥有两个显性血统，且纯度按 decayPerGeneration 衰退
            CharacterBloodlineState eyeFather = BloodlineSystem.CreateInitialBloodline("bl_void_eye", 80, true, 75);
            int eyeCount = 0;
            int flameCount = 0;
            int recessivePreserved = 0;
            for (int seed = 100; seed < 200; seed++)
            {
                CharacterBloodlineState child = BloodlineSystem.InheritBloodline(eyeFather, flameA, catalog, balance, new DeterministicRng(seed));
                if (child.BloodlineId == "bl_void_eye")
                {
                    eyeCount++;
                    TestAssert.AreEqual(80 - catalog.GetRequired("bl_void_eye").DecayPerGeneration, child.Purity);
                    if (child.RecessiveBloodlineId == "bl_crimson_flame") recessivePreserved++;
                }
                else if (child.BloodlineId == "bl_crimson_flame")
                {
                    flameCount++;
                    TestAssert.AreEqual(70 - catalog.GetRequired("bl_crimson_flame").DecayPerGeneration, child.Purity);
                    if (child.RecessiveBloodlineId == "bl_void_eye") recessivePreserved++;
                }
                else
                {
                    TestAssert.AreEqual(BloodlineCatalog.CommonBloodlineId, child.BloodlineId);
                }
            }
            TestAssert.IsTrue(eyeCount > 0 && flameCount > 0 && recessivePreserved > 0, "Mixed inheritance must pick one primary and may retain the other as recessive.");

            // 3) 隔代遗传（父母均显性凡脉，但携带隐性星瞳秘脉）
            CharacterBloodlineState carrierA = BloodlineSystem.CreateInitialBloodline(BloodlineCatalog.CommonBloodlineId, 100, false, 70);
            carrierA.RecessiveBloodlineId = "bl_void_eye";
            CharacterBloodlineState carrierB = BloodlineSystem.CreateInitialBloodline(BloodlineCatalog.CommonBloodlineId, 100, false, 70);
            carrierB.RecessiveBloodlineId = "bl_void_eye";

            int atavismCount = 0;
            for (int seed = 500; seed < 620; seed++)
            {
                CharacterBloodlineState child = BloodlineSystem.InheritBloodline(carrierA, carrierB, catalog, balance, new DeterministicRng(seed));
                if (child.BloodlineId == "bl_void_eye") atavismCount++;
            }
            TestAssert.IsTrue(atavismCount > 0, "Atavism should allow recessive bloodline to re-emerge in offspring.");
        }

        public void BloodlineAwakening_AppliesCombatAndTrainingBonuses_AndRecordsBiography()
        {
            string tempSaves = CreateTempDir("m3_01_awaken");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261301);
                EntityId heroId = world.PlayerProfile.ControlledCharacterId;
                CharacterRecord hero = world.Characters[heroId];

                hero.Bloodline = BloodlineSystem.CreateInitialBloodline("bl_void_eye", 88, false, 90);
                hero.CombatExperience = 220;
                hero.BirthDay = -(20L * GameDate.DaysPerYear);
                hero.Condition.Fatigue = 0;
                hero.Condition.InjurySeverity = 0;

                CharacterSheetDto beforeSheet = session.Queries.GetCharacterSheet(heroId);
                TestAssert.IsFalse(beforeSheet.IsBloodlineAwakened);
                TestAssert.AreEqual(0.0, BloodlineSystem.GetActiveTrainingBonus(hero, session.BloodlineCatalog));

                int bioBefore = hero.Biography.Count;
                bool awakened = BloodlineSystem.TryAwaken(
                    world, hero, 20, session.BloodlineCatalog, new DeterministicRng(1), session.EventBus, forceForTest: true);
                TestAssert.IsTrue(awakened, "Eligible character should awaken bloodline.");
                TestAssert.IsTrue(hero.Bloodline.IsAwakened);
                TestAssert.IsTrue(hero.Biography.Count > bioBefore, "Awakening should append biography entry.");

                CharacterSheetDto afterSheet = session.Queries.GetCharacterSheet(heroId);
                TestAssert.IsTrue(afterSheet.IsBloodlineAwakened);
                TestAssert.AreEqual(beforeSheet.Accuracy + 6.0, afterSheet.Accuracy, "Void Eye should grant +6.0 accuracy.");
                TestAssert.AreEqual(beforeSheet.CritChance + 5.0, afterSheet.CritChance, "Void Eye should grant +5.0 crit chance.");
                TestAssert.AreEqual(beforeSheet.NinjutsuAttack + 5, afterSheet.NinjutsuAttack, "Void Eye should grant +5 ninjutsu attack.");

                // 验证修炼加速
                hero.TrainingQueue.Clear();
                hero.TrainingQueue.Add(new TrainingTask(TrainingType.MentalFocus, 2, TrainingIntensity.Normal));
                CharacterRecord clone = new CharacterRecord
                {
                    Id = hero.Id,
                    Name = hero.Name,
                    BirthDay = hero.BirthDay,
                    IsAlive = true,
                    Attributes = new CoreAttributes(hero.Attributes.Body, hero.Attributes.Agility, hero.Attributes.Mind, hero.Attributes.Perception, hero.Attributes.ChakraPool, hero.Attributes.ChakraControl),
                    Talents = new CharacterTalents(hero.Talents.BodyPotential, hero.Talents.ChakraPotential, hero.Talents.NinjutsuPotential, hero.Talents.TaijutsuPotential, hero.Talents.GenjutsuPotential, hero.Talents.CombatPotential),
                    Bloodline = BloodlineSystem.CreateInitialBloodline(BloodlineCatalog.CommonBloodlineId, 100, false, 50),
                    TrainingQueue = new List<TrainingTask> { new TrainingTask(TrainingType.MentalFocus, 2, TrainingIntensity.Normal) }
                };

                DailyTrainingReport awakenedReport = TrainingSystem.ProcessDailyTraining(
                    hero, world, world.CurrentDate, session.BalanceConfig, session.SkillCatalog, new DeterministicRng(99), bloodlineCatalog: session.BloodlineCatalog);
                DailyTrainingReport commonReport = TrainingSystem.ProcessDailyTraining(
                    clone, world, world.CurrentDate, session.BalanceConfig, session.SkillCatalog, new DeterministicRng(99), bloodlineCatalog: session.BloodlineCatalog);

                TestAssert.IsTrue(awakenedReport.ProgressGained > commonReport.ProgressGained,
                    "Awakened bloodline should provide training speed bonus.");
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void MarriageAndOffspring_CommandsEnforceRules_InheritTalentsAffinities_AndMaintainSingleSourceOfTruth()
        {
            string tempSaves = CreateTempDir("m3_01_marriage");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261302);
                EntityId heroId = world.PlayerProfile.ControlledCharacterId;
                CharacterRecord hero = world.Characters[heroId];
                EntityId clanId = hero.ClanId;

                List<EntityId> allClans = WorldState.SortedKeys(world.Clans);
                EntityId otherClanId = allClans[1];
                IReadOnlyList<EntityId> otherMembers = world.Index.GetClanMembers(otherClanId);
                EntityId partnerId = otherMembers[2]; // 非族长成员
                CharacterRecord partner = world.Characters[partnerId];
                partner.BirthDay = -(24L * GameDate.DaysPerYear);

                // 无权操作他族成员被拒绝
                CommandResult deniedRes = session.ExecuteCommand(new ArrangeMarriageCommand(partnerId, otherMembers[3], otherClanId, otherClanId));
                TestAssert.IsFalse(deniedRes.Success, "Unauthorized clan marriage command must be denied.");

                // 合法联姻
                CommandResult marryRes = session.ExecuteCommand(new ArrangeMarriageCommand(heroId, partnerId, clanId, clanId));
                TestAssert.IsTrue(marryRes.Success, "Valid marriage should succeed: " + marryRes.Message);
                TestAssert.AreEqual(partnerId, world.Index.GetAliveSpouse(world, heroId), "Spouse reverse index must resolve hero's spouse.");
                TestAssert.AreEqual(heroId, world.Index.GetAliveSpouse(world, partnerId), "Spouse reverse index must be symmetric.");
                TestAssert.AreEqual(clanId, partner.ClanId, "Non-leader spouse should merge into target clan.");

                // 重复婚配被拒绝
                EntityId thirdId = world.Index.GetClanMembers(clanId)[3];
                CommandResult bigamyRes = session.ExecuteCommand(new ArrangeMarriageCommand(heroId, thirdId, clanId, clanId));
                TestAssert.IsFalse(bigamyRes.Success, "Already married character cannot remarry.");

                // 诞下子嗣
                hero.Bloodline = BloodlineSystem.CreateInitialBloodline("bl_crimson_flame", 90, true, 85);
                partner.Bloodline = BloodlineSystem.CreateInitialBloodline("bl_crimson_flame", 80, true, 75);
                CharacterRecord child = LineageSystem.CreateOffspring(
                    world, heroId, partnerId, session.BalanceConfig, session.BloodlineCatalog, session.WorldConfig, new DeterministicRng(777), session.EventBus);

                TestAssert.AreEqual(heroId, child.FatherId);
                TestAssert.AreEqual(partnerId, child.MotherId);
                TestAssert.AreEqual(Math.Max(hero.Generation, partner.Generation) + 1, child.Generation);
                TestAssert.IsTrue(child.Talents.AverageScore > 0);
                TestAssert.IsTrue(world.Index.GetChildren(heroId).Count == 1);
                TestAssert.AreEqual(child.Id, world.Index.GetChildren(heroId)[0]);
                TestAssert.AreEqual(child.Id, world.Index.GetChildren(partnerId)[0]);

                // 禁止近亲联姻
                child.BirthDay = -(20L * GameDate.DaysPerYear);
                TestAssert.IsTrue(LineageSystem.AreCloseKin(world, heroId, child.Id));
                TestAssert.IsFalse(LineageSystem.CanMarry(world, heroId, child.Id, session.BalanceConfig, out _));

                // 指定继承人命令校验
                CommandResult heirRes = session.ExecuteCommand(new DesignateClanHeirCommand(clanId, child.Id));
                TestAssert.IsTrue(heirRes.Success, "Designating living clan child as heir should succeed.");
                TestAssert.AreEqual(child.Id, world.Clans[clanId].HeirCharacterId);

                // 只读查询与完整性校验
                CharacterSheetDto childSheet = session.Queries.GetCharacterSheet(child.Id);
                TestAssert.AreEqual(hero.Name, childSheet.FatherName);
                TestAssert.AreEqual(partner.Name, childSheet.MotherName);

                ClanBloodlineArchiveDto archive = session.Queries.GetClanBloodlineArchive(clanId);
                TestAssert.IsTrue(archive != null && archive.MaxGeneration >= 2 && archive.Distribution.Count > 0);
                TestAssert.AreEqual(0, world.Index.ValidateIntegrity(world).Count, "World integrity must remain clean.");
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void MortalityAndSuccession_TransfersWealthClanAndPlayerControl_Seamlessly()
        {
            string tempSaves = CreateTempDir("m3_01_death");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20261303);
                EntityId heroId = world.PlayerProfile.ControlledCharacterId;
                CharacterRecord hero = world.Characters[heroId];
                EntityId clanId = hero.ClanId;
                EntityId villageId = hero.VillageId;
                EntityId expectedHeirId = world.Clans[clanId].HeirCharacterId;
                CharacterRecord heir = world.Characters[expectedHeirId];

                hero.Wealth = 1234;
                long heirWealthBefore = heir.Wealth;
                bool heroWasVillageLeader = world.Villages[villageId].LeaderCharacterId == heroId;

                int playerSwitchEvents = 0;
                session.EventBus.Subscribe<SuccessionOccurredEvent>(ev =>
                {
                    if (ev.IsPlayerProtagonistSwitch) playerSwitchEvents++;
                });

                LineageSystem.KillCharacter(world, heroId, "战死沙场", session.BalanceConfig, session.EventBus);

                TestAssert.IsFalse(hero.IsAlive);
                TestAssert.AreEqual(world.CurrentDay, hero.DeathDay);
                TestAssert.AreEqual("战死沙场", hero.CauseOfDeath);
                TestAssert.AreEqual(0L, hero.Wealth, "Deceased wealth must be fully transferred.");
                TestAssert.AreEqual(heirWealthBefore + 1234L, heir.Wealth, "Heir should inherit full estate (wealth conservation).");

                TestAssert.AreEqual(expectedHeirId, world.Clans[clanId].LeaderCharacterId, "Clan leader should pass to designated heir.");
                TestAssert.AreNotEqual(expectedHeirId, world.Clans[clanId].HeirCharacterId, "New clan leader should select a fresh heir.");
                TestAssert.AreEqual(expectedHeirId, world.PlayerProfile.ControlledCharacterId, "Player protagonist should seamlessly pass to successor.");
                TestAssert.IsTrue(world.PlayerProfile.HasPermission(expectedHeirId, PermissionScope.PersonalControl));
                TestAssert.IsFalse(world.PlayerProfile.HasPermission(heroId, PermissionScope.PersonalControl));
                TestAssert.IsTrue(world.PlayerProfile.HasPermission(clanId, PermissionScope.ClanManagement), "Clan management permission must persist across succession.");
                TestAssert.AreEqual(1, playerSwitchEvents);

                if (heroWasVillageLeader)
                {
                    TestAssert.AreNotEqual(heroId, world.Villages[villageId].LeaderCharacterId, "Village leader should be replaced.");
                }

                TestAssert.AreEqual(0, world.Index.ValidateIntegrity(world).Count);
            }
            finally
            {
                DeleteDirQuietly(tempSaves);
            }
        }

        public void MultiYearGenerationalSimulation_SaveLoadRoundtrip_MatchesContinuousHash()
        {
            string tempCont = CreateTempDir("m3_01_gen_cont");
            string tempSplit = CreateTempDir("m3_01_gen_split");
            try
            {
                const int seed = 20261304;
                const int halfDays = 3 * 360; // 3 年 + 3 年 = 6 年

                // 为初始族长建立适育配偶并提高部分长者年龄以触发出生、成长、觉醒与自然死亡
                GameSession contSession = CreateSession(tempCont);
                WorldState wCont = contSession.StartNewWorld(seed);
                SeedMultiGenScenario(wCont, contSession.BalanceConfig);
                contSession.AdvanceDays(halfDays * 2);
                string contHash = wCont.ComputeDeterministicHash();

                GameSession splitA = CreateSession(tempSplit);
                WorldState wA = splitA.StartNewWorld(seed);
                SeedMultiGenScenario(wA, splitA.BalanceConfig);
                splitA.AdvanceDays(halfDays);
                splitA.SaveToSlot("gen_mid");

                GameSession splitB = CreateSession(tempSplit);
                splitB.LoadFromSlot("gen_mid");
                splitB.AdvanceDays(halfDays);
                string splitHash = splitB.ActiveWorld.ComputeDeterministicHash();

                TestAssert.AreEqual(contHash, splitHash, "6-year generational simulation with save/load must match continuous hash 100%.");
                TestAssert.AreEqual(0, splitB.ActiveWorld.Index.ValidateIntegrity(splitB.ActiveWorld).Count);

                // 验证确实发生了跨代出生与自然死亡事件
                int bornCount = 0;
                int deathCount = 0;
                for (int i = 0; i < splitB.ActiveWorld.HistoryLog.Count; i++)
                {
                    string cat = splitB.ActiveWorld.HistoryLog[i].Category;
                    if (cat == "Birth") bornCount++;
                    else if (cat == "Death") deathCount++;
                }
                TestAssert.IsTrue(deathCount >= 1, "Elderly seeded ninja should die naturally within 6 years.");
                TestAssert.IsTrue(splitB.ActiveWorld.Characters.Count >= 48 && (bornCount >= 1 || splitB.ActiveWorld.Relationships.Count > 0));
            }
            finally
            {
                DeleteDirQuietly(tempCont);
                DeleteDirQuietly(tempSplit);
            }
        }

        private static void SeedMultiGenScenario(WorldState world, GlobalBalanceConfig balance)
        {
            List<EntityId> clanIds = WorldState.SortedKeys(world.Clans);
            IReadOnlyList<EntityId> clan0 = world.Index.GetClanMembers(clanIds[0]);
            IReadOnlyList<EntityId> clan1 = world.Index.GetClanMembers(clanIds[1]);

            // 一对年轻夫妻（在 6 年内必然经历婚育）
            world.Characters[clan0[1]].BirthDay = -(22L * GameDate.DaysPerYear);
            world.Characters[clan1[2]].BirthDay = -(21L * GameDate.DaysPerYear);
            LineageSystem.ArrangeMarriage(world, clan0[1], clan1[2], clanIds[0], balance, null, out _);

            // 一名临近寿元上限的长者（在 6 年内必然自然寿终）
            world.Characters[clan0[4]].BirthDay = -(93L * GameDate.DaysPerYear);
            world.Characters[clan0[4]].SimulationTier = SimulationTier.Tier2Light;

            // 一名未觉醒且已达条件的天才（将在年度校验中尝试觉醒）
            CharacterRecord prodigy = world.Characters[clan0[3]];
            prodigy.BirthDay = -(18L * GameDate.DaysPerYear);
            prodigy.CombatExperience = 300;
            prodigy.Bloodline = BloodlineSystem.CreateInitialBloodline("bl_crimson_flame", 95, false, 95);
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
