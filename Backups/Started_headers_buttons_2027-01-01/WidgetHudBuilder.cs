using System;
using System.Collections.Generic;
using System.IO;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;
using Text = TMPro.TextMeshProUGUI;
using Object = UnityEngine.Object;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// TrainIdle ▸ UI ▸ Rebuild Widget UI.
    /// 1. Fills Data/UiTheme.asset with the UI kit (Art/UINew, plus Art/UINew/Extras for pieces the kit doesn't have).
    ///    A slot you pointed at another sprite yourself is kept.
    /// 2. Builds the widget prefabs from the theme (PF_UiListRow, PF_LeftRail, PF_TrainRail, PF_ControlPanel, PF_Panel_*, …;
    ///    see WidgetHudBuilder.Prefabs.cs) and dresses PF_MiniMapDevice / PF_BottomTrainStrip.
    /// 3. Installs the HUD into the open scene: left rail | train strip | train rail | control panel | map device.
    /// The kit's pixel size is one number, UiTheme ▸ Pixels Per Unit Multiplier (0.8): every image gets it, and the size of
    /// everything here is written in art pixels. Change the number and rebuild, and the whole UI follows.
    /// Afterwards everything is a normal prefab / scene object to edit by hand; running this again replaces hand edits.
    /// </summary>
    public static partial class WidgetHudBuilder
    {
        public const string KitDir = "Assets/_Project/Art/UINew";
        public const string ExtrasDir = KitDir + "/Extras";
        public const string ThemeArtDir = "Assets/_Project/Art/UI/Theme";
        public const string ThemeAssetPath = "Assets/_Project/Data/UiTheme.asset";
        public const string WidgetPrefabDir = "Assets/_Project/Prefabs/UI/Widget";
        public const string RowPrefabPath = WidgetPrefabDir + "/PF_UiListRow.prefab";
        public const string LeftRailPrefabPath = WidgetPrefabDir + "/PF_LeftRail.prefab";
        public const string TrainRailPrefabPath = WidgetPrefabDir + "/PF_TrainRail.prefab";
        public const string ControlPanelPrefabPath = WidgetPrefabDir + "/PF_ControlPanel.prefab";
        public const string TechCardPrefabPath = WidgetPrefabDir + "/PF_TechSlotCard.prefab";
        public const string ResearchPanelName = "Research";
        public const string MapPanelName = "Map";

        /// <summary>Height of the train strip in UI units. It has its own world and pixel size, so it doesn't follow the kit's.</summary>
        private const float StripHeight = ParallaxValidation.StripHeight;

        // Everything below is in art pixels; the console's parts are the kit's own sizes (ConsolenMap).
        private const float RailWidth = 29f, RailHeight = 105f;
        private const float ControlWidth = 44f, ControlHeight = 112f;
        private const float MapWidth = 183f, MapHeight = 128f;
        private const float ConsoleWidth = RailWidth + ControlWidth + MapWidth;
        /// <summary>The strip runs on behind the console to the screen edge: the sky is higher than the console.</summary>
        private const float StripRight = 0f;

        private static readonly Vector2 PanelSize = new Vector2(350f, 208f);
        /// <summary>Room between a window's edge and what's in it: clear of the frame, below the icon plate.</summary>
        private const float BodyLeft = 18f, BodyRight = 8f, BodyTop = 25f, BodyBottom = 9f;
        /// <summary>
        /// The Research panel is wide: tree grid on the left (four lanes fit), detail column on the right. It decides how big
        /// the UI can get (<see cref="RequiredSize"/>): at this size a 1080p screen with a taskbar just has room for 3 screen pixels per art pixel.
        /// </summary>
        private static readonly Vector2 ResearchPanelSize = new Vector2(608f, 250f);
        private const float ResearchDetailWidth = 141f;
        /// <summary>The big world map: map view on the left (the region map's own proportions), the train-line plan on the right.</summary>
        private static readonly Vector2 MapPanelSize = new Vector2(490f, 250f);
        private const float MapSideWidth = 103f;

        /// <summary>Windows from the left rail stand on the strip (UI units).</summary>
        private static float PanelBottom => StripHeight + 8f;
        /// <summary>What the widest and the highest window take next to the rail and above the strip (UI units).</summary>
        private static Vector2 RequiredSize => new Vector2(P(RailWidth + 2f + ResearchPanelSize.x), PanelBottom + P(ResearchPanelSize.y) + 2f);
        /// <summary>Rails, console and a train's length of strip (UI units).</summary>
        private static float NarrowestFrame => P(RailWidth + ConsoleWidth) + 320f;

        private static UiTheme theme;

        // ------------------------------------------------------------------ Theme slots

        /// <summary>Theme field, image and sprite in it (null = the image's only sprite).</summary>
        private static readonly (string field, string image, string sprite)[] Slots =
        {
            ("panelFrame", KitDir + "/UIBase.png", null),
            ("boardProfile", ExtrasDir + "/Board_Profile.png", null),
            ("boardShop", ExtrasDir + "/Board_Shop.png", null),
            ("boardQuests", ExtrasDir + "/Board_Quests.png", null),
            ("boardSettings", ExtrasDir + "/Board_Settings.png", null),
            ("boardInventory", ExtrasDir + "/Board_Inventory.png", null),
            ("boardFleet", ExtrasDir + "/Board_Fleet.png", null),
            ("boardMap", ExtrasDir + "/Board_Map.png", null),
            ("boardResearch", ExtrasDir + "/Board_Research.png", null),
            ("closeButton.normal", KitDir + "/Close.png", "Close_0"),
            ("closeButton.hover", KitDir + "/Close.png", "Close_1"),
            ("closeButton.pressed", KitDir + "/Close.png", "Close_2"),
            ("infoButton.normal", ExtrasDir + "/InfoButton.png", "InfoButton_0"),
            ("infoButton.hover", ExtrasDir + "/InfoButton.png", "InfoButton_1"),
            ("infoButton.pressed", ExtrasDir + "/InfoButton.png", "InfoButton_2"),
            ("tooltipPlate", ExtrasDir + "/Tooltip.png", null),
            ("tourFrame", ExtrasDir + "/TourFrame.png", null),
            ("tourPointer", ExtrasDir + "/TourPointer.png", null),
            ("tourClose.normal", ExtrasDir + "/TourClose_Normal.png", null),
            ("tourClose.hover", ExtrasDir + "/TourClose_Hover.png", null),
            ("tourClose.pressed", ExtrasDir + "/TourClose_Pressed.png", null),
            ("namePlate", KitDir + "/GeneralComponents.png", "GeneralComponents_12"),
            ("namePlateQuiet", KitDir + "/GeneralComponents.png", "GeneralComponents_15"),

            ("buttonNeutral.normal", KitDir + "/Buttons.png", "Buttons_12"),
            ("buttonNeutral.hover", KitDir + "/Buttons.png", "Buttons_13"),
            ("buttonNeutral.pressed", KitDir + "/Buttons.png", "Buttons_14"),
            ("buttonOpen.normal", ExtrasDir + "/ButtonSign_Normal.png", null),
            ("buttonOpen.hover", ExtrasDir + "/ButtonSign_Hover.png", null),
            ("buttonOpen.pressed", ExtrasDir + "/ButtonSign_Pressed.png", null),
            ("buttonTab.normal", ExtrasDir + "/ButtonTab_Normal.png", null),
            ("buttonTab.hover", ExtrasDir + "/ButtonTab_Hover.png", null),
            ("buttonTab.pressed", ExtrasDir + "/ButtonTab_Pressed.png", null),
            ("buttonChoice.normal", ExtrasDir + "/ButtonChoice_Normal.png", null),
            ("buttonChoice.hover", ExtrasDir + "/ButtonChoice_Hover.png", null),
            ("buttonChoice.pressed", ExtrasDir + "/ButtonChoice_Pressed.png", null),
            ("buttonGo.normal", KitDir + "/Buttons.png", "Buttons_6"),
            ("buttonGo.hover", KitDir + "/Buttons.png", "Buttons_7"),
            ("buttonGo.pressed", KitDir + "/Buttons.png", "Buttons_8"),
            ("buttonBuy.normal", KitDir + "/Buttons.png", "Buttons_9"),
            ("buttonBuy.hover", KitDir + "/Buttons.png", "Buttons_10"),
            ("buttonBuy.pressed", KitDir + "/Buttons.png", "Buttons_11"),
            ("buttonView.normal", KitDir + "/Buttons.png", "Buttons_12"),
            ("buttonView.hover", KitDir + "/Buttons.png", "Buttons_13"),
            ("buttonView.pressed", KitDir + "/Buttons.png", "Buttons_14"),
            ("buttonDanger.normal", ExtrasDir + "/ButtonsRed.png", "ButtonsRed_0"),
            ("buttonDanger.hover", ExtrasDir + "/ButtonsRed.png", "ButtonsRed_1"),
            ("buttonDanger.pressed", ExtrasDir + "/ButtonsRed.png", "ButtonsRed_2"),
            ("buttonMain.normal", KitDir + "/GeneralComponents.png", "GeneralComponents_0"),
            ("buttonMain.hover", KitDir + "/GeneralComponents.png", "GeneralComponents_1"),
            ("buttonMain.pressed", KitDir + "/GeneralComponents.png", "GeneralComponents_2"),
            ("buttonMainSmall.normal", ExtrasDir + "/ButtonsOrange.png", "ButtonsOrange_0"),
            ("buttonMainSmall.hover", ExtrasDir + "/ButtonsOrange.png", "ButtonsOrange_1"),
            ("buttonMainSmall.pressed", ExtrasDir + "/ButtonsOrange.png", "ButtonsOrange_2"),
            ("buttonOff", ExtrasDir + "/ButtonOff.png", null),
            ("squareButton.normal", KitDir + "/BaseButton.png", "BaseButton_0"),
            ("squareButton.hover", KitDir + "/BaseButton.png", "BaseButton_1"),
            ("squareButton.pressed", KitDir + "/BaseButton.png", "BaseButton_2"),
            ("arrowLeft.normal", KitDir + "/ArrowButtons.png", "ArrowButtons_0"),
            ("arrowLeft.hover", KitDir + "/ArrowButtons.png", "ArrowButtons_1"),
            ("arrowLeft.pressed", KitDir + "/ArrowButtons.png", "ArrowButtons_2"),
            ("arrowRight.normal", KitDir + "/ArrowButtons.png", "ArrowButtons_3"),
            ("arrowRight.hover", KitDir + "/ArrowButtons.png", "ArrowButtons_4"),
            ("arrowRight.pressed", KitDir + "/ArrowButtons.png", "ArrowButtons_5"),

            ("checkboxOff", KitDir + "/GeneralComponents.png", "GeneralComponents_3"),
            ("checkboxOn", KitDir + "/GeneralComponents.png", "GeneralComponents_4"),
            ("sliderKnob.normal", KitDir + "/GeneralComponents.png", "GeneralComponents_7"),
            ("sliderKnob.hover", KitDir + "/GeneralComponents.png", "GeneralComponents_8"),
            ("sliderKnob.pressed", KitDir + "/GeneralComponents.png", "GeneralComponents_8"),
            ("scrollTrack", KitDir + "/GeneralComponents.png", "GeneralComponents_11"),
            ("scrollHandle.normal", KitDir + "/GeneralComponents.png", "GeneralComponents_9"),
            ("scrollHandle.hover", KitDir + "/GeneralComponents.png", "GeneralComponents_10"),
            ("scrollHandle.pressed", KitDir + "/GeneralComponents.png", "GeneralComponents_10"),

            ("leverReset.normal", KitDir + "/ConsoleButtons.png", "ConsoleButtons_0"),
            ("leverReset.hover", KitDir + "/ConsoleButtons.png", "ConsoleButtons_1"),
            ("leverReset.pressed", KitDir + "/ConsoleButtons.png", "ConsoleButtons_2"),
            ("hornButton.normal", ExtrasDir + "/Horn_Normal.png", null),
            ("hornButton.hover", ExtrasDir + "/Horn_Hover.png", null),
            ("hornButton.pressed", ExtrasDir + "/Horn_Pressed.png", null),
            ("hornReady.normal", ExtrasDir + "/Horn_Ready.png", null),
            ("hornReady.hover", ExtrasDir + "/Horn_ReadyHover.png", null),
            ("hornReady.pressed", ExtrasDir + "/Horn_Pressed.png", null),
            ("speedDisplay", ExtrasDir + "/SpeedDisplay.png", null),

            ("barFill", KitDir + "/GeneralComponents.png", "GeneralComponents_5"),
            ("barEmpty", KitDir + "/GeneralComponents.png", "GeneralComponents_6"),
            ("barFillGood", ExtrasDir + "/BarGreen.png", null),
            ("barFillInfo", ExtrasDir + "/BarBlue.png", null),
            ("barFillBad", ExtrasDir + "/BarRed.png", null),
            ("barTick", ExtrasDir + "/BarTick.png", null),

            ("row", ExtrasDir + "/Row.png", null),
            ("rowHighlight", ExtrasDir + "/RowHighlight.png", null),
            ("settingsTab", ExtrasDir + "/SettingsTab.png", null),
            ("settingsTabPressed", ExtrasDir + "/SettingsTabPressed.png", null),
            ("settingsRow", ExtrasDir + "/SettingsRow.png", null),
            ("settingsRowHighlight", ExtrasDir + "/SettingsRowHighlight.png", null),
            ("keyCap.normal", ExtrasDir + "/KeyCap_Normal.png", null),
            ("keyCap.hover", ExtrasDir + "/KeyCap_Hover.png", null),
            ("keyCap.pressed", ExtrasDir + "/KeyCap_Pressed.png", null),
            ("keyCapWaiting", ExtrasDir + "/KeyCap_Waiting.png", null),
            ("iconPlate", ExtrasDir + "/IconPlate.png", null),
            ("statGroup", ExtrasDir + "/StatGroup.png", null),
            ("statGroupOwn", ExtrasDir + "/StatGroupGreen.png", null),
            ("outline", ExtrasDir + "/Outline.png", null),
            ("badge", ExtrasDir + "/Badge.png", null),

            // The kit's icon sheet follows the rails: left column = left rail, right column = right rail, top to bottom.
            ("iconQuests", KitDir + "/Icons.png", "Icons_0"),
            ("iconMap", KitDir + "/Icons.png", "Icons_1"),
            ("iconShop", KitDir + "/Icons.png", "Icons_2"),
            ("iconLines", KitDir + "/Icons.png", "Icons_3"),
            ("iconProfile", KitDir + "/Icons.png", "Icons_4"),
            ("iconInventory", KitDir + "/Icons.png", "Icons_5"),
            ("iconSettings", KitDir + "/Icons.png", "Icons_6"),
            ("iconResearch", KitDir + "/Icons.png", "Icons_7"),

            ("signPlus", ExtrasDir + "/Glyphs.png", "Glyph_Plus"),
            ("signMinus", ExtrasDir + "/Glyphs.png", "Glyph_Minus"),
            ("signFit", ExtrasDir + "/Glyphs.png", "Glyph_Fit"),
            ("signHide", ExtrasDir + "/Glyphs.png", "Glyph_Hide"),
            ("signLock", ExtrasDir + "/Glyphs.png", "Glyph_Lock"),
            ("signPin", ExtrasDir + "/Glyphs.png", "Glyph_Pin"),
            ("signCorner", ExtrasDir + "/Sign_Corner.png", null),
            ("signFull", ExtrasDir + "/Sign_Full.png", null),
            ("signUp", ExtrasDir + "/Sign_Up.png", null),
            ("signDown", ExtrasDir + "/Sign_Down.png", null),
            ("signView", ExtrasDir + "/Sign_View.png", null),
            ("signEdit", ExtrasDir + "/Sign_Edit.png", null),
            ("signWrench", ExtrasDir + "/Sign_Wrench.png", null),
            ("nameField", ExtrasDir + "/NameField.png", null),
            ("consoleHood", ExtrasDir + "/ConsoleHood.png", null),

            ("consoleRail", KitDir + "/ConsolenMap.png", "ConsolenMap_Rail"),
            ("consoleControl", KitDir + "/ConsolenMap.png", "ConsolenMap_Control"),
            ("consoleMap", KitDir + "/ConsolenMap.png", "ConsolenMap_Map"),
            ("consoleMapRim", ExtrasDir + "/ConsoleFrame.png", "ConsoleFrame_Map"),
            ("consoleScreen", ExtrasDir + "/ConsoleFrame.png", "ConsoleFrame_Screen"),

            ("techPlate", KitDir + "/TechPlate.png", null),
            ("pipe", ExtrasDir + "/Pipe.png", null),
            ("treeBoard", ExtrasDir + "/TreeBoard.png", null),
            ("treePattern", ExtrasDir + "/TreePattern.png", null),
            ("techLock", ExtrasDir + "/Lock.png", null),
            ("eraFrame", ExtrasDir + "/EraFrame.png", null),

            ("mapTrackLine", ThemeArtDir + "/Spr_Theme_MapTrackLine.png", null),
            ("mapRouteHighlight", ThemeArtDir + "/Spr_Theme_MapRouteHighlight.png", null),
            ("stripBottomBar", ThemeArtDir + "/Spr_Theme_StripBottomBar.png", null),
            ("stripBallast", ThemeArtDir + "/Spr_Theme_StripBallast.png", null),
            ("skyStar", ThemeArtDir + "/Spr_Theme_SkyStar.png", null),
        };

        // ------------------------------------------------------------------ Menu

        [MenuItem("TrainIdle/UI/Rebuild Widget UI (overwrites hand edits)…", priority = 20)]
        public static void RebuildFromMenu()
        {
            Canvas canvas = FindWidgetCanvas();
            if (canvas == null)
            {
                EditorUtility.DisplayDialog("Rebuild Widget UI",
                    "WidgetCanvas was not found in the open scene. Open Assets/_Project/Scenes/Bootstrap.unity first.", "OK");
                return;
            }

            if (!UiRebuildGuard.Confirm("Rebuild Widget UI")) return;
            Rebuild(canvas);
            Debug.Log("[TrainIdle] Widget UI rebuilt: theme, prefabs and scene layout are up to date.");
        }

        /// <summary>Theme, prefabs and scene in one go, without asking.</summary>
        public static void Rebuild(Canvas canvas)
        {
            BuildAssets();
            InstallInScene(canvas);
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            EditorSceneManager.SaveScene(canvas.gameObject.scene);
            SceneSyncTools.Sync();
        }

        [MenuItem("TrainIdle/UI/Select UI Theme", priority = 21)]
        public static void SelectTheme()
        {
            UiTheme t = AssetDatabase.LoadAssetAtPath<UiTheme>(ThemeAssetPath);
            if (t == null) t = EnsureTheme();
            Selection.activeObject = t;
            EditorGUIUtility.PingObject(t);
        }

        public static Canvas FindWidgetCanvas()
        {
            GameObject go = GameObject.Find("WidgetCanvas");
            return go != null ? go.GetComponent<Canvas>() : null;
        }

        // ------------------------------------------------------------------ Assets

        /// <summary>Theme, widget prefabs and the re-dressed map / strip prefabs.</summary>
        public static UiTheme BuildAssets()
        {
            theme = EnsureTheme();
            EnsureFolder(WidgetPrefabDir);

            DressPinPrefab();
            DressMiniMapPrefab();
            DressBottomStripPrefab();
            DressStationPrefab();

            MakeStatIcons();
            UiListRow row = BuildRowPrefab();
            BuildLeftRailPrefab();
            BuildTrainRailPrefab();
            BuildControlPanelPrefab();
            foreach (PanelSpec spec in Panels)
                BuildPanelPrefab(spec, row);
            TechSlotCard card = BuildTechCardPrefab();
            BuildResearchPanelPrefab(row, card);
            BuildMapPanelPrefab(row);

            AddStatPlates();
            RetireLegacyPrefabs();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return theme;
        }

        /// <summary>
        /// Fills the theme with the kit. A slot is only touched while it is empty or still holds the old placeholder art
        /// (Art/UI/Theme); sprites you chose yourself stay.
        /// </summary>
        public static UiTheme EnsureTheme()
        {
            UiTheme t = AssetDatabase.LoadAssetAtPath<UiTheme>(ThemeAssetPath);
            if (t == null)
            {
                t = ScriptableObject.CreateInstance<UiTheme>();
                AssetDatabase.CreateAsset(t, ThemeAssetPath);
            }

            SerializedObject so = new SerializedObject(t);
            List<string> missing = new List<string>();
            foreach ((string field, string image, string spriteName) in Slots)
            {
                SerializedProperty prop = so.FindProperty(field);
                if (prop == null) continue;
                Sprite current = prop.objectReferenceValue as Sprite;
                bool placeholder = current == null || AssetDatabase.GetAssetPath(current).StartsWith(ThemeArtDir);
                if (!placeholder) continue;
                Sprite sprite = LoadSprite(image, spriteName);
                if (sprite == null) missing.Add($"{field} ({Path.GetFileName(image)}{(spriteName != null ? " ▸ " + spriteName : "")})");
                prop.objectReferenceValue = sprite;
            }

            // The old theme had light text for dark panels; the kit's panels are paper-coloured.
            SerializedProperty main = so.FindProperty("textMain");
            if (main != null && main.colorValue.grayscale > 0.6f)
            {
                UiTheme fresh = ScriptableObject.CreateInstance<UiTheme>();
                main.colorValue = fresh.textMain;
                so.FindProperty("textMuted").colorValue = fresh.textMuted;
                so.FindProperty("textAccent").colorValue = fresh.textAccent;
                Object.DestroyImmediate(fresh);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            PixelFontMaker.EnsureThemeFont(t);
            EditorUtility.SetDirty(t);
            if (missing.Count > 0)
                Debug.LogWarning($"[TrainIdle] UI kit sprites not found, those theme slots stay empty: {string.Join(", ", missing)}");
            return t;
        }

        private static Sprite LoadSprite(string path, string spriteName)
        {
            if (spriteName == null) return AssetDatabase.LoadAssetAtPath<Sprite>(path);
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path))
                if (o is Sprite s && s.name == spriteName) return s;
            return null;
        }

        // ------------------------------------------------------------------ Scene

        /// <summary>Puts the rails, console, panels, message plate and window buttons into WidgetCanvas (in its WidgetFrame).</summary>
        public static void InstallInScene(Canvas canvas)
        {
            if (canvas == null) return;
            if (theme == null) theme = EnsureTheme();
            Transform canvasRoot = canvas.transform;
            Transform frame = canvasRoot.Find("WidgetFrame");
            Transform root = frame != null ? frame : canvasRoot;

            // 1. Retire the HUD that was there.
            foreach (Transform t in new[] { canvasRoot, root })
            {
                DestroyChild(t, "CompactHudPill");
                DestroyChild(t, "FullManagementDrawer");
                DestroyChild(t, "WidgetHud");
            }
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(canvas.gameObject);

            // 2. Existing views: backdrop, strip, map.
            Transform backdrop = canvasRoot.Find("SimulatedDesktopBackdrop");
            DressBackdrop(backdrop);

            BottomStripWorldView strip = canvasRoot.GetComponentInChildren<BottomStripWorldView>(true);
            if (strip != null) PlaceStrip(strip);

            MiniMapWidgetView map = canvasRoot.GetComponentInChildren<MiniMapWidgetView>(true);
            if (map != null)
            {
                Place((RectTransform)map.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                    Vector2.zero, P(MapWidth, MapHeight));
                // Pins placed in the scene: names hidden on the small screen, like in the game.
                foreach (MapStationPinView pin in map.GetComponentsInChildren<MapStationPinView>(true))
                {
                    DressPin(pin);
                    if (pin.CityNameLabel != null) pin.CityNameLabel.gameObject.SetActive(false);
                }
                DressTrainMarker(map.transform);
                map.FitRegionNow();
                EditorUtility.SetDirty(map);
            }

            // 3. New HUD root (on top of strip and map).
            RectTransform hud = MakeRect("WidgetHud", root);
            Stretch(hud, Vector2.zero, Vector2.zero);
            hud.SetAsLastSibling();

            RectTransform leftRail = InstantiateAt(LeftRailPrefabPath, hud);
            RectTransform control = InstantiateAt(ControlPanelPrefabPath, hud);
            RectTransform trainRail = InstantiateAt(TrainRailPrefabPath, hud);
            MapDrawer mapDrawer = BuildMapButton(hud, map, strip, control, trainRail);
            WindowControls windowControls = BuildWindowControls(hud);

            RectTransform panelsRoot = MakeRect("Panels", hud);
            Stretch(panelsRoot, Vector2.zero, Vector2.zero);
            List<WidgetPanel> panels = new List<WidgetPanel>();
            List<string> names = new List<string>();
            foreach (PanelSpec spec in Panels) names.Add(spec.Name);
            names.Add(ResearchPanelName);
            names.Add(MapPanelName);
            foreach (string name in names)
            {
                RectTransform p = InstantiateAt(PanelPrefabPath(name), panelsRoot);
                if (p == null) continue;
                p.gameObject.SetActive(false);
                panels.Add(p.GetComponent<WidgetPanel>());
            }

            // Message plate: centred over the part of the strip you can see.
            Image toast = MakeImage("Toast", hud, theme.namePlate, true);
            Vector2 toastRest = new Vector2(P((RailWidth - ConsoleWidth) * 0.5f), StripHeight + 12f);
            Place(toast.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), toastRest, P(180f, 14f));
            CanvasGroup toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false;
            toastGroup.interactable = false;
            Text toastText = MakeText("Text", toast.rectTransform, "Feedback", Normal, theme.textOnPlate, TextAnchor.MiddleCenter);
            Stretch(toastText.rectTransform, P(8f, 2f), P(-8f, -1f));
            toastText.OneLine(cut: true);
            toast.gameObject.SetActive(false);
            BuildTooltip(hud);
            InstallTour(hud);

            List<WidgetRailButton> rails = new List<WidgetRailButton>();
            if (leftRail != null) rails.AddRange(leftRail.GetComponentsInChildren<WidgetRailButton>(true));
            if (trainRail != null) rails.AddRange(trainRail.GetComponentsInChildren<WidgetRailButton>(true));

            List<RectTransform> regions = new List<RectTransform>();
            if (windowControls != null) regions.Add(windowControls.Rect);
            if (leftRail != null) regions.Add(leftRail);
            if (strip != null) regions.Add((RectTransform)strip.transform);
            if (trainRail != null) regions.Add(trainRail);
            if (control != null) regions.Add(control);
            if (map != null) regions.Add((RectTransform)map.transform);
            if (mapDrawer != null) regions.Add(mapDrawer.Rect);

            WidgetHudController controller = hud.gameObject.AddComponent<WidgetHudController>();
            controller.Configure(backdrop != null ? backdrop.gameObject : null, strip, map, rails, panels,
                toast.rectTransform, toastGroup, toastText, toastRest, regions, U);

            // Scale / width / alignment / lift / opacity of the whole widget (Settings ▸ Display).
            UnityEngine.UI.CanvasScaler scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
            if (scaler != null) scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
            WidgetLayoutController layout = canvas.GetComponent<WidgetLayoutController>();
            if (layout == null) layout = canvas.gameObject.AddComponent<WidgetLayoutController>();
            layout.Configure(U, RequiredSize, NarrowestFrame);
            EditorUtility.SetDirty(layout);

            ApplyFont(hud.gameObject);
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        }

        /// <summary>The strip runs from the screen edge to behind the map device; the train is centred in the visible part.</summary>
        private static void PlaceStrip(BottomStripWorldView strip)
        {
            RectTransform rt = (RectTransform)strip.transform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = new Vector2(-P(StripRight), StripHeight);
            strip.ConfigureCovered(P(RailWidth), P(ConsoleWidth - StripRight));
            EditorUtility.SetDirty(strip);
        }

        /// <summary>
        /// Hide / lock / pin buttons, one above the other on top of the left rail: clear of the windows that open next to it.
        /// They stay clickable while the widget is locked.
        /// </summary>
        private static WindowControls BuildWindowControls(RectTransform hud)
        {
            const float w = 13f, h = 14f, gap = 1f;
            Vector2 topLeft = new Vector2(0f, 1f);
            RectTransform bar = MakeRect("WindowControls", hud);
            Place(bar, Vector2.zero, Vector2.zero, Vector2.zero, P(2f, RailHeight + 1f), P(w, h * 3f + gap * 2f));
            CanvasGroup group = bar.gameObject.AddComponent<CanvasGroup>();

            Button Make(string name, Sprite sign, int index)
            {
                Button b = MakeSquareButton(name, bar, sign, P(w, h), P(9f, 9f));
                Place((RectTransform)b.transform, topLeft, topLeft, topLeft, P(0f, -index * (h + gap)), P(w, h));
                return b;
            }

            WindowControls wc = bar.gameObject.AddComponent<WindowControls>();
            wc.Configure(Make("Hide (Ctrl+Alt+W)", theme.signHide, 0), Make("Lock (Ctrl+Alt+L)", theme.signLock, 1),
                Make("Pin (Ctrl+Alt+T)", theme.signPin, 2), theme.squareButton, group);
            return wc;
        }

        /// <summary>The arrow key on top of the control panel, against the map device: puts the map away and brings it back.</summary>
        private static MapDrawer BuildMapButton(RectTransform hud, MiniMapWidgetView map, BottomStripWorldView strip, RectTransform control, RectTransform trainRail)
        {
            if (map == null) return null;
            Vector2 bottomRight = new Vector2(1f, 0f);
            Button b = MakeArrow("MapButton", hud, theme.arrowRight);
            RectTransform rt = (RectTransform)b.transform;
            Place(rt, bottomRight, bottomRight, bottomRight, P(-(MapWidth + 1f), ControlHeight + 1f), P(12f, 17f));
            List<RectTransform> along = new List<RectTransform> { rt };
            if (control != null) along.Add(control);
            if (trainRail != null) along.Add(trainRail);
            MapDrawer drawer = b.gameObject.AddComponent<MapDrawer>();
            drawer.Configure(b, theme.arrowRight, theme.arrowLeft, (RectTransform)map.transform, strip, along);
            return drawer;
        }

        /// <summary>Adds only the map's hide button to a HUD that is already in the scene; nothing else is touched.</summary>
        public static MapDrawer AddMapButton(Canvas canvas)
        {
            WidgetHudController controller = canvas != null ? canvas.GetComponentInChildren<WidgetHudController>(true) : null;
            if (controller == null) return null;
            MapDrawer drawer = controller.GetComponentInChildren<MapDrawer>(true);
            if (drawer != null) return drawer;
            if (theme == null) theme = AssetDatabase.LoadAssetAtPath<UiTheme>(ThemeAssetPath);
            RectTransform hud = (RectTransform)controller.transform;
            RectTransform trainRail = hud.Find("TrainRail") as RectTransform;
            drawer = BuildMapButton(hud, canvas.GetComponentInChildren<MiniMapWidgetView>(true), canvas.GetComponentInChildren<BottomStripWorldView>(true),
                hud.Find("ControlPanel") as RectTransform, trainRail);
            if (drawer == null) return null;
            if (trainRail != null) drawer.transform.SetSiblingIndex(trainRail.GetSiblingIndex() + 1); // under the windows
            SerializedObject so = new SerializedObject(controller);
            SerializedProperty regions = so.FindProperty("hitRegions");
            regions.arraySize++;
            regions.GetArrayElementAtIndex(regions.arraySize - 1).objectReferenceValue = drawer.Rect;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            return drawer;
        }

        private static void DressBackdrop(Transform backdrop)
        {
            if (backdrop == null) return;
            for (int i = 0; i < backdrop.childCount; i++)
            {
                Transform c = backdrop.GetChild(i);
                if (!c.name.StartsWith("Star_") || !c.TryGetComponent(out Image img)) continue;
                img.sprite = theme.skyStar;
                img.color = new Color(1f, 1f, 1f, 0.8f);
                float s = img.rectTransform.sizeDelta.x >= 4.5f ? 10f : 5f;
                img.rectTransform.sizeDelta = new Vector2(s, s);
            }
            Transform hint = backdrop.Find("DesktopPreviewHint");
            if (hint == null || !hint.TryGetComponent(out Text t)) return;
            Style(t, Normal, t.color, TextAnchor.UpperCenter);
            t.text = "PC DESKTOP AREA (transparent and click-through in the Windows overlay build • F11 or Settings ▸ Desktop preview toggles this preview)";
        }

        /// <summary>Moves the old drawer / pill / row prefabs to the OS trash (their scripts are retired).</summary>
        private static void RetireLegacyPrefabs()
        {
            string[] legacy =
            {
                "Assets/_Project/Prefabs/UI/PF_CompactHudPill.prefab",
                "Assets/_Project/Prefabs/UI/PF_FullManagementDrawer.prefab",
                "Assets/_Project/Prefabs/UI/PF_WagonListRow.prefab",
                "Assets/_Project/Prefabs/UI/PF_ShopWagonButton.prefab",
                "Assets/_Project/Prefabs/UI/PF_RouteStopButton.prefab",
                "Assets/_Project/Prefabs/UI/PF_CargoStackRow.prefab",
                "Assets/_Project/Prefabs/UI/PF_QuestRow.prefab",
            };
            foreach (string path in legacy)
                if (File.Exists(path)) AssetDatabase.MoveAssetToTrash(path);
        }

        private static RectTransform InstantiateAt(string prefabPath, Transform parent)
        {
            GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (pf == null)
            {
                Debug.LogWarning($"[TrainIdle] Missing prefab {prefabPath}.");
                return null;
            }
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
            inst.name = pf.name.StartsWith("PF_") ? pf.name.Substring(3) : pf.name;
            return (RectTransform)inst.transform;
        }

        private static void DestroyChild(Transform parent, string name)
        {
            if (parent == null) return;
            Transform t = parent.Find(name);
            while (t != null)
            {
                Object.DestroyImmediate(t.gameObject);
                t = parent.Find(name);
            }
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
            string leaf = Path.GetFileName(folderPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
