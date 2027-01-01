using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// One thing to buy in the Shop (PF_ShopCard): picture on a plate, name, the tier and a few short stats beside it, a note under it and
    /// up to two buttons. The full story is in the tooltip. Everything is an object in the prefab; the code fills it in.
    /// </summary>
    public sealed class ShopCard : MonoBehaviour, IUiTourTarget
    {
        [SerializeField] private Image frame;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text title;
        [Tooltip("Over the stats, in the tier's colour.")]
        [SerializeField] private TMP_Text tier;
        [SerializeField] private TMP_Text stats;
        [SerializeField] private TMP_Text note;
        [Tooltip("The plates behind the note: what the thing does itself, and what it changes and takes.")]
        [SerializeField] private StatPlates noteOwnPlates;
        [SerializeField] private StatPlates notePlates;
        [Tooltip("Tier 0, Tier 1, ... (HUD builder, from the theme). Higher ones get the last colour.")]
        [SerializeField] private Color[] tierColours = new Color[0];
        [SerializeField] private UiButton buyButton;
        [SerializeField] private UiButton otherButton;
        [SerializeField] private UiTooltipTarget tooltip;
        [Tooltip("Picture and texts: faded on a card you can't buy yet. The buttons stay clear.")]
        [SerializeField] private CanvasGroup group;
        [SerializeField, Range(0.2f, 1f)] private float lockedAlpha = 0.65f;

        [Header("Sizes in UI units (the HUD builder fills them in for the kit's pixel size)")]
        [Tooltip("Largest a picture gets.")]
        [SerializeField] private Vector2 iconRoom = new Vector2(110f, 65f);
        [Tooltip("Size of one pixel of the picture. A picture that is too big for its plate is drawn smaller.")]
        [SerializeField] private float iconPixel = 5f / 3f;
        [Tooltip("Room the second button takes from the first, gap included.")]
        [SerializeField] private float otherButtonRoom = 117.5f;

        private float buyLeft = float.NaN; // where the prefab has it

        /// <summary>What the Shop's tour calls this card.</summary>
        public string TourKey { get; private set; }

        public ShopCard SetKey(string key)
        {
            TourKey = key;
            return this;
        }

        public UiButton BuyButton => buyButton;
        public UiButton OtherButton => otherButton;

        public void Configure(Image cardFrame, Image picture, TMP_Text titleText, TMP_Text statsText, TMP_Text noteText, UiButton buy,
            UiButton other, UiTooltipTarget tip, CanvasGroup content, Vector2 pictureRoom, float picturePixel, float roomForOther)
        {
            frame = cardFrame; icon = picture; title = titleText; stats = statsText; note = noteText; buyButton = buy; otherButton = other;
            tooltip = tip; group = content; iconRoom = pictureRoom; iconPixel = picturePixel; otherButtonRoom = roomForOther;
        }

        public void ConfigureTier(TMP_Text label, Color[] colours, StatPlates own, StatPlates rest)
        {
            tier = label; tierColours = colours; noteOwnPlates = own; notePlates = rest;
        }

        public bool HasTier => tier != null && tierColours.Length > 0 && noteOwnPlates != null && notePlates != null;
        public Color TierColour(int of) => tierColours[Mathf.Clamp(of, 0, tierColours.Length - 1)];

        public ShopCard SetTier(int of)
        {
            if (tier == null) return this;
            tier.text = $"Tier {of}";
            if (tierColours.Length > 0) tier.color = TierColour(of);
            return this;
        }

        public ShopCard SetIcon(Sprite sprite)
        {
            if (icon == null) return this;
            icon.enabled = sprite != null;
            if (sprite == null || icon.sprite == sprite) return this;
            icon.sprite = sprite;
            Vector2 size = sprite.rect.size * iconPixel;
            float fit = Mathf.Min(1f, iconRoom.x / Mathf.Max(1f, size.x), iconRoom.y / Mathf.Max(1f, size.y));
            icon.rectTransform.sizeDelta = size * fit;
            return this;
        }

        /// <param name="own">What the thing does itself and has no room beside the picture: first in the note, on the same plate as the stats.</param>
        public ShopCard SetText(string name, string shortStats, string noteText, string details, string own = null)
        {
            int ownLines = string.IsNullOrEmpty(own) ? 0 : own.Split('\n').Length;
            if (noteOwnPlates != null) noteOwnPlates.Only(0, ownLines);
            if (notePlates != null) notePlates.Only(ownLines);
            noteText = UiFormat.Lines(own, noteText);
            if (title != null) title.text = name ?? "";
            if (stats != null) stats.SetStats(shortStats);
            if (note != null) note.SetStats(noteText, roomOnTop: false); // the picture above keeps its distance
            if (tooltip != null) tooltip.Text = details;
            return this;
        }

        /// <summary>The main button; it has the card's width to itself while there is no second one.</summary>
        public ShopCard SetBuy(string label, Action onClick, bool interactable, UiButtonStyle style = UiButtonStyle.Buy)
        {
            if (buyButton != null) buyButton.Set(label, onClick, interactable, style);
            return this;
        }

        /// <summary>A second button on the left of the main one. Null hides it.</summary>
        public ShopCard SetOther(string label, Action onClick = null, bool interactable = true, UiButtonStyle style = UiButtonStyle.Secondary)
        {
            if (otherButton != null) otherButton.Set(label, onClick, interactable, style);
            if (buyButton == null) return this;
            RectTransform rt = (RectTransform)buyButton.transform;
            if (float.IsNaN(buyLeft)) buyLeft = rt.offsetMin.x;
            float x = buyLeft + (string.IsNullOrEmpty(label) ? 0f : otherButtonRoom);
            if (!Mathf.Approximately(rt.offsetMin.x, x)) rt.offsetMin = new Vector2(x, rt.offsetMin.y);
            return this;
        }

        /// <summary>
        /// How much of the prefab's height the card doesn't need: the note's room minus its lines. The note is at the top of
        /// that room, so a lower card has the buttons closer under it.
        /// </summary>
        public float SpareHeight
        {
            get
            {
                if (note == null) return 0f;
                RectTransform rt = note.rectTransform;
                return Mathf.Max(0f, rt.rect.height - note.HeightFor(rt.rect.width));
            }
        }

        public ShopCard SetDimmed(bool dimmed)
        {
            float alpha = dimmed ? lockedAlpha : 1f;
            if (group != null && !Mathf.Approximately(group.alpha, alpha)) group.alpha = alpha;
            return this;
        }
    }
}
