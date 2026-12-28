using Nindoryu.Core.Common;
using Nindoryu.Domain.Clans;

namespace Nindoryu.Domain.World
{
    public enum TerrainType
    {
        Plain = 0,
        Forest = 1,
        Mountain = 2,
        River = 3,
        Lake = 4,
        Desert = 5,
        Snowfield = 6,
        Swamp = 7,
        Coast = 8,
        Town = 9
    }

    public sealed class RegionRecord
    {
        public EntityId Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public TerrainType Terrain { get; set; }
        public long CivilianPopulation { get; set; }
        public int Security { get; set; }
        public EntityId OwnerVillageId { get; set; } = EntityId.None;

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(Id);
            hasher.Write(Name);
            hasher.Write((int)Terrain);
            hasher.Write(CivilianPopulation);
            hasher.Write(Security);
            hasher.Write(OwnerVillageId);
        }
    }

    public sealed class VillageRecord
    {
        public EntityId Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public EntityId RegionId { get; set; } = EntityId.None;
        public EntityId LeaderCharacterId { get; set; } = EntityId.None;
        public long Treasury { get; set; }
        public int Security { get; set; }

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(Id);
            hasher.Write(Name);
            hasher.Write(RegionId);
            hasher.Write(LeaderCharacterId);
            hasher.Write(Treasury);
            hasher.Write(Security);
        }
    }

    public sealed class ClanRecord
    {
        public EntityId Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public EntityId VillageId { get; set; } = EntityId.None;
        public EntityId LeaderCharacterId { get; set; } = EntityId.None;
        public EntityId HeirCharacterId { get; set; } = EntityId.None;
        public long Wealth { get; set; }
        public int Reputation { get; set; }
        public string FounderBloodlineId { get; set; } = "bl_common";
        public ClanSuccessionLaw SuccessionLaw { get; set; } = ClanSuccessionLaw.DesignatedHeir;
        public int Stability { get; set; } = 75;
        public long LastCouncilDay { get; set; } = -1;

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(Id);
            hasher.Write(Name);
            hasher.Write(VillageId);
            hasher.Write(LeaderCharacterId);
            hasher.Write(HeirCharacterId);
            hasher.Write(Wealth);
            hasher.Write(Reputation);
            hasher.Write(FounderBloodlineId ?? "bl_common");
            hasher.Write((int)SuccessionLaw);
            hasher.Write(Stability);
            hasher.Write(LastCouncilDay);
        }
    }

    public sealed class HistoryRecord
    {
        public EntityId Id { get; set; }
        public long OccurredDay { get; set; }
        public string Category { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public EntityId PrimaryEntityId { get; set; } = EntityId.None;
        public EntityId SecondaryEntityId { get; set; } = EntityId.None;

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(Id);
            hasher.Write(OccurredDay);
            hasher.Write(Category);
            hasher.Write(Summary);
            hasher.Write(PrimaryEntityId);
            hasher.Write(SecondaryEntityId);
        }
    }
}
