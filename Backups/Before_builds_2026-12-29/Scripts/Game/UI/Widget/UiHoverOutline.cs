using UnityEngine;
using UnityEngine.EventSystems;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Shows a white ring while the mouse is over this object, for clickable things whose art has no hover version of
    /// its own (tech cards, list rows, checkboxes, the money plate). The ring is a normal child object.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiHoverOutline : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private GameObject outline;

        private bool allowed = true, over;

        public void Configure(GameObject ring) => outline = ring;

        /// <summary>Off = never show it (the row isn't clickable now).</summary>
        public void SetAllowed(bool on)
        {
            allowed = on;
            Apply();
        }

        public void OnPointerEnter(PointerEventData e)
        {
            over = true;
            Apply();
        }

        public void OnPointerExit(PointerEventData e)
        {
            over = false;
            Apply();
        }

        private void OnDisable()
        {
            over = false;
            Apply();
        }

        private void Apply()
        {
            bool show = allowed && over;
            if (outline != null && outline.activeSelf != show) outline.SetActive(show);
        }
    }
}
