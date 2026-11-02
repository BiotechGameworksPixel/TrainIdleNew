using System.Collections.Generic;
using System.Text;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Builds the temporary Phase 1 desktop widget UI:
    /// 1) Simulated starry desktop backdrop (Editor preview only; hidden in transparent overlay mode)
    /// 2) Bottom close-up parallax train strip (<see cref="BottomStripWorldView"/>)
    /// 3) Bottom-right 3-zoom-state map device (<see cref="MiniMapWidgetView"/>)
    /// 4) Compact status pill vs Full Bottom Management Drawer (2 UI modes from the design doc)
    /// </summary>
    public sealed class TrainWidgetHud : MonoBehaviour
    {
        private readonly List<string> draftStops = new List<string>();
        private readonly List<GameObject> dynamicWagonRows = new List<GameObject>();
        private RouteMode draftMode = RouteMode.PingPong;

        private bool managementExpanded;
        private string feedbackMessage = "";
        private float feedbackTimer;

        private MiniMapWidgetView miniMap;
        private GameObject managementDrawer;

        // Compact pill
        private UnityEngine.UI.Text compactMoneyText;
        private UnityEngine.UI.Text compactStatusText;
        private UnityEngine.UI.Text compactToggleBtnLabel;

        // Management drawer - Column 1 (Locomotive)
        private UnityEngine.UI.Text locoHeaderText;
        private UnityEngine.UI.Text locoStatsText;
        private UnityEngine.UI.Button upgradeLocoBtn;
        private UnityEngine.UI.Text upgradeLocoBtnLabel;

        // Management drawer - Column 2 (Wagons)
        private UnityEngine.UI.Text wagonHeaderText;
        private RectTransform wagonListContainer;
        private readonly List<(WagonDef def, UnityEngine.UI.Button btn, UnityEngine.UI.Text label)> shopButtons =
            new List<(WagonDef, UnityEngine.UI.Button, UnityEngine.UI.Text)>();

        // Management drawer - Column 3 (Routes & Dev)
        private UnityEngine.UI.Text activeRouteText;
        private UnityEngine.UI.Text draftRouteText;
        private UnityEngine.UI.Text modeBtnLabel;
        private UnityEngine.UI.Text feedbackText;
        private UnityEngine.UI.Text speedBtnLabel;

        private void Start()
        {
            BuildAll();
            RefreshStaticLists();
            SetManagementExpanded(false);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<FleetChanged>(OnFleetChanged);
            EventBus.Subscribe<GameEvents.OfflineProgressApplied>(OnOfflineApplied);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<FleetChanged>(OnFleetChanged);
            EventBus.Unsubscribe<GameEvents.OfflineProgressApplied>(OnOfflineApplied);
        }

        private void OnFleetChanged(FleetChanged _) => RefreshStaticLists();

        private void OnOfflineApplied(GameEvents.OfflineProgressApplied e)
        {
            ShowFeedback($"Welcome back! Simulated {e.SimulatedSeconds:0}s offline{(e.WasCapped ? " (capped)" : "")}.");
        }

        private void BuildAll()
        {
            Transform canvasRoot = transform;

            // Simulated starry desktop preview (Editor / non-overlay preview)
            GameObject skyBackdrop = BuildSimulatedDesktopBackdrop(canvasRoot);
            if (DesktopWidgetWindow.Instance != null)
                DesktopWidgetWindow.Instance.SetSimulatedDesktopBackdrop(skyBackdrop);

            // Bottom close-up train strip
            GameObject stripGo = new GameObject("BottomTrainStrip", typeof(RectTransform));
            BottomStripWorldView stripView = stripGo.AddComponent<BottomStripWorldView>();
            stripView.Build(canvasRoot);

            // Compact top-left status pill (sits right on the top lip of the bottom strip)
            BuildCompactBar(canvasRoot);

            // Full bottom management drawer (toggled on/off)
            BuildManagementDrawer(canvasRoot);

            // Bottom-right framed mini-map device
            GameObject mapGo = new GameObject("MiniMapDevice", typeof(RectTransform));
            miniMap = mapGo.AddComponent<MiniMapWidgetView>();
            miniMap.Build(canvasRoot, () => SetManagementExpanded(!managementExpanded), OnStationPinClicked);
        }

        private static GameObject BuildSimulatedDesktopBackdrop(Transform parent)
        {
            RectTransform backdrop = UiBuilder.CreateRect("SimulatedDesktopBackdrop", parent,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Subtle stars + hint text so the developer sees where the transparent desktop sits
            for (int i = 0; i < 28; i++)
            {
                float nx = ((i * 37) % 97) / 100f + 0.015f;
                float ny = 0.28f + ((i * 53) % 69) / 100f;
                float sz = (i % 5 == 0) ? 5f : 2.5f;
                UiBuilder.CreatePanel($"Star{i}", backdrop, new Color(0.92f, 0.95f, 1f, 0.55f),
                    new Vector2(nx, ny), new Vector2(nx, ny), Vector2.zero, new Vector2(sz, sz), raycastTarget: false);
            }

            UnityEngine.UI.Text hint = UiBuilder.CreateText("DesktopPreviewHint", backdrop,
                "PC DESKTOP AREA (Transparent & click-through in Windows overlay build • Press F11 or [BG] to toggle preview)",
                12, new Color(0.75f, 0.82f, 0.95f, 0.45f), TextAnchor.UpperCenter);
            hint.rectTransform.anchorMin = new Vector2(0f, 1f);
            hint.rectTransform.anchorMax = new Vector2(1f, 1f);
            hint.rectTransform.pivot = new Vector2(0.5f, 1f);
            hint.rectTransform.anchoredPosition = new Vector2(0f, -10f);
            hint.rectTransform.sizeDelta = new Vector2(0f, 24f);

            return backdrop.gameObject;
        }

        private void BuildCompactBar(Transform parent)
        {
            UnityEngine.UI.Image pill = UiBuilder.CreatePanel("CompactHudPill", parent,
                new Color(0.12f, 0.14f, 0.18f, 0.90f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(12f, 236f),
                new Vector2(560f, 34f), new Vector2(0f, 0f));

            compactMoneyText = UiBuilder.CreateText("MoneyText", pill.transform, "$0", 15,
                new Color(0.98f, 0.86f, 0.38f), TextAnchor.MiddleLeft, FontStyle.Bold);
            compactMoneyText.rectTransform.anchorMin = new Vector2(0f, 0f);
            compactMoneyText.rectTransform.anchorMax = new Vector2(0f, 1f);
            compactMoneyText.rectTransform.pivot = new Vector2(0f, 0.5f);
            compactMoneyText.rectTransform.anchoredPosition = new Vector2(12f, 0f);
            compactMoneyText.rectTransform.sizeDelta = new Vector2(180f, 0f);

            compactStatusText = UiBuilder.CreateText("StatusText", pill.transform, "", 12,
                new Color(0.84f, 0.88f, 0.94f), TextAnchor.MiddleLeft);
            compactStatusText.rectTransform.anchorMin = new Vector2(0f, 0f);
            compactStatusText.rectTransform.anchorMax = new Vector2(1f, 1f);
            compactStatusText.rectTransform.offsetMin = new Vector2(195f, 0f);
            compactStatusText.rectTransform.offsetMax = new Vector2(-112f, 0f);

            UnityEngine.UI.Button manageBtn = UiBuilder.CreateButton("ToggleManageBtn", pill.transform,
                "▲ Manage", 12, new Color(0.24f, 0.42f, 0.62f), Color.white,
                () => SetManagementExpanded(!managementExpanded), out compactToggleBtnLabel);
            RectTransform btnRt = manageBtn.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(1f, 0.5f);
            btnRt.anchorMax = new Vector2(1f, 0.5f);
            btnRt.pivot = new Vector2(1f, 0.5f);
            btnRt.anchoredPosition = new Vector2(-6f, 0f);
            btnRt.sizeDelta = new Vector2(98f, 24f);
        }

        private void BuildManagementDrawer(Transform parent)
        {
            UnityEngine.UI.Image drawerBg = UiBuilder.CreatePanel("FullManagementDrawer", parent,
                new Color(0.11f, 0.13f, 0.17f, 0.95f),
                new Vector2(0f, 0f), new Vector2(0.77f, 0f), new Vector2(0f, 230f),
                new Vector2(-8f, 235f), new Vector2(0f, 0f));
            managementDrawer = drawerBg.gameObject;

            // Move compact pill right above the drawer when open, or keep layout tidy inside 3 columns:
            // Column 1: Locomotive & Stats (0.00 .. 0.30)
            RectTransform col1 = CreateDrawerCard("LocomotiveCard", drawerBg.transform, 0.008f, 0.295f);
            locoHeaderText = UiBuilder.CreateText("Header", col1, "TRAIN 1 — LOCOMOTIVE", 13,
                new Color(0.98f, 0.84f, 0.40f), TextAnchor.UpperLeft, FontStyle.Bold);
            locoHeaderText.rectTransform.offsetMin = new Vector2(10f, 10f);
            locoHeaderText.rectTransform.offsetMax = new Vector2(-10f, -8f);

            locoStatsText = UiBuilder.CreateText("Stats", col1, "", 12,
                new Color(0.86f, 0.90f, 0.95f), TextAnchor.UpperLeft);
            locoStatsText.rectTransform.offsetMin = new Vector2(10f, 44f);
            locoStatsText.rectTransform.offsetMax = new Vector2(-10f, -30f);

            upgradeLocoBtn = UiBuilder.CreateButton("UpgradeLocoBtn", col1, "Upgrade Locomotive", 12,
                new Color(0.22f, 0.50f, 0.30f), Color.white, OnClickUpgradeLocomotive, out upgradeLocoBtnLabel);
            RectTransform upRt = upgradeLocoBtn.GetComponent<RectTransform>();
            upRt.anchorMin = new Vector2(0f, 0f);
            upRt.anchorMax = new Vector2(1f, 0f);
            upRt.pivot = new Vector2(0.5f, 0f);
            upRt.anchoredPosition = new Vector2(0f, 8f);
            upRt.sizeDelta = new Vector2(-20f, 30f);

            // Column 2: Wagons & Shop (0.305 .. 0.655)
            RectTransform col2 = CreateDrawerCard("WagonsCard", drawerBg.transform, 0.303f, 0.655f);
            wagonHeaderText = UiBuilder.CreateText("Header", col2, "WAGONS (0/0 SLOTS)", 13,
                new Color(0.98f, 0.84f, 0.40f), TextAnchor.UpperLeft, FontStyle.Bold);
            wagonHeaderText.rectTransform.offsetMin = new Vector2(10f, 10f);
            wagonHeaderText.rectTransform.offsetMax = new Vector2(-10f, -8f);

            wagonListContainer = UiBuilder.CreateRect("AttachedWagons", col2,
                new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            wagonListContainer.offsetMin = new Vector2(8f, 44f);
            wagonListContainer.offsetMax = new Vector2(-8f, -28f);

            // Shop bar along bottom of Column 2
            RectTransform shopRow = UiBuilder.CreateRect("WagonShopRow", col2,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 8f), new Vector2(-16f, 30f), new Vector2(0.5f, 0f));

            GameContext ctx = GameContext.Current;
            if (ctx != null && ctx.Definitions != null)
            {
                List<WagonDef> allWagons = new List<WagonDef>(ctx.Definitions.All<WagonDef>());
                float count = Mathf.Max(1, allWagons.Count);
                for (int i = 0; i < allWagons.Count; i++)
                {
                    WagonDef def = allWagons[i];
                    UnityEngine.UI.Button buyBtn = UiBuilder.CreateButton($"Buy_{def.Id}", shopRow,
                        $"+ {def.DisplayName} (${def.CraftMoney:0})", 11,
                        new Color(0.24f, 0.38f, 0.56f), Color.white,
                        () => OnClickBuyWagon(def), out UnityEngine.UI.Text buyLbl);

                    RectTransform bRt = buyBtn.GetComponent<RectTransform>();
                    bRt.anchorMin = new Vector2(i / count, 0f);
                    bRt.anchorMax = new Vector2((i + 1) / count, 1f);
                    bRt.offsetMin = new Vector2(2f, 0f);
                    bRt.offsetMax = new Vector2(-2f, 0f);
                    shopButtons.Add((def, buyBtn, buyLbl));
                }
            }

            // Column 3: Route Editor & Dev Controls (0.663 .. 0.992)
            RectTransform col3 = CreateDrawerCard("RouteAndDevCard", drawerBg.transform, 0.663f, 0.992f);
            UnityEngine.UI.Text routeHdr = UiBuilder.CreateText("Header", col3, "ROUTE & TEST CONTROLS", 13,
                new Color(0.98f, 0.84f, 0.40f), TextAnchor.UpperLeft, FontStyle.Bold);
            routeHdr.rectTransform.offsetMin = new Vector2(10f, 10f);
            routeHdr.rectTransform.offsetMax = new Vector2(-10f, -8f);

            activeRouteText = UiBuilder.CreateText("ActiveRoute", col3, "", 11,
                new Color(0.78f, 0.94f, 0.80f), TextAnchor.UpperLeft);
            activeRouteText.rectTransform.offsetMin = new Vector2(10f, 10f);
            activeRouteText.rectTransform.offsetMax = new Vector2(-10f, -28f);

            draftRouteText = UiBuilder.CreateText("DraftRoute", col3, "", 11,
                new Color(0.88f, 0.90f, 0.95f), TextAnchor.UpperLeft);
            draftRouteText.rectTransform.offsetMin = new Vector2(10f, 10f);
            draftRouteText.rectTransform.offsetMax = new Vector2(-10f, -48f);

            // Station quick-add buttons row
            RectTransform stRow = UiBuilder.CreateRect("StationButtons", col3,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -72f), new Vector2(-16f, 26f), new Vector2(0.5f, 1f));
            if (ctx != null)
            {
                List<StationDef> stations = new List<StationDef>(ctx.Network.Stations);
                float n = Mathf.Max(1, stations.Count);
                for (int i = 0; i < stations.Count; i++)
                {
                    StationDef st = stations[i];
                    string shortName = st.DisplayName.Split(' ')[0];
                    UnityEngine.UI.Button stBtn = UiBuilder.CreateButton($"AddStop_{st.Id}", stRow, $"+{shortName}", 10,
                        new Color(0.26f, 0.30f, 0.37f), Color.white, () => AddDraftStop(st), out _);
                    RectTransform sRt = stBtn.GetComponent<RectTransform>();
                    sRt.anchorMin = new Vector2(i / n, 0f);
                    sRt.anchorMax = new Vector2((i + 1) / n, 1f);
                    sRt.offsetMin = new Vector2(2f, 0f);
                    sRt.offsetMax = new Vector2(-2f, 0f);
                }
            }

            // Route action row: Mode | Apply | Clear
            RectTransform actRow = UiBuilder.CreateRect("RouteActions", col3,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -102f), new Vector2(-16f, 26f), new Vector2(0.5f, 1f));

            PlaceRowButton(UiBuilder.CreateButton("ModeBtn", actRow, "Mode: Ping-Pong", 10,
                new Color(0.32f, 0.34f, 0.44f), Color.white, ToggleDraftMode, out modeBtnLabel), 0f, 0.44f);
            PlaceRowButton(UiBuilder.CreateButton("ApplyRouteBtn", actRow, "Apply Route", 10,
                new Color(0.22f, 0.50f, 0.30f), Color.white, ApplyDraftRoute, out _), 0.45f, 0.78f);
            PlaceRowButton(UiBuilder.CreateButton("ClearRouteBtn", actRow, "Clear", 10,
                new Color(0.48f, 0.25f, 0.25f), Color.white, ClearDraftRoute, out _), 0.79f, 1f);

            feedbackText = UiBuilder.CreateText("Feedback", col3, "Tip: Click station pins on the map or +Station buttons.", 10,
                new Color(0.95f, 0.78f, 0.42f), TextAnchor.MiddleLeft);
            feedbackText.rectTransform.anchorMin = new Vector2(0f, 0f);
            feedbackText.rectTransform.anchorMax = new Vector2(1f, 0f);
            feedbackText.rectTransform.pivot = new Vector2(0.5f, 0f);
            feedbackText.rectTransform.anchoredPosition = new Vector2(0f, 38f);
            feedbackText.rectTransform.sizeDelta = new Vector2(-20f, 22f);

            // Dev / playtest bar along bottom of Column 3
            RectTransform devRow = UiBuilder.CreateRect("DevRow", col3,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 8f), new Vector2(-16f, 26f), new Vector2(0.5f, 0f));

            PlaceRowButton(UiBuilder.CreateButton("SpeedBtn", devRow, "Speed: 1x", 10,
                new Color(0.28f, 0.32f, 0.40f), Color.white, CycleTimeScale, out speedBtnLabel), 0f, 0.27f);
            PlaceRowButton(UiBuilder.CreateButton("OfflineBtn", devRow, "+1h Offline", 10,
                new Color(0.28f, 0.32f, 0.40f), Color.white, SimulateOneHourOffline, out _), 0.28f, 0.55f);
            PlaceRowButton(UiBuilder.CreateButton("BgBtn", devRow, "Sky / Alpha", 10,
                new Color(0.28f, 0.32f, 0.40f), Color.white, () => DesktopWidgetWindow.Instance?.ToggleOverlayMode(), out _), 0.56f, 0.81f);
            PlaceRowButton(UiBuilder.CreateButton("SaveBtn", devRow, "Save", 10,
                new Color(0.28f, 0.32f, 0.40f), Color.white, () =>
                {
                    GameContext.Current?.Saves.Save();
                    ShowFeedback("Game saved.");
                }, out _), 0.82f, 1f);
        }

        private static RectTransform CreateDrawerCard(string name, Transform parent, float xMin, float xMax)
        {
            UnityEngine.UI.Image card = UiBuilder.CreatePanel(name, parent, new Color(0.16f, 0.19f, 0.24f, 0.96f),
                new Vector2(xMin, 0f), new Vector2(xMax, 1f), Vector2.zero, Vector2.zero);
            card.rectTransform.offsetMin = new Vector2(0f, 8f);
            card.rectTransform.offsetMax = new Vector2(0f, -8f);
            return card.rectTransform;
        }

        private static void PlaceRowButton(UnityEngine.UI.Button btn, float x0, float x1)
        {
            RectTransform rt = btn.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(x0, 0f);
            rt.anchorMax = new Vector2(x1, 1f);
            rt.offsetMin = new Vector2(1f, 0f);
            rt.offsetMax = new Vector2(-1f, 0f);
        }

        private void SetManagementExpanded(bool expanded)
        {
            managementExpanded = expanded;
            if (managementDrawer != null) managementDrawer.SetActive(expanded);
            if (miniMap != null) miniMap.SetManagementLabel(expanded);
            if (DesktopWidgetWindow.Instance != null) DesktopWidgetWindow.Instance.SetManagementExpanded(expanded);

            if (compactToggleBtnLabel != null)
            {
                compactToggleBtnLabel.text = expanded ? "▼ Compact" : "▲ Manage";
                RectTransform pillRt = compactToggleBtnLabel.transform.parent.parent.GetComponent<RectTransform>();
                pillRt.anchoredPosition = new Vector2(12f, expanded ? 470f : 236f);
            }
        }

        // ---- User Actions ----

        private void OnClickUpgradeLocomotive()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet.Trains.Count == 0) return;
            if (!ctx.Fleet.TryUpgradeLocomotive(ctx.Fleet.Trains[0].id, out string reason))
                ShowFeedback(reason);
            else
                ShowFeedback("Locomotive upgraded!");
        }

        private void OnClickBuyWagon(WagonDef def)
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet.Trains.Count == 0) return;
            if (!ctx.Fleet.TryBuyWagon(ctx.Fleet.Trains[0].id, def, out string reason))
                ShowFeedback(reason);
            else
                ShowFeedback($"Attached {def.DisplayName}.");
        }

        private void OnStationPinClicked(StationDef station)
        {
            if (!managementExpanded) SetManagementExpanded(true);
            AddDraftStop(station);
        }

        private void AddDraftStop(StationDef station)
        {
            if (station == null) return;
            if (draftStops.Count > 0 && draftStops[draftStops.Count - 1] == station.Id)
            {
                ShowFeedback($"{station.DisplayName} is already the last stop.");
                return;
            }
            draftStops.Add(station.Id);
            UpdateDraftRouteLabels();
        }

        private void ToggleDraftMode()
        {
            draftMode = draftMode == RouteMode.PingPong ? RouteMode.Loop : RouteMode.PingPong;
            UpdateDraftRouteLabels();
        }

        private void ClearDraftRoute()
        {
            draftStops.Clear();
            UpdateDraftRouteLabels();
        }

        private void ApplyDraftRoute()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet.Trains.Count == 0) return;

            RouteData candidate = new RouteData { mode = draftMode, stops = new List<string>(draftStops) };
            if (!ctx.Fleet.TrySetRoute(ctx.Fleet.Trains[0].id, candidate, out string reason))
            {
                ShowFeedback(reason);
                return;
            }

            draftStops.Clear();
            UpdateDraftRouteLabels();
            ShowFeedback("New route assigned!");
        }

        private void CycleTimeScale()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null) return;
            double cur = ctx.Ticks.TimeScale;
            double next = cur < 2d ? 5d : (cur < 10d ? 20d : 1d);
            ctx.Ticks.TimeScale = next;
            if (speedBtnLabel != null) speedBtnLabel.text = $"Speed: {next:0}x";
        }

        private void SimulateOneHourOffline()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null) return;
            BigNumber before = ctx.Wallet.Money;
            ctx.Ticks.FastForward(3600d);
            BigNumber gained = ctx.Wallet.Money - before;
            ShowFeedback($"+1h simulated: earned +${gained}!");
        }

        private void ShowFeedback(string msg)
        {
            feedbackMessage = msg ?? "";
            feedbackTimer = 4f;
            if (feedbackText != null) feedbackText.text = feedbackMessage;
        }

        // ---- UI Refresh ----

        private void RefreshStaticLists()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet.Trains.Count == 0 || wagonListContainer == null) return;

            TrainState train = ctx.Fleet.Trains[0];
            List<WagonDef> defs = ctx.Fleet.GetWagonDefs(train);

            foreach (GameObject go in dynamicWagonRows) Destroy(go);
            dynamicWagonRows.Clear();

            for (int i = 0; i < train.wagons.Count; i++)
            {
                int index = i;
                WagonState ws = train.wagons[i];
                WagonDef def = defs[i];
                string title = def != null ? def.DisplayName : ws.defId;
                int maxLv = ctx.Fleet.GetWagonMaxLevel(def);
                BigNumber upCost = ctx.Fleet.GetWagonUpgradeCost(train, index);
                BigNumber refund = ctx.Fleet.GetWagonSellRefund(def);

                UnityEngine.UI.Image row = UiBuilder.CreatePanel($"WagonRow{i}", wagonListContainer,
                    new Color(0.21f, 0.25f, 0.31f),
                    new Vector2(0f, 1f), new Vector2(1f, 1f),
                    new Vector2(0f, -i * 34f), new Vector2(0f, 30f), new Vector2(0.5f, 1f));

                UnityEngine.UI.Text lbl = UiBuilder.CreateText("Label", row.transform,
                    $"{i + 1}. {title}  Lv.{ws.level}/{maxLv}", 11, Color.white, TextAnchor.MiddleLeft);
                lbl.rectTransform.offsetMin = new Vector2(8f, 0f);
                lbl.rectTransform.offsetMax = new Vector2(-162f, 0f);

                string upLabel = ws.level >= maxLv ? "MAX" : $"Up ${upCost}";
                UnityEngine.UI.Button upBtn = UiBuilder.CreateButton("UpBtn", row.transform, upLabel, 10,
                    new Color(0.22f, 0.48f, 0.30f), Color.white, () =>
                    {
                        if (!ctx.Fleet.TryUpgradeWagon(train.id, index, out string r)) ShowFeedback(r);
                    }, out _);
                upBtn.interactable = ws.level < maxLv;
                RectTransform uRt = upBtn.GetComponent<RectTransform>();
                uRt.anchorMin = new Vector2(1f, 0.5f);
                uRt.anchorMax = new Vector2(1f, 0.5f);
                uRt.pivot = new Vector2(1f, 0.5f);
                uRt.anchoredPosition = new Vector2(-76f, 0f);
                uRt.sizeDelta = new Vector2(78f, 24f);

                UnityEngine.UI.Button sellBtn = UiBuilder.CreateButton("SellBtn", row.transform, $"Sell +${refund}", 10,
                    new Color(0.50f, 0.25f, 0.24f), Color.white, () =>
                    {
                        if (!ctx.Fleet.TrySellWagon(train.id, index, out string r)) ShowFeedback(r);
                    }, out _);
                RectTransform sRt = sellBtn.GetComponent<RectTransform>();
                sRt.anchorMin = new Vector2(1f, 0.5f);
                sRt.anchorMax = new Vector2(1f, 0.5f);
                sRt.pivot = new Vector2(1f, 0.5f);
                sRt.anchoredPosition = new Vector2(-4f, 0f);
                sRt.sizeDelta = new Vector2(68f, 24f);

                dynamicWagonRows.Add(row.gameObject);
            }

            UpdateDraftRouteLabels();
        }

        private void UpdateDraftRouteLabels()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || activeRouteText == null) return;

            if (ctx.Fleet.Trains.Count > 0)
            {
                RouteData r = ctx.Fleet.Trains[0].route;
                activeRouteText.text = "Active: " + FormatRoute(ctx.Network, r.stops, r.mode);
            }

            if (draftStops.Count == 0)
                draftRouteText.text = "Draft: (click map pins or +Station to build)";
            else
                draftRouteText.text = "Draft: " + FormatRoute(ctx.Network, draftStops, draftMode);

            if (modeBtnLabel != null)
                modeBtnLabel.text = draftMode == RouteMode.PingPong ? "Mode: Ping-Pong ↔" : "Mode: Loop ↻";
        }

        private static string FormatRoute(RailNetwork net, IReadOnlyList<string> stops, RouteMode mode)
        {
            if (stops == null || stops.Count == 0) return "None";
            StringBuilder sb = new StringBuilder();
            string sep = mode == RouteMode.Loop ? " → " : " ↔ ";
            for (int i = 0; i < stops.Count; i++)
            {
                if (i > 0) sb.Append(sep);
                sb.Append(net.Name(stops[i]).Split(' ')[0]);
            }
            if (mode == RouteMode.Loop && stops.Count >= 3) sb.Append(" ↻");
            return sb.ToString();
        }

        private void Update()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet.Trains.Count == 0) return;

            TrainState train = ctx.Fleet.Trains[0];
            TrainStats stats = ctx.Fleet.GetStats(train);
            BigNumber perMin = ctx.Fleet.EstimateIncomePerMinute(train);

            if (compactMoneyText != null)
                compactMoneyText.text = $"${ctx.Wallet.Money}  (+${perMin}/m)";

            if (compactStatusText != null)
            {
                if (train.docked && train.route.stops.Count > 0)
                {
                    string st = ctx.Network.Name(train.route.stops[Mathf.Clamp(train.stopIndex, 0, train.route.stops.Count - 1)]);
                    compactStatusText.text = $"Docked: {st} ({train.dockRemaining:0.0}s)";
                }
                else if (train.route.stops.Count >= 2)
                {
                    string a = ctx.Network.Name(train.route.stops[train.stopIndex]).Split(' ')[0];
                    string b = ctx.Network.Name(train.route.stops[train.nextStopIndex]).Split(' ')[0];
                    compactStatusText.text = $"{a} → {b}  •  {ctx.Fleet.GetCurrentSpeed(train):F1} u/s";
                }
            }

            if (!managementExpanded) return;

            LocomotiveDef loco = ctx.Fleet.GetLocomotive(train);
            int maxLv = ctx.Fleet.GetLocomotiveMaxLevel(train);
            BigNumber locoCost = ctx.Fleet.GetLocomotiveUpgradeCost(train);

            if (locoHeaderText != null)
                locoHeaderText.text = $"{train.name.ToUpperInvariant()} — {(loco != null ? loco.DisplayName : "Locomotive")} Lv.{train.locomotiveLevel}/{maxLv}";

            if (locoStatsText != null)
            {
                locoStatsText.text =
                    $"Max Speed: {stats.MaxSpeed:F1} u/s   Accel: {stats.Acceleration:F1}\n" +
                    $"Passengers: {stats.PassengerCapacity:0}  (Comfort x{stats.Comfort:0.00})\n" +
                    $"Cargo Cap: {stats.CargoCapacity:0}   Passive: +${stats.PassiveIncomePerSecond:0.00}/s\n" +
                    $"Trips: {train.tripsCompleted}   Last Trip: +${train.lastTripIncome}\n" +
                    $"Distance: {train.odometer:0} u   Earned: ${train.lifetimeEarnings}";
            }

            if (upgradeLocoBtn != null && upgradeLocoBtnLabel != null)
            {
                bool atCap = train.locomotiveLevel >= maxLv;
                upgradeLocoBtnLabel.text = atCap
                    ? $"MAX LEVEL (Set Cap Lv.{maxLv})"
                    : $"Upgrade Locomotive (${locoCost})";
                upgradeLocoBtn.interactable = !atCap && ctx.Wallet.CanAfford(locoCost);
            }

            if (wagonHeaderText != null)
                wagonHeaderText.text = $"WAGONS ({train.wagons.Count} / {stats.WagonSlots} SLOTS)";

            bool hasFreeSlot = train.wagons.Count < stats.WagonSlots;
            for (int i = 0; i < shopButtons.Count; i++)
            {
                var entry = shopButtons[i];
                entry.btn.interactable = hasFreeSlot && ctx.Wallet.CanAfford(new BigNumber(entry.def.CraftMoney));
            }

            if (feedbackTimer > 0f)
            {
                feedbackTimer -= Time.unscaledDeltaTime;
                if (feedbackTimer <= 0f && feedbackText != null)
                    feedbackText.text = "Tip: Click station pins on the map or +Station buttons.";
            }
        }
    }
}
