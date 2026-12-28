using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using Nindoryu.Application.Ports;
using Nindoryu.Core.Common;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Clans;
using Nindoryu.Domain.Diplomacy;
using Nindoryu.Domain.Events;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.Relationships;
using Nindoryu.Domain.Rogue;
using Nindoryu.Domain.Villages;
using Nindoryu.Domain.World;
using Nindoryu.Infrastructure.Serialization;

namespace Nindoryu.Infrastructure.Persistence
{
    /// <summary>
    /// 分域打包 JSON + 原子替换存档存储实现：
    /// 写入临时目录并原子交换槽位，避免数千零碎小文件 I/O 灾难与中途崩溃损坏旧档。
    /// </summary>
    public sealed class FileSaveStorage : ISaveStorage
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        private readonly string _savesRootDirectory;
        private readonly SaveMigrationPipeline _migrationPipeline;
        private readonly bool _compressPayloads;
        private readonly bool _compactJson;

        public FileSaveStorage(
            string savesRootDirectory,
            SaveMigrationPipeline migrationPipeline = null,
            bool compressPayloads = false,
            bool compactJson = false)
        {
            if (string.IsNullOrWhiteSpace(savesRootDirectory))
            {
                throw new ArgumentException("Saves root directory cannot be empty.", nameof(savesRootDirectory));
            }

            _savesRootDirectory = savesRootDirectory;
            _migrationPipeline = migrationPipeline ?? new SaveMigrationPipeline();
            _compressPayloads = compressPayloads;
            _compactJson = compactJson || compressPayloads;
        }

        public long GetSlotSizeBytes(string slotName)
        {
            ValidateSlotName(slotName);
            string slotDir = Path.Combine(_savesRootDirectory, slotName);
            if (!Directory.Exists(slotDir)) return 0L;

            long total = 0L;
            string[] files = Directory.GetFiles(slotDir, "*", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < files.Length; i++)
            {
                total += new FileInfo(files[i]).Length;
            }
            return total;
        }

        public SaveManifest Save(string slotName, WorldState world, string gameVersion)
        {
            ValidateSlotName(slotName);
            if (world == null) throw new ArgumentNullException(nameof(world));

            Directory.CreateDirectory(_savesRootDirectory);

            string stateHash = world.ComputeDeterministicHash();
            SaveManifest manifest = new SaveManifest
            {
                SchemaVersion = SaveMigrationPipeline.CurrentSchemaVersion,
                GameVersion = gameVersion ?? string.Empty,
                SlotName = slotName,
                WorldName = world.WorldName,
                Seed = world.Seed,
                CurrentDay = world.CurrentDay,
                SavedAtUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                StateHash = stateHash
            };

            SaveDocumentBundle bundle = SerializeWorld(world, manifest);

            string uniqueSuffix = DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture) + "_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            string stagingDir = Path.Combine(_savesRootDirectory, ".staging_" + slotName + "_" + uniqueSuffix);
            string backupDir = Path.Combine(_savesRootDirectory, ".backup_" + slotName + "_" + uniqueSuffix);
            string targetDir = Path.Combine(_savesRootDirectory, slotName);

            Directory.CreateDirectory(stagingDir);
            try
            {
                WriteJsonFile(Path.Combine(stagingDir, "manifest.json"), bundle.Manifest, prettyPrint: true);
                WritePayloadFile(stagingDir, "world", bundle.World);
                WritePayloadFile(stagingDir, "entities", bundle.Entities);
                WritePayloadFile(stagingDir, "player", bundle.Player);
                WritePayloadFile(stagingDir, "history", bundle.History);

                bool movedExistingToBackup = false;
                if (Directory.Exists(targetDir))
                {
                    Directory.Move(targetDir, backupDir);
                    movedExistingToBackup = true;
                }

                try
                {
                    Directory.Move(stagingDir, targetDir);
                }
                catch
                {
                    if (movedExistingToBackup && Directory.Exists(backupDir) && !Directory.Exists(targetDir))
                    {
                        Directory.Move(backupDir, targetDir);
                    }
                    throw;
                }

                if (movedExistingToBackup && Directory.Exists(backupDir))
                {
                    Directory.Delete(backupDir, true);
                }
            }
            finally
            {
                if (Directory.Exists(stagingDir))
                {
                    Directory.Delete(stagingDir, true);
                }
            }

