#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>
    /// Keeps the game's window invisible while it loads (Windows players): from the first moment scripts run, Windows
    /// draws nothing of the window ("cloaked"), although Unity goes on loading and drawing as usual.
    /// <see cref="DesktopWidgetWindow"/> calls <see cref="Reveal"/> once the window is placed and drawn.
    /// If that never happens (loading fails or hangs), a timer shows the window anyway, so the game can't stay lost.
    /// </summary>
    public static class Win32StartupCloak
    {
        /// <summary>The window shows itself after this long, whatever happened.</summary>
        private const int GiveUpMilliseconds = 20000;
        private const int DWMWA_CLOAK = 13;

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hWnd, int attribute, ref int value, int size);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] private static extern bool EnumThreadWindows(uint threadId, EnumWindowsProc callback, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(IntPtr hWnd, StringBuilder name, int max);

        private static readonly object gate = new object();
        private static IntPtr window;
        private static IntPtr found;
        private static bool revealed;
        private static Timer giveUp;

        public static bool IsCloaked { get { lock (gate) return window != IntPtr.Zero && !revealed; } }

        // The window normally exists at the first of these; the later ones only matter if it doesn't yet.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void AtSubsystems() => Cloak();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)] private static void AtAssemblies() => Cloak();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)] private static void AtSplash() => Cloak();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] private static void AtScene() => Cloak();

        private static void Cloak()
        {
            if (Application.isEditor) return; // never touch the Editor's own window
            lock (gate)
            {
                if (window != IntPtr.Zero || revealed) return;
                try
                {
                    found = IntPtr.Zero;
                    EnumThreadWindows(GetCurrentThreadId(), OnThreadWindow, IntPtr.Zero);
                    if (found == IntPtr.Zero || !Set(found, true)) return;
                    window = found;
                    giveUp = new Timer(_ => Reveal(), null, GiveUpMilliseconds, Timeout.Infinite);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[TrainIdle] The window can't be hidden while loading: {e.Message}");
                }
            }
        }

        /// <summary>Lets Windows draw the window. Safe to call again and from any thread.</summary>
        public static void Reveal()
        {
            lock (gate)
            {
                if (revealed) return;
                revealed = true;
                giveUp?.Dispose();
                giveUp = null;
                if (window != IntPtr.Zero) Set(window, false);
            }
        }

        private static bool Set(IntPtr h, bool cloaked)
        {
            int value = cloaked ? 1 : 0;
            return DwmSetWindowAttribute(h, DWMWA_CLOAK, ref value, sizeof(int)) >= 0;
        }

        [AOT.MonoPInvokeCallback(typeof(EnumWindowsProc))]
        private static bool OnThreadWindow(IntPtr h, IntPtr lParam)
        {
            StringBuilder sb = new StringBuilder(64);
            GetClassNameW(h, sb, sb.Capacity);
            if (sb.ToString() != "UnityWndClass") return true;
            found = h;
            return false;
        }
    }
}
#endif
