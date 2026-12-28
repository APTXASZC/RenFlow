using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Nindoryu.Application.Ports;
using Nindoryu.Domain.Battle;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.Events;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.World;
using Nindoryu.Infrastructure.Serialization;

namespace Nindoryu.Infrastructure.Config
{
    /// <summary>
    /// 基于文件系统的 JSON 静态配置加载器，带 Schema 版本校验与字段合法性检查。
    /// </summary>
    public class JsonConfigProvider : IConfigProvider
    {
        public const int SupportedConfigSchemaVersion = 1;

        private readonly string _configDirectory;
        protected string ConfigDirectory => _configDirectory;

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
            return LoadWorldGenerationConfigFromFile("world_defaults.json");
        }

        public WorldGenerationConfig LoadMacroWorldGenerationConfig()
        {
            return LoadWorldGenerationConfigFromFile("world_macro.json");
        }

        private WorldGenerationConfig LoadWorldGenerationConfigFromFile(string fileName)
        {
            JsonObject root = ReadJsonObject(fileName);
            int schemaVersion = root.GetRequiredInt("schemaVersion");
            EnsureSupportedVersion(fileName, schemaVersion);

            int villageCount = root.GetRequiredInt("villageCount");
            int countryCount = ReadOptionalInt(root, "countryCount", Math.Min(2, villageCount));
            List<string> countryNamePool = root.TryGetValue("countryNamePool", out JsonValue cnVal) && !cnVal.IsNull
                ? root.GetRequiredStringList("countryNamePool")
                : new List<string> { "岚之国", "岩之国", "潮之国", "雷之国", "炎之国" };

            WorldGenerationConfig config = new WorldGenerationConfig
            {
                SchemaVersion = schemaVersion,
                DefaultWorldName = root.GetRequiredString("defaultWorldName"),
                CountryCount = countryCount,
                RegionCount = root.GetRequiredInt("regionCount"),
                VillageCount = villageCount,
                ClansPerVillage = root.GetRequiredInt("clansPerVillage"),
                InitialMembersPerClan = root.GetRequiredInt("initialMembersPerClan"),
                InitialHistoryYears = root.GetRequiredInt("initialHistoryYears"),
                CountryNamePool = countryNamePool,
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
                PowerRatingThresholds = ReadRequiredIntList(root, "powerRatingThresholds"),
                MaxSkillLevel = root.GetRequiredInt("maxSkillLevel"),
                SkillProficiencyPerLevel = root.GetRequiredInt("skillProficiencyPerLevel"),
                SkillLevelBonusPerLevel = root.GetRequiredDouble("skillLevelBonusPerLevel"),
                ElementTerrainSynergyBonus = root.GetRequiredDouble("elementTerrainSynergyBonus"),
                WetThunderParalyzeBonus = root.GetRequiredDouble("wetThunderParalyzeBonus"),
                StealthEvasionBonus = root.GetRequiredDouble("stealthEvasionBonus"),
                StealthAttackDamageBonus = root.GetRequiredDouble("stealthAttackDamageBonus"),
                ParalyzeSkipTurnChance = root.GetRequiredDouble("paralyzeSkipTurnChance"),
                AttackUpPercent = root.GetRequiredDouble("attackUpPercent"),
                DefenseUpPercent = root.GetRequiredDouble("defenseUpPercent"),
                SpeedDownPercent = root.GetRequiredDouble("speedDownPercent"),
                CtActionThreshold = root.GetRequiredInt("ctActionThreshold"),
                MaxBattleRounds = root.GetRequiredInt("maxBattleRounds"),
                HighGroundDamageBonusPerLevel = root.GetRequiredDouble("highGroundDamageBonusPerLevel"),
                HighGroundMaxBonus = root.GetRequiredDouble("highGroundMaxBonus"),
                LowGroundDamagePenaltyPerLevel = root.GetRequiredDouble("lowGroundDamagePenaltyPerLevel"),
                LowGroundMaxPenalty = root.GetRequiredDouble("lowGroundMaxPenalty"),
                KnockbackCollisionDamage = root.GetRequiredInt("knockbackCollisionDamage"),
                BurningTileDamage = root.GetRequiredInt("burningTileDamage"),
                MaxClimbHeight = root.GetRequiredInt("maxClimbHeight"),
                AiKillBonus = root.GetRequiredDouble("aiKillBonus"),
                AiHealWeight = root.GetRequiredDouble("aiHealWeight"),
                AiWoundedHpThreshold = root.GetRequiredDouble("aiWoundedHpThreshold"),
                AiTerrainCoverWeight = root.GetRequiredDouble("aiTerrainCoverWeight"),
                AiElevationWeight = root.GetRequiredDouble("aiElevationWeight"),
                AiBurningTilePenalty = root.GetRequiredDouble("aiBurningTilePenalty"),
                AiChakraCostPenalty = root.GetRequiredDouble("aiChakraCostPenalty"),
                TrainingPointsPerAttribute = root.GetRequiredInt("trainingPointsPerAttribute"),
                BaseDailyTrainingGain = root.GetRequiredDouble("baseDailyTrainingGain"),
                MaxTrainingQueueLength = root.GetRequiredInt("maxTrainingQueueLength"),
                MentorMaxBonus = root.GetRequiredDouble("mentorMaxBonus"),
                FacilityBonusPerLevel = root.GetRequiredDouble("facilityBonusPerLevel"),
                FatigueMax = root.GetRequiredInt("fatigueMax"),
                FatigueWarningThreshold = root.GetRequiredInt("fatigueWarningThreshold"),
                FatigueDailyRestRecovery = root.GetRequiredInt("fatigueDailyRestRecovery"),
                TrainingBaseFatigueCost = root.GetRequiredInt("trainingBaseFatigueCost"),
                InjuryBaseRiskAtMaxFatigue = root.GetRequiredDouble("injuryBaseRiskAtMaxFatigue"),
                InjuryDailyHealRate = root.GetRequiredInt("injuryDailyHealRate"),
                InjuryDisableThreshold = root.GetRequiredInt("injuryDisableThreshold"),
                MaxFatigueTrainingPenalty = root.GetRequiredDouble("maxFatigueTrainingPenalty"),
                LifeStageLearningMultipliers = ReadRequiredDoubleList(root, "lifeStageLearningMultipliers"),
                MissionBoardTargetPerVillage = root.GetRequiredInt("missionBoardTargetPerVillage"),
                ClanMissionRewardShare = root.GetRequiredDouble("clanMissionRewardShare"),
                MinMarriageAge = root.GetRequiredInt("minMarriageAge"),
                MaxFertileAge = root.GetRequiredInt("maxFertileAge"),
                MaxChildrenPerCouple = root.GetRequiredInt("maxChildrenPerCouple"),
                ChildbirthCooldownDays = root.GetRequiredInt("childbirthCooldownDays"),
                AnnualChildbirthChance = root.GetRequiredDouble("annualChildbirthChance"),
                TalentInheritanceVariance = root.GetRequiredInt("talentInheritanceVariance"),
                TalentMutationChance = root.GetRequiredDouble("talentMutationChance"),
                SameBloodlinePurityBonus = root.GetRequiredInt("sameBloodlinePurityBonus"),
                MortalityStartAge = root.GetRequiredInt("mortalityStartAge"),
                MortalityBaseAnnualRate = root.GetRequiredDouble("mortalityBaseAnnualRate"),
                MortalityRatePerYearAfterStart = root.GetRequiredDouble("mortalityRatePerYearAfterStart"),
                MaxLifespanAge = root.GetRequiredInt("maxLifespanAge"),
                MaxClanElders = root.GetRequiredInt("maxClanElders"),
                ElderMinAge = root.GetRequiredInt("elderMinAge"),
                CoupLoyaltyThreshold = root.GetRequiredInt("coupLoyaltyThreshold"),
                CoupStabilityThreshold = root.GetRequiredInt("coupStabilityThreshold"),
                AllowanceLoyaltyPer100Wealth = root.GetRequiredInt("allowanceLoyaltyPer100Wealth"),
                ElderVoteWeight = root.GetRequiredInt("elderVoteWeight"),
                MinTaxRatePermille = root.GetRequiredInt("minTaxRatePermille"),
                MaxTaxRatePermille = root.GetRequiredInt("maxTaxRatePermille"),
                DefaultTaxRatePermille = root.GetRequiredInt("defaultTaxRatePermille"),
                HighTaxSecurityPenaltyThreshold = root.GetRequiredInt("highTaxSecurityPenaltyThreshold"),
                BaseDepartmentUpkeepPerLevel = root.GetRequiredLong("baseDepartmentUpkeepPerLevel"),
                DepartmentUpgradeBaseCost = root.GetRequiredLong("departmentUpgradeBaseCost"),
                MaxDepartmentLevel = root.GetRequiredInt("maxDepartmentLevel"),
                BaseTradeIncomePerLevel = root.GetRequiredLong("baseTradeIncomePerLevel"),
                AllianceRelationThreshold = root.GetRequiredInt("allianceRelationThreshold"),
                WarDeclareRelationCap = root.GetRequiredInt("warDeclareRelationCap"),
                TruceDurationDays = root.GetRequiredInt("truceDurationDays"),
                WarExhaustionAutoPeaceThreshold = root.GetRequiredInt("warExhaustionAutoPeaceThreshold"),
                WarScoreAnnexThreshold = root.GetRequiredInt("warScoreAnnexThreshold"),
                WarMonthlyTreasuryCost = root.GetRequiredLong("warMonthlyTreasuryCost"),
                DefectionLoyaltyThreshold = ReadOptionalInt(root, "defectionLoyaltyThreshold", 20),
                BaseRogueBounty = root.TryGetValue("baseRogueBounty", out JsonValue baseBountyVal) && !baseBountyVal.IsNull ? baseBountyVal.AsLong() : 400L,
                SecretRealmExploreFatigueCost = ReadOptionalInt(root, "secretRealmExploreFatigueCost", 22),
                RogueRaidNotorietyThreshold = ReadOptionalInt(root, "rogueRaidNotorietyThreshold", 40)
            };

            config.Validate();
            return config;
        }

