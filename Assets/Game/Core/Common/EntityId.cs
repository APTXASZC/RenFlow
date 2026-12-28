using System;
using System.Globalization;

namespace Nindoryu.Core.Common
{
    /// <summary>
    /// 强类型、可确定性排序的全局实体标识符（格式：PREFIX_000001）。
    /// </summary>
    public readonly struct EntityId : IEquatable<EntityId>, IComparable<EntityId>
    {
        public static readonly EntityId None = new EntityId(EntityKind.None, 0);

        public EntityKind Kind { get; }
        public long Sequence { get; }
        public bool IsValid => Kind != EntityKind.None && Sequence > 0;

        public EntityId(EntityKind kind, long sequence)
        {
            if (kind == EntityKind.None || sequence <= 0)
            {
                Kind = EntityKind.None;
                Sequence = 0;
            }
            else
            {
                Kind = kind;
                Sequence = sequence;
            }
        }

        public static EntityId Parse(string raw)
        {
            if (!TryParse(raw, out EntityId id))
            {
                throw new FormatException("Invalid EntityId string: " + (raw ?? "<null>"));
            }

            return id;
        }

        public static bool TryParse(string raw, out EntityId id)
        {
            if (string.IsNullOrWhiteSpace(raw) || string.Equals(raw, "NONE", StringComparison.OrdinalIgnoreCase))
            {
                id = None;
                return true;
            }

            int separatorIndex = raw.IndexOf('_');
            if (separatorIndex != 3 || separatorIndex == raw.Length - 1)
            {
                id = None;
                return false;
            }

            string prefix = raw.Substring(0, 3);
            string seqPart = raw.Substring(4);
            if (!EntityKindExtensions.TryParsePrefix(prefix, out EntityKind kind))
            {
                id = None;
                return false;
            }

            if (!long.TryParse(seqPart, NumberStyles.None, CultureInfo.InvariantCulture, out long seq))
            {
                id = None;
                return false;
            }

            id = new EntityId(kind, seq);
            return true;
        }

        public bool Equals(EntityId other)
        {
            return Kind == other.Kind && Sequence == other.Sequence;
        }

        public override bool Equals(object obj)
        {
            return obj is EntityId other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return ((int)Kind * 397) ^ Sequence.GetHashCode();
            }
        }

        public int CompareTo(EntityId other)
        {
            int kindCompare = ((int)Kind).CompareTo((int)other.Kind);
            if (kindCompare != 0)
            {
                return kindCompare;
            }

            return Sequence.CompareTo(other.Sequence);
        }

        public override string ToString()
        {
            if (!IsValid)
            {
                return "NONE";
            }

            return string.Format(CultureInfo.InvariantCulture, "{0}_{1:D6}", Kind.ToPrefix(), Sequence);
        }

        public static bool operator ==(EntityId left, EntityId right) => left.Equals(right);
        public static bool operator !=(EntityId left, EntityId right) => !left.Equals(right);
        public static bool operator <(EntityId left, EntityId right) => left.CompareTo(right) < 0;
        public static bool operator >(EntityId left, EntityId right) => left.CompareTo(right) > 0;
    }
}
