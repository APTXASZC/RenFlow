using System;
using System.Collections.Generic;

namespace Nindoryu.Domain.Configs
{
    /// <summary>
    /// 世界生成静态配置 DTO（从 world_defaults.json 加载，运行时只读）。
    /// </summary>
    public sealed class WorldGenerationConfig
    {
        public int SchemaVersion { get; set; } = 1;
        public string DefaultWorldName { get; set; } = "苍岚忍界";
        public int RegionCount { get; set; } = 6;
        public int VillageCount { get; set; } = 2;
        public int ClansPerVillage { get; set; } = 3;
        public int InitialMembersPerClan { get; set; } = 8;
        public int InitialHistoryYears { get; set; } = 0;

        public List<string> ClanNamePool { get; set; } = new List<string>();
        public List<string> VillageNamePool { get; set; } = new List<string>();
        public List<string> RegionNamePool { get; set; } = new List<string>();
        public List<string> GivenNamePool { get; set; } = new List<string>();

        public void Validate()
        {
            if (SchemaVersion < 1) throw new InvalidOperationException("WorldGenerationConfig.SchemaVersion must be >= 1.");
            if (string.IsNullOrWhiteSpace(DefaultWorldName)) throw new InvalidOperationException("DefaultWorldName cannot be empty.");
            if (RegionCount < 1) throw new InvalidOperationException("RegionCount must be >= 1.");
            if (VillageCount < 1 || VillageCount > RegionCount) throw new InvalidOperationException("VillageCount must be between 1 and RegionCount.");
            if (ClansPerVillage < 1) throw new InvalidOperationException("ClansPerVillage must be >= 1.");
            if (InitialMembersPerClan < 1) throw new InvalidOperationException("InitialMembersPerClan must be >= 1.");
            if (ClanNamePool == null || ClanNamePool.Count == 0) throw new InvalidOperationException("ClanNamePool cannot be empty.");
            if (VillageNamePool == null || VillageNamePool.Count == 0) throw new InvalidOperationException("VillageNamePool cannot be empty.");
            if (RegionNamePool == null || RegionNamePool.Count == 0) throw new InvalidOperationException("RegionNamePool cannot be empty.");
            if (GivenNamePool == null || GivenNamePool.Count == 0) throw new InvalidOperationException("GivenNamePool cannot be empty.");
        }
    }

    /// <summary>
    /// 全局数值平衡配置 DTO（从 balance_global.json 加载，集中管理公式常数）。
    /// </summary>
    public sealed class GlobalBalanceConfig
    {
        public int SchemaVersion { get; set; } = 1;
        public int BaseAttributeMin { get; set; } = 1;
        public int BaseAttributeSoftCap { get; set; } = 100;
        public int BaseAttributeHardCap { get; set; } = 150;
        public int DefenseConstantC { get; set; } = 100;
        public double DefenseWeightK { get; set; } = 1.0;
        public double ElementAdvantageMultiplier { get; set; } = 1.15;
        public double ElementDisadvantageMultiplier { get; set; } = 0.90;
        public double CritMultiplier { get; set; } = 1.50;
        public double DamageVarianceMin { get; set; } = 0.95;
        public double DamageVarianceMax { get; set; } = 1.05;
        public int MinDamage { get; set; } = 1;
        public double TrainingDiminishingLambda { get; set; } = 0.02;
        public int DaysPerMonth { get; set; } = 30;
        public int MonthsPerYear { get; set; } = 12;
        public long BaseMonthlyNinjaSalary { get; set; } = 50;

