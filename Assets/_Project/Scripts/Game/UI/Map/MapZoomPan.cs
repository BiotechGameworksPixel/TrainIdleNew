using UnityEngine;
using UnityEngine.EventSystems;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Zoom (mouse wheel at the cursor, buttons) and pan (drag with the left or middle mouse) for a map
    /// <see cref="Content"/> shown inside this masked viewport. Zoom 1 = the whole map fits the viewport.
    /// Pins and buttons on the map still get clicks: a press only turns into a pan once the mouse moves.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class MapZoomPan : MonoBehaviour, IScrollHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private RectTransform content;
        [Tooltip("Closest zoom, as a multiple of the zoom that fits the whole map.")]
        [SerializeField, Min(1f)] private float maxZoom = 6f;
        [Tooltip("Furthest zoom, as a multiple of the fit zoom (below 1 shows some border around the map).")]
        [SerializeField, Range(0.5f, 1f)] private float minZoom = 0.9f;
        [Tooltip("Zoom change per mouse-wheel notch.")]
        [SerializeField, Min(1.01f)] private float wheelStep = 1.2f;
        [Tooltip("Zoom change per +/- button press.")]
        [SerializeField, Min(1.01f)] private float buttonStep = 1.5f;
        [Tooltip("How quickly the view eases to the new zoom (higher = snappier).")]
        [SerializeField, Min(1f)] private float smoothing = 14f;
        [Tooltip("Map pixels you can pan past the map's edge.")]
        [SerializeField, Min(0f)] private float edgeMargin = 40f;

        private float zoom = 1f, targetZoom = 1f;   // relative to fit
        private Vector2 pan, targetPan;             // content position in viewport units
        private bool dragging;
        private Vector2 lastLocal;
        private bool initialised;

        public RectTransform Content { get => content; set { content = value; initialised = false; } }
        private RectTransform Viewport => (RectTransform)transform;

        /// <summary>Actual scale of the content now (fit zoom × relative zoom).</summary>
        public float Scale => FitScale * zoom;
        public float RelativeZoom => zoom;
        public bool IsDragging => dragging;

        public float FitScale
        {
            get
            {
                if (content == null) return 1f;
                Vector2 c = content.rect.size, v = Viewport.rect.size;
                if (c.x < 1f || c.y < 1f) return 1f;
                return Mathf.Max(0.01f, Mathf.Min(v.x / c.x, v.y / c.y));
            }
        }

        public void ConfigureLimits(float maxRelativeZoom, float minRelativeZoom)
        {
            maxZoom = Mathf.Max(1f, maxRelativeZoom);
            minZoom = Mathf.Clamp(minRelativeZoom, 0.5f, 1f);
        }

        /// <summary>Goes up whenever the player moves or zooms the view, and when it goes home. Not for <see cref="CenterOn"/>.</summary>
        public int Moves { get; private set; }

        /// <summary>
        /// The part of the map the view is about, in content units: its middle while the view is in the middle, and close
        /// to the edge once you have moved as far as the view goes (its own middle never gets to the lands at the edge).
        /// </summary>
        public Vector2 Focus
        {
            get
            {
                if (content == null) return Vector2.zero;
                Vector2 lim = PanLimit(), half = content.rect.size * 0.475f;
                float edge = edgeMargin * FitScale * targetZoom * 1.5f; // hardly any room to move: the whole map is in view
                return new Vector2(lim.x > edge ? -targetPan.x / lim.x * half.x : 0f, lim.y > edge ? -targetPan.y / lim.y * half.y : 0f);
            }
        }

        private float homeScale;
        private Vector2 homePoint;

        /// <summary>
        /// The view the map opens with: this scale (1 = the map at its own size) around a point of the content.
        /// 0 = the whole map. The Fit button always shows the whole map.
        /// </summary>
        public void SetHome(float scale, Vector2 contentLocal)
        {
            homeScale = scale;
            homePoint = contentLocal;
        }

        private void GoHome()
        {
            Fit(true);
            Moves++;
            if (homeScale <= 0f || content == null) return;
            CenterOn(homePoint, homeScale / FitScale);
            zoom = targetZoom;
            pan = targetPan;
            Apply();
        }

        /// <summary>Whole map in view.</summary>
        public void Fit(bool instant = false)
        {
            targetZoom = 1f;
            targetPan = Vector2.zero;
            if (instant) { zoom = targetZoom; pan = targetPan; Apply(); }
            else Moves++;
        }

        public void ZoomIn() => ZoomAround(Vector2.zero, buttonStep);
        public void ZoomOut() => ZoomAround(Vector2.zero, 1f / buttonStep);

        /// <summary>Centres the view on a point of the content (content-local units) without changing the zoom.</summary>
        public void CenterOn(Vector2 contentLocal, float relativeZoom = -1f)
        {
            if (relativeZoom > 0f) targetZoom = Mathf.Clamp(relativeZoom, minZoom, maxZoom);
            targetPan = -contentLocal * FitScale * targetZoom;
            ClampTarget();
        }

        private void OnEnable() => initialised = false;

        private void LateUpdate()
        {
            if (content == null) return;
            if (!initialised) { initialised = true; GoHome(); }
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * smoothing);
            zoom = Mathf.Abs(zoom - targetZoom) < 1e-4f ? targetZoom : Mathf.Lerp(zoom, targetZoom, k);
            pan = (pan - targetPan).sqrMagnitude < 0.01f ? targetPan : Vector2.Lerp(pan, targetPan, k);
            Apply();
        }

        private void Apply()
        {
            if (content == null) return;
            content.anchorMin = content.anchorMax = new Vector2(0.5f, 0.5f);
            content.pivot = new Vector2(0.5f, 0.5f);
            float s = Scale;
            Vector3 scale = new Vector3(s, s, 1f);
            if (content.localScale != scale) content.localScale = scale;
            if (content.anchoredPosition != pan) content.anchoredPosition = pan;
        }

        /// <summary>Zooms by <paramref name="factor"/> keeping <paramref name="viewportPoint"/> (viewport-centre units) still.</summary>
        private void ZoomAround(Vector2 viewportPoint, float factor)
        {
            float from = targetZoom;
            float to = Mathf.Clamp(from * factor, minZoom, maxZoom);
            if (Mathf.Approximately(from, to)) return;
            // The content point under the cursor stays under the cursor.
            Vector2 contentPoint = (viewportPoint - targetPan) / (FitScale * from);
            targetZoom = to;
            targetPan = viewportPoint - contentPoint * FitScale * to;
            ClampTarget();
            Moves++;
            DesktopWidgetWindow.Instance?.NoteActivity();
        }

        /// <summary>How far the view can move from the middle of the map, each way.</summary>
        private Vector2 PanLimit()
        {
            Vector2 half = (content.rect.size * FitScale * targetZoom - Viewport.rect.size) * 0.5f;
            float m = edgeMargin * FitScale * targetZoom;
            return new Vector2(Mathf.Max(0f, half.x + m), Mathf.Max(0f, half.y + m));
        }

        private void ClampTarget()
        {
            if (content == null) return;
            Vector2 lim = PanLimit();
            targetPan = new Vector2(Mathf.Clamp(targetPan.x, -lim.x, lim.x), Mathf.Clamp(targetPan.y, -lim.y, lim.y));
        }

        private bool ToViewport(PointerEventData e, out Vector2 local)
        {
            bool ok = RectTransformUtility.ScreenPointToLocalPointInRectangle(Viewport, e.position, e.pressEventCamera != null ? e.pressEventCamera : e.enterEventCamera, out local);
            local -= Viewport.rect.center; // centre-based, like the content's anchored position
            return ok;
        }

        public void OnScroll(PointerEventData e)
        {
            if (content == null || Mathf.Approximately(e.scrollDelta.y, 0f)) return;
            if (!ToViewport(e, out Vector2 at)) at = Vector2.zero;
            ZoomAround(at, e.scrollDelta.y > 0f ? wheelStep : 1f / wheelStep);
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Right || !ToViewport(e, out lastLocal)) return;
            dragging = true;
            DesktopWidgetWindow w = DesktopWidgetWindow.Instance;
            if (w != null) { w.PointerCaptured = true; w.NoteActivity(); }
        }

        public void OnDrag(PointerEventData e)
        {
            if (!dragging || !ToViewport(e, out Vector2 now)) return;
            targetPan += now - lastLocal;
            pan = targetPan; // follow the hand exactly while dragging
            lastLocal = now;
            ClampTarget();
            pan = targetPan;
            Moves++;
            Apply();
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!dragging) return;
            dragging = false;
            DesktopWidgetWindow w = DesktopWidgetWindow.Instance;
            if (w != null) w.PointerCaptured = false;
        }

        private void OnDisable()
        {
            if (!dragging) return;
            dragging = false;
            DesktopWidgetWindow w = DesktopWidgetWindow.Instance;
            if (w != null) w.PointerCaptured = false;
        }
    }
}
