using System;
using System.Collections.Generic;
using TrainIdle.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Settings (left rail): four pages on the left, their options on the right. Every change is saved at once
    /// (settings.json, separate from the game save) and applied live by <see cref="DesktopWidgetWindow"/>,
    /// <see cref="WidgetLayoutController"/> and friends. Only what players really change is here; the other fields of
    /// <see cref="WidgetSettings"/> keep their defaults.
    /// </summary>
    public sealed class SettingsPanel : WidgetPanel
    {
        private enum Category { Game, Display, Scenery, Controls }

        private static readonly Category[] Categories = { Category.Game, Category.Display, Category.Scenery, Category.Controls };

        public override WidgetPanelId Id => WidgetPanelId.Settings;
        public override string Title => "Settings";

        private Category category = Category.Game;

        public override string TourTab
        {
            get => category.ToString();
            set
            {
                if (Enum.TryParse(value, out Category c)) Show(c);
            }
        }

        private void Show(Category page)
        {
            StopWaiting();
            category = page;
            if (!IsOpen) return;
            RefreshNow();
            FitNow();
        }

        protected override void Refresh(GameContext ctx, TrainState train)
        {
            RefreshCategories();
            RefreshOptions(ctx);
        }

        private static WidgetSettings S => WidgetSettingsStore.Current;
        private static DesktopWidgetWindow Window => DesktopWidgetWindow.Instance;
        private static bool InEditor => Application.isEditor;

        private void Edit(Action<WidgetSettings> change)
        {
            WidgetSettingsStore.Edit(change);
            RefreshNow();
        }

        private void RefreshCategories()
        {
            if (left == null) return;
            left.SetHeader(null); // the window says it
            left.ShowBar(false);
            left.SetInfo(null);
            left.BeginRows();
            foreach (Category page in Categories)
            {
                Category c = page;
                left.AddRow()
                    .SetText(c.ToString())
                    .SetClick(() => Show(c), opens: false)
                    .SetState(c == category);
            }
            left.EndRows();
            left.HideFootersFrom(0);
        }

        private void RefreshOptions(GameContext ctx)
        {
            if (right == null) return;
            right.SetHeader(null); // the open tab says it
            right.ShowBar(false);
            right.SetInfo(null);
            right.BeginRows();
            switch (category)
            {
                case Category.Game: GameOptions(ctx); break;
                case Category.Display: DisplayOptions(); break;
                case Category.Scenery: SceneryOptions(); break;
                case Category.Controls: ControlsOptions(); break;
            }
            right.EndRows();
            right.HideFootersFrom(0);
        }

        // The names say what most options do. The rest have a tooltip: hold the mouse on the row for a second (UiTooltip).

        // ------------------------------------------------------------------ Game

        private bool showOlder; // the older saves are unfolded

        private void GameOptions(GameContext ctx)
        {
            WidgetSettings s = S;
            Slide("Volume", $"{s.masterVolume}%", null, WidgetSettings.VolumeSteps, s.masterVolume, (st, v) => st.masterVolume = v);
            Toggle("Mute in the background", "Silent while you use another app.",
                s.muteInBackground, (st, v) => st.muteInBackground = v);
            Toggle("Pop-up messages", null, s.toasts, (st, v) => st.toasts = v);
            Toggle("Decisions pop up", "Off: only the Decide button shows.", s.notifyOccurrences, (st, v) => st.notifyOccurrences = v);
            // A problem stays on the row, where you see it.
            right.AddRow().SetText("Start with Windows", !InEditor && Window != null ? Window.StartupError : null)
                .SetTooltip(InEditor ? "Builds only." : null)
                .SetToggle(s.startWithWindows, () => Edit(st => st.startWithWindows = !s.startWithWindows));

            ActionRow("Save", $"The game saves by itself. Last: {(ctx.Saves.LastSaveUtc.HasValue ? WelcomePanel.SaveTime(ctx.Saves.LastSaveUtc.Value.ToLocalTime()) : "never")}.", "Save", () =>
                Toast(ctx.Saves.Save() ? "Game saved." : "Couldn't save the game. Is the disk full?"));
            ReadOlderSaves(ctx);
            ActionRow("Older saves", "Made by themselves while you play.", showOlder ? "Hide" : "Show", () =>
            {
                showOlder = !showOlder;
                RefreshNow();
                FitNow();
            }, older.Count > 0);
            if (showOlder)
                foreach ((SaveBackup file, SaveData data) in older) OlderSaveRow(ctx, file, data);
            SureRow("Start over", "Your game now stays in the older saves.", "Start", () => GameBootstrap.Restart(wipeSave: true));
            SureRow("Reset all settings", "Your game stays as it is.", "Reset", () =>
            {
                WidgetSettingsStore.ResetToDefaults();
                Toast("Settings reset to defaults.");
                RefreshNow();
            });
            ActionRow("Quit", null, "Quit", Application.Quit, !InEditor);
        }

        private const int OlderSavesShown = 5;
        private readonly List<(SaveBackup file, SaveData data)> older = new List<(SaveBackup, SaveData)>();
        private float olderReadAt = -1f;

        /// <summary>Reads the newest backups from disk, at most every few seconds while the page is open.</summary>
        private void ReadOlderSaves(GameContext ctx)
        {
            if (olderReadAt >= 0f && Time.unscaledTime - olderReadAt < 10f) return;
            olderReadAt = Time.unscaledTime;
            older.Clear();
            foreach (SaveBackup b in ctx.Saves.Files.Backups())
            {
                if (older.Count >= OlderSavesShown) break;
                if (SaveSystem.TryRead(b.Path, out SaveData data) == SaveReadStatus.Ok) older.Add((b, data));
            }
        }

        private static string Describe(SaveData d) =>
            (d.info != null && !string.IsNullOrEmpty(d.info.money)
                ? $"${d.info.money} · Lv.{d.info.managerLevel} · {d.info.trainLines} line{(d.info.trainLines == 1 ? "" : "s")}"
                : "From an older version") +
            (d.playedSeconds >= 60d ? $" · {UiFormat.Duration(d.playedSeconds)}" : "");

        private void OlderSaveRow(GameContext ctx, SaveBackup file, SaveData data)
        {
            string load = "load " + file.Path;
            right.AddRow()
                .SetText(WelcomePanel.SaveTime(file.Time), Describe(data))
                .SetButtonA(IsAsking(load) ? "Sure?" : "Load", () =>
                {
                    if (!Sure(load)) return;
                    if (!ctx.Saves.Save()) { Toast("Couldn't save this game first, so nothing was changed."); return; }
                    try { ctx.Saves.Files.Restore(file); } // the game now becomes an older save
                    catch (Exception e) { Toast($"Couldn't load it: {e.Message}"); return; }
                    GameBootstrap.Restart(wipeSave: false, saveFirst: false);
                }, true, IsAsking(load) ? UiButtonStyle.Danger : UiButtonStyle.Secondary);
        }

        // ------------------------------------------------------------------ Display

        private void DisplayOptions()
        {
            WidgetSettings s = S;
            DesktopWidgetWindow w = Window;
            if (InEditor)
                Choice("Desktop preview", w != null && w.ShowSimulatedDesktop ? "On" : "Off",
                    "Editor only: shows or hides the starry stand-in desktop (F11). Builds switch between widget and window here.",
                    () => w?.ToggleOverlayMode(), () => w?.ToggleOverlayMode());
            else
                Choice("Mode", s.displayMode == WidgetDisplayMode.DesktopWidget ? "Desktop widget" : "Window",
                    "On your desktop, or in a normal window (F11).",
                    () => w?.ToggleOverlayMode(), () => w?.ToggleOverlayMode());
            if (w != null && w.Monitors.Count > 1)
            {
                int index = Mathf.Clamp(w.SelectedMonitorIndex(s), 0, w.Monitors.Count - 1);
                Choice("Monitor", w.Monitors[index].Label(index), null, () => w.CycleMonitor(-1), () => w.CycleMonitor(1));
            }
            WidgetLayoutController layout = WidgetLayoutController.Current;
            (int size, bool biggest) = layout != null ? layout.SizeNow() : (s.uiSizePercent, false);
            int NextSize(WidgetSettings st, int dir) => layout != null ? layout.NextSize(st, dir)
                : WidgetSettings.Step(WidgetSettings.UiSizeSteps, st.uiSizePercent, dir);
            Choice("UI size", $"{size}%", biggest ? "The biggest that fits on this screen." : null,
                () => Edit(st => st.uiSizePercent = NextSize(st, -1)),
                () => Edit(st => st.uiSizePercent = NextSize(st, 1)));
            Toggle("Crisp pixels", "Only sizes with perfectly sharp pixels.", s.crispPixels, (st, v) => st.crispPixels = v);
            Choice("Lift", $"{s.liftPixels} px", "Space above the taskbar.",
                () => Edit(st => st.liftPixels = WidgetSettings.Step(WidgetSettings.LiftSteps, st.liftPixels, -1)),
                () => Edit(st => st.liftPixels = WidgetSettings.Step(WidgetSettings.LiftSteps, st.liftPixels, 1)));
            Slide("Opacity", $"{s.opacityPercent}%", null,
                WidgetSettings.OpacitySteps, s.opacityPercent, (st, v) => st.opacityPercent = v);
            Toggle("Always on top", null, s.alwaysOnTop, (st, v) => st.alwaysOnTop = v);
            Toggle("Hide during fullscreen apps", null, s.hideWhenFullscreen, (st, v) => st.hideWhenFullscreen = v);
            Choice("Corner map", !s.cornerMode ? "Off" : s.cornerLeft ? "Left" : "Right", "Only the map, in a corner of the screen.",
                () => StepCorner(-1), () => StepCorner(1));
            ActionRow("Window positions", null, "Reset", () => { Hud?.ResetPanelLayout(); Toast("Windows are back in their places."); });
        }

        /// <summary>Off, left, right.</summary>
        private void StepCorner(int dir) => Edit(st =>
        {
            int now = ((!st.cornerMode ? 0 : st.cornerLeft ? 1 : 2) + dir + 3) % 3;
            st.cornerMode = now > 0;
            if (now > 0) st.cornerLeft = now == 1;
        });

        // ------------------------------------------------------------------ Scenery

        private void SceneryOptions()
        {
            WidgetSettings s = S;
            int skyHeight = s.skyHeightPercent < 0 ? BottomStripWorldView.DefaultSkyHeightInScene : s.skyHeightPercent;
            Slide("Sky height", $"{skyHeight}%", "How far the sky reaches above the train.",
                WidgetSettings.SkyHeightSteps, skyHeight, (st, v) => st.skyHeightPercent = v);
            Cycle("Day and night", DayText(s.dayCycle), DayHint(s.dayCycle), (st, dir) => st.dayCycle = WidgetSettings.Cycle(st.dayCycle, dir));
            Cycle("Weather", s.weather == WeatherLevel.All ? "Everything" : s.weather.ToString(),
                s.weather == WeatherLevel.All ? "Only for the eye." :
                s.weather == WeatherLevel.Gentle ? "No storms." : null,
                (st, dir) => st.weather = WidgetSettings.Cycle(st.weather, dir), s.dayCycle != DayCycle.Painted);
            Toggle("Reduce motion", "No shaking, no lightning.", s.reduceMotion, (st, v) => st.reduceMotion = v);
        }

        public static string DayText(DayCycle d)
        {
            switch (d)
            {
                case DayCycle.MyClock: return "My clock";
                case DayCycle.AlwaysDay: return "Day";
                case DayCycle.AlwaysGolden: return "Golden hour";
                case DayCycle.AlwaysNight: return "Night";
                case DayCycle.Painted: return "Off";
                default: return "Moving";
            }
        }

        private static string DayHint(DayCycle d) =>
            d == DayCycle.MyClock ? "The time on your PC." : d == DayCycle.Painted ? "No weather either." : null;

        // ------------------------------------------------------------------ Controls

        private const string HowToEnd = "Esc keeps the old key, Del leaves it empty.";

        private GlobalHotkeys.Entry waitingHotkey; // which one waits for its keys
        private Hotkey askedHotkey;                // taken by another action: pressed again, the two swap
        private string hotkeyMessage;

        /// <summary>Every action with its keys as caps. A click on them waits for the new ones; the round arrow brings the default back.</summary>
        private void ControlsOptions()
        {
            WidgetHudController.RegisterShortcuts();
            WidgetSettings s = S;
            right.AddRow().SetText("In the game").SetState(true);
            foreach (string action in KeyBindings.Actions)
            {
                string a = action;
                Key key = KeyBindings.Get(a);
                bool waiting = KeyBindings.CapturingAction == a;
                KeyRow(KeyBindings.DisplayName(a), new[] { KeyBindings.Label(key) }, waiting, KeyBindings.CaptureMessage,
                    () =>
                    {
                        StopWaiting();
                        if (!waiting) KeyBindings.BeginCapture(a, RefreshNow);
                        RefreshNow();
                    },
                    key != KeyBindings.DefaultKey(a), () => { StopWaiting(); KeyBindings.Set(a, KeyBindings.DefaultKey(a)); RefreshNow(); });
            }

            right.AddRow().SetText("From any app").SetState(true);
            foreach (GlobalHotkeys.Entry entry in GlobalHotkeys.All)
            {
                GlobalHotkeys.Entry e = entry;
                bool waiting = waitingHotkey == e;
                KeyRow(e.Name, Caps(e.Get(s)), waiting, hotkeyMessage,
                    () =>
                    {
                        StopWaiting();
                        if (!waiting) WaitForHotkey(e);
                        RefreshNow();
                    },
                    !e.IsDefault(s), () => { StopWaiting(); Edit(st => GlobalHotkeys.Set(st, e, e.Default)); });
            }

            SureRow("Reset all keys", null, "Reset", () =>
            {
                StopWaiting();
                Edit(st => { st.keyBindings.Clear(); GlobalHotkeys.ResetAll(st); });
            });
        }

        private void KeyRow(string name, string[] keys, bool waiting, string message, Action click, bool changed, Action reset)
        {
            right.AddRow().SetText(name, waiting ? message ?? HowToEnd : null)
                .SetKeys(waiting ? new[] { "Press a key" } : keys, waiting, click)
                .SetButtonB(changed && !waiting ? "↻" : null, reset)
                .SetState(waiting);
        }

        private static string[] Caps(Hotkey h)
        {
            if (!h.IsSet) return new[] { "—" };
            List<string> keys = new List<string>(4);
            if (h.ctrl) keys.Add("Ctrl");
            if (h.alt) keys.Add("Alt");
            if (h.shift) keys.Add("Shift");
            keys.Add(h.key);
            return keys.ToArray();
        }

        private void WaitForHotkey(GlobalHotkeys.Entry entry)
        {
            DesktopWidgetWindow w = Window;
            if (w == null) return;
            waitingHotkey = entry;
            if (hotkeyMessage == null) hotkeyMessage = "Together with Ctrl, Alt or Shift. " + HowToEnd;
            w.BeginHotkeyCapture(h => HotkeyPressed(entry, h));
        }

        /// <summary>Null = Esc; no key in it = Delete.</summary>
        private void HotkeyPressed(GlobalHotkeys.Entry entry, Hotkey h)
        {
            if (waitingHotkey != entry) return; // stopped from here
            string taken = h != null && h.IsSet ? Taken(entry, h) : null;
            if (taken != null)
            {
                hotkeyMessage = taken;
                WaitForHotkey(entry);
                RefreshNow();
                return;
            }
            ForgetHotkey();
            if (h != null) Edit(st => GlobalHotkeys.Set(st, entry, h));
            else RefreshNow();
        }

        /// <summary>What to say when these keys belong to something else. Null = they can be used.</summary>
        private string Taken(GlobalHotkeys.Entry entry, Hotkey h)
        {
            if (!h.HasModifier && Enum.TryParse(h.key, out Key alone))
            {
                askedHotkey = null;
                if (KeyBindings.IsReserved(alone)) return $"{h.key} can't be used.";
                string action = KeyBindings.UsedBy(S, alone, null);
                if (action != null) return $"{h.key} is taken: {KeyBindings.DisplayName(action)}.";
            }
            GlobalHotkeys.Entry other = GlobalHotkeys.UsedBy(S, h, entry);
            if (other == null || h.SameAs(askedHotkey)) return null;
            askedHotkey = h;
            return $"{h} is taken: {other.Name}. Press it again to swap.";
        }

        private void ForgetHotkey()
        {
            waitingHotkey = null;
            askedHotkey = null;
            hotkeyMessage = null;
        }

        /// <summary>No action waits for a key any more; nothing changes.</summary>
        private void StopWaiting()
        {
            KeyBindings.CancelCapture();
            if (waitingHotkey == null) return;
            ForgetHotkey();
            if (Window != null && Window.IsCapturingHotkey) Window.CancelHotkeyCapture();
        }

        protected override void OnClosed()
        {
            StopWaiting();
            showOlder = false;
        }

        // ------------------------------------------------------------------ Row helpers (desc = the tooltip, null = none)

        /// <summary>Checkbox.</summary>
        private void Toggle(string title, string desc, bool value, Action<WidgetSettings, bool> set)
        {
            right.AddRow().SetText(title).SetTooltip(desc)
                .SetToggle(value, () => Edit(st => set(st, !value)));
        }

        /// <summary>Arrows around the value.</summary>
        private void Choice(string title, string value, string desc, Action down, Action up, bool enabled = true)
        {
            right.AddRow().SetText(title).SetTooltip(desc)
                .SetChoice(value, () => { down(); RefreshNow(); }, () => { up(); RefreshNow(); }, enabled)
                .SetState(false, !enabled);
        }

        /// <summary>Arrows through a short list of options; <paramref name="step"/> gets −1 or +1.</summary>
        private void Cycle(string title, string value, string desc, Action<WidgetSettings, int> step, bool enabled = true) =>
            Choice(title, value, desc, () => Edit(st => step(st, -1)), () => Edit(st => step(st, 1)), enabled);

        /// <summary>Slider that stops at each of the setting's steps.</summary>
        private void Slide(string title, string value, string desc, int[] steps, int current, Action<WidgetSettings, int> set)
        {
            int at = Array.IndexOf(steps, WidgetSettings.Step(steps, current, 0));
            right.AddRow().SetText(title).SetTooltip(desc)
                .SetSlider(value, at, steps.Length, i => { if (steps[i] != current) Edit(st => set(st, steps[i])); });
        }

        private void ActionRow(string title, string desc, string button, Action onClick, bool enabled = true)
        {
            right.AddRow().SetText(title).SetTooltip(desc)
                .SetButtonA(button, () => { onClick?.Invoke(); RefreshNow(); }, enabled, UiButtonStyle.Secondary)
                .SetState(false, !enabled);
        }

        /// <summary>A button that wants a second click.</summary>
        private void SureRow(string title, string desc, string button, Action onClick)
        {
            bool asking = IsAsking(title);
            right.AddRow().SetText(title).SetTooltip(desc)
                .SetButtonA(asking ? "Sure?" : button, () => { if (Sure(title)) onClick(); }, true,
                    asking ? UiButtonStyle.Danger : UiButtonStyle.Secondary);
        }
    }
}
