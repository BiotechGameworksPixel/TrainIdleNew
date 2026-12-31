using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.EditorTools;
using TrainIdle.Game;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>Stations a line only passes through: pay, trip length, estimate, traffic, saves and the route column. Uses the real map.</summary>
    public sealed class PassThroughTests
    {
        private const string A = "lakeside", B = "millbrook", C = "cedar_falls";
        private string folder;
        private GameContext ctx;
        private MapPanel panel;
        private TrainState train;
        private FleetManager Fleet => ctx.Fleet;

        [SetUp]
        public void SetUp()
        {
            EventBus.Clear();
            DefinitionDatabase db = AssetDatabase.FindAssets("t:DefinitionDatabase")
                .Select(g => AssetDatabase.LoadAssetAtPath<DefinitionDatabase>(AssetDatabase.GUIDToAssetPath(g))).First();
            GameBalance balance = AssetDatabase.LoadAssetAtPath<GameBalance>("Assets/_Project/Data/GameBalance.asset");
            folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "TrainIdleTests_" + Guid.NewGuid().ToString("N"));
            ctx = GameContext.Create(db, balance, new SystemTimeProvider(), new SaveSystem(System.IO.Path.Combine(folder, "save.json")));
            Fleet.EnsureStarterFleet(true);
            ctx.Access.UnlockAll = true;
            Fleet.SetNewLineBonus(null); // it runs out while the train drives: the estimates would change
            train = Fleet.GetSelectedTrain();
            Put(Line(RouteMode.PingPong, A, "(" + B, C));
            GameObject go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(WidgetHudBuilder.PanelPrefabPath("Map")));
            go.SetActive(false);
            panel = go.GetComponent<MapPanel>();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(panel.gameObject);
            RoutePlanPreview.Clear();
            GameContext.Clear();
            EventBus.Clear();
            if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
        }

        /// <summary>"(id" = passes through.</summary>
        private static RouteData Line(RouteMode mode, params string[] stops)
        {
            RouteData line = new RouteData { mode = mode };
            foreach (string s in stops) line.Add(s.TrimStart('('), s[0] == '(');
            return line;
        }

        /// <summary>The train stands at the start of this line, ready to go.</summary>
        private void Put(RouteData line)
        {
            train.toStart = false;
            train.docked = true;
            train.stopIndex = 0;
            train.nextStopIndex = 0;
            train.direction = 1;
            train.dockRemaining = train.restRemaining = 0d;
            train.condition = 1d;
            train.cargo.Clear();
            train.route = line;
        }

        private float Length(string a, string b) => ctx.Network.FindTrack(a, b).Length;
        private StationDef Town(string id) => ctx.Network.GetStation(id);

        private List<TrainArrived> Drive(double seconds, double step)
        {
            List<TrainArrived> arrived = new List<TrainArrived>();
            Action<TrainArrived> note = e => arrived.Add(e);
            EventBus.Subscribe(note);
            for (double t = 0d; t < seconds - 1e-6; t += step) Fleet.Simulate(Math.Min(step, seconds - t));
            EventBus.Unsubscribe(note);
            return arrived;
        }

        [Test]
        public void TheTripGoesFromStopToStop()
        {
            RailLeg leg = ctx.Network.GetLeg(train.route, 0, 2);
            Assert.AreEqual(Length(A, B) + Length(B, C), leg.Length, 1e-2);
            int dir = 1;
            Assert.AreEqual(2, RailNetwork.NextStopIndex(train.route, 0, ref dir));
            Assert.AreEqual(0, RailNetwork.NextStopIndex(train.route, 2, ref dir));
            Assert.AreEqual(2, train.route.StopCount);
            Assert.AreEqual(2, FleetManager.CountStations(train.route), "no station bonus for a town it passes");
        }

        [Test]
        public void ItNeverStopsAtAPassedTown_ButIsSeenThere()
        {
            Fleet.Simulate(0.1d);
            HashSet<string> behind = new HashSet<string>();
            float distance = 0f;
            for (int i = 0; i < 100000 && !train.docked; i++)
            {
                TrainPlace place = Fleet.GetPlace(train);
                behind.Add(place.From);
                Assert.AreEqual(place.From == A, place.FromStop);
                Assert.AreEqual(place.To == C, place.ToStop);
                float now = (float)place.Position + (place.From == B ? Length(A, B) : 0f);
                Assert.GreaterOrEqual(now, distance - 0.01f);
                distance = now;
                Fleet.Simulate(1d);
            }
            CollectionAssert.AreEquivalent(new[] { A, B }, behind);
            Assert.AreEqual(C, Fleet.GetCurrentStation(train).Id);
        }

        [Test]
        public void LiveAndAway_PayTheSame_AndNothingAtThePassedTown()
        {
            double round = Fleet.EstimateLine(train).RoundSeconds * 2d;
            List<TrainArrived> live = Drive(round, 2d);
            Put(Line(RouteMode.PingPong, A, "(" + B, C));
            train.tripsCompleted = 0;
            List<TrainArrived> away = Drive(round, round);
            Assert.GreaterOrEqual(live.Count, 3);
            Assert.IsFalse(live.Concat(away).Any(e => e.StationId == B));
            CollectionAssert.AreEqual(live.Select(e => e.StationId), away.Select(e => e.StationId));
            double a = live.Sum(e => e.Income.ToDouble()), b = away.Sum(e => e.Income.ToDouble());
            Assert.AreEqual(a, b, a * 0.01d);
        }

        [TestCase(RouteMode.PingPong)]
        [TestCase(RouteMode.Loop)]
        public void TheEstimateIsWhatItReallyEarns(RouteMode mode)
        {
            RouteData line = mode == RouteMode.PingPong ? Line(mode, A, "(" + B, C) : Line(mode, A, "(" + B, C, "(" + B);
            Assert.IsTrue(ctx.Network.ValidateRoute(line, out string why), why);
            Put(line);
            LineEstimate e = Fleet.EstimateLine(train);
            Assert.AreEqual(2, e.Legs);
            const int rounds = 2; // before the towns grow
            double before = train.lifetimeEarnings.ToDouble();
            Drive(e.RoundSeconds * rounds, 5d);
            double earned = train.lifetimeEarnings.ToDouble() - before;
            Assert.AreEqual(e.IncomePerMinute.ToDouble() * e.RoundSeconds * rounds / 60d, earned, earned * 0.01d);
        }

        [Test]
        public void APassedTownGetsNoTraffic_TheOthersShareIt()
        {
            Dictionary<string, TownTraffic> t = Fleet.GetTraffic();
            Assert.IsFalse(t.ContainsKey(B));
            Assert.AreEqual(ctx.Balance.trafficPerLine, t.Values.Sum(x => x.Passengers + x.Freight), 1e-6);
        }

        [Test]
        public void RoutesThatMakeNoSenseAreRefused()
        {
            Assert.IsFalse(ctx.Network.ValidateRoute(Line(RouteMode.Loop, A, "(" + B, "(" + C, "(" + B), out _), "one stop");
            Assert.IsFalse(ctx.Network.ValidateRoute(Line(RouteMode.PingPong, C, B, "(" + A, B), out _), "turns at a town it passes");
            Assert.IsTrue(ctx.Network.ValidateRoute(Line(RouteMode.PingPong, A, "(" + B, C), out string why), why);
        }

        [Test]
        public void ANewRouteOnTheWay_FinishesTheTripThroughThePassedTown()
        {
            Fleet.Simulate(0.1d);
            Fleet.Simulate(20d);
            double left = Fleet.GetSecondsToNextStop(train);
            TrainPlace before = Fleet.GetPlace(train);
            Assert.IsTrue(Fleet.TrySetRoute(train.id, Line(RouteMode.PingPong, A, B), out string why), why);
            Assert.AreEqual(left, Fleet.GetSecondsToNextStop(train), 0.01d);
            Assert.AreEqual(before.Position, Fleet.GetPlace(train).Position, 0.1d);
            List<TrainArrived> arrived = Drive(left + 1d, 1d);
            Assert.AreEqual(C, arrived.Single().StationId);
            Assert.IsFalse(arrived[0].Income.IsZero, "the load still pays");
            for (int i = 0; i < 100000 && train.toStart; i++) Fleet.Simulate(1d);
            Assert.AreEqual(A, Fleet.GetCurrentStation(train).Id);
        }

        [Test]
        public void ABreakdownPastTheTown_TurnsBackFromWhereItIs()
        {
            Fleet.Simulate(0.1d);
            for (int i = 0; i < 100000 && Fleet.GetPlace(train).From != B; i++) Fleet.Simulate(1d);
            TrainPlace before = Fleet.GetPlace(train);
            Fleet.BreakDown(train);
            TrainPlace after = Fleet.GetPlace(train);
            Assert.AreEqual(C, after.From);
            Assert.AreEqual(B, after.To);
            Assert.AreEqual(before.Length - before.Position, after.Position, 0.5d);
        }

        [Test]
        public void SavesKeepIt_AndOlderSavesStopEverywhere()
        {
            string json = Fleet.Capture();
            Fleet.Restore(json);
            train = Fleet.Trains[0];
            Assert.IsTrue(train.route.Passes(1));

            string old = System.Text.RegularExpressions.Regex.Replace(json, "\"pass\":\\[[^\\]]*\\],?", "");
            StringAssert.DoesNotContain("pass\"", old);
            Fleet.Restore(old);
            train = Fleet.Trains[0];
            CollectionAssert.AreEqual(new[] { A, B, C }, train.route.stops);
            Assert.AreEqual(3, train.route.StopCount);
            Assert.AreEqual(3, Fleet.EstimateLine(train).Stations);
        }

        // ------------------------------------------------------------------ The route column

        [Test]
        public void TownsInBetweenAreFilledInAsPassed_AndAClickSwitchesThem()
        {
            panel.AddStop(Town(A));
            panel.AddStop(Town(C));
            CollectionAssert.AreEqual(new[] { A, B, C }, panel.Draft);
            Assert.IsTrue(panel.DraftPasses(1));
            panel.ToggleStop(1);
            Assert.IsFalse(panel.DraftPasses(1));
            panel.ToggleStop(1);
            Assert.IsTrue(panel.DraftPasses(1));
            panel.ToggleStop(0);
            panel.ToggleStop(2);
            Assert.IsFalse(panel.DraftPasses(0) || panel.DraftPasses(2), "the ends always stop");
            Assert.IsTrue(panel.ApplyDraft(out string why), why);
            Assert.IsTrue(FleetManager.LineOf(train).Passes(1));
        }

        [Test]
        public void AClickedTownIsAStop_AlsoWhenItLiesBetween()
        {
            panel.AddStop(Town(A));
            panel.AddStop(Town(B));
            panel.AddStop(Town(C));
            CollectionAssert.AreEqual(new[] { A, B, C }, panel.Draft);
            Assert.IsFalse(panel.DraftPasses(1));
            panel.RemoveStopAt(1);
            CollectionAssert.AreEqual(new[] { A, B, C }, panel.Draft, "still on the way");
            Assert.IsTrue(panel.DraftPasses(1));
            panel.RemoveStopAt(2);
            CollectionAssert.AreEqual(new[] { A }, panel.Draft, "nothing left to drive through for");
        }

        [Test]
        public void EditRouteLetsYouSwitchTheTownsOfTheLine()
        {
            panel.ToggleStop(1);
            Assert.IsFalse(panel.IsPlanning, "only in a plan");
            panel.EditRoute();
            panel.ToggleStop(1);
            Assert.IsTrue(panel.IsPlanning);
            CollectionAssert.AreEqual(new[] { A, B, C }, panel.Draft);
            Assert.IsFalse(panel.DraftPasses(1));
            Assert.IsTrue(train.route.Passes(1), "not before Apply");
            panel.CancelPlan();
            Assert.IsFalse(panel.IsPlanning);
        }

        [Test]
        public void TheWayBackOfALoopCanBecomeAStop()
        {
            panel.AddStop(Town(A));
            panel.AddStop(Town(C));
            panel.SetMode(RouteMode.Loop);
            RouteData way = new RouteData { stops = new List<string>(RoutePlanPreview.Stops) };
            if (way.stops.Count == 3) Assert.Ignore("a track joins the ends");
            panel.ToggleStop(3);
            Assert.AreEqual(4, panel.Draft.Count);
            Assert.IsFalse(panel.DraftPasses(3));
            panel.ToggleStop(3);
            Assert.IsTrue(panel.DraftPasses(3));
            panel.SetMode(RouteMode.PingPong);
            CollectionAssert.AreEqual(new[] { A, B, C }, panel.Draft, "there and back needs no way back");
            Assert.IsTrue(panel.ApplyDraft(out string why), why);
        }

        [Test]
        public void TheListShowsPassedTownsGreyedOut()
        {
            UiListRow row = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/Widget/PF_UiListRow.prefab")).GetComponent<UiListRow>();
            try
            {
                int clicks = 0;
                row.BeginFill().SetText("Millbrook", "Drives through").SetClick(() => clicks++, opens: false).SetState(false, true).EndFill();
                Assert.Less(row.GetComponentInChildren<CanvasGroup>().alpha, 0.9f);
                row.GetComponentInChildren<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.AreEqual(1, clicks);
            }
            finally { UnityEngine.Object.DestroyImmediate(row.gameObject); }
        }
    }
}
