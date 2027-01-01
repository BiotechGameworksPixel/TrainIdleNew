using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// One reusable list row (PF_UiListRow): icon on a plate, title, subtitle, optional bar, and on the right up to two
    /// buttons, a checkbox, or arrows with a value / slider. Used for wagons, cargo, contracts, stations, shop items
    /// and every setting. Everything is an object in the prefab; the code fills it in, makes room for what shows, and
    /// makes the row taller when its text needs more lines, so nothing is cut off.
    /// </summary>
    public sealed class UiListRow : MonoBehaviour, ILayoutElement, IUiTourTarget
    {
        [SerializeField] private Image frame;
        [SerializeField] private Image icon;
        [Tooltip("Plate behind the icon: shown and hidden with it.")]
        [SerializeField] private GameObject iconPlate;
        [Tooltip("Red exclamation mark over the top right corner, like on an app's icon: this needs the player. Takes no room.")]
        [SerializeField] private GameObject mark;
        [SerializeField] private RectTransform textArea;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text subtitle;
        [Tooltip("Stats at the right end, in the middle of the row's height. Only in PF_ContractRow.")]
        [SerializeField] private TMP_Text aside;
        [SerializeField] private UiBar bar;
        [SerializeField] private UiButton buttonA;
        [SerializeField] private UiButton buttonB;
        [SerializeField] private UiToggle toggle;
        [SerializeField] private UiStepper stepper;
        [Tooltip("The keys of an action. Only in PF_SettingsRow.")]
        [SerializeField] private UiKeyCaps keys;
        [Tooltip("Makes the whole row clickable when a click action is set.")]
        [SerializeField] private Button rowButton;
        [SerializeField] private UiHoverOutline hoverOutline;
        [Tooltip("Text that comes up when the mouse stays on the row.")]
        [SerializeField] private UiTooltipTarget tooltip;
        [Tooltip("Text that comes up when the mouse stays on the first button. Only in PF_FleetRow.")]
        [SerializeField] private UiTooltipTarget buttonTip;
        [Tooltip("Colour of a row that says something is wrong (SetAlert).")]
        [SerializeField] private Color alertColour = new Color32(0x9A, 0x1F, 0x1C, 0xFF);
        [Tooltip("Arrow at the right end of a row that opens something.")]
        [SerializeField] private Image openArrow;
        [Tooltip("Icon and texts: faded on a locked row. The buttons stay clear, you can still press them.")]
        [SerializeField] private CanvasGroup group;
        [SerializeField, Range(0.2f, 1f)] private float lockedAlpha = 0.65f;
        [SerializeField] private Sprite normalFrame;
        [SerializeField] private Sprite highlightFrame;
        [SerializeField] private Sprite normalArrow;
        [Tooltip("The arrow of the highlighted (open) row.")]
        [SerializeField] private Sprite highlightArrow;

        [Header("Sizes in UI units (the HUD builder fills them in for the kit's pixel size)")]
        [Tooltip("UI units per art pixel of the kit.")]
        [SerializeField] private float artPixel = 2f;
        [Tooltip("Lowest height of a row with an icon, a button or a bar. Rows with more text grow.")]
        [SerializeField] private float rowHeight = 60f;
        [Tooltip("Lowest height of a row that only has text, or text with a checkbox, arrows or a slider, or a lone title with buttons.")]
        [SerializeField] private float plainRowHeight = 46f;
        [SerializeField] private float titleHeight = 18f;
        [Tooltip("Room under the text for the bar, while the bar shows.")]
        [SerializeField] private float barRoom = 6f;
        [SerializeField] private float iconSlotWidth = 54f;
        [SerializeField] private float plainLeft = 12f;
        [Tooltip("Narrowest a button gets: alone in its row, and when two share it. Longer labels make it wider.")]
        [SerializeField] private float buttonWidth = 82f;
        [SerializeField] private float buttonWidthOfTwo = 60f;
        [SerializeField] private float buttonWidthMax = 124f;
        [SerializeField] private float toggleSlotWidth = 44f;
        [SerializeField] private float stepperSlotWidth = 226f;
        [SerializeField] private float arrowSlotWidth = 34f;
        [Tooltip("Room right of the keys, for the button that brings the default back.")]
        [SerializeField] private float keysSlotWidth = 52.5f;

        public void Configure(Image frameImg, Image iconImg, GameObject plate, RectTransform textRect, TMP_Text titleText, TMP_Text subtitleText,
            UiBar rowBar, UiButton a, UiButton b, UiToggle check, UiStepper arrows, Button whole, UiHoverOutline hover, Image arrow,
            CanvasGroup canvasGroup, Sprite normal, Sprite highlight, Sprite arrowNormal, Sprite arrowHighlight)
        {
            frame = frameImg; icon = iconImg; iconPlate = plate; textArea = textRect; title = titleText; subtitle = subtitleText;
            bar = rowBar; buttonA = a; buttonB = b; toggle = check; stepper = arrows; rowButton = whole; hoverOutline = hover; openArrow = arrow;
            group = canvasGroup; normalFrame = normal; highlightFrame = highlight; normalArrow = arrowNormal; highlightArrow = arrowHighlight;
        }

        /// <summary>Sizes that depend on the kit's pixel size and the text size (HUD builder).</summary>
        public void ConfigureSizes(float unitsPerArtPixel, float height, float plainHeight, float titleLine, float roomForBar,
            float iconSlot, float leftWithoutIcon, float toggleSlot, float stepperSlot, float arrowSlot)
        {
            artPixel = unitsPerArtPixel; rowHeight = height; plainRowHeight = plainHeight; titleHeight = titleLine; barRoom = roomForBar;
            iconSlotWidth = iconSlot; plainLeft = leftWithoutIcon;
            toggleSlotWidth = toggleSlot; stepperSlotWidth = stepperSlot; arrowSlotWidth = arrowSlot;
        }

        public void ConfigureAside(TMP_Text text) => aside = text;

        public void ConfigureMark(GameObject exclamation) => mark = exclamation;

        public void ConfigureKeys(UiKeyCaps caps, float slot)
        {
            keys = caps; keysSlotWidth = slot;
        }

        public void ConfigureTooltip(UiTooltipTarget target) => tooltip = target;

        public void ConfigureButtonTip(UiTooltipTarget target) => buttonTip = target;

        /// <summary>Narrowest button alone in its row, narrowest of two, and the widest a long label makes it.</summary>
        public void ConfigureButtons(float alone, float ofTwo, float widest)
        {
            buttonWidth = alone; buttonWidthOfTwo = ofTwo; buttonWidthMax = widest;
        }

        private bool iconSet, textSet, barSet, buttonASet, buttonBSet, stateSet, toggleSet, stepperSet, clickSet, tooltipSet, asideSet, markSet, buttonTipSet, alertSet, keysSet;
        private Action onRowClick;

        /// <summary>What the window's tour calls this row ("rest"). Null = the tour doesn't point at it.</summary>
        public string TourKey { get; private set; }

        public UiListRow SetKey(string key)
        {
            TourKey = key;
            return this;
        }

        private bool rowWired;

        /// <summary>
        /// Starts a refill. Parts not set before <see cref="EndFill"/> are reset then, so a button that stays
        /// visible is never hidden and re-shown (that would cancel a click in progress).
        /// </summary>
        public UiListRow BeginFill()
        {
            iconSet = textSet = barSet = buttonASet = buttonBSet = stateSet = toggleSet = stepperSet = clickSet = tooltipSet = asideSet = markSet = buttonTipSet = alertSet = keysSet = false;
            TourKey = null;
            return this;
        }

        public void EndFill()
        {
            if (!iconSet) SetIcon(null);
            if (!textSet) SetText("", null);
            if (!barSet) SetBar(-1f);
            if (!buttonASet) SetButtonA(null, null);
            if (!buttonBSet) SetButtonB(null, null);
            if (!toggleSet && toggle != null) toggle.Hide();
            if (!stepperSet && stepper != null) stepper.Hide();
            if (!clickSet) SetClick(null);
            if (!stateSet) SetState(false);
            if (!tooltipSet) SetTooltip(null);
            if (!asideSet) SetAside(null, 0f);
            if (!markSet) SetMark(false);
            if (!buttonTipSet) SetButtonTip(null);
            if (!alertSet) SetAlert(false);
            if (!keysSet && keys != null) keys.Hide();
            UpdateTextArea();
            RefreshHeight();
        }

        public UiListRow SetIcon(Sprite sprite)
        {
            iconSet = true;
            bool show = sprite != null;
            if (icon != null)
            {
                if (icon.gameObject.activeSelf != show) icon.gameObject.SetActive(show);
                if (icon.sprite != sprite) icon.sprite = sprite;
                icon.preserveAspect = true;
            }
            if (iconPlate != null && iconPlate.activeSelf != show) iconPlate.SetActive(show);
            return this;
        }

        /// <summary>The red exclamation mark over the top right corner. What is wrong stands in the window the row opens.</summary>
        public UiListRow SetMark(bool on)
        {
            markSet = true;
            if (mark != null && mark.activeSelf != on) mark.SetActive(on);
            return this;
        }

        public UiListRow SetText(string titleText, string subtitleText = null)
        {
            textSet = true;
            if (title != null) title.text = titleText ?? "";
            if (subtitle != null)
            {
                subtitle.SetStats(subtitleText);
                bool show = !string.IsNullOrEmpty(subtitleText);
                if (subtitle.gameObject.activeSelf != show) subtitle.gameObject.SetActive(show);
            }
            return this;
        }

        /// <summary>Font of the text at the right end; null when this row has none.</summary>
        public TMP_FontAsset AsideFont => aside != null ? aside.font : null;

        private float asideWidth;

        /// <summary>Stats at the right end: everything else stops before them.</summary>
        /// <param name="width">In font sizes.</param>
        public UiListRow SetAside(string text, float width)
        {
            asideSet = true;
            if (aside == null) return this;
            bool show = !string.IsNullOrEmpty(text);
            if (aside.gameObject.activeSelf != show) aside.gameObject.SetActive(show);
            aside.SetStats(text, roomOnTop: false);
            asideWidth = width;
            return this;
        }

        /// <summary>Comes up when the mouse stays on the row for a second (see <see cref="UiTooltip"/>). Null = none.</summary>
        public UiListRow SetTooltip(string text)
        {
            tooltipSet = true;
            if (tooltip != null) tooltip.Text = text;
            return this;
        }

        /// <summary>Comes up when the mouse stays on the first button. Null = none.</summary>
        public UiListRow SetButtonTip(string text)
        {
            buttonTipSet = true;
            if (buttonTip != null) buttonTip.Text = text;
            return this;
        }

        private bool alerting;
        private Color titleColour, subtitleColour;
        private TMP_FontAsset subtitleFont;
        private Material subtitleLook;

        /// <summary>Both texts red and in the bold font of the title: something is wrong.</summary>
        public UiListRow SetAlert(bool on)
        {
            alertSet = true;
            if (on == alerting || title == null || subtitle == null) return this;
            if (on)
            {
                titleColour = title.color;
                subtitleColour = subtitle.color;
                subtitleFont = subtitle.font;
                subtitleLook = subtitle.fontSharedMaterial;
            }
            alerting = on;
            title.color = on ? alertColour : titleColour;
            subtitle.color = on ? alertColour : subtitleColour;
            subtitle.font = on ? title.font : subtitleFont;
            subtitle.fontSharedMaterial = on ? title.fontSharedMaterial : subtitleLook;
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

        /// <param name="chosen">Stays pressed in: what it does is on already.</param>
        public UiListRow SetButtonA(string label, Action onClick, bool interactable = true, UiButtonStyle style = UiButtonStyle.Primary, bool chosen = false)
        {
            buttonASet = true;
            if (buttonA != null)
            {
                buttonA.Set(label, onClick, interactable, style);
                if (chosen) buttonA.SetChosen(true);
            }
            return this;
        }

        public UiListRow SetButtonB(string label, Action onClick, bool interactable = true, UiButtonStyle style = UiButtonStyle.Secondary)
        {
            buttonBSet = true;
            if (buttonB != null) buttonB.Set(label, onClick, interactable, style);
            return this;
        }

        /// <summary>A checkbox at the right end.</summary>
        public UiListRow SetToggle(bool on, Action onClick, bool interactable = true)
        {
            toggleSet = true;
            if (toggle != null) toggle.Set(on, onClick, interactable);
            return this;
        }

        /// <summary>Arrows around a value: "◀ 60 fps ▶".</summary>
        public UiListRow SetChoice(string value, Action previous, Action next, bool interactable = true)
        {
            stepperSet = true;
            if (stepper != null) stepper.SetChoice(value, previous, next, interactable);
            return this;
        }

        /// <summary>Arrows around a slider with <paramref name="count"/> stops.</summary>
        public UiListRow SetSlider(string value, int index, int count, Action<int> pick, bool interactable = true)
        {
            stepperSet = true;
            if (stepper != null) stepper.SetSlider(value, index, count, pick, interactable);
            return this;
        }

        /// <summary>Key caps near the right end; the button B beside them brings the default back. <paramref name="waiting"/>: the next key pressed counts.</summary>
        public UiListRow SetKeys(string[] labels, bool waiting, Action onClick)
        {
            keysSet = true;
            if (keys != null) keys.Set(labels, waiting, onClick);
            return this;
        }

        /// <summary>Clicking anywhere on the row. Null = not clickable.</summary>
        /// <param name="opens">Shows the arrow at its right end: the click opens something.</param>
        public UiListRow SetClick(Action onClick, bool opens = true)
        {
            clickSet = true;
            onRowClick = onClick;
            bool on = onClick != null;
            if (rowButton != null)
            {
                if (!rowWired)
                {
                    rowWired = true;
                    rowButton.onClick.AddListener(() => onRowClick?.Invoke());
                }
                if (rowButton.enabled != on) rowButton.enabled = on;
            }
            if (hoverOutline != null) hoverOutline.SetAllowed(on);
            if (openArrow != null && openArrow.gameObject.activeSelf != (on && opens)) openArrow.gameObject.SetActive(on && opens);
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
            if (openArrow != null)
            {
                Sprite a = highlighted && highlightArrow != null ? highlightArrow : normalArrow;
                if (a != null && openArrow.sprite != a) openArrow.sprite = a;
            }
            float alpha = dimmed ? lockedAlpha : 1f;
            if (group != null && !Mathf.Approximately(group.alpha, alpha)) group.alpha = alpha;
            if (frame != null && !Mathf.Approximately(frame.color.a, alpha)) frame.color = new Color(1f, 1f, 1f, alpha);
            return this;
        }

        /// <summary>
        /// The title runs over the buttons (they sit in the row's lower half); the subtitle and bar stop before them.
        /// Next to a checkbox, arrows or a slider everything stops before those. A lone title is centred, and so is a
        /// short text in a row without buttons (when the height is worked out).
        /// </summary>
        private void UpdateTextArea()
        {
            if (textArea == null) return;
            bool two = Active(buttonA) && Active(buttonB);
            float room = PlaceButton(buttonA, two, 0f, ref buttonAY);
            room += PlaceButton(buttonB, two, room, ref buttonBY);
            if (Active(keys)) room = 0f; // the keys' slot has room for the button
            bool beside = Active(aside);
            if (beside)
            {
                float w = Mathf.Ceil(asideWidth * aside.fontSize / artPixel) * artPixel;
                RectTransform a = aside.rectTransform;
                Vector2 size = new Vector2(w, 0f), pos = new Vector2(-(4f * artPixel + room), 0f);
                if (a.sizeDelta != size) a.sizeDelta = size;
                if (a.anchoredPosition != pos) a.anchoredPosition = pos;
                room += w + 4f * artPixel;
            }
            float side = Active(keys) ? keysSlotWidth + keys.Width : Active(stepper) ? stepperSlotWidth : Active(toggle) ? toggleSlotWidth
                : openArrow != null && openArrow.gameObject.activeSelf ? arrowSlotWidth : 0f;
            bool hasIcon = icon != null && icon.gameObject.activeSelf;
            textArea.offsetMin = new Vector2(hasIcon ? iconSlotWidth : plainLeft, textArea.offsetMin.y);
            textArea.offsetMax = new Vector2(-(4f * artPixel + side), textArea.offsetMax.y);

            bool alone = (subtitle == null || !subtitle.gameObject.activeSelf) && !Active(bar);
            if (title != null)
            {
                title.alignment = alone ? TextAlignmentOptions.Left : TextAlignmentOptions.TopLeft;
                RectTransform t = title.rectTransform;
                t.anchorMin = new Vector2(0f, alone ? 0f : 1f);
                t.offsetMin = new Vector2(0f, alone ? 0f : -titleHeight);
                t.offsetMax = new Vector2(alone || beside ? -room : 0f, 0f);
            }
            if (subtitle != null)
            {
                RectTransform s = subtitle.rectTransform;
                s.offsetMin = new Vector2(s.offsetMin.x, Active(bar) ? barRoom : 0f);
                s.offsetMax = new Vector2(-room, s.offsetMax.y);
            }
            if (bar != null)
            {
                RectTransform b = (RectTransform)bar.transform;
                b.offsetMax = new Vector2(-room, b.offsetMax.y);
            }
        }

        /// <summary>Sizes a button to its label and puts it left of what is already there. Returns the room it takes.</summary>
        private float PlaceButton(UiButton b, bool two, float taken, ref float ownY)
        {
            if (!Active(b)) return 0f;
            // Label plus 5 art pixels each side (a single sign gets a small square button, a picture 6 pixels each side), in steps of 4 so a ticking price doesn't make it twitch.
            float step = 4f * artPixel;
            float least = b.IsSign ? 16f * artPixel : two ? buttonWidthOfTwo : buttonWidth;
            float w = b.PictureWidth > 0f ? (b.PictureWidth + 12f) * artPixel : Mathf.Clamp(Mathf.Ceil((b.LabelWidth + 10f * artPixel) / step) * step, least, buttonWidthMax);
            RectTransform rt = (RectTransform)b.transform;
            Vector2 size = new Vector2(w, rt.sizeDelta.y), pos = new Vector2(-3f * artPixel - taken, 0f);
            if (float.IsNaN(ownY)) ownY = rt.anchoredPosition.y;
            pos.y = Active(aside) ? MiddleFor(size.y) : OnlyTitle ? Mathf.Round((plainRowHeight - size.y) * 0.5f / artPixel) * artPixel : ownY; // beside a lone title: in the middle
            if (rt.sizeDelta != size) rt.sizeDelta = size;
            if (rt.anchoredPosition != pos) rt.anchoredPosition = pos;
            return w + artPixel;
        }

        /// <summary>Lower edge of a button in the middle of the row.</summary>
        private float MiddleFor(float height) => Mathf.Round((preferredHeight - height) * 0.5f / artPixel) * artPixel;

        private float buttonAY = float.NaN, buttonBY = float.NaN; // where the prefab has them

        /// <summary>Nothing but a title, and maybe buttons: a low row.</summary>
        private bool OnlyTitle => !Active(subtitle) && !Active(bar) && (icon == null || !icon.gameObject.activeSelf);

        // ------------------------------------------------------------------ Height (asked for by the list's layout)

        private float needed;
        private string measuredTitle, measuredText, measuredAside;
        private float measuredRoom, measuredWidth, measuredLowest;
        private bool measuredBar, measuredMark;

        /// <summary>Lets the list lay out again when the text or the room for it changed.</summary>
        private void RefreshHeight()
        {
            string t = title != null ? title.text : null, s = Active(subtitle) ? subtitle.text : null;
            float r = subtitle != null && textArea != null ? textArea.offsetMin.x - textArea.offsetMax.x - subtitle.rectTransform.offsetMax.x : 0f;
            string beside = Active(aside) ? aside.text : null;
            bool marked = mark != null && mark.activeSelf;
            if (t == measuredTitle && s == measuredText && beside == measuredAside && Active(bar) == measuredBar && marked == measuredMark && Mathf.Approximately(r, measuredRoom)
                && Mathf.Approximately(LowestHeight, measuredLowest)) return;
            measuredLowest = LowestHeight;
            measuredBar = Active(bar);
            // The same entry only grows (until the list gets another width): a countdown in it doesn't make the list jump.
            // Losing or getting its second text or its mark is another kind of row: that one starts again.
            if (t != measuredTitle || (s == null) != (measuredText == null) || marked != measuredMark) needed = 0f;
            measuredMark = marked;
            measuredTitle = t;
            measuredText = s;
            measuredAside = beside;
            measuredRoom = r;
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
        }

        public void CalculateLayoutInputHorizontal() { }

        public void CalculateLayoutInputVertical()
        {
            float width = ((RectTransform)transform).rect.width;
            if (Mathf.Abs(width - measuredWidth) > 0.5f) needed = 0f;
            measuredWidth = width;

            float h = LowestHeight, text = 0f;
            if (Active(subtitle) && textArea != null)
            {
                RectTransform st = subtitle.rectTransform;
                text = 2f * textArea.offsetMin.y + st.offsetMin.y - st.offsetMax.y + subtitle.HeightFor(st.rect.width);
                // An even number of art pixels, so what is centred in the row stays on whole ones.
                h = Mathf.Max(h, Mathf.Ceil((text + 0.5f * artPixel) / (2f * artPixel)) * 2f * artPixel);
            }
            if (Active(aside)) // its plate goes a little over the text, and stays off the frame
                h = Mathf.Max(h, Mathf.Ceil((aside.HeightFor(aside.rectTransform.rect.width) + 6f * artPixel) / (2f * artPixel)) * 2f * artPixel);
            needed = Mathf.Max(needed, h);
            if (Active(aside) && Active(buttonA))
            {
                RectTransform b = (RectTransform)buttonA.transform;
                Vector2 middle = new Vector2(b.anchoredPosition.x, MiddleFor(b.sizeDelta.y));
                if (b.anchoredPosition != middle) b.anchoredPosition = middle;
            }
            if (textArea == null) return;

            // With nothing beside or under it, a short text sits in the middle of the row instead of at its top.
            bool free = text > 0f && !Active(bar) && !Active(buttonA) && !Active(buttonB);
            float down = free ? Mathf.Max(0f, Mathf.Floor((needed - text) * 0.5f / artPixel) * artPixel) : 0f;
            Vector2 top = new Vector2(textArea.offsetMax.x, -textArea.offsetMin.y - down);
            if (textArea.offsetMax != top) textArea.offsetMax = top;
        }

        private float LowestHeight =>
            (icon != null && icon.gameObject.activeSelf) || Active(bar) || ((Active(buttonA) || Active(buttonB)) && !OnlyTitle && !Active(keys)) ? rowHeight : plainRowHeight;

        public float minWidth => -1f;
        public float preferredWidth => -1f;
        public float flexibleWidth => -1f;
        public float minHeight => Mathf.Max(needed, LowestHeight);
        public float preferredHeight => Mathf.Max(needed, LowestHeight);
        public float flexibleHeight => 0f;
        public int layoutPriority => 2;

        private static bool Active(Component c) => c != null && c.gameObject.activeSelf;
    }
}
