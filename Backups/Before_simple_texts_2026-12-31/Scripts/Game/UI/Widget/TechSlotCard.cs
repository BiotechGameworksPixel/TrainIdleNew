using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// One box in the research grid (PF_TechSlotCard): the metal plate, model icon, name, a cost / time / status line
    /// and a progress bar while researching. States share the plate and differ by tint, or by their own sprite when one
    /// is set here. An unknown model is blacked out: dark plate, black shape, "???" and a lock. A white ring marks the
    /// picked box and the mouse.
    /// </summary>
    public sealed class TechSlotCard : MonoBehaviour
    {
        [Serializable]
        public struct Look
        {
            [Tooltip("Own plate for this state. Empty = the prefab's plate.")]
            public Sprite plate;
            public Color tint;
        }

        [SerializeField] private Button button;
        [SerializeField] private Image frame;
        [SerializeField] private Image icon;
        [SerializeField] private Image selectedOutline;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text status;
        [SerializeField] private UiBar progressBar;
        [SerializeField] private CanvasGroup content;
        [Tooltip("Shown on locked and unknown models.")]
        [SerializeField] private Image lockSign;

        [Header("Zoomed far out")]
        [Tooltip("Big picture in the middle, shown instead of the small one and the texts.")]
        [SerializeField] private Image briefIcon;
        [Tooltip("Says the name and status while the texts are away.")]
        [SerializeField] private UiTooltipTarget tooltip;

        [Header("Plate per state")]
        [SerializeField] private Look locked = new Look { tint = new Color(0.62f, 0.60f, 0.68f, 1f) };
        [SerializeField] private Look available = new Look { tint = Color.white };
        [SerializeField] private Look researching = new Look { tint = new Color(1f, 0.90f, 0.72f, 1f) };
        [SerializeField] private Look researched = new Look { tint = new Color(0.74f, 0.98f, 0.76f, 1f) };
        [Tooltip("How strong the icon and text of a locked model are.")]
        [SerializeField, Range(0.2f, 1f)] private float lockedContentAlpha = 0.7f;

        [Header("Unknown model")]
        [SerializeField] private Look unknown = new Look { tint = new Color(0.30f, 0.30f, 0.38f, 1f) };
        [SerializeField] private Color silhouetteColor = new Color(0.04f, 0.04f, 0.07f, 1f);

        private Action onClick;
        private bool wired;
        private Sprite basePlate;
        private bool brief;

        public RectTransform Rect => (RectTransform)transform;

        public void Configure(Button btn, Image frameImg, Image iconImg, Image outline, TMP_Text titleText, TMP_Text statusText, UiBar bar, CanvasGroup contentGroup)
        {
            button = btn; frame = frameImg; icon = iconImg; selectedOutline = outline; title = titleText; status = statusText;
            progressBar = bar; content = contentGroup;
        }

        public void ConfigureLock(Image sign) => lockSign = sign;
        public bool HasLock => lockSign != null;

        public void ConfigureBrief(Image picture, UiTooltipTarget tip)
        {
            briefIcon = picture;
            tooltip = tip;
        }

        public bool HasBrief => briefIcon != null;

        /// <summary>Zoomed far out the texts would be too small to read: only the picture is left, and the tooltip says the rest.</summary>
        public void SetBrief(bool on)
        {
            if (briefIcon == null) return;
            brief = on;
            ShowBrief();
        }

        private void ShowBrief()
        {
            if (briefIcon == null) return;
            if (icon != null)
            {
                briefIcon.sprite = icon.sprite;
                briefIcon.color = icon.color;
                briefIcon.enabled = icon.sprite != null;
                Switch(icon.gameObject, !brief);
            }
            Switch(briefIcon.gameObject, brief);
            if (title != null) Switch(title.gameObject, !brief);
            if (status != null) Switch(status.gameObject, !brief);
            if (tooltip == null) return;
            string name = title != null ? title.text : "", more = status != null ? status.text : "";
            tooltip.Text = !brief ? "" : name == "???" ? "Unknown model" : more.Length > 0 ? $"{name}\n{more}" : name;
        }

        private static void Switch(GameObject go, bool on)
        {
            if (go.activeSelf != on) go.SetActive(on);
        }

        public void SetClick(Action click)
        {
            onClick = click;
            if (wired || button == null) return;
            wired = true;
            button.onClick.AddListener(() => onClick?.Invoke());
        }

        public void Bind(TechSlotState state, string titleText, Sprite iconSprite, string statusText, float progress01, bool selected)
        {
            bool silhouette = state == TechSlotState.Silhouette;
            if (title != null) title.text = silhouette ? "???" : titleText;
            if (status != null) status.text = silhouette ? "" : statusText ?? "";

            if (icon != null)
            {
                icon.sprite = iconSprite;
                icon.enabled = iconSprite != null;
                icon.preserveAspect = true;
                icon.color = silhouette ? silhouetteColor : Color.white;
            }

            if (frame != null)
            {
                if (basePlate == null) basePlate = frame.sprite;
                Look l = LookFor(state);
                Sprite s = l.plate != null ? l.plate : basePlate;
                if (s != null && frame.sprite != s) frame.sprite = s;
                if (frame.color != l.tint) frame.color = l.tint;
            }

            if (progressBar != null)
            {
                bool show = state == TechSlotState.Researching;
                if (progressBar.gameObject.activeSelf != show) progressBar.gameObject.SetActive(show);
                if (show) progressBar.SetValue(progress01);
            }

            bool closed = silhouette || state == TechSlotState.Locked;
            if (lockSign != null && lockSign.gameObject.activeSelf != closed) lockSign.gameObject.SetActive(closed);

            if (selectedOutline != null && selectedOutline.gameObject.activeSelf != selected)
                selectedOutline.gameObject.SetActive(selected);
            if (content != null) content.alpha = state == TechSlotState.Locked ? lockedContentAlpha : 1f;
            ShowBrief();
        }

        private Look LookFor(TechSlotState state)
        {
            switch (state)
            {
                case TechSlotState.Researched: return researched;
                case TechSlotState.Researching: return researching;
                case TechSlotState.Available: return available;
                case TechSlotState.Silhouette: return unknown;
                default: return locked;
            }
        }
    }
}
