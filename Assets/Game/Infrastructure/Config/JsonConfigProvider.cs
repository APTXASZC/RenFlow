using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Nindoryu.Application.Ports;
using Nindoryu.Domain.Configs;
using Nindoryu.Infrastructure.Serialization;

namespace Nindoryu.Infrastructure.Config
{
    /// <summary>
    /// 基于文件系统的 JSON 静态配置加载器，带 Schema 版本校验与字段合法性检查。
    /// </summary>
    public sealed class JsonConfigProvider : IConfigProvider
    {
        public const int SupportedConfigSchemaVersion = 1;

        private readonly string _configDirectory;

        public JsonConfigProvider(string configDirectory)
        {
            if (string.IsNullOrWhiteSpace(configDirectory))
            {
                throw new ArgumentException("Config directory cannot be empty.", nameof(configDirectory));
            }

            _configDirectory = configDirectory;
        }

        public WorldGenerationConfig LoadWorldGenerationConfig()
        {
            JsonObject root = ReadJsonObject("world_defaults.json");
            int schemaVersion = root.GetRequiredInt("schemaVersion");
            EnsureSupportedVersion("world_defaults.json", schemaVersion);

            WorldGenerationConfig config = new WorldGenerationConfig
            {
                SchemaVersion = schemaVersion,
                DefaultWorldName = root.GetRequiredString("defaultWorldName"),
                RegionCount = root.GetRequiredInt("regionCount"),
                VillageCount = root.GetRequiredInt("villageCount"),
                ClansPerVillage = root.GetRequiredInt("clansPerVillage"),
                InitialMembersPerClan = root.GetRequiredInt("initialMembersPerClan"),
                InitialHistoryYears = root.GetRequiredInt("initialHistoryYears"),
                ClanNamePool = root.GetRequiredStringList("clanNamePool"),
                VillageNamePool = root.GetRequiredStringList("villageNamePool"),
                RegionNamePool = root.GetRequiredStringList("regionNamePool"),
                GivenNamePool = root.GetRequiredStringList("givenNamePool")
            };

            config.Validate();
            return config;
        }

