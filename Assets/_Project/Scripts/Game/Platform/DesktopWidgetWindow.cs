using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TrainIdle.Game
{
    /// <summary>On a hit region that doesn't take the mouse everywhere in its rect.</summary>
    public interface IWidgetHitArea
    {
        /// <param name="screen">A point inside the rect.</param>
        bool TakesMouse(Vector2 screen, Camera camera);
    }

    /// <summary>
    /// Runs the game as a desktop companion (Windows players):
    /// <list type="bullet">
    /// <item>Desktop widget mode: borderless, DWM-transparent window over a monitor's work area (above the taskbar);
    /// only the HUD takes clicks, everything else passes through to the desktop. Window mode: a normal window.</item>
    /// <item>Always on top, taskbar button, tray icon (show / hide, lock, settings, quit), minimize / hide,
    /// lock (fully click-through except the window controls), start with Windows (hidden at sign-in).</item>
    /// <item>Global hotkeys: Ctrl+Alt+W show / hide, Ctrl+Alt+L lock, Ctrl+Alt+T always on top; F11 (focused) switches mode.</item>
    /// <item>Frame rate drops when you're not using the widget; audio mutes while hidden; Windows notifications
    /// and taskbar flashing while you're elsewhere.</item>
    /// </list>
    /// Settings live in <see cref="WidgetSettingsStore"/>; changing them re-applies everything here.
    /// In the Editor nothing native happens: the Game view shows a starry stand-in desktop instead.
    /// </summary>
    public sealed class DesktopWidgetWindow : MonoBehaviour
    {
        public static DesktopWidgetWindow Instance { get; private set; }

        [Header("Fallback hit areas (before the HUD registers its rects)")]
        [SerializeField, Range(0.10f, 0.60f)] private float stripHeightNormalized = 0.22f;
        [SerializeField, Range(0.12f, 0.40f)] private float mapWidthNormalized = 0.23f;
        [SerializeField, Range(0.15f, 0.55f)] private float mapHeightNormalized = 0.30f;

        [Header("Window")]
        [Tooltip("Master switch: off = builds always start as a normal window, whatever the player's settings say.")]
        [SerializeField] private bool startAsDesktopOverlayInBuild = true;
        [SerializeField] private bool showSimulatedDesktopInEditor = true;
        [SerializeField] private Color simulatedDesktopColor = new Color(0.09f, 0.12f, 0.26f, 1f);
        [Tooltip("Seconds of no mouse activity over the widget before it counts as idle (lower frame rate).")]
        [SerializeField] private float activeGraceSeconds = 3f;

        private const int MenuToggleVisible = 1, MenuLock = 2, MenuTopmost = 3, MenuWidgetMode = 4, MenuSettings = 5, MenuCorner = 6, MenuQuit = 9;
        /// <summary>The window appears after this many frames drawn in its right place and size, or at the latest after the second number.</summary>
        private const int SettledFrames = 3, LongestRevealFrames = 120;
        private const int VK_CONTROL = 0x11, VK_MENU = 0x12, VK_SHIFT = 0x10, VK_LBUTTON = 0x01;

        private IWidgetWindowAdapter adapter;
        private WidgetWindowSnapshot originalWindow;
        private Camera targetCamera;
        private GameObject simulatedDesktopBackdrop;
        private readonly List<(RectTransform rect, Canvas canvas)> hitRegions = new List<(RectTransform, Canvas)>();
        private readonly List<(RectTransform rect, Canvas canvas)> alwaysRegions = new List<(RectTransform, Canvas)>();

        private bool nativeReady;
        private bool isOverlayActive;
        private bool hidden;
        private bool trayReady;
        private bool pointerOver;
        private Vector2 lastPointer = new Vector2(-1f, -1f);
        private float lastActivityTime;
        private float monitorPollTimer;
        private float boundsCheckTimer;
        private RectInt placedArea;
        private List<WidgetMonitor> monitors = new List<WidgetMonitor>();
        private int lastUrgent;
        private float lastNotificationTime = -999f;
        private readonly Dictionary<string, bool> hotkeyHeld = new Dictionary<string, bool>();
        private string startupError;
        private bool fullscreenApp;
        private bool hiddenForFullscreen;
        private float fullscreenPollTimer;
        private bool leftWasDown;
        private Action<Hotkey> hotkeyCapture;
        private bool captureWaitRelease;
        private float captureEndedAt = -1f;
        private bool windowRevealed;
        private int settledFrames;
        private int framesUntilReveal = LongestRevealFrames;

        /// <summary>Raised when hidden / locked / mode / topmost change (HUD buttons and Settings refresh).</summary>
        public event Action StateChanged;
        /// <summary>A left click landed outside the widget (desktop, another app, or empty space in the window).</summary>
        public event Action ClickedOutside;
        /// <summary>The "close all panels" hotkey was pressed.</summary>
        public event Action ClosePanelsRequested;

        /// <summary>
        /// Set while the player drags a panel: the whole window keeps taking the mouse even when the cursor leaves the
        /// panel, so a fast drag never falls through to the desktop.
        /// </summary>
        public bool PointerCaptured { get; set; }

        /// <summary>Extra interactive areas drawn outside uGUI (e.g. the F1 debug menu): screen point (bottom-left) → clickable?</summary>
        public static Func<Vector2, bool> ExtraInteractive;

        /// <summary>A fullscreen app is in front and quiet mode is on: no messages, no sound, low frame rate.</summary>
        public bool IsQuiet => (fullscreenApp && WidgetSettingsStore.Current.quietWhenFullscreen) || InQuietHours;

        /// <summary>Quiet hours are on and it's that time of day now.</summary>
        public bool InQuietHours => WidgetSettingsStore.Current.InQuietHours(DateTime.Now);
        public bool FullscreenAppInFront => fullscreenApp;
        public bool OnBattery => SystemInfo.batteryStatus == BatteryStatus.Discharging;
        public bool IsCapturingHotkey => hotkeyCapture != null;
        /// <summary>Also for a moment after it: the keys that ended it are still going down.</summary>
        public bool HotkeyCaptureBusy => hotkeyCapture != null || Time.unscaledTime - captureEndedAt < 0.2f;

        public bool IsOverlayActive => isOverlayActive;
        public bool IsHidden => hidden;
        public bool IsLocked => WidgetSettingsStore.Current.locked;
        public bool IsAlwaysOnTop => WidgetSettingsStore.Current.alwaysOnTop;
        public bool HasNativeWindow => nativeReady;
        public bool HasTrayIcon => trayReady;
        public bool PointerOverWidget => pointerOver;
        public float SecondsSinceActivity => Time.unscaledTime - lastActivityTime;
        public IReadOnlyList<WidgetMonitor> Monitors => monitors;
        public string StartupError => startupError;
        public float Dpi => adapter != null ? adapter.GetDpi() : 96f;

        public bool ShowSimulatedDesktop
        {
            get => showSimulatedDesktopInEditor;
            set
            {
                showSimulatedDesktopInEditor = value;
                RefreshCameraAndBackdrop();
            }
        }

        public void SetSimulatedDesktopBackdrop(GameObject backdrop)
        {
            simulatedDesktopBackdrop = backdrop;
            RefreshCameraAndBackdrop();
        }

        /// <summary>
        /// Rects that take mouse input in desktop widget mode (rails, strip, map, pop-up panels). Inactive rects
        /// are skipped, so closed panels stay click-through.
        /// </summary>
        public void SetHitRegions(IEnumerable<RectTransform> regions) => Fill(hitRegions, regions);

        /// <summary>Rects that stay clickable even when the widget is locked or hidden in the Editor (window controls).</summary>
        public void SetAlwaysInteractiveRegions(IEnumerable<RectTransform> regions) => Fill(alwaysRegions, regions);

        private static void Fill(List<(RectTransform, Canvas)> list, IEnumerable<RectTransform> regions)
        {
            list.Clear();
            if (regions == null) return;
            foreach (RectTransform rt in regions)
            {
                if (rt == null) continue;
                Canvas c = rt.GetComponentInParent<Canvas>(true);
                list.Add((rt, c != null ? c.rootCanvas : null));
            }
        }

        // ================================================================== Lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0; // targetFrameRate only works without vsync
            lastActivityTime = Time.unscaledTime;

            adapter = CreateAdapter();
            targetCamera = Camera.main;
            if (targetCamera != null)
            {
                targetCamera.allowHDR = false; // RGBA8 framebuffer keeps alpha = 0 for DWM
                targetCamera.clearFlags = CameraClearFlags.SolidColor;
            }
            WidgetSettingsStore.Changed += OnSettingsChanged;
        }

        private static IWidgetWindowAdapter CreateAdapter()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            return new Win32WidgetWindow();
#else
            return new NullWidgetWindow();
#endif
        }

        private void Start()
        {
            RefreshCameraAndBackdrop();
            ApplyRuntimeSettings(WidgetSettingsStore.Current);
        }

        private void OnDestroy()
        {
            WidgetSettingsStore.Changed -= OnSettingsChanged;
            if (Instance == this) Instance = null;
            DestroyTray();
        }

        private void OnApplicationQuit() => DestroyTray();

        private void Update()
        {
            WidgetSettings s = WidgetSettingsStore.Current;
            if (!nativeReady && adapter.IsAvailable) InitializeNative(s);

            PollFullscreen(s);
            HandleHotkeys(s);
            HandleTray();
            UpdatePointer();
            DetectClickOutside();
            UpdateFrameRate(s);
            ApplyRuntimeSettings(s); // volume follows quiet hours / background / hidden every frame

            if (nativeReady && isOverlayActive)
            {
                adapter.SetClickThrough(hidden || !pointerOver);
                monitorPollTimer -= Time.unscaledDeltaTime;
                if (monitorPollTimer <= 0f)
                {
                    monitorPollTimer = 2f;
                    PlaceOnMonitor(s, false);
                }
                KeepPlacedBounds();
            }

            RevealWhenDrawn();

            // Restored from the taskbar (minimize without tray): count as shown again.
            if (nativeReady && hidden && adapter.IsVisible && !adapter.IsMinimized && Time.frameCount % 15 == 0 && !(trayReady && s.minimizeToTray))
                SetHidden(false);
        }

        // ================================================================== Native window

        private void InitializeNative(WidgetSettings s)
        {
            nativeReady = true;
            originalWindow = adapter.Capture();
            monitors = adapter.GetMonitors();
            ApplyWindowMode(s);
            SyncTray(s);
            SyncStartWithWindows(s, false);

            bool autostart = Array.IndexOf(Environment.GetCommandLineArgs(), "--autostart") >= 0;
            if (autostart && s.startHiddenOnLogin) SetHidden(true);
        }

        /// <summary>
        /// The window stays invisible while the game loads (<see cref="Win32StartupCloak"/>). It appears here, once it stands
        /// where it belongs and the game has drawn a few frames at that size.
        /// </summary>
        private void RevealWhenDrawn()
        {
            if (windowRevealed) return;
            settledFrames = IsPlacedAndSized() ? settledFrames + 1 : 0;
            if (settledFrames <= SettledFrames && --framesUntilReveal > 0) return;
            windowRevealed = true;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            Win32StartupCloak.Reveal();
#endif
        }

        private bool IsPlacedAndSized()
        {
            if (!nativeReady) return false;
            if (!isOverlayActive || hidden) return true;
            return adapter.TryGetBounds(out RectInt now) && now.Equals(placedArea) &&
                   Screen.width == placedArea.width && Screen.height == placedArea.height;
        }

        private bool WantsOverlay(WidgetSettings s) => startAsDesktopOverlayInBuild && s.displayMode == WidgetDisplayMode.DesktopWidget;

        private void ApplyWindowMode(WidgetSettings s)
        {
            if (!nativeReady) return;
            if (WantsOverlay(s))
            {
                adapter.EnableWidgetStyle();
                adapter.SetAlwaysOnTop(s.alwaysOnTop);
                adapter.SetShowInTaskbar(s.showInTaskbar || !trayReady);
                isOverlayActive = true;
                PlaceOnMonitor(s, true);
                adapter.SetClickThrough(false);
            }
            else
            {
                if (isOverlayActive || originalWindow.IsValid) adapter.Restore(originalWindow);
                adapter.SetShowInTaskbar(true);
                adapter.SetAlwaysOnTop(s.alwaysOnTop);
                adapter.SetClickThrough(false);
                isOverlayActive = false;
            }
            RefreshCameraAndBackdrop();
        }

        /// <summary>Puts the widget on the chosen monitor's work area (above the taskbar, or just off the edge where it hides); follows resolution / taskbar changes.</summary>
        private void PlaceOnMonitor(WidgetSettings s, bool force)
        {
            if (!nativeReady || !isOverlayActive) return;
            monitors = adapter.GetMonitors();
            if (monitors.Count == 0) return;
            WidgetMonitor m = SelectedMonitor(s);
            RectInt area = WidgetLayoutMath.LeaveAutoHideLine(m.WorkArea, m.Bounds, adapter.GetAutoHideEdges(m));
            if (!force && area.Equals(placedArea)) return;
            placedArea = area;
            adapter.SetBounds(area);
        }

        /// <summary>
        /// Unity sometimes resizes the window by itself shortly after it was placed (it adds the frame a normal window has),
        /// so it hangs over the edges of the screen and covers an auto-hiding taskbar's line. Puts it back.
        /// </summary>
        private void KeepPlacedBounds()
        {
            boundsCheckTimer -= Time.unscaledDeltaTime;
            if (boundsCheckTimer > 0f) return;
            boundsCheckTimer = 0.5f;
            if (hidden || placedArea.width <= 0 || !adapter.TryGetBounds(out RectInt now) || now.Equals(placedArea)) return;
            adapter.SetBounds(placedArea);
        }

        /// <summary>The monitor named in the settings, or the main one.</summary>
        public WidgetMonitor SelectedMonitor(WidgetSettings s)
        {
            if (monitors.Count == 0) monitors = adapter.GetMonitors();
            foreach (WidgetMonitor m in monitors)
                if (!string.IsNullOrEmpty(s.monitorDevice) && m.Device == s.monitorDevice) return m;
            foreach (WidgetMonitor m in monitors)
                if (m.Primary) return m;
            return monitors.Count > 0 ? monitors[0] : default;
        }

        public int SelectedMonitorIndex(WidgetSettings s)
        {
            WidgetMonitor sel = SelectedMonitor(s);
            for (int i = 0; i < monitors.Count; i++) if (monitors[i].Device == sel.Device) return i;
            return 0;
        }

        /// <summary>Next / previous monitor (Settings ▸ Display ▸ Monitor).</summary>
        public void CycleMonitor(int dir)
        {
            monitors = adapter.GetMonitors();
            if (monitors.Count <= 1) return;
            int i = SelectedMonitorIndex(WidgetSettingsStore.Current);
            WidgetMonitor next = monitors[((i + dir) % monitors.Count + monitors.Count) % monitors.Count];
            WidgetSettingsStore.Edit(st => st.monitorDevice = next.Primary ? "" : next.Device);
        }

        // ================================================================== Settings

        private void OnSettingsChanged(WidgetSettings s)
        {
            if (nativeReady)
            {
                bool wantsOverlay = WantsOverlay(s);
                if (wantsOverlay != isOverlayActive) ApplyWindowMode(s);
                else if (isOverlayActive)
                {
                    adapter.SetAlwaysOnTop(s.alwaysOnTop);
                    PlaceOnMonitor(s, true);
                }
                else adapter.SetAlwaysOnTop(s.alwaysOnTop);

                SyncTray(s);
                if (isOverlayActive) adapter.SetShowInTaskbar(s.showInTaskbar || !trayReady);
                SyncStartWithWindows(s, true);
            }
            ApplyRuntimeSettings(s);
            StateChanged?.Invoke();
        }

        private void ApplyRuntimeSettings(WidgetSettings s)
        {
            bool background = !Application.isFocused && !pointerOver && !PointerCaptured;
            bool mute = (hidden && s.muteWhenHidden) || (fullscreenApp && s.quietWhenFullscreen && s.muteWhenFullscreen) ||
                        InQuietHours || (s.muteInBackground && background);
            float volume = mute ? 0f : s.masterVolume / 100f;
            if (!Mathf.Approximately(AudioListener.volume, volume)) AudioListener.volume = volume;
        }

        // ================================================================== Quiet mode (fullscreen apps)

        private void PollFullscreen(WidgetSettings s)
        {
            fullscreenPollTimer -= Time.unscaledDeltaTime;
            if (fullscreenPollTimer > 0f) return;
            fullscreenPollTimer = 1f;
            bool now = false;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (isOverlayActive) now = Win32Desktop.IsForegroundFullscreen();
#endif
            if (now == fullscreenApp) return;
            fullscreenApp = now;
            if (now && s.hideWhenFullscreen && !hidden) { SetHidden(true); hiddenForFullscreen = true; }
            else if (!now && hiddenForFullscreen) { hiddenForFullscreen = false; SetHidden(false); }
            ApplyRuntimeSettings(s);
            StateChanged?.Invoke();
        }

        private void SyncStartWithWindows(WidgetSettings s, bool userChanged)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            string exe = adapter.ExecutablePath;
            bool registered = Win32Desktop.IsStartWithWindows(exe);
            if (s.startWithWindows == registered) { startupError = null; return; }
            if (!userChanged && !s.startWithWindows) return;
            startupError = Win32Desktop.SetStartWithWindows(s.startWithWindows, exe) ? null : "Windows refused the change.";
