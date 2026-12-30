using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Corner mode: the widget is only the console's map, in a corner of the screen, with the wear slider on a hood over it.
    /// This is the button beside the money plate that switches it on and off, and the hood that only shows while it is on.
    /// The rest of the widget is put away by <see cref="WidgetHudController"/>. Lives on PF_MiniMapDevice; the choice is kept
    /// in settings.json (cornerMode).
    /// </summary>
    public sealed class CornerModeView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image sign;
        [Tooltip("On the button while the whole widget is there: press for only the map.")]
        [SerializeField] private Sprite toCorner;
        [Tooltip("On the button while only the map is there: press for the whole widget.")]
        [SerializeField] private Sprite toFull;
        [SerializeField] private UiTooltipTarget tooltip;
        [Tooltip("The plate over the map with the wear slider. Only there in corner mode.")]
        [SerializeField] private RectTransform hood;

        /// <summary>Takes the mouse too while it shows: it stands out over the map device.</summary>
        public RectTransform Hood => hood;
        public float Width => ((RectTransform)transform).rect.width;
        /// <summary>From the bottom of the map device to the top of the hood (UI units).</summary>
        public float Height => hood != null ? hood.anchoredPosition.y + hood.rect.height : ((RectTransform)transform).rect.height;

        public void Configure(Button toggle, Image face, Sprite corner, Sprite full, UiTooltipTarget tip, RectTransform wearHood)
        {
            button = toggle; sign = face; toCorner = corner; toFull = full; tooltip = tip; hood = wearHood;
        }

        private void Start()
        {
            if (button != null) button.onClick.AddListener(() =>
            {
                DesktopWidgetWindow.Instance?.NoteActivity();
                WidgetSettingsStore.Edit(s => s.cornerMode = !s.cornerMode);
            });
        }

        public void Show(bool corner)
        {
            if (hood != null && hood.gameObject.activeSelf != corner) hood.gameObject.SetActive(corner);
            Sprite now = corner ? toFull : toCorner;
            if (sign != null && now != null) sign.sprite = now;
            if (tooltip == null) return;
            Hotkey key = WidgetSettingsStore.Current.hotkeyCorner;
            string keys = WidgetSettingsStore.Current.globalHotkeys && key.IsSet ? $" ({key.ToString().Replace(" + ", "+")})" : "";
            tooltip.Text = corner ? $"Back to the whole game{keys}." : $"Only the map, in the corner{keys}. Your trains keep working.";
        }
    }
}
