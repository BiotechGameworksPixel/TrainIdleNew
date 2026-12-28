using System.Collections.Generic;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The big world map (train rail ▸ Map, or M). Shows a copy of the mini-map's region map — map art, pixel tracks,
    /// station pins and trains — that you zoom (wheel, +/−, Fit) and pan (drag). Train lines are planned here:
    /// click stations to add stops (the stations in between are filled in along the shortest track), switch
    /// Ping-Pong / Loop, then Apply. The right column lists the draft for the selected line.
    /// The panel frame, viewport and buttons are normal objects in PF_Panel_Map; the map itself is copied at runtime.
    /// </summary>
    public sealed class MapPanel : WidgetPanel
    {
        [Header("Map view")]
        [SerializeField] private RectTransform viewport;
        [SerializeField] private RectTransform content;
        [SerializeField] private MapZoomPan zoomPan;
        [SerializeField] private UiButton zoomInButton;
        [SerializeField] private UiButton zoomOutButton;
        [SerializeField] private UiButton fitButton;
        [SerializeField] private UiButton nextLineButton;
        [SerializeField] private UnityEngine.UI.Text hintText;

        [Header("Look")]
        [Tooltip("How big the station pins and train markers are on screen, compared to the mini-map (they don't grow with the zoom).")]
        [SerializeField, Min(0.25f)] private float pinScreenScale = 1.35f;
        [Tooltip("Closest zoom, as a multiple of the zoom that fits the whole map.")]
        [SerializeField, Min(1f)] private float maxZoom = 6f;
        [Tooltip("Tint of tracks you can't use yet.")]
        [SerializeField] private Color lockedTrackColor = new Color(1f, 1f, 1f, 0.25f);

        private readonly List<string> draft = new List<string>();
        private RouteMode draftMode = RouteMode.PingPong;
        private int draftTrainId = -1;

        private RectTransform mapCopy;
        private readonly Dictionary<string, MapStationPinView> pins = new Dictionary<string, MapStationPinView>();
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
        public bool HasMap => mapCopy != null;
        public MapZoomPan ZoomPan => zoomPan;
        public IReadOnlyDictionary<string, MapStationPinView> Pins => pins;

        public void ConfigureMap(RectTransform view, RectTransform mapContent, MapZoomPan zp, UiButton plus, UiButton minus,
            UiButton fit, UiButton nextLine, UnityEngine.UI.Text hint)
        {
            viewport = view; content = mapContent; zoomPan = zp;
            zoomInButton = plus; zoomOutButton = minus; fitButton = fit; nextLineButton = nextLine; hintText = hint;
        }

        // ------------------------------------------------------------------ Planning

        /// <summary>
        /// Adds a station to the plan. If it isn't next to the last stop, the stations in between (shortest way along
        /// the tracks) are added too. The first click starts the plan at that station.
        /// </summary>
        public void AddStop(StationDef station)
        {
            GameContext ctx = GameContext.Current;
            if (station == null || ctx == null) return;
            string locked = ctx.Access?.GetStationLockReason(station);
            if (locked != null) { Toast(locked); return; }

            if (draft.Count == 0)
            {
                draft.Add(station.Id);
                Changed();
                return;
            }
            string last = draft[draft.Count - 1];
            if (last == station.Id) { Toast($"{station.DisplayName} is already the last stop."); return; }

            List<string> path = ctx.Network.FindPath(last, station.Id, t => ctx.Access == null || ctx.Access.IsTrackUnlocked(t));
            if (path == null || path.Count < 2)
            {
                Toast($"No open track connects {ctx.Network.Name(last)} to {station.DisplayName}.");
                return;
            }
            for (int i = 1; i < path.Count; i++) draft.Add(path[i]);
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
            // Keep the plan drivable: drop stops that no longer connect to the one before them.
            GameContext ctx = GameContext.Current;
            if (ctx != null)
                for (int i = draft.Count - 1; i >= 1; i--)
                    if (draft[i] == draft[i - 1] || ctx.Network.FindTrack(draft[i - 1], draft[i]) == null)
                    {
                        List<string> path = ctx.Network.FindPath(draft[i - 1], draft[i]);
                        if (path == null || path.Count < 2) draft.RemoveAt(i);
                        else if (path.Count > 2) draft.InsertRange(i, path.GetRange(1, path.Count - 2));
                    }
            Changed();
        }

        public void ClearDraft()
        {
            draft.Clear();
            Changed();
        }

        public void ToggleMode()
        {
            draftMode = draftMode == RouteMode.PingPong ? RouteMode.Loop : RouteMode.PingPong;
            Changed();
        }

        /// <summary>Gives the selected line the planned route. False (with a reason) when it can't run.</summary>
        public bool ApplyDraft(out string reason)
        {
            reason = null;
            GameContext ctx = GameContext.Current;
            if (ctx == null) { reason = "No game running."; return false; }
            TrainState train = ctx.Fleet.GetSelectedTrain();
            if (train == null) { reason = "No train line selected."; return false; }
            List<string> stops = new List<string>(draft);
            // A loop that doesn't end next to its first stop: drive back along the shortest track.
            if (draftMode == RouteMode.Loop && stops.Count >= 2 && ctx.Network.FindTrack(stops[stops.Count - 1], stops[0]) == null)
            {
                List<string> back = ctx.Network.FindPath(stops[stops.Count - 1], stops[0]);
                if (back != null && back.Count > 2) stops.AddRange(back.GetRange(1, back.Count - 2));
            }
            RouteData candidate = new RouteData { mode = draftMode, stops = stops };
            if (!ctx.Fleet.TrySetRoute(train.id, candidate, out reason)) return false;
            draft.Clear();
            Changed();
            return true;
        }

        private void Changed()
        {
            RoutePlanPreview.Set(draft, draftMode); // the mini-map shows the plan too
            UpdateSelection();
            if (IsOpen) RefreshNow();
        }

        // ------------------------------------------------------------------ Panel

        protected override void OnOpened()
        {
            WireButtons();
            EnsureMap();
            RoutePlanPreview.Set(draft, draftMode);
            UpdateSelection();
        }

        protected override void OnClosed()
        {
            RoutePlanPreview.Clear();
            hovered = null;
            if (card != null) card.gameObject.SetActive(false);
        }

        private bool wired;

        private void WireButtons()
        {
            if (wired) return;
            wired = true;
            if (zoomInButton != null) zoomInButton.Set("+", () => zoomPan?.ZoomIn(), true, UiButtonStyle.Secondary);
            if (zoomOutButton != null) zoomOutButton.Set("-", () => zoomPan?.ZoomOut(), true, UiButtonStyle.Secondary);
            if (fitButton != null) fitButton.Set("Fit", () => zoomPan?.Fit(), true, UiButtonStyle.Secondary);
            if (nextLineButton != null) nextLineButton.Set("Next line ▸", () => GameContext.Current?.Fleet.SelectNextTrain(), true, UiButtonStyle.Secondary);
        }

        protected override void Refresh(GameContext ctx, TrainState train)
        {
            if (train == null) return;
            if (train.id != draftTrainId)
            {
                // A plan belongs to one line; a brand-new line starts at the station it was built at.
                draftTrainId = train.id;
                draft.Clear();
                if (train.route != null && train.route.stops.Count == 1) draft.Add(train.route.stops[0]);
                RoutePlanPreview.Set(draft, draftMode);
            }
            EnsureMap();
            RefreshPins(ctx);
            UpdateSelection();
            if (nextLineButton != null) nextLineButton.gameObject.SetActive(ctx.Fleet.Trains.Count > 1);
            if (hintText != null)
                hintText.text = "Click stations to plan the line · scroll to zoom · drag to move";
            RefreshColumn(ctx, train);
        }

        private void RefreshColumn(GameContext ctx, TrainState train)
        {
            PanelColumn col = right != null ? right : left;
            if (col == null) return;
            col.SetHeader($"{train.name} — Train line");
            col.ShowBar(false);
            bool hasRoute = train.route != null && train.route.stops.Count >= 2;
            string active = hasRoute ? UiFormat.Route(ctx.Network, train.route.stops, train.route.mode) : "No route yet";
            col.SetInfo(
                $"Now: {active}\n" +
                (hasRoute ? $"{UiFormat.TrainStatus(ctx, train)}\n" : "") +
                (draft.Count == 0
                    ? "Click a station on the map to start a new plan."
                    : draft.Count == 1
                        ? $"Plan starts at {ctx.Network.Name(draft[0])}: click the next station."
                        : $"Plan: {UiFormat.Route(ctx.Network, draft, draftMode)}"));

            col.BeginRows();
            for (int i = 0; i < draft.Count; i++)
            {
                int index = i;
                StationDef st = ctx.Network.GetStation(draft[i]);
                int level = st != null ? ctx.Development.GetStationLevel(st) : 0;
                col.AddRow()
                    .SetIcon(st != null ? st.Icon : null)
                    .SetText($"{i + 1}. {(st != null ? st.DisplayName : draft[i])}",
                        st != null ? $"{UiFormat.Town(ctx, st)}\n{(level > 0 ? $"Town Lv.{level} · " : "")}{UiFormat.Fit(ctx.Fleet.GetTownFit(train, st))}" : null)
                    .SetButtonA("Remove", () => RemoveStopAt(index), true, UiButtonStyle.Danger)
                    .SetState(i == 0);
            }
            col.EndRows("No stops yet: click stations on the map (hover one to see what it wants).");

            col.SetFooter(0, draftMode == RouteMode.PingPong ? "Ping-Pong ↔" : "Loop ↻", ToggleMode, true, UiButtonStyle.Secondary);
            col.SetFooter(1, "Clear", ClearDraft, draft.Count > 0, UiButtonStyle.Secondary);
            col.SetFooter(2, "Apply", () =>
            {
                if (ApplyDraft(out string reason)) Toast($"{train.name} has a new route!");
                else Toast(reason);
            }, draft.Count >= 2);
            col.HideFootersFrom(3);
        }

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
            foreach (MapStationPinView pin in mapCopy.GetComponentsInChildren<MapStationPinView>(true))
            {
                if (pin.Station == null) continue;
                pins[pin.Station.Id] = pin;
                pin.Bind(pin.Station, ctx.Development.GetStationLevel(pin.Station), AddStop);
                MapPinHover hover = pin.gameObject.GetComponent<MapPinHover>() ?? pin.gameObject.AddComponent<MapPinHover>();
                hover.Station = pin.Station;
                hover.Changed = OnPinHover;
            }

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
                string tag = ctx.Access != null ? ctx.Access.GetStationLockTag(st) : null;
                double bonus = ctx.NewLines != null ? ctx.NewLines.GetBonus(st.Id) : 0d;
                if (tag != null) kv.Value.SetLocked(tag);
                else kv.Value.SetLocked(bonus > 0.005d ? $"NEW +{bonus * 100d:0}%" : null, dim: false);
                kv.Value.RefreshLabel(ctx.Development.GetStationLevel(st));
            }
            foreach (KeyValuePair<CurvedTrackGraphic, (TrackDef track, Color open)> kv in curves)
            {
                if (kv.Key == null) continue;
                Color c = ctx.Access == null || ctx.Access.IsTrackUnlocked(kv.Value.track) ? kv.Value.open : lockedTrackColor;
                if (kv.Key.color != c) kv.Key.color = c;
            }
        }

        /// <summary>The plan (marching ants) or, with no plan, the line's active route (solid outline).</summary>
        private void UpdateSelection()
        {
            if (pixels == null) return;
            GameContext ctx = GameContext.Current;
            selection.Clear();
            bool planning = draft.Count >= 2;
            IReadOnlyList<string> stops = planning ? draft : null;
            RouteMode mode = draftMode;
            if (!planning && ctx != null && ctx.Fleet.Trains.Count > 0)
            {
                RouteData r = ctx.Fleet.GetSelectedTrain()?.route;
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

        [Header("Town card (hover a station)")]
        [SerializeField] private Color cardBackground = new Color(0.17f, 0.16f, 0.21f, 0.97f);
        [SerializeField] private Color cardTrackColor = new Color(0.50f, 0.47f, 0.58f, 1f);
        [SerializeField] private Color cardKnobColor = new Color(0.94f, 0.58f, 0.24f, 1f);
        [SerializeField] private Color cardMutedText = new Color(0.82f, 0.79f, 0.88f, 1f);

        private RectTransform card;
        private UnityEngine.UI.Text cardTitle, cardTraits, cardFit;
        private TownSliderView cardPeople, cardCargo;
        private MapPinHover hovered;

        private void OnPinHover(MapPinHover pin, bool over)
        {
            if (over) { hovered = pin; ShowCard(pin); }
            else if (hovered == pin) { hovered = null; if (card != null) card.gameObject.SetActive(false); }
        }

        private void ShowCard(MapPinHover pin)
        {
            GameContext ctx = GameContext.Current;
            StationDef st = pin != null ? pin.Station : null;
            if (ctx == null || st == null || viewport == null) return;
            EnsureCard();
            if (card == null) return;
            int level = ctx.Development.GetStationLevel(st);
            TrainState train = ctx.Fleet.Trains.Count > 0 ? ctx.Fleet.GetSelectedTrain() : null;
            cardTitle.text = level > 0 ? $"{st.DisplayName}  Lv.{level}" : st.DisplayName;
            cardTraits.text = $"{st.TownTraitNames} · wants {st.Wants(level)}";
            cardPeople.Set(st.PassengerLeanAt(level), st.PassengerDemand);
            cardCargo.Set(st.CargoLean, st.CargoDemand);
            string locked = ctx.Access != null ? ctx.Access.GetStationLockReason(st) : null;
            cardFit.text = locked ?? (train != null ? $"{UiFormat.Fit(ctx.Fleet.GetTownFit(train, st))} · click to add" : "click to add");
            card.gameObject.SetActive(true);
            card.SetAsLastSibling();

            // Next to the pin, kept inside the map view.
            RectTransform parent = (RectTransform)card.parent;
            Vector2 local = parent.InverseTransformPoint(pin.Rect.position);
            Rect r = parent.rect;
            Vector2 size = card.sizeDelta;
            float x = local.x + 22f;
            if (x + size.x > r.xMax - 8f) x = local.x - 22f - size.x;
            float y = Mathf.Clamp(local.y + size.y * 0.5f, r.yMin + size.y + 8f, r.yMax - 8f);
            card.anchoredPosition = new Vector2(Mathf.Max(r.xMin + 8f, x) - r.xMin, y - r.yMin);
        }

        /// <summary>Card built once in code: name, traits, two sliders (Comfort ↔ Crowds, Careful ↔ Bulk), fit.</summary>
        private void EnsureCard()
        {
            if (card != null || viewport == null) return;
            RectTransform parent = viewport.parent as RectTransform ?? viewport;
            Font font = hintText != null ? hintText.font : null;
            GameObject go = new GameObject("TownCard", typeof(RectTransform));
            card = (RectTransform)go.transform;
            card.SetParent(parent, false);
            card.anchorMin = card.anchorMax = Vector2.zero;
            card.pivot = new Vector2(0f, 1f);
            card.sizeDelta = new Vector2(320f, 150f);
            UnityEngine.UI.Image bg = go.AddComponent<UnityEngine.UI.Image>();
            bg.color = cardBackground; // solid, so the map doesn't show through the sliders
            bg.raycastTarget = false;
            UnityEngine.UI.Outline edge = go.AddComponent<UnityEngine.UI.Outline>();
            edge.effectColor = new Color(0.94f, 0.58f, 0.24f, 0.9f);
            edge.effectDistance = new Vector2(2f, -2f);

            cardTitle = MakeCardText("Title", 14, Color.white, FontStyle.Bold, new Vector2(12f, -8f), 20f, font);
            cardTraits = MakeCardText("Traits", 11, cardMutedText, FontStyle.Normal, new Vector2(12f, -28f), 30f, font);
            cardPeople = TownSliderView.Create(card, "People", "Comfort", "Crowds", new Vector2(12f, -62f), 296f, font, cardTrackColor, cardKnobColor, cardMutedText);
            cardCargo = TownSliderView.Create(card, "Cargo", "Careful", "Bulk", new Vector2(12f, -94f), 296f, font, cardTrackColor, cardKnobColor, cardMutedText);
            cardFit = MakeCardText("Fit", 11, new Color(1f, 0.82f, 0.48f, 1f), FontStyle.Bold, new Vector2(12f, -126f), 18f, font);
            go.SetActive(false);
        }

        private UnityEngine.UI.Text MakeCardText(string name, int size, Color color, FontStyle style, Vector2 pos, float height, Font font)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(card, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(-24f, height);
            UnityEngine.UI.Text t = go.AddComponent<UnityEngine.UI.Text>();
            t.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }

        // ------------------------------------------------------------------ Live: pin size, trains

        private void LateUpdate()
        {
            if (mapCopy == null || zoomPan == null) return;
            // Pins and markers keep their on-screen size whatever the zoom, so names stay readable.
            float inv = pinScreenScale / Mathf.Max(0.01f, zoomPan.Scale);
            Vector3 s = new Vector3(inv, inv, 1f);
            foreach (KeyValuePair<string, MapStationPinView> kv in pins)
                if (kv.Value != null && kv.Value.PinRect.localScale != s) kv.Value.PinRect.localScale = s;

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