#endif
        }

        // ================================================================== Show / hide / lock / mode

        /// <summary>Hides the widget (to the tray, or minimized to the taskbar without a tray icon). Ctrl+Alt+W brings it back.</summary>
        public void Hide() { hiddenForFullscreen = false; SetHidden(true); }
        public void Show() { hiddenForFullscreen = false; SetHidden(false); }
        public void ToggleVisible() { hiddenForFullscreen = false; SetHidden(!hidden); }

        private void SetHidden(bool value)
        {
            if (hidden == value) return;
            hidden = value;
            WidgetSettings s = WidgetSettingsStore.Current;
            if (nativeReady)
            {
                if (hidden)
                {
                    if (trayReady && s.minimizeToTray) adapter.SetVisible(false);
                    else adapter.Minimize();
                }
                else
                {
                    adapter.SetVisible(true);
                    if (isOverlayActive) PlaceOnMonitor(s, true);
                    else adapter.Activate();
                }
            }
            lastActivityTime = Time.unscaledTime;
            ApplyRuntimeSettings(s);
            StateChanged?.Invoke();
        }

        public void SetLocked(bool value) => WidgetSettingsStore.Edit(s => s.locked = value);
        public void ToggleLocked() => SetLocked(!IsLocked);
        public void SetAlwaysOnTop(bool value) => WidgetSettingsStore.Edit(s => s.alwaysOnTop = value);
        public void ToggleAlwaysOnTop() => SetAlwaysOnTop(!IsAlwaysOnTop);

        /// <summary>Only the map in a corner, or the whole widget. Shows the widget when it was hidden.</summary>
        public void ToggleCornerMode()
        {
            NoteActivity();
            if (hidden) Show();
            WidgetSettingsStore.Edit(s => s.cornerMode = !s.cornerMode);
        }

        /// <summary>F11 / Settings: desktop widget ↔ window (Editor: toggles the stand-in desktop).</summary>
        public void ToggleOverlayMode()
        {
            if (!nativeReady)
            {
                ShowSimulatedDesktop = !ShowSimulatedDesktop;
                StateChanged?.Invoke();
                return;
            }
            WidgetSettingsStore.Edit(s => s.displayMode = s.displayMode == WidgetDisplayMode.DesktopWidget ? WidgetDisplayMode.Window : WidgetDisplayMode.DesktopWidget);
        }

        /// <summary>Call on any interaction with the HUD: keeps the frame rate up and the widget un-faded.</summary>
        public void NoteActivity() => lastActivityTime = Time.unscaledTime;

        // ================================================================== Notifications

        /// <summary>
        /// Game messages (toasts) also go to Windows notifications while the widget is hidden or minimized
        /// (at most one every 15 s, so a busy network doesn't spam).
        /// </summary>
        public void NotifyFromGame(string message)
        {
            WidgetSettings s = WidgetSettingsStore.Current;
            if (string.IsNullOrEmpty(message) || !s.windowsNotificationsWhenHidden || IsQuiet) return;
            bool away = hidden || (nativeReady && (adapter.IsMinimized || !adapter.IsVisible));
            if (!away || Time.unscaledTime - lastNotificationTime < 15f) return;
            lastNotificationTime = Time.unscaledTime;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (trayReady) Win32TrayIcon.ShowNotification("Train Idle", message);
#endif
        }

        /// <summary>Trains needing attention went up: flash the taskbar button (if you're in another app).</summary>
        public void ReportAttention(int urgentCount)
        {
            bool rose = urgentCount > lastUrgent;
            lastUrgent = urgentCount;
            if (!rose) return;
            WidgetSettings s = WidgetSettingsStore.Current;
            if (!s.notifyAttention || IsQuiet) return;
            if (s.flashTaskbarOnAttention && nativeReady && !adapter.IsForeground && (s.showInTaskbar || !isOverlayActive))
                adapter.Flash(3);
            if (hidden) NotifyFromGame(urgentCount == 1 ? "A train needs your attention." : $"{urgentCount} trains need your attention.");
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (trayReady) Win32TrayIcon.SetTooltip(urgentCount > 0 ? $"Train Idle — {urgentCount} need attention" : "Train Idle");
#endif
        }

        // ================================================================== Tray

        private void SyncTray(WidgetSettings s)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (s.trayIcon && !trayReady) trayReady = Win32TrayIcon.Create("Train Idle");
            else if (!s.trayIcon && trayReady) DestroyTray();
            // Never leave a hidden widget unreachable.
            if (!trayReady && hidden) SetHidden(false);
