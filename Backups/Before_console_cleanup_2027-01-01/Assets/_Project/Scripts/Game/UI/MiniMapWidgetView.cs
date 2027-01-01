using System;
using System.Collections.Generic;
using TMPro;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Bottom-right framed mini-map device: the map around the selected train (pins, towns, live trains). The mouse wheel and
    /// + / − zoom smoothly between the whole world and twice the map's own size; holding the left mouse button for a moment, or
    /// the middle one, moves the map. After a while the view goes back to the train. One more + when it is closest shows the
    /// Close-Up Telemetry (condition, wear, speed, welfare).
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
        [Tooltip("Sprite for the active route overlay; falls back to the track sprite.")]
        [SerializeField] private Sprite routeHighlightSprite;

        [Header("Device Frame & Controls")]
        [SerializeField] private UnityEngine.UI.Button topModeTabButton;
        [SerializeField] private TMP_Text topTabLabel;
        [SerializeField] private UnityEngine.UI.Image deviceFrameImage;
        [SerializeField] private UnityEngine.UI.Image mapScreenImage;
        [SerializeField] private UnityEngine.UI.Image zoomBadgeImage;
        [SerializeField] private TMP_Text zoomTitleLabel;
        [Tooltip("The arrows and the plate under the map. The plate also shows the town the mouse is on.")]
        [SerializeField] private LineSwitchView lineSwitch;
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
        [Tooltip("Exclamation mark drawn above trains that need attention (worn, no route, overloaded, …). UiTheme ▸ Badge.")]
        [SerializeField] private Sprite attentionBadgeSprite;
        [Tooltip("From the middle of the train marker, in UI units.")]
        [SerializeField] private Vector2 attentionBadgeOffset = new Vector2(9f, 11f);
        [Tooltip("Width. The height follows from the sprite.")]
        [SerializeField] private float attentionBadgeSize = 13f;

        [Header("Zoom Layer 3 — Close-Up Telemetry")]
        [SerializeField] private GameObject closeUpLayer;
        [SerializeField] private TMP_Text closeUpInfoText;
        [SerializeField] private RectTransform closeUpProgressBarFill;

        [Header("Fitting the map into the device's screen")]
        [Tooltip("The map starts at Region Zoom and follows the selected train; it can be zoomed out until the whole map fits the small screen.")]
        [SerializeField] private bool fitRegionToScreen = true;
        [Tooltip("Zoom of the normal view (1 = the map's own pixels). Never smaller than the whole map.")]
        [SerializeField, Min(0.1f)] private float regionZoom = 1f;
        [Tooltip("Closest zoom (1 = the map's own pixels).")]
        [SerializeField, Min(0.5f)] private float closestZoom = 2f;
        [Tooltip("Zoom change of one press on + or −, and of one notch of the mouse wheel.")]
        [SerializeField, Min(1.01f)] private float buttonStep = 1.25f;
        [SerializeField, Min(1.01f)] private float wheelStep = 1.15f;
        [Tooltip("How quickly the map eases to the new zoom (higher = snappier).")]
        [SerializeField, Min(1f)] private float zoomSmoothing = 12f;
        [Tooltip("Seconds the left mouse button is held before the map moves with the mouse (shorter = a click on a town). The middle button moves it at once.")]
        [SerializeField, Min(0f)] private float holdToPan = 0.3f;
        [Tooltip("Seconds after you last moved or zoomed the map (and left it with the mouse) before it goes back to the train.")]
        [SerializeField, Min(0f)] private float backToTrainAfter = 4f;
        [Tooltip("The view moves in steps of this many UI units, so map pixels stay sharp.")]
        [SerializeField, Min(0.1f)] private float followStep = 2.5f;
        [Tooltip("Size of pins and trains while the whole world is shown.")]
        [SerializeField, Min(0.1f)] private float worldPinSize = 0.5f;
        [Tooltip("Size of pins and trains on the small screen (1 = the size in their prefab).")]
        [SerializeField, Min(0.25f)] private float pinSize = 1f;
        [Tooltip("Station names on the small screen. Off: point at a pin and its name shows on the device; the big map always has them.")]
        [SerializeField] private bool showPinNames;

        [Header("Map Visual Settings & Colors")]
        [SerializeField] private MapZoomState defaultZoomState = MapZoomState.Region;
        [Tooltip("If enabled, moving a city pin in the Scene View immediately overrides StationDef.MapPosition at runtime.")]
        [SerializeField] private bool preferScenePinPositions = true;
        [Tooltip("Tints multiply the track sprites; white shows the sprite as drawn.")]
        [SerializeField] private Color defaultTrackColor = Color.white;
        [SerializeField] private Color scenicTrackColor = new Color(0.70f, 1.00f, 0.75f, 1f);
        [SerializeField] private Color activeRouteHighlightColor = Color.white;
        [SerializeField] private float activeRouteThickness = 3f;
        [Tooltip("The route highlight is this much wider than the track on each side (curved tracks).")]
        [SerializeField] private float routeHighlightPadding = 3f;
        [Tooltip("Tiles per second the route highlight pattern runs in the train's direction.")]
        [SerializeField] private float routeScrollSpeed = 1.5f;
        [Tooltip("Thickness of curved tracks the map has to create itself (scene tracks keep their own).")]
        [SerializeField] private float newTrackThickness = 8f;
        [Tooltip("Style given to tracks that have none (TrainIdle ▸ Map ▸ Track Style sets it).")]
        [SerializeField] private TrackStyle defaultTrackStyle;

        private readonly Dictionary<string, Vector2> stationScreenPositions = new Dictionary<string, Vector2>();
        private readonly Dictionary<string, MapStationPinView> stationPinsById = new Dictionary<string, MapStationPinView>();
        private readonly Dictionary<TrackDef, CurvedTrackGraphic> trackCurves = new Dictionary<TrackDef, CurvedTrackGraphic>();
        private readonly Dictionary<string, CurvedTrackGraphic> trackByPair = new Dictionary<string, CurvedTrackGraphic>();
        [SerializeField] private Color lockedTrackColor = new Color(1f, 1f, 1f, 0.5f);
        private readonly List<GameObject> dynamicRouteLines = new List<GameObject>();

        private Action onTabClicked;
        private Action<StationDef> onStationClicked;
        private MapZoomState zoomState = MapZoomState.Region;
        private bool callbacksWired;

        public bool IsPrebuilt => mapScreenImage != null && regionLayer != null;
        /// <summary>The region map (art, tracks, pins, train marker). The big Map panel shows a copy of it.</summary>
        public RectTransform RegionLayer => regionLayer;
        public IReadOnlyList<MapStationPinView> PreplacedStationPins => preplacedStationPins;

        public void ConfigureSceneReferences(
            MapStationPinView pinPrefab,
            Sprite trackSprite,
            UnityEngine.UI.Button tabBtn,
            TMP_Text tabLbl,
            UnityEngine.UI.Image frameImg,
            UnityEngine.UI.Image screenImg,
            UnityEngine.UI.Image badgeImg,
            TMP_Text titleLbl,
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
            TMP_Text closeTxt,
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

        /// <summary>Sprites used for the track lines and the active route overlay (from UiTheme).</summary>
        public void ConfigureLineSprites(Sprite track, Sprite routeHighlight)
        {
            lineSprite = track;
            routeHighlightSprite = routeHighlight;
        }

        /// <summary>Hooks the top tab (money / profile) and station pin clicks up to the HUD.</summary>
        public void BindRuntimeCallbacks(Action tabClickedCallback, Action<StationDef> stationClickedCallback)
        {
            onTabClicked = tabClickedCallback;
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
                topModeTabButton.onClick.AddListener(() => onTabClicked?.Invoke());
            }

            if (zoomInButton != null)
            {
                zoomInButton.onClick.RemoveAllListeners();
                zoomInButton.onClick.AddListener(ZoomCloser);
            }

            if (zoomOutButton != null)
            {
                zoomOutButton.onClick.RemoveAllListeners();
                zoomOutButton.onClick.AddListener(ZoomAway);
            }

            if (globalActiveRegionButton != null)
            {
                globalActiveRegionButton.onClick.RemoveAllListeners();
                globalActiveRegionButton.onClick.AddListener(() => SetZoomState(MapZoomState.Region));
            }
        }

        /// <summary>Text on the device's top tab (the HUD shows money and income there).</summary>
        public void SetTabText(string text)
        {
            tabKey = null;
            if (topTabLabel != null) topTabLabel.SetPictured(text, all: false);
        }

        /// <summary>A line's name and the money behind it. When both don't fit, the name gets shorter, never the money.</summary>
        public void SetTabText(string name, string money)
        {
            if (topTabLabel == null) return;
            string key = name + "\n" + money;
            float room = topTabLabel.rectTransform.rect.width;
            if (key == tabKey && Mathf.Approximately(room, tabRoom)) return;
            tabKey = key; tabRoom = room;
            string text = $"{name} {money}";
            for (int keep = name.Length - 1; keep > 0 && topTabLabel.GetPreferredValues(text, 100000f, 100f).x > room; keep--)
                text = $"{name.Substring(0, keep).TrimEnd()}… {money}";
            topTabLabel.SetPictured(text, all: false);
        }

        private string tabKey;
        private float tabRoom;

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
                    pin.Bind(pin.Station, lv, OnPinClicked);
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
                if (pinView == null) continue;
                int lv = ctx.Development.GetStationLevel(station);
                pinView.Bind(station, lv, OnPinClicked);
                stationPinsById[station.Id] = pinView;
            }

            BindTowns(ctx);
            FitRegion();
            foreach (KeyValuePair<string, MapStationPinView> kv in stationPinsById)
            {
                MapStationPinView pin = kv.Value;
                if (pin == null) continue;
                if (pin.CityNameLabel != null) pin.CityNameLabel.gameObject.SetActive(showPinNames);
                MapPinHover hover = pin.GetComponent<MapPinHover>();
                if (hover == null) hover = pin.gameObject.AddComponent<MapPinHover>();
                hover.Station = pin.Station;
                hover.Changed = OnPinHover;
            }

            // 3. Curved tracks: keep the scene's MapTrackView objects (and their hand-tuned sprite / curve), create any
            //    that are missing, and hook every track to its two pins so it follows them.
            RectTransform trackParent = tracksContainer != null ? tracksContainer : regionLayer;
            CurvedTrackNetwork network = trackParent.GetComponent<CurvedTrackNetwork>();
            if (network == null) network = trackParent.gameObject.AddComponent<CurvedTrackNetwork>();
            trackCurves.Clear();
            trackByPair.Clear();
            Dictionary<TrackDef, MapTrackView> existing = new Dictionary<TrackDef, MapTrackView>();
            for (int i = trackParent.childCount - 1; i >= 0; i--)
            {
                Transform child = trackParent.GetChild(i);
                MapTrackView view = child.GetComponent<MapTrackView>();
                if (view != null && view.Track != null && !existing.ContainsKey(view.Track)) existing[view.Track] = view;
                else if (view == null && child.name.StartsWith("Track_")) Destroy(child.gameObject); // old straight line
            }

            foreach (TrackDef t in ctx.Network.Tracks)
            {
                if (t.StationA == null || t.StationB == null) continue;
                if (!stationPinsById.TryGetValue(t.StationA.Id, out MapStationPinView pinA) || pinA == null) continue;
                if (!stationPinsById.TryGetValue(t.StationB.Id, out MapStationPinView pinB) || pinB == null) continue;

                if (!existing.TryGetValue(t, out MapTrackView view))
                    view = MapTrackView.Create(t, trackParent, pinA.PinRect, pinB.PinRect, lineSprite,
                        Mathf.Max(newTrackThickness, t.MapLineThickness));
                CurvedTrackGraphic curve = view.Curve;
                curve.SetEnds(pinA.PinRect, pinB.PinRect);
                if (curve.Style == null && defaultTrackStyle != null) curve.Style = defaultTrackStyle;
                if (curve.Sprite == null && lineSprite != null) curve.Sprite = lineSprite;
                MapTrackShape.Apply(t, curve); // Map Maker shape, when the track has one
                trackCurves[t] = curve;
                trackByPair[PairKey(t.StationA.Id, t.StationB.Id)] = curve;
            }
            network.Recompute();
            pixelRenderer = trackParent.GetComponent<PixelTrackRenderer>();

            if (trainMarker != null) trainMarker.SetAsLastSibling();
            RebuildActiveRouteHighlight();
            RefreshStationLevelLabels();
            RefreshLockVisuals();
        }

        private readonly Dictionary<string, MapTownView> townsById = new Dictionary<string, MapTownView>();

        /// <summary>One picture per town under the tracks: the scene's own, and new ones for stations that have none yet.</summary>
        private void BindTowns(GameContext ctx)
        {
            townsById.Clear();
            RectTransform layer = MapTownView.EnsureLayer(regionLayer, tracksContainer);
            foreach (MapTownView town in layer.GetComponentsInChildren<MapTownView>(true))
                if (town.Station != null) townsById[town.Station.Id] = town;
            MapPixelView art = regionLayer.GetComponentInChildren<MapPixelView>(true);
            float pixel = art != null && art.Map != null ? art.Map.pixelSize : followStep;
            foreach (StationDef st in ctx.Network.Stations)
                if (!townsById.ContainsKey(st.Id) && st.MapTownSprites.Count > 0) townsById[st.Id] = MapTownView.Create(st, layer, pixel);
        }

        private StationDef hoveredStation;

        private void OnPinHover(MapPinHover pin, bool over)
        {
            if (over) hoveredStation = pin.Station;
            else if (hoveredStation == pin.Station) hoveredStation = null;
            RefreshZoomTitle();
        }

        /// <summary>Scale of the region map on the small screen (1 = it fills the screen at its own size).</summary>
        public float RegionScale { get; private set; } = 1f;

        // The view: a point of the map (from its middle) in the middle of the screen, and a zoom. Both ease to where they are wanted.
        private float zoomTo = 1f;
        private Vector2 centre, centreTo, trainAt; // trainAt: where the selected train is
        private bool following = true, settled;

        /// <summary>The zoom at which the whole map just fills the small screen.</summary>
        public float WholeScale
        {
            get
            {
                if (!(regionLayer != null && regionLayer.parent is RectTransform screen)) return 1f;
                Vector2 have = screen.rect.size, map = regionLayer.rect.size;
                return have.x > 1f && have.y > 1f && map.x > 1f && map.y > 1f ? Mathf.Max(have.x / map.x, have.y / map.y) : 1f;
            }
        }
        private float ClosestScale => Mathf.Max(WholeScale, closestZoom);
        public float ZoomTarget => zoomTo;
        /// <summary>Is the view on the selected train (and not where the player moved it)?</summary>
        public bool Following => following;
        /// <summary>The point of the map (from its middle) in the middle of the screen.</summary>
        public Vector2 Centre => centre;

        /// <summary>Gives the map the zoom in use; pins and trains keep a readable size.</summary>
        private void FitRegion()
        {
            if (fitRegionToScreen && regionLayer != null)
            {
                Vector3 to = new Vector3(RegionScale, RegionScale, 1f);
                if (regionLayer.localScale != to) regionLayer.localScale = to;
            }
            Vector3 pin = MarkerScale;
            foreach (KeyValuePair<string, MapStationPinView> kv in stationPinsById)
                if (kv.Value != null && kv.Value.PinRect.localScale != pin) kv.Value.PinRect.localScale = pin;
            if (trainMarker != null) trainMarker.localScale = pin;
            foreach (RectTransform other in otherTrainMarkers)
                if (other != null) other.localScale = pin;
        }

        /// <summary>The nearest point to <paramref name="at"/> that can be in the middle without showing past the map's edges.</summary>
        private Vector2 Inside(Vector2 at, float scale)
        {
            if (regionLayer == null || !(regionLayer.parent is RectTransform screen)) return at;
            Vector2 room = Vector2.Max(Vector2.zero, (regionLayer.rect.size - screen.rect.size / Mathf.Max(0.01f, scale)) * 0.5f);
            return new Vector2(Mathf.Clamp(at.x, -room.x, room.x), Mathf.Clamp(at.y, -room.y, room.y));
        }

        /// <summary>Puts the map where the view stands.</summary>
        private void PlaceMap()
        {
            if (regionLayer == null) return;
            centre = Inside(centre, RegionScale);
            Vector2 to = -centre * RegionScale;
            // Following the train at the map's own size: in whole map pixels, so they stay sharp.
            if (settled && Mathf.Abs(RegionScale - Mathf.Round(RegionScale)) < 0.001f && RegionScale > 0.5f)
            {
                float step = Mathf.Max(0.1f, followStep);
                to = new Vector2(Mathf.Round(to.x / step) * step, Mathf.Round(to.y / step) * step);
            }
            if (regionLayer.anchoredPosition != to) regionLayer.anchoredPosition = to;
        }

        /// <summary>One frame of zooming and moving towards what is wanted.</summary>
        public void StepView(float dt)
        {
            if (zoomState == MapZoomState.CloseUp || regionLayer == null) return;
            zoomTo = Mathf.Clamp(zoomTo, WholeScale, ClosestScale);
            bool still = WidgetSettingsStore.Current.reduceMotion;
            float before = RegionScale;
            RegionScale = still || Mathf.Abs(zoomTo - before) < 0.002f ? zoomTo : Mathf.Lerp(before, zoomTo, 1f - Mathf.Exp(-dt * zoomSmoothing));
            if (panning) settled = false;
            else
            {
                Vector2 goal = Inside(centreTo, RegionScale);
                if (settled && following) centre = goal; // rides along
                else
                {
                    // While zooming at the mouse, zoom and place arrive together, so the spot under it stays there.
                    float k = still ? 1f : Mathf.Abs(before - zoomTo) > 0.002f && !following
                        ? 1f - Mathf.InverseLerp(1f / zoomTo, 1f / before, 1f / RegionScale) : 1f - Mathf.Exp(-dt * 6f);
                    centre = Vector2.Lerp(centre, goal, k);
                    if ((centre - goal).sqrMagnitude * RegionScale * RegionScale < 0.3f) { centre = goal; settled = following; }
                }
            }
            FitRegion();
            PlaceMap();
            RefreshZoomButtons();
        }

        /// <summary>Zooms by a factor. <paramref name="at"/>: the spot on the screen (from its middle, UI units) that stays where it is; null = the view's middle.</summary>
        public void ZoomBy(float factor, Vector2? at = null)
        {
            if (zoomState == MapZoomState.CloseUp) return;
            float to = Mathf.Clamp(zoomTo * factor, WholeScale, ClosestScale);
            // The map's own size is on the way in and out, whatever the steps were; nearly closest or furthest = there.
            bool nearer = Mathf.Abs(to - 1f) < Mathf.Abs(zoomTo - 1f);
            if ((zoomTo - 1f) * (to - 1f) < 0f || (nearer && Mathf.Abs(to - 1f) < 0.05f)) to = Mathf.Clamp(1f, WholeScale, ClosestScale);
            if (factor > 1f && to > ClosestScale * 0.95f) to = ClosestScale;
            if (factor < 1f && to < WholeScale * 1.08f) to = WholeScale;
            if (at.HasValue)
            {
                Vector2 spot = centre + at.Value / Mathf.Max(0.01f, RegionScale);
                centreTo = Inside(spot - at.Value / to, to);
                LeaveTrain();
            }
            zoomTo = to;
            RefreshZoomTitle();
        }

        /// <summary>Moves the map with the mouse (UI units).</summary>
        public void PanBy(Vector2 moved)
        {
            LeaveTrain();
            centre = centreTo = Inside(centre - moved / Mathf.Max(0.01f, RegionScale), RegionScale);
            PlaceMap();
        }

        private void LeaveTrain()
        {
            following = settled = false;
            lastTouch = Time.unscaledTime;
        }

        /// <summary>The view goes back to the selected train.</summary>
        public void FollowTrain()
        {
            if (following) return;
            following = true;
            settled = false;
            centreTo = trainAt;
        }

        private void ZoomCloser()
        {
            DesktopWidgetWindow.Instance?.NoteActivity();
            if (zoomTo >= ClosestScale - 0.001f) SetZoomState(MapZoomState.CloseUp);
            else ZoomBy(buttonStep);
            RefreshZoomTitle();
        }

        private void ZoomAway()
        {
            DesktopWidgetWindow.Instance?.NoteActivity();
            if (zoomState == MapZoomState.CloseUp) ShowMap();
            else ZoomBy(1f / buttonStep);
        }

        /// <summary>From the train's numbers back to the map, as it was.</summary>
        private void ShowMap()
        {
            zoomState = MapZoomState.Region;
            ShowLayers();
        }

        // ---- Mouse on the map ----

        private bool panning, pressPending;
        private bool panWithMiddle;
        private float pressedAt, lastTouch = -99f;
        private int panEnded = -99;
        private Vector2 lastMouse;
        private Canvas mapCanvas;
        private static readonly List<UnityEngine.EventSystems.RaycastResult> mapHits = new List<UnityEngine.EventSystems.RaycastResult>();

        /// <summary>A click on a town, unless the press moved the map.</summary>
        private void OnPinClicked(StationDef station)
        {
            if (panning || Time.frameCount - panEnded <= 2) return;
            onStationClicked?.Invoke(station);
        }

        private bool ToScreen(Vector2 mouse, out Vector2 at)
        {
            at = default;
            if (!(regionLayer != null && regionLayer.parent is RectTransform screen)) return false;
            if (mapCanvas == null) mapCanvas = GetComponentInParent<Canvas>();
            Camera cam = mapCanvas != null && mapCanvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? mapCanvas.rootCanvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(screen, mouse, cam, out at)) return false;
            bool inside = screen.rect.Contains(at);
            at -= screen.rect.center;
            return inside;
        }

        /// <summary>Is the map itself on top there (no window over it, not + or −)?</summary>
        private bool MapOnTop(Vector2 mouse)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (DebugMenu.ContainsScreenPoint(mouse)) return false;
