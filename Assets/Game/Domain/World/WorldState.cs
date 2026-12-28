using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Core.GameTime;
using Nindoryu.Core.Random;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Diplomacy;
using Nindoryu.Domain.Events;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.Relationships;
using Nindoryu.Domain.Rogue;

namespace Nindoryu.Domain.World
{
    /// <summary>
    /// 整个忍界模拟的根聚合状态（纯 C#，支持完整确定性哈希计算）。
    /// </summary>
    public sealed class WorldState
    {
        public EntityId WorldId { get; set; }
        public string WorldName { get; set; } = string.Empty;
        public int Seed { get; set; }
        public long CurrentDay { get; set; }

        public IdGenerator IdGenerator { get; } = new IdGenerator();
        public DeterministicRng Rng { get; private set; }

        public Dictionary<EntityId, CountryRecord> Countries { get; } = new Dictionary<EntityId, CountryRecord>();
        public Dictionary<EntityId, RegionRecord> Regions { get; } = new Dictionary<EntityId, RegionRecord>();
        public Dictionary<string, RegionLinkRecord> RegionLinks { get; } = new Dictionary<string, RegionLinkRecord>(System.StringComparer.Ordinal);
        public Dictionary<EntityId, VillageRecord> Villages { get; } = new Dictionary<EntityId, VillageRecord>();
        public Dictionary<EntityId, ClanRecord> Clans { get; } = new Dictionary<EntityId, ClanRecord>();
        public Dictionary<EntityId, CharacterRecord> Characters { get; } = new Dictionary<EntityId, CharacterRecord>();
        public Dictionary<EntityId, MissionRecord> Missions { get; } = new Dictionary<EntityId, MissionRecord>();
        public Dictionary<string, RelationshipRecord> Relationships { get; } = new Dictionary<string, RelationshipRecord>(System.StringComparer.Ordinal);
        public Dictionary<string, DiplomaticRelationRecord> Diplomacy { get; } = new Dictionary<string, DiplomaticRelationRecord>(System.StringComparer.Ordinal);
        public Dictionary<EntityId, WarRecord> Wars { get; } = new Dictionary<EntityId, WarRecord>();
        public Dictionary<EntityId, RogueOrganizationRecord> Organizations { get; } = new Dictionary<EntityId, RogueOrganizationRecord>();
        public Dictionary<EntityId, ActiveWorldEventRecord> ActiveEvents { get; } = new Dictionary<EntityId, ActiveWorldEventRecord>();
        public List<ScheduledWorldEvent> ScheduledEvents { get; } = new List<ScheduledWorldEvent>();
        public List<HistoryRecord> HistoryLog { get; } = new List<HistoryRecord>();

        public PlayerProfile PlayerProfile { get; set; } = new PlayerProfile();
        public WorldIndex Index { get; } = new WorldIndex();

        public GameDate CurrentDate => new GameDate(CurrentDay);

        public WorldState(int seed)
        {
            Seed = seed;
            Rng = new DeterministicRng(seed);
        }

        public void ReplaceRng(DeterministicRng rng)
        {
            Rng = rng;
        }

        public void RebuildIndex()
        {
            Index.Rebuild(this);
        }

        public HistoryRecord AddHistory(string category, string summary, EntityId primaryEntityId, EntityId secondaryEntityId)
        {
            HistoryRecord record = new HistoryRecord
            {
                Id = IdGenerator.Next(EntityKind.HistoryEvent),
                OccurredDay = CurrentDay,
                Category = category ?? "World",
                Summary = summary ?? string.Empty,
                PrimaryEntityId = primaryEntityId,
                SecondaryEntityId = secondaryEntityId
            };
            HistoryLog.Add(record);
            return record;
        }

