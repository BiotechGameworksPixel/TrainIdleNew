using System.Collections.Generic;
using TMPro;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Close-up side-view bottom strip: the layered parallax scenery (<see cref="ParallaxBackgroundView"/>, drawn in
    /// the Editor too), grass, sleepers and rails, the station depot, and the pixel-art locomotive + wagons with wear
    /// visuals. Every object is a normal scene / prefab object: move it in the Scene view or swap sprites in the
    /// Inspector. The scenery itself is edited in TrainIdle ▸ Art ▸ Parallax Simulator.
    /// </summary>
    public sealed class BottomStripWorldView : MonoBehaviour, IWidgetHitArea
    {
        [Header("Prefabs (Used When Spawning Wagons or Custom Locomotives)")]
        [SerializeField] private LocomotiveVisualView defaultLocomotivePrefab;
        [SerializeField] private WagonVisualView defaultWagonPrefab;

        [Header("Scene Visual Containers & Views")]
        [SerializeField] private RectTransform trainRoot;
        [SerializeField] private LocomotiveVisualView locomotiveView;
        [SerializeField] private RectTransform wagonsContainer;
        [SerializeField] private List<WagonVisualView> wagonViews = new List<WagonVisualView>();
        [SerializeField] private StationVisualView stationView;
        [Tooltip("Birds on the station building (on the station root). Found automatically when empty.")]
        [SerializeField] private StationWildlifeView stationWildlife;
        [SerializeField] private GameObject breakdownBanner;
        [SerializeField] private TMP_Text payoutToastText;

        [Header("Ground: rail sleepers (scroll with the train), grass, ballast and rail")]
        [SerializeField] private List<RectTransform> sleeperTiles = new List<RectTransform>();
        [SerializeField] private UnityEngine.UI.Image grassStripImage;
        [SerializeField] private UnityEngine.UI.Image ballastImage;
        [SerializeField] private UnityEngine.UI.Image steelRailImage;

        [Header("Layered parallax background (TrainIdle ▸ Art ▸ Parallax Simulator)")]
        [Tooltip("Draws a ParallaxBackgroundDef (the scenery behind and in front of the train), also in Edit mode.")]
        [SerializeField] private ParallaxBackgroundView parallaxView;

        [Header("Stops")]
        [Tooltip("People and porters in front of the train at a station.")]
        [SerializeField] private StationCrowdView stationCrowd;
        [Tooltip("\"Loading 8s\" over the train at a station.")]
        [SerializeField] private StopSignView stopSign;

        [Header("Parallax & Scroll Tuning")]
        [Tooltip("UI pixels scrolled per 1.0 simulation speed unit.")]
        [SerializeField] private float pixelsPerSimSpeed = 18f;
        [SerializeField] private float sleeperTileStep = 34f;

        [Header("Train Bobbing & Station Positions")]
        [Tooltip("If enabled, uses whatever spot you drag TrainVisual to in the Scene View. Its height is the Parallax Simulator's Train height: change it there or by moving TrainVisual up or down.")]
        [SerializeField] private bool useSceneTrainPosition = true;
        [SerializeField] private Vector2 trainRestingPosition = new Vector2(640f, 59f);
        [Tooltip("Old bob height. Unused: the train now shakes with TrainLook / the locomotive's Vibration (Tech Tree Designer ▸ Look).")]
#pragma warning disable 0414
        [SerializeField, HideInInspector] private float bobAmplitude = 2.0f;
#pragma warning restore 0414
        [SerializeField] private float dockedStationX = 580f;
        [Tooltip("Stations stand on the ground of the background by themselves. This moves them up (+) or down (-) from there. Moving the station up or down in the scene changes it too.")]
        [SerializeField] private float stationLift;
        [Tooltip("Keep the whole train centred in the strip (room to look ahead and back). Off = the train sits where TrainVisual is placed.")]
        [SerializeField] private bool centreTrain = true;
        [Tooltip("Centred train: shift from the exact middle (UI px, + = further ahead).")]
        [SerializeField] private float centreOffset;
        [Tooltip("UI px at each end of the strip that are hidden behind the left rail and the console. The train is centred in what you can see.")]
        [SerializeField] private float coveredLeft;
        [SerializeField] private float coveredRight;
        [SerializeField] private float departedExitStationX = -240f;
        [SerializeField] private float approachingEnterStationX = 1700f;

        [Header("Generated area & looking around")]
        [Tooltip("How wide the area kept filled with scenery, rails, sleepers and stations is, in screen widths (centred on the strip). Nothing appears or disappears inside it.")]
        [SerializeField, Min(1f)] private float generatedScreenWidths = 1.5f;
        [Tooltip("Hold the left mouse button on the strip and drag sideways to look around the generated area.")]
        [SerializeField] private bool dragToLookAround = true;
        [Tooltip("Seconds after letting go before the view drifts back to the train.")]
        [SerializeField, Min(0f)] private float lookReturnDelay = 1.5f;
        [Tooltip("How fast the view drifts back (higher = quicker).")]
        [SerializeField, Min(0.1f)] private float lookReturnSpeed = 2.5f;

        [Header("Scene zoom")]
        [Tooltip("How big the whole strip world (scenery, ground, track, train, stations) is drawn by default. Players can change it with the mouse wheel over the strip. 1 = art pixels at 1×.")]
        [SerializeField, Range(1f, 3f)] private float defaultSceneZoom = 1.5f;
        [Tooltip("Optional: the container that gets zoomed. Empty = created at start from the strip's world children (everything except the bottom bar).")]
        [SerializeField] private RectTransform worldRoot;

        [Header("Sky height")]
        [Tooltip("How high the sky reaches by default, in percent. Players can change it in Settings ▸ Scenery ▸ Sky height. 0 = only the strip, 100 = up to Highest Sky. 10 = just under the top of the button columns.")]
        [SerializeField, Range(0, 100)] private int defaultSkyHeight = 10;
        [Tooltip("Top of the sky at 100% (UI units above the bottom of the widget): the top of most windows.")]
        [SerializeField, Min(200f)] private float highestSky = 750f;

        [Header("Smoke & Toast Colors")]
        [SerializeField] private Color healthySmokeColor = new Color(0.95f, 0.96f, 0.98f, 1f);
        [SerializeField] private Color tunedOverhaulSmokeColor = new Color(1.00f, 0.95f, 0.78f, 1f);
        [SerializeField] private Color wornSmokeColor = new Color(0.55f, 0.53f, 0.50f, 1f);
        [SerializeField] private Color brokenDownSmokeColor = new Color(0.18f, 0.18f, 0.20f, 1f);
        [SerializeField] private Color incomeToastColor = new Color(0.45f, 1.00f, 0.55f, 1f);
        [SerializeField] private Color townUpToastColor = new Color(0.98f, 0.86f, 0.36f, 1f);
        [SerializeField] private Color welfareUpToastColor = new Color(0.48f, 0.88f, 1.00f, 1f);

        /// <summary>F1 menu ▸ View: another height for the stations, to try out (not saved).</summary>
        public static float? StationHeightTest;
        /// <summary>How high stations stand (world pixels): on the ground of whatever background is shown, a little into it.</summary>
        public float StationHeight => Mathf.Round((parallaxView != null ? parallaxView.GroundSurface : 35f) - 2f + stationLift);
        private float StationY => StationHeightTest ?? StationHeight;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ForgetTests() => StationHeightTest = null;
        private Vector2 toastBasePosition = new Vector2(560f, 148f);
        private float toastTimer;
        private float scrollDistance;
        private float sceneryScroll;
        private float sceneryTime;

        private string lastLocomotiveId;
        private int lastWagonSignature = -1;
        private LocomotiveDef currentLoco;
        private readonly List<WagonDef> currentWagonDefs = new List<WagonDef>();
        private readonly TrainMotion trainMotion = new TrainMotion();
        private readonly List<TrainCarInfo> carInfos = new List<TrainCarInfo>();
        private readonly List<Rect> carRects = new List<Rect>();

        // Looking around: + = looking ahead (right). Margin = generated area past each side of the strip (canvas px).
        private float lookOffset;
        private float lookMargin;
        private bool lookDragging, lookPressPending, lookCaptured;
        private Vector2 lookPressPos;
        private float lookLastMouseX, lookLastInput = -99f;
        private Vector2 bannerBasePosition;
        private bool bannerBaseKnown;
        private Vector2 signBasePosition; // where the "Loading 8s" plate was put in the prefab or scene
        private float sceneZoom = 1f;
        private float groundDrop;
        private float trainRaise; // how far Train height puts the train above its usual place (world pixels)
        private float townPrevX = float.NaN, townNextX = float.NaN; // station x in strip pixels, for town layers
        private string townPrevId, townNextId;
        private SkyView sky;

        /// <summary>How far the active background lowers the world (Lower ground, world pixels).</summary>
        public float GroundDrop => groundDrop;

        /// <summary>The strip's default scene zoom (for the Settings text). 1 when there's no strip.</summary>
        public static float DefaultZoomInScene
        {
            get
            {
                BottomStripWorldView v = FindFirstObjectByType<BottomStripWorldView>();
                return v != null ? v.defaultSceneZoom : 1f;
            }
        }

        /// <summary>The default sky height in percent (for the Settings text).</summary>
        public static int DefaultSkyHeightInScene
        {
            get
            {
                BottomStripWorldView v = FindFirstObjectByType<BottomStripWorldView>(FindObjectsInactive.Include);
                return v != null ? v.defaultSkyHeight : 0;
            }
        }

        private float stripHeight;
        /// <summary>Height of the train strip without the higher sky (UI units), as placed in the scene. Windows stand on it.</summary>
        public float StripHeight => stripHeight > 0f ? stripHeight : ((RectTransform)transform).rect.height;

        /// <summary>The strip's picture reaches up as far as the sky was set, but never past the top of the screen.</summary>
        private void ApplySkyHeight()
        {
            RectTransform rt = (RectTransform)transform;
            if (stripHeight <= 0f) stripHeight = rt.rect.height;
            int percent = WidgetSettingsStore.Current.skyHeightPercent;
            float most = rt.parent is RectTransform frame ? frame.rect.height : highestSky;
            float height = SkyTop(stripHeight, highestSky, percent < 0 ? defaultSkyHeight : percent, most);
            if (!Mathf.Approximately(rt.offsetMax.y, rt.offsetMin.y + height)) rt.offsetMax = new Vector2(rt.offsetMax.x, rt.offsetMin.y + height);
        }

        public static float SkyTop(float strip, float highest, int percent, float most) =>
            Mathf.Round(Mathf.Clamp(Mathf.Lerp(strip, Mathf.Max(strip, highest), percent / 100f), strip, Mathf.Max(strip, most)));

        /// <summary>
        /// On the desktop the high sky is only a picture: the mouse goes through it to what lies behind, down to the normal
        /// height of the sky or the top of the train, whichever is higher.
        /// </summary>
        public bool TakesMouse(Vector2 screen, Camera camera)
        {
            DesktopWidgetWindow window = DesktopWidgetWindow.Instance;
            if (window == null || !window.IsOverlayActive) return true;
            RectTransform rt = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screen, camera, out Vector2 at)) return false;
            float train = trainRoot != null && carRects.Count > 0 ? view.Y(trainRoot.anchoredPosition.y + carRects[0].yMax) : 0f;
            return at.y - rt.rect.yMin <= Mathf.Max(SkyTop(StripHeight, highestSky, defaultSkyHeight, float.MaxValue), train);
        }

        /// <summary>World x (inside the zoomed container) → strip x, for UI that isn't zoomed (banner, toasts).</summary>
        private float ToStripX(float worldX)
        {
            return worldRoot == null ? worldX : view.X(worldX);
        }

        /// <summary>
        /// Keeps a sign over the train whole when the locomotive stands close to the edge (long trains): x is where the
        /// sign wants to be, the answer is the nearest place between the buttons on both sides (before looking around).
        /// </summary>
        private float KeepInSight(RectTransform sign, float x)
        {
            float w = ((RectTransform)transform).rect.width, zero = w * (sign.anchorMin.x + sign.anchorMax.x) * 0.5f;
            float left = coveredLeft + sign.rect.width * sign.pivot.x + 4f, right = w - CoveredNow - sign.rect.width * (1f - sign.pivot.x) - 4f;
            return left > right ? x : Mathf.Clamp(x + zero, left, right) - zero;
        }

        /// <summary>Zoom in use now: the player's Settings choice, else the strip's default.</summary>
        public float SceneZoom => sceneZoom;

        // How far the train (and its docked station, banner and toasts) sits from where TrainVisual was placed. It stays there:
        // when the console's map slides away or the train gets longer, the view moves, not the train.
        private float trainShift;
        private bool trainShiftKnown;
        private float trainShiftWidth, trainShiftLength; // strip width and train length the shift was worked out for
        private int trainShiftTrain = -1, trainShiftFresh;
        private float seenMoved, grownLength; // eased: what the view makes up for
        private StripCamera view = new StripCamera(1f, 0f, 0f, 0f);

        /// <summary>How far the view stands to the side to have the train in the middle (world px).</summary>
        private float Centring => view.CentreOnTrain(seenMoved, grownLength);
        /// <summary>Where the view stands in all: on the train, plus looking around (world px, + = further ahead).</summary>
        public float ViewOffset => lookOffset + Centring;
        /// <summary>How far past the strip's edges the world is filled.</summary>
        private float ViewMargin => lookMargin + Mathf.Abs(Centring);

        /// <summary>Where stations dock: the authored spot, moved with the train.</summary>
        private float DockX => dockedStationX + trainShift;
        /// <summary>Where a station stands while the train is at it (strip pixels, before the train is centred).</summary>
        public float DockedStationX => dockedStationX;
        private string lastRegionSpriteId;

        // For the sky, the light and the weather (SkyView).
        public RectTransform TrainRoot => trainRoot;
        public float CoveredLeft => coveredLeft;
        /// <summary>What the console covers with its map there.</summary>
        public float CoveredRight => coveredRight;
        private float consoleGrown, consoleCovered = -1f;
        private float CoveredNow => consoleCovered >= 0f ? consoleCovered : coveredRight;
        /// <summary>The strip's width with the console's map there. Sun and moon keep to it, so they don't move when the map slides away.</summary>
        public float RestWidth => ((RectTransform)transform).rect.width - consoleGrown;
        private float RestMiddle => (coveredLeft + RestWidth - coveredRight) * 0.5f;

        /// <summary>The console slides aside or back (MapDrawer): how much wider the strip is than usual, and what is covered now.</summary>
        public void FollowConsole(float grown, float covered)
        {
            consoleGrown = Mathf.Max(0f, grown);
            consoleCovered = Mathf.Max(0f, covered);
        }
        /// <summary>How fast the ground moves now (world pixels per second).</summary>
        public float PixelSpeed => lastPixelSpeed;
        /// <summary>The climate where the train is.</summary>
        public Biome Biome { get; private set; } = Biome.Temperate;

        /// <summary>The second station picture (while two stations are in sight), or null.</summary>
        public GameObject StationCopy => stationSlots.Count > 1 && stationSlots[1].View != null ? stationSlots[1].View.gameObject : null;

        /// <summary>The locomotive in front.</summary>
        public LocomotiveDef Locomotive => currentLoco;

        /// <summary>The pictures of the train's cars, locomotive first.</summary>
        public void CollectCars(List<UnityEngine.UI.Image> cars)
        {
            if (locomotiveView != null && locomotiveView.BodyImage != null) cars.Add(locomotiveView.BodyImage);
            foreach (WagonVisualView w in wagonViews)
                if (w != null && w.isActiveAndEnabled && w.BodyImage != null) cars.Add(w.BodyImage);
        }

        public bool IsPrebuilt => trainRoot != null && locomotiveView != null;

