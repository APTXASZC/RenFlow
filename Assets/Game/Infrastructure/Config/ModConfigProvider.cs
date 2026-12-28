using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Nindoryu.Core.Common;
using Nindoryu.Infrastructure.Serialization;

namespace Nindoryu.Infrastructure.Config
{
    /// <summary>
    /// Mod 清单元数据（从 mod.json 读取）。
    /// </summary>
    public sealed class ModManifest
    {
        public string ModId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Version { get; set; } = "1.0.0";
        public string Author { get; set; } = string.Empty;
        public int LoadOrder { get; set; } = 100;
        public bool Enabled { get; set; } = true;
        public int MinGameSchemaVersion { get; set; } = 1;
        public string DirectoryPath { get; set; } = string.Empty;
    }

    /// <summary>
    /// 支持 Mod 目录覆盖与按主键 Upsert 合并的 JSON 配置加载器。
    /// 复用 JsonConfigProvider 全部强类型解析与 Validate() 约束，确保非法 Mod 无法静默污染核心模拟。
    /// </summary>
    public sealed class ModConfigProvider : JsonConfigProvider
    {
        private sealed class CatalogMergeRule
        {
            public string ArrayKey { get; }
            public string PrimaryKey { get; }

            public CatalogMergeRule(string arrayKey, string primaryKey)
            {
                ArrayKey = arrayKey;
                PrimaryKey = primaryKey;
            }
        }

        private static readonly Dictionary<string, CatalogMergeRule> CatalogRules =
            new Dictionary<string, CatalogMergeRule>(StringComparer.OrdinalIgnoreCase)
            {
                { "skills_base.json", new CatalogMergeRule("skills", "skillId") },
                { "bloodlines.json", new CatalogMergeRule("bloodlines", "bloodlineId") },
                { "summons.json", new CatalogMergeRule("summons", "summonId") },
                { "missions.json", new CatalogMergeRule("missions", "templateId") },
                { "events.json", new CatalogMergeRule("events", "templateId") },
                { "terrains.json", new CatalogMergeRule("terrains", "terrain") }
            };

        public IReadOnlyList<ModManifest> LoadedMods { get; }

        public ModConfigProvider(string baseConfigDirectory, string modsRootDirectory)
            : base(baseConfigDirectory)
        {
            LoadedMods = DiscoverModsFromRoot(modsRootDirectory);
        }

        public ModConfigProvider(string baseConfigDirectory, IEnumerable<string> modDirectories)
            : base(baseConfigDirectory)
        {
            LoadedMods = LoadModsFromDirectories(modDirectories);
        }

        public string ComputeModLoadOrderSignature()
        {
            using (DeterministicHasher hasher = new DeterministicHasher())
            {
                hasher.Write(LoadedMods.Count);
                for (int i = 0; i < LoadedMods.Count; i++)
                {
                    ModManifest m = LoadedMods[i];
                    hasher.Write(m.ModId);
                    hasher.Write(m.Version ?? string.Empty);
                    hasher.Write(m.LoadOrder);
                }
                return hasher.ComputeHexHash();
            }
        }

        protected override JsonObject ReadJsonObject(string fileName)
        {
            JsonObject merged = base.ReadJsonObject(fileName);
            if (LoadedMods.Count == 0)
            {
                return merged;
            }

            for (int i = 0; i < LoadedMods.Count; i++)
            {
                string modFilePath = ResolveModConfigPath(LoadedMods[i].DirectoryPath, fileName);
                if (modFilePath == null)
                {
                    continue;
                }

                string raw = File.ReadAllText(modFilePath, Encoding.UTF8);
                JsonObject overlay = JsonValue.Parse(raw).AsObject();

                if (overlay.TryGetValue("schemaVersion", out JsonValue verVal) && !verVal.IsNull)
                {
                    int modSchema = verVal.AsInt();
                    if (modSchema < 1 || modSchema > SupportedConfigSchemaVersion)
                    {
                        throw new InvalidDataException(
                            "Mod '" + LoadedMods[i].ModId + "' file '" + fileName +
                            "' declares unsupported schemaVersion " + modSchema + ".");
                    }
                }

                if (CatalogRules.TryGetValue(fileName, out CatalogMergeRule rule))
                {
                    MergeCatalogObject(merged, overlay, rule);
                }
                else
                {
                    MergeKeyValueObject(merged, overlay);
                }
            }

            return merged;
        }

        private static string ResolveModConfigPath(string modDirectory, string fileName)
        {
            string nested = Path.Combine(modDirectory, "Configs", fileName);
            if (File.Exists(nested)) return nested;

            string direct = Path.Combine(modDirectory, fileName);
            if (File.Exists(direct)) return direct;

            return null;
        }

