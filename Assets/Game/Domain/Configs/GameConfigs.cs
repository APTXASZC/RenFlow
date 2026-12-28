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
        }
    }
}
