using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.Game;
using UnityEngine;

namespace TrainIdle.Tests
{
    public class Phase2EconomyTests
    {
        private static void SetField(object target, string fieldName, object value)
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
            SetField(def, "id", id);
            SetField(def, "displayName", id);
            return def;
        }

        private sealed class Rig
        {
            public DefinitionDatabase Db;
            public GameBalance Bal;
            public TrainSetDef Set;
            public LocomotiveDef StandardLoco;
            public LocomotiveDef SelfSustainingLoco;
            public WagonDef Coach;
            public WagonDef Luxury;
            public WagonDef Boxcar;
            public RegionDef Region;
            public StationDef StA, StB, StScenic;
            public TrackDef TrAB, TrBScenic;
            public Wallet Wallet;
            public DevelopmentManager Dev;
            public RailNetwork Net;
            public FleetManager Fleet;

            public Rig(float wearRate = 0.002f, int setCap = 2)
            {
                Set = MakeDef<TrainSetDef>("set_t1");
                SetField(Set, "tier", 1);
                SetField(Set, "upgradeLimit", setCap);

                StandardLoco = MakeDef<LocomotiveDef>("loco_std");
                SetField(StandardLoco, "set", Set);
                SetField(StandardLoco, "role", LocomotiveRole.Standard);
                SetField(StandardLoco, "baseSpeed", 10f);
                SetField(StandardLoco, "acceleration", 5f);
                SetField(StandardLoco, "wagonSlots", 3);
                SetField(StandardLoco, "maintenanceRate", 1f);
                SetField(StandardLoco, "upgradeCost", new UpgradeCostCurve { baseMoney = 40d, growth = 2d });

                SelfSustainingLoco = MakeDef<LocomotiveDef>("loco_self");
                SetField(SelfSustainingLoco, "set", Set);
                SetField(SelfSustainingLoco, "role", LocomotiveRole.SelfSustaining);
                SetField(SelfSustainingLoco, "baseSpeed", 10f);
                SetField(SelfSustainingLoco, "acceleration", 5f);
                SetField(SelfSustainingLoco, "wagonSlots", 3);
                // Leave maintenanceRate at default 1f to also test automatic SelfSustaining 0.5x role reduction
                SetField(SelfSustainingLoco, "maintenanceRate", 1f);

                Coach = MakeDef<WagonDef>("coach");
                SetField(Coach, "set", Set);
                SetField(Coach, "category", WagonCategory.Passenger);
                SetField(Coach, "kind", WagonKind.Coach);
                SetField(Coach, "capacity", 10f);
                SetField(Coach, "comfort", 1f);
                SetField(Coach, "craftMoney", 40d);
                SetField(Coach, "upgradeCost", new UpgradeCostCurve { baseMoney = 25d, growth = 2d });

                Luxury = MakeDef<WagonDef>("luxury");
                SetField(Luxury, "set", Set);
                SetField(Luxury, "category", WagonCategory.Passenger);
                SetField(Luxury, "kind", WagonKind.Luxury);
                SetField(Luxury, "capacity", 10f);
                SetField(Luxury, "comfort", 2.5f);
                SetField(Luxury, "craftMoney", 80d);

                Boxcar = MakeDef<WagonDef>("boxcar");
                SetField(Boxcar, "set", Set);
                SetField(Boxcar, "category", WagonCategory.Cargo);
                SetField(Boxcar, "capacity", 25f);
                SetField(Boxcar, "passiveIncome", 0.5d);
                SetField(Boxcar, "craftMoney", 45d);
                SetField(Boxcar, "upgradeCost", new UpgradeCostCurve { baseMoney = 30d, growth = 2d });

                Region = MakeDef<RegionDef>("pine_valley");
                SetField(Region, "welfareLevels", new List<WelfareLevel>
                {
                    new WelfareLevel { cargoRequired = 40d, railLevel = 1 },
                    new WelfareLevel { cargoRequired = 100d, railLevel = 2 }
                });

                StA = MakeDef<StationDef>("st_a");
                SetField(StA, "region", Region);
                SetField(StA, "townCargoPerLevel", 20d);
                SetField(StA, "townBonusPerLevel", 0.10f);

                StB = MakeDef<StationDef>("st_b");
                SetField(StB, "region", Region);
                SetField(StB, "townCargoPerLevel", 20d);
                SetField(StB, "townBonusPerLevel", 0.10f);

                StScenic = MakeDef<StationDef>("st_scenic");
                SetField(StScenic, "region", Region);

                TrAB = MakeDef<TrackDef>("tr_ab");
                SetField(TrAB, "stationA", StA);
                SetField(TrAB, "stationB", StB);
                SetField(TrAB, "length", 100f);
                SetField(TrAB, "scenic", false);

                TrBScenic = MakeDef<TrackDef>("tr_bscenic");
                SetField(TrBScenic, "stationA", StB);
                SetField(TrBScenic, "stationB", StScenic);
                SetField(TrBScenic, "length", 100f);
                SetField(TrBScenic, "scenic", true);

                Db = ScriptableObject.CreateInstance<DefinitionDatabase>();
                Db.SetDefinitions(new GameDefinition[]
                {
                    Set, StandardLoco, SelfSustainingLoco, Coach, Luxury, Boxcar,
                    Region, StA, StB, StScenic, TrAB, TrBScenic
                });

                Bal = ScriptableObject.CreateInstance<GameBalance>();
                Bal.startingMoney = 50d;
                Bal.starterLocomotive = StandardLoco;
                Bal.starterWagons = new List<WagonDef> { Coach, Boxcar };
                Bal.starterRouteFrom = StA;
                Bal.starterRouteTo = StB;
                Bal.dockSeconds = 2f;
                Bal.wearPerDistanceUnit = wearRate;
                Bal.wagonWearPerSlot = 0f; // simplify analytic checks unless specified
                Bal.wornThreshold = 0.5f;
                Bal.wornMinSpeedFactor = 0.5f;
                Bal.baseRepairFee = 10d;
                Bal.repairCostPerInvestedMoney = 0.10f;
                Bal.emergencyRepairMultiplier = 1.40f;
                Bal.autoRepairCostMultiplier = 0.90f;
                Bal.overhaulCostMultiplier = 1.50f;
                Bal.overhaulBuffDistance = 200f;
                Bal.overhaulSpeedBonus = 0.20f;
                Bal.overhaulWearMultiplier = 0.50f;
                Bal.scenicComfortBonus = 0.40f;

                Wallet = new Wallet();
                Dev = new DevelopmentManager();
                Net = RailNetwork.FromDatabase(Db);
                Fleet = new FleetManager(Db, Bal, Net, Wallet, Dev);
            }
        }