        private static void MergeCatalogObject(JsonObject baseObj, JsonObject overlayObj, CatalogMergeRule rule)
        {
            List<JsonValue> baseArray = baseObj.GetRequiredArray(rule.ArrayKey);

            // 可选 removeIds 先移除指定主键条目
            if (overlayObj.TryGetValue("removeIds", out JsonValue removeVal) && !removeVal.IsNull)
            {
                HashSet<string> removeSet = new HashSet<string>(StringComparer.Ordinal);
                List<JsonValue> removeArr = removeVal.AsArray();
                for (int r = 0; r < removeArr.Count; r++)
                {
                    string rid = removeArr[r].AsString();
                    if (!string.IsNullOrEmpty(rid)) removeSet.Add(rid);
                }

                if (removeSet.Count > 0)
                {
                    for (int i = baseArray.Count - 1; i >= 0; i--)
                    {
                        JsonObject itemObj = baseArray[i].AsObject();
                        string key = itemObj.GetOptionalString(rule.PrimaryKey, string.Empty);
                        if (removeSet.Contains(key))
                        {
                            baseArray.RemoveAt(i);
                        }
                    }
                }
            }

            if (!overlayObj.TryGetValue(rule.ArrayKey, out JsonValue overlayArrVal) || overlayArrVal.IsNull)
            {
                return;
            }

            Dictionary<string, int> indexByKey = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < baseArray.Count; i++)
            {
                string key = baseArray[i].AsObject().GetOptionalString(rule.PrimaryKey, string.Empty);
                if (!string.IsNullOrEmpty(key))
                {
                    indexByKey[key] = i;
                }
            }

            List<JsonValue> overlayArray = overlayArrVal.AsArray();
            for (int i = 0; i < overlayArray.Count; i++)
            {
                JsonValue entryVal = overlayArray[i];
                JsonObject entryObj = entryVal.AsObject();
                string key = entryObj.GetRequiredString(rule.PrimaryKey);

                if (indexByKey.TryGetValue(key, out int existingIndex))
                {
                    baseArray[existingIndex] = entryVal;
                }
                else
                {
                    indexByKey[key] = baseArray.Count;
                    baseArray.Add(entryVal);
                }
            }
        }

        private static void MergeKeyValueObject(JsonObject baseObj, JsonObject overlayObj)
        {
            IReadOnlyList<string> keys = overlayObj.Keys;
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                if (string.Equals(key, "schemaVersion", StringComparison.Ordinal))
                {
                    continue;
                }

                baseObj.Set(key, overlayObj[key]);
            }
        }

        private static IReadOnlyList<ModManifest> DiscoverModsFromRoot(string modsRootDirectory)
        {
            if (string.IsNullOrWhiteSpace(modsRootDirectory) || !Directory.Exists(modsRootDirectory))
            {
                return new ModManifest[0];
            }

            string[] subDirs = Directory.GetDirectories(modsRootDirectory);
            Array.Sort(subDirs, StringComparer.Ordinal);

            List<string> candidates = new List<string>(subDirs.Length);
            for (int i = 0; i < subDirs.Length; i++)
            {
                if (File.Exists(Path.Combine(subDirs[i], "mod.json")))
                {
                    candidates.Add(subDirs[i]);
                }
            }

            return LoadModsFromDirectories(candidates);
        }

        private static IReadOnlyList<ModManifest> LoadModsFromDirectories(IEnumerable<string> modDirectories)
        {
            if (modDirectories == null)
            {
                return new ModManifest[0];
            }

            List<ModManifest> enabledMods = new List<ModManifest>();
            HashSet<string> seenIds = new HashSet<string>(StringComparer.Ordinal);

            foreach (string dir in modDirectories)
            {
                if (string.IsNullOrWhiteSpace(dir)) continue;
                string manifestPath = Path.Combine(dir, "mod.json");
                if (!File.Exists(manifestPath))
                {
                    throw new FileNotFoundException("Mod manifest mod.json not found in directory: " + dir, manifestPath);
                }

                JsonObject obj = JsonValue.Parse(File.ReadAllText(manifestPath, Encoding.UTF8)).AsObject();
                string modId = obj.GetRequiredString("modId");
                if (!seenIds.Add(modId))
                {
                    throw new InvalidOperationException("Duplicate modId detected: " + modId);
                }

                int minSchema = obj.TryGetValue("minGameSchemaVersion", out JsonValue msVal) && !msVal.IsNull
                    ? msVal.AsInt()
                    : 1;
                if (minSchema > SupportedConfigSchemaVersion)
                {
                    throw new InvalidDataException(
                        "Mod '" + modId + "' requires schemaVersion >= " + minSchema +
                        " (game supports up to " + SupportedConfigSchemaVersion + ").");
                }

                bool enabled = !obj.TryGetValue("enabled", out JsonValue enVal) || enVal.IsNull || enVal.AsBool();
                if (!enabled)
                {
                    continue;
                }

                enabledMods.Add(new ModManifest
                {
                    ModId = modId,
                    Name = obj.GetRequiredString("name"),
                    Version = obj.GetOptionalString("version", "1.0.0"),
                    Author = obj.GetOptionalString("author", string.Empty),
                    LoadOrder = obj.TryGetValue("loadOrder", out JsonValue loVal) && !loVal.IsNull ? loVal.AsInt() : 100,
                    Enabled = true,
                    MinGameSchemaVersion = minSchema,
                    DirectoryPath = dir
                });
            }

            enabledMods.Sort((a, b) =>
            {
                int orderCmp = a.LoadOrder.CompareTo(b.LoadOrder);
                return orderCmp != 0 ? orderCmp : string.CompareOrdinal(a.ModId, b.ModId);
            });

            return enabledMods.AsReadOnly();
        }
    }
}
