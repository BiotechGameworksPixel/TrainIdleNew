using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.Game;
using TrainIdle.Game.UI;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>The console's levers: brake and speed, more wear, the hot engine, bored passengers and spoiled freight.</summary>
    public class DrivingTests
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

        /// <summary>a — b — c — d in a row, speed 10. d wants careful handling.</summary>
        private sealed class Rig
        {
            public readonly GameBalance Bal = ScriptableObject.CreateInstance<GameBalance>();
            public readonly Wallet Wallet = new Wallet();
            public readonly FleetManager Fleet;
            public readonly TrainState Train;
            public readonly StationDef[] Towns = new StationDef[4];

            public Rig(float length = 1000f, float wearPerLeg = 0f, bool people = true, bool freight = true)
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
                for (int i = 0; i < 4; i++) defs.Add(Towns[i] = Def<StationDef>("abcd"[i].ToString()));
                Set(Towns[3], "cargoLean", -1f); // careful
                for (int i = 0; i < 3; i++)
                {
                    TrackDef t = Def<TrackDef>("t" + i);
                    Set(t, "stationA", Towns[i]);
                    Set(t, "stationB", Towns[i + 1]);
                    Set(t, "length", length);
                    defs.Add(t);
                }
                DefinitionDatabase db = ScriptableObject.CreateInstance<DefinitionDatabase>();
                db.SetDefinitions(defs.ToArray());
                Bal.starterLocomotive = loco;
                Bal.starterWagons = new List<WagonDef>();
                if (people) Bal.starterWagons.Add(coach);
                if (freight) Bal.starterWagons.Add(box);
                Bal.starterRouteFrom = Towns[0];
                Bal.starterRouteTo = Towns[1];
                Bal.defaultDelivery = crates;
                Bal.dockSeconds = 5f;
                Bal.wagonWearPerSlot = 0f;
                Bal.wearPerDistanceUnit = wearPerLeg / length;
                Fleet = new FleetManager(db, Bal, RailNetwork.FromDatabase(db), Wallet);
                Fleet.EnsureStarterFleet();
                Train = Fleet.Trains[0];
            }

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

            public void Until(Func<bool> done, string what)
            {
                for (int i = 0; i < 400000; i++)
                {
                    if (done()) return;
                    Fleet.Simulate(0.1d);
                }
                Assert.Fail("Never: " + what);
            }
        }

        [SetUp] public void SetUp() => EventBus.Clear();
        [TearDown] public void TearDown() => EventBus.Clear();

        // ------------------------------------------------------------------ Levers

        [Test]
        public void TopSlider_GoesFromFreshToWornOut()
        {
            Rig rig = new Rig();
            float floor = rig.Fleet.GetConditionFloor(rig.Train);
            rig.Train.condition = 1d;
            Assert.AreEqual(0f, ControlPanelView.WornOut(rig.Fleet, rig.Train), 1e-4f);
            rig.Train.condition = (1d + floor) * 0.5d;
            Assert.AreEqual(0.5f, ControlPanelView.WornOut(rig.Fleet, rig.Train), 1e-3f);
            rig.Train.condition = floor;
            Assert.AreEqual(1f, ControlPanelView.WornOut(rig.Fleet, rig.Train), 1e-3f, "as worn as it gets");
        }

        [Test]
        public void Console_HasTheLineSwitchUnderTheMap()
        {
            GameObject panel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/Widget/PF_ControlPanel.prefab");
            Assert.IsNotNull(panel.transform.Find("WearBar/Knob"));
            Assert.IsNotNull(panel.transform.Find("Readout"));
            Assert.IsNull(panel.transform.Find("PreviousLine"), "the arrows are gone from the panel");
            Assert.IsNotNull(panel.transform.Find("BrakeReset").GetComponent<UnityEngine.UI.Button>());
            Assert.IsNotNull(panel.transform.Find("SpeedReset").GetComponent<UnityEngine.UI.Button>());
            GameObject map = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/PF_MiniMapDevice.prefab");
            LineSwitchView lines = map.GetComponentInChildren<LineSwitchView>(true);
            Assert.IsNotNull(lines);
            Assert.AreEqual(2, lines.GetComponentsInChildren<UnityEngine.UI.Button>(true).Length);
        }

        [Test]
        public void Levers_ChangeTheSpeed_AndTheTrainKeepsItsPlace()
        {
            Rig rig = new Rig(10000f);
            rig.Run(60d);
            Assert.AreEqual(10d, rig.Fleet.GetCurrentSpeed(rig.Train), 1e-3, "the middle is the normal speed");
            float before = rig.Fleet.GetNormalizedProgress(rig.Train);
            rig.Fleet.SetSpeedLever(rig.Train.id, 1f);
            rig.Run(0.1d);
            Assert.AreEqual(before, rig.Fleet.GetNormalizedProgress(rig.Train), 0.001f, "no jump along the track");
            Assert.Less(rig.Fleet.GetCurrentSpeed(rig.Train), 11d, "it needs a moment to pick up speed");
            rig.Run(5d);
            Assert.AreEqual(15d, rig.Fleet.GetCurrentSpeed(rig.Train), 1e-3);
            rig.Fleet.SetSpeedLever(rig.Train.id, -1f);
            rig.Run(5d);
            Assert.AreEqual(5d, rig.Fleet.GetCurrentSpeed(rig.Train), 1e-3);
            rig.Fleet.SetSpeedLever(rig.Train.id, 0f);
            rig.Fleet.SetBrake(rig.Train.id, 1f);
            rig.Run(5d);
            Assert.AreEqual(2.5d, rig.Fleet.GetCurrentSpeed(rig.Train), 1e-3, "the brake takes 75%, never all");
            rig.Fleet.SetBrake(rig.Train.id, 0f);
            rig.Run(5d);
            Assert.AreEqual(10d, rig.Fleet.GetCurrentSpeed(rig.Train), 1e-3);
        }

        [Test]
        public void Brake_LetsGo_OverTimeAway_AndIsNotSaved()
        {
            Rig rig = new Rig(10000f);
            rig.Fleet.SetSpeedLever(rig.Train.id, 0.4f);
            rig.Fleet.SetBrake(rig.Train.id, 1f);
            rig.Run(5d);
            string save = rig.Fleet.Capture();
            rig.Fleet.Restore(save);
            TrainState loaded = rig.Fleet.Trains[0];
            Assert.AreEqual(0f, loaded.brake);
            Assert.AreEqual(0.4f, loaded.speedLever, 1e-5f, "the speed lever stays where it was");
            rig.Fleet.SetBrake(loaded.id, 1f);
            rig.Fleet.Simulate(40d);
            Assert.AreEqual(0f, loaded.brake);
        }

        [Test]
        public void OldSaves_DriveAtNormalSpeed()
        {
            Rig rig = new Rig(10000f);
            string save = rig.Fleet.Capture();
            foreach (string field in new[] { "speedLever", "drive", "engineHeat", "slowSeconds", "freightSlowSeconds", "brokenDown", "breakdownRemaining" })
                save = System.Text.RegularExpressions.Regex.Replace(save, $"\"{field}\":[^,}}]+,", "");
            StringAssert.DoesNotContain("speedLever", save);
            rig.Fleet.Restore(save);
            rig.Run(30d);
            Assert.AreEqual(10d, rig.Fleet.GetCurrentSpeed(rig.Fleet.Trains[0]), 1e-3);
        }

        // ------------------------------------------------------------------ Wear and rest

        [Test]
        public void Faster_WearsMore_SoItRestsLonger()
        {
            double Rest(float lever)
            {
                Rig rig = new Rig(1000f, 0.1f);
                rig.Fleet.SetSpeedLever(rig.Train.id, lever);
                rig.Train.drive = rig.Fleet.WantedDrive(rig.Train);
                rig.Until(() => rig.Train.IsResting, "rests");
                return rig.Train.restTotal;
            }
            double slow = Rest(-0.5f), normal = Rest(0f), fast = Rest(1f);
            Assert.Greater(normal, slow);
            Assert.AreEqual(Math.Pow(1.5d, 3d), fast / normal, 0.05d, "wear x1.84, rest that squared");
        }

        [Test]
        public void Estimate_FollowsTheSpeedLever_ButPricesDoNot()
        {
            Rig rig = new Rig(1000f, 0.1f);
            double income = rig.Fleet.EstimateLine(rig.Train).IncomePerMinute.ToDouble(), check = rig.Fleet.GetOverhaulCost(rig.Train).ToDouble();
            rig.Fleet.SetSpeedLever(rig.Train.id, -1f);
            Assert.Less(rig.Fleet.EstimateLine(rig.Train).IncomePerMinute.ToDouble(), income);
            Assert.AreEqual(check, rig.Fleet.GetOverhaulCost(rig.Train).ToDouble(), check * 1e-6, "no cheap check-up by crawling");
        }

        // ------------------------------------------------------------------ Breaking down

        [Test]
        public void FullSpeed_ForLong_BreaksDown_LosesTheLoad_AndGoesBackToTheStart()
        {
            Rig rig = new Rig(6000f);
            rig.Line("a", "b", "c", "d");
            List<TroubleKind> told = new List<TroubleKind>();
            EventBus.Subscribe<TrainTrouble>(e => told.Add(e.Kind));
            rig.Fleet.SetSpeedLever(rig.Train.id, 1f);
            rig.Until(() => rig.Train.brokenDown, "breaks down");
            CollectionAssert.AreEqual(new[] { TroubleKind.RunningHot, TroubleKind.BrokeDown }, told, "a warning first");
            Assert.AreEqual(0f, rig.Train.speedLever, "the lever goes back to the middle");
            Assert.AreEqual(0d, rig.Fleet.GetCurrentSpeed(rig.Train));
            Assert.AreEqual(0f, rig.Fleet.GetTrainTotalCargoWeight(rig.Train), "the freight is lost");
            Assert.AreEqual(rig.Fleet.GetConditionFloor(rig.Train), rig.Train.condition, 1e-6);
            BigNumber money = rig.Wallet.LifetimeEarned;
            rig.Until(() => !rig.Train.brokenDown, "gets back");
            Assert.AreEqual("a", rig.Train.route.stops[rig.Train.stopIndex], "the first station of its line");
            Assert.AreEqual(4, rig.Train.route.stops.Count, "its line is still the same");
            Assert.IsTrue(rig.Train.IsResting);
            Assert.AreEqual(money.ToDouble(), rig.Wallet.LifetimeEarned.ToDouble(), 1e-6, "nobody aboard, nothing earned");
            rig.Until(() => rig.Wallet.LifetimeEarned > money, "earns again");
        }

        [Test]
        public void Breakdown_ComesAfterTheSameDriving_LiveAndAway()
        {
            double Drive(double step)
            {
                Rig rig = new Rig(100000f);
                rig.Fleet.SetSpeedLever(rig.Train.id, 1f);
                rig.Train.drive = 1.5f;
                double t = 0d;
                while (!rig.Train.brokenDown && t < 5000d) { rig.Fleet.Simulate(step); t += step; }
                return t;
            }
            Assert.AreEqual(900d, Drive(0.1d), 1d, "15 minutes at full speed");
            Assert.AreEqual(900d, Drive(45d), 45d);
        }

        [Test]
        public void StopsAndRests_DoNotSaveAnEngineThatStaysAtFullSpeed()
        {
            Rig rig = new Rig(1500f, 0.3f); // short trips, long rests
            rig.Fleet.SetSpeedLever(rig.Train.id, 1f);
            double driven = 0d;
            rig.Until(() => { if (!rig.Train.docked && !rig.Train.brokenDown) driven += 0.1d; return rig.Train.brokenDown; }, "breaks down");
            Assert.AreEqual(900d, driven, 30d);
        }

        [Test]
        public void ABitFaster_NeverBreaksDown_AndTheEngineCoolsAgain()
        {
            Rig rig = new Rig(100000f);
            rig.Fleet.SetSpeedLever(rig.Train.id, 0.5f);
            rig.Run(4000d, 1d);
            Assert.AreEqual(0d, rig.Train.engineHeat);
            rig.Fleet.SetSpeedLever(rig.Train.id, 1f);
            rig.Run(600d, 1d);
            Assert.Greater(rig.Train.engineHeat, 0.6d);
            rig.Fleet.SetSpeedLever(rig.Train.id, 0f);
            rig.Run(610d, 1d);
            Assert.AreEqual(0d, rig.Train.engineHeat, 1e-9);
            Assert.IsFalse(rig.Train.brokenDown);
        }

        [Test]
        public void BreakingDown_NearTheEnd_TakesTheShorterWayBack()
        {
            Rig rig = new Rig(1000f);
            rig.Line("a", "b", "c", "d");
            rig.Until(() => !rig.Train.docked && rig.Train.stopIndex == 1 && rig.Train.nextStopIndex == 0 && rig.Fleet.GetNormalizedProgress(rig.Train) > 0.5f, "is on its way home");
            float progress = rig.Fleet.GetNormalizedProgress(rig.Train);
            rig.Fleet.BreakDown(rig.Train);
            CollectionAssert.AreEqual(new[] { "b", "a" }, rig.Train.route.stops, "just goes on");
            Assert.AreEqual(progress, rig.Fleet.GetNormalizedProgress(rig.Train), 0.01f);

            Rig other = new Rig(1000f);
            other.Line("a", "b", "c", "d");
            other.Until(() => !other.Train.docked && other.Train.stopIndex == 2 && other.Train.nextStopIndex == 3 && other.Fleet.GetNormalizedProgress(other.Train) > 0.3f, "is on its way to d");
            float there = other.Fleet.GetNormalizedProgress(other.Train);
            other.Fleet.BreakDown(other.Train);
            CollectionAssert.AreEqual(new[] { "d", "c", "b", "a" }, other.Train.route.stops, "turns round");
            Assert.AreEqual(1f - there, other.Fleet.GetNormalizedProgress(other.Train), 0.01f, "at the same place on the track");
        }

        [Test]
        public void ANewRoute_AfterABreakdown_StillPaysNothingForTheLostLoad()
        {
            Rig rig = new Rig(1000f);
            rig.Run(50d);
            rig.Fleet.BreakDown(rig.Train);
            BigNumber money = rig.Wallet.LifetimeEarned;
            Assert.IsTrue(rig.Fleet.TrySetRoute(rig.Train.id, new RouteData { mode = RouteMode.PingPong, stops = new List<string> { "c", "d" } }, out string why), why);
            rig.Until(() => !rig.Train.toStart, "gets to c");
            Assert.AreEqual("c", rig.Train.route.stops[0]);
            Assert.IsFalse(rig.Train.brokenDown);
            Assert.AreEqual(money.ToDouble(), rig.Wallet.LifetimeEarned.ToDouble(), 1e-6);
        }

        // ------------------------------------------------------------------ Too slow

        /// <summary>Pay of a trip a → b (or c → d) after that many seconds of going too slow, compared with the normal pay.</summary>
        private static double PayAfterSlow(bool people, bool freight, string from, string to, double slowSeconds)
        {
            double Pay(double slow)
            {
                Rig rig = new Rig(1000f, 0f, people, freight);
                rig.Line(from, to);
                rig.Train.drive = 0.5f;
                rig.Fleet.SetSpeedLever(rig.Train.id, -1f);
                rig.Train.segmentTime = rig.Fleet.GetCurrentProfile(rig.Train).TotalTime - 0.05d;
                rig.Train.slowSeconds = rig.Train.freightSlowSeconds = slow;
                rig.Fleet.Simulate(0.1d);
                return rig.Train.lastTripIncome.ToDouble();
            }
            return Pay(slowSeconds) / Pay(0d);
        }

        [Test]
        public void TooSlow_CostsFares_LittleFreight_AndNearlyAllDelicateFreight()
        {
            Assert.AreEqual(1d, PayAfterSlow(true, true, "a", "b", 110d), 0.001d, "two minutes are free: time for a picture");
            Assert.AreEqual(0.6d * 0.7d, PayAfterSlow(true, false, "a", "b", 720d), 0.01d, "fewer passengers, each pays less");
            Assert.AreEqual(0.9d, PayAfterSlow(false, true, "a", "b", 720d), 0.01d, "ordinary freight -10%");
            Assert.AreEqual(0.1d, PayAfterSlow(false, true, "c", "d", 720d), 0.01d, "delicate freight -90%");
        }

        [Test]
        public void Passengers_ForgetAgain_AndFreshFreightIsFresh()
        {
            Rig rig = new Rig(3000f);
            int told = 0, count = 0;
            EventBus.Subscribe<TrainTrouble>(e => { if (e.Kind == TroubleKind.TooSlow) told++; });
            EventBus.Subscribe<PassengersTransported>(e => count = e.Count);
            rig.Fleet.SetSpeedLever(rig.Train.id, -1f);
            rig.Until(() => rig.Train.docked, "arrives");
            Assert.AreEqual(1, told);
            Assert.Less(count, 10, "some stay at home");
            Assert.AreEqual(0d, rig.Train.freightSlowSeconds);
            rig.Fleet.SetSpeedLever(rig.Train.id, 0f);
            rig.Run(1300d);
            Assert.AreEqual(0d, rig.Fleet.GetBoredom(rig.Train));
            Assert.AreEqual(10, count);
        }

        [Test]
        public void TimeAway_GivesTheSameAsLive()
        {
            double Money(double step, float lever)
            {
                Rig rig = new Rig(4000f, 0.05f);
                rig.Fleet.SetSpeedLever(rig.Train.id, lever);
                rig.Run(4d * 3600d, step);
                return rig.Wallet.LifetimeEarned.ToDouble();
            }
            foreach (float lever in new[] { -1f, 0.4f, 1f })
                Assert.AreEqual(1d, Money(24d, lever) / Money(0.1d, lever), 0.03d, $"lever {lever}");
        }

        // ------------------------------------------------------------------ The speed on the console

        [Test]
        public void Console_HasTheSpeed_ClearOfTheResetButtons()
        {
            GameObject console = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/Widget/PF_ControlPanel.prefab");
            RectTransform screen = console.transform.Find("SpeedDisplay") as RectTransform;
            Assert.IsNotNull(screen);
            Assert.IsNotNull(screen.GetComponent<UnityEngine.UI.Image>().sprite);
            UnityEditor.SerializedObject view = new UnityEditor.SerializedObject(console.GetComponent<ControlPanelView>());
            Assert.AreEqual(3, view.FindProperty("speedDigits").arraySize);
            Assert.AreEqual(10, view.FindProperty("digitSprites").arraySize);
            Assert.IsNotNull(view.FindProperty("speedTip").objectReferenceValue);
            foreach (string name in new[] { "BrakeReset", "SpeedReset" })
            {
                RectTransform reset = (RectTransform)console.transform.Find(name);
                Assert.GreaterOrEqual(reset.anchoredPosition.y - reset.sizeDelta.y, screen.anchoredPosition.y, name);
            }
            Assert.LessOrEqual(screen.sizeDelta.y - screen.anchoredPosition.y, ((RectTransform)console.transform).sizeDelta.y, "inside the console");
        }

        // ------------------------------------------------------------------ The handle

        [Test]
        public void Lever_StandsOnWholeArtPixels_BetweenItsEnds()
        {
            GameObject track = new GameObject("Track", typeof(RectTransform)), grip = new GameObject("Lever", typeof(RectTransform));
            try
            {
                ((RectTransform)track.transform).sizeDelta = new Vector2(10f, 110f);
                RectTransform g = (RectTransform)grip.transform;
                g.SetParent(track.transform, false);
                UiLever lever = track.AddComponent<UiLever>();
                lever.Configure(g, default, 2.5f);
                lever.Show(1f);
                Assert.AreEqual(55f, g.anchoredPosition.y, 1e-3f);
                lever.Show(0.5f);
                Assert.AreEqual(0f, g.anchoredPosition.y, 1e-3f);
                lever.Show(0.63f);
                Assert.AreEqual(0f, g.anchoredPosition.y % 2.5f, 1e-3f);
                lever.Show(-3f);
                Assert.AreEqual(-55f, g.anchoredPosition.y, 1e-3f);
            }
            finally { UnityEngine.Object.DestroyImmediate(track); }
        }
    }
}
