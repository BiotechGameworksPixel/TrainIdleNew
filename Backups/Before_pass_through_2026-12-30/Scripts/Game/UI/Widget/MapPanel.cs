using System.Collections.Generic;
using System.Text;
using TMPro;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The big world map (train rail ▸ Map, or M). Shows a copy of the mini-map's region map — map art, pixel tracks,
    /// station pins and trains — that you zoom (wheel, +/−, Fit) and pan (drag). The arrows at the bottom go from region
    /// to region. The right column lists the stops of the selected line as a reminder. Clicking a station starts a new
    /// route in its place: each click adds a stop (the stations in between are filled in along the shortest track).
    /// Cancel goes back to the reminder, Clear starts the new route again, Apply gives it to the train.
    /// The panel frame, viewport and buttons are normal objects in PF_Panel_Map; the map itself is copied at runtime.
    /// </summary>
    public sealed class MapPanel : WidgetPanel
    {
        [Header("Map view")]
        [SerializeField] private RectTransform viewport;
        [SerializeField] private RectTransform content;
        [SerializeField] private MapZoomPan zoomPan;
        [SerializeField] private UnityEngine.UI.Button zoomInButton;
        [SerializeField] private UnityEngine.UI.Button zoomOutButton;
        [SerializeField] private UnityEngine.UI.Button fitButton;
        [Tooltip("Arrows with the name of the line being planned.")]
        [SerializeField] private UiStepper lineStepper;
        [Tooltip("Arrows with the name of the region in view, at the bottom of the map.")]
        [SerializeField] private UiStepper regionStepper;
        [Tooltip("The arrows also go to the lands for later (areas of the map without a RegionDef). Off = only regions you can play.")]
        [SerializeField] private bool showLaterRegions = true;
        [Tooltip("Card shown next to the station under the mouse.")]
        [SerializeField] private TownCardView townCard;

        [Header("Ping-Pong / Loop (above the stops)")]
        [SerializeField] private GameObject modeRow;
        [SerializeField] private UiButton pingPongButton;
        [SerializeField] private UiButton loopButton;

        [Header("Look")]
        [Tooltip("How big the station pins and train markers are on screen, compared to the mini-map (they don't grow with the zoom).")]
        [SerializeField, Min(0.25f)] private float pinScreenScale = 1f;
        [Tooltip("Space kept between a station's name and the edge of the map.")]
        [SerializeField, Min(0f)] private float nameMargin = 8f;
        [Tooltip("Closest zoom, as a multiple of the zoom that fits the whole map.")]
        [SerializeField, Min(1f)] private float maxZoom = 6f;
        [Tooltip("Zoom the map opens with, around the selected line (1 = the map's own pixels, 0 = the whole map).")]
        [SerializeField, Min(0f)] private float openingZoom = 1f;
        [Tooltip("Zoomed out further than this, stations show only their name (no level or price).")]
        [SerializeField, Min(0f)] private float detailsFromZoom = 0.75f;
        [Tooltip("Tint of tracks you can't use yet.")]
        [SerializeField] private Color lockedTrackColor = new Color(1f, 1f, 1f, 0.5f);

        private readonly List<string> draft = new List<string>();
        private RouteMode draftMode = RouteMode.PingPong;
        private int draftTrainId = -1;
        private bool planning;       // a new route is being made; otherwise the column shows the line's own
        private bool onlyModeChanged; // the plan is the line's own route with the other mode

        private MapRegions regions;
        private MapDef regionMap;
        private int regionShown = -1, movesSeen = -1;

        private RectTransform mapCopy;
        private readonly Dictionary<string, MapStationPinView> pins = new Dictionary<string, MapStationPinView>();
        private readonly Dictionary<string, MapTownView> towns = new Dictionary<string, MapTownView>();
        private readonly Dictionary<MapStationPinView, float> nameX = new Dictionary<MapStationPinView, float>(); // where each name sits by itself
        private readonly Dictionary<string, CurvedTrackGraphic> trackByPair = new Dictionary<string, CurvedTrackGraphic>();
        private readonly Dictionary<CurvedTrackGraphic, (TrackDef track, Color open)> curves = new Dictionary<CurvedTrackGraphic, (TrackDef, Color)>();
        private readonly List<CurvedTrackGraphic> selection = new List<CurvedTrackGraphic>();
        private PixelTrackRenderer pixels;
        private RectTransform trainMarker;
        private readonly List<RectTransform> otherMarkers = new List<RectTransform>();

        public override WidgetPanelId Id => WidgetPanelId.Map;
        public override string Title => "Map";

        /// <summary>The stops being planned (station ids).</summary>
        public IReadOnlyList<string> Draft => draft;
        public RouteMode DraftMode => draftMode;
        /// <summary>A new route is being made (it can still be empty). Otherwise the column shows the current one.</summary>
        public bool IsPlanning => planning;
        public MapRegions Regions => regions;
        public int RegionShown => regionShown;
        public bool HasMap => mapCopy != null;
        public MapZoomPan ZoomPan => zoomPan;
        public IReadOnlyDictionary<string, MapStationPinView> Pins => pins;

        public void ConfigureMap(RectTransform view, RectTransform mapContent, MapZoomPan zp, UnityEngine.UI.Button plus,
            UnityEngine.UI.Button minus, UnityEngine.UI.Button fit, UiStepper lines, TownCardView card)
        {
            viewport = view; content = mapContent; zoomPan = zp;
            zoomInButton = plus; zoomOutButton = minus; fitButton = fit; lineStepper = lines; townCard = card;
        }

        public void ConfigurePlanning(UiStepper region, GameObject modes, UiButton pingPong, UiButton loop)
        {
            regionStepper = region; modeRow = modes; pingPongButton = pingPong; loopButton = loop;
        }

        // ------------------------------------------------------------------ Planning

        /// <summary>
        /// Adds a station to the plan. If it isn't next to the last stop, the stations in between (shortest way along
        /// the tracks) are added too. The first click puts the current route aside and starts a new one at that station.
        /// </summary>
        public void AddStop(StationDef station)
        {
            GameContext ctx = GameContext.Current;
            if (station == null || ctx == null) return;
            string locked = ctx.Access?.GetStationLockReason(station);
            if (locked != null)
            {
                // A click on a locked neighbour opens it (the card says for how much); the HUD announces it.
                if (!ctx.Access.TryOpenStation(station, ctx.Wallet, out string why)) Toast(why);
                RefreshPins(ctx);
                if (hovered != null) ShowCard(hovered);
                return;
            }

            if (!planning)
            {
                RouteData line = CurrentLine(ctx);
                draftMode = line != null ? line.mode : RouteMode.PingPong;
                draft.Clear();
                planning = true;
            }
            if (draft.Count == 0)
            {
                draft.Add(station.Id);
                onlyModeChanged = false;
                Changed();
                return;
            }
            string last = draft[draft.Count - 1];
            if (last == station.Id) { Toast($"{station.DisplayName} is already the last stop."); return; }

            List<string> path = FindOpenPath(ctx, last, station.Id);
            if (path == null || path.Count < 2)
            {
                Toast($"No open track connects {ctx.Network.Name(last)} to {station.DisplayName}.");
                return;
            }
            for (int i = 1; i < path.Count; i++) draft.Add(path[i]);
            onlyModeChanged = false;
            if (path.Count > 2)
                Toast(path.Count == 3
                    ? $"{ctx.Network.Name(path[1])} is on the way: added it too."
                    : $"Added {path.Count - 2} stations on the way (via {ctx.Network.Name(path[1])}).");
            Changed();
        }

        public void RemoveStopAt(int index)
        {
            if (index < 0 || index >= draft.Count) return;
            draft.RemoveAt(index);
            onlyModeChanged = false;
            // Keep the plan drivable: drop stops that no longer connect to the one before them.
            GameContext ctx = GameContext.Current;
            if (ctx != null)
                for (int i = draft.Count - 1; i >= 1; i--)
                    if (draft[i] == draft[i - 1] || ctx.Network.FindTrack(draft[i - 1], draft[i]) == null)
                    {
                        List<string> path = FindOpenPath(ctx, draft[i - 1], draft[i]);
                        if (path == null || path.Count < 2) draft.RemoveAt(i);
                        else if (path.Count > 2) draft.InsertRange(i, path.GetRange(1, path.Count - 2));
                    }
            Changed();
        }

        /// <summary>Takes all stops off the new route; you are still making one.</summary>
        public void ClearDraft()
        {
            draft.Clear();
            onlyModeChanged = false;
            Changed();
        }

        /// <summary>Forgets the new route: the line keeps the one it has.</summary>
        public void CancelPlan()
        {
            EndPlan();
            Changed();
        }

        private void EndPlan()
        {
            draft.Clear();
            planning = onlyModeChanged = false;
        }

        /// <summary>
        /// Ping-Pong or Loop for the new route. With no new route yet it starts one with the line's own stops, so changing
        /// only this doesn't take clicking them all again; changing it back ends that.
        /// </summary>
        public void SetMode(RouteMode mode)
        {
            RouteData line = CurrentLine(GameContext.Current);
            if (!planning)
            {
                if (line == null || line.stops.Count < 2 || line.mode == mode) return;
                draft.Clear();
                draft.AddRange(line.stops);
                planning = onlyModeChanged = true;
            }
            else if (draftMode == mode) return;
            else if (onlyModeChanged && line != null && line.mode == mode)
            {
                CancelPlan();
                return;
            }
            draftMode = mode;
            Changed();
        }

        private static RouteData CurrentLine(GameContext ctx) =>
            ctx != null && ctx.Fleet.Trains.Count > 0 ? FleetManager.LineOf(ctx.Fleet.GetSelectedTrain()) : null;

        /// <summary>Gives the selected line the planned route. False (with a reason) when it can't run.</summary>
        public bool ApplyDraft(out string reason)
        {
            reason = null;
            GameContext ctx = GameContext.Current;
            if (ctx == null) { reason = "No game running."; return false; }
            TrainState train = ctx.Fleet.GetSelectedTrain();
            if (train == null) { reason = "No train line selected."; return false; }
            RouteData candidate = PlannedLine(ctx);
            if (!ctx.Fleet.TrySetRoute(train.id, candidate, out reason)) return false;
            EndPlan();
            Changed();
            return true;
        }

        /// <summary>The plan as a line a train can run. A loop that doesn't end next to its first stop drives back along the shortest track.</summary>
        private RouteData PlannedLine(GameContext ctx)
        {
            List<string> stops = new List<string>(draft);
            if (draftMode == RouteMode.Loop && stops.Count >= 2 && ctx.Network.FindTrack(stops[stops.Count - 1], stops[0]) == null)
            {
                List<string> back = FindOpenPath(ctx, stops[stops.Count - 1], stops[0]);
                if (back != null && back.Count > 2) stops.AddRange(back.GetRange(1, back.Count - 2));
            }
            return new RouteData { mode = draftMode, stops = stops };
        }

        private static List<string> FindOpenPath(GameContext ctx, string from, string to) =>
            ctx.Network.FindPath(from, to, t => ctx.Access == null || ctx.Access.IsTrackUnlocked(t));

        private void Changed()
        {
            Preview();
            UpdateSelection();
            if (IsOpen) RefreshNow();
        }

        /// <summary>The mini-map shows the plan too, with the way back of a loop.</summary>
        private void Preview()
        {
            GameContext ctx = GameContext.Current;
            RoutePlanPreview.Set(ctx != null && draft.Count >= 2 ? PlannedLine(ctx).stops : draft, draftMode);
        }

        // ------------------------------------------------------------------ Panel

        protected override void OnOpened()
        {
            WireButtons();
            EnsureMap();
            if (zoomPan != null) zoomPan.SetHome(openingZoom, LineMiddle(GameContext.Current));
            Preview();
            UpdateSelection();
        }

        /// <summary>Middle of the selected line's stations, or of every open station when it has no line yet.</summary>
        private Vector2 LineMiddle(GameContext ctx)
        {
            if (ctx == null) return Vector2.zero;
            RouteData line = ctx.Fleet.Trains.Count > 0 ? FleetManager.LineOf(ctx.Fleet.GetSelectedTrain()) : null;
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (KeyValuePair<string, MapStationPinView> kv in pins)
            {
                bool counts = line != null ? line.stops.Contains(kv.Key) : ctx.Access.IsStationUnlocked(kv.Key);
                if (!counts || kv.Value == null) continue;
                min = Vector2.Min(min, kv.Value.PinRect.anchoredPosition);
                max = Vector2.Max(max, kv.Value.PinRect.anchoredPosition);
            }
            return min.x <= max.x ? (min + max) * 0.5f : Vector2.zero;
        }

        protected override void OnClosed()
        {
            RoutePlanPreview.Clear();
            if (draft.Count == 0) EndPlan(); // nothing to come back to
            hovered = null;
            if (townCard != null) townCard.Hide();
        }

        private bool wired;

        private void WireButtons()
        {
            if (wired) return;
            wired = true;
            if (zoomInButton != null) zoomInButton.onClick.AddListener(() => zoomPan?.ZoomIn());
            if (zoomOutButton != null) zoomOutButton.onClick.AddListener(() => zoomPan?.ZoomOut());
            if (fitButton != null) fitButton.onClick.AddListener(() => zoomPan?.Fit());
        }

        protected override void Refresh(GameContext ctx, TrainState train)
        {
            if (train == null) return;
            if (train.id != draftTrainId)
            {
                // A plan belongs to one line; a brand-new line starts at the station it was built at.
                draftTrainId = train.id;
                EndPlan();
                if (!FleetManager.HasLine(train) && train.route != null && train.route.stops.Count == 1)
                {
                    planning = true;
                    draftMode = RouteMode.PingPong;
                    draft.Add(train.route.stops[0]);
                }
                Preview();
            }
            EnsureMap();
            RefreshPins(ctx);
            UpdateSelection();
            if (lineStepper != null)
                lineStepper.SetChoice(train.name, () => ControlPanelView.StepLine(-1), () => ControlPanelView.StepLine(1), ctx.Fleet.Trains.Count > 1);
            RefreshRegion();
            RefreshColumn(ctx, train);
        }

        private void RefreshColumn(GameContext ctx, TrainState train)
        {
            PanelColumn col = right != null ? right : left;
            if (col == null) return;
            col.ShowBar(false);
            RefreshMode(ctx);
            if (planning) ShowPlan(col, ctx, train);
            else ShowCurrentRoute(col, ctx, train);
        }

        private void RefreshMode(GameContext ctx)
        {
            RouteData line = CurrentLine(ctx);
            bool show = planning || (line != null && line.stops.Count >= 2);
            if (modeRow != null && modeRow.activeSelf != show) modeRow.SetActive(show);
            if (!show) return;
            RouteMode mode = planning ? draftMode : line.mode;
            if (pingPongButton != null)
                pingPongButton.Set("Ping-Pong", () => SetMode(RouteMode.PingPong), true, UiButtonStyle.Secondary).SetChosen(mode == RouteMode.PingPong);
            if (loopButton != null)
                loopButton.Set("Loop", () => SetMode(RouteMode.Loop), true, UiButtonStyle.Secondary).SetChosen(mode == RouteMode.Loop);
        }

        /// <summary>A small reminder: how the line is doing and its stops, one low row each.</summary>
        private static void ShowCurrentRoute(PanelColumn col, GameContext ctx, TrainState train)
        {
            RouteData line = FleetManager.LineOf(train);
            LineEstimate now = ctx.Fleet.EstimateLine(train);
            col.SetHeader("Current route");
            col.SetInfo(now.IsValid
                ? $"{UiFormat.TrainStatus(ctx, train)}\n+${now.NetPerMinute}/min · {UiFormat.Line(now)}"
                : UiFormat.TrainStatus(ctx, train));
            col.BeginRows();
            if (line != null && line.stops.Count >= 2)
                for (int i = 0; i < line.stops.Count; i++)
                {
                    StationDef st = ctx.Network.GetStation(line.stops[i]);
                    col.AddRow()
                        .SetText($"{i + 1}. {(st != null ? st.DisplayName : line.stops[i])}")
                        .SetTooltip(st != null ? $"Wants {st.Wants(ctx.Development.GetStationLevel(st))}. {UiFormat.FitShort(ctx.Fleet.GetTownFit(train, st))}\n{UiFormat.Orders(ctx.Fleet, st)}" : null);
                }
            col.EndRows("No route yet. Click its first station.");
            col.HideFootersFrom(0);
        }

        private void ShowPlan(PanelColumn col, GameContext ctx, TrainState train)
        {
            LineEstimate now = ctx.Fleet.EstimateLine(train);
            RouteData line = PlannedLine(ctx);
            StringBuilder info = new StringBuilder();
            if (draft.Count == 1) info.Append("Click the next station.");
            else if (draft.Count >= 2)
            {
                LineEstimate plan = ctx.Fleet.EstimateLine(train, line);
                if (train.wagons.Count == 0) info.Append("Add wagons in the Shop to see what it earns.");
                else if (plan.IsValid)
                {
                    info.Append($"+${plan.NetPerMinute}/min{(now.IsValid ? $" ({UiFormat.Change(now.NetPerMinute, plan.NetPerMinute)})" : "")} · {UiFormat.Line(plan)}");
                    double others = ctx.Fleet.EstimateOtherLinesChange(train, line);
                    if (System.Math.Abs(others) >= 0.5d)
                        info.Append($"\nYour other lines: {(others < 0d ? "-" : "+")}${new TrainIdle.Core.BigNumber(System.Math.Abs(others))}/min");
                    if (plan.WornOut) info.Append("\nToo long for this locomotive: it is worn out before it can rest.");
                }
            }
            col.SetHeader("New route");
            col.SetInfo(info.ToString());

            // How busy each town is with this plan running.
            Dictionary<string, TownTraffic> traffic = ctx.Fleet.GetTraffic(train, draft.Count >= 2 ? line : null);
            col.BeginRows();
            for (int i = 0; i < draft.Count; i++)
            {
                int index = i;
                StationDef st = ctx.Network.GetStation(draft[i]);
                int level = st != null ? ctx.Development.GetStationLevel(st) : 0;
                traffic.TryGetValue(draft[i], out TownTraffic here);
                string busy = UiFormat.Busy(ctx.Fleet, here);
                col.AddRow()
                    .SetIcon(st != null ? st.Icon : null)
                    .SetText($"{i + 1}. {(st != null ? st.DisplayName : draft[i])}",
                        st != null ? $"Wants {st.Wants(level)}\n{(level > 0 ? $"Town Lv.{level}, " : "")}{UiFormat.FitShort(ctx.Fleet.GetTownFit(train, st))}{(busy.Length > 0 ? "\n" + busy : "")}" : null)
                    .SetTooltip(st != null ? UiFormat.Orders(ctx.Fleet, st) : null)
                    .SetButtonA("✗", () => RemoveStopAt(index), true, UiButtonStyle.Danger)
                    .SetState(i == 0);
            }
            // A loop that doesn't end next to its first stop: the stations it passes on the way back.
            for (int i = draft.Count; i < line.stops.Count; i++)
                col.AddRow().SetText($"{i + 1}. {ctx.Network.Name(line.stops[i])}", "On the way back").SetState(false, true);
            col.EndRows("Click the first station.");

            col.SetFooter(0, "Cancel", CancelPlan, true, UiButtonStyle.Danger);
            col.SetFooter(1, "Clear", ClearDraft, draft.Count > 0, UiButtonStyle.Secondary);
            col.SetFooter(2, "Apply", () =>
            {
                if (ApplyDraft(out string reason)) Toast(UiFormat.NewLine(ctx, train));
                else Toast(reason);
            }, draft.Count >= 2, UiButtonStyle.Main);
            col.HideFootersFrom(3);
        }

        // ------------------------------------------------------------------ Regions

        /// <summary>The name follows what you look at, unless the arrows just brought you there.</summary>
        private void RefreshRegion()
        {
            if (regionStepper == null || zoomPan == null || regions == null) return;
            if (movesSeen != zoomPan.Moves)
            {
                movesSeen = zoomPan.Moves;
                int at = regions.IndexAt(zoomPan.Focus * MapUnitsPerContent);
                if (at >= 0) regionShown = at;
                else if (regionShown < 0 && regions.Count > 0) regionShown = 0;
            }
            if (regionShown < 0 || regionShown >= regions.Count) { regionStepper.Hide(); return; }
            MapRegions.Entry region = regions[regionShown];
            regionStepper.SetChoice(region.IsPlayable ? region.Name : region.Name + " (later)", () => StepRegion(-1), () => StepRegion(1), regions.Count > 1);
        }

        public void StepRegion(int step)
        {
            if (regions == null || regions.Count == 0 || zoomPan == null) return;
            regionShown = regions.Step(regionShown, step);
            float scale = openingZoom > 0f ? openingZoom : 1f;
            zoomPan.CenterOn(regions[regionShown].Bounds.center / MapUnitsPerContent, scale / zoomPan.FitScale);
            movesSeen = zoomPan.Moves;
            RefreshRegion();
        }

        /// <summary>The map is drawn over the whole content, so this is 1 unless the scene's map has another size than its MapDef.</summary>
        private float MapUnitsPerContent =>
            regionMap != null && content != null && content.rect.width > 1f ? regionMap.size.x / content.rect.width : 1f;

        // ------------------------------------------------------------------ Map copy

        /// <summary>Copies the mini-map's region map (art, pixel tracks, pins, train marker) into the viewport once.</summary>
        private void EnsureMap()
        {
            if (mapCopy != null || content == null) return;
            MiniMapWidgetView mini = FindFirstObjectByType<MiniMapWidgetView>(FindObjectsInactive.Include);
            RectTransform source = mini != null ? mini.RegionLayer : null;
            GameContext ctx = GameContext.Current;
            if (source == null || ctx == null) return;

            content.sizeDelta = source.rect.size;
            mapCopy = Instantiate(source, content, false);
            mapCopy.name = "WorldMap";
            mapCopy.gameObject.SetActive(true);
            mapCopy.anchorMin = Vector2.zero;
            mapCopy.anchorMax = Vector2.one;
            mapCopy.offsetMin = Vector2.zero;
            mapCopy.offsetMax = Vector2.zero;
            mapCopy.localScale = Vector3.one;

            // Things the mini-map adds at runtime (other trains, attention badges) are its own: drop the copies.
            for (int i = mapCopy.childCount - 1; i >= 0; i--)
            {
                Transform c = mapCopy.GetChild(i);
                if (c.name == "OtherTrainMarker" || c.name == "AttentionBadge" || c.name == "RouteHighlights") Destroy(c.gameObject);
            }

            pins.Clear();
            nameX.Clear();
            foreach (MapStationPinView pin in mapCopy.GetComponentsInChildren<MapStationPinView>(true))
            {
                if (pin.Station == null) continue;
                pins[pin.Station.Id] = pin;
                if (pin.CityNameLabel != null)
                {
                    pin.CityNameLabel.gameObject.SetActive(true); // the mini-map hides the names
                    nameX[pin] = pin.CityNameLabel.rectTransform.anchoredPosition.x;
                }
                pin.Bind(pin.Station, ctx.Development.GetStationLevel(pin.Station), AddStop);
                MapPinHover hover = pin.gameObject.GetComponent<MapPinHover>();
                if (hover == null) hover = pin.gameObject.AddComponent<MapPinHover>();
                hover.Station = pin.Station;
                hover.Changed = OnPinHover;
            }

            // Southern stations over northern ones: a name hangs below its pin and must not cover the next pin.
            List<MapStationPinView> bySouth = new List<MapStationPinView>(pins.Values);
            bySouth.Sort((a, b) => b.PinRect.anchoredPosition.y.CompareTo(a.PinRect.anchoredPosition.y));
            foreach (MapStationPinView pin in bySouth) pin.transform.SetAsLastSibling();

            towns.Clear();
            foreach (MapTownView town in mapCopy.GetComponentsInChildren<MapTownView>(true))
                if (town.Station != null) towns[town.Station.Id] = town;

            trackByPair.Clear();
            curves.Clear();
            foreach (MapTrackView view in mapCopy.GetComponentsInChildren<MapTrackView>(true))
            {
                CurvedTrackGraphic curve = view.Curve;
                if (view.Track == null || curve == null || view.Track.StationA == null || view.Track.StationB == null) continue;
                trackByPair[PairKey(view.Track.StationA.Id, view.Track.StationB.Id)] = curve;
                Color open = view.Track.CustomMapColor.a > 0.01f ? view.Track.CustomMapColor : Color.white;
                curves[curve] = (view.Track, open);
                curve.raycastTarget = false;
            }
            pixels = mapCopy.GetComponentInChildren<PixelTrackRenderer>(true);
            Transform marker = mapCopy.Find("TrainMarker");
            trainMarker = marker as RectTransform;
            if (trainMarker != null)
            {
                UnityEngine.UI.Image img = trainMarker.GetComponent<UnityEngine.UI.Image>();
                if (img != null) img.raycastTarget = false;
            }
            otherMarkers.Clear();
            MapPixelView art = mapCopy.GetComponentInChildren<MapPixelView>(true);
            regionMap = art != null ? art.Map : null;
            regions = new MapRegions(regionMap, showLaterRegions);
            regionShown = movesSeen = -1;

            if (zoomPan != null)
            {
                zoomPan.Content = content;
                zoomPan.ConfigureLimits(maxZoom, 0.9f);
            }
            RefreshPins(ctx);
            UpdateSelection();
        }

        private void RefreshPins(GameContext ctx)
        {
            foreach (KeyValuePair<string, MapStationPinView> kv in pins)
            {
                StationDef st = kv.Value.Station;
                if (st == null) continue;
                bool visible = ctx.Access == null || ctx.Access.IsStationVisible(st);
                if (kv.Value.gameObject.activeSelf != visible) kv.Value.gameObject.SetActive(visible);
                if (towns.TryGetValue(kv.Key, out MapTownView town) && town != null)
                {
                    if (town.gameObject.activeSelf != visible) town.gameObject.SetActive(visible);
                    town.Refresh(ctx.Development.GetStationLevel(st), ctx.Access != null && !ctx.Access.IsStationUnlocked(st), kv.Value.PinRect.anchoredPosition);
                }
                if (!visible) continue;
                string tag = ctx.Access != null ? ctx.Access.GetStationLockTag(st) : null;
                double bonus = ctx.NewLines != null ? ctx.NewLines.GetBonus(st.Id) : 0d;
                if (tag != null) kv.Value.SetLocked(tag);
                else kv.Value.SetLocked(bonus > 0.005d ? $"NEW +{bonus * 100d:0}%" : BusyTag(ctx, st), dim: false);
                kv.Value.RefreshLabel(ctx.Development.GetStationLevel(st));
            }
            foreach (KeyValuePair<CurvedTrackGraphic, (TrackDef track, Color open)> kv in curves)
            {
                if (kv.Key == null) continue;
                bool visible = ctx.Access == null || ctx.Access.IsTrackVisible(kv.Value.track);
                if (kv.Key.gameObject.activeSelf != visible) kv.Key.gameObject.SetActive(visible);
                Color c = ctx.Access == null || ctx.Access.IsTrackUnlocked(kv.Value.track) ? kv.Value.open : lockedTrackColor;
                if (kv.Key.color != c) kv.Key.color = c;
            }
        }

        /// <summary>"Busy -20%" when your lines crowd a town (the worse of passengers and freight), else null.</summary>
        private static string BusyTag(GameContext ctx, StationDef st)
        {
            TownTraffic here = ctx.Fleet.GetTownTraffic(st.Id);
            double less = 1d - System.Math.Min(ctx.Fleet.GetBusyPay(here.Passengers), ctx.Fleet.GetBusyPay(here.Freight));
            return less >= 0.05d ? $"Busy -{less * 100d:0}%" : null;
        }

        /// <summary>The plan (marching ants) or, with no plan, the line's active route (solid outline).</summary>
        private void UpdateSelection()
        {
            if (pixels == null) return;
            GameContext ctx = GameContext.Current;
            selection.Clear();
            // While you make a new route the old one is out of the way, also before the second click.
            IReadOnlyList<string> stops = planning && ctx != null && draft.Count >= 2 ? PlannedLine(ctx).stops : null;
            RouteMode mode = draftMode;
            if (!planning && ctx != null && ctx.Fleet.Trains.Count > 0)
            {
                RouteData r = FleetManager.LineOf(ctx.Fleet.GetSelectedTrain());
                if (r != null) { stops = r.stops; mode = r.mode; }
            }
            if (stops != null && stops.Count >= 2)
            {
                for (int i = 1; i < stops.Count; i++) AddLeg(stops[i - 1], stops[i]);
                if (mode == RouteMode.Loop && stops.Count >= 3) AddLeg(stops[stops.Count - 1], stops[0]);
            }
            pixels.SetSelection(selection, planning);
        }

        private void AddLeg(string a, string b)
        {
            if (trackByPair.TryGetValue(PairKey(a, b), out CurvedTrackGraphic c) && c != null && !selection.Contains(c)) selection.Add(c);
        }

        private static string PairKey(string a, string b) => string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a;

        // ------------------------------------------------------------------ Town card (hover a station)

        private MapPinHover hovered;

        private void OnPinHover(MapPinHover pin, bool over)
        {
            if (over) { hovered = pin; ShowCard(pin); }
            else if (hovered == pin) { hovered = null; if (townCard != null) townCard.Hide(); }
        }

        private void ShowCard(MapPinHover pin)
        {
            GameContext ctx = GameContext.Current;
            StationDef st = pin != null ? pin.Station : null;
            if (ctx == null || st == null || townCard == null) return;
            townCard.Show(ctx, st);

            // Next to the pin, kept inside the map view.
            RectTransform card = townCard.Rect;
            RectTransform parent = (RectTransform)card.parent;
            Vector2 local = parent.InverseTransformPoint(pin.Rect.position);
            Rect r = parent.rect;
            Vector2 size = card.rect.size;
            float aside = pin.Rect.rect.width * 0.5f * pinScreenScale + 6f; // clear of the pin
            float x = local.x + aside;
            if (x + size.x > r.xMax - 12f) x = local.x - aside - size.x;
            x = Mathf.Max(r.xMin + 12f, x);
            float y = Mathf.Clamp(local.y + size.y * 0.5f, r.yMin + size.y + 12f, r.yMax - 12f);
            Vector2 anchor = new Vector2(Mathf.Lerp(r.xMin, r.xMax, card.anchorMin.x), Mathf.Lerp(r.yMin, r.yMax, card.anchorMin.y));
            Vector2 corner = new Vector2(x + size.x * card.pivot.x, y - size.y * (1f - card.pivot.y));
            card.anchoredPosition = new Vector2(Mathf.Round(corner.x - anchor.x), Mathf.Round(corner.y - anchor.y));
        }

        // ------------------------------------------------------------------ Live: pin size, trains

        private void LateUpdate()
        {
            if (mapCopy == null || zoomPan == null) return;
            // Pins and markers keep their on-screen size whatever the zoom, so names stay readable.
            float inv = pinScreenScale / Mathf.Max(0.01f, zoomPan.Scale);
            Vector3 s = new Vector3(inv, inv, 1f);
            foreach (KeyValuePair<string, MapStationPinView> kv in pins)
            {
                if (kv.Value == null) continue;
                if (kv.Value.PinRect.localScale != s) kv.Value.PinRect.localScale = s;
                kv.Value.SetBrief(zoomPan.Scale < detailsFromZoom);
                KeepNameInView(kv.Value);
            }

            if (movesSeen != zoomPan.Moves) RefreshRegion();

            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet == null || trainMarker == null) return;
            TrainState selected = ctx.Fleet.Trains.Count > 0 ? ctx.Fleet.GetSelectedTrain() : null;
            bool ok = TryGetMarkerPosition(ctx, selected, out Vector2 p);
            if (trainMarker.gameObject.activeSelf != ok) trainMarker.gameObject.SetActive(ok);
            if (ok) { trainMarker.anchoredPosition = p; trainMarker.localScale = s; }

            int used = 0;
            foreach (TrainState t in ctx.Fleet.Trains)
            {
                if (t == selected) continue;
                if (used >= otherMarkers.Count)
                {
                    RectTransform m = Instantiate(trainMarker, trainMarker.parent, false);
                    m.name = "LineMarker";
                    UnityEngine.UI.Image img = m.GetComponent<UnityEngine.UI.Image>();
                    if (img != null) img.color = new Color(1f, 1f, 1f, 0.55f);
                    otherMarkers.Add(m);
                }
                RectTransform mk = otherMarkers[used++];
                bool has = TryGetMarkerPosition(ctx, t, out Vector2 q);
                if (mk.gameObject.activeSelf != has) mk.gameObject.SetActive(has);
                if (has) { mk.anchoredPosition = q; mk.localScale = s; }
            }
            for (int i = used; i < otherMarkers.Count; i++)
                if (otherMarkers[i].gameObject.activeSelf) otherMarkers[i].gameObject.SetActive(false);
            trainMarker.SetAsLastSibling();
        }

        /// <summary>A long name at the edge of the map ("Ironvale Quarry (NEW +40%)") slides inwards instead of being cut.</summary>
        private void KeepNameInView(MapStationPinView pin)
        {
            TMP_Text label = pin.CityNameLabel;
            if (label == null || viewport == null || !nameX.TryGetValue(pin, out float rest)) return;
            float x = viewport.InverseTransformPoint(pin.PinRect.position).x + rest * pinScreenScale;
            float half = label.preferredWidth * 0.5f * pinScreenScale;
            Rect view = viewport.rect;
            float shift = rest + Mathf.Round(WidgetLayoutMath.NameShift(x, half, view.xMin + nameMargin, view.xMax - nameMargin) / pinScreenScale);
            Vector2 p = label.rectTransform.anchoredPosition;
            if (Mathf.Approximately(p.x, shift)) return;
            p.x = shift;
            label.rectTransform.anchoredPosition = p;
        }

        private bool TryGetMarkerPosition(GameContext ctx, TrainState train, out Vector2 pos)
        {
            pos = Vector2.zero;
            if (train == null || train.route == null || train.route.stops.Count == 0) return false;
            string fromId = train.route.stops[Mathf.Clamp(train.stopIndex, 0, train.route.stops.Count - 1)];
            if (!pins.TryGetValue(fromId, out MapStationPinView fromPin) || fromPin == null) return false;
            if (train.docked || train.route.stops.Count < 2)
            {
                pos = AnchoredIn(trainMarker, fromPin.PinRect.position);
                return true;
            }
            string toId = train.route.stops[Mathf.Clamp(train.nextStopIndex, 0, train.route.stops.Count - 1)];
            float progress = ctx.Fleet.GetNormalizedProgress(train);
            if (trackByPair.TryGetValue(PairKey(fromId, toId), out CurvedTrackGraphic curve) && curve != null)
            {
                bool forward = curve.From == fromPin.PinRect;
                pos = AnchoredIn(trainMarker, curve.GetWorldPointAt(forward ? progress : 1f - progress));
                return true;
            }
            if (!pins.TryGetValue(toId, out MapStationPinView toPin) || toPin == null) return false;
            pos = AnchoredIn(trainMarker, Vector3.Lerp(fromPin.PinRect.position, toPin.PinRect.position, progress));
            return true;
        }

        private static Vector2 AnchoredIn(RectTransform target, Vector3 world)
        {
            RectTransform parent = target.parent as RectTransform;
            if (parent == null) return target.InverseTransformPoint(world);
            Vector2 local = parent.InverseTransformPoint(world);
            Rect r = parent.rect;
            Vector2 anchorRef = new Vector2(Mathf.Lerp(r.xMin, r.xMax, target.anchorMin.x), Mathf.Lerp(r.yMin, r.yMax, target.anchorMin.y));
            return local - anchorRef;
        }
    }
}
