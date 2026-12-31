using System.Collections.Generic;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Sizes and places the whole widget on screen (lives on WidgetCanvas):
    /// <list type="bullet">
    /// <item>UI scale: Windows display scaling (or screen height) × the player's UI size, capped so the strip and
    /// the biggest pop-up fit; only sharp sizes when the player wants that (<see cref="WidgetLayoutMath"/>).</item>
    /// <item>A "WidgetFrame" holding the strip, map and HUD: width %, left / center / right alignment, lift above the taskbar.</item>
    /// <item>Opacity and fade-when-idle (via a CanvasGroup); hidden in the Editor when minimized.</item>
    /// <item>Pop-up panels are kept on screen by <see cref="WidgetHudController"/> (they are movable windows).</item>
    /// </list>
    /// Everything follows <see cref="WidgetSettingsStore"/> live. Scale and frame also apply in Edit mode, so the
    /// Scene / Game view shows the widget at the size the game will use.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Canvas))]
    public sealed class WidgetLayoutController : MonoBehaviour
    {
        public static WidgetLayoutController Current { get; private set; }

        [SerializeField] private RectTransform frame;
        [SerializeField] private CanvasGroup frameGroup;
        [Tooltip("Seconds to fade between opacities.")]
        [SerializeField] private float fadeSeconds = 0.35f;

        [Header("Written by the HUD builder")]
        [Tooltip("Canvas units per art pixel of the UI kit (UiTheme ▸ Pixels Per Unit Multiplier). UI size 100% shows an art pixel as 2 screen pixels (times the Windows scaling).")]
        [SerializeField] private float artPixel = 2f;
        [Tooltip("Room the strip and the biggest window need. The UI gets smaller on screens that don't have it.")]
        [SerializeField] private Vector2 requiredSize = new Vector2(WidgetLayoutMath.RequiredWidth, WidgetLayoutMath.RequiredHeight);
        [Tooltip("Narrowest the widget gets: rails, console and a piece of the strip.")]
        [SerializeField] private float minFrameWidth = WidgetLayoutMath.MinFrameWidth;

        private Canvas canvas;
        private CanvasScaler scaler;
        private RectTransform canvasRect;
        private int lastScreenW, lastScreenH;
        private float lastDpi;
        private int settingsVersion;
        private int appliedVersion = -1;

        /// <summary>Canvas scale factor in use (1 = design pixels).</summary>
        public float Scale { get; private set; } = 1f;
        /// <summary>True when the wanted UI size was reduced so everything fits.</summary>
        public bool ScaleLimited { get; private set; }
        public Vector2 CanvasSize => canvasRect != null ? canvasRect.rect.size : Vector2.zero;
        public RectTransform Frame => frame;
        public float ArtPixel => artPixel;
        /// <summary>Corner mode: the frame is only this wide, in a corner (the HUD sets it). 0 = the whole widget.</summary>
        public float CornerWidth { get; set; }

        /// <summary>Pixel size of the kit and the room the HUD needs (HUD builder).</summary>
        public void Configure(float unitsPerArtPixel, Vector2 required, float narrowestFrame)
        {
            artPixel = unitsPerArtPixel;
            requiredSize = required;
            minFrameWidth = narrowestFrame;
            appliedVersion = -1;
        }

        private void Awake()
        {
            Current = this;
            canvas = GetComponent<Canvas>();
            canvasRect = (RectTransform)transform;
            scaler = GetComponent<CanvasScaler>();
            if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            EnsureFrame();
            WidgetSettingsStore.Changed += OnSettingsChanged;
        }

        private void OnDestroy()
        {
            WidgetSettingsStore.Changed -= OnSettingsChanged;
            if (Current == this) Current = null;
        }

        private void OnSettingsChanged(WidgetSettings _) => settingsVersion++;

        /// <summary>
        /// Puts the strip, map and HUD under one frame we can size and fade (the stand-in desktop stays outside).
        /// The frame lives in the scene (TrainIdle ▸ Scene ▸ Sync Scene With Game); this only builds it for old scenes.
        /// </summary>
        private void EnsureFrame()
        {
            if (frame == null)
            {
                GameObject go = new GameObject("WidgetFrame", typeof(RectTransform));
                frame = (RectTransform)go.transform;
                frame.SetParent(transform, false);
                frame.anchorMin = Vector2.zero;
                frame.anchorMax = Vector2.one;
                frame.pivot = new Vector2(0.5f, 0f);
                frame.offsetMin = Vector2.zero;
                frame.offsetMax = Vector2.zero;

                List<Transform> move = new List<Transform>();
                for (int i = 0; i < transform.childCount; i++)
                {
                    Transform c = transform.GetChild(i);
                    if (c == frame || c.name == "SimulatedDesktopBackdrop") continue;
                    move.Add(c);
                }
                int backdropIndex = transform.Find("SimulatedDesktopBackdrop") != null ? transform.Find("SimulatedDesktopBackdrop").GetSiblingIndex() : -1;
                foreach (Transform c in move) c.SetParent(frame, false);
                frame.SetSiblingIndex(backdropIndex + 1);
            }
            if (frameGroup == null) frameGroup = frame.GetComponent<CanvasGroup>();
            if (frameGroup == null) frameGroup = frame.gameObject.AddComponent<CanvasGroup>();
        }

        private void LateUpdate()
        {
            WidgetSettings s = WidgetSettingsStore.Current;
            DesktopWidgetWindow window = DesktopWidgetWindow.Instance;
            float dpi = window != null ? window.Dpi : (Screen.dpi > 1f ? Screen.dpi : 96f);
#if UNITY_EDITOR
            // Edit mode: Screen.dpi is the editor's 96; Windows display scaling is what the game will see.
            if (!Application.isPlaying) dpi = 96f * UnityEditor.EditorGUIUtility.pixelsPerPoint;
#endif
            Vector2Int screen = ScreenSize();
            if (screen.x <= 0 || screen.y <= 0) return;

            if (screen.x != lastScreenW || screen.y != lastScreenH || !Mathf.Approximately(dpi, lastDpi) || appliedVersion != settingsVersion)
            {
                lastScreenW = screen.x;
                lastScreenH = screen.y;
                lastDpi = dpi;
                appliedVersion = settingsVersion;
                ApplyScale(s, dpi, screen);
            }
            ApplyFrame(s);
            if (!Application.isPlaying) return;
            ApplyOpacity(s, window);
        }

        /// <summary>The game's screen: in Edit mode the Game view (Screen.* can be the Scene view then).</summary>
        private static Vector2Int ScreenSize()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                Vector2 g = UnityEditor.Handles.GetMainGameViewSize();
                return new Vector2Int(Mathf.RoundToInt(g.x), Mathf.RoundToInt(g.y));
            }
