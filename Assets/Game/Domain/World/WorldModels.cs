using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Clans;
using Nindoryu.Domain.Villages;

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

    public enum ClimateType
    {
        Temperate = 0,
        Arid = 1,
        Subtropical = 2,
        Alpine = 3,
        Coastal = 4
    }

    public enum ResourceKind
    {
        Grain = 0,
        Timber = 1,
        Ore = 2,
        Herbs = 3,
        ChakraCrystal = 4,
        TradeGoods = 5
    }

    public enum RoadTier
    {
        Wilderness = 0,
        Trail = 1,
        Highway = 2,
        PostRoad = 3
    }

    public static class WorldGeographyExtensions
    {
        public static string ToDisplayName(this ClimateType climate)
        {
            switch (climate)
            {
                case ClimateType.Temperate: return "温带";
                case ClimateType.Arid: return "干旱";
                case ClimateType.Subtropical: return "亚热带";
                case ClimateType.Alpine: return "高寒";
                case ClimateType.Coastal: return "滨海";
                default: return "未知";
            }
        }

        public static string ToDisplayName(this ResourceKind resource)
        {
            switch (resource)
            {
                case ResourceKind.Grain: return "粮产";
                case ResourceKind.Timber: return "林木";
                case ResourceKind.Ore: return "矿石";
                case ResourceKind.Herbs: return "药草";
                case ResourceKind.ChakraCrystal: return "灵晶";
                case ResourceKind.TradeGoods: return "商货";
                default: return "未知";
            }
        }

        public static string ToDisplayName(this RoadTier road)
        {
            switch (road)
            {
                case RoadTier.Wilderness: return "荒野";
                case RoadTier.Trail: return "山道";
                case RoadTier.Highway: return "官道";
                case RoadTier.PostRoad: return "驿道";
                default: return "未知";
            }
        }
    }

    /// <summary>
    /// 国家实体记录（大世界政治顶层单位）。
    /// </summary>
    public sealed class CountryRecord
    {
        public EntityId Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public EntityId CapitalRegionId { get; set; } = EntityId.None;
        public EntityId PrimaryVillageId { get; set; } = EntityId.None;
        public long Treasury { get; set; }
        public int Prosperity { get; set; } = 60;
        public int MilitaryPower { get; set; } = 60;

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(Id);
            hasher.Write(Name);
            hasher.Write(CapitalRegionId);
            hasher.Write(PrimaryVillageId);
            hasher.Write(Treasury);
            hasher.Write(Prosperity);
            hasher.Write(MilitaryPower);
        }
    }

    /// <summary>
    /// 单一事实来源的无向区域邻接边记录（仅按规范序 PairKey 存储一份）。
    /// </summary>
    public sealed class RegionLinkRecord
    {
        public string PairKey { get; set; } = string.Empty;
        public EntityId RegionAId { get; set; } = EntityId.None;
        public EntityId RegionBId { get; set; } = EntityId.None;
        public int Distance { get; set; } = 100;
        public RoadTier RoadTier { get; set; } = RoadTier.Trail;
        public bool IsSeaRoute { get; set; }

        public static string BuildPairKey(EntityId a, EntityId b, out EntityId low, out EntityId high)
        {
            if (!a.IsValid || !b.IsValid)
                throw new ArgumentException("RegionLink endpoints must be valid EntityIds.");
            if (a == b)
                throw new ArgumentException("Region cannot link to itself: " + a);

            if (a < b)
            {
                low = a;
                high = b;
            }
            else
            {
                low = b;
                high = a;
            }

            return low + "|" + high;
        }

        public EntityId GetOther(EntityId self)
        {
            if (self == RegionAId) return RegionBId;
            if (self == RegionBId) return RegionAId;
            return EntityId.None;
        }

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(PairKey);
            hasher.Write(RegionAId);
            hasher.Write(RegionBId);
            hasher.Write(Distance);
            hasher.Write((int)RoadTier);
            hasher.Write(IsSeaRoute);
        }
    }

    public sealed class RegionRecord
    {
        public EntityId Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public TerrainType Terrain { get; set; }
        public long CivilianPopulation { get; set; }
        public int Security { get; set; }
        public EntityId OwnerVillageId { get; set; } = EntityId.None;
        public EntityId CountryId { get; set; } = EntityId.None;
        public int MapX { get; set; }
        public int MapY { get; set; }
        public ClimateType Climate { get; set; } = ClimateType.Temperate;
        public ResourceKind PrimaryResource { get; set; } = ResourceKind.Grain;
        public int ResourceRichness { get; set; } = 50;
        public int StrategicValue { get; set; } = 50;
        public int TrafficQuality { get; set; } = 50;

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(Id);
            hasher.Write(Name);
            hasher.Write((int)Terrain);
            hasher.Write(CivilianPopulation);
            hasher.Write(Security);
            hasher.Write(OwnerVillageId);
            hasher.Write(CountryId);
            hasher.Write(MapX);
            hasher.Write(MapY);
            hasher.Write((int)Climate);
            hasher.Write((int)PrimaryResource);
            hasher.Write(ResourceRichness);
            hasher.Write(StrategicValue);
            hasher.Write(TrafficQuality);
        }
    }

    public sealed class VillageRecord
    {
        public const int MaxLedgerEntries = 24;

        public EntityId Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public EntityId CountryId { get; set; } = EntityId.None;
        public EntityId RegionId { get; set; } = EntityId.None;
        public EntityId LeaderCharacterId { get; set; } = EntityId.None;
        public long Treasury { get; set; }
        public int Security { get; set; }
        public int TaxRatePermille { get; set; } = 100;
        public long ResearchPoints { get; set; }
        public long IntelligencePoints { get; set; }
        public List<VillageDepartmentState> Departments { get; set; } = new List<VillageDepartmentState>();
        public List<VillageLedgerEntry> MonthlyLedger { get; set; } = new List<VillageLedgerEntry>();
        public VillagePopulationPool PopulationPool { get; set; } = new VillagePopulationPool();

        public void EnsureDepartments()
        {
            if (Departments == null) Departments = new List<VillageDepartmentState>();
            for (int d = 0; d < 5; d++)
            {
                VillageDepartmentType type = (VillageDepartmentType)d;
                if (FindDepartment(type) == null)
                {
                    Departments.Add(new VillageDepartmentState
                    {
                        DepartmentType = type,
                        HeadCharacterId = EntityId.None,
                        Level = 1,
                        EfficiencyPercent = 80,
                        Progress = 0
                    });
                }
            }
            Departments.Sort((a, b) => ((int)a.DepartmentType).CompareTo((int)b.DepartmentType));
        }

        public VillageDepartmentState GetDepartment(VillageDepartmentType type)
        {
            EnsureDepartments();
            return FindDepartment(type);
        }

        public void AddLedgerEntry(VillageLedgerEntry entry)
        {
            if (entry == null) return;
            if (MonthlyLedger == null) MonthlyLedger = new List<VillageLedgerEntry>();
            MonthlyLedger.Add(entry);
            if (MonthlyLedger.Count > MaxLedgerEntries)
            {
                MonthlyLedger.RemoveRange(0, MonthlyLedger.Count - MaxLedgerEntries);
            }
        }

        private VillageDepartmentState FindDepartment(VillageDepartmentType type)
        {
            for (int i = 0; i < Departments.Count; i++)
            {
                if (Departments[i].DepartmentType == type) return Departments[i];
            }
            return null;
        }

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(Id);
            hasher.Write(Name);
            hasher.Write(CountryId);
            hasher.Write(RegionId);
            hasher.Write(LeaderCharacterId);
            hasher.Write(Treasury);
            hasher.Write(Security);
            hasher.Write(TaxRatePermille);
            hasher.Write(ResearchPoints);
            hasher.Write(IntelligencePoints);

            List<VillageDepartmentState> sortedDepts = new List<VillageDepartmentState>(Departments ?? new List<VillageDepartmentState>());
            sortedDepts.Sort((a, b) => ((int)a.DepartmentType).CompareTo((int)b.DepartmentType));
            hasher.Write(sortedDepts.Count);
            for (int i = 0; i < sortedDepts.Count; i++)
            {
                sortedDepts[i].WriteToHash(hasher);
            }

            List<VillageLedgerEntry> ledger = MonthlyLedger ?? new List<VillageLedgerEntry>();
            hasher.Write(ledger.Count);
            for (int i = 0; i < ledger.Count; i++)
            {
                ledger[i].WriteToHash(hasher);
            }

            (PopulationPool ?? new VillagePopulationPool()).WriteToHash(hasher);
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
