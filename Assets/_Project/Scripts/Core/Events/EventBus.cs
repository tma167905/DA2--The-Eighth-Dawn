using System;
using System.Collections.Generic;

namespace SevenDays.Core
{
    /// <summary>
    /// Event bus nhẹ, theo kiểu (type-keyed). Không static: instance được tạo ở Bootstrap và
    /// truyền cho nơi cần (tránh singleton). Tầng dưới → tầng trên liên lạc bằng event.
    /// Gỡ đăng ký an toàn khi đang Publish.
    /// </summary>
    public sealed class EventBus
    {
        readonly Dictionary<Type, List<Delegate>> _handlers = new Dictionary<Type, List<Delegate>>();

        public IDisposable Subscribe<T>(Action<T> handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            var type = typeof(T);
            if (!_handlers.TryGetValue(type, out var list))
            {
                list = new List<Delegate>();
                _handlers[type] = list;
            }
            list.Add(handler);
            return new Subscription(() => Unsubscribe(type, handler));
        }

        public void Publish<T>(T evt)
        {
            if (!_handlers.TryGetValue(typeof(T), out var list) || list.Count == 0) return;
            var snapshot = list.ToArray(); // cho phép (un)subscribe trong handler
            for (int i = 0; i < snapshot.Length; i++)
            {
                ((Action<T>)snapshot[i]).Invoke(evt);
            }
        }

        public int HandlerCount<T>() => _handlers.TryGetValue(typeof(T), out var l) ? l.Count : 0;

        void Unsubscribe(Type type, Delegate handler)
        {
            if (_handlers.TryGetValue(type, out var list)) list.Remove(handler);
        }

        sealed class Subscription : IDisposable
        {
            Action _dispose;
            public Subscription(Action dispose) { _dispose = dispose; }
            public void Dispose() { _dispose?.Invoke(); _dispose = null; }
        }
    }
}