#endif
            return new Vector2Int(Screen.width, Screen.height);
        }

        private void ApplyScale(WidgetSettings s, float dpi, Vector2Int screen)
        {
            Scale = WidgetLayoutMath.ResolveScale(screen.x, screen.y, dpi, s, out bool limited, artPixel, requiredSize.x, requiredSize.y);
            ScaleLimited = limited;
            if (scaler != null && !Mathf.Approximately(scaler.scaleFactor, Scale)) scaler.scaleFactor = Scale;
            PixelText.SetCanvasScale(Scale); // letters on whole screen pixels too
        }

        /// <summary>Puts the frame in place now instead of at the end of the frame.</summary>
        public void ApplyFrameNow() => ApplyFrame(WidgetSettingsStore.Current);

        private void ApplyFrame(WidgetSettings s)
        {
            if (frame == null || canvasRect == null) return;
            Vector2 size = canvasRect.rect.size;
            (float x, float w) = CornerWidth > 0f
                ? WidgetLayoutMath.CornerSpan(size.x, CornerWidth, s.cornerLeft)
                : WidgetLayoutMath.FrameSpan(size.x, s.widthPercent, s.alignment, minFrameWidth);
            float lift = WidgetLayoutMath.ClampLift(size.y, s.liftPixels, requiredSize.y);
            Vector2 min = new Vector2(x, lift);
            Vector2 max = new Vector2(-(size.x - x - w), 0f);
            if (frame.offsetMin != min) frame.offsetMin = min;
            if (frame.offsetMax != max) frame.offsetMax = max;
        }

        private void ApplyOpacity(WidgetSettings s, DesktopWidgetWindow window)
        {
            if (frameGroup == null) return;
            bool hidden = window != null && window.IsHidden;
            float target = hidden ? 0f : WidgetLayoutMath.Opacity(s,
                window != null && window.PointerOverWidget,
                window != null ? window.SecondsSinceActivity : 0f);
            float step = fadeSeconds > 0f ? Time.unscaledDeltaTime / fadeSeconds : 1f;
            float a = Mathf.MoveTowards(frameGroup.alpha, target, step);
            if (!Mathf.Approximately(a, frameGroup.alpha)) frameGroup.alpha = a;
            bool interactable = !hidden;
            if (frameGroup.blocksRaycasts != interactable) frameGroup.blocksRaycasts = interactable;
        }

        /// <summary>The UI size on this screen with the settings as they are now, in percent, and whether it is as big as fits.</summary>
        public (int percent, bool biggest) SizeNow()
        {
            (float scale, float full, float fit) = Sizes(WidgetSettingsStore.Current);
            int now = WidgetLayoutMath.SizePercent(scale, full);
            return (now, WidgetLayoutMath.StepSize(scale, full, fit, 1, WidgetSettingsStore.Current.crispPixels, artPixel) <= now);
        }

        /// <summary>The UI size one step bigger (1) or smaller (-1) than now.</summary>
        public int NextSize(WidgetSettings s, int dir)
        {
            (float scale, float full, float fit) = Sizes(s);
            return WidgetLayoutMath.StepSize(scale, full, fit, dir, s.crispPixels, artPixel);
        }

        private (float scale, float full, float fit) Sizes(WidgetSettings s)
        {
            Vector2Int screen = ScreenSize();
            DesktopWidgetWindow window = DesktopWidgetWindow.Instance;
            float dpi = window != null ? window.Dpi : (Screen.dpi > 1f ? Screen.dpi : 96f);
            return (WidgetLayoutMath.ResolveScale(screen.x, screen.y, dpi, s, out _, artPixel, requiredSize.x, requiredSize.y),
                WidgetLayoutMath.FullSize(screen.y, dpi, s.scaleBasis, artPixel),
                WidgetLayoutMath.FitLimit(screen.x, screen.y, s.widthPercent / 100f, requiredSize.x, requiredSize.y));
        }
    }
}
