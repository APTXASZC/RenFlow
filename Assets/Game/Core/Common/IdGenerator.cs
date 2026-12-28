using System;
using System.Collections.Generic;

namespace Nindoryu.Core.Common
{
    /// <summary>
    /// 确定性实体 ID 分配器，按 EntityKind 维护单调递增计数器并支持快照还原。
    /// </summary>
    public sealed class IdGenerator
    {
        private readonly Dictionary<EntityKind, long> _counters = new Dictionary<EntityKind, long>();

        public EntityId Next(EntityKind kind)
        {
            if (kind == EntityKind.None)
            {
                throw new ArgumentException("Cannot allocate EntityId for EntityKind.None.", nameof(kind));
            }

            long nextValue = 1;
            if (_counters.TryGetValue(kind, out long current))
            {
                nextValue = current + 1;
            }

            _counters[kind] = nextValue;
            return new EntityId(kind, nextValue);
        }

        public long GetCurrentSequence(EntityKind kind)
        {
            return _counters.TryGetValue(kind, out long current) ? current : 0;
        }

        public Dictionary<EntityKind, long> ExportCounters()
        {
            return new Dictionary<EntityKind, long>(_counters);
        }

        public void RestoreCounters(IReadOnlyDictionary<EntityKind, long> counters)
        {
            _counters.Clear();
            if (counters == null)
            {
                return;
            }

            foreach (KeyValuePair<EntityKind, long> pair in counters)
            {
                if (pair.Key != EntityKind.None && pair.Value > 0)
                {
                    _counters[pair.Key] = pair.Value;
                }
            }
        }
    }
}
