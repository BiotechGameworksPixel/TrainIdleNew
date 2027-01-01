using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.Game;
using UnityEditor;

namespace TrainIdle.Tests
{
    /// <summary>Wagon types of docs/BUILDS.md: Versatile, Fullback, Max Capacity, Luxury lines, and the models each path needs.</summary>
    public class BuildWagonTests
    {
        private DefinitionDatabase db;
        private string savePath;
        private GameContext ctx;

        [SetUp]
        public void SetUp()
        {
            EventBus.Clear();
            db = AssetDatabase.LoadAssetAtPath<DefinitionDatabase>("Assets/_Project/Data/DefinitionDatabase.asset");
            ctx = NewGame();
        }

        [TearDown]
        public void TearDown()
        {
            ctx?.Dispose();
            if (savePath != null) new SaveSystem(savePath).Delete();
            EventBus.Clear();
        }

        private GameContext NewGame()
        {
            GameBalance balance = AssetDatabase.LoadAssetAtPath<GameBalance>("Assets/_Project/Data/GameBalance.asset");
            savePath = Path.Combine(Path.GetTempPath(), $"trainidle_bw_{System.Guid.NewGuid():N}.json");
            GameContext c = new GameContext(db, balance, new SystemTimeProvider(), new SaveSystem(savePath));
            c.Fleet.EnsureStarterFleet(grantStartingMoney: true);
            return c;
        }

        private T Get<T>(string id) where T : GameDefinition
        {
            Assert.IsTrue(db.TryGet(id, out T def), $"'{id}' missing");
            return def;
        }

        private TrainState Probe(string loco, TrackDef track, params string[] wagons)
        {
            TrainState t = new TrainState { id = 9000, sketchOf = ctx.Fleet.Trains[0].id, name = "probe", locomotiveId = loco, direction = 1, nextStopIndex = 1, autoStoreMaterialsAtStop = true };
            foreach (string w in wagons) t.wagons.Add(new WagonState { defId = w });
            t.route.stops.Add(track.StationA.Id);
            t.route.stops.Add(track.StationB.Id);
            return t;
        }

        private static int Supplies(StationDef s) => s.Supplies.Where(r => r != null && r.Category == ResourceCategory.Delivery).Distinct().Count();

        private TrackDef TrackFrom(System.Func<StationDef, bool> start) =>
            db.All<TrackDef>().First(t => t.StationA != null && t.StationB != null && start(t.StationA));

        [Test]
        public void EveryPathWagonExists_WithItsKindLengthAndSprite()
        {
            var expected = new Dictionary<string, (WagonKind kind, WagonLength length, int tier)>
            {
                ["iron_combi"] = (WagonKind.Versatile, WagonLength.Standard, 1), ["diesel_combi"] = (WagonKind.Versatile, WagonLength.Standard, 3),
                ["iron_fullback"] = (WagonKind.Fullback, WagonLength.Standard, 1), ["steel_fullback"] = (WagonKind.Fullback, WagonLength.Standard, 2),
                ["diesel_fullback"] = (WagonKind.Fullback, WagonLength.Standard, 3), ["electric_fullback"] = (WagonKind.Fullback, WagonLength.Standard, 4),
                ["iron_highcap"] = (WagonKind.MaxCapacity, WagonLength.Standard, 1), ["steel_highcap"] = (WagonKind.MaxCapacity, WagonLength.Standard, 2),
                ["diesel_highcap"] = (WagonKind.MaxCapacity, WagonLength.Standard, 3), ["electric_highcap"] = (WagonKind.MaxCapacity, WagonLength.Standard, 4),
                ["steel_long_sleeper"] = (WagonKind.Sleeper, WagonLength.Long, 2), ["diesel_long_parlor"] = (WagonKind.Luxury, WagonLength.Long, 3),
                ["electric_long_sleeper"] = (WagonKind.Sleeper, WagonLength.Long, 4),
            };
            foreach (var e in expected)
            {
                WagonDef w = Get<WagonDef>(e.Key);
                Assert.AreEqual(e.Value.kind, w.Kind, e.Key);
                Assert.AreEqual(e.Value.length, w.Length, e.Key);
                Assert.AreEqual(e.Value.tier, w.Set.Tier, e.Key);
                Assert.IsNotNull(w.SideViewSprite, e.Key);
                Assert.IsTrue(w.HasEffects, e.Key);
                Assert.Greater(w.CraftMoney, 0d, e.Key);
            }
            foreach (WagonDef w in db.All<WagonDef>())
            {
                if (w.Kind == WagonKind.LiquidTanker || w.Kind == WagonKind.Vault || w.Kind == WagonKind.CarefulVan) Assert.AreEqual(WagonLength.Short, w.Length, w.Id);
                if (w.Kind == WagonKind.DiningSalon) Assert.IsTrue(w.FixedCapacity, w.Id);
                if (w.Kind == WagonKind.Luxury) Assert.IsTrue(w.Effects.Any(f => f.type == WagonEffectType.LuxuryLineFare), w.Id);
            }
        }

