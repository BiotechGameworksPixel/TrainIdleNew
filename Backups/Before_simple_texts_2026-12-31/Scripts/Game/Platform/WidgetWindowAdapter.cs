using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>Edges of a screen (Left = 1 &lt;&lt; ABE_LEFT and so on, as Windows numbers them).</summary>
    [System.Flags]
    public enum ScreenEdges { None = 0, Left = 1, Top = 2, Right = 4, Bottom = 8 }

    /// <summary>A monitor: device name, full bounds and work area (without the taskbar), in desktop pixels.</summary>
    public struct WidgetMonitor
    {
        public string Device;
        public RectInt Bounds;
        public RectInt WorkArea;
        public bool Primary;
        public float Dpi;

        public string Label(int index) =>
            $"{index + 1}{(Primary ? " (main)" : "")}  {Bounds.width}×{Bounds.height}";
    }

    /// <summary>Window state captured before the widget changes it, so it can be put back exactly.</summary>
    public readonly struct WidgetWindowSnapshot
    {
        public readonly long Style;
        public readonly long ExtendedStyle;
        public readonly bool IsTopmost;
        public readonly RectInt Bounds;
        public readonly bool IsValid;

        public WidgetWindowSnapshot(long style, long extendedStyle, bool isTopmost, RectInt bounds)
        {
            Style = style;
            ExtendedStyle = extendedStyle;
            IsTopmost = isTopmost;
            Bounds = bounds;
            IsValid = true;
        }
    }

    /// <summary>
    /// What the widget needs from the OS window (Windows: <see cref="Win32WidgetWindow"/>; elsewhere and in
    /// the Editor: <see cref="NullWidgetWindow"/>, which does nothing and reports "not available").
    /// </summary>
    public interface IWidgetWindowAdapter
    {
        /// <summary>False until the native window handle is found (retried for a few frames after start).</summary>
        bool IsAvailable { get; }
        bool IsAlwaysOnTop { get; }
        bool? AppliedClickThrough { get; }
        bool IsVisible { get; }
        bool IsMinimized { get; }
        bool IsForeground { get; }

        WidgetWindowSnapshot Capture();
        void Restore(WidgetWindowSnapshot snapshot);

        /// <summary>Borderless popup with per-pixel transparency (desktop widget) or back to the captured style.</summary>
        void EnableWidgetStyle();
        void EnableTransparency();
        void SetClickThrough(bool clickThrough);
        void SetAlwaysOnTop(bool onTop);
        void SetShowInTaskbar(bool show);
        void SetBounds(RectInt desktopRect);
        /// <summary>Where the window really is now (false: unknown, or minimized).</summary>
        bool TryGetBounds(out RectInt desktopRect);
        void SetVisible(bool visible);
        void Minimize();
        void Activate();
        void Flash(int count);

        bool TryGetCursorClientPoint(out Vector2 clientPoint);
        float GetDpi();
        List<WidgetMonitor> GetMonitors();
        /// <summary>Edges of this monitor where a taskbar (or another bar) hides until the mouse touches the edge.</summary>
        ScreenEdges GetAutoHideEdges(WidgetMonitor monitor);
        /// <summary>Path of the running executable (empty when unknown).</summary>
        string ExecutablePath { get; }
        System.IntPtr Handle { get; }
    }

    /// <summary>Editor / non-Windows stand-in: nothing native happens.</summary>
    public sealed class NullWidgetWindow : IWidgetWindowAdapter
    {
        public bool IsAvailable => false;
        public bool IsAlwaysOnTop { get; private set; } = true;
        public bool? AppliedClickThrough { get; private set; }
        public bool IsVisible { get; private set; } = true;
        public bool IsMinimized => false;
        public bool IsForeground => Application.isFocused;
        public WidgetWindowSnapshot Capture() => default;
        public void Restore(WidgetWindowSnapshot snapshot) => AppliedClickThrough = null;
        public void EnableWidgetStyle() { }
        public void EnableTransparency() { }
        public void SetClickThrough(bool clickThrough) => AppliedClickThrough = clickThrough;
        public void SetAlwaysOnTop(bool onTop) => IsAlwaysOnTop = onTop;
        public void SetShowInTaskbar(bool show) { }
        public void SetBounds(RectInt desktopRect) { }
        public bool TryGetBounds(out RectInt desktopRect) { desktopRect = default; return false; }
        public void SetVisible(bool visible) => IsVisible = visible;
        public void Minimize() { }
        public void Activate() { }
        public void Flash(int count) { }
        public bool TryGetCursorClientPoint(out Vector2 clientPoint) { clientPoint = default; return false; }
        public float GetDpi() => Screen.dpi > 1f ? Screen.dpi : 96f;

        public List<WidgetMonitor> GetMonitors()
        {
            RectInt r = new RectInt(0, 0, Screen.currentResolution.width, Screen.currentResolution.height);
            return new List<WidgetMonitor> { new WidgetMonitor { Device = "", Bounds = r, WorkArea = r, Primary = true, Dpi = GetDpi() } };
        }

        public ScreenEdges GetAutoHideEdges(WidgetMonitor monitor) => ScreenEdges.None;

        public string ExecutablePath => "";
        public System.IntPtr Handle => System.IntPtr.Zero;
    }
}
