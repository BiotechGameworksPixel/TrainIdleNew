using System;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>One answer in the decision window: a button. What the answer does is the button's tooltip. Restyle it in PF_Panel_Occurrence.</summary>
    public sealed class OccurrenceChoiceCard : MonoBehaviour
    {
        [SerializeField] private UiButton button;
        [SerializeField] private UiTooltipTarget tip;
        [Header("Colours in the tooltip")]
        [SerializeField] private Color good = Color.green;
        [SerializeField] private Color bad = Color.red;

        public UiButton Button => button;
        public UiTooltipTarget Tip => tip;
        public Color Good => good;
        public Color Bad => bad;

        public void Configure(UiButton pick, UiTooltipTarget what, Color goodText, Color badText)
        {
            button = pick; tip = what; good = goodText; bad = badText;
        }

        public void Show(string name, string what, bool canPick, Action pick)
        {
            if (tip != null) tip.Text = what;
            if (button != null) button.Set(name, pick, canPick, UiButtonStyle.Main);
        }
    }
}
