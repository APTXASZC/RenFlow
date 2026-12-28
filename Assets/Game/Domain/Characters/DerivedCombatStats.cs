using System;
using Nindoryu.Domain.Configs;

namespace Nindoryu.Domain.Characters
{
    /// <summary>
    /// 装备、状态或被动效果提供的派生战斗属性加值集合。
    /// </summary>
    public readonly struct StatBonus
    {
        public int MaxHp { get; }
        public int MaxChakra { get; }
        public int ChakraRegenPerTurn { get; }
        public int PhysicalAttack { get; }
        public int NinjutsuAttack { get; }
        public int PhysicalDefense { get; }
        public int NinjutsuDefense { get; }
        public double Accuracy { get; }
        public double Evasion { get; }
        public double CritChance { get; }
        public int ActionSpeed { get; }
        public int MoveRange { get; }

        public StatBonus(
            int maxHp = 0,
            int maxChakra = 0,
            int chakraRegenPerTurn = 0,
            int physicalAttack = 0,
            int ninjutsuAttack = 0,
            int physicalDefense = 0,
            int ninjutsuDefense = 0,
            double accuracy = 0.0,
            double evasion = 0.0,
            double critChance = 0.0,
            int actionSpeed = 0,
            int moveRange = 0)
        {
            MaxHp = maxHp;
            MaxChakra = maxChakra;
            ChakraRegenPerTurn = chakraRegenPerTurn;
            PhysicalAttack = physicalAttack;
            NinjutsuAttack = ninjutsuAttack;
            PhysicalDefense = physicalDefense;
            NinjutsuDefense = ninjutsuDefense;
            Accuracy = accuracy;
            Evasion = evasion;
            CritChance = critChance;
            ActionSpeed = actionSpeed;
            MoveRange = moveRange;
        }
    }

    /// <summary>
    /// 由 6 维基础属性与配置常数实时计算的只读战斗派生属性快照。
    /// </summary>
    public sealed class DerivedCombatStats
    {
        public int MaxHp { get; }
        public int MaxChakra { get; }
        public int ChakraRegenPerTurn { get; }
        public int PhysicalAttack { get; }
        public int NinjutsuAttack { get; }
        public int PhysicalDefense { get; }
        public int NinjutsuDefense { get; }
        public double Accuracy { get; }
        public double Evasion { get; }
        public double CritChance { get; }
        public int ActionSpeed { get; }
        public int MoveRange { get; }
        public double ChakraCostMultiplier { get; }

        public DerivedCombatStats(
            int maxHp,
            int maxChakra,
            int chakraRegenPerTurn,
            int physicalAttack,
            int ninjutsuAttack,
            int physicalDefense,
            int ninjutsuDefense,
            double accuracy,
            double evasion,
            double critChance,
            int actionSpeed,
            int moveRange,
            double chakraCostMultiplier)
        {
            MaxHp = maxHp;
            MaxChakra = maxChakra;
            ChakraRegenPerTurn = chakraRegenPerTurn;
            PhysicalAttack = physicalAttack;
            NinjutsuAttack = ninjutsuAttack;
            PhysicalDefense = physicalDefense;
            NinjutsuDefense = ninjutsuDefense;
            Accuracy = accuracy;
            Evasion = evasion;
            CritChance = critChance;
            ActionSpeed = actionSpeed;
            MoveRange = moveRange;
            ChakraCostMultiplier = chakraCostMultiplier;
        }
    }

    /// <summary>
    /// 角色派生战斗属性计算器（所有公式系数统一读取 GlobalBalanceConfig）。
    /// </summary>
    public static class CharacterStatCalculator
    {
        public static DerivedCombatStats Calculate(CoreAttributes attrs, GlobalBalanceConfig balance, StatBonus bonus = default)
        {
            if (attrs == null) throw new ArgumentNullException(nameof(attrs));
            if (balance == null) throw new ArgumentNullException(nameof(balance));

            int maxHp = Math.Max(1, balance.BaseMaxHp + (attrs.Body * balance.HpPerBody) + bonus.MaxHp);
            int maxChakra = Math.Max(0, balance.BaseMaxChakra + (attrs.ChakraPool * balance.ChakraPerPool) + bonus.MaxChakra);
            int chakraRegen = Math.Max(
                1,
                RoundInt((attrs.ChakraPool * balance.ChakraRegenPerPool) + (attrs.ChakraControl * balance.ChakraRegenPerControl))
                + bonus.ChakraRegenPerTurn);

            int physAtk = Math.Max(
                1,
                RoundInt((attrs.Body * balance.PhysicalAttackPerBody) + (attrs.Agility * balance.PhysicalAttackPerAgility))
                + bonus.PhysicalAttack);

            int ninAtk = Math.Max(
                1,
                RoundInt((attrs.Mind * balance.NinjutsuAttackPerMind) + (attrs.ChakraControl * balance.NinjutsuAttackPerControl))
                + bonus.NinjutsuAttack);

            int physDef = Math.Max(
                0,
                RoundInt(attrs.Body * balance.PhysicalDefensePerBody) + bonus.PhysicalDefense);

            int ninDef = Math.Max(
                0,
                RoundInt((attrs.Mind * balance.NinjutsuDefensePerMind) + (attrs.ChakraControl * balance.NinjutsuDefensePerControl))
                + bonus.NinjutsuDefense);

            double accuracy = Math.Max(
                0.0,
                balance.BaseAccuracy + (attrs.Perception * balance.AccuracyPerPerception) + (attrs.Agility * balance.AccuracyPerAgility)
                + bonus.Accuracy);

            double evasion = Math.Max(
                0.0,
                balance.BaseEvasion + (attrs.Agility * balance.EvasionPerAgility) + (attrs.Perception * balance.EvasionPerPerception)
                + bonus.Evasion);

            double critChance = ClampDouble(
                balance.BaseCritChance + (attrs.Agility * balance.CritPerAgility) + (attrs.Perception * balance.CritPerPerception)
                + bonus.CritChance,
                0.0,
                balance.MaxCritChance);

            int actionSpeed = Math.Max(
                1,
                balance.BaseActionSpeed + RoundInt(attrs.Agility * balance.ActionSpeedPerAgility) + bonus.ActionSpeed);

            int moveRange = ClampInt(
                balance.BaseMoveRange + (attrs.Agility / balance.MoveRangeAgilityStep) + bonus.MoveRange,
                1,
                balance.MaxMoveRange);

            double costReduction = ClampDouble(
                attrs.ChakraControl * balance.ChakraCostReductionPerControl,
                0.0,
                balance.MaxChakraCostReduction);

            double chakraCostMultiplier = 1.0 - costReduction;

            return new DerivedCombatStats(
                maxHp,
                maxChakra,
                chakraRegen,
                physAtk,
                ninAtk,
                physDef,
                ninDef,
                accuracy,
                evasion,
                critChance,
                actionSpeed,
                moveRange,
                chakraCostMultiplier);
        }

        private static int RoundInt(double value)
        {
            return (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static double ClampDouble(double value, double min, double max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
