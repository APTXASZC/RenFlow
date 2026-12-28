using System;
using System.Collections.Generic;
using Nindoryu.Core.Common;

namespace Nindoryu.Core.Random
{
    /// <summary>
    /// Xoshiro256** 随机数引擎的可序列化状态快照。
    /// </summary>
    public readonly struct RngStateSnapshot : IEquatable<RngStateSnapshot>
    {
        public ulong S0 { get; }
        public ulong S1 { get; }
        public ulong S2 { get; }
        public ulong S3 { get; }

        public RngStateSnapshot(ulong s0, ulong s1, ulong s2, ulong s3)
        {
            S0 = s0;
            S1 = s1;
            S2 = s2;
            S3 = s3;
        }

        public bool IsValid => (S0 | S1 | S2 | S3) != 0UL;

        public bool Equals(RngStateSnapshot other)
        {
            return S0 == other.S0 && S1 == other.S1 && S2 == other.S2 && S3 == other.S3;
        }

        public override bool Equals(object obj) => obj is RngStateSnapshot other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = S0.GetHashCode();
                hash = (hash * 397) ^ S1.GetHashCode();
                hash = (hash * 397) ^ S2.GetHashCode();
                hash = (hash * 397) ^ S3.GetHashCode();
                return hash;
            }
        }
    }

    /// <summary>
    /// 跨平台 100% 确定性随机数生成器（SplitMix64 初始化 + Xoshiro256**），支持精确快照保存与实体子流派生。
    /// </summary>
    public sealed class DeterministicRng
    {
        private ulong _s0;
        private ulong _s1;
        private ulong _s2;
        private ulong _s3;

        public DeterministicRng(int seed)
        {
            ulong state = (ulong)(long)seed;
            _s0 = SplitMix64(ref state);
            _s1 = SplitMix64(ref state);
            _s2 = SplitMix64(ref state);
            _s3 = SplitMix64(ref state);

            if ((_s0 | _s1 | _s2 | _s3) == 0UL)
            {
                _s0 = 0x9E3779B97F4A7C15UL;
            }
        }

        public DeterministicRng(RngStateSnapshot snapshot)
        {
            if (!snapshot.IsValid)
            {
                throw new ArgumentException("RngStateSnapshot cannot be all zeros.", nameof(snapshot));
            }

            _s0 = snapshot.S0;
            _s1 = snapshot.S1;
            _s2 = snapshot.S2;
            _s3 = snapshot.S3;
        }

        public RngStateSnapshot CaptureState()
        {
            return new RngStateSnapshot(_s0, _s1, _s2, _s3);
        }

        public void RestoreState(RngStateSnapshot snapshot)
        {
            if (!snapshot.IsValid)
            {
                throw new ArgumentException("RngStateSnapshot cannot be all zeros.", nameof(snapshot));
            }

            _s0 = snapshot.S0;
            _s1 = snapshot.S1;
            _s2 = snapshot.S2;
            _s3 = snapshot.S3;
        }

        /// <summary>
        /// 基于 (世界种子, 实体ID, 当前天数, 领域盐值) 派生与执行顺序无关的确定性子随机流。
        /// </summary>
        public static DeterministicRng DeriveSubStream(int worldSeed, EntityId entityId, long day, uint domainSalt)
        {
            ulong mix = (ulong)(long)worldSeed;
            mix = SplitMix64Mix(mix ^ ((ulong)(uint)entityId.Kind << 32) ^ (ulong)entityId.Sequence);
            mix = SplitMix64Mix(mix ^ (ulong)day);
            mix = SplitMix64Mix(mix ^ domainSalt);

            ulong s0 = SplitMix64(ref mix);
            ulong s1 = SplitMix64(ref mix);
            ulong s2 = SplitMix64(ref mix);
            ulong s3 = SplitMix64(ref mix);
            if ((s0 | s1 | s2 | s3) == 0UL)
            {
                s0 = 0x9E3779B97F4A7C15UL;
            }

            return new DeterministicRng(new RngStateSnapshot(s0, s1, s2, s3));
        }

        public ulong NextUInt64()
        {
            ulong result = RotateLeft(_s1 * 5UL, 7) * 9UL;
            ulong t = _s1 << 17;

            _s2 ^= _s0;
            _s3 ^= _s1;
            _s1 ^= _s2;
            _s0 ^= _s3;

            _s2 ^= t;
            _s3 = RotateLeft(_s3, 45);

            return result;
        }

        /// <summary>
        /// 返回 [minInclusive, maxExclusive) 范围内的均匀分布整数（使用无偏拒绝采样）。
        /// </summary>
        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "maxExclusive must be greater than minInclusive.");
            }

            ulong range = (ulong)((long)maxExclusive - minInclusive);
            ulong limit = ulong.MaxValue - (ulong.MaxValue % range);
            ulong value;
            do
            {
                value = NextUInt64();
            } while (value >= limit);

            return (int)((long)minInclusive + (long)(value % range));
        }

        /// <summary>
        /// 返回 [0.0, 1.0) 范围内的双精度浮点数（53-bit 精度）。
        /// </summary>
        public double NextDouble()
        {
            return (NextUInt64() >> 11) * (1.0 / (1UL << 53));
        }

        public double NextRange(double minInclusive, double maxExclusive)
        {
            if (maxExclusive < minInclusive)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            }

            return minInclusive + (NextDouble() * (maxExclusive - minInclusive));
        }

        public bool Chance(double probability)
        {
            if (probability <= 0.0) return false;
            if (probability >= 1.0) return true;
            return NextDouble() < probability;
        }

        public T Pick<T>(IReadOnlyList<T> items)
        {
            if (items == null || items.Count == 0)
            {
                throw new ArgumentException("Cannot pick from an empty collection.", nameof(items));
            }

            return items[NextInt(0, items.Count)];
        }

        private static ulong RotateLeft(ulong value, int offset)
        {
            return (value << offset) | (value >> (64 - offset));
        }

        private static ulong SplitMix64(ref ulong state)
        {
            state += 0x9E3779B97F4A7C15UL;
            return SplitMix64Mix(state);
        }

        private static ulong SplitMix64Mix(ulong z)
        {
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}
