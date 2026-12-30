using System.Collections.Generic;
using TrainIdle.Data;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Progression pass from the 2026-12 playtest (factory defaults, idempotent):
    /// <list type="bullet">
    /// <item>Research upgrades for every Tier 1+ locomotive and wagon box that had none (tuning ranks, a two-way
    /// layout choice, and a capstone), so every model keeps something to research.</item>
    /// <item>Resin Lumber is a delivery good, not a salvage material: research and crafting costs that asked for it
    /// now ask for Brass Gears (it could never be gathered passively, which blocked Sleepers / Dining / Eco Shunter).</item>
    /// <item>Pine Valley Welfare 4 and 5 (late goals for town growth), Tier 4 locomotives need Welfare 4,
    /// Electrification needs Railroad Lv.4.</item>
    /// <item>A contract chain from the first hour to the end of the Electric era.</item>
    /// </list>
    /// Runs from TechTreeExamples.Ensure (so Ensure Starter Content covers it) or TrainIdle ▸ Setup ▸ Ensure Progression Content.
    /// </summary>
    public static class ProgressionContent
    {
        private const string DataRoot = "Assets/_Project/Data";
        private static ResourceDef steel, gears, lumber;

        [MenuItem("TrainIdle/Setup/Ensure Progression Content", priority = 30)]
        public static void EnsureFromMenu()
        {
            Ensure();
            ProjectTools.RebuildDatabase();
            AssetDatabase.SaveAssets();
            Debug.Log("[TrainIdle] Progression content ready (model upgrades, contracts, welfare levels, material fixes).");
        }

        public static void Ensure()
        {
            steel = AssetDatabase.LoadAssetAtPath<ResourceDef>(DataRoot + "/Resources/Resource_ScrapSteel.asset");
            gears = AssetDatabase.LoadAssetAtPath<ResourceDef>(DataRoot + "/Resources/Resource_BrassGears.asset");
            lumber = AssetDatabase.LoadAssetAtPath<ResourceDef>(DataRoot + "/Resources/Resource_ResinLumber.asset");
            if (steel == null || gears == null) return;

            ReplaceLumberCosts();
            EnsureModelUpgrades();
            EnsureWelfareLevels();
            EnsureContracts();
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ Lumber → gears

        private static void ReplaceLumberCosts()
        {
            if (lumber == null) return;
            foreach (string guid in AssetDatabase.FindAssets("t:TechTreeDef", new[] { DataRoot }))
            {
                TechTreeDef tree = AssetDatabase.LoadAssetAtPath<TechTreeDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (tree == null) continue;
                bool dirty = false;
                foreach (TechSlot s in tree.Slots)
                {
                    if (s == null) continue;
                    dirty |= Swap(s.materials);
                    foreach (TechUpgrade u in s.upgrades)
                        if (u != null) dirty |= Swap(u.materials);
                }
                if (dirty) EditorUtility.SetDirty(tree);
            }
            List<string> guids = new List<string>(AssetDatabase.FindAssets("t:LocomotiveDef", new[] { DataRoot }));
            guids.AddRange(AssetDatabase.FindAssets("t:WagonDef", new[] { DataRoot }));
            foreach (string guid in guids)
            {
                Object def = AssetDatabase.LoadAssetAtPath<Object>(AssetDatabase.GUIDToAssetPath(guid));
                if (!(def is LocomotiveDef) && !(def is WagonDef)) continue;
                SerializedObject so = new SerializedObject(def);
                bool dirty = SwapProperty(so.FindProperty("craftMaterials"));
                SerializedProperty curve = so.FindProperty("upgradeCost");
                if (curve != null) dirty |= SwapProperty(curve.FindPropertyRelative("materials"));
                if (dirty)
                {
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(def);
                }
            }
        }

        private static bool Swap(List<ResourceAmount> list)
        {
            if (list == null) return false;
            bool changed = false;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].resource != lumber) continue;
                long amount = list[i].amount;
                int existing = list.FindIndex(r => r.resource == gears);
                if (existing >= 0 && existing != i)
                {
                    ResourceAmount g = list[existing];
                    g.amount += amount;
                    list[existing] = g;
                    list.RemoveAt(i);
                    i--;
                }
                else list[i] = new ResourceAmount { resource = gears, amount = amount };
                changed = true;
            }
            return changed;
        }

        private static bool SwapProperty(SerializedProperty list)
        {
            if (list == null || !list.isArray) return false;
            bool changed = false;
            for (int i = 0; i < list.arraySize; i++)
            {
                SerializedProperty res = list.GetArrayElementAtIndex(i).FindPropertyRelative("resource");
                if (res != null && res.objectReferenceValue == lumber)
                {
                    res.objectReferenceValue = gears;
                    changed = true;
                }
            }
            return changed;
        }

        // ------------------------------------------------------------------ Model upgrades

        private static void EnsureModelUpgrades()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:TechTreeDef", new[] { DataRoot }))
            {
                TechTreeDef tree = AssetDatabase.LoadAssetAtPath<TechTreeDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (tree == null || tree.IsLegacyFormat) continue;
                bool dirty = false;
                foreach (TechSlot s in tree.Slots)
                {
                    if (s == null || s.kind != TechSlotKind.Model || s.item == null || s.tier < 1) continue;
                    if (s.upgrades != null && s.upgrades.Count > 0) continue;
                    List<TechUpgrade> ups = s.item is LocomotiveDef l ? LocoUpgrades(s, l) : (s.item is WagonDef w ? WagonUpgrades(s, w) : null);
                    if (ups == null || ups.Count == 0) continue;
                    s.upgrades.AddRange(ups);
                    dirty = true;
                }
                if (dirty) EditorUtility.SetDirty(tree);
            }
        }

        private static List<TechUpgrade> LocoUpgrades(TechSlot s, LocomotiveDef l)
        {
            string name = l.DisplayName;
            string line = $"{name} Layout";
            int cap = l.LevelCapOverride > 0 ? l.LevelCapOverride : (l.Set != null ? l.Set.UpgradeLimit : 6);
            StatModifier tune;
            string tuneName, tuneDesc;
            switch (l.Role)
            {
                case LocomotiveRole.Express: tune = E(StatType.Speed, 1.06f); tuneName = "Streamlined Valves"; tuneDesc = "+6% speed per rank."; break;
                case LocomotiveRole.HeavyHauler: tune = E(StatType.CargoWeightCapacity, 1.08f); tuneName = "Reinforced Frame"; tuneDesc = "+8% cargo per rank."; break;
                case LocomotiveRole.RapidTransit: tune = E(StatType.Acceleration, 1.15f); tuneName = "Quick-Start Gearing"; tuneDesc = "+15% acceleration per rank."; break;
                case LocomotiveRole.SelfSustaining: tune = E(StatType.MaintenanceRate, 0.90f); tuneName = "Low-Friction Bearings"; tuneDesc = "-10% wear per rank."; break;
                case LocomotiveRole.LongRunner: tune = E(StatType.Speed, 1.05f); tuneName = "Long-Haul Boiler"; tuneDesc = "+5% speed per rank."; break;
                default: tune = E(StatType.Speed, 1.05f); tuneName = "Tuned Cylinders"; tuneDesc = "+5% speed per rank."; break;
            }
            bool cargoLoco = l.CargoSlots > l.PassengerSlots;
            StatType slotStat = !l.UsesCategorySlots ? StatType.WagonSlots : (cargoLoco ? StatType.CargoSlots : StatType.PassengerSlots);
            string slotLabel = !l.UsesCategorySlots ? "wagon" : (cargoLoco ? "cargo" : "passenger");

            TechUpgrade a = Up(s, "tune", tuneName, $"{tuneDesc} ({name})", 0.35d, 1.6d, 3, 0.25f, tier: s.tier, effects: tune);
            TechUpgrade b = Up(s, "coupling", "Extra Coupling", $"+1 {slotLabel} slot. Excludes Revenue Tuning.", 0.9d, 1d, 1, 0.5f, s.tier,
                P(a.id), line, E(slotStat, 1f, ModifierOp.Add));
            TechUpgrade c = Up(s, "revenue", "Revenue Tuning", "+8% income for trains with this locomotive. Excludes Extra Coupling.", 0.9d, 1d, 1, 0.5f, s.tier,
                P(a.id), line, E(StatType.MoneyMultiplier, 1.08f));
            TechUpgrade d = Up(s, "frame", "Overhauled Frame", $"Condition floor +5%, -10% wear. Needs a {name} at Lv.{Mathf.Max(2, cap / 2)}.", 1.4d, 1d, 1, 0.6f, s.tier,
                P(TechTreeDef.LinePrefix + line), null, E(StatType.ConditionFloor, 0.05f, ModifierOp.Add), E(StatType.MaintenanceRate, 0.90f));
            d.requiredModelLevel = Mathf.Max(2, cap / 2);
            return new List<TechUpgrade> { a, b, c, d };
        }

        private static List<TechUpgrade> WagonUpgrades(TechSlot s, WagonDef w)
        {
            string name = w.DisplayName;
            string line = $"{name} Fit-out";
            switch (w.Category)
            {
                case WagonCategory.Passenger:
                {
                    TechUpgrade a = Up(s, "seats", "Seat Layout", $"+8% seats per rank ({name}).", 0.3d, 1.6d, 3, 0.25f, s.tier, effects: E(StatType.PassengerCapacity, 1.08f));
                    TechUpgrade b = Up(s, "comfort", "Comfort Fit-out", "+12% comfort. Excludes Ticket Deals.", 0.8d, 1d, 1, 0.5f, s.tier, P(a.id), line, E(StatType.Comfort, 1.12f));
                    TechUpgrade c = Up(s, "tickets", "Ticket Deals", "+4% income for trains with this wagon. Excludes Comfort Fit-out.", 0.8d, 1d, 1, 0.5f, s.tier, P(a.id), line, E(StatType.MoneyMultiplier, 1.04f));
                    return new List<TechUpgrade> { a, b, c };
                }
                case WagonCategory.Cargo:
                {
                    TechUpgrade a = Up(s, "racks", "Load Racks", $"+10% cargo per rank ({name}).", 0.3d, 1.6d, 3, 0.25f, s.tier, effects: E(StatType.CargoWeightCapacity, 1.10f));
                    TechUpgrade b = Up(s, "express", "Express Handling", "+30% passive income. Excludes Town Contracts.", 0.8d, 1d, 1, 0.5f, s.tier, P(a.id), line, E(StatType.PassiveIncome, 1.30f));
                    TechUpgrade c = Up(s, "towns", "Town Contracts", "Deliveries grow towns 10% faster. Excludes Express Handling.", 0.8d, 1d, 1, 0.5f, s.tier, P(a.id), line, E(StatType.WelfareRate, 1.10f));
                    return new List<TechUpgrade> { a, b, c };
                }
                default:
                    return null;
            }
        }

        private static TechUpgrade Up(TechSlot s, string suffix, string name, string desc, double moneyShare, double growth, int ranks,
            float timeShare, int tier, List<string> prereqs = null, string line = null, params StatModifier[] effects)
        {
            long mat = 1L + tier;
            return new TechUpgrade
            {
                id = $"{s.id}_{suffix}", displayName = name, description = desc,
                moneyCost = System.Math.Round(System.Math.Max(50d, s.moneyCost * moneyShare)), moneyGrowth = growth, maxRank = ranks,
                researchSeconds = Mathf.Max(60f, Mathf.Round(s.researchSeconds * timeShare)), researchGrowth = 1.3f,
                materials = new List<ResourceAmount>
                {
                    new ResourceAmount { resource = tier % 2 == 0 ? steel : gears, amount = mat },
                },
                prerequisites = prereqs ?? new List<string>(), line = line, effects = new List<StatModifier>(effects),
            };
        }

        private static StatModifier E(StatType stat, float value, ModifierOp op = ModifierOp.Multiply) =>
            new StatModifier { stat = stat, op = op, value = value };

        private static List<string> P(params string[] ids) => new List<string>(ids);

        // ------------------------------------------------------------------ Welfare levels & late gates

        private static void EnsureWelfareLevels()
        {
            RegionDef region = AssetDatabase.LoadAssetAtPath<RegionDef>(DataRoot + "/Regions/Region_PineValley.asset");
            if (region == null)
                foreach (string guid in AssetDatabase.FindAssets("t:RegionDef", new[] { DataRoot }))
                {
                    region = AssetDatabase.LoadAssetAtPath<RegionDef>(AssetDatabase.GUIDToAssetPath(guid));
                    if (region != null && region.Id == "pine_valley") break;
                }
            if (region != null && region.WelfareLevels.Count == 3)
            {
                SerializedObject so = new SerializedObject(region);
                SerializedProperty list = so.FindProperty("welfareLevels");
                AddLevel(list, 7000d, 4);
                AddLevel(list, 18000d, 5);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(region);
            }

            // Tier 4 locomotives are built from Welfare 4.
            foreach (string guid in AssetDatabase.FindAssets("t:LocomotiveDef", new[] { DataRoot }))
            {
                LocomotiveDef l = AssetDatabase.LoadAssetAtPath<LocomotiveDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (l == null || l.Set == null || l.Set.Tier < 4 || l.CraftMinWelfare >= 4) continue;
                SerializedObject so = new SerializedObject(l);
                so.FindProperty("craftMinWelfare").intValue = 4;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(l);
            }

            // Electrification: Railroad Lv.4 (Welfare 4) instead of 3.
            TechTreeDef locos = AssetDatabase.LoadAssetAtPath<TechTreeDef>(TechTreeExamples.LocomotiveTreePath);
            if (locos != null)
                foreach (TechSlot s in locos.Slots)
                    if (s != null && s.id == "electrification")
                        foreach (TechRequirement r in s.requirements)
                            if (r.type == TechRequirementType.RailLevel && r.intValue == 3)
                            {
                                r.intValue = 4;
                                EditorUtility.SetDirty(locos);
                            }
        }

        private static void AddLevel(SerializedProperty list, double cargo, int rail)
        {
            int i = list.arraySize;
            list.InsertArrayElementAtIndex(i);
            SerializedProperty el = list.GetArrayElementAtIndex(i);
            el.FindPropertyRelative("cargoRequired").doubleValue = cargo;
            el.FindPropertyRelative("railLevel").intValue = rail;
        }

        // ------------------------------------------------------------------ Contracts

        private struct C
        {
            public string File, Id, Name, Desc;
            public string[] Pre;
            public (ObjectiveType type, ResourceDef res, long amount)[] Obj;
            public double Money;
            public int Xp;
            public long Steel, Gears;
        }

        private static void EnsureContracts()
        {
            C[] list =
            {
                new C { File = "Quest_SecondLine", Id = "second_line", Name = "A Second Line", Pre = new[] { "valley_supply_run" },
                    Desc = "Build a second locomotive in the Shop. Each locomotive runs its own line.",
                    Obj = new[] { (ObjectiveType.CraftLocomotive, (ResourceDef)null, 1L) }, Money = 400d, Xp = 20, Steel = 3 },
                new C { File = "Quest_TuneUp", Id = "tune_up", Name = "Tune-Up Season", Pre = new[] { "oakridge_timber_boom" },
                    Desc = "Make 15 upgrades across your trains.",
                    Obj = new[] { (ObjectiveType.UpgradeAnyTrain, (ResourceDef)null, 15L) }, Money = 1500d, Xp = 30, Gears = 4 },
                new C { File = "Quest_QuarryOreRun", Id = "quarry_ore_run", Name = "Quarry Ore Run", Pre = new[] { "survey_quarry_line" },
                    Desc = "Ironvale Quarry is open and its yard is full. Deliver freight of any kind.",
                    Obj = new[] { (ObjectiveType.DeliverResource, (ResourceDef)null, 150L) }, Money = 4000d, Xp = 40, Steel = 10 },
                new C { File = "Quest_ThreeLines", Id = "three_lines", Name = "Three Lines Running", Pre = new[] { "second_line" },
                    Desc = "Run three train lines at once.",
                    Obj = new[] { (ObjectiveType.CraftLocomotive, (ResourceDef)null, 2L) }, Money = 2500d, Xp = 40, Gears = 6 },
                new C { File = "Quest_ValleyCommuters", Id = "valley_commuters", Name = "Valley Commuters", Pre = new[] { "summit_grand_opening" },
                    Desc = "People want to get around. Carry passengers anywhere in Pine Valley.",
                    Obj = new[] { (ObjectiveType.TransportPassengers, (ResourceDef)null, 1500L) }, Money = 12000d, Xp = 80, Gears = 12 },
                new C { File = "Quest_SteelAgeFreight", Id = "steel_age_freight", Name = "Steel Age Freight", Pre = new[] { "quarry_ore_run" },
                    Desc = "Deliver freight to build up the valley's industry.",
                    Obj = new[] { (ObjectiveType.DeliverResource, (ResourceDef)null, 600L) }, Money = 20000d, Xp = 90, Steel = 20 },
                new C { File = "Quest_ValleyProsperity", Id = "valley_prosperity", Name = "Valley Prosperity", Pre = new[] { "cedar_falls_orders" },
                    Desc = "Raise Pine Valley to Welfare 3. The diesel engineers are watching.",
                    Obj = new[] { (ObjectiveType.ReachWelfareLevel, (ResourceDef)null, 3L) }, Money = 15000d, Xp = 100, Steel = 15, Gears = 15 },
                new C { File = "Quest_DispatchersLedger", Id = "dispatchers_ledger", Name = "Dispatcher's Ledger", Pre = new[] { "three_lines" },
                    Desc = "Reach Manager Lv.6 (Dispatcher).",
                    Obj = new[] { (ObjectiveType.ReachManagerLevel, (ResourceDef)null, 6L) }, Money = 25000d, Xp = 0, Gears = 20 },
                new C { File = "Quest_DieselPioneers", Id = "diesel_pioneers", Name = "Diesel Pioneers", Pre = new[] { "valley_prosperity", "steel_age_freight" },
                    Desc = "The new diesel depot needs beams. Deliver Resin Lumber.",
                    Obj = new[] { (ObjectiveType.DeliverResource, lumber, 400L) }, Money = 60000d, Xp = 150, Steel = 30, Gears = 30 },
                new C { File = "Quest_GrandTour", Id = "grand_tour", Name = "The Grand Tour", Pre = new[] { "valley_commuters" },
                    Desc = "Carry passengers all over the valley. Tourists love the Summit line.",
                    Obj = new[] { (ObjectiveType.TransportPassengers, (ResourceDef)null, 6000L) }, Money = 120000d, Xp = 200, Gears = 40 },
                new C { File = "Quest_ValleyBoom", Id = "valley_boom", Name = "Valley Boom", Pre = new[] { "diesel_pioneers" },
                    Desc = "Raise Pine Valley to Welfare 4. Electric lines need a thriving valley.",
                    Obj = new[] { (ObjectiveType.ReachWelfareLevel, (ResourceDef)null, 4L) }, Money = 200000d, Xp = 250, Steel = 50, Gears = 50 },
                new C { File = "Quest_RailEmpire", Id = "rail_empire", Name = "Rail Empire", Pre = new[] { "grand_tour", "valley_boom" },
                    Desc = "Run seven lines at once and keep improving them.",
                    Obj = new[] { (ObjectiveType.CraftLocomotive, (ResourceDef)null, 6L), (ObjectiveType.UpgradeAnyTrain, (ResourceDef)null, 300L) },
                    Money = 500000d, Xp = 400, Steel = 80, Gears = 80 },
                new C { File = "Quest_GoldenSpike", Id = "golden_spike", Name = "The Golden Spike", Pre = new[] { "rail_empire" },
                    Desc = "Raise Pine Valley to Welfare 5 and become a Rail Baron (Manager Lv.14).",
                    Obj = new[] { (ObjectiveType.ReachWelfareLevel, (ResourceDef)null, 5L), (ObjectiveType.ReachManagerLevel, (ResourceDef)null, 14L) },
                    Money = 1500000d, Xp = 600, Steel = 150, Gears = 150 },
            };

            Dictionary<string, QuestDef> byId = new Dictionary<string, QuestDef>();
            foreach (string guid in AssetDatabase.FindAssets("t:QuestDef", new[] { DataRoot }))
            {
                QuestDef q = AssetDatabase.LoadAssetAtPath<QuestDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (q != null && !string.IsNullOrEmpty(q.Id)) byId[q.Id] = q;
            }
            Sprite icon = byId.TryGetValue("valley_supply_run", out QuestDef sample) ? sample.Icon : null;

            foreach (C c in list)
            {
                if (byId.ContainsKey(c.Id)) continue; // never overwrite a contract the designer may have edited
                string path = $"{DataRoot}/Quests/{c.File}.asset";
                QuestDef q = ScriptableObject.CreateInstance<QuestDef>();
                AssetDatabase.CreateAsset(q, path);
                SerializedObject so = new SerializedObject(q);
                so.FindProperty("id").stringValue = c.Id;
                so.FindProperty("displayName").stringValue = c.Name;
                so.FindProperty("description").stringValue = c.Desc;
                if (icon != null) so.FindProperty("icon").objectReferenceValue = icon;
                SerializedProperty pre = so.FindProperty("prerequisites");
                foreach (string p in c.Pre)
                    if (byId.TryGetValue(p, out QuestDef pq))
                    {
                        pre.InsertArrayElementAtIndex(pre.arraySize);
                        pre.GetArrayElementAtIndex(pre.arraySize - 1).objectReferenceValue = pq;
                    }
                SerializedProperty objs = so.FindProperty("objectives");
                foreach (var o in c.Obj)
                {
                    objs.InsertArrayElementAtIndex(objs.arraySize);
                    SerializedProperty el = objs.GetArrayElementAtIndex(objs.arraySize - 1);
                    el.FindPropertyRelative("type").enumValueIndex = (int)o.type;
                    el.FindPropertyRelative("resource").objectReferenceValue = o.res;
                    el.FindPropertyRelative("amount").longValue = o.amount;
                }
                so.FindProperty("rewardMoney").doubleValue = c.Money;
                so.FindProperty("rewardXp").intValue = c.Xp;
                SerializedProperty rew = so.FindProperty("rewardResources");
                AddReward(rew, steel, c.Steel);
                AddReward(rew, gears, c.Gears);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(q);
                byId[c.Id] = q;
            }
        }

        private static void AddReward(SerializedProperty list, ResourceDef res, long amount)
        {
            if (res == null || amount <= 0) return;
            list.InsertArrayElementAtIndex(list.arraySize);
            SerializedProperty el = list.GetArrayElementAtIndex(list.arraySize - 1);
            el.FindPropertyRelative("resource").objectReferenceValue = res;
            el.FindPropertyRelative("amount").longValue = amount;
        }
    }
}
