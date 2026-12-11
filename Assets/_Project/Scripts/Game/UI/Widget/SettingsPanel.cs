using System;
using System.IO;
using TrainIdle.Core;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Settings (left rail): categories on the left, their options on the right. Every change is saved at once
    /// (settings.json, separate from the game save) and applied live by <see cref="DesktopWidgetWindow"/>,
    /// <see cref="WidgetLayoutController"/> and friends.
    /// </summary>
    public sealed class SettingsPanel : WidgetPanel
    {
        private enum Category { Window, SizeAndPosition, Look, Notifications, Performance, Audio, Game, Hotkeys, Data }

        private static readonly (Category id, string title, string info)[] Categories =
        {
            (Category.Window, "Window", "How the widget sits on your desktop."),
            (Category.SizeAndPosition, "Size & position", "How big the widget is and where it sits along the bottom of the screen."),
            (Category.Look, "Look", "Transparency, fading and how lively the scenery is."),
            (Category.Notifications, "Notifications", "Messages in the widget and from Windows."),
            (Category.Performance, "Performance", "The widget lowers its frame rate when you're not using it, to save power."),
            (Category.Audio, "Audio", "Master volume applies now; music and effect volumes are kept for when audio arrives."),
            (Category.Game, "Game", "Numbers and saving."),
            (Category.Hotkeys, "Hotkeys", "These work even while another app is focused."),
            (Category.Data, "Data", "Your save file and settings."),
        };

        public override WidgetPanelId Id => WidgetPanelId.Settings;
        public override string Title => "Settings";

        private Category category = Category.Window;
        private float resetArmedUntil = -1f;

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

        // ------------------------------------------------------------------ Categories

        private void RefreshCategories()
        {
            if (left == null) return;
            left.SetHeader("Settings");
            left.ShowBar(false);
            left.SetInfo("Changes are saved right away.");
            left.BeginRows();
            foreach ((Category id, string title, string _) in Categories)
            {
                Category c = id;
                bool on = c == category;
                left.AddRow()
                    .SetText(title, Summary(c))
                    .SetButtonA(on ? "Open" : "Show", () => { category = c; RefreshNow(); }, true, on ? UiButtonStyle.Accent : UiButtonStyle.Secondary)
                    .SetState(on);
            }
            left.EndRows();
            left.HideFootersFrom(0);
        }

        private static string Summary(Category c)
        {
            WidgetSettings s = S;
            switch (c)
            {
                case Category.Window:
                    return $"{(s.displayMode == WidgetDisplayMode.DesktopWidget ? "Desktop widget" : "Window")}{(s.alwaysOnTop ? ", on top" : "")}{(s.locked ? ", locked" : "")}";
                case Category.SizeAndPosition: return $"{s.uiSizePercent}% size, {s.widthPercent}% wide";
                case Category.Look: return $"{s.opacityPercent}% opaque{(s.fadeWhenIdle ? ", fades" : "")}, motion {s.backgroundMotion}";
                case Category.Notifications: return s.toasts ? "Messages on" : "Messages off";
                case Category.Performance: return $"{Fps(s.activeFps)} / {Fps(s.idleFps)} when idle";
                case Category.Audio: return $"Master {s.masterVolume}%";
                case Category.Game: return $"{NotationExample(s.numberFormat)}, autosave {s.autosaveSeconds}s";
                case Category.Hotkeys: return s.globalHotkeys ? "Ctrl+Alt+W / L / T" : "Off";
                case Category.Data: return "Save, backup, reset";
                default: return "";
            }
        }

        // ------------------------------------------------------------------ Options

        private void RefreshOptions(GameContext ctx)
        {
            if (right == null) return;
            (Category _, string title, string info) = Array.Find(Categories, c => c.id == category);
            right.SetHeader(title);
            right.ShowBar(false);
            right.SetInfo(info);
            right.BeginRows();
            switch (category)
            {
                case Category.Window: WindowOptions(); break;
                case Category.SizeAndPosition: SizeOptions(); break;
                case Category.Look: LookOptions(); break;
                case Category.Notifications: NotificationOptions(); break;
                case Category.Performance: PerformanceOptions(); break;
                case Category.Audio: AudioOptions(); break;
                case Category.Game: GameOptions(ctx); break;
                case Category.Hotkeys: HotkeyOptions(); break;
                case Category.Data: DataOptions(ctx); break;
            }
            right.EndRows();
            right.HideFootersFrom(0);
        }

        private void WindowOptions()
        {
            WidgetSettings s = S;
            DesktopWidgetWindow w = Window;
            bool widget = s.displayMode == WidgetDisplayMode.DesktopWidget;
            ActionRow(InEditor ? $"Desktop preview: {(w != null && w.ShowSimulatedDesktop ? "on" : "off")}" : $"Mode: {(widget ? "Desktop widget" : "Window")}",
                InEditor ? "Editor: shows / hides the starry stand-in desktop (F11). Builds switch widget ↔ window here."
                         : "Widget: transparent, above the taskbar, clicks pass through. Window: a normal window (F11).",
                "Switch", () => w?.ToggleOverlayMode());
            Toggle("Always on top", "Stay above other windows (Ctrl+Alt+T).", s.alwaysOnTop, (st, v) => st.alwaysOnTop = v);
            ActionRow("Hide the widget", s.trayIcon ? "Back with the tray icon or Ctrl+Alt+W." : "Back from the taskbar or Ctrl+Alt+W.",
                "Hide", () => w?.Hide());
            Toggle("Lock (click-through)", "Clicks go to your desktop everywhere except the small window buttons (Ctrl+Alt+L).",
                s.locked, (st, v) => st.locked = v);
            Toggle("Window buttons", "Hide / lock / pin buttons above the left rail.", s.showWindowControls, (st, v) => st.showWindowControls = v);
            Toggle("Tray icon", "Icon next to the clock: click to show / hide, right-click for a menu.", s.trayIcon, (st, v) => st.trayIcon = v);
            Toggle("Hide to the tray", "Hiding removes the widget from the taskbar too (needs the tray icon).", s.minimizeToTray,
                (st, v) => st.minimizeToTray = v, s.trayIcon);
            Toggle("Taskbar button", s.trayIcon ? "Show the game in the taskbar and Alt+Tab." : "Always on without the tray icon.",
                s.showInTaskbar, (st, v) => st.showInTaskbar = v, s.trayIcon);
            string startNote = InEditor ? "Builds only." : (w != null && !string.IsNullOrEmpty(w.StartupError) ? w.StartupError : "Starts when you sign in to Windows.");
            Toggle("Start with Windows", startNote, s.startWithWindows, (st, v) => st.startWithWindows = v);
            Toggle("Start hidden at sign-in", "When started by Windows, wait in the tray until you open it.", s.startHiddenOnLogin,
                (st, v) => st.startHiddenOnLogin = v, s.startWithWindows);
            if (w != null)
            {
                int count = w.Monitors.Count;
                int index = w.SelectedMonitorIndex(s);
                string label = count > 0 ? w.Monitors[Mathf.Clamp(index, 0, count - 1)].Label(index) : "Main";
                Stepper($"Monitor: {label}", count > 1 ? $"{count} monitors found." : "Only one monitor found.",
                    () => w.CycleMonitor(-1), () => w.CycleMonitor(1), count > 1);
            }
        }

        private void SizeOptions()
        {
            WidgetSettings s = S;
            WidgetLayoutController layout = WidgetLayoutController.Current;
            ActionRow($"Size based on: {(s.scaleBasis == WidgetScaleBasis.WindowsScaling ? "Windows scaling" : "Screen height")}",
                s.scaleBasis == WidgetScaleBasis.WindowsScaling ? "100% follows Windows display scaling, like other apps."
                                                                : "100% = the same share of the screen on every monitor.",
                "Change", () => Edit(st => st.scaleBasis = WidgetSettings.Cycle(st.scaleBasis)));
            Stepper($"UI size: {s.uiSizePercent}%", layout != null ? layout.DescribeScale() : "",
                () => Edit(st => st.uiSizePercent = WidgetSettings.Step(WidgetSettings.UiSizeSteps, st.uiSizePercent, -1)),
                () => Edit(st => st.uiSizePercent = WidgetSettings.Step(WidgetSettings.UiSizeSteps, st.uiSizePercent, 1)));
            Toggle("Crisp pixels", "Rounds the size to whole / half steps so pixel art stays sharp.", s.crispPixels, (st, v) => st.crispPixels = v);
            Stepper($"Width: {s.widthPercent}%", "Of the screen width (never narrower than the controls need).",
                () => Edit(st => st.widthPercent = WidgetSettings.Step(WidgetSettings.WidthSteps, st.widthPercent, -1)),
                () => Edit(st => st.widthPercent = WidgetSettings.Step(WidgetSettings.WidthSteps, st.widthPercent, 1)));
            ActionRow($"Alignment: {s.alignment}", s.widthPercent < 100 ? "Where the narrower widget sits." : "Used when the width is under 100%.",
                "Change", () => Edit(st => st.alignment = WidgetSettings.Cycle(st.alignment)), s.widthPercent < 100);
            Stepper($"Lift: {s.liftPixels} px", "Space between the taskbar and the widget.",
                () => Edit(st => st.liftPixels = WidgetSettings.Step(WidgetSettings.LiftSteps, st.liftPixels, -1)),
                () => Edit(st => st.liftPixels = WidgetSettings.Step(WidgetSettings.LiftSteps, st.liftPixels, 1)));
            ActionRow("Reset size & position", "100% size, full width, centered, no lift.", "Reset", () => Edit(st =>
            {
                st.scaleBasis = WidgetScaleBasis.WindowsScaling; st.uiSizePercent = 100; st.crispPixels = true;
                st.widthPercent = 100; st.alignment = WidgetAlignment.Center; st.liftPixels = 0;
            }));
        }

        private void LookOptions()
        {
            WidgetSettings s = S;
            Stepper($"Opacity: {s.opacityPercent}%", "How see-through the whole widget is.",
                () => Edit(st => st.opacityPercent = WidgetSettings.Step(WidgetSettings.OpacitySteps, st.opacityPercent, -1)),
                () => Edit(st => st.opacityPercent = WidgetSettings.Step(WidgetSettings.OpacitySteps, st.opacityPercent, 1)));
            Toggle("Fade when idle", "Becomes see-through when the mouse is elsewhere; full again when you point at it.",
                s.fadeWhenIdle, (st, v) => st.fadeWhenIdle = v);
            Stepper($"Idle opacity: {s.idleOpacityPercent}%", "How faded it gets.",
                () => Edit(st => st.idleOpacityPercent = WidgetSettings.Step(WidgetSettings.OpacitySteps, st.idleOpacityPercent, -1)),
                () => Edit(st => st.idleOpacityPercent = WidgetSettings.Step(WidgetSettings.OpacitySteps, st.idleOpacityPercent, 1)), s.fadeWhenIdle);
            Stepper($"Fade after: {s.idleDelaySeconds} s", "Time without the mouse on the widget.",
                () => Edit(st => st.idleDelaySeconds = WidgetSettings.Step(WidgetSettings.IdleDelaySteps, st.idleDelaySeconds, -1)),
                () => Edit(st => st.idleDelaySeconds = WidgetSettings.Step(WidgetSettings.IdleDelaySteps, st.idleDelaySeconds, 1)), s.fadeWhenIdle);
            ActionRow($"Scenery motion: {s.backgroundMotion}",
                s.backgroundMotion == BackgroundMotion.Full ? "The landscape moves with the train." :
                s.backgroundMotion == BackgroundMotion.Calm ? "Slower background, less distracting." : "Still background; the train and rails still move.",
                "Change", () => Edit(st => st.backgroundMotion = WidgetSettings.Cycle(st.backgroundMotion)));
        }

        private void NotificationOptions()
        {
            WidgetSettings s = S;
            Toggle("Pop-up messages", "Short messages above the strip (arrivals, research, level-ups).", s.toasts, (st, v) => st.toasts = v);
            Stepper($"Message time: {s.toastSeconds:0.#} s", "How long they stay.",
                () => Edit(st => st.toastSeconds = WidgetSettings.Step(WidgetSettings.ToastSecondsSteps, st.toastSeconds, -1)),
                () => Edit(st => st.toastSeconds = WidgetSettings.Step(WidgetSettings.ToastSecondsSteps, st.toastSeconds, 1)), s.toasts);
            Toggle("Windows notifications", "While the widget is hidden (at most one every 15 s). Needs the tray icon.",
                s.windowsNotificationsWhenHidden, (st, v) => st.windowsNotificationsWhenHidden = v, s.trayIcon);
            Toggle("Flash the taskbar", "When a train needs attention and you're in another app.",
                s.flashTaskbarOnAttention, (st, v) => st.flashTaskbarOnAttention = v);
        }

        private void PerformanceOptions()
        {
            WidgetSettings s = S;
            Stepper($"While in use: {Fps(s.activeFps)}", "When the mouse is on the widget or a panel is open.",
                () => Edit(st => st.activeFps = WidgetSettings.Step(WidgetSettings.ActiveFpsSteps, st.activeFps, -1)),
                () => Edit(st => st.activeFps = WidgetSettings.Step(WidgetSettings.ActiveFpsSteps, st.activeFps, 1)));
            Stepper($"When idle: {Fps(s.idleFps)}", "Mouse elsewhere. Hidden: 10 fps at most.",
                () => Edit(st => st.idleFps = WidgetSettings.Step(WidgetSettings.IdleFpsSteps, st.idleFps, -1)),
                () => Edit(st => st.idleFps = WidgetSettings.Step(WidgetSettings.IdleFpsSteps, st.idleFps, 1)));
            right.AddRow().SetText($"Now: {Application.targetFrameRate} fps target", "The game keeps running at full speed whatever the frame rate.");
        }

        private void AudioOptions()
        {
            WidgetSettings s = S;
            Volume("Master", s.masterVolume, (st, v) => st.masterVolume = v);
            Volume("Music", s.musicVolume, (st, v) => st.musicVolume = v);
            Volume("Effects", s.effectsVolume, (st, v) => st.effectsVolume = v);
            Toggle("Mute while hidden", "Silence when the widget is hidden.", s.muteWhenHidden, (st, v) => st.muteWhenHidden = v);
        }

        private void GameOptions(GameContext ctx)
        {
            WidgetSettings s = S;
            ActionRow($"Numbers: {NotationExample(s.numberFormat)}", s.numberFormat == NumberNotation.Suffixes ? "K, M, B, T … then e-notation."
                    : s.numberFormat == NumberNotation.Scientific ? "Scientific notation." : "Engineering notation (powers of 1000).",
                "Change", () => Edit(st => st.numberFormat = WidgetSettings.Cycle(st.numberFormat)));
            Stepper($"Autosave: every {s.autosaveSeconds} s", "The game also saves when you quit.",
                () => Edit(st => st.autosaveSeconds = WidgetSettings.Step(WidgetSettings.AutosaveSteps, st.autosaveSeconds, -1)),
                () => Edit(st => st.autosaveSeconds = WidgetSettings.Step(WidgetSettings.AutosaveSteps, st.autosaveSeconds, 1)));
            right.AddRow().SetText("Away time", "Trains keep running while the game is closed (up to 12 h) and you collect it on return.");
        }

        private void HotkeyOptions()
        {
            WidgetSettings s = S;
            Toggle("Global hotkeys", "Off if they clash with another program.", s.globalHotkeys, (st, v) => st.globalHotkeys = v);
            right.AddRow().SetText("Ctrl + Alt + W", "Show / hide the widget.").SetState(false, !s.globalHotkeys);
            right.AddRow().SetText("Ctrl + Alt + L", "Lock / unlock (click-through).").SetState(false, !s.globalHotkeys);
            right.AddRow().SetText("Ctrl + Alt + T", "Always on top on / off.").SetState(false, !s.globalHotkeys);
            right.AddRow().SetText("F11", "Desktop widget ↔ window (when the game has focus).");
        }

        private void DataOptions(GameContext ctx)
        {
            ActionRow("Save now", "Writes your progress immediately.", "Save", () => { ctx.Saves.Save(); Toast("Game saved."); });
            ActionRow("Back up the save", "Copies it to the backups folder with today's date.", "Backup", () => Toast(BackupSave(ctx)));
            ActionRow("Open the save folder", Application.persistentDataPath, "Open", () => Application.OpenURL("file:///" + Application.persistentDataPath.Replace('\\', '/')));
            bool armed = Time.unscaledTime < resetArmedUntil;
            right.AddRow().SetText("Reset all settings", armed ? "Click again to confirm." : "Back to defaults (your game progress is kept).")
                .SetButtonA(armed ? "Sure?" : "Reset", () =>
                {
                    if (Time.unscaledTime < resetArmedUntil)
                    {
                        resetArmedUntil = -1f;
                        WidgetSettingsStore.ResetToDefaults();
                        Toast("Settings reset to defaults.");
                    }
                    else resetArmedUntil = Time.unscaledTime + 4f;
                    RefreshNow();
                }, true, armed ? UiButtonStyle.Danger : UiButtonStyle.Secondary);

            if (!UiFormat.IsDevBuild) return;
            double scale = ctx.Ticks.TimeScale;
            right.AddRow().SetText($"Dev: time scale {scale:0}x", "Editor / development builds only.")
                .SetButtonA($"{scale:0}x", () =>
                {
                    double cur = ctx.Ticks.TimeScale;
                    ctx.Ticks.TimeScale = cur < 2d ? 5d : (cur < 10d ? 20d : (cur < 30d ? 60d : 1d));
                    RefreshNow();
                }, true, UiButtonStyle.Secondary);
            right.AddRow().SetText("Dev: +1h offline", "Runs the offline catch-up for one hour.")
                .SetButtonA("+1h", () =>
                {
                    BigNumber before = ctx.Wallet.Money;
                    ctx.Offline.Apply(ctx.Time.UtcNow.AddSeconds(-3600d), ctx.Time, ctx.Ticks);
                    string salvage = ctx.Encounters != null && !string.IsNullOrEmpty(ctx.Encounters.LastOfflineSalvageSummary)
                        ? $" • {ctx.Encounters.LastOfflineSalvageSummary}" : "";
                    Toast($"+1h simulated: net ${ctx.Wallet.Money - before}{salvage}");
                    RefreshNow();
                }, true, UiButtonStyle.Secondary);
        }

        private static string BackupSave(GameContext ctx)
        {
            try
            {
                ctx.Saves.Save();
                string src = SaveSystem.DefaultPath;
                if (!File.Exists(src)) return "No save file yet.";
                string dir = Path.Combine(Application.persistentDataPath, "backups");
                Directory.CreateDirectory(dir);
                string dst = Path.Combine(dir, $"save_{DateTime.Now:yyyyMMdd_HHmmss}.json");
                File.Copy(src, dst, true);
                return $"Backed up to backups/{Path.GetFileName(dst)}.";
            }
            catch (Exception e)
            {
                return $"Backup failed: {e.Message}";
            }
        }

        // ------------------------------------------------------------------ Row helpers

        private void Toggle(string title, string desc, bool value, Action<WidgetSettings, bool> set, bool enabled = true)
        {
            right.AddRow().SetText(title, desc)
                .SetButtonA(value ? "ON" : "OFF", () => Edit(st => set(st, !value)), enabled, value ? UiButtonStyle.Accent : UiButtonStyle.Secondary)
                .SetState(false, !enabled);
        }

        private void Stepper(string title, string desc, System.Action down, System.Action up, bool enabled = true)
        {
            right.AddRow().SetText(title, desc)
                .SetButtonA("+", () => { up(); RefreshNow(); }, enabled, UiButtonStyle.Secondary)
                .SetButtonB("-", () => { down(); RefreshNow(); }, enabled, UiButtonStyle.Secondary)
                .SetState(false, !enabled);
        }

        private void ActionRow(string title, string desc, string button, System.Action onClick, bool enabled = true)
        {
            right.AddRow().SetText(title, desc)
                .SetButtonA(button, () => { onClick?.Invoke(); RefreshNow(); }, enabled, UiButtonStyle.Secondary)
                .SetState(false, !enabled);
        }

        private void Volume(string name, int value, Action<WidgetSettings, int> set)
        {
            Stepper($"{name}: {value}%", null,
                () => Edit(st => set(st, WidgetSettings.Step(WidgetSettings.VolumeSteps, value, -1))),
                () => Edit(st => set(st, WidgetSettings.Step(WidgetSettings.VolumeSteps, value, 1))));
        }

        private static string Fps(int fps) => fps <= 0 ? "monitor rate" : $"{fps} fps";

        private static string NotationExample(NumberNotation n) =>
            n == NumberNotation.Suffixes ? "1.23M" : n == NumberNotation.Scientific ? "1.23e6" : "1.23e6 (eng.)";
    }
}