        [Test]
        public void Fullback_CarriesMore_OnlyWithOneKindOfGoods()
        {
            TrackDef track = TrackFrom(s => Supplies(s) == 1);
            TrainState t = Probe("iron_ox", track, "iron_fullback", "iron_fullback");
            TrainStats s = ctx.Fleet.GetStats(t);
            Assert.AreEqual(46f * 1.5f, s.CargoCapacity, 0.01f);
            ctx.Fleet.RestockTrainDeliveriesAtStation(t, track.StationA);
            Assert.AreEqual(69f, ctx.Fleet.GetTrainTotalCargoWeight(t), 1f, "one kind: full with the extra room");

            // Steel left in the hold is a second kind of goods: the extra room is gone.
            ResourceDef steel = Get<ResourceDef>("scrap_steel");
            t.cargo.Clear();
            InventoryManager.AddToCargoList(t.cargo, steel.Id, 1);
            ctx.Fleet.RestockTrainDeliveriesAtStation(t, track.StationA);
            Assert.AreEqual(46f, ctx.Fleet.GetTrainTotalCargoWeight(t), 1f, "two kinds: normal room only");
        }

        [Test]
        public void Versatile_OverloadsAndMixesGoods_ForSpeed()
        {
            TrackDef track = TrackFrom(s => Supplies(s) >= 2);
            TrainState combi = Probe("iron_ox", track, "iron_combi", "iron_combi");
            TrainState plain = Probe("iron_ox", track, "iron_hopper", "iron_hopper");
            TrainStats s = ctx.Fleet.GetStats(combi);
            Assert.AreEqual(56f * 1.30f, s.CargoCapacity, 0.01f);
            Assert.Less(s.MaxSpeed, ctx.Fleet.GetStats(plain).MaxSpeed);

            ctx.Fleet.RestockTrainDeliveriesAtStation(combi, track.StationA);
            Assert.AreEqual(2, combi.cargo.Count, "both goods of the town aboard");
            Assert.LessOrEqual(ctx.Fleet.GetTrainTotalCargoWeight(combi), s.CargoCapacity + 0.01f);
            ctx.Fleet.RestockTrainDeliveriesAtStation(plain, track.StationA);
            Assert.AreEqual(1, plain.cargo.Count, "a hopper takes the first one only");

            // Loading again changes nothing (it happens on arrival and on departure).
            float weight = ctx.Fleet.GetTrainTotalCargoWeight(combi);
            ctx.Fleet.RestockTrainDeliveriesAtStation(combi, track.StationA);
            Assert.AreEqual(weight, ctx.Fleet.GetTrainTotalCargoWeight(combi), 1e-3f);
        }

        [Test]
        public void MaxCapacity_EarnsMoreFromCrowdedTowns()
        {
            StationDef crowded = Get<StationDef>(Get<TrackDef>("track_oakridge_ironvale").StationA.Id), camp = Get<TrackDef>("track_oakridge_ironvale").StationB;
            float full = ctx.Fleet.GetFullness(crowded, default), quiet = ctx.Fleet.GetFullness(camp, default);
            Assert.Greater(full, quiet, "a mining camp fills fewer seats");
            Assert.Less(ctx.Fleet.GetFullness(crowded, new TownTraffic { Passengers = 5d }), full, "many lines share the passengers");

            TrainStats s = ctx.Fleet.GetStats(Probe("iron_mare", Get<TrackDef>("track_oakridge_ironvale"), "iron_highcap"));
            Assert.AreEqual(2.1f, s.PassengerFareMultiplier(5000f, false, 1f), 1e-4f);
            Assert.AreEqual(1.55f, s.PassengerFareMultiplier(5000f, false, 0.5f), 1e-4f);
        }