#endif
        }

        private void DestroyTray()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (trayReady) Win32TrayIcon.Destroy();
#endif
            trayReady = false;
        }

        private void HandleTray()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (!trayReady) return;
            while (Win32TrayIcon.TryDequeue(out TrayEvent e))
            {
                if (e == TrayEvent.LeftClick || e == TrayEvent.DoubleClick) { ToggleVisible(); continue; }
                WidgetSettings s = WidgetSettingsStore.Current;
                int chosen = Win32TrayIcon.ShowMenu(new[]
                {
                    new TrayMenuItem { Id = MenuToggleVisible, Text = (hidden ? "Show widget" : "Hide widget") + MenuKey(s, s.hotkeyShowHide) },
                    new TrayMenuItem { Id = MenuCorner, Text = "Corner map" + MenuKey(s, s.hotkeyCorner), Checked = s.cornerMode },
                    new TrayMenuItem { Id = MenuLock, Text = "Lock (click-through)" + MenuKey(s, s.hotkeyLock), Checked = s.locked },
                    new TrayMenuItem { Id = MenuTopmost, Text = "Always on top" + MenuKey(s, s.hotkeyAlwaysOnTop), Checked = s.alwaysOnTop },
                    new TrayMenuItem { Id = MenuWidgetMode, Text = "Desktop widget mode", Checked = s.displayMode == WidgetDisplayMode.DesktopWidget },
                    new TrayMenuItem { Id = MenuSettings, Text = "Settings…" },
                    TrayMenuItem.Line,
                    new TrayMenuItem { Id = MenuQuit, Text = "Quit Train Idle" },
                });
                RunMenuCommand(chosen);
            }
