using TrainIdle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The small pop-up of a random occurrence: its name (the story is the tooltip) and two answers. It opens by itself (<see cref="OccurrenceBar"/>).
    /// Closing it decides nothing: the button in the strip brings it back.
    /// </summary>
    public sealed class OccurrencePanel : WidgetPanel
    {
        [Header("Occurrence")]
        [Tooltip("On the name of the event: tells the story.")]
        [SerializeField] private UiTooltipTarget story;
        [SerializeField] private OccurrenceChoiceCard[] cards = new OccurrenceChoiceCard[0];

        public override WidgetPanelId Id => WidgetPanelId.Occurrence;
        public override string Title => "Your decision";

        public void ConfigureOccurrence(UiTooltipTarget storyTip, OccurrenceChoiceCard[] answers)
        {
            story = storyTip; cards = answers;
        }

        protected override void Refresh(GameContext ctx, TrainState train)
        {
            OccurrenceManager manager = ctx.Occurrences;
            OccurrenceDef def = manager?.Waiting;
            if (def == null)
            {
                if (Hud != null) Hud.ClosePanel(this);
                return;
            }
            if (TitleText != null && TitleText.text != def.DisplayName) TitleText.text = def.DisplayName;
            if (story != null) story.Text = def.Description;

            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i] == null) continue;
                bool there = i < def.Choices.Count;
                if (cards[i].gameObject.activeSelf != there) cards[i].gameObject.SetActive(there);
                if (!there) continue;
                OccurrenceChoice c = def.Choices[i];
                int index = i;
                bool can = manager.CanChoose(i);
                cards[i].Show(c.label, OccurrenceText.Choice(manager, c, cards[i].GoodColor, cards[i].BadColor),
                    !can ? "Not enough money" : c.HasLasting ? $"for {OccurrenceText.Left(c.minutes * 60d)}" : "",
                    can, () => Choose(manager, def, index));
            }
            // The height follows the texts; the window is kept on screen right after this.
            LayoutRebuilder.ForceRebuildLayoutImmediate(Rect);
        }

        private void Choose(OccurrenceManager manager, OccurrenceDef shown, int index)
        {
            if (manager.Waiting != shown) return; // another one came up under the mouse
            if (!manager.TryChoose(index, out string message)) { Toast(message); RefreshNow(); return; }
            Hud?.ClosePanel(this);
            Toast(message);
        }
    }
}
