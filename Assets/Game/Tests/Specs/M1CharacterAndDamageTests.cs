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
using Nindoryu.Domain.World;
using Nindoryu.Infrastructure.Config;
using Nindoryu.Infrastructure.Persistence;

namespace Nindoryu.TestSpecs
{
    /// <summary>
    /// M1-01 纯 C# 自动化测试套件：覆盖十级天赋、6 维派生战斗属性、综合实力评级与平滑减伤比率伤害公式。
    /// </summary>
    public sealed class M1CharacterAndDamageTests
    {
        private readonly string _configDirectory;

        public M1CharacterAndDamageTests(string configDirectory)
        {
            _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));
        }

        public IReadOnlyList<TestCaseResult> RunAll()
        {
            List<KeyValuePair<string, Action>> cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(nameof(TalentGrade_MapsFullScoreRange1To100_Accurately), TalentGrade_MapsFullScoreRange1To100_Accurately),
                new KeyValuePair<string, Action>(nameof(DerivedCombatStats_ScalesMonotonically_AndRespectsCaps), DerivedCombatStats_ScalesMonotonically_AndRespectsCaps),
                new KeyValuePair<string, Action>(nameof(PowerRating_CoversAllRanks_F_Through_SSS), PowerRating_CoversAllRanks_F_Through_SSS),
                new KeyValuePair<string, Action>(nameof(DamageCalculator_RatioMitigation_SmoothScaling_NoZeroCliff), DamageCalculator_RatioMitigation_SmoothScaling_NoZeroCliff),
                new KeyValuePair<string, Action>(nameof(DamageCalculator_ElementCritVariance_And_Determinism), DamageCalculator_ElementCritVariance_And_Determinism),
                new KeyValuePair<string, Action>(nameof(WorldGenerator_And_SaveLoad_PreserveTalentsAndCombatExp_Deterministically), WorldGenerator_And_SaveLoad_PreserveTalentsAndCombatExp_Deterministically)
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

        public void TalentGrade_MapsFullScoreRange1To100_Accurately()
        {
            GlobalBalanceConfig balance = LoadBalance();

            TestAssert.AreEqual(TalentGrade.Low, TalentGradeExtensions.FromScore(0, balance), "Score below min clamps to Low.");
            TestAssert.AreEqual(TalentGrade.Low, TalentGradeExtensions.FromScore(1, balance));
            TestAssert.AreEqual(TalentGrade.Low, TalentGradeExtensions.FromScore(10, balance));
            TestAssert.AreEqual(TalentGrade.Mediocre, TalentGradeExtensions.FromScore(11, balance));
            TestAssert.AreEqual(TalentGrade.Mediocre, TalentGradeExtensions.FromScore(20, balance));
            TestAssert.AreEqual(TalentGrade.Modest, TalentGradeExtensions.FromScore(25, balance));
            TestAssert.AreEqual(TalentGrade.Good, TalentGradeExtensions.FromScore(50, balance));
            TestAssert.AreEqual(TalentGrade.OneInTenThousand, TalentGradeExtensions.FromScore(80, balance));
            TestAssert.AreEqual(TalentGrade.Prodigy, TalentGradeExtensions.FromScore(81, balance));
            TestAssert.AreEqual(TalentGrade.Prodigy, TalentGradeExtensions.FromScore(90, balance));
            TestAssert.AreEqual(TalentGrade.Peerless, TalentGradeExtensions.FromScore(91, balance));
            TestAssert.AreEqual(TalentGrade.Peerless, TalentGradeExtensions.FromScore(100, balance));
            TestAssert.AreEqual(TalentGrade.Peerless, TalentGradeExtensions.FromScore(150, balance), "Score above max clamps to Peerless.");

            TestAssert.AreEqual("绝世天骄", TalentGrade.Peerless.ToDisplayName());
            TestAssert.AreEqual("资质低劣", TalentGrade.Low.ToDisplayName());

            CharacterTalents genius = new CharacterTalents(95, 92, 98, 90, 94, 96);
            TestAssert.AreEqual(TalentGrade.Peerless, genius.GetOverallGrade(balance));
        }

        public void DerivedCombatStats_ScalesMonotonically_AndRespectsCaps()
        {
            GlobalBalanceConfig balance = LoadBalance();

            CoreAttributes weak = new CoreAttributes(10, 10, 10, 10, 10, 10);
            CoreAttributes strong = new CoreAttributes(60, 60, 60, 60, 60, 60);
            CoreAttributes extreme = new CoreAttributes(150, 300, 150, 150, 150, 300);

            DerivedCombatStats weakStats = CharacterStatCalculator.Calculate(weak, balance);
            DerivedCombatStats strongStats = CharacterStatCalculator.Calculate(strong, balance);
            DerivedCombatStats extremeStats = CharacterStatCalculator.Calculate(extreme, balance);

            TestAssert.IsTrue(strongStats.MaxHp > weakStats.MaxHp);
            TestAssert.IsTrue(strongStats.MaxChakra > weakStats.MaxChakra);
            TestAssert.IsTrue(strongStats.ChakraRegenPerTurn > weakStats.ChakraRegenPerTurn);
            TestAssert.IsTrue(strongStats.PhysicalAttack > weakStats.PhysicalAttack);
            TestAssert.IsTrue(strongStats.NinjutsuAttack > weakStats.NinjutsuAttack);
            TestAssert.IsTrue(strongStats.PhysicalDefense > weakStats.PhysicalDefense);
            TestAssert.IsTrue(strongStats.NinjutsuDefense > weakStats.NinjutsuDefense);
            TestAssert.IsTrue(strongStats.Accuracy > weakStats.Accuracy);
            TestAssert.IsTrue(strongStats.Evasion > weakStats.Evasion);
            TestAssert.IsTrue(strongStats.CritChance > weakStats.CritChance);
            TestAssert.IsTrue(strongStats.ActionSpeed > weakStats.ActionSpeed);
            TestAssert.IsTrue(strongStats.MoveRange >= weakStats.MoveRange);
            TestAssert.IsTrue(strongStats.ChakraCostMultiplier < weakStats.ChakraCostMultiplier);

            // 上限校验
            TestAssert.AreEqual(balance.MaxCritChance, extremeStats.CritChance, "CritChance must cap at MaxCritChance.");
            TestAssert.AreEqual(balance.MaxMoveRange, extremeStats.MoveRange, "MoveRange must cap at MaxMoveRange.");
            double expectedMinMultiplier = 1.0 - balance.MaxChakraCostReduction;
            TestAssert.IsTrue(Math.Abs(extremeStats.ChakraCostMultiplier - expectedMinMultiplier) < 1e-9,
                "ChakraCostMultiplier must respect MaxChakraCostReduction.");

            // 装备/状态加值测试
            StatBonus bonus = new StatBonus(maxHp: 50, physicalAttack: 15, moveRange: 1);
            DerivedCombatStats bonused = CharacterStatCalculator.Calculate(weak, balance, bonus);
            TestAssert.AreEqual(weakStats.MaxHp + 50, bonused.MaxHp);
            TestAssert.AreEqual(weakStats.PhysicalAttack + 15, bonused.PhysicalAttack);
            TestAssert.AreEqual(weakStats.MoveRange + 1, bonused.MoveRange);
        }

        public void PowerRating_CoversAllRanks_F_Through_SSS()
        {
            GlobalBalanceConfig balance = LoadBalance();

            // threshold: [100, 160, 230, 310, 400, 500, 620, 760]
            int[] targetAttrSums = new int[] { 60, 120, 180, 260, 340, 440, 550, 680, 820 };
            PowerRank[] expectedRanks = new PowerRank[]
            {
                PowerRank.F, PowerRank.E, PowerRank.D, PowerRank.C, PowerRank.B,
                PowerRank.A, PowerRank.S, PowerRank.SS, PowerRank.SSS
            };

            for (int i = 0; i < targetAttrSums.Length; i++)
            {
                int perAttr = targetAttrSums[i] / 6;
                int rem = targetAttrSums[i] - (perAttr * 6);
                CharacterRecord c = new CharacterRecord
                {
                    Attributes = new CoreAttributes(perAttr + rem, perAttr, perAttr, perAttr, perAttr, perAttr),
                    Talents = new CharacterTalents(0, 0, 0, 0, 0, 0),
                    CombatExperience = 0
                };

                PowerEvaluation eval = PowerRatingCalculator.Evaluate(c, balance, skillQualityScore: 0.0);
                TestAssert.AreEqual(expectedRanks[i], eval.Rank, "Rank mismatch for score " + eval.Score);
            }

            // 验证天赋与技能质量确实贡献总评分
            CharacterRecord baseline = new CharacterRecord
            {
                Attributes = new CoreAttributes(20, 20, 20, 20, 20, 20),
                Talents = new CharacterTalents(20, 20, 20, 20, 20, 20),
                CombatExperience = 0
            };
            CharacterRecord skilled = new CharacterRecord
            {
                Attributes = new CoreAttributes(20, 20, 20, 20, 20, 20),
                Talents = new CharacterTalents(80, 80, 80, 80, 80, 80),
                CombatExperience = 400
            };

            double baseScore = PowerRatingCalculator.Evaluate(baseline, balance, 0.0).Score;
            double skilledScore = PowerRatingCalculator.Evaluate(skilled, balance, 40.0).Score;
            TestAssert.IsTrue(skilledScore > baseScore + 100.0);
        }

        public void DamageCalculator_RatioMitigation_SmoothScaling_NoZeroCliff()
        {
            GlobalBalanceConfig balance = LoadBalance();

            // 减伤比率单调递减且永不为 0
            double r0 = DamageCalculator.ComputeMitigationRatio(0, DamageCategory.Physical, balance);
            double r100 = DamageCalculator.ComputeMitigationRatio(100, DamageCategory.Physical, balance);
            double r300 = DamageCalculator.ComputeMitigationRatio(300, DamageCategory.Physical, balance);
            double rTrue = DamageCalculator.ComputeMitigationRatio(500, DamageCategory.TrueDamage, balance);

            TestAssert.IsTrue(Math.Abs(r0 - 1.0) < 1e-9);
            TestAssert.IsTrue(Math.Abs(r100 - 0.5) < 1e-9, "At defense == C (100), mitigation should be exactly 0.5.");
            TestAssert.IsTrue(r300 > 0.2 && r300 < r100);
            TestAssert.IsTrue(Math.Abs(rTrue - 1.0) < 1e-9, "TrueDamage must ignore defense.");

            // 高防场景依然具备平滑有效伤害（避免纯减法公式 1 点刮痧断层）
            DamageRequest highDefRequest = new DamageRequest
            {
                Category = DamageCategory.Physical,
                EffectiveAttack = 60,
                EffectiveDefense = 200,
                SkillMultiplier = 1.0,
                CanMiss = false,
                CanCrit = false
            };

            DamageResult result = DamageCalculator.Compute(highDefRequest, balance, new DeterministicRng(1001));
            TestAssert.IsTrue(result.IsHit);
            TestAssert.IsTrue(result.FinalHpDamage >= 15, "Expected meaningful damage against high defense, got " + result.FinalHpDamage);

            // 护盾吸收测试
            highDefRequest.TargetShield = 10;
            DamageResult shielded = DamageCalculator.Compute(highDefRequest, balance, new DeterministicRng(1001));
            TestAssert.AreEqual(result.RawDamage, shielded.RawDamage);
            TestAssert.AreEqual(10, shielded.ShieldAbsorbed);
            TestAssert.AreEqual(result.RawDamage - 10, shielded.FinalHpDamage);
        }

        public void DamageCalculator_ElementCritVariance_And_Determinism()
        {
            GlobalBalanceConfig balance = LoadBalance();

            DamageRequest neutralReq = new DamageRequest
            {
                Category = DamageCategory.Ninjutsu,
                EffectiveAttack = 120,
                EffectiveDefense = 80,
                SkillMultiplier = 1.2,
                ElementMatch = ElementAffinityMatch.Neutral,
                AttackerAccuracy = 95.0,
                DefenderEvasion = 15.0,
                CritChance = 25.0,
                CanMiss = true,
                CanCrit = true
            };

            DamageRequest advReq = new DamageRequest
            {
                Category = DamageCategory.Ninjutsu,
                EffectiveAttack = 120,
                EffectiveDefense = 80,
                SkillMultiplier = 1.2,
                ElementMatch = ElementAffinityMatch.Advantage,
                AttackerAccuracy = 95.0,
                DefenderEvasion = 15.0,
                CritChance = 25.0,
                CanMiss = true,
                CanCrit = true
            };

            DamageRequest disadvReq = new DamageRequest
            {
                Category = DamageCategory.Ninjutsu,
                EffectiveAttack = 120,
                EffectiveDefense = 80,
                SkillMultiplier = 1.2,
                ElementMatch = ElementAffinityMatch.Disadvantage,
                AttackerAccuracy = 95.0,
                DefenderEvasion = 15.0,
                CritChance = 25.0,
                CanMiss = true,
                CanCrit = true
            };

            double expectedNeutral = DamageCalculator.EstimateExpectedDamage(neutralReq, balance);
            double expectedAdv = DamageCalculator.EstimateExpectedDamage(advReq, balance);
            double expectedDisadv = DamageCalculator.EstimateExpectedDamage(disadvReq, balance);

            TestAssert.IsTrue(expectedAdv > expectedNeutral && expectedNeutral > expectedDisadv,
                "Element advantage must strictly exceed neutral which must exceed disadvantage.");

            // 同 Seed 确定性复现
            DeterministicRng r1 = new DeterministicRng(2026);
            DeterministicRng r2 = new DeterministicRng(2026);
            for (int i = 0; i < 50; i++)
            {
                DamageResult a = DamageCalculator.Compute(neutralReq, balance, r1);
                DamageResult b = DamageCalculator.Compute(neutralReq, balance, r2);
                TestAssert.AreEqual(a.IsHit, b.IsHit);
                TestAssert.AreEqual(a.IsCrit, b.IsCrit);
                TestAssert.AreEqual(a.RawDamage, b.RawDamage);
                TestAssert.AreEqual(a.FinalHpDamage, b.FinalHpDamage);
            }

            // 2000 次蒙特卡洛采样核对期望值（误差 < 5%）
            const int sampleCount = 2000;
            DeterministicRng mcRng = new DeterministicRng(777888);
            long totalDamage = 0;
            for (int i = 0; i < sampleCount; i++)
            {
                totalDamage += DamageCalculator.Compute(neutralReq, balance, mcRng).FinalHpDamage;
            }
            double empiricalAvg = (double)totalDamage / sampleCount;
            double relativeError = Math.Abs(empiricalAvg - expectedNeutral) / expectedNeutral;
            TestAssert.IsTrue(relativeError < 0.05,
                "Monte Carlo average (" + empiricalAvg.ToString("F2") + ") deviated too far from expected (" + expectedNeutral.ToString("F2") + ").");
        }

        public void WorldGenerator_And_SaveLoad_PreserveTalentsAndCombatExp_Deterministically()
        {
            string tempSaves = Path.Combine(Path.GetTempPath(), "nindoryu_m1_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempSaves);
            try
            {
                JsonConfigProvider cfg = new JsonConfigProvider(_configDirectory);
                GlobalBalanceConfig balance = cfg.LoadGlobalBalanceConfig();

                GameSession s1 = new GameSession(cfg, new FileSaveStorage(tempSaves));
                WorldState w1 = s1.StartNewWorld(314159);

                foreach (CharacterRecord ch in w1.Characters.Values)
                {
                    TestAssert.IsTrue(ch.Talents.BodyPotential >= balance.TalentScoreMin && ch.Talents.BodyPotential <= balance.TalentScoreMax);
                    TestAssert.IsTrue(ch.Talents.ChakraPotential >= balance.TalentScoreMin && ch.Talents.ChakraPotential <= balance.TalentScoreMax);
                    TestAssert.IsTrue(ch.CombatExperience >= 0);
                }

                // 确认改写天赋会改变世界确定性哈希
                string hashBefore = w1.ComputeDeterministicHash();
                List<EntityId> charIds = WorldState.SortedKeys(w1.Characters);
                CharacterRecord firstChar = w1.Characters[charIds[0]];
                int originalPotential = firstChar.Talents.NinjutsuPotential;
                int originalExp = firstChar.CombatExperience;

                firstChar.Talents.NinjutsuPotential = originalPotential == 99 ? 50 : 99;
                TestAssert.AreNotEqual(hashBefore, w1.ComputeDeterministicHash(), "Changing talent must change world deterministic hash.");
                firstChar.Talents.NinjutsuPotential = originalPotential;

                firstChar.CombatExperience = originalExp + 123;
                TestAssert.AreNotEqual(hashBefore, w1.ComputeDeterministicHash(), "Changing combat exp must change world deterministic hash.");
                firstChar.CombatExperience = originalExp;

                // 存档并重读，核对全部天赋与实战经验无损往返
                s1.SaveToSlot("m1_talents_slot");

                GameSession s2 = new GameSession(cfg, new FileSaveStorage(tempSaves));
                s2.LoadFromSlot("m1_talents_slot");

                TestAssert.AreEqual(hashBefore, s2.ActiveWorld.ComputeDeterministicHash());
                CharacterRecord reloadedFirst = s2.ActiveWorld.Characters[charIds[0]];
                TestAssert.AreEqual(firstChar.Talents.BodyPotential, reloadedFirst.Talents.BodyPotential);
                TestAssert.AreEqual(firstChar.Talents.NinjutsuPotential, reloadedFirst.Talents.NinjutsuPotential);
                TestAssert.AreEqual(firstChar.CombatExperience, reloadedFirst.CombatExperience);
            }
            finally
            {
                if (Directory.Exists(tempSaves))
                {
                    try { Directory.Delete(tempSaves, true); } catch { }
                }
            }
        }

        private GlobalBalanceConfig LoadBalance()
        {
            return new JsonConfigProvider(_configDirectory).LoadGlobalBalanceConfig();
        }
    }
}