#endif
        }

        private void RunMenuCommand(int id)
        {
            switch (id)
            {
                case MenuToggleVisible: ToggleVisible(); break;
                case MenuCorner: ToggleCornerMode(); break;
                case MenuLock: ToggleLocked(); break;
                case MenuTopmost: ToggleAlwaysOnTop(); break;
                case MenuWidgetMode: ToggleOverlayMode(); break;
                case MenuSettings:
                    SetHidden(false);
                    SetLocked(false);
                    FindFirstObjectByType<UI.WidgetHudController>()?.OpenPanel(UI.WidgetPanelId.Settings);
                    break;
                case MenuQuit: Application.Quit(); break;
            }
        }

        // ================================================================== Hotkeys

        private static string MenuKey(WidgetSettings s, Hotkey h) =>
            s.globalHotkeys && h != null && h.IsSet ? "\t" + h.ToString().Replace(" + ", "+") : "";

        private void HandleHotkeys(WidgetSettings s)
        {
            Keyboard kb = Keyboard.current;
            if (hotkeyCapture != null) { PollHotkeyCapture(kb); return; }
            if (kb != null && kb.f11Key.wasPressedThisFrame) ToggleOverlayMode();
            if (!s.globalHotkeys) return;

            if (Pressed("show", s.hotkeyShowHide, kb)) ToggleVisible();
            if (Pressed("corner", s.hotkeyCorner, kb)) ToggleCornerMode();
            if (Pressed("lock", s.hotkeyLock, kb)) ToggleLocked();
            if (Pressed("top", s.hotkeyAlwaysOnTop, kb)) ToggleAlwaysOnTop();
            if (Pressed("close", s.hotkeyClosePanels, kb)) ClosePanelsRequested?.Invoke();
        }

        /// <summary>True on the frame the combination goes down (edge, not while held).</summary>
        private bool Pressed(string id, Hotkey h, Keyboard kb)
        {
            bool down = h != null && h.IsSet && IsHotkeyDown(h, kb);
            hotkeyHeld.TryGetValue(id, out bool was);
            hotkeyHeld[id] = down;
            return down && !was;
        }

        private static bool IsHotkeyDown(Hotkey h, Keyboard kb)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (h.ctrl != Win32Desktop.IsKeyDown(VK_CONTROL)) return false;
            if (h.alt != Win32Desktop.IsKeyDown(VK_MENU)) return false;
            if (h.shift != Win32Desktop.IsKeyDown(VK_SHIFT)) return false;
            int vk = h.VirtualKey;
            return vk != 0 && Win32Desktop.IsKeyDown(vk);
