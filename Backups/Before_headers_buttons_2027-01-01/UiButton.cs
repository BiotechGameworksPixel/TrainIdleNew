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
        /// <summary>Green: claim, switched on, next.</summary>
        Primary,
        /// <summary>Mauve: everyday buttons.</summary>
        Secondary,
        /// <summary>Red: remove, sell, cancel.</summary>
        Danger,
        /// <summary>Blue: opens another place (research, a panel, a tab).</summary>
        Accent,
        /// <summary>The big orange button: a panel's main action (falls back to green where it doesn't fit).</summary>
        Main,
        /// <summary>Yellow: costs money (buy, upgrade, research, finish a rest).</summary>
        Buy,
        /// <summary>Light, with an eye instead of its word: shows what stands beside it (a train on the strip). Without the eye it is a blue button with the word.</summary>
        View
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
        [SerializeField] private UiStates buy;
        [SerializeField] private Sprite offSprite;
        [Tooltip("The light button with a picture. Only on the buttons of a list row.")]
        [SerializeField] private UiStates view;
        [Tooltip("The eye on the light button: shown instead of the label. A child of the label, so it moves with the pressed face.")]
        [SerializeField] private Image viewSign;
        [Tooltip("The picture is there in every style, not only on the light button (the wrench on a part's card).")]
        [SerializeField] private bool alwaysPicture;

        [Header("Label colours")]
        [SerializeField] private Color labelColor = Color.white;
        [SerializeField] private Color offLabelColor = new Color(0.37f, 0.29f, 0.28f, 1f);
        [Tooltip("On the yellow buy look.")]
        [SerializeField] private Color buyLabelColor = new Color(0.18f, 0.12f, 0.16f, 1f);
        [Tooltip("Font of the label on the yellow buy look.")]
        [SerializeField] private Material buyLabelLook;

        private Action onClick;
        private bool wired;
        private UiStates look;
        private bool chosen;
        private bool buying;

        public Button Button => button;
        public TMP_Text Label => label;

        /// <summary>Width of the picture the button shows instead of a label, in art pixels. 0 = it shows a label.</summary>
        public float PictureWidth => viewSign != null && viewSign.gameObject.activeSelf && viewSign.sprite != null ? viewSign.sprite.rect.width : 0f;

        /// <summary>The label is one sign ("✗"), not a word.</summary>
        public bool IsSign => label != null && label.text != null && label.text.Length == 1;

        /// <summary>Width of the label on one line (UI units).</summary>
        public float LabelWidth => label == null || string.IsNullOrEmpty(label.text) ? 0f : label.preferredWidth;

        public void Configure(Button btn, Image bg, TMP_Text text, UiPressNudge pressNudge, Material labelFont, Material offLabelFont,
            UiStates go, UiStates everyday, UiStates remove, UiStates open, UiStates big, Sprite off, Color text1, Color textOff,
            UiStates yellow, Color textBuy, Material buyLabelFont)
        {
            button = btn; background = bg; label = text; nudge = pressNudge; labelLook = labelFont; offLabelLook = offLabelFont;
            primary = go; secondary = everyday; danger = remove; accent = open; main = big; offSprite = off;
            labelColor = text1; offLabelColor = textOff;
            buy = yellow; buyLabelColor = textBuy; buyLabelLook = buyLabelFont;
        }

        public void ConfigureView(UiStates light, Image eye)
        {
            view = light; viewSign = eye;
        }

        /// <summary>A picture instead of the label, whatever the style.</summary>
        public void ConfigurePicture(Image picture)
        {
            viewSign = picture; alwaysPicture = true;
        }

        /// <summary>Shows the button with a label, style and click action. An empty label hides it.</summary>
        public UiButton Set(string text, Action click, bool interactable = true, UiButtonStyle style = UiButtonStyle.Primary)
        {
            bool show = !string.IsNullOrEmpty(text);
            if (gameObject.activeSelf != show) gameObject.SetActive(show);
            if (!show) return this;
            bool picture = viewSign != null && (alwaysPicture || (style == UiButtonStyle.View && view.IsSet));
            if (viewSign != null && viewSign.gameObject.activeSelf != picture) viewSign.gameObject.SetActive(picture);
            if (label != null) label.SetPictured(picture ? "" : text, faded: !interactable);
            onClick = click;
            WireOnce();
            look = LookFor(style);
            buying = style == UiButtonStyle.Buy && buy.IsSet;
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
                Color c = off ? offLabelColor : buying ? buyLabelColor : labelColor;
                if (label.color != c) label.color = c;
                Material m = off ? offLabelLook : buying && buyLabelLook != null ? buyLabelLook : labelLook;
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
                case UiButtonStyle.Buy: s = buy; break;
                case UiButtonStyle.View: s = view.IsSet && viewSign != null ? view : accent; break;
                default: s = primary; break;
            }
            return s.IsSet ? s : primary;
        }
    }
}
