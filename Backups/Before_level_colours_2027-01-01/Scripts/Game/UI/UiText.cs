using TMPro;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>Short names for the TextMeshPro settings the widget's texts use.</summary>
    public static class UiText
    {
        public static TextAlignmentOptions Align(TextAnchor anchor)
        {
            switch (anchor)
            {
                case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
                case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
                case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
                case TextAnchor.MiddleLeft: return TextAlignmentOptions.Left;
                case TextAnchor.MiddleCenter: return TextAlignmentOptions.Center;
                case TextAnchor.MiddleRight: return TextAlignmentOptions.Right;
                case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
                case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
                default: return TextAlignmentOptions.BottomRight;
            }
        }

        /// <summary>One line. What doesn't fit ends in "…", or sticks out when <paramref name="cut"/> is off.</summary>
        public static void OneLine(this TMP_Text t, bool cut)
        {
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = cut ? TextOverflowModes.Ellipsis : TextOverflowModes.Overflow;
        }

        /// <summary>As many lines as it needs in its width; lines that don't fit its height are left out when <paramref name="cut"/> is on.</summary>
        public static void Wrapped(this TMP_Text t, bool cut = false)
        {
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = cut ? TextOverflowModes.Ellipsis : TextOverflowModes.Overflow;
        }

        /// <summary>Height the text needs in a given width (UI units).</summary>
        public static float HeightFor(this TMP_Text t, float width) =>
            string.IsNullOrEmpty(t.text) ? 0f : t.GetPreferredValues(Mathf.Max(1f, width), 100000f).y;
    }
}
