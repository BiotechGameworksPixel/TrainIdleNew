using System;
using TMPro;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>What a button is for; each one has its own colour in the kit.</summary>
    public enum UiButtonStyle
    {
        /// <summary>Green: buy, upgrade, claim, apply.</summary>
        Primary,
        /// <summary>Mauve: everyday buttons.</summary>
        Secondary,
        /// <summary>Red: remove, sell, cancel.</summary>
        Danger,
        /// <summary>Blue: opens another place (research, a panel, a tab).</summary>
        Accent,
        /// <summary>The big orange button: a panel's main action (falls back to green where it doesn't fit).</summary>
        Main
    }

    /// <summary>
    /// A sprite button with a text label. Each style has a normal, hover and pressed sprite, set on the prefab from
    /// UiTheme; the label moves with the pressed face (<see cref="UiPressNudge"/>). Nothing is tinted in code.
    /// </summary>
    public sealed class UiButton : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image background;
        [SerializeField] private TMP_Text label;
        [SerializeField] private UiPressNudge nudge;
        [Tooltip("Look of the light label: the font with a dark edge.")]
        [SerializeField] private Material labelLook;
        [Tooltip("Look of the label while the button can't be pressed: the font without an edge.")]
        [SerializeField] private Material offLabelLook;

        [Header("Sprites per style")]
        [SerializeField] private UiStates primary;
        [SerializeField] private UiStates secondary;
        [SerializeField] private UiStates danger;
        [SerializeField] private UiStates accent;
        [Tooltip("Leave empty on small buttons: they use the green one instead.")]
        [SerializeField] private UiStates main;
        [SerializeField] private Sprite offSprite;

        [Header("Label colours")]
        [SerializeField] private Color labelColor = Color.white;
        [SerializeField] private Color offLabelColor = new Color(0.37f, 0.29f, 0.28f, 1f);

        private Action onClick;
        private bool wired;
        private UiStates look;
        private bool chosen;

        public Button Button => button;
        public TMP_Text Label => label;

        /// <summary>Width of the label on one line (UI units).</summary>
        /// <summary>The label is one sign ("✗"), not a word.</summary>
        public bool IsSign => label != null && label.text != null && label.text.Length == 1;

        public float LabelWidth => label == null || string.IsNullOrEmpty(label.text) ? 0f : label.preferredWidth;

        public void Configure(Button btn, Image bg, TMP_Text text, UiPressNudge pressNudge, Material labelFont, Material offLabelFont,
            UiStates go, UiStates everyday, UiStates remove, UiStates open, UiStates big, Sprite off, Color text1, Color textOff)
        {
            button = btn; background = bg; label = text; nudge = pressNudge; labelLook = labelFont; offLabelLook = offLabelFont;
            primary = go; secondary = everyday; danger = remove; accent = open; main = big; offSprite = off;
            labelColor = text1; offLabelColor = textOff;
        }

        /// <summary>Shows the button with a label, style and click action. An empty label hides it.</summary>
        public UiButton Set(string text, Action click, bool interactable = true, UiButtonStyle style = UiButtonStyle.Primary)
        {
            bool show = !string.IsNullOrEmpty(text);
            if (gameObject.activeSelf != show) gameObject.SetActive(show);
            if (!show) return this;

            if (label != null && label.text != text) label.text = text;
            onClick = click;
            WireOnce();
            look = LookFor(style);
            chosen = false;
            Paint(interactable);
            return this;
        }

        /// <summary>Keeps the button pressed in (the tab that is showing).</summary>
        public UiButton SetChosen(bool on)
        {
            chosen = on;
            Paint(button == null || button.interactable);
            return this;
        }

        public void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        private void Paint(bool interactable)
        {
            bool off = !interactable && offSprite != null;
            Sprite rest = off ? offSprite : chosen && look.pressed != null ? look.pressed : look.normal;
            if (background != null && rest != null && background.sprite != rest) background.sprite = rest;
            if (button != null)
            {
                SpriteState s = new SpriteState
                {
                    highlightedSprite = chosen ? look.pressed : look.hover,
                    pressedSprite = look.pressed,
                    disabledSprite = offSprite
                };
                if (!button.spriteState.Equals(s)) button.spriteState = s;
                if (button.interactable != interactable) button.interactable = interactable;
            }
            if (label != null)
            {
                Color c = off ? offLabelColor : labelColor;
                if (label.color != c) label.color = c;
                Material m = off ? offLabelLook : labelLook;
                if (m != null && label.fontSharedMaterial != m) label.fontSharedMaterial = m;
            }
            if (nudge != null) nudge.SetStuck(chosen || off);
        }

        private void WireOnce()
        {
            if (wired || button == null) return;
            wired = true;
            button.onClick.AddListener(() => onClick?.Invoke());
        }

        private UiStates LookFor(UiButtonStyle style)
        {
            UiStates s;
            switch (style)
            {
                case UiButtonStyle.Secondary: s = secondary; break;
                case UiButtonStyle.Danger: s = danger; break;
                case UiButtonStyle.Accent: s = accent; break;
                case UiButtonStyle.Main: s = main; break;
                default: s = primary; break;
            }
            return s.IsSet ? s : primary;
        }
    }
}