        public BloodlineCatalog LoadBloodlineCatalog()
        {
            JsonObject root = ReadJsonObject("bloodlines.json");
            int schemaVersion = root.GetRequiredInt("schemaVersion");
            EnsureSupportedVersion("bloodlines.json", schemaVersion);

            List<JsonValue> nodes = root.GetRequiredArray("bloodlines");
            List<BloodlineConfig> list = new List<BloodlineConfig>(nodes.Count);
            for (int i = 0; i < nodes.Count; i++)
            {
                JsonObject obj = nodes[i].AsObject();
                list.Add(new BloodlineConfig
                {
                    BloodlineId = obj.GetRequiredString("bloodlineId"),
                    Name = obj.GetRequiredString("name"),
                    Description = obj.GetOptionalString("description", string.Empty),
                    Tier = ParseEnum<BloodlineTier>(obj.GetRequiredString("tier")),
                    InheritChance = obj.GetRequiredDouble("inheritChance"),
                    ManifestChance = obj.GetRequiredDouble("manifestChance"),
                    AtavismChance = obj.GetRequiredDouble("atavismChance"),
                    DecayPerGeneration = obj.GetRequiredInt("decayPerGeneration"),
                    AwakeningMinAge = obj.GetRequiredInt("awakeningMinAge"),
                    AwakeningMinCombatExp = obj.GetRequiredInt("awakeningMinCombatExp"),
                    PrimaryElementBias = ParseEnum<ChakraElement>(obj.GetOptionalString("primaryElementBias", "None")),
                    BodyTalentBonus = ReadOptionalInt(obj, "bodyTalentBonus", 0),
                    ChakraTalentBonus = ReadOptionalInt(obj, "chakraTalentBonus", 0),
                    NinjutsuTalentBonus = ReadOptionalInt(obj, "ninjutsuTalentBonus", 0),
                    TaijutsuTalentBonus = ReadOptionalInt(obj, "taijutsuTalentBonus", 0),
                    GenjutsuTalentBonus = ReadOptionalInt(obj, "genjutsuTalentBonus", 0),
                    CombatTalentBonus = ReadOptionalInt(obj, "combatTalentBonus", 0),
                    TrainingSpeedBonus = ReadOptionalDouble(obj, "trainingSpeedBonus", 0.0),
                    BonusMaxHp = ReadOptionalInt(obj, "bonusMaxHp", 0),
                    BonusMaxChakra = ReadOptionalInt(obj, "bonusMaxChakra", 0),
                    BonusPhysicalAttack = ReadOptionalInt(obj, "bonusPhysicalAttack", 0),
                    BonusNinjutsuAttack = ReadOptionalInt(obj, "bonusNinjutsuAttack", 0),
                    BonusPhysicalDefense = ReadOptionalInt(obj, "bonusPhysicalDefense", 0),
                    BonusNinjutsuDefense = ReadOptionalInt(obj, "bonusNinjutsuDefense", 0),
                    BonusActionSpeed = ReadOptionalInt(obj, "bonusActionSpeed", 0),
                    BonusAccuracy = ReadOptionalDouble(obj, "bonusAccuracy", 0.0),
                    BonusEvasion = ReadOptionalDouble(obj, "bonusEvasion", 0.0),
                    BonusCritChance = ReadOptionalDouble(obj, "bonusCritChance", 0.0)
                });
            }

            return new BloodlineCatalog(schemaVersion, list);
        }

