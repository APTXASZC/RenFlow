using Nindoryu.Core.Common;

namespace Nindoryu.Domain.Villages
{
    /// <summary>
    /// 忍村五大职能部门枚举（行政/军事/经济/科研/情报）。
    /// </summary>
    public enum VillageDepartmentType
    {
        Administration = 0,
        Military = 1,
        Economy = 2,
        Research = 3,
        Intelligence = 4
    }

    public static class VillageDepartmentExtensions
    {
        public static string ToDisplayName(this VillageDepartmentType type)
        {
            switch (type)
            {
                case VillageDepartmentType.Administration: return "行政部";
                case VillageDepartmentType.Military: return "军事部";
                case VillageDepartmentType.Economy: return "经济部";
                case VillageDepartmentType.Research: return "科研部";
                case VillageDepartmentType.Intelligence: return "情报部";
                default: return "未知部门";
            }
        }
    }

    /// <summary>
    /// 忍村单一部门运行状态（全部使用整数效率值避免跨平台浮点漂移）。
    /// </summary>
    public sealed class VillageDepartmentState
    {
        public VillageDepartmentType DepartmentType { get; set; }
        public EntityId HeadCharacterId { get; set; } = EntityId.None;
        public int Level { get; set; } = 1;
        public int EfficiencyPercent { get; set; } = 100;
        public long Progress { get; set; }

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write((int)DepartmentType);
            hasher.Write(HeadCharacterId);
            hasher.Write(Level);
            hasher.Write(EfficiencyPercent);
            hasher.Write(Progress);
        }
    }

    /// <summary>
    /// 忍村月度收支账本记录（全部整数金额确保严格守恒）。
    /// </summary>
    public sealed class VillageLedgerEntry
    {
        public long RecordedDay { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        public long TaxIncome { get; set; }
        public long TradeIncome { get; set; }
        public long SalaryExpense { get; set; }
        public long DepartmentUpkeepExpense { get; set; }
        public long NetBalance { get; set; }
        public long EndingTreasury { get; set; }
        public int UnpaidSalariesCount { get; set; }

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(RecordedDay);
            hasher.Write(Year);
            hasher.Write(Month);
            hasher.Write(TaxIncome);
            hasher.Write(TradeIncome);
            hasher.Write(SalaryExpense);
            hasher.Write(DepartmentUpkeepExpense);
            hasher.Write(NetBalance);
            hasher.Write(EndingTreasury);
            hasher.Write(UnpaidSalariesCount);
        }
    }

    /// <summary>
    /// 忍村 Tier 3 统计预备役人口池（低开销支撑 3000~5000 忍界规模，需要时可守恒上浮为具名角色）。
    /// </summary>
    public sealed class VillagePopulationPool
    {
        public int AcademyStudents { get; set; } = 60;
        public int ReserveGenin { get; set; } = 180;
        public int ReserveChunin { get; set; } = 70;
        public int ReserveJonin { get; set; } = 15;
        public int AverageReadiness { get; set; } = 65;

        public int TotalReserveNinjas => AcademyStudents + ReserveGenin + ReserveChunin + ReserveJonin;

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(AcademyStudents);
            hasher.Write(ReserveGenin);
            hasher.Write(ReserveChunin);
            hasher.Write(ReserveJonin);
            hasher.Write(AverageReadiness);
        }
    }
}
