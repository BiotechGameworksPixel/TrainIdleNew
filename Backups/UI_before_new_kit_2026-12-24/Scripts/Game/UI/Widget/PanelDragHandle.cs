using UnityEngine;
using UnityEngine.EventSystems;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Put on the header strip of a pop-up panel ("DragArea"): drag it to move the panel. Snapping, keeping it on
    /// screen and remembering the spot are done by <see cref="WidgetHudController"/>. Resize or move the DragArea
    /// object in the prefab to change which part of the panel can be grabbed (it needs a raycast-target Graphic,
    /// e.g. a transparent Image).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PanelDragHandle : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [Tooltip("The panel this handle moves. Empty = the WidgetPanel above it in the hierarchy.")]
        [SerializeField] private WidgetPanel panel;

        private WidgetPanel Panel
        {
            get
            {
                if (panel == null) panel = GetComponentInParent<WidgetPanel>(true);
                return panel;
            }
        }

        public void OnPointerDown(PointerEventData e) => Panel?.Hud?.BringToFront(Panel);

        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            Panel?.Hud?.BeginPanelDrag(Panel, e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            Panel?.Hud?.DragPanel(Panel, e);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            Panel?.Hud?.EndPanelDrag(Panel);
        }

        private void OnDisable()
        {
            // Closing a panel mid-drag must not leave the window grabbing the mouse.
            if (DesktopWidgetWindow.Instance != null) DesktopWidgetWindow.Instance.PointerCaptured = false;
        }
    }
}
