using System.Collections.Generic;
using TrainIdle.Data;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Phase 7 factory defaults: the special effects of every example wagon (sleepers, dining cars, tourist cars,
    /// tankers, vaults, the Brake Van caboose and the crafting wagons) and the flatbeds' speed penalty.
    /// Wagons that already have effects keep them unless <c>overwrite</c> is true.
    /// Runs from TrainIdle ▸ Setup ▸ Ensure Starter Content (via the example trees) or its own menu item.
    /// </summary>
    public static class WagonContent
    {
        private const string DataRoot = "Assets/_Project/Data";

        [MenuItem("TrainIdle/Setup/Ensure Wagon Effects", priority = 28)]
        public static void EnsureFromMenu()
        {
            int n = EnsureBuildWagons() + ApplyEffects(overwrite: false);
            AssetDatabase.SaveAssets();
            Debug.Log($"[TrainIdle] Wagon effects ready ({n} wagons updated).");
        }

        [MenuItem("TrainIdle/Setup/Reset Wagon Effects (overwrite)", priority = 29)]
        public static void ResetFromMenu()
        {
            if (!EditorUtility.DisplayDialog("Reset Wagon Effects", "Overwrite the special effects of every example wagon with the factory values?", "Overwrite", "Cancel"))
                return;
            int n = ApplyEffects(overwrite: true);
            AssetDatabase.SaveAssets();
            Debug.Log($"[TrainIdle] Wagon effects reset ({n} wagons).");
        }

        /// <summary>Returns how many wagons were changed.</summary>
        public static int ApplyEffects(bool overwrite)
        {
            ResourceDef steel = AssetDatabase.LoadAssetAtPath<ResourceDef>(DataRoot + "/Resources/Resource_ScrapSteel.asset");
            ResourceDef gears = AssetDatabase.LoadAssetAtPath<ResourceDef>(DataRoot + "/Resources/Resource_BrassGears.asset");

            Dictionary<string, WagonEffect[]> effects = new Dictionary<string, WagonEffect[]>
            {
                // Sleepers: their seats pay more on long legs (Pine Valley: Millbrook ↔ Cedar Falls / Oakridge, the Summit line).
                ["night_sleeper"] = new[] { Long(0.40f, 0.02f) },
                ["steel_sleeper"] = new[] { Long(0.40f, 0.02f) },
                ["diesel_sleeper"] = new[] { Long(0.50f, 0.025f) },
                ["steel_long_sleeper"] = new[] { Long(0.40f, 0.02f) },
                ["electric_long_sleeper"] = new[] { Long(0.55f, 0.025f) },
                // Luxury: their seats pay more on lines of luxurious towns.
                ["luxury_parlor"] = new[] { Fx(WagonEffectType.LuxuryLineFare, 0.20f, 0.01f) },
                ["iron_parlor"] = new[] { Fx(WagonEffectType.LuxuryLineFare, 0.20f, 0.01f) },
                ["grand_parlor"] = new[] { Fx(WagonEffectType.LuxuryLineFare, 0.20f, 0.01f) },
                ["diesel_long_parlor"] = new[] { Fx(WagonEffectType.LuxuryLineFare, 0.20f, 0.01f) },
                // Max Capacity: cramped, so they pay when the train is full.
                ["iron_highcap"] = new[] { Fx(WagonEffectType.FullTrainFare, 1.10f, 0.02f) },
                ["steel_highcap"] = new[] { Fx(WagonEffectType.FullTrainFare, 1.10f, 0.02f) },
                ["diesel_highcap"] = new[] { Fx(WagonEffectType.FullTrainFare, 1.10f, 0.02f) },
                ["electric_highcap"] = new[] { Fx(WagonEffectType.FullTrainFare, 1.10f, 0.02f) },
                // Versatile: over capacity, and a second kind of goods.
                ["iron_combi"] = new[] { Fx(WagonEffectType.Overload, 0.30f, 0.01f) },
                ["diesel_combi"] = new[] { Fx(WagonEffectType.Overload, 0.30f, 0.01f) },
                // Fullback: more of one kind of goods.
                ["iron_fullback"] = new[] { Fx(WagonEffectType.SingleGoodsCapacity, 0.50f, 0.01f) },
                ["steel_fullback"] = new[] { Fx(WagonEffectType.SingleGoodsCapacity, 0.50f, 0.01f) },
                ["diesel_fullback"] = new[] { Fx(WagonEffectType.SingleGoodsCapacity, 0.50f, 0.01f) },
                ["electric_fullback"] = new[] { Fx(WagonEffectType.SingleGoodsCapacity, 0.50f, 0.01f) },
                // Dining: every fare of the train.
                ["dining_car"] = new[] { Fx(WagonEffectType.PassengerIncome, 0.45f, 0.015f) },
                ["royal_dining"] = new[] { Fx(WagonEffectType.PassengerIncome, 0.40f, 0.015f) },
                // Tourist: their seats pay more on scenic legs.
                ["picnic_coach"] = new[] { Fx(WagonEffectType.ScenicFare, 0.70f, 0.03f) },
                ["observation_car"] = new[] { Fx(WagonEffectType.ScenicFare, 1.20f, 0.05f) },
                ["panorama_dome"] = new[] { Fx(WagonEffectType.ScenicFare, 1.10f, 0.045f) },
                ["skyline_tourist"] = new[] { Fx(WagonEffectType.ScenicFare, 1.20f, 0.05f) },
                // Tankers: town growth.
                ["water_tanker"] = new[] { Fx(WagonEffectType.DevelopmentBoost, 1.00f, 0.05f) },
                ["oil_tanker"] = new[] { Fx(WagonEffectType.DevelopmentBoost, 1.30f, 0.06f) },
                ["chem_tanker"] = new[] { Fx(WagonEffectType.DevelopmentBoost, 1.60f, 0.07f) },
                // Vaults: more money at bigger towns.
                ["strongbox_car"] = new[] { Fx(WagonEffectType.TownValueCargo, 0.07f, 0.002f) },
                ["armored_vault"] = new[] { Fx(WagonEffectType.TownValueCargo, 0.065f, 0.002f) },
                ["bullion_vault"] = new[] { Fx(WagonEffectType.TownValueCargo, 0.06f, 0.0015f) },
                // Caboose.
                ["brake_van"] = new[] { Fx(WagonEffectType.ManagerXp, 0.50f, 0.05f) },
                // Crafting.
                ["tinker_wagon"] = new[] { Convert(steel, 3, gears, 1, 2500f, 0.05f) },
                ["workshop_car"] = new[] { Convert(steel, 2, gears, 2, 2500f, 0.06f) },
            };

            Dictionary<string, StatModifier[]> modifiers = new Dictionary<string, StatModifier[]>
            {
                ["iron_flatbed"] = new[] { Mod(StatType.Speed, 0.95f) },
                ["steel_flatbed"] = new[] { Mod(StatType.Speed, 0.95f) },
                ["mega_flatbed"] = new[] { Mod(StatType.Speed, 0.95f) },
                ["iron_combi"] = new[] { Mod(StatType.Speed, 0.95f) },
                ["diesel_combi"] = new[] { Mod(StatType.Speed, 0.95f) },
                ["brake_van"] = new[] { Mod(StatType.MaintenanceRate, 0.90f) },
            };

            int changed = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:WagonDef", new[] { DataRoot }))
            {
                WagonDef w = AssetDatabase.LoadAssetAtPath<WagonDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (w == null || string.IsNullOrEmpty(w.Id)) continue;
                bool dirty = false;

                if (effects.TryGetValue(w.Id, out WagonEffect[] fx) && (overwrite || !w.HasEffects))
                {
                    w.SetEffects(new List<WagonEffect>(fx));
                    dirty = true;
                }

                if (modifiers.TryGetValue(w.Id, out StatModifier[] mods))
                {
                    SerializedObject so = new SerializedObject(w);
                    SerializedProperty list = so.FindProperty("modifiers");
                    foreach (StatModifier m in mods)
                    {
                        if (!overwrite && HasStat(list, m.stat)) continue;
                        RemoveStat(list, m.stat);
                        int i = list.arraySize;
                        list.InsertArrayElementAtIndex(i);
                        SerializedProperty el = list.GetArrayElementAtIndex(i);
                        el.FindPropertyRelative("stat").enumValueIndex = (int)m.stat;
                        el.FindPropertyRelative("op").enumValueIndex = (int)m.op;
                        el.FindPropertyRelative("value").floatValue = m.value;
                        el.FindPropertyRelative("appliesToResource").objectReferenceValue = null;
                        dirty = true;
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                if (dirty)
                {
                    EditorUtility.SetDirty(w);
                    changed++;
                }
            }
            return changed;
        }

        private readonly struct NewWagon
        {
            public readonly string File, Id, Name, Desc, CloneOf, Sprite;
            public readonly WagonKind Kind;
            public readonly WagonLength Length;
            public readonly float Capacity, Comfort, Price;

            public NewWagon(string file, string id, string name, string cloneOf, WagonKind kind, float capacity, float comfort, float price,
                string sprite, string desc, WagonLength length = WagonLength.Standard)
            {
                File = file; Id = id; Name = name; CloneOf = cloneOf; Kind = kind; Capacity = capacity; Comfort = comfort; Price = price;
                Sprite = sprite; Desc = desc; Length = length;
            }
        }

        private const string CombiDesc = "Loads over its capacity and slows the train. Carries two kinds of goods where a town has them, and picks what the next town pays most for.";
        private const string FullbackDesc = "Carries half as much again while the train holds one kind of goods. Rough handling.";
        private const string HighCapDesc = "Cramped, but every seat earns more the fuller the train is. For busy commuter towns.";
        private const string LongSleeperDesc = "A long sleeper: many berths, and longer rides pay more. Only a Fullride can pull it.";

        private static readonly NewWagon[] BuildWagons =
        {
            new NewWagon("Wagon_IronCombi", "iron_combi", "Iron Combi", "iron_hopper", WagonKind.Versatile, 28f, 1f, 1.2f, "Versatile", CombiDesc),
            new NewWagon("Wagon_DieselCombi", "diesel_combi", "Diesel-Era Combi", "diesel_boxcar", WagonKind.Versatile, 95f, 1f, 1.2f, "Versatile", CombiDesc),
            new NewWagon("Wagon_IronFullback", "iron_fullback", "Iron Fullback", "iron_hopper", WagonKind.Fullback, 23f, 0.7f, 1.15f, "Fullback", FullbackDesc),
            new NewWagon("Wagon_SteelFullback", "steel_fullback", "Steel Fullback", "steel_boxcar", WagonKind.Fullback, 39f, 0.7f, 1.15f, "Fullback", FullbackDesc),
            new NewWagon("Wagon_DieselFullback", "diesel_fullback", "Diesel-Era Fullback", "diesel_boxcar", WagonKind.Fullback, 80f, 0.7f, 1.15f, "Fullback", FullbackDesc),
            new NewWagon("Wagon_ElectricFullback", "electric_fullback", "Electric-Era Fullback", "electric_boxcar", WagonKind.Fullback, 134f, 0.7f, 1.15f, "Fullback", FullbackDesc),
            new NewWagon("Wagon_IronHighCap", "iron_highcap", "Iron Double-Decker", "iron_coach", WagonKind.MaxCapacity, 24f, 0.57f, 1.15f, "MaxCapacity", HighCapDesc),
            new NewWagon("Wagon_SteelHighCap", "steel_highcap", "Steel Double-Decker", "steel_commuter", WagonKind.MaxCapacity, 42f, 0.53f, 1.15f, "MaxCapacity", HighCapDesc),
            new NewWagon("Wagon_DieselHighCap", "diesel_highcap", "Diesel-Era Double-Decker", "diesel_coach", WagonKind.MaxCapacity, 79f, 0.53f, 1.15f, "MaxCapacity", HighCapDesc),
            new NewWagon("Wagon_ElectricHighCap", "electric_highcap", "Electric Double-Decker", "electric_commuter", WagonKind.MaxCapacity, 317f, 0.53f, 1.15f, "MaxCapacity", HighCapDesc),
            new NewWagon("Wagon_SteelLongSleeper", "steel_long_sleeper", "Steel Grand Sleeper", "steel_sleeper", WagonKind.Sleeper, 32f, 2.1f, 1.6f, "LongSleeper", LongSleeperDesc, WagonLength.Long),
            new NewWagon("Wagon_DieselLongParlor", "diesel_long_parlor", "Grand Saloon", "grand_parlor", WagonKind.Luxury, 41f, 3.2f, 1.6f, "LongParlor",
                "A long parlor car for lines of luxurious towns. Only a Fullride can pull it.", WagonLength.Long),
            new NewWagon("Wagon_ElectricLongSleeper", "electric_long_sleeper", "Starlight Sleeper", "skyline_tourist", WagonKind.Sleeper, 98f, 2.7f, 1.6f, "LongSleeper", LongSleeperDesc, WagonLength.Long),
        };

        /// <summary>
        /// The build wagons of docs/BUILDS.md: creates the missing ones as copies of their tier's plain wagon (set, prices ×
        /// Price, upgrade curve, tint), marks tankers, vaults and careful vans Short and Dining Salons' seats fixed.
        /// Existing wagons keep their numbers. Returns how many wagons changed.
        /// </summary>
        public static int EnsureBuildWagons()
        {
            Dictionary<string, WagonDef> byId = new Dictionary<string, WagonDef>();
            foreach (string guid in AssetDatabase.FindAssets("t:WagonDef", new[] { DataRoot }))
            {
                WagonDef w = AssetDatabase.LoadAssetAtPath<WagonDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (w != null && !string.IsNullOrEmpty(w.Id)) byId[w.Id] = w;
            }

            int changed = 0;
            foreach (NewWagon n in BuildWagons)
            {
                if (byId.ContainsKey(n.Id)) continue;
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/_Project/Art/Sprites/Trains/Spr_Wagon_{n.Sprite}.png");
                string path = $"{DataRoot}/Wagons/{n.File}.asset";
                if (sprite == null || !byId.TryGetValue(n.CloneOf, out WagonDef source) || !AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source), path))
                {
                    Debug.LogWarning($"[TrainIdle] {n.Name} not created: sprite or '{n.CloneOf}' missing.");
                    continue;
                }
                WagonDef made = AssetDatabase.LoadAssetAtPath<WagonDef>(path);
                SerializedObject so = new SerializedObject(made);
                so.FindProperty("id").stringValue = n.Id;
                so.FindProperty("displayName").stringValue = n.Name;
                so.FindProperty("description").stringValue = n.Desc;
                so.FindProperty("icon").objectReferenceValue = sprite;
                so.FindProperty("sideViewSprite").objectReferenceValue = sprite;
                so.FindProperty("kind").enumValueIndex = (int)n.Kind;
                so.FindProperty("length").enumValueIndex = (int)n.Length;
                so.FindProperty("visualSize").vector2Value = new Vector2(sprite.rect.width, sprite.rect.height) * 2f;
                so.FindProperty("capacity").floatValue = n.Capacity;
                so.FindProperty("comfort").floatValue = n.Comfort;
                so.FindProperty("craftMoney").doubleValue = Round3(source.CraftMoney * n.Price);
                SerializedProperty levelMoney = so.FindProperty("upgradeCost.baseMoney");
                levelMoney.doubleValue = Round3(levelMoney.doubleValue * n.Price);
                SerializedProperty materials = so.FindProperty("craftMaterials");
                for (int i = 0; i < materials.arraySize; i++)
                {
                    SerializedProperty amount = materials.GetArrayElementAtIndex(i).FindPropertyRelative("amount");
                    amount.longValue = System.Math.Max(1L, (long)System.Math.Round(amount.longValue * (double)n.Price));
                }
                so.FindProperty("modifiers").ClearArray();
                so.FindProperty("effects").ClearArray();
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(made);
                changed++;
            }

            foreach (WagonDef w in byId.Values)
            {
                bool shortKind = w.Kind == WagonKind.LiquidTanker || w.Kind == WagonKind.Vault || w.Kind == WagonKind.CarefulVan;
                bool makeShort = shortKind && w.Length == WagonLength.Standard, fix = w.Kind == WagonKind.DiningSalon && !w.FixedCapacity;
                if (!makeShort && !fix) continue;
                SerializedObject so = new SerializedObject(w);
                if (makeShort) so.FindProperty("length").enumValueIndex = (int)WagonLength.Short;
                if (fix) so.FindProperty("fixedCapacity").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(w);
                changed++;
            }
            return changed;
        }

        /// <summary>Three significant digits, like the other prices.</summary>
        private static double Round3(double v)
        {
            if (v <= 0d) return 0d;
            double step = System.Math.Pow(10d, System.Math.Floor(System.Math.Log10(v)) - 2d);
            return System.Math.Round(v / step) * step;
        }

        private static WagonEffect Fx(WagonEffectType type, float value, float perLevel) =>
            new WagonEffect { type = type, value = value, valuePerLevel = perLevel };

        private static WagonEffect Long(float value, float perLevel) =>
            new WagonEffect { type = WagonEffectType.LongRideFare, value = value, valuePerLevel = perLevel, threshold = 7000f };

        private static WagonEffect Convert(ResourceDef input, long inAmount, ResourceDef output, long outAmount, float distance, float speedPerLevel) =>
            new WagonEffect
            {
                type = WagonEffectType.ConvertMaterial, value = 0f, valuePerLevel = speedPerLevel,
                input = input, inputAmount = inAmount, output = output, outputAmount = outAmount, distance = distance,
            };

        private static StatModifier Mod(StatType stat, float mul) => new StatModifier { stat = stat, op = ModifierOp.Multiply, value = mul };

        private static bool HasStat(SerializedProperty list, StatType stat)
        {
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).FindPropertyRelative("stat").enumValueIndex == (int)stat) return true;
            return false;
        }

        private static void RemoveStat(SerializedProperty list, StatType stat)
        {
            for (int i = list.arraySize - 1; i >= 0; i--)
                if (list.GetArrayElementAtIndex(i).FindPropertyRelative("stat").enumValueIndex == (int)stat) list.DeleteArrayElementAtIndex(i);
        }
    }
}
