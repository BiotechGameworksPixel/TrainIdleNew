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
    /// <summary>The map window: the line's route, a new route with Cancel / Clear / Apply, and the regions.</summary>
    public sealed class MapPlanningTests
    {
        private string folder;
        private GameContext ctx;
        private MapPanel panel;
        private TrainState train;

        [SetUp]
        public void SetUp()
        {
            EventBus.Clear();
            DefinitionDatabase db = AssetDatabase.FindAssets("t:DefinitionDatabase")
                .Select(g => AssetDatabase.LoadAssetAtPath<DefinitionDatabase>(AssetDatabase.GUIDToAssetPath(g))).First();
            GameBalance balance = AssetDatabase.LoadAssetAtPath<GameBalance>("Assets/_Project/Data/GameBalance.asset");
            folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "TrainIdleTests_" + System.Guid.NewGuid().ToString("N"));
            ctx = GameContext.Create(db, balance, new SystemTimeProvider(), new SaveSystem(System.IO.Path.Combine(folder, "save.json")));
            ctx.Fleet.EnsureStarterFleet(true);
            ctx.Access.UnlockAll = true;
            train = ctx.Fleet.GetSelectedTrain();
            train.route = new RouteData { mode = RouteMode.PingPong, stops = new List<string> { "lakeside", "millbrook", "cedar_falls" } };
            train.toStart = false;
            GameObject go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(WidgetHudBuilder.PanelPrefabPath("Map")));
            go.SetActive(false); // only the planning, no window
            panel = go.GetComponent<MapPanel>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(panel.gameObject);
            RoutePlanPreview.Clear();
            GameContext.Clear();
            EventBus.Clear();
            if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
        }

        private StationDef Town(string id) => ctx.Network.GetStation(id);

        [Test]
        public void AClickPutsTheCurrentRouteAside_AndCancelBringsItBack()
        {
            Assert.IsFalse(panel.IsPlanning);
            panel.AddStop(Town("millbrook"));
            Assert.IsTrue(panel.IsPlanning);
            CollectionAssert.AreEqual(new[] { "millbrook" }, panel.Draft, "starts fresh");
            panel.AddStop(Town("lakeside"));
            Assert.AreEqual(2, panel.Draft.Count);

            panel.CancelPlan();
            Assert.IsFalse(panel.IsPlanning);
            CollectionAssert.IsEmpty(panel.Draft);
            CollectionAssert.AreEqual(new[] { "lakeside", "millbrook", "cedar_falls" }, train.route.stops, "the line is untouched");
        }

        [Test]
        public void TheNewRouteButtonStartsAnEmptyPlan()
        {
            panel.BeginNewRoute();
            Assert.IsTrue(panel.IsPlanning);
            CollectionAssert.IsEmpty(panel.Draft);
            panel.AddStop(Town("millbrook"));
            panel.BeginNewRoute();
            CollectionAssert.AreEqual(new[] { "millbrook" }, panel.Draft, "a second press doesn't throw the plan away");
        }

        [Test]
        public void TheEstimateSaysWhatOneRunBrings()
        {
            RouteEstimateView view = panel.transform.Find("Body/Side/Estimate").GetComponent<RouteEstimateView>();
            LineEstimate e = ctx.Fleet.EstimateLine(train);
            Assert.IsTrue(e.IsValid);
            Assert.AreEqual(e.IncomePerMinute.ToDouble() * e.RoundSeconds / 60d, RouteEstimateView.MoneyPerRun(e).ToDouble(), 0.01d);
            view.Show(e, RouteMode.PingPong);
            string Text(string part) => view.transform.Find(part + "/Value").GetComponent<TMPro.TMP_Text>().text;
            StringAssert.Contains(UiFormat.Duration(e.RoundSeconds), Text("RunTime"));
            StringAssert.Contains($"+${RouteEstimateView.MoneyPerRun(e)}", Text("RunMoney"));
            StringAssert.Contains($"+${e.IncomePerMinute}/min", Text("Efficiency"));
            view.Show(default, RouteMode.PingPong);
            StringAssert.Contains(">-</link>", Text("RunMoney"), "nothing to estimate");
        }

        [Test]
        public void ClearKeepsYouPlanning()
        {
            panel.AddStop(Town("millbrook"));
            panel.ClearDraft();
            Assert.IsTrue(panel.IsPlanning);
            CollectionAssert.IsEmpty(panel.Draft);
        }

        [Test]
        public void EditRouteStartsWithTheLinesOwnStops_AndApplyWaitsForAChange()
        {
            panel.SetMode(RouteMode.Loop);
            Assert.IsFalse(panel.IsPlanning, "only a plan has a mode to change");
            panel.EditRoute();
            Assert.IsTrue(panel.IsEditing);
            CollectionAssert.AreEqual(train.route.stops, panel.Draft);
            Assert.IsFalse(panel.CanApply(ctx), "nothing changed yet");
            panel.SetMode(RouteMode.Loop);
            Assert.IsTrue(panel.CanApply(ctx));
            Assert.AreEqual(RouteMode.PingPong, train.route.mode, "not before Apply");
            panel.SetMode(RouteMode.PingPong);
            Assert.IsFalse(panel.CanApply(ctx));
            Assert.IsTrue(panel.IsPlanning);
        }

        [Test]
        public void ApplyGivesTheLineTheNewRoute_AndEndsPlanning()
        {
            panel.AddStop(Town("millbrook"));
            panel.AddStop(Town("lakeside"));
            Assert.IsTrue(panel.ApplyDraft(out string why), why);
            Assert.IsFalse(panel.IsPlanning);
            CollectionAssert.AreEqual(new[] { "millbrook", "lakeside" }, FleetManager.LineOf(train).stops);
        }

        [Test]
        public void TheMapWindowHasItsParts()
        {
            Transform t = panel.transform;
            Assert.IsNull(t.Find("Body/MapView/Hint"));
            Assert.IsNotNull(t.Find("Body/MapView/RegionArrows").GetComponent<UiStepper>());
            Assert.IsNull(t.Find("Body/PlanColumn"), "the stops have a window of their own");
            Assert.IsNotNull(t.Find("Body/Side/NewRouteButton").GetComponent<UiButton>());
            Assert.IsNotNull(t.Find("Body/Side/EditRouteButton").GetComponent<UiButton>());
            Transform route = AssetDatabase.LoadAssetAtPath<GameObject>(WidgetHudBuilder.PanelPrefabPath("Route")).transform;
            Assert.IsNotNull(route.Find("Body/LeftColumn/RouteMode/PingPongButton").GetComponent<UiButton>());
            Assert.IsNotNull(route.Find("Body/LeftColumn/RouteMode/LoopButton").GetComponent<UiButton>());
        }

        [Test]
        public void RegionsComeFromTheMap()
        {
            MapDef map = AssetDatabase.LoadAssetAtPath<MapDef>("Assets/_Project/Data/Map/Map_PineValley.asset");
            MapRegions all = new MapRegions(map), playable = new MapRegions(map, withLater: false);
            Assert.Greater(all.Count, 1);
            Assert.GreaterOrEqual(playable.Count, 1);
            for (int i = 0; i < playable.Count; i++) Assert.IsTrue(playable[i].IsPlayable);
            Assert.AreEqual(all.Count - 1, all.Step(0, -1), "round and round");
            Assert.AreEqual(0, all.Step(all.Count - 1, 1));
            foreach (StationDef s in ctx.Network.Stations)
                Assert.IsTrue(all[all.IndexAt(s.MapPosition)].IsPlayable, $"{s.Id} stands in a region that isn't there yet");
        }

        [Test]
        public void TheArrowsReachEveryRegion_AndTheViewKnowsWhereItIs()
        {
            MapDef map = AssetDatabase.LoadAssetAtPath<MapDef>("Assets/_Project/Data/Map/Map_PineValley.asset");
            MapRegions all = new MapRegions(map);
            GameObject view = new GameObject("View", typeof(RectTransform));
            try
            {
                ((RectTransform)view.transform).sizeDelta = new Vector2(850f, 515f);
                RectTransform content = (RectTransform)new GameObject("Content", typeof(RectTransform)).transform;
                content.SetParent(view.transform, false);
                content.sizeDelta = map.size;
                MapZoomPan zoom = view.AddComponent<MapZoomPan>();
                zoom.Content = content;
                for (int i = 0; i < all.Count; i++)
                {
                    zoom.CenterOn(all[i].Bounds.center, 1f / zoom.FitScale);
                    Assert.AreEqual(all[i].Name, all[Mathf.Max(0, all.IndexAt(zoom.Focus))].Name);
                }
            }
            finally { Object.DestroyImmediate(view); }
        }
    }
}
