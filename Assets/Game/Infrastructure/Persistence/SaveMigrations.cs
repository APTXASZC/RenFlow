using System.Collections.Generic;
using System.IO;
using Nindoryu.Infrastructure.Serialization;

namespace Nindoryu.Infrastructure.Persistence
{
    /// <summary>
    /// v1 -> v2 内置存档迁移器：补齐 M4 外交/战争容器与 M5 叛忍/独立组织/通灵契约字段及 ID 计数器。
    /// </summary>
    public sealed class SaveMigrationV1ToV2 : ISaveMigration
    {
        public int FromVersion => 1;
        public int ToVersion => 2;

        public void Migrate(SaveDocumentBundle bundle)
        {
            if (bundle.World == null || bundle.Entities == null)
            {
                throw new InvalidDataException("Cannot migrate v1 save: missing world or entities payload.");
            }

            bundle.World.Set("formatRevision", 2);
            if (!bundle.World.TryGetValue("idCounters", out JsonValue countersVal) || countersVal.IsNull)
            {
                countersVal = new JsonValue(new JsonObject());
                bundle.World.Set("idCounters", countersVal);
            }

            JsonObject counters = countersVal.AsObject();
            if (!counters.ContainsKey("War"))
            {
                counters.Set("War", 0L);
            }
            if (!counters.ContainsKey("Organization"))
            {
                counters.Set("Organization", 0L);
            }

            EnsureArray(bundle.Entities, "diplomacy");
            EnsureArray(bundle.Entities, "wars");
            EnsureArray(bundle.Entities, "organizations");

            if (bundle.Entities.TryGetValue("characters", out JsonValue charsVal) && !charsVal.IsNull)
            {
                List<JsonValue> chars = charsVal.AsArray();
                for (int i = 0; i < chars.Count; i++)
                {
                    JsonObject ch = chars[i].AsObject();
                    if (!ch.ContainsKey("organizationId")) ch.Set("organizationId", "NONE");
                    if (!ch.ContainsKey("isRogue")) ch.Set("isRogue", false);
                    if (!ch.ContainsKey("bounty")) ch.Set("bounty", 0L);
                    if (!ch.ContainsKey("summonContractId")) ch.Set("summonContractId", string.Empty);
                }
            }

            if (bundle.Manifest != null)
            {
                bundle.Manifest.Set("migratedFromVersion", 1);
            }
        }

        private static void EnsureArray(JsonObject obj, string key)
        {
            if (!obj.TryGetValue(key, out JsonValue val) || val.IsNull)
            {
                obj.Set(key, new List<JsonValue>());
            }
        }
    }
}
