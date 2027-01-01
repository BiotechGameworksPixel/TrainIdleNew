using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace TrainIdle.Game
{
    /// <summary>
    /// Rebindable in-game shortcuts (Settings ▸ Controls), adapted from WidgetKit. They work while the game has focus;
    /// the global hotkeys (Settings ▸ Hotkeys) are separate and work from any app.
    /// Register once (<see cref="Register"/>), poll with <see cref="WasPressed"/>. Choices live in
    /// <see cref="WidgetSettings.keyBindings"/>; an action without an entry uses its default key.
    /// Esc, F1 (debug menu), F11 (widget ↔ window) and the modifier keys can't be bound. Binding a key that another
    /// action uses swaps the two.
    /// </summary>
    public static class KeyBindings
    {
        private static readonly Dictionary<string, Key> defaults = new Dictionary<string, Key>();
        private static readonly Dictionary<string, string> names = new Dictionary<string, string>();
        private static readonly List<string> order = new List<string>();
        private static Action<bool> captureDone;

        /// <summary>Actions in the order they were registered (the Controls list).</summary>
        public static IReadOnlyList<string> Actions => order;

        /// <summary>The action waiting for a new key (Settings ▸ Controls ▸ Change), or null.</summary>
        public static string CapturingAction { get; private set; }

        public static void Register(string action, Key defaultKey, string displayName = null)
        {
            if (string.IsNullOrEmpty(action)) throw new ArgumentException(nameof(action));
            if (!defaults.ContainsKey(action)) order.Add(action);
            defaults[action] = defaultKey;
            names[action] = displayName ?? action;
        }

        public static string DisplayName(string action) => names.TryGetValue(action, out string n) ? n : action;

        public static Key DefaultKey(string action) => defaults.TryGetValue(action, out Key k) ? k : Key.None;

        /// <summary>Keys with fixed jobs.</summary>
        public static bool IsReserved(Key key) =>
            key == Key.None || key == Key.Escape || key == Key.F1 || key == Key.F11 ||
            key == Key.LeftShift || key == Key.RightShift || key == Key.LeftCtrl || key == Key.RightCtrl ||
            key == Key.LeftAlt || key == Key.RightAlt || key == Key.LeftMeta || key == Key.RightMeta;

        public static Key Get(string action) => Get(WidgetSettingsStore.Current, action);

        public static Key Get(WidgetSettings settings, string action)
        {
            if (settings?.keyBindings != null)
                foreach (KeyBindingEntry e in settings.keyBindings)
                    if (e != null && e.action == action && Enum.TryParse(e.key, out Key k) && (k == Key.None || !IsReserved(k))) return k;
            return DefaultKey(action);
        }

        /// <summary>True on the frame the action's key went down (not while rebinding, capturing a hotkey or typing).</summary>
        public static bool WasPressed(string action)
        {
            if (CapturingAction != null || UI.LineNameField.IsTyping) return false;
            DesktopWidgetWindow w = DesktopWidgetWindow.Instance;
            if (w != null && w.IsCapturingHotkey) return false;
            Keyboard kb = Keyboard.current;
            Key key = Get(action);
            if (kb == null || key == Key.None) return false;
            UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
            if (es != null && es.currentSelectedGameObject != null &&
                es.currentSelectedGameObject.GetComponent<UnityEngine.UI.InputField>() != null) return false;
            return kb[key].wasPressedThisFrame;
        }

        /// <summary>Binds <paramref name="key"/> (Key.None = no key); an action already using it gets this action's old key.</summary>
        public static bool Set(WidgetSettings settings, string action, Key key)
        {
            if (settings == null || (key != Key.None && IsReserved(key))) return false;
            Key old = Get(settings, action);
            if (key != Key.None)
                foreach (string other in order)
                    if (other != action && Get(settings, other) == key) Write(settings, other, old);
            Write(settings, action, key);
            return true;
        }

        public static bool Set(string action, Key key)
        {
            bool ok = false;
            WidgetSettingsStore.Edit(s => ok = Set(s, action, key));
            return ok;
        }

        public static void ResetAll() => WidgetSettingsStore.Edit(s => s.keyBindings.Clear());

        public static void Reset(string action) => WidgetSettingsStore.Edit(s => s.keyBindings.RemoveAll(e => e != null && e.action == action));

        private static void Write(WidgetSettings settings, string action, Key key)
        {
            if (settings.keyBindings == null) settings.keyBindings = new List<KeyBindingEntry>();
            KeyBindingEntry e = settings.keyBindings.Find(x => x != null && x.action == action);
            if (e == null) settings.keyBindings.Add(e = new KeyBindingEntry { action = action });
            e.key = key.ToString();
        }

        // ------------------------------------------------------------------ Rebinding (Settings ▸ Controls ▸ Change)

        /// <summary>The next key pressed becomes <paramref name="action"/>'s key; Esc cancels. <paramref name="done"/> gets true when bound.</summary>
        public static void BeginCapture(string action, Action<bool> done)
        {
            CancelCapture();
            CapturingAction = action;
            captureDone = done;
        }

        public static void CancelCapture()
        {
            if (CapturingAction == null) return;
            Action<bool> d = captureDone;
            CapturingAction = null;
            captureDone = null;
            d?.Invoke(false);
        }

        /// <summary>Call once per frame (the HUD does): finishes a rebind when a key is pressed.</summary>
        public static void Tick()
        {
            if (CapturingAction == null) return;
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame) { CancelCapture(); return; }
            foreach (UnityEngine.InputSystem.Controls.KeyControl k in kb.allKeys)
            {
                if (k == null || !k.wasPressedThisFrame || IsReserved(k.keyCode)) continue;
                string action = CapturingAction;
                Action<bool> d = captureDone;
                CapturingAction = null;
                captureDone = null;
                bool ok = Set(action, k.keyCode);
                d?.Invoke(ok);
                return;
            }
        }

        /// <summary>Short label: "1", "Space", "F2", "I", "—" for none.</summary>
        public static string Label(Key key)
        {
            if (key == Key.None) return "—";
            string s = key.ToString();
            if (s.StartsWith("Digit")) return s.Substring(5);
            if (s.StartsWith("Numpad") && s.Length == 7 && char.IsDigit(s[6])) return "Num " + s[6];
            return s;
        }
    }
}
