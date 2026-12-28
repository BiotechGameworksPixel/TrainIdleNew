using System;
using System.Collections.Generic;
using TrainIdle.Data;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Tier scaling of prices / materials / research time (<see cref="EconomyScalingDef"/>) and the one-time pacing pass
    /// from the 2026-12 playtest (Manager XP table, Pine Valley welfare targets, contract sizes).
    /// Menu: TrainIdle ▸ Balance ▸ Apply Tier Scaling. Also run by Ensure Starter Content (after the example trees).
    /// </summary>
    public static class EconomyContent
    {
        public const string AssetPath = "Assets/_Project/Data/EconomyScaling.asset";
        private const string DataRoot = "Assets/_Project/Data";

        // Factory targets (2026-12 playtest). Index = tier.
        public static readonly float[] FactoryMoney = { 3f, 20f, 60f, 150f, 250f };
        public static readonly float[] FactoryMaterials = { 1f, 1.25f, 1.5f, 1.75f, 2f };
        public static readonly float[] FactoryResearchTime = { 1f, 1.5f, 3f, 5f, 4f };

        [MenuItem("TrainIdle/Balance/Apply Tier Scaling", priority = 50)]
        public static void ApplyFromMenu()
        {
            EconomyScalingDef def = EnsureAsset();
            int n = Apply(def);
            AssetDatabase.SaveAssets();
            Selection.activeObject = def;
            Debug.Log($"[TrainIdle] Tier scaling applied ({n} assets changed). Edit Data/EconomyScaling.asset and apply again to retune.");
        }

        /// <summary>Called by the example-tree setup. <paramref name="modelsWereReset"/>: the models / trees were just rewritten
        /// with unscaled factory values, so scale them from 1×.</summary>
        public static void EnsureAndApply(bool modelsWereReset)
        {
            EconomyScalingDef def = EnsureAsset();
            if (modelsWereReset)
            {
                def.appliedMoney = new[] { 1f, 1f, 1f, 1f, 1f };
                def.appliedMaterials = new[] { 1f, 1f, 1f, 1f, 1f };
                def.appliedResearchTime = new[] { 1f, 1f, 1f, 1f, 1f };
            }
            Apply(def);
            ApplyPacing(def);
        }

        /// <summary>
        /// One-time pacing migration (revision 1, 2026-12 playtest): Manager XP table, Pine Valley welfare targets and
        /// contract sizes / rewards. Values the designer already changed from the old factory values are kept.
        /// </summary>
        /// <summary>Pine Valley welfare cargo targets (Welfare 1-5).</summary>
        public static readonly double[] FactoryWelfareCargo = { 300d, 2500d, 30000d, 350000d, 3000000d };

        /// <param name="force">Write the tables even if the designer changed them (balance iteration).</param>
        public static void ApplyPacing(EconomyScalingDef def, bool force = false)
        {
            if (def == null || (def.pacingRevision >= 1 && !force)) return;

            ManagerLevelsDef table = AssetDatabase.LoadAssetAtPath<ManagerLevelsDef>(ManagerContent.AssetPath);
            if (table != null && table.levels != null && table.levels.Count == ManagerContent.FactoryXp.Length &&
                (force || table.levels[table.levels.Count - 1].totalXp == 9000))
            {
                for (int i = 0; i < table.levels.Count; i++)
                {
                    table.levels[i].totalXp = ManagerContent.FactoryXp[i];
                    double m = table.levels[i].moneyReward;
                    if (Math.Abs(m - 500d) < 1d) table.levels[i].moneyReward = 3000d;
                    else if (Math.Abs(m - 5000d) < 1d) table.levels[i].moneyReward = 150000d;
                    else if (Math.Abs(m - 25000d) < 1d) table.levels[i].moneyReward = 3000000d;
                }
                EditorUtility.SetDirty(table);
            }

            foreach (string guid in AssetDatabase.FindAssets("t:RegionDef", new[] { DataRoot }))
            {
                RegionDef region = AssetDatabase.LoadAssetAtPath<RegionDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (region == null || region.Id != "pine_valley") continue;
                double[] old = { 200d, 800d, 2500d, 7000d, 18000d };
                double[] neu = FactoryWelfareCargo;
                SerializedObject so = new SerializedObject(region);
                SerializedProperty list = so.FindProperty("welfareLevels");
                for (int i = 0; i < list.arraySize && i < old.Length; i++)
                {
                    SerializedProperty c = list.GetArrayElementAtIndex(i).FindPropertyRelative("cargoRequired");
                    if (force || Math.Abs(c.doubleValue - old[i]) < 0.5d) c.doubleValue = neu[i];
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(region);
            }

            // Contract sizes and rewards that match the new prices.
            var contracts = new Dictionary<string, (double money, long[] amounts)>
            {
                ["trackside_salvage"] = (900d, null),
                ["valley_supply_run"] = (1200d, null),
                ["oakridge_timber_boom"] = (6000d, null),
                ["survey_quarry_line"] = (6000d, null),
                ["cedar_falls_orders"] = (15000d, null),
                ["summit_grand_opening"] = (40000d, null),
                ["second_line"] = (1500d, null),
                ["tune_up"] = (8000d, null),
                ["quarry_ore_run"] = (20000d, new[] { 250L }),
                ["three_lines"] = (12000d, null),
                ["valley_commuters"] = (90000d, new[] { 3000L }),
                ["steel_age_freight"] = (250000d, new[] { 2500L }),
                ["valley_prosperity"] = (400000d, null),
                ["dispatchers_ledger"] = (300000d, null),
                ["diesel_pioneers"] = (1500000d, new[] { 1500L }),
                ["grand_tour"] = (3000000d, new[] { 25000L }),
                ["valley_boom"] = (12000000d, null),
                ["rail_empire"] = (40000000d, new[] { 6L, 400L }),
                ["golden_spike"] = (150000000d, null),
            };
            foreach (string guid in AssetDatabase.FindAssets("t:QuestDef", new[] { DataRoot }))
            {
                QuestDef q = AssetDatabase.LoadAssetAtPath<QuestDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (q == null || !contracts.TryGetValue(q.Id, out var c)) continue;
                SerializedObject so = new SerializedObject(q);
                so.FindProperty("rewardMoney").doubleValue = c.money;
                if (c.amounts != null)
                {
                    SerializedProperty objs = so.FindProperty("objectives");
                    for (int i = 0; i < objs.arraySize && i < c.amounts.Length; i++)
                        objs.GetArrayElementAtIndex(i).FindPropertyRelative("amount").longValue = c.amounts[i];
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(q);
            }

            // Upkeep: priced from the train's own income instead of its invested money (which outgrows income by tier).
            GameBalance balance = AssetDatabase.LoadAssetAtPath<GameBalance>(DataRoot + "/GameBalance.asset");
            if (balance != null && (force || Mathf.Approximately(balance.repairCostPerInvestedMoney, 0.12f)))
            {
                balance.repairCostPerInvestedMoney = 0f;
                balance.repairMinutesOfIncome = 6f;
                EditorUtility.SetDirty(balance);
            }

            def.pacingRevision = 1;
            EditorUtility.SetDirty(def);
        }

        public static EconomyScalingDef EnsureAsset()
        {
            EconomyScalingDef def = AssetDatabase.LoadAssetAtPath<EconomyScalingDef>(AssetPath);
            if (def != null) return def;
            def = ScriptableObject.CreateInstance<EconomyScalingDef>();
            def.money = (float[])FactoryMoney.Clone();
            def.materials = (float[])FactoryMaterials.Clone();
            def.researchTime = (float[])FactoryResearchTime.Clone();
            AssetDatabase.CreateAsset(def, AssetPath);
            return def;
        }

        /// <summary>Rescales everything from the applied factors to the target factors. Returns the number of changed assets.</summary>
        public static int Apply(EconomyScalingDef def)
        {
            if (def == null) return 0;
            int tiers = Math.Max(def.money.Length, Math.Max(def.materials.Length, def.researchTime.Length));
            float[] mMul = new float[tiers], matMul = new float[tiers], tMul = new float[tiers];
            bool any = false;
            for (int t = 0; t < tiers; t++)
            {
                mMul[t] = EconomyScalingDef.At(def.money, t) / EconomyScalingDef.At(def.appliedMoney, t);
                matMul[t] = EconomyScalingDef.At(def.materials, t) / EconomyScalingDef.At(def.appliedMaterials, t);
                tMul[t] = EconomyScalingDef.At(def.researchTime, t) / EconomyScalingDef.At(def.appliedResearchTime, t);
                any |= !Mathf.Approximately(mMul[t], 1f) || !Mathf.Approximately(matMul[t], 1f) || !Mathf.Approximately(tMul[t], 1f);
            }
            int changed = 0;
            if (any)
            {
                changed += ScaleModels<LocomotiveDef>(l => l.Set != null ? l.Set.Tier : 0, mMul, matMul);
                changed += ScaleModels<WagonDef>(w => w.Set != null ? w.Set.Tier : 0, mMul, matMul);
                changed += ScaleTrees(mMul, matMul, tMul);
            }
            def.appliedMoney = Copy(def.money, tiers);
            def.appliedMaterials = Copy(def.materials, tiers);
            def.appliedResearchTime = Copy(def.researchTime, tiers);
            EditorUtility.SetDirty(def);
            return changed;
        }

        private static float[] Copy(float[] src, int n)
        {
            float[] a = new float[n];
            for (int i = 0; i < n; i++) a[i] = EconomyScalingDef.At(src, i);
            return a;
        }

        private static int ScaleModels<T>(Func<T, int> tierOf, float[] mMul, float[] matMul) where T : GameDefinition
        {
            int n = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { DataRoot }))
            {
                T asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset == null) continue;
                int t = Mathf.Clamp(tierOf(asset), 0, mMul.Length - 1);
                if (Mathf.Approximately(mMul[t], 1f) && Mathf.Approximately(matMul[t], 1f)) continue;
                SerializedObject so = new SerializedObject(asset);
                SerializedProperty craft = so.FindProperty("craftMoney");
                craft.doubleValue = Nice(craft.doubleValue * mMul[t]);
                SerializedProperty curve = so.FindProperty("upgradeCost");
                SerializedProperty baseMoney = curve.FindPropertyRelative("baseMoney");
                baseMoney.doubleValue = Nice(baseMoney.doubleValue * mMul[t]);
                ScaleAmounts(so.FindProperty("craftMaterials"), matMul[t]);
                ScaleAmounts(curve.FindPropertyRelative("materials"), matMul[t]);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
                n++;
            }
            return n;
        }

        private static void ScaleAmounts(SerializedProperty list, float mul)
        {
            if (list == null || !list.isArray || Mathf.Approximately(mul, 1f)) return;
            for (int i = 0; i < list.arraySize; i++)
            {
                SerializedProperty a = list.GetArrayElementAtIndex(i).FindPropertyRelative("amount");
                if (a != null && a.longValue > 0) a.longValue = Math.Max(1L, (long)Math.Round(a.longValue * mul));
            }
        }

        private static void ScaleList(List<ResourceAmount> list, float mul)
        {
            if (list == null || Mathf.Approximately(mul, 1f)) return;
            for (int i = 0; i < list.Count; i++)
            {
                ResourceAmount r = list[i];
                if (r.amount > 0) r.amount = Math.Max(1L, (long)Math.Round(r.amount * mul));
                list[i] = r;
            }
        }

        private static int ScaleTrees(float[] mMul, float[] matMul, float[] tMul)
        {
            int n = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:TechTreeDef", new[] { DataRoot }))
            {
                TechTreeDef tree = AssetDatabase.LoadAssetAtPath<TechTreeDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (tree == null || tree.IsLegacyFormat) continue;
                foreach (TechSlot s in tree.Slots)
                {
                    if (s == null || s.researchedAtStart) continue;
                    int t = Mathf.Clamp(s.tier, 0, mMul.Length - 1);
                    s.moneyCost = Nice(s.moneyCost * mMul[t]);
                    ScaleList(s.materials, matMul[t]);
                    s.researchSeconds = Mathf.Round(s.researchSeconds * tMul[t]);
                    foreach (TechUpgrade u in s.upgrades)
                    {
                        if (u == null) continue;
                        u.moneyCost = Nice(u.moneyCost * mMul[t]);
                        ScaleList(u.materials, matMul[t]);
                        u.researchSeconds = Mathf.Max(30f, Mathf.Round(u.researchSeconds * tMul[t]));
                    }
                }
                // Starter-tier upgrades live in slots that are researched at start: scale them too.
                foreach (TechSlot s in tree.Slots)
                {
                    if (s == null || !s.researchedAtStart) continue;
                    int t = Mathf.Clamp(s.tier, 0, mMul.Length - 1);
                    foreach (TechUpgrade u in s.upgrades)
                    {
                        if (u == null) continue;
                        u.moneyCost = Nice(u.moneyCost * mMul[t]);
                        ScaleList(u.materials, matMul[t]);
                        u.researchSeconds = Mathf.Max(30f, Mathf.Round(u.researchSeconds * tMul[t]));
                    }
                }
                EditorUtility.SetDirty(tree);
                n++;
            }
            return n;
        }

        /// <summary>Rounds to 2 significant digits (3 above 1,000) so prices read well ("$4,500", "$1.2M").</summary>
        public static double Nice(double v)
        {
            if (v <= 0d) return 0d;
            double mag = Math.Pow(10d, Math.Floor(Math.Log10(v)) - (v >= 1000d ? 2d : 1d));
            return Math.Round(v / mag) * mag;
        }
    }
}
