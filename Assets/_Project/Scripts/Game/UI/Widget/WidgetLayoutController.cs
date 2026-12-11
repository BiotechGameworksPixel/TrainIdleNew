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
    /// the biggest pop-up fit, optionally snapped to crisp pixel-art steps (<see cref="WidgetLayoutMath"/>).</item>
    /// <item>A "WidgetFrame" holding the strip, map and HUD: width %, left / center / right alignment, lift above the taskbar.</item>
    /// <item>Opacity and fade-when-idle (via a CanvasGroup); hidden in the Editor when minimized.</item>
    /// <item>Pop-up panels that would stick out of the screen (narrow or off-center frame) are pushed back inside.</item>
    /// </list>
    /// Everything follows <see cref="WidgetSettingsStore"/> live.
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    public sealed class WidgetLayoutController : MonoBehaviour
    {
        public static WidgetLayoutController Current { get; private set; }

        [SerializeField] private RectTransform frame;
        [SerializeField] private CanvasGroup frameGroup;
        [Tooltip("Seconds to fade between opacities.")]
        [SerializeField] private float fadeSeconds = 0.35f;

        private Canvas canvas;
        private CanvasScaler scaler;
        private RectTransform canvasRect;
        private int lastScreenW, lastScreenH;
        private float lastDpi;
        private int settingsVersion;
        private int appliedVersion = -1;
        private readonly Dictionary<RectTransform, Vector2> panelBase = new Dictionary<RectTransform, Vector2>();
        private readonly List<WidgetPanel> panels = new List<WidgetPanel>();
        private readonly Vector3[] corners = new Vector3[4];

        /// <summary>Canvas scale factor in use (1 = design pixels).</summary>
        public float Scale { get; private set; } = 1f;
        /// <summary>True when the wanted UI size was reduced so everything fits.</summary>
        public bool ScaleLimited { get; private set; }
        public Vector2 CanvasSize => canvasRect != null ? canvasRect.rect.size : Vector2.zero;
        public RectTransform Frame => frame;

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

        /// <summary>Puts the strip, map and HUD under one frame we can size and fade (the stand-in desktop stays outside).</summary>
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
            panels.Clear();
            panels.AddRange(frame.GetComponentsInChildren<WidgetPanel>(true));
        }

        private void LateUpdate()
        {
            WidgetSettings s = WidgetSettingsStore.Current;
            DesktopWidgetWindow window = DesktopWidgetWindow.Instance;
            float dpi = window != null ? window.Dpi : (Screen.dpi > 1f ? Screen.dpi : 96f);

            if (Screen.width != lastScreenW || Screen.height != lastScreenH || !Mathf.Approximately(dpi, lastDpi) || appliedVersion != settingsVersion)
            {
                lastScreenW = Screen.width;
                lastScreenH = Screen.height;
                lastDpi = dpi;
                appliedVersion = settingsVersion;
                ApplyScale(s, dpi);
            }
            ApplyFrame(s);
            ApplyOpacity(s, window);
            KeepPanelsOnScreen();
        }

        private void ApplyScale(WidgetSettings s, float dpi)
        {
            Scale = WidgetLayoutMath.ResolveScale(Screen.width, Screen.height, dpi, s, out bool limited);
            ScaleLimited = limited;
            if (scaler != null && !Mathf.Approximately(scaler.scaleFactor, Scale)) scaler.scaleFactor = Scale;
        }

        private void ApplyFrame(WidgetSettings s)
        {
            if (frame == null || canvasRect == null) return;
            Vector2 size = canvasRect.rect.size;
            (float x, float w) = WidgetLayoutMath.FrameSpan(size.x, s.widthPercent, s.alignment);
            float lift = WidgetLayoutMath.ClampLift(size.y, s.liftPixels);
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

        /// <summary>Open pop-ups are nudged back inside the canvas if a narrow / shifted frame pushes them out.</summary>
        private void KeepPanelsOnScreen()
        {
            if (canvasRect == null) return;
            Rect bounds = canvasRect.rect;
            foreach (WidgetPanel p in panels)
            {
                if (p == null || !p.gameObject.activeSelf) continue;
                RectTransform rt = p.Rect;
                if (!panelBase.TryGetValue(rt, out Vector2 basePos))
                {
                    basePos = rt.anchoredPosition;
                    panelBase[rt] = basePos;
                }
                if (rt.anchoredPosition != basePos) rt.anchoredPosition = basePos;
                rt.GetWorldCorners(corners);
                Vector2 lo = canvasRect.InverseTransformPoint(corners[0]);
                Vector2 hi = canvasRect.InverseTransformPoint(corners[2]);
                Vector2 shift = Vector2.zero;
                if (hi.x > bounds.xMax) shift.x = bounds.xMax - hi.x;
                if (lo.x + shift.x < bounds.xMin) shift.x = bounds.xMin - lo.x;
                if (hi.y > bounds.yMax) shift.y = bounds.yMax - hi.y;
                if (shift != Vector2.zero)
                {
                    // The panel's parent may be scaled differently from the canvas; convert the shift into its space.
                    Vector3 worldShift = canvasRect.TransformVector(shift);
                    Vector3 localShift = rt.parent != null ? rt.parent.InverseTransformVector(worldShift) : worldShift;
                    rt.anchoredPosition = basePos + new Vector2(Mathf.Round(localShift.x), Mathf.Round(localShift.y));
                }
            }
        }

        /// <summary>Human-readable scale for Settings ("1.5× (150%)").</summary>
        public string DescribeScale() =>
            $"{Scale:0.##}× of the design size{(ScaleLimited ? " (reduced to fit the screen)" : "")}";
    }
}