#if UNITY_EDITOR
        private float editorTrainY = float.NaN, editorStationY = float.NaN;

        /// <summary>Edit mode: the station stands on the ground like in the game. Moving the station by hand changes Station Lift.</summary>
        public void FollowGround()
        {
            if (Application.isPlaying || stationView == null || parallaxView == null) return;
            RectTransform station = stationView.RootRect;
            float want = StationHeight;
            if (!Mathf.Approximately(station.anchoredPosition.y, want))
            {
                if (!float.IsNaN(editorStationY) && !Mathf.Approximately(station.anchoredPosition.y, editorStationY) && UnityEditor.Selection.Contains(station.gameObject))
                {
                    stationLift += Mathf.Round(station.anchoredPosition.y - want);
                    UnityEditor.EditorUtility.SetDirty(this);
                    want = StationHeight;
                }
                station.anchoredPosition = new Vector2(station.anchoredPosition.x, want);
            }
            editorStationY = want;
        }

        /// <summary>
        /// Edit mode: TrainVisual stands where the game puts it (Train height in the Parallax Simulator). Moving it up or
        /// down by hand changes that setting instead, so the scene and the game always agree.
        /// </summary>
        public void FollowTrainHeight(TrainLookDef look)
        {
            if (Application.isPlaying || look == null || trainRoot == null) return;
            Vector2 at = trainRoot.anchoredPosition;
            if (!Mathf.Approximately(at.y, look.trainHeight))
            {
                bool byHand = !float.IsNaN(editorTrainY) && !Mathf.Approximately(at.y, editorTrainY) && UnityEditor.Selection.Contains(trainRoot.gameObject);
                if (byHand)
                {
                    look.trainHeight = at.y;
                    look.MarkChanged();
                    UnityEditor.EditorUtility.SetDirty(look);
                }
                else trainRoot.anchoredPosition = new Vector2(at.x, look.trainHeight);
            }
            editorTrainY = look.trainHeight;
        }