        public MissionCatalog LoadMissionCatalog()
        {
            JsonObject root = ReadJsonObject("missions.json");
            int schemaVersion = root.GetRequiredInt("schemaVersion");
            EnsureSupportedVersion("missions.json", schemaVersion);

            List<JsonValue> nodes = root.GetRequiredArray("missions");
            List<MissionTemplateConfig> list = new List<MissionTemplateConfig>(nodes.Count);
            for (int i = 0; i < nodes.Count; i++)
            {
                JsonObject obj = nodes[i].AsObject();
                list.Add(new MissionTemplateConfig
                {
                    TemplateId = obj.GetRequiredString("templateId"),
                    Title = obj.GetRequiredString("title"),
                    Description = obj.GetOptionalString("description", string.Empty),
                    Type = ParseEnum<MissionType>(obj.GetRequiredString("type")),
                    Rank = ParseEnum<MissionRank>(obj.GetRequiredString("rank")),
                    MinSquadSize = obj.GetRequiredInt("minSquadSize"),
                    MaxSquadSize = obj.GetRequiredInt("maxSquadSize"),
                    DurationDays = obj.GetRequiredInt("durationDays"),
                    RequiresBattle = obj.GetRequiredBool("requiresBattle"),
                    EnemyCount = ReadOptionalInt(obj, "enemyCount", 0),
                    EnemyBaseAttribute = ReadOptionalInt(obj, "enemyBaseAttribute", 0),
                    BaseWealthReward = obj.GetRequiredLong("baseWealthReward"),
                    BaseReputationReward = obj.GetRequiredInt("baseReputationReward"),
                    BaseCombatExpReward = obj.GetRequiredInt("baseCombatExpReward"),
                    FatigueCost = obj.GetRequiredInt("fatigueCost"),
                    ExpiryDays = obj.GetRequiredInt("expiryDays")
                });
            }

            return new MissionCatalog(schemaVersion, list);
        }

