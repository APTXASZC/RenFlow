using System;
using Nindoryu.Domain.Configs;

namespace Nindoryu.Domain.Characters
{
    /// <summary>
    /// 综合实力评级（仅用于 UI 展示与 AI 威胁初筛，战斗结算一律使用实时数值）。
    /// </summary>
    public enum PowerRank
    {
        F = 0,
        E = 1,
        D = 2,
        C = 3,
        B = 4,
        A = 5,
        S = 6,
        SS = 7,
        SSS = 8
    }

    public readonly struct PowerEvaluation
    {
        public double Score { get; }
        public PowerRank Rank { get; }

        public PowerEvaluation(double score, PowerRank rank)
        {
            Score = score;
            Rank = rank;
        }

        public override string ToString() => Rank + " (" + Score.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + ")";
    }

    /// <summary>
    /// 忍者综合实力评估计算器。
    /// </summary>
    public static class PowerRatingCalculator
    {
        public static PowerEvaluation Evaluate(CharacterRecord character, GlobalBalanceConfig balance, double skillQualityScore = 0.0)
        {
            if (character == null) throw new ArgumentNullException(nameof(character));
            if (balance == null) throw new ArgumentNullException(nameof(balance));

            double talentAvg = character.Talents != null ? character.Talents.AverageScore : 0.0;
            double score =
                (character.Attributes.Sum * balance.PowerWeightAttributes) +
                (talentAvg * balance.PowerWeightTalent) +
                (Math.Max(0.0, skillQualityScore) * balance.PowerWeightSkills) +
                (Math.Max(0, character.CombatExperience) * balance.PowerWeightExperience);

            PowerRank rank = ResolveRank(score, balance);
            return new PowerEvaluation(score, rank);
        }

        private static PowerRank ResolveRank(double score, GlobalBalanceConfig balance)
        {
            PowerRank rank = PowerRank.F;
            for (int i = 0; i < balance.PowerRatingThresholds.Count; i++)
            {
                if (score >= balance.PowerRatingThresholds[i])
                {
                    rank = (PowerRank)(i + 1);
                }
                else
                {
                    break;
                }
            }

            return rank;
        }
    }
}
