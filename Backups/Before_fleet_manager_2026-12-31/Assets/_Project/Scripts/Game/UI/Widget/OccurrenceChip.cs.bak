using TMPro;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>One running effect in the strip: picture, time left, a bar that runs out, and the details in its tooltip.</summary>
    public sealed class OccurrenceChip : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text time;
        [SerializeField] private UiBar bar;
        [SerializeField] private UiTooltipTarget tooltip;

        public void Configure(Image picture, TMP_Text timeLeft, UiBar left, UiTooltipTarget tip)
        {
            icon = picture; time = timeLeft; bar = left; tooltip = tip;
        }

        public void Show(ActiveOccurrence a)
        {
            if (icon != null && a.Definition.Icon != null && icon.sprite != a.Definition.Icon) icon.sprite = a.Definition.Icon;
            string left = OccurrenceText.Left(a.SecondsLeft);
            if (time != null && time.text != left) time.text = left;
            if (bar != null) bar.SetValue(a.TotalSeconds > 0d ? (float)(a.SecondsLeft / a.TotalSeconds) : 0f);
            if (tooltip != null) tooltip.Text = $"{a.Definition.DisplayName}: {a.Choice.label}\n{OccurrenceText.Lasting(a.Choice)}\n{left} left";
        }
    }
}
