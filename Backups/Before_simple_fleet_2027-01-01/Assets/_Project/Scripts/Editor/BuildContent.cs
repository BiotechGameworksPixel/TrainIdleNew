using System.Collections.Generic;
using System.Linq;
using TrainIdle.Data;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Builds content (docs/BUILDS.md). Safe to run again: it only adds what is missing and keeps your own edits.
    /// - the Builds tab (four paths, five ranks each) and the build points on the main line of the tree;
    /// - path ranks on the Tier 2+ boxes of each path, boxes for the newer models, the Sub-type choice of locomotives;
    /// - Data/TownServices.asset and what every town asks for; scenic tracks and trade towns.
    /// TrainIdle ▸ Setup ▸ Ensure Builds.
    /// </summary>
    public static class BuildContent
    {
        private const string DataRoot = "Assets/_Project/Data";
        public const string BuildsTreePath = DataRoot + "/TechTrees/Tech_Builds.asset";
        private const string LocoTreePath = DataRoot + "/TechTrees/Tech_Locomotives.asset";
        private const string PassengerTreePath = DataRoot + "/TechTrees/Tech_PassengerWagons.asset";
        private const string CargoTreePath = DataRoot + "/TechTrees/Tech_CargoWagons.asset";
        private const string ServicesPath = DataRoot + "/TownServices.asset";

        public const string Freight = "freight", City = "city", Tour = "tour", Valley = "valley";
        public const string SubTypeLine = "Sub-type";

        [MenuItem("TrainIdle/Setup/Ensure Builds", priority = 41)]
        public static void EnsureFromMenu()
        {
            string report = Ensure();
            Debug.Log("[TrainIdle] Builds: " + report);
            EditorUtility.DisplayDialog("Builds", report, "OK");
        }

        public static string Ensure()
        {
            models = new Dictionary<string, GameDefinition>();
            foreach (string guid in AssetDatabase.FindAssets("t:GameDefinition", new[] { DataRoot }))
            {
                GameDefinition d = AssetDatabase.LoadAssetAtPath<GameDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (d is LocomotiveDef || d is WagonDef) models[d.Id] = d;
            }

            List<string> done = new List<string>();
            void Report(int n, string what) { if (n > 0) done.Add($"{n} {what}"); }
            Report(EnsureBuildsTree(), "Builds tab");
            Report(EnsurePoints(), "boxes give build points");
            Report(SharpenUpgrades(), "upgrades got a clearer effect");
            Report(EnsureNewBoxes(), "boxes for new models");
            Report(EnsurePathRanks(), "boxes belong to a path");
            Report(EnsureSubTypes(), "Sub-type upgrades");
            Report(EnsureServices(), "towns got standing orders");
            Report(EnsureTracksAndTrade(), "scenic tracks and trade towns");
            ProjectTools.RebuildDatabase();
            AssetDatabase.SaveAssets();
            return done.Count == 0 ? "already up to date" : string.Join(", ", done);
        }

        private static Dictionary<string, GameDefinition> models;
        private static TechTreeDef Tree(string path) => AssetDatabase.LoadAssetAtPath<TechTreeDef>(path);
        private static IEnumerable<TechTreeDef> ModelTrees() => new[] { LocoTreePath, PassengerTreePath, CargoTreePath }.Select(Tree).Where(t => t != null);

        // ------------------------------------------------------------------ The four paths

        private static int EnsureBuildsTree()
        {
            if (Tree(BuildsTreePath) != null) return 0;
            TechTreeDef tree = ScriptableObject.CreateInstance<TechTreeDef>();
            AssetDatabase.CreateAsset(tree, BuildsTreePath);
            SerializedObject so = new SerializedObject(tree);
            so.FindProperty("id").stringValue = "tech_builds";
            so.FindProperty("displayName").stringValue = "Builds";
            so.FindProperty("description").stringValue = "What your railway is good at. Every rank costs a build point.";
            so.ApplyModifiedPropertiesWithoutUndo();

            List<TechLane> lanes = new List<TechLane>
            {
                Lane(Freight, "Freight Baron", 0, new Color(0.85f, 0.65f, 0.4f), "Few heavy trains, one kind of goods. Mines, factories and trade hubs pay for it. Fares pay less."),
                Lane(City, "City Lines", 1, new Color(0.5f, 0.75f, 1f), "Many quick trips with full trains between busy towns. Freight and long rides pay less."),
                Lane(Tour, "Grand Tour", 2, new Color(0.9f, 0.6f, 0.75f), "Long, comfortable rides for guests who pay a lot. Resorts and fine towns ask for it. Freight pays less."),
                Lane(Valley, "Special Carrier", 3, new Color(0.6f, 0.85f, 0.55f), "Liquids, valuables and fragile goods. Few towns want them, but they pay well. Other trains are slower."),
            };
            List<TechTierRow> rows = new List<TechTierRow>();
            for (int i = 0; i < 5; i++) rows.Add(new TechTierRow { tier = i, label = $"Rank {i + 1}" });

            WagonKind[] freight = { WagonKind.HeavyFlatbed, WagonKind.Fullback, WagonKind.Versatile };
            WagonKind[] city = { WagonKind.MaxCapacity, WagonKind.Coach };
            WagonKind[] tour = { WagonKind.Sleeper, WagonKind.DiningSalon, WagonKind.Tourist, WagonKind.Luxury };
            WagonKind[] valley = { WagonKind.LiquidTanker, WagonKind.Vault, WagonKind.CarefulVan };
            LocomotiveRole[] heavy = { LocomotiveRole.HeavyHauler };
            LocomotiveRole[] quick = { LocomotiveRole.Express, LocomotiveRole.RapidTransit };
            LocomotiveRole[] grand = { LocomotiveRole.LongRunner, LocomotiveRole.Fullride };
            LocomotiveRole[] thrifty = { LocomotiveRole.SelfSustaining, LocomotiveRole.Shortstack };

            List<TechSlot> slots = new List<TechSlot>
            {
                Rank(Freight, 1, "Freight Office", "Agents who fill your flatbeds.", "iron_flatbed", Pay(StatType.CargoPay, 1.10f, freight), Pay(StatType.PassengerPay, 0.97f)),
                Rank(Freight, 2, "Loading Cranes", "Heavy Haulers take more on.", "iron_ox", On(StatType.CargoWeightCapacity, 1.08f, heavy)),
                Rank(Freight, 3, "Bulk Contracts", "Whole trains of one kind of goods, agreed for years.", "steel_titan", Pay(StatType.CargoPay, 1.20f, freight), Pay(StatType.PassengerPay, 0.92f)),
                Rank(Freight, 4, "Company Sidings", "Towns pay more for the freight they ask for.", "diesel_mule", On(StatType.ServicePay, 1.25f)),
                Rank(Freight, 5, "Freight Baron", "Nobody moves more.", "electric_freighter", Pay(StatType.CargoPay, 1.20f, freight), new BuildEffect { stat = StatType.CargoSlots, op = ModifierOp.Add, value = 1f, roles = heavy.ToList() }, Pay(StatType.PassengerPay, 0.85f)),

                Rank(City, 1, "Season Tickets", "Regulars fill your coaches.", "iron_highcap", Pay(StatType.PassengerPay, 1.10f, city), Pay(StatType.CargoPay, 0.97f)),
                Rank(City, 2, "Clear Signals", "Express and Rapid Transit locomotives run faster.", "iron_comet", On(StatType.Speed, 1.06f, quick)),
                Rank(City, 3, "Rush Hour Timetable", "A full train every time.", "steel_sprinter", Pay(StatType.PassengerPay, 1.20f, city), Pay(StatType.CargoPay, 0.92f), Pay(StatType.PassengerPay, 0.92f, WagonKind.Sleeper, WagonKind.Luxury, WagonKind.Tourist)),
                Rank(City, 4, "City Contracts", "Towns pay more for the service they ask for, and quick trains pull away faster.", "diesel_bullet", On(StatType.ServicePay, 1.25f), On(StatType.Acceleration, 1.15f, quick)),
                Rank(City, 5, "Metropolis", "The whole city rides with you.", "metro_sprinter", Pay(StatType.PassengerPay, 1.20f, city), new BuildEffect { stat = StatType.PassengerSlots, op = ModifierOp.Add, value = 1f, roles = quick.ToList() }, Pay(StatType.CargoPay, 0.85f)),

                Rank(Tour, 1, "Travel Agency", "Guests who book the better seats.", "iron_parlor", Pay(StatType.PassengerPay, 1.10f, tour), Pay(StatType.CargoPay, 0.97f)),
                Rank(Tour, 2, "Smooth Ride", "Long Runner and Fullride trains are more comfortable.", "steel_pacer", On(StatType.Comfort, 1.08f, grand)),
                Rank(Tour, 3, "Grand Hotel Partners", "The journey is part of the holiday.", "steel_grandee", Pay(StatType.PassengerPay, 1.05f, tour), Pay(StatType.CargoPay, 0.92f)),
                Rank(Tour, 4, "Famous Routes", "Towns pay more for the service they ask for.", "diesel_ranger", On(StatType.ServicePay, 1.25f)),
                Rank(Tour, 5, "Grand Tour", "People come from far away just to ride.", "electric_grandee", Pay(StatType.PassengerPay, 1.05f, tour), new BuildEffect { stat = StatType.PassengerSlots, op = ModifierOp.Add, value = 1f, roles = grand.ToList() }, Pay(StatType.CargoPay, 0.85f)),

                Rank(Valley, 1, "Town Council", "Careful freight for towns that remember it.", "padded_van", Pay(StatType.CargoPay, 1.10f, valley), On(StatType.Speed, 0.98f)),
                Rank(Valley, 2, "Waterworks", "Everything you deliver makes towns grow faster.", "water_tanker", On(StatType.WelfareRate, 1.20f)),
                Rank(Valley, 3, "Valley Bank", "Rich towns trust you with their valuables.", "strongbox_car", Pay(StatType.CargoPay, 1.20f, valley), On(StatType.Speed, 0.95f)),
                Rank(Valley, 4, "Local Craftsmen", "Towns pay more for the freight they ask for; Self Sustaining and Shortstack trains wear less.", "eco_shunter", On(StatType.ServicePay, 1.25f), On(StatType.MaintenanceRate, 0.85f, thrifty)),
                Rank(Valley, 5, "Heart of the Valley", "The valley grew up around your rails.", "solar_runner", Pay(StatType.CargoPay, 1.20f, valley), new BuildEffect { stat = StatType.CargoSlots, op = ModifierOp.Add, value = 1f, roles = thrifty.ToList() }, On(StatType.WelfareRate, 1.25f), On(StatType.Speed, 0.95f)),
            };
            tree.SetContent(TechTab.Builds, lanes, rows, new List<TechEra>(), slots, 3);
            EditorUtility.SetDirty(tree);
            return 1;
        }

        private static TechLane Lane(string id, string title, int column, Color tint, string desc) =>
            new TechLane { id = id, title = title, column = column, width = 1, tint = tint, description = desc };

        private static TechSlot Rank(string path, int rank, string name, string desc, string iconOf, params BuildEffect[] effects) => new TechSlot
        {
            id = $"build_{path}_{rank}", kind = TechSlotKind.BuildRank, displayName = name, description = desc, laneId = path, tier = rank - 1,
            reveal = TechReveal.Always, moneyCost = 0d, researchSeconds = 0f,
            icon = models.TryGetValue(iconOf, out GameDefinition d) ? d.Icon : null,
            prerequisites = rank > 1 ? new List<string> { $"build_{path}_{rank - 1}" } : new List<string>(),
            fleetEffects = effects.ToList(),
        };

        private static BuildEffect Pay(StatType stat, float value, params WagonKind[] kinds) => new BuildEffect { stat = stat, value = value, kinds = kinds.ToList() };
        private static BuildEffect On(StatType stat, float value, params LocomotiveRole[] roles) => new BuildEffect { stat = stat, value = value, roles = roles.ToList() };

        /// <summary>Points come from the main line of the tree, so every player gets the same ones.</summary>
        private static int EnsurePoints()
        {
            TechTreeDef tree = Tree(LocoTreePath);
            if (tree == null || tree.Slots.Any(s => s != null && s.grantsBuildPoints > 0)) return 0;
            int n = 0;
            foreach ((string id, int points) in new[] { ("iron_mare", 1), ("steel_duke", 1), ("diesel_engines", 1), ("electrification", 2) })
            {
                TechSlot s = tree.FindSlot(id);
                if (s == null) continue;
                s.grantsBuildPoints = points;
                n++;
            }
            EditorUtility.SetDirty(tree);
            return n;
        }

        // ------------------------------------------------------------------ Which box belongs to which path

        private static readonly (string path, string[] models)[] PathModels =
        {
            (Freight, new[] { "steel_titan", "diesel_mule", "electric_freighter", "steel_flatbed", "mega_flatbed", "steel_fullback", "diesel_fullback", "electric_fullback", "diesel_combi" }),
            (City, new[] { "steel_arrow", "steel_sprinter", "diesel_bullet", "electric_express", "metro_sprinter", "steel_highcap", "diesel_highcap", "electric_highcap" }),
            (Tour, new[] { "steel_pacer", "steel_grandee", "diesel_ranger", "diesel_grandee", "electric_voyager", "electric_grandee", "steel_sleeper", "dining_car", "observation_car",
                "steel_long_sleeper", "grand_parlor", "diesel_sleeper", "panorama_dome", "diesel_long_parlor", "royal_dining", "skyline_tourist", "electric_long_sleeper" }),
            (Valley, new[] { "steel_terrier", "eco_shunter", "electric_terrier", "solar_runner", "oil_tanker", "strongbox_car", "insulated_van", "chem_tanker", "armored_vault", "climate_van", "bullion_vault", "air_ride_van" }),
        };

        /// <summary>Tier 1 is free to try, Tier 2 needs rank 1, Tier 3 rank 2, Tier 4 rank 3.</summary>
        private static int EnsurePathRanks()
        {
            int n = 0;
            foreach (TechTreeDef tree in ModelTrees())
                foreach ((string path, string[] ids) in PathModels)
                    foreach (string id in ids)
                    {
                        TechSlot s = tree.FindSlot(id);
                        if (s == null || s.requirements.Any(r => r != null && r.type == TechRequirementType.PathRank)) continue;
                        s.requirements.Add(new TechRequirement { type = TechRequirementType.PathRank, text = path, intValue = Mathf.Max(1, s.tier - 1) });
                        // The paths are the choice now: these two belong to different ones.
                        if (s.exclusiveGroup == "steel_doctrine") s.exclusiveGroup = "";
                        // The rank is the condition now. The old ones could close a path for good (an exclusive Iron Mare upgrade) or asked for another build's wagons.
                        s.requirements.RemoveAll(r => r != null && ((id == "steel_titan" && r.type == TechRequirementType.ModelOwned) || (id == "steel_arrow" && r.type == TechRequirementType.UpgradeResearched)));
                        n++;
                        EditorUtility.SetDirty(tree);
                    }
            // The Workshop Car is open to everyone, so it can't need a Valley Builder's tanker.
            TechTreeDef cargo = Tree(CargoTreePath);
            TechSlot workshop = cargo != null ? cargo.FindSlot("workshop_car") : null;
            if (workshop != null && workshop.prerequisites.Remove("oil_tanker")) { n++; EditorUtility.SetDirty(cargo); }
            return n;
        }

        // ------------------------------------------------------------------ Boxes for new models

        private sealed class Box
        {
            public string tree, id, lane, like;
            public int tier, sub;
            public string[] needs = new string[0], anyOf = new string[0];
            /// <summary>Another tab's model that must be researched (e.g. the Fullride that can pull a long wagon).</summary>
            public string with;
            /// <summary>What the first upgrade (3 ranks) improves, when the model it is copied from improves something else.</summary>
            public StatModifier? tune;
            public string tuneName;
        }

        private static StatModifier Times(StatType stat, float value) => new StatModifier { stat = stat, op = ModifierOp.Multiply, value = value };

        private static readonly Box[] NewBoxes =
        {
            new Box { tree = LocoTreePath, id = "iron_terrier", lane = "shortstack", tier = 1, like = "iron_ox", needs = new[] { "iron_mare" } },
            new Box { tree = LocoTreePath, id = "steel_terrier", lane = "shortstack", tier = 2, like = "steel_titan", needs = new[] { "iron_terrier" } },
            new Box { tree = LocoTreePath, id = "electric_terrier", lane = "shortstack", tier = 4, like = "electric_freighter", anyOf = new[] { "steel_terrier", "eco_shunter" } },
            new Box { tree = LocoTreePath, id = "steel_grandee", lane = "fullride", tier = 2, like = "steel_sprinter", needs = new[] { "steel_duke" }, tune = Times(StatType.PassengerCapacity, 1.08f), tuneName = "Longer Frames" },
            new Box { tree = LocoTreePath, id = "diesel_grandee", lane = "fullride", tier = 3, like = "diesel_ranger", needs = new[] { "steel_grandee" }, tune = Times(StatType.PassengerCapacity, 1.08f), tuneName = "Longer Frames" },
            new Box { tree = LocoTreePath, id = "electric_grandee", lane = "fullride", tier = 4, like = "electric_express", needs = new[] { "diesel_grandee" }, tune = Times(StatType.PassengerCapacity, 1.08f), tuneName = "Longer Frames" },
            new Box { tree = LocoTreePath, id = "electric_voyager", lane = "long_runner", tier = 4, like = "electric_express", needs = new[] { "diesel_ranger" }, tune = Times(StatType.Speed, 1.05f), tuneName = "Long-Haul Boiler" },

            new Box { tree = PassengerTreePath, id = "iron_highcap", lane = "highcap", tier = 1, like = "iron_coach", needs = new[] { "passenger_coach" }, with = "iron_mare" },
            new Box { tree = PassengerTreePath, id = "steel_highcap", lane = "highcap", tier = 2, like = "steel_commuter", needs = new[] { "iron_highcap" } },
            new Box { tree = PassengerTreePath, id = "diesel_highcap", lane = "highcap", tier = 3, like = "diesel_coach", needs = new[] { "steel_highcap" } },
            new Box { tree = PassengerTreePath, id = "electric_highcap", lane = "highcap", tier = 4, like = "electric_commuter", needs = new[] { "diesel_highcap" } },
            new Box { tree = PassengerTreePath, id = "steel_long_sleeper", lane = "sleeper", sub = 1, tier = 2, like = "steel_sleeper", needs = new[] { "night_sleeper" }, with = "steel_grandee" },
            new Box { tree = PassengerTreePath, id = "electric_long_sleeper", lane = "sleeper", sub = 1, tier = 4, like = "electric_commuter", anyOf = new[] { "steel_long_sleeper", "diesel_sleeper" }, with = "electric_grandee" },
            new Box { tree = PassengerTreePath, id = "diesel_long_parlor", lane = "parlor", sub = 1, tier = 3, like = "grand_parlor", needs = new[] { "iron_parlor" }, with = "diesel_grandee" },

            new Box { tree = CargoTreePath, id = "iron_fullback", lane = "fullback", tier = 1, like = "iron_flatbed", needs = new[] { "timber_boxcar" }, with = "iron_mare" },
            new Box { tree = CargoTreePath, id = "steel_fullback", lane = "fullback", tier = 2, like = "steel_flatbed", needs = new[] { "iron_fullback" } },
            new Box { tree = CargoTreePath, id = "diesel_fullback", lane = "fullback", tier = 3, like = "diesel_boxcar", needs = new[] { "steel_fullback" } },
            new Box { tree = CargoTreePath, id = "electric_fullback", lane = "fullback", tier = 4, like = "mega_flatbed", needs = new[] { "diesel_fullback" } },
            new Box { tree = CargoTreePath, id = "iron_combi", lane = "versatile", tier = 1, like = "iron_flatbed", needs = new[] { "timber_boxcar" }, with = "iron_mare" },
            new Box { tree = CargoTreePath, id = "diesel_combi", lane = "versatile", tier = 3, like = "diesel_boxcar", needs = new[] { "iron_combi" } },
        };

        private static readonly (string tree, TechLane lane, string after)[] NewLanes =
        {
            (LocoTreePath, Lane("shortstack", "Shortstack", 0, new Color(0.6f, 0.85f, 0.55f), "Carries much more in short wagons: tankers, vaults and careful vans."), "self_sustaining"),
            (LocoTreePath, Lane("fullride", "Fullride", 0, new Color(0.9f, 0.6f, 0.75f), "Carries less, but is the only one that can pull long wagons."), "shortstack"),
            (PassengerTreePath, Lane("highcap", "Max Capacity", 0, new Color(0.5f, 0.75f, 1f), "Earns more the fuller it is."), "coach"),
            (CargoTreePath, Lane("fullback", "Fullback", 0, new Color(0.85f, 0.65f, 0.4f), "Carries more with only one kind of goods."), "flatbed"),
            (CargoTreePath, Lane("versatile", "Versatile", 0, new Color(0.75f, 0.75f, 0.6f), "Takes more than it should and mixes goods, but slows the train."), "fullback"),
        };

        private static int EnsureNewBoxes()
        {
            int n = 0;
            foreach (Box b in NewBoxes)
            {
                TechTreeDef tree = Tree(b.tree);
                if (tree == null || tree.FindSlot(b.id) != null) continue;
                TechSlot like = tree.FindSlot(b.like);
                if (!models.TryGetValue(b.id, out GameDefinition model) || like == null) { Debug.LogWarning($"[TrainIdle] Builds: no box for '{b.id}' (model or '{b.like}' missing)."); continue; }

                List<TechLane> lanes = tree.Lanes.ToList();
                TechLane lane = lanes.Find(l => l.id == b.lane);
                if (lane == null)
                {
                    (string _, TechLane fresh, string after) = NewLanes.First(l => l.tree == b.tree && l.lane.id == b.lane);
                    lane = Lane(fresh.id, fresh.title, 0, fresh.tint, fresh.description);
                    lanes.Sort((x, y) => x.column.CompareTo(y.column));
                    int at = lanes.FindIndex(l => l.id == after);
                    lanes.Insert(at < 0 ? lanes.Count : at + 1, lane);
                }
                lane.width = Mathf.Max(lane.width, b.sub + 1);
                PlaceLanes(lanes);

                TechSlot s = Copy(like);
                s.id = b.id; s.item = model; s.laneId = b.lane; s.tier = b.tier; s.subColumn = b.sub;
                s.displayName = ""; s.description = ""; s.icon = null; s.reveal = TechReveal.Visible;
                s.exclusiveGroup = ""; s.obsoletes = new List<string>();
                s.prerequisites = b.needs.ToList(); s.anyOfPrerequisites = b.anyOf.ToList();
                s.requirements = new List<TechRequirement>();
                if (b.with != null) s.requirements.Add(new TechRequirement { type = TechRequirementType.SlotResearched, text = b.with, intValue = 1 });

                foreach (TechUpgrade u in s.upgrades)
                {
                    for (int i = 0; i < u.prerequisites.Count; i++) u.prerequisites[i] = u.prerequisites[i].StartsWith("line:") ? u.prerequisites[i] : NewId(u.prerequisites[i], b);
                    u.id = NewId(u.id, b);
                }
                string oldLine = like.Title + " ", newLine = model.DisplayName + " ";
                foreach (TechUpgrade u in s.upgrades)
                {
                    if (!string.IsNullOrEmpty(u.description)) u.description = u.description.Replace(like.Title, model.DisplayName);
                    foreach (TechRequirement r in u.requirements) if (r != null && r.model == like.item) r.model = model;
                    if (!string.IsNullOrEmpty(u.line)) u.line = u.line.Replace(oldLine, newLine);
                    for (int i = 0; i < u.prerequisites.Count; i++) u.prerequisites[i] = u.prerequisites[i].Replace("line:" + oldLine, "line:" + newLine);
                }
                foreach (TechUpgrade u in s.upgrades) u.prerequisites.RemoveAll(p => !p.StartsWith("line:") && s.upgrades.All(o => o.id != p));
                if (b.tune.HasValue && s.upgrades.Count > 0)
                {
                    s.upgrades[0].displayName = b.tuneName;
                    s.upgrades[0].description = "";
                    s.upgrades[0].effects = new List<StatModifier> { b.tune.Value };
                }
                List<TechSlot> slots = tree.Slots.ToList();
                slots.Add(s);
                tree.SetContent(tree.Tab, lanes, tree.Tiers.ToList(), tree.Eras.ToList(), slots, tree.TabOrder);
                EditorUtility.SetDirty(tree);
                n++;
            }
            return n;
        }

        private static string NewId(string id, Box b) => id.StartsWith(b.like + "_") ? b.id + id.Substring(b.like.Length) : $"{b.id}_{id}";

        private static void PlaceLanes(List<TechLane> lanes)
        {
            int column = 0;
            foreach (TechLane l in lanes) { l.column = column; column += Mathf.Max(1, l.width); }
        }

        [System.Serializable] private sealed class Holder { public TechSlot slot; }
        private static TechSlot Copy(TechSlot s)
        {
            Holder h = new Holder();
            EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(new Holder { slot = s }), h);
            return h.slot;
        }

        // ------------------------------------------------------------------ Upgrades that mean something

        /// <summary>
        /// The last choice inside a wagon box was between two effects nobody felt (+30% of a few cents, 10% town growth).
        /// Now: better at what towns ask for, or better everywhere. Only touches upgrades that still have the old effect.
        /// </summary>
        private static int SharpenUpgrades()
        {
            int n = 0;
            foreach (TechTreeDef tree in ModelTrees())
                foreach (TechSlot s in tree.Slots)
                {
                    if (s == null || s.tier < 1 || !(s.item is WagonDef)) continue;
                    foreach (TechUpgrade u in s.upgrades)
                    {
                        if (u == null || string.IsNullOrEmpty(u.line) || u.effects.Count != 1) continue;
                        StatModifier e = u.effects[0];
                        if (u.id.EndsWith("_express") && e.stat == StatType.PassiveIncome)
                            Change(u, "Town Specialist", "Built for what towns ask for: their standing orders pay more.", Times(StatType.ServicePay, 1.25f));
                        else if (u.id.EndsWith("_towns") && e.stat == StatType.WelfareRate)
                            Change(u, "All-Rounder", "More room, wherever it goes.", Times(StatType.CargoWeightCapacity, 1.12f));
                        else if (u.id.EndsWith("_tickets") && e.stat == StatType.MoneyMultiplier)
                            Change(u, "Town Specialist", "Built for what towns ask for: their standing orders pay more.", Times(StatType.ServicePay, 1.25f));
                        else continue;
                        n++;
                        EditorUtility.SetDirty(tree);
                    }
                }
            return n;
        }

        private static void Change(TechUpgrade u, string name, string desc, StatModifier effect)
        {
            u.displayName = name;
            u.description = desc;
            u.effects = new List<StatModifier> { effect };
        }

        /// <summary>Comfort Rider or Eco Loco: one of the two in every locomotive box from Tier 2 on.</summary>
        private static int EnsureSubTypes()
        {
            TechTreeDef tree = Tree(LocoTreePath);
            if (tree == null) return 0;
            int n = 0;
            foreach (TechSlot s in tree.Slots)
            {
                if (s == null || s.tier < 2 || !(s.item is LocomotiveDef l) || s.upgrades.Any(u => u != null && u.line == SubTypeLine)) continue;
                if (l.CanPullKind(WagonKind.Luxury))
                    s.upgrades.Add(SubType(s, "comfort_rider", "Comfort Rider", "Made for luxurious passengers.", Times(StatType.LuxuryPay, 1.4f)));
                s.upgrades.Add(SubType(s, "eco_loco", "Eco Loco", "Cheap to build and to upgrade. No other advantage.", Times(StatType.BuildPrice, 0.6f)));
                n++;
                EditorUtility.SetDirty(tree);
            }
            return n;
        }

        private static TechUpgrade SubType(TechSlot s, string id, string name, string desc, StatModifier effect) => new TechUpgrade
        {
            id = $"{s.id}_{id}", displayName = name, description = desc, line = SubTypeLine, maxRank = 1, moneyGrowth = 1d,
            moneyCost = System.Math.Round(s.moneyCost * 0.25d, 0), researchSeconds = Mathf.Round(s.researchSeconds * 0.25f),
            effects = new List<StatModifier> { effect },
        };

        // ------------------------------------------------------------------ Standing orders

        private static readonly Dictionary<TownTrait, TownService[]> Asks = new Dictionary<TownTrait, TownService[]>
        {
            { TownTrait.TradeHub, new[] { TownService.MixedGoods, TownService.BulkFreight } },
            { TownTrait.IndustrialTown, new[] { TownService.BulkFreight, TownService.CommuterRuns } },
            { TownTrait.ArtisanTown, new[] { TownService.FragileGoods, TownService.Sightseeing } },
            { TownTrait.CommuterTown, new[] { TownService.CommuterRuns, TownService.MixedGoods } },
            { TownTrait.UpscaleCity, new[] { TownService.FirstClass, TownService.Valuables } },
            { TownTrait.Resort, new[] { TownService.Sightseeing, TownService.NightTrains } },
            { TownTrait.FarmingVillage, new[] { TownService.Liquids, TownService.BulkFreight } },
            { TownTrait.MiningCamp, new[] { TownService.BulkFreight, TownService.Liquids } },
            { TownTrait.Boomtown, new[] { TownService.CommuterRuns, TownService.Valuables } },
        };

        /// <summary>Towns that ask for something else than their trait would say.</summary>
        private static readonly Dictionary<string, TownService[]> AsksHere = new Dictionary<string, TownService[]>
        {
            { "cedar_falls", new[] { TownService.CommuterRuns, TownService.BulkFreight } },   // the mill workers ride
            { "summit_lodge", new[] { TownService.Sightseeing, TownService.FirstClass } },
            { "stillwater", new[] { TownService.NightTrains, TownService.Sightseeing } },
            { "rosewater", new[] { TownService.NightTrains, TownService.FirstClass } },
            { "highmoor", new[] { TownService.FragileGoods, TownService.Valuables } },
            { "westport", new[] { TownService.MixedGoods, TownService.Valuables } },
        };

        private static int EnsureServices()
        {
            TownServicesDef def = AssetDatabase.LoadAssetAtPath<TownServicesDef>(ServicesPath);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<TownServicesDef>();
                def.services = new List<TownServiceInfo>
                {
                    Service(TownService.CommuterRuns, "Commuter trains", "Coaches and Max Capacity wagons.", true, 0.6f, WagonKind.Coach, WagonKind.MaxCapacity),
                    Service(TownService.NightTrains, "Night trains", "Sleepers that come a long way.", true, 1.2f, WagonKind.Sleeper),
                    Service(TownService.Sightseeing, "Sightseeing", "Tourist wagons.", true, 1.2f, WagonKind.Tourist),
                    Service(TownService.FirstClass, "First class", "Luxury wagons and Dining Salons.", true, 1f, WagonKind.Luxury),
                    Service(TownService.BulkFreight, "Bulk freight", "Flatbeds and Fullbacks.", false, 1f, WagonKind.HeavyFlatbed, WagonKind.Fullback),
                    Service(TownService.MixedGoods, "Mixed goods", "Boxcars and Versatile wagons.", false, 0.6f, WagonKind.Standard, WagonKind.Versatile),
                    Service(TownService.Liquids, "Liquids", "Tankers.", false, 1.4f, WagonKind.LiquidTanker),
                    Service(TownService.Valuables, "Valuables", "Vaults.", false, 1.2f, WagonKind.Vault),
                    Service(TownService.FragileGoods, "Fragile goods", "Careful Vans.", false, 1.2f, WagonKind.CarefulVan),
                };
                def.Find(TownService.NightTrains).minLegLength = 6000f;
                def.Find(TownService.FirstClass).perWagonKinds.Add(WagonKind.DiningSalon);
                AssetDatabase.CreateAsset(def, ServicesPath);
            }
            GameBalance balance = AssetDatabase.LoadAssetAtPath<GameBalance>(DataRoot + "/GameBalance.asset");
            if (balance != null && balance.townServices == null) { balance.townServices = def; EditorUtility.SetDirty(balance); }

            int n = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:StationDef"))
            {
                StationDef st = AssetDatabase.LoadAssetAtPath<StationDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (st == null || st.Services.Count > 0) continue;
                if (!AsksHere.TryGetValue(st.Id, out TownService[] asks) && (st.TownTraitList.Count == 0 || !Asks.TryGetValue(st.TownTraitList[0], out asks))) continue;
                st.SetServices(asks);
                EditorUtility.SetDirty(st);
                n++;
            }
            return n;
        }

        private static TownServiceInfo Service(TownService service, string name, string desc, bool passengers, float factor, params WagonKind[] kinds) =>
            new TownServiceInfo { service = service, displayName = name, description = desc, passengers = passengers, bonusFactor = factor, kinds = kinds.ToList() };

        private static int EnsureTracksAndTrade()
        {
            int n = 0;
            foreach (string name in new[] { "Track_Highmoor_SummitLodge", "Track_RosewaterSpa_SummitLodge", "Track_Northgate_Highmoor" })
            {
                TrackDef track = AssetDatabase.LoadAssetAtPath<TrackDef>($"{DataRoot}/Tracks/{name}.asset");
                if (track == null || track.Scenic) continue;
                SerializedObject so = new SerializedObject(track);
                so.FindProperty("scenic").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(track);
                n++;
            }
            ResourceDef lumber = AssetDatabase.LoadAssetAtPath<ResourceDef>(DataRoot + "/Resources/Resource_ResinLumber.asset");
            foreach (string name in new[] { "Station_Westport", "Station_EastbrookMarket" })
            {
                StationDef st = AssetDatabase.LoadAssetAtPath<StationDef>($"{DataRoot}/Stations/{name}.asset");
                if (st == null || lumber == null || st.Supplies.Count != 1 || st.Supplies.Contains(lumber)) continue;
                SerializedObject so = new SerializedObject(st);
                SerializedProperty list = so.FindProperty("supplies");
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = lumber;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(st);
                n++;
            }
            return n;
        }
    }
}
