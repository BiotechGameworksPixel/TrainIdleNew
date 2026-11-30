using System.Collections.Generic;
using TrainIdle.Data;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Factory defaults for Phase 5 (Locomotive Progression): slots per category on the starter locomotives,
    /// the Tier 1 "Iron Works" set (locomotive + 2 wagons) and the Tier 0 / Tier 1 tech trees.
    /// Existing assets are left alone unless <c>overwrite</c> is true, so your edits in the Inspector stay.
    /// Menu: TrainIdle ▸ Setup ▸ Ensure Phase 5 Content (Tech Trees & Tier 1).
    /// </summary>
    public static class Phase5Content
    {
        private const string DataRoot = "Assets/_Project/Data";

        [MenuItem("TrainIdle/Setup/Ensure Phase 5 Content (Tech Trees & Tier 1)", priority = 25)]
        public static void EnsureFromMenu()
        {
            Ensure(overwrite: false);
            ProjectTools.RebuildDatabase();
            AssetDatabase.SaveAssets();
            Debug.Log("[TrainIdle] Phase 5 content ensured: category slots, Tier 1 Iron Works set, Tier 0/1 tech trees.");
        }

        public static void Ensure(bool overwrite)
        {
            TrainSetDef tier0 = AssetDatabase.LoadAssetAtPath<TrainSetDef>(DataRoot + "/Sets/Set_StarterSteam.asset");
            ResourceDef steel = AssetDatabase.LoadAssetAtPath<ResourceDef>(DataRoot + "/Resources/Resource_ScrapSteel.asset");
            ResourceDef gears = AssetDatabase.LoadAssetAtPath<ResourceDef>(DataRoot + "/Resources/Resource_BrassGears.asset");
            if (tier0 == null || steel == null || gears == null)
            {
                Debug.LogError("[TrainIdle] Run TrainIdle ▸ Setup ▸ Ensure Starter Content first (starter set / materials missing).");
                return;
            }

            // 1. Slots per category on the Tier 0 locomotives (only if still on the legacy shared count).
            SetCategorySlots(DataRoot + "/Locomotives/Loco_RedTankEngine.asset", 3, 1, overwrite);
            SetCategorySlots(DataRoot + "/Locomotives/Loco_EnduranceSwitcher.asset", 2, 1, overwrite);

            // 2. Tier 1 set: locked until the Tier 0 capstone is researched.
            TrainSetDef tier1 = Create<TrainSetDef>(DataRoot + "/Sets/Set_IronWorks.asset", "iron_works_set", "Iron Works Set",
                "Tier 1: sturdier iron rolling stock. Unlocked by the Tier 0 capstone; its locomotive unlocks its wagons.",
                overwrite, so =>
                {
                    so.FindProperty("tier").intValue = 1;
                    so.FindProperty("upgradeLimit").intValue = 8;
                    so.FindProperty("unlockedAtStart").boolValue = false;
                });

            LocomotiveDef ironMare = Create<LocomotiveDef>(DataRoot + "/Locomotives/Loco_IronMare.asset", "iron_mare", "Iron Mare",
                "Tier 1 workhorse: faster, more slots, sturdier boiler.", overwrite, so =>
                {
                    so.FindProperty("set").objectReferenceValue = tier1;
                    so.FindProperty("role").enumValueIndex = (int)LocomotiveRole.Standard;
                    so.FindProperty("baseSpeed").floatValue = 17f;
                    so.FindProperty("acceleration").floatValue = 10f;
                    so.FindProperty("wagonSlots").intValue = 5;
                    so.FindProperty("passengerSlots").intValue = 3;
                    so.FindProperty("cargoSlots").intValue = 2;
                    so.FindProperty("conditionFloor").floatValue = 0.45f;
                    so.FindProperty("supportedBiomes").intValue = (int)Biome.Temperate;
                    so.FindProperty("craftMoney").doubleValue = 1500d;
                    so.FindProperty("craftMinWelfare").intValue = 1;
                    SetMaterials(so.FindProperty("craftMaterials"), (steel, 10L), (gears, 6L));
                    SetCurve(so.FindProperty("upgradeCost"), 300d, 1.28d, 1.3d, 3, (steel, 3L));
                }, sideSprite: "Assets/_Project/Art/Sprites/Trains/Spr_Loco_RedTankEngine.png", tint: new Color(0.72f, 0.78f, 0.92f, 1f));

            Create<WagonDef>(DataRoot + "/Wagons/Wagon_IronCoach.asset", "iron_coach", "Iron Coach",
                "Tier 1 coach: many more seats.", overwrite, so =>
                {
                    so.FindProperty("set").objectReferenceValue = tier1;
                    so.FindProperty("category").enumValueIndex = (int)WagonCategory.Passenger;
                    so.FindProperty("kind").enumValueIndex = (int)WagonKind.Coach;
                    so.FindProperty("capacity").floatValue = 20f;
                    so.FindProperty("comfort").floatValue = 1.1f;
                    so.FindProperty("craftMoney").doubleValue = 260d;
                    SetMaterials(so.FindProperty("craftMaterials"), (gears, 3L));
                    SetCurve(so.FindProperty("upgradeCost"), 120d, 1.25d, 1.3d, 3, (gears, 1L));
                }, sideSprite: "Assets/_Project/Art/Sprites/Trains/Spr_Wagon_PassengerCoach.png", tint: new Color(0.72f, 0.78f, 0.92f, 1f));

            Create<WagonDef>(DataRoot + "/Wagons/Wagon_IronHopper.asset", "iron_hopper", "Iron Hopper",
                "Tier 1 cargo wagon: heavy loads and a little passive income.", overwrite, so =>
                {
                    so.FindProperty("set").objectReferenceValue = tier1;
                    so.FindProperty("category").enumValueIndex = (int)WagonCategory.Cargo;
                    so.FindProperty("kind").enumValueIndex = (int)WagonKind.Standard;
                    so.FindProperty("capacity").floatValue = 26f;
                    so.FindProperty("passiveIncome").doubleValue = 0.4d;
                    so.FindProperty("craftMoney").doubleValue = 280d;
                    SetMaterials(so.FindProperty("craftMaterials"), (steel, 3L));
                    SetCurve(so.FindProperty("upgradeCost"), 130d, 1.25d, 1.3d, 3, (steel, 2L));
                }, sideSprite: "Assets/_Project/Art/Sprites/Trains/Spr_Wagon_TimberBoxcar.png", tint: new Color(0.72f, 0.78f, 0.92f, 1f));

            // 3. Tech trees.
            CreateTree(DataRoot + "/TechTrees/Tech_Tier0_RustySteam.asset", "tech_tier0", "Rusty Steam Tech",
                "Tier 0 tech tree. The capstone unlocks the Iron Works set.", tier0, Tier0Nodes(steel, gears, tier1), overwrite);
            CreateTree(DataRoot + "/TechTrees/Tech_Tier1_IronWorks.asset", "tech_tier1", "Iron Works Tech",
                "Tier 1 tech tree. Add a capstone with 'Unlocks Set' once Tier 2 exists.", tier1, Tier1Nodes(steel, gears), overwrite);

            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ Trees

        private static List<TechNode> Tier0Nodes(ResourceDef steel, ResourceDef gears, TrainSetDef unlocks)
        {
            const string locoLine = "Loco Specialisation";
            const string passLine = "Passenger Service";
            const string cargoLine = "Freight Contracts";
            return new List<TechNode>
            {
                // Locomotive
                N("t0_firebox", "Hotter Firebox", "A hotter fire for a little more speed.", TechBranch.Locomotive, 0, 0,
                    150d, 1.6d, 3, M((steel, 1L)), null, null, E(StatType.Speed, ModifierOp.Multiply, 1.04f)),
                N("t0_express_valves", "Express Valves", "Faster, but wears harder and sits lower when worn.", TechBranch.Locomotive, 0, 1,
                    400d, 1d, 1, M((steel, 2L), (gears, 1L)), P("t0_firebox"), locoLine,
                    E(StatType.Speed, ModifierOp.Multiply, 1.08f), E(StatType.MaintenanceRate, ModifierOp.Multiply, 1.10f),
                    E(StatType.ConditionFloor, ModifierOp.Add, -0.05f)),
                N("t0_sturdy_boiler", "Sturdy Boiler", "Less wear and a higher condition floor.", TechBranch.Locomotive, 1, 1,
                    400d, 1d, 1, M((steel, 2L), (gears, 1L)), P("t0_firebox"), locoLine,
                    E(StatType.MaintenanceRate, ModifierOp.Multiply, 0.80f), E(StatType.ConditionFloor, ModifierOp.Add, 0.05f)),
                N("t0_heavy_coupling", "Heavy Coupling", "One more cargo slot, slightly slower.", TechBranch.Locomotive, 2, 1,
                    400d, 1d, 1, M((steel, 3L)), P("t0_firebox"), locoLine,
                    E(StatType.CargoSlots, ModifierOp.Add, 1f), E(StatType.Speed, ModifierOp.Multiply, 0.95f)),
                Capstone(N("t0_capstone", "Tier 1 Blueprint", "Plans for the Iron Works set. Needs the locomotive at its set cap.",
                    TechBranch.Locomotive, 1, 2, 2000d, 1d, 1, M((steel, 6L), (gears, 4L)),
                    P(TechTreeDef.LinePrefix + locoLine), null), unlocks, 6),

                // Passenger
                N("t0_seats", "Fold-down Seats", "More seats in every Tier 0 passenger wagon.", TechBranch.Passenger, 0, 0,
                    120d, 1.6d, 3, M((gears, 1L)), null, null, E(StatType.PassengerCapacity, ModifierOp.Multiply, 1.08f)),
                N("t0_benches", "Commuter Benches", "Lots more seats, a bit less comfort.", TechBranch.Passenger, 0, 1,
                    350d, 1d, 1, M((gears, 2L)), P("t0_seats"), passLine,
                    E(StatType.PassengerCapacity, ModifierOp.Multiply, 1.12f), E(StatType.Comfort, ModifierOp.Multiply, 0.92f)),
                N("t0_velvet", "Velvet Upholstery", "More comfort for luxury-loving towns.", TechBranch.Passenger, 1, 1,
                    350d, 1d, 1, M((gears, 2L)), P("t0_seats"), passLine,
                    E(StatType.Comfort, ModifierOp.Multiply, 1.15f)),
                N("t0_ticket_office", "Ticket Office", "+5% income for trains with Tier 0 passenger wagons.", TechBranch.Passenger, 0, 2,
                    600d, 1d, 1, M((gears, 3L)), P(TechTreeDef.LinePrefix + passLine), null,
                    E(StatType.MoneyMultiplier, ModifierOp.Multiply, 1.05f)),

                // Cargo
                N("t0_racks", "Reinforced Racks", "More cargo in every Tier 0 cargo wagon.", TechBranch.Cargo, 0, 0,
                    120d, 1.6d, 3, M((steel, 1L)), null, null, E(StatType.CargoWeightCapacity, ModifierOp.Multiply, 1.10f)),
                N("t0_bulk", "Bulk Loading", "Even more cargo room.", TechBranch.Cargo, 0, 1,
                    350d, 1d, 1, M((steel, 2L)), P("t0_racks"), cargoLine,
                    E(StatType.CargoWeightCapacity, ModifierOp.Multiply, 1.15f)),
                N("t0_express_freight", "Express Freight", "Cargo wagons earn more passive income.", TechBranch.Cargo, 1, 1,
                    350d, 1d, 1, M((steel, 2L)), P("t0_racks"), cargoLine,
                    E(StatType.PassiveIncome, ModifierOp.Multiply, 1.30f)),
                N("t0_supply_deals", "Town Supply Deals", "Deliveries raise welfare faster.", TechBranch.Cargo, 0, 2,
                    600d, 1d, 1, M((steel, 3L)), P(TechTreeDef.LinePrefix + cargoLine), null,
                    E(StatType.WelfareRate, ModifierOp.Multiply, 1.10f)),
            };
        }

        private static List<TechNode> Tier1Nodes(ResourceDef steel, ResourceDef gears)
        {
            const string locoLine = "Iron Specialisation";
            const string passLine = "Iron Passenger Line";
            const string cargoLine = "Iron Freight Line";
            return new List<TechNode>
            {
                N("t1_superheater", "Superheater", "More speed per rank.", TechBranch.Locomotive, 0, 0,
                    900d, 1.6d, 3, M((steel, 2L)), null, null, E(StatType.Speed, ModifierOp.Multiply, 1.05f)),
                N("t1_express", "Express Drivers", "Express role: much faster, one fewer cargo slot.", TechBranch.Locomotive, 0, 1,
                    2500d, 1d, 1, M((steel, 4L), (gears, 2L)), P("t1_superheater"), locoLine,
                    E(StatType.Speed, ModifierOp.Multiply, 1.12f), E(StatType.CargoSlots, ModifierOp.Add, -1f)),
                N("t1_heavy", "Heavy Hauler Frame", "Heavy Hauler role: two more cargo slots, slower.", TechBranch.Locomotive, 1, 1,
                    2500d, 1d, 1, M((steel, 6L)), P("t1_superheater"), locoLine,
                    E(StatType.CargoSlots, ModifierOp.Add, 2f), E(StatType.Speed, ModifierOp.Multiply, 0.92f)),
                N("t1_rapid", "Rapid Transit Brakes", "Rapid Transit role: much quicker acceleration and braking.", TechBranch.Locomotive, 2, 1,
                    2500d, 1d, 1, M((steel, 3L), (gears, 3L)), P("t1_superheater"), locoLine,
                    E(StatType.Acceleration, ModifierOp.Multiply, 1.5f)),

                N("t1_aisles", "Wide Aisles", "More seats in every Tier 1 passenger wagon.", TechBranch.Passenger, 0, 0,
                    700d, 1.6d, 3, M((gears, 2L)), null, null, E(StatType.PassengerCapacity, ModifierOp.Multiply, 1.08f)),
                N("t1_sleepers", "Sleeper Berths", "Much more comfort.", TechBranch.Passenger, 0, 1,
                    2000d, 1d, 1, M((gears, 4L)), P("t1_aisles"), passLine, E(StatType.Comfort, ModifierOp.Multiply, 1.25f)),
                N("t1_dining", "Dining Salon Service", "+8% income for trains with Tier 1 passenger wagons.", TechBranch.Passenger, 1, 1,
                    2000d, 1d, 1, M((gears, 4L)), P("t1_aisles"), passLine, E(StatType.MoneyMultiplier, ModifierOp.Multiply, 1.08f)),

                N("t1_hoppers", "Steel Hoppers", "More cargo in every Tier 1 cargo wagon.", TechBranch.Cargo, 0, 0,
                    700d, 1.6d, 3, M((steel, 2L)), null, null, E(StatType.CargoWeightCapacity, ModifierOp.Multiply, 1.10f)),
                N("t1_ore", "Ore Contracts", "Deliveries raise welfare much faster.", TechBranch.Cargo, 0, 1,
                    2000d, 1d, 1, M((steel, 4L)), P("t1_hoppers"), cargoLine, E(StatType.WelfareRate, ModifierOp.Multiply, 1.20f)),
                N("t1_bulk", "Bulk Freight", "Much more cargo room.", TechBranch.Cargo, 1, 1,
                    2000d, 1d, 1, M((steel, 4L)), P("t1_hoppers"), cargoLine, E(StatType.CargoWeightCapacity, ModifierOp.Multiply, 1.20f)),
            };
        }

        // ------------------------------------------------------------------ Helpers

        private static TechNode N(string id, string name, string desc, TechBranch branch, int x, int y,
            double money, double growth, int maxRank, List<ResourceAmount> mats, List<string> prereqs, string line,
            params StatModifier[] effects)
        {
            return new TechNode
            {
                id = id, displayName = name, description = desc, branch = branch, gridPosition = new Vector2Int(x, y),
                moneyCost = money, moneyGrowth = growth, maxRank = maxRank, materials = mats ?? new List<ResourceAmount>(),
                prerequisites = prereqs ?? new List<string>(), line = line, effects = new List<StatModifier>(effects)
            };
        }

        private static TechNode Capstone(TechNode n, TrainSetDef unlocks, int requiredLocoLevel)
        {
            n.unlocksSet = unlocks;
            n.requiredLocomotiveLevel = requiredLocoLevel;
            return n;
        }

        private static StatModifier E(StatType stat, ModifierOp op, float value) =>
            new StatModifier { stat = stat, op = op, value = value };

        private static List<ResourceAmount> M(params (ResourceDef res, long amount)[] mats)
        {
            List<ResourceAmount> list = new List<ResourceAmount>();
            foreach ((ResourceDef res, long amount) in mats) list.Add(new ResourceAmount { resource = res, amount = amount });
            return list;
        }

        private static List<string> P(params string[] ids) => new List<string>(ids);

        private static void SetCategorySlots(string path, int passenger, int cargo, bool overwrite)
        {
            LocomotiveDef loco = AssetDatabase.LoadAssetAtPath<LocomotiveDef>(path);
            if (loco == null || (loco.UsesCategorySlots && !overwrite)) return;
            SerializedObject so = new SerializedObject(loco);
            so.FindProperty("passengerSlots").intValue = passenger;
            so.FindProperty("cargoSlots").intValue = cargo;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(loco);
        }

        private static T Create<T>(string path, string id, string name, string desc, bool overwrite,
            System.Action<SerializedObject> stats, string sideSprite = null, Color? tint = null) where T : GameDefinition
        {
            EnsureFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            bool isNew = asset == null;
            if (isNew)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            if (!isNew && !overwrite) return asset;

            SerializedObject so = new SerializedObject(asset);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("displayName").stringValue = name;
            so.FindProperty("description").stringValue = desc;
            stats?.Invoke(so);

            // Placeholder look: reuse a Tier 0 sprite with a cool iron tint until real art exists.
            Sprite sprite = !string.IsNullOrEmpty(sideSprite) ? AssetDatabase.LoadAssetAtPath<Sprite>(sideSprite) : null;
            SetIfPresent(so, "sideViewSprite", sprite);
            SetIfPresent(so, "icon", sprite);
            SerializedProperty tintProp = so.FindProperty("visualTint");
            if (tintProp != null && tint.HasValue) tintProp.colorValue = tint.Value;
            SerializedProperty size = so.FindProperty("visualSize");
            if (size != null && size.vector2Value.sqrMagnitude < 1f)
                size.vector2Value = typeof(T) == typeof(LocomotiveDef) ? new Vector2(132f, 76f) : new Vector2(120f, 64f);

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void CreateTree(string path, string id, string name, string desc, TrainSetDef set,
            List<TechNode> nodes, bool overwrite)
        {
            bool existed = AssetDatabase.LoadAssetAtPath<TechTreeDef>(path) != null;
            TechTreeDef tree = Create<TechTreeDef>(path, id, name, desc, overwrite, null);
            if (existed && !overwrite) return;
            tree.SetContent(set, nodes);
            EditorUtility.SetDirty(tree);
        }

        private static void SetIfPresent(SerializedObject so, string prop, Object value)
        {
            SerializedProperty p = so.FindProperty(prop);
            if (p != null && value != null && p.objectReferenceValue == null) p.objectReferenceValue = value;
        }

        private static void SetMaterials(SerializedProperty list, params (ResourceDef res, long amount)[] materials)
        {
            list.ClearArray();
            for (int i = 0; i < materials.Length; i++)
            {
                list.InsertArrayElementAtIndex(i);
                SerializedProperty el = list.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("resource").objectReferenceValue = materials[i].res;
                el.FindPropertyRelative("amount").longValue = materials[i].amount;
            }
        }

        private static void SetCurve(SerializedProperty curve, double baseMoney, double growth, double materialGrowth,
            int fromLevel, params (ResourceDef res, long amount)[] materials)
        {
            curve.FindPropertyRelative("baseMoney").doubleValue = baseMoney;
            curve.FindPropertyRelative("growth").doubleValue = growth;
            curve.FindPropertyRelative("materialGrowth").doubleValue = materialGrowth;
            curve.FindPropertyRelative("materialsFromLevel").intValue = fromLevel;
            SetMaterials(curve.FindPropertyRelative("materials"), materials);
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string parent = System.IO.Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
            string leaf = System.IO.Path.GetFileName(folderPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
