using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Scrollbar with a handle that keeps its drawn size (Unity's own stretches the handle with the list's length).
    /// Click or drag anywhere on it. Hides itself and gives its room back to the list when everything fits.
    /// Normal / hover / pressed sprites are set on this component like on a Button (Transition: Sprite Swap).
    /// </summary>
    public sealed class UiScrollbar : Selectable, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler
    {
        [SerializeField] private ScrollRect scroll;
        [SerializeField] private RectTransform track;
        [SerializeField] private RectTransform handle;
        [Tooltip("Track and handle: hidden when there's nothing to scroll.")]
        [SerializeField] private GameObject visuals;
        [SerializeField] private bool horizontal;
        [Tooltip("Room the list gives up for the bar while it shows (UI units).")]
        [SerializeField] private float gutter = 36f;
        [Tooltip("UI units per art pixel: the handle moves in whole art pixels.")]
        [SerializeField] private float artPixel = 2f;

        private float grab;
        private bool shown = true;

        public void Configure(ScrollRect rect, RectTransform trackRect, RectTransform handleRect, GameObject parts, bool isHorizontal, float room, float unitsPerArtPixel)
        {
            scroll = rect; track = trackRect; handle = handleRect; visuals = parts; horizontal = isHorizontal; gutter = room;
            artPixel = unitsPerArtPixel;
        }

        private void LateUpdate() => Refresh();

        /// <summary>Shows or hides the bar for what is in the list now, and puts the handle in its place.</summary>
        public void Refresh()
        {
            if (!Application.isPlaying || scroll == null || scroll.content == null || track == null || handle == null) return;
            RectTransform view = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            float have = horizontal ? view.rect.width : view.rect.height;
            float need = horizontal ? scroll.content.rect.width : scroll.content.rect.height;
            // Showing the bar narrows the list and can make it longer: only hide it once there's clear room.
            bool show = need > have + (shown ? 0.5f : 2f);
            if (show != shown || (visuals != null && visuals.activeSelf != show)) SetShown(show, view);
            if (!show) return;

            float n = horizontal ? scroll.horizontalNormalizedPosition : 1f - scroll.verticalNormalizedPosition;
            float at = Mathf.Round(Mathf.Clamp01(n) * Room / artPixel) * artPixel; // whole art pixels
            handle.anchoredPosition = horizontal ? new Vector2(at, handle.anchoredPosition.y) : new Vector2(handle.anchoredPosition.x, -at);
        }

        private float Room => Mathf.Max(0f, horizontal ? track.rect.width - handle.rect.width : track.rect.height - handle.rect.height);

        private void SetShown(bool show, RectTransform view)
        {
            shown = show;
            if (visuals != null && visuals.activeSelf != show) visuals.SetActive(show);
            if (view == null || view == scroll.transform) return;
            Vector2 min = view.offsetMin, max = view.offsetMax;
            if (horizontal) min.y = show ? gutter : 0f; else max.x = show ? -gutter : 0f;
            view.offsetMin = min;
            view.offsetMax = max;
        }

        public override void OnPointerDown(PointerEventData e)
        {
            base.OnPointerDown(e);
            if (e.button != PointerEventData.InputButton.Left || !Local(e, out float at)) return;
            float size = horizontal ? handle.rect.width : handle.rect.height;
            float start = horizontal ? handle.anchoredPosition.x : -handle.anchoredPosition.y;
            grab = at >= start && at <= start + size ? at - start : size * 0.5f; // on the handle: keep hold of that spot
            MoveTo(at);
        }

        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;

        public void OnBeginDrag(PointerEventData e) { }

        public void OnDrag(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left && Local(e, out float at)) MoveTo(at);
        }

        private void MoveTo(float at)
        {
            float room = Room;
            if (room < 1f || scroll == null) return;
            float n = Mathf.Clamp01((at - grab) / room);
            scroll.velocity = Vector2.zero;
            if (horizontal) scroll.horizontalNormalizedPosition = n; else scroll.verticalNormalizedPosition = 1f - n;
        }

        /// <summary>Mouse position along the track, from its start.</summary>
        private bool Local(PointerEventData e, out float at)
        {
            at = 0f;
            if (track == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(track, e.position, e.pressEventCamera, out Vector2 p)) return false;
            at = horizontal ? p.x - track.rect.xMin : track.rect.yMax - p.y;
            return true;
        }
    }
}