        [SetUp] public void SetUp() => EventBus.Clear();
        [TearDown] public void TearDown() => EventBus.Clear();

        [Test]
        public void TravelProfile_TimeAtPosition_InvertsPositionAtAcrossAllPhases()
        {
            TravelProfile p = new TravelProfile(100d, 10d, 5d); // total 12s (accel 0..2s, cruise 2..10s, brake 10..12s)
            foreach (double t in new[] { 0d, 0.7d, 2.0d, 5.5d, 10.0d, 11.1d, 12.0d })
            {
                double pos = p.PositionAt(t);
                Assert.AreEqual(t, p.TimeAtPosition(pos), 1e-7, $"Failed at t={t}");
            }
        }

        [Test]
        public void Wear_SlowsWhenWorn_AndBreaksDownAtZeroHalt()
        {
            // wearRate = 0.004 => 1.0 condition lasts exactly 250 distance units (2.5 legs of 100u)
            Rig rig = new Rig(wearRate: 0.004f);
            rig.Fleet.EnsureStarterFleet();
            TrainState train = rig.Fleet.Trains[0];

            int breakdownEvents = 0;
            EventBus.Subscribe<TrainBrokenDown>(_ => breakdownEvents++);

            rig.Fleet.Simulate(300d); // Plenty of time to travel >250u and break down

            Assert.IsTrue(train.brokenDown);
            Assert.AreEqual(0f, train.condition, 1e-6f);
            Assert.AreEqual(250d, train.odometer, 1e-4d);
            Assert.AreEqual(2, train.tripsCompleted); // Completed 2x100u legs, broke down halfway through 3rd!
            Assert.AreEqual(1, breakdownEvents);

            // Once broken down, further time produces zero movement and zero passive income
            double odometerAtBreak = train.odometer;
            BigNumber moneyAtBreak = rig.Wallet.Money;
            rig.Fleet.Simulate(600d);
            Assert.AreEqual(odometerAtBreak, train.odometer, 1e-12d);
            Assert.AreEqual(moneyAtBreak.ToDouble(), rig.Wallet.Money.ToDouble(), 1e-9d);
        }

