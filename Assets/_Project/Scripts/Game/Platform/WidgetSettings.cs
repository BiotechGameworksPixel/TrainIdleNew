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

    /// <summary>
    /// Player settings for the desktop widget: window, size &amp; position, look, notifications, performance,
    /// audio, game and hotkeys. Saved as JSON next to the save file (settings.json), separate from game progress.
    /// </summary>
    [Serializable]
    public sealed class WidgetSettings
    {
        public const int CurrentVersion = 1;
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

        // ---- Size & position
        public WidgetScaleBasis scaleBasis = WidgetScaleBasis.WindowsScaling;
        public int uiSizePercent = 100;
        public bool crispPixels = true;
        public int widthPercent = 100;
        public WidgetAlignment alignment = WidgetAlignment.Center;
        public int liftPixels;

        // ---- Look
        public int opacityPercent = 100;
        public bool fadeWhenIdle;
        public int idleOpacityPercent = 45;
        public int idleDelaySeconds = 10;
        public BackgroundMotion backgroundMotion = BackgroundMotion.Full;

        // ---- Notifications
        public bool toasts = true;
        public float toastSeconds = 4.5f;
        public bool windowsNotificationsWhenHidden = true;
        public bool flashTaskbarOnAttention = true;

        // ---- Performance
        /// <summary>Frames per second while you use the widget (0 = monitor refresh rate).</summary>
        public int activeFps = 60;
        /// <summary>Frames per second when the mouse is elsewhere, or the widget is hidden.</summary>
        public int idleFps = 30;

        // ---- Audio (master applies now; music / effects are stored for when audio arrives)
        public int masterVolume = 80;
        public int musicVolume = 70;
        public int effectsVolume = 80;
        public bool muteWhenHidden = true;

        // ---- Game
        public NumberNotation numberFormat = NumberNotation.Suffixes;
        public int autosaveSeconds = 30;

        // ---- Hotkeys
        public bool globalHotkeys = true;

        public static readonly int[] UiSizeSteps = { 50, 60, 70, 75, 80, 90, 100, 110, 125, 150, 175, 200, 250 };
        public static readonly int[] WidthSteps = { 50, 60, 70, 75, 80, 90, 100 };
        public static readonly int[] LiftSteps = { 0, 4, 8, 16, 24, 32, 48, 64, 96, 128, 192 };
        public static readonly int[] OpacitySteps = { 30, 40, 50, 60, 70, 80, 90, 100 };
        public static readonly int[] IdleDelaySteps = { 3, 5, 10, 20, 30, 60 };
        public static readonly int[] ActiveFpsSteps = { 30, 60, 90, 120, 144, 0 };
        public static readonly int[] IdleFpsSteps = { 5, 10, 15, 20, 30, 60 };
        public static readonly int[] AutosaveSteps = { 15, 30, 60, 120, 300 };
        public static readonly float[] ToastSecondsSteps = { 2.5f, 4.5f, 7f, 10f };
        public static readonly int[] VolumeSteps = { 0, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100 };

        /// <summary>Keeps every value in its allowed range (hand-edited or old files).</summary>
        public void Sanitize()
        {
            uiSizePercent = Mathf.Clamp(uiSizePercent, 50, 250);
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
            if (!Enum.IsDefined(typeof(WidgetDisplayMode), displayMode)) displayMode = WidgetDisplayMode.DesktopWidget;
            if (!Enum.IsDefined(typeof(WidgetAlignment), alignment)) alignment = WidgetAlignment.Center;
            if (!Enum.IsDefined(typeof(WidgetScaleBasis), scaleBasis)) scaleBasis = WidgetScaleBasis.WindowsScaling;
            if (!Enum.IsDefined(typeof(BackgroundMotion), backgroundMotion)) backgroundMotion = BackgroundMotion.Full;
            if (!Enum.IsDefined(typeof(NumberNotation), numberFormat)) numberFormat = NumberNotation.Suffixes;
            // No tray icon = nowhere to come back from a hidden window, so the taskbar button stays.
            if (!trayIcon) { showInTaskbar = true; minimizeToTray = false; }
            version = CurrentVersion;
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
                File.WriteAllText(FilePath, JsonUtility.ToJson(Current, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[TrainIdle] Could not save settings: {e.Message}");
            }
        }
    }
}
