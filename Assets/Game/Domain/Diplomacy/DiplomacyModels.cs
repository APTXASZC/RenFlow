using System;
using Nindoryu.Core.Common;

namespace Nindoryu.Domain.Diplomacy
{
    /// <summary>
    /// 忍村双边外交立场枚举。
    /// </summary>
    public enum DiplomaticStance
    {
        Neutral = 0,
        Friendly = 1,
        Allied = 2,
        Rival = 3,
        AtWar = 4,
        Truce = 5
    }

    public static class DiplomaticStanceExtensions
    {
        public static string ToDisplayName(this DiplomaticStance stance)
        {
            switch (stance)
            {
                case DiplomaticStance.Neutral: return "中立";
                case DiplomaticStance.Friendly: return "友好";
                case DiplomaticStance.Allied: return "同盟";
                case DiplomaticStance.Rival: return "敌视";
                case DiplomaticStance.AtWar: return "交战";
                case DiplomaticStance.Truce: return "停战";
                default: return "未知";
            }
        }
    }

    /// <summary>
    /// 单一事实来源的忍村双边外交记录（仅按规范序 PairKey 存储一份）。
    /// </summary>
    public sealed class DiplomaticRelationRecord
    {
        public string PairKey { get; set; } = string.Empty;
        public EntityId VillageAId { get; set; } = EntityId.None;
        public EntityId VillageBId { get; set; } = EntityId.None;
        public DiplomaticStance Stance { get; set; } = DiplomaticStance.Neutral;
        public int RelationScore { get; set; }
        public long TruceUntilDay { get; set; } = -1;
        public long LastChangedDay { get; set; }

        public static string BuildPairKey(EntityId a, EntityId b, out EntityId low, out EntityId high)
        {
            if (!a.IsValid || !b.IsValid)
                throw new ArgumentException("Diplomatic relation endpoints must be valid EntityIds.");
            if (a == b)
                throw new ArgumentException("Village cannot hold diplomacy with itself: " + a);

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
            if (self == VillageAId) return VillageBId;
            if (self == VillageBId) return VillageAId;
            return EntityId.None;
        }

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(PairKey);
            hasher.Write(VillageAId);
            hasher.Write(VillageBId);
            hasher.Write((int)Stance);
            hasher.Write(RelationScore);
            hasher.Write(TruceUntilDay);
            hasher.Write(LastChangedDay);
        }
    }

    /// <summary>
    /// 忍村战争实例记录（全整数战分与厌战度）。
    /// </summary>
    public sealed class WarRecord
    {
        public EntityId Id { get; set; }
        public EntityId AttackerVillageId { get; set; } = EntityId.None;
        public EntityId DefenderVillageId { get; set; } = EntityId.None;
        public long StartedDay { get; set; }
        public long EndedDay { get; set; } = -1;
        public bool IsActive { get; set; } = true;
        public int WarScore { get; set; }
        public int AttackerExhaustion { get; set; }
        public int DefenderExhaustion { get; set; }
        public int RegionsCapturedByAttacker { get; set; }
        public int RegionsCapturedByDefender { get; set; }
        public string OutcomeSummary { get; set; } = string.Empty;

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(Id);
            hasher.Write(AttackerVillageId);
            hasher.Write(DefenderVillageId);
            hasher.Write(StartedDay);
            hasher.Write(EndedDay);
            hasher.Write(IsActive);
            hasher.Write(WarScore);
            hasher.Write(AttackerExhaustion);
            hasher.Write(DefenderExhaustion);
            hasher.Write(RegionsCapturedByAttacker);
            hasher.Write(RegionsCapturedByDefender);
            hasher.Write(OutcomeSummary ?? string.Empty);
        }
    }
}
