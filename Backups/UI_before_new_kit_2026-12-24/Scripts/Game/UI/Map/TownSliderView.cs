using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// A read-only slider for a town: "People  Comfort [────●────] Crowds". The knob sits in the middle for a balanced
    /// town, moves left or right with the town's lean; the track gets fainter when the town has little of it.
    /// Built in code (the town card on the big map).
    /// </summary>
    public sealed class TownSliderView : MonoBehaviour
    {
        [SerializeField] private RectTransform track;
        [SerializeField] private RectTransform knob;
        [SerializeField] private Image trackImage;

        private const float LabelWidth = 54f, EndWidth = 58f;

        /// <summary>Lean −1..1 (left word … right word); amount 0.2..2 shows as the track's strength.</summary>
        public void Set(float lean, float amount)
        {
            if (track == null || knob == null) return;
            float t = (Mathf.Clamp(lean, -1f, 1f) + 1f) * 0.5f;
            knob.anchorMin = knob.anchorMax = new Vector2(t, 0.5f);
            knob.anchoredPosition = Vector2.zero;
            if (trackImage != null)
            {
                Color c = trackImage.color;
                c.a = Mathf.Lerp(0.45f, 1f, Mathf.InverseLerp(0.3f, 1.2f, amount));
                trackImage.color = c;
            }
        }

        public static TownSliderView Create(RectTransform parent, string label, string left, string right, Vector2 pos, float width,
            Font font, Color trackColor, Color knobColor, Color textColor)
        {
            GameObject root = new GameObject($"Slider_{label}", typeof(RectTransform));
            RectTransform rt = (RectTransform)root.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(width, 26f);
            TownSliderView view = root.AddComponent<TownSliderView>();

            Text(rt, "Label", label, new Vector2(0f, 0f), LabelWidth, TextAnchor.MiddleLeft, font, Color.white, 12, FontStyle.Bold);
            Text(rt, "Left", left, new Vector2(LabelWidth, 0f), EndWidth, TextAnchor.MiddleRight, font, textColor, 11, FontStyle.Normal);
            float trackX = LabelWidth + EndWidth + 12f;
            float trackW = width - trackX - EndWidth - 12f; // room for the knob at either end
            Text(rt, "Right", right, new Vector2(width - EndWidth, 0f), EndWidth, TextAnchor.MiddleLeft, font, textColor, 11, FontStyle.Normal);

            GameObject trackGo = new GameObject("Track", typeof(RectTransform));
            RectTransform tr = (RectTransform)trackGo.transform;
            tr.SetParent(rt, false);
            tr.anchorMin = tr.anchorMax = new Vector2(0f, 0.5f);
            tr.pivot = new Vector2(0f, 0.5f);
            tr.anchoredPosition = new Vector2(trackX, 0f);
            tr.sizeDelta = new Vector2(trackW, 6f);
            Image ti = trackGo.AddComponent<Image>();
            ti.color = trackColor;
            ti.raycastTarget = false;

            // Middle tick.
            GameObject tick = new GameObject("Middle", typeof(RectTransform));
            RectTransform tk = (RectTransform)tick.transform;
            tk.SetParent(tr, false);
            tk.anchorMin = tk.anchorMax = new Vector2(0.5f, 0.5f);
            tk.sizeDelta = new Vector2(2f, 12f);
            Image tki = tick.AddComponent<Image>();
            tki.color = new Color(textColor.r, textColor.g, textColor.b, 0.6f);
            tki.raycastTarget = false;

            GameObject knobGo = new GameObject("Knob", typeof(RectTransform));
            RectTransform kn = (RectTransform)knobGo.transform;
            kn.SetParent(tr, false);
            kn.anchorMin = kn.anchorMax = new Vector2(0.5f, 0.5f);
            kn.sizeDelta = new Vector2(12f, 16f);
            Image ki = knobGo.AddComponent<Image>();
            ki.color = knobColor;
            ki.raycastTarget = false;

            view.track = tr;
            view.knob = kn;
            view.trackImage = ti;
            return view;
        }

        private static void Text(RectTransform parent, string name, string text, Vector2 pos, float width, TextAnchor anchor, Font font,
            Color color, int size, FontStyle style)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(width, 20f);
            Text t = go.AddComponent<Text>();
            t.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.raycastTarget = false;
        }
    }
}
