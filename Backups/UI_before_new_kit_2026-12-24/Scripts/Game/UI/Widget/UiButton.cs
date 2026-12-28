using System;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    public enum UiButtonStyle
    {
        Primary,
        Secondary,
        Danger,
        Accent
    }

    /// <summary>
    /// A sprite button with a text label. Its look comes from the sprites the builder copies in from
    /// UiTheme (primary / secondary / danger / accent / disabled), so nothing is tinted in code.
    /// </summary>
    public sealed class UiButton : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Button button;
        [SerializeField] private UnityEngine.UI.Image background;
        [SerializeField] private UnityEngine.UI.Text label;
        [SerializeField] private Sprite primarySprite;
        [SerializeField] private Sprite secondarySprite;
        [SerializeField] private Sprite dangerSprite;
        [SerializeField] private Sprite accentSprite;
        [SerializeField] private Sprite disabledSprite;

        private Action onClick;
        private bool wired;

        public UnityEngine.UI.Button Button => button;
        public UnityEngine.UI.Text Label => label;

        public void Configure(UnityEngine.UI.Button btn, UnityEngine.UI.Image bg, UnityEngine.UI.Text text,
            Sprite primary, Sprite secondary, Sprite danger, Sprite accent, Sprite disabled)
        {
            button = btn; background = bg; label = text;
            primarySprite = primary; secondarySprite = secondary; dangerSprite = danger;
            accentSprite = accent; disabledSprite = disabled;
        }

        /// <summary>Shows the button with a label, style and click action. An empty label hides it.</summary>
        public UiButton Set(string text, Action click, bool interactable = true, UiButtonStyle style = UiButtonStyle.Primary)
        {
            bool show = !string.IsNullOrEmpty(text);
            if (gameObject.activeSelf != show) gameObject.SetActive(show);
            if (!show) return this;

            if (label != null) label.text = text;
            onClick = click;
            WireOnce();

            if (button != null) button.interactable = interactable;
            if (background != null)
            {
                Sprite s = !interactable && disabledSprite != null ? disabledSprite : SpriteFor(style);
                if (s != null && background.sprite != s) background.sprite = s;
            }
            return this;
        }

        public void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        private void WireOnce()
        {
            if (wired || button == null) return;
            wired = true;
            button.onClick.AddListener(() => onClick?.Invoke());
        }

        private Sprite SpriteFor(UiButtonStyle style)
        {
            switch (style)
            {
                case UiButtonStyle.Secondary: return secondarySprite != null ? secondarySprite : primarySprite;
                case UiButtonStyle.Danger: return dangerSprite != null ? dangerSprite : primarySprite;
                case UiButtonStyle.Accent: return accentSprite != null ? accentSprite : primarySprite;
                default: return primarySprite;
            }
        }
    }
}