        public WorldEventCatalog LoadWorldEventCatalog()
        {
            JsonObject root = ReadJsonObject("events.json");
            int schemaVersion = root.GetRequiredInt("schemaVersion");
            EnsureSupportedVersion("events.json", schemaVersion);

            List<JsonValue> eventNodes = root.GetRequiredArray("events");
            List<WorldEventTemplateConfig> list = new List<WorldEventTemplateConfig>(eventNodes.Count);
            for (int i = 0; i < eventNodes.Count; i++)
            {
                JsonObject eObj = eventNodes[i].AsObject();
                List<JsonValue> optNodes = eObj.GetRequiredArray("options");
                List<EventOptionConfig> options = new List<EventOptionConfig>(optNodes.Count);
                for (int o = 0; o < optNodes.Count; o++)
                {
                    JsonObject oObj = optNodes[o].AsObject();
                    options.Add(new EventOptionConfig
                    {
                        OptionId = oObj.GetRequiredString("optionId"),
                        Label = oObj.GetRequiredString("label"),
                        Description = oObj.GetOptionalString("description", string.Empty),
                        ClanWealthDelta = ReadOptionalLong(oObj, "clanWealthDelta", 0L),
                        VillageTreasuryDelta = ReadOptionalLong(oObj, "villageTreasuryDelta", 0L),
                        RegionSecurityDelta = ReadOptionalInt(oObj, "regionSecurityDelta", 0),
                        ClanReputationDelta = ReadOptionalInt(oObj, "clanReputationDelta", 0),
                        CharacterMoraleDelta = ReadOptionalInt(oObj, "characterMoraleDelta", 0),
                        CharacterCombatExpDelta = ReadOptionalInt(oObj, "characterCombatExpDelta", 0),
                        CharacterTrainingProgressDelta = ReadOptionalInt(oObj, "characterTrainingProgressDelta", 0),
                        ClanHealInjuryDelta = ReadOptionalInt(oObj, "clanHealInjuryDelta", 0),
                        ClanReduceFatigueDelta = ReadOptionalInt(oObj, "clanReduceFatigueDelta", 0),
                        FollowUpTemplateId = oObj.GetOptionalString("followUpTemplateId", string.Empty),
                        FollowUpDelayDays = ReadOptionalInt(oObj, "followUpDelayDays", 0),
                        OutcomeLogText = oObj.GetOptionalString("outcomeLogText", string.Empty)
                    });
                }

                list.Add(new WorldEventTemplateConfig
                {
                    TemplateId = eObj.GetRequiredString("templateId"),
                    Title = eObj.GetRequiredString("title"),
                    Description = eObj.GetOptionalString("description", string.Empty),
                    TriggerType = ParseEnum<WorldEventTriggerType>(eObj.GetRequiredString("triggerType")),
                    TriggerThreshold = ReadOptionalInt(eObj, "triggerThreshold", 0),
                    Options = options
                });
            }

            return new WorldEventCatalog(schemaVersion, list);
        }

