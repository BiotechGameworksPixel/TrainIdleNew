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
            // A desktop companion runs once: a second launch (e.g. "Start with Windows" + a Steam click) focuses the first.
            PlayerSettings.forceSingleInstance = true;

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
                "starter_steam_set", "Rusty Steam Set", "Tier 0 tutorial steam set (Lv.6 upgrade wall).",
                overwriteExistingStats,
                configureStats: so =>
                {
                    so.FindProperty("tier").intValue = 0;
                    so.FindProperty("upgradeLimit").intValue = 6;
                },
                configureVisualFallbacks: null);

            // 2. Resources (Deliveries & Upgrade Materials)
            ResourceDef crates = CreateOrUpdate<ResourceDef>(
                DataRoot + "/Resources/Resource_GeneralCrates.asset",
                "general_crates", "General Crates", "Everyday town supplies auto-loaded at stations.",
                overwriteExistingStats,
                configureStats: so =>
                {
                    so.FindProperty("category").enumValueIndex = (int)ResourceCategory.Delivery;
                    so.FindProperty("weightPerUnit").floatValue = 1f;
                    so.FindProperty("baseValue").doubleValue = 1.0d;
                },
                configureVisualFallbacks: so =>
                {
                    SetSpriteIfEmpty(so, "icon", sprites.ResGeneralCrates);
                    EnsureColorDefault(so, "iconTint", Color.white);
                });

            ResourceDef lumber = CreateOrUpdate<ResourceDef>(
                DataRoot + "/Resources/Resource_ResinLumber.asset",
                "resin_lumber", "Resin Lumber", "Fragrant pine planks cut at Oakridge timber yards (demanded across the lake).",
                overwriteExistingStats,
                configureStats: so =>
                {
                    so.FindProperty("category").enumValueIndex = (int)ResourceCategory.Delivery;
                    so.FindProperty("weightPerUnit").floatValue = 1f;
                    so.FindProperty("baseValue").doubleValue = 1.2d;
                },
                configureVisualFallbacks: so =>
                {
                    SetSpriteIfEmpty(so, "icon", sprites.ResResinLumber);
                    EnsureColorDefault(so, "iconTint", Color.white);
                });

            ResourceDef steel = CreateOrUpdate<ResourceDef>(
                DataRoot + "/Resources/Resource_ScrapSteel.asset",
                "scrap_steel", "Scrap Steel", "Salvaged iron plates & rivets used to craft and upgrade locomotives.",
                overwriteExistingStats,
                configureStats: so =>
                {
                    so.FindProperty("category").enumValueIndex = (int)ResourceCategory.UpgradeMaterial;
                    so.FindProperty("weightPerUnit").floatValue = 2f;
                    so.FindProperty("baseValue").doubleValue = 0d;
                },
                configureVisualFallbacks: so =>
                {
                    SetSpriteIfEmpty(so, "icon", sprites.ResScrapSteel);
                    EnsureColorDefault(so, "iconTint", Color.white);
                });

            ResourceDef gears = CreateOrUpdate<ResourceDef>(
                DataRoot + "/Resources/Resource_BrassGears.asset",
                "brass_gears", "Brass Gears", "Precision valve cogs and sprockets salvaged from trackside workshops.",
                overwriteExistingStats,
                configureStats: so =>
                {
                    so.FindProperty("category").enumValueIndex = (int)ResourceCategory.UpgradeMaterial;
                    so.FindProperty("weightPerUnit").floatValue = 1f;
                    so.FindProperty("baseValue").doubleValue = 0d;
                },
                configureVisualFallbacks: so =>
                {
                    SetSpriteIfEmpty(so, "icon", sprites.ResBrassGears);
                    EnsureColorDefault(so, "iconTint", Color.white);
                });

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
                    so.FindProperty("passengerSlots").intValue = 3;
                    so.FindProperty("cargoSlots").intValue = 1;
                    // Crafting another one starts a new Tier 0 line, so it can't be free.
                    so.FindProperty("craftMoney").doubleValue = 150d;
                    SetMaterials(so.FindProperty("craftMaterials"), (steel, 2L));
                    so.FindProperty("supportedBiomes").intValue = (int)Biome.Temperate;
                    so.FindProperty("conditionFloor").floatValue = 0.40f;
                    SetCostCurve(so.FindProperty("upgradeCost"), 45d, 1.25d);
                    SetMaterialCurve(so.FindProperty("upgradeCost"), 1.3d, 3, (steel, 2L));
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
                    so.FindProperty("passengerSlots").intValue = 2;
                    so.FindProperty("cargoSlots").intValue = 1;
                    so.FindProperty("maintenanceRate").floatValue = 0.40f;
                    so.FindProperty("craftMoney").doubleValue = 180d;
                    SetMaterials(so.FindProperty("craftMaterials"), (steel, 4L), (gears, 4L));
                    so.FindProperty("supportedBiomes").intValue = (int)Biome.Temperate;
                    so.FindProperty("conditionFloor").floatValue = 0.60f;
                    SetCostCurve(so.FindProperty("upgradeCost"), 50d, 1.25d);
                    SetMaterialCurve(so.FindProperty("upgradeCost"), 1.3d, 3, (steel, 2L));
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
                    SetMaterials(so.FindProperty("craftMaterials"), (gears, 1L));
                    SetCostCurve(so.FindProperty("upgradeCost"), 28d, 1.22d);
                    SetMaterialCurve(so.FindProperty("upgradeCost"), 1.3d, 3, (gears, 1L));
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
                    SetMaterials(so.FindProperty("craftMaterials"), (gears, 2L), (steel, 1L));
                    SetCostCurve(so.FindProperty("upgradeCost"), 55d, 1.25d);
                    SetMaterialCurve(so.FindProperty("upgradeCost"), 1.3d, 3, (gears, 1L));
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
                    SetMaterials(so.FindProperty("craftMaterials"), (steel, 1L));
                    SetCostCurve(so.FindProperty("upgradeCost"), 32d, 1.22d);
                    SetMaterialCurve(so.FindProperty("upgradeCost"), 1.3d, 3, (steel, 1L));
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

            // 6. Cities / Stations (with supplied & demanded Delivery goods)
            StationDef oakridge = CreateOrUpdateStation(
                "Station_Oakridge", "oakridge", "Oakridge Depot", "Main timber and passenger depot.",
                pineValley, new Vector2(-108f, -34f), canCraft: true, overwriteExistingStats, sprites,
                defaultSupplies: new[] { lumber, crates }, defaultDemands: new[] { crates });

            StationDef lakeside = CreateOrUpdateStation(
                "Station_Lakeside", "lakeside", "Lakeside Crossing", "Junction town overlooking Pine Lake.",
                pineValley, new Vector2(-22f, 26f), canCraft: false, overwriteExistingStats, sprites,
                defaultSupplies: new[] { crates }, defaultDemands: new[] { lumber });

            StationDef millbrook = CreateOrUpdateStation(
                "Station_Millbrook", "millbrook", "Millbrook Mill", "Windmill settlement on the eastern plains.",
                pineValley, new Vector2(86f, -38f), canCraft: false, overwriteExistingStats, sprites,
                defaultSupplies: new[] { crates }, defaultDemands: new[] { lumber }, passengerVolume: 1.2f);

            StationDef watchtower = CreateOrUpdateStation(
                "Station_Watchtower", "watchtower", "Watchtower Pass", "Scenic northern ridge overlook.",
                pineValley, new Vector2(74f, 44f), canCraft: false, overwriteExistingStats, sprites,
                defaultSupplies: new[] { crates }, defaultDemands: new[] { crates, lumber }, passengerLuxury: 1.3f);

            // 7. Tracks (3-station loop Oakridge-Lakeside-Millbrook + scenic branch to Watchtower)
            CreateOrUpdateTrack("Track_Oakridge_Lakeside", "track_oakridge_lakeside", oakridge, lakeside, 5000f, false, overwriteExistingStats);
            CreateOrUpdateTrack("Track_Lakeside_Millbrook", "track_lakeside_millbrook", lakeside, millbrook, 6400f, false, overwriteExistingStats);
            CreateOrUpdateTrack("Track_Millbrook_Oakridge", "track_millbrook_oakridge", millbrook, oakridge, 8400f, false, overwriteExistingStats);
            CreateOrUpdateTrack("Track_Lakeside_Watchtower", "track_lakeside_watchtower", lakeside, watchtower, 4400f, true, overwriteExistingStats);

            // 8. Starter Contracts / Quests
            QuestDef valleySupplyQuest = CreateOrUpdate<QuestDef>(
                DataRoot + "/Quests/Quest_ValleySupplyRun.asset",
                "valley_supply_run", "Valley Supply Run", "Complete early freight deliveries across Pine Valley.",
                overwriteExistingStats,
                configureStats: so =>
                {
                    so.FindProperty("prerequisites").arraySize = 0;
                    so.FindProperty("consumeGatheredResourcesOnClaim").boolValue = false;
                    SerializedProperty objs = so.FindProperty("objectives");
                    objs.arraySize = 1;
                    SetQuestObjective(objs.GetArrayElementAtIndex(0), ObjectiveType.DeliverResource, null, 32L);
                    so.FindProperty("rewardMoney").doubleValue = 400d;
                    so.FindProperty("rewardXp").intValue = 15;
                    SerializedProperty rews = so.FindProperty("rewardResources");
                    rews.arraySize = 1;
                    SetResourceAmount(rews.GetArrayElementAtIndex(0), steel, 2L);
                },
                configureVisualFallbacks: so => SetSpriteIfEmpty(so, "icon", sprites.ResGeneralCrates));

            CreateOrUpdate<QuestDef>(
                DataRoot + "/Quests/Quest_TracksideSalvage.asset",
                "trackside_salvage", "Trackside Salvage", "Gather Scrap Steel. Running trains find some along the way; travel events and contracts give it too.",
                overwriteExistingStats,
                configureStats: so =>
                {
                    so.FindProperty("prerequisites").arraySize = 0;
                    so.FindProperty("consumeGatheredResourcesOnClaim").boolValue = false;
                    SerializedProperty objs = so.FindProperty("objectives");
                    objs.arraySize = 1;
                    SetQuestObjective(objs.GetArrayElementAtIndex(0), ObjectiveType.GatherResource, steel, 3L);
                    so.FindProperty("rewardMoney").doubleValue = 300d;
                    so.FindProperty("rewardXp").intValue = 20;
                    SerializedProperty rews = so.FindProperty("rewardResources");
                    rews.arraySize = 1;
                    SetResourceAmount(rews.GetArrayElementAtIndex(0), gears, 2L);
                },
                configureVisualFallbacks: so => SetSpriteIfEmpty(so, "icon", sprites.ResScrapSteel));

            QuestDef timberBoomQuest = CreateOrUpdate<QuestDef>(
                DataRoot + "/Quests/Quest_OakridgeTimberBoom.asset",
                "oakridge_timber_boom", "Oakridge Timber Boom", "Deliver Resin Lumber and develop Pine Valley's railway to Welfare Lv.1.",
                overwriteExistingStats,
                configureStats: so =>
                {
                    SerializedProperty prereqs = so.FindProperty("prerequisites");
                    prereqs.arraySize = 1;
                    prereqs.GetArrayElementAtIndex(0).objectReferenceValue = valleySupplyQuest;
                    so.FindProperty("consumeGatheredResourcesOnClaim").boolValue = false;
                    SerializedProperty objs = so.FindProperty("objectives");
                    objs.arraySize = 2;
                    SetQuestObjective(objs.GetArrayElementAtIndex(0), ObjectiveType.DeliverResource, lumber, 32L);
                    SetQuestObjective(objs.GetArrayElementAtIndex(1), ObjectiveType.ReachWelfareLevel, null, 1L);
                    so.FindProperty("rewardMoney").doubleValue = 1200d;
                    so.FindProperty("rewardXp").intValue = 35;
                    SerializedProperty rews = so.FindProperty("rewardResources");
                    rews.arraySize = 2;
                    SetResourceAmount(rews.GetArrayElementAtIndex(0), steel, 4L);
                    SetResourceAmount(rews.GetArrayElementAtIndex(1), gears, 3L);
                },
                configureVisualFallbacks: so => SetSpriteIfEmpty(so, "icon", sprites.ResResinLumber));

            // 8b. Phase 4 contracts, stations & tracks (unlock ladder)
            QuestDef surveyQuest = CreateOrUpdate<QuestDef>(
                DataRoot + "/Quests/Quest_SurveyQuarryLine.asset",
                "survey_quarry_line", "Survey the Quarry Line", "Gather Scrap Steel for survey stakes and grow Pine Valley to Welfare Lv.1. Opens Ironvale Quarry.",
                overwriteExistingStats,
                configureStats: so =>
                {
                    SerializedProperty prereqs = so.FindProperty("prerequisites");
                    prereqs.arraySize = 1;
                    prereqs.GetArrayElementAtIndex(0).objectReferenceValue = valleySupplyQuest;
                    so.FindProperty("consumeGatheredResourcesOnClaim").boolValue = false;
                    SerializedProperty objs = so.FindProperty("objectives");
                    objs.arraySize = 2;
                    SetQuestObjective(objs.GetArrayElementAtIndex(0), ObjectiveType.GatherResource, steel, 10L);
                    SetQuestObjective(objs.GetArrayElementAtIndex(1), ObjectiveType.ReachWelfareLevel, null, 1L);
                    so.FindProperty("rewardMoney").doubleValue = 1500d;
                    so.FindProperty("rewardXp").intValue = 40;
                    SerializedProperty rews = so.FindProperty("rewardResources");
                    rews.arraySize = 1;
                    SetResourceAmount(rews.GetArrayElementAtIndex(0), gears, 4L);
                },
                configureVisualFallbacks: so => SetSpriteIfEmpty(so, "icon", sprites.ResScrapSteel));

            CreateOrUpdate<QuestDef>(
                DataRoot + "/Quests/Quest_CedarFallsOrders.asset",
                "cedar_falls_orders", "Cedar Falls Sawmill Orders", "The sawmill at Cedar Falls is booming. Deliver 80 Resin Lumber across the valley.",
                overwriteExistingStats,
                configureStats: so =>
                {
                    SerializedProperty prereqs = so.FindProperty("prerequisites");
                    prereqs.arraySize = 1;
                    prereqs.GetArrayElementAtIndex(0).objectReferenceValue = timberBoomQuest;
                    so.FindProperty("consumeGatheredResourcesOnClaim").boolValue = false;
                    SerializedProperty objs = so.FindProperty("objectives");
                    objs.arraySize = 1;
                    SetQuestObjective(objs.GetArrayElementAtIndex(0), ObjectiveType.DeliverResource, lumber, 80L);
                    so.FindProperty("rewardMoney").doubleValue = 3000d;
                    so.FindProperty("rewardXp").intValue = 50;
                    SerializedProperty rews = so.FindProperty("rewardResources");
                    rews.arraySize = 2;
                    SetResourceAmount(rews.GetArrayElementAtIndex(0), steel, 6L);
                    SetResourceAmount(rews.GetArrayElementAtIndex(1), gears, 6L);
                },
                configureVisualFallbacks: so => SetSpriteIfEmpty(so, "icon", sprites.ResResinLumber));

            CreateOrUpdate<QuestDef>(
                DataRoot + "/Quests/Quest_SummitGrandOpening.asset",
                "summit_grand_opening", "Summit Lodge Grand Opening", "Carry 250 passengers and raise Pine Valley to Welfare Lv.2 so Summit Lodge can open its doors.",
                overwriteExistingStats,
                configureStats: so =>
                {
                    SerializedProperty prereqs = so.FindProperty("prerequisites");
                    prereqs.arraySize = 1;
                    prereqs.GetArrayElementAtIndex(0).objectReferenceValue = surveyQuest;
                    so.FindProperty("consumeGatheredResourcesOnClaim").boolValue = false;
                    SerializedProperty objs = so.FindProperty("objectives");
                    objs.arraySize = 2;
                    SetQuestObjective(objs.GetArrayElementAtIndex(0), ObjectiveType.TransportPassengers, null, 250L);
                    SetQuestObjective(objs.GetArrayElementAtIndex(1), ObjectiveType.ReachWelfareLevel, null, 2L);
                    so.FindProperty("rewardMoney").doubleValue = 6000d;
                    so.FindProperty("rewardXp").intValue = 80;
                    SerializedProperty rews = so.FindProperty("rewardResources");
                    rews.arraySize = 2;
                    SetResourceAmount(rews.GetArrayElementAtIndex(0), steel, 10L);
                    SetResourceAmount(rews.GetArrayElementAtIndex(1), gears, 10L);
                },
                configureVisualFallbacks: so => SetSpriteIfEmpty(so, "icon", sprites.ResGeneralCrates));

            StationDef cedarFalls = CreateOrUpdateStation(
                "Station_CedarFalls", "cedar_falls", "Cedar Falls", "Sawmill town at the foot of the falls. Lots of mill workers ride the train.",
                pineValley, new Vector2(165f, -72f), canCraft: false, overwriteExistingStats, sprites,
                defaultSupplies: new[] { lumber }, defaultDemands: new[] { crates },
                requiredWelfare: 1, passengerVolume: 1.25f);

            StationDef ironvale = CreateOrUpdateStation(
                "Station_IronvaleQuarry", "ironvale_quarry", "Ironvale Quarry", "Granite quarry that ships crates out and needs timber for scaffolding.",
                pineValley, new Vector2(-132f, -86f), canCraft: false, overwriteExistingStats, sprites,
                defaultSupplies: new[] { crates }, defaultDemands: new[] { lumber },
                unlockQuest: surveyQuest, passengerVolume: 1.3f, passengerLuxury: 0.8f);

            StationDef summitLodge = CreateOrUpdateStation(
                "Station_SummitLodge", "summit_lodge", "Summit Lodge", "Mountain resort high above the lake. Wealthy tourists pay well for comfort.",
                pineValley, new Vector2(118f, 96f), canCraft: false, overwriteExistingStats, sprites,
                defaultSupplies: new[] { crates }, defaultDemands: new[] { crates, lumber },
                requiredWelfare: 2, passengerVolume: 0.8f, passengerLuxury: 1.6f);

            CreateOrUpdateTrack("Track_Millbrook_CedarFalls", "track_millbrook_cedarfalls", millbrook, cedarFalls, 7400f, false, overwriteExistingStats);
            CreateOrUpdateTrack("Track_Oakridge_Ironvale", "track_oakridge_ironvale", oakridge, ironvale, 6000f, false, overwriteExistingStats);
            CreateOrUpdateTrack("Track_Watchtower_SummitLodge", "track_watchtower_summit", watchtower, summitLodge, 15400f, true, overwriteExistingStats, requiredRailLevel: 2);

            // 9. Random Trackside Travel Events
            CreateOrUpdate<TravelEventDef>(
                DataRoot + "/Events/Event_AbandonedSiding.asset",
                "abandoned_siding", "Abandoned Siding", "An overgrown spur track holds rusted boiler plates beside the ballast.",
                overwriteExistingStats,
                configureStats: so =>
                {
                    so.FindProperty("selectionWeight").floatValue = 1f;
                    so.FindProperty("choiceALabel").stringValue = "Pry Loose Steel (-4% Cond)";
                    so.FindProperty("choiceAMoneyCost").doubleValue = 0d;
                    so.FindProperty("choiceAConditionCost").floatValue = 0.04f;
                    so.FindProperty("choiceAMoneyReward").doubleValue = 0d;
                    SerializedProperty aRew = so.FindProperty("choiceACargoRewards");
                    aRew.arraySize = 1;
                    SetResourceAmount(aRew.GetArrayElementAtIndex(0), steel, 2L);
                    so.FindProperty("choiceAResultText").stringValue = "Pried loose Scrap Steel plates aboard!";

                    so.FindProperty("choiceBLabel").stringValue = "Keep Rolling (+$80)";
                    so.FindProperty("choiceBMoneyReward").doubleValue = 80d;
                    so.FindProperty("choiceBCargoRewards").arraySize = 0;
                    so.FindProperty("choiceBResultText").stringValue = "Kept rolling on schedule (+$80 bonus).";
                },
                configureVisualFallbacks: so => SetSpriteIfEmpty(so, "icon", sprites.ResScrapSteel));

            CreateOrUpdate<TravelEventDef>(
                DataRoot + "/Events/Event_SignalmanWorkshop.asset",
                "signalman_workshop", "Trackside Signal Box", "A veteran signalman waves a lantern, offering spare brass valve cogs.",
                overwriteExistingStats,
                configureStats: so =>
                {
                    so.FindProperty("selectionWeight").floatValue = 1f;
                    so.FindProperty("choiceALabel").stringValue = "Buy Cogs (-$150)";
                    so.FindProperty("choiceAMoneyCost").doubleValue = 150d;
                    so.FindProperty("choiceAConditionCost").floatValue = 0f;
                    so.FindProperty("choiceAMoneyReward").doubleValue = 0d;
                    SerializedProperty aRew = so.FindProperty("choiceACargoRewards");
                    aRew.arraySize = 1;
                    SetResourceAmount(aRew.GetArrayElementAtIndex(0), gears, 2L);
                    so.FindProperty("choiceAResultText").stringValue = "Bought precision Brass Gears from the signalman!";

                    so.FindProperty("choiceBLabel").stringValue = "Wave & Pass (+$60)";
                    so.FindProperty("choiceBMoneyReward").doubleValue = 60d;
                    so.FindProperty("choiceBCargoRewards").arraySize = 0;
                    so.FindProperty("choiceBResultText").stringValue = "Exchanged line reports with the signalman (+$60).";
                },
                configureVisualFallbacks: so => SetSpriteIfEmpty(so, "icon", sprites.ResBrassGears));

            CreateOrUpdate<TravelEventDef>(
                DataRoot + "/Events/Event_StrandedTimberCart.asset",
                "stranded_timber_cart", "Stranded Timber Cart", "A broken mule cart sits beside the rails with pine planks and iron fittings.",
                overwriteExistingStats,
                configureStats: so =>
                {
                    so.FindProperty("selectionWeight").floatValue = 1f;
                    so.FindProperty("choiceALabel").stringValue = "Load Logs & Scrap";
                    so.FindProperty("choiceAMoneyCost").doubleValue = 0d;
                    so.FindProperty("choiceAConditionCost").floatValue = 0f;
                    so.FindProperty("choiceAMoneyReward").doubleValue = 0d;
                    SerializedProperty aRew = so.FindProperty("choiceACargoRewards");
                    aRew.arraySize = 2;
                    SetResourceAmount(aRew.GetArrayElementAtIndex(0), lumber, 2L);
                    SetResourceAmount(aRew.GetArrayElementAtIndex(1), steel, 1L);
                    so.FindProperty("choiceAResultText").stringValue = "Loaded Resin Lumber and Scrap Steel aboard!";

                    so.FindProperty("choiceBLabel").stringValue = "Escort Fee (+$120)";
                    so.FindProperty("choiceBMoneyReward").doubleValue = 120d;
                    so.FindProperty("choiceBCargoRewards").arraySize = 0;
                    so.FindProperty("choiceBResultText").stringValue = "Radioed the depot crew (+$120 fee).";
                },
                configureVisualFallbacks: so => SetSpriteIfEmpty(so, "icon", sprites.WorldGroundSalvage));

            CreateOrUpdate<TravelEventDef>(
                DataRoot + "/Events/Event_Rockslide.asset",
                "rockslide_ahead", "Rockslide Ahead", "Loose rocks block the line, studded with old iron rail spikes.",
                overwriteExistingStats,
                configureStats: so =>
                {
                    so.FindProperty("selectionWeight").floatValue = 1f;
                    so.FindProperty("choiceALabel").stringValue = "Clear It Ourselves (-6% Cond)";
                    so.FindProperty("choiceAMoneyCost").doubleValue = 0d;
                    so.FindProperty("choiceAConditionCost").floatValue = 0.06f;
                    so.FindProperty("choiceAMoneyReward").doubleValue = 0d;
                    SerializedProperty aRew = so.FindProperty("choiceACargoRewards");
                    aRew.arraySize = 1;
                    SetResourceAmount(aRew.GetArrayElementAtIndex(0), steel, 3L);
                    so.FindProperty("choiceAResultText").stringValue = "Cleared the rocks and kept the iron spikes!";
                    so.FindProperty("choiceBLabel").stringValue = "Wait for the Crew";
                    so.FindProperty("choiceBMoneyReward").doubleValue = 0d;
                    so.FindProperty("choiceBCargoRewards").arraySize = 0;
                    so.FindProperty("choiceBResultText").stringValue = "Waited for the track crew to clear the line.";
                },
                configureVisualFallbacks: so => SetSpriteIfEmpty(so, "icon", sprites.ResScrapSteel));

            CreateOrUpdate<TravelEventDef>(
                DataRoot + "/Events/Event_StrandedHikers.asset",
                "stranded_hikers", "Stranded Hikers", "A group of tired hikers waves from the trackside.",
                overwriteExistingStats,
                configureStats: so =>
                {
                    so.FindProperty("selectionWeight").floatValue = 1f;
                    so.FindProperty("choiceALabel").stringValue = "Give Them a Lift (+$300)";
                    so.FindProperty("choiceAMoneyCost").doubleValue = 0d;
                    so.FindProperty("choiceAConditionCost").floatValue = 0.02f;
                    so.FindProperty("choiceAMoneyReward").doubleValue = 300d;
                    so.FindProperty("choiceACargoRewards").arraySize = 0;
                    so.FindProperty("choiceAResultText").stringValue = "The hikers paid their fare (+$300).";
                    so.FindProperty("choiceBLabel").stringValue = "Radio the Ranger (+$60)";
                    so.FindProperty("choiceBMoneyReward").doubleValue = 60d;
                    so.FindProperty("choiceBCargoRewards").arraySize = 0;
                    so.FindProperty("choiceBResultText").stringValue = "The ranger thanked you with a tip (+$60).";
                },
                configureVisualFallbacks: so => SetSpriteIfEmpty(so, "icon", sprites.WorldGroundSalvage));

            // 10. GameBalance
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
                // Phase 3.5 tuning: 5-10 min legs, slowdown-based wear, passive salvage.
                balance.passengerFarePerUnit = 0.013d; // +4% for the loading time at stations
                balance.cargoRatePerUnit = 0.00936d;
                balance.scenicComfortBonus = 0f; // Tourist wagons are the scenic bonus
                balance.dockSeconds = 8f;
                balance.loadSeconds = 10f;
                balance.loadSecondsPerPassengerWagon = 2f;
                balance.loadSecondsPerCargoWagon = 3f;
                balance.wearPerDistanceUnit = 0.000011f;
                balance.wornThreshold = 0.75f;
                balance.speedLossPerConditionLost = 0.5f;
                balance.autoRepairUnlockedAtStart = false; // Manager Lv.4
                balance.travelEventIntervalSeconds = 150f;
                balance.travelEventExpirySeconds = 60f;
                balance.salvageTravelSecondsPerRoll = 60f;
                balance.newLineBonusPeak = 1.0f;
                balance.newLineBonusSeconds = 10800f;
                balance.speedPerLevel = 0.10f;
                balance.capacityPerLevel = 0.12f;
                balance.swapKeepsLevels = 0.67f;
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

            // Tech trees: Tier 1-4 sets, example models and the three research tabs (assets saved first so the
            // starter set/materials load by path). Also migrates the old Phase 5 trees.
            AssetDatabase.SaveAssets();
            TechTreeExamples.Ensure(overwriteExistingStats);
            ManagerContent.Ensure(overwriteExistingStats);

            RebuildDatabase();
            AssetDatabase.SaveAssets();
            Debug.Log("[TrainIdle] Ensured starter content, pixel-art placeholder sprites, and GameBalance.");
            return balance;
        }

        [MenuItem("TrainIdle/Art & Prefabs/Rebuild UI & Train Prefabs (overwrites hand edits)…", priority = 42)]
        public static WidgetPrefabAndSceneBuilder.PrefabBundle RebuildUiAndTrainPrefabs()
        {
            if (!UiRebuildGuard.Confirm("Rebuild UI & Train Prefabs")) return default;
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
            if (!UiRebuildGuard.Confirm("Create Bootstrap Scene")) return;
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
            // WidgetLayoutController sets the scale from Windows scaling and the player's UI size.
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            // Instantiate real Prefab assets into WidgetCanvas and wire all [SerializeField] Inspector slots!
            WidgetPrefabAndSceneBuilder.PopulateWidgetCanvasInScene(canvas, sprites, prefabs);

            Directory.CreateDirectory(Path.GetDirectoryName(BootstrapScenePath));
            EditorSceneManager.SaveScene(scene, BootstrapScenePath);
            AddToBuildSettingsFirst(BootstrapScenePath);
            SceneSyncTools.Sync();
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

            SaveSystem save = SaveSlots.Game.OpenCurrent();
            save.Backup(own: true);
            save.Delete();
            Debug.Log($"[TrainIdle] Deleted {save.FilePath} (a copy is in its backups folder).");
        }

        [MenuItem("TrainIdle/Save/Open Save Folder", priority = 61)]
        public static void OpenSaveFolder() => EditorUtility.RevealInFinder(Application.persistentDataPath);

        private static StationDef CreateOrUpdateStation(
            string fileName, string id, string displayName, string description,
            RegionDef region, Vector2 mapPos, bool canCraft, bool overwriteExistingStats,
            PlaceholderPixelArtGenerator.SpriteBundle sprites,
            ResourceDef[] defaultSupplies = null,
            ResourceDef[] defaultDemands = null,
            int requiredWelfare = 0,
            QuestDef unlockQuest = null,
            float passengerVolume = 1f,
            float passengerLuxury = 1f)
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
                    SetResourceArray(so.FindProperty("supplies"), defaultSupplies);
                    SetResourceArray(so.FindProperty("demands"), defaultDemands);
                    so.FindProperty("requiredWelfareLevel").intValue = requiredWelfare;
                    SerializedProperty uq = so.FindProperty("unlockQuests");
                    uq.arraySize = unlockQuest != null ? 1 : 0;
                    if (unlockQuest != null) uq.GetArrayElementAtIndex(0).objectReferenceValue = unlockQuest;
                    so.FindProperty("passengerVolumeMultiplier").floatValue = passengerVolume;
                    so.FindProperty("passengerLuxuryMultiplier").floatValue = passengerLuxury;
                },
                configureVisualFallbacks: so =>
                {
                    SetSpriteIfEmpty(so, "buildingSprite", sprites.StationDepot);
                    SetSpriteIfEmpty(so, "mapPinSprite", sprites.MapStationPin);
                    SetSpriteIfEmpty(so, "icon", sprites.MapStationPin);
                    EnsureVector2Default(so, "buildingSize", new Vector2(261f, 93f));
                    EnsureColorDefault(so, "buildingTint", Color.white);
                    EnsureColorDefault(so, "mapPinColor", Color.white);
                    if (so.FindProperty("supplies").arraySize == 0)
                        SetResourceArray(so.FindProperty("supplies"), defaultSupplies);
                    if (so.FindProperty("demands").arraySize == 0)
                        SetResourceArray(so.FindProperty("demands"), defaultDemands);
                });
        }

        private static void SetResourceArray(SerializedProperty arrayProp, ResourceDef[] items)
        {
            if (arrayProp == null) return;
            if (items == null || items.Length == 0)
            {
                arrayProp.arraySize = 0;
                return;
            }
            arrayProp.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++)
                arrayProp.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        private static void SetQuestObjective(SerializedProperty elem, ObjectiveType type, ResourceDef resource, long amount)
        {
            elem.FindPropertyRelative("type").enumValueIndex = (int)type;
            elem.FindPropertyRelative("resource").objectReferenceValue = resource;
            elem.FindPropertyRelative("amount").longValue = amount;
        }

        private static void SetResourceAmount(SerializedProperty elem, ResourceDef resource, long amount)
        {
            elem.FindPropertyRelative("resource").objectReferenceValue = resource;
            elem.FindPropertyRelative("amount").longValue = amount;
        }

        private static TrackDef CreateOrUpdateTrack(
            string fileName, string id, StationDef a, StationDef b, float length, bool scenic, bool overwriteExistingStats,
            int requiredRailLevel = 0)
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
                    so.FindProperty("requiredRailLevel").intValue = requiredRailLevel;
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

        private static void SetMaterialCurve(SerializedProperty curve, double materialGrowth, int fromLevel,
            params (ResourceDef res, long amount)[] materials)
        {
            SetMaterials(curve.FindPropertyRelative("materials"), materials);
            curve.FindPropertyRelative("materialGrowth").doubleValue = materialGrowth;
            curve.FindPropertyRelative("materialsFromLevel").intValue = fromLevel;
        }

        private static void SetMaterials(SerializedProperty list, params (ResourceDef res, long amount)[] materials)
        {
            if (list == null) return;
            list.arraySize = materials.Length;
            for (int i = 0; i < materials.Length; i++)
            {
                SerializedProperty e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("resource").objectReferenceValue = materials[i].res;
                e.FindPropertyRelative("amount").longValue = materials[i].amount;
            }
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
