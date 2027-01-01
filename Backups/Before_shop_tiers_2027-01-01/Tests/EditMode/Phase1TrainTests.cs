using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.Game;
using UnityEngine;

namespace TrainIdle.Tests
{
    public class Phase1TrainTests
    {
        private static void SetPrivateField(object target, string fieldName, object value)
        {
            System.Type t = target.GetType();
            while (t != null)
            {
                FieldInfo f = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
                if (f != null) { f.SetValue(target, value); return; }
                t = t.BaseType;
            }
            Assert.Fail($"Field '{fieldName}' not found on {target.GetType().Name}.");
        }

        private static T MakeDef<T>(string id) where T : GameDefinition
        {
            T def = ScriptableObject.CreateInstance<T>();
            def.name = id;
            SetPrivateField(def, "id", id);
            SetPrivateField(def, "displayName", id);
            return def;
        }

        private sealed class TestFixture
        {
            public DefinitionDatabase Db;
            public GameBalance Balance;
            public TrainSetDef Set;
            public LocomotiveDef Loco;
            public WagonDef Coach;
            public WagonDef Luxury;
            public WagonDef Boxcar;
            public StationDef StA, StB, StC, StD;
            public TrackDef TrAB, TrBC, TrCA;
            public Wallet Wallet;
            public RailNetwork Network;
            public FleetManager Fleet;

            public TestFixture(int setUpgradeLimit = 3)
            {
                Set = MakeDef<TrainSetDef>("set_1");
                SetPrivateField(Set, "upgradeLimit", setUpgradeLimit);

                Loco = MakeDef<LocomotiveDef>("loco_1");
                SetPrivateField(Loco, "set", Set);
                SetPrivateField(Loco, "baseSpeed", 10f);
                SetPrivateField(Loco, "acceleration", 5f);
                SetPrivateField(Loco, "wagonSlots", 3);
                SetPrivateField(Loco, "upgradeCost", new UpgradeCostCurve { baseMoney = 50d, growth = 2d });

                Coach = MakeDef<WagonDef>("coach");
                SetPrivateField(Coach, "set", Set);
                SetPrivateField(Coach, "category", WagonCategory.Passenger);
                SetPrivateField(Coach, "kind", WagonKind.Coach);
                SetPrivateField(Coach, "capacity", 10f);
                SetPrivateField(Coach, "comfort", 1f);
                SetPrivateField(Coach, "craftMoney", 40d);
                SetPrivateField(Coach, "upgradeCost", new UpgradeCostCurve { baseMoney = 20d, growth = 2d });

                Luxury = MakeDef<WagonDef>("luxury");
                SetPrivateField(Luxury, "set", Set);
                SetPrivateField(Luxury, "category", WagonCategory.Passenger);
                SetPrivateField(Luxury, "kind", WagonKind.Luxury);
                SetPrivateField(Luxury, "capacity", 10f);
                SetPrivateField(Luxury, "comfort", 3f);
                SetPrivateField(Luxury, "craftMoney", 80d);

                Boxcar = MakeDef<WagonDef>("boxcar");
                SetPrivateField(Boxcar, "set", Set);
                SetPrivateField(Boxcar, "category", WagonCategory.Cargo);
                SetPrivateField(Boxcar, "capacity", 20f);
                SetPrivateField(Boxcar, "passiveIncome", 0.5d);
                SetPrivateField(Boxcar, "craftMoney", 50d);

                StA = MakeDef<StationDef>("st_a");
                StB = MakeDef<StationDef>("st_b");
                StC = MakeDef<StationDef>("st_c");
                StD = MakeDef<StationDef>("st_d"); // disconnected

                TrAB = MakeTrack("tr_ab", StA, StB, 100f);
                TrBC = MakeTrack("tr_bc", StB, StC, 80f);
                TrCA = MakeTrack("tr_ca", StC, StA, 120f);

                Db = ScriptableObject.CreateInstance<DefinitionDatabase>();
                Db.SetDefinitions(new GameDefinition[] { Set, Loco, Coach, Luxury, Boxcar, StA, StB, StC, StD, TrAB, TrBC, TrCA });

                Balance = ScriptableObject.CreateInstance<GameBalance>();
                Balance.startingMoney = 100d;
                Balance.starterLocomotive = Loco;
                Balance.starterWagons = new List<WagonDef> { Coach, Boxcar };
                Balance.starterRouteFrom = StA;
                Balance.starterRouteTo = StB;
                Balance.dockSeconds = 2f;
                Balance.restMinutes = 5f;
                Balance.passengerFarePerUnit = 0.05d;
                Balance.cargoRatePerUnit = 0.02d;
                Balance.sellRefund = 0.5f;

                Wallet = new Wallet();
                Network = RailNetwork.FromDatabase(Db);
                Fleet = new FleetManager(Db, Balance, Network, Wallet);
            }

