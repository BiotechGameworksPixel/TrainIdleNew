using System;
using System.Collections.Generic;
using System.IO;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Centralized Content, Pixel-Art &amp; Scene UI Hub (TrainIdle ▸ Content &amp; UI Hub).
    /// Provides one-click live Inspector editing &amp; creation for all Trains (Locomotives), Wagons,
    /// Cities/Stations, Regions, Tracks, Train Sets, Resources, and GameBalance, plus Scene UI
    /// navigation, Edit-Mode Management Drawer preview toggle, Mini-Map Pin syncing, and bulk Pixel Font swapping.
    /// </summary>
    public sealed class ContentAndUiHubWindow : EditorWindow
    {
        private enum HubSection
        {
            GameBalance,
            Locomotives,
            Wagons,
            Cities,
            RegionsAndTracks,
            SetsAndResources,
            QuestsAndEvents,
            SceneUiAndPrefabs
        }

        private HubSection activeSection = HubSection.Locomotives;
        private UnityEngine.Object selectedAsset;

        private VisualElement sidebarContainer;
        private VisualElement listPaneContainer;
        private ScrollView inspectorScroll;
        private Label statusBanner;

        private ObjectField bulkFontField;

        [MenuItem("TrainIdle/Content & UI Hub", priority = 1)]
        public static void Open()
        {
            ContentAndUiHubWindow wnd = GetWindow<ContentAndUiHubWindow>();
            wnd.titleContent = new GUIContent("TrainIdle Hub");
            wnd.minSize = new Vector2(880f, 560f);
            wnd.Show();
        }

        public void CreateGUI()
        {
            VisualElement root = rootVisualElement;
            root.style.flexDirection = FlexDirection.Column;
            root.style.paddingLeft = 10;
            root.style.paddingRight = 10;
            root.style.paddingTop = 8;
            root.style.paddingBottom = 8;

            // Top Header
            VisualElement topBar = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    justifyContent = Justify.SpaceBetween,
                    alignItems = Align.Center,
                    marginBottom = 8,
                    paddingBottom = 6,
                    borderBottomWidth = 1,
                    borderBottomColor = new Color(0.30f, 0.32f, 0.38f, 0.6f)
                }
            };

            Label title = new Label("Train Idle — Content, Pixel-Art & Scene UI Hub")
            {
                style =
                {
                    fontSize = 15,
                    unityFontStyleAndWeight = FontStyle.Bold
                }
            };
            topBar.Add(title);

            VisualElement topActions = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            Button rebuildDbBtn = new Button(() =>
            {
                DefinitionDatabase db = ProjectTools.RebuildDatabase();
                List<string> problems = db.Validate();
                SetStatus(problems.Count == 0
                    ? $"Database rebuilt cleanly ({db.Definitions.Count} definitions, 0 errors)."
                    : $"Database rebuilt with {problems.Count} warning(s) — check Console.");
                RefreshAllPanes();
            })
            {
                text = "Rebuild & Validate DB"
            };
            topActions.Add(rebuildDbBtn);

            Button balanceSimBtn = new Button(EconomyBalanceWindow.Open)
            {
                text = "Open Economy Simulator"
            };
            balanceSimBtn.style.marginLeft = 6;
            topActions.Add(balanceSimBtn);

            topBar.Add(topActions);
            root.Add(topBar);

            // 3-Column Body: Sidebar | Asset List | Live Inspector / Scene Controls
            VisualElement body = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    flexGrow = 1
                }
            };

            sidebarContainer = new VisualElement
            {
                style =
                {
                    width = 190,
                    marginRight = 8,
                    paddingLeft = 6,
                    paddingRight = 6,
                    paddingTop = 6,
                    paddingBottom = 6,
                    backgroundColor = new Color(0.16f, 0.17f, 0.20f, 0.70f),
                    borderTopLeftRadius = 4,
                    borderTopRightRadius = 4,
                    borderBottomLeftRadius = 4,
                    borderBottomRightRadius = 4
                }
            };
            body.Add(sidebarContainer);

            listPaneContainer = new VisualElement
            {
                style =
                {
                    width = 230,
                    marginRight = 8,
                    paddingLeft = 6,
                    paddingRight = 6,
                    paddingTop = 6,
                    paddingBottom = 6,
                    backgroundColor = new Color(0.16f, 0.17f, 0.20f, 0.50f),
                    borderTopLeftRadius = 4,
                    borderTopRightRadius = 4,
                    borderBottomLeftRadius = 4,
                    borderBottomRightRadius = 4
                }
            };
            body.Add(listPaneContainer);

            inspectorScroll = new ScrollView(ScrollViewMode.Vertical)
            {
                style =
                {
                    flexGrow = 1,
                    paddingLeft = 10,
                    paddingRight = 10,
                    paddingTop = 8,
                    paddingBottom = 10,
                    backgroundColor = new Color(0.14f, 0.15f, 0.18f, 0.45f),
                    borderTopLeftRadius = 4,
                    borderTopRightRadius = 4,
                    borderBottomLeftRadius = 4,
                    borderBottomRightRadius = 4
                }
            };
            body.Add(inspectorScroll);
            root.Add(body);

            statusBanner = new Label("Tip: Edit any variable or drop custom pixel-art Sprites directly below — changes save straight to the asset.")
            {
                style =
                {
                    marginTop = 6,
                    fontSize = 11,
                    color = new Color(0.75f, 0.86f, 0.96f)
                }
            };
            root.Add(statusBanner);

            RefreshAllPanes();
        }

        private void SwitchSection(HubSection section)
        {
            activeSection = section;
            selectedAsset = null;
            RefreshAllPanes();
        }

        private void RefreshAllPanes()
        {
            if (sidebarContainer == null) return;
            BuildSidebar();
            BuildListAndDetailPanes();
        }

        private void BuildSidebar()
        {
            sidebarContainer.Clear();
            sidebarContainer.Add(CreateSectionHeader("CONTENT & DATA"));

            AddSidebarTab("Game Balance", HubSection.GameBalance);
            AddSidebarTab("Trains (Locomotives)", HubSection.Locomotives);
            AddSidebarTab("Wagons", HubSection.Wagons);
            AddSidebarTab("Cities / Stations", HubSection.Cities);
            AddSidebarTab("Regions & Tracks", HubSection.RegionsAndTracks);
            AddSidebarTab("Sets & Resources", HubSection.SetsAndResources);
            AddSidebarTab("Quests & Travel Events", HubSection.QuestsAndEvents);

            VisualElement spacer = new VisualElement { style = { height = 10 } };
            sidebarContainer.Add(spacer);
            sidebarContainer.Add(CreateSectionHeader("SCENE, PREFABS & ART"));
            AddSidebarTab("Scene UI, Prefabs & Fonts", HubSection.SceneUiAndPrefabs);
        }

        private void AddSidebarTab(string label, HubSection section)
        {
            bool active = activeSection == section;
            Button btn = new Button(() => SwitchSection(section))
            {
                text = active ? $"▸ {label}" : label
            };
            btn.style.unityTextAlign = TextAnchor.MiddleLeft;
            btn.style.height = 26;
            btn.style.marginBottom = 3;
            if (active)
            {
                btn.style.backgroundColor = new Color(0.24f, 0.44f, 0.62f, 0.95f);
                btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            }
            sidebarContainer.Add(btn);
        }

        private void BuildListAndDetailPanes()
        {
            listPaneContainer.Clear();
            inspectorScroll.Clear();

            if (activeSection == HubSection.GameBalance)
            {
                listPaneContainer.style.display = DisplayStyle.None;
                GameBalance balance = AssetDatabase.LoadAssetAtPath<GameBalance>(ProjectTools.BalancePath);
                if (balance == null) balance = ProjectTools.EnsureStarterContent(overwriteExistingStats: false);
                selectedAsset = balance;
                RenderLiveAssetInspector(balance, "Global Game Balance (Income, Wear, Starter Loadout)");
                return;
            }

            if (activeSection == HubSection.SceneUiAndPrefabs)
            {
                listPaneContainer.style.display = DisplayStyle.None;
                BuildSceneUiAndPrefabsPane();
                return;
            }

            listPaneContainer.style.display = DisplayStyle.Flex;
            ScrollView listScroll = new ScrollView(ScrollViewMode.Vertical) { style = { flexGrow = 1 } };

            switch (activeSection)
            {
                case HubSection.Locomotives:
                    listPaneContainer.Add(CreateNewAssetButton("+ New Train / Locomotive", CreateNewLocomotive));
                    PopulateAssetButtons<LocomotiveDef>(listScroll, l => $"{l.DisplayName}  [{l.Role}]");
                    break;

                case HubSection.Wagons:
                    listPaneContainer.Add(CreateNewAssetButton("+ New Wagon", CreateNewWagon));
                    PopulateAssetButtons<WagonDef>(listScroll, w => $"{w.DisplayName}  [{w.Category}]");
                    break;

                case HubSection.Cities:
                    listPaneContainer.Add(CreateNewAssetButton("+ New City / Station", CreateNewCity));
                    Button syncPinsBtn = new Button(SyncScenePinsToAssets)
                    {
                        text = "Sync Scene Map Pins → Cities"
                    };
                    syncPinsBtn.style.marginBottom = 6;
                    listPaneContainer.Add(syncPinsBtn);
                    PopulateAssetButtons<StationDef>(listScroll, s => $"{s.DisplayName}  ({s.MapPosition.x:0},{s.MapPosition.y:0})");
                    break;

                case HubSection.RegionsAndTracks:
                    VisualElement rtCreateRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 6 } };
                    Button newRegBtn = new Button(CreateNewRegion) { text = "+ Region" };
                    newRegBtn.style.flexGrow = 1;
                    Button newTrkBtn = new Button(CreateNewTrack) { text = "+ Track" };
                    newTrkBtn.style.flexGrow = 1;
                    newTrkBtn.style.marginLeft = 4;
                    rtCreateRow.Add(newRegBtn);
                    rtCreateRow.Add(newTrkBtn);
                    listPaneContainer.Add(rtCreateRow);

                    listScroll.Add(CreateSectionHeader("REGIONS"));
                    PopulateAssetButtons<RegionDef>(listScroll, r => $"{r.DisplayName}  [{r.Biome}]");
                    listScroll.Add(CreateSectionHeader("TRACKS"));
                    PopulateAssetButtons<TrackDef>(listScroll, t => $"{t.DisplayName}  ({t.Length:0}u{(t.Scenic ? " • Scenic" : "")})");
                    break;

                case HubSection.SetsAndResources:
                    VisualElement srCreateRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 6 } };
                    Button newSetBtn = new Button(CreateNewTrainSet) { text = "+ Train Set" };
                    newSetBtn.style.flexGrow = 1;
                    Button newResBtn = new Button(CreateNewResource) { text = "+ Resource" };
                    newResBtn.style.flexGrow = 1;
                    newResBtn.style.marginLeft = 4;
                    srCreateRow.Add(newSetBtn);
                    srCreateRow.Add(newResBtn);
                    listPaneContainer.Add(srCreateRow);

                    listScroll.Add(CreateSectionHeader("TRAIN SETS"));
                    PopulateAssetButtons<TrainSetDef>(listScroll, s => $"Tier {s.Tier}: {s.DisplayName} (Max Lv.{s.UpgradeLimit})");
                    listScroll.Add(CreateSectionHeader("RESOURCES & DELIVERIES"));
                    PopulateAssetButtons<ResourceDef>(listScroll, r => $"{r.DisplayName}  [{r.Category}]");
                    break;

                case HubSection.QuestsAndEvents:
                    VisualElement qeCreateRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 6 } };
                    Button newQuestBtn = new Button(CreateNewQuest) { text = "+ Quest" };
                    newQuestBtn.style.flexGrow = 1;
                    Button newEventBtn = new Button(CreateNewTravelEvent) { text = "+ Travel Event" };
                    newEventBtn.style.flexGrow = 1;
                    newEventBtn.style.marginLeft = 4;
                    qeCreateRow.Add(newQuestBtn);
                    qeCreateRow.Add(newEventBtn);
                    listPaneContainer.Add(qeCreateRow);

                    listScroll.Add(CreateSectionHeader("CONTRACTS / QUESTS"));
                    PopulateAssetButtons<QuestDef>(listScroll, q => $"{q.DisplayName}  (${q.RewardMoney:0} • {q.RewardXp} XP)");
                    listScroll.Add(CreateSectionHeader("RANDOM TRAVEL EVENTS"));
                    PopulateAssetButtons<TravelEventDef>(listScroll, ev => $"{ev.DisplayName}  [w={ev.SelectionWeight:0.#}]");
                    break;
            }

            listPaneContainer.Add(listScroll);

            if (selectedAsset != null)
            {
                RenderLiveAssetInspector(selectedAsset, selectedAsset.name);
            }
            else
            {
                inspectorScroll.Add(new Label("Select an item on the left (or create a new one) to edit all of its stats & pixel-art sprites."));
            }
        }

        private void PopulateAssetButtons<T>(VisualElement container, Func<T, string> formatLabel) where T : GameDefinition
        {
            List<T> assets = FindAllAssets<T>();
            if (selectedAsset == null && assets.Count > 0)
                selectedAsset = assets[0];

            foreach (T item in assets)
            {
                T captured = item;
                bool isSel = selectedAsset == captured;
                Button b = new Button(() =>
                {
                    selectedAsset = captured;
                    BuildListAndDetailPanes();
                })
                {
                    text = formatLabel(captured)
                };
                b.style.unityTextAlign = TextAnchor.MiddleLeft;
                b.style.marginBottom = 3;
                b.style.height = 24;
                if (isSel)
                {
                    b.style.backgroundColor = new Color(0.24f, 0.48f, 0.34f, 0.95f);
                    b.style.unityFontStyleAndWeight = FontStyle.Bold;
                }
                container.Add(b);
            }
        }

        private void RenderLiveAssetInspector(UnityEngine.Object asset, string heading)
        {
            if (asset == null) return;

            VisualElement headerRow = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    justifyContent = Justify.SpaceBetween,
                    alignItems = Align.Center,
                    marginBottom = 8,
                    paddingBottom = 6,
                    borderBottomWidth = 1,
                    borderBottomColor = new Color(0.30f, 0.32f, 0.38f, 0.5f)
                }
            };

            Label hdr = new Label($"{heading}   ({AssetDatabase.GetAssetPath(asset)})")
            {
                style =
                {
                    fontSize = 13,
                    unityFontStyleAndWeight = FontStyle.Bold
                }
            };
            headerRow.Add(hdr);

            Button pingBtn = new Button(() =>
            {
                Selection.activeObject = asset;
                EditorGUIUtility.PingObject(asset);
            })
            {
                text = "Ping & Select in Project"
            };
            headerRow.Add(pingBtn);

            inspectorScroll.Add(headerRow);

            InspectorElement inspector = new InspectorElement(asset);
            inspectorScroll.Add(inspector);
        }

        // ---- Scene UI, Prefabs & Fonts Control Center ----

        private void BuildSceneUiAndPrefabsPane()
        {
            // Card 1: Live Scene Hierarchy Controls
            VisualElement sceneCard = CreateCard("1. Live Scene Hierarchy (Bootstrap.unity) — Select, Drag & Preview in Edit Mode");
            sceneCard.Add(new Label(
                "Every UI panel, train, wagon, station depot, parallax layer, and city pin is now a real Prefab instance inside WidgetCanvas.\n" +
                "Click any button below to select it in the Hierarchy & Scene View so you can move, resize, or restyle it directly:")
            {
                style = { whiteSpace = WhiteSpace.Normal, marginBottom = 8, fontSize = 11 }
            });

            VisualElement selectRow1 = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginBottom = 6 } };
            AddSceneSelectButton(selectRow1, "Select WidgetCanvas (HUD)", "WidgetCanvas");
            AddSceneSelectButton(selectRow1, "Select BottomTrainStrip", "WidgetCanvas/BottomTrainStrip");
            AddSceneSelectButton(selectRow1, "Select Train & Wagons", "WidgetCanvas/BottomTrainStrip/TrainVisual");
            AddSceneSelectButton(selectRow1, "Select Station Depot", "WidgetCanvas/BottomTrainStrip/StationDepot");
            AddSceneSelectButton(selectRow1, "Select Trackside Ground Pickup", "WidgetCanvas/BottomTrainStrip/GroundPickup");
            AddSceneSelectButton(selectRow1, "Select Compact HUD Pill", "WidgetCanvas/CompactHudPill");
            AddSceneSelectButton(selectRow1, "Select Management Drawer", "WidgetCanvas/FullManagementDrawer");
            AddSceneSelectButton(selectRow1, "Select Mini-Map Device", "WidgetCanvas/MiniMapDevice");
            AddSceneSelectButton(selectRow1, "Select Mini-Map City Pins", "WidgetCanvas/MiniMapDevice/DeviceFrame/MapScreen/RegionLayer/StationsContainer");
            sceneCard.Add(selectRow1);

            VisualElement sceneActionsRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 4 } };

            Button toggleDrawerBtn = new Button(ToggleManagementDrawerEditModePreview)
            {
                text = "Toggle Full Management Drawer Preview in Scene View"
            };
            toggleDrawerBtn.style.height = 28;
            toggleDrawerBtn.style.backgroundColor = new Color(0.24f, 0.44f, 0.58f, 0.95f);
            toggleDrawerBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            toggleDrawerBtn.style.marginRight = 6;
            sceneActionsRow.Add(toggleDrawerBtn);

            Button switchDrawerTabBtn = new Button(SwitchDrawerTabEditModePreview)
            {
                text = "Switch Drawer Tab Preview (Fleet ↔ Cargo & Quests)"
            };
            switchDrawerTabBtn.style.height = 28;
            switchDrawerTabBtn.style.backgroundColor = new Color(0.26f, 0.40f, 0.32f, 0.95f);
            switchDrawerTabBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            switchDrawerTabBtn.style.marginRight = 6;
            sceneActionsRow.Add(switchDrawerTabBtn);

            Button syncPinsBtn = new Button(SyncScenePinsToAssets)
            {
                text = "Sync Moved Map Pins → StationDef Assets"
            };
            syncPinsBtn.style.height = 28;
            syncPinsBtn.style.marginRight = 6;
            sceneActionsRow.Add(syncPinsBtn);

            Button refreshPreviewBtn = new Button(RefreshSceneStarterPreview)
            {
                text = "Refresh Scene Train/Map Sprites From Data"
            };
            refreshPreviewBtn.style.height = 28;
            sceneActionsRow.Add(refreshPreviewBtn);

            sceneCard.Add(sceneActionsRow);
            inspectorScroll.Add(sceneCard);

            // Card 2: Modular Prefabs & Pixel Art Folders
            VisualElement prefabCard = CreateCard("2. Modular Prefabs & Pixel-Art Sprite Folders");
            prefabCard.Add(new Label(
                "Drop new PNGs anywhere under Assets/_Project/Art/ — PixelArtSpritePostprocessor automatically imports them as Point-filtered, crisp uncompressed Pixel Art Sprites (no mipmaps, no blur).\n" +
                "Click any Prefab below to open it in Unity's Prefab Stage Editor:")
            {
                style = { whiteSpace = WhiteSpace.Normal, marginBottom = 8, fontSize = 11 }
            });

            VisualElement folderRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginBottom = 8 } };
            AddPingFolderButton(folderRow, "Ping Art/Sprites/Trains", PlaceholderPixelArtGenerator.TrainsDir);
            AddPingFolderButton(folderRow, "Ping Art/Sprites/World", PlaceholderPixelArtGenerator.WorldDir);
            AddPingFolderButton(folderRow, "Ping Art/Sprites/Items", PlaceholderPixelArtGenerator.ItemsDir);
            AddPingFolderButton(folderRow, "Ping Art/UI (9-Slice & Map)", PlaceholderPixelArtGenerator.UiDir);
            prefabCard.Add(folderRow);

            VisualElement pfGrid = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
            AddOpenPrefabButton(pfGrid, "PF_LocomotiveView", WidgetPrefabAndSceneBuilder.LocoViewPrefabPath);
            AddOpenPrefabButton(pfGrid, "PF_WagonView", WidgetPrefabAndSceneBuilder.WagonViewPrefabPath);
            AddOpenPrefabButton(pfGrid, "PF_StationDepotView", WidgetPrefabAndSceneBuilder.StationViewPrefabPath);
            AddOpenPrefabButton(pfGrid, "PF_GroundPickupView", WidgetPrefabAndSceneBuilder.GroundPickupPrefabPath);
            AddOpenPrefabButton(pfGrid, "PF_BottomTrainStrip", WidgetPrefabAndSceneBuilder.BottomStripPrefabPath);
            AddOpenPrefabButton(pfGrid, "PF_MiniMapDevice", WidgetPrefabAndSceneBuilder.MiniMapPrefabPath);
            AddOpenPrefabButton(pfGrid, "PF_MapStationPin", WidgetPrefabAndSceneBuilder.MapPinPrefabPath);
            AddOpenPrefabButton(pfGrid, "PF_CompactHudPill", WidgetPrefabAndSceneBuilder.CompactPillPrefabPath);
            AddOpenPrefabButton(pfGrid, "PF_FullManagementDrawer", WidgetPrefabAndSceneBuilder.ManagementDrawerPrefabPath);
            AddOpenPrefabButton(pfGrid, "PF_WagonListRow", WidgetPrefabAndSceneBuilder.WagonRowPrefabPath);
            AddOpenPrefabButton(pfGrid, "PF_ShopWagonButton", WidgetPrefabAndSceneBuilder.ShopBtnPrefabPath);
            AddOpenPrefabButton(pfGrid, "PF_RouteStopButton", WidgetPrefabAndSceneBuilder.RouteStopBtnPrefabPath);
            AddOpenPrefabButton(pfGrid, "PF_CargoStackRow", WidgetPrefabAndSceneBuilder.CargoRowPrefabPath);
            AddOpenPrefabButton(pfGrid, "PF_QuestRow", WidgetPrefabAndSceneBuilder.QuestRowPrefabPath);
            prefabCard.Add(pfGrid);
            inspectorScroll.Add(prefabCard);

            // Card 3: Bulk Pixel Font Applier
            VisualElement fontCard = CreateCard("3. Bulk Pixel Font Swapper (.ttf / .otf)");
            fontCard.Add(new Label(
                "Drop your pixel-art .ttf or .otf font into Assets/_Project/Art/Fonts/, assign it below, and click Apply to update every UI Text across all Prefabs and the Scene in one click.")
            {
                style = { whiteSpace = WhiteSpace.Normal, marginBottom = 6, fontSize = 11 }
            });

            bulkFontField = new ObjectField("Pixel Font (.ttf / .otf)")
            {
                objectType = typeof(Font),
                allowSceneObjects = false
            };
            fontCard.Add(bulkFontField);

            Button applyFontBtn = new Button(() =>
            {
                Font chosen = bulkFontField.value as Font;
                if (chosen == null)
                {
                    SetStatus("Assign a Font asset first before applying.");
                    return;
                }
                ApplyFontEverywhere(chosen);
            })
            {
                text = "Apply Font to All Prefabs & Active Scene Texts"
            };
            applyFontBtn.style.marginTop = 6;
            applyFontBtn.style.height = 26;
            fontCard.Add(applyFontBtn);
            inspectorScroll.Add(fontCard);
        }

        private void ToggleManagementDrawerEditModePreview()
        {
            GameObject canvasGo = GameObject.Find("WidgetCanvas");
            if (canvasGo == null)
            {
                SetStatus("Open Bootstrap.unity first (WidgetCanvas not found in active scene).");
                return;
            }

            Transform drawerT = canvasGo.transform.Find("FullManagementDrawer");
            Transform pillT = canvasGo.transform.Find("CompactHudPill");
            if (drawerT == null)
            {
                SetStatus("FullManagementDrawer not found under WidgetCanvas.");
                return;
            }

            bool nextActive = !drawerT.gameObject.activeSelf;
            Undo.RecordObject(drawerT.gameObject, "Toggle Management Drawer Preview");
            drawerT.gameObject.SetActive(nextActive);

            if (pillT != null)
            {
                RectTransform pillRt = pillT.GetComponent<RectTransform>();
                if (pillRt != null)
                {
                    Undo.RecordObject(pillRt, "Move Compact Pill For Drawer Preview");
                    Vector2 pos = pillRt.anchoredPosition;
                    pillRt.anchoredPosition = new Vector2(pos.x, nextActive ? 518f : 236f);
                }
            }

            Selection.activeGameObject = nextActive ? drawerT.gameObject : (pillT != null ? pillT.gameObject : canvasGo);
            if (!Application.isPlaying)
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

            SetStatus(nextActive
                ? "FullManagementDrawer is now VISIBLE in Scene/Game View for visual editing! Click again to fold back to Compact Mode."
                : "FullManagementDrawer hidden (Compact Mode default restored).");
        }

        private void SwitchDrawerTabEditModePreview()
        {
            GameObject canvasGo = GameObject.Find("WidgetCanvas");
            if (canvasGo == null)
            {
                SetStatus("Open Bootstrap.unity first (WidgetCanvas not found in active scene).");
                return;
            }

            Transform drawerT = canvasGo.transform.Find("FullManagementDrawer");
            Transform pillT = canvasGo.transform.Find("CompactHudPill");
            if (drawerT == null)
            {
                SetStatus("FullManagementDrawer not found under WidgetCanvas.");
                return;
            }

            if (!drawerT.gameObject.activeSelf)
            {
                Undo.RecordObject(drawerT.gameObject, "Show Management Drawer Preview");
                drawerT.gameObject.SetActive(true);
                if (pillT != null && pillT.TryGetComponent(out RectTransform pillRt))
                {
                    Undo.RecordObject(pillRt, "Move Compact Pill For Drawer Preview");
                    pillRt.anchoredPosition = new Vector2(pillRt.anchoredPosition.x, 518f);
                }
            }

            Transform fleetTab = drawerT.Find("FleetTabContent");
            Transform cargoTab = drawerT.Find("CargoQuestsTabContent");
            if (fleetTab == null || cargoTab == null)
            {
                SetStatus("Drawer tab containers not found — run TrainIdle ▸ Setup ▸ Create Bootstrap Scene.");
                return;
            }

            bool showCargoNext = fleetTab.gameObject.activeSelf;
            Undo.RecordObject(fleetTab.gameObject, "Switch Drawer Tab Preview");
            Undo.RecordObject(cargoTab.gameObject, "Switch Drawer Tab Preview");
            fleetTab.gameObject.SetActive(!showCargoNext);
            cargoTab.gameObject.SetActive(showCargoNext);

            Selection.activeGameObject = showCargoNext ? cargoTab.gameObject : fleetTab.gameObject;
            if (!Application.isPlaying)
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

            SetStatus(showCargoNext
                ? "Previewing Tab 2: [Cargo Hold (+Overload), Universal Storage & Quests] in Scene/Game View!"
                : "Previewing Tab 1: [Fleet, Maintenance & Routes] in Scene/Game View!");
        }

        private void SyncScenePinsToAssets()
        {
            MiniMapWidgetView mapView = FindFirstObjectByType<MiniMapWidgetView>(FindObjectsInactive.Include);
            if (mapView == null)
            {
                SetStatus("MiniMapWidgetView not found in the active scene — open Bootstrap.unity first.");
                return;
            }

            mapView.SaveScenePinPositionsToAssets();
            SetStatus("Saved all Scene Mini-Map Pin positions back to their StationDef assets!");
            BuildListAndDetailPanes();
        }

        private void RefreshSceneStarterPreview()
        {
            GameBalance balance = AssetDatabase.LoadAssetAtPath<GameBalance>(ProjectTools.BalancePath);
            BottomStripWorldView strip = FindFirstObjectByType<BottomStripWorldView>(FindObjectsInactive.Include);
            if (balance != null && strip != null)
            {
                LocomotiveVisualView locoView = strip.GetComponentInChildren<LocomotiveVisualView>(true);
                if (locoView != null && balance.starterLocomotive != null)
                {
                    locoView.ApplyDefinition(balance.starterLocomotive);
                    EditorUtility.SetDirty(locoView);
                }

                StationVisualView stView = strip.GetComponentInChildren<StationVisualView>(true);
                if (stView != null && balance.starterRouteFrom != null)
                {
                    stView.ApplyStation(balance.starterRouteFrom, balance.starterRouteFrom.DisplayName.ToUpperInvariant());
                    EditorUtility.SetDirty(stView);
                }

                if (balance.starterRouteFrom != null && balance.starterRouteFrom.Region != null)
                    strip.ApplyRegionSprites(balance.starterRouteFrom.Region);
            }

            if (!Application.isPlaying)
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

            SetStatus("Refreshed Scene locomotive, station depot, and region parallax sprites from current Data assets.");
        }

        private void ApplyFontEverywhere(Font font)
        {
            string[] prefabPaths =
            {
                WidgetPrefabAndSceneBuilder.LocoViewPrefabPath,
                WidgetPrefabAndSceneBuilder.WagonViewPrefabPath,
                WidgetPrefabAndSceneBuilder.StationViewPrefabPath,
                WidgetPrefabAndSceneBuilder.GroundPickupPrefabPath,
                WidgetPrefabAndSceneBuilder.BottomStripPrefabPath,
                WidgetPrefabAndSceneBuilder.MapPinPrefabPath,
                WidgetPrefabAndSceneBuilder.MiniMapPrefabPath,
                WidgetPrefabAndSceneBuilder.WagonRowPrefabPath,
                WidgetPrefabAndSceneBuilder.ShopBtnPrefabPath,
                WidgetPrefabAndSceneBuilder.RouteStopBtnPrefabPath,
                WidgetPrefabAndSceneBuilder.CargoRowPrefabPath,
                WidgetPrefabAndSceneBuilder.QuestRowPrefabPath,
                WidgetPrefabAndSceneBuilder.CompactPillPrefabPath,
                WidgetPrefabAndSceneBuilder.ManagementDrawerPrefabPath
            };

            int prefabTexts = 0;
            foreach (string path in prefabPaths)
            {
                if (!File.Exists(path)) continue;
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                UnityEngine.UI.Text[] texts = root.GetComponentsInChildren<UnityEngine.UI.Text>(true);
                foreach (UnityEngine.UI.Text t in texts)
                {
                    t.font = font;
                    prefabTexts++;
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }

            int sceneTexts = 0;
            UnityEngine.UI.Text[] activeTexts = FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (UnityEngine.UI.Text t in activeTexts)
            {
                Undo.RecordObject(t, "Apply Custom Pixel Font");
                t.font = font;
                EditorUtility.SetDirty(t);
                sceneTexts++;
            }

            if (!Application.isPlaying && sceneTexts > 0)
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

            AssetDatabase.SaveAssets();
            SetStatus($"Applied font '{font.name}' to {prefabTexts} Prefab Text(s) and {sceneTexts} active Scene Text(s).");
        }

        // ---- One-Click Asset Creators ----

        private void CreateNewLocomotive()
        {
            PlaceholderPixelArtGenerator.SpriteBundle sprites = PlaceholderPixelArtGenerator.EnsureAllSprites(false);
            TrainSetDef defaultSet = FindFirstAsset<TrainSetDef>();
            LocomotiveDef asset = CreateUniqueDefinition<LocomotiveDef>(
                "Assets/_Project/Data/Locomotives", "Loco_NewLocomotive", "new_locomotive", "New Locomotive",
                so =>
                {
                    so.FindProperty("set").objectReferenceValue = defaultSet;
                    so.FindProperty("sideViewSprite").objectReferenceValue = sprites.LocoRedTank;
                    so.FindProperty("icon").objectReferenceValue = sprites.LocoRedTank;
                    so.FindProperty("baseSpeed").floatValue = 15f;
                    so.FindProperty("acceleration").floatValue = 9f;
                    so.FindProperty("wagonSlots").intValue = 4;
                    so.FindProperty("craftMoney").doubleValue = 150d;
                });
            SelectNewlyCreated(asset);
        }

        private void CreateNewWagon()
        {
            PlaceholderPixelArtGenerator.SpriteBundle sprites = PlaceholderPixelArtGenerator.EnsureAllSprites(false);
            TrainSetDef defaultSet = FindFirstAsset<TrainSetDef>();
            WagonDef asset = CreateUniqueDefinition<WagonDef>(
                "Assets/_Project/Data/Wagons", "Wagon_NewWagon", "new_wagon", "New Wagon",
                so =>
                {
                    so.FindProperty("set").objectReferenceValue = defaultSet;
                    so.FindProperty("sideViewSprite").objectReferenceValue = sprites.WagonCoach;
                    so.FindProperty("icon").objectReferenceValue = sprites.WagonCoach;
                    so.FindProperty("capacity").floatValue = 12f;
                    so.FindProperty("comfort").floatValue = 1f;
                    so.FindProperty("craftMoney").doubleValue = 60d;
                });
            SelectNewlyCreated(asset);
        }

        private void CreateNewCity()
        {
            PlaceholderPixelArtGenerator.SpriteBundle sprites = PlaceholderPixelArtGenerator.EnsureAllSprites(false);
            RegionDef defaultRegion = FindFirstAsset<RegionDef>();
            StationDef asset = CreateUniqueDefinition<StationDef>(
                "Assets/_Project/Data/Stations", "Station_NewCity", "new_city", "New City Depot",
                so =>
                {
                    so.FindProperty("region").objectReferenceValue = defaultRegion;
                    so.FindProperty("buildingSprite").objectReferenceValue = sprites.StationDepot;
                    so.FindProperty("mapPinSprite").objectReferenceValue = sprites.MapStationPin;
                    so.FindProperty("icon").objectReferenceValue = sprites.MapStationPin;
                    so.FindProperty("mapPosition").vector2Value = Vector2.zero;
                });
            SelectNewlyCreated(asset);
        }

        private void CreateNewRegion()
        {
            PlaceholderPixelArtGenerator.SpriteBundle sprites = PlaceholderPixelArtGenerator.EnsureAllSprites(false);
            RegionDef asset = CreateUniqueDefinition<RegionDef>(
                "Assets/_Project/Data/Regions", "Region_NewRegion", "new_region", "New Region",
                so =>
                {
                    so.FindProperty("miniMapBackgroundSprite").objectReferenceValue = sprites.MapPineValleyBg;
                    so.FindProperty("mountainSprite").objectReferenceValue = sprites.BgMountain;
                    so.FindProperty("cloudSprite").objectReferenceValue = sprites.BgCloud;
                    so.FindProperty("treeSprite").objectReferenceValue = sprites.BgPineTree;
                    so.FindProperty("groundSprite").objectReferenceValue = sprites.BgGrass;
                });
            SelectNewlyCreated(asset);
        }

        private void CreateNewTrack()
        {
            List<StationDef> stations = FindAllAssets<StationDef>();
            TrackDef asset = CreateUniqueDefinition<TrackDef>(
                "Assets/_Project/Data/Tracks", "Track_NewTrack", "new_track", "New Track Line",
                so =>
                {
                    if (stations.Count > 0) so.FindProperty("stationA").objectReferenceValue = stations[0];
                    if (stations.Count > 1) so.FindProperty("stationB").objectReferenceValue = stations[1];
                    so.FindProperty("length").floatValue = 65f;
                });
            SelectNewlyCreated(asset);
        }

        private void CreateNewTrainSet()
        {
            TrainSetDef asset = CreateUniqueDefinition<TrainSetDef>(
                "Assets/_Project/Data/Sets", "Set_NewSet", "new_train_set", "New Train Set",
                so =>
                {
                    so.FindProperty("tier").intValue = 2;
                    so.FindProperty("upgradeLimit").intValue = 8;
                });
            SelectNewlyCreated(asset);
        }

        private void CreateNewResource()
        {
            PlaceholderPixelArtGenerator.SpriteBundle sprites = PlaceholderPixelArtGenerator.EnsureAllSprites(false);
            ResourceDef asset = CreateUniqueDefinition<ResourceDef>(
                "Assets/_Project/Data/Resources", "Resource_NewResource", "new_resource", "New Resource",
                so =>
                {
                    so.FindProperty("icon").objectReferenceValue = sprites.ResGeneralCrates;
                    so.FindProperty("weightPerUnit").floatValue = 1f;
                    so.FindProperty("baseValue").doubleValue = 2d;
                });
            SelectNewlyCreated(asset);
        }

        private void CreateNewQuest()
        {
            PlaceholderPixelArtGenerator.SpriteBundle sprites = PlaceholderPixelArtGenerator.EnsureAllSprites(false);
            QuestDef asset = CreateUniqueDefinition<QuestDef>(
                "Assets/_Project/Data/Quests", "Quest_NewContract", "new_contract", "New Contract",
                so =>
                {
                    so.FindProperty("icon").objectReferenceValue = sprites.ResGeneralCrates;
                    so.FindProperty("description").stringValue = "Deliver goods or gather upgrade materials along the line.";
                    SerializedProperty objs = so.FindProperty("objectives");
                    objs.arraySize = 1;
                    objs.GetArrayElementAtIndex(0).FindPropertyRelative("type").enumValueIndex = (int)ObjectiveType.DeliverResource;
                    objs.GetArrayElementAtIndex(0).FindPropertyRelative("amount").longValue = 30L;
                    so.FindProperty("rewardMoney").doubleValue = 75d;
                    so.FindProperty("rewardXp").intValue = 15;
                });
            SelectNewlyCreated(asset);
        }

        private void CreateNewTravelEvent()
        {
            PlaceholderPixelArtGenerator.SpriteBundle sprites = PlaceholderPixelArtGenerator.EnsureAllSprites(false);
            ResourceDef defaultMat = FindFirstAsset<ResourceDef>();
            TravelEventDef asset = CreateUniqueDefinition<TravelEventDef>(
                "Assets/_Project/Data/Events", "Event_NewEncounter", "new_encounter", "New Trackside Encounter",
                so =>
                {
                    so.FindProperty("icon").objectReferenceValue = sprites.WorldGroundSalvage;
                    so.FindProperty("description").stringValue = "A trackside salvage opportunity appears beside the rails.";
                    so.FindProperty("selectionWeight").floatValue = 1f;
                    so.FindProperty("choiceALabel").stringValue = "Salvage Crate";
                    if (defaultMat != null)
                    {
                        SerializedProperty rew = so.FindProperty("choiceACargoRewards");
                        rew.arraySize = 1;
                        rew.GetArrayElementAtIndex(0).FindPropertyRelative("resource").objectReferenceValue = defaultMat;
                        rew.GetArrayElementAtIndex(0).FindPropertyRelative("amount").longValue = 1L;
                    }
                    so.FindProperty("choiceBLabel").stringValue = "Keep Rolling (+$8)";
                    so.FindProperty("choiceBMoneyReward").doubleValue = 8d;
                });
            SelectNewlyCreated(asset);
        }

        private static T CreateUniqueDefinition<T>(
            string folder, string filePrefix, string idBase, string displayName, Action<SerializedObject> init)
            where T : GameDefinition
        {
            Directory.CreateDirectory(folder);
            string uniquePath = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{filePrefix}.asset");
            string fileStem = Path.GetFileNameWithoutExtension(uniquePath).ToLowerInvariant();

            T instance = CreateInstance<T>();
            AssetDatabase.CreateAsset(instance, uniquePath);

            SerializedObject so = new SerializedObject(instance);
            so.FindProperty("id").stringValue = $"{idBase}_{Guid.NewGuid().ToString("N").Substring(0, 4)}";
            so.FindProperty("displayName").stringValue = $"{displayName} ({fileStem})";
            init?.Invoke(so);
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(instance);
            ProjectTools.RebuildDatabase();
            AssetDatabase.SaveAssets();
            return instance;
        }

        private void SelectNewlyCreated(UnityEngine.Object asset)
        {
            selectedAsset = asset;
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
            SetStatus($"Created '{asset.name}' and registered it in DefinitionDatabase.asset.");
            RefreshAllPanes();
        }

        // ---- UI Helpers ----

        private void AddSceneSelectButton(VisualElement parent, string label, string hierarchyPath)
        {
            Button btn = new Button(() =>
            {
                GameObject go = FindByHierarchyPath(hierarchyPath);
                if (go == null)
                {
                    SetStatus($"Could not find '{hierarchyPath}' — make sure Bootstrap.unity is open.");
                    return;
                }
                Selection.activeGameObject = go;
                EditorGUIUtility.PingObject(go);
                SetStatus($"Selected '{hierarchyPath}' in Hierarchy & Scene View.");
            })
            {
                text = label
            };
            btn.style.marginRight = 4;
            btn.style.marginBottom = 4;
            btn.style.height = 24;
            parent.Add(btn);
        }

        private void AddOpenPrefabButton(VisualElement parent, string label, string assetPath)
        {
            Button btn = new Button(() =>
            {
                GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (pf == null)
                {
                    SetStatus($"Prefab not found at {assetPath} — run TrainIdle ▸ Art & Prefabs ▸ Rebuild UI & Train Prefabs.");
                    return;
                }
                Selection.activeObject = pf;
                EditorGUIUtility.PingObject(pf);
                AssetDatabase.OpenAsset(pf);
                SetStatus($"Opened Prefab '{label}' ({assetPath}).");
            })
            {
                text = $"Open {label}"
            };
            btn.style.marginRight = 4;
            btn.style.marginBottom = 4;
            btn.style.height = 24;
            parent.Add(btn);
        }

        private void AddPingFolderButton(VisualElement parent, string label, string folderPath)
        {
            Button btn = new Button(() =>
            {
                UnityEngine.Object folder = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(folderPath);
                if (folder != null)
                {
                    Selection.activeObject = folder;
                    EditorGUIUtility.PingObject(folder);
                    SetStatus($"Highlighted folder '{folderPath}' in Project window.");
                }
            })
            {
                text = label
            };
            btn.style.marginRight = 6;
            parent.Add(btn);
        }

        private static GameObject FindByHierarchyPath(string path)
        {
            string[] parts = path.Split('/');
            if (parts.Length == 0) return null;

            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return null;

            Transform current = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == parts[0])
                {
                    current = root.transform;
                    break;
                }
            }

            if (current == null) return null;
            for (int i = 1; i < parts.Length; i++)
            {
                current = current.Find(parts[i]);
                if (current == null) return null;
            }
            return current.gameObject;
        }

        private static VisualElement CreateCard(string title)
        {
            VisualElement card = new VisualElement
            {
                style =
                {
                    backgroundColor = new Color(0.18f, 0.20f, 0.24f, 0.72f),
                    paddingLeft = 10,
                    paddingRight = 10,
                    paddingTop = 8,
                    paddingBottom = 10,
                    marginBottom = 10,
                    borderTopLeftRadius = 4,
                    borderTopRightRadius = 4,
                    borderBottomLeftRadius = 4,
                    borderBottomRightRadius = 4
                }
            };
            Label hdr = new Label(title)
            {
                style =
                {
                    fontSize = 12,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    marginBottom = 6
                }
            };
            card.Add(hdr);
            return card;
        }

        private static Label CreateSectionHeader(string text)
        {
            return new Label(text)
            {
                style =
                {
                    fontSize = 10,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    color = new Color(0.68f, 0.72f, 0.80f),
                    marginTop = 4,
                    marginBottom = 4
                }
            };
        }

        private static Button CreateNewAssetButton(string text, Action onClick)
        {
            Button btn = new Button(onClick) { text = text };
            btn.style.height = 26;
            btn.style.marginBottom = 6;
            btn.style.backgroundColor = new Color(0.22f, 0.46f, 0.30f, 0.95f);
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            return btn;
        }

        private static List<T> FindAllAssets<T>() where T : GameDefinition
        {
            List<T> list = new List<T>();
            foreach (string guid in AssetDatabase.FindAssets($"t:{typeof(T).Name}"))
            {
                T asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) list.Add(asset);
            }
            list.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            return list;
        }

        private static T FindFirstAsset<T>() where T : GameDefinition
        {
            List<T> all = FindAllAssets<T>();
            return all.Count > 0 ? all[0] : null;
        }

        private void SetStatus(string msg)
        {
            if (statusBanner != null) statusBanner.text = msg;
        }
    }
}
