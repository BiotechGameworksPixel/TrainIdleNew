using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.EditorTools;
using TrainIdle.Game;
using TrainIdle.Game.UI;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>Busy towns: lines share a town's traffic, crowded towns pay less, and every preview says so.</summary>
    public class BusyTownTests
    {
        private static void Set(object target, string field, object value)
        {
            for (Type t = target.GetType(); t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
                if (f == null) continue;
                f.SetValue(target, value);
                return;
            }
            Assert.Fail($"Field '{field}' not found on {target.GetType().Name}.");
        }

        private static T Def<T>(string id) where T : GameDefinition
        {
            T d = ScriptableObject.CreateInstance<T>();
            d.name = id;
            Set(d, "id", id);
            Set(d, "displayName", id);
            return d;
        }

        /// <summary>a — b — c — d — a, 1000 long each, no wear. Every train: one coach and one boxcar.</summary>
        private sealed class Rig
        {
            public readonly GameBalance Bal = ScriptableObject.CreateInstance<GameBalance>();
            public readonly Wallet Wallet = new Wallet();
            public readonly FleetManager Fleet;

            public Rig(int trains = 1)
            {
                LocomotiveDef loco = Def<LocomotiveDef>("loco");
                Set(loco, "baseSpeed", 10f);
                Set(loco, "acceleration", 5f);
                Set(loco, "wagonSlots", 4);
                WagonDef coach = Def<WagonDef>("coach");
                Set(coach, "category", WagonCategory.Passenger);
                Set(coach, "capacity", 10f);
                Set(coach, "comfort", 1f);
                WagonDef box = Def<WagonDef>("box");
                Set(box, "category", WagonCategory.Cargo);
                Set(box, "capacity", 20f);
                WagonDef van = Def<WagonDef>("van");
                Set(van, "category", WagonCategory.Special);
                ResourceDef crates = Def<ResourceDef>("crates");
                Set(crates, "category", ResourceCategory.Delivery);
                List<GameDefinition> defs = new List<GameDefinition> { loco, coach, box, van, crates };
                StationDef[] st = new StationDef[4];
                for (int i = 0; i < 4; i++) defs.Add(st[i] = Def<StationDef>("abcd"[i].ToString()));
                for (int i = 0; i < 4; i++)
                {
                    TrackDef t = Def<TrackDef>("t" + i);
                    Set(t, "stationA", st[i]);
                    Set(t, "stationB", st[(i + 1) % 4]);
                    Set(t, "length", 1000f);
                    defs.Add(t);
                }
                DefinitionDatabase db = ScriptableObject.CreateInstance<DefinitionDatabase>();
                db.SetDefinitions(defs.ToArray());
                Bal.starterLocomotive = loco;
                Bal.starterWagons = new List<WagonDef> { coach, box };
                Bal.starterRouteFrom = st[0];
                Bal.starterRouteTo = st[1];
                Bal.defaultDelivery = crates;
                Bal.wearPerDistanceUnit = 0f;
                Bal.maxTrains = 20;
                Fleet = new FleetManager(db, Bal, RailNetwork.FromDatabase(db), Wallet);
                Fleet.EnsureStarterFleet();
                for (int i = 1; i < trains; i++) Add(RouteMode.PingPong, "a", "b");
            }

            public TrainState Add(RouteMode mode, params string[] stops)
            {
                Assert.IsTrue(Fleet.TryCraftLocomotive(Bal.starterLocomotive, stops[0], out string why, out TrainState t), why);
                t.wagons.Add(new WagonState { defId = "coach" });
                t.wagons.Add(new WagonState { defId = "box" });
                Assert.IsTrue(Fleet.TrySetRoute(t.id, Line(mode, stops), out why), why);
                return t;
            }
        }

        private static RouteData Line(RouteMode mode, params string[] stops) => new RouteData { mode = mode, stops = new List<string>(stops) };

        [SetUp] public void SetUp() => EventBus.Clear();
        [TearDown] public void TearDown() => EventBus.Clear();

        [Test]
        public void ALine_SplitsItsTraffic_ByWagonsAndByHowOftenItCalls()
        {
            Rig rig = new Rig();
            TrainState t = rig.Fleet.Trains[0];
            Dictionary<string, TownTraffic> two = rig.Fleet.GetTraffic(t, Line(RouteMode.PingPong, "a", "b"));
            Assert.AreEqual(0.5d, two["a"].Passengers, 1e-9);
            Assert.AreEqual(0.5d, two["b"].Freight, 1e-9);

            Dictionary<string, TownTraffic> three = rig.Fleet.GetTraffic(t, Line(RouteMode.PingPong, "a", "b", "c"));
            Assert.AreEqual(0.25d, three["a"].Passengers, 1e-9, "the ends are called at once a round");
            Assert.AreEqual(0.5d, three["b"].Passengers, 1e-9, "the middle twice");
            Assert.AreEqual(0.25d, rig.Fleet.GetTraffic(t, Line(RouteMode.Loop, "a", "b", "c", "d"))["d"].Freight, 1e-9);

            t.wagons[1].defId = "coach";
            t.wagons.Add(new WagonState { defId = "van" });
            TownTraffic a = rig.Fleet.GetTownTraffic("a");
            Assert.AreEqual(1d, a.Passengers, 1e-9, "only coaches (a special wagon carries nobody)");
            Assert.AreEqual(0d, a.Freight, 1e-9);
        }

        [Test]
        public void OneLine_NeverCrowdsItsOwnTowns()
        {
            Rig rig = new Rig();
            TrainState t = rig.Fleet.Trains[0];
            t.wagons.RemoveAt(1); // passengers only
            foreach (string[] stops in new[] { new[] { "a", "b" }, new[] { "a", "b", "c" }, new[] { "a", "b", "c", "d" } })
                Assert.AreEqual(0d, rig.Fleet.EstimateLine(t, Line(RouteMode.PingPong, stops)).BusyLoss, 1e-9, string.Join("-", stops));
        }

        [Test]
        public void BusyPay_IsFullUpToTheLimit_ThenFallsSmoothly()
        {
            Rig rig = new Rig();
            Assert.AreEqual(1d, rig.Fleet.GetBusyPay(0d));
            Assert.AreEqual(1d, rig.Fleet.GetBusyPay(1d));
            Assert.AreEqual(1d / 1.5d, rig.Fleet.GetBusyPay(2d), 1e-9);
            Assert.AreEqual(0.5d, rig.Fleet.GetBusyPay(3d), 1e-9);
            rig.Bal.busyTownPenalty = 0f;
            Assert.AreEqual(1d, rig.Fleet.GetBusyPay(50d), "switched off");
        }

        [Test]
        public void TwoLinesFit_AThirdMakesTheTownsBusy_AndMovingItAwayHelpsEverybody()
        {
            Rig rig = new Rig(2);
            TrainState first = rig.Fleet.Trains[0];
            double alone = rig.Fleet.EstimateLine(first).IncomePerMinute.ToDouble();
            Assert.AreEqual(0d, rig.Fleet.EstimateLine(first).BusyLoss, 1e-9);

            TrainState third = rig.Add(RouteMode.PingPong, "a", "b"); // 1.5 points of each at both towns
            LineEstimate busy = rig.Fleet.EstimateLine(first);
            Assert.AreEqual(1d - 1d / 1.25d, busy.BusyLoss, 1e-6);
            Assert.AreEqual(alone / 1.25d, busy.IncomePerMinute.ToDouble(), alone * 1e-6);

            RouteData away = Line(RouteMode.PingPong, "c", "d");
            double others = rig.Fleet.EstimateOtherLinesChange(third, away);
            Assert.AreEqual(2d * (alone - busy.IncomePerMinute.ToDouble()), others, alone * 1e-6, "both other lines get their full pay back");
            Assert.AreEqual(0d, rig.Fleet.EstimateLine(third, away).BusyLoss, 1e-9);
            Assert.AreEqual(0d, rig.Fleet.EstimateOtherLinesChange(third, FleetManager.LineOf(third)), alone * 1e-9, "staying changes nothing");
        }

        [Test]
        public void Estimate_MatchesWhatBusyTownsReallyPay()
        {
            Rig rig = new Rig(5);
            rig.Fleet.Simulate(5000d);
            TrainState t = rig.Fleet.Trains[0];
            LineEstimate e = rig.Fleet.EstimateLine(t);
            Assert.Greater(e.BusyLoss, 0.3d);
            double before = t.lifetimeEarnings.ToDouble();
            rig.Fleet.Simulate(e.RoundSeconds * 40d);
            double perMinute = (t.lifetimeEarnings.ToDouble() - before) / (e.RoundSeconds * 40d / 60d);
            Assert.AreEqual(perMinute, e.IncomePerMinute.ToDouble(), perMinute * 0.02d);
        }

        [Test]
        public void Sketch_StandsInForItsTrain_InsteadOfAddingOne()
        {
            Rig rig = new Rig(3);
            TrainState t = rig.Fleet.Trains[0];
            double real = rig.Fleet.EstimateLine(t).IncomePerMinute.ToDouble();
            TrainState sketch = FleetManager.Sketch(t);
            Assert.AreEqual(real, rig.Fleet.EstimateLine(sketch).IncomePerMinute.ToDouble(), real * 1e-9);
            Assert.AreEqual(real, rig.Fleet.EstimateLine(FleetManager.Sketch(sketch)).IncomePerMinute.ToDouble(), real * 1e-9, "a sketch of a sketch too");
        }

        [Test]
        public void ATrainOnItsWayToANewLine_AlreadyCountsThere()
        {
            Rig rig = new Rig();
            TrainState t = rig.Fleet.Trains[0];
            Assert.IsTrue(rig.Fleet.TrySetRoute(t.id, Line(RouteMode.PingPong, "c", "d"), out string why), why);
            Assert.IsTrue(t.toStart);
            Assert.AreEqual(0.5d, rig.Fleet.GetTownTraffic("c").Passengers, 1e-9);
            Assert.AreEqual(0d, rig.Fleet.GetTownTraffic("a").Passengers, 1e-9);
        }

        /// <summary>The route puzzle on the real content: the best fleet of a late tier must not be copies of one train on one line.</summary>
        [TestCase(3, 8)]
        [TestCase(4, 10)]
        public void RealContent_TheBestFleet_UsesDifferentLinesAndTrains(int tier, int lines)
        {
            FleetVarietyCheck.Result r = FleetVarietyCheck.Run(tier, lines);
            Assert.GreaterOrEqual(r.Routes, 5, r.ToString());
            Assert.GreaterOrEqual(r.Locomotives, 3, r.ToString());
            Assert.GreaterOrEqual(r.WagonKinds, 4, r.ToString());
            Assert.Less(r.CopiesIncome, r.Income * 0.75d, "copies of the best train must earn clearly less\n" + r);
        }

        [Test]
        public void Text_SaysWhoIsPaidLess()
        {
            Rig rig = new Rig();
            Assert.AreEqual("", UiFormat.Busy(rig.Fleet, new TownTraffic { Passengers = 1d, Freight = 0.5d }));
            Assert.AreEqual("Busy: freight -33%", UiFormat.Busy(rig.Fleet, new TownTraffic { Freight = 2d }));
            Assert.AreEqual("Busy: passengers -20%, freight -33%", UiFormat.Busy(rig.Fleet, new TownTraffic { Passengers = 1.5d, Freight = 2d }));
        }
    }
}
