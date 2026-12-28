using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Ports;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Configs;
using Nindoryu.Domain.NinjaArts;
using Nindoryu.Domain.World;
using Nindoryu.Infrastructure.Config;
using Nindoryu.Infrastructure.Persistence;
using Nindoryu.Infrastructure.Serialization;

namespace Nindoryu.TestSpecs
{
    /// <summary>
    /// M5-03 纯 C# 自动化测试套件：覆盖 ModConfigProvider 内容覆盖/加载顺序/校验与跨版本 v1 -> v2 明文/GZip 存档迁移验收。
    /// </summary>
    public sealed class M5ModAndMigrationTests
    {
        private readonly string _configDirectory;

        public M5ModAndMigrationTests(string configDirectory)
        {
            _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));
        }

        public IReadOnlyList<TestCaseResult> RunAll()
        {
            List<KeyValuePair<string, Action>> cases = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(nameof(ModConfigProvider_MergesBalanceOverrides_AndRespectsLoadOrderAndEnabledFlag), ModConfigProvider_MergesBalanceOverrides_AndRespectsLoadOrderAndEnabledFlag),
                new KeyValuePair<string, Action>(nameof(ModConfigProvider_UpsertsAndExtendsSkillsBloodlinesSummons_AndRunsInGameSession), ModConfigProvider_UpsertsAndExtendsSkillsBloodlinesSummons_AndRunsInGameSession),
                new KeyValuePair<string, Action>(nameof(ModConfigProvider_RejectsDuplicateModIds_AndInvalidCoreRemovals), ModConfigProvider_RejectsDuplicateModIds_AndInvalidCoreRemovals),
                new KeyValuePair<string, Action>(nameof(SaveMigration_LegacyV1PlainSave_UpgradesCleanlyToV2_AndMatchesContinuousSimulation), SaveMigration_LegacyV1PlainSave_UpgradesCleanlyToV2_AndMatchesContinuousSimulation),
                new KeyValuePair<string, Action>(nameof(SaveMigration_LegacyV1CompressedGzipSave_MigratesTransparentlyToV2), SaveMigration_LegacyV1CompressedGzipSave_MigratesTransparentlyToV2),
                new KeyValuePair<string, Action>(nameof(SaveMigration_RejectsFutureVersion_AndStillDetectsTamperedV2Save), SaveMigration_RejectsFutureVersion_AndStillDetectsTamperedV2Save)
            };

            List<TestCaseResult> results = new List<TestCaseResult>(cases.Count);
            for (int i = 0; i < cases.Count; i++)
            {
                Stopwatch sw = Stopwatch.StartNew();
                try
                {
                    cases[i].Value();
                    sw.Stop();
                    results.Add(new TestCaseResult(cases[i].Key, true, sw.ElapsedMilliseconds, string.Empty));
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    results.Add(new TestCaseResult(cases[i].Key, false, sw.ElapsedMilliseconds, ex.ToString()));
                }
            }

            return results;
        }

        public void ModConfigProvider_MergesBalanceOverrides_AndRespectsLoadOrderAndEnabledFlag()
        {
            string modsRoot = CreateTempDir("m5_03_mods_order");
            try
            {
                WriteMod(modsRoot, "mod_first", "mod.alpha", "Alpha Balance", 10, true,
                    "balance_global.json",
                    "{\"baseRogueBounty\": 900, \"defenseConstantC\": 120}");

                WriteMod(modsRoot, "mod_second", "mod.beta", "Beta Balance", 20, true,
                    "balance_global.json",
                    "{\"baseRogueBounty\": 1500}");

                WriteMod(modsRoot, "mod_disabled", "mod.gamma", "Gamma Disabled", 30, false,
                    "balance_global.json",
                    "{\"baseRogueBounty\": 9999}");

                ModConfigProvider provider = new ModConfigProvider(_configDirectory, modsRoot);
                TestAssert.AreEqual(2, provider.LoadedMods.Count, "Disabled mod must be skipped.");
                TestAssert.AreEqual("mod.alpha", provider.LoadedMods[0].ModId);
                TestAssert.AreEqual("mod.beta", provider.LoadedMods[1].ModId);

                GlobalBalanceConfig balance = provider.LoadGlobalBalanceConfig();
                TestAssert.AreEqual(1500L, balance.BaseRogueBounty, "Higher loadOrder mod must override earlier value.");
                TestAssert.AreEqual(120, balance.DefenseConstantC, "Unchanged field from earlier mod must persist.");
                TestAssert.AreEqual(30, balance.DaysPerMonth, "Unmodified base field must be inherited.");

                string sig1 = provider.ComputeModLoadOrderSignature();
                ModConfigProvider provider2 = new ModConfigProvider(_configDirectory, modsRoot);
                TestAssert.AreEqual(sig1, provider2.ComputeModLoadOrderSignature(), "Mod load order signature must be deterministic.");
            }
            finally
            {
                CleanupDir(modsRoot);
            }
        }

        public void ModConfigProvider_UpsertsAndExtendsSkillsBloodlinesSummons_AndRunsInGameSession()
        {
            string modsRoot = CreateTempDir("m5_03_mods_content");
            string savesDir = CreateTempDir("m5_03_mods_saves");
            try
            {
                WriteMod(modsRoot, "mod_expansion", "mod.community.expansion", "忍道拓展包", 50, true,
                    "skills_base.json",
                    "{\"schemaVersion\":1,\"skills\":[" +
                    "{\"skillId\":\"sk_flame_fireball\",\"name\":\"炎遁·改火球\",\"description\":\"Mod加强版\",\"skillType\":\"Ninjutsu\",\"element\":\"Flame\",\"rank\":\"B\",\"chakraCost\":20,\"cooldown\":2,\"minRange\":1,\"maxRange\":4,\"areaShape\":\"Circle\",\"areaRadius\":1,\"targetRule\":\"Enemy\",\"effects\":[{\"kind\":\"Damage\",\"damageCategory\":\"Ninjutsu\",\"powerMultiplier\":1.85}]}," +
                    "{\"skillId\":\"sk_mod_void_slash\",\"name\":\"秘传·虚空斩\",\"description\":\"Mod新增S级技能\",\"skillType\":\"Taijutsu\",\"element\":\"None\",\"rank\":\"S\",\"chakraCost\":40,\"cooldown\":4,\"minRange\":1,\"maxRange\":2,\"areaShape\":\"Single\",\"areaRadius\":0,\"targetRule\":\"Enemy\",\"requiredBody\":40,\"effects\":[{\"kind\":\"Damage\",\"damageCategory\":\"Physical\",\"powerMultiplier\":2.40}]}" +
                    "]}");

                WriteMod(modsRoot, "mod_expansion", "mod.community.expansion", "忍道拓展包", 50, true,
                    "summons.json",
                    "{\"schemaVersion\":1,\"summons\":[" +
                    "{\"summonId\":\"sum_mod_dragon\",\"name\":\"苍穹雷龙\",\"description\":\"Mod新增通灵兽\",\"element\":\"Thunder\",\"rank\":\"S\",\"durationTurns\":5,\"body\":45,\"agility\":45,\"mind\":45,\"perception\":40,\"chakraPool\":50,\"chakraControl\":45,\"requiredMind\":20,\"requiredChakraControl\":20,\"contractFee\":100,\"skillIds\":[\"sk_basic_strike\"]}" +
                    "]}");

                ModConfigProvider modProvider = new ModConfigProvider(_configDirectory, modsRoot);
                GameSession session = new GameSession(modProvider, new FileSaveStorage(savesDir));

                TestAssert.AreEqual("炎遁·改火球", session.SkillCatalog.GetRequired("sk_flame_fireball").Name, "Upsert must override existing skill.");
                TestAssert.IsTrue(session.SkillCatalog.TryGet("sk_mod_void_slash", out _), "Mod must add new skill.");
                TestAssert.IsTrue(session.SummonCatalog.TryGet("sum_mod_dragon", out _), "Mod must add new summon.");

                WorldState world = session.StartNewWorld(20262201);
                EntityId heroId = world.PlayerProfile.ControlledCharacterId;
                CharacterRecord hero = world.Characters[heroId];
                hero.Attributes = new CoreAttributes(60, 60, 60, 60, 60, 60);
                hero.Wealth = 500;

                TestAssert.IsTrue(session.ExecuteCommand(new LearnNinjaSkillCommand(heroId, "sk_mod_void_slash")).Success);
                TestAssert.IsTrue(session.ExecuteCommand(new SignSummonContractCommand(heroId, "sum_mod_dragon")).Success);
                TestAssert.AreEqual("sum_mod_dragon", hero.SummonContractId);
            }
            finally
            {
                CleanupDir(modsRoot);
                CleanupDir(savesDir);
            }
        }

        public void ModConfigProvider_RejectsDuplicateModIds_AndInvalidCoreRemovals()
        {
            string modsRoot = CreateTempDir("m5_03_mods_bad");
            string removeRoot = CreateTempDir("m5_03_mods_remove");
            try
            {
                WriteMod(modsRoot, "dir_a", "mod.dup", "Dup A", 10, true, "balance_global.json", "{}");
                WriteMod(modsRoot, "dir_b", "mod.dup", "Dup B", 20, true, "balance_global.json", "{}");
                TestAssert.Throws<InvalidOperationException>(() => new ModConfigProvider(_configDirectory, modsRoot));

                WriteMod(removeRoot, "mod_bad_remove", "mod.bad.remove", "Bad Remove", 10, true,
                    "bloodlines.json",
                    "{\"schemaVersion\":1,\"removeIds\":[\"bl_common\"]}");
                ModConfigProvider badProvider = new ModConfigProvider(_configDirectory, removeRoot);
                TestAssert.Throws<InvalidOperationException>(() => badProvider.LoadBloodlineCatalog());
            }
            finally
            {
                CleanupDir(modsRoot);
                CleanupDir(removeRoot);
            }
        }

        public void SaveMigration_LegacyV1PlainSave_UpgradesCleanlyToV2_AndMatchesContinuousSimulation()
        {
            string tempDir = CreateTempDir("m5_03_mig_plain");
            try
            {
                GameSession session = new GameSession(new JsonConfigProvider(_configDirectory), new FileSaveStorage(tempDir));
                WorldState world = session.StartNewWorld(20262202);
                session.AdvanceDays(35);
                // 清空组织以模拟真正不含 M5 组织的旧版世界状态
                world.Organizations.Clear();
                session.SaveToSlot("legacy_v1");

                // 模拟真实遗留 v1 存档：降级 schemaVersion = 1 并剥离所有 M5 新增字段/容器
                DowngradeSlotToLegacyV1(Path.Combine(tempDir, "legacy_v1"), compressed: false);

                FileSaveStorage storage = new FileSaveStorage(tempDir);
                SaveLoadResult loadRes = storage.Load("legacy_v1");
                TestAssert.AreEqual(1, loadRes.MigratedFromVersion, "Legacy save must report migratedFromVersion=1.");
                TestAssert.AreEqual(SaveMigrationPipeline.CurrentSchemaVersion, loadRes.Manifest.SchemaVersion);
                TestAssert.AreEqual(2, SaveMigrationPipeline.CurrentSchemaVersion);
                TestAssert.AreEqual(0, loadRes.World.Organizations.Count, "Migrated v1 save should default to empty organizations.");
                TestAssert.AreEqual(0, loadRes.World.Index.ValidateIntegrity(loadRes.World).Count);

                // 从迁移后的世界重存为 v2 后再加载，并对比直接推进 60 天与重读推进 60 天的确定性哈希
                GameSession cont = new GameSession(new JsonConfigProvider(_configDirectory), new FileSaveStorage(tempDir));
                cont.LoadFromSlot("legacy_v1");
                string migratedHash = cont.ActiveWorld.ComputeDeterministicHash();
                cont.SaveToSlot("upgraded_v2");
                cont.AdvanceDays(60);
                string contFinalHash = cont.ActiveWorld.ComputeDeterministicHash();

                GameSession reloaded = new GameSession(new JsonConfigProvider(_configDirectory), new FileSaveStorage(tempDir));
                SaveLoadResult v2Res = reloaded.LoadFromSlot("upgraded_v2");
                TestAssert.AreEqual(2, v2Res.MigratedFromVersion, "Re-saved v2 slot must load natively with zero migration.");
                TestAssert.AreEqual(migratedHash, v2Res.World.ComputeDeterministicHash());
                reloaded.AdvanceDays(60);
                TestAssert.AreEqual(contFinalHash, reloaded.ActiveWorld.ComputeDeterministicHash());
            }
            finally
            {
                CleanupDir(tempDir);
            }
        }

        public void SaveMigration_LegacyV1CompressedGzipSave_MigratesTransparentlyToV2()
        {
            string tempDir = CreateTempDir("m5_03_mig_gzip");
            try
            {
                FileSaveStorage gzStorage = new FileSaveStorage(tempDir, compressPayloads: true, compactJson: true);
                GameSession session = new GameSession(new JsonConfigProvider(_configDirectory), gzStorage);
                WorldState world = session.StartNewWorld(20262203);
                world.Organizations.Clear();
                session.AdvanceDays(20);
                session.SaveToSlot("legacy_v1_gz");

                DowngradeSlotToLegacyV1(Path.Combine(tempDir, "legacy_v1_gz"), compressed: true);

                FileSaveStorage loader = new FileSaveStorage(tempDir);
                SaveLoadResult res = loader.Load("legacy_v1_gz");
                TestAssert.AreEqual(1, res.MigratedFromVersion);
                TestAssert.AreEqual(2, res.Manifest.SchemaVersion);
                TestAssert.AreEqual(0, res.World.Organizations.Count);
                TestAssert.AreEqual(0, res.World.Index.ValidateIntegrity(res.World).Count);
                TestAssert.IsTrue(!string.IsNullOrEmpty(res.World.ComputeDeterministicHash()));
            }
            finally
            {
                CleanupDir(tempDir);
            }
        }

        public void SaveMigration_RejectsFutureVersion_AndStillDetectsTamperedV2Save()
        {
            string tempDir = CreateTempDir("m5_03_mig_tamper");
            try
            {
                FileSaveStorage storage = new FileSaveStorage(tempDir);
                GameSession session = new GameSession(new JsonConfigProvider(_configDirectory), storage);
                session.StartNewWorld(20262204);
                session.SaveToSlot("future_slot");
                session.SaveToSlot("tamper_v2");

                string futureManifestPath = Path.Combine(tempDir, "future_slot", "manifest.json");
                JsonObject fm = JsonValue.Parse(File.ReadAllText(futureManifestPath, Encoding.UTF8)).AsObject();
                fm.Set("schemaVersion", 99);
                File.WriteAllText(futureManifestPath, fm.ToJsonString(true), new UTF8Encoding(false));
                TestAssert.Throws<InvalidDataException>(() => storage.Load("future_slot"));

                string tamperEntitiesPath = Path.Combine(tempDir, "tamper_v2", "entities.json");
                JsonObject te = JsonValue.Parse(File.ReadAllText(tamperEntitiesPath, Encoding.UTF8)).AsObject();
                te.GetRequiredArray("clans")[0].AsObject().Set("wealth", 123456789L);
                File.WriteAllText(tamperEntitiesPath, te.ToJsonString(true), new UTF8Encoding(false));
                TestAssert.Throws<InvalidDataException>(() => storage.Load("tamper_v2"));
            }
            finally
            {
                CleanupDir(tempDir);
            }
        }

        private static void DowngradeSlotToLegacyV1(string slotDir, bool compressed)
        {
            UTF8Encoding utf8 = new UTF8Encoding(false);

            string manifestPath = Path.Combine(slotDir, "manifest.json");
            JsonObject manifest = JsonValue.Parse(File.ReadAllText(manifestPath, utf8)).AsObject();
            manifest.Set("schemaVersion", 1);
            File.WriteAllText(manifestPath, manifest.ToJsonString(true), utf8);

            JsonObject worldObj = ReadPayload(slotDir, "world", compressed);
            JsonObject cleanWorld = CopyWithoutKeys(worldObj, "formatRevision");
            if (cleanWorld.TryGetValue("idCounters", out JsonValue cVal) && !cVal.IsNull)
            {
                cleanWorld.Set("idCounters", CopyWithoutKeys(cVal.AsObject(), "Organization", "War"));
            }
            WritePayload(slotDir, "world", cleanWorld, compressed);

            JsonObject entitiesObj = ReadPayload(slotDir, "entities", compressed);
            JsonObject cleanEntities = CopyWithoutKeys(entitiesObj, "organizations");
            List<JsonValue> chars = cleanEntities.GetRequiredArray("characters");
            for (int i = 0; i < chars.Count; i++)
            {
                chars[i] = new JsonValue(CopyWithoutKeys(
                    chars[i].AsObject(), "organizationId", "isRogue", "bounty", "summonContractId"));
            }
            WritePayload(slotDir, "entities", cleanEntities, compressed);
        }

        private static JsonObject CopyWithoutKeys(JsonObject source, params string[] excludedKeys)
        {
            HashSet<string> excluded = new HashSet<string>(excludedKeys, StringComparer.Ordinal);
            JsonObject copy = new JsonObject();
            IReadOnlyList<string> keys = source.Keys;
            for (int i = 0; i < keys.Count; i++)
            {
                if (!excluded.Contains(keys[i]))
                {
                    copy.Set(keys[i], source[keys[i]]);
                }
            }
            return copy;
        }

        private static JsonObject ReadPayload(string dir, string baseName, bool compressed)
        {
            if (compressed)
            {
                string gzPath = Path.Combine(dir, baseName + ".json.gz");
                using (FileStream fs = new FileStream(gzPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (GZipStream gz = new GZipStream(fs, CompressionMode.Decompress))
                using (StreamReader reader = new StreamReader(gz, Encoding.UTF8))
                {
                    return JsonValue.Parse(reader.ReadToEnd()).AsObject();
                }
            }
            return JsonValue.Parse(File.ReadAllText(Path.Combine(dir, baseName + ".json"), Encoding.UTF8)).AsObject();
        }

        private static void WritePayload(string dir, string baseName, JsonObject obj, bool compressed)
        {
            UTF8Encoding utf8 = new UTF8Encoding(false);
            if (compressed)
            {
                string gzPath = Path.Combine(dir, baseName + ".json.gz");
                byte[] bytes = utf8.GetBytes(obj.ToJsonString(false));
                using (FileStream fs = new FileStream(gzPath, FileMode.Create, FileAccess.Write, FileShare.None))
                using (GZipStream gz = new GZipStream(fs, CompressionLevel.Optimal))
                {
                    gz.Write(bytes, 0, bytes.Length);
                }
            }
            else
            {
                File.WriteAllText(Path.Combine(dir, baseName + ".json"), obj.ToJsonString(true), utf8);
            }
        }

        private static void WriteMod(
            string modsRoot,
            string folderName,
            string modId,
            string name,
            int loadOrder,
            bool enabled,
            string configFileName,
            string configJson)
        {
            string modDir = Path.Combine(modsRoot, folderName);
            string configsDir = Path.Combine(modDir, "Configs");
            Directory.CreateDirectory(configsDir);

            string manifestJson = new JsonObject()
                .Set("modId", modId)
                .Set("name", name)
                .Set("version", "1.0.0")
                .Set("loadOrder", loadOrder)
                .Set("enabled", enabled)
                .Set("minGameSchemaVersion", 1)
                .ToJsonString(true);
            File.WriteAllText(Path.Combine(modDir, "mod.json"), manifestJson, new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(configsDir, configFileName), configJson, new UTF8Encoding(false));
        }

        private static string CreateTempDir(string prefix)
        {
            string dir = Path.Combine(Path.GetTempPath(), "nindoryu_" + prefix + "_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static void CleanupDir(string dir)
        {
            try
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
            catch
            {
                // Ignore temp cleanup failure on Windows file locks
            }
        }
    }
}
