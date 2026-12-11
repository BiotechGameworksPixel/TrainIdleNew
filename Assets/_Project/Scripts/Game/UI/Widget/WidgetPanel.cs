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
        Fleet
    }

    /// <summary>
    /// Base for the pop-up panels (PF_Panel_*): a framed window with a title tab, a close button and
    /// two <see cref="PanelColumn"/>s. Only one panel is open at a time; the open one refreshes itself
    /// a few times per second and whenever the HUD forwards a game event.
    /// </summary>
    public abstract class WidgetPanel : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Text titleText;
        [SerializeField] private UnityEngine.UI.Button closeButton;
        [SerializeField] protected PanelColumn left;
        [SerializeField] protected PanelColumn right;
        [SerializeField] private float refreshInterval = 0.5f;

        private float refreshTimer;

        public abstract WidgetPanelId Id { get; }
        public abstract string Title { get; }
        public bool IsOpen => gameObject.activeSelf;
        public RectTransform Rect => (RectTransform)transform;
        protected WidgetHudController Hud { get; private set; }

        public void Configure(UnityEngine.UI.Text title, UnityEngine.UI.Button close, PanelColumn leftColumn, PanelColumn rightColumn)
        {
            titleText = title; closeButton = close; left = leftColumn; right = rightColumn;
        }

        public void Initialize(WidgetHudController hud)
        {
            Hud = hud;
            if (titleText != null) titleText.text = Title;
            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(() => Hud?.ClosePanel());
            }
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

        private void Update()
        {
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer <= 0f) RefreshNow();
        }
    }
}
