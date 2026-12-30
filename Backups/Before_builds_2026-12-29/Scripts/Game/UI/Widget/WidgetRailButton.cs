using TMPro;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    public enum WidgetRailAction
    {
        /// <summary>Opens <see cref="WidgetRailButton.Panel"/> (None = inert free slot).</summary>
        OpenPanel,
        /// <summary>Selects the next train line; the badge shows "2/3".</summary>
        NextTrain
    }

    /// <summary>
    /// A square rail button (left rail or train rail) that opens one panel. Stays pressed in while its panel is open
    /// and can show a badge (claimable contracts, alerts). A button with <see cref="WidgetPanelId.None"/> is an empty
    /// slot for later features; <see cref="WidgetRailAction.NextTrain"/> switches the selected train instead.
    /// </summary>
    public sealed class WidgetRailButton : MonoBehaviour
    {
        [SerializeField] private WidgetPanelId panel = WidgetPanelId.None;
        [SerializeField] private WidgetRailAction action = WidgetRailAction.OpenPanel;
        [SerializeField] private Button button;
        [SerializeField] private Image background;
        [SerializeField] private UiPressNudge nudge;
        [SerializeField] private UiStates sprites;
        [SerializeField] private GameObject badgeRoot;
        [SerializeField] private TMP_Text badgeText;
        [Tooltip("The badge gets wider for text longer than one or two characters.")]
        [SerializeField] private float badgeWidth = 22f;
        [Tooltip("Optional small button on this rail button that cycles to the next train line. (The control panel has arrows for it.)")]
        [SerializeField] private Button cycleButton;

        public WidgetPanelId Panel => panel;
        public WidgetRailAction Action => action;
        public void SetAction(WidgetRailAction railAction) => action = railAction;
        public void SetPanel(WidgetPanelId panelId) => panel = panelId;
        public Button Button => button;
        public Button CycleButton => cycleButton;
        public void SetCycleButton(Button cycle) => cycleButton = cycle;

        public void ShowCycleButton(bool show)
        {
            if (cycleButton != null && cycleButton.gameObject.activeSelf != show) cycleButton.gameObject.SetActive(show);
        }

        public void Configure(WidgetPanelId panelId, Button btn, Image bg, UiPressNudge pressNudge, UiStates states, GameObject badge, TMP_Text badgeLabel, float badgeSize)
        {
            badgeWidth = badgeSize;
            panel = panelId; button = btn; background = bg; nudge = pressNudge; sprites = states;
            badgeRoot = badge; badgeText = badgeLabel;
        }

        public void SetActive(bool active) => ShowPressed(active, button, background, nudge, sprites);

        /// <summary>Holds a square button pressed in, or lets it up again.</summary>
        public static void ShowPressed(bool on, Button btn, Image bg, UiPressNudge nudge, UiStates look)
        {
            Sprite rest = on && look.pressed != null ? look.pressed : look.normal;
            if (bg != null && rest != null && bg.sprite != rest) bg.sprite = rest;
            if (btn != null)
            {
                SpriteState s = btn.spriteState;
                s.highlightedSprite = on ? look.pressed : look.hover;
                s.pressedSprite = look.pressed;
                if (!btn.spriteState.Equals(s)) btn.spriteState = s;
            }
            if (nudge != null) nudge.SetStuck(on);
        }

        /// <summary>Empty or null hides the badge.</summary>
        public void SetBadge(string text)
        {
            if (badgeRoot == null) return;
            bool show = !string.IsNullOrEmpty(text);
            if (badgeRoot.activeSelf != show) badgeRoot.SetActive(show);
            if (!show || badgeText == null || badgeText.text == text) return;
            badgeText.text = text;
            RectTransform rt = (RectTransform)badgeRoot.transform;
            rt.sizeDelta = new Vector2(text.Length > 2 ? badgeWidth * 1.4f : badgeWidth, rt.sizeDelta.y);
        }
    }
}
