using System;
using TMPro;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>One answer in the decision window: its name, what it does, how long, and the button. Restyle it in PF_Panel_Occurrence.</summary>
    public sealed class OccurrenceChoiceCard : MonoBehaviour
    {
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text effects;
        [SerializeField] private TMP_Text duration;
        [SerializeField] private UiButton button;
        [Tooltip("Lines that help the player.")]
        [SerializeField] private Color goodColor = new Color32(0x1F, 0x5C, 0x2E, 0xFF);
        [Tooltip("Lines that hurt.")]
        [SerializeField] private Color badColor = new Color32(0x96, 0x1F, 0x1F, 0xFF);

        public Color GoodColor => goodColor;
        public Color BadColor => badColor;
        public UiButton Button => button;

        public void Configure(TMP_Text titleText, TMP_Text effectText, TMP_Text durationText, UiButton pick)
        {
            title = titleText; effects = effectText; duration = durationText; button = pick;
        }

        public void Show(string name, string what, string howLong, string buttonText, bool canPick, Action pick)
        {
            Set(title, name);
            Set(effects, what);
            Set(duration, howLong);
            if (button != null) button.Set(buttonText, pick, canPick, UiButtonStyle.Main);
        }

        private static void Set(TMP_Text t, string text)
        {
            if (t != null && t.text != text) t.text = text;
        }
    }
}