        // 派生战斗属性参数
        public int BaseMaxHp { get; set; } = 100;
        public int HpPerBody { get; set; } = 12;
        public int BaseMaxChakra { get; set; } = 50;
        public int ChakraPerPool { get; set; } = 10;
        public double ChakraRegenPerPool { get; set; } = 0.25;
        public double ChakraRegenPerControl { get; set; } = 0.15;
        public double PhysicalAttackPerBody { get; set; } = 2.2;
        public double PhysicalAttackPerAgility { get; set; } = 0.6;
        public double NinjutsuAttackPerMind { get; set; } = 2.0;
        public double NinjutsuAttackPerControl { get; set; } = 1.0;
        public double PhysicalDefensePerBody { get; set; } = 1.6;
        public double NinjutsuDefensePerMind { get; set; } = 1.4;
        public double NinjutsuDefensePerControl { get; set; } = 0.5;
        public double BaseAccuracy { get; set; } = 85.0;
        public double AccuracyPerPerception { get; set; } = 0.35;
        public double AccuracyPerAgility { get; set; } = 0.15;
        public double MinHitChance { get; set; } = 5.0;
        public double BaseEvasion { get; set; } = 5.0;
        public double EvasionPerAgility { get; set; } = 0.30;
        public double EvasionPerPerception { get; set; } = 0.10;
        public double BaseCritChance { get; set; } = 5.0;
        public double CritPerAgility { get; set; } = 0.20;
        public double CritPerPerception { get; set; } = 0.20;
        public double MaxCritChance { get; set; } = 65.0;
        public int BaseActionSpeed { get; set; } = 60;
        public double ActionSpeedPerAgility { get; set; } = 1.5;
        public int BaseMoveRange { get; set; } = 3;
        public int MoveRangeAgilityStep { get; set; } = 25;
        public int MaxMoveRange { get; set; } = 7;
        public double ChakraCostReductionPerControl { get; set; } = 0.004;
        public double MaxChakraCostReduction { get; set; } = 0.50;

        // 天赋与综合实力评级参数
        public int TalentScoreMin { get; set; } = 1;
        public int TalentScoreMax { get; set; } = 100;
        public double PowerWeightAttributes { get; set; } = 1.0;
        public double PowerWeightTalent { get; set; } = 0.5;
        public double PowerWeightSkills { get; set; } = 1.5;
        public double PowerWeightExperience { get; set; } = 0.05;
        public List<int> PowerRatingThresholds { get; set; } = new List<int> { 100, 160, 230, 310, 400, 500, 620, 760 };

        public void Validate()
        {
            if (SchemaVersion < 1) throw new InvalidOperationException("GlobalBalanceConfig.SchemaVersion must be >= 1.");
            if (BaseAttributeMin < 1 || BaseAttributeSoftCap < BaseAttributeMin || BaseAttributeHardCap < BaseAttributeSoftCap)
                throw new InvalidOperationException("Invalid attribute cap range.");
            if (DefenseConstantC <= 0) throw new InvalidOperationException("DefenseConstantC must be > 0.");
            if (DefenseWeightK <= 0.0) throw new InvalidOperationException("DefenseWeightK must be > 0.");
            if (DamageVarianceMin <= 0.0 || DamageVarianceMax < DamageVarianceMin)
                throw new InvalidOperationException("Invalid damage variance range.");
            if (MinDamage < 0) throw new InvalidOperationException("MinDamage cannot be negative.");
            if (BaseMonthlyNinjaSalary < 0) throw new InvalidOperationException("BaseMonthlyNinjaSalary cannot be negative.");
            if (BaseMaxHp <= 0) throw new InvalidOperationException("BaseMaxHp must be > 0.");
            if (HpPerBody < 0) throw new InvalidOperationException("HpPerBody cannot be negative.");
            if (BaseMaxChakra < 0) throw new InvalidOperationException("BaseMaxChakra cannot be negative.");
            if (ChakraPerPool < 0) throw new InvalidOperationException("ChakraPerPool cannot be negative.");
            if (MinHitChance < 0.0 || MinHitChance > 100.0)
                throw new InvalidOperationException("MinHitChance must be between 0 and 100.");
            if (MaxCritChance < 0.0 || MaxCritChance > 100.0)
                throw new InvalidOperationException("MaxCritChance must be between 0 and 100.");
            if (BaseMoveRange < 1 || MaxMoveRange < BaseMoveRange || MoveRangeAgilityStep < 1)
                throw new InvalidOperationException("Invalid move range parameters.");
            if (MaxChakraCostReduction < 0.0 || MaxChakraCostReduction >= 1.0)
                throw new InvalidOperationException("MaxChakraCostReduction must be in [0, 1).");
            if (TalentScoreMin < 1 || TalentScoreMax < TalentScoreMin)
                throw new InvalidOperationException("Invalid talent score range.");
            if (PowerRatingThresholds == null || PowerRatingThresholds.Count != 8)
                throw new InvalidOperationException("PowerRatingThresholds must contain exactly 8 ascending values (E..SSS).");
            for (int i = 1; i < PowerRatingThresholds.Count; i++)
            {
                if (PowerRatingThresholds[i] <= PowerRatingThresholds[i - 1])
                    throw new InvalidOperationException("PowerRatingThresholds must be strictly ascending.");
            }
        }
    }
}
