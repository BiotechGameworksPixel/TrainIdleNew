#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>
    /// Windows implementation of <see cref="IWidgetWindowAdapter"/> (based on the TWP widget window code):
    /// finds this process's Unity window (retrying for a few frames after start), switches it to a borderless
    /// DWM-transparent popup, toggles click-through / topmost / taskbar button, places it on a monitor's
    /// work area, and snapshots the original styles so they can be restored exactly.
    /// Compiled in the Windows Editor too (so mistakes show up while editing) but only created in players.
    /// </summary>
    public sealed class Win32WidgetWindow : IWidgetWindowAdapter
    {
        private const int HandleAcquisitionRetryFrames = 60;

        private IntPtr hWnd = IntPtr.Zero;
        private int attemptsRemaining = HandleAcquisitionRetryFrames;
        private int lastAttemptFrame = -1;
        private bool loggedFailure;

        public bool IsAlwaysOnTop { get; private set; } = true;
        public bool? AppliedClickThrough { get; private set; }
        public bool IsAvailable => EnsureWindowHandle();
        public IntPtr Handle => hWnd;

        public bool IsVisible => IsAvailable && IsWindowVisible(hWnd);
        public bool IsMinimized => IsAvailable && IsIconic(hWnd);
        public bool IsForeground => IsAvailable && GetForegroundWindow() == hWnd;

        // ------------------------------------------------------------------ Win32

        private const int GWL_STYLE = -16;
        private const int GWL_EXSTYLE = -20;
        private const long WS_POPUP = 0x80000000L;
        private const long WS_VISIBLE = 0x10000000L;
        private const long WS_EX_LAYERED = 0x00080000;
        private const long WS_EX_TRANSPARENT = 0x00000020;
        private const long WS_EX_TOPMOST = 0x00000008;
        private const long WS_EX_TOOLWINDOW = 0x00000080;
        private const long WS_EX_APPWINDOW = 0x00040000;

        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_FRAMECHANGED = 0x0020;
        private const uint SWP_SHOWWINDOW = 0x0040;

        private const int SW_HIDE = 0;
        private const int SW_SHOWNOACTIVATE = 4;
        private const int SW_MINIMIZE = 6;
        private const int SW_RESTORE = 9;

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);

        [StructLayout(LayoutKind.Sequential)] private struct MARGINS { public int Left, Right, Top, Bottom; }
        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MONITORINFOEX
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FLASHWINFO
        {
            public uint cbSize;
            public IntPtr hwnd;
            public uint dwFlags;
            public uint uCount;
            public uint dwTimeout;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct APPBARDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage;
            public uint uEdge;
            public RECT rc;
            public IntPtr lParam;
        }

        private const uint ABM_GETAUTOHIDEBAREX = 0xB;
        /// <summary>Window property (documented by Microsoft): never treat this window as a fullscreen app.</summary>
        private const string NotFullscreenProperty = "NonRudeHWND";

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref RECT rect, IntPtr data);

        [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("dwmapi.dll")] private static extern int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref MARGINS margins);
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hWnd, int attribute, ref int value, int size);
        [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr hWnd, uint colorKey, byte alpha, uint flags);
        private const uint LWA_COLORKEY = 0x1;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_DONOTROUND = 1;
        [DllImport("user32.dll", SetLastError = true)] private static extern bool GetCursorPos(out POINT point);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool ScreenToClient(IntPtr hWnd, ref POINT point);
        [DllImport("user32.dll", SetLastError = true)] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
        [DllImport("user32.dll")] private static extern bool EnumThreadWindows(uint threadId, EnumWindowsProc callback, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(IntPtr hWnd, StringBuilder name, int max);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr", SetLastError = true)] private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", EntryPoint = "GetWindowLong", SetLastError = true)] private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr", SetLastError = true)] private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr value);
        [DllImport("user32.dll", EntryPoint = "SetWindowLong", SetLastError = true)] private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int value);
        [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc callback, IntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfoW(IntPtr hMonitor, ref MONITORINFOEX info);
        [DllImport("shell32.dll")] private static extern IntPtr SHAppBarMessage(uint message, ref APPBARDATA data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool SetPropW(IntPtr hWnd, string name, IntPtr value);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr RemovePropW(IntPtr hWnd, string name);
        [DllImport("user32.dll")] private static extern bool FlashWindowEx(ref FLASHWINFO info);
        [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hWnd);
        [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr hMonitor, int dpiType, out uint dpiX, out uint dpiY);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern uint GetModuleFileNameW(IntPtr module, StringBuilder path, int size);

        private static long GetLong(IntPtr h, int index) =>
            IntPtr.Size == 8 ? GetWindowLongPtr64(h, index).ToInt64() : GetWindowLong32(h, index);

        private static void SetLong(IntPtr h, int index, long value)
        {
            if (IntPtr.Size == 8) SetWindowLongPtr64(h, index, new IntPtr(value));
            else SetWindowLong32(h, index, unchecked((int)value));
        }

        // ------------------------------------------------------------------ Handle

        private static IntPtr found;

        [AOT.MonoPInvokeCallback(typeof(EnumWindowsProc))]
        private static bool OnThreadWindow(IntPtr h, IntPtr lParam)
        {
            StringBuilder sb = new StringBuilder(64);
            GetClassNameW(h, sb, sb.Capacity);
            if (sb.ToString() == "UnityWndClass") { found = h; return false; }
            return true;
        }

        private bool EnsureWindowHandle()
        {
            if (hWnd != IntPtr.Zero) return true;
            if (Application.isEditor) return false; // never touch the Editor's own window
            if (attemptsRemaining <= 0)
            {
                if (!loggedFailure)
                {
                    loggedFailure = true;
                    Debug.LogError("[TrainIdle] Could not find this game's native window; the desktop widget runs as a normal window.");
                }
                return false;
            }
            if (lastAttemptFrame == Time.frameCount) return false;
            lastAttemptFrame = Time.frameCount;
            attemptsRemaining--;

            // The Unity window belongs to the main thread: look for its class there first (works even when the
            // game starts hidden or behind other windows), then fall back to the active / foreground window.
            found = IntPtr.Zero;
            try { EnumThreadWindows(GetCurrentThreadId(), OnThreadWindow, IntPtr.Zero); } catch (Exception) { found = IntPtr.Zero; }
            IntPtr candidate = found;
            if (candidate == IntPtr.Zero) candidate = GetActiveWindow();
            if (candidate == IntPtr.Zero) candidate = GetForegroundWindow();
            if (candidate == IntPtr.Zero || !IsOwnedByThisProcess(candidate)) return false;
            hWnd = candidate;
            return true;
        }

        private static bool IsOwnedByThisProcess(IntPtr h)
        {
            GetWindowThreadProcessId(h, out uint pid);
            return pid == GetCurrentProcessId();
        }

        // ------------------------------------------------------------------ Snapshot

        public WidgetWindowSnapshot Capture()
        {
            if (!IsAvailable) return default;
            long ex = GetLong(hWnd, GWL_EXSTYLE);
            GetWindowRect(hWnd, out RECT r);
            return new WidgetWindowSnapshot(GetLong(hWnd, GWL_STYLE), ex, (ex & WS_EX_TOPMOST) != 0,
                new RectInt(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top));
        }

        public void Restore(WidgetWindowSnapshot snapshot)
        {
            AppliedClickThrough = null;
            if (!snapshot.IsValid || !IsAvailable) return;
            MARGINS none = new MARGINS();
            DwmExtendFrameIntoClientArea(hWnd, ref none);
            RemovePropW(hWnd, NotFullscreenProperty);
            SetLong(hWnd, GWL_STYLE, snapshot.Style);
            SetLong(hWnd, GWL_EXSTYLE, snapshot.ExtendedStyle);
            RectInt b = snapshot.Bounds;
            if (b.width < 320 || b.height < 240) b = new RectInt(120, 120, 1600, 900);
            SetWindowPos(hWnd, snapshot.IsTopmost ? HWND_TOPMOST : HWND_NOTOPMOST, b.x, b.y, b.width, b.height,
                SWP_FRAMECHANGED | SWP_SHOWWINDOW);
            IsAlwaysOnTop = snapshot.IsTopmost;
        }

        // ------------------------------------------------------------------ Styles

        public void EnableWidgetStyle()
        {
            if (!IsAvailable) return;
            long style = (GetLong(hWnd, GWL_STYLE) & WS_VISIBLE) | WS_POPUP;
            SetLong(hWnd, GWL_STYLE, style | WS_VISIBLE);
            SetLong(hWnd, GWL_EXSTYLE, GetLong(hWnd, GWL_EXSTYLE) | WS_EX_LAYERED);
            EnableTransparency();
            // The see-through window is about as big as the screen; Windows must not put the taskbar away for it.
            SetPropW(hWnd, NotFullscreenProperty, new IntPtr(1));
            SetWindowPos(hWnd, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
        }

        public void EnableTransparency()
        {
            if (!IsAvailable) return;
            MARGINS margins = new MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
            int hr = DwmExtendFrameIntoClientArea(hWnd, ref margins);
            if (hr < 0) Debug.LogWarning($"[TrainIdle] DwmExtendFrameIntoClientArea failed (hr=0x{hr:X8}); transparency may not render.");
            SetLong(hWnd, GWL_EXSTYLE, GetLong(hWnd, GWL_EXSTYLE) | WS_EX_LAYERED);
            // From WidgetKit (shipped in PixelGarden): a layered window must get its attributes set or it may not show;
            // the colour key is pure black (the camera clears to RGB 0), so empty areas are see-through and click-through.
            SetLayeredWindowAttributes(hWnd, 0, 0, LWA_COLORKEY);
            // Windows 11: square corners suit pixel art (ignored on Windows 10).
            int corner = DWMWCP_DONOTROUND;
            DwmSetWindowAttribute(hWnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));
        }

        public void SetClickThrough(bool clickThrough)
        {
            if (AppliedClickThrough == clickThrough) return;
            if (!IsAvailable) return;
            long current = GetLong(hWnd, GWL_EXSTYLE);
            long updated = clickThrough
                ? current | WS_EX_LAYERED | WS_EX_TRANSPARENT
                : (current | WS_EX_LAYERED) & ~WS_EX_TRANSPARENT;
            SetLong(hWnd, GWL_EXSTYLE, updated);
            AppliedClickThrough = clickThrough;
        }

        public void SetAlwaysOnTop(bool onTop)
        {
            IsAlwaysOnTop = onTop;
            if (!IsAvailable) return;
            if (!SetWindowPos(hWnd, onTop ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE))
                Debug.LogWarning($"[TrainIdle] SetWindowPos (topmost) failed, Win32 error {Marshal.GetLastWin32Error()}.");
        }

        /// <summary>Hidden from the taskbar / Alt-Tab = tool window. Windows only refreshes the taskbar on hide + show.</summary>
        public void SetShowInTaskbar(bool show)
        {
            if (!IsAvailable) return;
            long ex = GetLong(hWnd, GWL_EXSTYLE);
            long wanted = show ? (ex & ~WS_EX_TOOLWINDOW) | WS_EX_APPWINDOW : (ex | WS_EX_TOOLWINDOW) & ~WS_EX_APPWINDOW;
            if (wanted == ex) return;
            bool visible = IsWindowVisible(hWnd);
            if (visible) ShowWindow(hWnd, SW_HIDE);
            SetLong(hWnd, GWL_EXSTYLE, wanted);
            if (visible) ShowWindow(hWnd, SW_SHOWNOACTIVATE);
            SetAlwaysOnTop(IsAlwaysOnTop);
        }

        public void SetBounds(RectInt r)
        {
            if (!IsAvailable || r.width <= 0 || r.height <= 0) return;
            SetWindowPos(hWnd, IsAlwaysOnTop ? HWND_TOPMOST : HWND_NOTOPMOST, r.x, r.y, r.width, r.height,
                SWP_FRAMECHANGED | SWP_NOACTIVATE | (IsWindowVisible(hWnd) ? SWP_SHOWWINDOW : 0));
        }

        public bool TryGetBounds(out RectInt r)
        {
            r = default;
            if (!IsAvailable || IsIconic(hWnd) || !GetWindowRect(hWnd, out RECT now)) return false;
            r = ToRect(now);
            return true;
        }

        public void SetVisible(bool visible)
        {
            if (!IsAvailable) return;
            if (visible)
            {
                ShowWindow(hWnd, IsIconic(hWnd) ? SW_RESTORE : SW_SHOWNOACTIVATE);
                SetAlwaysOnTop(IsAlwaysOnTop);
            }
            else ShowWindow(hWnd, SW_HIDE);
        }

        public void Minimize()
        {
            if (IsAvailable) ShowWindow(hWnd, SW_MINIMIZE);
        }

        public void Activate()
        {
            if (IsAvailable) SetForegroundWindow(hWnd);
        }

        public void Flash(int count)
        {
            if (!IsAvailable) return;
            const uint FLASHW_TRAY = 0x2, FLASHW_TIMERNOFG = 0xC;
            FLASHWINFO info = new FLASHWINFO
            {
                cbSize = (uint)Marshal.SizeOf(typeof(FLASHWINFO)), hwnd = hWnd,
                dwFlags = FLASHW_TRAY | (count <= 0 ? FLASHW_TIMERNOFG : 0), uCount = (uint)Mathf.Max(0, count), dwTimeout = 0,
            };
            FlashWindowEx(ref info);
        }

        // ------------------------------------------------------------------ Queries

        public bool TryGetCursorClientPoint(out Vector2 clientPoint)
        {
            clientPoint = default;
            if (!IsAvailable || !GetCursorPos(out POINT p)) return false;
            if (!ScreenToClient(hWnd, ref p)) return false;
            clientPoint = new Vector2(p.X, p.Y);
            return true;
        }

        public float GetDpi()
        {
            if (IsAvailable)
            {
                try
                {
                    uint dpi = GetDpiForWindow(hWnd);
                    if (dpi > 0) return dpi;
                }
                catch (EntryPointNotFoundException) { } // before Windows 10 1607
            }
            return Screen.dpi > 1f ? Screen.dpi : 96f;
        }

        private static List<WidgetMonitor> monitorResults;

        [AOT.MonoPInvokeCallback(typeof(MonitorEnumProc))]
        private static bool OnMonitor(IntPtr hMonitor, IntPtr hdc, ref RECT rect, IntPtr data)
        {
            MONITORINFOEX info = new MONITORINFOEX { cbSize = Marshal.SizeOf(typeof(MONITORINFOEX)) };
            if (!GetMonitorInfoW(hMonitor, ref info)) return true;
            float dpi = 96f;
            try
            {
                if (GetDpiForMonitor(hMonitor, 0, out uint dx, out uint _) == 0 && dx > 0) dpi = dx;
            }
            catch (Exception) { } // shcore missing (Windows 7/8.0)
            monitorResults.Add(new WidgetMonitor
            {
                Device = info.szDevice ?? "",
                Bounds = ToRect(info.rcMonitor),
                WorkArea = ToRect(info.rcWork),
                Primary = (info.dwFlags & 1) != 0,
                Dpi = dpi,
            });
            return true;
        }

        private static RectInt ToRect(RECT r) => new RectInt(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);

        public List<WidgetMonitor> GetMonitors()
        {
            monitorResults = new List<WidgetMonitor>();
            try { EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, OnMonitor, IntPtr.Zero); }
            catch (Exception e) { Debug.LogWarning($"[TrainIdle] Could not list monitors: {e.Message}"); }
            // Primary first, then left to right, so "Monitor 1" is the main one.
            monitorResults.Sort((a, b) => a.Primary != b.Primary ? (a.Primary ? -1 : 1) : a.Bounds.x.CompareTo(b.Bounds.x));
            return monitorResults;
        }

        public ScreenEdges GetAutoHideEdges(WidgetMonitor monitor)
        {
            ScreenEdges edges = ScreenEdges.None;
            RectInt b = monitor.Bounds;
            for (int edge = 0; edge < 4; edge++) // ABE_LEFT, ABE_TOP, ABE_RIGHT, ABE_BOTTOM
            {
                APPBARDATA data = new APPBARDATA
                {
                    cbSize = Marshal.SizeOf(typeof(APPBARDATA)), uEdge = (uint)edge,
                    rc = new RECT { Left = b.xMin, Top = b.yMin, Right = b.xMax, Bottom = b.yMax },
                };
                if (SHAppBarMessage(ABM_GETAUTOHIDEBAREX, ref data) != IntPtr.Zero) edges |= (ScreenEdges)(1 << edge);
            }
            return edges;
        }

        public string ExecutablePath
        {
            get
            {
                StringBuilder sb = new StringBuilder(1024);
                return GetModuleFileNameW(IntPtr.Zero, sb, sb.Capacity) > 0 ? sb.ToString() : "";
            }
        }
    }
}
#endif
