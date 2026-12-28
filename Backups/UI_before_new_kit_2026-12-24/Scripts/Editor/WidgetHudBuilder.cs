using System;
using System.Collections.Generic;
using System.IO;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;
using Text = UnityEngine.UI.Text;
using Object = UnityEngine.Object;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// TrainIdle ▸ UI ▸ Rebuild Widget UI.
    /// 1. Imports the theme sprites (Art/UI/Theme/Spr_Theme_*.png, one PNG per slot) and fills Data/UiTheme.asset.
    /// 2. Builds the widget prefabs (PF_UiListRow, PF_LeftRail, PF_TrainRail, PF_ControlPanel, PF_Panel_*) from the theme.
    /// 3. Re-skins PF_MiniMapDevice / PF_BottomTrainStrip with theme sprites (no white-pixel visuals left).
    /// 4. Installs the HUD into WidgetCanvas in the open scene in the layout:
    ///    left rail | bottom train strip | train rail | control panel | map device.
    /// Re-running is safe: generated prefabs are rebuilt, PNGs you replaced are kept, and a sprite's
    /// import settings are only set the first time (so your own PPU / borders stay).
    /// </summary>
    public static class WidgetHudBuilder
    {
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

        private const string ThemeImportMarker = "TrainIdleThemeSprite";
        private const float ThemePixelsPerUnit = 50f;

        // Layout (1920x1080 reference): left rail | strip | train rail | control panel | map.
        public const float LeftRailWidth = 72f;
        public const float StripHeight = 230f;
        public const float TrainRailWidth = 52f;
        public const float ControlPanelWidth = 92f;
        public const float MapWidth = 440f;
        public const float MapHeight = 305f;
        public static readonly Vector2 PanelSize = new Vector2(640f, 440f);
        /// <summary>The Research panel is wide: tree grid on the left, detail column on the right.</summary>
        public static readonly Vector2 ResearchPanelSize = new Vector2(1300f, 660f);
        private const float ResearchDetailWidth = 380f;
        /// <summary>The big world map: map view on the left, the train-line plan on the right.</summary>
        public static readonly Vector2 MapPanelSize = new Vector2(1500f, 860f);
        private const float MapSideWidth = 380f;
        private const float RowHeight = 54f;
        private const float PanelBottom = StripHeight + 8f;

        /// <summary>Theme field, PNG name (under Art/UI/Theme) and 9-slice border in pixels (0 = not sliced).</summary>
        private static readonly (string field, string file, int border)[] Slots =
        {
            ("panelFrame", "Spr_Theme_PanelFrame", 8),
            ("panelInset", "Spr_Theme_PanelInset", 4),
            ("panelTitleTab", "Spr_Theme_PanelTitleTab", 6),
            ("panelCloseButton", "Spr_Theme_PanelClose", 0),
            ("toastBackground", "Spr_Theme_Toast", 5),
            ("buttonPrimary", "Spr_Theme_ButtonPrimary", 5),
            ("buttonSecondary", "Spr_Theme_ButtonSecondary", 5),
            ("buttonDanger", "Spr_Theme_ButtonDanger", 5),
            ("buttonAccent", "Spr_Theme_ButtonAccent", 5),
            ("buttonDisabled", "Spr_Theme_ButtonDisabled", 5),
            ("railFrame", "Spr_Theme_RailFrame", 8),
            ("railButton", "Spr_Theme_RailButton", 6),
            ("railButtonActive", "Spr_Theme_RailButtonActive", 6),
            ("iconProfile", "Spr_Theme_IconProfile", 0),
            ("iconShop", "Spr_Theme_IconShop", 0),
            ("iconQuests", "Spr_Theme_IconQuests", 0),
            ("iconSettings", "Spr_Theme_IconSettings", 0),
            ("iconInventory", "Spr_Theme_IconInventory", 0),
            ("iconTrain", "Spr_Theme_IconTrain", 0),
            ("iconFreeSlot", "Spr_Theme_IconFreeSlot", 0),
            ("iconSwitchTrain", "Spr_Theme_IconSwitchTrain", 0),
            ("badge", "Spr_Theme_Badge", 0),
            ("listRow", "Spr_Theme_ListRow", 5),
            ("listRowHighlight", "Spr_Theme_ListRowHighlight", 5),
            ("itemSlot", "Spr_Theme_ItemSlot", 4),
            ("barBackground", "Spr_Theme_BarBackground", 3),
            ("barFillCondition", "Spr_Theme_BarFillCondition", 2),
            ("barFillProgress", "Spr_Theme_BarFillProgress", 2),
            ("barFillDeliveries", "Spr_Theme_BarFillDeliveries", 2),
            ("barFillMaterials", "Spr_Theme_BarFillMaterials", 2),
            ("barFillOverload", "Spr_Theme_BarFillOverload", 2),
            ("barMarker", "Spr_Theme_BarMarker", 0),
            ("mapRouteIcon", "Spr_Theme_MapRouteIcon", 0),
            ("mapMoneyTab", "Spr_Theme_MapMoneyTab", 6),
            ("mapScreen", "Spr_Theme_MapScreen", 4),
            ("mapTrackLine", "Spr_Theme_MapTrackLine", 0),
            ("mapRouteHighlight", "Spr_Theme_MapRouteHighlight", 0),
            ("controlPanelBody", "Spr_Theme_ControlPanelBody", 8),
            ("controlPanelSlider", "Spr_Theme_ControlPanelSlider", 0),
            ("controlPanelLamp", "Spr_Theme_ControlPanelLamp", 0),
            ("controlPanelGauge", "Spr_Theme_ControlPanelGauge", 0),
            ("controlPanelLever", "Spr_Theme_ControlPanelLever", 0),
            ("stripBottomBar", "Spr_Theme_StripBottomBar", 2),
            ("stripBallast", "Spr_Theme_StripBallast", 0),
            ("skyStar", "Spr_Theme_SkyStar", 0),
            ("iconResearch", "Spr_Theme_IconResearch", 0),
            ("iconCycleTrain", "Spr_Theme_IconCycleTrain", 0),
            ("iconHide", "Spr_Theme_IconHide", 0),
            ("iconLock", "Spr_Theme_IconLock", 0),
            ("iconPin", "Spr_Theme_IconPin", 0),
            ("techCardLocked", "Spr_Theme_TechCardLocked", 6),
            ("techCardAvailable", "Spr_Theme_TechCardAvailable", 6),
            ("techCardResearching", "Spr_Theme_TechCardResearching", 6),
            ("techCardResearched", "Spr_Theme_TechCardResearched", 6),
            ("techCardSelected", "Spr_Theme_TechCardSelected", 6),
            ("techConnector", "Spr_Theme_TechConnector", 0),
            ("techConnectorActive", "Spr_Theme_TechConnectorActive", 0),
            ("techConnectorAnyOf", "Spr_Theme_TechConnectorAnyOf", 0),
            ("techEraFrame", "Spr_Theme_TechEraFrame", 6),
            ("techLaneHeader", "Spr_Theme_TechLaneHeader", 5),
        };

        private enum BarKind { None, Progress, Condition, Cargo }

        private struct ColumnSpec
        {
            public BarKind Bar;
            public int Footers;
            public ColumnSpec(BarKind bar, int footers) { Bar = bar; Footers = footers; }
        }

        private struct PanelSpec
        {
            public string Name;
            public Type Component;
            public bool RightSide;
            public ColumnSpec Left;
            public ColumnSpec Right;
            /// <summary>Panel size; zero = <see cref="PanelSize"/>.</summary>
            public Vector2 Size;
            /// <summary>Width share of the left column (0 = equal columns).</summary>
            public float LeftWeight;
        }

        private static readonly PanelSpec[] Panels =
        {
            new PanelSpec { Name = "Profile", Component = typeof(ProfilePanel), RightSide = false,
                Left = new ColumnSpec(BarKind.None, 0), Right = new ColumnSpec(BarKind.Progress, 0) },
            new PanelSpec { Name = "Shop", Component = typeof(ShopPanel), RightSide = false,
                Left = new ColumnSpec(BarKind.None, 0), Right = new ColumnSpec(BarKind.None, 0) },
            new PanelSpec { Name = "Quests", Component = typeof(QuestsPanel), RightSide = false,
                Left = new ColumnSpec(BarKind.None, 0), Right = new ColumnSpec(BarKind.Progress, 2) },
            new PanelSpec { Name = "Settings", Component = typeof(SettingsPanel), RightSide = false,
                Left = new ColumnSpec(BarKind.None, 0), Right = new ColumnSpec(BarKind.None, 0),
                Size = new Vector2(940f, 500f), LeftWeight = 0.62f },
            new PanelSpec { Name = "Inventory", Component = typeof(InventoryPanel), RightSide = true,
                Left = new ColumnSpec(BarKind.Cargo, 2), Right = new ColumnSpec(BarKind.None, 1) },
            new PanelSpec { Name = "Train", Component = typeof(TrainPanel), RightSide = true,
                Left = new ColumnSpec(BarKind.None, 1), Right = new ColumnSpec(BarKind.Condition, 1) },
            new PanelSpec { Name = "Route", Component = typeof(RoutePanel), RightSide = true,
                Left = new ColumnSpec(BarKind.None, 3), Right = new ColumnSpec(BarKind.None, 0) },
            new PanelSpec { Name = "Fleet", Component = typeof(FleetPanel), RightSide = true,
                Left = new ColumnSpec(BarKind.None, 1), Right = new ColumnSpec(BarKind.Progress, 0),
                Size = new Vector2(980f, 440f), LeftWeight = 1.6f },
        };

        public static string PanelPrefabPath(string name) => $"{WidgetPrefabDir}/PF_Panel_{name}.prefab";

        private static UiTheme theme;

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
            BuildAssets();
            InstallInScene(canvas);
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            EditorSceneManager.SaveScene(canvas.gameObject.scene);
            SceneSyncTools.Sync();
            Debug.Log("[TrainIdle] Widget UI rebuilt: theme, prefabs and scene layout are up to date.");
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

        /// <summary>Theme, widget prefabs and the re-skinned map / strip prefabs.</summary>
        public static UiTheme BuildAssets()
        {
            theme = EnsureTheme();
            EnsureFolder(WidgetPrefabDir);

            ReskinMiniMapPrefab();
            ReskinBottomStripPrefab();

            UiListRow row = BuildRowPrefab();
            BuildLeftRailPrefab();
            BuildTrainRailPrefab();
            BuildControlPanelPrefab();
            foreach (PanelSpec spec in Panels)
                BuildPanelPrefab(spec, row);
            TechSlotCard card = BuildTechCardPrefab();
            BuildResearchPanelPrefab(row, card);
            BuildMapPanelPrefab(row);

            RetireLegacyPrefabs();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return theme;
        }

        public static UiTheme EnsureTheme()
        {
            EnsureFolder(ThemeArtDir);
            UiTheme t = AssetDatabase.LoadAssetAtPath<UiTheme>(ThemeAssetPath);
            if (t == null)
            {
                t = ScriptableObject.CreateInstance<UiTheme>();
                AssetDatabase.CreateAsset(t, ThemeAssetPath);
            }

            SerializedObject so = new SerializedObject(t);
            int missing = 0;
            foreach ((string field, string file, int border) in Slots)
            {
                SerializedProperty prop = so.FindProperty(field);
                if (prop == null) continue;
                // Keep a sprite you pointed the slot at yourself; only fill empty slots or our own PNGs.
                Sprite current = prop.objectReferenceValue as Sprite;
                string path = $"{ThemeArtDir}/{file}.png";
                bool ours = current == null || AssetDatabase.GetAssetPath(current) == path;
                if (!ours) continue;

                Sprite sprite = ImportThemeSprite(path, border);
                if (sprite == null) missing++;
                prop.objectReferenceValue = sprite;
            }

            SerializedProperty fontProp = so.FindProperty("font");
            if (fontProp != null && fontProp.objectReferenceValue == null)
                fontProp.objectReferenceValue = UiBuilder.DefaultFont;

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(t);
            if (missing > 0)
                Debug.LogWarning($"[TrainIdle] {missing} theme sprite PNG(s) are missing under {ThemeArtDir}; those slots stay empty.");
            return t;
        }

        /// <summary>Imports a theme PNG as a crisp sprite the first time; later imports keep your own settings.</summary>
        private static Sprite ImportThemeSprite(string path, int border)
        {
            if (!File.Exists(path)) return null;
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                ti = AssetImporter.GetAtPath(path) as TextureImporter;
            }
            if (ti != null && ti.userData != ThemeImportMarker)
            {
                Vector4? b = border > 0 ? new Vector4(border, border, border, border) : (Vector4?)null;
                PixelArtSpritePostprocessor.ConfigureAsPixelArtSprite(ti, b, ThemePixelsPerUnit);
                if (border <= 0) ti.spriteBorder = Vector4.zero;
                ti.userData = ThemeImportMarker;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ------------------------------------------------------------------ Re-skins

        private static void ReskinMiniMapPrefab()
        {
            string path = WidgetPrefabAndSceneBuilder.MiniMapPrefabPath;
            if (!File.Exists(path)) return;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Place((RectTransform)root.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                    Vector2.zero, new Vector2(MapWidth, MapHeight));

                Transform frame = root.transform.Find("DeviceFrame");
                Transform screen = root.transform.Find("DeviceFrame/MapScreen");
                SetSprite(frame, theme.panelFrame, true);
                SetSprite(screen, theme.mapScreen, true);

                Transform tab = root.transform.Find("TopModeTab");
                SetSprite(tab, theme.mapMoneyTab, true);
                if (tab != null)
                {
                    ((RectTransform)tab).sizeDelta = new Vector2(240f, 30f);
                    Text lbl = tab.GetComponentInChildren<Text>(true);
                    if (lbl != null) { lbl.text = "$0   +$0/m"; lbl.color = theme.textMain; }
                }

                SetSprite(root.transform.Find("DeviceFrame/MapScreen/ZoomBadge"), theme.toastBackground, true);
                SetSprite(root.transform.Find("DeviceFrame/MapScreen/ZoomInButton"), theme.buttonSecondary, true);
                SetSprite(root.transform.Find("DeviceFrame/MapScreen/ZoomOutButton"), theme.buttonSecondary, true);
                SetSprite(root.transform.Find("DeviceFrame/MapScreen/GlobalLayer/RegionPineValley"), theme.buttonAccent, true);
                SetSprite(root.transform.Find("DeviceFrame/MapScreen/GlobalLayer/GlobalLink_1"), theme.mapTrackLine, false);
                SetSprite(root.transform.Find("DeviceFrame/MapScreen/GlobalLayer/GlobalLink_2"), theme.mapTrackLine, false);
                SetSprite(root.transform.Find("DeviceFrame/MapScreen/CloseUpLayer/TelemetryCard/ProgressBarBg"), theme.barBackground, true);
                SetSprite(root.transform.Find("DeviceFrame/MapScreen/CloseUpLayer/TelemetryCard/ProgressBarBg/Fill"), theme.barFillProgress, true);

                Transform tracks = root.transform.Find("DeviceFrame/MapScreen/RegionLayer/TracksContainer");
                if (tracks != null)
                    for (int i = 0; i < tracks.childCount; i++)
                        SetSprite(tracks.GetChild(i), theme.mapTrackLine, false);

                // Zoom badge moves right to make room for the route icon in the top-left corner.
                Transform badge = root.transform.Find("DeviceFrame/MapScreen/ZoomBadge");
                if (badge != null) ((RectTransform)badge).anchoredPosition = new Vector2(44f, -8f);

                if (screen != null && screen.Find("RouteIconButton") == null)
                {
                    Image icon = MakeImage("RouteIconButton", screen, theme.mapRouteIcon, false, raycast: true);
                    Place(icon.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(8f, -8f), new Vector2(30f, 30f));
                    Button b = icon.gameObject.AddComponent<Button>();
                    b.targetGraphic = icon;
                }
                else if (screen != null)
                {
                    SetSprite(screen.Find("RouteIconButton"), theme.mapRouteIcon, false);
                }

                MiniMapWidgetView view = root.GetComponent<MiniMapWidgetView>();
                if (view != null)
                {
                    view.ConfigureLineSprites(theme.mapTrackLine, theme.mapRouteHighlight);
                    view.ConfigureAttentionBadge(theme.badge);
                    SerializedObject so = new SerializedObject(view);
                    SetColor(so, "defaultTrackColor", Color.white);
                    SetColor(so, "scenicTrackColor", new Color(0.70f, 1.00f, 0.75f, 1f));
                    SetColor(so, "activeRouteHighlightColor", Color.white);
                    SetColor(so, "lockedTrackColor", new Color(1f, 1f, 1f, 0.25f));
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                ApplyFont(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ReskinBottomStripPrefab()
        {
            string path = WidgetPrefabAndSceneBuilder.BottomStripPrefabPath;
            if (!File.Exists(path)) return;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                PlaceStrip((RectTransform)root.transform);
                SetSprite(root.transform.Find("BottomBar"), theme.stripBottomBar, true);
                Transform ballast = root.transform.Find("Ballast");
                SetSprite(ballast, theme.stripBallast, false);
                if (ballast != null && ballast.TryGetComponent(out Image bi)) bi.type = Image.Type.Tiled;
                ApplyFont(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void PlaceStrip(RectTransform rt)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.offsetMin = new Vector2(LeftRailWidth, 0f);
            rt.offsetMax = new Vector2(-(TrainRailWidth + ControlPanelWidth + MapWidth), StripHeight);
        }

        // ------------------------------------------------------------------ Prefabs

        private static UiListRow BuildRowPrefab()
        {
            GameObject go = new GameObject("PF_UiListRow", typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(300f, RowHeight);
            Image frame = go.AddComponent<Image>();
            frame.sprite = theme.listRow;
            frame.type = Image.Type.Sliced;
            frame.raycastTarget = true;
            CanvasGroup group = go.AddComponent<CanvasGroup>();
            UnityEngine.UI.LayoutElement le = go.AddComponent<UnityEngine.UI.LayoutElement>();
            le.minHeight = RowHeight;
            le.preferredHeight = RowHeight;

            Image icon = MakeImage("Icon", rt, theme.itemSlot, false);
            Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(6f, 0f), new Vector2(32f, 32f));
            icon.preserveAspect = true;

            RectTransform textArea = MakeRect("TextArea", rt);
            Stretch(textArea, new Vector2(46f, 4f), new Vector2(-162f, -3f));

            Text title = MakeText("Title", textArea, "Row title", 13, theme.textMain, TextAnchor.UpperLeft, FontStyle.Bold);
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(0f, 18f));
            title.verticalOverflow = VerticalWrapMode.Truncate;

            Text subtitle = MakeText("Subtitle", textArea, "Subtitle", 10, theme.textMuted, TextAnchor.UpperLeft);
            // Two lines of subtitle (tech effects, requirements) above the row's progress bar.
            Stretch(subtitle.rectTransform, new Vector2(0f, 7f), new Vector2(0f, -16f));
            subtitle.verticalOverflow = VerticalWrapMode.Truncate;

            UiBar bar = MakeBar("Bar", textArea, new[] { theme.barFillProgress }, markers: 0, label: false);
            Place((RectTransform)bar.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 0f), new Vector2(0f, 6f));

            UiButton a = MakeButton("ButtonA", rt, "Action", 11);
            Place((RectTransform)a.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-6f, 0f), new Vector2(72f, 28f));
            UiButton b = MakeButton("ButtonB", rt, "Other", 11);
            Place((RectTransform)b.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-84f, 0f), new Vector2(72f, 28f));

            UiListRow row = go.AddComponent<UiListRow>();
            row.Configure(frame, icon, textArea, title, subtitle, bar, a, b, group, theme.listRow, theme.listRowHighlight);
            return SavePrefab<UiListRow>(go, RowPrefabPath);
        }

        private static void BuildLeftRailPrefab()
        {
            GameObject go = new GameObject("PF_LeftRail", typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            Place(rt, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(LeftRailWidth, StripHeight));
            Image bg = go.AddComponent<Image>();
            bg.sprite = theme.railFrame;
            bg.type = Image.Type.Sliced;

            (WidgetPanelId id, Sprite icon, string name)[] buttons =
            {
                (WidgetPanelId.Profile, theme.iconProfile, "ProfileButton"),
                (WidgetPanelId.Shop, theme.iconShop, "ShopButton"),
                (WidgetPanelId.Quests, theme.iconQuests, "QuestsButton"),
                (WidgetPanelId.Settings, theme.iconSettings, "SettingsButton"),
            };
            for (int i = 0; i < buttons.Length; i++)
            {
                WidgetRailButton b = MakeRailButton(buttons[i].name, rt, buttons[i].id, buttons[i].icon, new Vector2(52f, 46f), 30f);
                Place((RectTransform)b.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -10f - i * 53f), new Vector2(52f, 46f));
            }
            SavePrefab<RectTransform>(go, LeftRailPrefabPath);
        }

        private static void BuildTrainRailPrefab()
        {
            GameObject go = new GameObject("PF_TrainRail", typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            Place(rt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-(ControlPanelWidth + MapWidth), 0f), new Vector2(TrainRailWidth, StripHeight));
            Image bg = go.AddComponent<Image>();
            bg.sprite = theme.railFrame;
            bg.type = Image.Type.Sliced;

            (WidgetPanelId id, Sprite icon, string name)[] buttons = TrainRailButtons();
            for (int i = 0; i < buttons.Length; i++)
            {
                WidgetRailButton b = MakeRailButton(buttons[i].name, rt, buttons[i].id, buttons[i].icon, new Vector2(40f, 40f), 26f);
                Place((RectTransform)b.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -10f - i * 52f), new Vector2(40f, 40f));
                if (buttons[i].id == WidgetPanelId.Fleet)
                {
                    // Small arrow in the corner: next train line without opening the Fleet panel.
                    Image arrow = MakeImage("NextLineButton", b.transform, theme.iconCycleTrain != null ? theme.iconCycleTrain : theme.buttonSecondary,
                        false, raycast: true);
                    Place(arrow.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f),
                        new Vector2(2f, 2f), new Vector2(18f, 18f));
                    Button cycle = arrow.gameObject.AddComponent<Button>();
                    cycle.targetGraphic = arrow;
                    SetButtonColors(cycle);
                    b.SetCycleButton(cycle);
                    arrow.gameObject.SetActive(false);
                    Transform badge = b.transform.Find("Badge");
                    if (badge != null) ((RectTransform)badge).sizeDelta = new Vector2(26f, 18f);
                }
            }
            SavePrefab<RectTransform>(go, TrainRailPrefabPath);
        }

        /// <summary>Train rail, top to bottom: Map, Train lines, Inventory, Tech tree (Train &amp; upgrades opens from Train lines).</summary>
        private static (WidgetPanelId id, Sprite icon, string name)[] TrainRailButtons() => new[]
        {
            (WidgetPanelId.Map, theme.mapRouteIcon != null ? theme.mapRouteIcon : theme.iconTrain, "MapButton"),
            (WidgetPanelId.Fleet, theme.iconSwitchTrain, "FleetButton"),
            (WidgetPanelId.Inventory, theme.iconInventory, "InventoryButton"),
            (WidgetPanelId.Research, theme.iconResearch != null ? theme.iconResearch : theme.iconFreeSlot, "ResearchButton"),
        };

        private static void BuildControlPanelPrefab()
        {
            GameObject go = new GameObject("PF_ControlPanel", typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            Place(rt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-MapWidth, 0f), new Vector2(ControlPanelWidth, StripHeight));
            Image bg = go.AddComponent<Image>();
            bg.sprite = theme.controlPanelBody;
            bg.type = Image.Type.Sliced;

            // Decoration only for now (sprite slots in UiTheme ▸ Control panel).
            for (int i = 0; i < 3; i++)
            {
                Image slider = MakeImage($"Slider_{i}", rt, theme.controlPanelSlider, false);
                Place(slider.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(22f + i * 24f, -14f), new Vector2(20f, 64f));
            }
            for (int i = 0; i < 3; i++)
            {
                Image lamp = MakeImage($"Lamp_{i}", rt, theme.controlPanelLamp, false);
                Place(lamp.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(22f + i * 24f, -88f), new Vector2(16f, 16f));
            }
            Image gauge = MakeImage("Gauge", rt, theme.controlPanelGauge, false);
            Place(gauge.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -112f), new Vector2(56f, 56f));
            Image lever = MakeImage("Lever", rt, theme.controlPanelLever, false);
            Place(lever.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 12f), new Vector2(24f, 48f));
            SavePrefab<RectTransform>(go, ControlPanelPrefabPath);
        }

        private static void BuildPanelPrefab(PanelSpec spec, UiListRow rowPrefab)
        {
            GameObject go = new GameObject($"PF_Panel_{spec.Name}", typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            if (spec.RightSide)
                Place(rt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                    new Vector2(-(MapWidth + 8f), PanelBottom), spec.Size.sqrMagnitude > 1f ? spec.Size : PanelSize);
            else
                Place(rt, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(LeftRailWidth + 8f, PanelBottom),
                    spec.Size.sqrMagnitude > 1f ? spec.Size : PanelSize);

            Image frame = go.AddComponent<Image>();
            frame.sprite = theme.panelFrame;
            frame.type = Image.Type.Sliced;
            frame.raycastTarget = true;

            Image tab = MakeImage("TitleTab", rt, theme.panelTitleTab, true);
            Place(tab.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(12f, -8f), new Vector2(240f, 26f));
            Text title = MakeText("Title", tab.rectTransform, spec.Name, 14, theme.textMain, TextAnchor.MiddleLeft, FontStyle.Bold);
            Stretch(title.rectTransform, new Vector2(10f, 0f), new Vector2(-8f, 0f));

            Image close = MakeImage("CloseButton", rt, theme.panelCloseButton, false, raycast: true);
            Place(close.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-10f, -8f), new Vector2(26f, 26f));
            Button closeBtn = close.gameObject.AddComponent<Button>();
            closeBtn.targetGraphic = close;

            RectTransform body = MakeRect("Body", rt);
            Stretch(body, new Vector2(12f, 12f), new Vector2(-12f, -42f));
            UnityEngine.UI.HorizontalLayoutGroup hl = body.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hl.spacing = 12f;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = true;
            hl.childForceExpandHeight = true;

            PanelColumn left = MakeColumn("LeftColumn", body, spec.Left, rowPrefab);
            if (spec.LeftWeight > 0f && left.TryGetComponent(out UnityEngine.UI.LayoutElement leftLe))
            {
                leftLe.flexibleWidth = spec.LeftWeight;
                leftLe.preferredWidth = 100f * spec.LeftWeight;
            }
            PanelColumn right = MakeColumn("RightColumn", body, spec.Right, rowPrefab);

            WidgetPanel panel = (WidgetPanel)go.AddComponent(spec.Component);
            panel.Configure(title, closeBtn, left, right);
            SavePrefab<RectTransform>(go, PanelPrefabPath(spec.Name));
        }

        // ------------------------------------------------------------------ Research (tech tree)

        /// <summary>One box of the tree (TechTreeLayout.CellWidth × CellHeight): frame per state, icon, title, status, progress.</summary>
        private static TechSlotCard BuildTechCardPrefab()
        {
            GameObject go = new GameObject("PF_TechSlotCard", typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(170f, 74f); // TechTreeLayout sizes each placed card
            Image frame = go.AddComponent<Image>();
            frame.sprite = theme.techCardLocked;
            frame.type = Image.Type.Sliced;
            frame.raycastTarget = true;
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = frame;
            SetButtonColors(btn);
            CanvasGroup group = go.AddComponent<CanvasGroup>();

            Image icon = MakeImage("Icon", rt, null, false);
            Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(7f, 2f), new Vector2(46f, 46f));
            icon.preserveAspect = true;

            Text title = MakeText("Title", rt, "Model", 12, theme.textMain, TextAnchor.UpperLeft, FontStyle.Bold);
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(58f, -6f), new Vector2(-64f, 18f));
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 9;
            title.resizeTextMaxSize = 12;

            Text status = MakeText("Status", rt, "", 10, theme.textMuted, TextAnchor.UpperLeft);
            Place(status.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(58f, -25f), new Vector2(-64f, 34f));

            UiBar bar = MakeBar("Progress", rt, new[] { theme.barFillProgress }, markers: 0, label: false);
            Place((RectTransform)bar.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 5f), new Vector2(-14f, 7f));
            bar.gameObject.SetActive(false);

            Image outline = MakeImage("Selected", rt, theme.techCardSelected, true);
            Stretch(outline.rectTransform, new Vector2(-3f, -3f), new Vector2(3f, 3f));
            outline.gameObject.SetActive(false);

            TechSlotCard card = go.AddComponent<TechSlotCard>();
            card.Configure(btn, frame, icon, outline, title, status, bar, group,
                theme.techCardLocked, theme.techCardAvailable, theme.techCardResearching, theme.techCardResearched);
            return SavePrefab<TechSlotCard>(go, TechCardPrefabPath);
        }

        /// <summary>
        /// PF_Panel_Research: title tab, one button per tree tab along the top, a status line, the scrolling tree grid
        /// (both axes) and the detail column on the right.
        /// </summary>
        private static void BuildResearchPanelPrefab(UiListRow rowPrefab, TechSlotCard cardPrefab)
        {
            GameObject go = new GameObject($"PF_Panel_{ResearchPanelName}", typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            Place(rt, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(LeftRailWidth + 8f, PanelBottom), ResearchPanelSize);
            Image frame = go.AddComponent<Image>();
            frame.sprite = theme.panelFrame;
            frame.type = Image.Type.Sliced;
            frame.raycastTarget = true;

            Image tabImg = MakeImage("TitleTab", rt, theme.panelTitleTab, true);
            Place(tabImg.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(12f, -8f), new Vector2(160f, 26f));
            Text title = MakeText("Title", tabImg.rectTransform, "Research", 14, theme.textMain, TextAnchor.MiddleLeft, FontStyle.Bold);
            Stretch(title.rectTransform, new Vector2(10f, 0f), new Vector2(-8f, 0f));

            Image close = MakeImage("CloseButton", rt, theme.panelCloseButton, false, raycast: true);
            Place(close.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-10f, -8f), new Vector2(26f, 26f));
            Button closeBtn = close.gameObject.AddComponent<Button>();
            closeBtn.targetGraphic = close;

            // Tab buttons (one per tree; spare ones hide themselves).
            RectTransform tabBar = MakeRect("Tabs", rt);
            Place(tabBar, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(184f, -8f), new Vector2(4 * 166f, 26f));
            UnityEngine.UI.HorizontalLayoutGroup tl = tabBar.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            tl.spacing = 6f;
            tl.childControlWidth = true;
            tl.childControlHeight = true;
            tl.childForceExpandWidth = false;
            tl.childForceExpandHeight = true;
            List<UiButton> tabs = new List<UiButton>();
            for (int i = 0; i < 4; i++)
            {
                UiButton b = MakeButton($"Tab_{i}", tabBar, "Tab", 13);
                UnityEngine.UI.LayoutElement le = b.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                le.preferredWidth = 160f;
                tabs.Add(b);
            }

            Text status = MakeText("Status", rt, "", 11, theme.textMuted, TextAnchor.MiddleRight);
            Place(status.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-44f, -8f), new Vector2(-(184f + 4 * 166f + 52f), 26f));

            RectTransform body = MakeRect("Body", rt);
            Stretch(body, new Vector2(12f, 12f), new Vector2(-12f, -42f));

            // Tree grid: inset + ScrollRect (both axes) + masked viewport + content (filled by TechTreeGridView).
            Image gridBg = MakeImage("TreeGrid", body, theme.panelInset, true, raycast: true);
            gridBg.rectTransform.anchorMin = Vector2.zero;
            gridBg.rectTransform.anchorMax = Vector2.one;
            gridBg.rectTransform.offsetMin = Vector2.zero;
            gridBg.rectTransform.offsetMax = new Vector2(-(ResearchDetailWidth + 12f), 0f);
            UnityEngine.UI.ScrollRect scroll = gridBg.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            scroll.horizontal = true;
            scroll.vertical = true;
            scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            scroll.inertia = true;

            RectTransform viewport = MakeRect("Viewport", gridBg.rectTransform);
            Stretch(viewport, new Vector2(4f, 4f), new Vector2(-4f, -4f));
            viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            RectTransform content = MakeRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(800f, 600f);
            scroll.viewport = viewport;
            scroll.content = content;

            // Label template lives outside Content (Content is cleared on every rebuild).
            Text template = MakeText("LabelTemplate", gridBg.rectTransform, "Label", 12, theme.textMain, TextAnchor.MiddleLeft);
            template.horizontalOverflow = HorizontalWrapMode.Wrap;
            template.raycastTarget = false;
            template.gameObject.SetActive(false);

            TechTreeGridView grid = gridBg.gameObject.AddComponent<TechTreeGridView>();
            grid.Configure(scroll, content, cardPrefab, template, theme.techConnector, theme.techConnectorActive,
                theme.techConnectorAnyOf, theme.techEraFrame, theme.techLaneHeader);

            // Detail column on the right (progress bar + one footer for Research / Cancel / Craft).
            PanelColumn detail = MakeColumn("DetailColumn", body, new ColumnSpec(BarKind.Progress, 1), rowPrefab);
            RectTransform drt = (RectTransform)detail.transform;
            drt.anchorMin = new Vector2(1f, 0f);
            drt.anchorMax = new Vector2(1f, 1f);
            drt.pivot = new Vector2(1f, 0.5f);
            drt.offsetMin = new Vector2(-ResearchDetailWidth, 0f);
            drt.offsetMax = Vector2.zero;

            TechTreePanel panel = go.AddComponent<TechTreePanel>();
            panel.Configure(title, closeBtn, null, detail);
            panel.ConfigureResearch(grid, tabs.ToArray(), status);
            SavePrefab<RectTransform>(go, PanelPrefabPath(ResearchPanelName));
        }

        // ------------------------------------------------------------------ Map (big world map)

        /// <summary>
        /// PF_Panel_Map: title tab, close, a drag area, the masked map viewport (MapZoomPan + Content that the map is
        /// copied into at runtime), zoom / fit / next-line buttons and a hint, and the plan column on the right.
        /// </summary>
        private static void BuildMapPanelPrefab(UiListRow rowPrefab)
        {
            GameObject go = new GameObject($"PF_Panel_{MapPanelName}", typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            Place(rt, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(LeftRailWidth + 8f, PanelBottom), MapPanelSize);
            Image frame = go.AddComponent<Image>();
            frame.sprite = theme.panelFrame;
            frame.type = Image.Type.Sliced;
            frame.raycastTarget = true;

            // Grab the header to move the window (behind the tab and close button).
            Image dragImg = MakeImage("DragArea", rt, null, false, raycast: true);
            dragImg.color = new Color(1f, 1f, 1f, 0f);
            Place(dragImg.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 40f));
            PanelDragHandle handle = dragImg.gameObject.AddComponent<PanelDragHandle>();

            Image tabImg = MakeImage("TitleTab", rt, theme.panelTitleTab, true);
            Place(tabImg.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(12f, -8f), new Vector2(200f, 26f));
            Text title = MakeText("Title", tabImg.rectTransform, "Map", 14, theme.textMain, TextAnchor.MiddleLeft, FontStyle.Bold);
            Stretch(title.rectTransform, new Vector2(10f, 0f), new Vector2(-8f, 0f));

            Image close = MakeImage("CloseButton", rt, theme.panelCloseButton, false, raycast: true);
            Place(close.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-10f, -8f), new Vector2(26f, 26f));
            Button closeBtn = close.gameObject.AddComponent<Button>();
            closeBtn.targetGraphic = close;

            RectTransform body = MakeRect("Body", rt);
            Stretch(body, new Vector2(12f, 12f), new Vector2(-12f, -42f));

            // Map view: inset frame, masked viewport that takes wheel / drag, content the map is copied into.
            Image mapBg = MakeImage("MapView", body, theme.panelInset, true);
            mapBg.rectTransform.anchorMin = Vector2.zero;
            mapBg.rectTransform.anchorMax = Vector2.one;
            mapBg.rectTransform.offsetMin = Vector2.zero;
            mapBg.rectTransform.offsetMax = new Vector2(-(MapSideWidth + 12f), 0f);

            Image viewImg = MakeImage("Viewport", mapBg.rectTransform, null, false, raycast: true);
            viewImg.color = new Color(0.10f, 0.11f, 0.16f, 1f); // around the map when zoomed out
            Stretch(viewImg.rectTransform, new Vector2(4f, 4f), new Vector2(-4f, -4f));
            viewImg.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            MapZoomPan zoomPan = viewImg.gameObject.AddComponent<MapZoomPan>();
            RectTransform content = MakeRect("Content", viewImg.rectTransform);
            Place(content, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(408f, 247f));
            zoomPan.Content = content;

            UiButton plus = MakeButton("ZoomInButton", mapBg.rectTransform, "+", 16);
            Place((RectTransform)plus.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -12f), new Vector2(36f, 32f));
            UiButton minus = MakeButton("ZoomOutButton", mapBg.rectTransform, "-", 16);
            Place((RectTransform)minus.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -48f), new Vector2(36f, 32f));
            UiButton fit = MakeButton("FitButton", mapBg.rectTransform, "Fit", 12);
            Place((RectTransform)fit.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -84f), new Vector2(36f, 28f));
            UiButton next = MakeButton("NextLineButton", mapBg.rectTransform, "Next line", 12);
            Place((RectTransform)next.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -12f), new Vector2(120f, 30f));

            Image hintBg = MakeImage("Hint", mapBg.rectTransform, theme.toastBackground, true);
            Place(hintBg.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(12f, 12f), new Vector2(470f, 26f));
            Text hint = MakeText("Text", hintBg.rectTransform, "Click stations to plan the line · scroll to zoom · drag to move", 11, theme.textMain, TextAnchor.MiddleLeft);
            Stretch(hint.rectTransform, new Vector2(10f, 0f), new Vector2(-8f, 0f));
            hint.raycastTarget = false;
            hintBg.raycastTarget = false;

            // Plan column on the right (draft stops; footers: mode, clear, apply).
            PanelColumn plan = MakeColumn("PlanColumn", body, new ColumnSpec(BarKind.None, 3), rowPrefab);
            RectTransform prt = (RectTransform)plan.transform;
            prt.anchorMin = new Vector2(1f, 0f);
            prt.anchorMax = new Vector2(1f, 1f);
            prt.pivot = new Vector2(1f, 0.5f);
            prt.offsetMin = new Vector2(-MapSideWidth, 0f);
            prt.offsetMax = Vector2.zero;

            MapPanel panel = go.AddComponent<MapPanel>();
            panel.Configure(title, closeBtn, null, plan);
            panel.ConfigureMap(viewImg.rectTransform, content, zoomPan, plus, minus, fit, next, hint);
            SerializedObject pso = new SerializedObject(panel);
            SerializedProperty dh = pso.FindProperty("dragHandle");
            if (dh != null) { dh.objectReferenceValue = handle; pso.ApplyModifiedPropertiesWithoutUndo(); }
            SavePrefab<RectTransform>(go, PanelPrefabPath(MapPanelName));
        }

        /// <summary>
        /// Adds the Map panel and the new train rail (Map, Train lines, Inventory, Tech tree) to the open scene without
        /// rebuilding anything else, so hand edits elsewhere stay.
        /// </summary>
        [MenuItem("TrainIdle/UI/Install Map Panel & New Train Rail (keeps hand edits)", priority = 22)]
        public static void InstallMapPanelFromMenu()
        {
            string report = InstallMapPanel();
            EditorUtility.DisplayDialog("Install Map Panel", report, "OK");
        }

        public static string InstallMapPanel()
        {
            Canvas canvas = FindWidgetCanvas();
            if (canvas == null) return "WidgetCanvas not found: open Bootstrap.unity first.";
            theme = EnsureTheme();
            UiListRow row = AssetDatabase.LoadAssetAtPath<UiListRow>(RowPrefabPath);
            if (row == null) return "PF_UiListRow is missing: run Rebuild Widget UI once.";
            BuildMapPanelPrefab(row);
            List<string> done = new List<string>();

            WidgetHudController controller = canvas.GetComponentInChildren<WidgetHudController>(true);
            if (controller == null) return "WidgetHud not found in the scene.";

            // 1. Panel instance under WidgetHud/Panels, registered with the controller.
            SerializedObject so = new SerializedObject(controller);
            SerializedProperty panelsProp = so.FindProperty("panels");
            MapPanel existing = canvas.GetComponentInChildren<MapPanel>(true);
            if (existing == null)
            {
                Transform panelsRoot = controller.transform.Find("Panels");
                if (panelsRoot == null) panelsRoot = controller.transform;
                RectTransform inst = InstantiateAt(PanelPrefabPath(MapPanelName), panelsRoot);
                if (inst == null) return "Couldn't create the Map panel.";
                inst.gameObject.SetActive(false);
                existing = inst.GetComponent<MapPanel>();
                done.Add("Map panel added");
            }
            bool listed = false;
            for (int i = 0; i < panelsProp.arraySize; i++)
                if (panelsProp.GetArrayElementAtIndex(i).objectReferenceValue == existing) listed = true;
            if (!listed)
            {
                panelsProp.arraySize++;
                panelsProp.GetArrayElementAtIndex(panelsProp.arraySize - 1).objectReferenceValue = existing;
                done.Add("registered with the HUD");
            }
            so.ApplyModifiedProperties();

            // 2. Train rail: same buttons re-ordered and re-pointed (Train becomes Map), in the prefab and the scene.
            string prefabNote = ApplyTrainRailLayout(TrainRailPrefabPath);
            if (prefabNote != null) done.Add(prefabNote);
            Transform rail = controller.transform.Find("TrainRail");
            if (rail != null && ApplyTrainRailLayout(rail)) done.Add("scene train rail re-ordered");

            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            EditorSceneManager.SaveScene(canvas.gameObject.scene);
            return done.Count == 0 ? "Already installed." : string.Join(", ", done) + ".";
        }

        private static string ApplyTrainRailLayout(string prefabPath)
        {
            if (!File.Exists(prefabPath)) return null;
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                if (!ApplyTrainRailLayout(root.transform)) return null;
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                return "PF_TrainRail updated";
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>Map, Train lines, Inventory, Tech tree from top to bottom. The old Train button becomes Map.</summary>
        private static bool ApplyTrainRailLayout(Transform rail)
        {
            WidgetRailButton[] buttons = rail.GetComponentsInChildren<WidgetRailButton>(true);
            WidgetRailButton Find(WidgetPanelId id) { foreach (WidgetRailButton b in buttons) if (b.Panel == id) return b; return null; }
            WidgetRailButton map = Find(WidgetPanelId.Map) ?? Find(WidgetPanelId.Train);
            if (map == null) return false;
            bool changed = false;
            if (map.Panel != WidgetPanelId.Map)
            {
                map.SetPanel(WidgetPanelId.Map);
                map.name = "MapButton";
                Transform icon = map.transform.Find("Icon");
                if (icon != null && icon.TryGetComponent(out Image img) && theme.mapRouteIcon != null) img.sprite = theme.mapRouteIcon;
                EditorUtility.SetDirty(map);
                changed = true;
            }
            WidgetRailButton[] order = { map, Find(WidgetPanelId.Fleet), Find(WidgetPanelId.Inventory), Find(WidgetPanelId.Research) };
            for (int i = 0; i < order.Length; i++)
            {
                if (order[i] == null) continue;
                RectTransform rt = (RectTransform)order[i].transform;
                Vector2 pos = new Vector2(0f, -10f - i * 52f);
                if (rt.anchoredPosition != pos) { rt.anchoredPosition = pos; changed = true; }
                if (rt.GetSiblingIndex() != i) { rt.SetSiblingIndex(i); changed = true; }
            }
            return changed;
        }

        private static PanelColumn MakeColumn(string name, Transform parent, ColumnSpec spec, UiListRow rowPrefab)
        {
            RectTransform rt = MakeRect(name, parent);
            // Equal columns regardless of how long their text is.
            UnityEngine.UI.LayoutElement colLe = rt.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            colLe.minWidth = 100f;
            colLe.preferredWidth = 100f;
            colLe.flexibleWidth = 1f;
            colLe.layoutPriority = 2;
            UnityEngine.UI.VerticalLayoutGroup vl = rt.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vl.spacing = 5f;
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;

            Text header = MakeText("Header", rt, "Header", 13, theme.textAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
            LayoutHeight(header.gameObject, 18f);
            header.horizontalOverflow = HorizontalWrapMode.Overflow;

            Text info = MakeText("Info", rt, "Info", 11, theme.textMuted, TextAnchor.UpperLeft);

            UiBar bar = null;
            if (spec.Bar != BarKind.None)
            {
                Sprite[] fills;
                switch (spec.Bar)
                {
                    case BarKind.Condition: fills = new[] { theme.barFillCondition }; break;
                    case BarKind.Cargo: fills = new[] { theme.barFillDeliveries, theme.barFillMaterials, theme.barFillOverload }; break;
                    default: fills = new[] { theme.barFillProgress }; break;
                }
                bar = MakeBar("Bar", rt, fills, markers: 1, label: true);
                LayoutHeight(bar.gameObject, 16f);
            }

            // Scrolling list on an inset background.
            Image listBg = MakeImage("List", rt, theme.panelInset, true, raycast: true);
            UnityEngine.UI.LayoutElement listLe = listBg.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            listLe.minHeight = 60f;
            listLe.flexibleHeight = 1f;
            UnityEngine.UI.ScrollRect scroll = listBg.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 24f;

            RectTransform viewport = MakeRect("Viewport", listBg.rectTransform);
            Stretch(viewport, new Vector2(4f, 4f), new Vector2(-4f, -4f));
            viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();

            RectTransform content = MakeRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            UnityEngine.UI.VerticalLayoutGroup cl = content.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            cl.spacing = 4f;
            cl.childControlWidth = true;
            cl.childControlHeight = true;
            cl.childForceExpandWidth = true;
            cl.childForceExpandHeight = false;
            UnityEngine.UI.ContentSizeFitter fit = content.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            fit.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;

            Text empty = MakeText("EmptyHint", listBg.rectTransform, "Nothing here yet.", 11, theme.textMuted, TextAnchor.MiddleCenter);
            Stretch(empty.rectTransform, new Vector2(10f, 6f), new Vector2(-10f, -6f));
            empty.gameObject.SetActive(false);

            GameObject footerRoot = null;
            List<UiButton> footers = new List<UiButton>();
            if (spec.Footers > 0)
            {
                RectTransform footer = MakeRect("Footer", rt);
                LayoutHeight(footer.gameObject, 30f);
                UnityEngine.UI.HorizontalLayoutGroup fl = footer.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
                fl.spacing = 6f;
                fl.childControlWidth = true;
                fl.childControlHeight = true;
                fl.childForceExpandWidth = true;
                fl.childForceExpandHeight = true;
                for (int i = 0; i < spec.Footers; i++)
                    footers.Add(MakeButton($"FooterButton_{i}", footer, "Action", 12));
                footerRoot = footer.gameObject;
            }

            PanelColumn col = rt.gameObject.AddComponent<PanelColumn>();
            col.Configure(header, info, bar, listBg.gameObject, content, rowPrefab, empty, footerRoot, footers.ToArray());
            return col;
        }

        private static WidgetRailButton MakeRailButton(string name, Transform parent, WidgetPanelId id, Sprite iconSprite,
            Vector2 size, float iconSize, WidgetRailAction action = WidgetRailAction.OpenPanel)
        {
            Image bg = MakeImage(name, parent, theme.railButton, true, raycast: true);
            bg.rectTransform.sizeDelta = size;
            Button btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            SetButtonColors(btn);

            Image icon = MakeImage("Icon", bg.rectTransform, iconSprite, false);
            Place(icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(iconSize, iconSize));
            icon.preserveAspect = true;

            Image badge = MakeImage("Badge", bg.rectTransform, theme.badge, false);
            Place(badge.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(-4f, -4f), new Vector2(action == WidgetRailAction.NextTrain ? 26f : 18f, 18f));
            Text badgeText = MakeText("Label", badge.rectTransform, "!", 10, theme.textMain, TextAnchor.MiddleCenter, FontStyle.Bold);
            badgeText.horizontalOverflow = HorizontalWrapMode.Overflow;
            badge.gameObject.SetActive(false);

            WidgetRailButton rb = bg.gameObject.AddComponent<WidgetRailButton>();
            rb.Configure(id, btn, bg, theme.railButton, theme.railButtonActive, badge.gameObject, badgeText);
            rb.SetAction(action);
            if (id == WidgetPanelId.None && action == WidgetRailAction.OpenPanel)
            {
                // Free slot for a later feature: visible but inert.
                btn.interactable = false;
                CanvasGroup g = bg.gameObject.AddComponent<CanvasGroup>();
                g.alpha = 0.6f;
            }
            return rb;
        }

        private static UiButton MakeButton(string name, Transform parent, string label, int fontSize)
        {
            Image bg = MakeImage(name, parent, theme.buttonPrimary, true, raycast: true);
            bg.rectTransform.sizeDelta = new Vector2(100f, 28f);
            Button btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            SetButtonColors(btn);

            Text lbl = MakeText("Label", bg.rectTransform, label, fontSize, theme.textMain, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(lbl.rectTransform, new Vector2(4f, 2f), new Vector2(-4f, -2f));
            lbl.resizeTextForBestFit = true;
            lbl.resizeTextMinSize = 8;
            lbl.resizeTextMaxSize = fontSize;

            UiButton ub = bg.gameObject.AddComponent<UiButton>();
            ub.Configure(btn, bg, lbl, theme.buttonPrimary, theme.buttonSecondary, theme.buttonDanger,
                theme.buttonAccent, theme.buttonDisabled);
            return ub;
        }

        private static UiBar MakeBar(string name, Transform parent, Sprite[] fillSprites, int markers, bool label)
        {
            Image bg = MakeImage(name, parent, theme.barBackground, true);
            RectTransform area = MakeRect("Fills", bg.rectTransform);
            Stretch(area, new Vector2(2f, 2f), new Vector2(-2f, -2f));

            List<RectTransform> fills = new List<RectTransform>();
            for (int i = 0; i < fillSprites.Length; i++)
            {
                Image f = MakeImage($"Fill_{i}", area, fillSprites[i], true);
                f.rectTransform.anchorMin = new Vector2(0f, 0f);
                f.rectTransform.anchorMax = new Vector2(i == 0 ? 0.5f : 0f, 1f);
                f.rectTransform.offsetMin = Vector2.zero;
                f.rectTransform.offsetMax = Vector2.zero;
                fills.Add(f.rectTransform);
            }

            List<RectTransform> marks = new List<RectTransform>();
            for (int i = 0; i < markers; i++)
            {
                Image m = MakeImage($"Marker_{i}", area, theme.barMarker, false);
                m.rectTransform.anchorMin = new Vector2(0.4f, 0f);
                m.rectTransform.anchorMax = new Vector2(0.4f, 1f);
                m.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                m.rectTransform.sizeDelta = new Vector2(2f, 4f);
                m.rectTransform.anchoredPosition = Vector2.zero;
                m.gameObject.SetActive(false);
                marks.Add(m.rectTransform);
            }

            Text text = null;
            if (label)
            {
                text = MakeText("Label", bg.rectTransform, "", 10, theme.textMain, TextAnchor.MiddleCenter, FontStyle.Bold);
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
            }

            UiBar bar = bg.gameObject.AddComponent<UiBar>();
            bar.Configure(fills.ToArray(), marks.ToArray(), text);
            return bar;
        }

        // ------------------------------------------------------------------ Scene

        /// <summary>Removes the old pill / drawer HUD and installs the rails, panels and toast into WidgetCanvas.</summary>
        public static void InstallInScene(Canvas canvas)
        {
            if (canvas == null) return;
            if (theme == null) theme = EnsureTheme();
            Transform root = canvas.transform;

            // 1. Retire the old HUD.
            DestroyChild(root, "CompactHudPill");
            DestroyChild(root, "FullManagementDrawer");
            DestroyChild(root, "WidgetHud");
            foreach (MonoBehaviour mb in canvas.GetComponents<MonoBehaviour>())
                if (mb != null && mb.GetType().Name == "TrainWidgetHud")
                    Object.DestroyImmediate(mb);
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(canvas.gameObject);

            // 2. Existing views: backdrop, strip, map.
            Transform backdrop = root.Find("SimulatedDesktopBackdrop");
            ReskinBackdrop(backdrop);

            BottomStripWorldView strip = root.GetComponentInChildren<BottomStripWorldView>(true);
            if (strip != null)
            {
                PlaceStrip((RectTransform)strip.transform);
                // Re-apply in case the scene instance overrides the prefab's sprites.
                SetSprite(strip.transform.Find("BottomBar"), theme.stripBottomBar, true);
                Transform ballast = strip.transform.Find("Ballast");
                SetSprite(ballast, theme.stripBallast, false);
                if (ballast != null && ballast.TryGetComponent(out Image bi)) bi.type = Image.Type.Tiled;
            }

            MiniMapWidgetView map = root.GetComponentInChildren<MiniMapWidgetView>(true);
            Button routeButton = null;
            if (map != null)
            {
                Place((RectTransform)map.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                    Vector2.zero, new Vector2(MapWidth, MapHeight));
                Transform rb = map.transform.Find("DeviceFrame/MapScreen/RouteIconButton");
                routeButton = rb != null ? rb.GetComponent<Button>() : null;
            }

            // 3. New HUD root (on top of strip and map).
            RectTransform hud = MakeRect("WidgetHud", root);
            Stretch(hud, Vector2.zero, Vector2.zero);
            hud.SetAsLastSibling();

            RectTransform leftRail = InstantiateAt(LeftRailPrefabPath, hud);
            RectTransform trainRail = InstantiateAt(TrainRailPrefabPath, hud);
            RectTransform control = InstantiateAt(ControlPanelPrefabPath, hud);

            RectTransform panelsRoot = MakeRect("Panels", hud);
            Stretch(panelsRoot, Vector2.zero, Vector2.zero);
            List<WidgetPanel> panels = new List<WidgetPanel>();
            foreach (PanelSpec spec in Panels)
            {
                RectTransform p = InstantiateAt(PanelPrefabPath(spec.Name), panelsRoot);
                if (p == null) continue;
                p.gameObject.SetActive(false);
                panels.Add(p.GetComponent<WidgetPanel>());
            }
            RectTransform research = InstantiateAt(PanelPrefabPath(ResearchPanelName), panelsRoot);
            if (research != null)
            {
                research.gameObject.SetActive(false);
                panels.Add(research.GetComponent<WidgetPanel>());
            }
            RectTransform mapPanel = InstantiateAt(PanelPrefabPath(MapPanelName), panelsRoot);
            if (mapPanel != null)
            {
                mapPanel.gameObject.SetActive(false);
                panels.Add(mapPanel.GetComponent<WidgetPanel>());
            }

            Image toast = MakeImage("Toast", hud, theme.toastBackground, true);
            Vector2 toastRest = new Vector2((LeftRailWidth - (TrainRailWidth + ControlPanelWidth + MapWidth)) * 0.5f, StripHeight + 14f);
            Place(toast.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                toastRest, new Vector2(560f, 32f));
            CanvasGroup toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false;
            toastGroup.interactable = false;
            Text toastText = MakeText("Text", toast.rectTransform, "Feedback", 12, theme.textMain, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(toastText.rectTransform, new Vector2(10f, 2f), new Vector2(-10f, -2f));
            toastText.resizeTextForBestFit = true;
            toastText.resizeTextMinSize = 9;
            toastText.resizeTextMaxSize = 12;
            toast.gameObject.SetActive(false);

            List<WidgetRailButton> rails = new List<WidgetRailButton>();
            if (leftRail != null) rails.AddRange(leftRail.GetComponentsInChildren<WidgetRailButton>(true));
            if (trainRail != null) rails.AddRange(trainRail.GetComponentsInChildren<WidgetRailButton>(true));

            WindowControls windowControls = BuildWindowControls(hud);

            List<RectTransform> regions = new List<RectTransform>();
            if (windowControls != null) regions.Add(windowControls.Rect);
            if (leftRail != null) regions.Add(leftRail);
            if (strip != null) regions.Add((RectTransform)strip.transform);
            if (trainRail != null) regions.Add(trainRail);
            if (control != null) regions.Add(control);
            if (map != null) regions.Add((RectTransform)map.transform);

            WidgetHudController controller = hud.gameObject.AddComponent<WidgetHudController>();
            controller.Configure(backdrop != null ? backdrop.gameObject : null, strip, map, rails, routeButton, panels,
                toast.rectTransform, toastGroup, toastText, toastRest, regions);

            // Scale / width / alignment / lift / opacity of the whole widget (Settings ▸ Size & position, Look).
            UnityEngine.UI.CanvasScaler scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
            if (scaler != null) scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
            if (canvas.GetComponent<WidgetLayoutController>() == null) canvas.gameObject.AddComponent<WidgetLayoutController>();

            ApplyFont(canvas.gameObject);
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        }

        /// <summary>Hide / lock / pin buttons just above the left rail (they stay clickable while the widget is locked).</summary>
        private static WindowControls BuildWindowControls(RectTransform hud)
        {
            const float size = 22f, gap = 2f;
            RectTransform bar = MakeRect("WindowControls", hud);
            Place(bar, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(2f, StripHeight + 4f), new Vector2(size * 3f + gap * 2f + 2f, size));
            CanvasGroup group = bar.gameObject.AddComponent<CanvasGroup>();

            (Button button, Image bg) Make(string name, Sprite icon, int index, string tip)
            {
                Image bgImg = MakeImage(name, bar, theme.railButton, true, raycast: true);
                Place(bgImg.rectTransform, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(index * (size + gap), 0f), new Vector2(size, size));
                Button b = bgImg.gameObject.AddComponent<Button>();
                b.targetGraphic = bgImg;
                SetButtonColors(b);
                Image ic = MakeImage("Icon", bgImg.rectTransform, icon != null ? icon : theme.buttonSecondary, false);
                Place(ic.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16f, 16f));
                ic.preserveAspect = true;
                bgImg.gameObject.name = $"{name} ({tip})";
                return (b, bgImg);
            }

            (Button hide, Image hideBg) = Make("Hide", theme.iconHide, 0, "Ctrl+Alt+W");
            (Button lockB, Image lockBg) = Make("Lock", theme.iconLock, 1, "Ctrl+Alt+L");
            (Button pin, Image pinBg) = Make("Pin", theme.iconPin, 2, "Ctrl+Alt+T");
            WindowControls wc = bar.gameObject.AddComponent<WindowControls>();
            wc.Configure(hide, lockB, pin, hideBg, lockBg, pinBg, theme.railButton, theme.railButtonActive, group);
            return wc;
        }

        private static void ReskinBackdrop(Transform backdrop)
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
            if (hint != null && hint.TryGetComponent(out Text t))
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

        // ------------------------------------------------------------------ Helpers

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
            Transform t = parent.Find(name);
            while (t != null)
            {
                Object.DestroyImmediate(t.gameObject);
                t = parent.Find(name);
            }
        }

        private static T SavePrefab<T>(GameObject go, string path) where T : Component
        {
            ApplyFont(go);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return saved != null ? saved.GetComponent<T>() : AssetDatabase.LoadAssetAtPath<T>(path);
        }

        private static void ApplyFont(GameObject root)
        {
            Font f = theme != null && theme.font != null ? theme.font : UiBuilder.DefaultFont;
            foreach (Text t in root.GetComponentsInChildren<Text>(true))
                t.font = f;
        }

        private static RectTransform MakeRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        private static Image MakeImage(string name, Transform parent, Sprite sprite, bool sliced, bool raycast = false)
        {
            RectTransform rt = MakeRect(name, parent);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.color = Color.white;
            img.raycastTarget = raycast;
            return img;
        }

        private static Text MakeText(string name, Transform parent, string content, int size, Color color,
            TextAnchor align, FontStyle style = FontStyle.Normal)
        {
            Text t = UiBuilder.CreateText(name, parent, content, size, color, align, style);
            t.font = theme != null && theme.font != null ? theme.font : UiBuilder.DefaultFont;
            return t;
        }

        private static void SetSprite(Transform t, Sprite sprite, bool sliced)
        {
            if (t == null || sprite == null || !t.TryGetComponent(out Image img)) return;
            img.sprite = sprite;
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.color = Color.white;
        }

        private static void SetButtonColors(Button btn)
        {
            UnityEngine.UI.ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1f, 0.93f, 0.85f, 1f);
            cb.pressedColor = new Color(0.80f, 0.78f, 0.82f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = Color.white; // The disabled look comes from the buttonDisabled sprite.
            btn.colors = cb;
        }

        private static void SetColor(SerializedObject so, string field, Color c)
        {
            SerializedProperty p = so.FindProperty(field);
            if (p != null) p.colorValue = c;
        }

        private static void LayoutHeight(GameObject go, float h)
        {
            UnityEngine.UI.LayoutElement le = go.GetComponent<UnityEngine.UI.LayoutElement>();
            if (le == null) le = go.AddComponent<UnityEngine.UI.LayoutElement>();
            le.minHeight = h;
            le.preferredHeight = h;
            le.flexibleHeight = 0f; // layout groups report flexible 1 otherwise and steal the list's space
        }

        private static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void Stretch(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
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
