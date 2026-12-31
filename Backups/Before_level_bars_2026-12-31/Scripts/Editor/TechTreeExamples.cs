using System;
using System.Collections.Generic;
using TrainIdle.Data;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Example content for the HOI4-style research screen: three tabs (Locomotives / Passenger Wagons / Cargo Wagons),
    /// five tier rows (Rusty Steam → Electric), Diesel and Electric eras behind gate milestones, ~45 model slots,
    /// upgrades inside the slots, and every kind of unlock condition so there is an example of each to copy.
    ///
    /// Also migrates the old Phase 5 trees (Tech_Tier0_RustySteam / Tech_Tier1_IronWorks): their nodes become upgrades
    /// inside the matching model slot with the SAME ids (old saves keep their ranks; your edited numbers are kept),
    /// then the old assets go to the OS trash.
    ///
    /// Existing assets are left alone unless <c>overwrite</c> is true, so your edits stay.
    /// Menu: TrainIdle ▸ Tech Tree ▸ Create / Migrate Example Trees.
    /// </summary>
    public static class TechTreeExamples
    {
        private const string DataRoot = "Assets/_Project/Data";
        private const string TreeDir = DataRoot + "/TechTrees";
        public const string LocomotiveTreePath = TreeDir + "/Tech_Locomotives.asset";
        public const string PassengerTreePath = TreeDir + "/Tech_PassengerWagons.asset";
        public const string CargoTreePath = TreeDir + "/Tech_CargoWagons.asset";

        private const string SprLoco = "Assets/_Project/Art/Sprites/Trains/Spr_Loco_RedTankEngine.png";
        private const string SprLocoSmall = "Assets/_Project/Art/Sprites/Trains/Spr_Loco_EnduranceSwitcher.png";
        private const string SprCoach = "Assets/_Project/Art/Sprites/Trains/Spr_Wagon_PassengerCoach.png";
        private const string SprParlor = "Assets/_Project/Art/Sprites/Trains/Spr_Wagon_LuxuryParlor.png";
        private const string SprBoxcar = "Assets/_Project/Art/Sprites/Trains/Spr_Wagon_TimberBoxcar.png";

        private static readonly Color[] TierTint =
        {
            Color.white,
            new Color(0.72f, 0.78f, 0.92f, 1f), // Iron
            new Color(0.95f, 0.84f, 0.58f, 1f), // Steel (brass trim)
            new Color(0.60f, 0.86f, 0.62f, 1f), // Diesel
            new Color(0.58f, 0.76f, 1.00f, 1f), // Electric
        };

        // Shared ids (slot ids = model ids).
        private const string DieselGate = "diesel_engines";
        private const string ElectricGate = "electrification";

        private static ResourceDef steel, gears, lumber;
        private static readonly Dictionary<string, TechNode> legacy = new Dictionary<string, TechNode>();

        // ------------------------------------------------------------------ Menu

        [MenuItem("TrainIdle/Tech Tree/Create or Migrate Example Trees", priority = 31)]
        public static void CreateFromMenu()
        {
            Ensure(overwrite: false);
            ProjectTools.RebuildDatabase();
            AssetDatabase.SaveAssets();
            Debug.Log("[TrainIdle] Example tech trees ready (Locomotives / Passenger Wagons / Cargo Wagons). Open TrainIdle ▸ Tech Tree ▸ Designer.");
        }

        [MenuItem("TrainIdle/Tech Tree/Reset Example Trees (overwrite)", priority = 32)]
        public static void ResetFromMenu()
        {
            if (!EditorUtility.DisplayDialog("Reset example tech trees",
                    "Overwrite the three example trees AND the stats of every example locomotive / wagon with the factory values?\n\nYour own extra trees and models are not touched.",
                    "Overwrite", "Cancel")) return;
            Ensure(overwrite: true);
            ProjectTools.RebuildDatabase();
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ Entry

        public static void Ensure(bool overwrite)
        {
            steel = AssetDatabase.LoadAssetAtPath<ResourceDef>(DataRoot + "/Resources/Resource_ScrapSteel.asset");
            gears = AssetDatabase.LoadAssetAtPath<ResourceDef>(DataRoot + "/Resources/Resource_BrassGears.asset");
            lumber = AssetDatabase.LoadAssetAtPath<ResourceDef>(DataRoot + "/Resources/Resource_ResinLumber.asset");
            TrainSetDef tier0 = AssetDatabase.LoadAssetAtPath<TrainSetDef>(DataRoot + "/Sets/Set_StarterSteam.asset");
            if (tier0 == null || steel == null || gears == null)
            {
                Debug.LogError("[TrainIdle] Run TrainIdle ▸ Setup ▸ Ensure Starter Content first (starter set / materials missing).");
                return;
            }
            if (lumber == null) lumber = gears;

            // Category slots on the starter locomotives (only if still on the legacy shared count).
            SetCategorySlots(DataRoot + "/Locomotives/Loco_RedTankEngine.asset", 3, 1, overwrite);
            SetCategorySlots(DataRoot + "/Locomotives/Loco_EnduranceSwitcher.asset", 2, 1, overwrite);

            TrainSetDef[] sets =
            {
                tier0,
                MakeSet("Set_IronWorks", "iron_works_set", "Iron Works", 1, 8, "Tier 1: sturdier iron rolling stock.", overwrite),
                MakeSet("Set_SteelAge", "steel_age_set", "Steel Age", 2, 10, "Tier 2: riveted steel, the first specialist roles.", overwrite),
                MakeSet("Set_Diesel", "diesel_set", "Diesel", 3, 12, "Tier 3: diesel-electric power. Needs the Diesel Engines milestone.", overwrite),
                MakeSet("Set_Electric", "electric_set", "Electric", 4, 14, "Tier 4: overhead wires and the fastest trains. Needs Electrification.", overwrite),
            };

            ReadLegacyTrees();
            Dictionary<string, GameDefinition> models = EnsureModels(sets, overwrite);

            EnsureFolder(TreeDir);
            BuildTree(LocomotiveTreePath, "tech_locomotives", "Locomotives",
                "Every locomotive model. Researching one lets you craft it in the Shop; each one starts a new train line.",
                TechTab.Locomotives, 0, sets, LocomotiveLanes(), LocomotiveEras(), LocomotiveSlots(models), overwrite);
            BuildTree(PassengerTreePath, "tech_passenger_wagons", "Passenger Wagons",
                "Coaches, parlors, sleepers, dining cars and tourist cars. Special passenger wagons branch off the kind they serve.",
                TechTab.PassengerWagons, 1, sets, PassengerLanes(), WagonEras(), PassengerSlots(models), overwrite);
            BuildTree(CargoTreePath, "tech_cargo_wagons", "Cargo Wagons",
                "Boxcars, flatbeds, tankers, vaults and the crafting workshop wagon.",
                TechTab.CargoWagons, 2, sets, CargoLanes(), WagonEras(), CargoSlots(models), overwrite);

            EnsurePhase7Slots(models);
            WagonContent.ApplyEffects(overwrite);
            RestContent.Apply(); // how long each locomotive rests at the end of its line
            ProgressionContent.Ensure();
            EconomyContent.EnsureAndApply(modelsWereReset: overwrite);
            TownContent.Ensure(); // town characteristics, cargo Care, Careful Vans

            RetireLegacyTrees();
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ Lanes & eras

        private static List<TechLane> LocomotiveLanes() => new List<TechLane>
        {
            Lane("standard", "Standard", 0, new Color(0.85f, 0.80f, 0.70f), "All-rounders. The main line of the tree."),
            Lane("express", "Express", 1, new Color(1.00f, 0.70f, 0.45f), "Fast, fewer slots."),
            Lane("heavy", "Heavy Hauler", 2, new Color(0.70f, 0.70f, 0.75f), "Lots of cargo slots, slow."),
            Lane("long_runner", "Long Runner", 3, new Color(0.60f, 0.80f, 0.95f), "Faster on long rides without stopping."),
            Lane("rapid", "Rapid Transit", 4, new Color(0.95f, 0.85f, 0.45f), "Quick acceleration, short hops."),
            Lane("self_sustaining", "Self Sustaining", 5, new Color(0.60f, 0.90f, 0.60f), "Little maintenance, less capacity."),
        };

        private static List<TechLane> PassengerLanes() => new List<TechLane>
        {
            Lane("coach", "Coach", 0, new Color(0.85f, 0.80f, 0.70f), "Many seats, low comfort."),
            Lane("parlor", "Parlor", 1, new Color(0.95f, 0.65f, 0.85f), "Few seats, high comfort."),
            Lane("sleeper", "Sleeper", 2, new Color(0.60f, 0.70f, 0.95f), "Long rides pay more."),
            Lane("dining", "Dining (special)", 3, new Color(1.00f, 0.75f, 0.45f), "Special wagons for luxury lines: boost the passengers of the whole train."),
            Lane("tourist", "Tourist", 4, new Color(0.60f, 0.90f, 0.70f), "More money on scenic routes."),
        };

        private static List<TechLane> CargoLanes() => new List<TechLane>
        {
            Lane("boxcar", "Boxcar", 0, new Color(0.85f, 0.80f, 0.70f), "General freight."),
            Lane("flatbed", "Flatbed", 1, new Color(0.70f, 0.70f, 0.75f), "Carries more, slows the train."),
            Lane("tanker", "Tanker", 2, new Color(0.55f, 0.75f, 0.95f), "Liquids for region development."),
            Lane("vault", "Vault", 3, new Color(1.00f, 0.85f, 0.40f), "Valuable goods, high passive income."),
            Lane("crafting", "Crafting (special)", 4, new Color(0.90f, 0.60f, 0.45f), "Special: turns resources into parts on the move."),
            CrewLane(),
        };

        private static TechLane CrewLane() =>
            Lane("crew", "Crew (special)", 5, new Color(0.80f, 0.55f, 0.55f), "Special wagons for any train (cabooses): fit any free slot.");

        private static List<TechEra> LocomotiveEras() => new List<TechEra>
        {
            new TechEra { id = "era_diesel", title = "Diesel Engines", fromTier = 3, toTier = 3, gateSlotId = DieselGate, tint = new Color(0.82f, 0.42f, 0.15f, 1f) },
            new TechEra { id = "era_electric", title = "Electrification", fromTier = 4, toTier = 4, gateSlotId = ElectricGate, tint = new Color(0.35f, 0.60f, 1.00f, 1f) },
        };

        /// <summary>Wagon tabs show the same eras; their gates are the milestones on the Locomotives tab.</summary>
        private static List<TechEra> WagonEras() => new List<TechEra>
        {
            new TechEra { id = "era_diesel_wagons", title = "Diesel Era — needs Diesel Engines (Locomotives tab)", fromTier = 3, toTier = 3, gateSlotId = DieselGate, tint = new Color(0.82f, 0.42f, 0.15f, 1f) },
            new TechEra { id = "era_electric_wagons", title = "Electric Era — needs Electrification (Locomotives tab)", fromTier = 4, toTier = 4, gateSlotId = ElectricGate, tint = new Color(0.35f, 0.60f, 1.00f, 1f) },
        };

        // ------------------------------------------------------------------ Locomotive slots

        private static List<TechSlot> LocomotiveSlots(Dictionary<string, GameDefinition> m)
        {
            List<TechSlot> s = new List<TechSlot>();

            // Tier 0 — starters.
            TechSlot redTank = Slot(m, "red_tank_engine", "standard", 0, start: true);
            redTank.upgrades.AddRange(new[]
            {
                Up("t0_firebox", "Hotter Firebox", "A hotter fire for a little more speed.", 150d, 1.6d, 3, 180f, Mats((steel, 1L)), null, null,
                    E(StatType.Speed, ModifierOp.Multiply, 1.04f)),
                Up("t0_express_valves", "Express Valves", "Faster, but wears harder and sits lower when worn.", 400d, 1d, 1, 600f, Mats((steel, 2L), (gears, 1L)),
                    P("t0_firebox"), "Loco Specialisation",
                    E(StatType.Speed, ModifierOp.Multiply, 1.08f), E(StatType.MaintenanceRate, ModifierOp.Multiply, 1.10f), E(StatType.ConditionFloor, ModifierOp.Add, -0.05f)),
                Up("t0_sturdy_boiler", "Sturdy Boiler", "Less wear and a higher condition floor.", 400d, 1d, 1, 600f, Mats((steel, 2L), (gears, 1L)),
                    P("t0_firebox"), "Loco Specialisation",
                    E(StatType.MaintenanceRate, ModifierOp.Multiply, 0.80f), E(StatType.ConditionFloor, ModifierOp.Add, 0.05f)),
                Up("t0_heavy_coupling", "Heavy Coupling", "One more cargo slot, slightly slower.", 400d, 1d, 1, 600f, Mats((steel, 3L)),
                    P("t0_firebox"), "Loco Specialisation",
                    E(StatType.CargoSlots, ModifierOp.Add, 1f), E(StatType.Speed, ModifierOp.Multiply, 0.95f)),
            });
            s.Add(redTank);

            TechSlot switcher = Slot(m, "endurance_switcher", "self_sustaining", 0, start: true);
            switcher.upgrades.Add(Up("ss_oil_bath", "Oil-Bath Bearings", "Even less wear per rank.", 200d, 1.6d, 3, 300f, Mats((gears, 1L)), null, null,
                E(StatType.MaintenanceRate, ModifierOp.Multiply, 0.93f)));
            s.Add(switcher);

            // Tier 1 — Iron Works. Iron Mare replaces the old "Tier 1 Blueprint" capstone.
            TechSlot ironMare = Slot(m, "iron_mare", "standard", 1, 1500d, 1200f, Mats((steel, 6L), (gears, 4L)), P("red_tank_engine"));
            ironMare.requirements.Add(ReqModelLevel(Get(m, "red_tank_engine"), 6, "Red Tank Engine at its Lv.6 cap"));
            ironMare.legacyNodeIds.Add("t0_capstone");
            ironMare.description = "The first Iron Works locomotive. Its research also opens the Iron Works wagons on the other tabs.";
            ironMare.upgrades.AddRange(new[]
            {
                Up("t1_superheater", "Superheater", "More speed per rank.", 900d, 1.6d, 3, 900f, Mats((steel, 2L)), null, null,
                    E(StatType.Speed, ModifierOp.Multiply, 1.05f)),
                Up("t1_express", "Express Drivers", "Much faster, one fewer cargo slot.", 2500d, 1d, 1, 1800f, Mats((steel, 4L), (gears, 2L)),
                    P("t1_superheater"), "Iron Specialisation",
                    E(StatType.Speed, ModifierOp.Multiply, 1.12f), E(StatType.CargoSlots, ModifierOp.Add, -1f)),
                Up("t1_heavy", "Heavy Hauler Frame", "Two more cargo slots, slower.", 2500d, 1d, 1, 1800f, Mats((steel, 6L)),
                    P("t1_superheater"), "Iron Specialisation",
                    E(StatType.CargoSlots, ModifierOp.Add, 2f), E(StatType.Speed, ModifierOp.Multiply, 0.92f)),
                Up("t1_rapid", "Rapid Transit Brakes", "Much quicker acceleration and braking.", 2500d, 1d, 1, 1800f, Mats((steel, 3L), (gears, 3L)),
                    P("t1_superheater"), "Iron Specialisation",
                    E(StatType.Acceleration, ModifierOp.Multiply, 1.5f)),
            });
            s.Add(ironMare);
            s.Add(Slot(m, "iron_comet", "express", 1, 2200d, 1500f, Mats((steel, 8L), (gears, 6L)), P("iron_mare")));
            s.Add(Slot(m, "iron_ox", "heavy", 1, 2200d, 1500f, Mats((steel, 12L)), P("iron_mare")));

            TechSlot telegraph = Milestone("rail_telegraph", "Rail Telegraph", "long_runner", 1, 3000d, 2400f, Mats((gears, 8L)), P("iron_mare"),
                "Dispatchers wire ahead: +1 research slot (two things researched at once becomes three).");
            telegraph.grantsResearchSlots = 1;
            s.Add(telegraph);

            // Tier 2 — Steel Age. Pacer / Sprinter are an exclusive choice.
            TechSlot duke = Slot(m, "steel_duke", "standard", 2, 6000d, 3600f, Mats((steel, 18L), (gears, 10L)), P("iron_mare"));
            s.Add(duke);
            TechSlot arrow = Slot(m, "steel_arrow", "express", 2, 8000d, 4200f, Mats((steel, 16L), (gears, 14L)), P("iron_comet", "steel_duke"));
            arrow.requirements.Add(new TechRequirement { type = TechRequirementType.UpgradeResearched, text = "t1_express", intValue = 1 });
            arrow.upgrades.Add(Up("sa_streamlining", "Streamlined Shell", "+speed per rank.", 4000d, 1.5d, 3, 2400f, Mats((steel, 4L)), null, null,
                E(StatType.Speed, ModifierOp.Multiply, 1.05f)));
            s.Add(arrow);
            TechSlot titan = Slot(m, "steel_titan", "heavy", 2, 8000d, 4200f, Mats((steel, 26L)), P("iron_ox"));
            titan.requirements.Add(new TechRequirement { type = TechRequirementType.ModelOwned, model = Get(m, "iron_hopper"), intValue = 3 });
            s.Add(titan);
            TechSlot pacer = Slot(m, "steel_pacer", "long_runner", 2, 7500d, 4200f, Mats((steel, 18L), (gears, 12L)), null);
            pacer.anyOfPrerequisites.AddRange(P("steel_duke", "iron_comet"));
            pacer.exclusiveGroup = "steel_doctrine";
            pacer.description = "Doctrine choice: Pacer (long hauls) OR Sprinter (short hops). Researching one locks the other.";
            pacer.upgrades.Add(Up("sp_long_tender", "Long-Haul Tender", "More speed, but 5% longer stops.", 3500d, 1.6d, 3, 2400f, Mats((lumber, 4L)), null, null,
                E(StatType.Speed, ModifierOp.Multiply, 1.04f), E(StatType.StopPenalty, ModifierOp.Multiply, 1.05f)));
            s.Add(pacer);
            TechSlot sprinter = Slot(m, "steel_sprinter", "rapid", 2, 7500d, 4200f, Mats((steel, 14L), (gears, 16L)), null);
            sprinter.anyOfPrerequisites.AddRange(P("steel_duke", "iron_comet"));
            sprinter.exclusiveGroup = "steel_doctrine";
            sprinter.reveal = TechReveal.Silhouette;
            sprinter.description = pacer.description;
            s.Add(sprinter);

            // Era gate: Diesel Engines (drawn in the era header).
            TechSlot diesel = Milestone(DieselGate, "Diesel Engines", "standard", 3, 25000d, 7200f, Mats((steel, 30L), (gears, 24L)), P("steel_duke"),
                "Opens the Diesel era on every tab. +1 research slot.");
            diesel.requirements.Add(new TechRequirement { type = TechRequirementType.WelfareLevel, intValue = 3 });
            diesel.grantsResearchSlots = 1;
            s.Add(diesel);

            // Tier 3 — Diesel.
            TechSlot workhorse = Slot(m, "diesel_workhorse", "standard", 3, 20000d, 7200f, Mats((steel, 30L), (gears, 20L)), P("steel_duke"));
            workhorse.upgrades.AddRange(new[]
            {
                Up("dw_turbo", "Turbocharger", "Speed per rank. Needs a Workhorse at Lv.4.", 9000d, 1.5d, 3, 3600f, Mats((gears, 6L)), null, null,
                    E(StatType.Speed, ModifierOp.Multiply, 1.05f)),
                Up("dw_dynamic_brakes", "Dynamic Brakes", "Less wear from braking.", 12000d, 1d, 1, 5400f, Mats((steel, 8L), (gears, 8L)),
                    P("dw_turbo"), "Diesel Tuning", E(StatType.MaintenanceRate, ModifierOp.Multiply, 0.80f)),
                Up("dw_twin_engine", "Twin Engines", "More pulling power: +1 passenger and +1 cargo slot.", 12000d, 1d, 1, 5400f, Mats((steel, 14L)),
                    P("dw_turbo"), "Diesel Tuning", E(StatType.PassengerSlots, ModifierOp.Add, 1f), E(StatType.CargoSlots, ModifierOp.Add, 1f)),
            });
            workhorse.upgrades[0].requiredModelLevel = 4;
            s.Add(workhorse);
            s.Add(Slot(m, "diesel_bullet", "express", 3, 26000d, 9000f, Mats((steel, 26L), (gears, 30L)), P("steel_arrow")));
            s.Add(Slot(m, "diesel_mule", "heavy", 3, 26000d, 9000f, Mats((steel, 44L)), P("steel_titan")));
            TechSlot ranger = Slot(m, "diesel_ranger", "long_runner", 3, 24000d, 9000f, Mats((steel, 30L), (gears, 24L)), null);
            ranger.anyOfPrerequisites.AddRange(P("steel_pacer", "steel_duke"));
            s.Add(ranger);
            TechSlot eco = Slot(m, "eco_shunter", "self_sustaining", 3, 18000d, 7200f, Mats((steel, 20L), (lumber, 12L)), P("endurance_switcher"));
            eco.reveal = TechReveal.Silhouette;
            s.Add(eco);

            // Era gate: Electrification.
            TechSlot electric = Milestone(ElectricGate, "Electrification", "standard", 4, 120000d, 21600f, Mats((steel, 80L), (gears, 60L)), P("diesel_workhorse"),
                "Overhead wires over the network. Opens the Electric era. +1 train line.");
            electric.requirements.Add(new TechRequirement { type = TechRequirementType.RailLevel, intValue = 3 });
            electric.requirements.Add(new TechRequirement { type = TechRequirementType.TrainLines, intValue = 3 });
            electric.requirements.Add(new TechRequirement { type = TechRequirementType.LifetimeEarnings, moneyValue = 250000d });
            electric.grantsTrainLines = 1;
            s.Add(electric);

            // Tier 4 — Electric.
            TechSlot ee = Slot(m, "electric_express", "express", 4, 90000d, 21600f, Mats((steel, 50L), (gears, 60L)), P("diesel_bullet"));
            ee.obsoletes.Add("iron_comet");
            ee.description = "Obsoletes the Iron Comet: once researched, no new Iron Comet lines (running ones keep going).";
            s.Add(ee);
            s.Add(Slot(m, "electric_freighter", "heavy", 4, 90000d, 21600f, Mats((steel, 90L)), P("diesel_mule")));
            TechSlot metro = Slot(m, "metro_sprinter", "rapid", 4, 80000d, 18000f, Mats((steel, 40L), (gears, 50L)), null);
            metro.anyOfPrerequisites.AddRange(P("steel_sprinter", "diesel_workhorse"));
            s.Add(metro);
            TechSlot solar = Slot(m, "solar_runner", "self_sustaining", 4, 70000d, 18000f, Mats((steel, 40L), (lumber, 30L)), P("eco_shunter"));
            solar.reveal = TechReveal.Hidden;
            s.Add(solar);
            return s;
        }

        // ------------------------------------------------------------------ Passenger slots

        private static List<TechSlot> PassengerSlots(Dictionary<string, GameDefinition> m)
        {
            List<TechSlot> s = new List<TechSlot>();
            TechSlot coach = Slot(m, "passenger_coach", "coach", 0, start: true);
            coach.upgrades.AddRange(new[]
            {
                Up("t0_seats", "Fold-down Seats", "More seats per rank.", 120d, 1.6d, 3, 180f, Mats((gears, 1L)), null, null,
                    E(StatType.PassengerCapacity, ModifierOp.Multiply, 1.08f)),
                Up("t0_benches", "Commuter Benches", "Lots more seats, a bit less comfort.", 350d, 1d, 1, 600f, Mats((gears, 2L)),
                    P("t0_seats"), "Passenger Service",
                    E(StatType.PassengerCapacity, ModifierOp.Multiply, 1.12f), E(StatType.Comfort, ModifierOp.Multiply, 0.92f)),
                Up("t0_velvet", "Velvet Upholstery", "More comfort for luxury-loving towns.", 350d, 1d, 1, 600f, Mats((gears, 2L)),
                    P("t0_seats"), "Passenger Service", E(StatType.Comfort, ModifierOp.Multiply, 1.15f)),
                Up("t0_ticket_office", "Ticket Office", "+5% income for trains with this wagon.", 600d, 1d, 1, 900f, Mats((gears, 3L)),
                    P(TechTreeDef.LinePrefix + "Passenger Service"), null, E(StatType.MoneyMultiplier, ModifierOp.Multiply, 1.05f)),
            });
            s.Add(coach);
            s.Add(Slot(m, "luxury_parlor", "parlor", 0, start: true));

            TechSlot ironCoach = Slot(m, "iron_coach", "coach", 1, 900d, 900f, Mats((gears, 4L)), P("passenger_coach"));
            ironCoach.requirements.Add(ReqSlot("iron_mare"));
            ironCoach.legacyNodeIds.Add("t0_capstone");
            ironCoach.upgrades.AddRange(new[]
            {
                Up("t1_aisles", "Wide Aisles", "More seats per rank.", 700d, 1.6d, 3, 900f, Mats((gears, 2L)), null, null,
                    E(StatType.PassengerCapacity, ModifierOp.Multiply, 1.08f)),
                Up("t1_sleepers", "Sleeper Berths", "Much more comfort.", 2000d, 1d, 1, 1800f, Mats((gears, 4L)), P("t1_aisles"), "Iron Passenger Line",
                    E(StatType.Comfort, ModifierOp.Multiply, 1.25f)),
                Up("t1_dining", "Dining Salon Service", "+8% income for trains with this wagon.", 2000d, 1d, 1, 1800f, Mats((gears, 4L)), P("t1_aisles"), "Iron Passenger Line",
                    E(StatType.MoneyMultiplier, ModifierOp.Multiply, 1.08f)),
            });
            s.Add(ironCoach);
            TechSlot ironParlor = Slot(m, "iron_parlor", "parlor", 1, 1100d, 900f, Mats((gears, 6L)), P("luxury_parlor"));
            ironParlor.requirements.Add(ReqSlot("iron_mare"));
            s.Add(ironParlor);
            s.Add(Slot(m, "night_sleeper", "sleeper", 1, 1400d, 1200f, Mats((gears, 6L), (lumber, 4L)), P("iron_coach")));

            TechSlot commuter = Slot(m, "steel_commuter", "coach", 2, 4000d, 3000f, Mats((steel, 6L), (gears, 8L)), P("iron_coach"));
            commuter.requirements.Add(ReqSlot("steel_duke"));
            s.Add(commuter);
            TechSlot dining = Slot(m, "dining_car", "dining", 2, 5000d, 3600f, Mats((gears, 10L), (lumber, 6L)), null);
            dining.anyOfPrerequisites.AddRange(P("iron_parlor", "night_sleeper"));
            dining.description = "Special: a diner for luxury lines. Few seats; its upgrades raise the income of the whole train.";
            dining.upgrades.AddRange(new[]
            {
                Up("dc_chefs_menu", "Chef's Menu", "+4% income per rank for trains with a Dining Car.", 3000d, 1.6d, 3, 2400f, Mats((gears, 3L)), null, null,
                    E(StatType.MoneyMultiplier, ModifierOp.Multiply, 1.04f)),
                Up("dc_wine_cellar", "Wine Cellar", "More comfort in the Dining Car. Needs one at Lv.5.", 6000d, 1d, 1, 3600f, Mats((lumber, 8L)),
                    P("dc_chefs_menu"), null, E(StatType.Comfort, ModifierOp.Multiply, 1.20f)),
            });
            dining.upgrades[1].requiredModelLevel = 5;
            s.Add(dining);
            s.Add(Slot(m, "steel_sleeper", "sleeper", 2, 4500d, 3000f, Mats((steel, 6L), (gears, 8L)), P("night_sleeper")));
            TechSlot obs = Slot(m, "observation_car", "tourist", 2, 4200d, 3000f, Mats((gears, 6L), (lumber, 8L)), null);
            obs.anyOfPrerequisites.AddRange(P("iron_coach", "iron_parlor", "picnic_coach"));
            obs.requirements.Add(new TechRequirement { type = TechRequirementType.WelfareLevel, intValue = 2 });
            s.Add(obs);

            s.AddRange(Phase7PassengerSlots(m));
            s.Add(Slot(m, "diesel_coach", "coach", 3, 15000d, 7200f, Mats((steel, 14L), (gears, 14L)), P("steel_commuter")));
            s.Add(Slot(m, "grand_parlor", "parlor", 3, 18000d, 7200f, Mats((gears, 20L), (lumber, 10L)), P("iron_parlor")));
            s.Add(Slot(m, "diesel_sleeper", "sleeper", 3, 17000d, 7200f, Mats((steel, 12L), (gears, 16L)), P("steel_sleeper")));
            TechSlot dome = Slot(m, "panorama_dome", "tourist", 3, 16000d, 7200f, Mats((gears, 14L), (lumber, 14L)), P("observation_car"));
            dome.reveal = TechReveal.Silhouette;
            s.Add(dome);

            s.Add(Slot(m, "electric_commuter", "coach", 4, 60000d, 14400f, Mats((steel, 30L), (gears, 30L)), P("diesel_coach")));
            TechSlot royal = Slot(m, "royal_dining", "dining", 4, 75000d, 18000f, Mats((gears, 40L), (lumber, 30L)), P("dining_car", "grand_parlor"));
            QuestDef grand = AssetDatabase.LoadAssetAtPath<QuestDef>(DataRoot + "/Quests/Quest_SummitGrandOpening.asset");
            if (grand != null) royal.requirements.Add(new TechRequirement { type = TechRequirementType.QuestCompleted, quest = grand });
            royal.reveal = TechReveal.Silhouette;
            s.Add(royal);
            s.Add(Slot(m, "skyline_tourist", "tourist", 4, 65000d, 14400f, Mats((gears, 30L), (lumber, 30L)), P("panorama_dome")));
            return s;
        }

        // ------------------------------------------------------------------ Cargo slots

        private static List<TechSlot> CargoSlots(Dictionary<string, GameDefinition> m)
        {
            List<TechSlot> s = new List<TechSlot>();
            TechSlot boxcar = Slot(m, "timber_boxcar", "boxcar", 0, start: true);
            boxcar.upgrades.AddRange(new[]
            {
                Up("t0_racks", "Reinforced Racks", "More cargo per rank.", 120d, 1.6d, 3, 180f, Mats((steel, 1L)), null, null,
                    E(StatType.CargoWeightCapacity, ModifierOp.Multiply, 1.10f)),
                Up("t0_bulk", "Bulk Loading", "Even more cargo room.", 350d, 1d, 1, 600f, Mats((steel, 2L)), P("t0_racks"), "Freight Contracts",
                    E(StatType.CargoWeightCapacity, ModifierOp.Multiply, 1.15f)),
                Up("t0_express_freight", "Express Freight", "More passive income.", 350d, 1d, 1, 600f, Mats((steel, 2L)), P("t0_racks"), "Freight Contracts",
                    E(StatType.PassiveIncome, ModifierOp.Multiply, 1.30f)),
                Up("t0_supply_deals", "Town Supply Deals", "Deliveries raise welfare faster.", 600d, 1d, 1, 900f, Mats((steel, 3L)),
                    P(TechTreeDef.LinePrefix + "Freight Contracts"), null, E(StatType.WelfareRate, ModifierOp.Multiply, 1.10f)),
            });
            s.Add(boxcar);

            TechSlot hopper = Slot(m, "iron_hopper", "boxcar", 1, 900d, 900f, Mats((steel, 4L)), P("timber_boxcar"));
            hopper.requirements.Add(ReqSlot("iron_mare"));
            hopper.legacyNodeIds.Add("t0_capstone");
            hopper.upgrades.AddRange(new[]
            {
                Up("t1_hoppers", "Steel Hoppers", "More cargo per rank.", 700d, 1.6d, 3, 900f, Mats((steel, 2L)), null, null,
                    E(StatType.CargoWeightCapacity, ModifierOp.Multiply, 1.10f)),
                Up("t1_ore", "Ore Contracts", "Deliveries raise welfare much faster.", 2000d, 1d, 1, 1800f, Mats((steel, 4L)), P("t1_hoppers"), "Iron Freight Line",
                    E(StatType.WelfareRate, ModifierOp.Multiply, 1.20f)),
                Up("t1_bulk", "Bulk Freight", "Much more cargo room.", 2000d, 1d, 1, 1800f, Mats((steel, 4L)), P("t1_hoppers"), "Iron Freight Line",
                    E(StatType.CargoWeightCapacity, ModifierOp.Multiply, 1.20f)),
            });
            s.Add(hopper);
            TechSlot flat = Slot(m, "iron_flatbed", "flatbed", 1, 1200d, 1200f, Mats((steel, 8L)), P("timber_boxcar"));
            flat.requirements.Add(ReqSlot("iron_ox"));
            s.Add(flat);

            TechSlot steelBox = Slot(m, "steel_boxcar", "boxcar", 2, 4000d, 3000f, Mats((steel, 12L)), P("iron_hopper"));
            steelBox.requirements.Add(ReqSlot("steel_duke"));
            s.Add(steelBox);
            s.Add(Slot(m, "steel_flatbed", "flatbed", 2, 4500d, 3000f, Mats((steel, 16L)), P("iron_flatbed")));
            s.Add(Slot(m, "oil_tanker", "tanker", 2, 5000d, 3600f, Mats((steel, 14L), (gears, 6L)), P("iron_hopper")));
            TechSlot strongbox = Slot(m, "strongbox_car", "vault", 2, 6000d, 3600f, Mats((steel, 18L), (gears, 8L)), null);
            strongbox.anyOfPrerequisites.AddRange(P("iron_hopper", "iron_flatbed"));
            strongbox.requirements.Add(new TechRequirement { type = TechRequirementType.LifetimeEarnings, moneyValue = 50000d });
            s.Add(strongbox);

            s.AddRange(Phase7CargoSlots(m));
            s.Add(Slot(m, "diesel_boxcar", "boxcar", 3, 15000d, 7200f, Mats((steel, 30L)), P("steel_boxcar")));
            s.Add(Slot(m, "chem_tanker", "tanker", 3, 18000d, 7200f, Mats((steel, 26L), (gears, 12L)), P("oil_tanker")));
            s.Add(Slot(m, "armored_vault", "vault", 3, 22000d, 9000f, Mats((steel, 36L), (gears, 16L)), P("strongbox_car")));
            TechSlot workshop = Slot(m, "workshop_car", "crafting", 3, 20000d, 9000f, Mats((steel, 20L), (gears, 20L)), P("steel_boxcar", "oil_tanker"));
            workshop.reveal = TechReveal.Silhouette;
            workshop.description = "Special: a rolling workshop. Turns resources into parts on the move (feature hook: WagonKind.Crafting).";
            s.Add(workshop);

            s.Add(Slot(m, "electric_boxcar", "boxcar", 4, 60000d, 14400f, Mats((steel, 60L)), P("diesel_boxcar")));
            s.Add(Slot(m, "mega_flatbed", "flatbed", 4, 65000d, 14400f, Mats((steel, 80L)), P("steel_flatbed")));
            TechSlot bullion = Slot(m, "bullion_vault", "vault", 4, 90000d, 18000f, Mats((steel, 60L), (gears, 40L)), P("armored_vault"));
            bullion.reveal = TechReveal.Silhouette;
            s.Add(bullion);
            return s;
        }

        // ------------------------------------------------------------------ Phase 7 slots

        private static List<TechSlot> Phase7PassengerSlots(Dictionary<string, GameDefinition> m)
        {
            TechSlot picnic = Slot(m, "picnic_coach", "tourist", 1, 900d, 900f, Mats((gears, 4L)), P("passenger_coach"));
            picnic.description = "Tourist coach: its seats earn much more on scenic legs (Lakeside ↔ Watchtower, the Summit line).";
            return new List<TechSlot> { picnic };
        }

        private static List<TechSlot> Phase7CargoSlots(Dictionary<string, GameDefinition> m)
        {
            TechSlot brake = Slot(m, "brake_van", "crew", 0, 250d, 300f, Mats((steel, 2L)), P("timber_boxcar"));
            brake.description = "Special: a caboose for any train. More Conductor XP per trip and a little less wear; uses any free slot.";
            TechSlot water = Slot(m, "water_tanker", "tanker", 1, 1000d, 900f, Mats((steel, 4L)), P("timber_boxcar"));
            water.description = "Tanker: its deliveries make towns grow (welfare) faster.";
            TechSlot tinker = Slot(m, "tinker_wagon", "crafting", 1, 1200d, 1200f, Mats((steel, 6L), (gears, 2L)), P("timber_boxcar"));
            tinker.description = "Special: turns Scrap Steel from Universal Storage into Brass Gears while the train travels.";
            return new List<TechSlot> { brake, water, tinker };
        }

        /// <summary>
        /// Adds the Phase 7 slots (and the Crew lane) to trees that were built before Phase 7. Idempotent; the
        /// player's research progress is kept (slot ids are stable).
        /// </summary>
        private static void EnsurePhase7Slots(Dictionary<string, GameDefinition> m)
        {
            AddMissingSlots(PassengerTreePath, Phase7PassengerSlots(m), null);
            AddMissingSlots(CargoTreePath, Phase7CargoSlots(m), CrewLane());

            TechTreeDef passenger = AssetDatabase.LoadAssetAtPath<TechTreeDef>(PassengerTreePath);
            if (passenger != null)
                foreach (TechSlot slot in passenger.Slots)
                    if (slot != null && slot.id == "observation_car" && !slot.anyOfPrerequisites.Contains("picnic_coach"))
                    {
                        slot.anyOfPrerequisites.Add("picnic_coach");
                        EditorUtility.SetDirty(passenger);
                    }
        }

        private static void AddMissingSlots(string treePath, List<TechSlot> slots, TechLane lane)
        {
            TechTreeDef tree = AssetDatabase.LoadAssetAtPath<TechTreeDef>(treePath);
            if (tree == null || tree.IsLegacyFormat) return;
            bool changed = false;
            if (lane != null)
            {
                bool hasLane = false;
                foreach (TechLane l in tree.Lanes) if (l != null && l.id == lane.id) hasLane = true;
                if (!hasLane)
                {
                    List<TechLane> lanes = new List<TechLane>(tree.Lanes) { lane };
                    tree.SetContent(tree.Tab, lanes, new List<TechTierRow>(tree.Tiers), new List<TechEra>(tree.Eras),
                        new List<TechSlot>(tree.Slots), tree.TabOrder);
                    changed = true;
                }
            }
            foreach (TechSlot slot in slots)
            {
                if (slot == null || slot.item == null) continue;
                bool exists = false;
                foreach (TechSlot s in tree.Slots) if (s != null && s.id == slot.id) exists = true;
                if (exists) continue;
                tree.AddSlot(slot);
                changed = true;
            }
            if (changed) EditorUtility.SetDirty(tree);
        }

        // ------------------------------------------------------------------ Models

        private struct LocoSpec
        {
            public string File, Id, Name, Desc, Sprite;
            public int Tier, P, C, LevelCap;
            public LocomotiveRole Role;
            public float Speed, Accel, Floor, Maint;
            public double Money;
            public long Steel, Gears;
            public WagonKind[] Allowed;
        }

        private struct WagonSpec
        {
            public string File, Id, Name, Desc, Sprite;
            public int Tier;
            public WagonCategory Category;
            public WagonKind Kind;
            public float Capacity, Comfort;
            public double Passive, Money;
            public long Steel, Gears;
        }

        private static readonly WagonKind[] ExpressKinds =
            { WagonKind.Standard, WagonKind.Coach, WagonKind.Luxury, WagonKind.Sleeper, WagonKind.DiningSalon, WagonKind.Tourist, WagonKind.Vault };
        private static readonly WagonKind[] MetroKinds = { WagonKind.Standard, WagonKind.Coach };

        private static LocoSpec L(string file, string id, string name, int tier, LocomotiveRole role, float speed, float accel, int p, int c,
            float floor, float maint, double money, long st, long ge, string desc, WagonKind[] allowed = null, int levelCap = 0, string sprite = SprLoco) =>
            new LocoSpec { File = file, Id = id, Name = name, Tier = tier, Role = role, Speed = speed, Accel = accel, P = p, C = c, Floor = floor,
                Maint = maint, Money = money, Steel = st, Gears = ge, Desc = desc, Allowed = allowed, LevelCap = levelCap, Sprite = sprite };

        private static WagonSpec W(string file, string id, string name, int tier, WagonCategory cat, WagonKind kind, float cap, float comfort,
            double passive, double money, long st, long ge, string desc, string sprite) =>
            new WagonSpec { File = file, Id = id, Name = name, Tier = tier, Category = cat, Kind = kind, Capacity = cap, Comfort = comfort,
                Passive = passive, Money = money, Steel = st, Gears = ge, Desc = desc, Sprite = sprite };

        private static Dictionary<string, GameDefinition> EnsureModels(TrainSetDef[] sets, bool overwrite)
        {
            Dictionary<string, GameDefinition> map = new Dictionary<string, GameDefinition>();
            // Starters (created by ProjectTools) — only looked up here.
            Add(map, AssetDatabase.LoadAssetAtPath<LocomotiveDef>(DataRoot + "/Locomotives/Loco_RedTankEngine.asset"));
            Add(map, AssetDatabase.LoadAssetAtPath<LocomotiveDef>(DataRoot + "/Locomotives/Loco_EnduranceSwitcher.asset"));
            Add(map, AssetDatabase.LoadAssetAtPath<WagonDef>(DataRoot + "/Wagons/Wagon_PassengerCoach.asset"));
            Add(map, AssetDatabase.LoadAssetAtPath<WagonDef>(DataRoot + "/Wagons/Wagon_LuxuryParlor.asset"));
            Add(map, AssetDatabase.LoadAssetAtPath<WagonDef>(DataRoot + "/Wagons/Wagon_TimberBoxcar.asset"));

            LocoSpec[] locos =
            {
                L("Loco_IronMare", "iron_mare", "Iron Mare", 1, LocomotiveRole.Standard, 18f, 10f, 3, 2, 0.45f, 1f, 1500d, 10, 6,
                    "Tier 1 workhorse: faster, more slots, sturdier boiler."),
                L("Loco_IronComet", "iron_comet", "Iron Comet", 1, LocomotiveRole.Express, 21f, 11f, 2, 1, 0.40f, 1.15f, 2200d, 12, 8,
                    "Tier 1 express. Can't pull flatbeds or tankers.", ExpressKinds),
                L("Loco_IronOx", "iron_ox", "Iron Ox", 1, LocomotiveRole.HeavyHauler, 14f, 8f, 1, 4, 0.45f, 1f, 2200d, 16, 4,
                    "Tier 1 heavy hauler: four cargo slots."),
                L("Loco_SteelDuke", "steel_duke", "Steel Duke", 2, LocomotiveRole.Standard, 20f, 12f, 4, 2, 0.45f, 1f, 6000d, 20, 12,
                    "Tier 2 all-rounder."),
                L("Loco_SteelArrow", "steel_arrow", "Steel Arrow", 2, LocomotiveRole.Express, 26f, 14f, 3, 1, 0.40f, 1.2f, 8000d, 18, 14,
                    "Tier 2 express.", ExpressKinds),
                L("Loco_SteelTitan", "steel_titan", "Steel Titan", 2, LocomotiveRole.HeavyHauler, 17f, 9f, 1, 6, 0.50f, 1.1f, 8000d, 28, 8,
                    "Tier 2 heavy hauler: six cargo slots."),
                L("Loco_SteelPacer", "steel_pacer", "Steel Pacer", 2, LocomotiveRole.LongRunner, 22f, 10f, 3, 2, 0.45f, 0.9f, 7500d, 20, 12,
                    "Tier 2 long runner. Levels to 12 (above the Steel Age cap of 10).", null, 12),
                L("Loco_SteelSprinter", "steel_sprinter", "Steel Sprinter", 2, LocomotiveRole.RapidTransit, 19f, 20f, 4, 1, 0.40f, 1f, 7500d, 16, 16,
                    "Tier 2 rapid transit: very quick off the mark.", null, 0, SprLocoSmall),
                L("Loco_DieselWorkhorse", "diesel_workhorse", "Diesel Workhorse", 3, LocomotiveRole.Standard, 26f, 15f, 5, 3, 0.50f, 0.9f, 20000d, 30, 20,
                    "Tier 3 all-rounder."),
                L("Loco_DieselBullet", "diesel_bullet", "Diesel Bullet", 3, LocomotiveRole.Express, 34f, 18f, 4, 1, 0.40f, 1.2f, 26000d, 26, 30,
                    "Tier 3 express.", ExpressKinds),
                L("Loco_DieselMule", "diesel_mule", "Diesel Mule", 3, LocomotiveRole.HeavyHauler, 22f, 12f, 2, 7, 0.50f, 1.1f, 26000d, 44, 12,
                    "Tier 3 heavy hauler: seven cargo slots."),
                L("Loco_DieselRanger", "diesel_ranger", "Diesel Ranger", 3, LocomotiveRole.LongRunner, 29f, 14f, 4, 3, 0.45f, 0.9f, 24000d, 30, 24,
                    "Tier 3 long runner."),
                L("Loco_EcoShunter", "eco_shunter", "Eco Shunter", 3, LocomotiveRole.SelfSustaining, 21f, 13f, 3, 2, 0.55f, 0.4f, 18000d, 20, 12,
                    "Tier 3 self-sustaining: barely wears.", null, 0, SprLocoSmall),
                L("Loco_ElectricExpress", "electric_express", "Electric Express", 4, LocomotiveRole.Express, 44f, 24f, 5, 1, 0.40f, 1.2f, 90000d, 50, 60,
                    "Tier 4 express.", ExpressKinds),
                L("Loco_ElectricFreighter", "electric_freighter", "Electric Freighter", 4, LocomotiveRole.HeavyHauler, 30f, 16f, 2, 9, 0.50f, 1.1f, 90000d, 90, 30,
                    "Tier 4 heavy hauler: nine cargo slots."),
                L("Loco_MetroSprinter", "metro_sprinter", "Metro Sprinter", 4, LocomotiveRole.RapidTransit, 32f, 34f, 7, 0, 0.45f, 1f, 80000d, 40, 50,
                    "Tier 4 metro: seven coach slots, no cargo. Pulls only coaches and standard wagons.", MetroKinds, 0, SprLocoSmall),
                L("Loco_SolarRunner", "solar_runner", "Solar Runner", 4, LocomotiveRole.SelfSustaining, 30f, 16f, 4, 3, 0.60f, 0.25f, 70000d, 40, 30,
                    "Tier 4 self-sustaining: almost no maintenance.", null, 0, SprLocoSmall),
            };
            foreach (LocoSpec spec in locos) Add(map, MakeLoco(spec, sets, overwrite));

            WagonSpec[] wagons =
            {
                // Passenger
                W("Wagon_IronCoach", "iron_coach", "Iron Coach", 1, WagonCategory.Passenger, WagonKind.Coach, 20f, 1.1f, 0d, 260d, 0, 3, "Tier 1 coach: many more seats.", SprCoach),
                W("Wagon_IronParlor", "iron_parlor", "Iron Parlor", 1, WagonCategory.Passenger, WagonKind.Luxury, 9f, 2.7f, 0d, 320d, 0, 5, "Tier 1 parlor: high comfort.", SprParlor),
                W("Wagon_NightSleeper", "night_sleeper", "Night Sleeper", 1, WagonCategory.Passenger, WagonKind.Sleeper, 10f, 1.8f, 0d, 360d, 1, 4, "Long rides pay more.", SprParlor),
                W("Wagon_SteelCommuter", "steel_commuter", "Steel Commuter", 2, WagonCategory.Passenger, WagonKind.Coach, 28f, 1.0f, 0d, 900d, 3, 4, "Tier 2 coach.", SprCoach),
                W("Wagon_DiningCar", "dining_car", "Dining Car", 2, WagonCategory.Passenger, WagonKind.DiningSalon, 4f, 1.6f, 0d, 1200d, 2, 8, "Special for luxury lines: multiplies money per passenger.", SprParlor),
                W("Wagon_SteelSleeper", "steel_sleeper", "Steel Sleeper", 2, WagonCategory.Passenger, WagonKind.Sleeper, 14f, 2.1f, 0d, 1100d, 3, 6, "Tier 2 sleeper.", SprParlor),
                W("Wagon_ObservationCar", "observation_car", "Observation Car", 2, WagonCategory.Passenger, WagonKind.Tourist, 12f, 1.6f, 0d, 1000d, 2, 6, "Scenic routes pay more.", SprCoach),
                W("Wagon_PicnicCoach", "picnic_coach", "Picnic Coach", 1, WagonCategory.Passenger, WagonKind.Tourist, 14f, 1.3f, 0d, 300d, 0, 3,
                    "Open-sided tourist coach: scenic legs pay much more.", SprCoach),
                W("Wagon_DieselCoach", "diesel_coach", "Diesel-Era Coach", 3, WagonCategory.Passenger, WagonKind.Coach, 36f, 1.0f, 0d, 3500d, 8, 8, "Tier 3 coach.", SprCoach),
                W("Wagon_GrandParlor", "grand_parlor", "Grand Parlor", 3, WagonCategory.Passenger, WagonKind.Luxury, 12f, 3.2f, 0d, 4200d, 4, 14, "Tier 3 parlor.", SprParlor),
                W("Wagon_DieselSleeper", "diesel_sleeper", "Couchette Sleeper", 3, WagonCategory.Passenger, WagonKind.Sleeper, 18f, 2.4f, 0d, 4000d, 6, 10, "Tier 3 sleeper.", SprParlor),
                W("Wagon_PanoramaDome", "panorama_dome", "Panorama Dome", 3, WagonCategory.Passenger, WagonKind.Tourist, 18f, 1.9f, 0d, 3800d, 4, 10, "Glass roof for scenic routes.", SprCoach),
                W("Wagon_ElectricCommuter", "electric_commuter", "Electric Commuter", 4, WagonCategory.Passenger, WagonKind.Coach, 120f, 1.0f, 0d, 14000d, 16, 16, "Tier 4 coach.", SprCoach),
                W("Wagon_RoyalDining", "royal_dining", "Royal Dining Salon", 4, WagonCategory.Passenger, WagonKind.DiningSalon, 6f, 2.0f, 0d, 18000d, 10, 30, "The finest diner on rails.", SprParlor),
                W("Wagon_SkylineTourist", "skyline_tourist", "Skyline Tourist", 4, WagonCategory.Passenger, WagonKind.Tourist, 24f, 2.2f, 0d, 15000d, 12, 20, "Tier 4 tourist car.", SprCoach),
                // Cargo
                W("Wagon_IronHopper", "iron_hopper", "Iron Hopper", 1, WagonCategory.Cargo, WagonKind.Standard, 26f, 1f, 0.4d, 280d, 3, 0, "Tier 1 cargo: heavy loads, a little passive income.", SprBoxcar),
                W("Wagon_IronFlatbed", "iron_flatbed", "Iron Flatbed", 1, WagonCategory.Cargo, WagonKind.HeavyFlatbed, 34f, 1f, 0.2d, 340d, 5, 0, "Carries more, slows the train.", SprBoxcar),
                W("Wagon_SteelBoxcar", "steel_boxcar", "Steel Boxcar", 2, WagonCategory.Cargo, WagonKind.Standard, 36f, 1f, 0.6d, 900d, 8, 0, "Tier 2 boxcar.", SprBoxcar),
                W("Wagon_SteelFlatbed", "steel_flatbed", "Steel Flatbed", 2, WagonCategory.Cargo, WagonKind.HeavyFlatbed, 48f, 1f, 0.3d, 1000d, 10, 0, "Tier 2 flatbed.", SprBoxcar),
                W("Wagon_OilTanker", "oil_tanker", "Oil Tanker", 2, WagonCategory.Cargo, WagonKind.LiquidTanker, 30f, 1f, 0.8d, 1200d, 8, 4, "Liquids for region development.", SprBoxcar),
                W("Wagon_StrongboxCar", "strongbox_car", "Strongbox Car", 2, WagonCategory.Cargo, WagonKind.Vault, 16f, 1f, 2.0d, 1500d, 10, 6, "Valuables: high passive income.", SprBoxcar),
                W("Wagon_DieselBoxcar", "diesel_boxcar", "Diesel-Era Boxcar", 3, WagonCategory.Cargo, WagonKind.Standard, 50f, 1f, 1.0d, 3500d, 18, 0, "Tier 3 boxcar.", SprBoxcar),
                W("Wagon_ChemTanker", "chem_tanker", "Chemical Tanker", 3, WagonCategory.Cargo, WagonKind.LiquidTanker, 42f, 1f, 1.2d, 4200d, 16, 8, "Tier 3 tanker.", SprBoxcar),
                W("Wagon_ArmoredVault", "armored_vault", "Armored Vault", 3, WagonCategory.Cargo, WagonKind.Vault, 24f, 1f, 3.5d, 5000d, 22, 10, "Tier 3 vault.", SprBoxcar),
                W("Wagon_WorkshopCar", "workshop_car", "Workshop Car", 3, WagonCategory.Cargo, WagonKind.Crafting, 10f, 1f, 1.5d, 4500d, 14, 14, "Special: a rolling workshop.", SprBoxcar),
                // Phase 7: early special wagons (Tier 0-1) so Pine Valley has more than one way to build a train.
                W("Wagon_BrakeVan", "brake_van", "Brake Van", 0, WagonCategory.Special, WagonKind.Caboose, 0f, 1f, 0d, 180d, 1, 1,
                    "Crew van (caboose): more Conductor XP per trip, a little less wear. Fits any free slot.", SprBoxcar),
                W("Wagon_WaterTanker", "water_tanker", "Water Tanker", 1, WagonCategory.Cargo, WagonKind.LiquidTanker, 20f, 1f, 0.3d, 320d, 4, 1,
                    "Fresh water for growing towns: its deliveries raise welfare faster.", SprBoxcar),
                W("Wagon_TinkerWagon", "tinker_wagon", "Tinker Wagon", 1, WagonCategory.Cargo, WagonKind.Crafting, 8f, 1f, 0d, 420d, 4, 2,
                    "A tinker's bench on rails: turns Scrap Steel into Brass Gears while travelling.", SprBoxcar),
                W("Wagon_ElectricBoxcar", "electric_boxcar", "Electric-Era Boxcar", 4, WagonCategory.Cargo, WagonKind.Standard, 70f, 1f, 1.8d, 14000d, 36, 0, "Tier 4 boxcar.", SprBoxcar),
                W("Wagon_MegaFlatbed", "mega_flatbed", "Mega Flatbed", 4, WagonCategory.Cargo, WagonKind.HeavyFlatbed, 90f, 1f, 0.8d, 15000d, 44, 0, "Tier 4 flatbed.", SprBoxcar),
                W("Wagon_BullionVault", "bullion_vault", "Bullion Vault", 4, WagonCategory.Cargo, WagonKind.Vault, 34f, 1f, 6.0d, 18000d, 36, 24, "Tier 4 vault.", SprBoxcar),
            };
            foreach (WagonSpec spec in wagons) Add(map, MakeWagon(spec, sets, overwrite));
            return map;
        }

        private static LocomotiveDef MakeLoco(LocoSpec spec, TrainSetDef[] sets, bool overwrite)
        {
            int t = Mathf.Clamp(spec.Tier, 0, sets.Length - 1);
            return Create<LocomotiveDef>($"{DataRoot}/Locomotives/{spec.File}.asset", spec.Id, spec.Name, spec.Desc, overwrite, so =>
            {
                so.FindProperty("set").objectReferenceValue = sets[t];
                so.FindProperty("role").enumValueIndex = (int)spec.Role;
                so.FindProperty("baseSpeed").floatValue = spec.Speed;
                so.FindProperty("acceleration").floatValue = spec.Accel;
                so.FindProperty("wagonSlots").intValue = Mathf.Max(1, spec.P + spec.C);
                so.FindProperty("passengerSlots").intValue = spec.P;
                so.FindProperty("cargoSlots").intValue = spec.C;
                so.FindProperty("conditionFloor").floatValue = spec.Floor;
                so.FindProperty("maintenanceRate").floatValue = spec.Maint;
                so.FindProperty("supportedBiomes").intValue = (int)Biome.Temperate;
                so.FindProperty("craftMoney").doubleValue = spec.Money;
                so.FindProperty("craftMinWelfare").intValue = Mathf.Min(spec.Tier, 3);
                so.FindProperty("levelCapOverride").intValue = spec.LevelCap;
                SetKinds(so.FindProperty("allowedWagonKinds"), spec.Allowed);
                SetMaterials(so.FindProperty("craftMaterials"), (steel, spec.Steel), (gears, spec.Gears));
                double baseUp = spec.Money * 0.2d;
                SetCurve(so.FindProperty("upgradeCost"), baseUp, 1.28d, 1.3d, 3, (steel, 2L + spec.Tier * 2L));
            }, spec.Sprite, TierTint[t], new Vector2(132f, 76f));
        }

        private static WagonDef MakeWagon(WagonSpec spec, TrainSetDef[] sets, bool overwrite)
        {
            int t = Mathf.Clamp(spec.Tier, 0, sets.Length - 1);
            return Create<WagonDef>($"{DataRoot}/Wagons/{spec.File}.asset", spec.Id, spec.Name, spec.Desc, overwrite, so =>
            {
                so.FindProperty("set").objectReferenceValue = sets[t];
                so.FindProperty("category").enumValueIndex = (int)spec.Category;
                so.FindProperty("kind").enumValueIndex = (int)spec.Kind;
                so.FindProperty("capacity").floatValue = spec.Capacity;
                so.FindProperty("comfort").floatValue = spec.Comfort;
                so.FindProperty("passiveIncome").doubleValue = spec.Passive;
                so.FindProperty("craftMoney").doubleValue = spec.Money;
                SetMaterials(so.FindProperty("craftMaterials"), (steel, spec.Steel), (gears, spec.Gears));
                ResourceDef upMat = spec.Category == WagonCategory.Cargo ? steel : gears;
                SetCurve(so.FindProperty("upgradeCost"), spec.Money * 0.45d, 1.25d, 1.3d, 3, (upMat, 1L + spec.Tier));
            }, spec.Sprite, TierTint[t], new Vector2(120f, 64f));
        }

        private static TrainSetDef MakeSet(string file, string id, string name, int tier, int cap, string desc, bool overwrite) =>
            Create<TrainSetDef>($"{DataRoot}/Sets/{file}.asset", id, name, desc, overwrite, so =>
            {
                so.FindProperty("tier").intValue = tier;
                so.FindProperty("upgradeLimit").intValue = cap;
                so.FindProperty("unlockedAtStart").boolValue = false;
            });

        // ------------------------------------------------------------------ Trees

        private static void BuildTree(string path, string id, string name, string desc, TechTab tab, int order, TrainSetDef[] sets,
            List<TechLane> lanes, List<TechEra> eras, List<TechSlot> slots, bool overwrite)
        {
            TechTreeDef existing = AssetDatabase.LoadAssetAtPath<TechTreeDef>(path);
            if (existing != null && !overwrite && !existing.IsLegacyFormat && existing.Slots.Count > 0) return;

            TechTreeDef tree = Create<TechTreeDef>(path, id, name, desc, true, null);
            List<TechTierRow> rows = new List<TechTierRow>();
            for (int i = 0; i < sets.Length; i++)
                rows.Add(new TechTierRow { tier = i, label = $"T{i}\n{(sets[i] != null ? sets[i].DisplayName.Replace(" Set", "") : "")}", set = sets[i] });
            tree.SetContent(tab, lanes, rows, eras, slots, order);
            tree.ClearLegacy();
            EditorUtility.SetDirty(tree);
        }

        private static TechSlot Slot(Dictionary<string, GameDefinition> m, string modelId, string lane, int tier,
            double money = 0d, float seconds = 0f, List<ResourceAmount> mats = null, List<string> prereqs = null, bool start = false)
        {
            m.TryGetValue(modelId, out GameDefinition item);
            if (item == null) Debug.LogWarning($"[TrainIdle] Example tree: model '{modelId}' not found.");
            return new TechSlot
            {
                id = modelId, kind = TechSlotKind.Model, item = item, laneId = lane, tier = tier,
                researchedAtStart = start, moneyCost = money, researchSeconds = seconds,
                materials = mats ?? new List<ResourceAmount>(), prerequisites = prereqs ?? new List<string>(),
            };
        }

        private static TechSlot Milestone(string id, string name, string lane, int tier, double money, float seconds,
            List<ResourceAmount> mats, List<string> prereqs, string desc) => new TechSlot
        {
            id = id, kind = TechSlotKind.Milestone, displayName = name, description = desc, laneId = lane, tier = tier,
            moneyCost = money, researchSeconds = seconds, materials = mats ?? new List<ResourceAmount>(),
            prerequisites = prereqs ?? new List<string>(),
            icon = AssetDatabase.LoadAssetAtPath<Sprite>(WidgetHudBuilder.ThemeArtDir + "/Spr_Theme_IconResearch.png"),
        };

        /// <summary>An upgrade; if an old Phase 5 node with this id exists, its (possibly edited) values win.</summary>
        private static TechUpgrade Up(string id, string name, string desc, double money, double growth, int maxRank, float seconds,
            List<ResourceAmount> mats, List<string> prereqs, string line, params StatModifier[] effects)
        {
            TechUpgrade u = new TechUpgrade
            {
                id = id, displayName = name, description = desc, moneyCost = money, moneyGrowth = growth, maxRank = maxRank,
                researchSeconds = seconds, materials = mats ?? new List<ResourceAmount>(), prerequisites = prereqs ?? new List<string>(),
                line = line, effects = new List<StatModifier>(effects),
            };
            if (legacy.TryGetValue(id, out TechNode n)) ApplyLegacy(u, n);
            return u;
        }

        private static void ApplyLegacy(TechUpgrade u, TechNode n)
        {
            if (!string.IsNullOrEmpty(n.displayName)) u.displayName = n.displayName;
            if (!string.IsNullOrEmpty(n.description)) u.description = n.description;
            if (n.icon != null) u.icon = n.icon;
            u.maxRank = Mathf.Max(1, n.maxRank);
            u.moneyCost = n.moneyCost;
            u.moneyGrowth = Math.Max(1d, n.moneyGrowth);
            if (n.materials != null) u.materials = new List<ResourceAmount>(n.materials);
            if (n.effects != null && n.effects.Count > 0) u.effects = new List<StatModifier>(n.effects);
            if (n.prerequisites != null) u.prerequisites = new List<string>(n.prerequisites);
            u.line = n.line;
            u.requiredModelLevel = n.requiredLocomotiveLevel;
            if (n.requiredWelfare > 0)
                u.requirements.Add(new TechRequirement { type = TechRequirementType.WelfareLevel, intValue = n.requiredWelfare });
            u.unlocksAutoRepair = n.unlocksAutoRepair;
        }

        private static void ReadLegacyTrees()
        {
            legacy.Clear();
            foreach (string guid in AssetDatabase.FindAssets("t:TechTreeDef"))
            {
                TechTreeDef t = AssetDatabase.LoadAssetAtPath<TechTreeDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (t == null || !t.IsLegacyFormat) continue;
                foreach (TechNode n in t.LegacyNodes)
                    if (n != null && !string.IsNullOrEmpty(n.id)) legacy[n.id] = n;
            }
        }

        private static void RetireLegacyTrees()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:TechTreeDef"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                TechTreeDef t = AssetDatabase.LoadAssetAtPath<TechTreeDef>(path);
                if (t == null || !t.IsLegacyFormat) continue;
                Debug.Log($"[TrainIdle] Migrated old tech tree '{t.name}' into model upgrades; moved it to the trash.");
                AssetDatabase.MoveAssetToTrash(path);
            }
        }

        // ------------------------------------------------------------------ Small builders

        private static TechLane Lane(string id, string title, int column, Color tint, string desc) =>
            new TechLane { id = id, title = title, column = column, width = 1, tint = tint, description = desc };

        private static TechRequirement ReqSlot(string slotId) =>
            new TechRequirement { type = TechRequirementType.SlotResearched, text = slotId };

        private static TechRequirement ReqModelLevel(GameDefinition model, int level, string label) =>
            new TechRequirement { type = TechRequirementType.ModelAtLevel, model = model, intValue = level, customLabel = label };

        private static StatModifier E(StatType stat, ModifierOp op, float value) => new StatModifier { stat = stat, op = op, value = value };

        private static List<ResourceAmount> Mats(params (ResourceDef res, long amount)[] mats)
        {
            List<ResourceAmount> list = new List<ResourceAmount>();
            foreach ((ResourceDef res, long amount) in mats)
                if (res != null && amount > 0) list.Add(new ResourceAmount { resource = res, amount = amount });
            return list;
        }

        private static List<string> P(params string[] ids) => new List<string>(ids);

        private static GameDefinition Get(Dictionary<string, GameDefinition> map, string id) =>
            map.TryGetValue(id, out GameDefinition d) ? d : null;

        private static void Add(Dictionary<string, GameDefinition> map, GameDefinition def)
        {
            if (def != null && !string.IsNullOrEmpty(def.Id)) map[def.Id] = def;
        }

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
            Action<SerializedObject> stats, string sideSprite = null, Color? tint = null, Vector2? size = null) where T : GameDefinition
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

            // Placeholder look: a starter sprite with a per-tier tint until real art exists.
            Sprite sprite = !string.IsNullOrEmpty(sideSprite) ? AssetDatabase.LoadAssetAtPath<Sprite>(sideSprite) : null;
            SetIfEmpty(so, "sideViewSprite", sprite);
            SetIfEmpty(so, "icon", sprite);
            SerializedProperty tintProp = so.FindProperty("visualTint");
            if (tintProp != null && tint.HasValue) tintProp.colorValue = tint.Value;
            SerializedProperty sizeProp = so.FindProperty("visualSize");
            if (sizeProp != null && size.HasValue && sizeProp.vector2Value.sqrMagnitude < 1f) sizeProp.vector2Value = size.Value;

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void SetIfEmpty(SerializedObject so, string prop, Object value)
        {
            SerializedProperty p = so.FindProperty(prop);
            if (p != null && value != null && p.objectReferenceValue == null) p.objectReferenceValue = value;
        }

        private static void SetKinds(SerializedProperty list, WagonKind[] kinds)
        {
            if (list == null) return;
            list.ClearArray();
            if (kinds == null) return;
            for (int i = 0; i < kinds.Length; i++)
            {
                list.InsertArrayElementAtIndex(i);
                list.GetArrayElementAtIndex(i).enumValueIndex = (int)kinds[i];
            }
        }

        private static void SetMaterials(SerializedProperty list, params (ResourceDef res, long amount)[] materials)
        {
            list.ClearArray();
            int n = 0;
            foreach ((ResourceDef res, long amount) in materials)
            {
                if (res == null || amount <= 0) continue;
                list.InsertArrayElementAtIndex(n);
                SerializedProperty el = list.GetArrayElementAtIndex(n);
                el.FindPropertyRelative("resource").objectReferenceValue = res;
                el.FindPropertyRelative("amount").longValue = amount;
                n++;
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