        /// <summary>
        /// 以严格确定性顺序计算整个世界状态的 SHA-256 哈希。
        /// </summary>
        public string ComputeDeterministicHash()
        {
            using (DeterministicHasher hasher = new DeterministicHasher())
            {
                hasher.Write(WorldId);
                hasher.Write(WorldName);
                hasher.Write(Seed);
                hasher.Write(CurrentDay);

                // ID 计数器按 EntityKind 排序写入
                Dictionary<EntityKind, long> counters = IdGenerator.ExportCounters();
                List<EntityKind> kinds = new List<EntityKind>(counters.Keys);
                kinds.Sort();
                hasher.Write(kinds.Count);
                for (int i = 0; i < kinds.Count; i++)
                {
                    hasher.Write((int)kinds[i]);
                    hasher.Write(counters[kinds[i]]);
                }

                // RNG 状态
                RngStateSnapshot rngState = Rng.CaptureState();
                hasher.Write(rngState.S0);
                hasher.Write(rngState.S1);
                hasher.Write(rngState.S2);
                hasher.Write(rngState.S3);

                // Countries
                List<EntityId> countryIds = SortedKeys(Countries);
                hasher.Write(countryIds.Count);
                for (int i = 0; i < countryIds.Count; i++) Countries[countryIds[i]].WriteToHash(hasher);

                // Regions
                List<EntityId> regionIds = SortedKeys(Regions);
                hasher.Write(regionIds.Count);
                for (int i = 0; i < regionIds.Count; i++) Regions[regionIds[i]].WriteToHash(hasher);

                // RegionLinks (按 PairKey 排序)
                List<string> linkKeys = new List<string>(RegionLinks.Keys);
                linkKeys.Sort(System.StringComparer.Ordinal);
                hasher.Write(linkKeys.Count);
                for (int i = 0; i < linkKeys.Count; i++) RegionLinks[linkKeys[i]].WriteToHash(hasher);

                // Villages
                List<EntityId> villageIds = SortedKeys(Villages);
                hasher.Write(villageIds.Count);
                for (int i = 0; i < villageIds.Count; i++) Villages[villageIds[i]].WriteToHash(hasher);

                // Clans
                List<EntityId> clanIds = SortedKeys(Clans);
                hasher.Write(clanIds.Count);
                for (int i = 0; i < clanIds.Count; i++) Clans[clanIds[i]].WriteToHash(hasher);

                // Characters
                List<EntityId> charIds = SortedKeys(Characters);
                hasher.Write(charIds.Count);
                for (int i = 0; i < charIds.Count; i++) Characters[charIds[i]].WriteToHash(hasher);

                // Missions
                List<EntityId> missionIds = SortedKeys(Missions);
                hasher.Write(missionIds.Count);
                for (int i = 0; i < missionIds.Count; i++) Missions[missionIds[i]].WriteToHash(hasher);

                // Relationships (按 PairKey 排序)
                List<string> relKeys = new List<string>(Relationships.Keys);
                relKeys.Sort(System.StringComparer.Ordinal);
                hasher.Write(relKeys.Count);
                for (int i = 0; i < relKeys.Count; i++) Relationships[relKeys[i]].WriteToHash(hasher);

                // Diplomacy (按 PairKey 排序)
                List<string> dipKeys = new List<string>(Diplomacy.Keys);
                dipKeys.Sort(System.StringComparer.Ordinal);
                hasher.Write(dipKeys.Count);
                for (int i = 0; i < dipKeys.Count; i++) Diplomacy[dipKeys[i]].WriteToHash(hasher);

                // Wars (按 EntityId 排序)
                List<EntityId> warIds = SortedKeys(Wars);
                hasher.Write(warIds.Count);
                for (int i = 0; i < warIds.Count; i++) Wars[warIds[i]].WriteToHash(hasher);

                // Organizations (按 EntityId 排序)
                List<EntityId> orgIds = SortedKeys(Organizations);
                hasher.Write(orgIds.Count);
                for (int i = 0; i < orgIds.Count; i++) Organizations[orgIds[i]].WriteToHash(hasher);

                // ActiveEvents
                List<EntityId> eventIds = SortedKeys(ActiveEvents);
                hasher.Write(eventIds.Count);
                for (int i = 0; i < eventIds.Count; i++) ActiveEvents[eventIds[i]].WriteToHash(hasher);

                // ScheduledEvents
                hasher.Write(ScheduledEvents.Count);
                for (int i = 0; i < ScheduledEvents.Count; i++) ScheduledEvents[i].WriteToHash(hasher);

                // HistoryLog (按产生顺序追加)
                hasher.Write(HistoryLog.Count);
                for (int i = 0; i < HistoryLog.Count; i++) HistoryLog[i].WriteToHash(hasher);

                // PlayerProfile
                PlayerProfile.WriteToHash(hasher);

                return hasher.ComputeHexHash();
            }
        }

        public static List<EntityId> SortedKeys<TValue>(Dictionary<EntityId, TValue> dict)
        {
            List<EntityId> keys = new List<EntityId>(dict.Keys);
            keys.Sort();
            return keys;
        }
    }
}
