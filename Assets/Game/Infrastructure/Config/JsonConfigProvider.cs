using System;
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
                BaseMonthlyNinjaSalary = root.GetRequiredLong("baseMonthlyNinjaSalary")
            };

            config.Validate();
            return config;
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