        [Test]
        public void Breakdown_FineStepsAndCoarseOfflineJump_MatchExactly()
        {
            Rig fine = new Rig(wearRate: 0.004f);
            fine.Fleet.EnsureStarterFleet();
            for (int i = 0; i < 2000; i++) fine.Fleet.Simulate(0.1d);

            Rig coarse = new Rig(wearRate: 0.004f);
            coarse.Fleet.EnsureStarterFleet();
            coarse.Fleet.Simulate(200d);

            TrainState tf = fine.Fleet.Trains[0];
            TrainState tc = coarse.Fleet.Trains[0];

            Assert.IsTrue(tf.brokenDown && tc.brokenDown);
            Assert.AreEqual(tf.odometer, tc.odometer, 1e-6d);
            Assert.AreEqual(tf.tripsCompleted, tc.tripsCompleted);
            Assert.AreEqual(fine.Wallet.Money.ToDouble(), coarse.Wallet.Money.ToDouble(), 1e-6d);
        }

        [Test]
        public void Maintenance_ProactiveRepairCostsLessThanEmergency_AndResumesExactPosition()
        {
            Rig rig = new Rig(wearRate: 0.004f);
            rig.Fleet.EnsureStarterFleet(grantStartingMoney: true);
            rig.Wallet.Add(new BigNumber(500d));
            TrainState train = rig.Fleet.Trains[0];

            // Let it break down at 250u (50u into leg 3 => normalized progress 0.50)
            rig.Fleet.Simulate(200d);
            Assert.IsTrue(train.brokenDown);
            Assert.AreEqual(0.50f, rig.Fleet.GetNormalizedProgress(train), 1e-3f);

            BigNumber emergencyCost = rig.Fleet.GetRepairCost(train);

            // Compare against a 1% condition train that hasn't broken down yet
            train.brokenDown = false;
            train.condition = 0.01f;
            BigNumber proactiveCost = rig.Fleet.GetRepairCost(train);
            Assert.Greater(emergencyCost.ToDouble(), proactiveCost.ToDouble() * 1.30d);

            // Put back into broken state and repair: position on track (0.50) must be preserved!
            train.brokenDown = true;
            train.condition = 0f;
            Assert.IsTrue(rig.Fleet.TryRepairTrain(train.id, out string err), err);
            Assert.IsFalse(train.brokenDown);
            Assert.AreEqual(1f, train.condition, 1e-6f);
            Assert.AreEqual(0.50f, rig.Fleet.GetNormalizedProgress(train), 1e-3f);
        }

        [Test]
        public void Maintenance_OverhaulGrantsSpeedBonusAndHalvesWear()
        {
            Rig normal = new Rig(wearRate: 0.002f);
            normal.Fleet.EnsureStarterFleet();
            normal.Fleet.Simulate(12d); // 1 full leg of 100u at speed 10, accel 5 => 12s

            Rig tuned = new Rig(wearRate: 0.002f);
            tuned.Fleet.EnsureStarterFleet();
            tuned.Wallet.Add(new BigNumber(500d));
            Assert.IsTrue(tuned.Fleet.TryOverhaulTrain(tuned.Fleet.Trains[0].id, out _));
            tuned.Fleet.Simulate(12d);

            // Normal travelled 100u and lost 100 * 0.002 = 0.20 condition (0.80 left).
            // Tuned is faster (+20% speed => arrived earlier) AND lost half wear per unit!
            Assert.AreEqual(0.80f, normal.Fleet.Trains[0].condition, 1e-4f);
            Assert.AreEqual(0.90f, tuned.Fleet.Trains[0].condition, 1e-4f);
        }

        [Test]
        public void Maintenance_AutoRepairPreventsBreakdownDuringLongIdleRun()
        {
            Rig rig = new Rig(wearRate: 0.003f);
            rig.Fleet.EnsureStarterFleet(grantStartingMoney: true);
            TrainState train = rig.Fleet.Trains[0];
            rig.Fleet.SetAutoRepair(train.id, enabled: true, threshold: 0.5f);

            rig.Fleet.Simulate(3600d); // 1 full hour unattended

            Assert.IsFalse(train.brokenDown);
            Assert.AreEqual(0, train.breakdownCount);
            Assert.Greater(train.tripsCompleted, 100);
            Assert.Greater(train.lifetimeMaintenanceSpent.ToDouble(), 0d);
        }

