using UnityEngine;
using UnityEngine.EventSystems;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Gives an object a tooltip: its text comes up when the mouse stays on it for a second (<see cref="UiTooltip"/> sets
    /// the time and the look). The object needs something that catches the mouse, like an Image with Raycast Target on.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TrainIdle/Tooltip Target")]
    public sealed class UiTooltipTarget : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [Tooltip("Empty = no tooltip. List rows get their text from the code.")]
        [SerializeField, TextArea] private string text;

        public string Text { get => text; set => text = value; }

        public void OnPointerEnter(PointerEventData e)
        {
            if (UiTooltip.Current != null) UiTooltip.Current.Enter(this);
        }

        public void OnPointerExit(PointerEventData e) => Leave();
        private void OnDisable() => Leave();

        private void Leave()
        {
            if (UiTooltip.Current != null) UiTooltip.Current.Leave(this);
        }
    }
}
