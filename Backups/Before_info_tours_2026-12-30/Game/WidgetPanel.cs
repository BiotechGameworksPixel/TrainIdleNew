using TMPro;
using TrainIdle.Core;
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
        Train,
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

        [Header("Help (the i beside the close button)")]
        [SerializeField] private UnityEngine.UI.Button helpButton;
        [Tooltip("Page that takes the place of the window's contents. Its texts are normal objects: edit, add or remove topics in the prefab.")]
        [SerializeField] private GameObject helpPage;
        [SerializeField] private UiButton helpBackButton;
        [Tooltip("Hidden while the help shows.")]
        [SerializeField] private GameObject[] helpHides = new GameObject[0];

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

        public void ConfigureHelp(UnityEngine.UI.Button button, GameObject page, UiButton back, GameObject[] hides)
        {
            helpButton = button; helpPage = page; helpBackButton = back; helpHides = hides;
        }

        public bool HasHelp => helpButton != null && helpPage != null;
        public bool IsHelpOpen => helpPage != null && helpPage.activeSelf;
        public GameObject HelpPage => helpPage;

        private Sprite helpButtonFace;

        /// <summary>Shows the window's little tutorial instead of its contents, or the contents again.</summary>
        public void ShowHelp(bool show)
        {
            if (!SetHelp(show)) return;
            if (!show) RefreshNow();
        }

        private bool SetHelp(bool show)
        {
            if (helpPage == null || helpPage.activeSelf == show) return false;
            helpPage.SetActive(show);
            foreach (GameObject o in helpHides)
                if (o != null) o.SetActive(!show);
            // The i stays pressed in while its page shows.
            if (helpButton != null && helpButton.image != null)
            {
                if (helpButtonFace == null) helpButtonFace = helpButton.image.sprite;
                Sprite pressed = helpButton.spriteState.pressedSprite;
                helpButton.image.sprite = show && pressed != null ? pressed : helpButtonFace;
            }
            return true;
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
                helpButton.onClick.AddListener(() => ShowHelp(!IsHelpOpen));
            }
            if (helpBackButton != null) helpBackButton.Set("Got it", () => ShowHelp(false), true, UiButtonStyle.Main);
        }

        public void Open()
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            OnOpened();
            RefreshNow();
        }

        public void Close()
        {
            OnClosed();
            SetHelp(false);
            if (gameObject.activeSelf) gameObject.SetActive(false);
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
            if (refreshTimer <= 0f && !IsHelpOpen) RefreshNow();
        }
    }
}
