using System.Collections.Generic;
using System.Text;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Desktop widget UI controller binding to Scene &amp; Prefab UI hierarchies:
    /// - Compact status pill (money, net income/m, route, live condition badge &amp; quick repair button)
    /// - Full Bottom Management Drawer (Locomotive + Set Upgrade Wall + Maintenance/Overhaul/Auto-Repair,
    ///   Wagons &amp; Shop, Town/Region Welfare &amp; Route Builder)
    /// Every UI reference, item prefab, position offset, and status color is editable in the Unity Inspector.
    /// </summary>
    public sealed class TrainWidgetHud : MonoBehaviour
    {
        [Header("Top-Level Scene Views")]
        [SerializeField] private GameObject simulatedDesktopBackdrop;
        [SerializeField] private BottomStripWorldView bottomStripView;
        [SerializeField] private MiniMapWidgetView miniMap;

        [Header("Item Prefabs (Edit in Assets/_Project/Prefabs/UI/)")]
        [SerializeField] private WagonRowItemView wagonRowPrefab;
        [SerializeField] private ActionButtonItemView shopWagonButtonPrefab;
        [SerializeField] private ActionButtonItemView routeStopButtonPrefab;

        [Header("Compact HUD Pill References")]
        [SerializeField] private RectTransform compactPillRect;
        [SerializeField] private UnityEngine.UI.Text compactMoneyText;
        [SerializeField] private UnityEngine.UI.Text compactStatusText;
        [SerializeField] private UnityEngine.UI.Text compactConditionText;
        [SerializeField] private UnityEngine.UI.Button compactQuickRepairBtn;
        [SerializeField] private UnityEngine.UI.Text compactQuickRepairLabel;
        [SerializeField] private UnityEngine.UI.Button compactToggleManageBtn;
        [SerializeField] private UnityEngine.UI.Text compactToggleBtnLabel;

        [Header("Compact Pill Layout Tuning")]
        [Tooltip("If enabled, uses whatever position you drag CompactHudPill to in the Scene View as its collapsed resting spot.")]
        [SerializeField] private bool useSceneCompactPillPosition = true;
        [SerializeField] private Vector2 compactPillCollapsedPos = new Vector2(12f, 236f);
        [Tooltip("How many UI pixels CompactHudPill rises upward when FullManagementDrawer opens.")]
        [SerializeField] private float compactPillExpandedLiftY = 254f;

        [Header("Management Drawer — Column 1 (Locomotive, Condition & Set Wall)")]
        [SerializeField] private GameObject managementDrawer;
        [SerializeField] private UnityEngine.UI.Text locoHeaderText;
        [SerializeField] private UnityEngine.UI.Image setWallBannerBg;
        [SerializeField] private UnityEngine.UI.Text setWallBannerText;
        [SerializeField] private UnityEngine.UI.Text locoStatsText;
        [SerializeField] private RectTransform conditionBarFill;
        [SerializeField] private UnityEngine.UI.Image conditionBarFillImg;
        [SerializeField] private UnityEngine.UI.Text conditionBarText;
        [SerializeField] private UnityEngine.UI.Button repairBtn;
        [SerializeField] private UnityEngine.UI.Text repairBtnLabel;
        [SerializeField] private UnityEngine.UI.Button overhaulBtn;
        [SerializeField] private UnityEngine.UI.Text overhaulBtnLabel;
        [SerializeField] private UnityEngine.UI.Button autoRepairBtn;
        [SerializeField] private UnityEngine.UI.Text autoRepairBtnLabel;
        [SerializeField] private UnityEngine.UI.Button upgradeLocoBtn;
        [SerializeField] private UnityEngine.UI.Text upgradeLocoBtnLabel;

        [Header("Management Drawer — Column 2 (Wagons & Shop)")]
        [SerializeField] private UnityEngine.UI.Text wagonHeaderText;
        [SerializeField] private RectTransform wagonListContainer;
        [SerializeField] private float wagonRowStrideY = 34f;
        [SerializeField] private RectTransform wagonShopContainer;

        [Header("Management Drawer — Column 3 (Welfare, Routes & Dev)")]
        [SerializeField] private UnityEngine.UI.Text welfareStatusText;
        [SerializeField] private UnityEngine.UI.Text activeRouteText;
        [SerializeField] private UnityEngine.UI.Text draftRouteText;
        [SerializeField] private RectTransform stationButtonsContainer;
        [SerializeField] private UnityEngine.UI.Button modeBtn;
        [SerializeField] private UnityEngine.UI.Text modeBtnLabel;
        [SerializeField] private UnityEngine.UI.Button applyRouteBtn;
        [SerializeField] private UnityEngine.UI.Button clearRouteBtn;
        [SerializeField] private UnityEngine.UI.Text feedbackText;
        [SerializeField] private UnityEngine.UI.Button speedBtn;
        [SerializeField] private UnityEngine.UI.Text speedBtnLabel;
        [SerializeField] private UnityEngine.UI.Button offlineBtn;
        [SerializeField] private UnityEngine.UI.Button skyAlphaBtn;
        [SerializeField] private UnityEngine.UI.Button saveBtn;

        [Header("Theme & Status Colors")]
        [SerializeField] private Color conditionHealthyTextColor = new Color(0.55f, 0.94f, 0.62f, 1f);
        [SerializeField] private Color conditionWornTextColor = new Color(1.00f, 0.78f, 0.32f, 1f);
        [SerializeField] private Color conditionBrokenTextColor = new Color(1.00f, 0.40f, 0.36f, 1f);
        [SerializeField] private Color conditionHealthyBarColor = new Color(0.26f, 0.66f, 0.38f, 1f);
        [SerializeField] private Color conditionWornBarColor = new Color(0.84f, 0.58f, 0.18f, 1f);
        [SerializeField] private Color conditionBrokenBarColor = new Color(0.75f, 0.20f, 0.18f, 1f);
        [SerializeField] private Color setWallNormalColor = new Color(0.20f, 0.24f, 0.30f, 0.95f);
        [SerializeField] private Color setWallLocoCapColor = new Color(0.34f, 0.28f, 0.16f, 0.95f);
        [SerializeField] private Color setWallFullCapColor = new Color(0.46f, 0.34f, 0.12f, 0.96f);
        [SerializeField] private Color autoRepairOnColor = new Color(0.22f, 0.48f, 0.32f, 1f);
        [SerializeField] private Color autoRepairOffColor = new Color(0.28f, 0.31f, 0.38f, 1f);

        private readonly List<string> draftStops = new List<string>();
        private readonly List<GameObject> dynamicWagonRows = new List<GameObject>();
        private readonly List<(WagonDef def, UnityEngine.UI.Button btn)> shopButtons =
            new List<(WagonDef, UnityEngine.UI.Button)>();
        private RouteMode draftMode = RouteMode.PingPong;

        private bool managementExpanded;
        private string feedbackMessage = "";
        private float feedbackTimer;

        public bool IsPrebuilt => compactPillRect != null && managementDrawer != null;
        public GameObject ManagementDrawerObject => managementDrawer;

        public void ConfigureSceneReferences(
            GameObject backdrop,
            BottomStripWorldView strip,
            MiniMapWidgetView map,
            WagonRowItemView rowPf,
            ActionButtonItemView shopBtnPf,
            ActionButtonItemView stopBtnPf,
            RectTransform pillRt,
            UnityEngine.UI.Text cMoney,
            UnityEngine.UI.Text cStatus,
            UnityEngine.UI.Text cCond,
            UnityEngine.UI.Button cQuickRepBtn,
            UnityEngine.UI.Text cQuickRepLbl,
            UnityEngine.UI.Button cManageBtn,
            UnityEngine.UI.Text cManageLbl,
            GameObject drawerGo,
            UnityEngine.UI.Text lHdr,
            UnityEngine.UI.Image wallBg,
            UnityEngine.UI.Text wallTxt,
            UnityEngine.UI.Text lStats,
            RectTransform condFillRt,
            UnityEngine.UI.Image condFillImg,
            UnityEngine.UI.Text condTxt,
            UnityEngine.UI.Button repBtn,
            UnityEngine.UI.Text repLbl,
            UnityEngine.UI.Button ovBtn,
            UnityEngine.UI.Text ovLbl,
            UnityEngine.UI.Button autoBtn,
            UnityEngine.UI.Text autoLbl,
            UnityEngine.UI.Button upLocoBtn,
            UnityEngine.UI.Text upLocoLbl,
            UnityEngine.UI.Text wHdr,
            RectTransform wListRt,
            RectTransform wShopRt,
            UnityEngine.UI.Text welfTxt,
            UnityEngine.UI.Text actRouteTxt,
            UnityEngine.UI.Text dftRouteTxt,
            RectTransform stBtnsRt,
            UnityEngine.UI.Button mBtn,
            UnityEngine.UI.Text mLbl,
            UnityEngine.UI.Button appBtn,
            UnityEngine.UI.Button clrBtn,
            UnityEngine.UI.Text fbTxt,
            UnityEngine.UI.Button spdBtn,
            UnityEngine.UI.Text spdLbl,
            UnityEngine.UI.Button offBtn,
            UnityEngine.UI.Button skyBtn,
            UnityEngine.UI.Button svBtn)
        {
            simulatedDesktopBackdrop = backdrop;
            bottomStripView = strip;
            miniMap = map;
            wagonRowPrefab = rowPf;
            shopWagonButtonPrefab = shopBtnPf;
            routeStopButtonPrefab = stopBtnPf;
            compactPillRect = pillRt;
            compactMoneyText = cMoney;
            compactStatusText = cStatus;
            compactConditionText = cCond;
            compactQuickRepairBtn = cQuickRepBtn;
            compactQuickRepairLabel = cQuickRepLbl;
            compactToggleManageBtn = cManageBtn;
            compactToggleBtnLabel = cManageLbl;
            managementDrawer = drawerGo;
            locoHeaderText = lHdr;
            setWallBannerBg = wallBg;
            setWallBannerText = wallTxt;
            locoStatsText = lStats;
            conditionBarFill = condFillRt;
            conditionBarFillImg = condFillImg;
            conditionBarText = condTxt;
            repairBtn = repBtn;
            repairBtnLabel = repLbl;
            overhaulBtn = ovBtn;
            overhaulBtnLabel = ovLbl;
            autoRepairBtn = autoBtn;
            autoRepairBtnLabel = autoLbl;
            upgradeLocoBtn = upLocoBtn;
            upgradeLocoBtnLabel = upLocoLbl;
            wagonHeaderText = wHdr;
            wagonListContainer = wListRt;
            wagonShopContainer = wShopRt;
            welfareStatusText = welfTxt;
            activeRouteText = actRouteTxt;
            draftRouteText = dftRouteTxt;
            stationButtonsContainer = stBtnsRt;
            modeBtn = mBtn;
            modeBtnLabel = mLbl;
            applyRouteBtn = appBtn;
            clearRouteBtn = clrBtn;
            feedbackText = fbTxt;
            speedBtn = spdBtn;
            speedBtnLabel = spdLbl;
            offlineBtn = offBtn;
            skyAlphaBtn = skyBtn;
            saveBtn = svBtn;
        }

        private void Awake()
        {
            if (useSceneCompactPillPosition && compactPillRect != null)
            {
                // If the management drawer was left visible in Edit Mode while tweaking UI, subtract the lift cleanly
                bool drawerActiveInScene = managementDrawer != null && managementDrawer.activeSelf;
                Vector2 scenePos = compactPillRect.anchoredPosition;
                if (drawerActiveInScene && scenePos.y > compactPillCollapsedPos.y + 100f)
                    compactPillCollapsedPos = new Vector2(scenePos.x, scenePos.y - compactPillExpandedLiftY);
                else
                    compactPillCollapsedPos = scenePos;
            }
        }

        private void Start()
        {
            if (simulatedDesktopBackdrop != null && DesktopWidgetWindow.Instance != null)
                DesktopWidgetWindow.Instance.SetSimulatedDesktopBackdrop(simulatedDesktopBackdrop);

            WireSceneButtons();

            if (miniMap != null)
                miniMap.BindRuntimeCallbacks(() => SetManagementExpanded(!managementExpanded), OnStationPinClicked);

            PopulateDynamicCatalogButtons();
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

        private void WireSceneButtons()
        {
            BindBtn(compactQuickRepairBtn, OnClickRepairTrain);
            BindBtn(compactToggleManageBtn, () => SetManagementExpanded(!managementExpanded));
            BindBtn(repairBtn, OnClickRepairTrain);
            BindBtn(overhaulBtn, OnClickOverhaulTrain);
            BindBtn(autoRepairBtn, OnClickToggleAutoRepair);
            BindBtn(upgradeLocoBtn, OnClickUpgradeLocomotive);
            BindBtn(modeBtn, ToggleDraftMode);
            BindBtn(applyRouteBtn, ApplyDraftRoute);
            BindBtn(clearRouteBtn, ClearDraftRoute);
            BindBtn(speedBtn, CycleTimeScale);
            BindBtn(offlineBtn, SimulateOneHourOffline);
            BindBtn(skyAlphaBtn, () => DesktopWidgetWindow.Instance?.ToggleOverlayMode());
            BindBtn(saveBtn, () =>
            {
                GameContext.Current?.Saves.Save();
                ShowFeedback("Game saved.");
            });
        }

        private static void BindBtn(UnityEngine.UI.Button btn, System.Action callback)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            if (callback != null) btn.onClick.AddListener(() => callback());
        }

        private void PopulateDynamicCatalogButtons()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Definitions == null) return;

            // 1. Shop wagon buttons (rebuilt from DefinitionDatabase using PF_ShopWagonButton so new WagonDefs appear automatically)
            shopButtons.Clear();
            if (wagonShopContainer != null)
            {
                for (int i = wagonShopContainer.childCount - 1; i >= 0; i--)
                    Destroy(wagonShopContainer.GetChild(i).gameObject);

                List<WagonDef> allWagons = new List<WagonDef>(ctx.Definitions.All<WagonDef>());
                float count = Mathf.Max(1, allWagons.Count);
                for (int i = 0; i < allWagons.Count; i++)
                {
                    WagonDef def = allWagons[i];
                    string text = $"+ {def.DisplayName} (${def.CraftMoney:0})";
                    Sprite icon = def.Icon != null ? def.Icon : def.SideViewSprite;
                    UnityEngine.UI.Button btn = SpawnCatalogButton(
                        shopWagonButtonPrefab, wagonShopContainer, $"Buy_{def.Id}",
                        text, icon, new Color(0.24f, 0.38f, 0.56f), () => OnClickBuyWagon(def));

                    PositionHorizontalSlice(btn.GetComponent<RectTransform>(), i, count);
                    shopButtons.Add((def, btn));
                }
            }

            // 2. Route builder +Station buttons (rebuilt from RailNetwork using PF_RouteStopButton so new Cities appear automatically)
            if (stationButtonsContainer != null)
            {
                for (int i = stationButtonsContainer.childCount - 1; i >= 0; i--)
                    Destroy(stationButtonsContainer.GetChild(i).gameObject);

                List<StationDef> stations = new List<StationDef>(ctx.Network.Stations);
                float n = Mathf.Max(1, stations.Count);
                for (int i = 0; i < stations.Count; i++)
                {
                    StationDef st = stations[i];
                    string shortName = st.DisplayName.Split(' ')[0];
                    UnityEngine.UI.Button btn = SpawnCatalogButton(
                        routeStopButtonPrefab, stationButtonsContainer, $"AddStop_{st.Id}",
                        $"+{shortName}", st.Icon, new Color(0.26f, 0.30f, 0.37f), () => AddDraftStop(st));

                    PositionHorizontalSlice(btn.GetComponent<RectTransform>(), i, n);
                }
            }
        }

        private static UnityEngine.UI.Button SpawnCatalogButton(
            ActionButtonItemView prefab, RectTransform parent, string name,
            string label, Sprite icon, Color fallbackColor, System.Action onClick)
        {
            if (prefab != null)
            {
                ActionButtonItemView inst = Instantiate(prefab, parent, false);
                inst.name = name;
                inst.Bind(label, icon, onClick);
                return inst.Button;
            }

            return UiBuilder.CreateButton(name, parent, label, 10, fallbackColor, Color.white, onClick, out _);
        }

        private static void PositionHorizontalSlice(RectTransform rt, int index, float total)
        {
            if (rt == null) return;
            rt.anchorMin = new Vector2(index / total, 0f);
            rt.anchorMax = new Vector2((index + 1) / total, 1f);
            rt.offsetMin = new Vector2(2f, 0f);
            rt.offsetMax = new Vector2(-2f, 0f);
        }

        public void SetManagementExpanded(bool expanded)
        {
            managementExpanded = expanded;
            if (managementDrawer != null) managementDrawer.SetActive(expanded);
            if (miniMap != null) miniMap.SetManagementLabel(expanded);
            if (DesktopWidgetWindow.Instance != null) DesktopWidgetWindow.Instance.SetManagementExpanded(expanded);

            if (compactToggleBtnLabel != null)
                compactToggleBtnLabel.text = expanded ? "▼ Compact" : "▲ Manage";

            if (compactPillRect != null)
            {
                float y = expanded
                    ? compactPillCollapsedPos.y + compactPillExpandedLiftY
                    : compactPillCollapsedPos.y;
                compactPillRect.anchoredPosition = new Vector2(compactPillCollapsedPos.x, y);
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

            for (int i = wagonListContainer.childCount - 1; i >= 0; i--)
                Destroy(wagonListContainer.GetChild(i).gameObject);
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

                string rowInfo = $"{i + 1}. {title} Lv.{ws.level}/{maxLv}{detail}";
                string upLabel = ws.level >= maxLv ? "SET CAP" : $"Up ${upCost}";
                bool canUpgrade = ws.level < maxLv;

                if (wagonRowPrefab != null)
                {
                    WagonRowItemView rowView = Instantiate(wagonRowPrefab, wagonListContainer, false);
                    rowView.name = $"WagonRow_{i}";
                    RectTransform rowRt = rowView.GetComponent<RectTransform>();
                    rowRt.anchoredPosition = new Vector2(0f, -i * wagonRowStrideY);

                    Sprite sp = def != null ? (def.SideViewSprite != null ? def.SideViewSprite : def.Icon) : null;
                    Color tint = def != null ? def.VisualTint : Color.white;
                    rowView.Bind(rowInfo, sp, tint, upLabel, canUpgrade,
                        () => { if (!ctx.Fleet.TryUpgradeWagon(train.id, index, out string r)) ShowFeedback(r); },
                        $"Sell +${refund}",
                        () => { if (!ctx.Fleet.TrySellWagon(train.id, index, out string r)) ShowFeedback(r); });

                    dynamicWagonRows.Add(rowView.gameObject);
                }
                else
                {
                    UnityEngine.UI.Image row = UiBuilder.CreatePanel($"WagonRow_{i}", wagonListContainer,
                        new Color(0.21f, 0.25f, 0.31f),
                        new Vector2(0f, 1f), new Vector2(1f, 1f),
                        new Vector2(0f, -i * wagonRowStrideY), new Vector2(0f, 30f), new Vector2(0.5f, 1f));
                    UnityEngine.UI.Text lbl = UiBuilder.CreateText("Label", row.transform, rowInfo, 10, Color.white, TextAnchor.MiddleLeft);
                    lbl.rectTransform.offsetMin = new Vector2(8f, 0f);
                    lbl.rectTransform.offsetMax = new Vector2(-162f, 0f);
                    dynamicWagonRows.Add(row.gameObject);
                }
            }

            UpdateDraftRouteLabels();
        }

        private void UpdateDraftRouteLabels()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null) return;

            if (activeRouteText != null && ctx.Fleet.Trains.Count > 0)
            {
                RouteData r = ctx.Fleet.Trains[0].route;
                activeRouteText.text = "Active: " + FormatRoute(ctx.Network, r.stops, r.mode);
            }

            if (draftRouteText != null)
            {
                draftRouteText.text = draftStops.Count == 0
                    ? "Draft: (click map pins or +Station)"
                    : "Draft: " + FormatRoute(ctx.Network, draftStops, draftMode);
            }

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
                    compactConditionText.color = conditionBrokenTextColor;
                }
                else
                {
                    compactConditionText.text = $"Cond {train.condition * 100d:0}%";
                    compactConditionText.color = train.condition < wornThreshold
                        ? conditionWornTextColor
                        : conditionHealthyTextColor;
                }
            }

            if (compactQuickRepairBtn != null)
            {
                bool showQuickRepair = train.brokenDown || train.condition < 0.65d;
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
                    ? setWallFullCapColor
                    : (wall.IsLocomotiveAtCap ? setWallLocoCapColor : setWallNormalColor);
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
                    ? conditionBrokenBarColor
                    : (train.condition < wornThreshold ? conditionWornBarColor : conditionHealthyBarColor);

                string tuneTag = train.overhaulDistanceRemaining > 1.0 ? $" • Tuned ({train.overhaulDistanceRemaining:0}u)" : "";
                conditionBarText.text = train.brokenDown
                    ? "BROKEN DOWN (0%) — Emergency +35% Repair Fee"
                    : $"Condition: {train.condition * 100d:0}%{tuneTag}";
            }

            BigNumber repCost = ctx.Fleet.GetRepairCost(train);
            if (repairBtn != null && repairBtnLabel != null)
            {
                bool needsRep = train.brokenDown || train.condition < 0.995d;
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
                var autoImg = autoRepairBtn.GetComponent<UnityEngine.UI.Image>();
                if (autoImg != null)
                    autoImg.color = train.autoRepair ? autoRepairOnColor : autoRepairOffColor;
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
                if (entry.btn != null)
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
