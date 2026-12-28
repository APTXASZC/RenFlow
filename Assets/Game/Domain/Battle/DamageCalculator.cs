using System;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Configs;

namespace Nindoryu.Domain.Battle
{
    public enum DamageCategory
    {
        Physical = 0,
        Ninjutsu = 1,
        Genjutsu = 2,
        TrueDamage = 3
    }

    public enum ElementAffinityMatch
    {
        Neutral = 0,
        Advantage = 1,
        Disadvantage = 2
    }

    /// <summary>
    /// 战斗单次伤害结算请求（纯 C# 数据输入，可同时服务 SRPG 实时战斗与自动推演）。
    /// </summary>
    public sealed class DamageRequest
    {
        public DamageCategory Category { get; set; } = DamageCategory.Physical;
        public int EffectiveAttack { get; set; }
        public int EffectiveDefense { get; set; }
        public double SkillMultiplier { get; set; } = 1.0;
        public ElementAffinityMatch ElementMatch { get; set; } = ElementAffinityMatch.Neutral;
        public double TerrainModifier { get; set; } = 1.0;
        public double StatusModifier { get; set; } = 1.0;
        public double AttackerAccuracy { get; set; } = 100.0;
        public double DefenderEvasion { get; set; } = 0.0;
        public double CritChance { get; set; } = 0.0;
        public int TargetShield { get; set; }
        public bool CanMiss { get; set; } = true;
        public bool CanCrit { get; set; } = true;
    }

    public readonly struct DamageResult
    {
        public bool IsHit { get; }
        public bool IsCrit { get; }
        public int RawDamage { get; }
        public int ShieldAbsorbed { get; }
        public int FinalHpDamage { get; }
        public double MitigationRatio { get; }

        public DamageResult(bool isHit, bool isCrit, int rawDamage, int shieldAbsorbed, int finalHpDamage, double mitigationRatio)
        {
            IsHit = isHit;
            IsCrit = isCrit;
            RawDamage = rawDamage;
            ShieldAbsorbed = shieldAbsorbed;
            FinalHpDamage = finalHpDamage;
            MitigationRatio = mitigationRatio;
        }
    }

    /// <summary>
    /// 平滑减伤比率伤害计算器：D = max(D_min, A * M * (C / (C + R * K)) * E_attr * E_terrain * E_status * E_crit * variance)。
    /// </summary>
    public static class DamageCalculator
    {
        public static double ComputeMitigationRatio(int effectiveDefense, DamageCategory category, GlobalBalanceConfig balance)
        {
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (category == DamageCategory.TrueDamage)
            {
                return 1.0;
            }

            double def = Math.Max(0, effectiveDefense);
            return balance.DefenseConstantC / (balance.DefenseConstantC + (def * balance.DefenseWeightK));
        }

        public static double ResolveElementMultiplier(ElementAffinityMatch match, GlobalBalanceConfig balance)
        {
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            switch (match)
            {
                case ElementAffinityMatch.Advantage: return balance.ElementAdvantageMultiplier;
                case ElementAffinityMatch.Disadvantage: return balance.ElementDisadvantageMultiplier;
                default: return 1.0;
            }
        }

        public static DamageResult Compute(DamageRequest request, GlobalBalanceConfig balance, DeterministicRng rng)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            if (request.SkillMultiplier <= 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(request), "SkillMultiplier must be > 0.");
            }

            double mitigation = ComputeMitigationRatio(request.EffectiveDefense, request.Category, balance);

            if (request.CanMiss)
            {
                double hitChancePct = ClampDouble(request.AttackerAccuracy - request.DefenderEvasion, balance.MinHitChance, 100.0);
                if (!rng.Chance(hitChancePct / 100.0))
                {
                    return new DamageResult(false, false, 0, 0, 0, mitigation);
                }
            }

            bool isCrit = false;
            double critMult = 1.0;
            if (request.CanCrit)
            {
                double critPct = ClampDouble(request.CritChance, 0.0, balance.MaxCritChance);
                if (rng.Chance(critPct / 100.0))
                {
                    isCrit = true;
                    critMult = balance.CritMultiplier;
                }
            }

            double elementMult = ResolveElementMultiplier(request.ElementMatch, balance);
            double variance = rng.NextRange(balance.DamageVarianceMin, balance.DamageVarianceMax);

            double raw =
                Math.Max(0, request.EffectiveAttack) *
                request.SkillMultiplier *
                mitigation *
                elementMult *
                Math.Max(0.0, request.TerrainModifier) *
                Math.Max(0.0, request.StatusModifier) *
                critMult *
                variance;

            int rawDamage = Math.Max(balance.MinDamage, (int)Math.Round(raw, MidpointRounding.AwayFromZero));
            int shieldAbsorbed = Math.Min(Math.Max(0, request.TargetShield), rawDamage);
            int finalHpDamage = rawDamage - shieldAbsorbed;

            return new DamageResult(true, isCrit, rawDamage, shieldAbsorbed, finalHpDamage, mitigation);
        }

        /// <summary>
        /// 无随机消耗的期望伤害估算，供 AI 威胁评估、技能预览与数值平衡压测使用。
        /// </summary>
        public static double EstimateExpectedDamage(DamageRequest request, GlobalBalanceConfig balance)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (request.SkillMultiplier <= 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(request), "SkillMultiplier must be > 0.");
            }

            double hitProb = request.CanMiss
                ? ClampDouble(request.AttackerAccuracy - request.DefenderEvasion, balance.MinHitChance, 100.0) / 100.0
                : 1.0;

            double critProb = request.CanCrit
                ? ClampDouble(request.CritChance, 0.0, balance.MaxCritChance) / 100.0
                : 0.0;

            double mitigation = ComputeMitigationRatio(request.EffectiveDefense, request.Category, balance);
            double elementMult = ResolveElementMultiplier(request.ElementMatch, balance);
            double midVariance = (balance.DamageVarianceMin + balance.DamageVarianceMax) * 0.5;

            double baseRaw =
                Math.Max(0, request.EffectiveAttack) *
                request.SkillMultiplier *
                mitigation *
                elementMult *
                Math.Max(0.0, request.TerrainModifier) *
                Math.Max(0.0, request.StatusModifier) *
                midVariance;

            double nonCritRaw = Math.Max(balance.MinDamage, baseRaw);
            double critRaw = Math.Max(balance.MinDamage, baseRaw * balance.CritMultiplier);
            double expectedOnHit = ((1.0 - critProb) * nonCritRaw) + (critProb * critRaw);

            return hitProb * expectedOnHit;
        }

        private static double ClampDouble(double value, double min, double max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