#endif

        public void ConfigureSceneReferences(
            LocomotiveVisualView locoPrefab,
            WagonVisualView wagonPrefab,
            RectTransform trainRt,
            LocomotiveVisualView locoInstance,
            RectTransform wagonsRt,
            List<WagonVisualView> initialWagons,
            StationVisualView stationInstance,
            GameObject bdBanner,
            TMP_Text toastTxt,
            List<RectTransform> mountains,
            List<RectTransform> clouds,
            List<RectTransform> trees,
            List<RectTransform> sleepers,
            UnityEngine.UI.Image grass,
            UnityEngine.UI.Image ballast,
            UnityEngine.UI.Image rail)
        {
            defaultLocomotivePrefab = locoPrefab;
            defaultWagonPrefab = wagonPrefab;
            trainRoot = trainRt;
            locomotiveView = locoInstance;
            wagonsContainer = wagonsRt;
            wagonViews = initialWagons ?? new List<WagonVisualView>();
            stationView = stationInstance;
            breakdownBanner = bdBanner;
            payoutToastText = toastTxt;
            // mountains / clouds / trees: the old single-sprite scenery, replaced by the parallax background.
            sleeperTiles = sleepers ?? new List<RectTransform>();
            grassStripImage = grass;
            ballastImage = ballast;
            steelRailImage = rail;
        }

        public StopSignView StopSign => stopSign;
        public StationCrowdView StationCrowd => stationCrowd;
        public void ConfigureStops(StationCrowdView crowd, StopSignView sign) { stationCrowd = crowd; stopSign = sign; }

        private void Awake()
        {
            if (useSceneTrainPosition && trainRoot != null)
                trainRestingPosition = trainRoot.anchoredPosition;

            if (payoutToastText != null)
                toastBasePosition = payoutToastText.rectTransform.anchoredPosition;

            if (breakdownBanner != null && breakdownBanner.transform is RectTransform brt)
            {
                bannerBasePosition = brt.anchoredPosition;
                bannerBaseKnown = true;
            }
            if (stopSign != null) signBasePosition = stopSign.Rect.anchoredPosition;
        }

        private void Start()
        {
            if (!IsPrebuilt)
                BuildFallbackRuntimeHierarchy(transform.parent != null ? transform.parent : transform);

            if (breakdownBanner != null) breakdownBanner.SetActive(false);
            if (stopSign != null) stopSign.Hide();
            if (payoutToastText != null) payoutToastText.gameObject.SetActive(false);
            EnsureWorldRoot();
        }

        /// <summary>
        /// Puts the strip's world (parallax, ground, track, station, train, banner, toast) under one container
        /// that scales around the rails (StripCamera). Same rect as the strip and the same child order, so at zoom 1
        /// nothing changes. The strip's mask still clips everything to the strip.
        /// </summary>
        private void EnsureWorldRoot()
        {
            if (worldRoot != null) return;
            RectTransform strip = (RectTransform)transform;
            GameObject go = new GameObject("WorldZoom", typeof(RectTransform));
            worldRoot = (RectTransform)go.transform;
            worldRoot.SetParent(strip, false);
            LayWorld();
            List<Transform> move = new List<Transform>();
            Transform banner = breakdownBanner != null ? breakdownBanner.transform : null;
            Transform toast = payoutToastText != null ? payoutToastText.transform : null;
            Transform sign = stopSign != null ? stopSign.transform : null;
            foreach (Transform c in strip)
                if (c != worldRoot && c != banner && c != toast && c != sign) move.Add(c); // banner + toasts are UI: not zoomed
            int first = move.Count > 0 ? move[0].GetSiblingIndex() : 0;
            worldRoot.SetSiblingIndex(first);
            foreach (Transform c in move) c.SetParent(worldRoot, false); // same order, so draw order is unchanged
        }

        private void OnEnable()
        {
            EventBus.Subscribe<TrainArrived>(OnTrainArrived);
            EventBus.Subscribe<TownLevelChanged>(OnTownLevelChanged);
            EventBus.Subscribe<RegionWelfareChanged>(OnWelfareChanged);
            EventBus.Subscribe<StationUnlocked>(OnStationUnlocked);
            EventBus.Subscribe<HornBlown>(OnHornBlown);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<TrainArrived>(OnTrainArrived);
            EventBus.Unsubscribe<TownLevelChanged>(OnTownLevelChanged);
            EventBus.Unsubscribe<RegionWelfareChanged>(OnWelfareChanged);
            EventBus.Unsubscribe<StationUnlocked>(OnStationUnlocked);
            EventBus.Unsubscribe<HornBlown>(OnHornBlown);
            if (zoomSaveIn > 0f) SaveZoom();
        }

        private void OnTrainArrived(TrainArrived e)
        {
            // The strip shows the selected train only.
            if (GameContext.Current != null && e.TrainId != GameContext.Current.Fleet.SelectedTrainId) return;
            if (!Allowed(NotifyKind.Arrivals) || e.Income.IsZero) return;
            ShowToast($"+${e.Income}", incomeToastColor);
        }

        /// <summary>Steam from the whistle, and the birds on the station fly off.</summary>
        private void OnHornBlown(HornBlown e)
        {
            if (GameContext.Current != null && e.TrainId != GameContext.Current.Fleet.SelectedTrainId) return;
            if (currentLoco != null && currentLoco.HornSteam && locomotiveView != null && !WidgetSettingsStore.Current.reduceMotion) locomotiveView.BlowSteam();
            Vector3 nose = TrainNoseWorld();
            foreach (StationSlot slot in stationSlots)
                if (slot.Id != null && slot.Birds != null) slot.Birds.StartleAll(nose);
        }

        private static bool Allowed(NotifyKind kind)
        {
            DesktopWidgetWindow w = DesktopWidgetWindow.Instance;
            GameContext ctx = GameContext.Current;
            if (ctx != null && ctx.Ticks.IsFastForwarding) return false; // time away is told by the Welcome back window
            return WidgetSettingsStore.Current.Allows(kind) && (w == null || !w.IsQuiet);
        }

        private void OnStationUnlocked(StationUnlocked e)
        {
            GameContext ctx = GameContext.Current;
            string name = ctx != null ? ctx.Network.Name(e.StationId) : e.StationId;
            if (Allowed(NotifyKind.World)) ShowToast($"New station: {name}!", welfareUpToastColor);
        }

        private void OnTownLevelChanged(TownLevelChanged e)
        {
            string cityName = GameContext.Current != null ? GameContext.Current.Network.Name(e.StationId) : e.StationId;
            if (Allowed(NotifyKind.World)) ShowToast($"Town Up! {cityName} Lv.{e.NewLevel}", townUpToastColor);
        }

        private void OnWelfareChanged(RegionWelfareChanged e)
        {
            if (Allowed(NotifyKind.World)) ShowToast($"Welfare Lv.{e.NewWelfareLevel}! (Rail Lv.{e.NewRailLevel})", welfareUpToastColor);
        }

        private void ShowToast(string text, Color color)
        {
            if (payoutToastText == null) return;
            payoutToastText.SetPictured(text);
            payoutToastText.color = color;
            PlaceToast(0f);
            payoutToastText.gameObject.SetActive(true);
            toastTimer = 2.2f;
        }

        private void Update()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet.Trains.Count == 0 || trainRoot == null) return;

            TrainState train = ctx.Fleet.GetSelectedTrain();
            SyncRegionEnvironmentSprites(ctx, train);
            SyncTrainVisuals(ctx.Fleet, train);

            // The banner over the train: how long it still rests, or that it is worn out.
            float wornThreshold = ctx.Balance != null ? ctx.Balance.wornThreshold : 0.75f;
            bool wornOut = train.condition <= ctx.Fleet.GetConditionFloor(train) + 1e-3;
            bool hot = train.engineHeat >= FleetManager.HotWarning, standing = train.breakdownRemaining > 0d;
            // While it loads, the plate with the seconds has that place, unless the rest takes longer anyway.
            StopPhase phase = FleetManager.GetStopPhase(train);
            bool stopping = stopSign != null && (phase == StopPhase.Unloading || phase == StopPhase.Loading) &&
                            ctx.Fleet.GetLoadingSecondsLeft(train) > train.restRemaining && (!train.toStart || train.dockUnload > 0d);
            if (stopSign != null)
            {
                if (stopping) stopSign.Show(ctx.Fleet, train, Time.unscaledDeltaTime);
                else stopSign.Hide();
            }
            bool showWorn = !stopping && (train.IsResting || wornOut || hot || standing);
            if (breakdownBanner != null)
            {
                if (breakdownBanner.activeSelf != showWorn) breakdownBanner.SetActive(showWorn);
                if (showWorn)
                {
                    TMP_Text bannerText = breakdownBanner.GetComponentInChildren<TMP_Text>();
                    if (bannerText != null)
                        bannerText.text = train.IsResting
                            ? $"Resting {UiFormat.Duration(train.restRemaining)}"
                            : standing ? "Broken down"
                            : hot ? "Runs too hot!"
                            : train.brokenDown ? "Going back" : $"Worn, {ctx.Fleet.GetWearSlowdown(train) * 100f:0}% slower";
                }
            }

            float dt = Time.unscaledDeltaTime;
            float simSpeed = (float)(ctx.Fleet.GetCurrentSpeed(train) * System.Math.Min(ctx.Ticks.TimeScale, 8d));
            float pixelSpeed = simSpeed * pixelsPerSimSpeed;
            if (standing) pixelSpeed = lastPixelSpeed > 2f ? lastPixelSpeed * Mathf.Exp(-dt * 2f) : 0f; // rolls out
            if (ParallaxPreview.GroundSpeedOverride.HasValue) pixelSpeed = ParallaxPreview.GroundSpeedOverride.Value;
            scrollDistance += pixelSpeed * dt;
            lastPixelSpeed = pixelSpeed;

            // WidgetSettings.backgroundMotion: the background can move slower or not at all (rails always move).
            float motion = WidgetLayoutMath.MotionFactor(WidgetSettingsStore.Current.backgroundMotion);
            sceneryScroll += pixelSpeed * dt * motion;
            sceneryTime += dt * motion;

            ApplySkyHeight();
            UpdateZoom(dt);
            // Parallax editor ▸ Background ▸ Lower ground: the world sits lower (the strip's bottom crops the ground) and
            // reaches higher (the sky's Stretch layers fill the extra top), so more sky and scenery shows.
            ParallaxBackgroundDef activeBg = parallaxView != null ? parallaxView.Active : null;
            groundDrop = activeBg != null ? activeBg.GroundDrop : 0f;
            view = new StripCamera(worldRoot != null ? sceneZoom : 1f, RestMiddle,
                ctx.Balance != null && ctx.Balance.trainLook != null ? ctx.Balance.trainLook.trainHeight : TrainLookDef.DefaultTrainHeight, groundDrop);
            LayWorld();
            UpdateTrainShift(train.id, dt);
            UpdateLookAround(dt);
            ApplyGeneratedArea();
            if (parallaxView != null)
            {
                parallaxView.SetView(ViewOffset, ViewMargin);
                parallaxView.SetTowns(TownAt(ctx, townPrevId, townPrevX), TownAt(ctx, townNextId, townNextX), DockX, motion); // houses near stations
                parallaxView.SetTrainLook(ctx.Balance != null ? ctx.Balance.trainLook : null); // global track
                if (parallaxView.HasBackground) parallaxView.Tick(sceneryScroll, sceneryTime, scrollDistance);
            }
            // The built-in sleepers are hidden when the background draws its own ground: don't move them then.
            if (sleeperTiles.Count > 0 && sleeperTiles[0] != null && sleeperTiles[0].gameObject.activeInHierarchy)
                WrapLayer(sleeperTiles, scrollDistance, sleeperTileStep);

            Color smokeBase = wornOut || hot || standing
                ? brokenDownSmokeColor
                : (train.condition < wornThreshold
                    ? wornSmokeColor
                    : (train.overhaulDistanceRemaining > 1.0 ? tunedOverhaulSmokeColor : healthySmokeColor));

            if (sky == null) sky = GetComponent<SkyView>();
            if (sky != null && sky.IsOn) smokeBase *= sky.SteamLight;

            bool isMoving = !train.docked && simSpeed > 0.1f;

            // Cars sized from their sprite pixels and coupled snugly; the train vibrates (TrainLook / loco Vibration)
            // and the wheels turn with the ground.
            TrainLookDef look = ctx.Balance != null && ctx.Balance.trainLook != null ? ctx.Balance.trainLook : TrainLookDef.Default;
            float k = look.PixelScale;
            float groundSprite = pixelSpeed / k;
            TrainVibration vibration = currentLoco != null ? currentLoco.VibrationOrDefault(look) : look.defaultVibration;
            float shake = WidgetSettingsStore.Current.reduceMotion ? 0f : (currentLoco != null ? currentLoco.ShakeAmount : 1f);
            trainMotion.Step(vibration, dt, groundSprite, isMoving, shake);
            trainRaise = look.trainHeight - TrainLookDef.DefaultTrainHeight;
            trainRoot.anchoredPosition = new Vector2(trainRestingPosition.x + trainShift + trainMotion.TrainOffsetX() * k - ViewOffset, look.trainHeight);
            if (bannerBaseKnown && breakdownBanner.activeSelf) PlaceSign((RectTransform)breakdownBanner.transform, bannerBasePosition, look);
            if (stopping) PlaceSign(stopSign.Rect, signBasePosition, look);
            LayoutTrain(look, dt, groundSprite, isMoving);
            if (stationCrowd != null)
                stationCrowd.Tick(ctx.Fleet, train, carRects, currentWagonDefs, new Vector2(trainRestingPosition.x + trainShift - ViewOffset, look.trainHeight), dt,
                    ctx.Ticks.TimeScale, locomotiveView != null && locomotiveView.BodyImage != null ? locomotiveView.BodyImage.material : null);

            if (locomotiveView != null)
                locomotiveView.AnimateSteam(Time.unscaledTime, isMoving, false, smokeBase);

            UpdateStationPosition(ctx, train);

            if (toastTimer > 0f && payoutToastText != null)
            {
                toastTimer -= dt;
                float rise = WidgetSettingsStore.Current.reduceMotion ? 0f : (2.2f - toastTimer) * 18f;
                PlaceToast(rise);
                if (toastTimer <= 0f) payoutToastText.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Puts a sign over the train: above the locomotive and the height of the stations' name signs at any zoom, but never
        /// off the top of the strip.
        /// </summary>
        /// <param name="rest">Where it was put by hand, with the train where TrainVisual stands.</param>
        private void PlaceSign(RectTransform sign, Vector2 rest, TrainLookDef look)
        {
            float locoTop = view.Y(look.trainHeight + (carRects.Count > 0 ? carRects[0].yMax : 76f));
            float signTop = stationView != null ? view.Y(StationY + stationView.SignTop) : 0f;
            float stripTop = ((RectTransform)transform).rect.height;
            float y = Mathf.Min(Mathf.Max(rest.y, Mathf.Max(locoTop + 6f, signTop + 3f) + sign.rect.height * 0.5f), stripTop - sign.rect.height * 0.5f - 2f);
            sign.anchoredPosition = new Vector2(KeepInSight(sign, ToStripX(rest.x + trainShift - Centring)) - lookOffset * view.Zoom, y);
        }

        private void SyncRegionEnvironmentSprites(GameContext ctx, TrainState train)
        {
            if (train.route == null || train.route.stops.Count == 0) return;
            StationDef st = ctx.Network.GetStation(ctx.Fleet.GetPlace(train).From);
            RegionDef reg = st != null ? st.Region : null;
            if (reg == null || reg.Id == lastRegionSpriteId) return;
            lastRegionSpriteId = reg.Id;
            Biome = reg.Biome;
            ApplyRegionSprites(reg);
        }

        public void ApplyRegionSprites(RegionDef reg)
        {
            if (reg == null) return;
            if (parallaxView != null) parallaxView.SetOverride(reg.ParallaxBackground);
            if (grassStripImage != null && reg.GroundSprite != null)
                grassStripImage.sprite = reg.GroundSprite;
        }

        public ParallaxBackgroundView ParallaxView => parallaxView;
        public void SetParallaxView(ParallaxBackgroundView view) => parallaxView = view;

        // ------------------------------------------------------------------ Stations in the strip
        // A station moves exactly like the ground: it comes in from the right at the train's speed and slides into its
        // docked spot as the train brakes, and the one just left slides away to the left the same way. Its position is
        // the real distance left on the track (in strip pixels), moved every frame by the same pixel speed as the
        // ground and gently corrected towards the simulation, so it never drifts and never jumps.

        private sealed class StationSlot
        {
            public StationVisualView View;
            public StationWildlifeView Birds;
            public string Id;        // station shown (null = free)
            public string BirdsFor;  // station the birds' visit belongs to
        }

        private readonly List<StationSlot> stationSlots = new List<StationSlot>();
        private string legKey, legTo;
        private float departTraveledPx, arriveRemainingPx;
        private float lastPixelSpeed;
        private readonly List<(string id, float x)> visibleStations = new List<(string, float)>();

        private void EnsureStationSlots()
        {
            if (stationSlots.Count > 0 && stationSlots[0].View == stationView) return;
            stationSlots.Clear();
            if (stationView == null) return;
            if (stationWildlife == null) stationWildlife = stationView.GetComponentInChildren<StationWildlifeView>(true);
            stationSlots.Add(new StationSlot { View = stationView, Birds = stationWildlife });
            // A second copy for when the station just left and the next one are on screen together (short tracks).
            if (Application.isPlaying)
            {
                GameObject copy = Instantiate(stationView.gameObject, stationView.transform.parent, false);
                copy.name = stationView.gameObject.name + "_Next";
                copy.transform.SetSiblingIndex(stationView.transform.GetSiblingIndex() + 1);
                copy.SetActive(false);
                Transform birdLayer = copy.transform.Find("Birds");
                if (birdLayer != null) for (int i = birdLayer.childCount - 1; i >= 0; i--) Destroy(birdLayer.GetChild(i).gameObject); // copied bird images

                StationVisualView v = copy.GetComponent<StationVisualView>();
                if (v != null) stationSlots.Add(new StationSlot { View = v, Birds = copy.GetComponentInChildren<StationWildlifeView>(true) });
            }
        }

        private void UpdateStationPosition(GameContext ctx, TrainState train)
        {
            if (stationView == null || stationView.RootRect == null || train.route == null || train.route.stops.Count == 0)
                return;
            EnsureStationSlots();
            float dt = Time.unscaledDeltaTime;
            visibleStations.Clear();
            // The stations next to it on the track: also the ones it drives through without stopping.
            TrainPlace place = ctx.Fleet.GetPlace(train);
            string fromId = place.From ?? train.route.stops[Mathf.Clamp(train.stopIndex, 0, train.route.stops.Count - 1)];

            if (train.docked)
            {
                legKey = null;
                visibleStations.Add((fromId, DockX));
                townPrevX = townNextX = DockX;
                townPrevId = townNextId = fromId;
            }
            else
            {
                string toId = place.To ?? fromId;
                float k = pixelsPerSimSpeed;
                float simTraveled = (float)place.Position * k;
                float simRemaining = (float)(place.Length * k) - simTraveled;
                string key = fromId + ">" + toId; // not the stop numbers: a new route keeps the trip under way
                if (key != legKey)
                {
                    // Driving through a station: it slides on from where it is now.
                    bool through = legKey != null && !place.FromStop && fromId == legTo && Mathf.Abs(simTraveled + arriveRemainingPx) < 200f;
                    legKey = key;
                    legTo = toId;
                    departTraveledPx = through ? lastPixelSpeed * dt - arriveRemainingPx : simTraveled;
                    arriveRemainingPx = simTraveled + simRemaining - departTraveledPx;
                }
                else
                {
                    // Same motion as the ground this frame, then a soft pull towards the simulation (it ticks 10× a second).
                    departTraveledPx += lastPixelSpeed * dt;
                    arriveRemainingPx -= lastPixelSpeed * dt;
                    float pull = 1f - Mathf.Exp(-dt * 4f);
                    departTraveledPx = Mathf.Lerp(departTraveledPx, simTraveled, pull);
                    arriveRemainingPx = Mathf.Lerp(arriveRemainingPx, simRemaining, pull);
                }
                if (place.ToStop) arriveRemainingPx = Mathf.Max(0f, arriveRemainingPx);
                float departX = DockX - departTraveledPx;
                float arriveX = DockX + arriveRemainingPx;
                // Appear / disappear outside the generated area, never where you can see it.
                float stripWidth = ((RectTransform)transform).rect.width;
                float exitX = Mathf.Min(departedExitStationX, ViewOffset - ViewMargin - 260f);
                float enterX = Mathf.Max(approachingEnterStationX, stripWidth + ViewOffset + ViewMargin + 260f);
                if (departX > exitX) visibleStations.Add((fromId, departX));
                if (arriveX < enterX && toId != fromId) visibleStations.Add((toId, arriveX));
                // Towns for the parallax (even far off-screen: houses start to thicken before the station shows).
                townPrevX = departX;
                townNextX = toId != fromId ? arriveX : float.NaN;
                townPrevId = fromId;
                townNextId = toId;
            }
            PlaceStations(ctx, train);
        }

        /// <summary>A station for the scenery: where it is, which one, and how far its town has grown.</summary>
        private static ParallaxTown TownAt(GameContext ctx, string id, float x)
        {
            StationDef station = id != null && !float.IsNaN(x) ? ctx.Network.GetStation(id) : null;
            return ParallaxTown.At(x, station, station != null ? ctx.Development.GetStationLevel(station) : 0);
        }

        private void PlaceStations(GameContext ctx, TrainState train)
        {
            // Keep each station on the copy that already shows it (so its birds carry on), give new ones a free copy.
            foreach (StationSlot slot in stationSlots)
                if (slot.Id != null && !visibleStations.Exists(v => v.id == slot.Id)) slot.Id = null;
            foreach ((string id, float x) in visibleStations)
            {
                StationSlot slot = stationSlots.Find(s => s.Id == id) ?? stationSlots.Find(s => s.Id == null);
                if (slot == null) continue;
                slot.Id = id;
                ApplyStationVisual(ctx, id, slot.View);
                RectTransform rt = slot.View.RootRect;
                rt.anchoredPosition = new Vector2(x - ViewOffset, StationY);
                if (!rt.gameObject.activeSelf) rt.gameObject.SetActive(true);
            }
            bool moving = !train.docked && ctx.Fleet.GetCurrentSpeed(train) > 0.1d;
            Vector3 nose = TrainNoseWorld();
            foreach (StationSlot slot in stationSlots)
            {
                if (slot.Id == null)
                {
                    if (slot.View.RootRect.gameObject.activeSelf) slot.View.RootRect.gameObject.SetActive(false);
                    if (slot.BirdsFor != null && slot.Birds != null) slot.Birds.EndVisit();
                    slot.BirdsFor = null;
                    continue;
                }
                if (slot.Birds == null) continue;
                if (slot.BirdsFor != slot.Id)
                {
                    slot.BirdsFor = slot.Id;
                    slot.Birds.BeginVisit(ctx.Network.GetStation(slot.Id), train.docked);
                }
                bool dockedHere = train.docked && slot.Id == train.route.stops[Mathf.Clamp(train.stopIndex, 0, train.route.stops.Count - 1)];
                slot.Birds.Tick(Time.unscaledDeltaTime, nose, moving, dockedHere);
            }
        }

        private readonly Vector3[] noseCorners = new Vector3[4];

        /// <summary>World position of the front of the train (right edge of the locomotive).</summary>
        private Vector3 TrainNoseWorld()
        {
            RectTransform loco = locomotiveView != null ? locomotiveView.RootRect : trainRoot;
            if (loco == null) return Vector3.zero;
            loco.GetWorldCorners(noseCorners);
            return new Vector3(noseCorners[2].x, (noseCorners[0].y + noseCorners[2].y) * 0.5f, noseCorners[0].z);
        }

        private void ApplyStationVisual(GameContext ctx, string stationId) => ApplyStationVisual(ctx, stationId, stationView);

        private void ApplyStationVisual(GameContext ctx, string stationId, StationVisualView view)
        {
            StationDef st = ctx.Network.GetStation(stationId);
            string title;
            if (st == null)
            {
                title = stationId.ToUpperInvariant();
            }
            else
            {
                int lv = ctx.Development.GetStationLevel(st);
                title = lv > 0 ? $"{st.DisplayName.ToUpperInvariant()} (LV.{lv})" : st.DisplayName.ToUpperInvariant();
            }
            view.ApplyStation(st, title);
        }

        // ------------------------------------------------------------------ Generated area & looking around

        /// <summary>
        /// Centres the whole train (locomotive + wagons) in the part of the strip you can see, so there's as much room to look
        /// back as ahead. The train is placed once; what changes afterwards (the console's map sliding away, more or fewer
        /// wagons) moves the view, and the landscape with it. Another train or another widget size places it anew.
        /// </summary>
        private void UpdateTrainShift(int trainId, float dt)
        {
            float middle = RestMiddle, width = RestWidth;
            // carRects belong to the train shown last frame: another one is placed again once it has been measured.
            if (trainId != trainShiftTrain) { trainShiftTrain = trainId; trainShiftFresh = 2; }
            if (trainShiftFresh > 0 || Mathf.Abs(width - trainShiftWidth) > 0.5f) { trainShiftKnown = false; trainShiftFresh = Mathf.Max(0, trainShiftFresh - 1); }
            float length = carRects.Count > 0 ? -carRects[carRects.Count - 1].xMin : 0f; // nose to the back of the last wagon
            float moved = centreTrain ? (coveredLeft + ((RectTransform)transform).rect.width - CoveredNow) * 0.5f - middle : 0f;
            if (!trainShiftKnown)
            {
                seenMoved = moved;
                grownLength = 0f;
                if (carRects.Count == 0) return;
                trainShiftKnown = true;
                trainShiftWidth = width;
                trainShiftLength = length;
                trainShift = centreTrain ? middle + length * 0.5f + centreOffset - trainRestingPosition.x : 0f;
                return;
            }
            seenMoved = Ease(seenMoved, moved, 1f - Mathf.Exp(-dt * 7f));
            grownLength = Ease(grownLength, centreTrain ? length - trainShiftLength : 0f, 1f - Mathf.Exp(-dt * 3f));
        }

        private static float Ease(float from, float to, float k) => Mathf.Abs(to - from) < 0.05f ? to : Mathf.Lerp(from, to, k);

        // ------------------------------------------------------------------ Zoom

        private float zoomWish, zoomSaveIn; // the mouse wheel's zoom until it is in the settings
        private bool zoomKnown;

        /// <summary>The mouse wheel over the strip zooms the scenery; the strip's borders stay, the rails stay at their height.</summary>
        private void UpdateZoom(float dt)
        {
            int saved = WidgetSettingsStore.Current.sceneZoomPercent;
            float set = Mathf.Clamp(saved > 0 ? saved / 100f : defaultSceneZoom, StripCamera.Furthest, StripCamera.Closest);
            UnityEngine.InputSystem.Mouse mouse = UnityEngine.InputSystem.Mouse.current;
            float raw = mouse != null ? mouse.scroll.ReadValue().y : 0f;
            if (Mathf.Abs(raw) > 0.01f)
            {
                Vector2 at = mouse.position.ReadValue();
                if (PointOnStrip(at) && !PointOverControl(at))
                {
                    zoomWish = StripCamera.Wheel(zoomSaveIn > 0f ? zoomWish : set, StripCamera.Notches(raw));
                    zoomSaveIn = 0.6f;
                    DesktopWidgetWindow.Instance?.NoteActivity();
                }
            }
            if (zoomSaveIn > 0f)
            {
                set = zoomWish;
                zoomSaveIn -= dt;
                if (zoomSaveIn <= 0f) SaveZoom(); // once, not at every notch
            }
            sceneZoom = zoomKnown && Mathf.Abs(set - sceneZoom) > 0.002f && !WidgetSettingsStore.Current.reduceMotion
                ? Mathf.Lerp(sceneZoom, set, 1f - Mathf.Exp(-dt * 12f)) : set;
            zoomKnown = true;
        }

        private void SaveZoom()
        {
            zoomSaveIn = 0f;
            int percent = Mathf.RoundToInt(zoomWish * 100f);
            if (percent != WidgetSettingsStore.Current.sceneZoomPercent) WidgetSettingsStore.Edit(s => s.sceneZoomPercent = percent);
        }

        /// <summary>The world inside the strip: as wide as the strip, high enough for the sky, scaled around the rails.</summary>
        private void LayWorld()
        {
            if (worldRoot == null) return;
            if (worldRoot.pivot != Vector2.zero || worldRoot.anchorMax != Vector2.right)
            {
                worldRoot.anchorMin = Vector2.zero;
                worldRoot.anchorMax = Vector2.right;
                worldRoot.pivot = Vector2.zero;
            }
            Vector2 size = new Vector2(0f, ((RectTransform)transform).rect.height + groundDrop);
            if (worldRoot.sizeDelta != size) worldRoot.sizeDelta = size;
            if (worldRoot.anchoredPosition != view.Origin) worldRoot.anchoredPosition = view.Origin;
            if (!Mathf.Approximately(worldRoot.localScale.x, view.Zoom)) worldRoot.localScale = new Vector3(view.Zoom, view.Zoom, 1f);
        }

        /// <summary>The "+$" over the train, never off the strip's top.</summary>
        private void PlaceToast(float rise)
        {
            RectTransform rt = payoutToastText.rectTransform;
            float above = toastBasePosition.y - TrainLookDef.DefaultTrainHeight; // over the wheels
            float top = ((RectTransform)transform).rect.height - rt.rect.height * (1f - rt.pivot.y);
            float y = Mathf.Min(view.Y(TrainLookDef.DefaultTrainHeight + trainRaise) + above * Mathf.Min(view.Zoom, 1.5f), top - 24f);
            rt.anchoredPosition = new Vector2(ToStripX(toastBasePosition.x + trainShift - ViewOffset), Mathf.Min(y + rise, top));
        }

        /// <summary>Current look-around offset in canvas px (+ = looking ahead). 0 = centred on the train.</summary>
        public float LookOffset => lookOffset;

        /// <summary>Sets the look-around offset from code (tests, tools); it drifts back like after a drag.</summary>
        public void LookAt(float offset)
        {
            lookOffset = offset;
            lookLastInput = Time.unscaledTime;
        }

        /// <summary>How far you can look either way (canvas px) = the generated area past each strip edge.</summary>
        public float LookRange => lookMargin + ((RectTransform)transform).rect.width * 0.5f * (1f - 1f / Mathf.Max(1f, sceneZoom));

        /// <summary>
        /// Keeps the built-in ground (grass, ballast, rail, sleepers) filled across the whole generated area — wider than
        /// the strip by <see cref="lookMargin"/> on each side — and slides it with the look offset.
        /// </summary>
        private void ApplyGeneratedArea()
        {
            RectTransform strip = (RectTransform)transform;
            float w = strip.rect.width;
            Canvas canvas = GetComponentInParent<Canvas>();
            float screenW = canvas != null ? ((RectTransform)canvas.rootCanvas.transform).rect.width : w;
            lookMargin = Mathf.Max(0f, (screenW * generatedScreenWidths - w) * 0.5f);

            Stretch(grassStripImage != null ? grassStripImage.rectTransform : null);
            Stretch(ballastImage != null ? ballastImage.rectTransform : null);
            Stretch(steelRailImage != null ? steelRailImage.rectTransform : null);
            RectTransform sleeperRoot = sleeperTiles.Count > 0 && sleeperTiles[0] != null ? sleeperTiles[0].parent as RectTransform : null;
            if (sleeperRoot != null && sleeperRoot != strip) Stretch(sleeperRoot);

            // Enough sleepers to cover the wider area (plus one step either side for wrapping).
            if (sleeperTiles.Count > 0 && sleeperTiles[0] != null && sleeperTileStep > 0.1f && sleeperTiles[0].gameObject.activeInHierarchy)
            {
                int needed = Mathf.CeilToInt((w + ViewMargin * 2f) / sleeperTileStep) + 3;
                while (sleeperTiles.Count < needed)
                {
                    RectTransform t = Instantiate(sleeperTiles[0], sleeperTiles[0].parent, false);
                    t.name = $"Tie_{sleeperTiles.Count}";
                    sleeperTiles.Add(t);
                }
            }
        }

        /// <summary>Full-width ground piece: reaches ViewMargin past both strip edges and moves with the view.</summary>
        private void Stretch(RectTransform rt)
        {
            if (rt == null || rt.anchorMin.x != 0f || rt.anchorMax.x != 1f) return;
            Vector2 min = new Vector2(-ViewMargin - ViewOffset, rt.offsetMin.y);
            Vector2 max = new Vector2(ViewMargin - ViewOffset, rt.offsetMax.y);
            if (rt.offsetMin != min) rt.offsetMin = min;
            if (rt.offsetMax != max) rt.offsetMax = max;
        }

        /// <summary>Hold the left button on an empty part of the strip and drag sideways to look around; drifts back after.</summary>
        private void UpdateLookAround(float dt)
        {
            UnityEngine.InputSystem.Mouse mouse = UnityEngine.InputSystem.Mouse.current;
            float now = Time.unscaledTime;
            if (dragToLookAround && mouse != null)
            {
                Vector2 mp = mouse.position.ReadValue();
                if (mouse.leftButton.wasPressedThisFrame && PointOnStrip(mp) && !PointOverControl(mp))
                {
                    lookPressPending = true;
                    lookPressPos = mp;
                }
                if (lookPressPending && mouse.leftButton.isPressed && Mathf.Abs(mp.x - lookPressPos.x) > 6f)
                {
                    lookPressPending = false;
                    lookDragging = true;
                    lookLastMouseX = mp.x;
                    DesktopWidgetWindow dw = DesktopWidgetWindow.Instance;
                    if (dw != null && !dw.PointerCaptured) { dw.PointerCaptured = true; lookCaptured = true; }
                }
                if (lookDragging)
                {
                    if (mouse.leftButton.isPressed)
                    {
                        Canvas canvas = GetComponentInParent<Canvas>();
                        float scale = canvas != null ? Mathf.Max(0.01f, canvas.rootCanvas.scaleFactor) : 1f;
                        lookOffset -= (mp.x - lookLastMouseX) / (scale * sceneZoom); // grab the world: drag left = look ahead
                        lookLastMouseX = mp.x;
                        lookLastInput = now;
                    }
                    else EndLookDrag();
                }
                // A click (no drag) on the train opens the Train & upgrades panel.
                if (lookPressPending && mouse.leftButton.wasReleasedThisFrame && PointOnTrain(mp)) TrainClicked?.Invoke();
                if (!mouse.leftButton.isPressed) lookPressPending = false;
            }
            else if (lookDragging) EndLookDrag();

            if (!lookDragging && now - lookLastInput > lookReturnDelay && lookOffset != 0f)
            {
                lookOffset = Mathf.Lerp(lookOffset, 0f, 1f - Mathf.Exp(-dt * lookReturnSpeed));
                if (Mathf.Abs(lookOffset) < 0.25f) lookOffset = 0f;
            }
            lookOffset = Mathf.Clamp(lookOffset, -LookRange, LookRange);
        }

        private void EndLookDrag()
        {
            lookDragging = false;
            if (lookCaptured && DesktopWidgetWindow.Instance != null) DesktopWidgetWindow.Instance.PointerCaptured = false;
            lookCaptured = false;
        }

        /// <summary>The player clicked the train (no drag). The HUD opens the Fleet manager.</summary>
        public static event System.Action TrainClicked;

        private bool PointOnTrain(Vector2 screen)
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
            if (locomotiveView != null && locomotiveView.RootRect != null &&
                RectTransformUtility.RectangleContainsScreenPoint(locomotiveView.RootRect, screen, cam)) return true;
            foreach (WagonVisualView w in wagonViews)
                if (w != null && w.isActiveAndEnabled && w.RootRect != null &&
                    RectTransformUtility.RectangleContainsScreenPoint(w.RootRect, screen, cam)) return true;
            return false;
        }

        private bool PointOnStrip(Vector2 screen)
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
            return RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, screen, cam) && TakesMouse(screen, cam);
        }

        private static readonly List<UnityEngine.EventSystems.RaycastResult> lookHits = new List<UnityEngine.EventSystems.RaycastResult>();

        /// <summary>Tells the strip how much of it the rails and the console cover (HUD builder).</summary>
        public void ConfigureCovered(float left, float right)
        {
            coveredLeft = left;
            coveredRight = right;
        }

        /// <summary>Over a button, a rail, a panel or the debug menu? Then a press there isn't a look-around drag.</summary>
        private bool PointOverControl(Vector2 screen)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (DebugMenu.ContainsScreenPoint(screen)) return true;
