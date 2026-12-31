using System.Collections.Generic;
using TrainIdle.Data;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Town characteristics content (idempotent, keeps your own edits):
    /// - gives the Pine Valley towns their traits (only towns without traits);
    /// - sets cargo Care on the cargo wagons (only wagons still at the old neutral 1.0);
    /// - adds the Careful Van line (T0–T4, cloned from that tier's boxcar so prices, art and upgrades match) to the
    ///   Cargo research tree, and lets express locomotives pull them.
    /// TrainIdle ▸ Setup ▸ Ensure Town Characteristics. Also runs from Create or Migrate Example Trees.
    /// </summary>
    public static class TownContent
    {
        private const string DataRoot = "Assets/_Project/Data";
        private const string CargoTreePath = DataRoot + "/TechTrees/Tech_CargoWagons.asset";
        public const string CarefulLane = "careful";

        [MenuItem("TrainIdle/Setup/Ensure Town Characteristics", priority = 40)]
        public static void EnsureFromMenu()
        {
            string report = Ensure();
            Debug.Log("[TrainIdle] Town characteristics: " + report);
            EditorUtility.DisplayDialog("Town characteristics", report, "OK");
        }

        /// <summary>Returns a short report of what changed.</summary>
        public static string Ensure()
        {
            List<string> done = new List<string>();
            int towns = AssignTownTraits();
            if (towns > 0) done.Add($"{towns} towns got traits");
            int sliders = SlidersFromTraits();
            if (sliders > 0) done.Add($"{sliders} towns got their sliders from their traits");
            int retuned = RetuneCargoCare();
            if (retuned > 0) done.Add($"{retuned} cargo wagons got Care values");
            int vans = EnsureCarefulVans();
            if (vans > 0) done.Add($"{vans} Careful Vans added to the Cargo tree");
            int locos = AllowCarefulVans();
            if (locos > 0) done.Add($"{locos} locomotives can pull them");
            if (vans > 0) ProjectTools.RebuildDatabase();
            AssetDatabase.SaveAssets();
            return done.Count == 0 ? "already up to date" : string.Join(", ", done);
        }

        // ------------------------------------------------------------------ Towns

        /// <summary>Pine Valley: one character per town (only towns that have none yet).</summary>
        public static readonly (string station, TownTrait[] traits)[] PineValleyTraits =
        {
            ("oakridge", new[] { TownTrait.TradeHub }),            // main timber & passenger depot
            ("ironvale_quarry", new[] { TownTrait.MiningCamp }),   // granite quarry
            ("lakeside", new[] { TownTrait.CommuterTown }),        // junction town by the lake
            ("millbrook", new[] { TownTrait.FarmingVillage }),     // windmills on the plains
            ("cedar_falls", new[] { TownTrait.IndustrialTown }),   // sawmill town, mill workers ride
            ("watchtower", new[] { TownTrait.Resort, TownTrait.ArtisanTown }), // sightseers and a glassworks on the ridge
            ("summit_lodge", new[] { TownTrait.Resort }),          // mountain resort for wealthy tourists
        };

        private static int AssignTownTraits()
        {
            int n = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:StationDef"))
            {
                StationDef st = AssetDatabase.LoadAssetAtPath<StationDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (st == null || st.HasTownTraits) continue;
                foreach ((string id, TownTrait[] traits) in PineValleyTraits)
                {
                    if (st.Id != id) continue;
                    Undo.RecordObject(st, "Town traits");
                    st.SetTownTraits(traits);
                    st.ApplyTraitPresets();
                    // The traits replace the old hand-set passenger mix.
                    SerializedObject so = new SerializedObject(st);
                    so.FindProperty("passengerVolumeMultiplier").floatValue = 1f;
                    so.FindProperty("passengerLuxuryMultiplier").floatValue = 1f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(st);
                    n++;
                }
            }
            return n;
        }

        /// <summary>Towns with traits whose sliders are still all at the middle get the traits' preset (keeps your own slider edits).</summary>
        private static int SlidersFromTraits()
        {
            int n = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:StationDef"))
            {
                StationDef st = AssetDatabase.LoadAssetAtPath<StationDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (st == null || !st.HasTownTraits) continue;
                bool untouched = Mathf.Approximately(st.PassengerLean, 0f) && Mathf.Approximately(st.CargoLean, 0f) &&
                                 Mathf.Approximately(st.PassengerDemand, 1f) && Mathf.Approximately(st.CargoDemand, 1f);
                if (!untouched) continue;
                st.ApplyTraitPresets();
                EditorUtility.SetDirty(st);
                n++;
            }
            return n;
        }

        // ------------------------------------------------------------------ Cargo Care

        /// <summary>Care per existing cargo wagon: bulk = rough, boxcars = normal, tankers sealed, vaults gentle.</summary>
        public static readonly (string id, float care)[] CargoCare =
        {
            ("iron_hopper", 0.75f),
            ("iron_flatbed", 0.6f), ("steel_flatbed", 0.6f), ("mega_flatbed", 0.6f),
            ("water_tanker", 1.2f), ("oil_tanker", 1.2f), ("chem_tanker", 1.2f),
            ("strongbox_car", 2.0f), ("armored_vault", 2.4f), ("bullion_vault", 2.8f),
        };

        private static int RetuneCargoCare()
        {
            int n = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:WagonDef"))
            {
                WagonDef w = AssetDatabase.LoadAssetAtPath<WagonDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (w == null || w.Category != WagonCategory.Cargo || !Mathf.Approximately(w.Comfort, 1f)) continue;
                foreach ((string id, float care) in CargoCare)
                {
                    if (w.Id != id) continue;
                    SerializedObject so = new SerializedObject(w);
                    so.FindProperty("comfort").floatValue = care;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(w);
                    n++;
                }
            }
            return n;
        }

        // ------------------------------------------------------------------ Careful Vans

        private struct VanSpec
        {
            public string File, Id, Name, Desc, CloneOf, Prereq;
            public int Tier;
            public float Capacity, Care;
        }

        private static readonly VanSpec[] Vans =
        {
            // Starts at Tier 1 (a Tier 0 van pulled early money away from the second line in the pacing test).
            new VanSpec { File = "Wagon_PaddedVan", Id = "padded_van", Name = "Padded Van", Tier = 1, Capacity = 17f, Care = 2.0f,
                CloneOf = "iron_hopper", Prereq = "timber_boxcar",
                Desc = "Felt-padded walls for glass and fine goods. Best at towns that want careful cargo." },
            new VanSpec { File = "Wagon_InsulatedVan", Id = "insulated_van", Name = "Insulated Van", Tier = 2, Capacity = 24f, Care = 2.4f,
                CloneOf = "steel_boxcar", Prereq = "padded_van",
                Desc = "Steady temperature, soft springs: fresh food and fragile freight." },
            new VanSpec { File = "Wagon_ClimateVan", Id = "climate_van", Name = "Climate Van", Tier = 3, Capacity = 33f, Care = 2.8f,
                CloneOf = "diesel_boxcar", Prereq = "insulated_van",
                Desc = "Diesel-era climate control for the most delicate goods." },
            new VanSpec { File = "Wagon_AirRideVan", Id = "air_ride_van", Name = "Air-Ride Van", Tier = 4, Capacity = 46f, Care = 3.2f,
                CloneOf = "electric_boxcar", Prereq = "climate_van",
                Desc = "Air suspension: nothing rattles. The top careful-cargo wagon." },
        };

        private static int EnsureCarefulVans()
        {
            TechTreeDef tree = AssetDatabase.LoadAssetAtPath<TechTreeDef>(CargoTreePath);
            if (tree == null || tree.IsLegacyFormat) return 0;
            EnsureLane(tree);
            int added = 0;
            foreach (VanSpec spec in Vans)
            {
                WagonDef van = FindWagon(spec.Id) ?? CloneVan(spec);
                if (van == null) continue;
                bool hasSlot = false;
                foreach (TechSlot s in tree.Slots) if (s != null && s.id == spec.Id) hasSlot = true;
                if (hasSlot) continue;
                TechSlot slot = MakeSlot(tree, spec, van);
                if (slot == null) continue;
                tree.AddSlot(slot);
                EditorUtility.SetDirty(tree);
                added++;
            }
            return added;
        }

        private static void EnsureLane(TechTreeDef tree)
        {
            foreach (TechLane l in tree.Lanes) if (l != null && l.id == CarefulLane) return;
            // Boxcar, Flatbed (bulk), Careful, then the rest one column to the right.
            List<TechLane> lanes = new List<TechLane>();
            foreach (TechLane l in tree.Lanes)
            {
                if (l == null) continue;
                if (l.column >= 2) l.column++;
                lanes.Add(l);
            }
            lanes.Add(new TechLane
            {
                id = CarefulLane, title = "Careful", column = 2, width = 1,
                tint = new Color(0.82f, 0.72f, 0.95f, 1f),
                description = "Little room, high Care: delicate goods for Artisan towns, Upscale cities and Resorts.",
            });
            lanes.Sort((a, b) => a.column.CompareTo(b.column));
            tree.SetContent(tree.Tab, lanes, new List<TechTierRow>(tree.Tiers), new List<TechEra>(tree.Eras),
                new List<TechSlot>(tree.Slots), tree.TabOrder);
            EditorUtility.SetDirty(tree);
        }

        private static WagonDef FindWagon(string id)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:WagonDef"))
            {
                WagonDef w = AssetDatabase.LoadAssetAtPath<WagonDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (w != null && w.Id == id) return w;
            }
            return null;
        }

        /// <summary>Copy of that tier's boxcar (art, set, prices, upgrade curve), turned into a careful van.</summary>
        private static WagonDef CloneVan(VanSpec spec)
        {
            WagonDef source = FindWagon(spec.CloneOf);
            if (source == null) { Debug.LogWarning($"[TrainIdle] Town content: '{spec.CloneOf}' not found, {spec.Name} skipped."); return null; }
            string srcPath = AssetDatabase.GetAssetPath(source);
            string dstPath = $"{DataRoot}/Wagons/{spec.File}.asset";
            if (!AssetDatabase.CopyAsset(srcPath, dstPath)) return null;
            WagonDef van = AssetDatabase.LoadAssetAtPath<WagonDef>(dstPath);
            SerializedObject so = new SerializedObject(van);
            so.FindProperty("id").stringValue = spec.Id;
            so.FindProperty("displayName").stringValue = spec.Name;
            so.FindProperty("description").stringValue = spec.Desc;
            so.FindProperty("category").enumValueIndex = (int)WagonCategory.Cargo;
            so.FindProperty("kind").enumValueIndex = (int)WagonKind.CarefulVan;
            so.FindProperty("capacity").floatValue = spec.Capacity;
            so.FindProperty("comfort").floatValue = spec.Care;
            so.FindProperty("passiveIncome").doubleValue = source.PassiveIncome * 0.5d;
            so.FindProperty("craftMoney").doubleValue = System.Math.Round(source.CraftMoney * 1.1d);
            so.FindProperty("visualTint").colorValue = new Color(0.88f, 0.82f, 0.96f, 1f);
            so.FindProperty("modifiers").ClearArray();
            so.FindProperty("effects").ClearArray();
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(van);
            return van;
        }

        /// <summary>Research box: the source boxcar's box ×1.1 (free source boxes: like the Brake Van), upgrades copied with new ids.</summary>
        private static TechSlot MakeSlot(TechTreeDef tree, VanSpec spec, WagonDef van)
        {
            TechSlot source = null, brake = null;
            foreach (TechSlot s in tree.Slots)
            {
                if (s == null) continue;
                if (s.id == spec.CloneOf) source = s;
                if (s.id == "brake_van") brake = s;
            }
            if (source == null) return null;
            TechSlot slot = new TechSlot();
            EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(source), slot);
            slot.id = spec.Id;
            slot.item = van;
            slot.displayName = "";
            slot.description = spec.Desc;
            slot.laneId = CarefulLane;
            slot.tier = spec.Tier;
            slot.subColumn = 0;
            slot.researchedAtStart = false;
            slot.reveal = TechReveal.Visible;
            slot.prerequisites = new List<string> { spec.Prereq };
            slot.anyOfPrerequisites = new List<string>();
            slot.exclusiveGroup = "";
            slot.obsoletes = new List<string>();
            slot.grantsResearchSlots = 0;
            slot.grantsTrainLines = 0;
            slot.unlocksAutoRepair = false;
            if (spec.Tier == 0 || source.moneyCost <= 0d)
            {
                TechSlot basis = brake ?? source;
                slot.moneyCost = basis.moneyCost > 0d ? basis.moneyCost : 600d;
                slot.researchSeconds = basis.researchSeconds > 0f ? basis.researchSeconds : 300f;
                slot.materials = new List<ResourceAmount>();
                foreach (ResourceAmount m in basis.materials) slot.materials.Add(m);
            }
            else
            {
                slot.moneyCost = System.Math.Round(source.moneyCost * 1.1d);
                slot.researchSeconds = Mathf.Round(source.researchSeconds * 1.1f);
            }
            // Upgrades: same ranks and costs as the boxcar's, new ids (they're save keys).
            Dictionary<string, string> rename = new Dictionary<string, string>();
            foreach (TechUpgrade u in slot.upgrades) if (u != null) rename[u.id] = $"{spec.Id}_{u.id}";
            foreach (TechUpgrade u in slot.upgrades)
            {
                if (u == null) continue;
                u.id = rename[u.id];
                for (int i = 0; i < u.prerequisites.Count; i++)
                    if (rename.TryGetValue(u.prerequisites[i], out string r)) u.prerequisites[i] = r;
            }
            return slot;
        }

        /// <summary>Locomotives with a wagon whitelist that takes vaults (express) may also pull careful vans.</summary>
        private static int AllowCarefulVans()
        {
            int n = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:LocomotiveDef"))
            {
                LocomotiveDef l = AssetDatabase.LoadAssetAtPath<LocomotiveDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (l == null || l.AllowedWagonKinds == null || l.AllowedWagonKinds.Count == 0) continue;
                bool vault = false, careful = false;
                foreach (WagonKind k in l.AllowedWagonKinds) { if (k == WagonKind.Vault) vault = true; if (k == WagonKind.CarefulVan) careful = true; }
                if (!vault || careful) continue;
                SerializedObject so = new SerializedObject(l);
                SerializedProperty list = so.FindProperty("allowedWagonKinds");
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).enumValueIndex = (int)WagonKind.CarefulVan;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(l);
                n++;
            }
            return n;
        }
    }
}
