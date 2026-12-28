using System;
using System.Collections.Generic;

namespace Nindoryu.Core.GameTime
{
    /// <summary>
    /// 确定性分级 Tick 调度器：按日推进时间，逢月初触发 Monthly，逢年初触发 Yearly。
    /// </summary>
    public sealed class TickScheduler
    {
        private sealed class ListenerEntry : IComparable<ListenerEntry>
        {
            public readonly ITickListener Listener;
            public readonly long RegistrationIndex;

            public ListenerEntry(ITickListener listener, long registrationIndex)
            {
                Listener = listener;
                RegistrationIndex = registrationIndex;
            }

            public int CompareTo(ListenerEntry other)
            {
                int orderCompare = Listener.Order.CompareTo(other.Listener.Order);
                if (orderCompare != 0)
                {
                    return orderCompare;
                }

                return RegistrationIndex.CompareTo(other.RegistrationIndex);
            }
        }

        private readonly List<ListenerEntry> _dailyListeners = new List<ListenerEntry>();
        private readonly List<ListenerEntry> _monthlyListeners = new List<ListenerEntry>();
        private readonly List<ListenerEntry> _yearlyListeners = new List<ListenerEntry>();
        private long _registrationCounter;

        public GameDate CurrentDate { get; private set; }

        public TickScheduler(GameDate initialDate)
        {
            CurrentDate = initialDate;
        }

        public void SetCurrentDate(GameDate date)
        {
            CurrentDate = date;
        }

        public void Register(ITickListener listener)
        {
            if (listener == null)
            {
                throw new ArgumentNullException(nameof(listener));
            }

            List<ListenerEntry> bucket = GetBucket(listener.Granularity);
            for (int i = 0; i < bucket.Count; i++)
            {
                if (ReferenceEquals(bucket[i].Listener, listener))
                {
                    return;
                }
            }

            bucket.Add(new ListenerEntry(listener, ++_registrationCounter));
            bucket.Sort();
        }

        public void Unregister(ITickListener listener)
        {
            if (listener == null)
            {
                return;
            }

            List<ListenerEntry> bucket = GetBucket(listener.Granularity);
            for (int i = bucket.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(bucket[i].Listener, listener))
                {
                    bucket.RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// 向前推进指定天数。每日依次触发 Daily -> (如逢月初)Monthly -> (如逢年初)Yearly。
        /// </summary>
        public void AdvanceDays(int days)
        {
            if (days < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(days), "Days to advance cannot be negative.");
            }

            for (int i = 0; i < days; i++)
            {
                CurrentDate = CurrentDate.AddDays(1);
                DispatchBucket(_dailyListeners, CurrentDate);

                if (CurrentDate.IsMonthStart)
                {
                    DispatchBucket(_monthlyListeners, CurrentDate);
                }

                if (CurrentDate.IsYearStart)
                {
                    DispatchBucket(_yearlyListeners, CurrentDate);
                }
            }
        }

        private List<ListenerEntry> GetBucket(TickGranularity granularity)
        {
            switch (granularity)
            {
                case TickGranularity.Daily: return _dailyListeners;
                case TickGranularity.Monthly: return _monthlyListeners;
                case TickGranularity.Yearly: return _yearlyListeners;
                default: throw new ArgumentOutOfRangeException(nameof(granularity));
            }
        }

        private static void DispatchBucket(List<ListenerEntry> bucket, GameDate date)
        {
            if (bucket.Count == 0)
            {
                return;
            }

            // 快照复制以允许回调内安全增删监听器
            ListenerEntry[] snapshot = bucket.ToArray();
            for (int i = 0; i < snapshot.Length; i++)
            {
                snapshot[i].Listener.OnTick(date);
            }
        }
    }
}
