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
            int n = ApplyEffects(overwrite: false);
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
                ["night_sleeper"] = new[] { Long(0.30f, 0.02f) },
                ["steel_sleeper"] = new[] { Long(0.40f, 0.02f) },
                ["diesel_sleeper"] = new[] { Long(0.50f, 0.025f) },
                // Dining: every fare of the train.
                ["dining_car"] = new[] { Fx(WagonEffectType.PassengerIncome, 0.12f, 0.01f) },
                ["royal_dining"] = new[] { Fx(WagonEffectType.PassengerIncome, 0.20f, 0.015f) },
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
                ["strongbox_car"] = new[] { Fx(WagonEffectType.TownValueCargo, 0.045f, 0.0025f) },
                ["armored_vault"] = new[] { Fx(WagonEffectType.TownValueCargo, 0.03f, 0.0015f) },
                ["bullion_vault"] = new[] { Fx(WagonEffectType.TownValueCargo, 0.025f, 0.0015f) },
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