        public GlobalBalanceConfig LoadGlobalBalanceConfig()
        {
            JsonObject root = ReadJsonObject("balance_global.json");
            int schemaVersion = root.GetRequiredInt("schemaVersion");
            EnsureSupportedVersion("balance_global.json", schemaVersion);

            GlobalBalanceConfig config = new GlobalBalanceConfig
            {
                SchemaVersion = schemaVersion,
                BaseAttributeMin = root.GetRequiredInt("baseAttributeMin"),
                BaseAttributeSoftCap = root.GetRequiredInt("baseAttributeSoftCap"),
                BaseAttributeHardCap = root.GetRequiredInt("baseAttributeHardCap"),
                DefenseConstantC = root.GetRequiredInt("defenseConstantC"),
                DefenseWeightK = root.GetRequiredDouble("defenseWeightK"),
                ElementAdvantageMultiplier = root.GetRequiredDouble("elementAdvantageMultiplier"),
                ElementDisadvantageMultiplier = root.GetRequiredDouble("elementDisadvantageMultiplier"),
                CritMultiplier = root.GetRequiredDouble("critMultiplier"),
                DamageVarianceMin = root.GetRequiredDouble("damageVarianceMin"),
                DamageVarianceMax = root.GetRequiredDouble("damageVarianceMax"),
                MinDamage = root.GetRequiredInt("minDamage"),
                TrainingDiminishingLambda = root.GetRequiredDouble("trainingDiminishingLambda"),
                DaysPerMonth = root.GetRequiredInt("daysPerMonth"),
                MonthsPerYear = root.GetRequiredInt("monthsPerYear"),
                BaseMonthlyNinjaSalary = root.GetRequiredLong("baseMonthlyNinjaSalary"),
                BaseMaxHp = root.GetRequiredInt("baseMaxHp"),
                HpPerBody = root.GetRequiredInt("hpPerBody"),
                BaseMaxChakra = root.GetRequiredInt("baseMaxChakra"),
                ChakraPerPool = root.GetRequiredInt("chakraPerPool"),
                ChakraRegenPerPool = root.GetRequiredDouble("chakraRegenPerPool"),
                ChakraRegenPerControl = root.GetRequiredDouble("chakraRegenPerControl"),
                PhysicalAttackPerBody = root.GetRequiredDouble("physicalAttackPerBody"),
                PhysicalAttackPerAgility = root.GetRequiredDouble("physicalAttackPerAgility"),
                NinjutsuAttackPerMind = root.GetRequiredDouble("ninjutsuAttackPerMind"),
                NinjutsuAttackPerControl = root.GetRequiredDouble("ninjutsuAttackPerControl"),
                PhysicalDefensePerBody = root.GetRequiredDouble("physicalDefensePerBody"),
                NinjutsuDefensePerMind = root.GetRequiredDouble("ninjutsuDefensePerMind"),
                NinjutsuDefensePerControl = root.GetRequiredDouble("ninjutsuDefensePerControl"),
                BaseAccuracy = root.GetRequiredDouble("baseAccuracy"),
                AccuracyPerPerception = root.GetRequiredDouble("accuracyPerPerception"),
                AccuracyPerAgility = root.GetRequiredDouble("accuracyPerAgility"),
                MinHitChance = root.GetRequiredDouble("minHitChance"),
                BaseEvasion = root.GetRequiredDouble("baseEvasion"),
                EvasionPerAgility = root.GetRequiredDouble("evasionPerAgility"),
                EvasionPerPerception = root.GetRequiredDouble("evasionPerPerception"),
                BaseCritChance = root.GetRequiredDouble("baseCritChance"),
                CritPerAgility = root.GetRequiredDouble("critPerAgility"),
                CritPerPerception = root.GetRequiredDouble("critPerPerception"),
                MaxCritChance = root.GetRequiredDouble("maxCritChance"),
                BaseActionSpeed = root.GetRequiredInt("baseActionSpeed"),
                ActionSpeedPerAgility = root.GetRequiredDouble("actionSpeedPerAgility"),
                BaseMoveRange = root.GetRequiredInt("baseMoveRange"),
                MoveRangeAgilityStep = root.GetRequiredInt("moveRangeAgilityStep"),
                MaxMoveRange = root.GetRequiredInt("maxMoveRange"),
                ChakraCostReductionPerControl = root.GetRequiredDouble("chakraCostReductionPerControl"),
                MaxChakraCostReduction = root.GetRequiredDouble("maxChakraCostReduction"),
                TalentScoreMin = root.GetRequiredInt("talentScoreMin"),
                TalentScoreMax = root.GetRequiredInt("talentScoreMax"),
                PowerWeightAttributes = root.GetRequiredDouble("powerWeightAttributes"),
                PowerWeightTalent = root.GetRequiredDouble("powerWeightTalent"),
                PowerWeightSkills = root.GetRequiredDouble("powerWeightSkills"),
                PowerWeightExperience = root.GetRequiredDouble("powerWeightExperience"),
                PowerRatingThresholds = ReadRequiredIntList(root, "powerRatingThresholds")
            };

            config.Validate();
            return config;
        }

        private static List<int> ReadRequiredIntList(JsonObject root, string key)
        {
            List<JsonValue> array = root.GetRequiredArray(key);
            List<int> list = new List<int>(array.Count);
            for (int i = 0; i < array.Count; i++)
            {
                list.Add(array[i].AsInt());
            }
            return list;
        }

        private JsonObject ReadJsonObject(string fileName)
        {
            string fullPath = Path.Combine(_configDirectory, fileName);
            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException("Required config file not found: " + fullPath, fullPath);
            }

            string raw = File.ReadAllText(fullPath, Encoding.UTF8);
            return JsonValue.Parse(raw).AsObject();
        }

        private static void EnsureSupportedVersion(string fileName, int schemaVersion)
        {
            if (schemaVersion > SupportedConfigSchemaVersion || schemaVersion < 1)
            {
                throw new InvalidDataException(
                    "Unsupported schemaVersion " + schemaVersion + " in " + fileName +
                    " (supported: 1.." + SupportedConfigSchemaVersion + ").");
            }
        }
    }
}
