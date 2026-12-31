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

        public UiButton Button => button;

        public void Configure(TMP_Text effectText, TMP_Text durationText, UiButton pick)
        {
            effects = effectText; duration = durationText; button = pick;
        }

        public void Show(string name, string what, string howLong, bool canPick, Action pick)
        {
            if (effects != null && effects.text != what) effects.SetStats(what);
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
