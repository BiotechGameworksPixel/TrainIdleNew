using TMPro;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// One running effect in the strip: picture and time left. Under the mouse it grows to the right and shows the event's
    /// name and a bar that runs out; a little later the tooltip tells what the effect does.
    /// </summary>
    public sealed class OccurrenceChip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text time;
        [SerializeField] private UiBar bar;
        [SerializeField] private UiTooltipTarget tooltip;
        [Header("Grown, under the mouse")]
        [Tooltip("Cuts off what doesn't fit yet while the chip grows. Holds the name and the bar.")]
        [SerializeField] private RectTransform details;
        [SerializeField] private TMP_Text title;
        [Tooltip("Height of the time on the small chip and on the grown one (anchored y, UI units).")]
        [SerializeField] private float timeSmall = -13.75f, timeGrown = -24f;
        [Tooltip("Room between the time and the bar, and at the right end (UI units).")]
        [SerializeField, Min(0f)] private float gap = 7.5f;
        [Tooltip("Seconds it takes to grow.")]
        [SerializeField, Min(0f)] private float growTime = 0.12f;
        [Tooltip("UI units per art pixel of the kit (HUD builder).")]
        [SerializeField, Min(0.1f)] private float artPixel = 2.5f;
        [Header("Colours in the tooltip")]
        [SerializeField] private Color good = Color.green;
        [SerializeField] private Color bad = Color.red;

        private bool over;
        private float grown;

        private RectTransform Rect => (RectTransform)transform;
        public bool IsGrown => grown >= 1f;

        public void Configure(Image picture, TMP_Text timeLeft, UiBar left, UiTooltipTarget tip, RectTransform detailArea, TMP_Text name,
            float ySmall, float yGrown, float space, float unitsPerArtPixel, Color goodText, Color badText)
        {
            icon = picture; time = timeLeft; bar = left; tooltip = tip; details = detailArea; title = name;
            timeSmall = ySmall; timeGrown = yGrown; gap = space; artPixel = unitsPerArtPixel; good = goodText; bad = badText;
        }

        public void Show(ActiveOccurrence a)
        {
            if (icon != null && a.Definition.Icon != null && icon.sprite != a.Definition.Icon) icon.sprite = a.Definition.Icon;
            Set(time, OccurrenceText.Left(a.SecondsLeft));
            Set(title, a.Definition.DisplayName);
            if (bar != null) bar.SetValue(a.TotalSeconds > 0d ? (float)(a.SecondsLeft / a.TotalSeconds) : 0f);
            if (tooltip != null) tooltip.Text = OccurrenceText.Lasting(a.Choice, good, bad);
            Lay();
        }

        public void OnPointerEnter(PointerEventData e) => over = true;
        public void OnPointerExit(PointerEventData e) => over = false;

        private void OnDisable()
        {
            over = false;
            grown = 0f;
            Lay();
        }

        private void Update()
        {
            // Over the desktop nobody tells us that the mouse left.
            DesktopWidgetWindow window = DesktopWidgetWindow.Instance;
            bool here = over && (window == null || window.PointerOverWidget);
            Grow(here, Time.unscaledDeltaTime);
        }

        /// <summary>One step towards the grown or the small chip.</summary>
        public void Grow(bool wanted, float seconds)
        {
            float to = wanted ? 1f : 0f;
            if (Mathf.Approximately(grown, to)) return;
            grown = growTime > 0f ? Mathf.MoveTowards(grown, to, seconds / growTime) : to;
            Lay();
        }

        /// <summary>Width and texts for how far it has grown.</summary>
        private void Lay()
        {
            if (time == null || title == null || details == null) return;
            float x = time.rectTransform.anchoredPosition.x, timeWidth = Up(time.preferredWidth);
            float small = x + timeWidth + gap;
            float big = Mathf.Max(x + Up(title.preferredWidth) + gap, small + 20f * artPixel);
            float width = Mathf.Round(Mathf.Lerp(small, big, grown) / artPixel) * artPixel;
            if (!Mathf.Approximately(Rect.sizeDelta.x, width)) Rect.sizeDelta = new Vector2(width, Rect.sizeDelta.y);
            time.rectTransform.anchoredPosition = new Vector2(x, Mathf.Lerp(timeSmall, timeGrown, grown));
            if (details.gameObject.activeSelf != grown > 0f) details.gameObject.SetActive(grown > 0f);
            if (bar != null)
            {
                RectTransform b = (RectTransform)bar.transform;
                b.offsetMin = new Vector2(timeWidth + gap, b.offsetMin.y);
            }
        }

        private float Up(float units) => Mathf.Ceil(units / artPixel - 0.01f) * artPixel;

        private static void Set(TMP_Text t, string text)
        {
            if (t != null && t.text != text) t.text = text;
        }
    }
}
