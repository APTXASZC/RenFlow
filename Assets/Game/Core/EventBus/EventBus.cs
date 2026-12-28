using System;
using System.Collections.Generic;

namespace Nindoryu.Core.EventBus
{
    /// <summary>
    /// 领域与模拟事件基础接口。
    /// </summary>
    public interface IGameEvent
    {
        long OccurredDay { get; }
    }

    /// <summary>
    /// 强类型同步事件总线接口。
    /// </summary>
    public interface IEventBus
    {
        IDisposable Subscribe<TEvent>(Action<TEvent> handler) where TEvent : IGameEvent;
        void Unsubscribe<TEvent>(Action<TEvent> handler) where TEvent : IGameEvent;
        void Publish<TEvent>(TEvent gameEvent) where TEvent : IGameEvent;
    }

    /// <summary>
    /// 按注册顺序同步分发的强类型事件总线，支持发布期间安全取消订阅。
    /// </summary>
    public sealed class EventBus : IEventBus
    {
        private sealed class SubscriptionToken<TEvent> : IDisposable where TEvent : IGameEvent
        {
            private EventBus _bus;
            private Action<TEvent> _handler;

            public SubscriptionToken(EventBus bus, Action<TEvent> handler)
            {
                _bus = bus;
                _handler = handler;
            }

            public void Dispose()
            {
                if (_bus != null && _handler != null)
                {
                    _bus.Unsubscribe(_handler);
                    _bus = null;
                    _handler = null;
                }
            }
        }

        private readonly Dictionary<Type, List<Delegate>> _handlers = new Dictionary<Type, List<Delegate>>();

        public IDisposable Subscribe<TEvent>(Action<TEvent> handler) where TEvent : IGameEvent
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            Type eventType = typeof(TEvent);
            if (!_handlers.TryGetValue(eventType, out List<Delegate> list))
            {
                list = new List<Delegate>();
                _handlers[eventType] = list;
            }

            if (!list.Contains(handler))
            {
                list.Add(handler);
            }

            return new SubscriptionToken<TEvent>(this, handler);
        }

        public void Unsubscribe<TEvent>(Action<TEvent> handler) where TEvent : IGameEvent
        {
            if (handler == null)
            {
                return;
            }

            Type eventType = typeof(TEvent);
            if (_handlers.TryGetValue(eventType, out List<Delegate> list))
            {
                list.Remove(handler);
                if (list.Count == 0)
                {
                    _handlers.Remove(eventType);
                }
            }
        }

        public void Publish<TEvent>(TEvent gameEvent) where TEvent : IGameEvent
        {
            if (gameEvent == null)
            {
                throw new ArgumentNullException(nameof(gameEvent));
            }

            Type eventType = typeof(TEvent);
            if (!_handlers.TryGetValue(eventType, out List<Delegate> list) || list.Count == 0)
            {
                return;
            }

            Delegate[] snapshot = list.ToArray();
            for (int i = 0; i < snapshot.Length; i++)
            {
                ((Action<TEvent>)snapshot[i]).Invoke(gameEvent);
            }
        }
    }
}