        private static long ReadOptionalLong(JsonObject obj, string key, long fallback)
        {
            if (obj.TryGetValue(key, out JsonValue val) && !val.IsNull) return val.AsLong();
            return fallback;
        }

        public TerrainCatalog LoadTerrainCatalog()
        {
            JsonObject root = ReadJsonObject("terrains.json");
            int schemaVersion = root.GetRequiredInt("schemaVersion");
            EnsureSupportedVersion("terrains.json", schemaVersion);

            List<JsonValue> nodes = root.GetRequiredArray("terrains");
            List<TerrainConfig> list = new List<TerrainConfig>(nodes.Count);
            for (int i = 0; i < nodes.Count; i++)
            {
                JsonObject obj = nodes[i].AsObject();
                list.Add(new TerrainConfig
                {
                    Terrain = ParseEnum<TerrainType>(obj.GetRequiredString("terrain")),
                    DisplayName = obj.GetRequiredString("displayName"),
                    IsWalkable = obj.GetRequiredBool("isWalkable"),
                    MoveCost = obj.GetRequiredInt("moveCost"),
                    DefaultElevation = obj.GetRequiredInt("defaultElevation"),
                    BlocksLineOfSight = obj.GetRequiredBool("blocksLineOfSight"),
                    DefenseBonus = obj.GetRequiredInt("defenseBonus"),
                    EvasionBonus = obj.GetRequiredDouble("evasionBonus"),
                    CanIgnite = obj.GetRequiredBool("canIgnite")
                });
            }

            return new TerrainCatalog(schemaVersion, list);
        }

