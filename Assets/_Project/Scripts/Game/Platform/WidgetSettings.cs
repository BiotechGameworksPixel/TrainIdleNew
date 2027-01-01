using System;
using System.IO;
using TrainIdle.Core;
using UnityEngine;

namespace TrainIdle.Game
{
    public enum WidgetDisplayMode
    {
        /// <summary>Borderless, transparent, docked above the taskbar; only the widget takes clicks.</summary>
        DesktopWidget,
        /// <summary>A normal window (for streaming, capture, or when the overlay misbehaves).</summary>
        Window
    }

    public enum WidgetAlignment { Left, Center, Right }

    /// <summary>What "100%" UI size means.</summary>
    public enum WidgetScaleBasis
    {
        /// <summary>Follows Windows' display scaling (100%, 125%, 150% ...), like other apps.</summary>
        WindowsScaling,
        /// <summary>Same share of the screen's height on every monitor (1080 px tall = 1×).</summary>
        ScreenHeight
    }

    /// <summary>How much the scenery behind the train moves (desktop companions shouldn't distract).</summary>
    public enum BackgroundMotion { Full, Calm, Still }

    /// <summary>What time it is in the strip (Settings ▸ Scenery).</summary>
    public enum DayCycle
    {
        /// <summary>A day goes by every half hour (or as long as the player likes).</summary>
        Moving,
        /// <summary>The same time as on the player's PC, with the real moon.</summary>
        MyClock,
        AlwaysDay, AlwaysGolden, AlwaysNight,
        /// <summary>No day, no weather: the background just as it is painted.</summary>
        Painted
    }

    /// <summary>How much weather there is.</summary>
    public enum WeatherLevel { All, Gentle, Off }

    /// <summary>What a message is about, so each kind can be switched off on its own (decisions: Settings ▸ Game).</summary>
    public enum NotifyKind
    {
        /// <summary>Feedback on something you just clicked (always shown).</summary>
        Feedback,
        /// <summary>Money floating up from the train at each station.</summary>
        Arrivals,
        Research,
        LevelUps,
        Contracts,
        /// <summary>A line needs you (worn, idle, full hold).</summary>
        Attention,
        /// <summary>New stations, welfare and town levels, new sets.</summary>
        World,
        WelcomeBack,
        /// <summary>Random occurrences: a decision waits, or its effects ran out.</summary>
        Occurrences
    }

    /// <summary>A saved pop-up panel position (anchored position in design pixels).</summary>
    [Serializable]
    public sealed class PanelLayout
    {
        public string id = "";
        public float x;
        public float y;
    }

    /// <summary>A global shortcut: modifiers + one key ("W", "5", "F8").</summary>
    [Serializable]
    public sealed class Hotkey
    {
        public bool ctrl = true;
        public bool alt = true;
        public bool shift;
        public string key = "";

        public Hotkey() { }
        public Hotkey(string key, bool ctrl = true, bool alt = true, bool shift = false)
        {
            this.key = key; this.ctrl = ctrl; this.alt = alt; this.shift = shift;
        }

        public bool IsSet => !string.IsNullOrEmpty(key);
        public bool HasModifier => ctrl || alt || shift;

        public override string ToString()
        {
            if (!IsSet) return "Not set";
            string s = "";
            if (ctrl) s += "Ctrl + ";
            if (alt) s += "Alt + ";
            if (shift) s += "Shift + ";
            return s + key;
        }

        public bool SameAs(Hotkey o) => o != null && IsSet && o.IsSet && ctrl == o.ctrl && alt == o.alt && shift == o.shift &&
                                         string.Equals(key, o.key, StringComparison.OrdinalIgnoreCase);

        /// <summary>Keys a hotkey may use: A–Z, 0–9 and F1–F24.</summary>
        public static bool IsValidKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            if (key.Length == 1) return (key[0] >= 'A' && key[0] <= 'Z') || (key[0] >= '0' && key[0] <= '9');
            if (key[0] != 'F' || !int.TryParse(key.Substring(1), out int f)) return false;
            return f >= 1 && f <= 24;
        }

        /// <summary>Windows virtual-key code for <see cref="key"/> (0 if invalid).</summary>
        public int VirtualKey
        {
            get
            {
                if (!IsValidKey(key)) return 0;
                if (key.Length == 1) return key[0]; // 'A'..'Z' = 0x41.., '0'..'9' = 0x30..
                return 0x70 + int.Parse(key.Substring(1)) - 1; // F1 = 0x70
            }
        }

