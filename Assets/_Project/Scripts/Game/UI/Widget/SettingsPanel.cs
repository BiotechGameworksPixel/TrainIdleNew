using System;
using System.Collections.Generic;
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
        private enum Category { Window, Panels, SizeAndPosition, Look, Notifications, Performance, Audio, Game, Hotkeys, Controls, Saves }

        private static readonly (Category id, string title, string info)[] Categories =
        {
            (Category.Window, "Window", "How the widget sits on your desktop."),
            (Category.Panels, "Panels", "Pop-up windows: drag them by the header, open several side by side."),
            (Category.SizeAndPosition, "Size and position", "How big the widget is and where it sits along the bottom of the screen."),
            (Category.Look, "Look", "Transparency, fading, movement, day and weather."),
            (Category.Notifications, "Notifications", "Messages in the widget and from Windows."),
            (Category.Performance, "Performance", "The widget lowers its frame rate when you're not using it, to save power."),
            (Category.Audio, "Audio", "Master volume applies now; music and effect volumes are kept for when audio arrives."),
            (Category.Game, "Game", "Numbers and saving."),
            (Category.Hotkeys, "Hotkeys", "These work even while another app is focused."),
            (Category.Controls, "Controls", "Keyboard shortcuts while the game has focus. Change, then press a key (Esc cancels)."),
            (Category.Saves, "Saves", "Three games side by side. Each keeps dated backups: one at every start and every hour, and one before anything risky."),
        };

        public override WidgetPanelId Id => WidgetPanelId.Settings;
        public override string Title => "Settings";

        private Category category = Category.Window;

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
                    .SetClick(() => { category = c; RefreshNow(); })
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
                case Category.Panels: return $"{(s.allowMultiplePanels ? "Several open" : "One at a time")}{(s.rememberPanelPositions ? ", remembered" : "")}{(s.snapPanels ? ", snap" : "")}";
                case Category.SizeAndPosition: return $"{s.uiSizePercent}% size, {s.widthPercent}% wide";
                case Category.Look: return $"{s.opacityPercent}% opaque{(s.fadeWhenIdle ? ", fades" : "")}, zoom {(s.sceneZoomPercent > 0 ? s.sceneZoomPercent + "%" : "default")}, motion {s.backgroundMotion}";
                case Category.Notifications: return s.toasts ? "Messages on" : "Messages off";
                case Category.Performance: return $"{Fps(s.activeFps)} / {Fps(s.idleFps)} when idle";
                case Category.Audio: return $"Master {s.masterVolume}%";
                case Category.Game: return $"{NotationExample(s.numberFormat)}, autosave {s.autosaveSeconds}s";
                case Category.Hotkeys: return s.globalHotkeys ? $"Show / hide: {s.hotkeyShowHide}" : "Off";
                case Category.Controls: return $"{KeyBindings.Actions.Count} shortcuts{(s.keyBindings.Count > 0 ? $", {s.keyBindings.Count} changed" : "")}";
                case Category.Saves: return $"Playing slot {SaveSlots.Game.Current}";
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
                case Category.Panels: PanelOptions(); break;
                case Category.SizeAndPosition: SizeOptions(); break;
                case Category.Look: LookOptions(); break;
                case Category.Notifications: NotificationOptions(); break;
                case Category.Performance: PerformanceOptions(); break;
                case Category.Audio: AudioOptions(); break;
                case Category.Game: GameOptions(ctx); break;
                case Category.Hotkeys: HotkeyOptions(); break;
                case Category.Controls: ControlsOptions(); break;
                case Category.Saves: SaveOptions(ctx); break;
            }
            right.EndRows();
            right.HideFootersFrom(0);
        }

        private void WindowOptions()
        {
            WidgetSettings s = S;
            DesktopWidgetWindow w = Window;
            bool widget = s.displayMode == WidgetDisplayMode.DesktopWidget;
            if (InEditor)
                Choice("Desktop preview", w != null && w.ShowSimulatedDesktop ? "On" : "Off",
                    "Editor: shows / hides the starry stand-in desktop (F11). Builds switch widget ↔ window here.",
                    () => w?.ToggleOverlayMode(), () => w?.ToggleOverlayMode());
            else
                Choice("Mode", widget ? "Desktop widget" : "Window",
                    "Widget: transparent, above the taskbar, clicks pass through. Window: a normal window (F11).",
                    () => w?.ToggleOverlayMode(), () => w?.ToggleOverlayMode());
            Toggle("Always on top", $"Stay above other windows ({Key(s.hotkeyAlwaysOnTop)}).", s.alwaysOnTop, (st, v) => st.alwaysOnTop = v);
            ActionRow("Hide the widget", s.trayIcon ? $"Back with the tray icon or {Key(s.hotkeyShowHide)}." : $"Back from the taskbar or {Key(s.hotkeyShowHide)}.",
                "Hide", () => w?.Hide());
            Toggle("Lock (click-through)", $"Clicks go to your desktop everywhere except the small window buttons ({Key(s.hotkeyLock)}).",
                s.locked, (st, v) => st.locked = v);
            Toggle("Quiet during fullscreen apps", "While a game, video or presentation fills the screen: no messages or sounds, low frame rate.",
                s.quietWhenFullscreen, (st, v) => st.quietWhenFullscreen = v);
            Toggle("Hide during fullscreen apps", "Disappears while a fullscreen app is in front and comes back by itself.",
                s.hideWhenFullscreen, (st, v) => st.hideWhenFullscreen = v);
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
                Choice("Monitor", label, count > 1 ? $"{count} monitors found." : "Only one monitor found.",
                    () => w.CycleMonitor(-1), () => w.CycleMonitor(1), count > 1);
            }
            ActionRow("Quit", "Saves and closes the game.", "Quit", Application.Quit, !InEditor);
        }

        private void PanelOptions()
        {
            WidgetSettings s = S;
            Toggle("Several panels at once", "Open Shop and Research side by side. Off: opening one closes the others.",
                s.allowMultiplePanels, (st, v) => st.allowMultiplePanels = v);
            Toggle("Remember positions", "Panels open where you last dragged them.", s.rememberPanelPositions, (st, v) => st.rememberPanelPositions = v);
            Toggle("Snap to edges", "Dragged panels click into place at the screen edges, the dock and each other.",
                s.snapPanels, (st, v) => st.snapPanels = v);
            Toggle("Close when clicking away", "A click on your desktop or another app closes the open panels.",
                s.closePanelsOnClickOutside, (st, v) => st.closePanelsOnClickOutside = v);
            Toggle("Esc closes the top panel", "When the game has focus.", s.escClosesPanels, (st, v) => st.escClosesPanels = v);
            ActionRow("Reset panel positions", s.panelLayouts.Count > 0 ? $"{s.panelLayouts.Count} panel(s) moved. Puts every panel back in its default spot."
                                                                       : "Every panel is in its default spot.",
                "Reset", () => { Hud?.ResetPanelLayout(); Toast("Panels are back in their default spots."); });
            ActionRow("Close all panels", s.hotkeyClosePanels.IsSet ? $"Also with {s.hotkeyClosePanels}." : "Set a hotkey for this in Hotkeys.",
                "Close all", () => Hud?.CloseAllPanels());
        }

        private void SizeOptions()
        {
            WidgetSettings s = S;
            WidgetLayoutController layout = WidgetLayoutController.Current;
            Cycle("Size based on", s.scaleBasis == WidgetScaleBasis.WindowsScaling ? "Windows" : "Screen height",
                s.scaleBasis == WidgetScaleBasis.WindowsScaling ? "100% follows Windows display scaling, like other apps."
                                                                : "100% = the same share of the screen on every monitor.",
                (st, dir) => st.scaleBasis = WidgetSettings.Cycle(st.scaleBasis, dir));
            Choice("UI size", $"{s.uiSizePercent}%", layout != null ? layout.DescribeScale() : "",
                () => Edit(st => st.uiSizePercent = WidgetSettings.Step(WidgetSettings.UiSizeSteps, st.uiSizePercent, -1)),
                () => Edit(st => st.uiSizePercent = WidgetSettings.Step(WidgetSettings.UiSizeSteps, st.uiSizePercent, 1)));
            Toggle("Crisp pixels", "Rounds the size so every art pixel is a whole number of screen pixels.", s.crispPixels, (st, v) => st.crispPixels = v);
            Choice("Width", $"{s.widthPercent}%", "Of the screen width (never narrower than the controls need).",
                () => Edit(st => st.widthPercent = WidgetSettings.Step(WidgetSettings.WidthSteps, st.widthPercent, -1)),
                () => Edit(st => st.widthPercent = WidgetSettings.Step(WidgetSettings.WidthSteps, st.widthPercent, 1)));
            Cycle("Alignment", s.alignment.ToString(), s.widthPercent < 100 ? "Where the narrower widget sits." : "Used when the width is under 100%.",
                (st, dir) => st.alignment = WidgetSettings.Cycle(st.alignment, dir), s.widthPercent < 100);
            Choice("Lift", $"{s.liftPixels} px", "Space between the taskbar and the widget.",
                () => Edit(st => st.liftPixels = WidgetSettings.Step(WidgetSettings.LiftSteps, st.liftPixels, -1)),
                () => Edit(st => st.liftPixels = WidgetSettings.Step(WidgetSettings.LiftSteps, st.liftPixels, 1)));
            ActionRow("Reset size and position", "100% size, full width, centered, no lift.", "Reset", () => Edit(st =>
            {
                st.scaleBasis = WidgetScaleBasis.WindowsScaling; st.uiSizePercent = 100; st.crispPixels = true;
                st.widthPercent = 100; st.alignment = WidgetAlignment.Center; st.liftPixels = 0;
            }));
        }

        private void LookOptions()
        {
            WidgetSettings s = S;
            Slide("Opacity", $"{s.opacityPercent}%", "How see-through the whole widget is.",
                WidgetSettings.OpacitySteps, s.opacityPercent, (st, v) => st.opacityPercent = v);
            Toggle("Fade when idle", "Becomes see-through when the mouse is elsewhere; full again when you point at it.",
                s.fadeWhenIdle, (st, v) => st.fadeWhenIdle = v);
            Slide("Idle opacity", $"{s.idleOpacityPercent}%", "How faded it gets.",
                WidgetSettings.OpacitySteps, s.idleOpacityPercent, (st, v) => st.idleOpacityPercent = v, s.fadeWhenIdle);
            Slide("Fade after", $"{s.idleDelaySeconds} s", "Time without the mouse on the widget.",
                WidgetSettings.IdleDelaySteps, s.idleDelaySeconds, (st, v) => st.idleDelaySeconds = v, s.fadeWhenIdle);
            float baseZoom = BottomStripWorldView.DefaultZoomInScene;
            string zoomText = s.sceneZoomPercent <= 0 ? $"Default ({baseZoom * 100f:0}%)" : $"{s.sceneZoomPercent}%";
            Choice("Scene zoom", zoomText, "How big the scenery, rails and train are drawn in the strip.",
                () => Edit(st => st.sceneZoomPercent = WidgetSettings.Step(WidgetSettings.SceneZoomSteps, st.sceneZoomPercent, -1)),
                () => Edit(st => st.sceneZoomPercent = WidgetSettings.Step(WidgetSettings.SceneZoomSteps, st.sceneZoomPercent, 1)));
            Toggle("Reduce motion", "No train shake, no bobbing pickups, no rising pop-ups, no lightning. (Scenery speed is the next option.)",
                s.reduceMotion, (st, v) => st.reduceMotion = v);
            Cycle("Scenery motion", s.backgroundMotion.ToString(),
                s.backgroundMotion == BackgroundMotion.Full ? "The landscape moves with the train." :
                s.backgroundMotion == BackgroundMotion.Calm ? "Slower background, less distracting." : "Still background; the train and rails still move.",
                (st, dir) => st.backgroundMotion = WidgetSettings.Cycle(st.backgroundMotion, dir));
            Cycle("Day and night", DayText(s.dayCycle), DayHint(s.dayCycle), (st, dir) => st.dayCycle = WidgetSettings.Cycle(st.dayCycle, dir));
            Choice("Length of a day", s.dayMinutes >= 120 ? $"{s.dayMinutes / 60} hours" : $"{s.dayMinutes} min", "How long a day and a night take together.",
                () => Edit(st => st.dayMinutes = WidgetSettings.Step(WidgetSettings.DayMinuteSteps, st.dayMinutes, -1)),
                () => Edit(st => st.dayMinutes = WidgetSettings.Step(WidgetSettings.DayMinuteSteps, st.dayMinutes, 1)), s.dayCycle == DayCycle.Moving);
            Cycle("Weather", s.weather == WeatherLevel.All ? "Everything" : s.weather.ToString(),
                s.weather == WeatherLevel.All ? "Rain, storms, snow, wind and fog come and go. Only for the eye." :
                s.weather == WeatherLevel.Gentle ? "Light rain and snow, no storms." : "Always fair.",
                (st, dir) => st.weather = WidgetSettings.Cycle(st.weather, dir), s.dayCycle != DayCycle.Painted);
            Slide("Weather density", $"{s.weatherDensity}%", "How thick rain, snow, fog and clouds are.",
                WidgetSettings.WeatherDensitySteps, s.weatherDensity, (st, v) => st.weatherDensity = v, s.dayCycle != DayCycle.Painted && s.weather != WeatherLevel.Off);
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

        private static string DayHint(DayCycle d)
        {
            switch (d)
            {
                case DayCycle.MyClock: return "The same time as on your PC, with the real moon.";
                case DayCycle.AlwaysDay: return "It stays late morning.";
                case DayCycle.AlwaysGolden: return "It stays evening.";
                case DayCycle.AlwaysNight: return "It stays night, with a full moon.";
                case DayCycle.Painted: return "No day, no night, no weather.";
                default: return "Days and nights go by.";
            }
        }

        private void NotificationOptions()
        {
            WidgetSettings s = S;
            Toggle("Pop-up messages", "Short messages above the strip (arrivals, research, level-ups).", s.toasts, (st, v) => st.toasts = v);
            Choice("Message time", $"{s.toastSeconds:0.#} s", "How long they stay.",
                () => Edit(st => st.toastSeconds = WidgetSettings.Step(WidgetSettings.ToastSecondsSteps, st.toastSeconds, -1)),
                () => Edit(st => st.toastSeconds = WidgetSettings.Step(WidgetSettings.ToastSecondsSteps, st.toastSeconds, 1)), s.toasts);
            Toggle("Windows notifications", "While the widget is hidden (at most one every 15 s). Needs the tray icon.",
                s.windowsNotificationsWhenHidden, (st, v) => st.windowsNotificationsWhenHidden = v, s.trayIcon);
            Toggle("Flash the taskbar", "When a train needs attention and you're in another app.",
                s.flashTaskbarOnAttention, (st, v) => st.flashTaskbarOnAttention = v);
            Toggle("Money from arrivals", "The amount floating up from the train at each station.", s.notifyArrivals, (st, v) => st.notifyArrivals = v);
            Toggle("Research done", "When a research slot finishes.", s.notifyResearch, (st, v) => st.notifyResearch = v, s.toasts);
            Toggle("Level-ups", "Manager levels and their rewards.", s.notifyLevelUps, (st, v) => st.notifyLevelUps = v, s.toasts);
            Toggle("Contracts", "Contracts ready to claim.", s.notifyContracts, (st, v) => st.notifyContracts = v, s.toasts);
            Toggle("Trackside salvage", "Pickups next to the rails.", s.notifySalvage, (st, v) => st.notifySalvage = v);
            Toggle("Lines needing you", "Lines without a route or with a full hold (also the taskbar flash).", s.notifyAttention, (st, v) => st.notifyAttention = v);
            Toggle("New stations and levels", "Stations opening, town and welfare levels, new train sets.", s.notifyWorld, (st, v) => st.notifyWorld = v);
            Toggle("Welcome back", "What happened while the game was closed.", s.notifyWelcomeBack, (st, v) => st.notifyWelcomeBack = v, s.toasts);
            bool quietNow = s.InQuietHours(DateTime.Now);
            Toggle("Quiet hours", $"Every day from {s.quietFrom:00}:00 to {s.quietTo:00}:00: no messages, no sound, low frame rate.{(quietNow ? " (Quiet now.)" : "")}",
                s.quietHours, (st, v) => st.quietHours = v);
            Choice("Quiet from", $"{s.quietFrom:00}:00", "Starts at this hour (your local time).",
                () => Edit(st => st.quietFrom = (st.quietFrom + 23) % 24), () => Edit(st => st.quietFrom = (st.quietFrom + 1) % 24), s.quietHours);
            Choice("Quiet until", $"{s.quietTo:00}:00", "Ends at this hour (can be the next morning).",
                () => Edit(st => st.quietTo = (st.quietTo + 23) % 24), () => Edit(st => st.quietTo = (st.quietTo + 1) % 24), s.quietHours);
        }

        private void PerformanceOptions()
        {
            WidgetSettings s = S;
            Choice("While in use", Fps(s.activeFps), "When the mouse is on the widget or a panel is open.",
                () => Edit(st => st.activeFps = WidgetSettings.Step(WidgetSettings.ActiveFpsSteps, st.activeFps, -1)),
                () => Edit(st => st.activeFps = WidgetSettings.Step(WidgetSettings.ActiveFpsSteps, st.activeFps, 1)));
            Choice("When idle", Fps(s.idleFps), "Mouse elsewhere. Hidden: 10 fps at most.",
                () => Edit(st => st.idleFps = WidgetSettings.Step(WidgetSettings.IdleFpsSteps, st.idleFps, -1)),
                () => Edit(st => st.idleFps = WidgetSettings.Step(WidgetSettings.IdleFpsSteps, st.idleFps, 1)));
            DesktopWidgetWindow w = Window;
            Toggle("Battery saver", w != null && w.OnBattery ? "On battery now: using the idle frame rate." : "On battery, always use the idle frame rate.",
                s.batterySaver, (st, v) => st.batterySaver = v);
            right.AddRow().SetText($"Now: {Application.targetFrameRate} fps target", "The game keeps running at full speed whatever the frame rate.");
        }

        private void AudioOptions()
        {
            WidgetSettings s = S;
            Volume("Master", s.masterVolume, (st, v) => st.masterVolume = v);
            Volume("Music", s.musicVolume, (st, v) => st.musicVolume = v);
            Volume("Effects", s.effectsVolume, (st, v) => st.effectsVolume = v);
            Toggle("Mute while hidden", "Silence when the widget is hidden.", s.muteWhenHidden, (st, v) => st.muteWhenHidden = v);
            Toggle("Mute during fullscreen apps", "Part of quiet mode (Window settings).", s.muteWhenFullscreen,
                (st, v) => st.muteWhenFullscreen = v, s.quietWhenFullscreen);
            Toggle("Mute in the background", "Silent while you're not using the widget (mouse elsewhere, another app focused).",
                s.muteInBackground, (st, v) => st.muteInBackground = v);
            right.AddRow().SetText("Quiet hours", "Also mute: Notifications ▸ Quiet hours.");
        }

        private void GameOptions(GameContext ctx)
        {
            WidgetSettings s = S;
            Cycle("Numbers", NotationExample(s.numberFormat), s.numberFormat == NumberNotation.Suffixes ? "K, M, B, T … then e-notation."
                    : s.numberFormat == NumberNotation.Scientific ? "Scientific notation." : "Engineering notation (powers of 1000).",
                (st, dir) => st.numberFormat = WidgetSettings.Cycle(st.numberFormat, dir));
            Choice("Autosave", $"every {s.autosaveSeconds} s", "The game also saves when you quit.",
                () => Edit(st => st.autosaveSeconds = WidgetSettings.Step(WidgetSettings.AutosaveSteps, st.autosaveSeconds, -1)),
                () => Edit(st => st.autosaveSeconds = WidgetSettings.Step(WidgetSettings.AutosaveSteps, st.autosaveSeconds, 1)));
right.AddRow().SetText("Away time", $"Trains keep working while the game is closed or the PC sleeps: at full pace for the first {FullPaceHours(ctx):0.#} h, then slower and slower, and nothing after {ctx.Offline.EndSeconds / 3600d:0.#} h. Research keeps its pace until then.");
        }

        private string capturing; // which hotkey is waiting for a key press

        private void HotkeyOptions()
        {
            WidgetSettings s = S;
            Toggle("Global hotkeys", "Off if they clash with another program.", s.globalHotkeys, (st, v) => st.globalHotkeys = v);
            HotkeyRow("show", "Show / hide the widget", s.hotkeyShowHide, (st, h) => st.hotkeyShowHide = h);
            HotkeyRow("lock", "Lock / unlock (click-through)", s.hotkeyLock, (st, h) => st.hotkeyLock = h);
            HotkeyRow("top", "Always on top on / off", s.hotkeyAlwaysOnTop, (st, h) => st.hotkeyAlwaysOnTop = h);
            HotkeyRow("close", "Close all panels", s.hotkeyClosePanels, (st, h) => st.hotkeyClosePanels = h);
            right.AddRow().SetText("F11", "Desktop widget ↔ window (when the game has focus).");
            right.AddRow().SetText("Esc", "Closes the panel on top (Panels settings).");
        }

        /// <summary>Settings ▸ Controls: every in-game shortcut with Change (press a key) and Default; Reset all.</summary>
        private void ControlsOptions()
        {
            WidgetHudController.RegisterShortcuts();
            foreach (string action in KeyBindings.Actions)
            {
                string a = action;
                bool waiting = KeyBindings.CapturingAction == a;
                UnityEngine.InputSystem.Key key = KeyBindings.Get(a);
                bool changed = key != KeyBindings.DefaultKey(a);
                string desc = waiting ? "Press a key now. Esc cancels. (Esc, F1, F11 and Ctrl / Alt / Shift can't be used.)"
                                      : $"{KeyBindings.Label(key)}{(changed ? $"   (default {KeyBindings.Label(KeyBindings.DefaultKey(a))})" : "")}";
                right.AddRow().SetText(KeyBindings.DisplayName(a), desc)
                    .SetButtonA(waiting ? "Cancel" : "Change", () =>
                    {
                        if (waiting) { KeyBindings.CancelCapture(); RefreshNow(); return; }
                        KeyBindings.BeginCapture(a, ok => RefreshNow());
                        RefreshNow();
                    }, true, waiting ? UiButtonStyle.Danger : UiButtonStyle.Secondary)
                    .SetButtonB(changed ? "Default" : null, () => { KeyBindings.Reset(a); RefreshNow(); }, true, UiButtonStyle.Secondary);
            }
            ActionRow("Reset all shortcuts", "Back to the default keys.", "Reset", () => KeyBindings.ResetAll());
            right.AddRow().SetText("Esc / F11", "Esc closes the top panel, F11 switches widget ↔ window (fixed).");
        }

        /// <summary>Shows a hotkey with Change (press the new keys; Esc cancels) and Clear.</summary>
        private void HotkeyRow(string id, string what, Hotkey current, Action<WidgetSettings, Hotkey> set)
        {
            WidgetSettings s = S;
            DesktopWidgetWindow w = Window;
            bool waiting = capturing == id && w != null && w.IsCapturingHotkey;
            string desc = waiting ? "Press the new keys now (Ctrl / Alt / Shift + a letter, number or F-key). Esc cancels."
                                  : current.ToString();
            right.AddRow().SetText(what, desc)
                .SetButtonA(waiting ? "Cancel" : "Change", () =>
                {
                    if (w == null) return;
                    if (waiting) { w.CancelHotkeyCapture(); capturing = null; RefreshNow(); return; }
                    if (w.IsCapturingHotkey) w.CancelHotkeyCapture();
                    capturing = id;
                    w.BeginHotkeyCapture(h =>
                    {
                        capturing = null;
                        if (h != null)
                        {
                            string clash = Clash(S, h, id);
                            if (clash != null) Toast($"{h} is already used for {clash}.");
                            else Edit(st => set(st, h));
                        }
                        RefreshNow();
                    });
                    RefreshNow();
                }, w != null && s.globalHotkeys, waiting ? UiButtonStyle.Danger : UiButtonStyle.Secondary)
                .SetButtonB(current.IsSet ? "Clear" : null, () => Edit(st => set(st, new Hotkey(""))), s.globalHotkeys, UiButtonStyle.Secondary)
                .SetState(waiting, !s.globalHotkeys);
        }

        private static string Clash(WidgetSettings s, Hotkey h, string id)
        {
            if (id != "show" && h.SameAs(s.hotkeyShowHide)) return "show / hide";
            if (id != "lock" && h.SameAs(s.hotkeyLock)) return "lock";
            if (id != "top" && h.SameAs(s.hotkeyAlwaysOnTop)) return "always on top";
            if (id != "close" && h.SameAs(s.hotkeyClosePanels)) return "close all panels";
            return null;
        }

        private static string Key(Hotkey h) => h != null && h.IsSet && S.globalHotkeys ? h.ToString() : "no hotkey";

        protected override void OnClosed()
        {
            if (capturing != null && Window != null && Window.IsCapturingHotkey) Window.CancelHotkeyCapture();
            capturing = null;
        }

        /// <summary>Hours away before the trains slow down.</summary>
        private static double FullPaceHours(GameContext ctx)
        {
            double h = 0d;
            while (h < 48d && ctx.Offline.RateAt((h + 0.5d) * 3600d) >= 0.999d) h += 0.5d;
            return h;
        }

        // ---- Saves

        private readonly Dictionary<int, SaveData> slots = new Dictionary<int, SaveData>();
        private readonly List<(SaveBackup file, SaveData data)> backups = new List<(SaveBackup, SaveData)>();
        private float savesReadAt = -1f;

        /// <summary>Reads the slots and backups from disk, at most every few seconds while the page is open.</summary>
        private void ReadSaves(GameContext ctx, bool now = false)
        {
            if (!now && savesReadAt >= 0f && Time.unscaledTime - savesReadAt < 10f) return;
            savesReadAt = Time.unscaledTime;
            slots.Clear();
            for (int i = 1; i <= SaveSlots.Count; i++) slots[i] = SaveSlots.Game.Peek(i);
            backups.Clear();
            foreach (SaveBackup b in ctx.Saves.Files.Backups())
            {
                if (backups.Count >= 12) break;
                if (SaveSystem.TryRead(b.Path, out SaveData data) == SaveReadStatus.Ok) backups.Add((b, data));
            }
        }

        private void SaveOptions(GameContext ctx)
        {
            ReadSaves(ctx);
            int current = SaveSlots.Game.Current;
            for (int i = 1; i <= SaveSlots.Count; i++) SlotRow(ctx, i, i == current);

            ActionRow("Save now", $"Saves by itself every {S.autosaveSeconds} s, after big moments and when you quit. Last saved {(ctx.Saves.LastSaveUtc.HasValue ? WelcomePanel.SaveTime(ctx.Saves.LastSaveUtc.Value.ToLocalTime()) : "never")}.", "Save", () =>
            {
                Toast(ctx.Saves.Save() ? "Game saved." : "Couldn't save the game. Is the disk full?");
                ReadSaves(ctx, now: true);
            });
            ActionRow("Make a backup", "Keeps the game as it is now in the list below.", "Backup", () =>
            {
                ctx.Saves.Save();
                Toast(ctx.Saves.Files.Backup(own: true) != null ? "Backup made." : "Couldn't make a backup.");
                ReadSaves(ctx, now: true);
            });

            foreach ((SaveBackup file, SaveData data) in backups) BackupRow(ctx, file, data);

            ActionRow("Save folder", "Saves, backups and damaged files.", "Open folder", () =>
                Application.OpenURL("file:///" + SaveSlots.Game.Folder.Replace('\\', '/')));
            right.AddRow().SetText("Reset all settings", "Back to defaults. Your game stays as it is.")
                .SetButtonA(IsAsking("reset") ? "Sure?" : "Reset", () =>
                {
                    if (!Sure("reset")) return;
                    WidgetSettingsStore.ResetToDefaults();
                    Toast("Settings reset to defaults.");
                    RefreshNow();
                }, true, IsAsking("reset") ? UiButtonStyle.Danger : UiButtonStyle.Secondary);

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
                    AwayReport away = ctx.CatchUp(ctx.Time.UtcNow.AddSeconds(-3600d));
                    Toast($"+1h away: +${away.Earned}");
                    RefreshNow();
                }, true, UiButtonStyle.Secondary);
        }

        private static string Describe(SaveData d) =>
            (d.info != null && !string.IsNullOrEmpty(d.info.money)
                ? $"${d.info.money} · Manager Lv.{d.info.managerLevel} · {d.info.trainLines} line{(d.info.trainLines == 1 ? "" : "s")}"
                : "From an older version") +
            (d.playedSeconds >= 60d ? $" · played {UiFormat.Duration(d.playedSeconds)}" : "");

        private void SlotRow(GameContext ctx, int slot, bool playing)
        {
            SaveData data = slots[slot];
            string restart = "restart " + slot, delete = "delete " + slot;
            UiListRow row = right.AddRow();
            if (playing)
            {
                row.SetText($"Slot {slot}, playing now", data != null ? Describe(data) : "")
                    .SetButtonA(IsAsking(restart) ? "Sure?" : "Start over", () =>
                    {
                        if (Sure(restart)) GameBootstrap.Restart(wipeSave: true); // the old game goes to the backups
                    }, true, IsAsking(restart) ? UiButtonStyle.Danger : UiButtonStyle.Secondary)
                    .SetState(true);
                return;
            }
            void Play()
            {
                if (!ctx.Saves.Save()) { Toast("Couldn't save this game, so it stays open."); return; }
                SaveSlots.Game.Current = slot;
                GameBootstrap.Restart(wipeSave: false, saveFirst: false);
            }
            if (data == null)
            {
                row.SetText($"Slot {slot}", "Empty").SetButtonA("New game", Play, true, UiButtonStyle.Secondary);
                return;
            }
            row.SetText($"Slot {slot}", $"{Describe(data)} · {WelcomePanel.SaveTime(data.SavedUtc.ToLocalTime())}")
                .SetButtonA("Play", Play)
                .SetButtonB(IsAsking(delete) ? "Sure?" : "Delete", () =>
                {
                    if (!Sure(delete)) return;
                    SaveSlots.Game.Open(slot).Delete(withBackups: true);
                    Toast($"Slot {slot} is empty now.");
                    ReadSaves(ctx, now: true);
                    RefreshNow();
                }, true, UiButtonStyle.Danger);
        }

        private void BackupRow(GameContext ctx, SaveBackup file, SaveData data)
        {
            string load = "load " + file.Path;
            right.AddRow()
                .SetText($"Backup from {WelcomePanel.SaveTime(file.Time)}", Describe(data))
                .SetButtonA(IsAsking(load) ? "Sure?" : "Load", () =>
                {
                    if (!Sure(load)) return;
                    if (!ctx.Saves.Save()) { Toast("Couldn't save this game first, so nothing was changed."); return; }
                    try { ctx.Saves.Files.Restore(file); }
                    catch (Exception e) { Toast($"Couldn't load it: {e.Message}"); return; }
                    GameBootstrap.Restart(wipeSave: false, saveFirst: false);
                }, true, IsAsking(load) ? UiButtonStyle.Danger : UiButtonStyle.Secondary);
        }

        // ------------------------------------------------------------------ Row helpers

        /// <summary>Checkbox.</summary>
        private void Toggle(string title, string desc, bool value, Action<WidgetSettings, bool> set, bool enabled = true)
        {
            right.AddRow().SetText(title, desc)
                .SetToggle(value, () => Edit(st => set(st, !value)), enabled)
                .SetState(false, !enabled);
        }

        /// <summary>Arrows around the value.</summary>
        private void Choice(string title, string value, string desc, System.Action down, System.Action up, bool enabled = true)
        {
            right.AddRow().SetText(title, desc)
                .SetChoice(value, () => { down(); RefreshNow(); }, () => { up(); RefreshNow(); }, enabled)
                .SetState(false, !enabled);
        }

        /// <summary>Arrows through a short list of options; <paramref name="step"/> gets −1 or +1.</summary>
        private void Cycle(string title, string value, string desc, Action<WidgetSettings, int> step, bool enabled = true) =>
            Choice(title, value, desc, () => Edit(st => step(st, -1)), () => Edit(st => step(st, 1)), enabled);

        /// <summary>Slider that stops at each of the setting's steps.</summary>
        private void Slide(string title, string value, string desc, int[] steps, int current, Action<WidgetSettings, int> set, bool enabled = true)
        {
            int at = Array.IndexOf(steps, WidgetSettings.Step(steps, current, 0));
            right.AddRow().SetText(title, desc)
                .SetSlider(value, at, steps.Length, i => { if (steps[i] != current) Edit(st => set(st, steps[i])); }, enabled)
                .SetState(false, !enabled);
        }

        private void ActionRow(string title, string desc, string button, System.Action onClick, bool enabled = true)
        {
            right.AddRow().SetText(title, desc)
                .SetButtonA(button, () => { onClick?.Invoke(); RefreshNow(); }, enabled, UiButtonStyle.Secondary)
                .SetState(false, !enabled);
        }

        private void Volume(string name, int value, Action<WidgetSettings, int> set) =>
            Slide(name, $"{value}%", null, WidgetSettings.VolumeSteps, value, set);

        private static string Fps(int fps) => fps <= 0 ? "monitor rate" : $"{fps} fps";

        private static string NotationExample(NumberNotation n) =>
            n == NumberNotation.Suffixes ? "1.23M" : n == NumberNotation.Scientific ? "1.23e6" : "1.23e6 (eng.)";
    }
}
