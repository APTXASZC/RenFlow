using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Nindoryu.Application.Coordinators;
using Nindoryu.Core.Common;
using Nindoryu.Core.Random;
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
    /// M1-02 纯 C# 自动化测试套件：覆盖五属性相克、场地联动、忍术目录、学习熟练度与模块化效果管线。
    /// </summary>
    public sealed class M1NinjaArtsTests
    {
        private readonly string _configDirectory;

        public M1NinjaArtsTests(string configDirectory)
        {
            _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));
        }

        public IReadOnlyList<TestCaseResult> RunAll()
        {
            List<KeyValuePair<string, Action>> cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(nameof(ElementRules_FiveElementCycle_And_TerrainSynergies), ElementRules_FiveElementCycle_And_TerrainSynergies),
                new KeyValuePair<string, Action>(nameof(SkillCatalog_LoadsAndValidatesAllBaseSkills), SkillCatalog_LoadsAndValidatesAllBaseSkills),
                new KeyValuePair<string, Action>(nameof(SkillLearning_Prerequisites_ProficiencyLevelUp_And_PowerQualityScore), SkillLearning_Prerequisites_ProficiencyLevelUp_And_PowerQualityScore),
                new KeyValuePair<string, Action>(nameof(SkillPipeline_ChakraCostReduction_Cooldown_And_DamageExecution), SkillPipeline_ChakraCostReduction_Cooldown_And_DamageExecution),
                new KeyValuePair<string, Action>(nameof(SkillPipeline_StealthAmbush_And_SubstitutionIntercept), SkillPipeline_StealthAmbush_And_SubstitutionIntercept),
                new KeyValuePair<string, Action>(nameof(SkillPipeline_Heal_Shield_Dispel_And_StatusTurnTick), SkillPipeline_Heal_Shield_Dispel_And_StatusTurnTick),
                new KeyValuePair<string, Action>(nameof(SkillPipeline_WetThunderSynergy_And_SaveLoadRoundtrip), SkillPipeline_WetThunderSynergy_And_SaveLoadRoundtrip)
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

        public void ElementRules_FiveElementCycle_And_TerrainSynergies()
        {
            GlobalBalanceConfig balance = LoadBalance();

            // 炎 -> 岚 -> 霆 -> 岩 -> 潮 -> 炎
            TestAssert.AreEqual(ElementAffinityMatch.Advantage, ElementRules.EvaluateMatch(ChakraElement.Flame, ChakraElement.Gale));
            TestAssert.AreEqual(ElementAffinityMatch.Disadvantage, ElementRules.EvaluateMatch(ChakraElement.Gale, ChakraElement.Flame));
            TestAssert.AreEqual(ElementAffinityMatch.Advantage, ElementRules.EvaluateMatch(ChakraElement.Gale, ChakraElement.Thunder));
            TestAssert.AreEqual(ElementAffinityMatch.Advantage, ElementRules.EvaluateMatch(ChakraElement.Thunder, ChakraElement.Earth));
            TestAssert.AreEqual(ElementAffinityMatch.Advantage, ElementRules.EvaluateMatch(ChakraElement.Earth, ChakraElement.Tide));
            TestAssert.AreEqual(ElementAffinityMatch.Advantage, ElementRules.EvaluateMatch(ChakraElement.Tide, ChakraElement.Flame));
            TestAssert.AreEqual(ElementAffinityMatch.Neutral, ElementRules.EvaluateMatch(ChakraElement.Flame, ChakraElement.Thunder));
            TestAssert.AreEqual(ElementAffinityMatch.Neutral, ElementRules.EvaluateMatch(ChakraElement.Flame, ChakraElement.Flame));
            TestAssert.AreEqual(ElementAffinityMatch.Neutral, ElementRules.EvaluateMatch(ChakraElement.None, ChakraElement.Flame));

            // 场地与元素联动
            double bonus = balance.ElementTerrainSynergyBonus;
            TestAssert.AreEqual(bonus, ElementRules.GetTerrainSynergyMultiplier(ChakraElement.Tide, TerrainType.River, false, false, balance));
            TestAssert.AreEqual(bonus, ElementRules.GetTerrainSynergyMultiplier(ChakraElement.Thunder, TerrainType.Plain, true, false, balance));
            TestAssert.AreEqual(bonus, ElementRules.GetTerrainSynergyMultiplier(ChakraElement.Gale, TerrainType.Plain, false, true, balance));
            TestAssert.AreEqual(bonus, ElementRules.GetTerrainSynergyMultiplier(ChakraElement.Earth, TerrainType.Mountain, false, false, balance));
            TestAssert.AreEqual(bonus, ElementRules.GetTerrainSynergyMultiplier(ChakraElement.Flame, TerrainType.Forest, false, false, balance));
            TestAssert.AreEqual(1.0, ElementRules.GetTerrainSynergyMultiplier(ChakraElement.Flame, TerrainType.Lake, false, false, balance));
        }

        public void SkillCatalog_LoadsAndValidatesAllBaseSkills()
        {
            SkillCatalog catalog = LoadCatalog();
            TestAssert.IsTrue(catalog.AllSkills.Count >= 12, "Expected at least 12 base skills.");

            TestAssert.IsTrue(catalog.TryGet("sk_basic_strike", out SkillConfig basic));
            TestAssert.AreEqual(0, basic.ChakraCost);
            TestAssert.AreEqual(SkillType.BasicAttack, basic.SkillType);

            TestAssert.IsTrue(catalog.TryGet("sk_flame_fireball", out SkillConfig fireball));
            TestAssert.AreEqual(ChakraElement.Flame, fireball.Element);
            TestAssert.AreEqual(2, fireball.Effects.Count);

            TestAssert.IsTrue(catalog.TryGet("sk_earth_pillar", out SkillConfig pillar));
            TestAssert.AreEqual(SkillEffectKind.ChangeTerrain, pillar.Effects[1].Kind);
            TestAssert.AreEqual(TerrainType.Mountain, pillar.Effects[1].TargetTerrain);

            // 重复 ID 校验
            SkillConfig dupA = new SkillConfig
            {
                SkillId = "sk_dup",
                Name = "A",
                Effects = new List<SkillEffectConfig> { new SkillEffectConfig { Kind = SkillEffectKind.DispelDebuffs } }
            };
            SkillConfig dupB = new SkillConfig
            {
                SkillId = "sk_dup",
                Name = "B",
                Effects = new List<SkillEffectConfig> { new SkillEffectConfig { Kind = SkillEffectKind.DispelDebuffs } }
            };
            TestAssert.Throws<InvalidOperationException>(() => new SkillCatalog(1, new[] { dupA, dupB }));
        }

        public void SkillLearning_Prerequisites_ProficiencyLevelUp_And_PowerQualityScore()
        {
            GlobalBalanceConfig balance = LoadBalance();
            SkillCatalog catalog = LoadCatalog();
            SkillConfig cinderBurst = catalog.GetRequired("sk_flame_cinder_burst"); // req Mind 26, Control 24

            CharacterRecord novice = new CharacterRecord
            {
                Id = new EntityId(EntityKind.Character, 1),
                Attributes = new CoreAttributes(10, 10, 10, 10, 10, 10)
            };

            TestAssert.IsFalse(SkillLearningService.CanLearn(novice, cinderBurst));
            TestAssert.IsFalse(SkillLearningService.LearnSkill(novice, cinderBurst));

            novice.Attributes.Mind = 30;
            novice.Attributes.ChakraControl = 30;
            TestAssert.IsTrue(SkillLearningService.CanLearn(novice, cinderBurst));
            TestAssert.IsTrue(SkillLearningService.LearnSkill(novice, cinderBurst));
            TestAssert.IsFalse(SkillLearningService.LearnSkill(novice, cinderBurst), "Cannot learn duplicate skill.");

            double qualityLv1 = SkillLearningService.ComputeCharacterSkillQualityScore(novice, catalog, balance);
            int gained = SkillLearningService.AddProficiency(novice, cinderBurst.SkillId, balance.SkillProficiencyPerLevel * 2 + 30, balance);
            TestAssert.AreEqual(2, gained);

            CharacterSkillState state = SkillLearningService.FindSkillState(novice, cinderBurst.SkillId);
            TestAssert.AreEqual(3, state.Level);
            TestAssert.AreEqual(30, state.Proficiency);

            double qualityLv3 = SkillLearningService.ComputeCharacterSkillQualityScore(novice, catalog, balance);
            TestAssert.IsTrue(qualityLv3 > qualityLv1);

            // 验证 PowerRatingCalculator 能吃入技能质量分
            double powerBase = PowerRatingCalculator.Evaluate(novice, balance, 0.0).Score;
            double powerWithSkills = PowerRatingCalculator.Evaluate(novice, balance, qualityLv3).Score;
            TestAssert.IsTrue(powerWithSkills > powerBase);

            // 满级封顶测试
            SkillLearningService.AddProficiency(novice, cinderBurst.SkillId, balance.SkillProficiencyPerLevel * 50, balance);
            TestAssert.AreEqual(balance.MaxSkillLevel, state.Level);
            TestAssert.AreEqual(0, state.Proficiency);
        }

        public void SkillPipeline_ChakraCostReduction_Cooldown_And_DamageExecution()
        {
            GlobalBalanceConfig balance = LoadBalance();
            SkillCatalog catalog = LoadCatalog();
            SkillConfig fireball = catalog.GetRequired("sk_flame_fireball");

            CombatActorState caster = CreateActor(1, "青木·凛", ChakraElement.Flame, 30, 35, 50, 40, 40, 50, balance);
            CombatActorState target = CreateActor(2, "赤岩·朔", ChakraElement.Gale, 35, 25, 25, 25, 30, 20, balance);

            int expectedCost = caster.GetEffectiveChakraCost(fireball, balance);
            TestAssert.IsTrue(expectedCost < fireball.ChakraCost, "High ChakraControl should reduce chakra cost.");

            int hpBefore = target.CurrentHp;
            int chakraBefore = caster.CurrentChakra;

            SkillExecutionResult result = SkillExecutionPipeline.Execute(new SkillExecutionRequest
            {
                Caster = caster,
                Targets = new[] { target },
                Skill = fireball,
                SkillLevel = 2,
                TargetTerrain = TerrainType.Forest
            }, balance, new DeterministicRng(10001));

            TestAssert.IsTrue(result.Success);
            TestAssert.AreEqual(expectedCost, result.ChakraSpent);
            TestAssert.AreEqual(chakraBefore - expectedCost, caster.CurrentChakra);
            TestAssert.AreEqual(fireball.Cooldown, caster.GetCooldown(fireball.SkillId));
            TestAssert.IsTrue(target.CurrentHp < hpBefore, "Target should take damage.");

            // 冷却期内禁止再次释放
            SkillExecutionResult cdFail = SkillExecutionPipeline.Execute(new SkillExecutionRequest
            {
                Caster = caster,
                Targets = new[] { target },
                Skill = fireball
            }, balance, new DeterministicRng(10002));
            TestAssert.IsFalse(cdFail.Success);
            TestAssert.AreEqual("Skill is on cooldown.", cdFail.FailureReason);

            // 查克拉不足拒绝释放
            caster.SetCooldown(fireball.SkillId, 0);
            caster.CurrentChakra = expectedCost - 1;
            SkillExecutionResult chakraFail = SkillExecutionPipeline.Execute(new SkillExecutionRequest
            {
                Caster = caster,
                Targets = new[] { target },
                Skill = fireball
            }, balance, new DeterministicRng(10003));
            TestAssert.IsFalse(chakraFail.Success);
            TestAssert.AreEqual("Insufficient chakra.", chakraFail.FailureReason);
        }

        public void SkillPipeline_StealthAmbush_And_SubstitutionIntercept()
        {
            GlobalBalanceConfig balance = LoadBalance();
            SkillCatalog catalog = LoadCatalog();
            SkillConfig stealth = catalog.GetRequired("sk_shadow_stealth");
            SkillConfig sub = catalog.GetRequired("sk_body_substitution");
            SkillConfig kick = catalog.GetRequired("sk_taijutsu_gale_kick");

            // 1) 替身术拦截敌方攻击的全部效果（包括击退与伤害）
            CombatActorState attacker = CreateActor(1, "攻方", ChakraElement.Flame, 50, 40, 40, 60, 40, 40, balance);
            CombatActorState defender = CreateActor(2, "守方", ChakraElement.Tide, 40, 30, 30, 30, 40, 30, balance);

            SkillExecutionPipeline.Execute(new SkillExecutionRequest { Caster = defender, Targets = new[] { defender }, Skill = sub }, balance, new DeterministicRng(1));
            TestAssert.IsTrue(defender.HasStatus(StatusEffectType.Substitution));

            int hpBefore = defender.CurrentHp;
            SkillExecutionResult blocked = SkillExecutionPipeline.Execute(
                new SkillExecutionRequest { Caster = attacker, Targets = new[] { defender }, Skill = kick },
                balance,
                new DeterministicRng(2));

            TestAssert.IsTrue(blocked.Outcomes[0].WasSubstituted);
            TestAssert.AreEqual(hpBefore, defender.CurrentHp);
            TestAssert.AreEqual(0, blocked.Outcomes[0].KnockbackTiles);
            TestAssert.IsFalse(defender.HasStatus(StatusEffectType.Substitution), "Substitution must be consumed on intercept.");

            // 2) 雾影潜行提高闪避并触发奇袭增伤后解除隐匿
            double baseEvasion = attacker.GetEffectiveStats(balance).Evasion;
            SkillExecutionPipeline.Execute(new SkillExecutionRequest { Caster = attacker, Targets = new[] { attacker }, Skill = stealth }, balance, new DeterministicRng(3));
            TestAssert.IsTrue(attacker.HasStatus(StatusEffectType.Stealth));
            TestAssert.AreEqual(baseEvasion + balance.StealthEvasionBonus, attacker.GetEffectiveStats(balance).Evasion);

            attacker.SetCooldown(kick.SkillId, 0);
            SkillExecutionResult ambush = SkillExecutionPipeline.Execute(
                new SkillExecutionRequest { Caster = attacker, Targets = new[] { defender }, Skill = kick },
                balance,
                new DeterministicRng(4));

            TestAssert.IsTrue(ambush.Success, ambush.FailureReason);
            TestAssert.IsTrue(ambush.BrokeStealth, "Offensive attack from stealth must break stealth.");
            TestAssert.IsFalse(attacker.HasStatus(StatusEffectType.Stealth));
            TestAssert.IsTrue(ambush.Outcomes[0].TotalHpDamage > 0, "Ambush kick must deal damage.");
        }

        public void SkillPipeline_Heal_Shield_Dispel_And_StatusTurnTick()
        {
            GlobalBalanceConfig balance = LoadBalance();
            SkillCatalog catalog = LoadCatalog();
            SkillConfig medical = catalog.GetRequired("sk_medical_palm");
            SkillConfig rampart = catalog.GetRequired("sk_earth_rampart");

            CombatActorState healer = CreateActor(1, "医疗忍者", ChakraElement.Tide, 30, 30, 50, 30, 50, 50, balance);
            CombatActorState ally = CreateActor(2, "前锋忍者", ChakraElement.Earth, 45, 25, 25, 25, 30, 25, balance);

            ally.CurrentHp -= 180;
            ally.ApplyOrRefreshStatus(StatusEffectType.Burn, 2, 20, new EntityId(EntityKind.Character, 99));
            ally.ApplyOrRefreshStatus(StatusEffectType.SpeedDown, 2, 0, new EntityId(EntityKind.Character, 99));

            // 回合开始先结算灼烧与查克拉回复
            ally.CurrentChakra -= 50;
            TurnStartReport tick1 = StatusEffectProcessor.ProcessTurnStart(ally, balance, new DeterministicRng(10));
            TestAssert.AreEqual(20, tick1.BurnDamageTaken);
            TestAssert.IsTrue(tick1.ChakraRestored > 0);

            // 掌仙疗愈 + 净化全部减益
            SkillExecutionResult healRes = SkillExecutionPipeline.Execute(
                new SkillExecutionRequest { Caster = healer, Targets = new[] { ally }, Skill = medical },
                balance,
                new DeterministicRng(11));

            TestAssert.IsTrue(healRes.Outcomes[0].TotalHealed > 0);
            TestAssert.AreEqual(2, healRes.Outcomes[0].DispelledDebuffCount);
            TestAssert.IsFalse(ally.HasStatus(StatusEffectType.Burn));
            TestAssert.IsFalse(ally.HasStatus(StatusEffectType.SpeedDown));

            // 岩壁护身付与护盾与 DefenseUp
            int defBefore = ally.GetEffectiveStats(balance).PhysicalDefense;
            SkillExecutionResult shieldRes = SkillExecutionPipeline.Execute(
                new SkillExecutionRequest { Caster = healer, Targets = new[] { ally }, Skill = rampart },
                balance,
                new DeterministicRng(12));

            TestAssert.IsTrue(shieldRes.Outcomes[0].ShieldGranted > 0);
            TestAssert.AreEqual(shieldRes.Outcomes[0].ShieldGranted, ally.CurrentShield);
            TestAssert.IsTrue(ally.GetEffectiveStats(balance).PhysicalDefense > defBefore);
        }

        public void SkillPipeline_WetThunderSynergy_And_SaveLoadRoundtrip()
        {
            string tempSaves = Path.Combine(Path.GetTempPath(), "nindoryu_m1_02_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempSaves);
            try
            {
                JsonConfigProvider cfg = new JsonConfigProvider(_configDirectory);
                GlobalBalanceConfig balance = cfg.LoadGlobalBalanceConfig();
                SkillCatalog catalog = cfg.LoadSkillCatalog();

                // 1) 潮遁制造水域 -> 霆遁触发高概率麻痹联动
                SkillConfig tideSurge = catalog.GetRequired("sk_tide_surge");
                SkillConfig thunderArc = catalog.GetRequired("sk_thunder_arc");

                CombatActorState caster = CreateActor(1, "雷水双修", ChakraElement.Thunder, 35, 35, 55, 65, 60, 55, balance);
                CombatActorState dryTarget = CreateActor(2, "靶子A", ChakraElement.Earth, 45, 25, 25, 25, 30, 25, balance);
                CombatActorState wetTarget = CreateActor(3, "靶子B", ChakraElement.Earth, 45, 25, 25, 25, 30, 25, balance);

                SkillExecutionResult surgeRes = SkillExecutionPipeline.Execute(
                    new SkillExecutionRequest { Caster = caster, Targets = new[] { wetTarget }, Skill = tideSurge },
                    balance,
                    new DeterministicRng(42));
                TestAssert.AreEqual(1, surgeRes.TerrainMutations.Count);
                TestAssert.AreEqual(TerrainType.River, surgeRes.TerrainMutations[0].NewTerrain);

                wetTarget.ApplyOrRefreshStatus(StatusEffectType.Wet, 2, 0, caster.ActorId);

                int wetParalyzeHits = 0;
                int dryParalyzeHits = 0;
                for (int i = 0; i < 400; i++)
                {
                    CombatActorState tDry = CreateActor(10, "D", ChakraElement.None, 80, 10, 10, 10, 10, 10, balance);
                    CombatActorState tWet = CreateActor(11, "W", ChakraElement.None, 80, 10, 10, 10, 10, 10, balance);
                    tWet.ApplyOrRefreshStatus(StatusEffectType.Wet, 2, 0, caster.ActorId);

                    caster.CurrentChakra = caster.BaseStats.MaxChakra;
                    caster.SetCooldown(thunderArc.SkillId, 0);
                    SkillExecutionPipeline.Execute(
                        new SkillExecutionRequest { Caster = caster, Targets = new[] { tDry }, Skill = thunderArc },
                        balance,
                        new DeterministicRng(5000 + i));
                    if (tDry.HasStatus(StatusEffectType.Paralyze)) dryParalyzeHits++;

                    caster.CurrentChakra = caster.BaseStats.MaxChakra;
                    caster.SetCooldown(thunderArc.SkillId, 0);
                    SkillExecutionPipeline.Execute(
                        new SkillExecutionRequest { Caster = caster, Targets = new[] { tWet }, Skill = thunderArc },
                        balance,
                        new DeterministicRng(5000 + i));
                    if (tWet.HasStatus(StatusEffectType.Paralyze)) wetParalyzeHits++;
                }

                TestAssert.IsTrue(wetParalyzeHits > dryParalyzeHits + 40,
                    "Wet target must be paralyzed significantly more often by Thunder (" + wetParalyzeHits + " vs " + dryParalyzeHits + ").");

                // 2) 世界生成赋予主属性与初始忍术，存档读档 100% 一致
                GameSession s1 = new GameSession(cfg, new FileSaveStorage(tempSaves));
                WorldState w1 = s1.StartNewWorld(20260102);

                List<EntityId> charIds = WorldState.SortedKeys(w1.Characters);
                CharacterRecord hero = w1.Characters[charIds[0]];
                TestAssert.AreNotEqual(ChakraElement.None, hero.ChakraAffinities.PrimaryElement);
                TestAssert.IsTrue(hero.LearnedSkills.Count >= 1);

                string hashBefore = w1.ComputeDeterministicHash();
                s1.SaveToSlot("m1_02_slot");

                GameSession s2 = new GameSession(cfg, new FileSaveStorage(tempSaves));
                s2.LoadFromSlot("m1_02_slot");
                TestAssert.AreEqual(hashBefore, s2.ActiveWorld.ComputeDeterministicHash());

                CharacterRecord reloadedHero = s2.ActiveWorld.Characters[charIds[0]];
                TestAssert.AreEqual(hero.ChakraAffinities.PrimaryElement, reloadedHero.ChakraAffinities.PrimaryElement);
                TestAssert.AreEqual(hero.LearnedSkills.Count, reloadedHero.LearnedSkills.Count);
                TestAssert.AreEqual(hero.LearnedSkills[0].SkillId, reloadedHero.LearnedSkills[0].SkillId);
            }
            finally
            {
                if (Directory.Exists(tempSaves))
                {
                    try { Directory.Delete(tempSaves, true); } catch { }
                }
            }
        }

        private static CombatActorState CreateActor(
            long seq,
            string name,
            ChakraElement element,
            int body, int agility, int mind, int perception, int chakraPool, int chakraControl,
            GlobalBalanceConfig balance)
        {
            CharacterRecord rec = new CharacterRecord
            {
                Id = new EntityId(EntityKind.Character, seq),
                Name = name,
                Attributes = new CoreAttributes(body, agility, mind, perception, chakraPool, chakraControl),
                ChakraAffinities = new ChakraAffinities(element, 50, 50, 50, 50, 50)
            };
            return CombatActorState.FromCharacter(rec, balance);
        }

        private GlobalBalanceConfig LoadBalance()
        {
            return new JsonConfigProvider(_configDirectory).LoadGlobalBalanceConfig();
        }

        private SkillCatalog LoadCatalog()
        {
            return new JsonConfigProvider(_configDirectory).LoadSkillCatalog();
        }
    }
}