        [Test]
        public void SelfSustainingLocomotive_WearsAtHalfRate()
        {
            Rig rig = new Rig(wearRate: 0.002f);
            TrainStats std = TrainStats.Calculate(rig.StandardLoco, 0, new List<WagonDef>(), new List<WagonState>(), rig.Bal);
            TrainStats self = TrainStats.Calculate(rig.SelfSustainingLoco, 0, new List<WagonDef>(), new List<WagonState>(), rig.Bal);

            Assert.AreEqual(std.MaintenanceRate * 0.5f, self.MaintenanceRate, 1e-5f);
        }

        [Test]
        public void Economy_LuxuryComfortEarnsBonusOnScenicTracksAndLuxuryRegions()
        {
            Rig rig = new Rig();
            SetField(rig.Region, "passengerLuxuryWeight", 1.5f);

            TrainStats luxuryStats = TrainStats.Calculate(
                rig.StandardLoco, 0,
                new List<WagonDef> { rig.Luxury },
                new List<WagonState> { new WagonState { defId = "luxury", level = 0 } },
                rig.Bal);

            BigNumber normalTrackPayout = rig.Fleet.CalculateTripIncome(luxuryStats, 100f, rig.StB, scenicTrack: false);
            BigNumber scenicTrackPayout = rig.Fleet.CalculateTripIncome(luxuryStats, 100f, rig.StB, scenicTrack: true);

            Assert.Greater(scenicTrackPayout.ToDouble(), normalTrackPayout.ToDouble() * 1.5d);
        }

        [Test]
        public void Development_CargoBuildsTownLevelAndRegionWelfare_BoostingPayouts()
        {
            Rig rig = new Rig(wearRate: 0f);
            rig.Fleet.EnsureStarterFleet();
            TrainStats stats = rig.Fleet.GetStats(rig.Fleet.Trains[0]);

            BigNumber initialPayoutAtB = rig.Fleet.CalculateTripIncome(stats, 100f, rig.StB, scenicTrack: false);

            // Simulate enough trips (each delivers 25 cargo) to level up StB and Pine Valley welfare
            rig.Fleet.Simulate(120d);

            Assert.GreaterOrEqual(rig.Dev.GetStationLevel(rig.StB), 1);
            Assert.GreaterOrEqual(rig.Dev.GetRegionWelfareLevel(rig.Region), 1);
            Assert.GreaterOrEqual(rig.Dev.GetRegionRailLevel(rig.Region), 1);

            BigNumber developedPayoutAtB = rig.Fleet.CalculateTripIncome(stats, 100f, rig.StB, scenicTrack: false);
            Assert.Greater(developedPayoutAtB.ToDouble(), initialPayoutAtB.ToDouble());

            // Verify JSON round-trip of DevelopmentManager
            string json = rig.Dev.Capture();
            DevelopmentManager restored = new DevelopmentManager();
            restored.Restore(json);
            Assert.AreEqual(rig.Dev.GetRegionCargo("pine_valley"), restored.GetRegionCargo("pine_valley"), 1e-6d);
        }

        [Test]
        public void SetWallStatus_IdentifiesWhenPlayerHitsSetUpgradeWall()
        {
            Rig rig = new Rig(wearRate: 0f, setCap: 2);
            rig.Fleet.EnsureStarterFleet();
            rig.Wallet.Add(new BigNumber(5000d));
            TrainState train = rig.Fleet.Trains[0];

            Assert.IsFalse(rig.Fleet.GetSetWallStatus(train).IsAnyPartAtCap);

            // Max out locomotive (2 upgrades)
            Assert.IsTrue(rig.Fleet.TryUpgradeLocomotive(train.id, out _));
            Assert.IsTrue(rig.Fleet.TryUpgradeLocomotive(train.id, out _));
            Assert.IsFalse(rig.Fleet.TryUpgradeLocomotive(train.id, out string wallReason));
            StringAssert.Contains("Upgrade Wall", wallReason);

            SetWallStatus partial = rig.Fleet.GetSetWallStatus(train);
            Assert.IsTrue(partial.IsLocomotiveAtCap);
            Assert.IsFalse(partial.IsEntireTrainAtCap);

            // Max out both attached wagons
            for (int w = 0; w < train.wagons.Count; w++)
            {
                Assert.IsTrue(rig.Fleet.TryUpgradeWagon(train.id, w, out _));
                Assert.IsTrue(rig.Fleet.TryUpgradeWagon(train.id, w, out _));
            }

            SetWallStatus full = rig.Fleet.GetSetWallStatus(train);
            Assert.IsTrue(full.IsEntireTrainAtCap);
            StringAssert.Contains("MAXED", full.Message);
        }
    }
}
