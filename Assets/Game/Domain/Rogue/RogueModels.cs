using Nindoryu.Core.Common;

namespace Nindoryu.Domain.Rogue
{
    /// <summary>
    /// 独立/流浪组织类型枚举。
    /// </summary>
    public enum OrganizationKind
    {
        RogueSyndicate = 0,
        MercenaryGuild = 1,
        SecretSect = 2
    }

    /// <summary>
    /// OrganizationKind 中文显示名称扩展。
    /// </summary>
    public static class OrganizationKindExtensions
    {
        public static string ToDisplayName(this OrganizationKind kind)
        {
            switch (kind)
            {
                case OrganizationKind.RogueSyndicate: return "叛忍结社";
                case OrganizationKind.MercenaryGuild: return "佣兵公会";
                case OrganizationKind.SecretSect: return "隐世密宗";
                default: return "未知组织";
            }
        }
    }

    /// <summary>
    /// 叛忍/流浪/独立组织实体记录（单一事实来源：不存储成员 ID 列表，成员反向查询走 WorldIndex.GetOrganizationMembers）。
    /// </summary>
    public sealed class RogueOrganizationRecord
    {
        public EntityId Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public OrganizationKind Kind { get; set; } = OrganizationKind.RogueSyndicate;
        public EntityId HideoutRegionId { get; set; } = EntityId.None;
        public EntityId LeaderCharacterId { get; set; } = EntityId.None;
        public long Treasury { get; set; }
        public int Notoriety { get; set; }
        public long FoundedDay { get; set; }
        public bool IsActive { get; set; } = true;

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(Id);
            hasher.Write(Name ?? string.Empty);
            hasher.Write((int)Kind);
            hasher.Write(HideoutRegionId);
            hasher.Write(LeaderCharacterId);
            hasher.Write(Treasury);
            hasher.Write(Notoriety);
            hasher.Write(FoundedDay);
            hasher.Write(IsActive);
        }
    }

    /// <summary>
    /// 悬赏追剿结算结果。
    /// </summary>
    public sealed class BountyHuntResult
    {
        public EntityId HunterId { get; set; }
        public EntityId TargetRogueId { get; set; }
        public bool Succeeded { get; set; }
        public long BountyEarned { get; set; }
        public double HunterPower { get; set; }
        public double TargetPower { get; set; }
        public string Summary { get; set; } = string.Empty;
    }

    /// <summary>
    /// 秘境探索结算结果。
    /// </summary>
    public sealed class SecretRealmOutcome
    {
        public EntityId ExplorerId { get; set; }
        public EntityId RegionId { get; set; }
        public string EncounterKind { get; set; } = "Nothing";
        public long WealthGained { get; set; }
        public int CombatExpGained { get; set; }
        public long TrainingProgressGained { get; set; }
        public int InjuryDelta { get; set; }
        public string Summary { get; set; } = string.Empty;
    }
}
