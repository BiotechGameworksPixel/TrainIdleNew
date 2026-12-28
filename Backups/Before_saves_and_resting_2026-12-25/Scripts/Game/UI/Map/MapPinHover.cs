using System;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.EventSystems;

namespace TrainIdle.Game.UI
{
    /// <summary>Tells the big map when the mouse is over a station pin (it shows the town card).</summary>
    public sealed class MapPinHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public StationDef Station;
        public Action<MapPinHover, bool> Changed;

        public RectTransform Rect => (RectTransform)transform;

        public void OnPointerEnter(PointerEventData eventData) => Changed?.Invoke(this, true);
        public void OnPointerExit(PointerEventData eventData) => Changed?.Invoke(this, false);
        private void OnDisable() => Changed?.Invoke(this, false);
    }
}
