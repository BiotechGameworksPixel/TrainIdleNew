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
    /// <summary>
    /// Plays the REAL game content (DefinitionDatabase + GameBalance assets) with simple bots and checks the
    /// pacing targets from docs/ROADMAP.md. If a balance change breaks one of these, the targets in the
    /// roadmap and these numbers should be updated together.
    /// </summary>
    public class PacingRegressionTests
    {
        private const string DatabasePath = "Assets/_Project/Data/DefinitionDatabase.asset";
        private const string BalancePath = "Assets/_Project/Data/GameBalance.asset";

        private DefinitionDatabase db;
        private GameBalance balance;
        private string savePath;
        private GameContext ctx;

        [SetUp]
        public void SetUp()
        {
            EventBus.Clear();
            db = AssetDatabase.LoadAssetAtPath<DefinitionDatabase>(DatabasePath);
            balance = AssetDatabase.LoadAssetAtPath<GameBalance>(BalancePath);
            Assert.IsNotNull(db, "DefinitionDatabase asset missing");
            Assert.IsNotNull(balance, "GameBalance asset missing");
            savePath = Path.Combine(Path.GetTempPath(), $"trainidle_pacing_{System.Guid.NewGuid():N}.json");
            ctx = new GameContext(db, balance, new SystemTimeProvider(), new SaveSystem(savePath));
            ctx.Fleet.EnsureStarterFleet(grantStartingMoney: true);
        }

        [TearDown]
        public void TearDown()
        {
            ctx?.Dispose();
            new SaveSystem(savePath).Delete();
            EventBus.Clear();
        }

        [Test]
        public void RealContent_StationLegsTakeFiveToTwentyMinutesAtBaseSpeed()
        {
            LocomotiveDef starter = balance.starterLocomotive;
            foreach (TrackDef track in db.All<TrackDef>())
            {
                double minutes = new TravelProfile(track.Length, starter.BaseSpeed, starter.Acceleration).TotalTime / 60d;
                Assert.That(minutes, Is.InRange(5d, 20d), $"{track.Id} takes {minutes:0.0} min at base speed");
            }
        }

        [Test]
        public void HandsOffTrain_NeverStops_AndKeepsEarningForSixHours()
        {
            TrainState train = ctx.Fleet.Trains[0];
            Assert.IsFalse(train.autoRepair);

            Advance(5 * 3600d);
            int trips = train.tripsCompleted;
            double earned = ctx.Wallet.LifetimeEarned.ToDouble();

            Advance(3600d);
            Assert.Greater(train.tripsCompleted, trips, "Train stopped making deliveries");
            Assert.Greater(ctx.Wallet.LifetimeEarned.ToDouble(), earned, "Train stopped earning");
            Assert.GreaterOrEqual(train.condition, ctx.Fleet.GetConditionFloor(train) - 1e-6);
        }

        [Test]
        public void ActivePlayer_ReachesTier0WallInTargetWindow()
        {
            TrainState train = ctx.Fleet.Trains[0];
            ctx.Fleet.SetAutoRepair(train.id, true);
            ctx.Fleet.SetAutoStoreMaterials(train.id, true);

            double wallAt = RunBot(train, maxSeconds: 2 * 3600d, active: true, spendEverySeconds: 5d);

            // Target: Tier 0 is quick (a tutorial set). Without the tutorial short track it should take
            // a few deliveries: between ~10 and 60 minutes of active play.
            Assert.That(wallAt / 60d, Is.InRange(10d, 60d), $"Tier 0 wall at {wallAt / 60d:0} min");
        }

        [Test]
        public void IdlePlayer_CheckingInEveryHalfHour_StillReachesTier0Wall()
        {
            TrainState train = ctx.Fleet.Trains[0];
            ctx.Fleet.SetAutoRepair(train.id, true);

            double wallAt = RunBot(train, maxSeconds: 4 * 3600d, active: false, spendEverySeconds: 1800d);

            // Passive salvage must supply the Lv.3+ materials, so idle players progress too (just slower).
            Assert.Greater(wallAt, 0d, "Idle player never reached the Tier 0 wall in 4 hours");
            Assert.That(wallAt / 60d, Is.InRange(30d, 180d), $"Tier 0 wall at {wallAt / 60d:0} min");
        }

        [Test]
        public void Tier0_UpgradesFromLevel3NeedMaterials()
        {
            foreach (LocomotiveDef loco in db.All<LocomotiveDef>())
            {
                Assert.IsNotEmpty(loco.UpgradeCost.materials, $"{loco.Id} has no upgrade materials");
                Assert.IsFalse(loco.UpgradeCost.RequiresMaterialsAt(1), $"{loco.Id}: Lv.2 should be money-only");
                Assert.IsTrue(loco.UpgradeCost.RequiresMaterialsAt(2), $"{loco.Id}: Lv.3 should need materials");
            }
            foreach (WagonDef wagon in db.All<WagonDef>())
            {
                Assert.IsNotEmpty(wagon.UpgradeCost.materials, $"{wagon.Id} has no upgrade materials");
                Assert.IsNotEmpty(wagon.CraftMaterials, $"{wagon.Id} costs no materials to build");
            }
        }

        [Test]
        public void PineValley_HasAnUnlockLadder_AndTheStarterRouteIsOpen()
        {
            NetworkAccess access = ctx.Access;
            Assert.IsTrue(access.IsStationUnlocked(balance.starterRouteFrom));
            Assert.IsTrue(access.IsStationUnlocked(balance.starterRouteTo));

            var stations = db.All<StationDef>().ToList();
            Assert.IsTrue(stations.Any(s => s.RequiredWelfareLevel == 1), "No station opens at Welfare 1");
            Assert.IsTrue(stations.Any(s => s.RequiredWelfareLevel >= 2), "No station opens at Welfare 2+");
            Assert.IsTrue(stations.Any(s => s.UnlockQuests.Count > 0), "No contract-gated station");
            Assert.IsTrue(db.All<TrackDef>().Any(t => t.RequiredRailLevel >= 2), "No Rail Lv.2 track");
            Assert.IsTrue(stations.Any(s => !access.IsStationUnlocked(s)), "Everything is open at the start");
        }

        // ---- Helpers ----

        private void Advance(double seconds) => ctx.Ticks.FastForward(seconds, (int)System.Math.Max(1d, seconds / 5d));

        /// <summary>Plays until the whole train is at its set wall. Returns the time it took, or -1.</summary>
        private double RunBot(TrainState train, double maxSeconds, bool active, double spendEverySeconds)
        {
            const double step = 5d;
            for (double time = step; time <= maxSeconds; time += step)
            {
                ctx.Ticks.FastForward(step, 50);

                if (active)
                {
                    if (ctx.Encounters.CurrentPickup.IsActive) ctx.Encounters.TryCollectGroundPickup(train.id, out _);
                    if (ctx.Encounters.CurrentEvent.IsActive) ctx.Encounters.TryResolveTravelEvent(train.id, true, out _);
                }

                if (time % spendEverySeconds < step)
                {
                    foreach (QuestDef q in ctx.Quests.GetActiveAndClaimableQuests().ToList())
                        if (ctx.Quests.CanClaim(q)) ctx.Quests.TryClaim(q, out _);
                    SpendGreedily(train);
                }

                if (ctx.Fleet.GetSetWallStatus(train).IsEntireTrainAtCap) return time;
            }
            return -1d;
        }

        private void SpendGreedily(TrainState train)
        {
            for (int guard = 0; guard < 40; guard++)
            {
                bool bought = false;
                if (train.wagons.Count < ctx.Fleet.GetStats(train).WagonSlots)
                    foreach (WagonDef w in db.All<WagonDef>().OrderBy(x => x.CraftMoney))
                        if (ctx.Fleet.TryBuyWagon(train.id, w, out _)) { bought = true; break; }

                if (!bought)
                {
                    var options = new List<(double cost, int index)>();
                    if (train.locomotiveLevel < ctx.Fleet.GetLocomotiveMaxLevel(train))
                        options.Add((ctx.Fleet.GetLocomotiveUpgradeCost(train).ToDouble(), -1));
                    List<WagonDef> defs = ctx.Fleet.GetWagonDefs(train);
                    for (int i = 0; i < train.wagons.Count; i++)
                        if (train.wagons[i].level < ctx.Fleet.GetWagonMaxLevel(defs[i]))
                            options.Add((ctx.Fleet.GetWagonUpgradeCost(train, i).ToDouble(), i));

                    foreach (var o in options.OrderBy(o => o.cost))
                    {
                        bool ok = o.index < 0
                            ? ctx.Fleet.TryUpgradeLocomotive(train.id, out _)
                            : ctx.Fleet.TryUpgradeWagon(train.id, o.index, out _);
                        if (ok) { bought = true; break; }
                    }
                }

                if (!bought) return;
            }
        }
    }
}
