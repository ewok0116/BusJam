using System;
using System.Collections.Generic;

namespace BusJam.Core.Events
{
    /// <summary>
    /// Observer pattern: a minimal type-safe publish/subscribe hub.
    /// Publishers do not know who listens; listeners do not know who publishes.
    /// Used for cross-layer communication (logic -> presentation / UI).
    /// </summary>
    public sealed class EventBus
    {
        private readonly Dictionary<Type, Delegate> _handlers = new Dictionary<Type, Delegate>();

        public void Subscribe<T>(Action<T> handler)
        {
            if (handler == null) return;
            var type = typeof(T);
            _handlers.TryGetValue(type, out var existing);
            _handlers[type] = Delegate.Combine(existing, handler);
        }

        public void Unsubscribe<T>(Action<T> handler)
        {
            if (handler == null) return;
            var type = typeof(T);
            if (!_handlers.TryGetValue(type, out var existing)) return;

            var remaining = Delegate.Remove(existing, handler);
            if (remaining == null) _handlers.Remove(type);
            else _handlers[type] = remaining;
        }

        public void Publish<T>(T evt)
        {
            if (_handlers.TryGetValue(typeof(T), out var handler))
            {
                ((Action<T>)handler)?.Invoke(evt);
            }
        }

        public void Clear() => _handlers.Clear();
    }
}