        public SkillCatalog LoadSkillCatalog()
        {
            JsonObject root = ReadJsonObject("skills_base.json");
            int schemaVersion = root.GetRequiredInt("schemaVersion");
            EnsureSupportedVersion("skills_base.json", schemaVersion);

            List<JsonValue> skillNodes = root.GetRequiredArray("skills");
            List<SkillConfig> skills = new List<SkillConfig>(skillNodes.Count);
            for (int i = 0; i < skillNodes.Count; i++)
            {
                JsonObject sObj = skillNodes[i].AsObject();
                List<JsonValue> effectNodes = sObj.GetRequiredArray("effects");
                List<SkillEffectConfig> effects = new List<SkillEffectConfig>(effectNodes.Count);
                for (int e = 0; e < effectNodes.Count; e++)
                {
                    JsonObject eObj = effectNodes[e].AsObject();
                    effects.Add(new SkillEffectConfig
                    {
                        Kind = ParseEnum<SkillEffectKind>(eObj.GetRequiredString("kind")),
                        DamageCategory = ReadOptionalEnum(eObj, "damageCategory", DamageCategory.Ninjutsu),
                        PowerMultiplier = ReadOptionalDouble(eObj, "powerMultiplier", 0.0),
                        StatusType = ReadOptionalEnum(eObj, "statusType", StatusEffectType.None),
                        TriggerChance = ReadOptionalDouble(eObj, "triggerChance", 1.0),
                        DurationTurns = ReadOptionalInt(eObj, "durationTurns", 0),
                        Magnitude = ReadOptionalInt(eObj, "magnitude", 0),
                        TargetTerrain = ReadOptionalEnum(eObj, "targetTerrain", TerrainType.Plain),
                        SummonId = eObj.GetOptionalString("summonId", string.Empty)
                    });
                }

                skills.Add(new SkillConfig
                {
                    SkillId = sObj.GetRequiredString("skillId"),
                    Name = sObj.GetRequiredString("name"),
                    Description = sObj.GetOptionalString("description", string.Empty),
                    SkillType = ParseEnum<SkillType>(sObj.GetRequiredString("skillType")),
                    Element = ParseEnum<ChakraElement>(sObj.GetRequiredString("element")),
                    Rank = ParseEnum<SkillRank>(sObj.GetRequiredString("rank")),
                    ChakraCost = sObj.GetRequiredInt("chakraCost"),
                    Cooldown = sObj.GetRequiredInt("cooldown"),
                    MinRange = sObj.GetRequiredInt("minRange"),
                    MaxRange = sObj.GetRequiredInt("maxRange"),
                    AreaShape = ParseEnum<AreaShape>(sObj.GetRequiredString("areaShape")),
                    AreaRadius = ReadOptionalInt(sObj, "areaRadius", 0),
                    TargetRule = ParseEnum<SkillTargetRule>(sObj.GetRequiredString("targetRule")),
                    CanUseAfterMove = ReadOptionalBool(sObj, "canUseAfterMove", true),
                    EndsTurn = ReadOptionalBool(sObj, "endsTurn", true),
                    RequiredBody = ReadOptionalInt(sObj, "requiredBody", 0),
                    RequiredMind = ReadOptionalInt(sObj, "requiredMind", 0),
                    RequiredChakraControl = ReadOptionalInt(sObj, "requiredChakraControl", 0),
                    RequiredBloodlineId = sObj.GetOptionalString("requiredBloodlineId", string.Empty),
                    RequiresSummonContract = ReadOptionalBool(sObj, "requiresSummonContract", false),
                    Effects = effects
                });
            }

            return new SkillCatalog(schemaVersion, skills);
        }

