using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Close-up side-view bottom strip (parallax mountains, clouds, trees, grass, sleepers,
    /// station depot building, and dynamic pixel-art locomotive + wagons + wear/breakdown visuals).
    /// All visual elements, prefabs, parallax speeds, and colors are serialized in the Scene/Prefab
    /// so you can move objects in the Scene View or swap pixel-art sprites directly in the Inspector.
    /// </summary>
    public sealed class BottomStripWorldView : MonoBehaviour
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
        [SerializeField] private GroundPickupVisualView groundPickupView;
        [SerializeField] private GameObject breakdownBanner;
        [SerializeField] private UnityEngine.UI.Text payoutToastText;

        [Header("Parallax Layers & Tiles")]
        [SerializeField] private List<RectTransform> mountainTiles = new List<RectTransform>();
        [SerializeField] private List<RectTransform> cloudTiles = new List<RectTransform>();
        [SerializeField] private List<RectTransform> treeTiles = new List<RectTransform>();
        [SerializeField] private List<RectTransform> sleeperTiles = new List<RectTransform>();
        [SerializeField] private UnityEngine.UI.Image grassStripImage;
        [SerializeField] private UnityEngine.UI.Image ballastImage;
        [SerializeField] private UnityEngine.UI.Image steelRailImage;

        [Header("Layered parallax background (TrainIdle ▸ Art ▸ Parallax Simulator)")]
        [Tooltip("Draws a ParallaxBackgroundDef. When it has a background, the simple mountain / cloud / tree tiles above are hidden.")]
        [SerializeField] private ParallaxBackgroundView parallaxView;

        [Header("Parallax & Scroll Tuning")]
        [Tooltip("UI pixels scrolled per 1.0 simulation speed unit.")]
        [SerializeField] private float pixelsPerSimSpeed = 18f;
        [SerializeField] private float mountainParallax = 0.12f;
        [SerializeField] private float mountainTileStep = 240f;
        [SerializeField] private float cloudParallax = 0.05f;
        [SerializeField] private float cloudAmbientDrift = 6f;
        [SerializeField] private float cloudTileStep = 340f;
        [SerializeField] private float treeParallax = 0.45f;
        [SerializeField] private float treeTileStep = 76f;
        [SerializeField] private float sleeperTileStep = 34f;

        [Header("Train Bobbing & Station Positions")]
        [Tooltip("If enabled, uses whatever position you drag TrainVisual to in the Scene View as its resting spot.")]
        [SerializeField] private bool useSceneTrainPosition = true;
        [SerializeField] private Vector2 trainRestingPosition = new Vector2(640f, 59f);
        [SerializeField] private float bobAmplitude = 2.0f;
        [SerializeField] private float dockedStationX = 580f;
        [SerializeField] private float departedExitStationX = -240f;
        [SerializeField] private float approachingEnterStationX = 1700f;
        [SerializeField] private float groundPickupEnterX = 1360f;
        [SerializeField] private float groundPickupExitX = 120f;

        [Header("Smoke & Toast Colors")]
        [SerializeField] private Color healthySmokeColor = new Color(0.95f, 0.96f, 0.98f, 1f);
        [SerializeField] private Color tunedOverhaulSmokeColor = new Color(1.00f, 0.95f, 0.78f, 1f);
        [SerializeField] private Color wornSmokeColor = new Color(0.55f, 0.53f, 0.50f, 1f);
        [SerializeField] private Color brokenDownSmokeColor = new Color(0.18f, 0.18f, 0.20f, 1f);
        [SerializeField] private Color incomeToastColor = new Color(0.45f, 1.00f, 0.55f, 1f);
        [SerializeField] private Color townUpToastColor = new Color(0.98f, 0.86f, 0.36f, 1f);
        [SerializeField] private Color welfareUpToastColor = new Color(0.48f, 0.88f, 1.00f, 1f);
        [SerializeField] private Color salvageToastColor = new Color(1.00f, 0.82f, 0.32f, 1f);

        private float stationBaseY = 56f;
        private float groundPickupBaseY = 56f;
        private Vector2 toastBasePosition = new Vector2(560f, 148f);
        private float toastTimer;
        private float scrollDistance;
        private float sceneryScroll;
        private float sceneryTime;
        private float bobPhase;

        private string lastLocomotiveId;
        private int lastWagonSignature = -1;
        private string lastRegionSpriteId;

        public bool IsPrebuilt => trainRoot != null && locomotiveView != null;

        public void ConfigureSceneReferences(
            LocomotiveVisualView locoPrefab,
            WagonVisualView wagonPrefab,
            RectTransform trainRt,
            LocomotiveVisualView locoInstance,
            RectTransform wagonsRt,
            List<WagonVisualView> initialWagons,
            StationVisualView stationInstance,
            GameObject bdBanner,
            UnityEngine.UI.Text toastTxt,
            List<RectTransform> mountains,
            List<RectTransform> clouds,
            List<RectTransform> trees,
            List<RectTransform> sleepers,
            UnityEngine.UI.Image grass,
            UnityEngine.UI.Image ballast,
            UnityEngine.UI.Image rail,
            GroundPickupVisualView pickupInstance = null)
        {
            defaultLocomotivePrefab = locoPrefab;
            defaultWagonPrefab = wagonPrefab;
            trainRoot = trainRt;
            locomotiveView = locoInstance;
            wagonsContainer = wagonsRt;
            wagonViews = initialWagons ?? new List<WagonVisualView>();
            stationView = stationInstance;
            groundPickupView = pickupInstance;
            breakdownBanner = bdBanner;
            payoutToastText = toastTxt;
            mountainTiles = mountains ?? new List<RectTransform>();
            cloudTiles = clouds ?? new List<RectTransform>();
            treeTiles = trees ?? new List<RectTransform>();
            sleeperTiles = sleepers ?? new List<RectTransform>();
            grassStripImage = grass;
            ballastImage = ballast;
            steelRailImage = rail;
        }

        private void Awake()
        {
            if (useSceneTrainPosition && trainRoot != null)
                trainRestingPosition = trainRoot.anchoredPosition;

            if (stationView != null && stationView.RootRect != null)
                stationBaseY = stationView.RootRect.anchoredPosition.y;

            if (groundPickupView != null && groundPickupView.RootRect != null)
                groundPickupBaseY = groundPickupView.RootRect.anchoredPosition.y;

            if (payoutToastText != null)
                toastBasePosition = payoutToastText.rectTransform.anchoredPosition;
        }

        private void Start()
        {
            if (!IsPrebuilt)
                BuildFallbackRuntimeHierarchy(transform.parent != null ? transform.parent : transform);

            if (groundPickupView != null)
            {
                groundPickupView.BindClick(OnClickGroundPickupInStrip);
                groundPickupView.gameObject.SetActive(false);
            }

            if (breakdownBanner != null) breakdownBanner.SetActive(false);
            if (payoutToastText != null) payoutToastText.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<TrainArrived>(OnTrainArrived);
            EventBus.Subscribe<TownLevelChanged>(OnTownLevelChanged);
            EventBus.Subscribe<RegionWelfareChanged>(OnWelfareChanged);
            EventBus.Subscribe<GroundPickupCollected>(OnGroundPickupCollected);
            EventBus.Subscribe<StationUnlocked>(OnStationUnlocked);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<TrainArrived>(OnTrainArrived);
            EventBus.Unsubscribe<TownLevelChanged>(OnTownLevelChanged);
            EventBus.Unsubscribe<RegionWelfareChanged>(OnWelfareChanged);
            EventBus.Unsubscribe<GroundPickupCollected>(OnGroundPickupCollected);
            EventBus.Unsubscribe<StationUnlocked>(OnStationUnlocked);
        }

        private void OnTrainArrived(TrainArrived e)
        {
            // The strip shows the selected train only.
            if (GameContext.Current != null && e.TrainId != GameContext.Current.Fleet.SelectedTrainId) return;
            ShowToast($"+${e.Income}", incomeToastColor);
        }

        private void OnGroundPickupCollected(GroundPickupCollected e) => ShowToast(e.Summary, salvageToastColor);

        private void OnStationUnlocked(StationUnlocked e)
        {
            GameContext ctx = GameContext.Current;
            string name = ctx != null ? ctx.Network.Name(e.StationId) : e.StationId;
            ShowToast($"New station: {name}!", welfareUpToastColor);
        }

        private void OnClickGroundPickupInStrip()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Encounters == null || ctx.Fleet.Trains.Count == 0) return;
            if (!ctx.Encounters.TryCollectGroundPickup(ctx.Fleet.SelectedTrainId, out string reason))
                ShowToast(reason, new Color(1f, 0.52f, 0.36f, 1f));
        }

        private void OnTownLevelChanged(TownLevelChanged e)
        {
            string cityName = GameContext.Current != null ? GameContext.Current.Network.Name(e.StationId) : e.StationId;
            ShowToast($"Town Up! {cityName} Lv.{e.NewLevel}", townUpToastColor);
        }

        private void OnWelfareChanged(RegionWelfareChanged e)
        {
            ShowToast($"Welfare Lv.{e.NewWelfareLevel}! (Rail Lv.{e.NewRailLevel})", welfareUpToastColor);
        }

        private void ShowToast(string text, Color color)
        {
            if (payoutToastText == null) return;
            payoutToastText.text = text;
            payoutToastText.color = color;
            payoutToastText.rectTransform.anchoredPosition = toastBasePosition;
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

            // The old breakdown banner now warns when wear is noticeably slowing the train.
            float wornThreshold = ctx.Balance != null ? ctx.Balance.wornThreshold : 0.75f;
            bool showWorn = train.condition < wornThreshold;
            if (breakdownBanner != null)
            {
                if (breakdownBanner.activeSelf != showWorn) breakdownBanner.SetActive(showWorn);
                if (showWorn)
                {
                    UnityEngine.UI.Text bannerText = breakdownBanner.GetComponentInChildren<UnityEngine.UI.Text>();
                    if (bannerText != null)
                        bannerText.text = $"WORN — {ctx.Fleet.GetWearSlowdown(train) * 100f:0}% slower";
                }
            }

            float dt = Time.unscaledDeltaTime;
            float simSpeed = (float)(ctx.Fleet.GetCurrentSpeed(train) * System.Math.Min(ctx.Ticks.TimeScale, 8d));
            float pixelSpeed = simSpeed * pixelsPerSimSpeed;
            if (ParallaxPreview.GroundSpeedOverride.HasValue) pixelSpeed = ParallaxPreview.GroundSpeedOverride.Value;
            scrollDistance += pixelSpeed * dt;

            // Settings ▸ Look ▸ Scenery motion: the background can move slower or not at all (rails always move).
            float motion = WidgetLayoutMath.MotionFactor(WidgetSettingsStore.Current.backgroundMotion);
            sceneryScroll += pixelSpeed * dt * motion;
            sceneryTime += dt * motion;

            bool layered = parallaxView != null && parallaxView.HasBackground;
            SetLegacySceneryVisible(!layered);
            if (layered) parallaxView.Tick(sceneryScroll, sceneryTime);

            WrapLayer(mountainTiles, sceneryScroll * mountainParallax, mountainTileStep);
            WrapLayer(cloudTiles, (sceneryScroll * cloudParallax) + sceneryTime * cloudAmbientDrift, cloudTileStep);
            WrapLayer(treeTiles, sceneryScroll * treeParallax, treeTileStep);
            WrapLayer(sleeperTiles, scrollDistance, sleeperTileStep);

            bool atFloor = train.condition <= ctx.Fleet.GetConditionFloor(train) + 1e-3;
            Color smokeBase = atFloor
                ? brokenDownSmokeColor
                : (train.condition < wornThreshold
                    ? wornSmokeColor
                    : (train.overhaulDistanceRemaining > 1.0 ? tunedOverhaulSmokeColor : healthySmokeColor));

            bool isMoving = !train.docked && simSpeed > 0.1f;
            if (isMoving)
            {
                bobPhase += dt * Mathf.Clamp(simSpeed * 2.2f, 4f, 22f);
                float bob = Mathf.Round(Mathf.Abs(Mathf.Sin(bobPhase)) * bobAmplitude);
                trainRoot.anchoredPosition = new Vector2(trainRestingPosition.x, trainRestingPosition.y + bob);
            }
            else
            {
                trainRoot.anchoredPosition = trainRestingPosition;
            }

            if (locomotiveView != null)
                locomotiveView.AnimateSteam(Time.unscaledTime, isMoving, false, smokeBase);

            UpdateStationPosition(ctx, train);
            UpdateGroundPickupPosition(ctx);

            if (toastTimer > 0f && payoutToastText != null)
            {
                toastTimer -= dt;
                float rise = (2.2f - toastTimer) * 18f;
                payoutToastText.rectTransform.anchoredPosition = new Vector2(toastBasePosition.x, toastBasePosition.y + rise);
                if (toastTimer <= 0f) payoutToastText.gameObject.SetActive(false);
            }
        }

        private void SyncRegionEnvironmentSprites(GameContext ctx, TrainState train)
        {
            if (train.route == null || train.route.stops.Count == 0) return;
            StationDef st = ctx.Network.GetStation(train.route.stops[Mathf.Clamp(train.stopIndex, 0, train.route.stops.Count - 1)]);
            RegionDef reg = st != null ? st.Region : null;
            if (reg == null || reg.Id == lastRegionSpriteId) return;
            lastRegionSpriteId = reg.Id;
            ApplyRegionSprites(reg);
        }

        public void ApplyRegionSprites(RegionDef reg)
        {
            if (reg == null) return;
            if (parallaxView != null) parallaxView.SetOverride(reg.ParallaxBackground);
            ApplySpriteToTiles(mountainTiles, reg.MountainSprite);
            ApplySpriteToTiles(cloudTiles, reg.CloudSprite);
            ApplySpriteToTiles(treeTiles, reg.TreeSprite);
            if (grassStripImage != null && reg.GroundSprite != null)
                grassStripImage.sprite = reg.GroundSprite;
        }

        public ParallaxBackgroundView ParallaxView => parallaxView;
        public void SetParallaxView(ParallaxBackgroundView view) => parallaxView = view;

        private bool? legacySceneryVisible;

        /// <summary>Shows or hides the simple mountain / cloud / tree tile layers (hidden under a layered background).</summary>
        private void SetLegacySceneryVisible(bool visible)
        {
            if (legacySceneryVisible == visible) return;
            legacySceneryVisible = visible;
            SetParentActive(mountainTiles, visible);
            SetParentActive(cloudTiles, visible);
            SetParentActive(treeTiles, visible);
        }

        private void SetParentActive(List<RectTransform> tiles, bool active)
        {
            if (tiles == null || tiles.Count == 0 || tiles[0] == null) return;
            Transform parent = tiles[0].parent;
            if (parent != null && parent != transform) parent.gameObject.SetActive(active);
            else foreach (RectTransform t in tiles) if (t != null) t.gameObject.SetActive(active);
        }

        private static void ApplySpriteToTiles(List<RectTransform> tiles, Sprite sprite)
        {
            if (sprite == null || tiles == null) return;
            for (int i = 0; i < tiles.Count; i++)
            {
                if (tiles[i] == null) continue;
                var img = tiles[i].GetComponent<UnityEngine.UI.Image>();
                if (img != null) img.sprite = sprite;
            }
        }

        private void UpdateStationPosition(GameContext ctx, TrainState train)
        {
            if (stationView == null || stationView.RootRect == null || train.route == null || train.route.stops.Count == 0)
                return;

            RectTransform sRt = stationView.RootRect;
            if (train.docked)
            {
                string stationId = train.route.stops[Mathf.Clamp(train.stopIndex, 0, train.route.stops.Count - 1)];
                ApplyStationVisual(ctx, stationId);
                sRt.anchoredPosition = new Vector2(dockedStationX, stationBaseY);
                sRt.gameObject.SetActive(true);
                return;
            }

            float p = ctx.Fleet.GetNormalizedProgress(train);
            if (p < 0.14f)
            {
                string fromId = train.route.stops[Mathf.Clamp(train.stopIndex, 0, train.route.stops.Count - 1)];
                ApplyStationVisual(ctx, fromId);
                float x = Mathf.Lerp(dockedStationX, departedExitStationX, p / 0.14f);
                sRt.anchoredPosition = new Vector2(x, stationBaseY);
                sRt.gameObject.SetActive(true);
            }
            else if (p > 0.78f)
            {
                string toId = train.route.stops[Mathf.Clamp(train.nextStopIndex, 0, train.route.stops.Count - 1)];
                ApplyStationVisual(ctx, toId);
                float x = Mathf.Lerp(approachingEnterStationX, dockedStationX, (p - 0.78f) / 0.22f);
                sRt.anchoredPosition = new Vector2(x, stationBaseY);
                sRt.gameObject.SetActive(true);
            }
            else
            {
                sRt.gameObject.SetActive(false);
            }
        }

        private void UpdateGroundPickupPosition(GameContext ctx)
        {
            if (groundPickupView == null || ctx.Encounters == null) return;

            ActiveGroundPickup pickup = ctx.Encounters.CurrentPickup;
            if (!pickup.IsActive)
            {
                if (groundPickupView.gameObject.activeSelf)
                    groundPickupView.gameObject.SetActive(false);
                return;
            }

            if (!groundPickupView.gameObject.activeSelf)
                groundPickupView.gameObject.SetActive(true);

            groundPickupView.ApplyPickup(pickup.Resource, pickup.Amount);

            float x = Mathf.Lerp(groundPickupExitX, groundPickupEnterX, pickup.NormalizedScrollX);
            float pulseY = Mathf.Round(Mathf.Sin(Time.unscaledTime * 5f) * 2f);
            groundPickupView.RootRect.anchoredPosition = new Vector2(Mathf.Round(x), groundPickupBaseY + pulseY);
        }

        private void ApplyStationVisual(GameContext ctx, string stationId)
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
            stationView.ApplyStation(st, title);
        }

        private void SyncTrainVisuals(FleetManager fleet, TrainState train)
        {
            LocomotiveDef loco = fleet.GetLocomotive(train);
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

            // Position wagons cleanly behind the locomotive using each asset's VisualSize & CouplerGap
            float cursorRight = -((loco != null ? loco.VisualSize.x + loco.CouplerGap : 142f));
            for (int i = 0; i < wagonViews.Count; i++)
            {
                WagonVisualView view = wagonViews[i];
                WagonDef def = i < defs.Count ? defs[i] : null;
                if (view == null) continue;

                view.ApplyDefinition(def);
                RectTransform rt = view.RootRect;
                rt.anchorMin = new Vector2(1f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(1f, 0f);
                rt.anchoredPosition = new Vector2(cursorRight, 0f);

                float w = def != null ? def.VisualSize.x : rt.sizeDelta.x;
                float gap = def != null ? def.CouplerGap : 10f;
                cursorRight -= (w + gap);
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
                tiles[i].anchoredPosition = new Vector2(Mathf.Round(x), pos.y);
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
