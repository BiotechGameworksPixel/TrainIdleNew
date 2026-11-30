using System;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// One reusable list row (PF_UiListRow): icon, title, subtitle, optional bar and up to two buttons.
    /// Used for wagons, cargo, storage, contracts, stations and shop items.
    /// </summary>
    public sealed class UiListRow : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Image frame;
        [SerializeField] private UnityEngine.UI.Image icon;
        [SerializeField] private RectTransform textArea;
        [SerializeField] private UnityEngine.UI.Text title;
        [SerializeField] private UnityEngine.UI.Text subtitle;
        [SerializeField] private UiBar bar;
        [SerializeField] private UiButton buttonA;
        [SerializeField] private UiButton buttonB;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private Sprite normalFrame;
        [SerializeField] private Sprite highlightFrame;
        [SerializeField] private float buttonSlotWidth = 78f;
        [SerializeField] private float iconSlotWidth = 40f;

        public void Configure(UnityEngine.UI.Image frameImg, UnityEngine.UI.Image iconImg, RectTransform textRect,
            UnityEngine.UI.Text titleText, UnityEngine.UI.Text subtitleText, UiBar rowBar,
            UiButton a, UiButton b, CanvasGroup canvasGroup, Sprite normal, Sprite highlight)
        {
            frame = frameImg; icon = iconImg; textArea = textRect; title = titleText; subtitle = subtitleText;
            bar = rowBar; buttonA = a; buttonB = b; group = canvasGroup;
            normalFrame = normal; highlightFrame = highlight;
        }

        private bool iconSet, textSet, barSet, buttonASet, buttonBSet, stateSet;

        /// <summary>
        /// Starts a refill. Parts not set before <see cref="EndFill"/> are reset then, so a button that stays
        /// visible is never hidden and re-shown (that would cancel a click in progress).
        /// </summary>
        public UiListRow BeginFill()
        {
            iconSet = textSet = barSet = buttonASet = buttonBSet = stateSet = false;
            return this;
        }

        public void EndFill()
        {
            if (!iconSet) SetIcon(null);
            if (!textSet) SetText("", null);
            if (!barSet) SetBar(-1f);
            if (!buttonASet) SetButtonA(null, null);
            if (!buttonBSet) SetButtonB(null, null);
            if (!stateSet) SetState(false);
            UpdateTextArea();
        }

        public UiListRow SetIcon(Sprite sprite)
        {
            iconSet = true;
            if (icon != null)
            {
                bool show = sprite != null;
                if (icon.gameObject.activeSelf != show) icon.gameObject.SetActive(show);
                icon.sprite = sprite;
                icon.preserveAspect = true;
            }
            UpdateTextArea();
            return this;
        }

        public UiListRow SetText(string titleText, string subtitleText = null)
        {
            textSet = true;
            if (title != null) title.text = titleText ?? "";
            if (subtitle != null)
            {
                subtitle.text = subtitleText ?? "";
                bool show = !string.IsNullOrEmpty(subtitleText);
                if (subtitle.gameObject.activeSelf != show) subtitle.gameObject.SetActive(show);
            }
            return this;
        }

        /// <summary>Bar fill 0..1; negative hides the bar.</summary>
        public UiListRow SetBar(float value01)
        {
            barSet = true;
            if (bar == null) return this;
            bool show = value01 >= 0f;
            if (bar.gameObject.activeSelf != show) bar.gameObject.SetActive(show);
            if (show) bar.SetValue(value01);
            return this;
        }

        public UiListRow SetButtonA(string label, Action onClick, bool interactable = true, UiButtonStyle style = UiButtonStyle.Primary)
        {
            buttonASet = true;
            if (buttonA != null) buttonA.Set(label, onClick, interactable, style);
            UpdateTextArea();
            return this;
        }

        public UiListRow SetButtonB(string label, Action onClick, bool interactable = true, UiButtonStyle style = UiButtonStyle.Secondary)
        {
            buttonBSet = true;
            if (buttonB != null) buttonB.Set(label, onClick, interactable, style);
            UpdateTextArea();
            return this;
        }

        /// <summary>Highlight (e.g. ready to claim, new station) and dimming (locked).</summary>
        public UiListRow SetState(bool highlighted, bool dimmed = false)
        {
            stateSet = true;
            if (frame != null)
            {
                Sprite s = highlighted && highlightFrame != null ? highlightFrame : normalFrame;
                if (s != null && frame.sprite != s) frame.sprite = s;
            }
            if (group != null) group.alpha = dimmed ? 0.55f : 1f;
            return this;
        }

        /// <summary>Lets the title use the space of hidden buttons / a missing icon.</summary>
        private void UpdateTextArea()
        {
            if (textArea == null) return;
            int buttons = 0;
            if (buttonA != null && buttonA.gameObject.activeSelf) buttons++;
            if (buttonB != null && buttonB.gameObject.activeSelf) buttons++;
            bool hasIcon = icon != null && icon.gameObject.activeSelf;
            textArea.offsetMin = new Vector2(hasIcon ? iconSlotWidth + 6f : 8f, textArea.offsetMin.y);
            textArea.offsetMax = new Vector2(-(6f + buttons * buttonSlotWidth), textArea.offsetMax.y);
        }
    }
}
