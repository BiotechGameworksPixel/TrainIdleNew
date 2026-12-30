using System;
using TMPro;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>One answer in the decision window: the button with its name, what it does and how long. Restyle it in PF_Panel_Occurrence.</summary>
    public sealed class OccurrenceChoiceCard : MonoBehaviour
    {
        [SerializeField] private TMP_Text effects;
        [SerializeField] private TMP_Text duration;
        [SerializeField] private UiButton button;
        [Tooltip("Lines that help the player.")]
        [SerializeField] private Color goodColor = new Color32(0x12, 0x3F, 0x1C, 0xFF);
        [Tooltip("Lines that hurt.")]
        [SerializeField] private Color badColor = new Color32(0x6E, 0x0F, 0x14, 0xFF);

        public Color GoodColor => goodColor;
        public Color BadColor => badColor;
        public UiButton Button => button;

        public void Configure(TMP_Text effectText, TMP_Text durationText, UiButton pick)
        {
            effects = effectText; duration = durationText; button = pick;
        }

        public void Show(string name, string what, string howLong, bool canPick, Action pick)
        {
            Set(effects, what);
            Set(duration, howLong);
            if (duration != null && duration.gameObject.activeSelf != (howLong.Length > 0)) duration.gameObject.SetActive(howLong.Length > 0);
            if (button != null) button.Set(name, pick, canPick, UiButtonStyle.Main);
        }

        private static void Set(TMP_Text t, string text)
        {
            if (t != null && t.text != text) t.text = text;
        }
    }
}
