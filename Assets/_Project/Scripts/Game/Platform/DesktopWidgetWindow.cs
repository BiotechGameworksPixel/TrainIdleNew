using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TrainIdle.Game
{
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

        private const int MenuToggleVisible = 1, MenuLock = 2, MenuTopmost = 3, MenuWidgetMode = 4, MenuSettings = 5, MenuQuit = 9;
        private const int VK_CONTROL = 0x11, VK_MENU = 0x12, VK_W = 0x57, VK_L = 0x4C, VK_T = 0x54;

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
        private RectInt placedWorkArea;
        private List<WidgetMonitor> monitors = new List<WidgetMonitor>();
        private int lastUrgent;
        private float lastNotificationTime = -999f;
        private bool hotkeyW, hotkeyL, hotkeyT;
        private string startupError;

        /// <summary>Raised when hidden / locked / mode / topmost change (HUD buttons and Settings refresh).</summary>
        public event Action StateChanged;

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

            HandleHotkeys(s);
            HandleTray();
            UpdatePointer();
            UpdateFrameRate(s);

            if (nativeReady && isOverlayActive)
            {
                adapter.SetClickThrough(hidden || !pointerOver);
                monitorPollTimer -= Time.unscaledDeltaTime;
                if (monitorPollTimer <= 0f)
                {
                    monitorPollTimer = 2f;
                    PlaceOnMonitor(s, false);
                }
            }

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

        /// <summary>Puts the widget on the chosen monitor's work area (above the taskbar); follows resolution / taskbar changes.</summary>
        private void PlaceOnMonitor(WidgetSettings s, bool force)
        {
            if (!nativeReady || !isOverlayActive) return;
            monitors = adapter.GetMonitors();
            if (monitors.Count == 0) return;
            WidgetMonitor m = SelectedMonitor(s);
            if (!force && m.WorkArea.Equals(placedWorkArea)) return;
            placedWorkArea = m.WorkArea;
            adapter.SetBounds(m.WorkArea);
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

        /// <summary>Next / previous monitor (Settings ▸ Window ▸ Monitor).</summary>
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
            AudioListener.volume = hidden && s.muteWhenHidden ? 0f : s.masterVolume / 100f;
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
        public void Hide() => SetHidden(true);
        public void Show() => SetHidden(false);
        public void ToggleVisible() => SetHidden(!hidden);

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
            if (string.IsNullOrEmpty(message) || !s.windowsNotificationsWhenHidden) return;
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
                    new TrayMenuItem { Id = MenuToggleVisible, Text = hidden ? "Show widget\tCtrl+Alt+W" : "Hide widget\tCtrl+Alt+W" },
                    new TrayMenuItem { Id = MenuLock, Text = "Lock (click-through)\tCtrl+Alt+L", Checked = s.locked },
                    new TrayMenuItem { Id = MenuTopmost, Text = "Always on top\tCtrl+Alt+T", Checked = s.alwaysOnTop },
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

        private void HandleHotkeys(WidgetSettings s)
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.f11Key.wasPressedThisFrame) ToggleOverlayMode();
            if (!s.globalHotkeys) return;

            bool ctrlAlt, w, l, t;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            ctrlAlt = Win32Desktop.IsKeyDown(VK_CONTROL) && Win32Desktop.IsKeyDown(VK_MENU);
            w = ctrlAlt && Win32Desktop.IsKeyDown(VK_W);
            l = ctrlAlt && Win32Desktop.IsKeyDown(VK_L);
            t = ctrlAlt && Win32Desktop.IsKeyDown(VK_T);
#else
            ctrlAlt = kb != null && kb.ctrlKey.isPressed && kb.altKey.isPressed;
            w = ctrlAlt && kb.wKey.isPressed;
            l = ctrlAlt && kb.lKey.isPressed;
            t = ctrlAlt && kb.tKey.isPressed;
#endif
            if (w && !hotkeyW) ToggleVisible();
            if (l && !hotkeyL) ToggleLocked();
            if (t && !hotkeyT) ToggleAlwaysOnTop();
            hotkeyW = w; hotkeyL = l; hotkeyT = t;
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

        private void UpdateFrameRate(WidgetSettings s)
        {
            bool active = !hidden && (pointerOver || SecondsSinceActivity < activeGraceSeconds || (!isOverlayActive && Application.isFocused));
            int fps = active ? s.activeFps : s.idleFps;
            if (hidden) fps = Mathf.Min(fps, 10);
            if (fps <= 0) fps = Mathf.Max(30, Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value));
            if (Application.targetFrameRate != fps) Application.targetFrameRate = fps;
        }

        // ================================================================== Hit testing

        /// <summary>True when a screen point (bottom-left origin, pixels) is over something clickable.</summary>
        public bool IsPointInInteractiveWidget(Vector2 screenPos)
        {
            if (screenPos.x < 0f || screenPos.y < 0f || screenPos.x > Screen.width || screenPos.y > Screen.height) return false;
            if (Contains(alwaysRegions, screenPos)) return true;
            if (hidden || IsLocked) return false;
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
                if (RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, cam)) return true;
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
            }
            if (simulatedDesktopBackdrop != null) simulatedDesktopBackdrop.SetActive(!transparentBg);
        }
    }
}
