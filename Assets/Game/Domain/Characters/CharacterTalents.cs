using System;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Configs;

namespace Nindoryu.Domain.Characters
{
    /// <summary>
    /// 十级天赋评级（仅用于玩家直观展示，底层存储 1~100 连续整数分数）。
    /// </summary>
    public enum TalentGrade
    {
        Low = 1,
        Mediocre = 2,
        Modest = 3,
        Promising = 4,
        Good = 5,
        Outstanding = 6,
        Exceptional = 7,
        OneInTenThousand = 8,
        Prodigy = 9,
        Peerless = 10
    }

    /// <summary>
    /// 天赋评级映射与显示名称扩展方法。
    /// </summary>
    public static class TalentGradeExtensions
    {
        public static string ToDisplayName(this TalentGrade grade)
        {
            switch (grade)
            {
                case TalentGrade.Low: return "资质低劣";
                case TalentGrade.Mediocre: return "天赋平庸";
                case TalentGrade.Modest: return "略有资质";
                case TalentGrade.Promising: return "尚有潜力";
                case TalentGrade.Good: return "资质优秀";
                case TalentGrade.Outstanding: return "天赋出众";
                case TalentGrade.Exceptional: return "天赋卓绝";
                case TalentGrade.OneInTenThousand: return "万中无一";
                case TalentGrade.Prodigy: return "旷世奇才";
                case TalentGrade.Peerless: return "绝世天骄";
                default: return "未知";
            }
        }

        /// <summary>
        /// 将连续天赋分映射到 1~10 级评级。
        /// </summary>
        public static TalentGrade FromScore(int score, GlobalBalanceConfig balance)
        {
            if (balance == null) throw new ArgumentNullException(nameof(balance));

            int clamped = score;
            if (clamped < balance.TalentScoreMin) clamped = balance.TalentScoreMin;
            if (clamped > balance.TalentScoreMax) clamped = balance.TalentScoreMax;

            int span = balance.TalentScoreMax - balance.TalentScoreMin + 1;
            int tier = 1 + (((clamped - balance.TalentScoreMin) * 10) / span);
            if (tier < 1) tier = 1;
            if (tier > 10) tier = 10;

            return (TalentGrade)tier;
        }
    }

    /// <summary>
    /// 角色 6 维成长潜力/天赋数据（底层保存连续整数，常规区间由 GlobalBalanceConfig 配置）。
    /// </summary>
    public sealed class CharacterTalents
    {
        public int BodyPotential { get; set; } = 30;
        public int ChakraPotential { get; set; } = 30;
        public int NinjutsuPotential { get; set; } = 30;
        public int TaijutsuPotential { get; set; } = 30;
        public int GenjutsuPotential { get; set; } = 30;
        public int CombatPotential { get; set; } = 30;

        public CharacterTalents() { }

        public CharacterTalents(
            int bodyPotential,
            int chakraPotential,
            int ninjutsuPotential,
            int taijutsuPotential,
            int genjutsuPotential,
            int combatPotential)
        {
            BodyPotential = bodyPotential;
            ChakraPotential = chakraPotential;
            NinjutsuPotential = ninjutsuPotential;
            TaijutsuPotential = taijutsuPotential;
            GenjutsuPotential = genjutsuPotential;
            CombatPotential = combatPotential;
        }

        public double AverageScore =>
            (BodyPotential + ChakraPotential + NinjutsuPotential +
             TaijutsuPotential + GenjutsuPotential + CombatPotential) / 6.0;

        public TalentGrade GetOverallGrade(GlobalBalanceConfig balance)
        {
            int rounded = (int)Math.Round(AverageScore, MidpointRounding.AwayFromZero);
            return TalentGradeExtensions.FromScore(rounded, balance);
        }

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(BodyPotential);
            hasher.Write(ChakraPotential);
            hasher.Write(NinjutsuPotential);
            hasher.Write(TaijutsuPotential);
            hasher.Write(GenjutsuPotential);
            hasher.Write(CombatPotential);
        }
    }
}
