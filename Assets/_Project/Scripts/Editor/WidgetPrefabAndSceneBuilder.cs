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
    /// so every train, wagon, city, trackside salvage crate, parallax layer and mini-map element
    /// is visible and directly editable in Edit Mode. The HUD itself (rails, panels) comes from
    /// <see cref="WidgetHudBuilder"/>.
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

        public struct PrefabBundle
        {
            public LocomotiveVisualView LocoViewPrefab;
            public WagonVisualView WagonViewPrefab;
            public StationVisualView StationViewPrefab;
            public GroundPickupVisualView GroundPickupPrefab;
            public BottomStripWorldView BottomStripPrefab;

            public MapStationPinView MapPinPrefab;
            public MiniMapWidgetView MiniMapPrefab;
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

            // 2. Composite Prefabs (using nested leaf prefabs!)
            CreateBottomStripPrefab(sprites, locoPf, wagonPf, stationPf, pickupPf, balance);
            CreateMiniMapPrefab(sprites, pinPf, db);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 3. Widget HUD: UiTheme, rails, panels, list row; re-skins the strip and map with theme sprites.
            WidgetHudBuilder.BuildAssets();

            return new PrefabBundle
            {
                LocoViewPrefab = AssetDatabase.LoadAssetAtPath<LocomotiveVisualView>(LocoViewPrefabPath),
                WagonViewPrefab = AssetDatabase.LoadAssetAtPath<WagonVisualView>(WagonViewPrefabPath),
                StationViewPrefab = AssetDatabase.LoadAssetAtPath<StationVisualView>(StationViewPrefabPath),
                GroundPickupPrefab = AssetDatabase.LoadAssetAtPath<GroundPickupVisualView>(GroundPickupPrefabPath),
                BottomStripPrefab = AssetDatabase.LoadAssetAtPath<BottomStripWorldView>(BottomStripPrefabPath),
                MapPinPrefab = AssetDatabase.LoadAssetAtPath<MapStationPinView>(MapPinPrefabPath),
                MiniMapPrefab = AssetDatabase.LoadAssetAtPath<MiniMapWidgetView>(MiniMapPrefabPath)
            };
        }

        public static void PopulateWidgetCanvasInScene(
            Canvas widgetCanvas,
            PlaceholderPixelArtGenerator.SpriteBundle sprites,
            PrefabBundle prefabs)
        {
            Transform root = widgetCanvas.transform;

            // 1. Simulated Desktop Backdrop (in-Editor / windowed sky preview, hidden in transparent overlay mode)
            BuildSimulatedDesktopBackdrop(root, sprites.UiWhitePixel);

            // Reload fresh asset handles right before scene instantiation so unloaded handles can never occur
            GameObject stripPfGo = AssetDatabase.LoadAssetAtPath<GameObject>(BottomStripPrefabPath);
            GameObject mapPfGo = AssetDatabase.LoadAssetAtPath<GameObject>(MiniMapPrefabPath);

            // 2. Bottom Train Strip (Prefab Instance)
            BottomStripWorldView stripInst = ((GameObject)PrefabUtility.InstantiatePrefab(stripPfGo, root))
                .GetComponent<BottomStripWorldView>();
            stripInst.name = "BottomTrainStrip";

            // 3. Bottom-Right Mini-Map Device (Prefab Instance)
            MiniMapWidgetView mapInst = ((GameObject)PrefabUtility.InstantiatePrefab(mapPfGo, root))
                .GetComponent<MiniMapWidgetView>();
            mapInst.name = "MiniMapDevice";

            // 4. Widget HUD (rails, control panel, pop-up panels, toast) + theme sprites for backdrop / strip / map.
            WidgetHudBuilder.InstallInScene(widgetCanvas);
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
