using System;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// A lever on the console: goes on its track (an Image that takes the mouse), the handle is a child. Drag the handle, click
    /// anywhere on the track or use the mouse wheel. 0 = bottom, 1 = top. It moves in whole art pixels.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiLever : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler,
        IPointerEnterHandler, IPointerExitHandler, IScrollHandler
    {
        [SerializeField] private RectTransform handle;
        [Tooltip("The handle's look: resting, mouse over it, held.")]
        [SerializeField] private UiStates look;
        [Tooltip("UI units per art pixel.")]
        [SerializeField, Min(0.5f)] private float artPixel = 2f;
        [Tooltip("How far one notch of the mouse wheel moves it.")]
        [SerializeField, Range(0.01f, 0.5f)] private float wheelStep = 0.05f;

        [Tooltip("Art pixels at each end of the track's picture that the middle of the handle stays off, so that a big handle does not slide over what is above and below the track.")]
        [SerializeField, Min(0f)] private float endPixels;

        private Image face;
        private float grabOffset;
        private bool capturing;

        /// <summary>The player moves it (0..1).</summary>
        public event Action<float> Moved;
        /// <summary>The player let go.</summary>
        public event Action Released;

        public bool Held { get; private set; }
        public bool Hovered { get; private set; }
        public float Value { get; private set; }

        public void Configure(RectTransform grip, UiStates states, float unitsPerArtPixel)
        {
            handle = grip; look = states; artPixel = unitsPerArtPixel;
        }

        /// <summary>Puts the handle there without telling anybody.</summary>
        public void Show(float value)
        {
            Value = Mathf.Clamp01(value);
            if (handle == null) return;
            float y = Mathf.Round((Value - 0.5f) * Travel / artPixel) * artPixel;
            if (handle.anchoredPosition.y != y) handle.anchoredPosition = new Vector2(handle.anchoredPosition.x, y);
        }

        private RectTransform Track => (RectTransform)transform;

        /// <summary>How far the handle moves from bottom to top, in UI units.</summary>
        private float Travel => Mathf.Max(0f, Track.rect.height - 2f * endPixels * artPixel);

        private bool TryRead(PointerEventData e, out float value)
        {
            value = Value;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Track, e.position, e.pressEventCamera, out Vector2 local)) return false;
            Rect r = Track.rect;
            float travel = Travel;
            if (travel <= 0f) return false;
            value = 0.5f + (local.y - r.center.y) / travel;
            return true;
        }

        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || !TryRead(e, out float at)) return;
            Held = true;
            // Grabbed by the handle: it stays under the mouse where it was taken. Beside it: it jumps there.
            float reach = handle != null ? handle.rect.height * 0.5f / Mathf.Max(1f, Travel) : 0f;
            grabOffset = Mathf.Abs(at - Value) <= reach ? Value - at : 0f;
            DesktopWidgetWindow w = DesktopWidgetWindow.Instance;
            if (w != null && !w.PointerCaptured) { w.PointerCaptured = true; w.NoteActivity(); capturing = true; }
            ShowLook();
            Moved?.Invoke(Mathf.Clamp01(at + grabOffset));
        }

        public void OnDrag(PointerEventData e)
        {
            if (!Held || !TryRead(e, out float at)) return;
            DesktopWidgetWindow.Instance?.NoteActivity();
            Moved?.Invoke(Mathf.Clamp01(at + grabOffset));
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (!Held || e.button != PointerEventData.InputButton.Left) return;
            LetGo();
            Released?.Invoke();
        }

        public void OnScroll(PointerEventData e)
        {
            if (Held || Mathf.Approximately(e.scrollDelta.y, 0f)) return;
            Moved?.Invoke(Mathf.Clamp01(Value + Mathf.Sign(e.scrollDelta.y) * wheelStep));
        }

        public void OnPointerEnter(PointerEventData e) { Hovered = true; ShowLook(); }
        public void OnPointerExit(PointerEventData e) { Hovered = false; ShowLook(); }

        private void OnDisable()
        {
            Hovered = false;
            LetGo();
        }

        private void LetGo()
        {
            Held = false;
            if (capturing && DesktopWidgetWindow.Instance != null) DesktopWidgetWindow.Instance.PointerCaptured = false;
            capturing = false;
            ShowLook();
        }

        private void ShowLook()
        {
            if (face == null && (handle == null || !handle.TryGetComponent(out face))) return;
            Sprite s = Held && look.pressed != null ? look.pressed : Hovered && look.hover != null ? look.hover : look.normal;
            if (s != null && face.sprite != s) face.sprite = s;
        }
    }
}
