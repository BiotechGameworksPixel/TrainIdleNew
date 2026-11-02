using System.Collections.Generic;
using System.Text;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Desktop widget UI controller binding to Scene &amp; Prefab UI hierarchies:
    /// - Compact status pill (money, net income/m, route, cargo load badge, encounter/contract shortcut, condition &amp; quick repair)
    /// - Full Bottom Management Drawer with 2 switchable tabs:
    ///   Tab 0 [Fleet, Maintenance &amp; Routes]: Locomotive + Set Wall + Maintenance, Wagons &amp; Shop, Welfare &amp; Route Builder
    ///   Tab 1 [Cargo, Storage &amp; Quests]: Train Cargo Hold + Overload Bar, Station Universal Storage, Contracts &amp; Travel Events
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
        [SerializeField] private CargoStackRowView cargoStackRowPrefab;
        [SerializeField] private QuestRowItemView questRowPrefab;

        [Header("Compact HUD Pill References")]
        [SerializeField] private RectTransform compactPillRect;
        [SerializeField] private UnityEngine.UI.Text compactMoneyText;
        [SerializeField] private UnityEngine.UI.Text compactStatusText;
        [SerializeField] private UnityEngine.UI.Text compactCargoText;
        [SerializeField] private UnityEngine.UI.Button compactCargoOrAlertBtn;
        [SerializeField] private UnityEngine.UI.Text compactCargoOrAlertLabel;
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
        [SerializeField] private float compactPillExpandedLiftY = 282f;

        [Header("Management Drawer & Top Tab Switcher")]
        [SerializeField] private GameObject managementDrawer;
        [SerializeField] private UnityEngine.UI.Button fleetTabBtn;
        [SerializeField] private UnityEngine.UI.Image fleetTabBtnBg;
        [SerializeField] private UnityEngine.UI.Button cargoQuestsTabBtn;
        [SerializeField] private UnityEngine.UI.Image cargoQuestsTabBtnBg;
        [SerializeField] private UnityEngine.UI.Text cargoQuestsTabLabel;
        [SerializeField] private GameObject fleetTabContent;
        [SerializeField] private GameObject cargoQuestsTabContent;

        [Header("Drawer Tab 1 — Column 1 (Locomotive, Condition & Set Wall)")]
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

        [Header("Drawer Tab 1 — Column 2 (Wagons & Shop)")]
        [SerializeField] private UnityEngine.UI.Text wagonHeaderText;
        [SerializeField] private RectTransform wagonListContainer;
        [SerializeField] private float wagonRowStrideY = 34f;
        [SerializeField] private RectTransform wagonShopContainer;

        [Header("Drawer Tab 1 — Column 3 (Welfare, Routes & Dev)")]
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

        [Header("Drawer Tab 2 — Column 1 (Train Cargo Hold & +Overload)")]
        [SerializeField] private UnityEngine.UI.Text trainCargoHeaderText;
        [SerializeField] private UnityEngine.UI.Text trainDockTransferBadge;
        [SerializeField] private RectTransform cargoDeliveriesBarFill;
        [SerializeField] private RectTransform cargoMaterialsBarFill;
        [SerializeField] private RectTransform cargoOverloadBarFill;
        [SerializeField] private UnityEngine.UI.Text cargoWeightBarLabel;
        [SerializeField] private RectTransform trainCargoListContainer;
        [SerializeField] private float cargoRowStrideY = 28f;
        [SerializeField] private UnityEngine.UI.Button storeAllMaterialsBtn;
        [SerializeField] private UnityEngine.UI.Text storeAllMaterialsBtnLabel;
        [SerializeField] private UnityEngine.UI.Button autoStoreMaterialsBtn;
        [SerializeField] private UnityEngine.UI.Text autoStoreMaterialsBtnLabel;

        [Header("Drawer Tab 2 — Column 2 (Universal Storage & Trackside Salvage)")]
        [SerializeField] private UnityEngine.UI.Text universalHeaderText;
        [SerializeField] private RectTransform universalListContainer;
        [SerializeField] private UnityEngine.UI.Text universalEmptyHintText;
        [SerializeField] private UnityEngine.UI.Button grabTracksideBtn;
        [SerializeField] private UnityEngine.UI.Text grabTracksideBtnLabel;

        [Header("Drawer Tab 2 — Column 3 (Quests & Travel Events)")]
        [SerializeField] private UnityEngine.UI.Text questsHeaderText;
        [SerializeField] private GameObject travelEventPanel;
        [SerializeField] private UnityEngine.UI.Text travelEventPromptText;
        [SerializeField] private UnityEngine.UI.Button travelChoiceABtn;
        [SerializeField] private UnityEngine.UI.Text travelChoiceALabel;
        [SerializeField] private UnityEngine.UI.Button travelChoiceBBtn;
        [SerializeField] private UnityEngine.UI.Text travelChoiceBLabel;
        [SerializeField] private UnityEngine.UI.Text travelClearHintText;
        [SerializeField] private RectTransform questListContainer;
        [SerializeField] private float questRowStrideY = 46f;
        [SerializeField] private UnityEngine.UI.Text cargoTabFeedbackText;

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
        [SerializeField] private Color activeTabColor = new Color(0.24f, 0.46f, 0.64f, 1f);
        [SerializeField] private Color inactiveTabColor = new Color(0.18f, 0.21f, 0.26f, 1f);
        [SerializeField] private Color alertHighlightBtnColor = new Color(0.72f, 0.48f, 0.14f, 1f);
        [SerializeField] private Color normalCargoBtnColor = new Color(0.24f, 0.34f, 0.46f, 1f);

        private readonly List<string> draftStops = new List<string>();
        private readonly List<GameObject> dynamicWagonRows = new List<GameObject>();
        private readonly List<(WagonDef def, UnityEngine.UI.Button btn)> shopButtons =
            new List<(WagonDef, UnityEngine.UI.Button)>();
        private RouteMode draftMode = RouteMode.PingPong;

        private bool managementExpanded;
        private int activeDrawerTab;
        private bool lastDockedTransferState;
        private string feedbackMessage = "";
        private float feedbackTimer;

        public bool IsPrebuilt => compactPillRect != null && managementDrawer != null;
        public GameObject ManagementDrawerObject => managementDrawer;
        public int ActiveDrawerTab => activeDrawerTab;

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

        public void ConfigurePhase3References(
            CargoStackRowView cargoRowPf,
            QuestRowItemView questRowPf,
            UnityEngine.UI.Text cCargoTxt,
            UnityEngine.UI.Button cCargoAlertBtn,
            UnityEngine.UI.Text cCargoAlertLbl,
            UnityEngine.UI.Button tabFleetBtn,
            UnityEngine.UI.Image tabFleetBg,
            UnityEngine.UI.Button tabCargoBtn,
            UnityEngine.UI.Image tabCargoBg,
            UnityEngine.UI.Text tabCargoLbl,
            GameObject tabFleetGo,
            GameObject tabCargoGo,
            UnityEngine.UI.Text tCargoHdr,
            UnityEngine.UI.Text tDockBadge,
            RectTransform delivFill,
            RectTransform matFill,
            RectTransform ovFill,
            UnityEngine.UI.Text weightLbl,
            RectTransform tCargoList,
            UnityEngine.UI.Button storeAllBtn,
            UnityEngine.UI.Text storeAllLbl,
            UnityEngine.UI.Button autoStoreBtn,
            UnityEngine.UI.Text autoStoreLbl,
            UnityEngine.UI.Text uHdr,
            RectTransform uList,
            UnityEngine.UI.Text uEmptyTxt,
            UnityEngine.UI.Button grabBtn,
            UnityEngine.UI.Text grabLbl,
            UnityEngine.UI.Text qHdr,
            GameObject evPanel,
            UnityEngine.UI.Text evPrompt,
            UnityEngine.UI.Button evABtn,
            UnityEngine.UI.Text evALbl,
            UnityEngine.UI.Button evBBtn,
            UnityEngine.UI.Text evBLbl,
            UnityEngine.UI.Text evClearTxt,
            RectTransform qList,
            UnityEngine.UI.Text cargoFbTxt)
        {
            cargoStackRowPrefab = cargoRowPf;
            questRowPrefab = questRowPf;
            compactCargoText = cCargoTxt;
            compactCargoOrAlertBtn = cCargoAlertBtn;
            compactCargoOrAlertLabel = cCargoAlertLbl;
            fleetTabBtn = tabFleetBtn;
            fleetTabBtnBg = tabFleetBg;
            cargoQuestsTabBtn = tabCargoBtn;
            cargoQuestsTabBtnBg = tabCargoBg;
            cargoQuestsTabLabel = tabCargoLbl;
            fleetTabContent = tabFleetGo;
            cargoQuestsTabContent = tabCargoGo;
            trainCargoHeaderText = tCargoHdr;
            trainDockTransferBadge = tDockBadge;
            cargoDeliveriesBarFill = delivFill;
            cargoMaterialsBarFill = matFill;
            cargoOverloadBarFill = ovFill;
            cargoWeightBarLabel = weightLbl;
            trainCargoListContainer = tCargoList;
            storeAllMaterialsBtn = storeAllBtn;
            storeAllMaterialsBtnLabel = storeAllLbl;
            autoStoreMaterialsBtn = autoStoreBtn;
            autoStoreMaterialsBtnLabel = autoStoreLbl;
            universalHeaderText = uHdr;
            universalListContainer = uList;
            universalEmptyHintText = uEmptyTxt;
            grabTracksideBtn = grabBtn;
            grabTracksideBtnLabel = grabLbl;
            questsHeaderText = qHdr;
            travelEventPanel = evPanel;
            travelEventPromptText = evPrompt;
            travelChoiceABtn = evABtn;
            travelChoiceALabel = evALbl;
            travelChoiceBBtn = evBBtn;
            travelChoiceBLabel = evBLbl;
            travelClearHintText = evClearTxt;
            questListContainer = qList;
            cargoTabFeedbackText = cargoFbTxt;
        }

        private void Awake()
        {
            if (useSceneCompactPillPosition && compactPillRect != null)
            {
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
            SwitchDrawerTab(0);
            RefreshAllLists();
            SetManagementExpanded(false);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<FleetChanged>(OnFleetChanged);
            EventBus.Subscribe<TrainArrived>(OnTrainArrived);
            EventBus.Subscribe<TrainDeparted>(OnTrainDeparted);
            EventBus.Subscribe<TrainBrokenDown>(OnTrainBrokenDown);
            EventBus.Subscribe<InventoryChanged>(OnInventoryChanged);
            EventBus.Subscribe<QuestsChanged>(OnQuestsChanged);
            EventBus.Subscribe<TravelEventChanged>(OnTravelEventChanged);
            EventBus.Subscribe<GroundPickupCollected>(OnGroundPickupCollected);
            EventBus.Subscribe<GameEvents.OfflineProgressApplied>(OnOfflineApplied);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<FleetChanged>(OnFleetChanged);
            EventBus.Unsubscribe<TrainArrived>(OnTrainArrived);
            EventBus.Unsubscribe<TrainDeparted>(OnTrainDeparted);
            EventBus.Unsubscribe<TrainBrokenDown>(OnTrainBrokenDown);
            EventBus.Unsubscribe<InventoryChanged>(OnInventoryChanged);
            EventBus.Unsubscribe<QuestsChanged>(OnQuestsChanged);
            EventBus.Unsubscribe<TravelEventChanged>(OnTravelEventChanged);
            EventBus.Unsubscribe<GroundPickupCollected>(OnGroundPickupCollected);
            EventBus.Unsubscribe<GameEvents.OfflineProgressApplied>(OnOfflineApplied);
        }

        private void OnFleetChanged(FleetChanged _) => RefreshAllLists();
        private void OnTrainArrived(TrainArrived _) => RefreshCargoAndStorageLists();
        private void OnTrainDeparted(TrainDeparted _) => RefreshCargoAndStorageLists();
        private void OnInventoryChanged(InventoryChanged _) => RefreshCargoAndStorageLists();
        private void OnQuestsChanged(QuestsChanged _) => RefreshQuestList();
        private void OnTravelEventChanged(TravelEventChanged _) => RefreshQuestList();

        private void OnGroundPickupCollected(GroundPickupCollected e)
        {
            ShowFeedback(e.Summary);
            RefreshCargoAndStorageLists();
        }

        private void OnTrainBrokenDown(TrainBrokenDown _)
        {
            ShowFeedback("Train broke down at 0% condition! Repair or enable Auto-Repair.");
        }

        private void OnOfflineApplied(GameEvents.OfflineProgressApplied e)
        {
            string salvage = GameContext.Current?.Encounters?.LastOfflineSalvageSummary;
            string extra = !string.IsNullOrEmpty(salvage) ? $" • Salvaged: {salvage}" : "";
            ShowFeedback($"Welcome back! Simulated {e.SimulatedSeconds:0}s offline{(e.WasCapped ? " (capped)" : "")}{extra}.");
            RefreshAllLists();
        }

        private void WireSceneButtons()
        {
            BindBtn(compactQuickRepairBtn, OnClickRepairTrain);
            BindBtn(compactCargoOrAlertBtn, OnClickCompactCargoOrAlert);
            BindBtn(compactToggleManageBtn, () => SetManagementExpanded(!managementExpanded));

            BindBtn(fleetTabBtn, () => SwitchDrawerTab(0));
            BindBtn(cargoQuestsTabBtn, () => SwitchDrawerTab(1));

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

            BindBtn(storeAllMaterialsBtn, OnClickStoreAllMaterials);
            BindBtn(autoStoreMaterialsBtn, OnClickToggleAutoStoreMaterials);
            BindBtn(grabTracksideBtn, OnClickGrabTracksidePickup);
            BindBtn(travelChoiceABtn, () => OnClickResolveTravelEvent(chooseA: true));
            BindBtn(travelChoiceBBtn, () => OnClickResolveTravelEvent(chooseA: false));
        }

        private static void BindBtn(UnityEngine.UI.Button btn, System.Action callback)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            if (callback != null) btn.onClick.AddListener(() => callback());
        }

        public void SwitchDrawerTab(int tabIndex)
        {
            activeDrawerTab = Mathf.Clamp(tabIndex, 0, 1);

            if (fleetTabContent != null) fleetTabContent.SetActive(activeDrawerTab == 0);
            if (cargoQuestsTabContent != null) cargoQuestsTabContent.SetActive(activeDrawerTab == 1);

            if (fleetTabBtnBg != null)
                fleetTabBtnBg.color = activeDrawerTab == 0 ? activeTabColor : inactiveTabColor;
            if (cargoQuestsTabBtnBg != null)
                cargoQuestsTabBtnBg.color = activeDrawerTab == 1 ? activeTabColor : inactiveTabColor;

            if (Application.isPlaying)
                RefreshAllLists();
        }

        private void PopulateDynamicCatalogButtons()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Definitions == null) return;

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

            if (expanded) RefreshAllLists();
        }

        // ---- User Actions ----

        private void OnClickCompactCargoOrAlert()
        {
            GameContext ctx = GameContext.Current;
            if (ctx != null && ctx.Encounters != null && ctx.Encounters.CurrentPickup.IsActive && ctx.Fleet.Trains.Count > 0)
            {
                if (!ctx.Encounters.TryCollectGroundPickup(ctx.Fleet.Trains[0].id, out string reason))
                    ShowFeedback(reason);
                return;
            }

            SwitchDrawerTab(1);
            if (!managementExpanded)
                SetManagementExpanded(true);
        }

        private void OnClickStoreAllMaterials()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet.Trains.Count == 0) return;
            ctx.Fleet.TryStoreAllMaterialsOrQueue(ctx.Fleet.Trains[0].id, out string msg);
            ShowFeedback(msg);
        }

        private void OnClickToggleAutoStoreMaterials()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet.Trains.Count == 0) return;
            TrainState train = ctx.Fleet.Trains[0];
            ctx.Fleet.SetAutoStoreMaterials(train.id, !train.autoStoreMaterialsAtStop);
            ShowFeedback(train.autoStoreMaterialsAtStop
                ? "Auto-Store ON: Salvaged materials unload to Universal Storage at every stop."
                : "Auto-Store OFF: Materials stay on the train until you store them manually.");
        }

        private void OnClickGrabTracksidePickup()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Encounters == null || ctx.Fleet.Trains.Count == 0) return;
            if (!ctx.Encounters.TryCollectGroundPickup(ctx.Fleet.Trains[0].id, out string msg))
                ShowFeedback(msg);
        }

        private void OnClickResolveTravelEvent(bool chooseA)
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Encounters == null || ctx.Fleet.Trains.Count == 0) return;
            ctx.Encounters.TryResolveTravelEvent(ctx.Fleet.Trains[0].id, chooseA, out string summary);
            ShowFeedback(summary);
        }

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
            SwitchDrawerTab(0);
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
            ctx.Offline.Apply(ctx.Time.UtcNow.AddSeconds(-3600d), ctx.Time, ctx.Ticks);
            BigNumber gained = ctx.Wallet.Money - before;
            string salvage = ctx.Encounters != null && !string.IsNullOrEmpty(ctx.Encounters.LastOfflineSalvageSummary)
                ? $" • {ctx.Encounters.LastOfflineSalvageSummary}"
                : "";
            ShowFeedback($"+1h simulated: net ${gained}{salvage}!");
        }

        private void ShowFeedback(string msg)
        {
            feedbackMessage = msg ?? "";
            feedbackTimer = 4.5f;
            if (feedbackText != null) feedbackText.text = feedbackMessage;
            if (cargoTabFeedbackText != null) cargoTabFeedbackText.text = feedbackMessage;
        }

        // ---- UI List Builders ----

        private void RefreshAllLists()
        {
            RefreshStaticWagonList();
            RefreshCargoAndStorageLists();
            RefreshQuestList();
        }

        private void RefreshStaticWagonList()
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
            }

            UpdateDraftRouteLabels();
        }

        private void RefreshCargoAndStorageLists()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet.Trains.Count == 0) return;

            TrainState train = ctx.Fleet.Trains[0];
            lastDockedTransferState = train.docked;

            // 1. Train Cargo Hold Rows
            if (trainCargoListContainer != null)
            {
                for (int i = trainCargoListContainer.childCount - 1; i >= 0; i--)
                    Destroy(trainCargoListContainer.GetChild(i).gameObject);

                if (train.cargo != null && cargoStackRowPrefab != null)
                {
                    int rowIdx = 0;
                    for (int i = 0; i < train.cargo.Count && rowIdx < 5; i++)
                    {
                        ResourceStack s = train.cargo[i];
                        if (s.amount <= 0L) continue;

                        ResourceDef def = ctx.Inventory.GetResourceDef(s.resourceId);
                        string name = def != null ? def.DisplayName : s.resourceId;
                        float wt = s.amount * (def != null ? def.WeightPerUnit : 1f);
                        bool isMat = def == null || def.Category == ResourceCategory.UpgradeMaterial;
                        string tag = isMat ? "Mat" : "Delivery";
                        string info = $"{name} x{s.amount}  [{wt:0.#} wt • {tag}]";

                        Color rowCol = isMat
                            ? new Color(0.28f, 0.23f, 0.17f, 0.96f)
                            : new Color(0.19f, 0.25f, 0.31f, 0.96f);

                        string resId = s.resourceId;
                        string actText = train.docked ? "Store →" : "In Transit";
                        CargoStackRowView row = Instantiate(cargoStackRowPrefab, trainCargoListContainer, false);
                        row.name = $"TrainCargo_{resId}";
                        row.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -rowIdx * cargoRowStrideY);
                        row.Bind(
                            info,
                            def != null ? def.Icon : null,
                            def != null ? def.IconTint : Color.white,
                            rowCol,
                            showAction: isMat,
                            actionText: actText,
                            actionInteractable: train.docked,
                            onAction: () =>
                            {
                                ctx.Fleet.TryStoreCargoItem(train.id, resId, s.amount, out string msg);
                                ShowFeedback(msg);
                            });
                        rowIdx++;
                    }
                }
            }

            // 2. Universal Storage Rows
            if (universalListContainer != null)
            {
                for (int i = universalListContainer.childCount - 1; i >= 0; i--)
                    Destroy(universalListContainer.GetChild(i).gameObject);

                IReadOnlyList<ResourceStack> uni = ctx.Inventory.UniversalStacks;
                int rowIdx = 0;
                if (cargoStackRowPrefab != null)
                {
                    for (int i = 0; i < uni.Count && rowIdx < 5; i++)
                    {
                        ResourceStack s = uni[i];
                        if (s.amount <= 0L) continue;

                        ResourceDef def = ctx.Inventory.GetResourceDef(s.resourceId);
                        string name = def != null ? def.DisplayName : s.resourceId;
                        float unitW = def != null ? def.WeightPerUnit : 1f;
                        string info = $"{name} x{s.amount}  ({unitW:0.#} wt/ea)";

                        string resId = s.resourceId;
                        CargoStackRowView row = Instantiate(cargoStackRowPrefab, universalListContainer, false);
                        row.name = $"Universal_{resId}";
                        row.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -rowIdx * cargoRowStrideY);
                        row.Bind(
                            info,
                            def != null ? def.Icon : null,
                            def != null ? def.IconTint : Color.white,
                            new Color(0.20f, 0.25f, 0.23f, 0.96f),
                            showAction: true,
                            actionText: train.docked ? "← Load 1" : "Dock First",
                            actionInteractable: train.docked,
                            onAction: () =>
                            {
                                ctx.Fleet.TryWithdrawCargoItem(train.id, resId, 1L, out string msg);
                                ShowFeedback(msg);
                            });
                        rowIdx++;
                    }
                }

                if (universalEmptyHintText != null)
                    universalEmptyHintText.gameObject.SetActive(rowIdx == 0);
            }
        }

        private void RefreshQuestList()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Quests == null || questListContainer == null || questRowPrefab == null)
                return;

            for (int i = questListContainer.childCount - 1; i >= 0; i--)
                Destroy(questListContainer.GetChild(i).gameObject);

            List<QuestDef> active = ctx.Quests.GetActiveAndClaimableQuests();
            bool eventVisible = ctx.Encounters != null && ctx.Encounters.CurrentEvent.IsActive;
            int maxRows = eventVisible ? 2 : 3;

            for (int i = 0; i < active.Count && i < maxRows; i++)
            {
                QuestDef q = active[i];
                bool claimable = ctx.Quests.CanClaim(q);
                float prog = ctx.Quests.GetQuestProgress01(q);

                StringBuilder objSb = new StringBuilder();
                for (int o = 0; o < q.Objectives.Count; o++)
                {
                    if (o > 0) objSb.Append(" • ");
                    objSb.Append(ctx.Quests.FormatObjectiveLine(q, o));
                }
                string rewardStr = QuestManager.FormatRewardShort(q);
                string details = $"{objSb}  |  Reward: {rewardStr}";

                Sprite icon = q.Icon;
                if (icon == null && q.Objectives.Count > 0 && q.Objectives[0].resource != null)
                    icon = q.Objectives[0].resource.Icon;

                Color rowCol = claimable
                    ? new Color(0.20f, 0.32f, 0.23f, 0.97f)
                    : new Color(0.19f, 0.22f, 0.28f, 0.96f);
                Color btnCol = claimable
                    ? new Color(0.24f, 0.56f, 0.32f, 1f)
                    : new Color(0.26f, 0.29f, 0.35f, 1f);
                string btnLbl = claimable ? "CLAIM!" : $"{Mathf.FloorToInt(prog * 100f)}%";

                QuestRowItemView row = Instantiate(questRowPrefab, questListContainer, false);
                row.name = $"Quest_{q.Id}";
                row.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -i * questRowStrideY);
                row.Bind(
                    q.DisplayName,
                    details,
                    icon,
                    prog,
                    claimable,
                    btnLbl,
                    rowCol,
                    btnCol,
                    () =>
                    {
                        ctx.Quests.TryClaim(q, out string msg);
                        ShowFeedback(msg);
                    });
            }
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

            // Detect dock state flip so Store/Load buttons toggle interactability right on arrival/departure
            if (train.docked != lastDockedTransferState)
                RefreshCargoAndStorageLists();

            float normalCap = Mathf.Max(0f, stats.CargoCapacity);
            float overloadRatio = ctx.Balance != null ? ctx.Balance.overloadBufferRatio : 0.10f;
            float maxOverload = InventoryManager.GetMaxOverloadWeight(normalCap, overloadRatio);
            float delivW = ctx.Inventory.GetTrainDeliveriesWeight(train);
            float matW = ctx.Inventory.GetTrainMaterialsWeight(train);
            float totalW = delivW + matW;
            bool overloaded = totalW > normalCap + 1e-3f;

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

            if (compactCargoText != null)
            {
                compactCargoText.text = overloaded
                    ? $"LOAD {totalW:0.#}/{normalCap:0}!"
                    : $"Cargo {totalW:0.#}/{normalCap:0}";
                compactCargoText.color = overloaded
                    ? new Color(1.00f, 0.74f, 0.28f, 1f)
                    : (matW > 0.01f ? new Color(0.92f, 0.86f, 0.56f, 1f) : new Color(0.76f, 0.88f, 0.96f, 1f));
            }

            ActiveGroundPickup activePickup = ctx.Encounters != null ? ctx.Encounters.CurrentPickup : default;
            ActiveTravelEvent activeEvent = ctx.Encounters != null ? ctx.Encounters.CurrentEvent : default;
            int claimableQuests = ctx.Quests != null ? ctx.Quests.CountClaimableQuests() : 0;

            if (compactCargoOrAlertBtn != null && compactCargoOrAlertLabel != null)
            {
                var btnImg = compactCargoOrAlertBtn.GetComponent<UnityEngine.UI.Image>();
                if (activePickup.IsActive)
                {
                    compactCargoOrAlertLabel.text = $"★ Grab {activePickup.Resource.DisplayName.Split(' ')[0]}";
                    if (btnImg != null) btnImg.color = alertHighlightBtnColor;
                }
                else if (activeEvent.IsActive)
                {
                    compactCargoOrAlertLabel.text = $"★ Event ({activeEvent.RemainingSeconds:0}s)";
                    if (btnImg != null) btnImg.color = alertHighlightBtnColor;
                }
                else if (claimableQuests > 0)
                {
                    compactCargoOrAlertLabel.text = $"★ Claim ({claimableQuests})";
                    if (btnImg != null) btnImg.color = new Color(0.22f, 0.54f, 0.32f, 1f);
                }
                else
                {
                    compactCargoOrAlertLabel.text = "Cargo & Quests";
                    if (btnImg != null) btnImg.color = normalCargoBtnColor;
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

            // Update Drawer Tab 2 badge title even while viewing Tab 1
            if (cargoQuestsTabLabel != null)
            {
                string alertSuffix = activeEvent.IsActive
                    ? "  [★ EVENT!]"
                    : (claimableQuests > 0 ? $"  [★ {claimableQuests} READY]" : (matW > 0.01f ? $"  [{matW:0.#} Mat]" : ""));
                cargoQuestsTabLabel.text = $"2. CARGO, STORAGE & QUESTS{alertSuffix}";
            }

            if (activeDrawerTab == 0)
                UpdateFleetTabLive(ctx, train, stats, grossMin, wearMin, wornThreshold);
            else
                UpdateCargoQuestsTabLive(ctx, train, normalCap, maxOverload, delivW, matW, totalW, overloaded, activePickup, activeEvent);

            if (feedbackTimer > 0f)
            {
                feedbackTimer -= Time.unscaledDeltaTime;
                if (feedbackTimer <= 0f)
                {
                    string defaultTip = "Tip: Click trackside salvage on the rails! Store materials at stops to free delivery space.";
                    if (feedbackText != null) feedbackText.text = defaultTip;
                    if (cargoTabFeedbackText != null) cargoTabFeedbackText.text = defaultTip;
                }
            }
        }

        private void UpdateFleetTabLive(
            GameContext ctx, TrainState train, TrainStats stats,
            BigNumber grossMin, BigNumber wearMin, float wornThreshold)
        {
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
                    $"Passengers: {stats.PassengerCapacity:0} (Comfort x{stats.Comfort:F2})  Cargo Cap: {stats.CargoCapacity:0}\n" +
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

            if (wagonHeaderText != null)
                wagonHeaderText.text = $"WAGONS ({train.wagons.Count} / {stats.WagonSlots} SLOTS)";

            bool hasFreeSlot = train.wagons.Count < stats.WagonSlots;
            for (int i = 0; i < shopButtons.Count; i++)
            {
                var entry = shopButtons[i];
                if (entry.btn != null)
                {
                    bool matsOk = ctx.Inventory == null || ctx.Inventory.CanAffordMaterials(entry.def.CraftMaterials, out _);
                    entry.btn.interactable = hasFreeSlot && matsOk && ctx.Wallet.CanAfford(new BigNumber(entry.def.CraftMoney));
                }
            }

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
        }

        private void UpdateCargoQuestsTabLive(
            GameContext ctx,
            TrainState train,
            float normalCap,
            float maxOverload,
            float delivW,
            float matW,
            float totalW,
            bool overloaded,
            ActiveGroundPickup activePickup,
            ActiveTravelEvent activeEvent)
        {
            if (trainCargoHeaderText != null)
                trainCargoHeaderText.text = $"{train.name.ToUpperInvariant()} CARGO HOLD";

            if (trainDockTransferBadge != null)
            {
                if (train.docked)
                {
                    StationDef st = ctx.Fleet.GetCurrentStation(train);
                    string stShort = st != null ? st.DisplayName.Split(' ')[0] : "Station";
                    trainDockTransferBadge.text = $"● DOCKED @ {stShort.ToUpperInvariant()} (Transfers Open)";
                    trainDockTransferBadge.color = conditionHealthyTextColor;
                }
                else
                {
                    trainDockTransferBadge.text = train.storeMaterialsNextStop
                        ? "● IN TRANSIT (Unload Queued @ Stop)"
                        : "● IN TRANSIT (Transfers @ Station)";
                    trainDockTransferBadge.color = conditionWornTextColor;
                }
            }

            // Dual-segment Cargo & Overload bar (0..normalCap is 0..0.909 of bar, normalCap..maxOverload is 0.909..1.0)
            float denom = Mathf.Max(0.1f, maxOverload);
            float normalEnd = normalCap > 0.01f ? Mathf.Clamp01(normalCap / denom) : 0.9f;
            float delivEnd = Mathf.Clamp(delivW / denom, 0f, normalEnd);
            float matEnd = Mathf.Clamp((delivW + matW) / denom, delivEnd, normalEnd);
            float ovEnd = overloaded ? Mathf.Clamp(totalW / denom, normalEnd, 1f) : normalEnd;

            if (cargoDeliveriesBarFill != null)
            {
                cargoDeliveriesBarFill.anchorMin = new Vector2(0f, 0f);
                cargoDeliveriesBarFill.anchorMax = new Vector2(delivEnd, 1f);
            }
            if (cargoMaterialsBarFill != null)
            {
                cargoMaterialsBarFill.anchorMin = new Vector2(delivEnd, 0f);
                cargoMaterialsBarFill.anchorMax = new Vector2(matEnd, 1f);
            }
            if (cargoOverloadBarFill != null)
            {
                cargoOverloadBarFill.anchorMin = new Vector2(normalEnd, 0f);
                cargoOverloadBarFill.anchorMax = new Vector2(ovEnd, 1f);
            }

            if (cargoWeightBarLabel != null)
            {
                cargoWeightBarLabel.text = overloaded
                    ? $"OVERLOADED: {totalW:0.0} / {normalCap:0.0} (max {maxOverload:0.0}) • Mats {matW:0.#}"
                    : $"Weight: {totalW:0.0} / {normalCap:0.0} (+10% max {maxOverload:0.0}) • Deliv {delivW:0.#} / Mat {matW:0.#}";
            }

            if (storeAllMaterialsBtn != null && storeAllMaterialsBtnLabel != null)
            {
                if (train.docked)
                {
                    storeAllMaterialsBtnLabel.text = matW > 0.01f ? "Store Mats Now" : "No Mats Aboard";
                    storeAllMaterialsBtn.interactable = matW > 0.01f;
                }
                else
                {
                    storeAllMaterialsBtnLabel.text = train.storeMaterialsNextStop ? "Queued @ Stop ✓" : "Store @ Next Stop";
                    storeAllMaterialsBtn.interactable = matW > 0.01f || train.storeMaterialsNextStop;
                }
            }

            if (autoStoreMaterialsBtn != null && autoStoreMaterialsBtnLabel != null)
            {
                autoStoreMaterialsBtnLabel.text = train.autoStoreMaterialsAtStop ? "Auto-Store: ON" : "Auto-Store: OFF";
                var img = autoStoreMaterialsBtn.GetComponent<UnityEngine.UI.Image>();
                if (img != null) img.color = train.autoStoreMaterialsAtStop ? autoRepairOnColor : autoRepairOffColor;
            }

            if (grabTracksideBtn != null && grabTracksideBtnLabel != null)
            {
                bool hasPickup = activePickup.IsActive;
                grabTracksideBtn.interactable = hasPickup;
                var img = grabTracksideBtn.GetComponent<UnityEngine.UI.Image>();
                if (hasPickup)
                {
                    float w = activePickup.Amount * activePickup.Resource.WeightPerUnit;
                    grabTracksideBtnLabel.text = $"★ Grab Trackside: {activePickup.Amount}x {activePickup.Resource.DisplayName} ({w:0.#} wt • {activePickup.RemainingSeconds:0}s)";
                    if (img != null) img.color = alertHighlightBtnColor;
                }
                else
                {
                    grabTracksideBtnLabel.text = "Scanning rails for trackside salvage crates...";
                    if (img != null) img.color = new Color(0.22f, 0.25f, 0.30f, 1f);
                }
            }

            // Travel Event Box & Contracts Header
            if (questsHeaderText != null && ctx.Quests != null)
                questsHeaderText.text = $"CONTRACTS & ENCOUNTERS  (XP: {ctx.Quests.ClaimedConductorXp})";

            bool showEvent = activeEvent.IsActive;
            if (travelEventPanel != null && travelEventPanel.activeSelf != showEvent)
            {
                travelEventPanel.SetActive(showEvent);
                if (questListContainer != null)
                    questListContainer.offsetMax = new Vector2(questListContainer.offsetMax.x, showEvent ? -88f : -45f);
                RefreshQuestList();
            }
            if (travelClearHintText != null && travelClearHintText.gameObject.activeSelf == showEvent)
                travelClearHintText.gameObject.SetActive(!showEvent);

            if (showEvent)
            {
                TravelEventDef ev = activeEvent.Definition;
                if (travelEventPromptText != null)
                    travelEventPromptText.text = $"★ {ev.DisplayName} ({activeEvent.RemainingSeconds:0}s): {ev.Description}";

                if (travelChoiceABtn != null && travelChoiceALabel != null)
                {
                    string costTag = ev.ChoiceAMoneyCost > 0d && !ev.ChoiceALabel.Contains("$")
                        ? $" (-${ev.ChoiceAMoneyCost:0})"
                        : "";
                    travelChoiceALabel.text = $"{ev.ChoiceALabel}{costTag}";
                    travelChoiceABtn.interactable = ev.ChoiceAMoneyCost <= 0d || ctx.Wallet.CanAfford(new BigNumber(ev.ChoiceAMoneyCost));
                }

                if (travelChoiceBLblPresent(out UnityEngine.UI.Text bLbl))
                    bLbl.text = ev.ChoiceBLabel;
            }
        }

        private bool travelChoiceBLblPresent(out UnityEngine.UI.Text lbl)
        {
            lbl = travelChoiceBLabel;
            return lbl != null;
        }
    }
}
