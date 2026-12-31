using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Lets a ScrollRect on the same object be dragged with the middle mouse button too (by itself it only takes the left).
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(ScrollRect))]
    public sealed class UiMiddlePan : MonoBehaviour, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private ScrollRect scroll;

        private void Awake() => scroll = GetComponent<ScrollRect>();

        public void OnInitializePotentialDrag(PointerEventData e) => AsLeft(e, 0);
        public void OnBeginDrag(PointerEventData e) => AsLeft(e, 1);
        public void OnDrag(PointerEventData e) => AsLeft(e, 2);
        public void OnEndDrag(PointerEventData e) => AsLeft(e, 3);

        private void AsLeft(PointerEventData e, int step)
        {
            if (e.button != PointerEventData.InputButton.Middle) return;
            if (scroll == null) scroll = GetComponent<ScrollRect>();
            e.button = PointerEventData.InputButton.Left;
            try
            {
                switch (step)
                {
                    case 0: scroll.OnInitializePotentialDrag(e); break;
                    case 1: scroll.OnBeginDrag(e); break;
                    case 2: scroll.OnDrag(e); break;
                    default: scroll.OnEndDrag(e); break;
                }
            }
            finally { e.button = PointerEventData.InputButton.Middle; }
        }
    }
}
