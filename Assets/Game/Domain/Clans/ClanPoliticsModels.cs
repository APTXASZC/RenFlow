using Nindoryu.Core.Common;

namespace Nindoryu.Domain.Clans
{
    /// <summary>
    /// 忍族内部职务等级（单一事实来源：持久化于 CharacterRecord，不冗余维护长老 ID 列表）。
    /// </summary>
    public enum ClanRole
    {
        None = 0,
        Member = 1,
        Elder = 2,
        Heir = 3,
        Leader = 4
    }

    /// <summary>
    /// 忍族内部派系倾向。
    /// </summary>
    public enum ClanFactionType
    {
        None = 0,
        Loyalist = 1,
        Conservative = 2,
        Reformist = 3,
        Challenger = 4
    }

    /// <summary>
    /// 忍族继承法制度。
    /// </summary>
    public enum ClanSuccessionLaw
    {
        DesignatedHeir = 0,
        Meritocracy = 1,
        BloodlineSeniority = 2
    }

    /// <summary>
    /// 长老会议动议类型。
    /// </summary>
    public enum ClanCouncilProposalType
    {
        ApproveHeir = 0,
        ChangeSuccessionLaw = 1,
        DistributeStipend = 2,
        CensureLeader = 3
    }

    /// <summary>
    /// 忍族政治枚举显示名称扩展方法。
    /// </summary>
    public static class ClanPoliticsExtensions
    {
        public static string ToDisplayName(this ClanRole role)
        {
            switch (role)
            {
                case ClanRole.None: return "无";
                case ClanRole.Member: return "族人";
                case ClanRole.Elder: return "长老";
                case ClanRole.Heir: return "继承人";
                case ClanRole.Leader: return "族长";
                default: return "未知";
            }
        }

        public static string ToDisplayName(this ClanFactionType faction)
        {
            switch (faction)
            {
                case ClanFactionType.None: return "中立";
                case ClanFactionType.Loyalist: return "保皇派";
                case ClanFactionType.Conservative: return "保守派";
                case ClanFactionType.Reformist: return "改革派";
                case ClanFactionType.Challenger: return "夺权派";
                default: return "未知";
            }
        }

        public static string ToDisplayName(this ClanSuccessionLaw law)
        {
            switch (law)
            {
                case ClanSuccessionLaw.DesignatedHeir: return "指定继承制";
                case ClanSuccessionLaw.Meritocracy: return "实力推举制";
                case ClanSuccessionLaw.BloodlineSeniority: return "血统嫡系制";
                default: return "未知";
            }
        }
    }

    /// <summary>
    /// 长老会表决结果报告。
    /// </summary>
    public sealed class ClanCouncilVoteReport
    {
        public EntityId ClanId { get; set; }
        public ClanCouncilProposalType ProposalType { get; set; }
        public EntityId ProposerId { get; set; }
        public bool Passed { get; set; }
        public int VotesFor { get; set; }
        public int VotesAgainst { get; set; }
        public int Abstentions { get; set; }
        public string Summary { get; set; } = string.Empty;
    }

    /// <summary>
    /// 族长挑战与政变结果报告。
    /// </summary>
    public sealed class ClanCoupResult
    {
        public EntityId ClanId { get; set; }
        public EntityId ChallengerId { get; set; }
        public EntityId PreviousLeaderId { get; set; }
        public bool Succeeded { get; set; }
        public double ChallengerPower { get; set; }
        public double LoyalistPower { get; set; }
        public int StabilityAfter { get; set; }
        public string Summary { get; set; } = string.Empty;
    }
}
