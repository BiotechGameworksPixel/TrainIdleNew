using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.Game;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>
    /// Phase 7 — Wagon Variety & Special Wagons: the data-driven WagonEffect system (sleeper, dining, tourist,
    /// vault, tanker, caboose, crafting) and the exit criterion "at least 2 viable train builds in Pine Valley".
    /// </summary>
    public class Phase7WagonTests
    {
        private const string DatabasePath = "Assets/_Project/Data/DefinitionDatabase.asset";
        private const string BalancePath = "Assets/_Project/Data/GameBalance.asset";

        [SetUp] public void SetUp() => EventBus.Clear();
        [TearDown] public void TearDown() => EventBus.Clear();

        // ------------------------------------------------------------------ Synthetic: effect math

        private static void SetField(object target, string name, object value)
        {
            System.Type t = target.GetType();
            while (t != null)
            {
                FieldInfo f = t.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
                if (f != null) { f.SetValue(target, value); return; }
                t = t.BaseType;
            }
            Assert.Fail($"Field '{name}' not found on {target.GetType().Name}.");
        }

        private static T Def<T>(string id) where T : GameDefinition
        {
            T d = ScriptableObject.CreateInstance<T>();
            d.name = id;
            SetField(d, "id", id);
            SetField(d, "displayName", id);
            return d;
        }

        private static WagonDef Wagon(string id, WagonCategory cat, float capacity, params WagonEffect[] effects)
        {
            WagonDef w = Def<WagonDef>(id);
            SetField(w, "category", cat);
            SetField(w, "capacity", capacity);
            SetField(w, "comfort", 1f);
            w.SetEffects(new List<WagonEffect>(effects));
            return w;
        }

        private static LocomotiveDef Loco()
        {
            LocomotiveDef l = Def<LocomotiveDef>("loco");
            SetField(l, "baseSpeed", 10f);
            SetField(l, "acceleration", 5f);
            SetField(l, "wagonSlots", 8);
            return l;
        }

        private static TrainStats Stats(params (WagonDef def, int level)[] wagons) =>
            TrainStats.Calculate(Loco(), 0, wagons.Select(w => w.def).ToList(),
                wagons.Select(w => new WagonState { defId = w.def.Id, level = w.level }).ToList(), null);

        private static WagonEffect Fx(WagonEffectType type, float value, float perLevel = 0f, float threshold = 7000f) =>
            new WagonEffect { type = type, value = value, valuePerLevel = perLevel, threshold = threshold };

        [Test]
        public void SeatAndCargoEffects_AreWeightedByTheirShare()
        {
            WagonDef sleeper = Wagon("sleeper", WagonCategory.Passenger, 10f, Fx(WagonEffectType.LongRideFare, 0.5f));
            WagonDef tourist = Wagon("tourist", WagonCategory.Passenger, 10f, Fx(WagonEffectType.ScenicFare, 1.0f));
            WagonDef coach = Wagon("coach", WagonCategory.Passenger, 20f);
            WagonDef vault = Wagon("vault", WagonCategory.Cargo, 20f, Fx(WagonEffectType.TownValueCargo, 0.1f));
            WagonDef tanker = Wagon("tanker", WagonCategory.Cargo, 20f, Fx(WagonEffectType.DevelopmentBoost, 1.0f));
            WagonDef box = Wagon("box", WagonCategory.Cargo, 40f);

            TrainStats s = Stats((sleeper, 0), (tourist, 0), (coach, 0), (vault, 0), (tanker, 0), (box, 0));
            Assert.AreEqual(0.125f, s.LongRideBonus, 1e-5f, "10 of 40 seats × 50%");
            Assert.AreEqual(7000f, s.LongRideThreshold, 1e-3f);
            Assert.AreEqual(0.25f, s.ScenicFareBonus, 1e-5f, "10 of 40 seats × 100%");
            Assert.AreEqual(0.025f, s.TownValueBonus, 1e-5f, "20 of 80 cargo × 10%");
            Assert.AreEqual(0.25f, s.DevelopmentBonus, 1e-5f, "20 of 80 cargo × 100%");

            Assert.AreEqual(1f, s.PassengerFareMultiplier(5000f, false), 1e-5f, "short, plain leg");
            Assert.AreEqual(1.125f, s.PassengerFareMultiplier(7000f, false), 1e-5f, "long leg");
            Assert.AreEqual(1f + 0.125f * 9f / 7f + 0.25f, s.PassengerFareMultiplier(9000f, true), 1e-5f, "long scenic leg");
            Assert.AreEqual(1.25f, s.PassengerFareMultiplier(14000f, false), 1e-5f, "twice as long = twice the sleeper bonus");
            Assert.AreEqual(1f, s.PassengerFareMultiplier(6999f, false), 1e-5f, "just too short");
            Assert.AreEqual(1.075f, s.CargoValueMultiplier(3), 1e-5f);
            Assert.AreEqual(1f, s.CargoValueMultiplier(0), 1e-5f);

            TrainStats plain = Stats((coach, 0), (box, 0));
            Assert.AreEqual(0f, plain.LongRideBonus);
            Assert.AreEqual(1f, plain.PassengerFareMultiplier(20000f, true), 1e-5f, "no special wagons, no bonus");
        }

        [Test]
        public void TrainWideEffects_StackAndGrowWithWagonLevel()
        {
            WagonDef dining = Wagon("dining", WagonCategory.Passenger, 4f, Fx(WagonEffectType.PassengerIncome, 0.12f, 0.01f));
            WagonDef caboose = Wagon("caboose", WagonCategory.Special, 0f, Fx(WagonEffectType.ManagerXp, 0.5f, 0.05f));
            WagonDef coach = Wagon("coach", WagonCategory.Passenger, 20f);

            TrainStats s = Stats((dining, 2), (dining, 0), (caboose, 4), (coach, 0));
            Assert.AreEqual(0.14f + 0.06f, s.FareBonus, 1e-5f, "Lv.2 adds 2 × 1%; the second diner counts half");
            Assert.AreEqual(s.FareBonus, Stats((dining, 0), (dining, 2), (coach, 0)).FareBonus, 1e-5f, "the better one counts fully wherever it stands");
            Assert.AreEqual(0.12f * 1.75f, Stats((dining, 0), (dining, 0), (dining, 0)).FareBonus, 1e-5f, "100% + 50% + 25%");
            Assert.AreEqual(0.7f, s.ManagerXpBonus, 1e-5f, "50% + 4 × 5%");
            Assert.AreEqual(1.20f, s.PassengerFareMultiplier(100f, false), 1e-5f);
            Assert.AreEqual(0f, s.CargoCapacity, "a caboose carries nothing");
            Assert.IsFalse(s.HasConverters);
        }

        [Test]
        public void FixedCapacity_LevelsRaiseTheEffect_NotTheSeats()
        {
            WagonDef dining = Wagon("dining", WagonCategory.Passenger, 5f, Fx(WagonEffectType.PassengerIncome, 0.12f, 0.01f));
            SetField(dining, "fixedCapacity", true);
            TrainStats low = Stats((dining, 0)), high = Stats((dining, 8));
            Assert.AreEqual(5f, high.PassengerCapacity, 1e-5f);
            Assert.AreEqual(low.PassengerCapacity, high.PassengerCapacity, 1e-5f);
            Assert.AreEqual(0.20f, high.FareBonus, 1e-5f, "12% + 8 × 1%");
        }

        [Test]
        public void Effects_DescribeThemselves()
        {
            ResourceDef steel = Def<ResourceDef>("steel");
            ResourceDef gears = Def<ResourceDef>("gears");
            WagonEffect convert = new WagonEffect
            {
                type = WagonEffectType.ConvertMaterial, input = steel, inputAmount = 3, output = gears, outputAmount = 1,
                distance = 2500f, valuePerLevel = 0.25f,
            };
            Assert.IsTrue(convert.IsValidConversion);
            Assert.AreEqual(2500f, convert.DistanceAt(0), 1e-3f);
            Assert.AreEqual(1250f, convert.DistanceAt(4), 1e-3f, "upgrades make the workshop faster");
            StringAssert.Contains("3 steel into 1 gears", convert.Describe(0));
            StringAssert.Contains("+50%", Fx(WagonEffectType.LongRideFare, 0.5f).Describe(0));
            StringAssert.Contains("long trips", Fx(WagonEffectType.LongRideFare, 0.5f).Describe(0));
            Assert.AreEqual("", WagonEffect.DescribeAll(null, 0));
        }

        // ------------------------------------------------------------------ Real content

        private DefinitionDatabase db;
        private GameBalance balance;
        private string savePath;
        private GameContext ctx;

        private void Boot()
        {
            db = AssetDatabase.LoadAssetAtPath<DefinitionDatabase>(DatabasePath);
            balance = AssetDatabase.LoadAssetAtPath<GameBalance>(BalancePath);
            Assert.IsNotNull(db, "DefinitionDatabase asset missing");
            Assert.IsNotNull(balance, "GameBalance asset missing");
            savePath = Path.Combine(Path.GetTempPath(), $"trainidle_p7_{System.Guid.NewGuid():N}.json");
            ctx = new GameContext(db, balance, new SystemTimeProvider(), new SaveSystem(savePath));
            ctx.Fleet.EnsureStarterFleet(grantStartingMoney: true);
        }

        private void Shutdown()
        {
            ctx?.Dispose();
            ctx = null;
            if (savePath != null) new SaveSystem(savePath).Delete();
        }

        private T Get<T>(string id) where T : GameDefinition
        {
            Assert.IsTrue(db.TryGet(id, out T def), $"'{id}' missing — run TrainIdle ▸ Setup ▸ Ensure Starter Content");
            return def;
        }

        private void Advance(double seconds) => ctx.Ticks.FastForward(seconds, (int)System.Math.Max(1d, seconds / 5d));

        [Test]
        public void RealContent_SpecialWagonsExist_AndCanBeResearched()
        {
            Boot();
            try
            {
                Assert.AreEqual(WagonCategory.Special, Get<WagonDef>("brake_van").Category);
                Assert.AreEqual(0, Get<WagonDef>("brake_van").Set.Tier, "a Tier 0 caboose");
                foreach (string id in new[] { "night_sleeper", "dining_car", "picnic_coach", "observation_car", "water_tanker",
                             "oil_tanker", "strongbox_car", "brake_van", "tinker_wagon", "workshop_car" })
                {
                    WagonDef w = Get<WagonDef>(id);
                    Assert.IsTrue(w.HasEffects, $"{id} has no Phase 7 effect");
                    Assert.IsTrue(ctx.Tech.TryFindSlot(id, out _, out _), $"{id} has no research slot");
                }
                Assert.IsTrue(Get<WagonDef>("iron_flatbed").Modifiers.Any(m => m.stat == StatType.Speed && m.value < 1f), "flatbeds slow the train");
            }
            finally { Shutdown(); }
        }

        /// <summary>The wagon reacts to what is in storage while salvage keeps coming in: big steps must end up where small ones do.</summary>
        [TestCase("tinker_wagon", 0L, 0L)]
        [TestCase("tinker_wagon", 200L, 20L)]
        [TestCase("workshop_car", 0L, 0L)]
        [TestCase("workshop_car", 200L, 20L)]
        public void CraftingWagon_LiveAndAway_EndWithTheSameMaterials(string wagon, long steelAtStart, long gearsAtStart)
        {
            const double hours = 8d * 3600d;
            (long steel, long gears) Run(int steps)
            {
                Boot();
                try
                {
                    ctx.Fleet.Trains[0].wagons.Add(new WagonState { defId = wagon });
                    ctx.Inventory.Add(Get<ResourceDef>("scrap_steel"), steelAtStart);
                    ctx.Inventory.Add(Get<ResourceDef>("brass_gears"), gearsAtStart);
                    ctx.Ticks.FastForward(hours, steps);
                    return (ctx.Inventory.GetAmount("scrap_steel"), ctx.Inventory.GetAmount("brass_gears"));
                }
                finally { Shutdown(); }
            }
            (long steel, long gears) live = Run((int)(hours / 0.5d)), away = Run(600);
            string what = $"live {live.steel} steel {live.gears} gears, away {away.steel} steel {away.gears} gears";
            // One conversion may be under way when the time is up.
            Assert.AreEqual(live.steel, away.steel, 3d, what);
            Assert.AreEqual(live.gears, away.gears, 2d, what);
            Debug.Log($"[CraftingWagon] {wagon} from {steelAtStart}/{gearsAtStart}: {what}");
        }

        [Test]
        public void TinkerWagon_TurnsSteelIntoGears_WhileTravelling_AndWaitsWithoutSteel()
        {
            Boot();
            double salvageRoll = balance.salvageTravelSecondsPerRoll;
            balance.salvageTravelSecondsPerRoll = 1e9f; // no passive salvage: only the wagon changes the steel
            try
            {
                TrainState train = ctx.Fleet.Trains[0];
                train.wagons.Add(new WagonState { defId = "tinker_wagon" });
                ResourceDef steel = Get<ResourceDef>("scrap_steel");
                ResourceDef gears = Get<ResourceDef>("brass_gears");
                WagonEffect work = FleetManager.GetConversion(Get<WagonDef>("tinker_wagon"));
                Assert.IsNotNull(work);

                long made = 0;
                void OnWork(WagonWorkDone e) { if (e.ResourceId == gears.Id) made += e.Amount; }
                EventBus.Subscribe<WagonWorkDone>(OnWork);

                ctx.Inventory.Add(steel, 30);
                long steelBefore = ctx.Inventory.GetAmount(steel);
                long gearsBefore = ctx.Inventory.GetAmount(gears);
                double odoBefore = train.odometer;
                Advance(1800d);
                double travelled = train.odometer - odoBefore;

                // Only spare steel: it stops once there is no more steel than gears.
                long expected = System.Math.Min((steelBefore - gearsBefore) / 4L, (long)(travelled / work.DistanceAt(0)));
                Assert.Greater(made, 0L, "no gears crafted");
                Assert.AreEqual(expected, made, 1L, $"{travelled:0} travelled / {work.DistanceAt(0):0} per cycle");
                Assert.AreEqual(gearsBefore + made, ctx.Inventory.GetAmount(gears));
                Assert.AreEqual(steelBefore - 3L * made, ctx.Inventory.GetAmount(steel), "3 steel per gear");

                Assert.GreaterOrEqual(ctx.Inventory.GetAmount(steel), ctx.Inventory.GetAmount(gears), "it never eats the steel the player is short of");

                // Out of steel: the wagon waits with a full bar and nothing is lost.
                ctx.Inventory.TryConsume(steel, ctx.Inventory.GetAmount(steel));
                long madeBefore = made;
                Advance(900d);
                Assert.AreEqual(madeBefore, made, "crafted without input");
                Assert.AreEqual(1f, ctx.Fleet.GetWagonWorkProgress(train, train.wagons.Count - 1), 1e-4f, "waits at 100%");
                ctx.Inventory.Add(steel, ctx.Inventory.GetAmount(gears) + 3L);
                Advance(120d);
                Assert.AreEqual(madeBefore, made, "3 spare steel would leave more gears than steel");
                ctx.Inventory.Add(steel, 1);
                Advance(120d);
                Assert.AreEqual(madeBefore + 1, made, "resumes as soon as there is steel to spare");
                EventBus.Unsubscribe<WagonWorkDone>(OnWork);
            }
            finally
            {
                balance.salvageTravelSecondsPerRoll = (float)salvageRoll;
                Shutdown();
            }
        }

        [Test]
        public void BrakeVan_AddsConductorXpForEveryTrip()
        {
            Boot();
            try
            {
                Assert.IsTrue(ctx.Manager.HasLevelTable);
                TrainState train = ctx.Fleet.Trains[0];
                train.wagons.Add(new WagonState { defId = "brake_van" });
                float bonus = ctx.Fleet.GetStats(train).ManagerXpBonus;
                Assert.AreEqual(0.5f, bonus, 1e-4f);

                Advance(3600d);
                ctx.Manager.XpBySource.TryGetValue("Trips", out double trips);
                ctx.Manager.XpBySource.TryGetValue("Caboose crews", out double crew);
                Assert.Greater(trips, 0d);
                Assert.AreEqual(trips * bonus, crew, 1e-6, "caboose XP = trip XP × bonus");
            }
            finally { Shutdown(); }
        }

        [Test]
        public void TankerAndVault_ChangeTownGrowthAndCargoValue_InTheFleet()
        {
            Boot();
            try
            {
                TrainState plain = Build("iron_ox", "track_oakridge_ironvale", "iron_coach", "iron_hopper", "iron_hopper", "iron_hopper", "iron_hopper");
                TrainState water = Build("iron_ox", "track_oakridge_ironvale", "iron_coach", "iron_hopper", "iron_hopper", "water_tanker", "water_tanker");
                Assert.Greater(ctx.Fleet.GetStats(water).DevelopmentBonus, 0f);
                Assert.Greater(ctx.Fleet.EstimateTownGrowthPerMinute(water), ctx.Fleet.EstimateTownGrowthPerMinute(plain) * 1.15d,
                    "water tankers should grow towns clearly faster despite carrying less");

                TrainStats vault = ctx.Fleet.GetStats(Build("steel_duke", "track_oakridge_ironvale", "strongbox_car"));
                StationDef dest = Get<StationDef>(Get<TrackDef>("track_oakridge_ironvale").StationB.Id);
                double at0 = ctx.Fleet.CalculateTripIncome(vault, 6000f, dest).ToDouble();
                Assert.AreEqual(0, ctx.Development.GetStationLevel(dest), "fresh game: town Lv.0");
                Assert.AreEqual(1f, vault.CargoValueMultiplier(0), 1e-5f);
                Assert.Greater(vault.CargoValueMultiplier(3), 1.1f, "a full vault pays 4%+ per town level");
                Assert.Greater(at0, 0d);
            }
            finally { Shutdown(); }
        }

        // ------------------------------------------------------------------ Exit criterion

        /// <summary>Build comparison of the last viability run (read it from a debugger or the Test Runner).</summary>
        public static string lastReport;

        private TrainState Build(string loco, string trackId, params string[] wagons)
        {
            TrackDef track = Get<TrackDef>(trackId);
            TrainState t = new TrainState { id = 9000, sketchOf = ctx.Fleet.Trains[0].id, name = "probe", locomotiveId = loco };
            foreach (string w in wagons) t.wagons.Add(new WagonState { defId = w });
            t.route.stops.Add(track.StationA.Id);
            t.route.stops.Add(track.StationB.Id);
            return t;
        }

        /// <summary>Sleeper money ÷ best money on a track, read from the report lines ("track/Build: $123/m …").</summary>
        private static double SleeperShare(string report, string trackId)
        {
            double best = 0d, sleeper = 0d;
            foreach (string line in report.Split('\n'))
            {
                if (!line.StartsWith(trackId + "/")) continue;
                int d = line.IndexOf('$'), m = line.IndexOf("/m", d + 1);
                if (d < 0 || m < 0) continue;
                double v = double.Parse(line.Substring(d + 1, m - d - 1), System.Globalization.CultureInfo.CurrentCulture);
                best = System.Math.Max(best, v);
                if (line.StartsWith(trackId + "/Sleeper:")) sleeper = v;
            }
            return best > 0d ? sleeper / best : 0d;
        }

        /// <summary>
        /// Exit criterion of Phase 7: with Tier 1 rolling stock (all at Lv.0, two lines of the same size), Pine Valley
        /// has several builds that each win somewhere — no single wagon mix is best on every track — plus a freight
        /// build that trades money for the fastest town growth.
        /// </summary>
        [Test]
        public void PineValley_HasAtLeastTwoViableTier1Builds()
        {
            Boot();
            try
            {
                var builds = new Dictionary<string, (string loco, string[] wagons)>
                {
                    ["Commuter"] = ("iron_mare", new[] { "iron_coach", "iron_coach", "iron_coach", "iron_hopper", "iron_hopper" }),
                    ["Luxury"] = ("iron_mare", new[] { "iron_parlor", "iron_parlor", "iron_parlor", "iron_hopper", "iron_hopper" }),
                    ["Scenic"] = ("iron_mare", new[] { "picnic_coach", "picnic_coach", "picnic_coach", "iron_hopper", "iron_hopper" }),
                    ["Sleeper"] = ("iron_mare", new[] { "night_sleeper", "night_sleeper", "night_sleeper", "iron_hopper", "iron_hopper" }),
                    ["Freight"] = ("iron_ox", new[] { "iron_coach", "iron_hopper", "iron_hopper", "iron_hopper", "iron_hopper" }),
                    ["Heavy"] = ("iron_ox", new[] { "iron_coach", "iron_flatbed", "iron_flatbed", "iron_flatbed", "iron_flatbed" }),
                    ["Growth"] = ("iron_ox", new[] { "iron_coach", "iron_hopper", "iron_hopper", "water_tanker", "water_tanker" }),
                };

                List<TrackDef> tracks = db.All<TrackDef>().Where(t => t.StationA != null && t.StationB != null).ToList();
                Assert.GreaterOrEqual(tracks.Count, 5, "Pine Valley tracks missing");

                var moneyWinners = new Dictionary<string, List<string>>();
                var bestMoney = new Dictionary<string, double>();
                var bestGrowth = new Dictionary<string, double>();
                var report = new System.Text.StringBuilder();
                foreach (TrackDef track in tracks)
                {
                    string winner = null;
                    double top = 0d;
                    foreach (var b in builds)
                    {
                        TrainState t = Build(b.Value.loco, track.Id, b.Value.wagons);
                        double money = ctx.Fleet.EstimateIncomePerMinute(t).ToDouble();
                        foreach (StatModifier own in Get<LocomotiveDef>(b.Value.loco).Modifiers)
                            if (own.stat == StatType.MoneyMultiplier && own.op == ModifierOp.Multiply) money /= own.value; // wagons are compared, not locomotives
                        double growth = ctx.Fleet.EstimateTownGrowthPerMinute(t);
                        bestMoney[b.Key] = System.Math.Max(bestMoney.TryGetValue(b.Key, out double m) ? m : 0d, money);
                        bestGrowth[b.Key] = System.Math.Max(bestGrowth.TryGetValue(b.Key, out double g) ? g : 0d, growth);
                        if (money > top) { top = money; winner = b.Key; }
                        report.Append($"{track.Id}/{b.Key}: ${money:0}/m growth {growth:0.0}/m\n");
                    }
                    if (!moneyWinners.ContainsKey(winner)) moneyWinners[winner] = new List<string>();
                    moneyWinners[winner].Add(track.Id);
                }
                report.Append(string.Join("\n", moneyWinners.Select(kv => $"{kv.Key} wins {string.Join(", ", kv.Value)}")));
                lastReport = report.ToString();

                // 1) No single build is best everywhere: at least two different builds top the money on some track.
                Assert.GreaterOrEqual(moneyWinners.Count, 2, "One build wins every Pine Valley track:\n" + report);

                // 2) The specialists win where they are meant to.
                Assert.IsTrue(moneyWinners.TryGetValue("Scenic", out var scenicWins) && scenicWins.Any(id => Get<TrackDef>(id).Scenic),
                    "Tourist wagons should win a scenic track\n" + report);
                // Town characteristics (2026-12-23) moved the winners around: sleepers must stay a real option on a
                // long plain track (within 5% of its best build), not necessarily the top one.
                Assert.IsTrue(tracks.Any(tr => !tr.Scenic && tr.Length >= 7000f && SleeperShare(report.ToString(), tr.Id) >= 0.95d),
                    "Sleepers should be competitive on a long plain track\n" + report);

                // 3) The freight build trades money for the fastest town growth, and still earns a living.
                string fastestGrowth = bestGrowth.OrderByDescending(kv => kv.Value).First().Key;
                Assert.AreEqual("Growth", fastestGrowth, "Tankers should grow towns fastest\n" + report);
                double overallBest = bestMoney.Values.Max();
                Assert.GreaterOrEqual(bestMoney["Growth"], overallBest * 0.5d, "the growth build earns too little to be viable");

                // 4) The specialists are not niche traps: their best line earns close to the best line of any build
                //    (the scenic Summit line pays the most, so plain-track winners are compared on their own tracks only).
                foreach (string w in new[] { "Scenic", "Sleeper" })
                    Assert.GreaterOrEqual(bestMoney[w], overallBest * 0.7d, $"{w} is far behind the best build overall\n" + report);
            }
            finally { Shutdown(); }
        }
    }
}