        /// <summary>A Dining Salon is worth its slot behind three or more passenger wagons, not behind one.</summary>
        [Test]
        public void Dining_PaysOnLongerPassengerTrains()
        {
            TrackDef track = Get<TrackDef>("track_oakridge_ironvale");
            double Money(params string[] w) => ctx.Fleet.EstimateIncomePerMinute(Probe("steel_duke", track, w)).ToDouble();
            const string c = "steel_commuter", d = "dining_car";
            Assert.Greater(Money(c, c, c, d), Money(c, c, c, c));
            Assert.Less(Money(c, d), Money(c, c));
            Assert.Less(Money(c, c, d, d), Money(c, c, c, d), "a second one doesn't pay on a short train");
        }

        [Test]
        public void Luxury_EarnsMoreOnALuxuriousLine()
        {
            RouteData Line(params string[] stops) => new RouteData { stops = new List<string>(stops) };
            StationDef posh = db.All<StationDef>().OrderByDescending(x => ctx.Fleet.GetLineLuxury(Line(x.Id))).First();
            StationDef rough = db.All<StationDef>().First(x => ctx.Fleet.GetLineLuxury(Line(x.Id)) <= 0f);
            float all = ctx.Fleet.GetLineLuxury(Line(posh.Id)), mixed = ctx.Fleet.GetLineLuxury(Line(posh.Id, rough.Id));
            Assert.Greater(all, 0.5f, posh.Id);
            Assert.Less(mixed, all, "a rough town spoils the line");

            TrainStats s = ctx.Fleet.GetStats(Probe("iron_mare", Get<TrackDef>("track_oakridge_ironvale"), "iron_parlor"));
            Assert.AreEqual(1f + 0.2f * all, s.PassengerFareMultiplier(5000f, false, 1f, all), 1e-4f);
            Assert.AreEqual(1f, s.PassengerFareMultiplier(5000f, false), 1e-4f, "nothing extra on an ordinary line");
        }

        /// <summary>The first round of a real train pays what the estimate says, for each new type.</summary>
        [Test]
        public void LiveTrip_PaysWhatTheEstimateSays([Values("iron_combi", "iron_fullback", "iron_highcap", "iron_parlor", "night_sleeper")] string wagon)
        {
            // One leg there: a fresh train, so wear doesn't matter for the pay.
            TrackDef track = Get<TrackDef>("track_oakridge_ironvale");
            TrainState t = ctx.Fleet.Trains[0];
            t.locomotiveId = "iron_mare";
            t.wagons.Clear();
            t.cargo.Clear();
            t.wagons.Add(new WagonState { defId = wagon });
            t.wagons.Add(new WagonState { defId = wagon });
            t.route = new RouteData { mode = RouteMode.PingPong, stops = new List<string> { track.StationA.Id, track.StationB.Id } };
            t.stopIndex = 0; t.nextStopIndex = 1; t.direction = 1; t.docked = true; t.dockRemaining = 0d; t.segmentTime = 0d; t.condition = 1d;

            LineEstimate e = ctx.Fleet.EstimateLine(t);
            double perRound = e.IncomePerMinute.ToDouble() * e.RoundSeconds / 60d - ctx.Fleet.GetStats(t).PassiveIncomePerSecond * e.RoundSeconds;
            double paid = 0d;
            int trips = 0;
            void OnArrived(TrainArrived a) { if (a.TrainId == t.id && trips < 2) { paid += a.Income.ToDouble(); trips++; } }
            EventBus.Subscribe<TrainArrived>(OnArrived);
            for (int i = 0; i < 2000 && trips < 2; i++) ctx.Fleet.Simulate(5d);
            EventBus.Unsubscribe<TrainArrived>(OnArrived);
            Assert.AreEqual(2, trips);
            Assert.AreEqual(perRound, paid, perRound * 0.02d, wagon);
        }

        [Test]
        public void LiveAndOffline_AreTheSame_WithTheNewWagons()
        {
            double Run(double step)
            {
                GameContext c = NewGame();
                string path = savePath;
                TrainState t = c.Fleet.Trains[0];
                t.locomotiveId = "iron_mare";
                t.wagons.Clear();
                foreach (string w in new[] { "iron_highcap", "iron_parlor", "night_sleeper", "iron_combi", "iron_fullback" }) t.wagons.Add(new WagonState { defId = w });
                for (double at = 0d; at < 3600d - 1e-6; at += step) c.Fleet.Simulate(step);
                double earned = t.lifetimeEarnings.ToDouble();
                c.Dispose();
                new SaveSystem(path).Delete();
                return earned;
            }
            double live = Run(0.5d), offline = Run(3600d);
            Assert.Greater(live, 0d);
            Assert.AreEqual(live, offline, live * 1e-4d);
        }
    }
}
