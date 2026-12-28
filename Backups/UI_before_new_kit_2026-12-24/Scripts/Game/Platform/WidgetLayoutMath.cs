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
        /// <summary>Design height the HUD needs: strip (230) + gap + the tallest pop-up (Research, 660) + margin.</summary>
        public const float RequiredHeight = 920f;
        /// <summary>Design width the HUD needs: left rail + the widest pop-up (Research, 1300) + margins.</summary>
        public const float RequiredWidth = 1400f;
        /// <summary>Narrowest the frame may get: rails, control panel, map device and some strip.</summary>
        public const float MinFrameWidth = 1100f;
        public const float MinScale = 0.35f;

        /// <summary>Windows display scaling as a factor (96 dpi = 1×).</summary>
        public static float DpiScale(float dpi) => dpi > 1f ? dpi / 96f : 1f;

        /// <summary>
        /// Canvas scale factor for a window of <paramref name="width"/> × <paramref name="height"/> screen pixels.
        /// UI size multiplies the basis (Windows scaling or screen height); the result is capped so the HUD
        /// and its biggest pop-up fit (<paramref name="limited"/> tells when the cap kicked in), and optionally
        /// snapped for crisp pixel art (whole and half steps from 1×, quarter steps below).
        /// </summary>
        public static float ResolveScale(float width, float height, float dpi, WidgetSettings s, out bool limited)
        {
            float basis = s.scaleBasis == WidgetScaleBasis.ScreenHeight ? height / 1080f : DpiScale(dpi);
            float wanted = basis * Mathf.Max(0.1f, s.uiSizePercent / 100f);
            float fit = FitLimit(width, height, s.widthPercent / 100f);
            limited = wanted > fit + 1e-4f;
            float scale = Mathf.Min(wanted, fit);
            if (s.crispPixels) scale = SnapCrisp(scale);
            return Mathf.Max(Mathf.Min(MinScale, fit), scale);
        }

        /// <summary>
        /// Largest scale at which the strip plus the tallest / widest pop-up fit on the screen. Pop-ups that stick
        /// out of a narrow frame are pushed back inside the screen by the layout controller, so the frame width
        /// doesn't limit the scale.
        /// </summary>
        public static float FitLimit(float width, float height, float widthFraction)
        {
            float w = Mathf.Max(1f, width);
            float h = Mathf.Max(1f, height);
            return Mathf.Min(h / RequiredHeight, w / RequiredWidth);
        }

        /// <summary>1.37 → 1.0, 1.6 → 1.5, 2.2 → 2.0; below 1 in quarter steps (0.81 → 0.75).</summary>
        public static float SnapCrisp(float scale)
        {
            if (scale >= 1f) return Mathf.Floor(scale * 2f + 1e-4f) / 2f;
            return Mathf.Max(0.25f, Mathf.Floor(scale * 4f + 1e-4f) / 4f);
        }

        /// <summary>
        /// Horizontal span of the widget frame inside a canvas <paramref name="canvasWidth"/> units wide:
        /// returns the left edge and the width. Never narrower than <see cref="MinFrameWidth"/> (or the canvas).
        /// </summary>
        public static (float x, float width) FrameSpan(float canvasWidth, int widthPercent, WidgetAlignment alignment)
        {
            float full = Mathf.Max(1f, canvasWidth);
            float w = Mathf.Clamp(full * Mathf.Clamp(widthPercent, 1, 100) / 100f, Mathf.Min(MinFrameWidth, full), full);
            w = Mathf.Round(w);
            float x = alignment == WidgetAlignment.Left ? 0f
                : alignment == WidgetAlignment.Right ? full - w
                : Mathf.Round((full - w) * 0.5f);
            return (x, w);
        }

        /// <summary>Lift in canvas units, limited so the strip and the tallest pop-up still fit above it.</summary>
        public static float ClampLift(float canvasHeight, int liftPixels) =>
            Mathf.Clamp(liftPixels, 0f, Mathf.Max(0f, canvasHeight - RequiredHeight));

        /// <summary>Opacity to show (0–1) for the settings and how long the mouse has been away.</summary>
        public static float Opacity(WidgetSettings s, bool pointerOver, float secondsSinceActivity)
        {
            float full = s.opacityPercent / 100f;
            if (!s.fadeWhenIdle || pointerOver || secondsSinceActivity < s.idleDelaySeconds) return full;
            return Mathf.Min(full, s.idleOpacityPercent / 100f);
        }

        /// <summary>Multiplier for background scenery motion.</summary>
        public static float MotionFactor(BackgroundMotion m) => m == BackgroundMotion.Full ? 1f : m == BackgroundMotion.Calm ? 0.4f : 0f;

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