#endif
            UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
            if (es == null) return true;
            mapHits.Clear();
            es.RaycastAll(new UnityEngine.EventSystems.PointerEventData(es) { position = mouse }, mapHits);
            if (mapHits.Count == 0) return false;
            Transform top = mapHits[0].gameObject.transform;
            if (!top.IsChildOf(transform)) return false;
            return !(zoomInButton != null && top.IsChildOf(zoomInButton.transform)) && !(zoomOutButton != null && top.IsChildOf(zoomOutButton.transform));
        }

        private void UpdateMouse()
        {
            UnityEngine.InputSystem.Mouse mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null) { EndPan(); return; }
            Vector2 now = mouse.position.ReadValue();
            bool over = ToScreen(now, out Vector2 at);
            float scroll = mouse.scroll.ReadValue().y;
            bool left = mouse.leftButton.wasPressedThisFrame, middle = mouse.middleButton.wasPressedThisFrame;
            if (over && !panning && (left || middle || Mathf.Abs(scroll) > 0.01f) && MapOnTop(now))
            {
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    DesktopWidgetWindow.Instance?.NoteActivity();
                    float notches = StripCamera.Notches(scroll);
                    if (zoomState == MapZoomState.CloseUp) { if (notches < 0f) ShowMap(); }
                    else ZoomBy(Mathf.Pow(wheelStep, notches), at);
                }
                if (zoomState != MapZoomState.CloseUp)
                {
                    if (left) { pressPending = true; pressedAt = Time.unscaledTime; }
                    if (middle) StartPan(true, at);
                }
            }
            if (pressPending && !mouse.leftButton.isPressed) pressPending = false;
            if (pressPending && !panning && Time.unscaledTime - pressedAt >= holdToPan) StartPan(false, at);
            if (panning)
            {
                bool held = panWithMiddle ? mouse.middleButton.isPressed : mouse.leftButton.isPressed;
                if (!held) EndPan();
                else
                {
                    if (at != lastMouse) PanBy(at - lastMouse);
                    lastMouse = at;
                    lastTouch = Time.unscaledTime;
                }
            }
            if (over) lastTouch = Mathf.Max(lastTouch, following ? lastTouch : Time.unscaledTime); // still looking at it
            if (!following && !panning && Time.unscaledTime - lastTouch > backToTrainAfter) FollowTrain();
        }

        private void StartPan(bool withMiddle, Vector2 at)
        {
            panning = true;
            panWithMiddle = withMiddle;
            pressPending = false;
            lastMouse = at;
            zoomTo = RegionScale; // a zoom under way stops where it is
            DesktopWidgetWindow w = DesktopWidgetWindow.Instance;
            if (w != null) { w.PointerCaptured = true; w.NoteActivity(); }
        }

        private void EndPan()
        {
            pressPending = false;
            if (!panning) return;
            panning = false;
            panEnded = Time.frameCount;
            DesktopWidgetWindow w = DesktopWidgetWindow.Instance;
            if (w != null) w.PointerCaptured = false;
        }

        /// <summary>The open stations' middle: what the Editor scene shows, where no train runs.</summary>
        private Vector2 StartStationsMiddle()
        {
            Vector2 sum = Vector2.zero;
            int n = 0;
            foreach (MapStationPinView pin in preplacedStationPins)
            {
                if (pin == null || pin.Station == null || pin.Station.OpenPrice > 0d) continue;
                sum += pin.PinRect.anchoredPosition;
                n++;
            }
            return n > 0 ? sum / n : Vector2.zero;
        }

        /// <summary>Same for the scene in the Editor (HUD builder).</summary>
        public void FitRegionNow()
        {
            RegionScale = zoomTo = Mathf.Clamp(regionZoom, WholeScale, ClosestScale);
            settled = true;
            FitRegion();
            if (preplacedStationPins == null) return;
            foreach (MapStationPinView pin in preplacedStationPins)
                if (pin != null) pin.PinRect.localScale = MarkerScale;
            centre = StartStationsMiddle();
            PlaceMap();
        }

        /// <summary>Hooks up the parts of the device after its look was rebuilt (HUD builder).</summary>
        public void ConfigureDevice(UnityEngine.UI.Image frame, UnityEngine.UI.Image badge, TMP_Text title)
        {
            deviceFrameImage = frame;
            zoomBadgeImage = badge;
            zoomTitleLabel = title;
        }

        private Vector3 MarkerScale
        {
            get
            {
                // Smaller the further away, full size from the map's own size on.
                float k = Mathf.Lerp(worldPinSize, pinSize, Mathf.InverseLerp(WholeScale, Mathf.Max(WholeScale + 0.01f, Mathf.Min(1f, regionZoom)), RegionScale)) / Mathf.Max(0.01f, RegionScale);
                return new Vector3(k, k, 1f);
            }
        }

        /// <summary>Shows open stations and their locked neighbours (greyed, with what opens them); everything further away is hidden.</summary>
        private void RefreshLockVisuals()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Access == null) return;

            foreach (var kv in stationPinsById)
            {
                if (kv.Value == null) continue;
                StationDef st = ctx.Network.GetStation(kv.Key);
                bool visible = ctx.Access.IsStationVisible(st);
                if (kv.Value.gameObject.activeSelf != visible) kv.Value.gameObject.SetActive(visible);
                if (townsById.TryGetValue(kv.Key, out MapTownView town) && town != null)
                {
                    if (town.gameObject.activeSelf != visible) town.gameObject.SetActive(visible);
                    town.Refresh(ctx.Development.GetStationLevel(st), !ctx.Access.IsStationUnlocked(st), kv.Value.PinRect.anchoredPosition);
                }
                if (!visible) continue;
                string lockTag = ctx.Access.GetStationLockTag(st);
                if (lockTag != null) { kv.Value.SetLocked(lockTag); continue; }
                double bonus = ctx.NewLines != null ? ctx.NewLines.GetBonus(kv.Key) : 0d;
                kv.Value.SetLocked(bonus > 0.005d ? $"NEW +{bonus * 100d:0}%" : null, dim: false);
            }

            foreach (var kv in trackCurves)
            {
                TrackDef t = kv.Key;
                if (kv.Value == null || t == null) continue;
                bool visible = ctx.Access.IsTrackVisible(t);
                if (kv.Value.gameObject.activeSelf != visible) kv.Value.gameObject.SetActive(visible);
                Color open = t.CustomMapColor.a > 0.01f ? t.CustomMapColor : (t.Scenic ? scenicTrackColor : defaultTrackColor);
                kv.Value.color = ctx.Access.IsTrackUnlocked(t) ? open : lockedTrackColor;
            }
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

            // No code-drawn fallback: every pin comes from the sprite-based PF_MapStationPin prefab.
            Debug.LogWarning($"[TrainIdle] MiniMap has no station pin prefab; '{station.Id}' is not shown. Run TrainIdle ▸ UI ▸ Rebuild Widget UI.");
            return null;
        }

        /// <summary>The whole world, the map at its usual size on the train, or the train's numbers. At once, without easing.</summary>
        public void SetZoomState(MapZoomState next)
        {
            if (next == MapZoomState.CloseUp) { EndPan(); zoomState = next; ShowLayers(); return; }
            zoomState = MapZoomState.Region;
            RegionScale = zoomTo = Mathf.Clamp(next == MapZoomState.Global ? WholeScale : regionZoom, WholeScale, ClosestScale);
            following = settled = true;
            centreTo = trainAt;
            ShowLayers();
        }

        private void ShowLayers()
        {
            if (globalLayer != null) globalLayer.SetActive(false); // the old list of regions: the real map shows them now
            if (regionLayer != null) regionLayer.gameObject.SetActive(zoomState != MapZoomState.CloseUp);
            if (closeUpLayer != null) closeUpLayer.SetActive(zoomState == MapZoomState.CloseUp);
            FitRegion();
            PlaceMap();
            RefreshZoomTitle();
        }

        private bool AtWholeWorld => zoomTo <= WholeScale + 0.001f;

        private void RefreshZoomButtons()
        {
            bool closer = zoomState != MapZoomState.CloseUp, away = zoomState == MapZoomState.CloseUp || !AtWholeWorld;
            if (zoomInButton != null && zoomInButton.interactable != closer) zoomInButton.interactable = closer;
            if (zoomOutButton != null && zoomOutButton.interactable != away) zoomOutButton.interactable = away;
        }

        public void ConfigureLineSwitch(LineSwitchView view) => lineSwitch = view;

        private void RefreshZoomTitle()
        {
            RefreshZoomButtons();
            if (lineSwitch != null)
            {
                int stationLevel = hoveredStation != null && GameContext.Current != null ? GameContext.Current.Development.GetStationLevel(hoveredStation) : 0;
                lineSwitch.Note = hoveredStation == null ? null : stationLevel > 0 ? $"{hoveredStation.DisplayName}  ·  Lv.{stationLevel}" : hoveredStation.DisplayName;
            }
            if (zoomTitleLabel == null) return;
            switch (zoomState)
            {
                case MapZoomState.Global:
                case MapZoomState.Region:
                    if (hoveredStation != null)
                    {
                        GameContext ctx = GameContext.Current;
                        int level = ctx != null ? ctx.Development.GetStationLevel(hoveredStation) : 0;
                        zoomTitleLabel.text = level > 0 ? $"{hoveredStation.DisplayName}  ·  Lv.{level}" : hoveredStation.DisplayName;
                        break;
                    }
                    int welfare = GetCurrentRegionWelfare(out string regName);
                    zoomTitleLabel.text = AtWholeWorld ? "World" : $"{regName}  ·  Welfare {welfare}";
                    break;
                case MapZoomState.CloseUp:
                    zoomTitleLabel.text = "Train";
                    break;
            }
        }

        private static int GetCurrentRegionWelfare(out string regionName)
        {
            regionName = "Pine Valley";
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
            EventBus.Subscribe<StationUnlocked>(OnNetworkUnlocked);
            EventBus.Subscribe<TrackUnlocked>(OnTrackUnlocked);
            EventBus.Subscribe<SelectedTrainChanged>(OnSelectedTrainChanged);
            RoutePlanPreview.Changed += RebuildActiveRouteHighlight;
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<FleetChanged>(OnFleetChanged);
            EventBus.Unsubscribe<TownLevelChanged>(OnTownChanged);
            EventBus.Unsubscribe<RegionWelfareChanged>(OnWelfareChanged);
            EventBus.Unsubscribe<StationUnlocked>(OnNetworkUnlocked);
            EventBus.Unsubscribe<TrackUnlocked>(OnTrackUnlocked);
            EventBus.Unsubscribe<SelectedTrainChanged>(OnSelectedTrainChanged);
            RoutePlanPreview.Changed -= RebuildActiveRouteHighlight;
            EndPan();
        }

        private void OnSelectedTrainChanged(SelectedTrainChanged _)
        {
            FollowTrain();
            settled = false; // glides to the other train
            RebuildActiveRouteHighlight();
        }

        private void OnNetworkUnlocked(StationUnlocked _) => RefreshLockVisuals();
        private void OnTrackUnlocked(TrackUnlocked _) => RefreshLockVisuals();

        private void OnFleetChanged(FleetChanged _) => RebuildActiveRouteHighlight();
        private void OnTownChanged(TownLevelChanged _) => RefreshStationLevelLabels();
        private void OnWelfareChanged(RegionWelfareChanged _)
        {
            RefreshZoomTitle();
            RefreshLockVisuals();
        }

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
            RefreshLockVisuals(); // towns grow with their level
            RefreshZoomTitle();
        }

        private readonly List<CurvedTrackGraphic> selectionBuffer = new List<CurvedTrackGraphic>();
        private PixelTrackRenderer pixelRenderer;

        /// <summary>
        /// Outlines the planned route (Route panel draft: marching ants) or, when nothing is being planned, the selected
        /// train's active route (solid). With a PixelTrackRenderer the outline shader draws it; otherwise highlight legs.
        /// </summary>
        private void RebuildActiveRouteHighlight()
        {
            foreach (GameObject go in dynamicRouteLines)
            {
                if (go != null) Destroy(go);
            }
            dynamicRouteLines.Clear();

            GameContext ctx = GameContext.Current;
            if (ctx == null) return;
            if (pixelRenderer == null && tracksContainer != null) pixelRenderer = tracksContainer.GetComponent<PixelTrackRenderer>();

            bool isPlanning = RoutePlanPreview.IsPlanning;
            IReadOnlyList<string> stops = null;
            RouteMode mode = RouteMode.PingPong;
            if (isPlanning)
            {
                stops = RoutePlanPreview.Stops;
                mode = RoutePlanPreview.Mode;
            }
            else if (ctx.Fleet.Trains.Count > 0)
            {
                RouteData route = FleetManager.LineOf(ctx.Fleet.GetSelectedTrain());
                if (route != null) { stops = route.stops; mode = route.mode; }
            }

            if (pixelRenderer != null && pixelRenderer.isActiveAndEnabled)
            {
                selectionBuffer.Clear();
                if (stops != null && stops.Count >= 2)
                {
                    for (int i = 1; i < stops.Count; i++) AddSelected(stops[i - 1], stops[i]);
                    if (mode == RouteMode.Loop && stops.Count >= 3) AddSelected(stops[stops.Count - 1], stops[0]);
                }
                pixelRenderer.SetSelection(selectionBuffer, isPlanning);
                return;
            }

            if (routeHighlightLayer == null || stops == null || stops.Count < 2) return;
            for (int i = 1; i < stops.Count; i++)
                AddHighlightSegment(stops[i - 1], stops[i]);
            if (mode == RouteMode.Loop && stops.Count >= 3)
                AddHighlightSegment(stops[stops.Count - 1], stops[0]);
        }

        private void AddSelected(string aId, string bId)
        {
            if (trackByPair.TryGetValue(PairKey(aId, bId), out CurvedTrackGraphic c) && c != null && !selectionBuffer.Contains(c))
                selectionBuffer.Add(c);
        }

        private void AddHighlightSegment(string aId, string bId)
        {
            if (trackByPair.TryGetValue(PairKey(aId, bId), out CurvedTrackGraphic track) && track != null &&
                stationPinsById.TryGetValue(aId, out MapStationPinView pinA) && pinA != null)
            {
                // Follow the curved track's exact shape; the pattern runs in the train's direction.
                GameObject go = new GameObject("ActiveLeg", typeof(RectTransform));
                RectTransform rt = (RectTransform)go.transform;
                rt.SetParent(routeHighlightLayer, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                CurvedTrackGraphic leg = go.AddComponent<CurvedTrackGraphic>();
                leg.raycastTarget = false;
                leg.Sprite = routeHighlightSprite != null ? routeHighlightSprite : lineSprite;
                leg.Thickness = track.Thickness + 2f * routeHighlightPadding;
                leg.color = activeRouteHighlightColor;
                leg.Fit = CurvedTrackGraphic.TileFit.Repeat;
                leg.Follow = track;
                leg.Reverse = track.From != pinA.PinRect;
                leg.ScrollSpeed = routeScrollSpeed;
                dynamicRouteLines.Add(go);
                return;
            }

            if (!stationScreenPositions.TryGetValue(aId, out Vector2 a)) return;
            if (!stationScreenPositions.TryGetValue(bId, out Vector2 b)) return;
            RectTransform line = UiBuilder.CreateLine("ActiveLeg", routeHighlightLayer, a, b,
                activeRouteThickness, activeRouteHighlightColor);
            Sprite highlight = routeHighlightSprite != null ? routeHighlightSprite : lineSprite;
            if (highlight != null)
            {
                var img = line.GetComponent<UnityEngine.UI.Image>();
                if (img != null) img.sprite = highlight;
            }
            dynamicRouteLines.Add(line.gameObject);
        }

        private static string PairKey(string a, string b) => string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a;

        /// <summary>A world position expressed as <paramref name="target"/>'s anchoredPosition.</summary>
        private static Vector2 AnchoredIn(RectTransform target, Vector3 world)
        {
            RectTransform parent = target.parent as RectTransform;
            if (parent == null) return target.InverseTransformPoint(world);
            Vector2 local = parent.InverseTransformPoint(world);
            Rect r = parent.rect;
            Vector2 anchorRef = new Vector2(Mathf.Lerp(r.xMin, r.xMax, target.anchorMin.x), Mathf.Lerp(r.yMin, r.yMax, target.anchorMin.y));
            return local - anchorRef;
        }

        private float lockVisualTimer;

        private void Update()
        {
            // New-station bonuses fade over time; refresh their pin labels every few seconds.
            lockVisualTimer -= Time.unscaledDeltaTime;
            if (lockVisualTimer <= 0f)
            {
                lockVisualTimer = 5f;
                RefreshLockVisuals();
            }

            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet.Trains.Count == 0) return;

            TrainState train = ctx.Fleet.GetSelectedTrain();
            UpdateMouse();

            if (zoomState != MapZoomState.CloseUp && trainMarker != null)
            {
                if (TryGetMarkerPosition(ctx, train, out Vector2 pos))
                {
                    trainMarker.anchoredPosition = pos;
                    trainAt = pos;
                    if (following) centreTo = pos;
                }
                StepView(Time.unscaledDeltaTime);
                UpdateOtherTrainMarkers(ctx, train);
                UpdateAttentionBadges(ctx);
            }
            else if (zoomState == MapZoomState.CloseUp && closeUpInfoText != null)
            {
                TrainStats stats = ctx.Fleet.GetStats(train);
                float p = train.docked ? (float)FleetManager.GetStopProgress(train) : ctx.Fleet.GetNormalizedProgress(train);
                if (train.IsResting) p = (float)(1d - train.restRemaining / train.restTotal);
                LineEstimate line = ctx.Fleet.EstimateLine(train);
                closeUpInfoText.SetStats(
                    $"<b>{train.name}</b>\n{UiFormat.TrainStatus(ctx, train)}\n{Stat.Income(line.NetPerMinute)}");

                if (closeUpProgressBarFill != null)
                    closeUpProgressBarFill.anchorMax = new Vector2(Mathf.Clamp01(p), 1f);
            }
        }

        private readonly List<RectTransform> otherTrainMarkers = new List<RectTransform>();
        private readonly List<UnityEngine.UI.Image> attentionBadges = new List<UnityEngine.UI.Image>();

        /// <summary>
        /// Size of pins and trains on the small screen (1 = their prefab size), and the "needs attention" badge over a train:
        /// sprite, width and where it sits (HUD builder).
        /// </summary>
        public void ConfigureMarkers(Sprite badge, float badgeSize, Vector2 badgeOffset, float markerSize)
        {
            attentionBadgeSprite = badge;
            attentionBadgeSize = badgeSize;
            attentionBadgeOffset = badgeOffset;
            pinSize = markerSize;
        }

        /// <summary>Pulsing badge above every train line with an urgent attention flag (Phase 6).</summary>
        private void UpdateAttentionBadges(GameContext ctx)
        {
            if (trainMarker == null) return;
            int used = 0;
            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 5f);
            foreach (TrainState t in ctx.Fleet.Trains)
            {
                if (!TrainAttentionRules.IsUrgent(TrainAttentionRules.Evaluate(ctx, t))) continue;
                if (!TryGetMarkerPosition(ctx, t, out Vector2 p)) continue;
                if (used >= attentionBadges.Count)
                {
                    GameObject go = new GameObject("AttentionBadge", typeof(RectTransform));
                    RectTransform rt = (RectTransform)go.transform;
                    rt.SetParent(trainMarker.parent, false);
                    rt.anchorMin = trainMarker.anchorMin;
                    rt.anchorMax = trainMarker.anchorMax;
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    Rect art = attentionBadgeSprite != null ? attentionBadgeSprite.rect : new Rect(0f, 0f, 1f, 1f);
                    rt.sizeDelta = new Vector2(attentionBadgeSize, attentionBadgeSize * art.height / art.width);
                    UnityEngine.UI.Image img = go.AddComponent<UnityEngine.UI.Image>();
                    img.sprite = attentionBadgeSprite;
                    img.raycastTarget = false;
                    if (attentionBadgeSprite == null) img.color = new Color(1f, 0.45f, 0.3f, 1f);
                    attentionBadges.Add(img);
                }
                UnityEngine.UI.Image badge = attentionBadges[used++];
                if (!badge.gameObject.activeSelf) badge.gameObject.SetActive(true);
                Vector3 size = MarkerScale;
                if (badge.rectTransform.localScale != size) badge.rectTransform.localScale = size;
                badge.rectTransform.anchoredPosition = p + attentionBadgeOffset * size.x;
                Color c = badge.color;
                c.a = pulse;
                badge.color = c;
                badge.rectTransform.SetAsLastSibling();
            }
            for (int i = used; i < attentionBadges.Count; i++)
                if (attentionBadges[i].gameObject.activeSelf) attentionBadges[i].gameObject.SetActive(false);
        }

        private bool TryGetMarkerPosition(GameContext ctx, TrainState train, out Vector2 pos)
        {
            pos = Vector2.zero;
            if (train == null || train.route == null || train.route.stops.Count == 0) return false;
            TrainPlace place = ctx.Fleet.GetPlace(train);
            string fromId = place.From;
            if (fromId == null) return false;
            stationPinsById.TryGetValue(fromId, out MapStationPinView fromPin);
            if (place.AtStation)
            {
                if (fromPin != null && trainMarker != null) { pos = AnchoredIn(trainMarker, fromPin.PinRect.position); return true; }
                return stationScreenPositions.TryGetValue(fromId, out pos);
            }
            string toId = place.To;
            float progress = place.Progress;

            // Ride along the curved track when there is one.
            if (trainMarker != null && fromPin != null &&
                trackByPair.TryGetValue(PairKey(fromId, toId), out CurvedTrackGraphic curve) && curve != null)
            {
                bool forward = curve.From == fromPin.PinRect;
                pos = AnchoredIn(trainMarker, curve.GetWorldPointAt(forward ? progress : 1f - progress));
                return true;
            }

            if (!stationScreenPositions.TryGetValue(fromId, out Vector2 a) ||
                !stationScreenPositions.TryGetValue(toId, out Vector2 b)) return false;
            pos = Vector2.Lerp(a, b, progress);
            return true;
        }

        /// <summary>Dimmed copies of the train marker sprite for every train that isn't selected.</summary>
        private void UpdateOtherTrainMarkers(GameContext ctx, TrainState selected)
        {
            int used = 0;
            foreach (TrainState t in ctx.Fleet.Trains)
            {
                if (t == selected) continue;
                if (used >= otherTrainMarkers.Count)
                {
                    RectTransform clone = Instantiate(trainMarker, trainMarker.parent, false);
                    clone.name = "OtherTrainMarker";
                    clone.localScale = MarkerScale;
                    var img = clone.GetComponent<UnityEngine.UI.Image>();
                    if (img != null) img.color = new Color(1f, 1f, 1f, 0.55f);
                    otherTrainMarkers.Add(clone);
                }
                RectTransform m = otherTrainMarkers[used++];
                bool ok = TryGetMarkerPosition(ctx, t, out Vector2 p);
                if (m.gameObject.activeSelf != ok) m.gameObject.SetActive(ok);
                if (ok) m.anchoredPosition = p;
            }
            for (int i = used; i < otherTrainMarkers.Count; i++)
                if (otherTrainMarkers[i].gameObject.activeSelf) otherTrainMarkers[i].gameObject.SetActive(false);
            trainMarker.SetAsLastSibling();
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
