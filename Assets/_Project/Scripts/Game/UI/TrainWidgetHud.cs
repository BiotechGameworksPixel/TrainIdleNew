using System.Collections.Generic;
using System.Text;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Builds the temporary Phase 1–2 desktop widget UI:
    /// - Compact status pill (money, net income/m, route, live condition badge &amp; quick repair button)
    /// - Full Bottom Management Drawer (Locomotive + Set Upgrade Wall + Maintenance/Overhaul/Auto-Repair,
    ///   Wagons &amp; Shop, Town/Region Welfare &amp; Route Builder)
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
        private UnityEngine.UI.Text compactConditionText;
        private UnityEngine.UI.Button compactQuickRepairBtn;
        private UnityEngine.UI.Text compactQuickRepairLabel;
        private UnityEngine.UI.Text compactToggleBtnLabel;

        // Management drawer - Column 1 (Locomotive, Condition & Set Wall)
        private UnityEngine.UI.Text locoHeaderText;
        private UnityEngine.UI.Image setWallBannerBg;
        private UnityEngine.UI.Text setWallBannerText;
        private UnityEngine.UI.Text locoStatsText;
        private RectTransform conditionBarFill;
        private UnityEngine.UI.Image conditionBarFillImg;
        private UnityEngine.UI.Text conditionBarText;
        private UnityEngine.UI.Button repairBtn;
        private UnityEngine.UI.Text repairBtnLabel;
        private UnityEngine.UI.Button overhaulBtn;
        private UnityEngine.UI.Text overhaulBtnLabel;
        private UnityEngine.UI.Button autoRepairBtn;
        private UnityEngine.UI.Text autoRepairBtnLabel;
        private UnityEngine.UI.Button upgradeLocoBtn;
        private UnityEngine.UI.Text upgradeLocoBtnLabel;

        // Management drawer - Column 2 (Wagons)
        private UnityEngine.UI.Text wagonHeaderText;
        private RectTransform wagonListContainer;
        private readonly List<(WagonDef def, UnityEngine.UI.Button btn, UnityEngine.UI.Text label)> shopButtons =
            new List<(WagonDef, UnityEngine.UI.Button, UnityEngine.UI.Text)>();

        // Management drawer - Column 3 (Welfare, Routes & Dev)
        private UnityEngine.UI.Text welfareStatusText;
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
            EventBus.Subscribe<TrainBrokenDown>(OnTrainBrokenDown);
            EventBus.Subscribe<GameEvents.OfflineProgressApplied>(OnOfflineApplied);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<FleetChanged>(OnFleetChanged);
            EventBus.Unsubscribe<TrainBrokenDown>(OnTrainBrokenDown);
            EventBus.Unsubscribe<GameEvents.OfflineProgressApplied>(OnOfflineApplied);
        }

        private void OnFleetChanged(FleetChanged _) => RefreshStaticLists();

        private void OnTrainBrokenDown(TrainBrokenDown _)
        {
            ShowFeedback("Train broke down at 0% condition! Repair or enable Auto-Repair.");
        }

        private void OnOfflineApplied(GameEvents.OfflineProgressApplied e)
        {
            ShowFeedback($"Welcome back! Simulated {e.SimulatedSeconds:0}s offline{(e.WasCapped ? " (capped)" : "")}.");
        }

        private void BuildAll()
        {
            Transform canvasRoot = transform;

            GameObject skyBackdrop = BuildSimulatedDesktopBackdrop(canvasRoot);
            if (DesktopWidgetWindow.Instance != null)
                DesktopWidgetWindow.Instance.SetSimulatedDesktopBackdrop(skyBackdrop);

            GameObject stripGo = new GameObject("BottomTrainStrip", typeof(RectTransform));
            BottomStripWorldView stripView = stripGo.AddComponent<BottomStripWorldView>();
            stripView.Build(canvasRoot);

            BuildCompactBar(canvasRoot);
            BuildManagementDrawer(canvasRoot);

            GameObject mapGo = new GameObject("MiniMapDevice", typeof(RectTransform));
            miniMap = mapGo.AddComponent<MiniMapWidgetView>();
            miniMap.Build(canvasRoot, () => SetManagementExpanded(!managementExpanded), OnStationPinClicked);
        }

        private static GameObject BuildSimulatedDesktopBackdrop(Transform parent)
        {
            RectTransform backdrop = UiBuilder.CreateRect("SimulatedDesktopBackdrop", parent,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            for (int i = 0; i < 28; i++)
            {
                float nx = ((i * 37) % 97) / 100f + 0.015f;
                float ny = 0.28f + ((i * 53) % 69) / 100f;
                float sz = (i % 5 == 0) ? 5f : 2.5f;
                UiBuilder.CreatePanel($"Star{i}", backdrop, new Color(0.92f, 0.95f, 1f, 0.55f),
                    new Vector2(nx, ny), new Vector2(nx, ny), Vector2.zero, new Vector2(sz, sz), raycastTarget: false);
            }

            UnityEngine.UI.Text hint = UiBuilder.CreateText("DesktopPreviewHint", backdrop,
                "PC DESKTOP AREA (Transparent & click-through in Windows overlay build • Press F11 or [Sky / Alpha] to toggle preview)",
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
                new Color(0.12f, 0.14f, 0.18f, 0.92f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(12f, 236f),
                new Vector2(720f, 34f), new Vector2(0f, 0f));

            compactMoneyText = UiBuilder.CreateText("MoneyText", pill.transform, "$0", 14,
                new Color(0.98f, 0.86f, 0.38f), TextAnchor.MiddleLeft, FontStyle.Bold);
            compactMoneyText.rectTransform.anchorMin = new Vector2(0f, 0f);
            compactMoneyText.rectTransform.anchorMax = new Vector2(0f, 1f);
            compactMoneyText.rectTransform.pivot = new Vector2(0f, 0.5f);
            compactMoneyText.rectTransform.anchoredPosition = new Vector2(12f, 0f);
            compactMoneyText.rectTransform.sizeDelta = new Vector2(195f, 0f);

            compactStatusText = UiBuilder.CreateText("StatusText", pill.transform, "", 12,
                new Color(0.84f, 0.88f, 0.94f), TextAnchor.MiddleLeft);
            compactStatusText.rectTransform.anchorMin = new Vector2(0f, 0f);
            compactStatusText.rectTransform.anchorMax = new Vector2(1f, 1f);
            compactStatusText.rectTransform.offsetMin = new Vector2(210f, 0f);
            compactStatusText.rectTransform.offsetMax = new Vector2(-280f, 0f);

            compactConditionText = UiBuilder.CreateText("ConditionText", pill.transform, "Cond: 100%", 12,
                new Color(0.55f, 0.94f, 0.62f), TextAnchor.MiddleRight, FontStyle.Bold);
            compactConditionText.rectTransform.anchorMin = new Vector2(1f, 0f);
            compactConditionText.rectTransform.anchorMax = new Vector2(1f, 1f);
            compactConditionText.rectTransform.pivot = new Vector2(1f, 0.5f);
            compactConditionText.rectTransform.anchoredPosition = new Vector2(-196f, 0f);
            compactConditionText.rectTransform.sizeDelta = new Vector2(96f, 0f);

            compactQuickRepairBtn = UiBuilder.CreateButton("QuickRepairBtn", pill.transform,
                "Repair", 11, new Color(0.72f, 0.36f, 0.16f), Color.white,
                OnClickRepairTrain, out compactQuickRepairLabel);
            RectTransform qrRt = compactQuickRepairBtn.GetComponent<RectTransform>();
            qrRt.anchorMin = new Vector2(1f, 0.5f);
            qrRt.anchorMax = new Vector2(1f, 0.5f);
            qrRt.pivot = new Vector2(1f, 0.5f);
            qrRt.anchoredPosition = new Vector2(-106f, 0f);
            qrRt.sizeDelta = new Vector2(84f, 24f);

            UnityEngine.UI.Button manageBtn = UiBuilder.CreateButton("ToggleManageBtn", pill.transform,
                "▲ Manage", 12, new Color(0.24f, 0.42f, 0.62f), Color.white,
                () => SetManagementExpanded(!managementExpanded), out compactToggleBtnLabel);
            RectTransform btnRt = manageBtn.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(1f, 0.5f);
            btnRt.anchorMax = new Vector2(1f, 0.5f);
            btnRt.pivot = new Vector2(1f, 0.5f);
            btnRt.anchoredPosition = new Vector2(-6f, 0f);
            btnRt.sizeDelta = new Vector2(94f, 24f);
        }

        private void BuildManagementDrawer(Transform parent)
        {
            UnityEngine.UI.Image drawerBg = UiBuilder.CreatePanel("FullManagementDrawer", parent,
                new Color(0.11f, 0.13f, 0.17f, 0.96f),
                new Vector2(0f, 0f), new Vector2(0.77f, 0f), new Vector2(0f, 230f),
                new Vector2(-8f, 255f), new Vector2(0f, 0f));
            managementDrawer = drawerBg.gameObject;

            // ---- Column 1: Locomotive, Set Wall & Maintenance (0.008 .. 0.315) ----
            RectTransform col1 = CreateDrawerCard("LocomotiveCard", drawerBg.transform, 0.008f, 0.315f);
            locoHeaderText = UiBuilder.CreateText("Header", col1, "TRAIN 1 — LOCOMOTIVE", 12,
                new Color(0.98f, 0.84f, 0.40f), TextAnchor.UpperLeft, FontStyle.Bold);
            locoHeaderText.rectTransform.offsetMin = new Vector2(10f, 10f);
            locoHeaderText.rectTransform.offsetMax = new Vector2(-10f, -6f);

            setWallBannerBg = UiBuilder.CreatePanel("SetWallBanner", col1,
                new Color(0.20f, 0.24f, 0.30f, 0.95f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -26f),
                new Vector2(-16f, 28f), new Vector2(0.5f, 1f));
            setWallBannerText = UiBuilder.CreateText("Text", setWallBannerBg.transform, "", 10,
                new Color(0.86f, 0.92f, 0.98f), TextAnchor.MiddleLeft);
            setWallBannerText.rectTransform.offsetMin = new Vector2(6f, 1f);
            setWallBannerText.rectTransform.offsetMax = new Vector2(-6f, -1f);

            locoStatsText = UiBuilder.CreateText("Stats", col1, "", 11,
                new Color(0.86f, 0.90f, 0.95f), TextAnchor.UpperLeft);
            locoStatsText.rectTransform.offsetMin = new Vector2(10f, 96f);
            locoStatsText.rectTransform.offsetMax = new Vector2(-10f, -58f);

            // Condition bar
            UnityEngine.UI.Image condBg = UiBuilder.CreatePanel("ConditionBarBg", col1,
                new Color(0.09f, 0.11f, 0.14f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 70f),
                new Vector2(-16f, 18f), new Vector2(0.5f, 0f));
            conditionBarFillImg = UiBuilder.CreatePanel("Fill", condBg.transform,
                new Color(0.28f, 0.68f, 0.38f),
                new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f));
            conditionBarFill = conditionBarFillImg.rectTransform;
            conditionBarText = UiBuilder.CreateText("Label", condBg.transform, "Condition: 100%", 10,
                Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);

            // Maintenance action row: Repair | Check-Up | Auto
            RectTransform maintRow = UiBuilder.CreateRect("MaintRow", col1,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 40f),
                new Vector2(-16f, 26f), new Vector2(0.5f, 0f));

            repairBtn = UiBuilder.CreateButton("RepairBtn", maintRow, "Repair", 10,
                new Color(0.62f, 0.34f, 0.16f), Color.white, OnClickRepairTrain, out repairBtnLabel);
            PlaceRowButton(repairBtn, 0f, 0.32f);

            overhaulBtn = UiBuilder.CreateButton("OverhaulBtn", maintRow, "Check-Up", 10,
                new Color(0.24f, 0.44f, 0.58f), Color.white, OnClickOverhaulTrain, out overhaulBtnLabel);
            PlaceRowButton(overhaulBtn, 0.33f, 0.68f);

            autoRepairBtn = UiBuilder.CreateButton("AutoRepairBtn", maintRow, "Auto: OFF", 10,
                new Color(0.28f, 0.31f, 0.38f), Color.white, OnClickToggleAutoRepair, out autoRepairBtnLabel);
            PlaceRowButton(autoRepairBtn, 0.69f, 1f);

            // Upgrade Locomotive button
            upgradeLocoBtn = UiBuilder.CreateButton("UpgradeLocoBtn", col1, "Upgrade Locomotive", 11,
                new Color(0.22f, 0.50f, 0.30f), Color.white, OnClickUpgradeLocomotive, out upgradeLocoBtnLabel);
            RectTransform upRt = upgradeLocoBtn.GetComponent<RectTransform>();
            upRt.anchorMin = new Vector2(0f, 0f);
            upRt.anchorMax = new Vector2(1f, 0f);
            upRt.pivot = new Vector2(0.5f, 0f);
            upRt.anchoredPosition = new Vector2(0f, 8f);
            upRt.sizeDelta = new Vector2(-16f, 28f);

            // ---- Column 2: Wagons & Shop (0.322 .. 0.662) ----
            RectTransform col2 = CreateDrawerCard("WagonsCard", drawerBg.transform, 0.322f, 0.662f);
            wagonHeaderText = UiBuilder.CreateText("Header", col2, "WAGONS (0/0 SLOTS)", 12,
                new Color(0.98f, 0.84f, 0.40f), TextAnchor.UpperLeft, FontStyle.Bold);
            wagonHeaderText.rectTransform.offsetMin = new Vector2(10f, 10f);
            wagonHeaderText.rectTransform.offsetMax = new Vector2(-10f, -6f);

            wagonListContainer = UiBuilder.CreateRect("AttachedWagons", col2,
                new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            wagonListContainer.offsetMin = new Vector2(8f, 44f);
            wagonListContainer.offsetMax = new Vector2(-8f, -28f);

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
                        $"+ {def.DisplayName} (${def.CraftMoney:0})", 10,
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

            // ---- Column 3: Welfare, Route Editor & Dev Controls (0.669 .. 0.992) ----
            RectTransform col3 = CreateDrawerCard("RouteAndDevCard", drawerBg.transform, 0.669f, 0.992f);
            UnityEngine.UI.Text routeHdr = UiBuilder.CreateText("Header", col3, "WELFARE, ROUTE & TEST", 12,
                new Color(0.98f, 0.84f, 0.40f), TextAnchor.UpperLeft, FontStyle.Bold);
            routeHdr.rectTransform.offsetMin = new Vector2(10f, 10f);
            routeHdr.rectTransform.offsetMax = new Vector2(-10f, -6f);

            welfareStatusText = UiBuilder.CreateText("WelfareStatus", col3, "", 11,
                new Color(0.62f, 0.88f, 1.0f), TextAnchor.UpperLeft, FontStyle.Bold);
            welfareStatusText.rectTransform.offsetMin = new Vector2(10f, 10f);
            welfareStatusText.rectTransform.offsetMax = new Vector2(-10f, -26f);

            activeRouteText = UiBuilder.CreateText("ActiveRoute", col3, "", 11,
                new Color(0.78f, 0.94f, 0.80f), TextAnchor.UpperLeft);
            activeRouteText.rectTransform.offsetMin = new Vector2(10f, 10f);
            activeRouteText.rectTransform.offsetMax = new Vector2(-10f, -45f);

            draftRouteText = UiBuilder.CreateText("DraftRoute", col3, "", 11,
                new Color(0.88f, 0.90f, 0.95f), TextAnchor.UpperLeft);
            draftRouteText.rectTransform.offsetMin = new Vector2(10f, 10f);
            draftRouteText.rectTransform.offsetMax = new Vector2(-10f, -63f);

            RectTransform stRow = UiBuilder.CreateRect("StationButtons", col3,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -84f), new Vector2(-16f, 25f), new Vector2(0.5f, 1f));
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

            RectTransform actRow = UiBuilder.CreateRect("RouteActions", col3,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -113f), new Vector2(-16f, 25f), new Vector2(0.5f, 1f));

            PlaceRowButton(UiBuilder.CreateButton("ModeBtn", actRow, "Mode: Ping-Pong", 10,
                new Color(0.32f, 0.34f, 0.44f), Color.white, ToggleDraftMode, out modeBtnLabel), 0f, 0.44f);
            PlaceRowButton(UiBuilder.CreateButton("ApplyRouteBtn", actRow, "Apply Route", 10,
                new Color(0.22f, 0.50f, 0.30f), Color.white, ApplyDraftRoute, out _), 0.45f, 0.78f);
            PlaceRowButton(UiBuilder.CreateButton("ClearRouteBtn", actRow, "Clear", 10,
                new Color(0.48f, 0.25f, 0.25f), Color.white, ClearDraftRoute, out _), 0.79f, 1f);

            feedbackText = UiBuilder.CreateText("Feedback", col3, "Tip: Watchtower Pass is Scenic (bonus for Parlor Cars!).", 10,
                new Color(0.95f, 0.78f, 0.42f), TextAnchor.MiddleLeft);
            feedbackText.rectTransform.anchorMin = new Vector2(0f, 0f);
            feedbackText.rectTransform.anchorMax = new Vector2(1f, 0f);
            feedbackText.rectTransform.pivot = new Vector2(0.5f, 0f);
            feedbackText.rectTransform.anchoredPosition = new Vector2(0f, 38f);
            feedbackText.rectTransform.sizeDelta = new Vector2(-20f, 26f);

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
                pillRt.anchoredPosition = new Vector2(12f, expanded ? 490f : 236f);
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

        private void OnClickRepairTrain()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet.Trains.Count == 0) return;
            if (!ctx.Fleet.TryRepairTrain(ctx.Fleet.Trains[0].id, out string reason))
                ShowFeedback(reason);
            else
                ShowFeedback("Train repaired to 100%!");
        }

        private void OnClickOverhaulTrain()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet.Trains.Count == 0) return;
            if (!ctx.Fleet.TryOverhaulTrain(ctx.Fleet.Trains[0].id, out string reason))
                ShowFeedback(reason);
            else
                ShowFeedback("Check-Up Overhaul complete! (+12% speed, 50% wear for 600u)");
        }

        private void OnClickToggleAutoRepair()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet.Trains.Count == 0) return;
            TrainState train = ctx.Fleet.Trains[0];
            ctx.Fleet.SetAutoRepair(train.id, !train.autoRepair, 0.5f);
            ShowFeedback(train.autoRepair
                ? "Auto-Repair ON: repairs at stations below 50% (10% discount)."
                : "Auto-Repair OFF.");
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
            ShowFeedback($"+1h simulated: net ${gained}!");
        }

        private void ShowFeedback(string msg)
        {
            feedbackMessage = msg ?? "";
            feedbackTimer = 4.5f;
            if (feedbackText != null) feedbackText.text = feedbackMessage;
        }

        // ---- UI Refresh ----

        private void RefreshStaticLists()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet.Trains.Count == 0 || wagonListContainer == null) return;

            TrainState train = ctx.Fleet.Trains[0];
            List<WagonDef> defs = ctx.Fleet.GetWagonDefs(train);
            float capPerLv = ctx.Balance != null ? ctx.Balance.capacityPerLevel : 0.16f;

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

                string detail = "";
                if (def != null)
                {
                    float effCap = def.Capacity * (1f + capPerLv * ws.level);
                    detail = def.Category == WagonCategory.Passenger
                        ? $" [{effCap:0}p x{def.Comfort:F1}]"
                        : $" [{effCap:0}c]";
                }

                UnityEngine.UI.Image row = UiBuilder.CreatePanel($"WagonRow{i}", wagonListContainer,
                    new Color(0.21f, 0.25f, 0.31f),
                    new Vector2(0f, 1f), new Vector2(1f, 1f),
                    new Vector2(0f, -i * 34f), new Vector2(0f, 30f), new Vector2(0.5f, 1f));

                UnityEngine.UI.Text lbl = UiBuilder.CreateText("Label", row.transform,
                    $"{i + 1}. {title} Lv.{ws.level}/{maxLv}{detail}", 10, Color.white, TextAnchor.MiddleLeft);
                lbl.rectTransform.offsetMin = new Vector2(8f, 0f);
                lbl.rectTransform.offsetMax = new Vector2(-162f, 0f);

                string upLabel = ws.level >= maxLv ? "SET CAP" : $"Up ${upCost}";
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

            draftRouteText.text = draftStops.Count == 0
                ? "Draft: (click map pins or +Station)"
                : "Draft: " + FormatRoute(ctx.Network, draftStops, draftMode);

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
            BigNumber grossMin = ctx.Fleet.EstimateIncomePerMinute(train);
            BigNumber wearMin = ctx.Fleet.EstimateMaintenanceCostPerMinute(train);
            BigNumber netMin = grossMin > wearMin ? grossMin - wearMin : BigNumber.Zero;
            float wornThreshold = ctx.Balance != null ? ctx.Balance.wornThreshold : 0.5f;

            // Compact Pill
            if (compactMoneyText != null)
                compactMoneyText.text = $"${ctx.Wallet.Money}  (+${netMin}/m)";

            if (compactStatusText != null)
            {
                if (train.brokenDown)
                    compactStatusText.text = "STOPPED — Needs Repair!";
                else if (train.docked && train.route.stops.Count > 0)
                {
                    string st = ctx.Network.Name(train.route.stops[Mathf.Clamp(train.stopIndex, 0, train.route.stops.Count - 1)]).Split(' ')[0];
                    compactStatusText.text = $"Docked: {st} ({train.dockRemaining:F1}s)";
                }
                else if (train.route.stops.Count >= 2)
                {
                    string a = ctx.Network.Name(train.route.stops[train.stopIndex]).Split(' ')[0];
                    string b = ctx.Network.Name(train.route.stops[train.nextStopIndex]).Split(' ')[0];
                    compactStatusText.text = $"{a} → {b} • {ctx.Fleet.GetCurrentSpeed(train):F1} u/s";
                }
            }

            if (compactConditionText != null)
            {
                if (train.brokenDown)
                {
                    compactConditionText.text = "BROKEN!";
                    compactConditionText.color = new Color(1f, 0.40f, 0.36f);
                }
                else
                {
                    compactConditionText.text = $"Cond {train.condition * 100f:0}%";
                    compactConditionText.color = train.condition < wornThreshold
                        ? new Color(1f, 0.78f, 0.32f)
                        : new Color(0.55f, 0.94f, 0.62f);
                }
            }

            if (compactQuickRepairBtn != null)
            {
                bool showQuickRepair = train.brokenDown || train.condition < 0.65f;
                compactQuickRepairBtn.gameObject.SetActive(showQuickRepair);
                if (showQuickRepair && compactQuickRepairLabel != null)
                {
                    BigNumber rc = ctx.Fleet.GetRepairCost(train);
                    compactQuickRepairLabel.text = $"Fix ${rc}";
                    compactQuickRepairBtn.interactable = ctx.Wallet.CanAfford(rc);
                }
            }

            if (!managementExpanded) return;

            // Column 1: Locomotive, Set Wall & Maintenance
            LocomotiveDef loco = ctx.Fleet.GetLocomotive(train);
            int maxLv = ctx.Fleet.GetLocomotiveMaxLevel(train);
            BigNumber locoCost = ctx.Fleet.GetLocomotiveUpgradeCost(train);
            SetWallStatus wall = ctx.Fleet.GetSetWallStatus(train);

            if (locoHeaderText != null)
                locoHeaderText.text = $"{train.name.ToUpperInvariant()} — {(loco != null ? loco.DisplayName : "Locomotive")} Lv.{train.locomotiveLevel}/{maxLv}";

            if (setWallBannerText != null && setWallBannerBg != null)
            {
                setWallBannerText.text = wall.Message;
                setWallBannerBg.color = wall.IsEntireTrainAtCap
                    ? new Color(0.46f, 0.34f, 0.12f, 0.96f)
                    : (wall.IsLocomotiveAtCap ? new Color(0.34f, 0.28f, 0.16f, 0.95f) : new Color(0.20f, 0.24f, 0.30f, 0.95f));
            }

            if (locoStatsText != null)
            {
                locoStatsText.text =
                    $"Speed: {ctx.Fleet.GetEffectiveMaxSpeed(train, stats):F1} u/s (base {stats.MaxSpeed:F1})  Trips: {train.tripsCompleted}\n" +
                    $"Passengers: {stats.PassengerCapacity:0} (Comfort x{stats.Comfort:F2})  Cargo: {stats.CargoCapacity:0}\n" +
                    $"Gross: +${grossMin}/m   Wear: -${wearMin}/m   Last: +${train.lastTripIncome}";
            }

            if (conditionBarFill != null && conditionBarFillImg != null && conditionBarText != null)
            {
                conditionBarFill.anchorMax = new Vector2(Mathf.Clamp01((float)train.condition), 1f);
                conditionBarFillImg.color = train.brokenDown
                    ? new Color(0.75f, 0.20f, 0.18f)
                    : (train.condition < wornThreshold ? new Color(0.84f, 0.58f, 0.18f) : new Color(0.26f, 0.66f, 0.38f));

                string tuneTag = train.overhaulDistanceRemaining > 1.0 ? $" • Tuned ({train.overhaulDistanceRemaining:0}u)" : "";
                conditionBarText.text = train.brokenDown
                    ? "BROKEN DOWN (0%) — Emergency +35% Repair Fee"
                    : $"Condition: {train.condition * 100f:0}%{tuneTag}";
            }

            BigNumber repCost = ctx.Fleet.GetRepairCost(train);
            if (repairBtn != null && repairBtnLabel != null)
            {
                bool needsRep = train.brokenDown || train.condition < 0.995f;
                repairBtnLabel.text = needsRep ? $"Repair ${repCost}" : "Condition OK";
                repairBtn.interactable = needsRep && ctx.Wallet.CanAfford(repCost);
            }

            BigNumber ovCost = ctx.Fleet.GetOverhaulCost(train);
            if (overhaulBtn != null && overhaulBtnLabel != null)
            {
                overhaulBtnLabel.text = $"Check-Up ${ovCost}";
                overhaulBtn.interactable = ctx.Wallet.CanAfford(ovCost);
            }

            if (autoRepairBtn != null && autoRepairBtnLabel != null)
            {
                autoRepairBtnLabel.text = train.autoRepair ? "Auto @50%: ON" : "Auto @50%: OFF";
                autoRepairBtn.GetComponent<UnityEngine.UI.Image>().color = train.autoRepair
                    ? new Color(0.22f, 0.48f, 0.32f)
                    : new Color(0.28f, 0.31f, 0.38f);
            }

            if (upgradeLocoBtn != null && upgradeLocoBtnLabel != null)
            {
                bool atCap = train.locomotiveLevel >= maxLv;
                upgradeLocoBtnLabel.text = atCap
                    ? $"SET UPGRADE WALL (Lv.{maxLv} Cap)"
                    : $"Upgrade Locomotive (${locoCost})";
                upgradeLocoBtn.interactable = !atCap && ctx.Wallet.CanAfford(locoCost);
            }

            // Column 2
            if (wagonHeaderText != null)
                wagonHeaderText.text = $"WAGONS ({train.wagons.Count} / {stats.WagonSlots} SLOTS)";

            bool hasFreeSlot = train.wagons.Count < stats.WagonSlots;
            for (int i = 0; i < shopButtons.Count; i++)
            {
                var entry = shopButtons[i];
                entry.btn.interactable = hasFreeSlot && ctx.Wallet.CanAfford(new BigNumber(entry.def.CraftMoney));
            }

            // Column 3: Region Welfare & Town Development
            if (welfareStatusText != null && ctx.Definitions != null)
            {
                RegionDef region = null;
                foreach (RegionDef r in ctx.Definitions.All<RegionDef>()) { region = r; break; }
                if (region != null)
                {
                    int wLv = ctx.Development.GetRegionWelfareLevel(region);
                    int rLv = ctx.Development.GetRegionRailLevel(region);
                    double delivered = ctx.Development.GetRegionCargo(region.Id);
                    double target = ctx.Development.GetRegionNextCargoTarget(region);
                    welfareStatusText.text = $"{region.DisplayName}: Welfare Lv.{wLv} (Rail Lv.{rLv}) • Cargo {delivered:0}/{target:0}";
                }
            }

            if (feedbackTimer > 0f)
            {
                feedbackTimer -= Time.unscaledDeltaTime;
                if (feedbackTimer <= 0f && feedbackText != null)
                    feedbackText.text = "Tip: Watchtower Pass is Scenic (bonus for Parlor Cars!).";
            }
        }
    }
}
