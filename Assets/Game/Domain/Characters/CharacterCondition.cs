using System;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Configs;

namespace Nindoryu.Domain.Characters
{
    /// <summary>
    /// 角色人生阶段枚举（按年龄自然划分，影响修炼吸收效率而不强制锁死行为）。
    /// </summary>
    public enum LifeStage
    {
        Childhood = 0,
        Learning = 1,
        Growth = 2,
        Prime = 3,
        Decline = 4,
        Elder = 5
    }

    public static class LifeStageRules
    {
        public static LifeStage ResolveStage(int ageYears)
        {
            if (ageYears <= 5) return LifeStage.Childhood;
            if (ageYears <= 14) return LifeStage.Learning;
            if (ageYears <= 24) return LifeStage.Growth;
            if (ageYears <= 42) return LifeStage.Prime;
            if (ageYears <= 59) return LifeStage.Decline;
            return LifeStage.Elder;
        }

        public static string ToDisplayName(this LifeStage stage)
        {
            switch (stage)
            {
                case LifeStage.Childhood: return "幼年期";
                case LifeStage.Learning: return "学习期";
                case LifeStage.Growth: return "成长期";
                case LifeStage.Prime: return "巅峰期";
                case LifeStage.Decline: return "衰退期";
                case LifeStage.Elder: return "老年期";
                default: return "未知";
            }
        }

        public static double GetLearningMultiplier(LifeStage stage, GlobalBalanceConfig balance)
        {
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            int idx = (int)stage;
            if (idx < 0 || idx >= balance.LifeStageLearningMultipliers.Count) return 1.0;
            return balance.LifeStageLearningMultipliers[idx];
        }
    }

    public enum InjuryState
    {
        Healthy = 0,
        LightInjury = 1,
        ModerateInjury = 2,
        SevereInjury = 3
    }

    /// <summary>
    /// 角色身体与心理运行状态（疲劳、伤势、士气）。
    /// </summary>
    public sealed class CharacterCondition
    {
        public int Fatigue { get; set; }
        public int InjurySeverity { get; set; }
        public int Morale { get; set; } = 70;

        public InjuryState InjuryLevel
        {
            get
            {
                if (InjurySeverity <= 0) return InjuryState.Healthy;
                if (InjurySeverity < 30) return InjuryState.LightInjury;
                if (InjurySeverity < 60) return InjuryState.ModerateInjury;
                return InjuryState.SevereInjury;
            }
        }

        public bool CanTrain(GlobalBalanceConfig balance)
        {
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            return InjurySeverity < balance.InjuryDisableThreshold;
        }

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(Fatigue);
            hasher.Write(InjurySeverity);
            hasher.Write(Morale);
        }
    }

    /// <summary>
    /// 6 维基础属性各自独立的修炼累计进度桶（满 TrainingPointsPerAttribute 晋升 1 点）。
    /// </summary>
    public sealed class AttributeProgress
    {
        public int Body { get; set; }
        public int Agility { get; set; }
        public int Mind { get; set; }
        public int Perception { get; set; }
        public int ChakraPool { get; set; }
        public int ChakraControl { get; set; }

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(Body);
            hasher.Write(Agility);
            hasher.Write(Mind);
            hasher.Write(Perception);
            hasher.Write(ChakraPool);
            hasher.Write(ChakraControl);
        }
    }
}
