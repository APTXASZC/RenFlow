using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Ports;
using Nindoryu.Application.Queries;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Battle;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.World;
using Nindoryu.Infrastructure.Config;
using Nindoryu.Infrastructure.Persistence;

namespace Nindoryu.TestSpecs
{
    /// <summary>
    /// M5-02 纯 C# 自动化测试套件：覆盖 A/S 级忍术扩充、血统目录扩充、血继秘术门禁、通灵契约命令与纯 C# SRPG 通灵召唤/退场接口。
    /// </summary>
    public sealed class M5ContentAndSummonTests
    {
        private readonly string _configDirectory;

        public M5ContentAndSummonTests(string configDirectory)
        {
            _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));
        }

        public IReadOnlyList<TestCaseResult> RunAll()
        {
            List<KeyValuePair<string, Action>> cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(nameof(ContentCatalogs_LoadExpandedSkillsBloodlinesAndSummons_AndValidateAll), ContentCatalogs_LoadExpandedSkillsBloodlinesAndSummons_AndValidateAll),
                new KeyValuePair<string, Action>(nameof(BloodlineSecretArts_EnforceAwakenedBloodlineGate_AndLearnThroughCommand), BloodlineSecretArts_EnforceAwakenedBloodlineGate_AndLearnThroughCommand),
                new KeyValuePair<string, Action>(nameof(SignSummonContractCommand_ValidatesPrerequisitesFee_AndAutoTeachesSummonSkill), SignSummonContractCommand_ValidatesPrerequisitesFee_AndAutoTeachesSummonSkill),
                new KeyValuePair<string, Action>(nameof(BattleEngine_SummonContractBeast_SpawnsActsExpiresAndDismissesOnOwnerDefeat), BattleEngine_SummonContractBeast_SpawnsActsExpiresAndDismissesOnOwnerDefeat),
                new KeyValuePair<string, Action>(nameof(BattleEngine_HighTierSkillsAndSummon_Preserve100PercentDeterministicBattleHash), BattleEngine_HighTierSkillsAndSummon_Preserve100PercentDeterministicBattleHash),
                new KeyValuePair<string, Action>(nameof(SummonContractAndHighTierSkills_SaveLoadRoundtrip_PreservesDeterministicHash), SummonContractAndHighTierSkills_SaveLoadRoundtrip_PreservesDeterministicHash)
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

        public void ContentCatalogs_LoadExpandedSkillsBloodlinesAndSummons_AndValidateAll()
        {
            JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
            SkillCatalog skills = provider.LoadSkillCatalog();
            BloodlineCatalog bloodlines = provider.LoadBloodlineCatalog();
            SummonCatalog summons = provider.LoadSummonCatalog();

            TestAssert.IsTrue(skills.AllSkills.Count >= 25, "Expanded skills catalog should have >= 25 skills.");
            TestAssert.IsTrue(skills.GetByRank(SkillRank.A).Count >= 5, "Should include at least 5 A-rank skills.");
            TestAssert.IsTrue(skills.GetByRank(SkillRank.S).Count >= 4, "Should include S-rank forbidden and bloodline skills.");
            TestAssert.IsTrue(skills.GetByBloodline("bl_steel_bone").Count == 1);
            TestAssert.IsTrue(skills.GetByBloodline("bl_crimson_flame").Count == 1);
            TestAssert.IsTrue(skills.GetByBloodline("bl_void_eye").Count == 1);
            TestAssert.IsTrue(skills.GetByBloodline("bl_frost_tide").Count == 1);
            TestAssert.IsTrue(skills.TryGet("sk_summon_contract_beast", out SkillConfig summonSkill));
            TestAssert.IsTrue(summonSkill.RequiresSummonContract);

            TestAssert.AreEqual(8, bloodlines.AllBloodlines.Count, "Expanded bloodlines catalog should contain 8 bloodlines.");
            TestAssert.IsTrue(bloodlines.TryGet("bl_frost_tide", out _));
            TestAssert.IsTrue(bloodlines.TryGet("bl_earth_bastion", out _));
            TestAssert.IsTrue(bloodlines.TryGet("bl_thunder_emperor", out _));

            TestAssert.AreEqual(5, summons.AllSummons.Count, "Summons catalog should cover all 5 elements.");
            TestAssert.AreEqual(1, summons.GetByElement(ChakraElement.Flame).Count);
            TestAssert.AreEqual(1, summons.GetByElement(ChakraElement.Gale).Count);
            TestAssert.AreEqual(1, summons.GetByElement(ChakraElement.Thunder).Count);
            TestAssert.AreEqual(1, summons.GetByElement(ChakraElement.Earth).Count);
            TestAssert.AreEqual(1, summons.GetByElement(ChakraElement.Tide).Count);
        }

        public void BloodlineSecretArts_EnforceAwakenedBloodlineGate_AndLearnThroughCommand()
        {
            string tempSaves = CreateTempDir("m5_02_bl_gate");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20262101);
                EntityId heroId = world.PlayerProfile.ControlledCharacterId;
                CharacterRecord hero = world.Characters[heroId];

                hero.Attributes = new CoreAttributes(60, 60, 60, 60, 60, 60);
                hero.Bloodline = BloodlineSystem.CreateInitialBloodline("bl_crimson_flame", 85, false, 80);

                // 未觉醒绯焰灵脉禁止学习绯焰秘术
                CommandResult deniedUnawakened = session.ExecuteCommand(new LearnNinjaSkillCommand(heroId, "sk_bl_crimson_phoenix"));
                TestAssert.IsFalse(deniedUnawakened.Success, "Unawakened bloodline must not learn secret art.");

                // 错误血统禁止学习星瞳秘术
                hero.Bloodline.IsAwakened = true;
                CommandResult deniedWrong = session.ExecuteCommand(new LearnNinjaSkillCommand(heroId, "sk_bl_void_star_gaze"));
                TestAssert.IsFalse(deniedWrong.Success, "Wrong bloodline must not learn another bloodline secret art.");

                // 正确觉醒血统可习得，且提升技能质量分
                double qualityBefore = SkillLearningService.ComputeCharacterSkillQualityScore(hero, session.SkillCatalog, session.BalanceConfig);
                CommandResult ok = session.ExecuteCommand(new LearnNinjaSkillCommand(heroId, "sk_bl_crimson_phoenix"));
                TestAssert.IsTrue(ok.Success, ok.Message);
                double qualityAfter = SkillLearningService.ComputeCharacterSkillQualityScore(hero, session.SkillCatalog, session.BalanceConfig);
                TestAssert.IsTrue(qualityAfter > qualityBefore, "Learning S-rank bloodline art must raise skill quality score.");
            }
            finally
            {
                CleanupDir(tempSaves);
            }
        }

        public void SignSummonContractCommand_ValidatesPrerequisitesFee_AndAutoTeachesSummonSkill()
        {
            string tempSaves = CreateTempDir("m5_02_contract");
            try
            {
                GameSession session = CreateSession(tempSaves);
                WorldState world = session.StartNewWorld(20262102);
                EntityId heroId = world.PlayerProfile.ControlledCharacterId;
                CharacterRecord hero = world.Characters[heroId];
                ClanRecord clan = world.Clans[hero.ClanId];

                // 属性不足拒绝
                hero.Attributes = new CoreAttributes(20, 20, 10, 20, 20, 10);
                hero.Wealth = 2000;
                CommandResult deniedAttr = session.ExecuteCommand(new SignSummonContractCommand(heroId, "sum_flame_salamander"));
                TestAssert.IsFalse(deniedAttr.Success, "Insufficient Mind/Control must reject summon contract.");

                // 资金不足拒绝
                hero.Attributes = new CoreAttributes(35, 35, 40, 35, 40, 40);
                hero.Wealth = 100;
                CommandResult deniedFunds = session.ExecuteCommand(new SignSummonContractCommand(heroId, "sum_flame_salamander"));
                TestAssert.IsFalse(deniedFunds.Success, "Insufficient funds must reject summon contract.");

                // 使用忍族经费签约并严格扣费守恒
                long clanWealthBefore = clan.Wealth;
                long fee = session.SummonCatalog.GetRequired("sum_flame_salamander").ContractFee;
                CommandResult ok = session.ExecuteCommand(new SignSummonContractCommand(heroId, "sum_flame_salamander", clan.Id));
                TestAssert.IsTrue(ok.Success, ok.Message);
                TestAssert.AreEqual(clanWealthBefore - fee, clan.Wealth, "Summon contract fee must be deducted accurately.");
                TestAssert.AreEqual("sum_flame_salamander", hero.SummonContractId);
                TestAssert.IsTrue(SkillLearningService.HasSkill(hero, "sk_summon_contract_beast"), "Signing contract must auto-teach summon skill.");

                CharacterSheetDto sheet = session.Queries.GetCharacterSheet(heroId);
                TestAssert.AreEqual("sum_flame_salamander", sheet.SummonContractId);
                TestAssert.AreEqual("炎狱蝾螈", sheet.SummonContractName);
                TestAssert.AreEqual(5, session.Queries.GetSummonCatalogSummary().Count);
            }
            finally
            {
                CleanupDir(tempSaves);
            }
        }

        public void BattleEngine_SummonContractBeast_SpawnsActsExpiresAndDismissesOnOwnerDefeat()
        {
            JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
            GlobalBalanceConfig balance = provider.LoadGlobalBalanceConfig();
            SkillCatalog skills = provider.LoadSkillCatalog();
            TerrainCatalog terrains = provider.LoadTerrainCatalog();
            SummonCatalog summons = provider.LoadSummonCatalog();

            BattleGrid grid = new BattleGrid(10, 10, terrains, TerrainType.Plain);
            grid.SetObstacle(new GridCoord(2, 2), true);

            CharacterRecord summoner = CreateBattleNinja(1, "唤兽上忍", new CoreAttributes(40, 45, 50, 40, 60, 48), ChakraElement.Flame, skills, "sum_flame_salamander",
                "sk_basic_strike", "sk_summon_contract_beast");
            CharacterRecord enemy = CreateBattleNinja(2, "强敌", new CoreAttributes(40, 35, 35, 35, 40, 35), ChakraElement.Gale, skills, string.Empty,
                "sk_basic_strike");

            BattleEngine engine = new BattleEngine(
                grid,
                new[]
                {
                    new BattleUnitPlacement(summoner, BattleTeam.Player, new GridCoord(2, 3)),
                    new BattleUnitPlacement(enemy, BattleTeam.Enemy, new GridCoord(6, 3))
                },
                seed: 20262103,
                balance: balance,
                skillCatalog: skills,
                terrainCatalog: terrains,
                summonCatalog: summons);

            TestAssert.AreEqual(summoner.Id, engine.ActiveUnitId, "Faster summoner should act first.");

            // 禁止在障碍格或敌人占位格召唤
            BattleActionResult badObstacle = engine.UseSkill("sk_summon_contract_beast", new GridCoord(2, 2));
            TestAssert.IsFalse(badObstacle.Success, "Summon must fail on obstacle tile.");

            // 在合法空地召唤
            GridCoord spawnPos = new GridCoord(3, 3);
            BattleActionResult spawnOk = engine.UseSkill("sk_summon_contract_beast", spawnPos);
            TestAssert.IsTrue(spawnOk.Success, spawnOk.FailureReason);

            BattleUnit beast = engine.GetActiveSummonOf(summoner.Id);
            TestAssert.IsTrue(beast != null, "Summon beast must spawn on the grid.");
            TestAssert.AreEqual(spawnPos, beast.Position);
            TestAssert.IsTrue(beast.IsSummon);
            TestAssert.AreEqual(summoner.Id, beast.OwnerUnitId);
            TestAssert.AreEqual(BattleTeam.Player, beast.Team);
            TestAssert.AreEqual(beast.UnitId, grid.GetCell(spawnPos).OccupantUnitId);

            // 推进回合直至通灵兽自然到期退场（或检查其行动后 RemainingSummonTurns 递减）
            bool beastActed = false;
            int initialTurns = beast.RemainingSummonTurns;
            for (int t = 0; t < 30 && engine.Outcome == BattleOutcome.InProgress; t++)
            {
                BattleUnit active = engine.GetActiveUnit();
                if (active != null && active.UnitId == beast.UnitId)
                {
                    beastActed = true;
                    TestAssert.IsTrue(active.RemainingSummonTurns < initialTurns, "Summon turn counter must decrement each turn it takes.");
                }
                engine.EndTurn();
                if (!beast.IsAlive) break;
            }
            TestAssert.IsTrue(beastActed, "Summon beast must enter CT order and take turns.");
            TestAssert.IsFalse(beast.IsAlive, "Summon beast must expire after its duration turns.");
            TestAssert.AreEqual(EntityId.None, grid.GetCell(spawnPos).OccupantUnitId, "Expired summon must vacate its grid tile.");

            // 验证召唤者阵亡时通灵兽同步退场
            BattleGrid grid2 = new BattleGrid(10, 10, terrains, TerrainType.Plain);
            CharacterRecord fragileOwner = CreateBattleNinja(3, "脆弱术师", new CoreAttributes(10, 50, 50, 40, 60, 48), ChakraElement.Tide, skills, "sum_tide_slug",
                "sk_basic_strike", "sk_summon_contract_beast");
            CharacterRecord boss = CreateBattleNinja(4, "秒杀强敌", new CoreAttributes(90, 40, 40, 40, 40, 40), ChakraElement.Flame, skills, string.Empty,
                "sk_basic_strike");

            BattleEngine engine2 = new BattleEngine(
                grid2,
                new[]
                {
                    new BattleUnitPlacement(fragileOwner, BattleTeam.Player, new GridCoord(2, 3)),
                    new BattleUnitPlacement(boss, BattleTeam.Enemy, new GridCoord(3, 3))
                },
                seed: 20262104,
                balance: balance,
                skillCatalog: skills,
                terrainCatalog: terrains,
                summonCatalog: summons);

            TestAssert.IsTrue(engine2.UseSkill("sk_summon_contract_beast", new GridCoord(2, 4)).Success);
            BattleUnit slug = engine2.GetActiveSummonOf(fragileOwner.Id);
            TestAssert.IsTrue(slug != null && slug.IsAlive);
            engine2.EndTurn();

            TestAssert.AreEqual(boss.Id, engine2.ActiveUnitId);
            TestAssert.IsTrue(engine2.UseSkill("sk_basic_strike", new GridCoord(2, 3)).Success);
            TestAssert.IsFalse(engine2.GetUnit(fragileOwner.Id).IsAlive);
            TestAssert.IsFalse(slug.IsAlive, "Summon must be dismissed immediately when owner is defeated.");
            TestAssert.AreEqual(BattleOutcome.EnemyVictory, engine2.Outcome);
        }

        public void BattleEngine_HighTierSkillsAndSummon_Preserve100PercentDeterministicBattleHash()
        {
            string hashA = RunHighTierBattle(20262105);
            string hashB = RunHighTierBattle(20262105);
            TestAssert.AreEqual(hashA, hashB, "High-tier skill & summon SRPG battles must be 100% deterministic.");
        }

        public void SummonContractAndHighTierSkills_SaveLoadRoundtrip_PreservesDeterministicHash()
        {
            string tempDir = CreateTempDir("m5_02_roundtrip");
            try
            {
                GameSession session = CreateSession(tempDir);
                WorldState world = session.StartNewWorld(20262106);
                EntityId heroId = world.PlayerProfile.ControlledCharacterId;
                CharacterRecord hero = world.Characters[heroId];

                hero.Attributes = new CoreAttributes(75, 70, 75, 70, 75, 70);
                hero.Wealth = 2000;
                hero.Bloodline = BloodlineSystem.CreateInitialBloodline("bl_void_eye", 90, true, 85);

                TestAssert.IsTrue(session.ExecuteCommand(new SignSummonContractCommand(heroId, "sum_thunder_wolf")).Success);
                TestAssert.IsTrue(session.ExecuteCommand(new LearnNinjaSkillCommand(heroId, "sk_bl_void_star_gaze")).Success);
                TestAssert.IsTrue(session.ExecuteCommand(new LearnNinjaSkillCommand(heroId, "sk_s_celestial_meteor")).Success);

                string savedHash = world.ComputeDeterministicHash();
                session.SaveToSlot("m5_02_slot");

                GameSession reloaded = CreateSession(tempDir);
                SaveLoadResult loadRes = reloaded.LoadFromSlot("m5_02_slot");
                TestAssert.AreEqual(savedHash, loadRes.World.ComputeDeterministicHash(), "Loaded hash must match saved hash.");
                CharacterRecord rHero = loadRes.World.Characters[heroId];
                TestAssert.AreEqual("sum_thunder_wolf", rHero.SummonContractId);
                TestAssert.IsTrue(SkillLearningService.HasSkill(rHero, "sk_bl_void_star_gaze"));
                TestAssert.IsTrue(SkillLearningService.HasSkill(rHero, "sk_s_celestial_meteor"));
                TestAssert.IsTrue(SkillLearningService.HasSkill(rHero, "sk_summon_contract_beast"));
            }
            finally
            {
                CleanupDir(tempDir);
            }
        }

        private string RunHighTierBattle(int seed)
        {
            JsonConfigProvider provider = new JsonConfigProvider(_configDirectory);
            GlobalBalanceConfig balance = provider.LoadGlobalBalanceConfig();
            SkillCatalog skills = provider.LoadSkillCatalog();
            TerrainCatalog terrains = provider.LoadTerrainCatalog();
            SummonCatalog summons = provider.LoadSummonCatalog();

            BattleGrid grid = new BattleGrid(10, 10, terrains, TerrainType.Plain);
            CharacterRecord p1 = CreateBattleNinja(1, "炎帝", new CoreAttributes(55, 50, 72, 60, 80, 70), ChakraElement.Flame, skills, "sum_flame_salamander",
                "sk_basic_strike", "sk_s_celestial_meteor", "sk_bl_crimson_phoenix", "sk_summon_contract_beast");
            CharacterRecord p2 = CreateBattleNinja(2, "雷皇", new CoreAttributes(50, 62, 68, 65, 72, 66), ChakraElement.Thunder, skills, string.Empty,
                "sk_basic_strike", "sk_thunder_kirin_bolt", "sk_bl_void_star_gaze");
            CharacterRecord e1 = CreateBattleNinja(3, "铁岳", new CoreAttributes(72, 48, 52, 50, 64, 54), ChakraElement.Earth, skills, string.Empty,
                "sk_basic_strike", "sk_earth_tectonic_crush", "sk_bl_steel_diamond_fist");
            CharacterRecord e2 = CreateBattleNinja(4, "冰澜", new CoreAttributes(50, 56, 66, 60, 74, 66), ChakraElement.Tide, skills, string.Empty,
                "sk_basic_strike", "sk_tide_abyssal_vortex", "sk_bl_frost_absolute_zero");

            BattleEngine engine = new BattleEngine(
                grid,
                new[]
                {
                    new BattleUnitPlacement(p1, BattleTeam.Player, new GridCoord(1, 3)),
                    new BattleUnitPlacement(p2, BattleTeam.Player, new GridCoord(1, 6)),
                    new BattleUnitPlacement(e1, BattleTeam.Enemy, new GridCoord(8, 3)),
                    new BattleUnitPlacement(e2, BattleTeam.Enemy, new GridCoord(8, 6))
                },
                seed, balance, skills, terrains, summons);

            BattleAiController.RunBattleToCompletion(engine);
            return engine.ComputeDeterministicHash();
        }

        private static CharacterRecord CreateBattleNinja(
            long seq,
            string name,
            CoreAttributes attrs,
            ChakraElement element,
            SkillCatalog skills,
            string summonContractId,
            params string[] skillIds)
        {
            CharacterRecord c = new CharacterRecord
            {
                Id = new EntityId(EntityKind.Character, seq),
                Name = name,
                IsAlive = true,
                Attributes = attrs,
                ChakraAffinities = new ChakraAffinities(element, 60, 60, 60, 60, 60),
                SummonContractId = summonContractId ?? string.Empty
            };

            for (int i = 0; i < skillIds.Length; i++)
            {
                if (skills.TryGet(skillIds[i], out SkillConfig cfg))
                {
                    SkillLearningService.LearnSkill(c, cfg, ignorePrerequisites: true);
                }
            }
            return c;
        }

        private GameSession CreateSession(string savesDir)
        {
            return new GameSession(new JsonConfigProvider(_configDirectory), new FileSaveStorage(savesDir));
        }

        private static string CreateTempDir(string prefix)
        {
            string dir = Path.Combine(Path.GetTempPath(), "nindoryu_" + prefix + "_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static void CleanupDir(string dir)
        {
            try
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
            catch
            {
                // Ignore temp cleanup failure on Windows file locks
            }
        }
    }
}
