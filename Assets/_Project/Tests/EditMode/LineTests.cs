using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.Game;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>Resting at the end of the line, extra pay for more stations, honest estimates and changing the route.</summary>
    public class LineTests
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

        /// <summary>a — b — c — d in a row, plus a track from d back to a. 1000 long each, speed 10, 5% wear per leg.</summary>
        private sealed class Rig
        {
            public readonly GameBalance Bal = ScriptableObject.CreateInstance<GameBalance>();
            public readonly Wallet Wallet = new Wallet();
            public readonly FleetManager Fleet;
            public readonly TrainState Train;

            public Rig(float wearPerLeg = 0.05f)
            {
                LocomotiveDef loco = Def<LocomotiveDef>("loco");
                Set(loco, "baseSpeed", 10f);
                Set(loco, "acceleration", 5f);
                Set(loco, "wagonSlots", 3);
                Set(loco, "restMinutes", 20f);
                Set(loco, "upgradeCost", new UpgradeCostCurve { baseMoney = 1d, growth = 1d });
                WagonDef coach = Def<WagonDef>("coach");
                Set(coach, "category", WagonCategory.Passenger);
                Set(coach, "capacity", 10f);
                Set(coach, "comfort", 1f);
                WagonDef box = Def<WagonDef>("box");
                Set(box, "category", WagonCategory.Cargo);
                Set(box, "capacity", 20f);
                ResourceDef crates = Def<ResourceDef>("crates");
                Set(crates, "category", ResourceCategory.Delivery);
                List<GameDefinition> defs = new List<GameDefinition> { loco, coach, box, crates };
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
                Bal.dockSeconds = 5f;
                Bal.wagonWearPerSlot = 0f;
                Bal.wearPerDistanceUnit = wearPerLeg / 1000f;
                Fleet = new FleetManager(db, Bal, RailNetwork.FromDatabase(db), Wallet);
                Fleet.EnsureStarterFleet();
                Train = Fleet.Trains[0];
            }

            public void Start(RouteMode mode, params string[] stops)
            {
                Assert.IsTrue(Fleet.TrySetRoute(Train.id, Line(mode, stops), out string why), why);
                for (int i = 0; i < 10000 && Train.toStart; i++) Fleet.Simulate(1d);
                Assert.IsFalse(Train.toStart, "never got to the start");
            }

            public void Until(Func<bool> done, string what)
            {
                for (int i = 0; i < 200000; i++)
                {
                    if (done()) return;
                    Fleet.Simulate(0.1d);
                }
                Assert.Fail("Never: " + what);
            }
        }

        private static RouteData Line(RouteMode mode, params string[] stops) => new RouteData { mode = mode, stops = new List<string>(stops) };

        [SetUp] public void SetUp() => EventBus.Clear();
        [TearDown] public void TearDown() => EventBus.Clear();

        // ------------------------------------------------------------------ Resting

        [Test]
        public void Rest_TwiceAsWorn_TakesFourTimesAsLong()
        {
            Rig rig = new Rig();
            TrainStats stats = rig.Fleet.GetStats(rig.Train);
            Assert.AreEqual(20d * 60d, rig.Fleet.GetRestSeconds(stats, 0.4d), 1e-3, "the locomotive's own rest time is for 40%");
            Assert.AreEqual(5d * 60d, rig.Fleet.GetRestSeconds(stats, 0.7d), 1e-3);
            Assert.AreEqual(0d, rig.Fleet.GetRestSeconds(stats, 1d));
            rig.Train.locomotiveLevel = 5; // +50% speed
            Assert.AreEqual(20d * 60d / 1.5d, rig.Fleet.GetRestSeconds(rig.Fleet.GetStats(rig.Train), 0.4d), 1e-2, "faster trains rest shorter in step");
        }

        [Test]
        public void Rest_HappensOnlyAtTheEndsOfTheLine_AndMakesTheTrainFreshAgain()
        {
            Rig rig = new Rig();
            rig.Start(RouteMode.PingPong, "a", "b", "c");
            TrainState t = rig.Train;
            rig.Until(() => !t.docked, "leaves a");
            rig.Until(() => t.docked, "arrives at b");
            Assert.AreEqual("b", t.route.stops[t.stopIndex]);
            Assert.IsFalse(t.IsResting, "no rest in the middle of the line");
            rig.Until(() => !t.docked, "leaves b");
            rig.Until(() => t.docked, "arrives at c");
            Assert.IsTrue(t.IsResting);
            Assert.AreEqual(0.9d, t.condition, 1e-3);
            double rest = t.restTotal;
            rig.Fleet.Simulate(rest * 0.5d);
            Assert.AreEqual(0.95d, t.condition, 1e-3, "recovers while it rests");
            Assert.IsTrue(t.docked);
            rig.Until(() => !t.docked, "leaves c");
            Assert.AreEqual(1d, t.condition, 2e-3);
        }

        [Test]
        public void Rest_OnALoop_OnlyAtItsFirstStop()
        {
            Rig rig = new Rig();
            rig.Start(RouteMode.Loop, "a", "b", "c", "d");
            HashSet<string> restedAt = new HashSet<string>();
            for (int i = 0; i < 20000; i++)
            {
                rig.Fleet.Simulate(0.5d);
                if (rig.Train.IsResting) restedAt.Add(rig.Train.route.stops[rig.Train.stopIndex]);
            }
            CollectionAssert.AreEquivalent(new[] { "a" }, restedAt);
        }

        [Test]
        public void Rest_FineStepsAndOneBigStep_GiveTheSame()
        {
            Rig fine = new Rig(), coarse = new Rig();
            foreach (Rig r in new[] { fine, coarse }) Assert.IsTrue(r.Fleet.TrySetRoute(r.Train.id, Line(RouteMode.PingPong, "a", "b", "c", "d"), out _));
            for (int i = 0; i < 36000; i++) fine.Fleet.Simulate(0.1d);
            coarse.Fleet.Simulate(3600d);
            Assert.AreEqual(fine.Train.tripsCompleted, coarse.Train.tripsCompleted);
            Assert.AreEqual(fine.Train.condition, coarse.Train.condition, 1e-6);
            Assert.AreEqual(fine.Train.restRemaining, coarse.Train.restRemaining, 1e-4);
            Assert.AreEqual(fine.Wallet.Money.ToDouble(), coarse.Wallet.Money.ToDouble(), 1e-6 * fine.Wallet.Money.ToDouble());
        }

        [Test]
        public void FinishRest_CostsLessThanTheTimeIsWorth_AndSendsTheTrainOff()
        {
            Rig rig = new Rig();
            rig.Start(RouteMode.PingPong, "a", "b", "c");
            rig.Until(() => !rig.Train.docked, "leaves a");
            Assert.IsFalse(rig.Fleet.TryFinishRest(rig.Train.id, out _), "only a resting train");
            rig.Until(() => rig.Train.IsResting, "rests");
            double worth = rig.Fleet.EstimateIncomePerMinute(rig.Train).ToDouble() * rig.Train.restRemaining / 60d;
            double cost = rig.Fleet.GetFinishRestCost(rig.Train).ToDouble();
            Assert.AreEqual(worth * 0.8d, cost, worth * 1e-6);
            rig.Wallet.Add(new BigNumber(1e6));
            double before = rig.Wallet.Money.ToDouble();
            Assert.IsTrue(rig.Fleet.TryFinishRest(rig.Train.id, out string why), why);
            Assert.AreEqual(before - cost, rig.Wallet.Money.ToDouble(), 1e-6);
            Assert.AreEqual(1d, rig.Train.condition);
            rig.Fleet.Simulate(6d);
            Assert.IsFalse(rig.Train.docked, "goes on after its normal stop");
        }

        [Test]
        public void OldSave_WithAutoRepair_RestsNormally_AndPaysNothing()
        {
            Rig old = new Rig(0.08f), plain = new Rig(0.08f);
            string json = old.Fleet.Capture().Replace("\"nextTrainId\":", "\"autoRepairUnlocked\":true,\"nextTrainId\":").Replace("\"locomotiveId\":", "\"autoRepair\":true,\"locomotiveId\":");
            StringAssert.Contains("\"autoRepair\":true", json);
            StringAssert.Contains("\"autoRepairUnlocked\":true", json);
            old.Fleet.Restore(json);
            TrainState train = old.Fleet.Trains[0];
            old.Wallet.Add(new BigNumber(1e6));
            plain.Wallet.Add(new BigNumber(1e6));
            foreach (FleetManager f in new[] { old.Fleet, plain.Fleet })
                Assert.IsTrue(f.TrySetRoute(f.Trains[0].id, Line(RouteMode.PingPong, "a", "b", "c", "d"), out string why), why);
            LineEstimate a = old.Fleet.EstimateLine(train), b = plain.Fleet.EstimateLine(plain.Train);
            Assert.AreEqual(b.RestSeconds, a.RestSeconds, 1e-6);
            Assert.AreEqual(b.IncomePerMinute.ToDouble(), a.IncomePerMinute.ToDouble(), 1e-6);
            bool rested = false;
            for (int i = 0; i < 7200; i++) { old.Fleet.Simulate(1d); plain.Fleet.Simulate(1d); rested |= train.IsResting; }
            Assert.IsTrue(rested);
            Assert.AreEqual(0d, train.lifetimeMaintenanceSpent.ToDouble(), "no fee");
            Assert.AreEqual(plain.Wallet.Money.ToDouble(), old.Wallet.Money.ToDouble(), 1e-3);
            StringAssert.DoesNotContain("autoRepair", old.Fleet.Capture(), "gone with the next save");
        }

        // ------------------------------------------------------------------ What a line earns

        [Test]
        public void Estimate_MatchesWhatTheTrainReallyEarns()
        {
            foreach (string line in new[] { "ab", "abc", "abcd", "loop" })
            {
                Rig rig = new Rig(0.07f);
                if (line == "loop") rig.Start(RouteMode.Loop, "a", "b", "c", "d");
                else rig.Start(RouteMode.PingPong, Array.ConvertAll(line.ToCharArray(), c => c.ToString()));
                rig.Until(() => !rig.Train.docked && rig.Train.stopIndex == 0 && rig.Train.condition > 0.99d, "starts a fresh round");
                LineEstimate e = rig.Fleet.EstimateLine(rig.Train);
                double before = rig.Wallet.Money.ToDouble();
                rig.Fleet.Simulate(e.RoundSeconds * 30d);
                double perMinute = (rig.Wallet.Money.ToDouble() - before) / (e.RoundSeconds * 30d / 60d);
                Assert.AreEqual(perMinute, e.IncomePerMinute.ToDouble(), perMinute * 0.01d, line);
            }
        }

        [Test]
        public void StationBonus_GrowsWithTheLine_InSmallerAndSmallerSteps()
        {
            Rig rig = new Rig();
            Assert.AreEqual(0d, rig.Fleet.GetStationBonus(2));
            double three = rig.Fleet.GetStationBonus(3), four = rig.Fleet.GetStationBonus(4), five = rig.Fleet.GetStationBonus(5);
            Assert.AreEqual(0.21d, three, 1e-6);
            Assert.Greater(four, three);
            Assert.Less(five - four, four - three);
            Assert.Less(rig.Fleet.GetStationBonus(100), 0.6d + 1e-6);
        }

        [Test]
        public void ALineCanBeTooLong()
        {
            Rig rig = new Rig(0.3f);
            Assert.IsFalse(rig.Fleet.EstimateLine(rig.Train, Line(RouteMode.PingPong, "a", "b")).WornOut);
            Assert.IsTrue(rig.Fleet.EstimateLine(rig.Train, Line(RouteMode.PingPong, "a", "b", "c", "d")).WornOut);
            Assert.IsTrue(TrainAttentionRules.Evaluate(rig.Fleet, null, rig.Bal, rig.Train) == TrainAttention.FreeWagonSlot);
            rig.Start(RouteMode.PingPong, "a", "b", "c", "d");
            TrainAttention flags = TrainAttentionRules.Evaluate(rig.Fleet, null, rig.Bal, rig.Train);
            Assert.IsTrue((flags & TrainAttention.LineTooLong) != 0);
            Assert.IsFalse(TrainAttentionRules.IsUrgent(flags), "a hint: the train still earns");
        }

        [Test]
        public void Sketch_LeavesTheRealTrainAlone()
        {
            Rig rig = new Rig();
            TrainState s = FleetManager.Sketch(rig.Train);
            s.wagons[0].level = 9;
            s.wagons.RemoveAt(1);
            s.locomotiveLevel = 9;
            Assert.AreEqual(0, rig.Train.wagons[0].level);
            Assert.AreEqual(2, rig.Train.wagons.Count);
            Assert.AreEqual(0, rig.Train.locomotiveLevel);
        }

        [Test]
        public void CheckUp_LastsAWhile_AndCannotBeBoughtTwice()
        {
            Rig rig = new Rig();
            rig.Wallet.Add(new BigNumber(1e6));
            float speed = rig.Fleet.GetEffectiveMaxSpeed(rig.Train, rig.Fleet.GetStats(rig.Train));
            Assert.IsTrue(rig.Fleet.TryOverhaulTrain(rig.Train.id, out string why), why);
            Assert.AreEqual(speed * 1.12f, rig.Fleet.GetEffectiveMaxSpeed(rig.Train, rig.Fleet.GetStats(rig.Train)), speed * 1e-3f);
            Assert.AreEqual(30d, rig.Fleet.GetOverhaulMinutesLeft(rig.Train), 1e-3);
            Assert.IsFalse(rig.Fleet.TryOverhaulTrain(rig.Train.id, out _), "still fresh");
        }

        // ------------------------------------------------------------------ Changing the route

        [Test]
        public void NewRoute_WhileDriving_FinishesTheTrip_ThenDrivesEmptyToTheFirstStop()
        {
            Rig rig = new Rig();
            TrainState t = rig.Train;
            rig.Until(() => !t.docked && rig.Fleet.GetNormalizedProgress(t) > 0.4f, "on its way from a to b");
            float progress = rig.Fleet.GetNormalizedProgress(t);
            double money = rig.Wallet.Money.ToDouble();

            Assert.IsTrue(rig.Fleet.TrySetRoute(t.id, Line(RouteMode.PingPong, "d", "c"), out string why), why);
            Assert.IsTrue(t.toStart);
            Assert.AreEqual(progress, rig.Fleet.GetNormalizedProgress(t), 1e-4f, "it doesn't jump");
            Assert.AreEqual("a", t.route.stops[t.stopIndex]);
            Assert.AreEqual("b", t.route.stops[t.nextStopIndex]);
            Assert.Greater(rig.Fleet.GetSecondsToStart(t), 200d);
            CollectionAssert.AreEqual(new[] { "d", "c" }, FleetManager.LineOf(t).stops);

            rig.Until(() => t.docked, "arrives at b");
            double afterTrip = rig.Wallet.Money.ToDouble();
            Assert.Greater(afterTrip, money, "the trip under way still pays");
            Assert.IsFalse(t.IsResting, "b isn't the end of its line any more");

            rig.Until(() => !t.toStart, "gets to d");
            Assert.AreEqual(afterTrip, rig.Wallet.Money.ToDouble(), 1e-9, "empty trips pay nothing");
            Assert.AreEqual("d", t.route.stops[t.stopIndex]);
            Assert.AreEqual(1, t.tripsCompleted);
            Assert.IsTrue(t.IsResting, "it rests before it starts");
            rig.Until(() => !t.docked, "starts the new line");
            Assert.AreEqual("c", t.route.stops[t.nextStopIndex]);
            rig.Until(() => t.docked, "arrives at c");
            Assert.Greater(rig.Wallet.Money.ToDouble(), afterTrip);
        }

        [Test]
        public void NewRoute_AtItsFirstStop_StartsRightAway()
        {
            Rig rig = new Rig();
            rig.Until(() => rig.Train.docked && rig.Train.route.stops[rig.Train.stopIndex] == "b", "stands at b");
            Assert.IsTrue(rig.Fleet.TrySetRoute(rig.Train.id, Line(RouteMode.PingPong, "b", "c", "d"), out _));
            Assert.IsFalse(rig.Train.toStart);
            Assert.AreEqual(0, rig.Train.stopIndex);
        }

        [Test]
        public void NewRoute_AgainOnTheWay_KeepsGoingFromWhereItIs()
        {
            Rig rig = new Rig();
            TrainState t = rig.Train;
            rig.Until(() => !t.docked && rig.Fleet.GetNormalizedProgress(t) > 0.4f, "on its way");
            Assert.IsTrue(rig.Fleet.TrySetRoute(t.id, Line(RouteMode.PingPong, "d", "c"), out _));
            Assert.IsTrue(rig.Fleet.TrySetRoute(t.id, Line(RouteMode.PingPong, "b", "c"), out _));
            Assert.IsTrue(t.toStartLoaded, "the passengers of the first trip are still aboard");
            rig.Until(() => t.docked, "arrives at b");
            Assert.IsFalse(t.toStart, "b is the new start");
            Assert.Greater(rig.Wallet.Money.ToDouble(), 0d);
            CollectionAssert.AreEqual(new[] { "b", "c" }, t.route.stops);
        }

        [Test]
        public void OnTheWayToANewRoute_SurvivesSavingAndLoading()
        {
            Rig rig = new Rig();
            rig.Until(() => !rig.Train.docked && rig.Fleet.GetNormalizedProgress(rig.Train) > 0.4f, "on its way");
            Assert.IsTrue(rig.Fleet.TrySetRoute(rig.Train.id, Line(RouteMode.Loop, "c", "d", "a", "b"), out _));
            Rig copy = new Rig();
            copy.Fleet.Restore(rig.Fleet.Capture());
            rig.Fleet.Simulate(5000d);
            copy.Fleet.Simulate(5000d);
            TrainState a = rig.Train, b = copy.Fleet.Trains[0];
            Assert.IsFalse(a.toStart);
            Assert.AreEqual(a.stopIndex, b.stopIndex);
            Assert.AreEqual(a.odometer, b.odometer, 1e-6);
            Assert.AreEqual(a.condition, b.condition, 1e-9);
            CollectionAssert.AreEqual(a.route.stops, b.route.stops);
        }

        // ------------------------------------------------------------------ Names

        [Test]
        public void Name_IsThePlayers_AndIsSaved()
        {
            Rig rig = new Rig();
            Assert.AreEqual("Train 1", rig.Train.name);
            Assert.IsTrue(rig.Fleet.RenameLine(rig.Train.id, "  Night   <b>Mail\n "));
            Assert.AreEqual("Night bMail", rig.Train.name, "no tags, line breaks or double spaces");

            Rig loaded = new Rig();
            loaded.Fleet.Restore(rig.Fleet.Capture());
            Assert.AreEqual("Night bMail", loaded.Fleet.Trains[0].name);

            rig.Fleet.RenameLine(rig.Train.id, new string('M', 50));
            Assert.AreEqual(FleetManager.LineNameLength, rig.Train.name.Length);
            rig.Fleet.RenameLine(rig.Train.id, "   ");
            Assert.AreEqual("Train 1", rig.Train.name, "nothing typed: its first name again");
        }

        [Test]
        public void Name_OfASaveWithoutOne_IsItsNumber()
        {
            Rig rig = new Rig();
            string save = rig.Fleet.Capture();
            StringAssert.Contains("\"name\":\"Train 1\",", save);
            rig.Fleet.Restore(save);
            Assert.AreEqual("Train 1", rig.Fleet.Trains[0].name, "a save from before renaming");
            rig.Fleet.Restore(save.Replace("\"name\":\"Train 1\",", ""));
            Assert.AreEqual("Train 1", rig.Fleet.Trains[0].name);
        }
    }
}
