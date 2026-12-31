using TMPro;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    public enum WidgetPanelId
    {
        None,
        Profile,
        Shop,
        Quests,
        Settings,
        Inventory,
        Train, // was a window of its own; opens the Fleet manager now (kept for saved numbers and the T key)
        Route,
        Research,
        Fleet,
        Map, // the big world map (plan train lines by clicking stations)
        Welcome, // what happened while the player was away
        Occurrence // a random occurrence waits for a decision
    }

    /// <summary>
    /// Base for the pop-up panels (PF_Panel_*): a framed window with a title tab, a close button and
    /// two <see cref="PanelColumn"/>s. Panels are movable windows: drag the header (<see cref="PanelDragHandle"/>),
    /// several can be open at once (Settings ▸ Panels), clicking one brings it to the front, Esc closes the top one.
    /// Open panels refresh a few times per second and whenever the HUD forwards a game event.
    /// Everything here is a normal object in the prefab: move, restyle or swap parts in the Editor; the code only
    /// fills in text and lists.
    /// </summary>
    public abstract class WidgetPanel : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private UnityEngine.UI.Button closeButton;
        [SerializeField] protected PanelColumn left;
        [SerializeField] protected PanelColumn right;
        [SerializeField] private float refreshInterval = 0.5f;
        [Tooltip("Header area you grab to move the panel (TrainIdle ▸ Scene ▸ Sync Scene With Game adds one).")]
        [SerializeField] private PanelDragHandle dragHandle;

        [Header("Tour (the i beside the close button)")]
        [SerializeField] private UnityEngine.UI.Button helpButton;
        [Tooltip("The steps the i goes through (Data/Tours). Their texts can be edited there.")]
        [SerializeField] private UiTourDef tour;

        [Header("Height (follows what is in the window)")]
        [Tooltip("The part under the title band. Empty: the window keeps the height it has in the prefab.")]
        [SerializeField] private RectTransform body;
        [Tooltip("Least and most height in UI units. More content than that scrolls.")]
        [SerializeField] private Vector2 heightRange;
        [Tooltip("UI units per art pixel: the height is a whole, even number of them.")]
        [SerializeField, Min(0.1f)] private float artPixel = 2.5f;

        private float refreshTimer;

        public abstract WidgetPanelId Id { get; }
        public abstract string Title { get; }
        public bool IsOpen => gameObject.activeSelf;
        public RectTransform Rect => (RectTransform)transform;
        public WidgetHudController Hud { get; private set; }
        /// <summary>Where the panel sits in the scene / prefab: "Reset panel positions" goes back here.</summary>
        public Vector2 DefaultPosition { get; private set; }
        /// <summary>Key for the saved position in settings.json.</summary>
        public string LayoutKey => Id.ToString();
        public PanelDragHandle DragHandle => dragHandle;

        public TMP_Text TitleText => titleText;

        public void Configure(TMP_Text title, UnityEngine.UI.Button close, PanelColumn leftColumn, PanelColumn rightColumn)
        {
            titleText = title; closeButton = close; left = leftColumn; right = rightColumn;
        }

        // ---- The tour (UiTour)

        public UnityEngine.UI.Button HelpButton => helpButton;
        public UiTourDef Tour => tour;
        public bool HasTour => helpButton != null && tour != null;

        public void ConfigureTour(UnityEngine.UI.Button button, UiTourDef steps)
        {
            helpButton = button; tour = steps;
        }

        private Sprite helpButtonFace;

        /// <summary>The i stays pressed in while the tour is on.</summary>
        public void TourShown(bool on)
        {
            if (helpButton == null || helpButton.image == null) return;
            if (helpButtonFace == null) helpButtonFace = helpButton.image.sprite;
            Sprite pressed = helpButton.spriteState.pressedSprite;
            helpButton.image.sprite = on && pressed != null ? pressed : helpButtonFace;
        }

        private void ToggleTour()
        {
            UiTour view = Hud != null ? Hud.Tour : null;
            if (view == null) return;
            if (view.Panel == this) view.End();
            else view.Begin(this);
        }

        /// <summary>Tab or page that is open, by its label. Null = the window has none.</summary>
        public virtual string TourTab { get => null; set { } }

        /// <summary>Called before a step shows: a window can open what the step is about.</summary>
        public virtual void PrepareTourStep(string target) { }

        /// <summary>Finds what a step points at: a path in the window, or "@name" of something made by the game, with a path in it. Null = not there now.</summary>
        public RectTransform FindTourTarget(string where)
        {
            if (string.IsNullOrEmpty(where)) return null;
            Transform found = transform;
            string path = where;
            if (where[0] == '@')
            {
                int cut = where.IndexOf('/');
                found = TourObject(cut < 0 ? where.Substring(1) : where.Substring(1, cut - 1));
                path = cut < 0 ? null : where.Substring(cut + 1);
            }
            if (found != null && path != null) found = found.Find(path);
            return found != null && found.gameObject.activeInHierarchy ? found as RectTransform : null;
        }

        /// <summary>The first row or card that shows and goes by this name (<see cref="IUiTourTarget"/>).</summary>
        protected virtual Transform TourObject(string key)
        {
            foreach (IUiTourTarget t in GetComponentsInChildren<IUiTourTarget>(false))
                if (t.TourKey == key) return ((Component)t).transform;
            return null;
        }

        /// <summary>Scrolls a list so far that the target is in view.</summary>
        public virtual void RevealTourTarget(RectTransform target)
        {
            if (target.GetComponentInParent<IUiTourTarget>() is Component whole) target = (RectTransform)whole.transform; // the row, not only its button
            UnityEngine.UI.ScrollRect scroll = target.parent != null ? target.parent.GetComponentInParent<UnityEngine.UI.ScrollRect>() : null;
            if (scroll == null || scroll.content == null || !target.IsChildOf(scroll.content)) return;
            RectTransform view = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            Bounds b = RectTransformUtility.CalculateRelativeRectTransformBounds(view, target);
            Rect v = view.rect;
            Vector2 move = Vector2.zero;
            if (scroll.vertical) move.y = b.max.y > v.yMax || b.size.y > v.height ? v.yMax - b.max.y : b.min.y < v.yMin ? v.yMin - b.min.y : 0f;
            if (scroll.horizontal) move.x = b.min.x < v.xMin || b.size.x > v.width ? v.xMin - b.min.x : b.max.x > v.xMax ? v.xMax - b.max.x : 0f;
            if (move == Vector2.zero) return;
            scroll.StopMovement();
            scroll.content.anchoredPosition += move;
        }

        public void Initialize(WidgetHudController hud)
        {
            Hud = hud;
            DefaultPosition = Rect.anchoredPosition;
            if (dragHandle == null) dragHandle = GetComponentInChildren<PanelDragHandle>(true);
            // The title text in the prefab wins (edit it there); the code name is only a fallback for an empty label.
            if (titleText != null && string.IsNullOrEmpty(titleText.text)) titleText.text = Title;
            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(() => Hud?.ClosePanel(this));
            }
            if (helpButton != null)
            {
                helpButton.onClick.RemoveAllListeners();
                helpButton.onClick.AddListener(() => ToggleTour());
            }
        }

        public void Open()
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            OnOpened();
            RefreshNow();
            FitNow(false);
        }

        public void Close()
        {
            OnClosed();
            if (Hud != null && Hud.Tour != null && Hud.Tour.Panel == this) Hud.Tour.End();
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        // ---- Height: as high as its lists need, within heightRange

        public bool FitsContent => body != null && heightRange.y > 0f;
        public Vector2 HeightRange => heightRange;

        public void ConfigureHeight(RectTransform content, Vector2 range, float unitsPerArtPixel)
        {
            body = content; heightRange = range; artPixel = unitsPerArtPixel;
        }

        /// <summary>A list has to get this much shorter (art pixels) before an open window follows: a text that loses a line doesn't move it.</summary>
        private const float ShrinkAfter = 20f;

        private PanelColumn[] columns;
        private UiScrollbar[] scrollbars;
        private float restY;

        /// <summary>The spot the window was put on: it doesn't reach further down than this by itself.</summary>
        public void RestHere() => restY = Rect.anchoredPosition.y;

        /// <summary>
        /// Takes the exact height at once: for a window that opens or goes to another tab. <paramref name="keepTop"/>: the
        /// title and the tabs stay where they are, the lower edge moves.
        /// </summary>
        protected void FitNow(bool keepTop = true)
        {
            if (!FitsContent || !gameObject.activeInHierarchy) return;
            if (scrollbars == null) scrollbars = GetComponentsInChildren<UiScrollbar>(true);
            // A scrollbar that comes or goes changes the width of the rows and so their height: a few rounds settle it.
            for (int i = 0; i < 4; i++)
            {
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(body);
                foreach (PanelColumn c in Columns) c.LayOutRows();
                float want = WantedHeight();
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(body);
                want = WantedHeight();
                bool same = Mathf.Abs(want - Rect.rect.height) < 0.5f;
                if (!same) SetHeight(want, keepTop);
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(body);
                foreach (UiScrollbar s in scrollbars)
                    if (s != null && s.isActiveAndEnabled) s.Refresh();
                if (same && i > 0) break;
            }
        }

        private PanelColumn[] Columns => columns ?? (columns = GetComponentsInChildren<PanelColumn>(true));

        private float WantedHeight()
        {
            foreach (PanelColumn c in Columns) c.AskForRoom();
            float around = Rect.rect.height - body.rect.height, step = 2f * artPixel;
            float h = Mathf.Ceil((UnityEngine.UI.LayoutUtility.GetPreferredHeight(body) + around) / step - 0.01f) * step;
            return Mathf.Clamp(h, heightRange.x, heightRange.y);
        }

        private void SetHeight(float height, bool keepTop)
        {
            RectTransform rt = Rect;
            float grow = height - rt.rect.height;
            Vector2 pos = rt.anchoredPosition;
            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            if (!keepTop) return;
            float y = pos.y - grow * (1f - rt.pivot.y);
            rt.anchoredPosition = new Vector2(pos.x, Mathf.Max(y, Mathf.Min(pos.y, restY)));
            Hud?.PanelResized(this);
        }

        private void FollowContent()
        {
            if (!FitsContent || (Hud != null && Hud.IsDraggingPanel(this))) return;
            float want = WantedHeight(), have = Rect.rect.height;
            if (want > have + 0.5f || want < have - ShrinkAfter * artPixel) SetHeight(want, true);
        }

        public void RefreshNow()
        {
            refreshTimer = refreshInterval;
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet == null || ctx.Fleet.Trains.Count == 0) return;
            Refresh(ctx, ctx.Fleet.GetSelectedTrain());
        }

        protected virtual void OnOpened() { }
        protected virtual void OnClosed() { }

        /// <summary>Redraws the panel for the selected train (train rail ▸ switch train).</summary>
        protected abstract void Refresh(GameContext ctx, TrainState train);

        protected void Toast(string message) => Hud?.ShowToast(message);

        // ---- "Sure?": a button for something that can't be undone wants a second click within a few seconds

        private const float SureSeconds = 4f;
        private string sureAbout;
        private float sureUntil;

        /// <summary>True while the button for <paramref name="what"/> waits for its second click (label it "Sure?").</summary>
        protected bool IsAsking(string what) => sureAbout == what && Time.unscaledTime < sureUntil;

        /// <summary>Call on click: false on the first click (the button now asks), true on the second.</summary>
        protected bool Sure(string what)
        {
            if (IsAsking(what))
            {
                sureAbout = null;
                return true;
            }
            sureAbout = what;
            sureUntil = Time.unscaledTime + SureSeconds;
            RefreshNow();
            return false;
        }

        private void Update()
        {
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer <= 0f) RefreshNow();
            FollowContent();
        }
    }
}