#endif
            UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
            if (es == null) return false;
            UnityEngine.EventSystems.PointerEventData data = new UnityEngine.EventSystems.PointerEventData(es) { position = screen };
            lookHits.Clear();
            es.RaycastAll(data, lookHits);
            // Whatever lies on top there isn't part of the strip: rails, console, panels.
            if (lookHits.Count > 0 && lookHits[0].gameObject != null && !lookHits[0].gameObject.transform.IsChildOf(transform)) return true;
            foreach (UnityEngine.EventSystems.RaycastResult r in lookHits)
            {
                if (r.gameObject == null) continue;
                if (r.gameObject.GetComponentInParent<UnityEngine.UI.Selectable>() != null) return true;
                if (r.gameObject.GetComponentInParent<WidgetPanel>() != null) return true;
            }
            return false;
        }

        /// <summary>Shakes the train once (debug / preview).</summary>
        public void TriggerShudder() => trainMotion.TriggerShudder();

        /// <summary>
        /// Places the locomotive and wagons with <see cref="TrainLayout"/> (whole sprite pixels, snug joins), adds each
        /// car's vibration lift and advances wheel animations. Runs every frame, so Look edits show live in Play mode.
        /// </summary>
        private void LayoutTrain(TrainLookDef look, float dt, float groundSprite, bool moving)
        {
            carInfos.Clear();
            carInfos.Add(TrainCarInfo.From(currentLoco));
            for (int i = 0; i < wagonViews.Count; i++)
                carInfos.Add(TrainCarInfo.From(i < currentWagonDefs.Count ? currentWagonDefs[i] : null));
            TrainLayout.Compute(look, carInfos, carRects);
            float k = look.PixelScale;

            if (locomotiveView != null && carRects.Count > 0)
            {
                Rect r = carRects[0];
                locomotiveView.ApplySize(r.size, k);
                PlaceCar(locomotiveView.RootRect, r, trainMotion.CarLift(0, -r.xMax / k, r.width / k) * k);
                locomotiveView.TickAnimation(dt, groundSprite, moving);
            }
            for (int i = 0; i < wagonViews.Count; i++)
            {
                WagonVisualView view = wagonViews[i];
                if (view == null || i + 1 >= carRects.Count) continue;
                Rect r = carRects[i + 1];
                RectTransform rt = view.RootRect;
                if (rt.sizeDelta != r.size) rt.sizeDelta = r.size;
                PlaceCar(rt, r, trainMotion.CarLift(i + 1, -r.xMax / k, r.width / k) * k);
                view.TickAnimation(dt, groundSprite, moving);
            }
        }

        private static void PlaceCar(RectTransform rt, Rect r, float lift)
        {
            if (rt == null) return;
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(r.xMax, r.yMin + lift);
        }

        private void SyncTrainVisuals(FleetManager fleet, TrainState train)
        {
            LocomotiveDef loco = fleet.GetLocomotive(train);
            currentLoco = loco;
            if (loco != null && loco.Id != lastLocomotiveId)
            {
                lastLocomotiveId = loco.Id;
                if (loco.VisualPrefabOverride != null)
                {
                    if (locomotiveView != null) Destroy(locomotiveView.gameObject);
                    GameObject inst = Instantiate(loco.VisualPrefabOverride, trainRoot, false);
                    inst.name = "Locomotive";
                    locomotiveView = inst.GetComponent<LocomotiveVisualView>();
                }
                if (locomotiveView != null)
                    locomotiveView.ApplyDefinition(loco);
                lastWagonSignature = -1; // Force wagon layout refresh for new locomotive width
            }

            int sig = train.wagons.Count;
            for (int i = 0; i < train.wagons.Count; i++)
                sig = sig * 31 + (train.wagons[i].defId != null ? train.wagons[i].defId.GetHashCode() : 0);

            if (sig == lastWagonSignature) return;
            lastWagonSignature = sig;

            List<WagonDef> defs = fleet.GetWagonDefs(train);
            currentWagonDefs.Clear();
            currentWagonDefs.AddRange(defs);
            RectTransform container = wagonsContainer != null ? wagonsContainer : trainRoot;

            // Check if pre-placed scene wagons already match 1:1 (preserves scene tweaks on starter wagons!)
            bool matchesExisting = wagonViews.Count == defs.Count;
            if (matchesExisting)
            {
                for (int i = 0; i < defs.Count; i++)
                {
                    if (wagonViews[i] == null || wagonViews[i].PreviewDefinition != defs[i])
                    {
                        matchesExisting = false;
                        break;
                    }
                }
            }

            if (!matchesExisting)
            {
                for (int i = 0; i < wagonViews.Count; i++)
                {
                    if (wagonViews[i] != null) Destroy(wagonViews[i].gameObject);
                }
                wagonViews.Clear();

                for (int i = 0; i < defs.Count; i++)
                {
                    WagonDef def = defs[i];
                    WagonVisualView view = SpawnWagonVisual(def, container, i);
                    wagonViews.Add(view);
                }
            }

            // Sprites and tints; sizes and positions come from LayoutTrain every frame.
            for (int i = 0; i < wagonViews.Count; i++)
            {
                WagonVisualView view = wagonViews[i];
                if (view != null) view.ApplyDefinition(i < defs.Count ? defs[i] : null);
            }
        }

        private WagonVisualView SpawnWagonVisual(WagonDef def, RectTransform parent, int index)
        {
            if (def != null && def.VisualPrefabOverride != null)
            {
                GameObject custom = Instantiate(def.VisualPrefabOverride, parent, false);
                custom.name = $"Wagon_{index}_{(def != null ? def.Id : "car")}";
                var v = custom.GetComponent<WagonVisualView>();
                if (v != null) return v;
            }

            if (defaultWagonPrefab != null)
            {
                WagonVisualView inst = Instantiate(defaultWagonPrefab, parent, false);
                inst.name = $"Wagon_{index}_{(def != null ? def.Id : "car")}";
                return inst;
            }

            // Minimal fallback if no prefab was assigned
            UnityEngine.UI.Image img = UiBuilder.CreatePanel($"Wagon_{index}", parent,
                new Color(0.28f, 0.44f, 0.58f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                Vector2.zero, new Vector2(120f, 64f), new Vector2(1f, 0f), raycastTarget: false);
            var fallback = img.gameObject.AddComponent<WagonVisualView>();
            fallback.ConfigureReferences(img.rectTransform, img);
            return fallback;
        }

        private static void WrapLayer(List<RectTransform> tiles, float scroll, float step)
        {
            if (tiles == null || tiles.Count == 0 || step <= 0.1f) return;
            float span = tiles.Count * step;
            for (int i = 0; i < tiles.Count; i++)
            {
                if (tiles[i] == null) continue;
                Vector2 pos = tiles[i].anchoredPosition;
                float x = Mathf.Repeat(i * step - scroll, span) - step;
                tiles[i].anchoredPosition = new Vector2(x, pos.y); // smooth, no whole-pixel steps
            }
        }

        /// <summary>Fallback procedural build only if placed on an empty GameObject without scene setup.</summary>
        public void BuildFallbackRuntimeHierarchy(Transform parent)
        {
            RectTransform root = GetComponent<RectTransform>();
            root.SetParent(parent, false);
            root.anchorMin = new Vector2(0f, 0f);
            root.anchorMax = new Vector2(0.77f, 0f);
            root.pivot = new Vector2(0f, 0f);
            root.anchoredPosition = Vector2.zero;
            root.sizeDelta = new Vector2(0f, 230f);

            trainRoot = UiBuilder.CreateRect("TrainVisual", root,
                new Vector2(0f, 0f), new Vector2(0f, 0f), trainRestingPosition,
                new Vector2(160f, 82f), new Vector2(1f, 0f));

            UnityEngine.UI.Image locoImg = UiBuilder.CreatePanel("Locomotive", trainRoot,
                new Color(0.75f, 0.19f, 0.16f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                Vector2.zero, new Vector2(132f, 76f), new Vector2(1f, 0f), raycastTarget: false);
            locomotiveView = locoImg.gameObject.AddComponent<LocomotiveVisualView>();
            locomotiveView.ConfigureReferences(locoImg.rectTransform, locoImg, null, new List<UnityEngine.UI.Image>());
        }
    }
}
