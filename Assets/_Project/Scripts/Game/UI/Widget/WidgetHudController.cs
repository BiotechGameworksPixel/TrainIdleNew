using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Drives the widget HUD laid out as: left rail (Profile, Shop, Quests, Settings) | bottom train strip |
    /// train rail (Inventory, Train &amp; Upgrades, Fleet (+ next-line arrow), Research) | control panel | always-open map device.
    /// Opens one pop-up panel at a time, shows the money tab on the map, rail badges and a feedback toast,
    /// and tells <see cref="DesktopWidgetWindow"/> which rects are clickable.
    /// Built by TrainIdle ▸ UI ▸ Rebuild Widget UI; every reference is editable in the Inspector.
    /// </summary>
    public sealed class WidgetHudController : MonoBehaviour
    {
        [Header("Scene views")]
        [SerializeField] private GameObject simulatedDesktopBackdrop;
        [SerializeField] private BottomStripWorldView bottomStrip;
        [SerializeField] private MiniMapWidgetView miniMap;

        [Header("Rails & map")]
        [SerializeField] private List<WidgetRailButton> railButtons = new List<WidgetRailButton>();
        [SerializeField] private UnityEngine.UI.Button mapRouteButton;

        [Header("Panels (one open at a time)")]
        [SerializeField] private List<WidgetPanel> panels = new List<WidgetPanel>();

        [Header("Feedback toast")]
        [SerializeField] private RectTransform toastRect;
        [SerializeField] private CanvasGroup toastGroup;
        [SerializeField] private UnityEngine.UI.Text toastText;
        [SerializeField] private float toastSeconds = 4.5f;
        [SerializeField] private Vector2 toastRestPosition = new Vector2(-241f, 244f);

        [Header("Click-through: rects that take mouse input in the desktop overlay")]
        [SerializeField] private List<RectTransform> hitRegions = new List<RectTransform>();

        private WidgetPanel openPanel;
        private float toastTimer;
        private float statusTimer;

        public BottomStripWorldView BottomStrip => bottomStrip;
        public WidgetPanelId OpenPanelId => openPanel != null ? openPanel.Id : WidgetPanelId.None;

        public void Configure(GameObject backdrop, BottomStripWorldView strip, MiniMapWidgetView map,
            List<WidgetRailButton> rails, UnityEngine.UI.Button routeButton, List<WidgetPanel> panelList,
            RectTransform toast, CanvasGroup toastCanvasGroup, UnityEngine.UI.Text toastLabel, Vector2 toastRest,
            List<RectTransform> regions)
        {
            simulatedDesktopBackdrop = backdrop; bottomStrip = strip; miniMap = map;
            railButtons = rails ?? new List<WidgetRailButton>(); mapRouteButton = routeButton;
            panels = panelList ?? new List<WidgetPanel>();
            toastRect = toast; toastGroup = toastCanvasGroup; toastText = toastLabel; toastRestPosition = toastRest;
            hitRegions = regions ?? new List<RectTransform>();
        }

        private void Start()
        {
            DesktopWidgetWindow window = DesktopWidgetWindow.Instance;
            if (window != null)
            {
                if (simulatedDesktopBackdrop != null) window.SetSimulatedDesktopBackdrop(simulatedDesktopBackdrop);
                List<RectTransform> regions = new List<RectTransform>(hitRegions);
                foreach (WidgetPanel p in panels)
                    if (p != null) regions.Add(p.Rect);
                WindowControls controls = GetComponentInChildren<WindowControls>(true);
                if (controls != null) window.SetAlwaysInteractiveRegions(new[] { controls.Rect });
                window.SetHitRegions(regions);
            }

            foreach (WidgetPanel p in panels)
            {
                if (p == null) continue;
                p.Initialize(this);
                p.Close();
            }

            foreach (WidgetRailButton rb in railButtons)
            {
                if (rb == null || rb.Button == null) continue;
                WidgetPanelId id = rb.Panel;
                rb.Button.onClick.RemoveAllListeners();
                if (rb.CycleButton != null)
                {
                    rb.CycleButton.onClick.RemoveAllListeners();
                    rb.CycleButton.onClick.AddListener(() => GameContext.Current?.Fleet.SelectNextTrain());
                }
                if (rb.Action == WidgetRailAction.NextTrain)
                    rb.Button.onClick.AddListener(() => GameContext.Current?.Fleet.SelectNextTrain());
                else if (id != WidgetPanelId.None)
                    rb.Button.onClick.AddListener(() => TogglePanel(id));
                else
                    rb.Button.interactable = false;
                rb.SetBadge(null);
            }

            if (mapRouteButton != null)
            {
                mapRouteButton.onClick.RemoveAllListeners();
                mapRouteButton.onClick.AddListener(() => TogglePanel(WidgetPanelId.Route));
            }

            if (miniMap != null)
                miniMap.BindRuntimeCallbacks(() => TogglePanel(WidgetPanelId.Profile), OnStationPinClicked);

            SetToastVisible(false);
            RefreshRailStates();
            RefreshStatus();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<FleetChanged>(OnFleetChanged);
            EventBus.Subscribe<InventoryChanged>(OnInventoryChanged);
            EventBus.Subscribe<QuestsChanged>(OnQuestsChanged);
            EventBus.Subscribe<TravelEventChanged>(OnTravelEventChanged);
            EventBus.Subscribe<TrainArrived>(OnTrainArrived);
            EventBus.Subscribe<GroundPickupCollected>(OnGroundPickupCollected);
            EventBus.Subscribe<GameEvents.OfflineProgressApplied>(OnOfflineApplied);
            EventBus.Subscribe<StationUnlocked>(OnStationUnlocked);
            EventBus.Subscribe<SelectedTrainChanged>(OnSelectedTrainChanged);
            EventBus.Subscribe<TechResearched>(OnTechResearched);
            EventBus.Subscribe<TrainSetUnlocked>(OnSetUnlocked);
            EventBus.Subscribe<ResearchChanged>(OnResearchChanged);
            EventBus.Subscribe<ManagerLevelUp>(OnManagerLevelUp);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<FleetChanged>(OnFleetChanged);
            EventBus.Unsubscribe<InventoryChanged>(OnInventoryChanged);
            EventBus.Unsubscribe<QuestsChanged>(OnQuestsChanged);
            EventBus.Unsubscribe<TravelEventChanged>(OnTravelEventChanged);
            EventBus.Unsubscribe<TrainArrived>(OnTrainArrived);
            EventBus.Unsubscribe<GroundPickupCollected>(OnGroundPickupCollected);
            EventBus.Unsubscribe<GameEvents.OfflineProgressApplied>(OnOfflineApplied);
            EventBus.Unsubscribe<StationUnlocked>(OnStationUnlocked);
            EventBus.Unsubscribe<SelectedTrainChanged>(OnSelectedTrainChanged);
            EventBus.Unsubscribe<TechResearched>(OnTechResearched);
            EventBus.Unsubscribe<TrainSetUnlocked>(OnSetUnlocked);
            EventBus.Unsubscribe<ResearchChanged>(OnResearchChanged);
            EventBus.Unsubscribe<ManagerLevelUp>(OnManagerLevelUp);
        }

        private void OnManagerLevelUp(ManagerLevelUp e)
        {
            ShowToast($"Manager Lv.{e.Level} — {e.Title}!{(string.IsNullOrEmpty(e.Rewards) ? "" : $" {e.Rewards}")}");
            RefreshOpenPanel();
        }

        private void OnResearchChanged(ResearchChanged e)
        {
            if (e.Completed) ShowToast($"Research complete: {e.Title}!");
            RefreshOpenPanel();
        }

        /// <summary>Opens the Research panel on the box of this model (Shop "Research" buttons use it).</summary>
        public void OpenResearchFor(GameDefinition item)
        {
            TechTreePanel research = GetPanel<TechTreePanel>();
            if (research == null) return;
            research.Focus(item);
            OpenPanel(WidgetPanelId.Research);
        }

        private void OnSelectedTrainChanged(SelectedTrainChanged e)
        {
            GameContext ctx = GameContext.Current;
            TrainState t = ctx?.Fleet.GetTrain(e.TrainId);
            if (t != null && ctx.Fleet.Trains.Count > 1)
            {
                LocomotiveDef loco = ctx.Fleet.GetLocomotive(t);
                ShowToast($"Now showing {t.name}{(loco != null ? $" ({loco.DisplayName})" : "")}.");
            }
            RefreshOpenPanel();
            RefreshStatus();
        }

        private void OnTechResearched(TechResearched _) => RefreshOpenPanel();

        private void OnSetUnlocked(TrainSetUnlocked e)
        {
            GameContext ctx = GameContext.Current;
            TrainSetDef set = null;
            ctx?.Definitions?.TryGet(e.SetId, out set);
            ShowToast($"{(set != null ? set.DisplayName : "A new set")} unlocked! Craft its locomotive in the Shop to start a new line.");
        }

        // ---- Panels ----

        public T GetPanel<T>() where T : WidgetPanel
        {
            foreach (WidgetPanel p in panels)
                if (p is T t) return t;
            return null;
        }

        public WidgetPanel GetPanel(WidgetPanelId id)
        {
            foreach (WidgetPanel p in panels)
                if (p != null && p.Id == id) return p;
            return null;
        }

        public void TogglePanel(WidgetPanelId id)
        {
            if (openPanel != null && openPanel.Id == id) ClosePanel();
            else OpenPanel(id);
        }

        public void OpenPanel(WidgetPanelId id)
        {
            WidgetPanel next = GetPanel(id);
            if (next == null) return;
            DesktopWidgetWindow.Instance?.NoteActivity();
            if (openPanel != null && openPanel != next) openPanel.Close();
            openPanel = next;
            openPanel.transform.SetAsLastSibling();
            openPanel.Open();
            RefreshRailStates();
            PlaceToast();
        }

        public void ClosePanel()
        {
            if (openPanel != null) openPanel.Close();
            openPanel = null;
            RefreshRailStates();
            PlaceToast();
        }

        private void RefreshOpenPanel()
        {
            if (openPanel != null) openPanel.RefreshNow();
        }

        private void RefreshRailStates()
        {
            WidgetPanelId current = OpenPanelId;
            foreach (WidgetRailButton rb in railButtons)
                if (rb != null) rb.SetActive(rb.Panel != WidgetPanelId.None && rb.Panel == current);
        }

        private void OnStationPinClicked(StationDef station)
        {
            RoutePanel route = GetPanel<RoutePanel>();
            if (route == null) return;
            if (!route.IsOpen) OpenPanel(WidgetPanelId.Route);
            route.AddDraftStop(station);
        }

        // ---- Toast ----

        public void ShowToast(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            DesktopWidgetWindow.Instance?.NotifyFromGame(message);
            WidgetSettings settings = WidgetSettingsStore.Current;
            if (!settings.toasts || toastText == null) return;
            toastText.text = message;
            toastTimer = settings.toastSeconds > 0f ? settings.toastSeconds : toastSeconds;
            PlaceToast();
            SetToastVisible(true);
        }

        /// <summary>Sits just above the open panel, or above the train strip when no panel is open.</summary>
        private void PlaceToast()
        {
            if (toastRect == null) return;
            if (openPanel != null)
            {
                Vector3[] corners = new Vector3[4];
                openPanel.Rect.GetWorldCorners(corners);
                toastRect.position = (corners[1] + corners[2]) * 0.5f;
                toastRect.anchoredPosition += new Vector2(0f, 6f);
            }
            else
            {
                toastRect.anchoredPosition = toastRestPosition;
            }
            toastRect.SetAsLastSibling();
        }

        private void SetToastVisible(bool visible)
        {
            if (toastGroup != null) toastGroup.alpha = visible ? 1f : 0f;
            if (toastRect != null && toastRect.gameObject.activeSelf != visible) toastRect.gameObject.SetActive(visible);
        }

        // ---- Live status ----

        private void Update()
        {
            // An open panel counts as "using the widget": full frame rate, no idle fade.
            if (openPanel != null) DesktopWidgetWindow.Instance?.NoteActivity();
            if (toastTimer > 0f)
            {
                toastTimer -= Time.unscaledDeltaTime;
                if (toastGroup != null) toastGroup.alpha = Mathf.Clamp01(toastTimer / 0.6f);
                if (toastTimer <= 0f) SetToastVisible(false);
            }

            statusTimer -= Time.unscaledDeltaTime;
            if (statusTimer <= 0f)
            {
                statusTimer = 0.25f;
                RefreshStatus();
            }
        }

        /// <summary>Money tab on the map and the rail badges.</summary>
        private void RefreshStatus()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet == null || ctx.Fleet.Trains.Count == 0) return;
            TrainState train = ctx.Fleet.GetSelectedTrain();
            int trainCount = ctx.Fleet.Trains.Count;
            int trainIndex = Mathf.Max(0, IndexOfTrain(ctx, train)) + 1;

            if (miniMap != null)
            {
                BigNumber gross = BigNumber.Zero;
                BigNumber wear = BigNumber.Zero;
                foreach (TrainState t in ctx.Fleet.Trains)
                {
                    gross += ctx.Fleet.EstimateIncomePerMinute(t);
                    wear += ctx.Fleet.EstimateMaintenanceCostPerMinute(t);
                }
                BigNumber net = gross > wear ? gross - wear : BigNumber.Zero;
                miniMap.SetTabText(trainCount > 1
                    ? $"{train.name}  •  ${ctx.Wallet.Money}  +${net}/m"
                    : $"${ctx.Wallet.Money}   +${net}/m");
            }

            ActiveGroundPickup pickup = ctx.Encounters != null ? ctx.Encounters.CurrentPickup : default;
            ActiveTravelEvent ev = ctx.Encounters != null ? ctx.Encounters.CurrentEvent : default;
            int claimable = ctx.Quests != null ? ctx.Quests.CountClaimableQuests() : 0;

            TrainStats stats = ctx.Fleet.GetStats(train);
            bool overloaded = ctx.Inventory != null &&
                ctx.Inventory.GetTrainTotalWeight(train) > Mathf.Max(0f, stats.CargoCapacity) + 1e-3f;
            float worn = ctx.Balance != null ? ctx.Balance.wornThreshold : 0.75f;

            foreach (WidgetRailButton rb in railButtons)
            {
                if (rb == null) continue;
                if (rb.Action == WidgetRailAction.NextTrain)
                {
                    rb.SetBadge(trainCount > 1 ? $"{trainIndex}/{trainCount}" : null);
                    if (rb.Button != null) rb.Button.interactable = trainCount > 1;
                    continue;
                }
                rb.ShowCycleButton(trainCount > 1);
                switch (rb.Panel)
                {
                    case WidgetPanelId.Quests:
                        rb.SetBadge(ev.IsActive ? "!" : (claimable > 0 ? claimable.ToString() : null));
                        break;
                    case WidgetPanelId.Inventory:
                        rb.SetBadge(pickup.IsActive || overloaded ? "!" : null);
                        break;
                    case WidgetPanelId.Train:
                        rb.SetBadge(train.condition < worn ? "!" : null);
                        break;
                    case WidgetPanelId.Research:
                        rb.SetBadge(ResearchIdle(ctx) ? "!" : null);
                        break;
                    case WidgetPanelId.Fleet:
                    {
                        int urgent = TrainAttentionRules.CountUrgent(ctx);
                        DesktopWidgetWindow.Instance?.ReportAttention(urgent);
                        rb.SetBadge(urgent > 0 ? $"!{urgent}" : (trainCount > 1 ? $"{trainIndex}/{trainCount}" : null));
                        break;
                    }
                    default:
                        rb.SetBadge(null);
                        break;
                }
            }
        }

        /// <summary>True when a research slot is free and something can be researched (cost aside).</summary>
        private static bool ResearchIdle(GameContext ctx)
        {
            TechTreeManager tech = ctx.Tech;
            if (tech == null || tech.FreeResearchSlots <= 0) return false;
            foreach (TechTreeDef t in tech.Trees)
                foreach (TechSlot s in t.Slots)
                    if (s != null && tech.GetSlotState(t, s) == TechSlotState.Available) return true;
            return false;
        }

        private static int IndexOfTrain(GameContext ctx, TrainState train)
        {
            for (int i = 0; i < ctx.Fleet.Trains.Count; i++)
                if (ctx.Fleet.Trains[i] == train) return i;
            return -1;
        }

        // ---- Events ----

        private void OnFleetChanged(FleetChanged _) => RefreshOpenPanel();
        private void OnInventoryChanged(InventoryChanged _) => RefreshOpenPanel();
        private void OnQuestsChanged(QuestsChanged _) => RefreshOpenPanel();
        private void OnTravelEventChanged(TravelEventChanged _) => RefreshOpenPanel();
        private void OnTrainArrived(TrainArrived _) => RefreshOpenPanel();

        // The strip already floats the pickup summary above the train; just refresh here.
        private void OnGroundPickupCollected(GroundPickupCollected _) => RefreshOpenPanel();

        private void OnOfflineApplied(GameEvents.OfflineProgressApplied e)
        {
            string salvage = GameContext.Current?.Encounters?.LastOfflineSalvageSummary;
            string extra = !string.IsNullOrEmpty(salvage) ? $" • Salvaged: {salvage}" : "";
            ShowToast($"Welcome back! {UiFormat.Duration(e.SimulatedSeconds)} simulated{(e.WasCapped ? " (capped)" : "")}{extra}.");
            RefreshOpenPanel();
        }

        private void OnStationUnlocked(StationUnlocked e)
        {
            GameContext ctx = GameContext.Current;
            string name = ctx != null ? ctx.Network.Name(e.StationId) : e.StationId;
            double peak = ctx?.NewLines != null ? ctx.NewLines.Peak * 100d : 0d;
            ShowToast(peak > 0d
                ? $"New station open: {name}! Deliveries there pay +{peak:0}% for a while."
                : $"New station open: {name}! Add it to a route.");
            RefreshOpenPanel();
        }
    }
}
