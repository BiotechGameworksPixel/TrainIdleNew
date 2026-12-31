using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Core
{
    /// <summary>
    /// Tiny typed publish/subscribe bus so gameplay systems and UI stay decoupled.
    /// Events are structs (see <see cref="GameEvents"/>). A throwing handler never blocks the others.
    /// </summary>
    public static class EventBus
    {
        private static readonly Dictionary<Type, Delegate> Handlers = new Dictionary<Type, Delegate>();

        public static void Subscribe<T>(Action<T> handler) where T : struct
        {
            if (handler == null) return;
            Handlers.TryGetValue(typeof(T), out Delegate existing);
            Handlers[typeof(T)] = Delegate.Combine(existing, handler);
        }

        public static void Unsubscribe<T>(Action<T> handler) where T : struct
        {
            if (handler == null || !Handlers.TryGetValue(typeof(T), out Delegate existing)) return;

            Delegate remaining = Delegate.Remove(existing, handler);
            if (remaining == null) Handlers.Remove(typeof(T));
            else Handlers[typeof(T)] = remaining;
        }

        public static void Publish<T>(T evt) where T : struct
        {
            if (!Handlers.TryGetValue(typeof(T), out Delegate list)) return;

            foreach (Delegate d in list.GetInvocationList())
            {
                try { ((Action<T>)d)(evt); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        public static void Clear() => Handlers.Clear();

        // Keeps editor "enter play mode without domain reload" from leaking subscribers.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => Clear();
    }
}
