using System.Collections.Generic;
using System.IO;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Builds modular, pixel-art-ready Prefabs under Assets/_Project/Prefabs/ and populates
    /// WidgetCanvas in Bootstrap.unity with real Prefab instances and [SerializeField] references
    /// so every train, wagon, city, trackside salvage crate, parallax layer, mini-map element,
    /// cargo/storage row, quest row, and 2-tab UI drawer is visible and directly editable in Edit Mode.
    /// </summary>
    public static class WidgetPrefabAndSceneBuilder
    {
        public const string TrainsPrefabDir = "Assets/_Project/Prefabs/Trains";
        public const string WorldPrefabDir = "Assets/_Project/Prefabs/World";
        public const string UiPrefabDir = "Assets/_Project/Prefabs/UI";

        public const string LocoViewPrefabPath = TrainsPrefabDir + "/PF_LocomotiveView.prefab";
        public const string WagonViewPrefabPath = TrainsPrefabDir + "/PF_WagonView.prefab";
        public const string StationViewPrefabPath = WorldPrefabDir + "/PF_StationDepotView.prefab";
        public const string GroundPickupPrefabPath = WorldPrefabDir + "/PF_GroundPickupView.prefab";
        public const string BottomStripPrefabPath = WorldPrefabDir + "/PF_BottomTrainStrip.prefab";

        public const string MapPinPrefabPath = UiPrefabDir + "/PF_MapStationPin.prefab";
        public const string MiniMapPrefabPath = UiPrefabDir + "/PF_MiniMapDevice.prefab";
        public const string WagonRowPrefabPath = UiPrefabDir + "/PF_WagonListRow.prefab";
        public const string ShopBtnPrefabPath = UiPrefabDir + "/PF_ShopWagonButton.prefab";
        public const string RouteStopBtnPrefabPath = UiPrefabDir + "/PF_RouteStopButton.prefab";
        public const string CargoRowPrefabPath = UiPrefabDir + "/PF_CargoStackRow.prefab";
        public const string QuestRowPrefabPath = UiPrefabDir + "/PF_QuestRow.prefab";
        public const string CompactPillPrefabPath = UiPrefabDir + "/PF_CompactHudPill.prefab";
        public const string ManagementDrawerPrefabPath = UiPrefabDir + "/PF_FullManagementDrawer.prefab";

        public struct PrefabBundle
        {
            public LocomotiveVisualView LocoViewPrefab;
            public WagonVisualView WagonViewPrefab;
            public StationVisualView StationViewPrefab;
            public GroundPickupVisualView GroundPickupPrefab;
            public BottomStripWorldView BottomStripPrefab;

            public MapStationPinView MapPinPrefab;
            public MiniMapWidgetView MiniMapPrefab;
            public WagonRowItemView WagonRowPrefab;
            public ActionButtonItemView ShopButtonPrefab;
            public ActionButtonItemView RouteStopButtonPrefab;
            public CargoStackRowView CargoRowPrefab;
            public QuestRowItemView QuestRowPrefab;
            public GameObject CompactPillPrefab;
            public GameObject ManagementDrawerPrefab;
        }

        public static PrefabBundle BuildAllPrefabs(
            PlaceholderPixelArtGenerator.SpriteBundle sprites,
            DefinitionDatabase db,
            GameBalance balance)
        {
            EnsureAssetFolder(TrainsPrefabDir);
            EnsureAssetFolder(WorldPrefabDir);
            EnsureAssetFolder(UiPrefabDir);

            // 1. Leaf Prefabs
            LocomotiveVisualView locoPf = CreateLocoViewPrefab(sprites);
            WagonVisualView wagonPf = CreateWagonViewPrefab(sprites);
            StationVisualView stationPf = CreateStationViewPrefab(sprites);
            GroundPickupVisualView pickupPf = CreateGroundPickupPrefab(sprites);
            MapStationPinView pinPf = CreateMapStationPinPrefab(sprites);
            WagonRowItemView rowPf = CreateWagonRowPrefab(sprites);
            CargoStackRowView cargoRowPf = CreateCargoRowPrefab(sprites);
            QuestRowItemView questRowPf = CreateQuestRowPrefab(sprites);
            ActionButtonItemView shopBtnPf = CreateActionButtonPrefab(
                ShopBtnPrefabPath, "PF_ShopWagonButton", sprites.UiButton9Slice,
                new Color(0.24f, 0.38f, 0.56f, 1f), includeIconSlot: true);
            ActionButtonItemView stopBtnPf = CreateActionButtonPrefab(
                RouteStopBtnPrefabPath, "PF_RouteStopButton", sprites.UiButton9Slice,
                new Color(0.26f, 0.30f, 0.37f, 1f), includeIconSlot: false);

            // 2. Composite Prefabs (using nested leaf prefabs!)
            CreateBottomStripPrefab(sprites, locoPf, wagonPf, stationPf, pickupPf, balance);
            CreateMiniMapPrefab(sprites, pinPf, db);
            CreateCompactPillPrefab(sprites);
            CreateManagementDrawerPrefab(sprites, shopBtnPf, stopBtnPf, rowPf, cargoRowPf, questRowPf, db, balance);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            return new PrefabBundle
            {
                LocoViewPrefab = AssetDatabase.LoadAssetAtPath<LocomotiveVisualView>(LocoViewPrefabPath),
                WagonViewPrefab = AssetDatabase.LoadAssetAtPath<WagonVisualView>(WagonViewPrefabPath),
                StationViewPrefab = AssetDatabase.LoadAssetAtPath<StationVisualView>(StationViewPrefabPath),
                GroundPickupPrefab = AssetDatabase.LoadAssetAtPath<GroundPickupVisualView>(GroundPickupPrefabPath),
                BottomStripPrefab = AssetDatabase.LoadAssetAtPath<BottomStripWorldView>(BottomStripPrefabPath),
                MapPinPrefab = AssetDatabase.LoadAssetAtPath<MapStationPinView>(MapPinPrefabPath),
                MiniMapPrefab = AssetDatabase.LoadAssetAtPath<MiniMapWidgetView>(MiniMapPrefabPath),
                WagonRowPrefab = AssetDatabase.LoadAssetAtPath<WagonRowItemView>(WagonRowPrefabPath),
                ShopButtonPrefab = AssetDatabase.LoadAssetAtPath<ActionButtonItemView>(ShopBtnPrefabPath),
                RouteStopButtonPrefab = AssetDatabase.LoadAssetAtPath<ActionButtonItemView>(RouteStopBtnPrefabPath),
                CargoRowPrefab = AssetDatabase.LoadAssetAtPath<CargoStackRowView>(CargoRowPrefabPath),
                QuestRowPrefab = AssetDatabase.LoadAssetAtPath<QuestRowItemView>(QuestRowPrefabPath),
                CompactPillPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CompactPillPrefabPath),
                ManagementDrawerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ManagementDrawerPrefabPath)
            };
        }

        public static void PopulateWidgetCanvasInScene(
            Canvas widgetCanvas,
            PlaceholderPixelArtGenerator.SpriteBundle sprites,
            PrefabBundle prefabs)
        {
            Transform root = widgetCanvas.transform;

            // 1. Simulated Desktop Backdrop (in-Editor / windowed sky preview, hidden in transparent overlay mode)
            GameObject backdropGo = BuildSimulatedDesktopBackdrop(root, sprites.UiWhitePixel);

            // Reload fresh asset handles right before scene instantiation so unloaded handles can never occur
            GameObject stripPfGo = AssetDatabase.LoadAssetAtPath<GameObject>(BottomStripPrefabPath);
            GameObject pillPfGo = AssetDatabase.LoadAssetAtPath<GameObject>(CompactPillPrefabPath);
            GameObject drawerPfGo = AssetDatabase.LoadAssetAtPath<GameObject>(ManagementDrawerPrefabPath);
            GameObject mapPfGo = AssetDatabase.LoadAssetAtPath<GameObject>(MiniMapPrefabPath);

            // 2. Bottom Train Strip (Prefab Instance)
            BottomStripWorldView stripInst = ((GameObject)PrefabUtility.InstantiatePrefab(stripPfGo, root))
                .GetComponent<BottomStripWorldView>();
            stripInst.name = "BottomTrainStrip";

            // 3. Compact HUD Pill (Prefab Instance)
            GameObject pillInst = (GameObject)PrefabUtility.InstantiatePrefab(pillPfGo, root);
            pillInst.name = "CompactHudPill";
            RectTransform pillRt = pillInst.GetComponent<RectTransform>();

            // 4. Full Management Drawer (Prefab Instance — inactive by default; toggle checkbox in Hierarchy to edit visually!)
            GameObject drawerInst = (GameObject)PrefabUtility.InstantiatePrefab(drawerPfGo, root);
            drawerInst.name = "FullManagementDrawer";
            drawerInst.SetActive(false);

            // 5. Bottom-Right Mini-Map Device (Prefab Instance)
            MiniMapWidgetView mapInst = ((GameObject)PrefabUtility.InstantiatePrefab(mapPfGo, root))
                .GetComponent<MiniMapWidgetView>();
            mapInst.name = "MiniMapDevice";

            WagonRowItemView rowPf = AssetDatabase.LoadAssetAtPath<WagonRowItemView>(WagonRowPrefabPath);
            ActionButtonItemView shopBtnPf = AssetDatabase.LoadAssetAtPath<ActionButtonItemView>(ShopBtnPrefabPath);
            ActionButtonItemView stopBtnPf = AssetDatabase.LoadAssetAtPath<ActionButtonItemView>(RouteStopBtnPrefabPath);
            CargoStackRowView cargoRowPf = AssetDatabase.LoadAssetAtPath<CargoStackRowView>(CargoRowPrefabPath);
            QuestRowItemView questRowPf = AssetDatabase.LoadAssetAtPath<QuestRowItemView>(QuestRowPrefabPath);

            // 6. Wire all serialized references on TrainWidgetHud from the live scene instances!
            TrainWidgetHud hud = widgetCanvas.GetComponent<TrainWidgetHud>();
            if (hud == null) hud = widgetCanvas.gameObject.AddComponent<TrainWidgetHud>();

            Transform pillT = pillInst.transform;
            Transform tabBar = drawerInst.transform.Find("TabBar");
            Transform fleetTab = drawerInst.transform.Find("FleetTabContent");
            Transform cargoTab = drawerInst.transform.Find("CargoQuestsTabContent");

            Transform col1 = fleetTab != null ? fleetTab.Find("LocomotiveCard") : drawerInst.transform.Find("LocomotiveCard");
            Transform col2 = fleetTab != null ? fleetTab.Find("WagonsCard") : drawerInst.transform.Find("WagonsCard");
            Transform col3 = fleetTab != null ? fleetTab.Find("RouteAndDevCard") : drawerInst.transform.Find("RouteAndDevCard");

            hud.ConfigureSceneReferences(
                backdrop: backdropGo,
                strip: stripInst,
                map: mapInst,
                rowPf: rowPf,
                shopBtnPf: shopBtnPf,
                stopBtnPf: stopBtnPf,
                pillRt: pillRt,
                cMoney: FindComp<UnityEngine.UI.Text>(pillT, "MoneyText"),
                cStatus: FindComp<UnityEngine.UI.Text>(pillT, "StatusText"),
                cCond: FindComp<UnityEngine.UI.Text>(pillT, "ConditionText"),
                cQuickRepBtn: FindComp<UnityEngine.UI.Button>(pillT, "QuickRepairBtn"),
                cQuickRepLbl: FindComp<UnityEngine.UI.Text>(pillT, "QuickRepairBtn/Label"),
                cManageBtn: FindComp<UnityEngine.UI.Button>(pillT, "ToggleManageBtn"),
                cManageLbl: FindComp<UnityEngine.UI.Text>(pillT, "ToggleManageBtn/Label"),
                drawerGo: drawerInst,
                lHdr: FindComp<UnityEngine.UI.Text>(col1, "Header"),
                wallBg: FindComp<UnityEngine.UI.Image>(col1, "SetWallBanner"),
                wallTxt: FindComp<UnityEngine.UI.Text>(col1, "SetWallBanner/Text"),
                lStats: FindComp<UnityEngine.UI.Text>(col1, "Stats"),
                condFillRt: FindComp<RectTransform>(col1, "ConditionBarBg/Fill"),
                condFillImg: FindComp<UnityEngine.UI.Image>(col1, "ConditionBarBg/Fill"),
                condTxt: FindComp<UnityEngine.UI.Text>(col1, "ConditionBarBg/Label"),
                repBtn: FindComp<UnityEngine.UI.Button>(col1, "MaintRow/RepairBtn"),
                repLbl: FindComp<UnityEngine.UI.Text>(col1, "MaintRow/RepairBtn/Label"),
                ovBtn: FindComp<UnityEngine.UI.Button>(col1, "MaintRow/OverhaulBtn"),
                ovLbl: FindComp<UnityEngine.UI.Text>(col1, "MaintRow/OverhaulBtn/Label"),
                autoBtn: FindComp<UnityEngine.UI.Button>(col1, "MaintRow/AutoRepairBtn"),
                autoLbl: FindComp<UnityEngine.UI.Text>(col1, "MaintRow/AutoRepairBtn/Label"),
                upLocoBtn: FindComp<UnityEngine.UI.Button>(col1, "UpgradeLocoBtn"),
                upLocoLbl: FindComp<UnityEngine.UI.Text>(col1, "UpgradeLocoBtn/Label"),
                wHdr: FindComp<UnityEngine.UI.Text>(col2, "Header"),
                wListRt: FindComp<RectTransform>(col2, "AttachedWagons"),
                wShopRt: FindComp<RectTransform>(col2, "WagonShopRow"),
                welfTxt: FindComp<UnityEngine.UI.Text>(col3, "WelfareStatus"),
                actRouteTxt: FindComp<UnityEngine.UI.Text>(col3, "ActiveRoute"),
                dftRouteTxt: FindComp<UnityEngine.UI.Text>(col3, "DraftRoute"),
                stBtnsRt: FindComp<RectTransform>(col3, "StationButtons"),
                mBtn: FindComp<UnityEngine.UI.Button>(col3, "RouteActions/ModeBtn"),
                mLbl: FindComp<UnityEngine.UI.Text>(col3, "RouteActions/ModeBtn/Label"),
                appBtn: FindComp<UnityEngine.UI.Button>(col3, "RouteActions/ApplyRouteBtn"),
                clrBtn: FindComp<UnityEngine.UI.Button>(col3, "RouteActions/ClearRouteBtn"),
                fbTxt: FindComp<UnityEngine.UI.Text>(col3, "Feedback"),
                spdBtn: FindComp<UnityEngine.UI.Button>(col3, "DevRow/SpeedBtn"),
                spdLbl: FindComp<UnityEngine.UI.Text>(col3, "DevRow/SpeedBtn/Label"),
                offBtn: FindComp<UnityEngine.UI.Button>(col3, "DevRow/OfflineBtn"),
                skyBtn: FindComp<UnityEngine.UI.Button>(col3, "DevRow/BgBtn"),
                svBtn: FindComp<UnityEngine.UI.Button>(col3, "DevRow/SaveBtn"));

            Transform cCol1 = cargoTab != null ? cargoTab.Find("TrainCargoCard") : null;
            Transform cCol2 = cargoTab != null ? cargoTab.Find("UniversalStorageCard") : null;
            Transform cCol3 = cargoTab != null ? cargoTab.Find("QuestsAndEventsCard") : null;
            Transform evPanelT = cCol3 != null ? cCol3.Find("TravelEventPanel") : null;

            hud.ConfigurePhase3References(
                cargoRowPf: cargoRowPf,
                questRowPf: questRowPf,
                cCargoTxt: FindComp<UnityEngine.UI.Text>(pillT, "CargoText"),
                cCargoAlertBtn: FindComp<UnityEngine.UI.Button>(pillT, "CargoOrAlertBtn"),
                cCargoAlertLbl: FindComp<UnityEngine.UI.Text>(pillT, "CargoOrAlertBtn/Label"),
                tabFleetBtn: FindComp<UnityEngine.UI.Button>(tabBar, "FleetTabBtn"),
                tabFleetBg: FindComp<UnityEngine.UI.Image>(tabBar, "FleetTabBtn"),
                tabCargoBtn: FindComp<UnityEngine.UI.Button>(tabBar, "CargoQuestsTabBtn"),
                tabCargoBg: FindComp<UnityEngine.UI.Image>(tabBar, "CargoQuestsTabBtn"),
                tabCargoLbl: FindComp<UnityEngine.UI.Text>(tabBar, "CargoQuestsTabBtn/Label"),
                tabFleetGo: fleetTab != null ? fleetTab.gameObject : null,
                tabCargoGo: cargoTab != null ? cargoTab.gameObject : null,
                tCargoHdr: FindComp<UnityEngine.UI.Text>(cCol1, "Header"),
                tDockBadge: FindComp<UnityEngine.UI.Text>(cCol1, "DockTransferBadge"),
                delivFill: FindComp<RectTransform>(cCol1, "WeightBarBg/DeliveriesFill"),
                matFill: FindComp<RectTransform>(cCol1, "WeightBarBg/MaterialsFill"),
                ovFill: FindComp<RectTransform>(cCol1, "WeightBarBg/OverloadFill"),
                weightLbl: FindComp<UnityEngine.UI.Text>(cCol1, "WeightBarBg/Label"),
                tCargoList: FindComp<RectTransform>(cCol1, "TrainCargoRows"),
                storeAllBtn: FindComp<UnityEngine.UI.Button>(cCol1, "CargoActionsRow/StoreAllMaterialsBtn"),
                storeAllLbl: FindComp<UnityEngine.UI.Text>(cCol1, "CargoActionsRow/StoreAllMaterialsBtn/Label"),
                autoStoreBtn: FindComp<UnityEngine.UI.Button>(cCol1, "CargoActionsRow/AutoStoreBtn"),
                autoStoreLbl: FindComp<UnityEngine.UI.Text>(cCol1, "CargoActionsRow/AutoStoreBtn/Label"),
                uHdr: FindComp<UnityEngine.UI.Text>(cCol2, "Header"),
                uList: FindComp<RectTransform>(cCol2, "UniversalRows"),
                uEmptyTxt: FindComp<UnityEngine.UI.Text>(cCol2, "EmptyHintText"),
                grabBtn: FindComp<UnityEngine.UI.Button>(cCol2, "GrabTracksideBtn"),
                grabLbl: FindComp<UnityEngine.UI.Text>(cCol2, "GrabTracksideBtn/Label"),
                qHdr: FindComp<UnityEngine.UI.Text>(cCol3, "Header"),
                evPanel: evPanelT != null ? evPanelT.gameObject : null,
                evPrompt: FindComp<UnityEngine.UI.Text>(evPanelT, "PromptText"),
                evABtn: FindComp<UnityEngine.UI.Button>(evPanelT, "ChoiceABtn"),
                evALbl: FindComp<UnityEngine.UI.Text>(evPanelT, "ChoiceABtn/Label"),
                evBBtn: FindComp<UnityEngine.UI.Button>(evPanelT, "ChoiceBBtn"),
                evBLbl: FindComp<UnityEngine.UI.Text>(evPanelT, "ChoiceBBtn/Label"),
                evClearTxt: FindComp<UnityEngine.UI.Text>(cCol3, "LineClearHint"),
                qList: FindComp<RectTransform>(cCol3, "QuestRows"),
                cargoFbTxt: FindComp<UnityEngine.UI.Text>(cCol3, "FeedbackText"));

            EditorUtility.SetDirty(hud);
        }

        // ---- Leaf Prefab Builders ----

        private static LocomotiveVisualView CreateLocoViewPrefab(PlaceholderPixelArtGenerator.SpriteBundle sprites)
        {
            GameObject go = new GameObject("PF_LocomotiveView", typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(132f, 76f);

            UnityEngine.UI.Image body = UiBuilder.CreatePanel("BodySprite", rt, Color.white,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, raycastTarget: false, sprite: sprites.LocoRedTank);
            body.preserveAspect = false;

            RectTransform emitter = UiBuilder.CreateRect("SmokeEmitter", rt,
                Vector2.zero, Vector2.zero, new Vector2(98f, 74f), new Vector2(8f, 8f), new Vector2(0.5f, 0.5f));

            List<UnityEngine.UI.Image> puffs = new List<UnityEngine.UI.Image>();
            for (int p = 0; p < 3; p++)
            {
                UnityEngine.UI.Image puff = UiBuilder.CreatePanel($"SteamPuff_{p}", emitter,
                    new Color(0.95f, 0.96f, 0.98f, 0.6f - p * 0.15f),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(-p * 8f, p * 14f), new Vector2(20f + p * 6f, 18f + p * 5f),
                    new Vector2(0.5f, 0.5f), raycastTarget: false, sprite: sprites.SteamPuff);
                puffs.Add(puff);
            }

            LocomotiveVisualView view = go.AddComponent<LocomotiveVisualView>();
            view.ConfigureReferences(rt, body, emitter, puffs);

            return SaveAndReloadPrefab<LocomotiveVisualView>(go, LocoViewPrefabPath);
        }

        private static WagonVisualView CreateWagonViewPrefab(PlaceholderPixelArtGenerator.SpriteBundle sprites)
        {
            GameObject go = new GameObject("PF_WagonView", typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(120f, 64f);

            UnityEngine.UI.Image body = UiBuilder.CreatePanel("BodySprite", rt, Color.white,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, raycastTarget: false, sprite: sprites.WagonCoach);

            WagonVisualView view = go.AddComponent<WagonVisualView>();
            view.ConfigureReferences(rt, body);

            return SaveAndReloadPrefab<WagonVisualView>(go, WagonViewPrefabPath);
        }

        private static StationVisualView CreateStationViewPrefab(PlaceholderPixelArtGenerator.SpriteBundle sprites)
        {
            GameObject go = new GameObject("PF_StationDepotView", typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(580f, 56f);
            rt.sizeDelta = new Vector2(248f, 112f);

            UnityEngine.UI.Image bldg = UiBuilder.CreatePanel("BuildingSprite", rt, Color.white,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, raycastTarget: false, sprite: sprites.StationDepot);

            UnityEngine.UI.Image signBg = UiBuilder.CreatePanel("StationSign", rt,
                new Color(0.14f, 0.17f, 0.21f, 0.94f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 54f),
                new Vector2(196f, 22f), new Vector2(0.5f, 0f), raycastTarget: false,
                sprite: sprites.UiPanel9Slice, sliced: true);
            UnityEngine.UI.Text signTxt = UiBuilder.CreateText("SignLabel", signBg.transform, "OAKRIDGE DEPOT", 11,
                new Color(0.96f, 0.93f, 0.82f), TextAnchor.MiddleCenter, FontStyle.Bold);

            StationVisualView view = go.AddComponent<StationVisualView>();
            view.ConfigureReferences(rt, bldg, signBg, signTxt);

            return SaveAndReloadPrefab<StationVisualView>(go, StationViewPrefabPath);
        }

        private static GroundPickupVisualView CreateGroundPickupPrefab(PlaceholderPixelArtGenerator.SpriteBundle sprites)
        {
            GameObject go = new GameObject("PF_GroundPickupView", typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(920f, 56f);
            rt.sizeDelta = new Vector2(148f, 58f);

            UnityEngine.UI.Image hitArea = go.AddComponent<UnityEngine.UI.Image>();
            hitArea.sprite = sprites.UiWhitePixel;
            hitArea.color = new Color(1f, 1f, 1f, 0.01f);
            hitArea.raycastTarget = true;

            UnityEngine.UI.Button btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = hitArea;

            UnityEngine.UI.Image crateImg = UiBuilder.CreatePanel("SalvageCrateSprite", rt, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(56f, 36f),
                new Vector2(0.5f, 0f), raycastTarget: false, sprite: sprites.WorldGroundSalvage);
            crateImg.preserveAspect = true;

            UnityEngine.UI.Image itemOverlay = UiBuilder.CreatePanel("ItemIconOverlay", crateImg.transform, Color.white,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(4f, 4f), new Vector2(18f, 18f),
                new Vector2(1f, 1f), raycastTarget: false, sprite: sprites.ResScrapSteel);
            itemOverlay.preserveAspect = true;

            UnityEngine.UI.Image badgeBg = UiBuilder.CreatePanel("CalloutBadge", rt,
                new Color(0.24f, 0.19f, 0.11f, 0.96f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero,
                new Vector2(146f, 20f), new Vector2(0.5f, 1f), raycastTarget: false,
                sprite: sprites.UiCard9Slice, sliced: true);
            UnityEngine.UI.Text promptLbl = UiBuilder.CreateText("PromptLabel", badgeBg.transform, "★ 1x Scrap Steel", 10,
                new Color(1.00f, 0.88f, 0.36f, 1f), TextAnchor.MiddleCenter, FontStyle.Bold);

            GroundPickupVisualView view = go.AddComponent<GroundPickupVisualView>();
            view.ConfigureReferences(rt, btn, crateImg, itemOverlay, badgeBg, promptLbl);

            return SaveAndReloadPrefab<GroundPickupVisualView>(go, GroundPickupPrefabPath);
        }

        private static MapStationPinView CreateMapStationPinPrefab(PlaceholderPixelArtGenerator.SpriteBundle sprites)
        {
            GameObject go = new GameObject("PF_MapStationPin", typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(18f, 18f);

            UnityEngine.UI.Image icon = go.AddComponent<UnityEngine.UI.Image>();
            icon.sprite = sprites.MapStationPin;
            icon.color = Color.white;
            icon.raycastTarget = true;

            UnityEngine.UI.Button btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = icon;

            UnityEngine.UI.Text lbl = UiBuilder.CreateText("CityName", rt, "City Name", 10,
                new Color(0.10f, 0.14f, 0.08f), TextAnchor.UpperCenter, FontStyle.Bold);
            lbl.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            lbl.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            lbl.rectTransform.pivot = new Vector2(0.5f, 1f);
            lbl.rectTransform.anchoredPosition = new Vector2(0f, -2f);
            lbl.rectTransform.sizeDelta = new Vector2(132f, 18f);

            MapStationPinView view = go.AddComponent<MapStationPinView>();
            view.ConfigureReferences(null, rt, btn, icon, lbl);

            return SaveAndReloadPrefab<MapStationPinView>(go, MapPinPrefabPath);
        }

        private static WagonRowItemView CreateWagonRowPrefab(PlaceholderPixelArtGenerator.SpriteBundle sprites)
        {
            GameObject go = new GameObject("PF_WagonListRow", typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(0f, 30f);

            UnityEngine.UI.Image bg = go.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = sprites.UiCard9Slice;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = new Color(0.21f, 0.25f, 0.31f, 1f);

            UnityEngine.UI.Image preview = UiBuilder.CreatePanel("WagonSpritePreview", rt, Color.white,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f),
                new Vector2(36f, 20f), new Vector2(0f, 0.5f), raycastTarget: false, sprite: sprites.WagonCoach);
            preview.preserveAspect = true;

            UnityEngine.UI.Text lbl = UiBuilder.CreateText("InfoLabel", rt,
                "1. Passenger Coach Lv.0/6 [14p x1.0]", 10, Color.white, TextAnchor.MiddleLeft);
            lbl.rectTransform.offsetMin = new Vector2(46f, 0f);
            lbl.rectTransform.offsetMax = new Vector2(-156f, 0f);

            UnityEngine.UI.Button upBtn = UiBuilder.CreateButton("UpgradeBtn", rt, "Up $28", 10,
                new Color(0.22f, 0.48f, 0.30f), Color.white, null, out UnityEngine.UI.Text upLbl,
                bgSprite: sprites.UiButton9Slice, sliced: true);
            RectTransform uRt = upBtn.GetComponent<RectTransform>();
            uRt.anchorMin = new Vector2(1f, 0.5f);
            uRt.anchorMax = new Vector2(1f, 0.5f);
            uRt.pivot = new Vector2(1f, 0.5f);
            uRt.anchoredPosition = new Vector2(-74f, 0f);
            uRt.sizeDelta = new Vector2(76f, 24f);

            UnityEngine.UI.Button sellBtn = UiBuilder.CreateButton("SellBtn", rt, "Sell +$20", 10,
                new Color(0.50f, 0.25f, 0.24f), Color.white, null, out UnityEngine.UI.Text sellLbl,
                bgSprite: sprites.UiButton9Slice, sliced: true);
            RectTransform sRt = sellBtn.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(1f, 0.5f);
            sRt.anchorMax = new Vector2(1f, 0.5f);
            sRt.pivot = new Vector2(1f, 0.5f);
            sRt.anchoredPosition = new Vector2(-4f, 0f);
            sRt.sizeDelta = new Vector2(66f, 24f);

            WagonRowItemView view = go.AddComponent<WagonRowItemView>();
            view.ConfigureReferences(bg, preview, lbl, upBtn, upLbl, sellBtn, sellLbl);

            return SaveAndReloadPrefab<WagonRowItemView>(go, WagonRowPrefabPath);
        }

        private static CargoStackRowView CreateCargoRowPrefab(PlaceholderPixelArtGenerator.SpriteBundle sprites)
        {
            GameObject go = new GameObject("PF_CargoStackRow", typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(0f, 25f);

            UnityEngine.UI.Image bg = go.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = sprites.UiCard9Slice;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = new Color(0.19f, 0.25f, 0.31f, 0.96f);

            UnityEngine.UI.Image icon = UiBuilder.CreatePanel("ItemIcon", rt, Color.white,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f),
                new Vector2(18f, 18f), new Vector2(0f, 0.5f), raycastTarget: false, sprite: sprites.ResResinLumber);
            icon.preserveAspect = true;

            UnityEngine.UI.Text info = UiBuilder.CreateText("InfoLabel", rt,
                "Resin Lumber x16  [16 wt • Delivery]", 10, Color.white, TextAnchor.MiddleLeft);
            info.rectTransform.offsetMin = new Vector2(28f, 0f);
            info.rectTransform.offsetMax = new Vector2(-84f, 0f);

            UnityEngine.UI.Button actBtn = UiBuilder.CreateButton("ActionBtn", rt, "Store →", 9,
                new Color(0.24f, 0.44f, 0.58f), Color.white, null, out UnityEngine.UI.Text actLbl,
                bgSprite: sprites.UiButton9Slice, sliced: true);
            RectTransform aRt = actBtn.GetComponent<RectTransform>();
            aRt.anchorMin = new Vector2(1f, 0.5f);
            aRt.anchorMax = new Vector2(1f, 0.5f);
            aRt.pivot = new Vector2(1f, 0.5f);
            aRt.anchoredPosition = new Vector2(-4f, 0f);
            aRt.sizeDelta = new Vector2(76f, 20f);

            CargoStackRowView view = go.AddComponent<CargoStackRowView>();
            view.ConfigureReferences(bg, icon, info, actBtn, actLbl);

            return SaveAndReloadPrefab<CargoStackRowView>(go, CargoRowPrefabPath);
        }

        private static QuestRowItemView CreateQuestRowPrefab(PlaceholderPixelArtGenerator.SpriteBundle sprites)
        {
            GameObject go = new GameObject("PF_QuestRow", typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(0f, 43f);

            UnityEngine.UI.Image bg = go.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = sprites.UiCard9Slice;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = new Color(0.19f, 0.22f, 0.28f, 0.96f);

            UnityEngine.UI.Image icon = UiBuilder.CreatePanel("QuestIcon", rt, Color.white,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 3f),
                new Vector2(20f, 20f), new Vector2(0f, 0.5f), raycastTarget: false, sprite: sprites.ResGeneralCrates);
            icon.preserveAspect = true;

            UnityEngine.UI.Text title = UiBuilder.CreateText("TitleText", rt,
                "Valley Supply Run", 10, new Color(0.98f, 0.88f, 0.46f), TextAnchor.UpperLeft, FontStyle.Bold);
            title.rectTransform.offsetMin = new Vector2(30f, 22f);
            title.rectTransform.offsetMax = new Vector2(-72f, -3f);

            UnityEngine.UI.Text details = UiBuilder.CreateText("ObjectiveAndRewardText", rt,
                "Deliveries: 0/32  |  Reward: $65 • 15 XP • +2 Scrap Steel", 9,
                new Color(0.84f, 0.89f, 0.95f), TextAnchor.UpperLeft);
            details.rectTransform.offsetMin = new Vector2(30f, 9f);
            details.rectTransform.offsetMax = new Vector2(-72f, -18f);

            UnityEngine.UI.Image barBg = UiBuilder.CreatePanel("ProgressBarBg", rt,
                new Color(0.08f, 0.10f, 0.13f, 0.95f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, Vector2.zero,
                new Vector2(0.5f, 0f), raycastTarget: false, sprite: sprites.UiWhitePixel);
            barBg.rectTransform.offsetMin = new Vector2(8f, 3f);
            barBg.rectTransform.offsetMax = new Vector2(-72f, 8f);

            RectTransform barFill = UiBuilder.CreatePanel("Fill", barBg.transform,
                new Color(0.28f, 0.72f, 0.42f, 1f),
                new Vector2(0f, 0f), new Vector2(0.25f, 1f), Vector2.zero, Vector2.zero,
                new Vector2(0f, 0.5f), raycastTarget: false, sprite: sprites.UiWhitePixel).rectTransform;

            UnityEngine.UI.Button claimBtn = UiBuilder.CreateButton("ClaimBtn", rt, "0%", 10,
                new Color(0.26f, 0.29f, 0.35f), Color.white, null, out UnityEngine.UI.Text claimLbl,
                bgSprite: sprites.UiButton9Slice, sliced: true);
            RectTransform cRt = claimBtn.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 0.5f);
            cRt.anchorMax = new Vector2(1f, 0.5f);
            cRt.pivot = new Vector2(1f, 0.5f);
            cRt.anchoredPosition = new Vector2(-5f, 0f);
            cRt.sizeDelta = new Vector2(62f, 31f);

            QuestRowItemView view = go.AddComponent<QuestRowItemView>();
            view.ConfigureReferences(bg, icon, title, details, barFill, claimBtn, claimLbl);

            return SaveAndReloadPrefab<QuestRowItemView>(go, QuestRowPrefabPath);
        }

        private static ActionButtonItemView CreateActionButtonPrefab(
            string path, string name, Sprite buttonSprite, Color bgColor, bool includeIconSlot)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(120f, 28f);

            UnityEngine.UI.Image bg = go.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = buttonSprite;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = bgColor;

            UnityEngine.UI.Button btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = bg;

            UnityEngine.UI.Image icon = null;
            if (includeIconSlot)
            {
                icon = UiBuilder.CreatePanel("Icon", rt, Color.white,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(5f, 0f),
                    new Vector2(24f, 14f), new Vector2(0f, 0.5f), raycastTarget: false);
                icon.preserveAspect = true;
            }

            UnityEngine.UI.Text lbl = UiBuilder.CreateText("Label", rt, "Action", 10,
                Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            lbl.rectTransform.offsetMin = new Vector2(includeIconSlot ? 30f : 4f, 2f);
            lbl.rectTransform.offsetMax = new Vector2(-4f, -2f);

            ActionButtonItemView view = go.AddComponent<ActionButtonItemView>();
            view.ConfigureReferences(btn, bg, icon, lbl);

            return SaveAndReloadPrefab<ActionButtonItemView>(go, path);
        }

        // ---- Composite Prefab Builders ----

        private static BottomStripWorldView CreateBottomStripPrefab(
            PlaceholderPixelArtGenerator.SpriteBundle sprites,
            LocomotiveVisualView locoPf,
            WagonVisualView wagonPf,
            StationVisualView stationPf,
            GroundPickupVisualView pickupPf,
            GameBalance balance)
        {
            GameObject go = new GameObject("PF_BottomTrainStrip", typeof(RectTransform));
            RectTransform root = go.GetComponent<RectTransform>();
            root.anchorMin = new Vector2(0f, 0f);
            root.anchorMax = new Vector2(0.77f, 0f);
            root.pivot = new Vector2(0f, 0f);
            root.anchoredPosition = Vector2.zero;
            root.sizeDelta = new Vector2(0f, 230f);
            go.AddComponent<UnityEngine.UI.RectMask2D>();

            // 1. Far Mountains
            RectTransform mountainLayer = UiBuilder.CreateRect("MountainLayer", root,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 52f), new Vector2(0f, 150f), new Vector2(0f, 0f));
            List<RectTransform> mountains = new List<RectTransform>();
            for (int i = 0; i < 9; i++)
            {
                float scale = 0.85f + (i * 19 % 35) / 100f;
                Color tint = i % 2 == 0 ? Color.white : new Color(0.86f, 0.84f, 0.88f, 1f);
                UnityEngine.UI.Image peak = UiBuilder.CreatePanel($"Mountain_{i}", mountainLayer, tint,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(i * 240f, 0f),
                    new Vector2(Mathf.Round(228f * scale), Mathf.Round(132f * scale)),
                    new Vector2(0f, 0f), raycastTarget: false, sprite: sprites.BgMountain);
                mountains.Add(peak.rectTransform);
            }

            // 2. Drifting Clouds
            RectTransform cloudLayer = UiBuilder.CreateRect("CloudLayer", root,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 132f), new Vector2(0f, 80f), new Vector2(0f, 0f));
            List<RectTransform> clouds = new List<RectTransform>();
            for (int i = 0; i < 6; i++)
            {
                UnityEngine.UI.Image cloud = UiBuilder.CreatePanel($"Cloud_{i}", cloudLayer, Color.white,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(i * 340f + 80f, (i % 2) * 18f),
                    new Vector2(136f, 44f), new Vector2(0f, 0f), raycastTarget: false, sprite: sprites.BgCloud);
                clouds.Add(cloud.rectTransform);
            }

            // 3. Pine Forest Layer
            RectTransform treeLayer = UiBuilder.CreateRect("TreeLayer", root,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 52f), new Vector2(0f, 90f), new Vector2(0f, 0f));
            List<RectTransform> trees = new List<RectTransform>();
            for (int i = 0; i < 24; i++)
            {
                float hScale = 0.82f + (i * 13 % 34) / 100f;
                Color tint = i % 3 == 0 ? new Color(0.86f, 0.92f, 0.86f, 1f) : Color.white;
                UnityEngine.UI.Image tree = UiBuilder.CreatePanel($"PineTree_{i}", treeLayer, tint,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(i * 76f, 0f),
                    new Vector2(Mathf.Round(48f * hScale), Mathf.Round(82f * hScale)),
                    new Vector2(0.5f, 0f), raycastTarget: false, sprite: sprites.BgPineTree);
                trees.Add(tree.rectTransform);
            }

            // 4. Station Depot (Nested Prefab Instance!)
            StationVisualView stationInst = InstantiatePrefabComponent(stationPf, root);
            stationInst.name = "StationDepot";
            if (balance != null && balance.starterRouteFrom != null)
                stationInst.ApplyStation(balance.starterRouteFrom, balance.starterRouteFrom.DisplayName.ToUpperInvariant());

            // 5. Ground Bezel, Grass Strip, Ballast, Sleepers & Steel Rail
            UiBuilder.CreatePanel("BottomBar", root, new Color(0.14f, 0.15f, 0.18f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 14f), new Vector2(0f, 0f),
                raycastTarget: true, sprite: sprites.UiWhitePixel);

            UnityEngine.UI.Image grass = UiBuilder.CreatePanel("GrassStrip", root, Color.white,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 14f), new Vector2(0f, 34f), new Vector2(0f, 0f),
                raycastTarget: true, sprite: sprites.BgGrass);
            grass.type = UnityEngine.UI.Image.Type.Tiled;

            UnityEngine.UI.Image ballast = UiBuilder.CreatePanel("Ballast", root, new Color(0.28f, 0.28f, 0.31f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 48f), new Vector2(0f, 10f), new Vector2(0f, 0f),
                raycastTarget: false, sprite: sprites.UiWhitePixel);

            RectTransform sleeperLayer = UiBuilder.CreateRect("SleeperLayer", root,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 50f), new Vector2(0f, 8f), new Vector2(0f, 0f));
            List<RectTransform> sleepers = new List<RectTransform>();
            for (int i = 0; i < 50; i++)
            {
                UnityEngine.UI.Image tie = UiBuilder.CreatePanel($"Tie_{i}", sleeperLayer, Color.white,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(i * 34f, 0f),
                    new Vector2(14f, 6f), new Vector2(0f, 0f), raycastTarget: false, sprite: sprites.BgRailTie);
                sleepers.Add(tie.rectTransform);
            }

            UnityEngine.UI.Image rail = UiBuilder.CreatePanel("SteelRail", root, Color.white,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 56f), new Vector2(0f, 4f), new Vector2(0f, 0f),
                raycastTarget: false, sprite: sprites.BgSteelRail);

            // 6. Trackside Ground Salvage Pickup (Nested Prefab Instance right on the rails!)
            GroundPickupVisualView pickupInst = InstantiatePrefabComponent(pickupPf, root);
            pickupInst.name = "GroundPickup";
            pickupInst.RootRect.anchoredPosition = new Vector2(920f, 56f);
            pickupInst.gameObject.SetActive(false);

            // 7. Train Container with Pre-Placed Starter Locomotive + Starter Wagons (Visible in Edit Mode!)
            RectTransform trainRt = UiBuilder.CreateRect("TrainVisual", root,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(640f, 59f),
                new Vector2(160f, 82f), new Vector2(1f, 0f));

            RectTransform wagonsRt = UiBuilder.CreateRect("WagonsContainer", trainRt,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            LocomotiveVisualView locoInst = InstantiatePrefabComponent(locoPf, trainRt);
            locoInst.name = "Locomotive";
            if (balance != null && balance.starterLocomotive != null)
                locoInst.ApplyDefinition(balance.starterLocomotive);

            List<WagonVisualView> initialWagons = new List<WagonVisualView>();
            if (balance != null && balance.starterWagons != null)
            {
                float cursorRight = -((balance.starterLocomotive != null
                    ? balance.starterLocomotive.VisualSize.x + balance.starterLocomotive.CouplerGap
                    : 142f));

                for (int i = 0; i < balance.starterWagons.Count; i++)
                {
                    WagonDef wDef = balance.starterWagons[i];
                    if (wDef == null) continue;
                    WagonVisualView wInst = InstantiatePrefabComponent(wagonPf, wagonsRt);
                    wInst.name = $"Wagon_{i}_{wDef.Id}";
                    wInst.ApplyDefinition(wDef);
                    wInst.RootRect.anchorMin = new Vector2(1f, 0f);
                    wInst.RootRect.anchorMax = new Vector2(1f, 0f);
                    wInst.RootRect.pivot = new Vector2(1f, 0f);
                    wInst.RootRect.anchoredPosition = new Vector2(cursorRight, 0f);
                    cursorRight -= (wDef.VisualSize.x + wDef.CouplerGap);
                    initialWagons.Add(wInst);
                }
            }

            // 8. Breakdown Warning Banner & Floating Payout Toast
            UnityEngine.UI.Image bdBg = UiBuilder.CreatePanel("BreakdownBanner", root,
                new Color(0.72f, 0.18f, 0.16f, 0.96f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(580f, 158f),
                new Vector2(218f, 26f), new Vector2(0.5f, 0.5f), raycastTarget: false,
                sprite: sprites.UiPanel9Slice, sliced: true);
            UiBuilder.CreateText("Label", bdBg.transform, "BROKEN DOWN — Repair Needed!", 11,
                Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            bdBg.gameObject.SetActive(false);

            UnityEngine.UI.Text toastTxt = UiBuilder.CreateText("PayoutToast", root, "+$42.00", 17,
                new Color(0.45f, 1f, 0.55f), TextAnchor.MiddleCenter, FontStyle.Bold);
            toastTxt.rectTransform.anchorMin = new Vector2(0f, 0f);
            toastTxt.rectTransform.anchorMax = new Vector2(0f, 0f);
            toastTxt.rectTransform.sizeDelta = new Vector2(360f, 32f);
            toastTxt.rectTransform.anchoredPosition = new Vector2(560f, 148f);
            toastTxt.gameObject.SetActive(false);

            BottomStripWorldView stripView = go.AddComponent<BottomStripWorldView>();
            stripView.ConfigureSceneReferences(
                locoPf, wagonPf, trainRt, locoInst, wagonsRt, initialWagons, stationInst,
                bdBg.gameObject, toastTxt, mountains, clouds, trees, sleepers, grass, ballast, rail, pickupInst);

            return SaveAndReloadPrefab<BottomStripWorldView>(go, BottomStripPrefabPath);
        }

        private static MiniMapWidgetView CreateMiniMapPrefab(
            PlaceholderPixelArtGenerator.SpriteBundle sprites,
            MapStationPinView pinPf,
            DefinitionDatabase db)
        {
            GameObject go = new GameObject("PF_MiniMapDevice", typeof(RectTransform));
            RectTransform root = go.GetComponent<RectTransform>();
            root.anchorMin = new Vector2(0.77f, 0f);
            root.anchorMax = new Vector2(1f, 0f);
            root.pivot = new Vector2(1f, 0f);
            root.anchoredPosition = Vector2.zero;
            root.sizeDelta = new Vector2(0f, 305f);

            UnityEngine.UI.Button tabBtn = UiBuilder.CreateButton("TopModeTab", root, "▲  MANAGE  ▲", 12,
                new Color(0.48f, 0.46f, 0.52f), new Color(0.96f, 0.96f, 0.98f),
                null, out UnityEngine.UI.Text tabLbl, bgSprite: sprites.UiButton9Slice, sliced: true);
            RectTransform tabRt = tabBtn.GetComponent<RectTransform>();
            tabRt.anchorMin = new Vector2(0.5f, 1f);
            tabRt.anchorMax = new Vector2(0.5f, 1f);
            tabRt.pivot = new Vector2(0.5f, 1f);
            tabRt.anchoredPosition = Vector2.zero;
            tabRt.sizeDelta = new Vector2(160f, 30f);

            UnityEngine.UI.Image frame = UiBuilder.CreatePanel("DeviceFrame", root, new Color(0.46f, 0.44f, 0.50f),
                new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero,
                sprite: sprites.UiDeviceFrame9Slice, sliced: true);
            frame.rectTransform.offsetMin = Vector2.zero;
            frame.rectTransform.offsetMax = new Vector2(0f, -26f);

            UnityEngine.UI.Image screen = UiBuilder.CreatePanel("MapScreen", frame.transform, new Color(0.56f, 0.67f, 0.36f),
                new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, sprite: sprites.UiWhitePixel);
            screen.rectTransform.offsetMin = new Vector2(16f, 16f);
            screen.rectTransform.offsetMax = new Vector2(-16f, -16f);
            screen.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();

            // Layer 1: Global Map
            RectTransform globalRt = UiBuilder.CreateRect("GlobalLayer", screen.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiBuilder.CreateLine("GlobalLink_1", globalRt, new Vector2(-70f, -15f), new Vector2(35f, 35f), 4f, new Color(0.3f, 0.35f, 0.25f));
            UiBuilder.CreateLine("GlobalLink_2", globalRt, new Vector2(-70f, -15f), new Vector2(75f, -40f), 4f, new Color(0.3f, 0.35f, 0.25f));

            UnityEngine.UI.Button pineBtn = UiBuilder.CreateButton("RegionPineValley", globalRt,
                "Pine Valley\n[Active]", 11, new Color(0.20f, 0.46f, 0.24f), Color.white,
                null, out _, bgSprite: sprites.UiButton9Slice, sliced: true);
            pineBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-70f, -15f);
            pineBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(104f, 44f);

            UnityEngine.UI.Image coldNode = UiBuilder.CreatePanel("RegionFrostpeak", globalRt,
                new Color(0.25f, 0.33f, 0.42f, 0.90f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(35f, 35f), new Vector2(110f, 40f), sprite: sprites.UiCard9Slice, sliced: true);
            UiBuilder.CreateText("Label", coldNode.transform, "Frostpeak\n[Cold • Locked]", 10, new Color(0.8f, 0.88f, 0.96f), TextAnchor.MiddleCenter);

            UnityEngine.UI.Image hotNode = UiBuilder.CreatePanel("RegionSunscorch", globalRt,
                new Color(0.48f, 0.31f, 0.20f, 0.90f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(75f, -40f), new Vector2(110f, 40f), sprite: sprites.UiCard9Slice, sliced: true);
            UiBuilder.CreateText("Label", hotNode.transform, "Sunscorch\n[Hot • Locked]", 10, new Color(0.96f, 0.86f, 0.75f), TextAnchor.MiddleCenter);
            globalRt.gameObject.SetActive(false);

            // Layer 2: Region Map (Active by default in Scene View with pre-placed Tracks & City Pins!)
            RectTransform regionRt = UiBuilder.CreateRect("RegionLayer", screen.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UnityEngine.UI.Image regionBg = UiBuilder.CreatePanel("RegionTerrainBg", regionRt, Color.white,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, raycastTarget: false, sprite: sprites.MapPineValleyBg);

            RectTransform tracksRt = UiBuilder.CreateRect("TracksContainer", regionRt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            RectTransform highlightsRt = UiBuilder.CreateRect("RouteHighlights", regionRt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            RectTransform stationsRt = UiBuilder.CreateRect("StationsContainer", regionRt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            List<MapStationPinView> preplacedPins = new List<MapStationPinView>();
            if (db != null)
            {
                foreach (TrackDef t in db.All<TrackDef>())
                {
                    if (t.StationA == null || t.StationB == null) continue;
                    Color lc = t.Scenic ? new Color(0.24f, 0.48f, 0.30f) : new Color(0.32f, 0.27f, 0.24f);
                    RectTransform line = UiBuilder.CreateLine($"Track_{t.Id}", tracksRt,
                        t.StationA.MapPosition, t.StationB.MapPosition, t.MapLineThickness, lc);
                    line.GetComponent<UnityEngine.UI.Image>().sprite = sprites.UiWhitePixel;
                }

                foreach (StationDef st in db.All<StationDef>())
                {
                    MapStationPinView pinInst = InstantiatePrefabComponent(pinPf, stationsRt);
                    pinInst.name = $"Pin_{st.Id}";
                    pinInst.PinRect.anchoredPosition = st.MapPosition;
                    pinInst.ConfigureReferences(st, pinInst.PinRect, pinInst.PinButton, pinInst.PinIconImage, pinInst.CityNameLabel);
                    pinInst.Bind(st, 0, null);
                    preplacedPins.Add(pinInst);
                }
            }

            UnityEngine.UI.Image markerImg = UiBuilder.CreatePanel("TrainMarker", regionRt, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-108f, -34f),
                new Vector2(22f, 15f), raycastTarget: false, sprite: sprites.MapTrainMarker);

            // Layer 3: Close-Up Telemetry
            RectTransform closeRt = UiBuilder.CreateRect("CloseUpLayer", screen.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UnityEngine.UI.Image card = UiBuilder.CreatePanel("TelemetryCard", closeRt,
                new Color(0.16f, 0.22f, 0.15f, 0.92f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                sprite: sprites.UiCard9Slice, sliced: true);
            card.rectTransform.offsetMin = new Vector2(12f, 12f);
            card.rectTransform.offsetMax = new Vector2(-46f, -38f);

            UnityEngine.UI.Text closeTxt = UiBuilder.CreateText("TelemetryText", card.transform,
                "Train 1 — Live Telemetry", 11, new Color(0.92f, 0.97f, 0.88f), TextAnchor.UpperLeft);
            closeTxt.rectTransform.offsetMin = new Vector2(10f, 26f);
            closeTxt.rectTransform.offsetMax = new Vector2(-10f, -8f);

            UnityEngine.UI.Image barBg = UiBuilder.CreatePanel("ProgressBarBg", card.transform,
                new Color(0.08f, 0.11f, 0.08f), new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 10f), new Vector2(-20f, 10f), new Vector2(0.5f, 0f), sprite: sprites.UiWhitePixel);
            RectTransform closeBarFill = UiBuilder.CreatePanel("Fill", barBg.transform,
                new Color(0.92f, 0.74f, 0.24f), new Vector2(0f, 0f), new Vector2(0.5f, 1f),
                Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f), sprite: sprites.UiWhitePixel).rectTransform;
            closeRt.gameObject.SetActive(false);

            // Overlay Badge & +/- Zoom Buttons
            UnityEngine.UI.Image titleBadge = UiBuilder.CreatePanel("ZoomBadge", screen.transform,
                new Color(0.14f, 0.18f, 0.13f, 0.85f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(8f, -8f), new Vector2(182f, 22f), new Vector2(0f, 1f),
                sprite: sprites.UiCard9Slice, sliced: true);
            UnityEngine.UI.Text zoomLbl = UiBuilder.CreateText("ZoomLabel", titleBadge.transform, "PINE VALLEY • W.LV 0 (2/3)", 11,
                new Color(0.92f, 0.96f, 0.85f), TextAnchor.MiddleCenter, FontStyle.Bold);

            UnityEngine.UI.Button plusBtn = UiBuilder.CreateButton("ZoomInButton", screen.transform, "+", 18,
                new Color(0.22f, 0.28f, 0.18f, 0.94f), new Color(0.92f, 0.97f, 0.86f),
                null, out _, bgSprite: sprites.UiButton9Slice, sliced: true);
            RectTransform plusRt = plusBtn.GetComponent<RectTransform>();
            plusRt.anchorMin = new Vector2(1f, 1f);
            plusRt.anchorMax = new Vector2(1f, 1f);
            plusRt.pivot = new Vector2(1f, 1f);
            plusRt.anchoredPosition = new Vector2(-8f, -8f);
            plusRt.sizeDelta = new Vector2(30f, 30f);

            UnityEngine.UI.Button minusBtn = UiBuilder.CreateButton("ZoomOutButton", screen.transform, "-", 18,
                new Color(0.22f, 0.28f, 0.18f, 0.94f), new Color(0.92f, 0.97f, 0.86f),
                null, out _, bgSprite: sprites.UiButton9Slice, sliced: true);
            RectTransform minusRt = minusBtn.GetComponent<RectTransform>();
            minusRt.anchorMin = new Vector2(1f, 1f);
            minusRt.anchorMax = new Vector2(1f, 1f);
            minusRt.pivot = new Vector2(1f, 1f);
            minusRt.anchoredPosition = new Vector2(-8f, -42f);
            minusRt.sizeDelta = new Vector2(30f, 30f);

            MiniMapWidgetView view = go.AddComponent<MiniMapWidgetView>();
            view.ConfigureSceneReferences(
                pinPf, sprites.UiWhitePixel, tabBtn, tabLbl, frame, screen, titleBadge, zoomLbl,
                plusBtn, minusBtn, globalRt.gameObject, pineBtn, regionRt, regionBg,
                tracksRt, highlightsRt, stationsRt, preplacedPins, markerImg.rectTransform, markerImg,
                closeRt.gameObject, closeTxt, closeBarFill);

            return SaveAndReloadPrefab<MiniMapWidgetView>(go, MiniMapPrefabPath);
        }

        private static GameObject CreateCompactPillPrefab(PlaceholderPixelArtGenerator.SpriteBundle sprites)
        {
            UnityEngine.UI.Image pill = UiBuilder.CreatePanel("PF_CompactHudPill", null,
                new Color(0.14f, 0.16f, 0.21f, 0.95f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(12f, 236f),
                new Vector2(960f, 34f), new Vector2(0f, 0f),
                sprite: sprites.UiPanel9Slice, sliced: true);

            UnityEngine.UI.Text moneyTxt = UiBuilder.CreateText("MoneyText", pill.transform, "$25.00  (+$180/m)", 13,
                new Color(0.98f, 0.86f, 0.38f), TextAnchor.MiddleLeft, FontStyle.Bold);
            moneyTxt.rectTransform.anchorMin = new Vector2(0f, 0f);
            moneyTxt.rectTransform.anchorMax = new Vector2(0f, 1f);
            moneyTxt.rectTransform.pivot = new Vector2(0f, 0.5f);
            moneyTxt.rectTransform.anchoredPosition = new Vector2(12f, 0f);
            moneyTxt.rectTransform.sizeDelta = new Vector2(190f, 0f);

            UnityEngine.UI.Text statusTxt = UiBuilder.CreateText("StatusText", pill.transform,
                "Oakridge → Lakeside • 14.0 u/s", 12, new Color(0.84f, 0.88f, 0.94f), TextAnchor.MiddleLeft);
            statusTxt.rectTransform.anchorMin = new Vector2(0f, 0f);
            statusTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            statusTxt.rectTransform.offsetMin = new Vector2(206f, 0f);
            statusTxt.rectTransform.offsetMax = new Vector2(-496f, 0f);

            UnityEngine.UI.Text cargoTxt = UiBuilder.CreateText("CargoText", pill.transform, "Cargo 16/16", 11,
                new Color(0.76f, 0.88f, 0.96f), TextAnchor.MiddleRight, FontStyle.Bold);
            cargoTxt.rectTransform.anchorMin = new Vector2(1f, 0f);
            cargoTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            cargoTxt.rectTransform.pivot = new Vector2(1f, 0.5f);
            cargoTxt.rectTransform.anchoredPosition = new Vector2(-390f, 0f);
            cargoTxt.rectTransform.sizeDelta = new Vector2(102f, 0f);

            UnityEngine.UI.Button cargoAlertBtn = UiBuilder.CreateButton("CargoOrAlertBtn", pill.transform,
                "Cargo & Quests", 10, new Color(0.24f, 0.34f, 0.46f), Color.white, null, out _,
                bgSprite: sprites.UiButton9Slice, sliced: true);
            RectTransform caRt = cargoAlertBtn.GetComponent<RectTransform>();
            caRt.anchorMin = new Vector2(1f, 0.5f);
            caRt.anchorMax = new Vector2(1f, 0.5f);
            caRt.pivot = new Vector2(1f, 0.5f);
            caRt.anchoredPosition = new Vector2(-282f, 0f);
            caRt.sizeDelta = new Vector2(104f, 24f);

            UnityEngine.UI.Text condTxt = UiBuilder.CreateText("ConditionText", pill.transform, "Cond 100%", 11,
                new Color(0.55f, 0.94f, 0.62f), TextAnchor.MiddleRight, FontStyle.Bold);
            condTxt.rectTransform.anchorMin = new Vector2(1f, 0f);
            condTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            condTxt.rectTransform.pivot = new Vector2(1f, 0.5f);
            condTxt.rectTransform.anchoredPosition = new Vector2(-192f, 0f);
            condTxt.rectTransform.sizeDelta = new Vector2(86f, 0f);

            UnityEngine.UI.Button qrBtn = UiBuilder.CreateButton("QuickRepairBtn", pill.transform,
                "Fix $9", 10, new Color(0.72f, 0.36f, 0.16f), Color.white, null, out _,
                bgSprite: sprites.UiButton9Slice, sliced: true);
            RectTransform qrRt = qrBtn.GetComponent<RectTransform>();
            qrRt.anchorMin = new Vector2(1f, 0.5f);
            qrRt.anchorMax = new Vector2(1f, 0.5f);
            qrRt.pivot = new Vector2(1f, 0.5f);
            qrRt.anchoredPosition = new Vector2(-104f, 0f);
            qrRt.sizeDelta = new Vector2(84f, 24f);

            UnityEngine.UI.Button manageBtn = UiBuilder.CreateButton("ToggleManageBtn", pill.transform,
                "▲ Manage", 11, new Color(0.24f, 0.42f, 0.62f), Color.white, null, out _,
                bgSprite: sprites.UiButton9Slice, sliced: true);
            RectTransform btnRt = manageBtn.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(1f, 0.5f);
            btnRt.anchorMax = new Vector2(1f, 0.5f);
            btnRt.pivot = new Vector2(1f, 0.5f);
            btnRt.anchoredPosition = new Vector2(-6f, 0f);
            btnRt.sizeDelta = new Vector2(94f, 24f);

            return SaveAndReloadPrefabObject(pill.gameObject, CompactPillPrefabPath);
        }

        private static GameObject CreateManagementDrawerPrefab(
            PlaceholderPixelArtGenerator.SpriteBundle sprites,
            ActionButtonItemView shopBtnPf,
            ActionButtonItemView stopBtnPf,
            WagonRowItemView rowPf,
            CargoStackRowView cargoRowPf,
            QuestRowItemView questRowPf,
            DefinitionDatabase db,
            GameBalance balance)
        {
            UnityEngine.UI.Image drawerBg = UiBuilder.CreatePanel("PF_FullManagementDrawer", null,
                new Color(0.11f, 0.13f, 0.17f, 0.97f),
                new Vector2(0f, 0f), new Vector2(0.77f, 0f), new Vector2(0f, 230f),
                new Vector2(-8f, 282f), new Vector2(0f, 0f),
                sprite: sprites.UiPanel9Slice, sliced: true);

            // Top Tab Switcher Bar (24px tall)
            RectTransform tabBar = UiBuilder.CreateRect("TabBar", drawerBg.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -5f),
                new Vector2(-16f, 24f), new Vector2(0.5f, 1f));

            PlaceRowButton(UiBuilder.CreateButton("FleetTabBtn", tabBar,
                "1. FLEET, MAINTENANCE & ROUTES", 10,
                new Color(0.24f, 0.46f, 0.64f, 1f), Color.white, null, out _,
                bgSprite: sprites.UiButton9Slice, sliced: true), 0f, 0.495f);

            PlaceRowButton(UiBuilder.CreateButton("CargoQuestsTabBtn", tabBar,
                "2. CARGO, STORAGE & QUESTS", 10,
                new Color(0.18f, 0.21f, 0.26f, 1f), Color.white, null, out _,
                bgSprite: sprites.UiButton9Slice, sliced: true), 0.505f, 1f);

            // =========================================================================
            // TAB 1: FLEET, MAINTENANCE & ROUTES
            // =========================================================================
            RectTransform fleetTab = UiBuilder.CreateRect("FleetTabContent", drawerBg.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            fleetTab.offsetMin = new Vector2(0f, 0f);
            fleetTab.offsetMax = new Vector2(0f, -30f);

            // Column 1: Locomotive, Set Wall & Maintenance
            RectTransform col1 = CreateDrawerCard("LocomotiveCard", fleetTab, 0.008f, 0.315f, sprites.UiCard9Slice);
            UnityEngine.UI.Text lHdr = UiBuilder.CreateText("Header", col1, "TRAIN 1 — Red Tank Engine Lv.0/6", 12,
                new Color(0.98f, 0.84f, 0.40f), TextAnchor.UpperLeft, FontStyle.Bold);
            lHdr.rectTransform.offsetMin = new Vector2(10f, 10f);
            lHdr.rectTransform.offsetMax = new Vector2(-10f, -6f);

            UnityEngine.UI.Image wallBg = UiBuilder.CreatePanel("SetWallBanner", col1,
                new Color(0.20f, 0.24f, 0.30f, 0.95f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -26f),
                new Vector2(-16f, 28f), new Vector2(0.5f, 1f),
                sprite: sprites.UiCard9Slice, sliced: true);
            UnityEngine.UI.Text wallTxt = UiBuilder.CreateText("Text", wallBg.transform,
                "Rusty Steam Set Tier 1 • Upgrade cap Lv.6", 10, new Color(0.86f, 0.92f, 0.98f), TextAnchor.MiddleLeft);
            wallTxt.rectTransform.offsetMin = new Vector2(6f, 1f);
            wallTxt.rectTransform.offsetMax = new Vector2(-6f, -1f);

            UnityEngine.UI.Text lStats = UiBuilder.CreateText("Stats", col1,
                "Speed: 14.0 u/s (base 14.0)  Trips: 0\nPassengers: 14 (x1.00)  Cargo: 16.0/16\nGross: +$180/m   Wear: -$8/m   Last: +$0",
                11, new Color(0.86f, 0.90f, 0.95f), TextAnchor.UpperLeft);
            lStats.rectTransform.offsetMin = new Vector2(10f, 94f);
            lStats.rectTransform.offsetMax = new Vector2(-10f, -58f);

            UnityEngine.UI.Image condBg = UiBuilder.CreatePanel("ConditionBarBg", col1,
                new Color(0.09f, 0.11f, 0.14f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 70f),
                new Vector2(-16f, 18f), new Vector2(0.5f, 0f), sprite: sprites.UiWhitePixel);
            UiBuilder.CreatePanel("Fill", condBg.transform,
                new Color(0.26f, 0.66f, 0.38f),
                new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f),
                sprite: sprites.UiWhitePixel);
            UiBuilder.CreateText("Label", condBg.transform, "Condition: 100%", 10,
                Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);

            RectTransform maintRow = UiBuilder.CreateRect("MaintRow", col1,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 40f),
                new Vector2(-16f, 26f), new Vector2(0.5f, 0f));

            PlaceRowButton(UiBuilder.CreateButton("RepairBtn", maintRow, "Condition OK", 10,
                new Color(0.62f, 0.34f, 0.16f), Color.white, null, out _, bgSprite: sprites.UiButton9Slice, sliced: true), 0f, 0.32f);
            PlaceRowButton(UiBuilder.CreateButton("OverhaulBtn", maintRow, "Check-Up $34", 10,
                new Color(0.24f, 0.44f, 0.58f), Color.white, null, out _, bgSprite: sprites.UiButton9Slice, sliced: true), 0.33f, 0.68f);
            PlaceRowButton(UiBuilder.CreateButton("AutoRepairBtn", maintRow, "Auto @50%: OFF", 10,
                new Color(0.28f, 0.31f, 0.38f), Color.white, null, out _, bgSprite: sprites.UiButton9Slice, sliced: true), 0.69f, 1f);

            UnityEngine.UI.Button upLocoBtn = UiBuilder.CreateButton("UpgradeLocoBtn", col1, "Upgrade Locomotive ($45)", 11,
                new Color(0.22f, 0.50f, 0.30f), Color.white, null, out _, bgSprite: sprites.UiButton9Slice, sliced: true);
            RectTransform upRt = upLocoBtn.GetComponent<RectTransform>();
            upRt.anchorMin = new Vector2(0f, 0f);
            upRt.anchorMax = new Vector2(1f, 0f);
            upRt.pivot = new Vector2(0.5f, 0f);
            upRt.anchoredPosition = new Vector2(0f, 8f);
            upRt.sizeDelta = new Vector2(-16f, 28f);

            // Column 2: Wagons & Shop
            RectTransform col2 = CreateDrawerCard("WagonsCard", fleetTab, 0.322f, 0.662f, sprites.UiCard9Slice);
            UnityEngine.UI.Text wHdr = UiBuilder.CreateText("Header", col2, "WAGONS (2 / 4 SLOTS)", 12,
                new Color(0.98f, 0.84f, 0.40f), TextAnchor.UpperLeft, FontStyle.Bold);
            wHdr.rectTransform.offsetMin = new Vector2(10f, 10f);
            wHdr.rectTransform.offsetMax = new Vector2(-10f, -6f);

            RectTransform wList = UiBuilder.CreateRect("AttachedWagons", col2, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            wList.offsetMin = new Vector2(8f, 44f);
            wList.offsetMax = new Vector2(-8f, -28f);

            if (balance != null && balance.starterWagons != null && rowPf != null)
            {
                for (int i = 0; i < balance.starterWagons.Count; i++)
                {
                    WagonDef wd = balance.starterWagons[i];
                    if (wd == null) continue;
                    WagonRowItemView previewRow = InstantiatePrefabComponent(rowPf, wList);
                    previewRow.name = $"PreviewWagonRow_{i}";
                    previewRow.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -i * 34f);
                    previewRow.Bind($"{i + 1}. {wd.DisplayName} Lv.0/6", wd.SideViewSprite, wd.VisualTint,
                        $"Up ${wd.UpgradeCost.MoneyCostAt(0)}", true, null, $"Sell +${wd.CraftMoney * 0.5:0}", null);
                }
            }

            RectTransform shopRow = UiBuilder.CreateRect("WagonShopRow", col2,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 8f), new Vector2(-16f, 30f), new Vector2(0.5f, 0f));

            if (db != null && shopBtnPf != null)
            {
                List<WagonDef> allWagons = new List<WagonDef>(db.All<WagonDef>());
                float count = Mathf.Max(1, allWagons.Count);
                for (int i = 0; i < allWagons.Count; i++)
                {
                    WagonDef wd = allWagons[i];
                    ActionButtonItemView bInst = InstantiatePrefabComponent(shopBtnPf, shopRow);
                    bInst.name = $"PreviewBuy_{wd.Id}";
                    bInst.Bind($"+ {wd.DisplayName} (${wd.CraftMoney:0})", wd.SideViewSprite, null);
                    RectTransform bRt = bInst.GetComponent<RectTransform>();
                    bRt.anchorMin = new Vector2(i / count, 0f);
                    bRt.anchorMax = new Vector2((i + 1) / count, 1f);
                    bRt.offsetMin = new Vector2(2f, 0f);
                    bRt.offsetMax = new Vector2(-2f, 0f);
                }
            }

            // Column 3: Welfare, Route Editor & Dev Controls
            RectTransform col3 = CreateDrawerCard("RouteAndDevCard", fleetTab, 0.669f, 0.992f, sprites.UiCard9Slice);
            UnityEngine.UI.Text rHdr = UiBuilder.CreateText("Header", col3, "WELFARE, ROUTE & TEST", 12,
                new Color(0.98f, 0.84f, 0.40f), TextAnchor.UpperLeft, FontStyle.Bold);
            rHdr.rectTransform.offsetMin = new Vector2(10f, 10f);
            rHdr.rectTransform.offsetMax = new Vector2(-10f, -6f);

            UnityEngine.UI.Text welfTxt = UiBuilder.CreateText("WelfareStatus", col3,
                "Pine Valley: Welfare Lv.0 (Rail Lv.0) • Cargo 0/200", 11,
                new Color(0.62f, 0.88f, 1.0f), TextAnchor.UpperLeft, FontStyle.Bold);
            welfTxt.rectTransform.offsetMin = new Vector2(10f, 10f);
            welfTxt.rectTransform.offsetMax = new Vector2(-10f, -26f);

            UnityEngine.UI.Text actTxt = UiBuilder.CreateText("ActiveRoute", col3, "Active: Oakridge ↔ Lakeside", 11,
                new Color(0.78f, 0.94f, 0.80f), TextAnchor.UpperLeft);
            actTxt.rectTransform.offsetMin = new Vector2(10f, 10f);
            actTxt.rectTransform.offsetMax = new Vector2(-10f, -45f);

            UnityEngine.UI.Text dftTxt = UiBuilder.CreateText("DraftRoute", col3, "Draft: (click map pins or +Station)", 11,
                new Color(0.88f, 0.90f, 0.95f), TextAnchor.UpperLeft);
            dftTxt.rectTransform.offsetMin = new Vector2(10f, 10f);
            dftTxt.rectTransform.offsetMax = new Vector2(-10f, -63f);

            RectTransform stRow = UiBuilder.CreateRect("StationButtons", col3,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -84f), new Vector2(-16f, 25f), new Vector2(0.5f, 1f));
            if (db != null && stopBtnPf != null)
            {
                List<StationDef> stations = new List<StationDef>(db.All<StationDef>());
                float n = Mathf.Max(1, stations.Count);
                for (int i = 0; i < stations.Count; i++)
                {
                    StationDef st = stations[i];
                    ActionButtonItemView sInst = InstantiatePrefabComponent(stopBtnPf, stRow);
                    sInst.name = $"PreviewStop_{st.Id}";
                    sInst.Bind($"+{st.DisplayName.Split(' ')[0]}", null, null);
                    RectTransform sRt = sInst.GetComponent<RectTransform>();
                    sRt.anchorMin = new Vector2(i / n, 0f);
                    sRt.anchorMax = new Vector2((i + 1) / n, 1f);
                    sRt.offsetMin = new Vector2(2f, 0f);
                    sRt.offsetMax = new Vector2(-2f, 0f);
                }
            }

            RectTransform actRow = UiBuilder.CreateRect("RouteActions", col3,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -113f), new Vector2(-16f, 25f), new Vector2(0.5f, 1f));
            PlaceRowButton(UiBuilder.CreateButton("ModeBtn", actRow, "Mode: Ping-Pong ↔", 10,
                new Color(0.32f, 0.34f, 0.44f), Color.white, null, out _, bgSprite: sprites.UiButton9Slice, sliced: true), 0f, 0.44f);
            PlaceRowButton(UiBuilder.CreateButton("ApplyRouteBtn", actRow, "Apply Route", 10,
                new Color(0.22f, 0.50f, 0.30f), Color.white, null, out _, bgSprite: sprites.UiButton9Slice, sliced: true), 0.45f, 0.78f);
            PlaceRowButton(UiBuilder.CreateButton("ClearRouteBtn", actRow, "Clear", 10,
                new Color(0.48f, 0.25f, 0.25f), Color.white, null, out _, bgSprite: sprites.UiButton9Slice, sliced: true), 0.79f, 1f);

            UnityEngine.UI.Text fbTxt = UiBuilder.CreateText("Feedback", col3,
                "Tip: Click trackside salvage crates on the rails! Store materials at stops.", 10,
                new Color(0.95f, 0.78f, 0.42f), TextAnchor.MiddleLeft);
            fbTxt.rectTransform.anchorMin = new Vector2(0f, 0f);
            fbTxt.rectTransform.anchorMax = new Vector2(1f, 0f);
            fbTxt.rectTransform.pivot = new Vector2(0.5f, 0f);
            fbTxt.rectTransform.anchoredPosition = new Vector2(0f, 38f);
            fbTxt.rectTransform.sizeDelta = new Vector2(-20f, 26f);

            RectTransform devRow = UiBuilder.CreateRect("DevRow", col3,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 8f), new Vector2(-16f, 26f), new Vector2(0.5f, 0f));
            PlaceRowButton(UiBuilder.CreateButton("SpeedBtn", devRow, "Speed: 1x", 10,
                new Color(0.28f, 0.32f, 0.40f), Color.white, null, out _, bgSprite: sprites.UiButton9Slice, sliced: true), 0f, 0.27f);
            PlaceRowButton(UiBuilder.CreateButton("OfflineBtn", devRow, "+1h Offline", 10,
                new Color(0.28f, 0.32f, 0.40f), Color.white, null, out _, bgSprite: sprites.UiButton9Slice, sliced: true), 0.28f, 0.55f);
            PlaceRowButton(UiBuilder.CreateButton("BgBtn", devRow, "Sky / Alpha", 10,
                new Color(0.28f, 0.32f, 0.40f), Color.white, null, out _, bgSprite: sprites.UiButton9Slice, sliced: true), 0.56f, 0.81f);
            PlaceRowButton(UiBuilder.CreateButton("SaveBtn", devRow, "Save", 10,
                new Color(0.28f, 0.32f, 0.40f), Color.white, null, out _, bgSprite: sprites.UiButton9Slice, sliced: true), 0.82f, 1f);

            // =========================================================================
            // TAB 2: CARGO HOLD (+OVERLOAD), UNIVERSAL STORAGE & CONTRACTS / QUESTS
            // =========================================================================
            RectTransform cargoTab = UiBuilder.CreateRect("CargoQuestsTabContent", drawerBg.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            cargoTab.offsetMin = new Vector2(0f, 0f);
            cargoTab.offsetMax = new Vector2(0f, -30f);

            // Tab 2 Column 1: Train Cargo Hold & +10% Overload Bar
            RectTransform cCol1 = CreateDrawerCard("TrainCargoCard", cargoTab, 0.008f, 0.335f, sprites.UiCard9Slice);
            UnityEngine.UI.Text tcHdr = UiBuilder.CreateText("Header", cCol1, "TRAIN 1 CARGO HOLD", 12,
                new Color(0.98f, 0.84f, 0.40f), TextAnchor.UpperLeft, FontStyle.Bold);
            tcHdr.rectTransform.offsetMin = new Vector2(10f, 10f);
            tcHdr.rectTransform.offsetMax = new Vector2(-10f, -6f);

            UnityEngine.UI.Text dockBadge = UiBuilder.CreateText("DockTransferBadge", cCol1,
                "● DOCKED @ OAKRIDGE (Transfers Open)", 10,
                new Color(0.55f, 0.94f, 0.62f), TextAnchor.UpperLeft, FontStyle.Bold);
            dockBadge.rectTransform.offsetMin = new Vector2(10f, 10f);
            dockBadge.rectTransform.offsetMax = new Vector2(-10f, -24f);

            UnityEngine.UI.Image weightBarBg = UiBuilder.CreatePanel("WeightBarBg", cCol1,
                new Color(0.08f, 0.10f, 0.13f, 0.98f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -41f),
                new Vector2(-16f, 18f), new Vector2(0.5f, 1f), sprite: sprites.UiWhitePixel);

            UiBuilder.CreatePanel("DeliveriesFill", weightBarBg.transform,
                new Color(0.24f, 0.56f, 0.80f, 1f),
                new Vector2(0f, 0f), new Vector2(0.909f, 1f), Vector2.zero, Vector2.zero,
                new Vector2(0f, 0.5f), raycastTarget: false, sprite: sprites.UiWhitePixel);

            UiBuilder.CreatePanel("MaterialsFill", weightBarBg.transform,
                new Color(0.84f, 0.62f, 0.22f, 1f),
                new Vector2(0.909f, 0f), new Vector2(0.909f, 1f), Vector2.zero, Vector2.zero,
                new Vector2(0f, 0.5f), raycastTarget: false, sprite: sprites.UiWhitePixel);

            UiBuilder.CreatePanel("OverloadFill", weightBarBg.transform,
                new Color(0.88f, 0.30f, 0.20f, 1f),
                new Vector2(0.909f, 0f), new Vector2(0.909f, 1f), Vector2.zero, Vector2.zero,
                new Vector2(0f, 0.5f), raycastTarget: false, sprite: sprites.UiWhitePixel);

            UiBuilder.CreatePanel("NormalCapTick", weightBarBg.transform,
                new Color(0.95f, 0.95f, 0.98f, 0.85f),
                new Vector2(0.909f, 0f), new Vector2(0.909f, 1f), Vector2.zero, new Vector2(2f, 0f),
                new Vector2(0.5f, 0.5f), raycastTarget: false, sprite: sprites.UiWhitePixel);

            UiBuilder.CreateText("Label", weightBarBg.transform,
                "Weight: 16.0 / 16.0 (+10% max 17.6) • Deliv 16 / Mat 0", 9,
                Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);

            RectTransform trainCargoRows = UiBuilder.CreateRect("TrainCargoRows", cCol1,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            trainCargoRows.offsetMin = new Vector2(8f, 38f);
            trainCargoRows.offsetMax = new Vector2(-8f, -63f);

            if (cargoRowPf != null)
            {
                CargoStackRowView previewCargo = InstantiatePrefabComponent(cargoRowPf, trainCargoRows);
                previewCargo.name = "PreviewCargoRow_0";
                previewCargo.GetComponent<RectTransform>().anchoredPosition = Vector2.zero;
                previewCargo.Bind("Resin Lumber x16  [16 wt • Delivery]", sprites.ResResinLumber, Color.white,
                    new Color(0.19f, 0.25f, 0.31f, 0.96f), showAction: false, actionText: "", actionInteractable: false, onAction: null);
            }

            RectTransform cargoActionsRow = UiBuilder.CreateRect("CargoActionsRow", cCol1,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 7f),
                new Vector2(-16f, 26f), new Vector2(0.5f, 0f));

            PlaceRowButton(UiBuilder.CreateButton("StoreAllMaterialsBtn", cargoActionsRow, "Store Mats Now", 10,
                new Color(0.24f, 0.44f, 0.58f), Color.white, null, out _,
                bgSprite: sprites.UiButton9Slice, sliced: true), 0f, 0.49f);

            PlaceRowButton(UiBuilder.CreateButton("AutoStoreBtn", cargoActionsRow, "Auto-Store: OFF", 10,
                new Color(0.28f, 0.31f, 0.38f), Color.white, null, out _,
                bgSprite: sprites.UiButton9Slice, sliced: true), 0.51f, 1f);

            // Tab 2 Column 2: Station Universal Storage & Trackside Salvage Button
            RectTransform cCol2 = CreateDrawerCard("UniversalStorageCard", cargoTab, 0.342f, 0.655f, sprites.UiCard9Slice);
            UnityEngine.UI.Text uHdr = UiBuilder.CreateText("Header", cCol2, "UNIVERSAL STORAGE (AT STOPS)", 12,
                new Color(0.98f, 0.84f, 0.40f), TextAnchor.UpperLeft, FontStyle.Bold);
            uHdr.rectTransform.offsetMin = new Vector2(10f, 10f);
            uHdr.rectTransform.offsetMax = new Vector2(-10f, -6f);

            RectTransform univRows = UiBuilder.CreateRect("UniversalRows", cCol2,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            univRows.offsetMin = new Vector2(8f, 38f);
            univRows.offsetMax = new Vector2(-8f, -28f);

            UnityEngine.UI.Text emptyHint = UiBuilder.CreateText("EmptyHintText", cCol2,
                "Universal Storage is empty.\n\nSalvage Scrap Steel & Brass Gears from trackside crates, random travel events, or contracts, then Store them when docked to free delivery capacity!",
                10, new Color(0.76f, 0.82f, 0.88f), TextAnchor.UpperLeft);
            emptyHint.rectTransform.offsetMin = new Vector2(12f, 42f);
            emptyHint.rectTransform.offsetMax = new Vector2(-12f, -32f);

            UnityEngine.UI.Button grabBtn = UiBuilder.CreateButton("GrabTracksideBtn", cCol2,
                "Scanning rails for trackside salvage crates...", 10,
                new Color(0.22f, 0.25f, 0.30f), Color.white, null, out _,
                bgSprite: sprites.UiButton9Slice, sliced: true);
            RectTransform grabRt = grabBtn.GetComponent<RectTransform>();
            grabRt.anchorMin = new Vector2(0f, 0f);
            grabRt.anchorMax = new Vector2(1f, 0f);
            grabRt.pivot = new Vector2(0.5f, 0f);
            grabRt.anchoredPosition = new Vector2(0f, 7f);
            grabRt.sizeDelta = new Vector2(-16f, 26f);

            // Tab 2 Column 3: Active Contracts / Quests & Random Travel Events
            RectTransform cCol3 = CreateDrawerCard("QuestsAndEventsCard", cargoTab, 0.662f, 0.992f, sprites.UiCard9Slice);
            UnityEngine.UI.Text qHdr = UiBuilder.CreateText("Header", cCol3, "CONTRACTS & ENCOUNTERS  (XP: 0)", 12,
                new Color(0.98f, 0.84f, 0.40f), TextAnchor.UpperLeft, FontStyle.Bold);
            qHdr.rectTransform.offsetMin = new Vector2(10f, 10f);
            qHdr.rectTransform.offsetMax = new Vector2(-10f, -6f);

            UnityEngine.UI.Image evPanel = UiBuilder.CreatePanel("TravelEventPanel", cCol3,
                new Color(0.28f, 0.21f, 0.12f, 0.97f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -25f),
                new Vector2(-16f, 60f), new Vector2(0.5f, 1f),
                sprite: sprites.UiCard9Slice, sliced: true);

            UnityEngine.UI.Text evPrompt = UiBuilder.CreateText("PromptText", evPanel.transform,
                "★ Abandoned Siding (30s): Rusted boiler plates beside the ballast.", 9,
                new Color(1.00f, 0.92f, 0.72f), TextAnchor.UpperLeft, FontStyle.Bold);
            evPrompt.rectTransform.offsetMin = new Vector2(6f, 27f);
            evPrompt.rectTransform.offsetMax = new Vector2(-6f, -3f);

            UnityEngine.UI.Button evABtn = UiBuilder.CreateButton("ChoiceABtn", evPanel.transform,
                "Pry Loose Steel (-4% Cond)", 9,
                new Color(0.68f, 0.42f, 0.14f), Color.white, null, out _,
                bgSprite: sprites.UiButton9Slice, sliced: true);
            RectTransform evARt = evABtn.GetComponent<RectTransform>();
            evARt.anchorMin = new Vector2(0.02f, 0f);
            evARt.anchorMax = new Vector2(0.53f, 0f);
            evARt.pivot = new Vector2(0.5f, 0f);
            evARt.anchoredPosition = new Vector2(0f, 4f);
            evARt.sizeDelta = new Vector2(0f, 21f);

            UnityEngine.UI.Button evBBtn = UiBuilder.CreateButton("ChoiceBBtn", evPanel.transform,
                "Keep Rolling (+$8)", 9,
                new Color(0.24f, 0.42f, 0.32f), Color.white, null, out _,
                bgSprite: sprites.UiButton9Slice, sliced: true);
            RectTransform evBRt = evBBtn.GetComponent<RectTransform>();
            evBRt.anchorMin = new Vector2(0.55f, 0f);
            evBRt.anchorMax = new Vector2(0.98f, 0f);
            evBRt.pivot = new Vector2(0.5f, 0f);
            evBRt.anchoredPosition = new Vector2(0f, 4f);
            evBRt.sizeDelta = new Vector2(0f, 21f);
            evPanel.gameObject.SetActive(false);

            UnityEngine.UI.Text clearHint = UiBuilder.CreateText("LineClearHint", cCol3,
                "Rails clear — random encounters appear while travelling.", 10,
                new Color(0.70f, 0.84f, 0.76f), TextAnchor.MiddleLeft);
            clearHint.rectTransform.anchorMin = new Vector2(0f, 1f);
            clearHint.rectTransform.anchorMax = new Vector2(1f, 1f);
            clearHint.rectTransform.pivot = new Vector2(0.5f, 1f);
            clearHint.rectTransform.anchoredPosition = new Vector2(0f, -24f);
            clearHint.rectTransform.sizeDelta = new Vector2(-20f, 18f);

            RectTransform questRows = UiBuilder.CreateRect("QuestRows", cCol3,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            questRows.offsetMin = new Vector2(8f, 26f);
            questRows.offsetMax = new Vector2(-8f, -45f);

            if (db != null && questRowPf != null)
            {
                int qIdx = 0;
                foreach (QuestDef qd in db.All<QuestDef>())
                {
                    if (qd == null || qd.Prerequisites.Count > 0 || qIdx >= 2) continue;
                    QuestRowItemView qPrev = InstantiatePrefabComponent(questRowPf, questRows);
                    qPrev.name = $"PreviewQuest_{qd.Id}";
                    qPrev.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -qIdx * 46f);
                    qPrev.Bind(qd.DisplayName, qd.Description, qd.Icon, 0f, false, "0%",
                        new Color(0.19f, 0.22f, 0.28f, 0.96f), new Color(0.26f, 0.29f, 0.35f, 1f), null);
                    qIdx++;
                }
            }

            UnityEngine.UI.Text cargoFb = UiBuilder.CreateText("FeedbackText", cCol3,
                "Tip: Click trackside salvage on the rails! Overloading (+10%) tosses excess deliveries.", 9,
                new Color(0.95f, 0.78f, 0.42f), TextAnchor.MiddleLeft);
            cargoFb.rectTransform.anchorMin = new Vector2(0f, 0f);
            cargoFb.rectTransform.anchorMax = new Vector2(1f, 0f);
            cargoFb.rectTransform.pivot = new Vector2(0.5f, 0f);
            cargoFb.rectTransform.anchoredPosition = new Vector2(0f, 5f);
            cargoFb.rectTransform.sizeDelta = new Vector2(-18f, 20f);

            cargoTab.gameObject.SetActive(false);

            return SaveAndReloadPrefabObject(drawerBg.gameObject, ManagementDrawerPrefabPath);
        }

        // ---- Helpers ----

        private static GameObject BuildSimulatedDesktopBackdrop(Transform parent, Sprite pixelSprite)
        {
            RectTransform backdrop = UiBuilder.CreateRect("SimulatedDesktopBackdrop", parent,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            for (int i = 0; i < 28; i++)
            {
                float nx = ((i * 37) % 97) / 100f + 0.015f;
                float ny = 0.28f + ((i * 53) % 69) / 100f;
                float sz = (i % 5 == 0) ? 5f : 3f;
                UiBuilder.CreatePanel($"Star_{i}", backdrop, new Color(0.92f, 0.95f, 1f, 0.55f),
                    new Vector2(nx, ny), new Vector2(nx, ny), Vector2.zero, new Vector2(sz, sz),
                    raycastTarget: false, sprite: pixelSprite);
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

        private static RectTransform CreateDrawerCard(string name, Transform parent, float xMin, float xMax, Sprite cardSprite)
        {
            UnityEngine.UI.Image card = UiBuilder.CreatePanel(name, parent, new Color(0.16f, 0.19f, 0.24f, 0.97f),
                new Vector2(xMin, 0f), new Vector2(xMax, 1f), Vector2.zero, Vector2.zero,
                sprite: cardSprite, sliced: true);
            card.rectTransform.offsetMin = new Vector2(0f, 6f);
            card.rectTransform.offsetMax = new Vector2(0f, -6f);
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

        private static T FindComp<T>(Transform parent, string relativePath) where T : Component
        {
            if (parent == null) return null;
            Transform child = parent.Find(relativePath);
            return child != null ? child.GetComponent<T>() : null;
        }

        private static T InstantiatePrefabComponent<T>(T prefabComp, Transform parent) where T : Component
        {
            GameObject instGo = (GameObject)PrefabUtility.InstantiatePrefab(prefabComp.gameObject, parent);
            return instGo.GetComponent<T>();
        }

        private static T SaveAndReloadPrefab<T>(GameObject tempRoot, string path) where T : Component
        {
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(tempRoot, path);
            Object.DestroyImmediate(tempRoot);
            return saved != null ? saved.GetComponent<T>() : AssetDatabase.LoadAssetAtPath<T>(path);
        }

        private static GameObject SaveAndReloadPrefabObject(GameObject tempRoot, string path)
        {
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(tempRoot, path);
            Object.DestroyImmediate(tempRoot);
            return saved != null ? saved : AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        private static void EnsureAssetFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
            string leaf = Path.GetFileName(folderPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureAssetFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
