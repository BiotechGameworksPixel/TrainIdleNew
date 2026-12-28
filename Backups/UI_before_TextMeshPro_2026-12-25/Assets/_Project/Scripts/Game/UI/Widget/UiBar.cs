using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// A horizontal bar made of sprite Images: up to three stacked fill segments plus up to two markers.
    /// Fills are sized by anchors, so any sprite (9-sliced or not) works.
    /// </summary>
    public sealed class UiBar : MonoBehaviour
    {
        [SerializeField] private RectTransform[] fills = new RectTransform[0];
        [SerializeField] private RectTransform[] markers = new RectTransform[0];
        [SerializeField] private UnityEngine.UI.Text label;

        public UnityEngine.UI.Text Label => label;

        public void Configure(RectTransform[] fillRects, RectTransform[] markerRects, UnityEngine.UI.Text text)
        {
            fills = fillRects ?? new RectTransform[0];
            markers = markerRects ?? new RectTransform[0];
            label = text;
        }

        /// <summary>Single fill, 0..1.</summary>
        public void SetValue(float value01) => SetSegments(value01);

        /// <summary>Stacked segments (each 0..1 of the full width), drawn one after another.</summary>
        public void SetSegments(params float[] widths)
        {
            float x = 0f;
            for (int i = 0; i < fills.Length; i++)
            {
                if (fills[i] == null) continue;
                float w = widths != null && i < widths.Length ? Mathf.Clamp01(widths[i]) : 0f;
                float end = Mathf.Clamp01(x + w);
                fills[i].anchorMin = new Vector2(x, 0f);
                fills[i].anchorMax = new Vector2(end, 1f);
                fills[i].offsetMin = Vector2.zero;
                fills[i].offsetMax = Vector2.zero;
                fills[i].gameObject.SetActive(end - x > 0.0001f);
                x = end;
            }
        }

        /// <summary>Places marker i at a 0..1 position; a negative value hides it.</summary>
        public void SetMarker(int index, float position01)
        {
            if (index < 0 || index >= markers.Length || markers[index] == null) return;
            bool show = position01 >= 0f;
            markers[index].gameObject.SetActive(show);
            if (!show) return;
            float p = Mathf.Clamp01(position01);
            markers[index].anchorMin = new Vector2(p, 0f);
            markers[index].anchorMax = new Vector2(p, 1f);
        }

        public void SetText(string text)
        {
            if (label != null) label.text = text ?? "";
        }
    }
}
