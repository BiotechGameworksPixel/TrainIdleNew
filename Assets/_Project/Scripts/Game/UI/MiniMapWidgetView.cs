using System;
using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Bottom-right framed mini-map device matching the user's screenshot.
    /// Supports the 3 zoom states from the design doc:
    /// 0 = Global Map, 1 = Main Region Map (with clickable stations, Town Lv badges &amp; live train marker),
    /// 2 = Close-Up Telemetry (condition, wear, speed, welfare).
    /// </summary>
    public sealed class MiniMapWidgetView : MonoBehaviour
    {
        public enum MapZoomState
        {
            Global = 0,
            Region = 1,
            CloseUp = 2
        }

        private readonly Dictionary<string, Vector2> stationScreenPositions = new Dictionary<string, Vector2>();
        private readonly Dictionary<string, UnityEngine.UI.Text> stationLabels = new Dictionary<string, UnityEngine.UI.Text>();
        private readonly List<GameObject> dynamicRouteLines = new List<GameObject>();

        private Action onToggleManagement;
        private Action<StationDef> onStationClicked;

        private MapZoomState zoomState = MapZoomState.Region;
        private UnityEngine.UI.Text topTabLabel;
        private UnityEngine.UI.Text zoomTitleLabel;

        private GameObject globalLayer;
        private RectTransform regionLayer;
        private RectTransform routeHighlightLayer;
        private RectTransform trainMarker;

        private GameObject closeUpLayer;
        private UnityEngine.UI.Text closeUpInfoText;
        private RectTransform closeUpProgressBarFill;

        public void Build(Transform parent, Action toggleManagementCallback, Action<StationDef> stationClickedCallback)
        {
            onToggleManagement = toggleManagementCallback;
            onStationClicked = stationClickedCallback;

            RectTransform root = GetComponent<RectTransform>();
            root.SetParent(parent, false);
            root.anchorMin = new Vector2(0.77f, 0f);
            root.anchorMax = new Vector2(1f, 0f);
            root.pivot = new Vector2(1f, 0f);
            root.anchoredPosition = Vector2.zero;
            root.sizeDelta = new Vector2(0f, 305f);

            UnityEngine.UI.Button tabBtn = UiBuilder.CreateButton("TopModeTab", root, "▲  MANAGE  ▲", 12,
                new Color(0.45f, 0.43f, 0.48f), new Color(0.95f, 0.95f, 0.97f),
                () => onToggleManagement?.Invoke(), out topTabLabel);
            RectTransform tabRt = tabBtn.GetComponent<RectTransform>();
            tabRt.anchorMin = new Vector2(0.5f, 1f);
            tabRt.anchorMax = new Vector2(0.5f, 1f);
            tabRt.pivot = new Vector2(0.5f, 1f);
            tabRt.anchoredPosition = Vector2.zero;
            tabRt.sizeDelta = new Vector2(160f, 30f);

            UnityEngine.UI.Image frame = UiBuilder.CreatePanel("DeviceFrame", root, new Color(0.36f, 0.34f, 0.39f),
                new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            frame.rectTransform.offsetMin = Vector2.zero;
            frame.rectTransform.offsetMax = new Vector2(0f, -26f);

            UnityEngine.UI.Image screen = UiBuilder.CreatePanel("MapScreen", frame.transform, new Color(0.56f, 0.67f, 0.36f),
                new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            screen.rectTransform.offsetMin = new Vector2(16f, 16f);
            screen.rectTransform.offsetMax = new Vector2(-16f, -16f);
            screen.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();

            BuildGlobalLayer(screen.rectTransform);
            BuildRegionLayer(screen.rectTransform);
            BuildCloseUpLayer(screen.rectTransform);

            UnityEngine.UI.Image titleBadge = UiBuilder.CreatePanel("ZoomBadge", screen.transform,
                new Color(0.14f, 0.18f, 0.13f, 0.78f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(8f, -8f), new Vector2(176f, 22f), new Vector2(0f, 1f));
            zoomTitleLabel = UiBuilder.CreateText("ZoomLabel", titleBadge.transform, "REGION: PINE VALLEY", 11,
                new Color(0.92f, 0.96f, 0.85f), TextAnchor.MiddleCenter, FontStyle.Bold);

            UnityEngine.UI.Button plusBtn = UiBuilder.CreateButton("ZoomInButton", screen.transform, "+", 18,
                new Color(0.22f, 0.28f, 0.18f, 0.9f), new Color(0.92f, 0.97f, 0.86f),
                () => SetZoomState((MapZoomState)Mathf.Min((int)MapZoomState.CloseUp, (int)zoomState + 1)), out _);
            RectTransform plusRt = plusBtn.GetComponent<RectTransform>();
            plusRt.anchorMin = new Vector2(1f, 1f);
            plusRt.anchorMax = new Vector2(1f, 1f);
            plusRt.pivot = new Vector2(1f, 1f);
            plusRt.anchoredPosition = new Vector2(-8f, -8f);
            plusRt.sizeDelta = new Vector2(30f, 30f);

            UnityEngine.UI.Button minusBtn = UiBuilder.CreateButton("ZoomOutButton", screen.transform, "-", 18,
                new Color(0.22f, 0.28f, 0.18f, 0.9f), new Color(0.92f, 0.97f, 0.86f),
                () => SetZoomState((MapZoomState)Mathf.Max((int)MapZoomState.Global, (int)zoomState - 1)), out _);
            RectTransform minusRt = minusBtn.GetComponent<RectTransform>();
            minusRt.anchorMin = new Vector2(1f, 1f);
            minusRt.anchorMax = new Vector2(1f, 1f);
            minusRt.pivot = new Vector2(1f, 1f);
            minusRt.anchoredPosition = new Vector2(-8f, -42f);
            minusRt.sizeDelta = new Vector2(30f, 30f);

            PopulateNetworkGraph();
            SetZoomState(MapZoomState.Region);
        }

        public void SetManagementLabel(bool expanded)
        {
            if (topTabLabel != null)
                topTabLabel.text = expanded ? "▼  COMPACT  ▼" : "▲  MANAGE  ▲";
        }

        private void BuildGlobalLayer(RectTransform screen)
        {
            globalLayer = UiBuilder.CreateRect("GlobalLayer", screen, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;

            UiBuilder.CreateLine("GlobalLink1", globalLayer.transform, new Vector2(-70f, -15f), new Vector2(35f, 35f), 4f, new Color(0.3f, 0.35f, 0.25f));
            UiBuilder.CreateLine("GlobalLink2", globalLayer.transform, new Vector2(-70f, -15f), new Vector2(75f, -40f), 4f, new Color(0.3f, 0.35f, 0.25f));

            UnityEngine.UI.Button pineBtn = UiBuilder.CreateButton("RegionPineValley", globalLayer.transform,
                "Pine Valley\n[Active]", 11, new Color(0.20f, 0.46f, 0.24f), Color.white,
                () => SetZoomState(MapZoomState.Region), out _);
            pineBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-70f, -15f);
            pineBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(104f, 44f);

            UnityEngine.UI.Image coldNode = UiBuilder.CreatePanel("RegionFrostpeak", globalLayer.transform,
                new Color(0.25f, 0.33f, 0.42f, 0.85f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(35f, 35f), new Vector2(110f, 40f));
            UiBuilder.CreateText("Label", coldNode.transform, "Frostpeak\n[Cold • Locked]", 10, new Color(0.8f, 0.88f, 0.96f), TextAnchor.MiddleCenter);

            UnityEngine.UI.Image hotNode = UiBuilder.CreatePanel("RegionSunscorch", globalLayer.transform,
                new Color(0.48f, 0.31f, 0.20f, 0.85f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(75f, -40f), new Vector2(110f, 40f));
            UiBuilder.CreateText("Label", hotNode.transform, "Sunscorch\n[Hot • Locked]", 10, new Color(0.96f, 0.86f, 0.75f), TextAnchor.MiddleCenter);
        }

        private void BuildRegionLayer(RectTransform screen)
        {
            regionLayer = UiBuilder.CreateRect("RegionLayer", screen, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            UiBuilder.CreatePanel("Lake", regionLayer, new Color(0.42f, 0.67f, 0.82f, 0.9f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-24f, -10f),
                new Vector2(88f, 52f), raycastTarget: false);

            routeHighlightLayer = UiBuilder.CreateRect("RouteHighlights", regionLayer, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            UnityEngine.UI.Image markerImg = UiBuilder.CreatePanel("TrainMarker", regionLayer,
                new Color(0.86f, 0.20f, 0.16f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(18f, 12f), raycastTarget: false);
            UiBuilder.CreatePanel("MarkerCab", markerImg.transform, new Color(0.98f, 0.92f, 0.75f),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-3f, 3f), new Vector2(5f, 5f), raycastTarget: false);
            trainMarker = markerImg.rectTransform;
        }

        private void BuildCloseUpLayer(RectTransform screen)
        {
            closeUpLayer = UiBuilder.CreateRect("CloseUpLayer", screen, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;

            UnityEngine.UI.Image card = UiBuilder.CreatePanel("TelemetryCard", closeUpLayer.transform,
                new Color(0.16f, 0.22f, 0.15f, 0.88f), new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            card.rectTransform.offsetMin = new Vector2(12f, 12f);
            card.rectTransform.offsetMax = new Vector2(-46f, -38f);

            closeUpInfoText = UiBuilder.CreateText("TelemetryText", card.transform, "", 11,
                new Color(0.92f, 0.97f, 0.88f), TextAnchor.UpperLeft);
            closeUpInfoText.rectTransform.offsetMin = new Vector2(10f, 26f);
            closeUpInfoText.rectTransform.offsetMax = new Vector2(-10f, -8f);

            UnityEngine.UI.Image barBg = UiBuilder.CreatePanel("ProgressBarBg", card.transform,
                new Color(0.08f, 0.11f, 0.08f), new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 10f), new Vector2(-20f, 10f), new Vector2(0.5f, 0f));
            closeUpProgressBarFill = UiBuilder.CreatePanel("Fill", barBg.transform,
                new Color(0.92f, 0.74f, 0.24f), new Vector2(0f, 0f), new Vector2(0f, 1f),
                Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f)).rectTransform;
        }

        private void PopulateNetworkGraph()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || regionLayer == null) return;

            stationScreenPositions.Clear();
            stationLabels.Clear();
            foreach (StationDef s in ctx.Network.Stations)
                stationScreenPositions[s.Id] = s.MapPosition;

            foreach (TrackDef t in ctx.Network.Tracks)
            {
                if (!stationScreenPositions.TryGetValue(t.StationA.Id, out Vector2 a)) continue;
                if (!stationScreenPositions.TryGetValue(t.StationB.Id, out Vector2 b)) continue;
                Color c = t.Scenic ? new Color(0.28f, 0.44f, 0.30f) : new Color(0.32f, 0.27f, 0.24f);
                UiBuilder.CreateLine($"Track_{t.Id}", regionLayer, a, b, 5f, c);
            }

            routeHighlightLayer.SetAsLastSibling();

            foreach (StationDef station in ctx.Network.Stations)
            {
                StationDef captured = station;
                Vector2 pos = station.MapPosition;

                UnityEngine.UI.Button pin = UiBuilder.CreateButton($"Pin_{station.Id}", regionLayer, "", 10,
                    new Color(0.96f, 0.96f, 0.98f), Color.black,
                    () => onStationClicked?.Invoke(captured), out _);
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
                stationLabels[station.Id] = lbl;
            }

            trainMarker.SetAsLastSibling();
            RebuildActiveRouteHighlight();
            RefreshStationLevelLabels();
        }

        private void SetZoomState(MapZoomState next)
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
                    int welfare = GetCurrentRegionWelfare();
                    zoomTitleLabel.text = $"PINE VALLEY • W.LV {welfare} (2/3)";
                    break;
                case MapZoomState.CloseUp:
                    zoomTitleLabel.text = "TRAIN TELEMETRY (3/3)";
                    break;
            }
        }

        private static int GetCurrentRegionWelfare()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Definitions == null) return 0;
            foreach (RegionDef r in ctx.Definitions.All<RegionDef>())
                return ctx.Development.GetRegionWelfareLevel(r);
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
                if (!stationLabels.TryGetValue(st.Id, out UnityEngine.UI.Text lbl) || lbl == null) continue;
                int lv = ctx.Development.GetStationLevel(st);
                lbl.text = lv > 0 ? $"{st.DisplayName} [Lv.{lv}]" : st.DisplayName;
            }
            RefreshZoomTitle();
        }

        private void RebuildActiveRouteHighlight()
        {
            foreach (GameObject go in dynamicRouteLines) Destroy(go);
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
            RectTransform line = UiBuilder.CreateLine("ActiveLeg", routeHighlightLayer, a, b, 3f, new Color(0.98f, 0.82f, 0.25f));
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
                    $"Condition: {train.condition * 100f:0}%  (AutoRepair: {(train.autoRepair ? "ON" : "OFF")})\n" +
                    $"Gross: +${grossMin}/m   Wear: -${wearMin}/m\n" +
                    $"Passengers: {stats.PassengerCapacity:0} (x{stats.Comfort:F2})   Cargo: {stats.CargoCapacity:0}";

                if (closeUpProgressBarFill != null)
                    closeUpProgressBarFill.anchorMax = new Vector2(Mathf.Clamp01(p), 1f);
            }
        }
    }
}
