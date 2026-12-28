using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Moves what sits on a button (icon or label) down with its face while the button is held: the pressed art in the
    /// kit is one art pixel lower. <see cref="SetStuck"/> keeps it down, for a rail button whose panel is open or the
    /// chosen tab. Needs nothing from code: put it on any Button and point Content at the icon.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiPressNudge : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private Selectable source;
        [SerializeField] private RectTransform content;
        [Tooltip("In UI units: one art pixel of the kit down.")]
        [SerializeField] private Vector2 offset = new Vector2(0f, -2f);

        [Tooltip("Also down while the button is switched off (for buttons that show their pressed art then).")]
        [SerializeField] private bool downWhenOff;

        private bool held, stuck, off, applied;

        public void Configure(Selectable selectable, RectTransform moved, float artPixel, bool alsoWhenOff = false)
        {
            source = selectable;
            content = moved;
            offset = new Vector2(0f, -artPixel);
            downWhenOff = alsoWhenOff;
        }

        private void LateUpdate()
        {
            bool now = downWhenOff && source != null && !source.interactable;
            if (now == off) return;
            off = now;
            Apply();
        }

        public void SetStuck(bool on)
        {
            stuck = on;
            Apply();
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || (source != null && !source.IsInteractable())) return;
            held = true;
            Apply();
        }

        public void OnPointerUp(PointerEventData e)
        {
            held = false;
            Apply();
        }

        private void OnDisable()
        {
            held = false;
            Apply();
        }

        private void Apply()
        {
            bool want = held || stuck || off;
            if (want == applied || content == null) return;
            applied = want;
            content.anchoredPosition += want ? offset : -offset;
        }
    }
}
