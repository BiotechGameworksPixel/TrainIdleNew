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
    /// <summary>Stops at stations: unloading, loading, and the horn that makes them faster.</summary>
    public class HornTests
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

        /// <summary>a — b — c, 1000 long each, speed 10. A stop: 4 s doors + 6 s unloading + 9 s loading = 19 s; the horn is 5x.</summary>
        private sealed class Rig
        {
            public readonly GameBalance Bal = ScriptableObject.CreateInstance<GameBalance>();
            public readonly Wallet Wallet = new Wallet();
            public readonly LocomotiveDef Loco;
            public readonly DefinitionDatabase Db;
            public readonly FleetManager Fleet;
            public TrainState Train => Fleet.Trains[0];

            public Rig(float wearPerLeg = 0f, float speed = 10f)
            {
                Loco = Def<LocomotiveDef>("loco");
                Set(Loco, "baseSpeed", speed);
                Set(Loco, "acceleration", 5f);
                Set(Loco, "wagonSlots", 4);
                Set(Loco, "restMinutes", 20f);
                WagonDef coach = Def<WagonDef>("coach");
                Set(coach, "category", WagonCategory.Passenger);
                Set(coach, "capacity", 10f);
                Set(coach, "comfort", 1f);
                WagonDef box = Def<WagonDef>("box");
                Set(box, "category", WagonCategory.Cargo);
                Set(box, "capacity", 20f);
                ResourceDef crates = Def<ResourceDef>("crates");
                Set(crates, "category", ResourceCategory.Delivery);
                List<GameDefinition> defs = new List<GameDefinition> { Loco, coach, box, crates };
                StationDef[] towns = new StationDef[3];
                for (int i = 0; i < 3; i++) defs.Add(towns[i] = Def<StationDef>("abc"[i].ToString()));
                for (int i = 0; i < 2; i++)
                {
                    TrackDef t = Def<TrackDef>("t" + i);
                    Set(t, "stationA", towns[i]);
                    Set(t, "stationB", towns[i + 1]);
                    Set(t, "length", 1000f);
                    defs.Add(t);
                }
                Db = ScriptableObject.CreateInstance<DefinitionDatabase>();
                Db.SetDefinitions(defs.ToArray());
                Bal.starterLocomotive = Loco;
                Bal.starterWagons = new List<WagonDef> { coach, box };
                Bal.starterRouteFrom = towns[0];
                Bal.starterRouteTo = towns[1];
                Bal.defaultDelivery = crates;
                Bal.dockSeconds = 4f;
                Bal.loadSeconds = 10f;
                Bal.loadSecondsPerPassengerWagon = 2f;
                Bal.loadSecondsPerCargoWagon = 3f;
                Bal.loadReferenceSpeed = 10f;
                Bal.unloadShare = 0.4f;
                Bal.hornHurry = 5f;
                Bal.hornAheadSeconds = 15f;
                Bal.hornRestCut = 0.5f;
                Bal.wagonWearPerSlot = 0f;
                Bal.wearPerDistanceUnit = wearPerLeg / 1000f;
                Fleet = Make();
                Fleet.EnsureStarterFleet();
                Line("a", "b", "c");
            }

            public FleetManager Make() => new FleetManager(Db, Bal, RailNetwork.FromDatabase(Db), Wallet);

            public void Line(params string[] stops)
            {
                Train.route = new RouteData { mode = RouteMode.PingPong, stops = new List<string>(stops) };
                Train.stopIndex = 0;
                Train.nextStopIndex = 1;
            }

            public void Run(double seconds, double step = 0.1d)
            {
                for (double t = 0d; t < seconds - 1e-9; t += step) Fleet.Simulate(Math.Min(step, seconds - t));
            }

            public void Arrive()
            {
                Assert.IsFalse(Train.docked);
                Fleet.Simulate(Fleet.GetSecondsToNextStop(Train) + 1e-3);
                Assert.IsTrue(Train.docked, "arrived");
            }

            public double SecondsUntilItLeaves()
            {
                for (double t = 0d; t < 5000d; t += 0.05d)
                {
                    if (!Train.docked) return t;
                    Fleet.Simulate(0.05d);
                }
                Assert.Fail("Never left.");
                return 0d;
            }
        }

        [SetUp] public void SetUp() => EventBus.Clear();
        [TearDown] public void TearDown() => EventBus.Clear();

        // ------------------------------------------------------------------ Stops

        [Test]
        public void AStop_TakesTimeForEveryWagon_AndFasterTrainsLoadFaster()
        {
            Rig r = new Rig();
            Assert.AreEqual(19d, r.Fleet.GetStopSeconds(r.Fleet.GetStats(r.Train)), 1e-4);
            r.Train.wagons.Add(new WagonState { defId = "box" });
            Assert.AreEqual(22d, r.Fleet.GetStopSeconds(r.Fleet.GetStats(r.Train)), 1e-4);
            Rig fast = new Rig(speed: 20f);
            Assert.AreEqual(4d + 7.5d, fast.Fleet.GetStopSeconds(fast.Fleet.GetStats(fast.Train)), 1e-4);
        }

        [Test]
        public void EverybodyGetsOffFirst_ThenOn_ThenItLeavesByItself()
        {
            Rig r = new Rig();
            r.Arrive();
            Assert.AreEqual(StopPhase.Unloading, FleetManager.GetStopPhase(r.Train));
            r.Run(7.9d);
            Assert.AreEqual(StopPhase.Unloading, FleetManager.GetStopPhase(r.Train));
            r.Run(0.3d);
            Assert.AreEqual(StopPhase.Loading, FleetManager.GetStopPhase(r.Train));
            Assert.AreEqual(8.2d / 19d, FleetManager.GetStopProgress(r.Train), 0.01d);
            Assert.AreEqual(19d - 8.2d, r.SecondsUntilItLeaves(), 0.1d, "nobody has to do anything");
            Assert.AreEqual(StopPhase.None, FleetManager.GetStopPhase(r.Train));
        }

        [Test]
        public void WithoutLoadingTimes_AStopIsTheOldOne()
        {
            Rig r = new Rig();
            r.Bal.loadSeconds = r.Bal.loadSecondsPerCargoWagon = r.Bal.loadSecondsPerPassengerWagon = 0f;
            r.Arrive();
            Assert.AreEqual(4d, r.SecondsUntilItLeaves(), 0.06d);
        }

        [Test]
        public void RapidTransit_AndUpgrades_ChangeTheStops()
        {
            Rig r = new Rig();
            Set(r.Loco, "role", LocomotiveRole.RapidTransit);
            r.Bal.rapidTransitStopTime = 0.5f;
            Assert.AreEqual(9.5d, r.Fleet.GetStopSeconds(r.Fleet.GetStats(r.Train)), 1e-4);
            Set(r.Loco, "role", LocomotiveRole.Standard);
            Set(r.Loco, "modifiers", new List<StatModifier> { new StatModifier { stat = StatType.StopPenalty, op = ModifierOp.Multiply, value = 1.1f } });
            Assert.AreEqual(20.9d, r.Fleet.GetStopSeconds(r.Fleet.GetStats(r.Train)), 1e-4);
        }

        [Test]
        public void AwayInOneGo_IsTheSameAsWatching()
        {
            Rig live = new Rig(0.05f), away = new Rig(0.05f);
            live.Run(3000d);
            away.Fleet.Simulate(3000d);
            Assert.AreEqual(live.Train.tripsCompleted, away.Train.tripsCompleted);
            Assert.AreEqual(live.Train.docked, away.Train.docked);
            Assert.AreEqual(live.Train.dockRemaining, away.Train.dockRemaining, 1e-3);
            Assert.AreEqual(live.Wallet.Money.ToDouble(), away.Wallet.Money.ToDouble(), 1e-6);
        }

        [Test]
        public void TheIncomeShown_CountsTheStops()
        {
            Rig r = new Rig();
            LineEstimate slow = r.Fleet.EstimateLine(r.Train);
            double drive = slow.RoundSeconds - 4d * 19d;
            r.Bal.loadSeconds = r.Bal.loadSecondsPerCargoWagon = r.Bal.loadSecondsPerPassengerWagon = 0f;
            LineEstimate quick = r.Fleet.EstimateLine(r.Train);
            Assert.AreEqual(drive + 4d * 4d, quick.RoundSeconds, 1e-3);
            Assert.Less(slow.IncomePerMinute.ToDouble(), quick.IncomePerMinute.ToDouble());
        }

        [Test]
        public void OnTheWayToANewLine_ItUnloads_ThenPassesThroughEmpty_ThenLoads()
        {
            Rig r = new Rig();
            Assert.IsTrue(r.Fleet.TrySetRoute(r.Train.id, new RouteData { mode = RouteMode.PingPong, stops = new List<string> { "a", "b" } }, out string why), why);
            r.Arrive(); // at b, still with the old line's passengers
            Assert.AreEqual(4d + 6d, r.Train.dockTotal, 1e-4, "only getting off");
            Assert.AreEqual(StopPhase.Unloading, FleetManager.GetStopPhase(r.Train));
            r.SecondsUntilItLeaves();
            r.Arrive(); // at a: the line starts
            Assert.IsFalse(r.Train.toStart);
            Assert.AreEqual(4d + 9d, r.Train.dockTotal, 1e-4, "only getting on");
            Assert.AreEqual(StopPhase.Loading, FleetManager.GetStopPhase(r.Train));
        }

        // ------------------------------------------------------------------ The horn

        [Test]
        public void TheHorn_MakesTheRestOfTheStopFiveTimesFaster()
        {
            Rig r = new Rig();
            HornBlown heard = default;
            EventBus.Subscribe<HornBlown>(e => heard = e);
            r.Arrive();
            r.Run(4d);
            Assert.AreEqual(HornEffect.Hurry, r.Fleet.BlowHorn(r.Train.id));
            Assert.AreEqual(HornEffect.Hurry, heard.Effect);
            Assert.AreEqual(3d, r.Fleet.GetLoadingSecondsLeft(r.Train), 1e-3);
            Assert.AreEqual(HornEffect.Sound, r.Fleet.BlowHorn(r.Train.id), "again is only noise");
            Assert.AreEqual(3d, r.SecondsUntilItLeaves(), 0.06d);
            Assert.IsFalse(r.Train.hurried, "the next stop starts anew");
            r.Arrive();
            Assert.AreEqual(19d, r.SecondsUntilItLeaves(), 0.06d);
        }

        [Test]
        public void BlownShortlyBefore_ItCountsForTheStopAhead()
        {
            Rig r = new Rig();
            Assert.AreEqual(HornEffect.Sound, r.Fleet.BlowHorn(r.Train.id), "far away: only noise");
            Assert.IsFalse(r.Train.hurried);
            r.Fleet.Simulate(r.Fleet.GetSecondsToNextStop(r.Train) - 10d);
            Assert.AreEqual(HornEffect.Ahead, r.Fleet.BlowHorn(r.Train.id));
            r.Arrive();
            Assert.AreEqual(19d / 5d, r.SecondsUntilItLeaves(), 0.06d);
        }

        [Test]
        public void TheHorn_HalvesTheRestThatIsLeft_OncePerRest_AndItStillGetsFresh()
        {
            Rig r = RestingAtTheEnd();
            r.Run(10d);
            double rest = r.Train.restRemaining, condition = r.Train.condition;
            Assert.Greater(rest, 19d);
            Assert.AreEqual(HornEffect.Resting, r.Fleet.GetHornEffect(r.Train), "the button is lit");
            Assert.AreEqual(HornEffect.Resting, r.Fleet.BlowHorn(r.Train.id));
            Assert.AreEqual(rest * 0.5d, r.Train.restRemaining, 1e-6, "at once");
            Assert.AreEqual(condition, r.Train.condition, 1e-9);
            r.Fleet.Simulate(0.01d);
            Assert.AreEqual(condition, r.Train.condition, 1e-3, "no jump");
            double left = r.Train.restRemaining;
            Assert.AreEqual(HornEffect.Sound, r.Fleet.BlowHorn(r.Train.id), "again is only noise");
            Assert.AreEqual(left, r.Train.restRemaining, 1e-9);
            r.Fleet.Simulate(left - 0.01d);
            Assert.AreEqual(1d, r.Train.condition, 1e-3, "fresh all the same");
            Assert.AreEqual(0.01d, r.SecondsUntilItLeaves(), 0.06d);

            r.Arrive(); // the middle
            r.SecondsUntilItLeaves();
            r.Arrive(); // the other end
            Assert.AreEqual(HornEffect.Resting, r.Fleet.BlowHorn(r.Train.id), "the next rest can be shortened again");
        }

        [Test]
        public void BlownBeforeTheEndOfTheLine_TheRestCanStillBeShortened()
        {
            Rig r = new Rig(0.1f);
            r.Arrive();
            r.SecondsUntilItLeaves();
            r.Fleet.Simulate(r.Fleet.GetSecondsToNextStop(r.Train) - 5d);
            Assert.AreEqual(HornEffect.Ahead, r.Fleet.BlowHorn(r.Train.id));
            r.Arrive();
            double rest = r.Train.restRemaining;
            Assert.AreEqual(HornEffect.Resting, r.Fleet.BlowHorn(r.Train.id));
            Assert.AreEqual(rest * 0.5d, r.Train.restRemaining, 1e-6);
        }

        [Test]
        public void AShortenedRest_IsSaved_AndIsTheSameAwayAsWatched()
        {
            Rig live = RestingAtTheEnd();
            live.Fleet.BlowHorn(live.Train.id);
            FleetManager away = live.Make();
            away.Restore(live.Fleet.Capture());
            Assert.AreEqual(HornEffect.Sound, away.GetHornEffect(away.Trains[0]), "not twice after loading");
            live.Run(500d);
            away.Simulate(500d);
            Assert.AreEqual(live.Train.tripsCompleted, away.Trains[0].tripsCompleted);
            Assert.AreEqual(live.Train.condition, away.Trains[0].condition, 1e-6);
            Assert.AreEqual(live.Train.restRemaining, away.Trains[0].restRemaining, 1e-3);
        }

        [Test]
        public void WithoutARestCut_ARestStaysAsLong()
        {
            Rig r = RestingAtTheEnd();
            r.Bal.hornRestCut = 0f;
            double rest = r.Train.restRemaining;
            Assert.AreEqual(HornEffect.Sound, r.Fleet.BlowHorn(r.Train.id));
            Assert.AreEqual(rest, r.SecondsUntilItLeaves(), 0.1d);
        }

        private static Rig RestingAtTheEnd()
        {
            Rig r = new Rig(0.1f);
            r.Arrive();
            r.SecondsUntilItLeaves();
            r.Arrive(); // the end of the line
            Assert.IsTrue(r.Train.IsResting);
            return r;
        }

        [Test]
        public void WithAHurryOfOne_TheHornIsOnlyANoise()
        {
            Rig r = new Rig();
            r.Bal.hornHurry = 1f;
            r.Arrive();
            Assert.AreEqual(HornEffect.Sound, r.Fleet.BlowHorn(r.Train.id));
            Assert.AreEqual(19d, r.SecondsUntilItLeaves(), 0.06d);
        }

        [Test]
        public void AStopUnderWay_IsSaved_AndOldSavesWork()
        {
            Rig r = new Rig();
            r.Arrive();
            r.Run(5d);
            r.Fleet.BlowHorn(r.Train.id);
            FleetManager loaded = r.Make();
            loaded.Restore(r.Fleet.Capture());
            TrainState t = loaded.Trains[0];
            Assert.IsTrue(t.hurried);
            Assert.AreEqual(r.Train.dockTotal, t.dockTotal, 1e-6);
            Assert.AreEqual(r.Fleet.GetLoadingSecondsLeft(r.Train), loaded.GetLoadingSecondsLeft(t), 1e-6);

            t.hurried = false;
            t.dockTotal = t.dockUnload = 0d; // a save from before this
            t.dockRemaining = 6d;
            FleetManager old = r.Make();
            old.Restore(loaded.Capture());
            Assert.AreEqual(StopPhase.Loading, FleetManager.GetStopPhase(old.Trains[0]));
            Assert.AreEqual(0d, FleetManager.GetStopProgress(old.Trains[0]), 1e-6);
            old.Simulate(6.5d);
            Assert.IsFalse(old.Trains[0].docked);
        }

        // ------------------------------------------------------------------ People

        private static StationCrowdDef People()
        {
            StationCrowdDef d = ScriptableObject.CreateInstance<StationCrowdDef>();
            d.perPassengerWagon = 3;
            d.perCargoWagon = 2;
            Sprite s = Sprite.Create(new Texture2D(4, 8), new Rect(0f, 0f, 4f, 8f), Vector2.zero);
            d.passengers.Add(new CrowdPerson { name = "p", walk = { s, s } });
            d.porters.Add(new CrowdPerson { name = "c", walk = { s } });
            return d;
        }

        private static readonly CrowdCar[] Cars =
        {
            new CrowdCar { Rect = new Rect(-300f, 0f, 140f, 50f) },
            new CrowdCar { Rect = new Rect(-450f, 0f, 140f, 50f), Cargo = true },
        };

        [Test]
        public void PeopleGetOffBeforeOthersGetOn_AndNobodyIsLeftWhenItLeaves()
        {
            StationCrowdDef def = People();
            StationCrowd crowd = new StationCrowd();
            crowd.Plan(def, Cars, 19d, 8d, 2d, true, 1f, 5);
            Assert.AreEqual(2 * (def.perPassengerWagon + def.perCargoWagon), crowd.Walkers.Count);
            foreach (StationCrowd.Walker w in crowd.Walkers)
            {
                if (w.GetsOff) Assert.That(w.From >= 2d - 1e-6 && w.To <= 8d + 1e-6, $"off {w.From}..{w.To}");
                else Assert.That(w.From >= 8d - 1e-6 && w.To <= 17d + 1e-6, $"on {w.From}..{w.To}");
                Assert.IsTrue(StationCrowd.TryPlace(w, w.From, out StationCrowd.Pose first));
                Assert.IsTrue(StationCrowd.TryPlace(w, w.To - 1e-6, out StationCrowd.Pose last));
                Assert.AreEqual(w.GetsOff ? w.Door : w.Away, first.X, 0.1f);
                Assert.AreEqual(w.GetsOff ? w.Away : w.Door, last.X, 0.1f);
                Assert.AreEqual(last.X < first.X, first.FacesLeft, "looks where it walks");
                Assert.IsFalse(StationCrowd.TryPlace(w, 19d, out _));
            }
        }

        [Test]
        public void BoredPassengersStayAway_AndAnEmptyTrainOnlyLetsPeopleOff()
        {
            StationCrowdDef def = People();
            StationCrowd crowd = new StationCrowd();
            crowd.Plan(def, new[] { Cars[0] }, 19d, 8d, 2d, true, 0.6f, 5);
            Assert.AreEqual(4, crowd.Walkers.Count, "2 of 3, each way");
            crowd.Plan(def, Cars, 10d, 10d, 2d, false, 1f, 5);
            foreach (StationCrowd.Walker w in crowd.Walkers) Assert.IsTrue(w.GetsOff);
            crowd.Plan(def, Array.Empty<CrowdCar>(), 19d, 8d, 2d, true, 1f, 5);
            Assert.AreEqual(0, crowd.Walkers.Count);
        }
    }
}
