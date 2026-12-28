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
        public const int MaxLedgerEntries = 24;

        public EntityId Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public EntityId RegionId { get; set; } = EntityId.None;
        public EntityId LeaderCharacterId { get; set; } = EntityId.None;
        public long Treasury { get; set; }
        public int Security { get; set; }
        public int TaxRatePermille { get; set; } = 100;
        public long ResearchPoints { get; set; }
        public long IntelligencePoints { get; set; }
        public List<VillageDepartmentState> Departments { get; set; } = new List<VillageDepartmentState>();
        public List<VillageLedgerEntry> MonthlyLedger { get; set; } = new List<VillageLedgerEntry>();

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
