using System;
using System.Collections.Generic;
using System.Diagnostics;
using Nindoryu.Application.Services;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Battle;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.World;
using Nindoryu.Infrastructure.Config;

namespace Nindoryu.TestSpecs
{
    /// <summary>
    /// M1-04 纯 C# 自动化测试套件：覆盖三层战斗 AI 决策、自由技连携、确定性复现与百场均衡压测。
    /// </summary>
    public sealed class M1BattleAiTests
    {
        private readonly string _configDirectory;

        public M1BattleAiTests(string configDirectory)
        {
            _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));
        }

        public IReadOnlyList<TestCaseResult> RunAll()
        {
            List<KeyValuePair<string, Action>> cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(nameof(TacticalLayer_SelectsPosture_BasedOnTeamHealthAndNumbers), TacticalLayer_SelectsPosture_BasedOnTeamHealthAndNumbers),
                new KeyValuePair<string, Action>(nameof(UnitAi_PrioritizesLethalKill_AndAvoidsBurningTile), UnitAi_PrioritizesLethalKill_AndAvoidsBurningTile),
                new KeyValuePair<string, Action>(nameof(UnitAi_UsesMedicalHealOnCriticallyWoundedAlly), UnitAi_UsesMedicalHealOnCriticallyWoundedAlly),
                new KeyValuePair<string, Action>(nameof(UnitAi_UsesStealthAndSubstitutionTactically), UnitAi_UsesStealthAndSubstitutionTactically),
                new KeyValuePair<string, Action>(nameof(AutoBattle_SameSeed_Produces100PercentIdenticalBattleHash), AutoBattle_SameSeed_Produces100PercentIdenticalBattleHash),
                new KeyValuePair<string, Action>(nameof(BattleBenchmark_100Matches_HealthyRoundsLowDrawsBalancedWinRate), BattleBenchmark_100Matches_HealthyRoundsLowDrawsBalancedWinRate)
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

        public void TacticalLayer_SelectsPosture_BasedOnTeamHealthAndNumbers()
        {
            GlobalBalanceConfig balance = LoadBalance();
            SkillCatalog skills = LoadSkills();
            TerrainCatalog terrains = LoadTerrains();

            // 1) 人数优势 -> Aggressive
            BattleGrid g1 = new BattleGrid(10, 10, terrains);
            BattleEngine e1 = new BattleEngine(g1, new[]
            {
                new BattleUnitPlacement(CreateChar(1, "P1", ChakraElement.Flame, 35, 60, 35, 35, 40, 35, new[] { "sk_basic_strike" }), BattleTeam.Player, new GridCoord(2, 4)),
                new BattleUnitPlacement(CreateChar(2, "P2", ChakraElement.Gale, 35, 30, 35, 35, 40, 35, new[] { "sk_basic_strike" }), BattleTeam.Player, new GridCoord(2, 6)),
                new BattleUnitPlacement(CreateChar(11, "E1", ChakraElement.Earth, 35, 20, 35, 35, 40, 35, new[] { "sk_basic_strike" }), BattleTeam.Enemy, new GridCoord(7, 5))
            }, 101, balance, skills, terrains);
            TestAssert.AreEqual(TacticalPosture.Aggressive, BattleAiController.EvaluatePosture(e1, e1.GetActiveUnit()));

            // 2) 人数劣势且自身残血（尚有存活友军） -> Retreat
            BattleGrid g2 = new BattleGrid(10, 10, terrains);
            BattleEngine e2 = new BattleEngine(g2, new[]
            {
                new BattleUnitPlacement(CreateChar(1, "P1", ChakraElement.Flame, 35, 70, 35, 35, 40, 35, new[] { "sk_basic_strike" }), BattleTeam.Player, new GridCoord(2, 4)),
                new BattleUnitPlacement(CreateChar(2, "P2", ChakraElement.Gale, 35, 20, 35, 35, 40, 35, new[] { "sk_basic_strike" }), BattleTeam.Player, new GridCoord(2, 6)),
                new BattleUnitPlacement(CreateChar(11, "E1", ChakraElement.Earth, 35, 20, 35, 35, 40, 35, new[] { "sk_basic_strike" }), BattleTeam.Enemy, new GridCoord(7, 4)),
                new BattleUnitPlacement(CreateChar(12, "E2", ChakraElement.Tide, 35, 20, 35, 35, 40, 35, new[] { "sk_basic_strike" }), BattleTeam.Enemy, new GridCoord(7, 5)),
                new BattleUnitPlacement(CreateChar(13, "E3", ChakraElement.Thunder, 35, 20, 35, 35, 40, 35, new[] { "sk_basic_strike" }), BattleTeam.Enemy, new GridCoord(7, 6))
            }, 102, balance, skills, terrains);
            BattleUnit lowHpUnit = e2.GetActiveUnit();
            lowHpUnit.Actor.CurrentHp = 10;
            TestAssert.AreEqual(TacticalPosture.Retreat, BattleAiController.EvaluatePosture(e2, lowHpUnit));

            // 3) 有重伤队友且自身携带治疗技 -> ProtectWounded
            BattleGrid g3 = new BattleGrid(10, 10, terrains);
            BattleEngine e3 = new BattleEngine(g3, new[]
            {
                new BattleUnitPlacement(CreateChar(1, "医", ChakraElement.Tide, 35, 70, 40, 35, 45, 40, new[] { "sk_basic_strike", "sk_medical_palm" }), BattleTeam.Player, new GridCoord(2, 4)),
                new BattleUnitPlacement(CreateChar(2, "伤", ChakraElement.Earth, 35, 20, 30, 30, 30, 30, new[] { "sk_basic_strike" }), BattleTeam.Player, new GridCoord(2, 5)),
                new BattleUnitPlacement(CreateChar(11, "E1", ChakraElement.Flame, 35, 20, 35, 35, 40, 35, new[] { "sk_basic_strike" }), BattleTeam.Enemy, new GridCoord(7, 5)),
                new BattleUnitPlacement(CreateChar(12, "E2", ChakraElement.Gale, 35, 20, 35, 35, 40, 35, new[] { "sk_basic_strike" }), BattleTeam.Enemy, new GridCoord(7, 6))
            }, 103, balance, skills, terrains);
            e3.GetUnit(new EntityId(EntityKind.Character, 2)).Actor.CurrentHp = 50;
            TestAssert.AreEqual(TacticalPosture.ProtectWounded, BattleAiController.EvaluatePosture(e3, e3.GetActiveUnit()));
        }

        public void UnitAi_PrioritizesLethalKill_AndAvoidsBurningTile()
        {
            GlobalBalanceConfig balance = LoadBalance();
            SkillCatalog skills = LoadSkills();
            TerrainCatalog terrains = LoadTerrains();
            BattleGrid grid = new BattleGrid(10, 10, terrains);

            // 在 (2,5) 点燃火地，AI 应避开该格
            grid.IgniteCell(new GridCoord(2, 5), 3, terrains);

            BattleEngine engine = new BattleEngine(grid, new[]
            {
                new BattleUnitPlacement(CreateChar(1, "攻手", ChakraElement.Flame, 40, 70, 40, 50, 45, 40, new[] { "sk_basic_strike", "sk_flame_fireball" }), BattleTeam.Player, new GridCoord(1, 5)),
                new BattleUnitPlacement(CreateChar(11, "残血敌", ChakraElement.Gale, 35, 10, 20, 20, 30, 20, new[] { "sk_basic_strike" }), BattleTeam.Enemy, new GridCoord(3, 5)),
                new BattleUnitPlacement(CreateChar(12, "满血敌", ChakraElement.Gale, 55, 10, 20, 20, 30, 20, new[] { "sk_basic_strike" }), BattleTeam.Enemy, new GridCoord(3, 8))
            }, 201, balance, skills, terrains);

            engine.GetUnit(new EntityId(EntityKind.Character, 11)).Actor.CurrentHp = 25;

            BattleAiPlan plan = BattleAiController.ChoosePlan(engine, engine.GetActiveUnit());
            TestAssert.IsTrue(plan.HasMainAction);
            TestAssert.AreNotEqual(new GridCoord(2, 5), plan.MoveDestination, "AI must avoid stopping on burning tile.");
            TestAssert.AreEqual(new GridCoord(3, 5), plan.MainTargetCell, "AI must prioritize lethal kill on low-HP enemy.");
            // 零消耗普攻已足够击杀残血，不应浪费豪炎球查克拉
            TestAssert.AreEqual("sk_basic_strike", plan.MainSkillId, "AI should prefer zero-cost basic strike for guaranteed lethal kill.");
        }

        public void UnitAi_UsesMedicalHealOnCriticallyWoundedAlly()
        {
            GlobalBalanceConfig balance = LoadBalance();
            SkillCatalog skills = LoadSkills();
            TerrainCatalog terrains = LoadTerrains();
            BattleGrid grid = new BattleGrid(10, 10, terrains);

            BattleEngine engine = new BattleEngine(grid, new[]
            {
                new BattleUnitPlacement(CreateChar(1, "医疗忍", ChakraElement.Tide, 30, 70, 55, 40, 55, 50, new[] { "sk_basic_strike", "sk_medical_palm" }), BattleTeam.Player, new GridCoord(2, 5)),
                new BattleUnitPlacement(CreateChar(2, "重伤友", ChakraElement.Earth, 45, 20, 20, 20, 30, 20, new[] { "sk_basic_strike" }), BattleTeam.Player, new GridCoord(2, 6)),
                new BattleUnitPlacement(CreateChar(11, "敌兵", ChakraElement.Flame, 35, 10, 25, 25, 30, 20, new[] { "sk_basic_strike" }), BattleTeam.Enemy, new GridCoord(5, 5))
            }, 301, balance, skills, terrains);

            BattleUnit woundedAlly = engine.GetUnit(new EntityId(EntityKind.Character, 2));
            woundedAlly.Actor.CurrentHp = 40;

            BattleAiPlan plan = BattleAiController.ChoosePlan(engine, engine.GetActiveUnit());
            TestAssert.IsTrue(plan.HasMainAction);
            TestAssert.AreEqual("sk_medical_palm", plan.MainSkillId);
            TestAssert.AreEqual(woundedAlly.Position, plan.MainTargetCell);
        }

        public void UnitAi_UsesStealthAndSubstitutionTactically()
        {
            GlobalBalanceConfig balance = LoadBalance();
            SkillCatalog skills = LoadSkills();
            TerrainCatalog terrains = LoadTerrains();

            // 1) 进攻型刺客在施放进攻技前主动挂雾影潜行
            BattleGrid g1 = new BattleGrid(10, 10, terrains);
            BattleEngine e1 = new BattleEngine(g1, new[]
            {
                new BattleUnitPlacement(CreateChar(1, "暗部", ChakraElement.Gale, 40, 70, 40, 50, 55, 45,
                    new[] { "sk_basic_strike", "sk_shadow_stealth", "sk_taijutsu_gale_kick" }), BattleTeam.Player, new GridCoord(2, 5)),
                new BattleUnitPlacement(CreateChar(11, "敌", ChakraElement.Earth, 40, 10, 25, 25, 30, 20, new[] { "sk_basic_strike" }), BattleTeam.Enemy, new GridCoord(3, 5))
            }, 401, balance, skills, terrains);

            BattleAiPlan stealthPlan = BattleAiController.ChoosePlan(e1, e1.GetActiveUnit());
            TestAssert.AreEqual("sk_shadow_stealth", stealthPlan.PreActionFreeSkillId, "AI should trigger stealth before offensive strike.");

            // 2) 携带替身术且靠近敌人时主动挂替身术
            BattleGrid g2 = new BattleGrid(10, 10, terrains);
            BattleEngine e2 = new BattleEngine(g2, new[]
            {
                new BattleUnitPlacement(CreateChar(1, "守忍", ChakraElement.Earth, 40, 70, 40, 50, 55, 45,
                    new[] { "sk_basic_strike", "sk_body_substitution" }), BattleTeam.Player, new GridCoord(2, 5)),
                new BattleUnitPlacement(CreateChar(11, "敌", ChakraElement.Flame, 40, 10, 25, 25, 30, 20, new[] { "sk_basic_strike" }), BattleTeam.Enemy, new GridCoord(4, 5))
            }, 402, balance, skills, terrains);

            BattleAiPlan subPlan = BattleAiController.ChoosePlan(e2, e2.GetActiveUnit());
            TestAssert.AreEqual("sk_body_substitution", subPlan.PostActionFreeSkillId, "AI should cast substitution when ending near enemy.");
        }

        public void AutoBattle_SameSeed_Produces100PercentIdenticalBattleHash()
        {
            GlobalBalanceConfig balance = LoadBalance();
            SkillCatalog skills = LoadSkills();
            TerrainCatalog terrains = LoadTerrains();

            AutoBattleSummary run1 = RunSingle4v4(20260999, balance, skills, terrains);
            AutoBattleSummary run2 = RunSingle4v4(20260999, balance, skills, terrains);

            TestAssert.AreNotEqual(BattleOutcome.InProgress, run1.Outcome);
            TestAssert.AreEqual(run1.Outcome, run2.Outcome);
            TestAssert.AreEqual(run1.Rounds, run2.Rounds);
            TestAssert.AreEqual(run1.TurnsElapsed, run2.TurnsElapsed);
            TestAssert.AreEqual(run1.FinalHash, run2.FinalHash, "Same seed auto-battle must be 100% deterministic.");
        }

        public void BattleBenchmark_100Matches_HealthyRoundsLowDrawsBalancedWinRate()
        {
            GlobalBalanceConfig balance = LoadBalance();
            SkillCatalog skills = LoadSkills();
            TerrainCatalog terrains = LoadTerrains();

            BattleBenchmarkService service = new BattleBenchmarkService();
            BattleBenchmarkReport report = service.Run4v4Benchmark(100, 20260401, balance, skills, terrains);

            TestAssert.AreEqual(100, report.TotalMatches);
            TestAssert.IsTrue(report.DrawRate <= 0.10, "Draw rate too high: " + report.DrawRate.ToString("P1"));
            TestAssert.IsTrue(report.AverageRounds >= 2.0 && report.AverageRounds <= 20.0,
                "Average rounds out of healthy range: " + report.AverageRounds.ToString("F2"));
            TestAssert.IsTrue(report.PlayerWinRate >= 0.35 && report.PlayerWinRate <= 0.65,
                "Symmetric 4v4 player win rate imbalanced: " + report.PlayerWinRate.ToString("P1"));
        }

        private static AutoBattleSummary RunSingle4v4(int seed, GlobalBalanceConfig balance, SkillCatalog skills, TerrainCatalog terrains)
        {
            BattleGrid grid = new BattleGrid(10, 10, terrains);
            List<BattleUnitPlacement> placements = new List<BattleUnitPlacement>
            {
                new BattleUnitPlacement(CreateChar(1, "P1", ChakraElement.Flame, 38, 36, 36, 32, 40, 34, new[] { "sk_basic_strike", "sk_flame_fireball" }), BattleTeam.Player, new GridCoord(1, 2)),
                new BattleUnitPlacement(CreateChar(2, "P2", ChakraElement.Gale, 32, 40, 32, 36, 34, 30, new[] { "sk_basic_strike", "sk_gale_blade", "sk_shadow_stealth" }), BattleTeam.Player, new GridCoord(1, 4)),
                new BattleUnitPlacement(CreateChar(3, "P3", ChakraElement.Thunder, 30, 36, 38, 34, 38, 34, new[] { "sk_basic_strike", "sk_thunder_arc" }), BattleTeam.Player, new GridCoord(1, 5)),
                new BattleUnitPlacement(CreateChar(4, "P4", ChakraElement.Tide, 30, 32, 36, 32, 40, 36, new[] { "sk_basic_strike", "sk_medical_palm", "sk_body_substitution" }), BattleTeam.Player, new GridCoord(1, 7)),

                new BattleUnitPlacement(CreateChar(11, "E1", ChakraElement.Earth, 38, 34, 32, 30, 36, 32, new[] { "sk_basic_strike", "sk_earth_rampart" }), BattleTeam.Enemy, new GridCoord(8, 2)),
                new BattleUnitPlacement(CreateChar(12, "E2", ChakraElement.Flame, 32, 38, 36, 34, 38, 32, new[] { "sk_basic_strike", "sk_flame_fireball" }), BattleTeam.Enemy, new GridCoord(8, 4)),
                new BattleUnitPlacement(CreateChar(13, "E3", ChakraElement.Tide, 30, 34, 36, 32, 38, 34, new[] { "sk_basic_strike", "sk_tide_surge" }), BattleTeam.Enemy, new GridCoord(8, 5)),
                new BattleUnitPlacement(CreateChar(14, "E4", ChakraElement.Gale, 32, 38, 34, 34, 36, 34, new[] { "sk_basic_strike", "sk_gale_blade", "sk_medical_palm" }), BattleTeam.Enemy, new GridCoord(8, 7))
            };

            BattleEngine engine = new BattleEngine(grid, placements, seed, balance, skills, terrains);
            return BattleAiController.RunBattleToCompletion(engine);
        }

        private static CharacterRecord CreateChar(
            long seq, string name, ChakraElement element,
            int body, int agility, int mind, int perception, int pool, int control,
            string[] skillIds)
        {
            CharacterRecord c = new CharacterRecord
            {
                Id = new EntityId(EntityKind.Character, seq),
                Name = name,
                Attributes = new CoreAttributes(body, agility, mind, perception, pool, control),
                ChakraAffinities = new ChakraAffinities(element, 55, 40, 40, 40, 40)
            };

            for (int i = 0; i < skillIds.Length; i++)
            {
                c.LearnedSkills.Add(new CharacterSkillState(skillIds[i], 1, 0));
            }
            c.LearnedSkills.Sort((a, b) => string.CompareOrdinal(a.SkillId, b.SkillId));
            return c;
        }

        private GlobalBalanceConfig LoadBalance() => new JsonConfigProvider(_configDirectory).LoadGlobalBalanceConfig();
        private SkillCatalog LoadSkills() => new JsonConfigProvider(_configDirectory).LoadSkillCatalog();
        private TerrainCatalog LoadTerrains() => new JsonConfigProvider(_configDirectory).LoadTerrainCatalog();
    }
}
