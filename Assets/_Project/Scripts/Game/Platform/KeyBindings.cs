using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TrainIdle.Game
{
    /// <summary>
    /// Rebindable in-game shortcuts (Settings ▸ Controls), adapted from WidgetKit. They work while the game has focus;
    /// the <see cref="GlobalHotkeys"/> on the same page work from any app.
    /// Register once (<see cref="Register"/>), poll with <see cref="WasPressed"/>. Choices live in
    /// <see cref="WidgetSettings.keyBindings"/>; an action without an entry uses its default key.
    /// Esc, Delete (empties an action while rebinding), F1 (debug menu), F11 (widget ↔ window) and the modifier keys can't
    /// be bound. A key that another action has is asked about first; pressing it again swaps the two.
    /// </summary>
    public static class KeyBindings
    {
        private static readonly Dictionary<string, Key> defaults = new Dictionary<string, Key>();
        private static readonly Dictionary<string, string> names = new Dictionary<string, string>();
        private static readonly List<string> order = new List<string>();
        private static Action captureChanged;
        private static Key askedAbout;
        private static int captureEndedFrame = -1;

        /// <summary>Actions in the order they were registered (the Controls list).</summary>
        public static IReadOnlyList<string> Actions => order;

        /// <summary>The action waiting for a new key (Settings ▸ Controls), or null.</summary>
        public static string CapturingAction { get; private set; }

        /// <summary>Why the last key wasn't taken, while still waiting. Null = nothing to say.</summary>
        public static string CaptureMessage { get; private set; }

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
            key == Key.None || key == Key.Escape || key == Key.Delete || key == Key.F1 || key == Key.F11 || IsModifier(key);

        private static bool IsModifier(Key key) =>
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

        /// <summary>True on the frame the action's key went down (not while rebinding or typing, nor as part of Ctrl / Alt / Shift + key).</summary>
        public static bool WasPressed(string action)
        {
            if (CapturingAction != null || captureEndedFrame == Time.frameCount || UI.LineNameField.IsTyping) return false;
            DesktopWidgetWindow w = DesktopWidgetWindow.Instance;
            if (w != null && w.HotkeyCaptureBusy) return false;
            Keyboard kb = Keyboard.current;
            Key key = Get(action);
            if (kb == null || key == Key.None) return false;
            UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
            if (es != null && es.currentSelectedGameObject != null &&
                es.currentSelectedGameObject.GetComponent<UnityEngine.UI.InputField>() != null) return false;
            return kb[key].wasPressedThisFrame && !kb.ctrlKey.isPressed && !kb.altKey.isPressed && !kb.shiftKey.isPressed;
        }

        /// <summary>The other action with this key, or null.</summary>
        public static string UsedBy(WidgetSettings settings, Key key, string except)
        {
            if (key == Key.None) return null;
            foreach (string other in order)
                if (other != except && Get(settings, other) == key) return other;
            return null;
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

        private static void Write(WidgetSettings settings, string action, Key key)
        {
            if (settings.keyBindings == null) settings.keyBindings = new List<KeyBindingEntry>();
            settings.keyBindings.RemoveAll(x => x != null && x.action == action);
            if (key != DefaultKey(action)) settings.keyBindings.Add(new KeyBindingEntry { action = action, key = key.ToString() });
        }

        // ------------------------------------------------------------------ Rebinding (Settings ▸ Controls)

        /// <summary>The next key pressed becomes <paramref name="action"/>'s key; Esc cancels, Delete leaves it without one. <paramref name="changed"/> is called when something about it changed, also the end.</summary>
        public static void BeginCapture(string action, Action changed)
        {
            CancelCapture();
            CapturingAction = action;
            captureChanged = changed;
            CaptureMessage = null;
            askedAbout = Key.None;
        }

        public static void CancelCapture()
        {
            if (CapturingAction != null) EndCapture();
        }

        private static void EndCapture()
        {
            Action changed = captureChanged;
            CapturingAction = null;
            captureChanged = null;
            CaptureMessage = null;
            captureEndedFrame = Time.frameCount;
            changed?.Invoke();
        }

        /// <summary>Call once per frame (the HUD does): hands the key that goes down to the action that waits.</summary>
        public static void Tick()
        {
            if (CapturingAction == null) return;
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            foreach (UnityEngine.InputSystem.Controls.KeyControl k in kb.allKeys)
            {
                if (k == null || !k.wasPressedThisFrame || IsModifier(k.keyCode)) continue;
                CapturePress(k.keyCode);
                return;
            }
        }

        /// <summary>A key went down while an action waits for one.</summary>
        public static void CapturePress(Key key)
        {
            if (CapturingAction == null || key == Key.None || IsModifier(key)) return;
            if (key == Key.Escape) { EndCapture(); return; }
            if (key == Key.Delete) { Set(CapturingAction, Key.None); EndCapture(); return; }
            if (key == Key.F11) { Say("F11 switches between widget and window.", Key.None); return; }
            if (IsReserved(key)) { Say($"{Label(key)} can't be used.", Key.None); return; }
            GlobalHotkeys.Entry global = GlobalHotkeys.UsedAlone(WidgetSettingsStore.Current, key.ToString());
            if (global != null) { Say($"{Label(key)} is taken: {global.Name}.", Key.None); return; }
            string other = UsedBy(WidgetSettingsStore.Current, key, CapturingAction);
            if (other != null && askedAbout != key) { Say($"{Label(key)} is taken: {DisplayName(other)}. Press it again to swap.", key); return; }
            Set(CapturingAction, key);
            EndCapture();
        }

        private static void Say(string message, Key asked)
        {
            CaptureMessage = message;
            askedAbout = asked;
            captureChanged?.Invoke();
        }

        // ------------------------------------------------------------------ Names

        /// <summary>What stands on the key: "1", "Space", "F2", "Page Up", "Ş" on a Turkish keyboard, "—" for none.</summary>
        public static string Label(Key key)
        {
            if (key == Key.None) return "—";
            string s = key.ToString();
            if (s.StartsWith("Digit")) return s.Substring(5);
            if (s.StartsWith("Numpad")) return "Num " + Spaced(s.Substring(6));
            Keyboard kb = Keyboard.current;
            string printed = kb != null && !IsReserved(key) ? kb[key].displayName : null;
            if (printed != null && printed.Length == 1 && CanShow(printed[0]))
                return printed[0] >= 'a' && printed[0] <= 'z' ? printed.ToUpperInvariant() : printed;
            return Spaced(s);
        }

        /// <summary>Signs the pixel fonts have.</summary>
        private static bool CanShow(char c) => (c > ' ' && c <= '~') || "ÇĞİÖŞÜçğıöşü".IndexOf(c) >= 0;

        /// <summary>"PageUp" → "Page Up".</summary>
        private static string Spaced(string s)
        {
            StringBuilder b = new StringBuilder(s.Length + 2);
            for (int i = 0; i < s.Length; i++)
            {
                if (i > 0 && char.IsUpper(s[i]) && char.IsLower(s[i - 1])) b.Append(' ');
                b.Append(s[i]);
            }
            return b.ToString();
        }
    }
}