            private static TrackDef MakeTrack(string id, StationDef a, StationDef b, float len)
            {
                TrackDef tr = MakeDef<TrackDef>(id);
                SetPrivateField(tr, "stationA", a);
                SetPrivateField(tr, "stationB", b);
                SetPrivateField(tr, "length", len);
                return tr;
            }
        }

        [SetUp] public void SetUp() => EventBus.Clear();
        [TearDown] public void TearDown() => EventBus.Clear();

        [Test]
        public void TravelProfile_TrapezoidalAndTriangular_ReachesExactDistance()
        {
            // Cruise case: d=100, vmax=10, a=5 => t_acc=2 (d_acc=10), cruise=80/10=8s, total=12s
            TravelProfile cruise = new TravelProfile(100d, 10d, 5d);
            Assert.AreEqual(12d, cruise.TotalTime, 1e-9);
            Assert.AreEqual(0d, cruise.PositionAt(0d), 1e-9);
            Assert.AreEqual(10d, cruise.SpeedAt(5d), 1e-9);
            Assert.AreEqual(100d, cruise.PositionAt(12d), 1e-9);
            Assert.AreEqual(0d, cruise.SpeedAt(12d), 1e-9);

            // Short triangular case: d=10, vmax=100, a=5 => peak = sqrt(50), never reaches 100
            TravelProfile tri = new TravelProfile(10d, 100d, 5d);
            Assert.Less(tri.PeakSpeed, 10d);
            Assert.AreEqual(0d, tri.CruiseTime, 1e-9);
            Assert.AreEqual(10d, tri.PositionAt(tri.TotalTime), 1e-9);
        }

        [Test]
        public void RailNetwork_ValidatesPingPongAndLoopRoutes()
        {
            TestFixture fx = new TestFixture();

            Assert.IsTrue(fx.Network.ValidateRoute(
                new RouteData { mode = RouteMode.PingPong, stops = new List<string> { "st_a", "st_b", "st_c" } },
                out string err), err);

            // Disconnected stop fails
            Assert.IsFalse(fx.Network.ValidateRoute(
                new RouteData { mode = RouteMode.PingPong, stops = new List<string> { "st_a", "st_d" } },
                out _));

            // 2-stop loop fails, 3-stop closed triangle loop succeeds
            Assert.IsFalse(fx.Network.ValidateRoute(
                new RouteData { mode = RouteMode.Loop, stops = new List<string> { "st_a", "st_b" } },
                out _));

            Assert.IsTrue(fx.Network.ValidateRoute(
                new RouteData { mode = RouteMode.Loop, stops = new List<string> { "st_a", "st_b", "st_c" } },
                out err), err);
        }

        [Test]
        public void TrainStats_ComputesWeightedComfort_AndModifiers()
        {
            TestFixture fx = new TestFixture();
            // 10 seats @ comfort 1 + 10 seats @ comfort 3 => 20 seats @ comfort 2.0
            List<WagonDef> defs = new List<WagonDef> { fx.Coach, fx.Luxury };
            List<WagonState> states = new List<WagonState>
            {
                new WagonState { defId = "coach", level = 0 },
                new WagonState { defId = "luxury", level = 0 }
            };

            TrainStats stats = TrainStats.Calculate(fx.Loco, 0, defs, states, fx.Balance);
            Assert.AreEqual(20f, stats.PassengerCapacity, 1e-5f);
            Assert.AreEqual(2f, stats.Comfort, 1e-5f);
        }

