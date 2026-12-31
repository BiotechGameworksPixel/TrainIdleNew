using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// One part of a train in the Fleet manager (PF_TrainPartCard): picture, name with level, what it does and what the next
    /// level brings, a bar for its level and up to three buttons (Sell, Tech, Up). What makes it better is in the tooltip. Everything is an object in the prefab; the code
    /// fills it in, and the card is as high as its text needs.
    /// </summary>
    public sealed class TrainPartCard : MonoBehaviour, ILayoutElement, IUiTourTarget
    {
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text text;
        [SerializeField] private UiBar bar;
        [Tooltip("At the right end.")]
        [SerializeField] private UiButton upButton;
        [SerializeField] private UiButton techButton;
        [Tooltip("Wagons only.")]
        [SerializeField] private UiButton sellButton;
        [SerializeField] private UiTooltipTarget tooltip;

        [Header("Sizes in UI units (the HUD builder fills them in for the kit's pixel size)")]
        [SerializeField] private float artPixel = 2.5f;
        [Tooltip("Largest a picture gets.")]
        [SerializeField] private Vector2 iconRoom = new Vector2(75f, 52f);
        [Tooltip("Size of one pixel of the picture. A picture that is too big for its plate is drawn smaller.")]
        [SerializeField] private float iconPixel = 5f / 3f;
        [Tooltip("Room under the text for the bar and the buttons.")]
        [SerializeField] private float buttonRoom = 50f;
        [Tooltip("Lowest the text part gets: name and picture.")]
        [SerializeField] private float leastTop = 75f;
        [SerializeField] private float leastButton = 80f;

        public string TourKey { get; private set; }
        public UiButton UpButton => upButton;
        public UiButton TechButton => techButton;
        public UiButton SellButton => sellButton;
        public string Title => title != null ? title.text : "";
        public string Text => text != null ? text.text : "";

        public void Configure(Image picture, TMP_Text titleText, TMP_Text infoText, UiBar levelBar, UiButton up, UiButton tech, UiButton sell,
            float unitsPerArtPixel, Vector2 pictureRoom, float picturePixel, float roomForButtons, float lowestTop, float narrowestButton)
        {
            icon = picture; title = titleText; text = infoText; bar = levelBar; upButton = up; techButton = tech; sellButton = sell;
            artPixel = unitsPerArtPixel; iconRoom = pictureRoom; iconPixel = picturePixel;
            buttonRoom = roomForButtons; leastTop = lowestTop; leastButton = narrowestButton;
        }

        public bool HasTooltip => tooltip != null;
        public void ConfigureTooltip(UiTooltipTarget target) => tooltip = target;

        /// <summary>Comes up when the mouse stays on the card. Null = none.</summary>
        public TrainPartCard SetTooltip(string details)
        {
            if (tooltip != null) tooltip.Text = details;
            return this;
        }

        public TrainPartCard SetKey(string key)
        {
            TourKey = key;
            return this;
        }

        public TrainPartCard SetIcon(Sprite sprite)
        {
            if (icon == null) return this;
            icon.enabled = sprite != null;
            if (sprite == null || icon.sprite == sprite) return this;
            icon.sprite = sprite;
            Vector2 size = sprite.rect.size * iconPixel;
            icon.rectTransform.sizeDelta = size * Mathf.Min(1f, iconRoom.x / Mathf.Max(1f, size.x), iconRoom.y / Mathf.Max(1f, size.y));
            return this;
        }

        /// <summary><paramref name="info"/> may have several lines and colour tags.</summary>
        public TrainPartCard SetText(string name, string info, float level01)
        {
            if (title != null) title.text = name ?? "";
            if (text != null && text.text != (info ?? ""))
            {
                text.text = info ?? "";
                LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
            }
            if (bar != null) bar.SetValue(level01);
            return this;
        }

        public TrainPartCard SetUp(string label, Action onClick, bool interactable)
        {
            if (upButton != null) upButton.Set(label, onClick, interactable, UiButtonStyle.Buy);
            return this;
        }

        public TrainPartCard SetTech(string label, Action onClick)
        {
            if (techButton != null) techButton.Set(label, onClick, true, UiButtonStyle.Accent);
            return this;
        }

        /// <summary>Null hides it.</summary>
        public TrainPartCard SetSell(string label, Action onClick)
        {
            if (sellButton != null) sellButton.Set(label, onClick, true, UiButtonStyle.Danger);
            return this;
        }

        /// <summary>After the buttons have their labels: sizes them, right to left, and gives the bar what is left.</summary>
        public void PlaceButtons()
        {
            float taken = 3f * artPixel;
            foreach (UiButton b in new[] { upButton, techButton, sellButton })
            {
                if (b == null || !b.gameObject.activeSelf) continue;
                RectTransform rt = (RectTransform)b.transform;
                float step = 4f * artPixel; // so a ticking price doesn't make it twitch
                Vector2 size = new Vector2(Mathf.Max(leastButton, Mathf.Ceil((b.LabelWidth + 10f * artPixel) / step) * step), rt.sizeDelta.y);
                Vector2 pos = new Vector2(-taken, rt.anchoredPosition.y);
                if (rt.sizeDelta != size) rt.sizeDelta = size;
                if (rt.anchoredPosition != pos) rt.anchoredPosition = pos;
                taken += size.x + 2f * artPixel;
            }
            if (bar == null) return;
            RectTransform line = (RectTransform)bar.transform;
            Vector2 end = new Vector2(-taken - 2f * artPixel, line.offsetMax.y);
            if (line.offsetMax != end) line.offsetMax = end;
        }

        // ---- Height (asked for by the list's layout)

        private float needed, measuredWidth;
        private string measuredTitle;
        private int measuredLines;

        public void CalculateLayoutInputHorizontal() { }

        public void CalculateLayoutInputVertical()
        {
            if (text == null) return;
            float width = ((RectTransform)transform).rect.width;
            int lines = 0;
            foreach (char c in text.text) if (c == '\n') lines++;
            // The same text only grows: a number that gets shorter doesn't make the list jump.
            if (Mathf.Abs(width - measuredWidth) > 0.5f || lines != measuredLines || Title != measuredTitle) needed = 0f;
            measuredWidth = width;
            measuredLines = lines;
            measuredTitle = Title;

            RectTransform t = text.rectTransform;
            float textHeight = text.HeightFor(t.rect.width), top = Mathf.Max(leastTop, -t.anchoredPosition.y + textHeight);
            needed = Mathf.Max(needed, Mathf.Ceil((top + buttonRoom) / (2f * artPixel)) * 2f * artPixel);
        }

        public float minWidth => -1f;
        public float preferredWidth => -1f;
        public float flexibleWidth => -1f;
        public float minHeight => needed;
        public float preferredHeight => needed;
        public float flexibleHeight => 0f;
        public int layoutPriority => 2;
    }
}
