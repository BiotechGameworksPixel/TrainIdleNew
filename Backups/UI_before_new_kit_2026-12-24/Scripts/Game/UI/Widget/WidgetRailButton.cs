using UnityEngine;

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
    /// A square rail button (left rail or train rail) that opens one panel. Shows the active sprite while
    /// its panel is open and an optional badge (claimable contracts, alerts). A button with
    /// <see cref="WidgetPanelId.None"/> is an empty slot for later features;
    /// <see cref="WidgetRailAction.NextTrain"/> switches the selected train instead.
    /// </summary>
    public sealed class WidgetRailButton : MonoBehaviour
    {
        [SerializeField] private WidgetPanelId panel = WidgetPanelId.None;
        [SerializeField] private WidgetRailAction action = WidgetRailAction.OpenPanel;
        [SerializeField] private UnityEngine.UI.Button button;
        [SerializeField] private UnityEngine.UI.Image background;
        [SerializeField] private Sprite normalSprite;
        [SerializeField] private Sprite activeSprite;
        [SerializeField] private GameObject badgeRoot;
        [SerializeField] private UnityEngine.UI.Text badgeText;
        [Tooltip("Optional small button on this rail button that cycles to the next train line (Fleet button).")]
        [SerializeField] private UnityEngine.UI.Button cycleButton;

        public WidgetPanelId Panel => panel;
        public WidgetRailAction Action => action;
        public void SetAction(WidgetRailAction railAction) => action = railAction;
        public void SetPanel(WidgetPanelId panelId) => panel = panelId;
        public UnityEngine.UI.Button Button => button;
        public UnityEngine.UI.Button CycleButton => cycleButton;
        public void SetCycleButton(UnityEngine.UI.Button cycle) => cycleButton = cycle;

        public void ShowCycleButton(bool show)
        {
            if (cycleButton != null && cycleButton.gameObject.activeSelf != show) cycleButton.gameObject.SetActive(show);
        }

        public void Configure(WidgetPanelId panelId, UnityEngine.UI.Button btn, UnityEngine.UI.Image bg,
            Sprite normal, Sprite active, GameObject badge, UnityEngine.UI.Text badgeLabel)
        {
            panel = panelId; button = btn; background = bg; normalSprite = normal; activeSprite = active;
            badgeRoot = badge; badgeText = badgeLabel;
        }

        public void SetActive(bool active)
        {
            if (background == null) return;
            Sprite s = active && activeSprite != null ? activeSprite : normalSprite;
            if (s != null && background.sprite != s) background.sprite = s;
        }

        /// <summary>Empty or null hides the badge.</summary>
        public void SetBadge(string text)
        {
            if (badgeRoot == null) return;
            bool show = !string.IsNullOrEmpty(text);
            if (badgeRoot.activeSelf != show) badgeRoot.SetActive(show);
            if (show && badgeText != null) badgeText.text = text;
        }
    }
}
