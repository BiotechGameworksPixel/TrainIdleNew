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
    /// <summary>Editor menu utilities for project setup, PC widget settings, pixel-art prefabs, starter data, and content hygiene.</summary>
    public static class ProjectTools
    {
        public const string DataRoot = "Assets/_Project/Data";
        public const string DatabasePath = DataRoot + "/DefinitionDatabase.asset";
        public const string BalancePath = DataRoot + "/GameBalance.asset";
        public const string BootstrapScenePath = "Assets/_Project/Scenes/Bootstrap.unity";

        [MenuItem("TrainIdle/Setup/Configure PC Desktop Widget Settings", priority = 20)]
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

            // Disable MSAA so point-filtered pixel art and UI borders stay razor sharp.
            QualitySettings.antiAliasing = 0;

            AssetDatabase.SaveAssets();
            Debug.Log("[TrainIdle] Configured PC / Steam Desktop Widget PlayerSettings & pixel-crisp QualitySettings (MSAA off, runInBackground, alpha framebuffer).");
        }

        [MenuItem("TrainIdle/Setup/Ensure Starter Content & Pixel Sprites", priority = 21)]
        public static GameBalance GenerateStarterContent() => EnsureStarterContent(overwriteExistingStats: false);

        [MenuItem("TrainIdle/Setup/Reset Starter Content Stats to Factory Defaults", priority = 22)]
        public static void ResetStarterContentMenu()
        {
            if (!EditorUtility.DisplayDialog(
                "Reset Starter Content Stats?",
                "Reset starter locomotives, wagons, cities, region, tracks, and GameBalance numbers back to factory defaults?\n\n(Your custom pixel-art Sprite assignments will still be preserved.)",
                "Reset Stats", "Cancel"))
                return;

            EnsureStarterContent(overwriteExistingStats: true);
        }

        public static GameBalance EnsureStarterContent(bool overwriteExistingStats = false)
        {
            EnsureFolder(DataRoot + "/Tracks");

            PlaceholderPixelArtGenerator.SpriteBundle sprites =
                PlaceholderPixelArtGenerator.EnsureAllSprites(overwriteExisting: false);

            // 1. Starter Train Set
            TrainSetDef starterSet = CreateOrUpdate<TrainSetDef>(
                DataRoot + "/Sets/Set_StarterSteam.asset",
                "starter_steam_set", "Rusty Steam Set", "Basic early-game steam set (Lv.6 upgrade wall).",
                overwriteExistingStats,
                configureStats: so =>
                {
                    so.FindProperty("tier").intValue = 1;
                    so.FindProperty("upgradeLimit").intValue = 6;
                },
                configureVisualFallbacks: null);

            // 2. Resources
            ResourceDef crates = CreateOrUpdate<ResourceDef>(
                DataRoot + "/Resources/Resource_GeneralCrates.asset",
                "general_crates", "General Crates", "Everyday town supplies.",
                overwriteExistingStats,
                configureStats: so =>
                {
                    so.FindProperty("category").enumValueIndex = (int)ResourceCategory.Delivery;
                    so.FindProperty("weightPerUnit").floatValue = 1f;
                    so.FindProperty("baseValue").doubleValue = 1.0d;
                },
                configureVisualFallbacks: null);

            CreateOrUpdate<ResourceDef>(
                DataRoot + "/Resources/Resource_ScrapSteel.asset",
                "scrap_steel", "Scrap Steel", "Used to craft and upgrade early locomotives.",
                overwriteExistingStats,
                configureStats: so =>
                {
                    so.FindProperty("category").enumValueIndex = (int)ResourceCategory.UpgradeMaterial;
                    so.FindProperty("weightPerUnit").floatValue = 2f;
                    so.FindProperty("baseValue").doubleValue = 0d;
                },
                configureVisualFallbacks: null);

            // 3. Starter Locomotives
            LocomotiveDef loco = CreateOrUpdate<LocomotiveDef>(
                DataRoot + "/Locomotives/Loco_RedTankEngine.asset",
                "red_tank_engine", "Red Tank Engine", "Reliable starter steam engine for temperate lines.",
                overwriteExistingStats,
                configureStats: so =>
                {
                    so.FindProperty("set").objectReferenceValue = starterSet;
                    so.FindProperty("role").enumValueIndex = (int)LocomotiveRole.Standard;
                    so.FindProperty("baseSpeed").floatValue = 14f;
                    so.FindProperty("acceleration").floatValue = 9f;
                    so.FindProperty("wagonSlots").intValue = 4;
                    so.FindProperty("supportedBiomes").intValue = (int)Biome.Temperate;
                    SetCostCurve(so.FindProperty("upgradeCost"), 45d, 1.25d);
                },
                configureVisualFallbacks: so =>
                {
                    SetSpriteIfEmpty(so, "sideViewSprite", sprites.LocoRedTank);
                    SetSpriteIfEmpty(so, "icon", sprites.LocoRedTank);
                    EnsureVector2Default(so, "visualSize", new Vector2(132f, 76f));
                    EnsureVector2Default(so, "smokeEmitterOffset", new Vector2(98f, 74f));
                    EnsureColorDefault(so, "visualTint", Color.white);
                });

            CreateOrUpdate<LocomotiveDef>(
                DataRoot + "/Locomotives/Loco_EnduranceSwitcher.asset",
                "endurance_switcher", "Endurance Switcher", "Self-sustaining locomotive with 60% lower wear rate, slightly fewer slots.",
                overwriteExistingStats,
                configureStats: so =>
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
                },
                configureVisualFallbacks: so =>
                {
                    SetSpriteIfEmpty(so, "sideViewSprite", sprites.LocoEndurance);
                    SetSpriteIfEmpty(so, "icon", sprites.LocoEndurance);
                    EnsureVector2Default(so, "visualSize", new Vector2(132f, 76f));
                    EnsureVector2Default(so, "smokeEmitterOffset", new Vector2(98f, 74f));
                    EnsureColorDefault(so, "visualTint", Color.white);
                });

            // 4. Starter & Shop Wagons
            WagonDef coach = CreateOrUpdate<WagonDef>(
                DataRoot + "/Wagons/Wagon_PassengerCoach.asset",
                "passenger_coach", "Passenger Coach", "High passenger capacity with modest comfort.",
                overwriteExistingStats,
                configureStats: so =>
                {
                    so.FindProperty("set").objectReferenceValue = starterSet;
                    so.FindProperty("category").enumValueIndex = (int)WagonCategory.Passenger;
                    so.FindProperty("kind").enumValueIndex = (int)WagonKind.Coach;
                    so.FindProperty("capacity").floatValue = 14f;
                    so.FindProperty("comfort").floatValue = 1.0f;
                    so.FindProperty("craftMoney").doubleValue = 40d;
                    SetCostCurve(so.FindProperty("upgradeCost"), 28d, 1.22d);
                },
                configureVisualFallbacks: so =>
                {
                    SetSpriteIfEmpty(so, "sideViewSprite", sprites.WagonCoach);
                    SetSpriteIfEmpty(so, "icon", sprites.WagonCoach);
                    EnsureVector2Default(so, "visualSize", new Vector2(120f, 64f));
                    EnsureColorDefault(so, "visualTint", Color.white);
                });

            CreateOrUpdate<WagonDef>(
                DataRoot + "/Wagons/Wagon_LuxuryParlor.asset",
                "luxury_parlor", "Parlor Car", "Fewer seats, high comfort multiplier.",
                overwriteExistingStats,
                configureStats: so =>
                {
                    so.FindProperty("set").objectReferenceValue = starterSet;
                    so.FindProperty("category").enumValueIndex = (int)WagonCategory.Passenger;
                    so.FindProperty("kind").enumValueIndex = (int)WagonKind.Luxury;
                    so.FindProperty("capacity").floatValue = 7f;
                    so.FindProperty("comfort").floatValue = 2.4f;
                    so.FindProperty("craftMoney").doubleValue = 95d;
                    SetCostCurve(so.FindProperty("upgradeCost"), 55d, 1.25d);
                },
                configureVisualFallbacks: so =>
                {
                    SetSpriteIfEmpty(so, "sideViewSprite", sprites.WagonParlor);
                    SetSpriteIfEmpty(so, "icon", sprites.WagonParlor);
                    EnsureVector2Default(so, "visualSize", new Vector2(120f, 64f));
                    EnsureColorDefault(so, "visualTint", Color.white);
                });

            WagonDef boxcar = CreateOrUpdate<WagonDef>(
                DataRoot + "/Wagons/Wagon_TimberBoxcar.asset",
                "timber_boxcar", "Timber Boxcar", "Carries town deliveries and generates small passive income.",
                overwriteExistingStats,
                configureStats: so =>
                {
                    so.FindProperty("set").objectReferenceValue = starterSet;
                    so.FindProperty("category").enumValueIndex = (int)WagonCategory.Cargo;
                    so.FindProperty("kind").enumValueIndex = (int)WagonKind.Standard;
                    so.FindProperty("capacity").floatValue = 16f;
                    so.FindProperty("passiveIncome").doubleValue = 0.25d;
                    so.FindProperty("craftMoney").doubleValue = 45d;
                    SetCostCurve(so.FindProperty("upgradeCost"), 32d, 1.22d);
                },
                configureVisualFallbacks: so =>
                {
                    SetSpriteIfEmpty(so, "sideViewSprite", sprites.WagonBoxcar);
                    SetSpriteIfEmpty(so, "icon", sprites.WagonBoxcar);
                    EnsureVector2Default(so, "visualSize", new Vector2(120f, 64f));
                    EnsureColorDefault(so, "visualTint", Color.white);
                });

            // 5. Starter Region
            RegionDef pineValley = CreateOrUpdate<RegionDef>(
                DataRoot + "/Regions/Region_PineValley.asset",
                "pine_valley", "Pine Valley", "A peaceful forested valley around a mountain lake.",
                overwriteExistingStats,
                configureStats: so =>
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
                },
                configureVisualFallbacks: so =>
                {
                    SetSpriteIfEmpty(so, "miniMapBackgroundSprite", sprites.MapPineValleyBg);
                    SetSpriteIfEmpty(so, "mountainSprite", sprites.BgMountain);
                    SetSpriteIfEmpty(so, "cloudSprite", sprites.BgCloud);
                    SetSpriteIfEmpty(so, "treeSprite", sprites.BgPineTree);
                    SetSpriteIfEmpty(so, "groundSprite", sprites.BgGrass);
                    EnsureColorDefault(so, "miniMapTint", Color.white);
                });

            // 6. Cities / Stations
            StationDef oakridge = CreateOrUpdateStation(
                "Station_Oakridge", "oakridge", "Oakridge Depot", "Main timber and passenger depot.",
                pineValley, new Vector2(-108f, -34f), canCraft: true, overwriteExistingStats, sprites);

            StationDef lakeside = CreateOrUpdateStation(
                "Station_Lakeside", "lakeside", "Lakeside Crossing", "Junction town overlooking Pine Lake.",
                pineValley, new Vector2(-22f, 26f), canCraft: false, overwriteExistingStats, sprites);

            StationDef millbrook = CreateOrUpdateStation(
                "Station_Millbrook", "millbrook", "Millbrook Mill", "Windmill settlement on the eastern plains.",
                pineValley, new Vector2(86f, -38f), canCraft: false, overwriteExistingStats, sprites);

            StationDef watchtower = CreateOrUpdateStation(
                "Station_Watchtower", "watchtower", "Watchtower Pass", "Scenic northern ridge overlook.",
                pineValley, new Vector2(74f, 44f), canCraft: false, overwriteExistingStats, sprites);

            // 7. Tracks (3-station loop Oakridge-Lakeside-Millbrook + scenic branch to Watchtower)
            CreateOrUpdateTrack("Track_Oakridge_Lakeside", "track_oakridge_lakeside", oakridge, lakeside, 60f, false, overwriteExistingStats);
            CreateOrUpdateTrack("Track_Lakeside_Millbrook", "track_lakeside_millbrook", lakeside, millbrook, 75f, false, overwriteExistingStats);
            CreateOrUpdateTrack("Track_Millbrook_Oakridge", "track_millbrook_oakridge", millbrook, oakridge, 90f, false, overwriteExistingStats);
            CreateOrUpdateTrack("Track_Lakeside_Watchtower", "track_lakeside_watchtower", lakeside, watchtower, 55f, true, overwriteExistingStats);

            // 8. GameBalance
            bool isNewBalance = false;
            GameBalance balance = AssetDatabase.LoadAssetAtPath<GameBalance>(BalancePath);
            if (balance == null)
            {
                balance = ScriptableObject.CreateInstance<GameBalance>();
                AssetDatabase.CreateAsset(balance, BalancePath);
                isNewBalance = true;
            }

            if (isNewBalance || overwriteExistingStats)
            {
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
            }
            else
            {
                if (balance.starterLocomotive == null) balance.starterLocomotive = loco;
                if (balance.starterWagons == null || balance.starterWagons.Count == 0)
                    balance.starterWagons = new List<WagonDef> { coach, boxcar };
                if (balance.starterRouteFrom == null) balance.starterRouteFrom = oakridge;
                if (balance.starterRouteTo == null) balance.starterRouteTo = lakeside;
                if (balance.defaultDelivery == null) balance.defaultDelivery = crates;
            }
            EditorUtility.SetDirty(balance);

            RebuildDatabase();
            AssetDatabase.SaveAssets();
            Debug.Log("[TrainIdle] Ensured starter content, pixel-art placeholder sprites, and GameBalance.");
            return balance;
        }

        [MenuItem("TrainIdle/Art & Prefabs/Rebuild UI & Train Prefabs", priority = 42)]
        public static WidgetPrefabAndSceneBuilder.PrefabBundle RebuildUiAndTrainPrefabs()
        {
            GameBalance balance = EnsureStarterContent(overwriteExistingStats: false);
            DefinitionDatabase db = RebuildDatabase();
            PlaceholderPixelArtGenerator.SpriteBundle sprites =
                PlaceholderPixelArtGenerator.EnsureAllSprites(overwriteExisting: false);
            WidgetPrefabAndSceneBuilder.PrefabBundle bundle =
                WidgetPrefabAndSceneBuilder.BuildAllPrefabs(sprites, db, balance);
            Debug.Log("[TrainIdle] Rebuilt all modular UI, Train, Wagon, Station, and Mini-Map Prefabs under Assets/_Project/Prefabs/.");
            return bundle;
        }

        [MenuItem("TrainIdle/Definitions/Rebuild Database", priority = 30)]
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

        [MenuItem("TrainIdle/Setup/Create Bootstrap Scene", priority = 23)]
        public static void CreateBootstrapScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            ConfigurePcWidgetSettings();

            // Create the clean target scene FIRST so NewSceneMode.Single never unloads freshly loaded Prefab assets!
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            PlaceholderPixelArtGenerator.SpriteBundle sprites =
                PlaceholderPixelArtGenerator.EnsureAllSprites(overwriteExisting: false);
            GameBalance balance = EnsureStarterContent(overwriteExistingStats: false);
            DefinitionDatabase db = RebuildDatabase();
            WidgetPrefabAndSceneBuilder.PrefabBundle prefabs =
                WidgetPrefabAndSceneBuilder.BuildAllPrefabs(sprites, db, balance);

            // Orthographic camera with HDR/MSAA/DynamicRes off so pixel art stays crisp & RGBA8 alpha=0 works cleanly for desktop overlays
            GameObject cameraGo = new GameObject("MainCamera") { tag = "MainCamera" };
            Camera cam = cameraGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.allowDynamicResolution = false;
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
            canvas.pixelPerfect = true;

            UnityEngine.UI.CanvasScaler scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            canvasGo.AddComponent<TrainWidgetHud>();

            // Instantiate real Prefab assets into WidgetCanvas and wire all [SerializeField] Inspector slots!
            WidgetPrefabAndSceneBuilder.PopulateWidgetCanvasInScene(canvas, sprites, prefabs);

            Directory.CreateDirectory(Path.GetDirectoryName(BootstrapScenePath));
            EditorSceneManager.SaveScene(scene, BootstrapScenePath);
            AddToBuildSettingsFirst(BootstrapScenePath);
            Debug.Log($"[TrainIdle] Created {BootstrapScenePath} with pre-built Prefab instances, pixel-art sprites, and editable [SerializeField] references.");
        }

        [MenuItem("TrainIdle/Save/Delete Save File", priority = 60)]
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

        [MenuItem("TrainIdle/Save/Open Save Folder", priority = 61)]
        public static void OpenSaveFolder() => EditorUtility.RevealInFinder(Application.persistentDataPath);

        private static StationDef CreateOrUpdateStation(
            string fileName, string id, string displayName, string description,
            RegionDef region, Vector2 mapPos, bool canCraft, bool overwriteExistingStats,
            PlaceholderPixelArtGenerator.SpriteBundle sprites)
        {
            return CreateOrUpdate<StationDef>(
                $"{DataRoot}/Stations/{fileName}.asset",
                id, displayName, description,
                overwriteExistingStats,
                configureStats: so =>
                {
                    so.FindProperty("region").objectReferenceValue = region;
                    so.FindProperty("mapPosition").vector2Value = mapPos;
                    so.FindProperty("canCraftLocomotives").boolValue = canCraft;
                },
                configureVisualFallbacks: so =>
                {
                    SetSpriteIfEmpty(so, "buildingSprite", sprites.StationDepot);
                    SetSpriteIfEmpty(so, "mapPinSprite", sprites.MapStationPin);
                    SetSpriteIfEmpty(so, "icon", sprites.MapStationPin);
                    EnsureVector2Default(so, "buildingSize", new Vector2(248f, 112f));
                    EnsureColorDefault(so, "buildingTint", Color.white);
                    EnsureColorDefault(so, "mapPinColor", Color.white);
                });
        }

        private static TrackDef CreateOrUpdateTrack(
            string fileName, string id, StationDef a, StationDef b, float length, bool scenic, bool overwriteExistingStats)
        {
            return CreateOrUpdate<TrackDef>(
                $"{DataRoot}/Tracks/{fileName}.asset",
                id, $"{a.DisplayName} – {b.DisplayName}", "",
                overwriteExistingStats,
                configureStats: so =>
                {
                    so.FindProperty("stationA").objectReferenceValue = a;
                    so.FindProperty("stationB").objectReferenceValue = b;
                    so.FindProperty("length").floatValue = length;
                    so.FindProperty("scenic").boolValue = scenic;
                },
                configureVisualFallbacks: so =>
                {
                    SerializedProperty th = so.FindProperty("mapLineThickness");
                    if (th != null && th.floatValue <= 0.5f) th.floatValue = 5f;
                });
        }

        private static T CreateOrUpdate<T>(
            string assetPath,
            string id,
            string displayName,
            string description,
            bool overwriteExistingStats,
            System.Action<SerializedObject> configureStats,
            System.Action<SerializedObject> configureVisualFallbacks) where T : GameDefinition
        {
            EnsureFolder(Path.GetDirectoryName(assetPath).Replace('\\', '/'));

            bool isNew = false;
            T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, assetPath);
                isNew = true;
            }

            SerializedObject so = new SerializedObject(asset);
            if (isNew || overwriteExistingStats)
            {
                so.FindProperty("id").stringValue = id;
                so.FindProperty("displayName").stringValue = displayName;
                so.FindProperty("description").stringValue = description;
                configureStats?.Invoke(so);
            }

            configureVisualFallbacks?.Invoke(so);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void SetSpriteIfEmpty(SerializedObject so, string propName, Sprite fallback)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null && prop.objectReferenceValue == null && fallback != null)
                prop.objectReferenceValue = fallback;
        }

        private static void EnsureVector2Default(SerializedObject so, string propName, Vector2 defaultVal)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null && prop.vector2Value.sqrMagnitude < 1f)
                prop.vector2Value = defaultVal;
        }

        private static void EnsureColorDefault(SerializedObject so, string propName, Color defaultVal)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null && prop.colorValue.a <= 0.001f && prop.colorValue.r <= 0.001f &&
                prop.colorValue.g <= 0.001f && prop.colorValue.b <= 0.001f)
                prop.colorValue = defaultVal;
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
