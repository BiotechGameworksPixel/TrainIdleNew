using System.Collections.Generic;
using System.IO;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.Game;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace TrainIdle.EditorTools
{
    /// <summary>Editor menu utilities for project setup, PC widget settings, starter data, and content hygiene.</summary>
    public static class ProjectTools
    {
        private const string DataRoot = "Assets/_Project/Data";
        private const string DatabasePath = DataRoot + "/DefinitionDatabase.asset";
        private const string BalancePath = DataRoot + "/GameBalance.asset";
        private const string BootstrapScenePath = "Assets/_Project/Scenes/Bootstrap.unity";

        [MenuItem("TrainIdle/Setup/Configure PC Desktop Widget Settings")]
        public static void ConfigurePcWidgetSettings()
        {
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.preserveFramebufferAlpha = true;
            // DX11 DWM glass/transparent desktop overlay requires legacy blt swapchain rather than flip model.
            PlayerSettings.useFlipModelSwapchain = false;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.allowFullscreenSwitch = false;

            AssetDatabase.SaveAssets();
            Debug.Log("[TrainIdle] Configured PC / Steam Desktop Widget PlayerSettings (runInBackground, alpha framebuffer, borderless-ready swapchain).");
        }

        [MenuItem("TrainIdle/Setup/Generate Starter Content (Phase 1)")]
        public static GameBalance GenerateStarterContent()
        {
            EnsureFolder(DataRoot + "/Tracks");

            // 1. Starter Train Set
            TrainSetDef starterSet = CreateOrLoad<TrainSetDef>(DataRoot + "/Sets/Set_StarterSteam.asset",
                "starter_steam_set", "Rusty Steam Set", "Basic early-game steam set (Lv.6 upgrade wall).", so =>
                {
                    so.FindProperty("tier").intValue = 1;
                    so.FindProperty("upgradeLimit").intValue = 6;
                });

            // 2. Resources
            ResourceDef crates = CreateOrLoad<ResourceDef>(DataRoot + "/Resources/Resource_GeneralCrates.asset",
                "general_crates", "General Crates", "Everyday town supplies.", so =>
                {
                    so.FindProperty("category").enumValueIndex = (int)ResourceCategory.Delivery;
                    so.FindProperty("weightPerUnit").floatValue = 1f;
                    so.FindProperty("baseValue").doubleValue = 1.0d;
                });

            CreateOrLoad<ResourceDef>(DataRoot + "/Resources/Resource_ScrapSteel.asset",
                "scrap_steel", "Scrap Steel", "Used to craft and upgrade early locomotives.", so =>
                {
                    so.FindProperty("category").enumValueIndex = (int)ResourceCategory.UpgradeMaterial;
                    so.FindProperty("weightPerUnit").floatValue = 2f;
                    so.FindProperty("baseValue").doubleValue = 0d;
                });

            // 3. Starter Locomotive
            LocomotiveDef loco = CreateOrLoad<LocomotiveDef>(DataRoot + "/Locomotives/Loco_RedTankEngine.asset",
                "red_tank_engine", "Red Tank Engine", "Reliable starter steam engine for temperate lines.", so =>
                {
                    so.FindProperty("set").objectReferenceValue = starterSet;
                    so.FindProperty("role").enumValueIndex = (int)LocomotiveRole.Standard;
                    so.FindProperty("baseSpeed").floatValue = 14f;
                    so.FindProperty("acceleration").floatValue = 9f;
                    so.FindProperty("wagonSlots").intValue = 4;
                    so.FindProperty("supportedBiomes").intValue = (int)Biome.Temperate;
                    SetCostCurve(so.FindProperty("upgradeCost"), 45d, 1.25d);
                });

            CreateOrLoad<LocomotiveDef>(DataRoot + "/Locomotives/Loco_EnduranceSwitcher.asset",
                "endurance_switcher", "Endurance Switcher", "Self-sustaining locomotive with 60% lower wear rate, slightly fewer slots.", so =>
                {
                    so.FindProperty("set").objectReferenceValue = starterSet;
                    so.FindProperty("role").enumValueIndex = (int)LocomotiveRole.SelfSustaining;
                    so.FindProperty("baseSpeed").floatValue = 13f;
                    so.FindProperty("acceleration").floatValue = 10f;
                    so.FindProperty("wagonSlots").intValue = 3;
                    so.FindProperty("maintenanceRate").floatValue = 0.40f;
                    so.FindProperty("craftMoney").doubleValue = 180d;
                    so.FindProperty("supportedBiomes").intValue = (int)Biome.Temperate;
                    SetCostCurve(so.FindProperty("upgradeCost"), 50d, 1.25d);
                });

            // 4. Starter & Shop Wagons
            WagonDef coach = CreateOrLoad<WagonDef>(DataRoot + "/Wagons/Wagon_PassengerCoach.asset",
                "passenger_coach", "Passenger Coach", "High passenger capacity with modest comfort.", so =>
                {
                    so.FindProperty("set").objectReferenceValue = starterSet;
                    so.FindProperty("category").enumValueIndex = (int)WagonCategory.Passenger;
                    so.FindProperty("kind").enumValueIndex = (int)WagonKind.Coach;
                    so.FindProperty("capacity").floatValue = 14f;
                    so.FindProperty("comfort").floatValue = 1.0f;
                    so.FindProperty("craftMoney").doubleValue = 40d;
                    SetCostCurve(so.FindProperty("upgradeCost"), 28d, 1.22d);
                });

            CreateOrLoad<WagonDef>(DataRoot + "/Wagons/Wagon_LuxuryParlor.asset",
                "luxury_parlor", "Parlor Car", "Fewer seats, high comfort multiplier.", so =>
                {
                    so.FindProperty("set").objectReferenceValue = starterSet;
                    so.FindProperty("category").enumValueIndex = (int)WagonCategory.Passenger;
                    so.FindProperty("kind").enumValueIndex = (int)WagonKind.Luxury;
                    so.FindProperty("capacity").floatValue = 7f;
                    so.FindProperty("comfort").floatValue = 2.4f;
                    so.FindProperty("craftMoney").doubleValue = 95d;
                    SetCostCurve(so.FindProperty("upgradeCost"), 55d, 1.25d);
                });

            WagonDef boxcar = CreateOrLoad<WagonDef>(DataRoot + "/Wagons/Wagon_TimberBoxcar.asset",
                "timber_boxcar", "Timber Boxcar", "Carries town deliveries and generates small passive income.", so =>
                {
                    so.FindProperty("set").objectReferenceValue = starterSet;
                    so.FindProperty("category").enumValueIndex = (int)WagonCategory.Cargo;
                    so.FindProperty("kind").enumValueIndex = (int)WagonKind.Standard;
                    so.FindProperty("capacity").floatValue = 16f;
                    so.FindProperty("passiveIncome").doubleValue = 0.25d;
                    so.FindProperty("craftMoney").doubleValue = 45d;
                    SetCostCurve(so.FindProperty("upgradeCost"), 32d, 1.22d);
                });

            // 5. Starter Region
            RegionDef pineValley = CreateOrLoad<RegionDef>(DataRoot + "/Regions/Region_PineValley.asset",
                "pine_valley", "Pine Valley", "A peaceful forested valley around a mountain lake.", so =>
                {
                    so.FindProperty("biome").intValue = (int)Biome.Temperate;
                    so.FindProperty("mapOrder").intValue = 0;
                    SerializedProperty wl = so.FindProperty("welfareLevels");
                    wl.arraySize = 3;
                    wl.GetArrayElementAtIndex(0).FindPropertyRelative("cargoRequired").doubleValue = 200d;
                    wl.GetArrayElementAtIndex(0).FindPropertyRelative("railLevel").intValue = 1;
                    wl.GetArrayElementAtIndex(1).FindPropertyRelative("cargoRequired").doubleValue = 800d;
                    wl.GetArrayElementAtIndex(1).FindPropertyRelative("railLevel").intValue = 2;
                    wl.GetArrayElementAtIndex(2).FindPropertyRelative("cargoRequired").doubleValue = 2500d;
                    wl.GetArrayElementAtIndex(2).FindPropertyRelative("railLevel").intValue = 3;
                });

            // 6. Stations (positioned inside the bottom-right mini-map screen space)
            StationDef oakridge = CreateOrLoad<StationDef>(DataRoot + "/Stations/Station_Oakridge.asset",
                "oakridge", "Oakridge Depot", "Main timber and passenger depot.", so =>
                {
                    so.FindProperty("region").objectReferenceValue = pineValley;
                    so.FindProperty("mapPosition").vector2Value = new Vector2(-108f, -34f);
                    so.FindProperty("canCraftLocomotives").boolValue = true;
                });

            StationDef lakeside = CreateOrLoad<StationDef>(DataRoot + "/Stations/Station_Lakeside.asset",
                "lakeside", "Lakeside Crossing", "Junction town overlooking Pine Lake.", so =>
                {
                    so.FindProperty("region").objectReferenceValue = pineValley;
                    so.FindProperty("mapPosition").vector2Value = new Vector2(-22f, 26f);
                });

            StationDef millbrook = CreateOrLoad<StationDef>(DataRoot + "/Stations/Station_Millbrook.asset",
                "millbrook", "Millbrook Mill", "Windmill settlement on the eastern plains.", so =>
                {
                    so.FindProperty("region").objectReferenceValue = pineValley;
                    so.FindProperty("mapPosition").vector2Value = new Vector2(86f, -38f);
                });

            StationDef watchtower = CreateOrLoad<StationDef>(DataRoot + "/Stations/Station_Watchtower.asset",
                "watchtower", "Watchtower Pass", "Scenic northern ridge overlook.", so =>
                {
                    so.FindProperty("region").objectReferenceValue = pineValley;
                    so.FindProperty("mapPosition").vector2Value = new Vector2(74f, 44f);
                });

            // 7. Tracks (3-station loop Oakridge-Lakeside-Millbrook + scenic branch to Watchtower)
            CreateTrack("Track_Oakridge_Lakeside", "track_oakridge_lakeside", oakridge, lakeside, 60f, false);
            CreateTrack("Track_Lakeside_Millbrook", "track_lakeside_millbrook", lakeside, millbrook, 75f, false);
            CreateTrack("Track_Millbrook_Oakridge", "track_millbrook_oakridge", millbrook, oakridge, 90f, false);
            CreateTrack("Track_Lakeside_Watchtower", "track_lakeside_watchtower", lakeside, watchtower, 55f, true);

            // 8. GameBalance
            GameBalance balance = AssetDatabase.LoadAssetAtPath<GameBalance>(BalancePath);
            if (balance == null)
            {
                balance = ScriptableObject.CreateInstance<GameBalance>();
                AssetDatabase.CreateAsset(balance, BalancePath);
            }

            balance.startingMoney = 25d;
            balance.starterLocomotive = loco;
            balance.starterWagons = new List<WagonDef> { coach, boxcar };
            balance.starterRouteFrom = oakridge;
            balance.starterRouteTo = lakeside;
            balance.defaultDelivery = crates;
            balance.passengerFarePerUnit = 0.025d;
            balance.cargoRatePerUnit = 0.018d;
            balance.dockSeconds = 3.5f;
            balance.speedPerLevel = 0.10f;
            balance.capacityPerLevel = 0.16f;
            balance.sellRefund = 0.5f;
            EditorUtility.SetDirty(balance);

            RebuildDatabase();
            AssetDatabase.SaveAssets();
            Debug.Log("[TrainIdle] Generated Phase 1 starter content and GameBalance.");
            return balance;
        }

        [MenuItem("TrainIdle/Definitions/Rebuild Database")]
        public static DefinitionDatabase RebuildDatabase()
        {
            DefinitionDatabase db = AssetDatabase.LoadAssetAtPath<DefinitionDatabase>(DatabasePath);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<DefinitionDatabase>();
                AssetDatabase.CreateAsset(db, DatabasePath);
            }

            List<GameDefinition> all = new List<GameDefinition>();
            foreach (string guid in AssetDatabase.FindAssets("t:GameDefinition"))
            {
                GameDefinition def = AssetDatabase.LoadAssetAtPath<GameDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (def != null) all.Add(def);
            }

            all.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            db.SetDefinitions(all);
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();

            List<string> errors = db.Validate();
            foreach (string error in errors) Debug.LogError($"[DefinitionDatabase] {error}", db);
            Debug.Log($"[DefinitionDatabase] {all.Count} definitions, {errors.Count} problem(s).", db);
            return db;
        }

        [MenuItem("TrainIdle/Setup/Create Bootstrap Scene")]
        public static void CreateBootstrapScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            ConfigurePcWidgetSettings();
            GenerateStarterContent();
            RebuildDatabase();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            DefinitionDatabase db = AssetDatabase.LoadAssetAtPath<DefinitionDatabase>(DatabasePath);
            GameBalance balance = AssetDatabase.LoadAssetAtPath<GameBalance>(BalancePath);

            // Orthographic camera with HDR off so RGBA8 alpha=0 works cleanly for desktop overlays
            GameObject cameraGo = new GameObject("MainCamera") { tag = "MainCamera" };
            Camera cam = cameraGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.allowHDR = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.09f, 0.12f, 0.26f, 1f);
            cameraGo.AddComponent<AudioListener>();
            cameraGo.transform.position = new Vector3(0f, 0f, -10f);

            // Bootstrap + Desktop Widget Window controller + F12 DebugOverlay
            GameObject bootstrapGo = new GameObject("GameBootstrap");
            GameBootstrap bootstrap = bootstrapGo.AddComponent<GameBootstrap>();
            bootstrapGo.AddComponent<DesktopWidgetWindow>();
            bootstrapGo.AddComponent<DebugOverlay>();

            bootstrap.SetEditorReferences(db, balance);
            EditorUtility.SetDirty(bootstrap);

            // EventSystem using the New Input System UI module
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // Widget Canvas (1920x1080 reference, bottom-docked UI, rendered via MainCamera)
            GameObject canvasGo = new GameObject("WidgetCanvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 5f;

            UnityEngine.UI.CanvasScaler scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            canvasGo.AddComponent<TrainWidgetHud>();

            Directory.CreateDirectory(Path.GetDirectoryName(BootstrapScenePath));
            EditorSceneManager.SaveScene(scene, BootstrapScenePath);
            AddToBuildSettingsFirst(BootstrapScenePath);
            Debug.Log($"[TrainIdle] Created {BootstrapScenePath} with PC Desktop Widget UI and starter data.");
        }

        [MenuItem("TrainIdle/Save/Delete Save File")]
        public static void DeleteSaveFile()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("Stop Play mode first (the running game would re-create the save on exit).");
                return;
            }

            new SaveSystem(SaveSystem.DefaultPath).Delete();
            Debug.Log($"Deleted save at {SaveSystem.DefaultPath}");
        }

        [MenuItem("TrainIdle/Save/Open Save Folder")]
        public static void OpenSaveFolder() => EditorUtility.RevealInFinder(Application.persistentDataPath);

        private static T CreateOrLoad<T>(string assetPath, string id, string displayName, string description,
            System.Action<SerializedObject> configure) where T : GameDefinition
        {
            EnsureFolder(Path.GetDirectoryName(assetPath).Replace('\\', '/'));

            T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, assetPath);
            }

            SerializedObject so = new SerializedObject(asset);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("displayName").stringValue = displayName;
            so.FindProperty("description").stringValue = description;
            configure?.Invoke(so);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static TrackDef CreateTrack(string fileName, string id, StationDef a, StationDef b, float length, bool scenic)
        {
            return CreateOrLoad<TrackDef>($"{DataRoot}/Tracks/{fileName}.asset",
                id, $"{a.DisplayName} – {b.DisplayName}", "", so =>
                {
                    so.FindProperty("stationA").objectReferenceValue = a;
                    so.FindProperty("stationB").objectReferenceValue = b;
                    so.FindProperty("length").floatValue = length;
                    so.FindProperty("scenic").boolValue = scenic;
                });
        }

        private static void SetCostCurve(SerializedProperty prop, double baseMoney, double growth)
        {
            prop.FindPropertyRelative("baseMoney").doubleValue = baseMoney;
            prop.FindPropertyRelative("growth").doubleValue = growth;
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
            string leaf = Path.GetFileName(folderPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        private static void AddToBuildSettingsFirst(string scenePath)
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == scenePath);
            scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
