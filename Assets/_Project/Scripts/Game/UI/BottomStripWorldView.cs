using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Temporary close-up side-view bottom strip (parallax mountains, pine trees, clouds, grass,
    /// scrolling sleepers, station building, and dynamic locomotive + wagons + wear/breakdown visuals).
    /// Anchored to the bottom-left 77% of the screen, matching the desktop widget mockup.
    /// </summary>
    public sealed class BottomStripWorldView : MonoBehaviour
    {
        private const float StripWidthEstimate = 1520f;
        private const float MountainTileStep = 240f;
        private const float TreeTileStep = 76f;
        private const float SleeperTileStep = 34f;
        private const float CloudTileStep = 340f;

        private readonly List<RectTransform> mountainTiles = new List<RectTransform>();
        private readonly List<RectTransform> treeTiles = new List<RectTransform>();
        private readonly List<RectTransform> sleeperTiles = new List<RectTransform>();
        private readonly List<RectTransform> cloudTiles = new List<RectTransform>();
        private readonly List<RectTransform> steamPuffs = new List<RectTransform>();
        private readonly List<GameObject> wagonVisuals = new List<GameObject>();

        private RectTransform trainRoot;
        private RectTransform stationRoot;
        private UnityEngine.UI.Text stationSignText;
        private UnityEngine.UI.Text payoutToastText;
        private GameObject breakdownBanner;
        private float toastTimer;

        private float scrollDistance;
        private float bobPhase;
        private int lastWagonSignature = -1;

        public void Build(Transform parent)
        {
            RectTransform root = GetComponent<RectTransform>();
            root.SetParent(parent, false);
            root.anchorMin = new Vector2(0f, 0f);
            root.anchorMax = new Vector2(0.77f, 0f);
            root.pivot = new Vector2(0f, 0f);
            root.anchoredPosition = Vector2.zero;
            root.sizeDelta = new Vector2(0f, 230f);

            root.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();

            // Far mountains
            RectTransform mountainLayer = UiBuilder.CreateRect("MountainLayer", root,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 52f), new Vector2(0f, 150f), new Vector2(0f, 0f));
            for (int i = 0; i < 9; i++)
            {
                Color c = i % 2 == 0 ? new Color(0.58f, 0.39f, 0.25f, 0.95f) : new Color(0.45f, 0.31f, 0.22f, 0.95f);
                float h = 85f + (i * 23 % 55);
                UnityEngine.UI.Image peak = UiBuilder.CreatePanel($"Mountain{i}", mountainLayer, c,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(i * MountainTileStep, -30f),
                    new Vector2(150f, h), new Vector2(0.5f, 0.5f), raycastTarget: false);
                peak.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

                UiBuilder.CreatePanel("SnowCap", peak.transform, new Color(0.92f, 0.95f, 0.98f, 0.85f),
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -16f),
                    new Vector2(34f, 34f), raycastTarget: false);

                mountainTiles.Add(peak.rectTransform);
            }

            // Drifting clouds
            RectTransform cloudLayer = UiBuilder.CreateRect("CloudLayer", root,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 132f), new Vector2(0f, 80f), new Vector2(0f, 0f));
            for (int i = 0; i < 6; i++)
            {
                RectTransform cloud = UiBuilder.CreatePanel($"Cloud{i}", cloudLayer, new Color(0.93f, 0.90f, 0.87f, 0.92f),
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(i * CloudTileStep + 80f, (i % 2) * 18f),
                    new Vector2(126f, 28f), new Vector2(0f, 0f), raycastTarget: false).rectTransform;
                UiBuilder.CreatePanel("Puff", cloud, new Color(0.96f, 0.94f, 0.91f, 0.95f),
                    new Vector2(0.3f, 0.5f), new Vector2(0.3f, 0.5f), new Vector2(12f, 12f),
                    new Vector2(64f, 26f), raycastTarget: false);
                cloudTiles.Add(cloud);
            }

            // Pine forest layer
            RectTransform treeLayer = UiBuilder.CreateRect("TreeLayer", root,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 52f), new Vector2(0f, 90f), new Vector2(0f, 0f));
            for (int i = 0; i < 24; i++)
            {
                RectTransform tree = UiBuilder.CreateRect($"Pine{i}", treeLayer,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(i * TreeTileStep, 0f),
                    new Vector2(40f, 74f), new Vector2(0.5f, 0f));
                Color foliage = i % 3 == 0 ? new Color(0.18f, 0.36f, 0.16f) : new Color(0.24f, 0.44f, 0.18f);
                UiBuilder.CreatePanel("Trunk", tree, new Color(0.32f, 0.21f, 0.14f),
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(8f, 16f), raycastTarget: false);
                float h = 44f + (i * 13 % 22);
                UiBuilder.CreatePanel("CrownBottom", tree, foliage,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f + h * 0.28f), new Vector2(34f, h * 0.55f), raycastTarget: false);
                UiBuilder.CreatePanel("CrownTop", tree, foliage * 1.1f,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f + h * 0.65f), new Vector2(22f, h * 0.45f), raycastTarget: false);
                treeTiles.Add(tree);
            }

            BuildStationDepot(root);

            // Ground grass + dark bottom bezel + ballast + sleepers + steel rail
            UiBuilder.CreatePanel("BottomBar", root, new Color(0.14f, 0.15f, 0.18f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 14f), new Vector2(0f, 0f));
            UiBuilder.CreatePanel("GrassStrip", root, new Color(0.42f, 0.56f, 0.25f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 14f), new Vector2(0f, 34f), new Vector2(0f, 0f));
            UiBuilder.CreatePanel("Ballast", root, new Color(0.28f, 0.28f, 0.31f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 48f), new Vector2(0f, 10f), new Vector2(0f, 0f));

            RectTransform sleeperLayer = UiBuilder.CreateRect("SleeperLayer", root,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 50f), new Vector2(0f, 8f), new Vector2(0f, 0f));
            for (int i = 0; i < 50; i++)
            {
                RectTransform tie = UiBuilder.CreatePanel($"Tie{i}", sleeperLayer, new Color(0.38f, 0.26f, 0.16f),
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(i * SleeperTileStep, 0f),
                    new Vector2(14f, 6f), new Vector2(0f, 0f), raycastTarget: false).rectTransform;
                sleeperTiles.Add(tie);
            }

            UiBuilder.CreatePanel("SteelRail", root, new Color(0.72f, 0.75f, 0.80f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 56f), new Vector2(0f, 3f), new Vector2(0f, 0f), raycastTarget: false);

            BuildTrainVisual(root);

            // Breakdown warning tag above locomotive
            UnityEngine.UI.Image bdBg = UiBuilder.CreatePanel("BreakdownBanner", root,
                new Color(0.68f, 0.16f, 0.14f, 0.94f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(580f, 158f),
                new Vector2(210f, 26f), new Vector2(0.5f, 0.5f), raycastTarget: false);
            UiBuilder.CreateText("Label", bdBg.transform, "BROKEN DOWN — Repair Needed!", 11,
                Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            breakdownBanner = bdBg.gameObject;
            breakdownBanner.SetActive(false);

            // Floating arrival / milestone toast
            payoutToastText = UiBuilder.CreateText("PayoutToast", root, "", 17, new Color(0.45f, 1f, 0.55f),
                TextAnchor.MiddleCenter, FontStyle.Bold);
            payoutToastText.rectTransform.anchorMin = new Vector2(0f, 0f);
            payoutToastText.rectTransform.anchorMax = new Vector2(0f, 0f);
            payoutToastText.rectTransform.sizeDelta = new Vector2(300f, 32f);
            payoutToastText.rectTransform.anchoredPosition = new Vector2(560f, 148f);
            payoutToastText.gameObject.SetActive(false);
        }

        private void BuildStationDepot(RectTransform root)
        {
            stationRoot = UiBuilder.CreateRect("StationDepot", root,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(1020f, 56f),
                new Vector2(250f, 110f), new Vector2(0.5f, 0f));

            UiBuilder.CreatePanel("DepotWalls", stationRoot, new Color(0.40f, 0.30f, 0.25f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(224f, 66f), new Vector2(0.5f, 0f), raycastTarget: false);
            UiBuilder.CreatePanel("DepotRoofLower", stationRoot, new Color(0.22f, 0.58f, 0.34f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 64f), new Vector2(246f, 26f), new Vector2(0.5f, 0f), raycastTarget: false);
            UiBuilder.CreatePanel("DepotRoofCrown", stationRoot, new Color(0.27f, 0.67f, 0.40f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 88f), new Vector2(140f, 16f), new Vector2(0.5f, 0f), raycastTarget: false);
            UiBuilder.CreatePanel("Door", stationRoot, new Color(0.48f, 0.29f, 0.14f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(36f, 44f), new Vector2(0.5f, 0f), raycastTarget: false);
            UiBuilder.CreatePanel("WinLeft", stationRoot, new Color(0.95f, 0.82f, 0.44f, 0.85f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-64f, 18f), new Vector2(44f, 28f), new Vector2(0.5f, 0f), raycastTarget: false);
            UiBuilder.CreatePanel("WinRight", stationRoot, new Color(0.95f, 0.82f, 0.44f, 0.85f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(64f, 18f), new Vector2(44f, 28f), new Vector2(0.5f, 0f), raycastTarget: false);

            UnityEngine.UI.Image signBg = UiBuilder.CreatePanel("StationSign", stationRoot, new Color(0.14f, 0.17f, 0.21f, 0.92f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 54f), new Vector2(196f, 22f), new Vector2(0.5f, 0f), raycastTarget: false);
            stationSignText = UiBuilder.CreateText("SignLabel", signBg.transform, "OAKRIDGE DEPOT", 11,
                new Color(0.96f, 0.93f, 0.82f), TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        private void BuildTrainVisual(RectTransform root)
        {
            trainRoot = UiBuilder.CreateRect("TrainVisual", root,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(540f, 59f),
                new Vector2(160f, 82f), new Vector2(1f, 0f));

            RectTransform loco = UiBuilder.CreateRect("Locomotive", trainRoot,
                new Vector2(1f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(132f, 76f), new Vector2(1f, 0f));

            Color redBody = new Color(0.75f, 0.19f, 0.16f);
            Color darkTrim = new Color(0.22f, 0.24f, 0.28f);

            UiBuilder.CreatePanel("Chassis", loco, darkTrim,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(4f, 10f), new Vector2(120f, 12f), new Vector2(0f, 0f), raycastTarget: false);
            UiBuilder.CreatePanel("Cab", loco, redBody,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(6f, 22f), new Vector2(46f, 44f), new Vector2(0f, 0f), raycastTarget: false);
            UiBuilder.CreatePanel("CabRoof", loco, darkTrim,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(2f, 66f), new Vector2(54f, 7f), new Vector2(0f, 0f), raycastTarget: false);
            UiBuilder.CreatePanel("CabWindow", loco, new Color(0.74f, 0.88f, 0.96f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 38f), new Vector2(24f, 18f), new Vector2(0f, 0f), raycastTarget: false);
            UiBuilder.CreatePanel("Boiler", loco, redBody * 0.92f,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(52f, 22f), new Vector2(64f, 32f), new Vector2(0f, 0f), raycastTarget: false);
            UiBuilder.CreatePanel("Smokestack", loco, darkTrim,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(94f, 54f), new Vector2(14f, 20f), new Vector2(0f, 0f), raycastTarget: false);
            UiBuilder.CreatePanel("Cowcatcher", loco, new Color(0.85f, 0.25f, 0.20f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(116f, 10f), new Vector2(14f, 16f), new Vector2(0f, 0f), raycastTarget: false);

            for (int w = 0; w < 4; w++)
            {
                UiBuilder.CreatePanel($"Wheel{w}", loco, new Color(0.62f, 0.16f, 0.14f),
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(14f + w * 26f, 0f),
                    new Vector2(20f, 20f), new Vector2(0f, 0f), raycastTarget: false);
            }

            for (int p = 0; p < 3; p++)
            {
                RectTransform puff = UiBuilder.CreatePanel($"Steam{p}", loco, new Color(0.95f, 0.95f, 0.97f, 0.6f),
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(96f, 78f + p * 14f),
                    new Vector2(18f + p * 6f, 14f + p * 4f), new Vector2(0.5f, 0.5f), raycastTarget: false).rectTransform;
                steamPuffs.Add(puff);
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<TrainArrived>(OnTrainArrived);
            EventBus.Subscribe<TownLevelChanged>(OnTownLevelChanged);
            EventBus.Subscribe<RegionWelfareChanged>(OnWelfareChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<TrainArrived>(OnTrainArrived);
            EventBus.Unsubscribe<TownLevelChanged>(OnTownLevelChanged);
            EventBus.Unsubscribe<RegionWelfareChanged>(OnWelfareChanged);
        }

        private void OnTrainArrived(TrainArrived e) => ShowToast($"+${e.Income}", new Color(0.45f, 1f, 0.55f));

        private void OnTownLevelChanged(TownLevelChanged e)
        {
            string name = GameContext.Current != null ? GameContext.Current.Network.Name(e.StationId) : e.StationId;
            ShowToast($"Town Up! {name} Lv.{e.NewLevel}", new Color(0.98f, 0.86f, 0.36f));
        }

        private void OnWelfareChanged(RegionWelfareChanged e)
        {
            ShowToast($"Welfare Lv.{e.NewWelfareLevel}! (Rail Lv.{e.NewRailLevel})", new Color(0.48f, 0.88f, 1f));
        }

        private void ShowToast(string text, Color color)
        {
            if (payoutToastText == null) return;
            payoutToastText.text = text;
            payoutToastText.color = color;
            payoutToastText.gameObject.SetActive(true);
            toastTimer = 2.2f;
        }

        private void Update()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet.Trains.Count == 0 || trainRoot == null) return;

            TrainState train = ctx.Fleet.Trains[0];
            SyncWagonVisuals(ctx.Fleet, train);

            if (breakdownBanner != null && breakdownBanner.activeSelf != train.brokenDown)
                breakdownBanner.SetActive(train.brokenDown);

            float dt = Time.unscaledDeltaTime;
            float simSpeed = (float)(ctx.Fleet.GetCurrentSpeed(train) * System.Math.Min(ctx.Ticks.TimeScale, 8d));
            float pixelSpeed = simSpeed * 18f;
            scrollDistance += pixelSpeed * dt;

            WrapLayer(mountainTiles, scrollDistance * 0.12f, MountainTileStep);
            WrapLayer(cloudTiles, (scrollDistance * 0.05f) + Time.unscaledTime * 6f, CloudTileStep);
            WrapLayer(treeTiles, scrollDistance * 0.45f, TreeTileStep);
            WrapLayer(sleeperTiles, scrollDistance, SleeperTileStep);

            float wornThreshold = ctx.Balance != null ? ctx.Balance.wornThreshold : 0.5f;
            Color smokeBase = train.brokenDown
                ? new Color(0.18f, 0.18f, 0.20f)
                : (train.condition < wornThreshold
                    ? new Color(0.55f, 0.53f, 0.50f)
                    : (train.overhaulDistanceRemaining > 1.0
                        ? new Color(1.0f, 0.96f, 0.82f)
                        : new Color(0.95f, 0.96f, 0.98f)));

            if (!train.docked && !train.brokenDown && simSpeed > 0.1f)
            {
                bobPhase += dt * Mathf.Clamp(simSpeed * 2.2f, 4f, 22f);
                float bob = Mathf.Abs(Mathf.Sin(bobPhase)) * 2.2f;
                trainRoot.anchoredPosition = new Vector2(640f, 59f + bob);

                for (int i = 0; i < steamPuffs.Count; i++)
                {
                    float t = Mathf.Repeat(Time.unscaledTime * 1.4f + i * 0.33f, 1f);
                    steamPuffs[i].anchoredPosition = new Vector2(98f - t * 38f, 76f + t * 42f);
                    var img = steamPuffs[i].GetComponent<UnityEngine.UI.Image>();
                    if (img != null) img.color = new Color(smokeBase.r, smokeBase.g, smokeBase.b, (1f - t) * 0.68f);
                }
            }
            else
            {
                trainRoot.anchoredPosition = new Vector2(640f, 59f);
                float rate = train.brokenDown ? 0.9f : 0.45f;
                float alpha = train.brokenDown ? 0.75f : 0.30f;
                for (int i = 0; i < steamPuffs.Count; i++)
                {
                    float t = Mathf.Repeat(Time.unscaledTime * rate + i * 0.33f, 1f);
                    steamPuffs[i].anchoredPosition = new Vector2(101f, 76f + t * 34f);
                    var img = steamPuffs[i].GetComponent<UnityEngine.UI.Image>();
                    if (img != null) img.color = new Color(smokeBase.r, smokeBase.g, smokeBase.b, (1f - t) * alpha);
                }
            }

            UpdateStationPosition(ctx, train);

            if (toastTimer > 0f && payoutToastText != null)
            {
                toastTimer -= dt;
                float rise = (2.2f - toastTimer) * 18f;
                payoutToastText.rectTransform.anchoredPosition = new Vector2(560f, 144f + rise);
                if (toastTimer <= 0f) payoutToastText.gameObject.SetActive(false);
            }
        }

        private void UpdateStationPosition(GameContext ctx, TrainState train)
        {
            if (stationRoot == null || train.route == null || train.route.stops.Count == 0) return;
            FleetManager fleet = ctx.Fleet;

            if (train.docked)
            {
                string stationId = train.route.stops[Mathf.Clamp(train.stopIndex, 0, train.route.stops.Count - 1)];
                stationSignText.text = FormatStationBanner(ctx, stationId);
                stationRoot.anchoredPosition = new Vector2(580f, 56f);
                stationRoot.gameObject.SetActive(true);
                return;
            }

            float p = fleet.GetNormalizedProgress(train);
            if (p < 0.14f)
            {
                string fromId = train.route.stops[Mathf.Clamp(train.stopIndex, 0, train.route.stops.Count - 1)];
                stationSignText.text = FormatStationBanner(ctx, fromId);
                float x = Mathf.Lerp(580f, -220f, p / 0.14f);
                stationRoot.anchoredPosition = new Vector2(x, 56f);
                stationRoot.gameObject.SetActive(true);
            }
            else if (p > 0.78f)
            {
                string toId = train.route.stops[Mathf.Clamp(train.nextStopIndex, 0, train.route.stops.Count - 1)];
                stationSignText.text = FormatStationBanner(ctx, toId);
                float x = Mathf.Lerp(StripWidthEstimate + 180f, 580f, (p - 0.78f) / 0.22f);
                stationRoot.anchoredPosition = new Vector2(x, 56f);
                stationRoot.gameObject.SetActive(true);
            }
            else
            {
                stationRoot.gameObject.SetActive(false);
            }
        }

        private static string FormatStationBanner(GameContext ctx, string stationId)
        {
            StationDef st = ctx.Network.GetStation(stationId);
            if (st == null) return stationId.ToUpperInvariant();
            int lv = ctx.Development.GetStationLevel(st);
            return lv > 0 ? $"{st.DisplayName.ToUpperInvariant()} (LV.{lv})" : st.DisplayName.ToUpperInvariant();
        }

        private void SyncWagonVisuals(FleetManager fleet, TrainState train)
        {
            int sig = train.wagons.Count;
            for (int i = 0; i < train.wagons.Count; i++)
                sig = sig * 31 + (train.wagons[i].defId != null ? train.wagons[i].defId.GetHashCode() : 0);

            if (sig == lastWagonSignature) return;
            lastWagonSignature = sig;

            foreach (GameObject go in wagonVisuals) Destroy(go);
            wagonVisuals.Clear();

            List<WagonDef> defs = fleet.GetWagonDefs(train);
            const float locoWidth = 136f;
            const float wagonStride = 118f;

            for (int i = 0; i < defs.Count; i++)
            {
                WagonDef def = defs[i];
                float rightOffset = -(locoWidth + i * wagonStride);

                RectTransform wagon = UiBuilder.CreateRect($"Wagon{i}", trainRoot,
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(rightOffset, 0f),
                    new Vector2(110f, 64f), new Vector2(1f, 0f));

                UiBuilder.CreatePanel("Coupler", wagon, new Color(0.20f, 0.22f, 0.25f),
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(8f, 12f), new Vector2(10f, 5f), new Vector2(1f, 0f), raycastTarget: false);

                Color bodyColor = new Color(0.28f, 0.44f, 0.58f);
                Color roofColor = new Color(0.55f, 0.58f, 0.63f);
                bool hasWindows = true;

                if (def != null)
                {
                    if (def.Category == WagonCategory.Cargo)
                    {
                        bodyColor = new Color(0.52f, 0.34f, 0.20f);
                        roofColor = new Color(0.35f, 0.24f, 0.16f);
                        hasWindows = false;
                    }
                    else if (def.Kind == WagonKind.Luxury)
                    {
                        bodyColor = new Color(0.46f, 0.23f, 0.34f);
                        roofColor = new Color(0.78f, 0.66f, 0.32f);
                    }
                }

                UiBuilder.CreatePanel("Body", wagon, bodyColor,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(2f, 12f), new Vector2(106f, 42f), new Vector2(0f, 0f), raycastTarget: false);
                UiBuilder.CreatePanel("Roof", wagon, roofColor,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 54f), new Vector2(110f, 8f), new Vector2(0f, 0f), raycastTarget: false);

                if (hasWindows)
                {
                    for (int w = 0; w < 4; w++)
                    {
                        UiBuilder.CreatePanel($"Win{w}", wagon, new Color(0.76f, 0.90f, 0.97f),
                            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(10f + w * 24f, 28f),
                            new Vector2(16f, 16f), new Vector2(0f, 0f), raycastTarget: false);
                    }
                }
                else
                {
                    UiBuilder.CreatePanel("CargoDoor", wagon, bodyColor * 0.78f,
                        new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f),
                        new Vector2(36f, 36f), new Vector2(0.5f, 0f), raycastTarget: false);
                }

                UiBuilder.CreatePanel("WheelL", wagon, new Color(0.22f, 0.24f, 0.27f),
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(14f, 0f), new Vector2(16f, 16f), new Vector2(0f, 0f), raycastTarget: false);
                UiBuilder.CreatePanel("WheelR", wagon, new Color(0.22f, 0.24f, 0.27f),
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(80f, 0f), new Vector2(16f, 16f), new Vector2(0f, 0f), raycastTarget: false);

                wagonVisuals.Add(wagon.gameObject);
            }
        }

        private static void WrapLayer(List<RectTransform> tiles, float scroll, float step)
        {
            if (tiles.Count == 0) return;
            float span = tiles.Count * step;
            for (int i = 0; i < tiles.Count; i++)
            {
                Vector2 pos = tiles[i].anchoredPosition;
                float x = Mathf.Repeat(i * step - scroll, span) - step;
                tiles[i].anchoredPosition = new Vector2(x, pos.y);
            }
        }
    }
}
