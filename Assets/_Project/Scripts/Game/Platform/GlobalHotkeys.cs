using System;
using System.Collections.Generic;

namespace TrainIdle.Game
{
    /// <summary>
    /// The keys that work while another app is in front (Settings ▸ Controls). <see cref="DesktopWidgetWindow"/> reads
    /// them from the settings; here is what the Controls page needs: names, defaults, and who has which keys.
    /// </summary>
    public static class GlobalHotkeys
    {
        public sealed class Entry
        {
            public readonly string Id, Name;
            private readonly Func<WidgetSettings, Hotkey> get;
            private readonly Action<WidgetSettings, Hotkey> set;

            internal Entry(string id, string name, Func<WidgetSettings, Hotkey> getter, Action<WidgetSettings, Hotkey> setter)
            {
                Id = id; Name = name; get = getter; set = setter;
            }

            public Hotkey Get(WidgetSettings s) => get(s) ?? new Hotkey("");
            internal void Put(WidgetSettings s, Hotkey h) => set(s, h);
            public Hotkey Default => get(new WidgetSettings());
            public bool IsDefault(WidgetSettings s) => Same(Get(s), Default);
        }

        public static readonly IReadOnlyList<Entry> All = new[]
        {
            new Entry("show", "Show or hide the game", s => s.hotkeyShowHide, (s, h) => s.hotkeyShowHide = h),
            new Entry("corner", "Corner map", s => s.hotkeyCorner, (s, h) => s.hotkeyCorner = h),
            new Entry("lock", "Click through the game", s => s.hotkeyLock, (s, h) => s.hotkeyLock = h),
            new Entry("top", "Always on top", s => s.hotkeyAlwaysOnTop, (s, h) => s.hotkeyAlwaysOnTop = h),
        };

        private static bool Same(Hotkey a, Hotkey b) => a.IsSet || b.IsSet ? a.SameAs(b) : true;

        /// <summary>The other action with these keys, or null.</summary>
        public static Entry UsedBy(WidgetSettings s, Hotkey h, Entry except)
        {
            foreach (Entry e in All)
                if (e != except && e.Get(s).SameAs(h)) return e;
            return null;
        }

        /// <summary>The action with this single key and no Ctrl, Alt or Shift ("F8"), or null.</summary>
        public static Entry UsedAlone(WidgetSettings s, string key)
        {
            foreach (Entry e in All)
            {
                Hotkey h = e.Get(s);
                if (h.IsSet && !h.HasModifier && string.Equals(h.key, key, StringComparison.OrdinalIgnoreCase)) return e;
            }
            return null;
        }

        /// <summary>Gives the action these keys; another one that has them gets this action's old ones.</summary>
        public static void Set(WidgetSettings s, Entry entry, Hotkey h)
        {
            Hotkey old = entry.Get(s);
            Entry other = UsedBy(s, h, entry);
            if (other != null) other.Put(s, old.Clone());
            entry.Put(s, h.Clone());
        }

        public static void ResetAll(WidgetSettings s)
        {
            foreach (Entry e in All) e.Put(s, e.Default);
        }
    }
}
