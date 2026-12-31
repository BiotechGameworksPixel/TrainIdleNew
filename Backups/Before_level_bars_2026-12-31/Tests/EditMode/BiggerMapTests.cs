using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.Game;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>The bigger map: what is visible, opening a neighbouring station for money, saving it, and the map's content.</summary>
    public sealed class BiggerMapTests
    {
        private readonly List<Object> made = new List<Object>();
        private StationDef home, next, far, behindRail;
        private TrackDef homeNext, nextFar, homeRail;
        private RailNetwork net;
        private NetworkAccess access;

        [SetUp]
        public void SetUp()
        {
            EventBus.Clear();
            RegionDef region = Make<RegionDef>("valley");
            home = Station("home", region, 0d);
            next = Station("next", region, 100d);
            far = Station("far", region, 1000d);
            behindRail = Station("behind_rail", region, 50d);
            homeNext = Track("home_next", home, next, 0);
            nextFar = Track("next_far", next, far, 0);
            homeRail = Track("home_rail", home, behindRail, 2);
            net = new RailNetwork(new[] { home, next, far, behindRail }, new[] { homeNext, nextFar, homeRail });
            access = new NetworkAccess(net, new DevelopmentManager());
        }

        [TearDown]
        public void TearDown()
        {
            access.Dispose();
            foreach (Object o in made) Object.DestroyImmediate(o);
            made.Clear();
            EventBus.Clear();
        }

        private T Make<T>(string id) where T : GameDefinition
        {
            T def = ScriptableObject.CreateInstance<T>();
            made.Add(def);
            SerializedObject so = new SerializedObject(def);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("displayName").stringValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();
            return def;
        }

        private StationDef Station(string id, RegionDef region, double price)
        {
            StationDef s = Make<StationDef>(id);
            SerializedObject so = new SerializedObject(s);
            so.FindProperty("region").objectReferenceValue = region;
            so.FindProperty("openPrice").doubleValue = price;
            so.ApplyModifiedPropertiesWithoutUndo();
            return s;
        }

        private TrackDef Track(string id, StationDef a, StationDef b, int rail)
        {
            TrackDef t = Make<TrackDef>(id);
            SerializedObject so = new SerializedObject(t);
            so.FindProperty("stationA").objectReferenceValue = a;
            so.FindProperty("stationB").objectReferenceValue = b;
            so.FindProperty("length").floatValue = 100f;
            so.FindProperty("requiredRailLevel").intValue = rail;
            so.ApplyModifiedPropertiesWithoutUndo();
            return t;
        }

        private static Wallet Purse(double money)
        {
            Wallet w = new Wallet();
            w.Add(new BigNumber(money));
            return w;
        }

        [Test]
        public void OnlyOpenStationsAndTheirNeighboursShow()
        {
            Assert.IsTrue(access.IsStationVisible(home));
            Assert.IsTrue(access.IsStationVisible(next), "next to an open one");
            Assert.IsFalse(access.IsStationUnlocked(next));
            Assert.IsFalse(access.IsStationVisible(far), "two stations away");
            Assert.IsTrue(access.IsTrackVisible(homeNext));
            Assert.IsFalse(access.IsTrackVisible(nextFar), "joins two locked stations");
            Assert.AreEqual("$100", access.GetStationLockTag(next));
        }

        [Test]
        public void OpeningCostsMoneyAndShowsTheNextOnes()
        {
            List<string> news = new List<string>();
            EventBus.Subscribe<StationUnlocked>(e => news.Add(e.StationId));
            Wallet wallet = Purse(150d);
            Assert.IsFalse(access.TryOpenStation(far, wallet, out _), "not a neighbour yet");
            Assert.IsTrue(access.TryOpenStation(next, wallet, out string why), why);
            Assert.AreEqual(50d, wallet.Money.ToDouble(), 1e-6);
            CollectionAssert.AreEqual(new[] { "next" }, news);
            Assert.IsTrue(access.IsTrackUnlocked(homeNext));
            Assert.IsTrue(access.IsStationVisible(far));
            Assert.IsFalse(access.TryOpenStation(far, wallet, out why), "too expensive");
            StringAssert.Contains("costs", why);
            Assert.AreEqual(50d, wallet.Money.ToDouble(), 1e-6, "nothing taken");
            Assert.IsFalse(access.TryOpenStation(next, wallet, out _), "already open");
        }

        [Test]
        public void AStationWithoutAUsableTrackIsNotSold()
        {
            Wallet wallet = Purse(1000d);
            Assert.IsTrue(access.IsStationVisible(behindRail));
            Assert.IsFalse(access.CanBeBought(behindRail));
            Assert.IsFalse(access.TryOpenStation(behindRail, wallet, out string why));
            StringAssert.Contains("Rail Lv.2", why);
            Assert.AreEqual("Rail 2", access.GetStationLockTag(behindRail));
            Assert.AreEqual(1000d, wallet.Money.ToDouble(), 1e-6);
        }

        [Test]
        public void BoughtStationsAreSaved()
        {
            Assert.IsTrue(access.TryOpenStation(next, Purse(100d), out _));
            string json = access.Capture();
            using (NetworkAccess loaded = new NetworkAccess(net, new DevelopmentManager()))
            {
                Assert.IsFalse(loaded.IsStationUnlocked(next));
                loaded.Restore(json);
                Assert.IsTrue(loaded.IsStationUnlocked(next));
                Assert.IsFalse(loaded.IsStationUnlocked(far));
            }
        }

        [Test]
        public void AnOlderSaveKeepsTheStationsItUses()
        {
            DefinitionDatabase db = All<DefinitionDatabase>().First();
            GameBalance balance = AssetDatabase.LoadAssetAtPath<GameBalance>("Assets/_Project/Data/GameBalance.asset");
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "TrainIdleTests_" + System.Guid.NewGuid().ToString("N"));
            GameContext ctx = new GameContext(db, balance, new SystemTimeProvider(), new SaveSystem(System.IO.Path.Combine(folder, "save.json")));
            try
            {
                ctx.Fleet.EnsureStarterFleet(true);
                ctx.Access.UnlockAll = true; // how the game ran before stations had a price
                TrainState train = ctx.Fleet.GetSelectedTrain();
                RouteData line = new RouteData { mode = RouteMode.PingPong, stops = new List<string> { "lakeside", "millbrook", "cedar_falls" } };
                Assert.IsTrue(ctx.Fleet.TrySetRoute(train.id, line, out string why), why);
                train.route = line; // as if it had arrived there
                ctx.Development.RecordCargoDelivery(ctx.Network.GetStation("ironvale_quarry"), 5d);
                ctx.Access.UnlockAll = false;
                Assert.IsFalse(ctx.Access.IsStationUnlocked("cedar_falls"));

                ctx.KeepUsedStationsOpen();
                Assert.IsTrue(ctx.Access.IsStationUnlocked("cedar_falls"), "a line stops there");
                Assert.IsTrue(ctx.Access.IsStationUnlocked("ironvale_quarry"), "it already got freight");
                Assert.IsFalse(ctx.Access.IsStationUnlocked("rosewater"), "never used");
            }
            finally
            {
                ctx.Dispose();
                if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
            }
        }

        // ---- The project's own map ----

        private static List<T> All<T>() where T : Object => AssetDatabase.FindAssets("t:" + typeof(T).Name)
            .Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g))).ToList();

        [Test]
        public void EveryStationCanBeReachedStepByStep()
        {
            RailNetwork real = new RailNetwork(All<StationDef>(), All<TrackDef>());
            using (NetworkAccess a = new NetworkAccess(real, new DevelopmentManager()))
            {
                Assert.IsTrue(real.Stations.Any(s => !a.IsStationVisible(s)), "everything shows at the start");
                Wallet rich = Purse(1e12);
                for (int i = 0; i < 100; i++)
                {
                    StationDef s = real.Stations.FirstOrDefault(a.CanBeBought);
                    if (s == null) break;
                    Assert.IsTrue(a.TryOpenStation(s, rich, out string why), why);
                }
                CollectionAssert.IsEmpty(real.Stations.Where(s => !a.IsStationUnlocked(s)).Select(s => s.Id), "stations nobody can ever open");
            }
        }

        [Test]
        public void StationsStandOnTheMapWithAPicture()
        {
            MapDef map = All<MapDef>().First(m => m.name == "Map_PineValley");
            foreach (StationDef s in All<StationDef>())
            {
                Assert.IsTrue(map.Bounds.Contains(s.MapPosition), $"{s.Id} is off the map");
                Assert.IsNotNull(s.MapTownSpriteAt(0), $"{s.Id} has no town picture");
                Assert.IsNotNull(s.MapTownSpriteAt(999), $"{s.Id} has no picture at a high level");
            }
            Assert.IsFalse(map.props.Any(p => p.sprite == null), "a map picture is missing");
        }
    }
}
