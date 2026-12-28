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
        public int CountryCount { get; set; } = 2;
        public int RegionCount { get; set; } = 6;
        public int VillageCount { get; set; } = 2;
        public int ClansPerVillage { get; set; } = 3;
        public int InitialMembersPerClan { get; set; } = 8;
        public int InitialHistoryYears { get; set; } = 0;

        public List<string> CountryNamePool { get; set; } = new List<string> { "岚之国", "岩之国", "潮之国", "雷之国", "炎之国" };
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
            if (CountryCount < 1 || CountryCount > VillageCount) throw new InvalidOperationException("CountryCount must be between 1 and VillageCount.");
            if (ClansPerVillage < 1) throw new InvalidOperationException("ClansPerVillage must be >= 1.");
            if (InitialMembersPerClan < 1) throw new InvalidOperationException("InitialMembersPerClan must be >= 1.");
            if (CountryNamePool == null || CountryNamePool.Count == 0) throw new InvalidOperationException("CountryNamePool cannot be empty.");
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
        public int BaseMaxHp { get; set; } = 80;
        public int HpPerBody { get; set; } = 8;
        public int BaseMaxChakra { get; set; } = 50;
        public int ChakraPerPool { get; set; } = 10;
        public double ChakraRegenPerPool { get; set; } = 0.25;
        public double ChakraRegenPerControl { get; set; } = 0.15;
        public double PhysicalAttackPerBody { get; set; } = 2.5;
        public double PhysicalAttackPerAgility { get; set; } = 0.6;
        public double NinjutsuAttackPerMind { get; set; } = 2.3;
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

        // 忍术熟练度、元素场地联动与状态效果参数
        public int MaxSkillLevel { get; set; } = 10;
        public int SkillProficiencyPerLevel { get; set; } = 100;
        public double SkillLevelBonusPerLevel { get; set; } = 0.06;
        public double ElementTerrainSynergyBonus { get; set; } = 1.15;
        public double WetThunderParalyzeBonus { get; set; } = 0.25;
        public double StealthEvasionBonus { get; set; } = 35.0;
        public double StealthAttackDamageBonus { get; set; } = 1.25;
        public double ParalyzeSkipTurnChance { get; set; } = 0.35;
        public double AttackUpPercent { get; set; } = 0.20;
        public double DefenseUpPercent { get; set; } = 0.20;
        public double SpeedDownPercent { get; set; } = 0.25;

        // SRPG 战棋引擎参数
        public int CtActionThreshold { get; set; } = 1000;
        public int MaxBattleRounds { get; set; } = 50;
        public double HighGroundDamageBonusPerLevel { get; set; } = 0.08;
        public double HighGroundMaxBonus { get; set; } = 0.24;
        public double LowGroundDamagePenaltyPerLevel { get; set; } = 0.06;
        public double LowGroundMaxPenalty { get; set; } = 0.18;
        public int KnockbackCollisionDamage { get; set; } = 15;
        public int BurningTileDamage { get; set; } = 10;
        public int MaxClimbHeight { get; set; } = 2;

        // 三层战斗 AI 评分权重
        public double AiKillBonus { get; set; } = 200.0;
        public double AiHealWeight { get; set; } = 1.35;
        public double AiWoundedHpThreshold { get; set; } = 0.45;
        public double AiTerrainCoverWeight { get; set; } = 2.5;
        public double AiElevationWeight { get; set; } = 8.0;
        public double AiBurningTilePenalty { get; set; } = 45.0;
        public double AiChakraCostPenalty { get; set; } = 0.35;

        // 修炼队列、生命周期与伤病恢复参数
        public int TrainingPointsPerAttribute { get; set; } = 1000;
        public double BaseDailyTrainingGain { get; set; } = 35.0;
        public int MaxTrainingQueueLength { get; set; } = 3;
        public double MentorMaxBonus { get; set; } = 0.35;
        public double FacilityBonusPerLevel { get; set; } = 0.10;
        public int FatigueMax { get; set; } = 100;
        public int FatigueWarningThreshold { get; set; } = 65;
        public int FatigueDailyRestRecovery { get; set; } = 25;
        public int TrainingBaseFatigueCost { get; set; } = 12;
        public double InjuryBaseRiskAtMaxFatigue { get; set; } = 0.25;
        public int InjuryDailyHealRate { get; set; } = 8;
        public int InjuryDisableThreshold { get; set; } = 60;
        public double MaxFatigueTrainingPenalty { get; set; } = 0.60;
        public List<double> LifeStageLearningMultipliers { get; set; } = new List<double> { 0.40, 1.20, 1.15, 1.00, 0.75, 0.45 };

        // 任务板与奖励分成参数
        public int MissionBoardTargetPerVillage { get; set; } = 4;
        public double ClanMissionRewardShare { get; set; } = 0.40;

        // 血统遗传、婚育与自然寿元参数（M3-01）
        public int MinMarriageAge { get; set; } = 16;
        public int MaxFertileAge { get; set; } = 45;
        public int MaxChildrenPerCouple { get; set; } = 4;
        public int ChildbirthCooldownDays { get; set; } = 540;
        public double AnnualChildbirthChance { get; set; } = 0.28;
        public int TalentInheritanceVariance { get; set; } = 12;
        public double TalentMutationChance { get; set; } = 0.05;
        public int SameBloodlinePurityBonus { get; set; } = 8;
        public int MortalityStartAge { get; set; } = 60;
        public double MortalityBaseAnnualRate { get; set; } = 0.03;
        public double MortalityRatePerYearAfterStart { get; set; } = 0.025;
        public int MaxLifespanAge { get; set; } = 95;

        // 忍族派系、长老会与政变参数（M3-02）
        public int MaxClanElders { get; set; } = 3;
        public int ElderMinAge { get; set; } = 22;
        public int CoupLoyaltyThreshold { get; set; } = 35;
        public int CoupStabilityThreshold { get; set; } = 40;
        public int AllowanceLoyaltyPer100Wealth { get; set; } = 4;
        public int ElderVoteWeight { get; set; } = 2;

        // 忍村五部门与经济收支参数（M3-03）
        public int MinTaxRatePermille { get; set; } = 50;
        public int MaxTaxRatePermille { get; set; } = 250;
        public int DefaultTaxRatePermille { get; set; } = 100;
        public int HighTaxSecurityPenaltyThreshold { get; set; } = 150;
        public long BaseDepartmentUpkeepPerLevel { get; set; } = 100;
        public long DepartmentUpgradeBaseCost { get; set; } = 1500;
        public int MaxDepartmentLevel { get; set; } = 5;
        public long BaseTradeIncomePerLevel { get; set; } = 300;

        // 外交关系与战争参数（M4-02）
        public int AllianceRelationThreshold { get; set; } = 50;
        public int WarDeclareRelationCap { get; set; } = 20;
        public int TruceDurationDays { get; set; } = 360;
        public int WarExhaustionAutoPeaceThreshold { get; set; } = 80;
        public int WarScoreAnnexThreshold { get; set; } = 35;
        public long WarMonthlyTreasuryCost { get; set; } = 250;

        // 叛忍、流浪组织与秘境探索参数（M5-01）
        public int DefectionLoyaltyThreshold { get; set; } = 20;
        public long BaseRogueBounty { get; set; } = 400;
        public int SecretRealmExploreFatigueCost { get; set; } = 22;
        public int RogueRaidNotorietyThreshold { get; set; } = 40;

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
            if (MaxSkillLevel < 1) throw new InvalidOperationException("MaxSkillLevel must be >= 1.");
            if (SkillProficiencyPerLevel < 1) throw new InvalidOperationException("SkillProficiencyPerLevel must be >= 1.");
            if (SkillLevelBonusPerLevel < 0.0) throw new InvalidOperationException("SkillLevelBonusPerLevel cannot be negative.");
            if (ElementTerrainSynergyBonus < 1.0) throw new InvalidOperationException("ElementTerrainSynergyBonus must be >= 1.0.");
            if (WetThunderParalyzeBonus < 0.0 || WetThunderParalyzeBonus > 1.0)
                throw new InvalidOperationException("WetThunderParalyzeBonus must be between 0 and 1.");
            if (StealthAttackDamageBonus < 1.0) throw new InvalidOperationException("StealthAttackDamageBonus must be >= 1.0.");
            if (ParalyzeSkipTurnChance < 0.0 || ParalyzeSkipTurnChance > 1.0)
                throw new InvalidOperationException("ParalyzeSkipTurnChance must be between 0 and 1.");
            if (AttackUpPercent < 0.0) throw new InvalidOperationException("AttackUpPercent cannot be negative.");
            if (DefenseUpPercent < 0.0) throw new InvalidOperationException("DefenseUpPercent cannot be negative.");
            if (SpeedDownPercent < 0.0 || SpeedDownPercent >= 1.0)
                throw new InvalidOperationException("SpeedDownPercent must be in [0, 1).");
            if (CtActionThreshold < 100) throw new InvalidOperationException("CtActionThreshold must be >= 100.");
            if (MaxBattleRounds < 1) throw new InvalidOperationException("MaxBattleRounds must be >= 1.");
            if (HighGroundDamageBonusPerLevel < 0.0) throw new InvalidOperationException("HighGroundDamageBonusPerLevel cannot be negative.");
            if (HighGroundMaxBonus < 0.0) throw new InvalidOperationException("HighGroundMaxBonus cannot be negative.");
            if (LowGroundDamagePenaltyPerLevel < 0.0) throw new InvalidOperationException("LowGroundDamagePenaltyPerLevel cannot be negative.");
            if (LowGroundMaxPenalty < 0.0 || LowGroundMaxPenalty >= 1.0)
                throw new InvalidOperationException("LowGroundMaxPenalty must be in [0, 1).");
            if (KnockbackCollisionDamage < 0) throw new InvalidOperationException("KnockbackCollisionDamage cannot be negative.");
            if (BurningTileDamage < 0) throw new InvalidOperationException("BurningTileDamage cannot be negative.");
            if (MaxClimbHeight < 0) throw new InvalidOperationException("MaxClimbHeight cannot be negative.");
            if (AiKillBonus < 0.0) throw new InvalidOperationException("AiKillBonus cannot be negative.");
            if (AiHealWeight < 0.0) throw new InvalidOperationException("AiHealWeight cannot be negative.");
            if (AiWoundedHpThreshold <= 0.0 || AiWoundedHpThreshold >= 1.0)
                throw new InvalidOperationException("AiWoundedHpThreshold must be in (0, 1).");
            if (AiTerrainCoverWeight < 0.0) throw new InvalidOperationException("AiTerrainCoverWeight cannot be negative.");
            if (AiElevationWeight < 0.0) throw new InvalidOperationException("AiElevationWeight cannot be negative.");
            if (AiBurningTilePenalty < 0.0) throw new InvalidOperationException("AiBurningTilePenalty cannot be negative.");
            if (AiChakraCostPenalty < 0.0) throw new InvalidOperationException("AiChakraCostPenalty cannot be negative.");
            if (TrainingPointsPerAttribute < 100) throw new InvalidOperationException("TrainingPointsPerAttribute must be >= 100.");
            if (BaseDailyTrainingGain <= 0.0) throw new InvalidOperationException("BaseDailyTrainingGain must be > 0.");
            if (MaxTrainingQueueLength < 1) throw new InvalidOperationException("MaxTrainingQueueLength must be >= 1.");
            if (MentorMaxBonus < 0.0) throw new InvalidOperationException("MentorMaxBonus cannot be negative.");
            if (FatigueMax < 10) throw new InvalidOperationException("FatigueMax must be >= 10.");
            if (FatigueWarningThreshold < 0 || FatigueWarningThreshold >= FatigueMax)
                throw new InvalidOperationException("FatigueWarningThreshold must be in [0, FatigueMax).");
            if (FatigueDailyRestRecovery < 1) throw new InvalidOperationException("FatigueDailyRestRecovery must be >= 1.");
            if (TrainingBaseFatigueCost < 0) throw new InvalidOperationException("TrainingBaseFatigueCost cannot be negative.");
            if (InjuryBaseRiskAtMaxFatigue < 0.0 || InjuryBaseRiskAtMaxFatigue > 1.0)
                throw new InvalidOperationException("InjuryBaseRiskAtMaxFatigue must be in [0, 1].");
            if (InjuryDailyHealRate < 1) throw new InvalidOperationException("InjuryDailyHealRate must be >= 1.");
            if (InjuryDisableThreshold < 1 || InjuryDisableThreshold > 100)
                throw new InvalidOperationException("InjuryDisableThreshold must be in [1, 100].");
            if (MaxFatigueTrainingPenalty < 0.0 || MaxFatigueTrainingPenalty >= 1.0)
                throw new InvalidOperationException("MaxFatigueTrainingPenalty must be in [0, 1).");
            if (LifeStageLearningMultipliers == null || LifeStageLearningMultipliers.Count != 6)
                throw new InvalidOperationException("LifeStageLearningMultipliers must contain exactly 6 values.");
            for (int i = 0; i < LifeStageLearningMultipliers.Count; i++)
            {
                if (LifeStageLearningMultipliers[i] <= 0.0)
                    throw new InvalidOperationException("All LifeStageLearningMultipliers must be > 0.");
            }
            if (MissionBoardTargetPerVillage < 1)
                throw new InvalidOperationException("MissionBoardTargetPerVillage must be >= 1.");
            if (ClanMissionRewardShare < 0.0 || ClanMissionRewardShare > 1.0)
                throw new InvalidOperationException("ClanMissionRewardShare must be in [0, 1].");
            if (MinMarriageAge < 12 || MaxFertileAge < MinMarriageAge)
                throw new InvalidOperationException("Invalid marriage/fertile age bounds.");
            if (MaxChildrenPerCouple < 1)
                throw new InvalidOperationException("MaxChildrenPerCouple must be >= 1.");
            if (ChildbirthCooldownDays < 30)
                throw new InvalidOperationException("ChildbirthCooldownDays must be >= 30.");
            if (AnnualChildbirthChance < 0.0 || AnnualChildbirthChance > 1.0)
                throw new InvalidOperationException("AnnualChildbirthChance must be in [0, 1].");
            if (TalentInheritanceVariance < 0)
                throw new InvalidOperationException("TalentInheritanceVariance cannot be negative.");
            if (TalentMutationChance < 0.0 || TalentMutationChance > 1.0)
                throw new InvalidOperationException("TalentMutationChance must be in [0, 1].");
            if (SameBloodlinePurityBonus < 0)
                throw new InvalidOperationException("SameBloodlinePurityBonus cannot be negative.");
            if (MortalityStartAge < 20 || MaxLifespanAge <= MortalityStartAge)
                throw new InvalidOperationException("Invalid lifespan age bounds.");
            if (MortalityBaseAnnualRate < 0.0 || MortalityBaseAnnualRate > 1.0)
                throw new InvalidOperationException("MortalityBaseAnnualRate must be in [0, 1].");
            if (MortalityRatePerYearAfterStart < 0.0)
                throw new InvalidOperationException("MortalityRatePerYearAfterStart cannot be negative.");
            if (MaxClanElders < 1)
                throw new InvalidOperationException("MaxClanElders must be >= 1.");
            if (ElderMinAge < 12)
                throw new InvalidOperationException("ElderMinAge must be >= 12.");
            if (CoupLoyaltyThreshold < 0 || CoupLoyaltyThreshold > 100)
                throw new InvalidOperationException("CoupLoyaltyThreshold must be in [0, 100].");
            if (CoupStabilityThreshold < 0 || CoupStabilityThreshold > 100)
                throw new InvalidOperationException("CoupStabilityThreshold must be in [0, 100].");
            if (AllowanceLoyaltyPer100Wealth < 0)
                throw new InvalidOperationException("AllowanceLoyaltyPer100Wealth cannot be negative.");
            if (ElderVoteWeight < 1)
                throw new InvalidOperationException("ElderVoteWeight must be >= 1.");
            if (MinTaxRatePermille < 0 || MaxTaxRatePermille < MinTaxRatePermille || DefaultTaxRatePermille < MinTaxRatePermille || DefaultTaxRatePermille > MaxTaxRatePermille)
                throw new InvalidOperationException("Invalid tax rate permille bounds.");
            if (HighTaxSecurityPenaltyThreshold < 0)
                throw new InvalidOperationException("HighTaxSecurityPenaltyThreshold cannot be negative.");
            if (BaseDepartmentUpkeepPerLevel < 0 || DepartmentUpgradeBaseCost < 0 || BaseTradeIncomePerLevel < 0)
                throw new InvalidOperationException("Village economy amounts cannot be negative.");
            if (MaxDepartmentLevel < 1)
                throw new InvalidOperationException("MaxDepartmentLevel must be >= 1.");
            if (AllianceRelationThreshold < -100 || AllianceRelationThreshold > 100)
                throw new InvalidOperationException("AllianceRelationThreshold must be in [-100, 100].");
            if (WarDeclareRelationCap < -100 || WarDeclareRelationCap > 100)
                throw new InvalidOperationException("WarDeclareRelationCap must be in [-100, 100].");
            if (TruceDurationDays < 30)
                throw new InvalidOperationException("TruceDurationDays must be >= 30.");
            if (WarExhaustionAutoPeaceThreshold < 10 || WarExhaustionAutoPeaceThreshold > 100)
                throw new InvalidOperationException("WarExhaustionAutoPeaceThreshold must be in [10, 100].");
            if (WarScoreAnnexThreshold < 10 || WarScoreAnnexThreshold > 100)
                throw new InvalidOperationException("WarScoreAnnexThreshold must be in [10, 100].");
            if (WarMonthlyTreasuryCost < 0)
                throw new InvalidOperationException("WarMonthlyTreasuryCost cannot be negative.");
            if (DefectionLoyaltyThreshold < 0 || DefectionLoyaltyThreshold > 100)
                throw new InvalidOperationException("DefectionLoyaltyThreshold must be in [0, 100].");
            if (BaseRogueBounty < 0)
                throw new InvalidOperationException("BaseRogueBounty cannot be negative.");
            if (SecretRealmExploreFatigueCost < 0 || SecretRealmExploreFatigueCost > FatigueMax)
                throw new InvalidOperationException("SecretRealmExploreFatigueCost must be in [0, FatigueMax].");
            if (RogueRaidNotorietyThreshold < 0 || RogueRaidNotorietyThreshold > 100)
                throw new InvalidOperationException("RogueRaidNotorietyThreshold must be in [0, 100].");
        }
    }
}
