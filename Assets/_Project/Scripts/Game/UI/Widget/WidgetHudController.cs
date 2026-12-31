using System.Collections.Generic;
using TMPro;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Drives the widget HUD laid out as: left rail (Profile, Shop, Quests, Settings) | bottom train strip |
    /// train rail (Map, Fleet manager, Inventory, Tech tree) | control panel | always-open map device.
    /// Manages the pop-up panels as movable windows (drag by the header, several open at once, click to bring to front,
    /// Esc / click-outside to close, snapping, kept on screen, positions remembered in settings.json), shows the money
    /// tab on the map, rail badges and a feedback toast, and tells <see cref="DesktopWidgetWindow"/> which rects are clickable.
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

        [Header("Panels (movable windows; Settings ▸ Panels decides if several can be open)")]
        [SerializeField] private List<WidgetPanel> panels = new List<WidgetPanel>();

        [Header("Feedback toast")]
        [SerializeField] private RectTransform toastRect;
        [SerializeField] private CanvasGroup toastGroup;
        [SerializeField] private TMP_Text toastText;
        [SerializeField] private float toastSeconds = 4.5f;
        [SerializeField] private Vector2 toastRestPosition = new Vector2(-241f, 244f);
        [Tooltip("The message plate is as wide as its text, between these (UI units).")]
        [SerializeField] private Vector2 toastWidth = new Vector2(180f, 900f);
        [Tooltip("UI units per art pixel of the kit (HUD builder).")]
        [SerializeField] private float artPixel = 2f;

        [Header("Click-through: rects that take mouse input in the desktop overlay")]
        [SerializeField] private List<RectTransform> hitRegions = new List<RectTransform>();

        private readonly List<WidgetPanel> openPanels = new List<WidgetPanel>(); // back → front
        private WidgetPanel dragging;
        private Vector2 dragOffset;
        private RectTransform canvasRect;
        private Camera canvasCamera;
        private readonly Vector3[] corners = new Vector3[4];
        private readonly List<Rect> otherRects = new List<Rect>();
        private float toastTimer;
        private MapDrawer mapDrawer;
        private CornerModeView cornerView;
        private WindowControls windowControls;
        private OccurrenceBar occurrenceBar;
        private UiTour tour;
        private Vector2 controlsRest;
        private bool cornerMode;
        private int lastClaimable = -1;
        private float statusTimer;

        public BottomStripWorldView BottomStrip => bottomStrip;
        public bool IsCornerMode => cornerMode;
        public bool IsDragging => dragging != null;
        /// <summary>The panel on top (None when nothing is open).</summary>
        public WidgetPanelId OpenPanelId => TopPanel != null ? TopPanel.Id : WidgetPanelId.None;
        /// <summary>The plate the windows' i buttons open.</summary>
        public UiTour Tour => tour;
        public WidgetPanel TopPanel => openPanels.Count > 0 ? openPanels[openPanels.Count - 1] : null;
        public IReadOnlyList<WidgetPanel> OpenPanels => openPanels;
        public bool IsPanelOpen(WidgetPanelId id) { WidgetPanel p = GetPanel(id); return p != null && p.IsOpen; }

        public void Configure(GameObject backdrop, BottomStripWorldView strip, MiniMapWidgetView map,
            List<WidgetRailButton> rails, UnityEngine.UI.Button routeButton, List<WidgetPanel> panelList,
            RectTransform toast, CanvasGroup toastCanvasGroup, TMP_Text toastLabel, Vector2 toastRest,
            List<RectTransform> regions, float unitsPerArtPixel)
        {
            artPixel = unitsPerArtPixel;
            simulatedDesktopBackdrop = backdrop; bottomStrip = strip; miniMap = map;
            railButtons = rails ?? new List<WidgetRailButton>(); mapRouteButton = routeButton;
            panels = panelList ?? new List<WidgetPanel>();
            toastRect = toast; toastGroup = toastCanvasGroup; toastText = toastLabel; toastRestPosition = toastRest;
            hitRegions = regions ?? new List<RectTransform>();
        }

        /// <summary>In-game shortcuts for the panels (Settings ▸ Controls). Action ids are "panel.&lt;Id&gt;".</summary>
        public static readonly (WidgetPanelId id, Key key, string name)[] PanelShortcuts =
        {
            (WidgetPanelId.Profile, Key.P, "Profile"),
            (WidgetPanelId.Train, Key.T, "Fleet manager (train)"),
            (WidgetPanelId.Fleet, Key.F, "Fleet manager"),
            (WidgetPanelId.Map, Key.M, "Map and train lines"),
            (WidgetPanelId.Inventory, Key.I, "Warehouse"),
            (WidgetPanelId.Shop, Key.B, "Shop (buy)"),
            (WidgetPanelId.Research, Key.R, "Research"),
            (WidgetPanelId.Quests, Key.Q, "Contracts"),
            (WidgetPanelId.Settings, Key.O, "Settings (options)"),
        };

        public static string ShortcutAction(WidgetPanelId id) => "panel." + id;

        /// <summary>Registers the panel shortcuts (safe to call more than once).</summary>
        public static void RegisterShortcuts()
        {
            foreach ((WidgetPanelId id, Key key, string name) in PanelShortcuts)
                KeyBindings.Register(ShortcutAction(id), key, name);
            KeyBindings.Register(HornButtonView.Shortcut, HornButtonView.DefaultKey, "Blow the horn");
        }

        private void Awake() => RegisterShortcuts();

        private void Start()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                canvasRect = (RectTransform)canvas.rootCanvas.transform;
                canvasCamera = canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.rootCanvas.worldCamera;
            }

            DesktopWidgetWindow window = DesktopWidgetWindow.Instance;
            if (window != null)
            {
                window.ClickedOutside += OnClickedOutside;
                window.ClosePanelsRequested += CloseAllPanels;
                if (simulatedDesktopBackdrop != null) window.SetSimulatedDesktopBackdrop(simulatedDesktopBackdrop);
                WindowControls controls = GetComponentInChildren<WindowControls>(true);
                if (controls != null) window.SetAlwaysInteractiveRegions(new[] { controls.Rect });
            }
            windowControls = GetComponentInChildren<WindowControls>(true);
            if (windowControls != null) controlsRest = windowControls.Rect.anchoredPosition;
            cornerView = miniMap != null ? miniMap.GetComponent<CornerModeView>() : null;

            mapDrawer = GetComponentInChildren<MapDrawer>(true);
            if (mapDrawer != null) mapDrawer.Changed += OnMapDrawer;
            occurrenceBar = GetComponentInChildren<OccurrenceBar>(true);
            if (occurrenceBar != null) occurrenceBar.Initialize(this);
            tour = GetComponentInChildren<UiTour>(true);
            UpdateHitRegions();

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
                mapRouteButton.onClick.AddListener(() => TogglePanel(WidgetPanelId.Map));
            }

            if (miniMap != null)
                miniMap.BindRuntimeCallbacks(() => TogglePanel(WidgetPanelId.Profile), OnStationPinClicked);

            SetToastVisible(false);
            WidgetSettingsStore.Changed += OnSettingsChanged;
            ShowCornerMode(WidgetSettingsStore.Current.cornerMode);
            RefreshRailStates();
            RefreshStatus();
            // Time away was caught up before this HUD existed: show what happened now.
            ShowNews();
        }

        /// <summary>Rails, strip, console and windows take the mouse. The map doesn't while it is put away.</summary>
        private void UpdateHitRegions()
        {
            DesktopWidgetWindow window = DesktopWidgetWindow.Instance;
            if (window == null) return;
            List<RectTransform> regions = new List<RectTransform>();
            foreach (RectTransform r in hitRegions)
                if (!IsHiddenMap(r)) regions.Add(r);
            if (cornerView != null && cornerView.Hood != null) regions.Add(cornerView.Hood); // only counts while it shows
            if (occurrenceBar != null) regions.Add(occurrenceBar.Rect);
            foreach (WidgetPanel p in panels)
                if (p != null) regions.Add(p.Rect);
            if (tour != null) regions.Add(tour.Plate); // only counts while it shows
            window.SetHitRegions(regions);
        }

        private void OnSettingsChanged(WidgetSettings s)
        {
            if (s.cornerMode != cornerMode) ShowCornerMode(s.cornerMode);
            else if (cornerView != null)
            {
                cornerView.Show(cornerMode); // the hotkey in its tooltip
                if (!cornerMode) return;
                WidgetLayoutController.Current?.ApplyFrameNow(); // the other corner: a message goes along
                PlaceToast();
            }
        }

        /// <summary>
        /// Corner mode: everything but the map device goes away (the trains keep working, only their picture is off), the
        /// frame shrinks to the device and moves to the corner. Windows close: they belong to the other layout.
        /// </summary>
        private void ShowCornerMode(bool on)
        {
            if (cornerView == null) return;
            bool switched = on != cornerMode;
            cornerMode = on;
            if (switched) CloseAllPanels();
            RectTransform map = (RectTransform)miniMap.transform;
            foreach (RectTransform r in hitRegions)
            {
                if (r == null || r == map || (windowControls != null && r == windowControls.Rect)) continue;
                if (r.gameObject.activeSelf == on) r.gameObject.SetActive(!on);
            }
            cornerView.Show(on);
            if (windowControls != null) // over the map, for when the widget is locked
                windowControls.Rect.anchoredPosition = on ? new Vector2(controlsRest.x, cornerView.Height + artPixel) : controlsRest;
            if (occurrenceBar != null) // beside them
                occurrenceBar.Place(on ? new Vector2(controlsRest.x + (windowControls != null ? windowControls.Rect.rect.width + 2f * artPixel : 0f), cornerView.Height + artPixel) : (Vector2?)null);
            WidgetLayoutController layout = WidgetLayoutController.Current;
            if (layout != null)
            {
                layout.CornerWidth = on ? cornerView.Width : 0f;
                layout.ApplyFrameNow();
            }
            UpdateHitRegions();
            PlaceToast();
        }

        private bool IsHiddenMap(RectTransform region) => mapDrawer != null && mapDrawer.MapHidden && region == mapDrawer.Map;

        /// <summary>The map was put away or came back: windows lying where it now stands make room, messages follow the strip.</summary>
        private void OnMapDrawer()
        {
            UpdateHitRegions();
            if (!mapDrawer.MapHidden && canvasRect != null)
                foreach (WidgetPanel p in openPanels)
                {
                    RectTransform parent = p.Rect.parent as RectTransform;
                    if (parent == null || p == dragging || !RectIn(parent, p.Rect).Overlaps(RectIn(parent, mapDrawer.Map))) continue;
                    KeepOffControls(p.Rect);
                    KeepOnScreen(p, false);
                }
            PlaceToast();
        }

        /// <summary>Where the prefab puts a window. The ones beside the console go along when the map is put away.</summary>
        private Vector2 DefaultPosition(WidgetPanel panel)
        {
            Vector2 pos = panel.DefaultPosition;
            if (mapDrawer != null && panel.Rect.anchorMin.x > 0.5f) pos.x += mapDrawer.Shift;
            return pos;
        }

        private void OnDestroy()
        {
            if (mapDrawer != null) mapDrawer.Changed -= OnMapDrawer;
            WidgetSettingsStore.Changed -= OnSettingsChanged;
            DesktopWidgetWindow window = DesktopWidgetWindow.Instance;
            if (window == null) return;
            window.ClickedOutside -= OnClickedOutside;
            window.ClosePanelsRequested -= CloseAllPanels;
            window.PointerCaptured = false;
        }

        private void OnEnable()
        {
            EventBus.Subscribe<FleetChanged>(OnFleetChanged);
            EventBus.Subscribe<InventoryChanged>(OnInventoryChanged);
            EventBus.Subscribe<QuestsChanged>(OnQuestsChanged);
            EventBus.Subscribe<TravelEventChanged>(OnTravelEventChanged);
            EventBus.Subscribe<TrainArrived>(OnTrainArrived);
            EventBus.Subscribe<TrainTrouble>(OnTrainTrouble);
            EventBus.Subscribe<AwayReportReady>(OnAwayReport);
            EventBus.Subscribe<GameEvents.SaveFailed>(OnSaveFailed);
            EventBus.Subscribe<StationUnlocked>(OnStationUnlocked);
            EventBus.Subscribe<SelectedTrainChanged>(OnSelectedTrainChanged);
            EventBus.Subscribe<TechResearched>(OnTechResearched);
            EventBus.Subscribe<TrainSetUnlocked>(OnSetUnlocked);
            EventBus.Subscribe<ResearchChanged>(OnResearchChanged);
            EventBus.Subscribe<ManagerLevelUp>(OnManagerLevelUp);
            BottomStripWorldView.TrainClicked += OnTrainClicked;
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<FleetChanged>(OnFleetChanged);
            EventBus.Unsubscribe<InventoryChanged>(OnInventoryChanged);
            EventBus.Unsubscribe<QuestsChanged>(OnQuestsChanged);
            EventBus.Unsubscribe<TravelEventChanged>(OnTravelEventChanged);
            EventBus.Unsubscribe<TrainArrived>(OnTrainArrived);
            EventBus.Unsubscribe<TrainTrouble>(OnTrainTrouble);
            EventBus.Unsubscribe<AwayReportReady>(OnAwayReport);
            EventBus.Unsubscribe<GameEvents.SaveFailed>(OnSaveFailed);
            EventBus.Unsubscribe<StationUnlocked>(OnStationUnlocked);
            EventBus.Unsubscribe<SelectedTrainChanged>(OnSelectedTrainChanged);
            EventBus.Unsubscribe<TechResearched>(OnTechResearched);
            EventBus.Unsubscribe<TrainSetUnlocked>(OnSetUnlocked);
            EventBus.Unsubscribe<ResearchChanged>(OnResearchChanged);
            EventBus.Unsubscribe<ManagerLevelUp>(OnManagerLevelUp);
            BottomStripWorldView.TrainClicked -= OnTrainClicked;
        }

        private void OnManagerLevelUp(ManagerLevelUp e)
        {
            ShowToast($"Manager Lv.{e.Level} — {e.Title}!{(string.IsNullOrEmpty(e.Rewards) ? "" : $" {e.Rewards}")}", NotifyKind.LevelUps);
            RefreshOpenPanel();
        }

        private void OnResearchChanged(ResearchChanged e)
        {
            if (e.Completed) ShowToast($"Research complete: {e.Title}!", NotifyKind.Research);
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

        /// <summary>Opens the Shop on one of its tabs.</summary>
        public void OpenShop(ShopTab tab)
        {
            GetPanel<ShopPanel>()?.ShowTab(tab);
            OpenPanel(WidgetPanelId.Shop);
        }

        private void OnSelectedTrainChanged(SelectedTrainChanged e)
        {
            GameContext ctx = GameContext.Current;
            TrainState t = ctx?.Fleet.GetTrain(e.TrainId);
            if (t != null && ctx.Fleet.Trains.Count > 1)
            {
                LocomotiveDef loco = ctx.Fleet.GetLocomotive(t);
                ShowToast($"Now showing {t.name}");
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
            ShowToast($"{(set != null ? set.DisplayName : "A new set")} unlocked! New trains are in the Shop.", NotifyKind.World);
        }

        // ---- Panels ----

        public T GetPanel<T>() where T : WidgetPanel
        {
            foreach (WidgetPanel p in panels)
                if (p is T t) return t;
            return null;
        }

        /// <summary>The window with this id. Train is part of the Fleet manager.</summary>
        public WidgetPanel GetPanel(WidgetPanelId id)
        {
            if (id == WidgetPanelId.Train) id = WidgetPanelId.Fleet;
            foreach (WidgetPanel p in panels)
                if (p != null && p.Id == id) return p;
            return null;
        }

        /// <summary>Rail button: opens the panel, brings it to the front, or closes it when it already is on top.</summary>
        public void TogglePanel(WidgetPanelId id)
        {
            WidgetPanel p = GetPanel(id);
            if (p == null) return;
            if (!p.IsOpen) OpenPanel(id);
            else if (TopPanel == p) ClosePanel(p);
            else BringToFront(p);
        }

        public void OpenPanel(WidgetPanelId id) => OpenPanel(id, false);

        /// <summary>Opens a window that comes by itself: whatever the player has open stays open.</summary>
        public void OpenPanelBeside(WidgetPanelId id) => OpenPanel(id, true);

        /// <summary>Opens a window right beside another one: on its right, on its left when there is no room, else as far right as it goes.</summary>
        public void OpenPanelNextTo(WidgetPanel panel, WidgetPanel other)
        {
            OpenPanel(panel.Id, true);
            RectTransform parent = panel.Rect.parent as RectTransform;
            if (parent == null || canvasRect == null || !panel.IsOpen) return;
            Rect mine = RectIn(parent, panel.Rect), beside = RectIn(parent, other.Rect), bounds = RectIn(parent, canvasRect);
            float gap = 2f * artPixel;
            float x = beside.xMax + gap + mine.width <= bounds.xMax ? beside.xMax + gap
                : beside.xMin - gap - mine.width >= bounds.xMin ? beside.xMin - gap - mine.width : bounds.xMax - mine.width;
            panel.Rect.anchoredPosition += new Vector2(x - mine.xMin, beside.yMin - mine.yMin);
            KeepOnScreen(panel, false);
            panel.RestHere();
            PlaceToast();
        }

        private void OpenPanel(WidgetPanelId id, bool keepOthers)
        {
            WidgetPanel next = GetPanel(id);
            if (next == null) return;
            DesktopWidgetWindow.Instance?.NoteActivity();
            WidgetSettings s = WidgetSettingsStore.Current;
            if (!s.allowMultiplePanels && !keepOthers)
                for (int i = openPanels.Count - 1; i >= 0; i--)
                    if (openPanels[i] != next) CloseInternal(openPanels[i]);

            if (!next.IsOpen)
            {
                next.Open(); // first: it takes the height its content needs
                PlaceOnOpen(next, s);
                if (cornerMode) KeepOnScreen(next, false); // the frame is far smaller than a window
                KeepOffControls(next.Rect);
            }
            else if (tour != null && tour.Panel == next) tour.End(true); // someone sent the player here to see something
            BringToFront(next);
            KeepOnScreen(next, false);
            next.RestHere();
            RefreshRailStates();
            PlaceToast();
        }

        /// <summary>Closes the panel on top.</summary>
        public void ClosePanel() => ClosePanel(TopPanel);

        public void ClosePanel(WidgetPanel panel)
        {
            if (panel == null) return;
            CloseInternal(panel);
            RefreshRailStates();
            PlaceToast();
        }

        public void CloseAllPanels()
        {
            for (int i = openPanels.Count - 1; i >= 0; i--) CloseInternal(openPanels[i]);
            RefreshRailStates();
            PlaceToast();
        }

        private void CloseInternal(WidgetPanel panel)
        {
            if (dragging == panel) EndPanelDrag(panel);
            panel.Close();
            openPanels.Remove(panel);
        }

        public void BringToFront(WidgetPanel panel)
        {
            if (panel == null || !panel.IsOpen) return;
            openPanels.Remove(panel);
            openPanels.Add(panel);
            panel.transform.SetAsLastSibling();
            RefreshRailStates();
            PlaceToast();
        }

        /// <summary>Saved spot (Settings ▸ Panels ▸ Remember positions) or the prefab's own; never exactly on top of another open panel.</summary>
        private void PlaceOnOpen(WidgetPanel panel, WidgetSettings s)
        {
            Vector2 pos = DefaultPosition(panel);
            PanelLayout saved = s.rememberPanelPositions && !cornerMode ? s.GetPanelLayout(panel.LayoutKey) : null;
            if (saved != null) pos = new Vector2(saved.x, saved.y);
            panel.Rect.anchoredPosition = pos;

            RectTransform parent = panel.Rect.parent as RectTransform;
            if (parent == null) return;
            for (int guard = 0; guard < 8; guard++)
            {
                Rect mine = RectIn(parent, panel.Rect);
                bool clash = false;
                foreach (WidgetPanel o in openPanels)
                {
                    if (o == panel || o.Rect.parent != parent) continue;
                    Rect other = RectIn(parent, o.Rect);
                    // Same left edge and same top or bottom edge = it would hide the other panel's header or corner.
                    bool sameX = Mathf.Abs(other.xMin - mine.xMin) < 6f || Mathf.Abs(other.xMax - mine.xMax) < 6f;
                    bool sameY = Mathf.Abs(other.yMax - mine.yMax) < 6f || Mathf.Abs(other.yMin - mine.yMin) < 6f;
                    if (sameX && sameY) { clash = true; break; }
                }
                if (!clash) break;
                // Step diagonally inwards (away from the edge the panel is anchored to).
                float dx = panel.Rect.anchorMin.x > 0.5f ? -32f : 32f;
                panel.Rect.anchoredPosition += new Vector2(dx, 32f);
            }
        }

        /// <summary>
        /// Windows don't open on top of the rails or the console: they move up, or sideways away from them, when the screen
        /// has room for that. Dragging one there by hand still works. Messages do the same.
        /// </summary>
        private void KeepOffControls(RectTransform item)
        {
            RectTransform parent = item.parent as RectTransform;
            if (parent == null || canvasRect == null) return;
            Rect bounds = RectIn(parent, canvasRect);
            float gap = 2f * artPixel;
            foreach (RectTransform region in hitRegions)
            {
                if (region == null || !region.gameObject.activeInHierarchy || IsHiddenMap(region)) continue;
                if (bottomStrip != null && region == bottomStrip.transform) continue; // lying over the train strip is fine
                Rect mine = RectIn(parent, item), other = RectIn(parent, region);
                if (!mine.Overlaps(other)) continue;
                Vector2 move = WidgetLayoutMath.MoveOff(mine, other, bounds, gap);
                if (move != Vector2.zero) item.anchoredPosition += move;
            }
        }

        /// <summary>An open window got higher or lower (its lists changed).</summary>
        public void PanelResized(WidgetPanel panel)
        {
            if (!panel.IsOpen || !openPanels.Contains(panel)) return;
            KeepOnScreen(panel, false);
            if (panel == TopPanel) PlaceToast();
        }

        public bool IsDraggingPanel(WidgetPanel panel) => dragging == panel;

        // ---- Dragging (PanelDragHandle on each panel's header)

        public void BeginPanelDrag(WidgetPanel panel, PointerEventData e)
        {
            if (panel == null || !panel.IsOpen) return;
            BringToFront(panel);
            RectTransform parent = panel.Rect.parent as RectTransform;
            if (parent == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, e.position, e.pressEventCamera, out Vector2 local))
                return;
            dragging = panel;
            dragOffset = panel.Rect.anchoredPosition - local;
            DesktopWidgetWindow w = DesktopWidgetWindow.Instance;
            if (w != null) { w.PointerCaptured = true; w.NoteActivity(); }
        }

        public void DragPanel(WidgetPanel panel, PointerEventData e)
        {
            if (dragging != panel) return;
            RectTransform parent = panel.Rect.parent as RectTransform;
            if (parent == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, e.position, e.pressEventCamera, out Vector2 local))
                return;
            panel.Rect.anchoredPosition = local + dragOffset;
            KeepOnScreen(panel, WidgetSettingsStore.Current.snapPanels);
            DesktopWidgetWindow.Instance?.NoteActivity();
            PlaceToast();
        }

        public void EndPanelDrag(WidgetPanel panel)
        {
            if (dragging != panel) return;
            dragging = null;
            DesktopWidgetWindow w = DesktopWidgetWindow.Instance;
            if (w != null) w.PointerCaptured = false;
            if (panel != null) panel.RestHere();
            if (panel == null || cornerMode || !WidgetSettingsStore.Current.rememberPanelPositions) return;
            Vector2 a = panel.Rect.anchoredPosition;
            string key = panel.LayoutKey;
            WidgetSettingsStore.Edit(st => st.SetPanelLayout(key, a.x, a.y));
        }

        /// <summary>Settings ▸ Panels ▸ Reset positions: every panel back to where the prefab puts it.</summary>
        public void ResetPanelLayout()
        {
            WidgetSettingsStore.Edit(st => st.panelLayouts.Clear());
            foreach (WidgetPanel p in panels)
            {
                if (p == null) continue;
                p.Rect.anchoredPosition = DefaultPosition(p);
                if (p.IsOpen) KeepOnScreen(p, false);
                p.RestHere();
            }
            PlaceToast();
        }

        /// <summary>Snaps (optional) and keeps the whole panel on screen.</summary>
        private void KeepOnScreen(WidgetPanel panel, bool snap)
        {
            RectTransform parent = panel.Rect.parent as RectTransform;
            if (parent == null || canvasRect == null) return;
            Rect mine = RectIn(parent, panel.Rect);
            Rect bounds = RectIn(parent, canvasRect);
            otherRects.Clear();
            if (snap)
                foreach (WidgetPanel o in openPanels)
                    if (o != panel && o.Rect.parent == parent) otherRects.Add(RectIn(parent, o.Rect));
            float dockTop = bottomStrip != null ? RectIn(parent, (RectTransform)bottomStrip.transform).yMin + bottomStrip.StripHeight : bounds.yMin; // not the top of the sky
            Vector2 move = WidgetLayoutMath.PanelSnapAndClamp(mine, bounds, otherRects, dockTop, snap);
            if (move != Vector2.zero) panel.Rect.anchoredPosition += move;
        }

        /// <summary><paramref name="rt"/>'s rectangle in <paramref name="space"/>'s local coordinates.</summary>
        private Rect RectIn(RectTransform space, RectTransform rt)
        {
            rt.GetWorldCorners(corners);
            Vector2 a = space.InverseTransformPoint(corners[0]);
            Vector2 b = space.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        private void OnClickedOutside()
        {
            if (dragging != null || openPanels.Count == 0) return;
            if (WidgetSettingsStore.Current.closePanelsOnClickOutside) CloseAllPanels();
        }

        /// <summary>Esc ends a tour or closes the top panel; a click anywhere on a panel brings it to the front.</summary>
        private void HandlePanelInput()
        {
            // Settings ▸ Controls: finish a rebind, then the panel shortcuts (while the game has focus).
            bool wasRebinding = KeyBindings.CapturingAction != null; // that key press belongs to the rebind, not a shortcut / Esc
            KeyBindings.Tick();
            if (!wasRebinding)
                foreach ((WidgetPanelId id, Key _, string _) in PanelShortcuts)
                    if (KeyBindings.WasPressed(ShortcutAction(id)) && GetPanel(id) != null) TogglePanel(id);

            DesktopWidgetWindow w = DesktopWidgetWindow.Instance;
            Keyboard kb = Keyboard.current;
            if (!wasRebinding && kb != null && kb.escapeKey.wasPressedThisFrame && openPanels.Count > 0 && (w == null || !w.IsCapturingHotkey))
            {
                if (tour != null && tour.IsShowing) tour.End();
                else if (WidgetSettingsStore.Current.escClosesPanels) ClosePanel(TopPanel);
            }

            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame || openPanels.Count < 2) return;
            Vector2 pos = mouse.position.ReadValue();
            if (tour != null && tour.IsShowing && RectTransformUtility.RectangleContainsScreenPoint(tour.Plate, pos, canvasCamera)) return; // it lies over the windows
            for (int i = openPanels.Count - 1; i >= 0; i--)
            {
                WidgetPanel p = openPanels[i];
                if (!RectTransformUtility.RectangleContainsScreenPoint(p.Rect, pos, canvasCamera)) continue;
                if (i != openPanels.Count - 1) BringToFront(p);
                break;
            }
        }

        private void RefreshOpenPanel()
        {
            GameContext ctx = GameContext.Current;
            if (ctx != null && ctx.Ticks.IsFastForwarding) return; // once at the end is enough
            for (int i = 0; i < openPanels.Count; i++)
                if (openPanels[i] != null) openPanels[i].RefreshNow();
        }

        private void RefreshRailStates()
        {
            foreach (WidgetRailButton rb in railButtons)
                if (rb != null) rb.SetActive(rb.Panel != WidgetPanelId.None && IsPanelOpen(rb.Panel));
        }

        /// <summary>A station pin on the mini-map: opens the big map and adds the station to the line being planned.</summary>
        private void OnStationPinClicked(StationDef station)
        {
            MapPanel map = GetPanel<MapPanel>();
            if (map != null)
            {
                if (!map.IsOpen) OpenPanel(WidgetPanelId.Map);
                map.AddStop(station);
                return;
            }
        }

        /// <summary>Opens the big map for the selected line (the "Route" buttons use it).</summary>
        public void OpenRoutePlanner()
        {
            OpenPanel(WidgetPanelId.Map);
        }

        private void OnTrainClicked() => OpenPanel(WidgetPanelId.Fleet);

        // ---- Toast ----

        /// <summary>
        /// A message above the strip (and in Windows notifications while hidden). Each <paramref name="kind"/> can be
        /// switched off in Settings ▸ Notifications; quiet mode (fullscreen app) holds everything but feedback.
        /// </summary>
        public void ShowToast(string message, NotifyKind kind = NotifyKind.Feedback)
        {
            if (string.IsNullOrEmpty(message)) return;
            GameContext ctx = GameContext.Current;
            if (ctx != null && ctx.Ticks.IsFastForwarding) return; // the Welcome back window tells about time away
            WidgetSettings settings = WidgetSettingsStore.Current;
            DesktopWidgetWindow w = DesktopWidgetWindow.Instance;
            if (kind != NotifyKind.Feedback && (!settings.Allows(kind) || (w != null && w.IsQuiet))) return;
            w?.NotifyFromGame(message);
            if (!settings.toasts || toastText == null) return;

            // News waits for its turn; the answer to a click shows at once.
            if (kind != NotifyKind.Feedback && toastTimer > 0f)
            {
                if (message != toastText.text && !waitingToasts.Contains(message) && waitingToasts.Count < MostWaitingToasts) waitingToasts.Enqueue(message);
                return;
            }
            ShowNow(message);
        }

        private const int MostWaitingToasts = 5;
        private readonly Queue<string> waitingToasts = new Queue<string>();

        private void ShowNow(string message)
        {
            // On before it is measured: a text that is off does not have its pixel size yet.
            SetToastVisible(true);
            toastText.text = message;
            if (toastRect != null)
            {
                // The plate fits its text, in an even number of art pixels (it is centred).
                float step = 2f * artPixel;
                toastRect.sizeDelta = new Vector2(Mathf.Ceil(Mathf.Clamp(toastText.preferredWidth + 24f * artPixel, toastWidth.x, toastWidth.y) / step) * step, toastRect.sizeDelta.y);
            }
            float seconds = WidgetSettingsStore.Current.toastSeconds;
            toastTimer = seconds > 0f ? seconds : toastSeconds;
            PlaceToast();
        }

        /// <summary>
        /// Sits just above the open panel (over its title when there's no room above), or above the train strip when no
        /// panel is open; on a narrow widget it goes up over the console instead of covering it.
        /// </summary>
        private void PlaceToast()
        {
            if (toastRect == null) return;
            WidgetPanel top = TopPanel;
            RectTransform parent = toastRect.parent as RectTransform;
            if (top != null)
            {
                top.Rect.GetWorldCorners(corners);
                toastRect.position = (corners[1] + corners[2]) * 0.5f;
                toastRect.anchoredPosition += new Vector2(0f, 2f * artPixel);
                if (parent != null && canvasRect != null)
                {
                    float over = RectIn(parent, toastRect).yMax + 2f * artPixel - RectIn(parent, canvasRect).yMax;
                    if (over > 0f) toastRect.anchoredPosition -= new Vector2(0f, over);
                }
            }
            else if (cornerMode)
            {
                // Over the map, moved in from the screen's edge when the text is wider than the device.
                toastRect.anchoredPosition = new Vector2(0f, cornerView.Height + 2f * artPixel);
                KeepOffControls(toastRect);
                if (parent != null && canvasRect != null)
                    toastRect.anchoredPosition += WidgetLayoutMath.PanelSnapAndClamp(RectIn(parent, toastRect), RectIn(parent, canvasRect), null, 0f, false);
            }
            else
            {
                // Centred over the part of the strip you can see: that grows when the map is put away.
                toastRect.anchoredPosition = toastRestPosition + new Vector2(mapDrawer != null ? mapDrawer.Shift * 0.5f : 0f, 0f);
                KeepOffControls(toastRect);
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
            HandlePanelInput();
            // An open panel counts as "using the widget": full frame rate, no idle fade.
            if (openPanels.Count > 0) DesktopWidgetWindow.Instance?.NoteActivity();
            if (toastTimer > 0f)
            {
                toastTimer -= Time.unscaledDeltaTime;
                if (toastGroup != null) toastGroup.alpha = Mathf.Clamp01(toastTimer / 0.6f);
                if (toastTimer <= 0f)
                {
                    if (waitingToasts.Count > 0) ShowNow(waitingToasts.Dequeue());
                    else SetToastVisible(false);
                }
            }

            statusTimer -= Time.unscaledDeltaTime;
            if (statusTimer <= 0f)
            {
                statusTimer = 0.25f;
                RefreshStatus();
            }
        }

        /// <summary>Screen size, UI size or widget width changed: open panels stay fully visible.</summary>
        private void LateUpdate()
        {
            for (int i = 0; i < openPanels.Count; i++)
                if (openPanels[i] != null && openPanels[i] != dragging) KeepOnScreen(openPanels[i], false);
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
                BigNumber net = BigNumber.Zero;
                foreach (TrainState t in ctx.Fleet.Trains) net += ctx.Fleet.EstimateLine(t).NetPerMinute;
                miniMap.SetTabText(trainCount > 1
                    ? $"{train.name} • ${ctx.Wallet.Money} +${net}/min"
                    : $"${ctx.Wallet.Money}   +${net}/min");
            }

            ActiveTravelEvent ev = ctx.Encounters != null ? ctx.Encounters.CurrentEvent : default;
            int claimable = ctx.Quests != null ? ctx.Quests.CountClaimableQuests() : 0;
            if (lastClaimable >= 0 && claimable > lastClaimable)
                ShowToast(claimable == 1 ? "A contract is ready to claim!" : $"{claimable} contracts are ready to claim!", NotifyKind.Contracts);
            lastClaimable = claimable;

            TrainStats stats = ctx.Fleet.GetStats(train);
            bool overloaded = ctx.Inventory != null &&
                ctx.Inventory.GetTrainTotalWeight(train) > Mathf.Max(0f, stats.CargoCapacity) + 1e-3f;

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
                        rb.SetBadge(overloaded ? "!" : null);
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

        /// <summary>True when a build point is free, or a research slot is and something can be researched (cost aside).</summary>
        private static bool ResearchIdle(GameContext ctx)
        {
            TechTreeManager tech = ctx.Tech;
            if (tech == null) return false;
            if (tech.FreeBuildPoints > 0 && tech.GetTree(TechTab.Builds) != null) return true; // a build point waits
            if (tech.FreeResearchSlots <= 0) return false;
            foreach (TechTreeDef t in tech.Trees)
                foreach (TechSlot s in t.Slots)
                    if (s != null && s.kind != TechSlotKind.BuildRank && tech.GetSlotState(t, s) == TechSlotState.Available) return true;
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

        /// <summary>Driven too fast or too slow for too long.</summary>
        private void OnTrainTrouble(TrainTrouble e)
        {
            FleetManager fleet = GameContext.Current?.Fleet;
            TrainState train = fleet?.GetTrain(e.TrainId);
            if (train == null) return;
            switch (e.Kind)
            {
                case TroubleKind.RunningHot:
                    ShowToast($"{train.name} runs hot! It breaks down in {UiFormat.Duration(fleet.GetSecondsToBreakdown(train))}.", NotifyKind.Attention);
                    break;
                case TroubleKind.BrokeDown:
                    ShowToast($"{train.name} broke down! It goes back to {GameContext.Current.Network.Name(FleetManager.LineOf(train).stops[0])}.", NotifyKind.Attention);
                    break;
                case TroubleKind.TooSlow:
                    ShowToast($"{train.name} is too slow: it earns less.", NotifyKind.Attention);
                    break;
            }
            RefreshOpenPanel();
        }


        /// <summary>The PC slept while the game was running.</summary>
        private void OnAwayReport(AwayReportReady _)
        {
            RefreshOpenPanel();
            RefreshStatus();
            ShowNews();
        }

        private void OnSaveFailed(GameEvents.SaveFailed e) => ShowToast($"Couldn't save the game ({e.Reason}). Trying again soon.");

        /// <summary>Opens the Welcome back window when there is something to tell (Settings ▸ Notifications ▸ Welcome back).</summary>
        private void ShowNews()
        {
            GameContext ctx = GameContext.Current;
            if (!WelcomePanel.HasNews(ctx)) return;
            if (ctx.StartNotice == SaveLoadResult.Loaded && !WidgetSettingsStore.Current.notifyWelcomeBack) return;
            if (GetPanel(WidgetPanelId.Welcome) != null) OpenPanel(WidgetPanelId.Welcome);
        }

        private void OnStationUnlocked(StationUnlocked e)
        {
            GameContext ctx = GameContext.Current;
            string name = ctx != null ? ctx.Network.Name(e.StationId) : e.StationId;
            double peak = ctx?.NewLines != null ? ctx.NewLines.Peak * 100d : 0d;
            ShowToast(peak > 0d
                ? $"New station open: {name}! It pays +{peak:0}% for a while."
                : $"New station open: {name}! Add it to a route.", NotifyKind.World);
            RefreshOpenPanel();
        }
    }
}