        [Test]
        public void Simulation_FineStepsAndCoarseFastForward_ProduceIdenticalResults()
        {
            TestFixture fine = new TestFixture();
            fine.Fleet.EnsureStarterFleet(grantStartingMoney: false);
            for (int i = 0; i < 1200; i++) fine.Fleet.Simulate(0.1d); // 120 seconds in 0.1s ticks

            TestFixture coarse = new TestFixture();
            coarse.Fleet.EnsureStarterFleet(grantStartingMoney: false);
            coarse.Fleet.Simulate(120d); // 120 seconds in one giant offline jump

            TrainState tFine = fine.Fleet.Trains[0];
            TrainState tCoarse = coarse.Fleet.Trains[0];

            Assert.Greater(tFine.tripsCompleted, 5);
            Assert.AreEqual(tFine.tripsCompleted, tCoarse.tripsCompleted);
            Assert.AreEqual(tFine.stopIndex, tCoarse.stopIndex);
            Assert.AreEqual(tFine.docked, tCoarse.docked);
            Assert.AreEqual(tFine.odometer, tCoarse.odometer, 1e-6);
            Assert.AreEqual(fine.Wallet.Money.ToDouble(), coarse.Wallet.Money.ToDouble(), 1e-6);
        }

        [Test]
        public void Upgrades_HitSetCapWall_AndWagonSlotsAreEnforced()
        {
            TestFixture fx = new TestFixture(setUpgradeLimit: 2);
            fx.Fleet.EnsureStarterFleet(grantStartingMoney: false);
            fx.Wallet.Add(new BigNumber(10_000d));

            int trainId = fx.Fleet.Trains[0].id;

            Assert.IsTrue(fx.Fleet.TryUpgradeLocomotive(trainId, out _));
            Assert.IsTrue(fx.Fleet.TryUpgradeLocomotive(trainId, out _));
            Assert.IsFalse(fx.Fleet.TryUpgradeLocomotive(trainId, out string capReason));
            StringAssert.Contains("highest level", capReason);

            // Starter has 2 wagons and loco has 3 slots: 1 more fits, 4th is rejected
            Assert.IsTrue(fx.Fleet.TryBuyWagon(trainId, fx.Coach, out _));
            Assert.IsFalse(fx.Fleet.TryBuyWagon(trainId, fx.Coach, out string slotReason));
            StringAssert.Contains("slots", slotReason);

            // Selling frees a slot and refunds money
            BigNumber beforeSell = fx.Wallet.Money;
            Assert.IsTrue(fx.Fleet.TrySellWagon(trainId, 2, out _));
            Assert.Greater(fx.Wallet.Money.ToDouble(), beforeSell.ToDouble());
            Assert.AreEqual(2, fx.Fleet.Trains[0].wagons.Count);
        }

        [Test]
        public void Fleet_SaveAndRestore_PreservesTrainsAndRoutes()
        {
            TestFixture fx1 = new TestFixture();
            fx1.Fleet.EnsureStarterFleet(grantStartingMoney: true);
            int id = fx1.Fleet.Trains[0].id;
            fx1.Fleet.TrySetRoute(id,
                new RouteData { mode = RouteMode.Loop, stops = new List<string> { "st_a", "st_b", "st_c" } },
                out _);
            fx1.Fleet.Simulate(45d);
            string json = fx1.Fleet.Capture();

            TestFixture fx2 = new TestFixture();
            fx2.Fleet.Restore(json);

            Assert.AreEqual(1, fx2.Fleet.Trains.Count);
            Assert.AreEqual(RouteMode.Loop, fx2.Fleet.Trains[0].route.mode);
            Assert.AreEqual(fx1.Fleet.Trains[0].tripsCompleted, fx2.Fleet.Trains[0].tripsCompleted);
            Assert.AreEqual(fx1.Fleet.Trains[0].odometer, fx2.Fleet.Trains[0].odometer, 1e-6);
        }
    }
}