#else
            if (kb == null) return false;
            if (h.ctrl != kb.ctrlKey.isPressed || h.alt != kb.altKey.isPressed || h.shift != kb.shiftKey.isPressed) return false;
            Key key = ToInputKey(h.key);
            return key != Key.None && kb[key].isPressed;
#endif
        }

        /// <summary>"W" → Key.W, "5" → Key.Digit5, "F8" → Key.F8.</summary>
        public static Key ToInputKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return Key.None;
            string name = key.Length == 1 && key[0] >= '0' && key[0] <= '9' ? "Digit" + key : key;
            return Enum.TryParse(name, true, out Key k) ? k : Key.None;
        }

        /// <summary>
        /// Waits for the next key combination (Settings ▸ Controls) and hands it to <paramref name="done"/>;
        /// Esc cancels (null), Delete alone hands over an empty one. Works even while another app has focus.
        /// </summary>
        public void BeginHotkeyCapture(Action<Hotkey> done)
        {
            hotkeyCapture = done;
            captureWaitRelease = true;
        }

        public void CancelHotkeyCapture()
        {
            Action<Hotkey> cb = hotkeyCapture;
            hotkeyCapture = null;
            captureEndedAt = Time.unscaledTime;
            cb?.Invoke(null);
        }

        private void PollHotkeyCapture(Keyboard kb)
        {
            List<string> keys = new List<string>();
            for (char c = 'A'; c <= 'Z'; c++) keys.Add(c.ToString());
            for (char c = '0'; c <= '9'; c++) keys.Add(c.ToString());
            for (int f = 1; f <= 12; f++) keys.Add("F" + f);

            bool escape, delete, ctrl, alt, shift;
            string pressed = null;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            escape = Win32Desktop.IsKeyDown(0x1B);
            delete = Win32Desktop.IsKeyDown(0x2E);
            ctrl = Win32Desktop.IsKeyDown(VK_CONTROL); alt = Win32Desktop.IsKeyDown(VK_MENU); shift = Win32Desktop.IsKeyDown(VK_SHIFT);
            foreach (string k in keys) if (Win32Desktop.IsKeyDown(new Hotkey(k).VirtualKey)) { pressed = k; break; }
#else
            if (kb == null) return;
            escape = kb.escapeKey.isPressed;
            delete = kb.deleteKey.isPressed;
            ctrl = kb.ctrlKey.isPressed; alt = kb.altKey.isPressed; shift = kb.shiftKey.isPressed;
            foreach (string k in keys) { Key key = ToInputKey(k); if (key != Key.None && kb[key].isPressed) { pressed = k; break; } }
#endif
            // Don't take the click / key that started the capture.
            if (captureWaitRelease)
            {
                if (pressed == null && !escape && !delete) captureWaitRelease = false;
                return;
            }
            if (escape) { CancelHotkeyCapture(); return; }
            bool empty = delete && pressed == null && !ctrl && !alt && !shift;
            if (pressed == null && !empty) return;
            if (!empty && !ctrl && !alt && !shift && pressed[0] != 'F') return; // a bare letter would fire while typing
            Action<Hotkey> cb = hotkeyCapture;
            hotkeyCapture = null;
            captureEndedAt = Time.unscaledTime;
            foreach (string id in new List<string>(hotkeyHeld.Keys)) hotkeyHeld[id] = true; // don't fire it right away
            cb?.Invoke(empty ? new Hotkey("") : new Hotkey(pressed, ctrl, alt, shift));
        }

        // ================================================================== Pointer, idle, frame rate

        private void UpdatePointer()
        {
            Vector2 pos;
            bool known;
            if (nativeReady && adapter.TryGetCursorClientPoint(out Vector2 client))
            {
                pos = new Vector2(client.x, Screen.height - client.y); // Win32 client is top-left, Unity bottom-left
                known = true;
            }
            else if (Mouse.current != null)
            {
                pos = Mouse.current.position.ReadValue();
                known = true;
            }
            else
            {
                pos = default;
                known = false;
            }

            pointerOver = known && !hidden && IsPointInInteractiveWidget(pos);
            if (known && pointerOver && (pos - lastPointer).sqrMagnitude > 0.5f) lastActivityTime = Time.unscaledTime;
            if (pointerOver && Mouse.current != null && (Mouse.current.leftButton.isPressed || Mouse.current.rightButton.isPressed))
                lastActivityTime = Time.unscaledTime;
            lastPointer = pos;
        }

        /// <summary>Raises <see cref="ClickedOutside"/> when the left button goes down away from the widget.</summary>
        private void DetectClickOutside()
        {
            bool down;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            down = isOverlayActive ? Win32Desktop.IsKeyDown(VK_LBUTTON) : (Mouse.current != null && Mouse.current.leftButton.isPressed);
#else
            down = Mouse.current != null && Mouse.current.leftButton.isPressed;
#endif
            bool pressedNow = down && !leftWasDown;
            leftWasDown = down;
            if (pressedNow && !pointerOver && !PointerCaptured && !hidden) ClickedOutside?.Invoke();
        }

        private void UpdateFrameRate(WidgetSettings s)
        {
            bool active = !hidden && !IsQuiet && !(s.batterySaver && OnBattery) &&
                          (pointerOver || PointerCaptured || SecondsSinceActivity < activeGraceSeconds || (!isOverlayActive && Application.isFocused));
            int fps = active ? s.activeFps : s.idleFps;
            if (hidden) fps = Mathf.Min(fps, 10);
            if (fps <= 0) fps = Mathf.Max(30, Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value));
            if (Application.targetFrameRate != fps) Application.targetFrameRate = fps;
        }

        // ================================================================== Hit testing

        /// <summary>True when a screen point (bottom-left origin, pixels) is over something clickable.</summary>
        public bool IsPointInInteractiveWidget(Vector2 screenPos)
        {
            if (PointerCaptured && !hidden && !IsLocked) return true;
            if (screenPos.x < 0f || screenPos.y < 0f || screenPos.x > Screen.width || screenPos.y > Screen.height) return false;
            if (ExtraInteractive != null && ExtraInteractive(screenPos)) return true;
            if (Contains(alwaysRegions, screenPos)) return true;
            if (hidden || IsLocked) return false;
            if (PointerCaptured) return true;
            if (hitRegions.Count > 0) return Contains(hitRegions, screenPos);

            float nx = screenPos.x / Mathf.Max(1f, Screen.width);
            float ny = screenPos.y / Mathf.Max(1f, Screen.height);
            if (ny <= stripHeightNormalized) return true;
            return nx >= 1f - mapWidthNormalized && ny <= mapHeightNormalized;
        }

        private static bool Contains(List<(RectTransform rect, Canvas canvas)> list, Vector2 screenPos)
        {
            for (int i = 0; i < list.Count; i++)
            {
                (RectTransform rt, Canvas canvas) = list[i];
                if (rt == null || !rt.gameObject.activeInHierarchy) continue;
                Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                if (RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, cam) &&
                    (!rt.TryGetComponent(out IWidgetHitArea area) || area.TakesMouse(screenPos, cam))) return true;
            }
            return false;
        }

        private void RefreshCameraAndBackdrop()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            bool transparentBg = isOverlayActive || !showSimulatedDesktopInEditor;
            if (targetCamera != null)
            {
                targetCamera.clearFlags = CameraClearFlags.SolidColor;
                targetCamera.backgroundColor = transparentBg ? new Color(0f, 0f, 0f, 0f) : simulatedDesktopColor;
                if (transparentBg)
                {
                    // From WidgetKit: the see-through window blends premultiplied alpha; HDR / MSAA buffers break it.
                    if (targetCamera.allowHDR) targetCamera.allowHDR = false;
                    if (targetCamera.allowMSAA) targetCamera.allowMSAA = false;
                }
            }
            if (simulatedDesktopBackdrop != null) simulatedDesktopBackdrop.SetActive(!transparentBg);
        }
    }
}