        public Hotkey Clone() => new Hotkey(key, ctrl, alt, shift);
    }

    /// <summary>One rebindable in-game shortcut (Settings ▸ Controls, see <see cref="KeyBindings"/>).</summary>
    [Serializable]
    public sealed class KeyBindingEntry
    {
        public string action;
        public string key;
    }

    /// <summary>
    /// Player settings for the desktop widget. The Settings window shows the ones players really change; the rest keep the
    /// defaults below (<see cref="DropOldChoices"/>). Saved as JSON next to the save file (settings.json), separate from game progress.
    /// </summary>
    [Serializable]
    public sealed class WidgetSettings
    {
        public const int CurrentVersion = 5;
        public int version = CurrentVersion;

        // ---- Window
        public WidgetDisplayMode displayMode = WidgetDisplayMode.DesktopWidget;
        public bool alwaysOnTop = true;
        public bool showInTaskbar = true;
        public bool trayIcon = true;
        public bool minimizeToTray = true;
        public bool startWithWindows;
        public bool startHiddenOnLogin = true;
        public bool showWindowControls = true;
        /// <summary>Monitor device name (\\.\DISPLAY2); empty = primary monitor.</summary>
        public string monitorDevice = "";
        /// <summary>Click-through everywhere except the window controls (unlock: button, tray or hotkey).</summary>
        public bool locked;
        /// <summary>While a fullscreen app (game, video, presentation) is in front: no messages, no sound, low frame rate.</summary>
        public bool quietWhenFullscreen = true;
        /// <summary>Also hide the widget completely while a fullscreen app is in front (comes back by itself).</summary>
        public bool hideWhenFullscreen;

        // ---- Panels (pop-up windows)
        /// <summary>Several panels can be open side by side; off = opening one closes the others.</summary>
        public bool allowMultiplePanels = true;
        /// <summary>Panels open where you last dragged them.</summary>
        public bool rememberPanelPositions = true;
        /// <summary>Dragged panels snap to the screen edges, the top of the dock and each other.</summary>
        public bool snapPanels = true;
        /// <summary>Clicking anywhere outside the widget (your desktop, another app) closes the open panels.</summary>
        public bool closePanelsOnClickOutside;
        /// <summary>Esc closes the panel on top (when the game has focus).</summary>
        public bool escClosesPanels = true;
        public System.Collections.Generic.List<PanelLayout> panelLayouts = new System.Collections.Generic.List<PanelLayout>();

        // ---- Size & position
        public WidgetScaleBasis scaleBasis = WidgetScaleBasis.WindowsScaling;
        public int uiSizePercent = 100;
        /// <summary>Only sizes at which an art pixel is a whole number of screen pixels. Off: every size is exactly its percentage.</summary>
        public bool crispPixels;
        public int widthPercent = 100;
        public WidgetAlignment alignment = WidgetAlignment.Center;
        public int liftPixels;
        /// <summary>The map device is put away (the arrow button beside it, see <see cref="UI.MapDrawer"/>).</summary>
        public bool mapHidden;
        /// <summary>Corner mode: only the map device with the wear slider, in a corner (see <see cref="UI.CornerModeView"/>).</summary>
        public bool cornerMode;
        /// <summary>Corner mode stands in the left corner instead of the right one.</summary>
        public bool cornerLeft;

        // ---- Look
        public int opacityPercent = 100;
        public bool fadeWhenIdle;
        public int idleOpacityPercent = 45;
        public int idleDelaySeconds = 10;
        public BackgroundMotion backgroundMotion = BackgroundMotion.Full;
        /// <summary>Day and night in the strip. Only for the eye.</summary>
        public DayCycle dayCycle = DayCycle.Moving;
        /// <summary>Real minutes one day takes when it moves.</summary>
        public int dayMinutes = 30;
        /// <summary>Rain, snow, storms, fog. Only for the eye.</summary>
        public WeatherLevel weather = WeatherLevel.All;
        /// <summary>How much rain, snow, fog, leaves and extra clouds are drawn (percent).</summary>
        public int weatherDensity = 100;
        /// <summary>How big the scenery, track and train are drawn in the strip (percent). 0 = the game's default.</summary>
        public int sceneZoomPercent;
        /// <summary>How high the sky over the train reaches (percent): 0 = only the train strip, 100 = as high as the open windows. -1 = the game's default.</summary>
        public int skyHeightPercent = -1;
        /// <summary>Accessibility: no train shake, no rising pop-ups.</summary>
        public bool reduceMotion;

        // ---- Notifications
        public bool toasts = true;
        public float toastSeconds = 4.5f;
        public bool windowsNotificationsWhenHidden = true;
        public bool flashTaskbarOnAttention = true;
        public bool notifyArrivals = true;
        public bool notifyResearch = true;
        public bool notifyLevelUps = true;
        public bool notifyContracts = true;
        public bool notifyAttention = true;
        public bool notifyWorld = true;
        public bool notifyWelcomeBack = true;
        /// <summary>Decisions open their window by themselves and send messages. Off: only the button in the strip.</summary>
        public bool notifyOccurrences = true;
        /// <summary>Every day between these local hours: no messages, no sound, low frame rate (like quiet mode).</summary>
        public bool quietHours;
        public int quietFrom = 22;   // local hour, inclusive
        public int quietTo = 8;      // local hour, exclusive

        // ---- Performance
        /// <summary>Frames per second while you use the widget (0 = monitor refresh rate).</summary>
        public int activeFps = 60;
        /// <summary>Frames per second when the mouse is elsewhere, or the widget is hidden.</summary>
        public int idleFps = 30;
        /// <summary>On a laptop running on battery, always use the idle frame rate.</summary>
        public bool batterySaver = true;

        // ---- Audio (master applies now; music / effects are stored for when audio arrives)
        public int masterVolume = 80;
        public int musicVolume = 70;
        public int effectsVolume = 80;
        public bool muteWhenHidden = true;
        /// <summary>Silence while a fullscreen app is in front (part of quiet mode).</summary>
        public bool muteWhenFullscreen = true;
        /// <summary>Silence while you're not using the widget (the game isn't focused and the mouse is elsewhere).</summary>
        public bool muteInBackground;

        // ---- Game
        public NumberNotation numberFormat = NumberNotation.Suffixes;
        public int autosaveSeconds = 30;

        // ---- Hotkeys
        public bool globalHotkeys = true;
        public Hotkey hotkeyShowHide = new Hotkey("W");
        public Hotkey hotkeyLock = new Hotkey("L");
        public Hotkey hotkeyAlwaysOnTop = new Hotkey("T");
        /// <summary>Corner mode on / off.</summary>
        public Hotkey hotkeyCorner = new Hotkey("C");
        /// <summary>Closes every open panel (works while another app has focus).</summary>
        public Hotkey hotkeyClosePanels = new Hotkey("");

        // ---- Controls (in-game shortcuts while the game has focus; empty = the defaults in KeyBindings)
        public System.Collections.Generic.List<KeyBindingEntry> keyBindings = new System.Collections.Generic.List<KeyBindingEntry>();

        /// <summary>True while quiet hours are on and the local time is inside them (wraps past midnight).</summary>
        public bool InQuietHours(DateTime localNow)
        {
            if (!quietHours || quietFrom == quietTo) return false;
            int h = localNow.Hour;
            return quietFrom < quietTo ? h >= quietFrom && h < quietTo : h >= quietFrom || h < quietTo;
        }

        /// <summary>Below 70% the letters can no longer get smaller (one screen pixel) and would not fit their boxes.</summary>
        public static readonly int[] UiSizeSteps = { 70, 80, 90, 100, 110, 120, 130, 140, 150, 160, 170, 180, 190, 200, 225, 250, 275, 300 };
        public static readonly int[] WidthSteps = { 50, 60, 70, 75, 80, 90, 100 };
        public static readonly int[] LiftSteps = { 0, 4, 8, 16, 24, 32, 48, 64, 96, 128, 192 };
        public static readonly int[] OpacitySteps = { 30, 40, 50, 60, 70, 80, 90, 100 };
        public static readonly int[] IdleDelaySteps = { 3, 5, 10, 20, 30, 60 };
        /// <summary>Scene zoom choices in percent; 0 = the game's default.</summary>
        public static readonly int[] SceneZoomSteps = { 0, 100, 125, 150, 175, 200, 250, 300 };
        public static readonly int[] SkyHeightSteps = { 0, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100 };
        public static readonly int[] WeatherDensitySteps = { 25, 50, 75, 100, 125, 150 };
        public static readonly int[] DayMinuteSteps = { 10, 20, 30, 45, 60, 120, 240 };
        public static readonly int[] ActiveFpsSteps = { 30, 60, 90, 120, 144, 0 };
        public static readonly int[] IdleFpsSteps = { 5, 10, 15, 20, 30, 60 };
        public static readonly int[] AutosaveSteps = { 15, 30, 60, 120, 300 };
        public static readonly float[] ToastSecondsSteps = { 2.5f, 4.5f, 7f, 10f };
        public static readonly int[] VolumeSteps = { 0, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100 };

        /// <summary>The next scene zoom; the game's default (0) counts as the zoom it is.</summary>
        public static int StepSceneZoom(int current, int defaultPercent, int dir)
        {
            int[] steps = Array.FindAll(SceneZoomSteps, z => z > 0);
            return Step(steps, current > 0 ? current : defaultPercent, dir);
        }

        /// <summary>
        /// Files from before version 4: 100% was 2.5 screen pixels per art pixel, or 2 with Crisp pixels, where every size was
        /// rounded to whole pixels. Now 100% is 2, so the number changes and the size on screen stays.
        /// </summary>
        private void UpgradeUiSize()
        {
            if (version >= 4) return;
            const float art = 2.5f;
            float scale = uiSizePercent / 100f;
            if (crispPixels) scale = WidgetLayoutMath.SnapCrisp(scale, art);
            uiSizePercent = Mathf.RoundToInt(scale * art / WidgetLayoutMath.ArtPixelsAt100 * 10f) * 10;
            crispPixels = false;
        }

        /// <summary>
        /// Files from before version 5: the Settings window had many more options. Those it no longer has go back to normal,
        /// so nobody is stuck with a choice they can't change any more.
        /// </summary>
        private void DropOldChoices()
        {
            if (version >= 5) return;
            WidgetSettings d = new WidgetSettings();
            showInTaskbar = d.showInTaskbar; trayIcon = d.trayIcon; minimizeToTray = d.minimizeToTray;
            startHiddenOnLogin = d.startHiddenOnLogin; showWindowControls = d.showWindowControls; quietWhenFullscreen = d.quietWhenFullscreen;
            allowMultiplePanels = d.allowMultiplePanels; rememberPanelPositions = d.rememberPanelPositions; snapPanels = d.snapPanels;
            closePanelsOnClickOutside = d.closePanelsOnClickOutside; escClosesPanels = d.escClosesPanels;
            scaleBasis = d.scaleBasis; widthPercent = d.widthPercent; alignment = d.alignment;
            fadeWhenIdle = d.fadeWhenIdle; idleOpacityPercent = d.idleOpacityPercent; idleDelaySeconds = d.idleDelaySeconds;
            backgroundMotion = d.backgroundMotion; dayMinutes = d.dayMinutes; weatherDensity = d.weatherDensity;
            toastSeconds = d.toastSeconds; windowsNotificationsWhenHidden = d.windowsNotificationsWhenHidden; flashTaskbarOnAttention = d.flashTaskbarOnAttention;
            notifyArrivals = d.notifyArrivals; notifyResearch = d.notifyResearch; notifyLevelUps = d.notifyLevelUps; notifyContracts = d.notifyContracts;
            notifyAttention = d.notifyAttention; notifyWorld = d.notifyWorld; notifyWelcomeBack = d.notifyWelcomeBack;
            quietHours = d.quietHours; quietFrom = d.quietFrom; quietTo = d.quietTo;
            activeFps = d.activeFps; idleFps = d.idleFps; batterySaver = d.batterySaver;
            musicVolume = d.musicVolume; effectsVolume = d.effectsVolume; muteWhenHidden = d.muteWhenHidden; muteWhenFullscreen = d.muteWhenFullscreen;
            numberFormat = d.numberFormat; autosaveSeconds = d.autosaveSeconds;
            hotkeyClosePanels = d.hotkeyClosePanels;
            if (!globalHotkeys) // was one switch for all: now each one can be left without keys
            { hotkeyShowHide = new Hotkey(""); hotkeyCorner = new Hotkey(""); hotkeyLock = new Hotkey(""); hotkeyAlwaysOnTop = new Hotkey(""); }
            globalHotkeys = true;
            keyBindings?.RemoveAll(k => k != null && k.action == "panel.Train"); // T opened the Fleet manager, like F
        }

        /// <summary>Keeps every value in its allowed range (hand-edited or old files).</summary>
        public void Sanitize()
        {
            UpgradeUiSize();
            DropOldChoices();
            uiSizePercent = Mathf.Clamp(uiSizePercent, UiSizeSteps[0], UiSizeSteps[UiSizeSteps.Length - 1]);
            widthPercent = Mathf.Clamp(widthPercent, 50, 100);
            liftPixels = Mathf.Clamp(liftPixels, 0, 400);
            opacityPercent = Mathf.Clamp(opacityPercent, 20, 100);
            idleOpacityPercent = Mathf.Clamp(idleOpacityPercent, 10, 100);
            idleDelaySeconds = Mathf.Clamp(idleDelaySeconds, 1, 600);
            toastSeconds = Mathf.Clamp(toastSeconds, 1f, 20f);
            if (activeFps != 0) activeFps = Mathf.Clamp(activeFps, 15, 360);
            idleFps = Mathf.Clamp(idleFps, 1, 120);
            masterVolume = Mathf.Clamp(masterVolume, 0, 100);
            musicVolume = Mathf.Clamp(musicVolume, 0, 100);
            effectsVolume = Mathf.Clamp(effectsVolume, 0, 100);
            autosaveSeconds = Mathf.Clamp(autosaveSeconds, 5, 3600);
            if (monitorDevice == null) monitorDevice = "";
            if (panelLayouts == null) panelLayouts = new System.Collections.Generic.List<PanelLayout>();
            panelLayouts.RemoveAll(l => l == null || string.IsNullOrEmpty(l.id) || float.IsNaN(l.x) || float.IsNaN(l.y));
            hotkeyShowHide = SanitizeHotkey(hotkeyShowHide, "W");
            hotkeyLock = SanitizeHotkey(hotkeyLock, "L");
            hotkeyAlwaysOnTop = SanitizeHotkey(hotkeyAlwaysOnTop, "T");
            hotkeyCorner = SanitizeHotkey(hotkeyCorner, "C");
            hotkeyClosePanels = SanitizeHotkey(hotkeyClosePanels, "");
            if (!Enum.IsDefined(typeof(WidgetDisplayMode), displayMode)) displayMode = WidgetDisplayMode.DesktopWidget;
            if (!Enum.IsDefined(typeof(WidgetAlignment), alignment)) alignment = WidgetAlignment.Center;
            if (!Enum.IsDefined(typeof(WidgetScaleBasis), scaleBasis)) scaleBasis = WidgetScaleBasis.WindowsScaling;
            if (!Enum.IsDefined(typeof(BackgroundMotion), backgroundMotion)) backgroundMotion = BackgroundMotion.Full;
            if (sceneZoomPercent < 100 || sceneZoomPercent > 300) sceneZoomPercent = 0; // any value between: the mouse wheel sets it too
            if (skyHeightPercent < 0 || skyHeightPercent > 100) skyHeightPercent = -1;
            if (!Enum.IsDefined(typeof(DayCycle), dayCycle)) dayCycle = DayCycle.Moving;
            if (!Enum.IsDefined(typeof(WeatherLevel), weather)) weather = WeatherLevel.All;
            dayMinutes = Mathf.Clamp(dayMinutes, 1, 1440);
            weatherDensity = Mathf.Clamp(weatherDensity, 25, 150);
            quietFrom = ((quietFrom % 24) + 24) % 24;
            quietTo = ((quietTo % 24) + 24) % 24;
            if (keyBindings == null) keyBindings = new System.Collections.Generic.List<KeyBindingEntry>();
            keyBindings.RemoveAll(k => k == null || string.IsNullOrEmpty(k.action));
            if (!Enum.IsDefined(typeof(NumberNotation), numberFormat)) numberFormat = NumberNotation.Suffixes;
            // No tray icon = nowhere to come back from a hidden window, so the taskbar button stays.
            if (!trayIcon) { showInTaskbar = true; minimizeToTray = false; }
            version = CurrentVersion;
        }

        /// <summary>Missing (old file) → default; a bare letter without Ctrl/Alt/Shift would fire while typing → cleared.</summary>
        private static Hotkey SanitizeHotkey(Hotkey h, string defaultKey)
        {
            if (h == null) return new Hotkey(defaultKey);
            if (h.key == null) h.key = "";
            h.key = h.key.Trim().ToUpperInvariant();
            if (h.IsSet && (!Hotkey.IsValidKey(h.key) || (!h.HasModifier && h.key[0] != 'F'))) h.key = "";
            return h;
        }

        public PanelLayout GetPanelLayout(string id) =>
            panelLayouts != null ? panelLayouts.Find(l => l != null && l.id == id) : null;

        public void SetPanelLayout(string id, float x, float y)
        {
            PanelLayout l = GetPanelLayout(id);
            if (l == null) { l = new PanelLayout { id = id }; panelLayouts.Add(l); }
            l.x = Mathf.Round(x);
            l.y = Mathf.Round(y);
        }

        /// <summary>Is this kind of message switched on? Feedback on your own clicks always is.</summary>
        public bool Allows(NotifyKind kind)
        {
            switch (kind)
            {
                case NotifyKind.Arrivals: return notifyArrivals;
                case NotifyKind.Research: return notifyResearch;
                case NotifyKind.LevelUps: return notifyLevelUps;
                case NotifyKind.Contracts: return notifyContracts;
                case NotifyKind.Attention: return notifyAttention;
                case NotifyKind.World: return notifyWorld;
                case NotifyKind.WelcomeBack: return notifyWelcomeBack;
                case NotifyKind.Occurrences: return notifyOccurrences;
                default: return true;
            }
        }

        public WidgetSettings Clone() => JsonUtility.FromJson<WidgetSettings>(JsonUtility.ToJson(this));

        /// <summary>Next / previous value of a step list (wraps when <paramref name="wrap"/>).</summary>
        public static int Step(int[] steps, int current, int dir, bool wrap = false)
        {
            int best = 0;
            for (int i = 0; i < steps.Length; i++)
                if (Mathf.Abs(steps[i] - current) < Mathf.Abs(steps[best] - current)) best = i;
            int next = best + dir;
            if (wrap) next = (next % steps.Length + steps.Length) % steps.Length;
            return steps[Mathf.Clamp(next, 0, steps.Length - 1)];
        }

        public static float Step(float[] steps, float current, int dir, bool wrap = false)
        {
            int best = 0;
            for (int i = 0; i < steps.Length; i++)
                if (Mathf.Abs(steps[i] - current) < Mathf.Abs(steps[best] - current)) best = i;
            int next = best + dir;
            if (wrap) next = (next % steps.Length + steps.Length) % steps.Length;
            return steps[Mathf.Clamp(next, 0, steps.Length - 1)];
        }

        public static T Cycle<T>(T current, int dir = 1) where T : Enum
        {
            Array values = Enum.GetValues(typeof(T));
            int i = Array.IndexOf(values, current);
            i = ((i + dir) % values.Length + values.Length) % values.Length;
            return (T)values.GetValue(i);
        }
    }

    /// <summary>Loads / saves <see cref="WidgetSettings"/> and tells listeners when they change.</summary>
    public static class WidgetSettingsStore
    {
        private static WidgetSettings current;
        private static string pathOverride;

        /// <summary>Raised after any change (already saved).</summary>
        public static event Action<WidgetSettings> Changed;

        public static string FilePath => pathOverride ?? Path.Combine(Application.persistentDataPath, "settings.json");

        public static WidgetSettings Current
        {
            get
            {
                if (current == null) Load();
                return current;
            }
        }

        /// <summary>Tests: read and write somewhere else (null = default path).</summary>
        public static void UsePath(string path)
        {
            pathOverride = path;
            current = null;
        }

        public static WidgetSettings Load()
        {
            WidgetSettings loaded = null;
            try
            {
                if (File.Exists(FilePath)) loaded = JsonUtility.FromJson<WidgetSettings>(File.ReadAllText(FilePath));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[TrainIdle] Settings file unreadable, using defaults: {e.Message}");
            }
            current = loaded ?? new WidgetSettings();
            current.Sanitize();
            BigNumber.Notation = current.numberFormat;
            return current;
        }

        /// <summary>Change settings with <paramref name="edit"/>, then save and notify.</summary>
        public static void Edit(Action<WidgetSettings> edit)
        {
            WidgetSettings s = Current;
            edit?.Invoke(s);
            s.Sanitize();
            BigNumber.Notation = s.numberFormat;
            Save();
            Changed?.Invoke(s);
        }

        public static void ResetToDefaults()
        {
            WidgetSettings fresh = new WidgetSettings();
            // Don't surprise people by locking or moving the widget on reset.
            fresh.monitorDevice = Current.monitorDevice;
            current = fresh;
            Edit(null);
        }

        public static void Save()
        {
            try
            {
                string dir = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                // Write a temporary file and swap it in, so a crash mid-write can't leave a half-written settings.json.
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(Current, true));
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
                else File.Move(tmp, FilePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[TrainIdle] Could not save settings: {e.Message}");
            }
        }
    }
}
