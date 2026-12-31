using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>
    /// Scale and placement of the widget, as pure math (unit-tested). Units: "canvas units" are the HUD's design
    /// pixels (the strip is 230 tall); screen pixels are physical pixels of the widget window.
    /// </summary>
    public static class WidgetLayoutMath
    {
        /// <summary>
        /// Height the HUD needs with small kit pixels (2 units): strip (230) + gap + the tallest pop-up + margin. The HUD
        /// builder writes the real numbers for the theme's pixel size into <see cref="UI.WidgetLayoutController"/>.
        /// </summary>
        public const float RequiredHeight = 920f;
        /// <summary>Same for the width: left rail + the widest pop-up + margins.</summary>
        public const float RequiredWidth = 1400f;
        /// <summary>Narrowest the frame may get: rails, control panel, map device and some strip.</summary>
        public const float MinFrameWidth = 1100f;
        public const float MinScale = 0.35f;

        /// <summary>Windows display scaling as a factor (96 dpi = 1×).</summary>
        public static float DpiScale(float dpi) => dpi > 1f ? dpi / 96f : 1f;

        /// <summary>
        /// Canvas scale factor for a window of <paramref name="width"/> × <paramref name="height"/> screen pixels.
        /// UI size multiplies the basis (Windows scaling or screen height) exactly: 110% is 1.1 times as big as 100%, where an
        /// art pixel is <see cref="ArtPixelsAt100"/> screen pixels. The result is capped so the HUD and its biggest pop-up fit
        /// (<paramref name="limited"/> tells when the cap kicked in). Only with Crisp pixels on it goes to the nearest sharp size
        /// (<see cref="SnapCrisp"/>); Settings then shows the size it really has (<see cref="SizePercent"/>).
        /// <paramref name="artPixel"/> = canvas units per art pixel of the UI kit; the required size is what the HUD plus its
        /// biggest pop-up take.
        /// </summary>
        public static float ResolveScale(float width, float height, float dpi, WidgetSettings s, out bool limited,
            float artPixel = 2f, float requiredWidth = RequiredWidth, float requiredHeight = RequiredHeight)
        {
            float wanted = FullSize(height, dpi, s.scaleBasis, artPixel) * Mathf.Max(0.1f, s.uiSizePercent / 100f);
            float fit = FitLimit(width, height, s.widthPercent / 100f, requiredWidth, requiredHeight);
            limited = wanted > fit + 1e-4f;
            float scale = Mathf.Min(wanted, fit);
            if (s.crispPixels) scale = SnapCrisp(scale, artPixel, fit);
            return Mathf.Max(Mathf.Min(MinScale, fit), scale);
        }

        /// <summary>Screen pixels per art pixel at UI size 100% on a screen without Windows scaling: sharp, and room to grow.</summary>
        public const float ArtPixelsAt100 = 2f;

        /// <summary>
        /// Screen height / 1080 in steps of 1/96, like Windows scaling, so the <see cref="AutoHideLine"/> pixels left free for a
        /// hidden taskbar don't change the size.
        /// </summary>
        public static float HeightScale(float height) => Mathf.Max(1f, Mathf.Round((height + AutoHideLine * 0.5f) / 1080f * 96f)) / 96f;

        /// <summary>Canvas scale factor at UI size 100%.</summary>
        public static float FullSize(float height, float dpi, WidgetScaleBasis basis, float artPixel = 2f) =>
            (basis == WidgetScaleBasis.ScreenHeight ? HeightScale(height) : DpiScale(dpi)) * ArtPixelsAt100 / Mathf.Max(0.01f, artPixel);

        /// <summary>The UI size a canvas scale factor really is, in percent.</summary>
        public static int SizePercent(float scale, float fullSize) => Mathf.RoundToInt(scale / Mathf.Max(0.01f, fullSize) * 100f);

        /// <summary>
        /// The UI size one step bigger (1) or smaller (-1) than what is on screen now (<paramref name="scale"/>), never above what
        /// fits (<paramref name="fit"/>). With <paramref name="crisp"/> a step is the next sharp size.
        /// </summary>
        public static int StepSize(float scale, float fullSize, float fit, int dir, bool crisp, float artPixel = 2f)
        {
            int most = Mathf.Max(1, Mathf.FloorToInt(fit / Mathf.Max(0.01f, fullSize) * 100f + 0.01f));
            int now = SizePercent(scale, fullSize), next;
            if (crisp)
            {
                float pixels = scale * artPixel;
                float step = pixels < 2f - 1e-3f || (dir < 0 && pixels < 2f + 1e-3f) ? 0.5f : 1f;
                float to = SnapCrisp((pixels + dir * step) / artPixel, artPixel, fit);
                next = SizePercent(to, fullSize);
                most = Mathf.Max(most, now);
            }
            else next = WidgetSettings.Step(WidgetSettings.UiSizeSteps, now, dir);
            int least = WidgetSettings.UiSizeSteps[0];
            if (next < least) next = Mathf.Min(now, least);
            return Mathf.Min(next, most);
        }

        /// <summary>
        /// Largest scale at which the strip plus the tallest / widest pop-up fit on the screen. Pop-ups that stick
        /// out of a narrow frame are pushed back inside the screen by the layout controller, so the frame width
        /// doesn't limit the scale.
        /// </summary>
        public static float FitLimit(float width, float height, float widthFraction,
            float requiredWidth = RequiredWidth, float requiredHeight = RequiredHeight)
        {
            float w = Mathf.Max(1f, width);
            float h = Mathf.Max(1f, height);
            return Mathf.Min(h / Mathf.Max(1f, requiredHeight), w / Mathf.Max(1f, requiredWidth));
        }

        /// <summary>
        /// The nearest scale at which an art pixel of the UI kit is a whole number of screen pixels (half ones are allowed
        /// below 2, where whole steps would be too coarse), never above <paramref name="max"/>.
        /// With 2 units per art pixel: 1.37 → 1.5, 1.6 → 1.5, 2.2 → 2, 0.81 → 0.75. With 2.5 (multiplier 0.8):
        /// 1 → 0.8 (2 screen pixels), 1.25 → 1.2 (3), 1.5 → 1.6 (4), 2 → 2 (5).
        /// </summary>
        public static float SnapCrisp(float scale, float artPixel = 2f, float max = float.PositiveInfinity)
        {
            float unit = Mathf.Max(0.01f, artPixel);
            float wanted = Mathf.Min(scale, max) * unit;
            float step = wanted < 2f ? 0.5f : 1f;
            float pixels = Mathf.Max(0.5f, Mathf.Floor(wanted / step + 0.499f) * step); // exactly in between: the smaller
            float most = max * unit + 1e-3f;
            if (pixels > most)
            {
                step = most < 2f ? 0.5f : 1f;
                pixels = Mathf.Max(0.5f, Mathf.Floor(most / step) * step);
            }
            return pixels / unit;
        }

        /// <summary>
        /// Horizontal span of the widget frame inside a canvas <paramref name="canvasWidth"/> units wide:
        /// returns the left edge and the width. Never narrower than <paramref name="minWidth"/> (or the canvas).
        /// </summary>
        public static (float x, float width) FrameSpan(float canvasWidth, int widthPercent, WidgetAlignment alignment,
            float minWidth = MinFrameWidth)
        {
            float full = Mathf.Max(1f, canvasWidth);
            float w = Mathf.Clamp(full * Mathf.Clamp(widthPercent, 1, 100) / 100f, Mathf.Min(minWidth, full), full);
            w = Mathf.Round(w);
            float x = alignment == WidgetAlignment.Left ? 0f
                : alignment == WidgetAlignment.Right ? full - w
                : Mathf.Round((full - w) * 0.5f);
            return (x, w);
        }

        /// <summary>Span of the widget frame in corner mode: as wide as the map device, against the left or right edge.</summary>
        public static (float x, float width) CornerSpan(float canvasWidth, float deviceWidth, bool left)
        {
            float w = Mathf.Min(deviceWidth, canvasWidth);
            return (left ? 0f : canvasWidth - w, w);
        }

        /// <summary>How much of an automatically hidden taskbar Windows leaves on screen (pixels): the line the mouse has to touch.</summary>
        public const int AutoHideLine = 2;

        /// <summary>
        /// The widget's window (<paramref name="area"/>, desktop pixels with y going down) without the line where a taskbar
        /// hides. A window over that line takes the mouse before the taskbar does, and one that covers the whole monitor
        /// counts as a fullscreen app, for which Windows keeps the taskbar away. Edges the area doesn't reach stay as they are.
        /// </summary>
        public static RectInt LeaveAutoHideLine(RectInt area, RectInt monitor, ScreenEdges hiding)
        {
            int left = area.xMin, top = area.yMin, right = area.xMax, bottom = area.yMax;
            if ((hiding & ScreenEdges.Left) != 0) left = Mathf.Max(left, monitor.xMin + AutoHideLine);
            if ((hiding & ScreenEdges.Top) != 0) top = Mathf.Max(top, monitor.yMin + AutoHideLine);
            if ((hiding & ScreenEdges.Right) != 0) right = Mathf.Min(right, monitor.xMax - AutoHideLine);
            if ((hiding & ScreenEdges.Bottom) != 0) bottom = Mathf.Min(bottom, monitor.yMax - AutoHideLine);
            return new RectInt(left, top, right - left, bottom - top);
        }

        /// <summary>Lift in canvas units, limited so the strip and the tallest pop-up still fit above it.</summary>
        public static float ClampLift(float canvasHeight, int liftPixels, float requiredHeight = RequiredHeight) =>
            Mathf.Clamp(liftPixels, 0f, Mathf.Max(0f, canvasHeight - requiredHeight));

        /// <summary>Opacity to show (0–1) for the settings and how long the mouse has been away.</summary>
        public static float Opacity(WidgetSettings s, bool pointerOver, float secondsSinceActivity)
        {
            float full = s.opacityPercent / 100f;
            if (!s.fadeWhenIdle || pointerOver || secondsSinceActivity < s.idleDelaySeconds) return full;
            return Mathf.Min(full, s.idleOpacityPercent / 100f);
        }

        /// <summary>Multiplier for background scenery motion.</summary>
        public static float MotionFactor(BackgroundMotion m) => m == BackgroundMotion.Full ? 1f : m == BackgroundMotion.Calm ? 0.4f : 0f;

        /// <summary>
        /// The shortest move that takes <paramref name="panel"/> off <paramref name="control"/> (up, left or right) and keeps
        /// it inside <paramref name="bounds"/>. Without room for that: as far up as it goes. Zero when it isn't in the way.
        /// </summary>
        public static Vector2 MoveOff(Rect panel, Rect control, Rect bounds, float gap)
        {
            if (!panel.Overlaps(control)) return Vector2.zero;
            Vector2 best = Vector2.zero;
            float shortest = float.PositiveInfinity;
            void Try(Vector2 move)
            {
                Rect p = new Rect(panel.position + move, panel.size);
                if (p.xMin < bounds.xMin - 0.5f || p.xMax > bounds.xMax + 0.5f || p.yMin < bounds.yMin - 0.5f || p.yMax > bounds.yMax + 0.5f) return;
                float length = Mathf.Abs(move.x) + Mathf.Abs(move.y);
                if (length >= shortest) return;
                shortest = length;
                best = move;
            }
            Try(new Vector2(0f, control.yMax + gap - panel.yMin));
            Try(new Vector2(control.xMin - gap - panel.xMax, 0f));
            Try(new Vector2(control.xMax + gap - panel.xMin, 0f));
            if (float.IsInfinity(shortest)) best = new Vector2(0f, Mathf.Max(0f, bounds.yMax - panel.yMax));
            return best;
        }

        /// <summary>
        /// The train strip while the console stands <paramref name="shift"/> to the right of its usual place: its right edge
        /// (from the widget's right edge, so 0 or less) and how much of its right side the console covers. It grows with the
        /// free room but never past the widget's edge.
        /// </summary>
        public static (float right, float covered) StripBesideConsole(float restRight, float restCovered, float shift)
        {
            float wanted = restRight + Mathf.Max(0f, shift);
            float right = Mathf.Min(wanted, Mathf.Max(0f, restRight));
            return (right, Mathf.Max(0f, restCovered - (wanted - right)));
        }

        /// <summary>
        /// How far to slide a station's name sideways so it stays inside the map view (<paramref name="min"/> to
        /// <paramref name="max"/>). <paramref name="x"/> is the pin, <paramref name="half"/> half the name's width.
        /// The name never leaves its pin: when the pin itself is out of view, it goes with it.
        /// </summary>
        public static float NameShift(float x, float half, float min, float max)
        {
            if (x - half < min) return Mathf.Min(min - (x - half), half);
            if (x + half > max) return -Mathf.Min(x + half - max, half);
            return 0f;
        }

        /// <summary>Distance (canvas units) at which a dragged panel jumps to an edge.</summary>
        public const float PanelSnapDistance = 12f;

        /// <summary>
        /// How far to move a pop-up panel (<paramref name="panel"/>) so it snaps to nearby edges (screen, the top of the
        /// dock at <paramref name="dockTop"/>, other open panels) and then stays fully inside <paramref name="bounds"/>.
        /// All rects in the same space. A panel bigger than the bounds keeps its top-left corner visible.
        /// </summary>
        public static Vector2 PanelSnapAndClamp(Rect panel, Rect bounds, IList<Rect> others, float dockTop, bool snap,
            float snapDistance = PanelSnapDistance)
        {
            Vector2 move = Vector2.zero;
            if (snap)
            {
                float bestX = snapDistance + 1f, bestY = snapDistance + 1f;
                void TryX(float from, float to) { float d = to - from; if (Mathf.Abs(d) < Mathf.Abs(bestX) && Mathf.Abs(d) <= snapDistance) bestX = d; }
                void TryY(float from, float to) { float d = to - from; if (Mathf.Abs(d) < Mathf.Abs(bestY) && Mathf.Abs(d) <= snapDistance) bestY = d; }

                TryX(panel.xMin, bounds.xMin);
                TryX(panel.xMax, bounds.xMax);
                TryY(panel.yMax, bounds.yMax);
                TryY(panel.yMin, bounds.yMin);
                if (dockTop > bounds.yMin) TryY(panel.yMin, dockTop);
                if (others != null)
                {
                    foreach (Rect o in others)
                    {
                        bool overlapY = panel.yMin < o.yMax + snapDistance && panel.yMax > o.yMin - snapDistance;
                        bool overlapX = panel.xMin < o.xMax + snapDistance && panel.xMax > o.xMin - snapDistance;
                        if (overlapY)
                        {
                            TryX(panel.xMin, o.xMax); // side by side
                            TryX(panel.xMax, o.xMin);
                            TryX(panel.xMin, o.xMin); // lined up
                            TryX(panel.xMax, o.xMax);
                        }
                        if (overlapX)
                        {
                            TryY(panel.yMin, o.yMax); // stacked
                            TryY(panel.yMax, o.yMin);
                            TryY(panel.yMin, o.yMin);
                            TryY(panel.yMax, o.yMax);
                        }
                    }
                }
                if (Mathf.Abs(bestX) <= snapDistance) move.x = bestX;
                if (Mathf.Abs(bestY) <= snapDistance) move.y = bestY;
            }

            Rect p = new Rect(panel.position + move, panel.size);
            if (p.xMax > bounds.xMax) move.x += bounds.xMax - p.xMax;
            p = new Rect(panel.position + move, panel.size);
            if (p.xMin < bounds.xMin) move.x += bounds.xMin - p.xMin;
            p = new Rect(panel.position + move, panel.size);
            if (p.yMin < bounds.yMin) move.y += bounds.yMin - p.yMin;
            p = new Rect(panel.position + move, panel.size);
            if (p.yMax > bounds.yMax) move.y += bounds.yMax - p.yMax;
            return new Vector2(Mathf.Round(move.x), Mathf.Round(move.y));
        }
    }
}
