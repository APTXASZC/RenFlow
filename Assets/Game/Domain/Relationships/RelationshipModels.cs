using System;
using Nindoryu.Core.Common;

namespace Nindoryu.Domain.Relationships
{
    public enum RelationshipKind
    {
        Acquaintance = 0,
        Friend = 1,
        Rival = 2,
        Enemy = 3,
        MentorStudent = 4,
        Kin = 5,
        Spouse = 6
    }

    /// <summary>
    /// 单一事实来源的人物关系记录：仅在 WorldState.Relationships 按规范序 PairKey (SmallId|LargeId) 存储一份。
    /// </summary>
    public sealed class RelationshipRecord
    {
        public string PairKey { get; set; } = string.Empty;
        public EntityId CharacterAId { get; set; } = EntityId.None;
        public EntityId CharacterBId { get; set; } = EntityId.None;
        public RelationshipKind Kind { get; set; } = RelationshipKind.Acquaintance;
        public int Affinity { get; set; }
        public EntityId MentorId { get; set; } = EntityId.None;
        public long LastInteractionDay { get; set; }

        public static string BuildPairKey(EntityId a, EntityId b, out EntityId low, out EntityId high)
        {
            if (!a.IsValid || !b.IsValid)
                throw new ArgumentException("Relationship endpoints must be valid EntityIds.");
            if (a == b)
                throw new ArgumentException("Character cannot have a relationship with themselves: " + a);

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
            if (self == CharacterAId) return CharacterBId;
            if (self == CharacterBId) return CharacterAId;
            return EntityId.None;
        }

        public void WriteToHash(DeterministicHasher hasher)
        {
            hasher.Write(PairKey);
            hasher.Write(CharacterAId);
            hasher.Write(CharacterBId);
            hasher.Write((int)Kind);
            hasher.Write(Affinity);
            hasher.Write(MentorId);
            hasher.Write(LastInteractionDay);
        }
    }
}
