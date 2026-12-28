#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>A click on the tray icon, or a menu choice (read in Update, never inside the Windows callback).</summary>
    public enum TrayEvent { LeftClick, DoubleClick, RightClick }

    public struct TrayMenuItem
    {
        public int Id;
        public string Text;
        public bool Checked;
        public bool Disabled;
        public bool Separator;
        public static TrayMenuItem Line => new TrayMenuItem { Separator = true };
    }

    /// <summary>
    /// System-tray icon for the desktop widget: a hidden window receives the icon's mouse messages (Windows
    /// dispatches them through Unity's own message loop, on the main thread), queues them, and the game reads
    /// them in Update. The right-click menu is a native popup menu. Also shows Windows notifications
    /// (balloons / toasts) while the widget is hidden, and re-adds itself if Explorer restarts.
    /// Compiled in the Windows Editor too, but only created in Windows players.
    /// </summary>
    public static class Win32TrayIcon
    {
        private const string ClassName = "TrainIdleTrayWindow";
        private const uint WM_APP = 0x8000;
        private const uint WM_TRAY = WM_APP + 77;
        private const uint WM_LBUTTONUP = 0x0202;
        private const uint WM_LBUTTONDBLCLK = 0x0203;
        private const uint WM_RBUTTONUP = 0x0205;
        private const uint WM_CONTEXTMENU = 0x007B;
        private const uint WM_NULL = 0x0000;

        private const uint NIM_ADD = 0, NIM_MODIFY = 1, NIM_DELETE = 2;
        private const uint NIF_MESSAGE = 0x1, NIF_ICON = 0x2, NIF_TIP = 0x4, NIF_INFO = 0x10;
        private const uint NIIF_INFO = 0x1, NIIF_NOSOUND = 0x10;

        private const uint MF_STRING = 0x0, MF_GRAYED = 0x1, MF_CHECKED = 0x8, MF_SEPARATOR = 0x800;
        private const uint TPM_RIGHTBUTTON = 0x2, TPM_BOTTOMALIGN = 0x20, TPM_NONOTIFY = 0x80, TPM_RETURNCMD = 0x100;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NOTIFYICONDATAW
        {
            public uint cbSize;
            public IntPtr hWnd;
            public uint uID;
            public uint uFlags;
            public uint uCallbackMessage;
            public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
            public uint dwState;
            public uint dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
            public uint uTimeoutOrVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
            public uint dwInfoFlags;
            public Guid guidItem;
            public IntPtr hBalloonIcon;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WNDCLASSEXW
        {
            public uint cbSize;
            public uint style;
            public IntPtr lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            public string lpszMenuName;
            public string lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }

        private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern bool Shell_NotifyIconW(uint message, ref NOTIFYICONDATAW data);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern uint ExtractIconExW(string file, int index, IntPtr[] large, IntPtr[] small, uint count);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern ushort RegisterClassExW(ref WNDCLASSEXW wc);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool UnregisterClassW(string className, IntPtr instance);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateWindowExW(uint exStyle, string className, string windowName, uint style,
            int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
        [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern IntPtr DefWindowProcW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessageW(string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandleW(string module);
        [DllImport("user32.dll")] private static extern IntPtr LoadIconW(IntPtr instance, IntPtr name);
        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
        [DllImport("user32.dll")] private static extern IntPtr CreatePopupMenu();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool AppendMenuW(IntPtr menu, uint flags, UIntPtr id, string text);
        [DllImport("user32.dll")] private static extern int TrackPopupMenuEx(IntPtr menu, uint flags, int x, int y, IntPtr hWnd, IntPtr tpm);
        [DllImport("user32.dll")] private static extern bool DestroyMenu(IntPtr menu);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT point);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern uint GetModuleFileNameW(IntPtr module, StringBuilder path, int size);

        private static WndProcDelegate wndProc; // kept alive: Windows holds a pointer to it
        private static IntPtr window;
        private static IntPtr icon;
        private static bool ownsIcon;
        private static bool added;
        private static bool classRegistered;
        private static uint taskbarCreatedMessage;
        private static string tooltip = "Train Idle";
        private static readonly Queue<TrayEvent> pending = new Queue<TrayEvent>();
        private static bool needsReAdd;

        public static bool IsCreated => added;

        /// <summary>Adds the icon (no-op outside Windows players). Returns false if Windows refused.</summary>
        public static bool Create(string tip)
        {
            if (Application.isEditor) return false;
            if (added) { SetTooltip(tip); return true; }
            tooltip = string.IsNullOrEmpty(tip) ? "Train Idle" : tip;
            try
            {
                IntPtr instance = GetModuleHandleW(null);
                if (!classRegistered)
                {
                    wndProc = WndProc;
                    WNDCLASSEXW wc = new WNDCLASSEXW
                    {
                        cbSize = (uint)Marshal.SizeOf(typeof(WNDCLASSEXW)),
                        lpfnWndProc = Marshal.GetFunctionPointerForDelegate(wndProc),
                        hInstance = instance,
                        lpszClassName = ClassName,
                    };
                    if (RegisterClassExW(ref wc) == 0)
                    {
                        Debug.LogWarning($"[TrainIdle] Tray: RegisterClassEx failed ({Marshal.GetLastWin32Error()}).");
                        return false;
                    }
                    classRegistered = true;
                }
                // A hidden top-level window (not message-only) so the menu can take the foreground and close properly.
                if (window == IntPtr.Zero)
                    window = CreateWindowExW(0, ClassName, "Train Idle Tray", 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, instance, IntPtr.Zero);
                if (window == IntPtr.Zero)
                {
                    Debug.LogWarning($"[TrainIdle] Tray: CreateWindowEx failed ({Marshal.GetLastWin32Error()}).");
                    return false;
                }
                taskbarCreatedMessage = RegisterWindowMessageW("TaskbarCreated");
                if (icon == IntPtr.Zero) LoadAppIcon();
                added = Add();
                return added;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[TrainIdle] Tray icon unavailable: {e.Message}");
                return false;
            }
        }

        private static void LoadAppIcon()
        {
            StringBuilder sb = new StringBuilder(1024);
            string exe = GetModuleFileNameW(IntPtr.Zero, sb, sb.Capacity) > 0 ? sb.ToString() : null;
            IntPtr[] small = new IntPtr[1];
            if (!string.IsNullOrEmpty(exe) && ExtractIconExW(exe, 0, null, small, 1) > 0 && small[0] != IntPtr.Zero)
            {
                icon = small[0];
                ownsIcon = true;
            }
            else
            {
                icon = LoadIconW(IntPtr.Zero, new IntPtr(32512)); // IDI_APPLICATION
                ownsIcon = false;
            }
        }

        private static NOTIFYICONDATAW Data(uint flags) => new NOTIFYICONDATAW
        {
            cbSize = (uint)Marshal.SizeOf(typeof(NOTIFYICONDATAW)),
            hWnd = window,
            uID = 1,
            uFlags = flags,
            uCallbackMessage = WM_TRAY,
            hIcon = icon,
            szTip = tooltip,
            szInfo = "",
            szInfoTitle = "",
        };

        private static bool Add()
        {
            NOTIFYICONDATAW d = Data(NIF_MESSAGE | NIF_ICON | NIF_TIP);
            return Shell_NotifyIconW(NIM_ADD, ref d);
        }

        public static void SetTooltip(string tip)
        {
            tooltip = string.IsNullOrEmpty(tip) ? "Train Idle" : (tip.Length > 120 ? tip.Substring(0, 120) : tip);
            if (!added) return;
            NOTIFYICONDATAW d = Data(NIF_TIP);
            Shell_NotifyIconW(NIM_MODIFY, ref d);
        }

        /// <summary>A Windows notification from the tray icon (shown as a toast on Windows 10/11).</summary>
        public static void ShowNotification(string title, string text)
        {
            if (!added) return;
            NOTIFYICONDATAW d = Data(NIF_INFO);
            d.szInfoTitle = Trim(title, 63);
            d.szInfo = Trim(text, 255);
            d.dwInfoFlags = NIIF_INFO | NIIF_NOSOUND;
            Shell_NotifyIconW(NIM_MODIFY, ref d);
        }

        private static string Trim(string s, int max) => string.IsNullOrEmpty(s) ? "" : (s.Length > max ? s.Substring(0, max) : s);

        /// <summary>Next queued click, if any. Also re-adds the icon after an Explorer restart.</summary>
        public static bool TryDequeue(out TrayEvent e)
        {
            if (needsReAdd && window != IntPtr.Zero)
            {
                needsReAdd = false;
                added = Add();
            }
            if (pending.Count > 0) { e = pending.Dequeue(); return true; }
            e = default;
            return false;
        }

        /// <summary>Shows the menu at the mouse and returns the chosen item's id (0 = nothing). Blocks until closed.</summary>
        public static int ShowMenu(IList<TrayMenuItem> items)
        {
            if (window == IntPtr.Zero || items == null || items.Count == 0) return 0;
            IntPtr menu = CreatePopupMenu();
            if (menu == IntPtr.Zero) return 0;
            try
            {
                foreach (TrayMenuItem it in items)
                {
                    if (it.Separator) { AppendMenuW(menu, MF_SEPARATOR, UIntPtr.Zero, null); continue; }
                    uint flags = MF_STRING | (it.Checked ? MF_CHECKED : 0) | (it.Disabled ? MF_GRAYED : 0);
                    AppendMenuW(menu, flags, new UIntPtr((uint)it.Id), it.Text);
                }
                GetCursorPos(out POINT p);
                SetForegroundWindow(window); // otherwise the menu doesn't close when clicking elsewhere
                int chosen = TrackPopupMenuEx(menu, TPM_RIGHTBUTTON | TPM_BOTTOMALIGN | TPM_NONOTIFY | TPM_RETURNCMD, p.X, p.Y, window, IntPtr.Zero);
                PostMessageW(window, WM_NULL, IntPtr.Zero, IntPtr.Zero);
                return chosen;
            }
            finally
            {
                DestroyMenu(menu);
            }
        }

        public static void Destroy()
        {
            try
            {
                if (added)
                {
                    NOTIFYICONDATAW d = Data(0);
                    Shell_NotifyIconW(NIM_DELETE, ref d);
                }
                added = false;
                if (window != IntPtr.Zero) DestroyWindow(window);
                window = IntPtr.Zero;
                if (ownsIcon && icon != IntPtr.Zero) DestroyIcon(icon);
                icon = IntPtr.Zero;
                if (classRegistered) UnregisterClassW(ClassName, GetModuleHandleW(null));
                classRegistered = false;
                pending.Clear();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[TrainIdle] Tray cleanup: {e.Message}");
            }
        }

        [AOT.MonoPInvokeCallback(typeof(WndProcDelegate))]
        private static IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (msg == WM_TRAY)
                {
                    uint mouse = (uint)(lParam.ToInt64() & 0xFFFF);
                    if (mouse == WM_LBUTTONUP) pending.Enqueue(TrayEvent.LeftClick);
                    else if (mouse == WM_LBUTTONDBLCLK) pending.Enqueue(TrayEvent.DoubleClick);
                    else if (mouse == WM_RBUTTONUP || mouse == WM_CONTEXTMENU) pending.Enqueue(TrayEvent.RightClick);
                    return IntPtr.Zero;
                }
                if (taskbarCreatedMessage != 0 && msg == taskbarCreatedMessage)
                {
                    needsReAdd = true;
                    return IntPtr.Zero;
                }
            }
            catch (Exception)
            {
                // Never let an exception cross back into Windows.
            }
            return DefWindowProcW(hWnd, msg, wParam, lParam);
        }
    }

    /// <summary>
    /// Windows helpers: "Start with Windows" (HKCU\...\Run, no admin rights needed) and global hotkeys polled
    /// with GetAsyncKeyState (works while another app has focus, needs no message hooks).
    /// </summary>
    public static class Win32Desktop
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValue = "TrainIdle";
        public const string AutostartArgument = "--autostart";
        private static readonly IntPtr HKEY_CURRENT_USER = new IntPtr(unchecked((int)0x80000001));
        private const int KEY_QUERY_VALUE = 0x1, KEY_SET_VALUE = 0x2;
        private const int REG_SZ = 1;

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] private static extern int RegOpenKeyExW(IntPtr key, string subKey, int options, int access, out IntPtr result);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] private static extern int RegSetValueExW(IntPtr key, string name, int reserved, int type, byte[] data, int size);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] private static extern int RegQueryValueExW(IntPtr key, string name, IntPtr reserved, out int type, byte[] data, ref int size);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] private static extern int RegDeleteValueW(IntPtr key, string name);
        [DllImport("advapi32.dll")] private static extern int RegCloseKey(IntPtr key);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);

        /// <summary>Adds or removes the game from the programs Windows starts at sign-in. Returns false on failure.</summary>
        public static bool SetStartWithWindows(bool enable, string exePath)
        {
            if (Application.isEditor) return false;
            if (RegOpenKeyExW(HKEY_CURRENT_USER, RunKey, 0, KEY_SET_VALUE | KEY_QUERY_VALUE, out IntPtr key) != 0) return false;
            try
            {
                if (!enable)
                {
                    int r = RegDeleteValueW(key, RunValue);
                    return r == 0 || r == 2; // 2 = wasn't there
                }
                if (string.IsNullOrEmpty(exePath)) return false;
                byte[] data = Encoding.Unicode.GetBytes($"\"{exePath}\" {AutostartArgument}\0");
                return RegSetValueExW(key, RunValue, 0, REG_SZ, data, data.Length) == 0;
            }
            finally
            {
                RegCloseKey(key);
            }
        }

        /// <summary>True when the Run entry exists and points at <paramref name="exePath"/>.</summary>
        public static bool IsStartWithWindows(string exePath)
        {
            if (Application.isEditor) return false;
            if (RegOpenKeyExW(HKEY_CURRENT_USER, RunKey, 0, KEY_QUERY_VALUE, out IntPtr key) != 0) return false;
            try
            {
                int size = 4096;
                byte[] data = new byte[size];
                if (RegQueryValueExW(key, RunValue, IntPtr.Zero, out int type, data, ref size) != 0 || type != REG_SZ) return false;
                string value = Encoding.Unicode.GetString(data, 0, Mathf.Max(0, size)).TrimEnd('\0');
                return string.IsNullOrEmpty(exePath) || value.IndexOf(exePath, StringComparison.OrdinalIgnoreCase) >= 0;
            }
            finally
            {
                RegCloseKey(key);
            }
        }

        /// <summary>True while the key is held down, wherever the focus is.</summary>
        public static bool IsKeyDown(int virtualKey) => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;

        // ---- Fullscreen detection (quiet mode)

        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public int dwFlags; }

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetDesktopWindow();
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hWnd, int flags);
        [DllImport("user32.dll")] private static extern bool GetMonitorInfoW(IntPtr monitor, ref MONITORINFO info);
        [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr hWnd, out int processId);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(IntPtr hWnd, StringBuilder name, int max);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);

        /// <summary>
        /// True when another program's window covers a whole monitor (a game, a fullscreen video, a presentation).
        /// The desktop itself and our own window never count.
        /// </summary>
        private static int ownPid;

        public static bool IsForegroundFullscreen()
        {
            if (Application.isEditor) return false;
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero || fg == GetShellWindow() || fg == GetDesktopWindow() || !IsWindowVisible(fg)) return false;
                GetWindowThreadProcessId(fg, out int pid);
                if (ownPid == 0) ownPid = System.Diagnostics.Process.GetCurrentProcess().Id;
                if (pid == ownPid) return false;
                StringBuilder cls = new StringBuilder(64);
                GetClassNameW(fg, cls, cls.Capacity);
                string c = cls.ToString();
                if (c == "WorkerW" || c == "Progman" || c == "Shell_TrayWnd") return false;
                if (!GetWindowRect(fg, out RECT w)) return false;
                IntPtr mon = MonitorFromWindow(fg, 2 /* MONITOR_DEFAULTTONEAREST */);
                MONITORINFO mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                if (!GetMonitorInfoW(mon, ref mi)) return false;
                return w.Left <= mi.rcMonitor.Left && w.Top <= mi.rcMonitor.Top &&
                       w.Right >= mi.rcMonitor.Right && w.Bottom >= mi.rcMonitor.Bottom;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
#endif
