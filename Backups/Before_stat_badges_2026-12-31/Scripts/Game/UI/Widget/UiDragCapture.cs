using UnityEngine;
using UnityEngine.EventSystems;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Keeps the desktop widget grabbing the mouse while something is dragged, so a slider or list doesn't let go when
    /// the mouse leaves the panel. Goes on the same object as the Slider / ScrollRect.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiDragCapture : MonoBehaviour, IBeginDragHandler, IEndDragHandler
    {
        private bool holding;

        public void OnBeginDrag(PointerEventData e)
        {
            DesktopWidgetWindow w = DesktopWidgetWindow.Instance;
            if (w == null || w.PointerCaptured) return;
            w.PointerCaptured = true;
            w.NoteActivity();
            holding = true;
        }

        public void OnEndDrag(PointerEventData e) => Release();

        private void OnDisable() => Release();

        private void Release()
        {
            if (!holding) return;
            holding = false;
            if (DesktopWidgetWindow.Instance != null) DesktopWidgetWindow.Instance.PointerCaptured = false;
        }
    }
}