        public SummonCatalog LoadSummonCatalog()
        {
            JsonObject root = ReadJsonObject("summons.json");
            int schemaVersion = root.GetRequiredInt("schemaVersion");
            EnsureSupportedVersion("summons.json", schemaVersion);

            List<JsonValue> nodes = root.GetRequiredArray("summons");
            List<SummonConfig> summons = new List<SummonConfig>(nodes.Count);
            for (int i = 0; i < nodes.Count; i++)
            {
                JsonObject obj = nodes[i].AsObject();
                List<string> skillIds = new List<string>();
                if (obj.TryGetValue("skillIds", out JsonValue skillArrVal) && !skillArrVal.IsNull)
                {
                    foreach (JsonValue sv in skillArrVal.AsArray())
                    {
                        skillIds.Add(sv.AsString());
                    }
                }

                summons.Add(new SummonConfig
                {
                    SummonId = obj.GetRequiredString("summonId"),
                    Name = obj.GetRequiredString("name"),
                    Description = obj.GetOptionalString("description", string.Empty),
                    Element = ParseEnum<ChakraElement>(obj.GetRequiredString("element")),
                    Rank = ParseEnum<SkillRank>(obj.GetRequiredString("rank")),
                    DurationTurns = obj.GetRequiredInt("durationTurns"),
                    Body = obj.GetRequiredInt("body"),
                    Agility = obj.GetRequiredInt("agility"),
                    Mind = obj.GetRequiredInt("mind"),
                    Perception = obj.GetRequiredInt("perception"),
                    ChakraPool = obj.GetRequiredInt("chakraPool"),
                    ChakraControl = obj.GetRequiredInt("chakraControl"),
                    RequiredMind = ReadOptionalInt(obj, "requiredMind", 0),
                    RequiredChakraControl = ReadOptionalInt(obj, "requiredChakraControl", 0),
                    ContractFee = ReadOptionalLong(obj, "contractFee", 0L),
                    SkillIds = skillIds
                });
            }

            return new SummonCatalog(schemaVersion, summons);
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

        private static List<double> ReadRequiredDoubleList(JsonObject root, string key)
        {
            List<JsonValue> array = root.GetRequiredArray(key);
            List<double> list = new List<double>(array.Count);
            for (int i = 0; i < array.Count; i++)
            {
                list.Add(array[i].AsDouble());
            }
            return list;
        }

        private static int ReadOptionalInt(JsonObject obj, string key, int fallback)
        {
            if (obj.TryGetValue(key, out JsonValue val) && !val.IsNull) return val.AsInt();
            return fallback;
        }

        private static double ReadOptionalDouble(JsonObject obj, string key, double fallback)
        {
            if (obj.TryGetValue(key, out JsonValue val) && !val.IsNull) return val.AsDouble();
            return fallback;
        }

        private static bool ReadOptionalBool(JsonObject obj, string key, bool fallback)
        {
            if (obj.TryGetValue(key, out JsonValue val) && !val.IsNull) return val.AsBool();
            return fallback;
        }

        private static TEnum ReadOptionalEnum<TEnum>(JsonObject obj, string key, TEnum fallback) where TEnum : struct
        {
            if (obj.TryGetValue(key, out JsonValue val) && !val.IsNull)
            {
                return ParseEnum<TEnum>(val.AsString());
            }
            return fallback;
        }

        private static TEnum ParseEnum<TEnum>(string raw) where TEnum : struct
        {
            return (TEnum)Enum.Parse(typeof(TEnum), raw, false);
        }

        protected virtual JsonObject ReadJsonObject(string fileName)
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