            return manifest;
        }

        public SaveLoadResult Load(string slotName)
        {
            ValidateSlotName(slotName);
            string slotDir = Path.Combine(_savesRootDirectory, slotName);
            if (!Directory.Exists(slotDir))
            {
                throw new DirectoryNotFoundException("Save slot not found: " + slotName);
            }

            SaveDocumentBundle bundle = new SaveDocumentBundle
            {
                Manifest = ReadJsonFile(Path.Combine(slotDir, "manifest.json")),
                World = ReadPayloadFile(slotDir, "world"),
                Entities = ReadPayloadFile(slotDir, "entities"),
                Player = ReadPayloadFile(slotDir, "player"),
                History = ReadPayloadFile(slotDir, "history")
            };

            int migratedFromVersion = _migrationPipeline.MigrateToCurrent(bundle);
            SaveManifest manifest = DeserializeManifest(bundle.Manifest);
            WorldState world = DeserializeWorld(bundle);

            world.RebuildIndex();
            List<string> integrityErrors = world.Index.ValidateIntegrity(world);
            if (integrityErrors.Count > 0)
            {
                throw new InvalidDataException("Save slot '" + slotName + "' failed integrity check: " + string.Join("; ", integrityErrors));
            }

            string computedHash = world.ComputeDeterministicHash();
            if (migratedFromVersion == SaveMigrationPipeline.CurrentSchemaVersion &&
                !string.Equals(computedHash, manifest.StateHash, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    "Save slot '" + slotName + "' hash mismatch! Expected " + manifest.StateHash + ", computed " + computedHash + ".");
            }

            manifest.StateHash = computedHash;
            return new SaveLoadResult(world, manifest, migratedFromVersion);
        }

        public IReadOnlyList<SaveManifest> ListSlots()
        {
            List<SaveManifest> results = new List<SaveManifest>();
            if (!Directory.Exists(_savesRootDirectory))
            {
                return results;
            }

            string[] dirs = Directory.GetDirectories(_savesRootDirectory);
            Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < dirs.Length; i++)
            {
                string dirName = Path.GetFileName(dirs[i]);
                if (string.IsNullOrEmpty(dirName) || dirName.StartsWith(".", StringComparison.Ordinal))
                {
                    continue;
                }

                string manifestPath = Path.Combine(dirs[i], "manifest.json");
                if (!File.Exists(manifestPath))
                {
                    continue;
                }

                results.Add(DeserializeManifest(ReadJsonFile(manifestPath)));
            }

            return results;
        }

        public bool DeleteSlot(string slotName)
        {
            ValidateSlotName(slotName);
            string slotDir = Path.Combine(_savesRootDirectory, slotName);
            if (!Directory.Exists(slotDir))
            {
                return false;
            }

            Directory.Delete(slotDir, true);
            return true;
        }

        private static SaveDocumentBundle SerializeWorld(WorldState world, SaveManifest manifest)
        {
            JsonObject manifestObj = new JsonObject()
                .Set("schemaVersion", manifest.SchemaVersion)
                .Set("gameVersion", manifest.GameVersion)
                .Set("slotName", manifest.SlotName)
                .Set("worldName", manifest.WorldName)
                .Set("seed", manifest.Seed)
                .Set("currentDay", manifest.CurrentDay)
                .Set("savedAtUtc", manifest.SavedAtUtc)
                .Set("stateHash", manifest.StateHash);

            // RNG 状态以无损十进制字符串存储 ulong，避免 JSON 双精度浮点截断
            RngStateSnapshot rng = world.Rng.CaptureState();
            JsonObject rngObj = new JsonObject()
                .Set("s0", rng.S0.ToString(CultureInfo.InvariantCulture))
                .Set("s1", rng.S1.ToString(CultureInfo.InvariantCulture))
                .Set("s2", rng.S2.ToString(CultureInfo.InvariantCulture))
                .Set("s3", rng.S3.ToString(CultureInfo.InvariantCulture));

            JsonObject countersObj = new JsonObject();
            Dictionary<EntityKind, long> counters = world.IdGenerator.ExportCounters();
            List<EntityKind> sortedKinds = new List<EntityKind>(counters.Keys);
            sortedKinds.Sort();
            for (int i = 0; i < sortedKinds.Count; i++)
            {
                countersObj.Set(sortedKinds[i].ToString(), counters[sortedKinds[i]]);
            }

            JsonObject worldObj = new JsonObject()
                .Set("formatRevision", SaveMigrationPipeline.CurrentSchemaVersion)
                .Set("worldId", world.WorldId.ToString())
                .Set("worldName", world.WorldName)
                .Set("seed", world.Seed)
                .Set("currentDay", world.CurrentDay)
                .Set("idCounters", countersObj)
                .Set("rngState", rngObj);

            // Entities 按 EntityId 排序输出，确保存档 JSON 文本完全确定性
            List<JsonValue> countryArr = new List<JsonValue>();
            foreach (EntityId id in WorldState.SortedKeys(world.Countries))
            {
                CountryRecord co = world.Countries[id];
                countryArr.Add(new JsonValue(new JsonObject()
                    .Set("id", co.Id.ToString())
                    .Set("name", co.Name)
                    .Set("capitalRegionId", co.CapitalRegionId.ToString())
                    .Set("primaryVillageId", co.PrimaryVillageId.ToString())
                    .Set("treasury", co.Treasury)
                    .Set("prosperity", co.Prosperity)
                    .Set("militaryPower", co.MilitaryPower)));
            }

            List<JsonValue> regionArr = new List<JsonValue>();
            foreach (EntityId id in WorldState.SortedKeys(world.Regions))
            {
                RegionRecord r = world.Regions[id];
                regionArr.Add(new JsonValue(new JsonObject()
                    .Set("id", r.Id.ToString())
                    .Set("name", r.Name)
                    .Set("terrain", r.Terrain.ToString())
                    .Set("civilianPopulation", r.CivilianPopulation)
                    .Set("security", r.Security)
                    .Set("ownerVillageId", r.OwnerVillageId.ToString())
                    .Set("countryId", r.CountryId.ToString())
                    .Set("mapX", r.MapX)
                    .Set("mapY", r.MapY)
                    .Set("climate", r.Climate.ToString())
                    .Set("primaryResource", r.PrimaryResource.ToString())
                    .Set("resourceRichness", r.ResourceRichness)
                    .Set("strategicValue", r.StrategicValue)
                    .Set("trafficQuality", r.TrafficQuality)));
            }

            List<string> linkKeys = new List<string>(world.RegionLinks.Keys);
            linkKeys.Sort(StringComparer.Ordinal);
            List<JsonValue> regionLinkArr = new List<JsonValue>(linkKeys.Count);
            for (int i = 0; i < linkKeys.Count; i++)
            {
                RegionLinkRecord lk = world.RegionLinks[linkKeys[i]];
                regionLinkArr.Add(new JsonValue(new JsonObject()
                    .Set("pairKey", lk.PairKey)
                    .Set("regionAId", lk.RegionAId.ToString())
                    .Set("regionBId", lk.RegionBId.ToString())
                    .Set("distance", lk.Distance)
                    .Set("roadTier", lk.RoadTier.ToString())
                    .Set("isSeaRoute", lk.IsSeaRoute)));
            }

            List<JsonValue> villageArr = new List<JsonValue>();
            foreach (EntityId id in WorldState.SortedKeys(world.Villages))
            {
                VillageRecord v = world.Villages[id];
                v.EnsureDepartments();
                List<JsonValue> deptArr = new List<JsonValue>(v.Departments.Count);
                for (int d = 0; d < v.Departments.Count; d++)
                {
                    VillageDepartmentState dept = v.Departments[d];
                    deptArr.Add(new JsonValue(new JsonObject()
                        .Set("departmentType", dept.DepartmentType.ToString())
                        .Set("headCharacterId", dept.HeadCharacterId.ToString())
                        .Set("level", dept.Level)
                        .Set("efficiencyPercent", dept.EfficiencyPercent)
                        .Set("progress", dept.Progress)));
                }

                List<VillageLedgerEntry> ledger = v.MonthlyLedger ?? new List<VillageLedgerEntry>();
                List<JsonValue> ledgerArr = new List<JsonValue>(ledger.Count);
                for (int l = 0; l < ledger.Count; l++)
                {
                    VillageLedgerEntry entry = ledger[l];
                    ledgerArr.Add(new JsonValue(new JsonObject()
                        .Set("recordedDay", entry.RecordedDay)
                        .Set("year", entry.Year)
                        .Set("month", entry.Month)
                        .Set("taxIncome", entry.TaxIncome)
                        .Set("tradeIncome", entry.TradeIncome)
                        .Set("salaryExpense", entry.SalaryExpense)
                        .Set("departmentUpkeepExpense", entry.DepartmentUpkeepExpense)
                        .Set("netBalance", entry.NetBalance)
                        .Set("endingTreasury", entry.EndingTreasury)
                        .Set("unpaidSalariesCount", entry.UnpaidSalariesCount)));
                }

                VillagePopulationPool pool = v.PopulationPool ?? new VillagePopulationPool();
                JsonObject poolObj = new JsonObject()
                    .Set("academyStudents", pool.AcademyStudents)
                    .Set("reserveGenin", pool.ReserveGenin)
                    .Set("reserveChunin", pool.ReserveChunin)
                    .Set("reserveJonin", pool.ReserveJonin)
                    .Set("averageReadiness", pool.AverageReadiness);

                villageArr.Add(new JsonValue(new JsonObject()
                    .Set("id", v.Id.ToString())
                    .Set("name", v.Name)
                    .Set("countryId", v.CountryId.ToString())
                    .Set("regionId", v.RegionId.ToString())
                    .Set("leaderCharacterId", v.LeaderCharacterId.ToString())
                    .Set("treasury", v.Treasury)
                    .Set("security", v.Security)
                    .Set("taxRatePermille", v.TaxRatePermille)
                    .Set("researchPoints", v.ResearchPoints)
                    .Set("intelligencePoints", v.IntelligencePoints)
                    .Set("departments", deptArr)
                    .Set("monthlyLedger", ledgerArr)
                    .Set("populationPool", poolObj)));
            }

            List<JsonValue> clanArr = new List<JsonValue>();
            foreach (EntityId id in WorldState.SortedKeys(world.Clans))
            {
                ClanRecord c = world.Clans[id];
                clanArr.Add(new JsonValue(new JsonObject()
                    .Set("id", c.Id.ToString())
                    .Set("name", c.Name)
                    .Set("villageId", c.VillageId.ToString())
                    .Set("leaderCharacterId", c.LeaderCharacterId.ToString())
                    .Set("heirCharacterId", c.HeirCharacterId.ToString())
                    .Set("wealth", c.Wealth)
                    .Set("reputation", c.Reputation)
                    .Set("founderBloodlineId", c.FounderBloodlineId ?? BloodlineCatalog.CommonBloodlineId)
                    .Set("successionLaw", c.SuccessionLaw.ToString())
                    .Set("stability", c.Stability)
                    .Set("lastCouncilDay", c.LastCouncilDay)));
            }

            List<JsonValue> charArr = new List<JsonValue>();
            foreach (EntityId id in WorldState.SortedKeys(world.Characters))
            {
                CharacterRecord ch = world.Characters[id];
                JsonObject attrObj = new JsonObject()
                    .Set("body", ch.Attributes.Body)
                    .Set("agility", ch.Attributes.Agility)
                    .Set("mind", ch.Attributes.Mind)
                    .Set("perception", ch.Attributes.Perception)
                    .Set("chakraPool", ch.Attributes.ChakraPool)
                    .Set("chakraControl", ch.Attributes.ChakraControl);

                JsonObject talentObj = new JsonObject()
                    .Set("bodyPotential", ch.Talents.BodyPotential)
                    .Set("chakraPotential", ch.Talents.ChakraPotential)
                    .Set("ninjutsuPotential", ch.Talents.NinjutsuPotential)
                    .Set("taijutsuPotential", ch.Talents.TaijutsuPotential)
                    .Set("genjutsuPotential", ch.Talents.GenjutsuPotential)
                    .Set("combatPotential", ch.Talents.CombatPotential);

                JsonObject affinityObj = new JsonObject()
                    .Set("primaryElement", ch.ChakraAffinities.PrimaryElement.ToString())
                    .Set("flame", ch.ChakraAffinities.Flame)
                    .Set("gale", ch.ChakraAffinities.Gale)
                    .Set("thunder", ch.ChakraAffinities.Thunder)
                    .Set("earth", ch.ChakraAffinities.Earth)
                    .Set("tide", ch.ChakraAffinities.Tide);

                List<CharacterSkillState> sortedSkills = new List<CharacterSkillState>(ch.LearnedSkills);
                sortedSkills.Sort((a, b) => string.CompareOrdinal(a.SkillId, b.SkillId));
                List<JsonValue> skillsArr = new List<JsonValue>(sortedSkills.Count);
                for (int s = 0; s < sortedSkills.Count; s++)
                {
                    CharacterSkillState sk = sortedSkills[s];
                    skillsArr.Add(new JsonValue(new JsonObject()
                        .Set("skillId", sk.SkillId)
                        .Set("level", sk.Level)
                        .Set("proficiency", sk.Proficiency)));
                }

                JsonObject condObj = new JsonObject()
                    .Set("fatigue", ch.Condition.Fatigue)
                    .Set("injurySeverity", ch.Condition.InjurySeverity)
                    .Set("morale", ch.Condition.Morale);

                JsonObject progObj = new JsonObject()
                    .Set("body", ch.AttributeProgress.Body)
                    .Set("agility", ch.AttributeProgress.Agility)
                    .Set("mind", ch.AttributeProgress.Mind)
                    .Set("perception", ch.AttributeProgress.Perception)
                    .Set("chakraPool", ch.AttributeProgress.ChakraPool)
                    .Set("chakraControl", ch.AttributeProgress.ChakraControl);

                List<JsonValue> queueArr = new List<JsonValue>(ch.TrainingQueue.Count);
                for (int q = 0; q < ch.TrainingQueue.Count; q++)
                {
                    TrainingTask qt = ch.TrainingQueue[q];
                    queueArr.Add(new JsonValue(new JsonObject()
                        .Set("type", qt.Type.ToString())
                        .Set("intensity", qt.Intensity.ToString())
                        .Set("remainingDays", qt.RemainingDays)
                        .Set("mentorId", qt.MentorId.ToString())
                        .Set("targetSkillId", qt.TargetSkillId ?? string.Empty)));
                }

                List<PersonalityTrait> sortedTraits = new List<PersonalityTrait>(ch.Personality.Traits);
                sortedTraits.Sort();
                List<JsonValue> traitArr = new List<JsonValue>(sortedTraits.Count);
                for (int t = 0; t < sortedTraits.Count; t++) traitArr.Add(new JsonValue(sortedTraits[t].ToString()));

                JsonObject personalityObj = new JsonObject()
                    .Set("traits", traitArr)
                    .Set("bravery", ch.Personality.Bravery)
                    .Set("ambition", ch.Personality.Ambition)
                    .Set("loyalty", ch.Personality.Loyalty)
                    .Set("sociability", ch.Personality.Sociability);

                List<JsonValue> bioArr = new List<JsonValue>(ch.Biography.Count);
                for (int b = 0; b < ch.Biography.Count; b++)
                {
                    BiographyEntry be = ch.Biography[b];
                    bioArr.Add(new JsonValue(new JsonObject()
                        .Set("occurredDay", be.OccurredDay)
                        .Set("category", be.Category ?? string.Empty)
                        .Set("summary", be.Summary ?? string.Empty)
                        .Set("relatedEntityId", be.RelatedEntityId.ToString())));
                }

                CharacterBloodlineState bl = ch.Bloodline ?? new CharacterBloodlineState();
                JsonObject bloodlineObj = new JsonObject()
                    .Set("bloodlineId", bl.BloodlineId ?? BloodlineCatalog.CommonBloodlineId)
                    .Set("recessiveBloodlineId", bl.RecessiveBloodlineId ?? string.Empty)
                    .Set("purity", bl.Purity)
                    .Set("isAwakened", bl.IsAwakened)
                    .Set("awakeningPotential", bl.AwakeningPotential);

                charArr.Add(new JsonValue(new JsonObject()
                    .Set("id", ch.Id.ToString())
                    .Set("name", ch.Name)
                    .Set("birthDay", ch.BirthDay)
                    .Set("isAlive", ch.IsAlive)
                    .Set("simulationTier", ch.SimulationTier.ToString())
                    .Set("socialRole", ch.SocialRole.ToString())
                    .Set("ninjaRank", ch.NinjaRank.ToString())
                    .Set("clanId", ch.ClanId.ToString())
                    .Set("villageId", ch.VillageId.ToString())
                    .Set("regionId", ch.RegionId.ToString())
                    .Set("organizationId", ch.OrganizationId.ToString())
                    .Set("isRogue", ch.IsRogue)
                    .Set("bounty", ch.Bounty)
                    .Set("summonContractId", ch.SummonContractId ?? string.Empty)
                    .Set("fatherId", ch.FatherId.ToString())
                    .Set("motherId", ch.MotherId.ToString())
                    .Set("deathDay", ch.DeathDay)
                    .Set("causeOfDeath", ch.CauseOfDeath ?? string.Empty)
                    .Set("generation", ch.Generation)
                    .Set("bloodline", bloodlineObj)
                    .Set("clanRole", ch.ClanRole.ToString())
                    .Set("clanFaction", ch.ClanFaction.ToString())
                    .Set("clanLoyalty", ch.ClanLoyalty)
                    .Set("attributes", attrObj)
                    .Set("talents", talentObj)
                    .Set("chakraAffinities", affinityObj)
                    .Set("learnedSkills", skillsArr)
                    .Set("condition", condObj)
                    .Set("attributeProgress", progObj)
                    .Set("trainingQueue", queueArr)
                    .Set("personality", personalityObj)
                    .Set("biography", bioArr)
                    .Set("combatExperience", ch.CombatExperience)
                    .Set("wealth", ch.Wealth)
                    .Set("trainingProgress", ch.TrainingProgress)));
            }

            List<JsonValue> missionArr = new List<JsonValue>();
            foreach (EntityId id in WorldState.SortedKeys(world.Missions))
            {
                MissionRecord m = world.Missions[id];
                List<EntityId> sortedSquad = new List<EntityId>(m.AssignedCharacterIds);
                sortedSquad.Sort();
                List<JsonValue> squadArr = new List<JsonValue>(sortedSquad.Count);
                for (int s = 0; s < sortedSquad.Count; s++)
                {
                    squadArr.Add(new JsonValue(sortedSquad[s].ToString()));
                }

                missionArr.Add(new JsonValue(new JsonObject()
                    .Set("id", m.Id.ToString())
                    .Set("templateId", m.TemplateId)
                    .Set("title", m.Title)
                    .Set("type", m.Type.ToString())
                    .Set("rank", m.Rank.ToString())
                    .Set("status", m.Status.ToString())
                    .Set("resolutionMode", m.ResolutionMode.ToString())
                    .Set("issuerVillageId", m.IssuerVillageId.ToString())
                    .Set("targetRegionId", m.TargetRegionId.ToString())
                    .Set("assignedClanId", m.AssignedClanId.ToString())
                    .Set("assignedCharacterIds", squadArr)
                    .Set("postedDay", m.PostedDay)
                    .Set("expiryDay", m.ExpiryDay)
                    .Set("startDay", m.StartDay)
                    .Set("remainingDays", m.RemainingDays)
                    .Set("requiresBattle", m.RequiresBattle)
                    .Set("enemyCount", m.EnemyCount)
                    .Set("enemyBaseAttribute", m.EnemyBaseAttribute)
                    .Set("wealthReward", m.WealthReward)
                    .Set("reputationReward", m.ReputationReward)
                    .Set("combatExpReward", m.CombatExpReward)
                    .Set("fatigueCost", m.FatigueCost)
                    .Set("battleSeed", m.BattleSeed)
                    .Set("outcomeSummary", m.OutcomeSummary ?? string.Empty)));
            }

            List<string> relKeys = new List<string>(world.Relationships.Keys);
            relKeys.Sort(StringComparer.Ordinal);
            List<JsonValue> relArr = new List<JsonValue>(relKeys.Count);
            for (int i = 0; i < relKeys.Count; i++)
            {
                RelationshipRecord rel = world.Relationships[relKeys[i]];
                relArr.Add(new JsonValue(new JsonObject()
                    .Set("pairKey", rel.PairKey)
                    .Set("characterAId", rel.CharacterAId.ToString())
                    .Set("characterBId", rel.CharacterBId.ToString())
                    .Set("kind", rel.Kind.ToString())
                    .Set("affinity", rel.Affinity)
                    .Set("mentorId", rel.MentorId.ToString())
                    .Set("lastInteractionDay", rel.LastInteractionDay)));
            }

            List<JsonValue> activeEvArr = new List<JsonValue>();
            foreach (EntityId id in WorldState.SortedKeys(world.ActiveEvents))
            {
                ActiveWorldEventRecord ev = world.ActiveEvents[id];
                activeEvArr.Add(new JsonValue(new JsonObject()
                    .Set("id", ev.Id.ToString())
                    .Set("templateId", ev.TemplateId)
                    .Set("title", ev.Title)
                    .Set("triggeredDay", ev.TriggeredDay)
                    .Set("regionId", ev.RegionId.ToString())
                    .Set("villageId", ev.VillageId.ToString())
                    .Set("clanId", ev.ClanId.ToString())
                    .Set("characterId", ev.CharacterId.ToString())
                    .Set("isResolved", ev.IsResolved)
                    .Set("chosenOptionId", ev.ChosenOptionId ?? string.Empty)
                    .Set("resolvedDay", ev.ResolvedDay)));
            }

            List<JsonValue> schedEvArr = new List<JsonValue>(world.ScheduledEvents.Count);
            for (int i = 0; i < world.ScheduledEvents.Count; i++)
            {
                ScheduledWorldEvent sv = world.ScheduledEvents[i];
                schedEvArr.Add(new JsonValue(new JsonObject()
                    .Set("scheduledDay", sv.ScheduledDay)
                    .Set("templateId", sv.TemplateId)
                    .Set("regionId", sv.RegionId.ToString())
                    .Set("villageId", sv.VillageId.ToString())
                    .Set("clanId", sv.ClanId.ToString())
                    .Set("characterId", sv.CharacterId.ToString())));
            }

            List<string> dipKeys = new List<string>(world.Diplomacy.Keys);
            dipKeys.Sort(StringComparer.Ordinal);
            List<JsonValue> dipArr = new List<JsonValue>(dipKeys.Count);
            for (int i = 0; i < dipKeys.Count; i++)
            {
                DiplomaticRelationRecord d = world.Diplomacy[dipKeys[i]];
                dipArr.Add(new JsonValue(new JsonObject()
                    .Set("pairKey", d.PairKey)
                    .Set("villageAId", d.VillageAId.ToString())
                    .Set("villageBId", d.VillageBId.ToString())
                    .Set("stance", d.Stance.ToString())
                    .Set("relationScore", d.RelationScore)
                    .Set("truceUntilDay", d.TruceUntilDay)
                    .Set("lastChangedDay", d.LastChangedDay)));
            }

            List<JsonValue> warArr = new List<JsonValue>();
            foreach (EntityId id in WorldState.SortedKeys(world.Wars))
            {
                WarRecord w = world.Wars[id];
                warArr.Add(new JsonValue(new JsonObject()
                    .Set("id", w.Id.ToString())
                    .Set("attackerVillageId", w.AttackerVillageId.ToString())
                    .Set("defenderVillageId", w.DefenderVillageId.ToString())
                    .Set("startedDay", w.StartedDay)
                    .Set("endedDay", w.EndedDay)
                    .Set("isActive", w.IsActive)
                    .Set("warScore", w.WarScore)
                    .Set("attackerExhaustion", w.AttackerExhaustion)
                    .Set("defenderExhaustion", w.DefenderExhaustion)
                    .Set("regionsCapturedByAttacker", w.RegionsCapturedByAttacker)
                    .Set("regionsCapturedByDefender", w.RegionsCapturedByDefender)
                    .Set("outcomeSummary", w.OutcomeSummary ?? string.Empty)));
            }

            List<JsonValue> orgArr = new List<JsonValue>();
            foreach (EntityId id in WorldState.SortedKeys(world.Organizations))
            {
                RogueOrganizationRecord o = world.Organizations[id];
                orgArr.Add(new JsonValue(new JsonObject()
                    .Set("id", o.Id.ToString())
                    .Set("name", o.Name ?? string.Empty)
                    .Set("kind", o.Kind.ToString())
                    .Set("hideoutRegionId", o.HideoutRegionId.ToString())
                    .Set("leaderCharacterId", o.LeaderCharacterId.ToString())
                    .Set("treasury", o.Treasury)
                    .Set("notoriety", o.Notoriety)
                    .Set("foundedDay", o.FoundedDay)
                    .Set("isActive", o.IsActive)));
            }

            JsonObject entitiesObj = new JsonObject()
                .Set("countries", countryArr)
                .Set("regions", regionArr)
                .Set("regionLinks", regionLinkArr)
                .Set("villages", villageArr)
                .Set("clans", clanArr)
                .Set("characters", charArr)
                .Set("missions", missionArr)
                .Set("relationships", relArr)
                .Set("diplomacy", dipArr)
                .Set("wars", warArr)
                .Set("organizations", orgArr)
                .Set("activeEvents", activeEvArr)
                .Set("scheduledEvents", schedEvArr);

            List<JsonValue> permArr = new List<JsonValue>();
            for (int i = 0; i < world.PlayerProfile.Permissions.Count; i++)
            {
                ManagementPermission p = world.PlayerProfile.Permissions[i];
                permArr.Add(new JsonValue(new JsonObject()
                    .Set("targetEntityId", p.TargetEntityId.ToString())
                    .Set("scope", p.Scope.ToString())
                    .Set("isDelegatedToNpc", p.IsDelegatedToNpc)
                    .Set("delegateCharacterId", p.DelegateCharacterId.ToString())));
            }

            JsonObject playerObj = new JsonObject()
                .Set("controlledCharacterId", world.PlayerProfile.ControlledCharacterId.ToString())
                .Set("currentViewMode", world.PlayerProfile.CurrentViewMode.ToString())
                .Set("selectedEntityId", world.PlayerProfile.SelectedEntityId.ToString())
                .Set("permissions", permArr);

            List<JsonValue> histArr = new List<JsonValue>();
            for (int i = 0; i < world.HistoryLog.Count; i++)
            {
                HistoryRecord h = world.HistoryLog[i];
                histArr.Add(new JsonValue(new JsonObject()
                    .Set("id", h.Id.ToString())
                    .Set("occurredDay", h.OccurredDay)
                    .Set("category", h.Category)
                    .Set("summary", h.Summary)
                    .Set("primaryEntityId", h.PrimaryEntityId.ToString())
                    .Set("secondaryEntityId", h.SecondaryEntityId.ToString())));
            }

            JsonObject historyObj = new JsonObject().Set("records", histArr);

            return new SaveDocumentBundle
            {
                Manifest = manifestObj,
                World = worldObj,
                Entities = entitiesObj,
                Player = playerObj,
                History = historyObj
            };
        }

        private static SaveManifest DeserializeManifest(JsonObject obj)
        {
            return new SaveManifest
            {
                SchemaVersion = obj.GetRequiredInt("schemaVersion"),
                GameVersion = obj.GetRequiredString("gameVersion"),
                SlotName = obj.GetRequiredString("slotName"),
                WorldName = obj.GetRequiredString("worldName"),
                Seed = obj.GetRequiredInt("seed"),
                CurrentDay = obj.GetRequiredLong("currentDay"),
                SavedAtUtc = obj.GetOptionalString("savedAtUtc", string.Empty),
                StateHash = obj.GetRequiredString("stateHash")
            };
        }

        private static WorldState DeserializeWorld(SaveDocumentBundle bundle)
        {
            JsonObject worldObj = bundle.World;
            int seed = worldObj.GetRequiredInt("seed");
            WorldState world = new WorldState(seed)
            {
                WorldId = EntityId.Parse(worldObj.GetRequiredString("worldId")),
                WorldName = worldObj.GetRequiredString("worldName"),
                CurrentDay = worldObj.GetRequiredLong("currentDay")
            };

            JsonObject countersObj = worldObj.GetRequiredObject("idCounters");
            Dictionary<EntityKind, long> counters = new Dictionary<EntityKind, long>();
            for (int i = 0; i < countersObj.Keys.Count; i++)
            {
                string key = countersObj.Keys[i];
                EntityKind kind = (EntityKind)Enum.Parse(typeof(EntityKind), key, false);
                counters[kind] = countersObj[key].AsLong();
            }
            world.IdGenerator.RestoreCounters(counters);

            JsonObject rngObj = worldObj.GetRequiredObject("rngState");
            RngStateSnapshot rngSnap = new RngStateSnapshot(
                ulong.Parse(rngObj.GetRequiredString("s0"), CultureInfo.InvariantCulture),
                ulong.Parse(rngObj.GetRequiredString("s1"), CultureInfo.InvariantCulture),
                ulong.Parse(rngObj.GetRequiredString("s2"), CultureInfo.InvariantCulture),
                ulong.Parse(rngObj.GetRequiredString("s3"), CultureInfo.InvariantCulture));
            world.ReplaceRng(new DeterministicRng(rngSnap));

            JsonObject entitiesObj = bundle.Entities;

            if (entitiesObj.TryGetValue("countries", out JsonValue countriesVal) && !countriesVal.IsNull)
            {
                foreach (JsonValue item in countriesVal.AsArray())
                {
                    JsonObject coObj = item.AsObject();
                    CountryRecord co = new CountryRecord
                    {
                        Id = EntityId.Parse(coObj.GetRequiredString("id")),
                        Name = coObj.GetRequiredString("name"),
                        CapitalRegionId = EntityId.Parse(coObj.GetRequiredString("capitalRegionId")),
                        PrimaryVillageId = EntityId.Parse(coObj.GetRequiredString("primaryVillageId")),
                        Treasury = coObj.GetRequiredLong("treasury"),
                        Prosperity = coObj.GetRequiredInt("prosperity"),
                        MilitaryPower = coObj.GetRequiredInt("militaryPower")
                    };
                    world.Countries[co.Id] = co;
                }
            }

            foreach (JsonValue item in entitiesObj.GetRequiredArray("regions"))
            {
                JsonObject rObj = item.AsObject();
                RegionRecord r = new RegionRecord
                {
                    Id = EntityId.Parse(rObj.GetRequiredString("id")),
                    Name = rObj.GetRequiredString("name"),
                    Terrain = (TerrainType)Enum.Parse(typeof(TerrainType), rObj.GetRequiredString("terrain"), false),
                    CivilianPopulation = rObj.GetRequiredLong("civilianPopulation"),
                    Security = rObj.GetRequiredInt("security"),
                    OwnerVillageId = EntityId.Parse(rObj.GetRequiredString("ownerVillageId")),
                    CountryId = rObj.TryGetValue("countryId", out JsonValue cidVal) && !cidVal.IsNull
                        ? EntityId.Parse(cidVal.AsString())
                        : EntityId.None,
                    MapX = rObj.TryGetValue("mapX", out JsonValue mxVal) && !mxVal.IsNull ? mxVal.AsInt() : 0,
                    MapY = rObj.TryGetValue("mapY", out JsonValue myVal) && !myVal.IsNull ? myVal.AsInt() : 0,
                    Climate = ParseOptionalEnum(rObj, "climate", ClimateType.Temperate),
                    PrimaryResource = ParseOptionalEnum(rObj, "primaryResource", ResourceKind.Grain),
                    ResourceRichness = rObj.TryGetValue("resourceRichness", out JsonValue rrVal) && !rrVal.IsNull ? rrVal.AsInt() : 50,
                    StrategicValue = rObj.TryGetValue("strategicValue", out JsonValue svVal) && !svVal.IsNull ? svVal.AsInt() : 50,
                    TrafficQuality = rObj.TryGetValue("trafficQuality", out JsonValue tqVal) && !tqVal.IsNull ? tqVal.AsInt() : 50
                };
                world.Regions[r.Id] = r;
            }

            if (entitiesObj.TryGetValue("regionLinks", out JsonValue linksVal) && !linksVal.IsNull)
            {
                foreach (JsonValue item in linksVal.AsArray())
                {
                    JsonObject lkObj = item.AsObject();
                    RegionLinkRecord lk = new RegionLinkRecord
                    {
                        PairKey = lkObj.GetRequiredString("pairKey"),
                        RegionAId = EntityId.Parse(lkObj.GetRequiredString("regionAId")),
                        RegionBId = EntityId.Parse(lkObj.GetRequiredString("regionBId")),
                        Distance = lkObj.GetRequiredInt("distance"),
                        RoadTier = ParseOptionalEnum(lkObj, "roadTier", RoadTier.Trail),
                        IsSeaRoute = lkObj.TryGetValue("isSeaRoute", out JsonValue srVal) && !srVal.IsNull && srVal.AsBool()
                    };
                    world.RegionLinks[lk.PairKey] = lk;
                }
            }

            foreach (JsonValue item in entitiesObj.GetRequiredArray("villages"))
            {
                JsonObject vObj = item.AsObject();
                VillageRecord v = new VillageRecord
                {
                    Id = EntityId.Parse(vObj.GetRequiredString("id")),
                    Name = vObj.GetRequiredString("name"),
                    CountryId = vObj.TryGetValue("countryId", out JsonValue vcidVal) && !vcidVal.IsNull
                        ? EntityId.Parse(vcidVal.AsString())
                        : EntityId.None,
                    RegionId = EntityId.Parse(vObj.GetRequiredString("regionId")),
                    LeaderCharacterId = EntityId.Parse(vObj.GetRequiredString("leaderCharacterId")),
                    Treasury = vObj.GetRequiredLong("treasury"),
                    Security = vObj.GetRequiredInt("security"),
                    TaxRatePermille = vObj.TryGetValue("taxRatePermille", out JsonValue trVal) && !trVal.IsNull ? trVal.AsInt() : 100,
                    ResearchPoints = vObj.TryGetValue("researchPoints", out JsonValue rpVal) && !rpVal.IsNull ? rpVal.AsLong() : 0L,
                    IntelligencePoints = vObj.TryGetValue("intelligencePoints", out JsonValue ipVal) && !ipVal.IsNull ? ipVal.AsLong() : 0L
                };

                if (vObj.TryGetValue("departments", out JsonValue deptsVal) && !deptsVal.IsNull)
                {
                    foreach (JsonValue dItem in deptsVal.AsArray())
                    {
                        JsonObject dObj = dItem.AsObject();
                        v.Departments.Add(new VillageDepartmentState
                        {
                            DepartmentType = (VillageDepartmentType)Enum.Parse(typeof(VillageDepartmentType), dObj.GetRequiredString("departmentType"), false),
                            HeadCharacterId = EntityId.Parse(dObj.GetRequiredString("headCharacterId")),
                            Level = dObj.GetRequiredInt("level"),
                            EfficiencyPercent = dObj.GetRequiredInt("efficiencyPercent"),
                            Progress = dObj.GetRequiredLong("progress")
                        });
                    }
                }
                v.EnsureDepartments();

                if (vObj.TryGetValue("monthlyLedger", out JsonValue ledgerVal) && !ledgerVal.IsNull)
                {
                    foreach (JsonValue lItem in ledgerVal.AsArray())
                    {
                        JsonObject lObj = lItem.AsObject();
                        v.MonthlyLedger.Add(new VillageLedgerEntry
                        {
                            RecordedDay = lObj.GetRequiredLong("recordedDay"),
                            Year = lObj.GetRequiredInt("year"),
                            Month = lObj.GetRequiredInt("month"),
                            TaxIncome = lObj.GetRequiredLong("taxIncome"),
                            TradeIncome = lObj.GetRequiredLong("tradeIncome"),
                            SalaryExpense = lObj.GetRequiredLong("salaryExpense"),
                            DepartmentUpkeepExpense = lObj.GetRequiredLong("departmentUpkeepExpense"),
                            NetBalance = lObj.GetRequiredLong("netBalance"),
                            EndingTreasury = lObj.GetRequiredLong("endingTreasury"),
                            UnpaidSalariesCount = lObj.GetRequiredInt("unpaidSalariesCount")
                        });
                    }
                }

                if (vObj.TryGetValue("populationPool", out JsonValue poolVal) && !poolVal.IsNull)
                {
                    JsonObject pObj = poolVal.AsObject();
                    v.PopulationPool = new VillagePopulationPool
                    {
                        AcademyStudents = pObj.GetRequiredInt("academyStudents"),
                        ReserveGenin = pObj.GetRequiredInt("reserveGenin"),
                        ReserveChunin = pObj.GetRequiredInt("reserveChunin"),
                        ReserveJonin = pObj.GetRequiredInt("reserveJonin"),
                        AverageReadiness = pObj.GetRequiredInt("averageReadiness")
                    };
                }

                world.Villages[v.Id] = v;
            }

            foreach (JsonValue item in entitiesObj.GetRequiredArray("clans"))
            {
                JsonObject cObj = item.AsObject();
                ClanRecord c = new ClanRecord
                {
                    Id = EntityId.Parse(cObj.GetRequiredString("id")),
                    Name = cObj.GetRequiredString("name"),
                    VillageId = EntityId.Parse(cObj.GetRequiredString("villageId")),
                    LeaderCharacterId = EntityId.Parse(cObj.GetRequiredString("leaderCharacterId")),
                    HeirCharacterId = EntityId.Parse(cObj.GetRequiredString("heirCharacterId")),
                    Wealth = cObj.GetRequiredLong("wealth"),
                    Reputation = cObj.GetRequiredInt("reputation"),
                    FounderBloodlineId = cObj.GetOptionalString("founderBloodlineId", BloodlineCatalog.CommonBloodlineId),
                    SuccessionLaw = ParseOptionalEnum(cObj, "successionLaw", ClanSuccessionLaw.DesignatedHeir),
                    Stability = cObj.TryGetValue("stability", out JsonValue stabVal) && !stabVal.IsNull ? stabVal.AsInt() : 75,
                    LastCouncilDay = cObj.TryGetValue("lastCouncilDay", out JsonValue lcdVal) && !lcdVal.IsNull ? lcdVal.AsLong() : -1L
                };
                world.Clans[c.Id] = c;
            }

            foreach (JsonValue item in entitiesObj.GetRequiredArray("characters"))
            {
                JsonObject chObj = item.AsObject();
                JsonObject attrObj = chObj.GetRequiredObject("attributes");
                JsonObject talentObj = chObj.GetRequiredObject("talents");
                JsonObject affinityObj = chObj.GetRequiredObject("chakraAffinities");
                List<CharacterSkillState> learnedSkills = new List<CharacterSkillState>();
                foreach (JsonValue skVal in chObj.GetRequiredArray("learnedSkills"))
                {
                    JsonObject skObj = skVal.AsObject();
                    learnedSkills.Add(new CharacterSkillState(
                        skObj.GetRequiredString("skillId"),
                        skObj.GetRequiredInt("level"),
                        skObj.GetRequiredInt("proficiency")));
                }

                JsonObject condObj = chObj.GetRequiredObject("condition");
                JsonObject progObj = chObj.GetRequiredObject("attributeProgress");
                List<TrainingTask> queue = new List<TrainingTask>();
                foreach (JsonValue qVal in chObj.GetRequiredArray("trainingQueue"))
                {
                    JsonObject qObj = qVal.AsObject();
                    queue.Add(new TrainingTask(
                        (TrainingType)Enum.Parse(typeof(TrainingType), qObj.GetRequiredString("type"), false),
                        qObj.GetRequiredInt("remainingDays"),
                        (TrainingIntensity)Enum.Parse(typeof(TrainingIntensity), qObj.GetRequiredString("intensity"), false),
                        EntityId.Parse(qObj.GetRequiredString("mentorId")),
                        qObj.GetOptionalString("targetSkillId", string.Empty)));
                }

                CharacterRecord ch = new CharacterRecord
                {
                    Id = EntityId.Parse(chObj.GetRequiredString("id")),
                    Name = chObj.GetRequiredString("name"),
                    BirthDay = chObj.GetRequiredLong("birthDay"),
                    IsAlive = chObj.GetRequiredBool("isAlive"),
                    SimulationTier = (SimulationTier)Enum.Parse(typeof(SimulationTier), chObj.GetRequiredString("simulationTier"), false),
                    SocialRole = (SocialIdentity)Enum.Parse(typeof(SocialIdentity), chObj.GetRequiredString("socialRole"), false),
                    NinjaRank = (NinjaRank)Enum.Parse(typeof(NinjaRank), chObj.GetRequiredString("ninjaRank"), false),
                    ClanId = EntityId.Parse(chObj.GetRequiredString("clanId")),
                    VillageId = EntityId.Parse(chObj.GetRequiredString("villageId")),
                    RegionId = EntityId.Parse(chObj.GetRequiredString("regionId")),
                    OrganizationId = chObj.TryGetValue("organizationId", out JsonValue orgVal) && !orgVal.IsNull
                        ? EntityId.Parse(orgVal.AsString())
                        : EntityId.None,
                    IsRogue = chObj.TryGetValue("isRogue", out JsonValue isRogueVal) && !isRogueVal.IsNull && isRogueVal.AsBool(),
                    Bounty = chObj.TryGetValue("bounty", out JsonValue bountyVal) && !bountyVal.IsNull
                        ? bountyVal.AsLong()
                        : 0L,
                    SummonContractId = chObj.GetOptionalString("summonContractId", string.Empty),
                    FatherId = chObj.TryGetValue("fatherId", out JsonValue fatherVal) && !fatherVal.IsNull
                        ? EntityId.Parse(fatherVal.AsString())
                        : EntityId.None,
                    MotherId = chObj.TryGetValue("motherId", out JsonValue motherVal) && !motherVal.IsNull
                        ? EntityId.Parse(motherVal.AsString())
                        : EntityId.None,
                    DeathDay = chObj.TryGetValue("deathDay", out JsonValue deathVal) && !deathVal.IsNull
                        ? deathVal.AsLong()
                        : -1L,
                    CauseOfDeath = chObj.GetOptionalString("causeOfDeath", string.Empty),
                    Generation = chObj.TryGetValue("generation", out JsonValue genVal) && !genVal.IsNull
                        ? genVal.AsInt()
                        : 1,
                    Bloodline = ReadBloodline(chObj),
                    ClanRole = ParseOptionalEnum(chObj, "clanRole", ClanRole.Member),
                    ClanFaction = ParseOptionalEnum(chObj, "clanFaction", ClanFactionType.None),
                    ClanLoyalty = chObj.TryGetValue("clanLoyalty", out JsonValue clVal) && !clVal.IsNull ? clVal.AsInt() : 70,
                    Attributes = new CoreAttributes(
                        attrObj.GetRequiredInt("body"),
                        attrObj.GetRequiredInt("agility"),
                        attrObj.GetRequiredInt("mind"),
                        attrObj.GetRequiredInt("perception"),
                        attrObj.GetRequiredInt("chakraPool"),
                        attrObj.GetRequiredInt("chakraControl")),
                    Talents = new CharacterTalents(
                        talentObj.GetRequiredInt("bodyPotential"),
                        talentObj.GetRequiredInt("chakraPotential"),
                        talentObj.GetRequiredInt("ninjutsuPotential"),
                        talentObj.GetRequiredInt("taijutsuPotential"),
                        talentObj.GetRequiredInt("genjutsuPotential"),
                        talentObj.GetRequiredInt("combatPotential")),
                    ChakraAffinities = new ChakraAffinities(
                        (ChakraElement)Enum.Parse(typeof(ChakraElement), affinityObj.GetRequiredString("primaryElement"), false),
                        affinityObj.GetRequiredInt("flame"),
                        affinityObj.GetRequiredInt("gale"),
                        affinityObj.GetRequiredInt("thunder"),
                        affinityObj.GetRequiredInt("earth"),
                        affinityObj.GetRequiredInt("tide")),
                    LearnedSkills = learnedSkills,
                    Condition = new CharacterCondition
                    {
                        Fatigue = condObj.GetRequiredInt("fatigue"),
                        InjurySeverity = condObj.GetRequiredInt("injurySeverity"),
                        Morale = condObj.GetRequiredInt("morale")
                    },
                    AttributeProgress = new AttributeProgress
                    {
                        Body = progObj.GetRequiredInt("body"),
                        Agility = progObj.GetRequiredInt("agility"),
                        Mind = progObj.GetRequiredInt("mind"),
                        Perception = progObj.GetRequiredInt("perception"),
                        ChakraPool = progObj.GetRequiredInt("chakraPool"),
                        ChakraControl = progObj.GetRequiredInt("chakraControl")
                    },
                    TrainingQueue = queue,
                    Personality = ReadPersonality(chObj),
                    Biography = ReadBiography(chObj),
                    CombatExperience = chObj.GetRequiredInt("combatExperience"),
                    Wealth = chObj.GetRequiredLong("wealth"),
                    TrainingProgress = chObj.GetRequiredLong("trainingProgress")
                };
                world.Characters[ch.Id] = ch;
            }

            if (entitiesObj.TryGetValue("missions", out JsonValue missionsVal) && !missionsVal.IsNull)
            {
                foreach (JsonValue item in missionsVal.AsArray())
                {
                    JsonObject mObj = item.AsObject();
                    List<EntityId> squad = new List<EntityId>();
                    foreach (JsonValue sid in mObj.GetRequiredArray("assignedCharacterIds"))
                    {
                        squad.Add(EntityId.Parse(sid.AsString()));
                    }

                    MissionRecord m = new MissionRecord
                    {
                        Id = EntityId.Parse(mObj.GetRequiredString("id")),
                        TemplateId = mObj.GetRequiredString("templateId"),
                        Title = mObj.GetRequiredString("title"),
                        Type = (MissionType)Enum.Parse(typeof(MissionType), mObj.GetRequiredString("type"), false),
                        Rank = (MissionRank)Enum.Parse(typeof(MissionRank), mObj.GetRequiredString("rank"), false),
                        Status = (MissionStatus)Enum.Parse(typeof(MissionStatus), mObj.GetRequiredString("status"), false),
                        ResolutionMode = (MissionResolutionMode)Enum.Parse(typeof(MissionResolutionMode), mObj.GetRequiredString("resolutionMode"), false),
                        IssuerVillageId = EntityId.Parse(mObj.GetRequiredString("issuerVillageId")),
                        TargetRegionId = EntityId.Parse(mObj.GetRequiredString("targetRegionId")),
                        AssignedClanId = EntityId.Parse(mObj.GetRequiredString("assignedClanId")),
                        AssignedCharacterIds = squad,
                        PostedDay = mObj.GetRequiredLong("postedDay"),
                        ExpiryDay = mObj.GetRequiredLong("expiryDay"),
                        StartDay = mObj.GetRequiredLong("startDay"),
                        RemainingDays = mObj.GetRequiredInt("remainingDays"),
                        RequiresBattle = mObj.GetRequiredBool("requiresBattle"),
                        EnemyCount = mObj.GetRequiredInt("enemyCount"),
                        EnemyBaseAttribute = mObj.GetRequiredInt("enemyBaseAttribute"),
                        WealthReward = mObj.GetRequiredLong("wealthReward"),
                        ReputationReward = mObj.GetRequiredInt("reputationReward"),
                        CombatExpReward = mObj.GetRequiredInt("combatExpReward"),
                        FatigueCost = mObj.GetRequiredInt("fatigueCost"),
                        BattleSeed = mObj.GetRequiredInt("battleSeed"),
                        OutcomeSummary = mObj.GetOptionalString("outcomeSummary", string.Empty)
                    };
                    world.Missions[m.Id] = m;
                }
            }

            if (entitiesObj.TryGetValue("relationships", out JsonValue relsVal) && !relsVal.IsNull)
            {
                foreach (JsonValue item in relsVal.AsArray())
                {
                    JsonObject rObj = item.AsObject();
                    RelationshipRecord rel = new RelationshipRecord
                    {
                        PairKey = rObj.GetRequiredString("pairKey"),
                        CharacterAId = EntityId.Parse(rObj.GetRequiredString("characterAId")),
                        CharacterBId = EntityId.Parse(rObj.GetRequiredString("characterBId")),
                        Kind = (RelationshipKind)Enum.Parse(typeof(RelationshipKind), rObj.GetRequiredString("kind"), false),
                        Affinity = rObj.GetRequiredInt("affinity"),
                        MentorId = EntityId.Parse(rObj.GetRequiredString("mentorId")),
                        LastInteractionDay = rObj.GetRequiredLong("lastInteractionDay")
                    };
                    world.Relationships[rel.PairKey] = rel;
                }
            }

            if (entitiesObj.TryGetValue("diplomacy", out JsonValue dipVal) && !dipVal.IsNull)
            {
                foreach (JsonValue item in dipVal.AsArray())
                {
                    JsonObject dObj = item.AsObject();
                    DiplomaticRelationRecord d = new DiplomaticRelationRecord
                    {
                        PairKey = dObj.GetRequiredString("pairKey"),
                        VillageAId = EntityId.Parse(dObj.GetRequiredString("villageAId")),
                        VillageBId = EntityId.Parse(dObj.GetRequiredString("villageBId")),
                        Stance = ParseOptionalEnum(dObj, "stance", DiplomaticStance.Neutral),
                        RelationScore = dObj.GetRequiredInt("relationScore"),
                        TruceUntilDay = dObj.GetRequiredLong("truceUntilDay"),
                        LastChangedDay = dObj.GetRequiredLong("lastChangedDay")
                    };
                    world.Diplomacy[d.PairKey] = d;
                }
            }

            if (entitiesObj.TryGetValue("wars", out JsonValue warsVal) && !warsVal.IsNull)
            {
                foreach (JsonValue item in warsVal.AsArray())
                {
                    JsonObject wObj = item.AsObject();
                    WarRecord w = new WarRecord
                    {
                        Id = EntityId.Parse(wObj.GetRequiredString("id")),
                        AttackerVillageId = EntityId.Parse(wObj.GetRequiredString("attackerVillageId")),
                        DefenderVillageId = EntityId.Parse(wObj.GetRequiredString("defenderVillageId")),
                        StartedDay = wObj.GetRequiredLong("startedDay"),
                        EndedDay = wObj.GetRequiredLong("endedDay"),
                        IsActive = wObj.GetRequiredBool("isActive"),
                        WarScore = wObj.GetRequiredInt("warScore"),
                        AttackerExhaustion = wObj.GetRequiredInt("attackerExhaustion"),
                        DefenderExhaustion = wObj.GetRequiredInt("defenderExhaustion"),
                        RegionsCapturedByAttacker = wObj.GetRequiredInt("regionsCapturedByAttacker"),
                        RegionsCapturedByDefender = wObj.GetRequiredInt("regionsCapturedByDefender"),
                        OutcomeSummary = wObj.GetOptionalString("outcomeSummary", string.Empty)
                    };
                    world.Wars[w.Id] = w;
                }
            }

            if (entitiesObj.TryGetValue("organizations", out JsonValue orgsVal) && !orgsVal.IsNull)
            {
                foreach (JsonValue item in orgsVal.AsArray())
                {
                    JsonObject oObj = item.AsObject();
                    RogueOrganizationRecord o = new RogueOrganizationRecord
                    {
                        Id = EntityId.Parse(oObj.GetRequiredString("id")),
                        Name = oObj.GetOptionalString("name", string.Empty),
                        Kind = ParseOptionalEnum(oObj, "kind", OrganizationKind.RogueSyndicate),
                        HideoutRegionId = EntityId.Parse(oObj.GetRequiredString("hideoutRegionId")),
                        LeaderCharacterId = EntityId.Parse(oObj.GetRequiredString("leaderCharacterId")),
                        Treasury = oObj.GetRequiredLong("treasury"),
                        Notoriety = oObj.GetRequiredInt("notoriety"),
                        FoundedDay = oObj.GetRequiredLong("foundedDay"),
                        IsActive = !oObj.TryGetValue("isActive", out JsonValue activeVal) || activeVal.IsNull || activeVal.AsBool()
                    };
                    world.Organizations[o.Id] = o;
                }
            }

            if (entitiesObj.TryGetValue("activeEvents", out JsonValue activeEvVal) && !activeEvVal.IsNull)
            {
                foreach (JsonValue item in activeEvVal.AsArray())
                {
                    JsonObject eObj = item.AsObject();
                    ActiveWorldEventRecord ev = new ActiveWorldEventRecord
                    {
                        Id = EntityId.Parse(eObj.GetRequiredString("id")),
                        TemplateId = eObj.GetRequiredString("templateId"),
                        Title = eObj.GetRequiredString("title"),
                        TriggeredDay = eObj.GetRequiredLong("triggeredDay"),
                        RegionId = EntityId.Parse(eObj.GetRequiredString("regionId")),
                        VillageId = EntityId.Parse(eObj.GetRequiredString("villageId")),
                        ClanId = EntityId.Parse(eObj.GetRequiredString("clanId")),
                        CharacterId = EntityId.Parse(eObj.GetRequiredString("characterId")),
                        IsResolved = eObj.GetRequiredBool("isResolved"),
                        ChosenOptionId = eObj.GetOptionalString("chosenOptionId", string.Empty),
                        ResolvedDay = eObj.GetRequiredLong("resolvedDay")
                    };
                    world.ActiveEvents[ev.Id] = ev;
                }
            }

            if (entitiesObj.TryGetValue("scheduledEvents", out JsonValue schedEvVal) && !schedEvVal.IsNull)
            {
                foreach (JsonValue item in schedEvVal.AsArray())
                {
                    JsonObject sObj = item.AsObject();
                    world.ScheduledEvents.Add(new ScheduledWorldEvent
                    {
                        ScheduledDay = sObj.GetRequiredLong("scheduledDay"),
                        TemplateId = sObj.GetRequiredString("templateId"),
                        RegionId = EntityId.Parse(sObj.GetRequiredString("regionId")),
                        VillageId = EntityId.Parse(sObj.GetRequiredString("villageId")),
                        ClanId = EntityId.Parse(sObj.GetRequiredString("clanId")),
                        CharacterId = EntityId.Parse(sObj.GetRequiredString("characterId"))
                    });
                }
            }

            JsonObject playerObj = bundle.Player;
            PlayerProfile profile = new PlayerProfile
            {
                ControlledCharacterId = EntityId.Parse(playerObj.GetRequiredString("controlledCharacterId")),
                CurrentViewMode = (PlayerViewMode)Enum.Parse(typeof(PlayerViewMode), playerObj.GetRequiredString("currentViewMode"), false),
                SelectedEntityId = EntityId.Parse(playerObj.GetRequiredString("selectedEntityId"))
            };
            foreach (JsonValue item in playerObj.GetRequiredArray("permissions"))
            {
                JsonObject pObj = item.AsObject();
                profile.Permissions.Add(new ManagementPermission
                {
                    TargetEntityId = EntityId.Parse(pObj.GetRequiredString("targetEntityId")),
                    Scope = (PermissionScope)Enum.Parse(typeof(PermissionScope), pObj.GetRequiredString("scope"), false),
                    IsDelegatedToNpc = pObj.GetRequiredBool("isDelegatedToNpc"),
                    DelegateCharacterId = EntityId.Parse(pObj.GetRequiredString("delegateCharacterId"))
                });
            }
            world.PlayerProfile = profile;

            foreach (JsonValue item in bundle.History.GetRequiredArray("records"))
            {
                JsonObject hObj = item.AsObject();
                world.HistoryLog.Add(new HistoryRecord
                {
                    Id = EntityId.Parse(hObj.GetRequiredString("id")),
                    OccurredDay = hObj.GetRequiredLong("occurredDay"),
                    Category = hObj.GetRequiredString("category"),
                    Summary = hObj.GetRequiredString("summary"),
                    PrimaryEntityId = EntityId.Parse(hObj.GetRequiredString("primaryEntityId")),
                    SecondaryEntityId = EntityId.Parse(hObj.GetRequiredString("secondaryEntityId"))
                });
            }

            return world;
        }

        private static TEnum ParseOptionalEnum<TEnum>(JsonObject obj, string key, TEnum fallback) where TEnum : struct
        {
            if (obj.TryGetValue(key, out JsonValue val) && !val.IsNull)
            {
                return (TEnum)Enum.Parse(typeof(TEnum), val.AsString(), false);
            }
            return fallback;
        }

        private static CharacterBloodlineState ReadBloodline(JsonObject chObj)
        {
            if (!chObj.TryGetValue("bloodline", out JsonValue blVal) || blVal.IsNull)
            {
                return new CharacterBloodlineState();
            }

            JsonObject blObj = blVal.AsObject();
            return new CharacterBloodlineState
            {
                BloodlineId = blObj.GetOptionalString("bloodlineId", BloodlineCatalog.CommonBloodlineId),
                RecessiveBloodlineId = blObj.GetOptionalString("recessiveBloodlineId", string.Empty),
                Purity = blObj.GetRequiredInt("purity"),
                IsAwakened = blObj.GetRequiredBool("isAwakened"),
                AwakeningPotential = blObj.GetRequiredInt("awakeningPotential")
            };
        }

        private static PersonalityProfile ReadPersonality(JsonObject chObj)
        {
            PersonalityProfile profile = new PersonalityProfile();
            if (!chObj.TryGetValue("personality", out JsonValue pVal) || pVal.IsNull) return profile;
            JsonObject pObj = pVal.AsObject();
            foreach (JsonValue tv in pObj.GetRequiredArray("traits"))
            {
                profile.AddTrait((PersonalityTrait)Enum.Parse(typeof(PersonalityTrait), tv.AsString(), false));
            }
            profile.Bravery = pObj.GetRequiredInt("bravery");
            profile.Ambition = pObj.GetRequiredInt("ambition");
            profile.Loyalty = pObj.GetRequiredInt("loyalty");
            profile.Sociability = pObj.GetRequiredInt("sociability");
            return profile;
        }

        private static List<BiographyEntry> ReadBiography(JsonObject chObj)
        {
            List<BiographyEntry> list = new List<BiographyEntry>();
            if (!chObj.TryGetValue("biography", out JsonValue bVal) || bVal.IsNull) return list;
            foreach (JsonValue item in bVal.AsArray())
            {
                JsonObject bObj = item.AsObject();
                list.Add(new BiographyEntry(
                    bObj.GetRequiredLong("occurredDay"),
                    bObj.GetOptionalString("category", string.Empty),
                    bObj.GetOptionalString("summary", string.Empty),
                    EntityId.Parse(bObj.GetRequiredString("relatedEntityId"))));
            }
            return list;
        }

        private void WritePayloadFile(string dir, string baseName, JsonObject obj)
        {
            if (_compressPayloads)
            {
                string gzPath = Path.Combine(dir, baseName + ".json.gz");
                byte[] bytes = Utf8NoBom.GetBytes(obj.ToJsonString(false));
                using (FileStream fs = new FileStream(gzPath, FileMode.Create, FileAccess.Write, FileShare.None))
                using (GZipStream gz = new GZipStream(fs, CompressionLevel.Optimal))
                {
                    gz.Write(bytes, 0, bytes.Length);
                }
            }
            else
            {
                WriteJsonFile(Path.Combine(dir, baseName + ".json"), obj, !_compactJson);
            }
        }

        private static JsonObject ReadPayloadFile(string dir, string baseName)
        {
            string gzPath = Path.Combine(dir, baseName + ".json.gz");
            if (File.Exists(gzPath))
            {
                using (FileStream fs = new FileStream(gzPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (GZipStream gz = new GZipStream(fs, CompressionMode.Decompress))
                using (StreamReader reader = new StreamReader(gz, Encoding.UTF8))
                {
                    return JsonValue.Parse(reader.ReadToEnd()).AsObject();
                }
            }

            return ReadJsonFile(Path.Combine(dir, baseName + ".json"));
        }

        private static void WriteJsonFile(string path, JsonObject obj, bool prettyPrint = true)
        {
            File.WriteAllText(path, obj.ToJsonString(prettyPrint), Utf8NoBom);
        }

        private static JsonObject ReadJsonFile(string path)
        {
            if (!File.Exists(path))
            {
                throw new FileNotFoundException("Corrupted save slot: missing file " + Path.GetFileName(path), path);
            }

            string raw = File.ReadAllText(path, Encoding.UTF8);
            return JsonValue.Parse(raw).AsObject();
        }

        private static void ValidateSlotName(string slotName)
        {
            if (string.IsNullOrWhiteSpace(slotName))
            {
                throw new ArgumentException("Save slot name cannot be empty.", nameof(slotName));
            }

            if (slotName.StartsWith(".", StringComparison.Ordinal) ||
                slotName.Contains("..") ||
                slotName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                slotName.Contains("/") ||
                slotName.Contains("\\"))
            {
                throw new ArgumentException("Invalid save slot name: " + slotName, nameof(slotName));
            }
        }
    }
}
