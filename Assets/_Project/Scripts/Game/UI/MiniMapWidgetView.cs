using System;
using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Bottom-right framed mini-map device with 3 zoom states:
    /// 0 = Global Map, 1 = Main Region Map (with editable city pins, Town Lv badges &amp; live train marker),
    /// 2 = Close-Up Telemetry (condition, wear, speed, welfare).
    /// All visual elements, prefabs, and colors are serialized in the Scene/Prefab for easy pixel-art replacement.
    /// </summary>
    public sealed class MiniMapWidgetView : MonoBehaviour
    {
        public enum MapZoomState
        {
            Global = 0,
            Region = 1,
            CloseUp = 2
        }

        [Header("Prefabs (For New Cities & Route Lines)")]
        [SerializeField] private MapStationPinView stationPinPrefab;
        [SerializeField] private Sprite lineSprite;

        [Header("Device Frame & Controls")]
        [SerializeField] private UnityEngine.UI.Button topModeTabButton;
        [SerializeField] private UnityEngine.UI.Text topTabLabel;
        [SerializeField] private UnityEngine.UI.Image deviceFrameImage;
        [SerializeField] private UnityEngine.UI.Image mapScreenImage;
        [SerializeField] private UnityEngine.UI.Image zoomBadgeImage;
        [SerializeField] private UnityEngine.UI.Text zoomTitleLabel;
        [SerializeField] private UnityEngine.UI.Button zoomInButton;
        [SerializeField] private UnityEngine.UI.Button zoomOutButton;

        [Header("Zoom Layer 1 — Global Map")]
        [SerializeField] private GameObject globalLayer;
        [SerializeField] private UnityEngine.UI.Button globalActiveRegionButton;

        [Header("Zoom Layer 2 — Region Map & Pre-Placed City Pins")]
        [SerializeField] private RectTransform regionLayer;
        [SerializeField] private UnityEngine.UI.Image regionBackgroundImage;
        [SerializeField] private RectTransform tracksContainer;
        [SerializeField] private RectTransform routeHighlightLayer;
        [SerializeField] private RectTransform stationsContainer;
        [SerializeField] private List<MapStationPinView> preplacedStationPins = new List<MapStationPinView>();
        [SerializeField] private RectTransform trainMarker;
        [SerializeField] private UnityEngine.UI.Image trainMarkerImage;

        [Header("Zoom Layer 3 — Close-Up Telemetry")]
        [SerializeField] private GameObject closeUpLayer;
        [SerializeField] private UnityEngine.UI.Text closeUpInfoText;
        [SerializeField] private RectTransform closeUpProgressBarFill;

        [Header("Map Visual Settings & Colors")]
        [SerializeField] private MapZoomState defaultZoomState = MapZoomState.Region;
        [Tooltip("If enabled, moving a city pin in the Scene View immediately overrides StationDef.MapPosition at runtime.")]
        [SerializeField] private bool preferScenePinPositions = true;
        [SerializeField] private Color defaultTrackColor = new Color(0.32f, 0.27f, 0.24f, 1f);
        [SerializeField] private Color scenicTrackColor = new Color(0.24f, 0.48f, 0.30f, 1f);
        [SerializeField] private Color activeRouteHighlightColor = new Color(0.98f, 0.82f, 0.25f, 1f);
        [SerializeField] private float activeRouteThickness = 3f;
        [SerializeField] private string collapsedTabText = "▲  MANAGE  ▲";
        [SerializeField] private string expandedTabText = "▼  COMPACT  ▼";

        private readonly Dictionary<string, Vector2> stationScreenPositions = new Dictionary<string, Vector2>();
        private readonly Dictionary<string, MapStationPinView> stationPinsById = new Dictionary<string, MapStationPinView>();
        private readonly List<GameObject> dynamicRouteLines = new List<GameObject>();

        private Action onToggleManagement;
        private Action<StationDef> onStationClicked;
        private MapZoomState zoomState = MapZoomState.Region;
        private bool callbacksWired;

        public bool IsPrebuilt => mapScreenImage != null && regionLayer != null;
        public IReadOnlyList<MapStationPinView> PreplacedStationPins => preplacedStationPins;

        public void ConfigureSceneReferences(
            MapStationPinView pinPrefab,
            Sprite trackSprite,
            UnityEngine.UI.Button tabBtn,
            UnityEngine.UI.Text tabLbl,
            UnityEngine.UI.Image frameImg,
            UnityEngine.UI.Image screenImg,
            UnityEngine.UI.Image badgeImg,
            UnityEngine.UI.Text titleLbl,
            UnityEngine.UI.Button plusBtn,
            UnityEngine.UI.Button minusBtn,
            GameObject globalGo,
            UnityEngine.UI.Button globalRegionBtn,
            RectTransform regionRt,
            UnityEngine.UI.Image regionBgImg,
            RectTransform tracksRt,
            RectTransform highlightsRt,
            RectTransform stationsRt,
            List<MapStationPinView> pins,
            RectTransform markerRt,
            UnityEngine.UI.Image markerImg,
            GameObject closeGo,
            UnityEngine.UI.Text closeTxt,
            RectTransform closeBarFill)
        {
            stationPinPrefab = pinPrefab;
            lineSprite = trackSprite;
            topModeTabButton = tabBtn;
            topTabLabel = tabLbl;
            deviceFrameImage = frameImg;
            mapScreenImage = screenImg;
            zoomBadgeImage = badgeImg;
            zoomTitleLabel = titleLbl;
            zoomInButton = plusBtn;
            zoomOutButton = minusBtn;
            globalLayer = globalGo;
            globalActiveRegionButton = globalRegionBtn;
            regionLayer = regionRt;
            regionBackgroundImage = regionBgImg;
            tracksContainer = tracksRt;
            routeHighlightLayer = highlightsRt;
            stationsContainer = stationsRt;
            preplacedStationPins = pins ?? new List<MapStationPinView>();
            trainMarker = markerRt;
            trainMarkerImage = markerImg;
            closeUpLayer = closeGo;
            closeUpInfoText = closeTxt;
            closeUpProgressBarFill = closeBarFill;
        }

        public void BindRuntimeCallbacks(Action toggleManagementCallback, Action<StationDef> stationClickedCallback)
        {
            onToggleManagement = toggleManagementCallback;
            onStationClicked = stationClickedCallback;
            WireButtonsOnce();
            PopulateOrBindNetworkGraph();
            SetZoomState(defaultZoomState);
        }

        private void Start()
        {
            if (!callbacksWired)
            {
                WireButtonsOnce();
                PopulateOrBindNetworkGraph();
                SetZoomState(defaultZoomState);
            }
        }

        private void WireButtonsOnce()
        {
            if (callbacksWired) return;
            callbacksWired = true;

            if (topModeTabButton != null)
            {
                topModeTabButton.onClick.RemoveAllListeners();
                topModeTabButton.onClick.AddListener(() => onToggleManagement?.Invoke());
            }

            if (zoomInButton != null)
            {
                zoomInButton.onClick.RemoveAllListeners();
                zoomInButton.onClick.AddListener(() =>
                    SetZoomState((MapZoomState)Mathf.Min((int)MapZoomState.CloseUp, (int)zoomState + 1)));
            }

            if (zoomOutButton != null)
            {
                zoomOutButton.onClick.RemoveAllListeners();
                zoomOutButton.onClick.AddListener(() =>
                    SetZoomState((MapZoomState)Mathf.Max((int)MapZoomState.Global, (int)zoomState - 1)));
            }

            if (globalActiveRegionButton != null)
            {
                globalActiveRegionButton.onClick.RemoveAllListeners();
                globalActiveRegionButton.onClick.AddListener(() => SetZoomState(MapZoomState.Region));
            }
        }

        public void SetManagementLabel(bool expanded)
        {
            if (topTabLabel != null)
                topTabLabel.text = expanded ? expandedTabText : collapsedTabText;
        }

        private void PopulateOrBindNetworkGraph()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || regionLayer == null) return;

            // Apply RegionDef mini-map background sprite if configured
            if (regionBackgroundImage != null && ctx.Definitions != null)
            {
                foreach (RegionDef reg in ctx.Definitions.All<RegionDef>())
                {
                    if (reg.MiniMapBackgroundSprite != null)
                        regionBackgroundImage.sprite = reg.MiniMapBackgroundSprite;
                    regionBackgroundImage.color = reg.MiniMapTint;
                    break;
                }
            }

            stationScreenPositions.Clear();
            stationPinsById.Clear();

            // 1. Register pre-placed scene pins (preserving any drag-and-drop adjustments made in the Scene View!)
            if (preplacedStationPins != null)
            {
                for (int i = 0; i < preplacedStationPins.Count; i++)
                {
                    MapStationPinView pin = preplacedStationPins[i];
                    if (pin == null || pin.Station == null) continue;

                    Vector2 pos = preferScenePinPositions ? pin.PinRect.anchoredPosition : pin.Station.MapPosition;
                    pin.PinRect.anchoredPosition = pos;
                    stationScreenPositions[pin.Station.Id] = pos;
                    stationPinsById[pin.Station.Id] = pin;

                    int lv = ctx.Development.GetStationLevel(pin.Station);
                    pin.Bind(pin.Station, lv, st => onStationClicked?.Invoke(st));
                }
            }

            // 2. Spawn pins automatically for any newly added StationDef assets not yet placed in the scene
            RectTransform pinParent = stationsContainer != null ? stationsContainer : regionLayer;
            foreach (StationDef station in ctx.Network.Stations)
            {
                if (stationPinsById.ContainsKey(station.Id)) continue;

                Vector2 pos = station.MapPosition;
                stationScreenPositions[station.Id] = pos;

                MapStationPinView pinView = SpawnPinView(station, pinParent, pos);
                int lv = ctx.Development.GetStationLevel(station);
                pinView.Bind(station, lv, st => onStationClicked?.Invoke(st));
                stationPinsById[station.Id] = pinView;
            }

            // 3. Rebuild static track lines from current pin positions so moved pins always connect cleanly!
            RectTransform trackParent = tracksContainer != null ? tracksContainer : regionLayer;
            for (int i = trackParent.childCount - 1; i >= 0; i--)
                Destroy(trackParent.GetChild(i).gameObject);

            foreach (TrackDef t in ctx.Network.Tracks)
            {
                if (t.StationA == null || t.StationB == null) continue;
                if (!stationScreenPositions.TryGetValue(t.StationA.Id, out Vector2 a)) continue;
                if (!stationScreenPositions.TryGetValue(t.StationB.Id, out Vector2 b)) continue;

                Color c = t.CustomMapColor.a > 0.01f
                    ? t.CustomMapColor
                    : (t.Scenic ? scenicTrackColor : defaultTrackColor);
                RectTransform line = UiBuilder.CreateLine($"Track_{t.Id}", trackParent, a, b, t.MapLineThickness, c);
                if (lineSprite != null)
                {
                    var img = line.GetComponent<UnityEngine.UI.Image>();
                    if (img != null) img.sprite = lineSprite;
                }
            }

            if (trainMarker != null) trainMarker.SetAsLastSibling();
            RebuildActiveRouteHighlight();
            RefreshStationLevelLabels();
        }

        private MapStationPinView SpawnPinView(StationDef station, RectTransform parent, Vector2 pos)
        {
            if (stationPinPrefab != null)
            {
                MapStationPinView inst = Instantiate(stationPinPrefab, parent, false);
                inst.name = $"Pin_{station.Id}";
                inst.PinRect.anchoredPosition = pos;
                return inst;
            }

            UnityEngine.UI.Button pin = UiBuilder.CreateButton($"Pin_{station.Id}", parent, "", 10,
                Color.white, Color.black, null, out _);
            RectTransform pinRt = pin.GetComponent<RectTransform>();
            pinRt.anchoredPosition = pos;
            pinRt.sizeDelta = new Vector2(16f, 16f);

            UnityEngine.UI.Text lbl = UiBuilder.CreateText("StationName", pinRt, station.DisplayName, 10,
                new Color(0.11f, 0.15f, 0.09f), TextAnchor.UpperCenter, FontStyle.Bold);
            lbl.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            lbl.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            lbl.rectTransform.pivot = new Vector2(0.5f, 1f);
            lbl.rectTransform.anchoredPosition = new Vector2(0f, -2f);
            lbl.rectTransform.sizeDelta = new Vector2(126f, 18f);

            var view = pin.gameObject.AddComponent<MapStationPinView>();
            view.ConfigureReferences(station, pinRt, pin, pin.GetComponent<UnityEngine.UI.Image>(), lbl);
            return view;
        }

        public void SetZoomState(MapZoomState next)
        {
            zoomState = next;
            if (globalLayer != null) globalLayer.SetActive(zoomState == MapZoomState.Global);
            if (regionLayer != null) regionLayer.gameObject.SetActive(zoomState == MapZoomState.Region);
            if (closeUpLayer != null) closeUpLayer.SetActive(zoomState == MapZoomState.CloseUp);
            RefreshZoomTitle();
        }

        private void RefreshZoomTitle()
        {
            if (zoomTitleLabel == null) return;
            switch (zoomState)
            {
                case MapZoomState.Global:
                    zoomTitleLabel.text = "MAP: GLOBAL (1/3)";
                    break;
                case MapZoomState.Region:
                    int welfare = GetCurrentRegionWelfare(out string regName);
                    zoomTitleLabel.text = $"{regName.ToUpperInvariant()} • W.LV {welfare} (2/3)";
                    break;
                case MapZoomState.CloseUp:
                    zoomTitleLabel.text = "TRAIN TELEMETRY (3/3)";
                    break;
            }
        }

        private static int GetCurrentRegionWelfare(out string regionName)
        {
            regionName = "PINE VALLEY";
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Definitions == null) return 0;
            foreach (RegionDef r in ctx.Definitions.All<RegionDef>())
            {
                regionName = r.DisplayName;
                return ctx.Development.GetRegionWelfareLevel(r);
            }
            return 0;
        }

        private void OnEnable()
        {
            EventBus.Subscribe<FleetChanged>(OnFleetChanged);
            EventBus.Subscribe<TownLevelChanged>(OnTownChanged);
            EventBus.Subscribe<RegionWelfareChanged>(OnWelfareChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<FleetChanged>(OnFleetChanged);
            EventBus.Unsubscribe<TownLevelChanged>(OnTownChanged);
            EventBus.Unsubscribe<RegionWelfareChanged>(OnWelfareChanged);
        }

        private void OnFleetChanged(FleetChanged _) => RebuildActiveRouteHighlight();
        private void OnTownChanged(TownLevelChanged _) => RefreshStationLevelLabels();
        private void OnWelfareChanged(RegionWelfareChanged _) => RefreshZoomTitle();

        private void RefreshStationLevelLabels()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null) return;
            foreach (StationDef st in ctx.Network.Stations)
            {
                if (!stationPinsById.TryGetValue(st.Id, out MapStationPinView pin) || pin == null) continue;
                int lv = ctx.Development.GetStationLevel(st);
                pin.RefreshLabel(lv);
            }
            RefreshZoomTitle();
        }

        private void RebuildActiveRouteHighlight()
        {
            foreach (GameObject go in dynamicRouteLines)
            {
                if (go != null) Destroy(go);
            }
            dynamicRouteLines.Clear();

            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet.Trains.Count == 0 || routeHighlightLayer == null) return;

            RouteData route = ctx.Fleet.Trains[0].route;
            if (route == null || route.stops.Count < 2) return;

            for (int i = 1; i < route.stops.Count; i++)
                AddHighlightSegment(route.stops[i - 1], route.stops[i]);

            if (route.mode == RouteMode.Loop && route.stops.Count >= 3)
                AddHighlightSegment(route.stops[route.stops.Count - 1], route.stops[0]);
        }

        private void AddHighlightSegment(string aId, string bId)
        {
            if (!stationScreenPositions.TryGetValue(aId, out Vector2 a)) return;
            if (!stationScreenPositions.TryGetValue(bId, out Vector2 b)) return;
            RectTransform line = UiBuilder.CreateLine("ActiveLeg", routeHighlightLayer, a, b,
                activeRouteThickness, activeRouteHighlightColor);
            if (lineSprite != null)
            {
                var img = line.GetComponent<UnityEngine.UI.Image>();
                if (img != null) img.sprite = lineSprite;
            }
            dynamicRouteLines.Add(line.gameObject);
        }

        private void Update()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet.Trains.Count == 0) return;

            TrainState train = ctx.Fleet.Trains[0];

            if (zoomState == MapZoomState.Region && trainMarker != null && train.route.stops.Count > 0)
            {
                string fromId = train.route.stops[Mathf.Clamp(train.stopIndex, 0, train.route.stops.Count - 1)];
                if (train.docked || train.route.stops.Count < 2)
                {
                    if (stationScreenPositions.TryGetValue(fromId, out Vector2 p))
                        trainMarker.anchoredPosition = p;
                }
                else
                {
                    string toId = train.route.stops[Mathf.Clamp(train.nextStopIndex, 0, train.route.stops.Count - 1)];
                    if (stationScreenPositions.TryGetValue(fromId, out Vector2 a) &&
                        stationScreenPositions.TryGetValue(toId, out Vector2 b))
                    {
                        trainMarker.anchoredPosition = Vector2.Lerp(a, b, ctx.Fleet.GetNormalizedProgress(train));
                    }
                }
            }
            else if (zoomState == MapZoomState.CloseUp && closeUpInfoText != null)
            {
                TrainStats stats = ctx.Fleet.GetStats(train);
                float p = train.docked ? 0f : ctx.Fleet.GetNormalizedProgress(train);
                string status;
                if (train.brokenDown) status = "BROKEN DOWN (0%)";
                else if (train.docked && train.route.stops.Count > 0)
                {
                    string st = ctx.Network.Name(train.route.stops[Mathf.Clamp(train.stopIndex, 0, train.route.stops.Count - 1)]);
                    status = $"Docked at {st} ({train.dockRemaining:F1}s)";
                }
                else if (train.route.stops.Count >= 2)
                {
                    string a = ctx.Network.Name(train.route.stops[train.stopIndex]).Split(' ')[0];
                    string b = ctx.Network.Name(train.route.stops[train.nextStopIndex]).Split(' ')[0];
                    status = $"{a} → {b} ({p * 100f:0}%)";
                }
                else status = "No route";

                BigNumber grossMin = ctx.Fleet.EstimateIncomePerMinute(train);
                BigNumber wearMin = ctx.Fleet.EstimateMaintenanceCostPerMinute(train);

                closeUpInfoText.text =
                    $"{train.name} — {status}\n" +
                    $"Speed: {ctx.Fleet.GetCurrentSpeed(train):F1} / {ctx.Fleet.GetEffectiveMaxSpeed(train, stats):F1} u/s\n" +
                    $"Condition: {train.condition * 100d:0}%  (AutoRepair: {(train.autoRepair ? "ON" : "OFF")})\n" +
                    $"Gross: +${grossMin}/m   Wear: -${wearMin}/m\n" +
                    $"Passengers: {stats.PassengerCapacity:0} (x{stats.Comfort:F2})   Cargo: {stats.CargoCapacity:0}";

                if (closeUpProgressBarFill != null)
                    closeUpProgressBarFill.anchorMax = new Vector2(Mathf.Clamp01(p), 1f);
            }
        }

#if UNITY_EDITOR
        [ContextMenu("Save Scene Pin Positions To StationDef Assets")]
        public void SaveScenePinPositionsToAssets()
        {
            if (preplacedStationPins == null) return;
            int updated = 0;
            foreach (MapStationPinView pin in preplacedStationPins)
            {
                if (pin == null || pin.Station == null || pin.PinRect == null) continue;
                UnityEditor.Undo.RecordObject(pin.Station, "Sync Station Map Position");
                pin.Station.SetMapPositionInEditor(pin.PinRect.anchoredPosition);
                UnityEditor.EditorUtility.SetDirty(pin.Station);
                updated++;
            }
            UnityEditor.AssetDatabase.SaveAssets();
            Debug.Log($"[TrainIdle] Saved {updated} city pin position(s) from Scene to StationDef assets.");
        }
#endif
    }
}
