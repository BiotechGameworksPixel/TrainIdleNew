using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.Game;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>Phase 4: station/track unlock gates, Railroad Level gating, route feedback, station passenger mix.</summary>
    public class Phase4NetworkAccessTests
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
            public RegionDef Region;
            public StationDef A, B, WelfareStation, QuestStation, RailStation;
            public TrackDef AB, BW, BQ, WR;
            public QuestDef SurveyQuest;
            public LocomotiveDef Loco;
            public DefinitionDatabase Db;
            public GameBalance Bal;
            public DevelopmentManager Dev;
            public RailNetwork Net;
            public NetworkAccess Access;
            public FleetManager Fleet;
            public readonly HashSet<string> CompletedQuests = new HashSet<string>();

            public Rig(int locoRailLevel = 0, Biome locoBiomes = Biome.Temperate)
            {
                Region = MakeDef<RegionDef>("valley");
                SetField(Region, "biome", Biome.Temperate);
                SetField(Region, "welfareLevels", new List<WelfareLevel>
                {
                    new WelfareLevel { cargoRequired = 100d, railLevel = 1 },
                    new WelfareLevel { cargoRequired = 300d, railLevel = 2 },
                });

                A = Station("a");
                B = Station("b");
                WelfareStation = Station("welfare_town");
                SetField(WelfareStation, "requiredWelfareLevel", 1);
                SurveyQuest = MakeDef<QuestDef>("survey");
                QuestStation = Station("quest_town");
                SetField(QuestStation, "unlockQuests", new List<QuestDef> { SurveyQuest });
                RailStation = Station("summit");

                AB = Track("ab", A, B, 0);
                BW = Track("bw", B, WelfareStation, 0);
                BQ = Track("bq", B, QuestStation, 0);
                WR = Track("wr", WelfareStation, RailStation, 2);

                Loco = MakeDef<LocomotiveDef>("loco");
                SetField(Loco, "baseSpeed", 10f);
                SetField(Loco, "acceleration", 5f);
                SetField(Loco, "wagonSlots", 2);
                SetField(Loco, "requiredRailLevel", locoRailLevel);
                SetField(Loco, "supportedBiomes", locoBiomes);

                Db = ScriptableObject.CreateInstance<DefinitionDatabase>();
                Db.SetDefinitions(new GameDefinition[]
                {
                    Region, A, B, WelfareStation, QuestStation, RailStation, AB, BW, BQ, WR, SurveyQuest, Loco
                });

                Bal = ScriptableObject.CreateInstance<GameBalance>();
                Bal.starterLocomotive = Loco;
                Bal.starterWagons = new List<WagonDef>();
                Bal.starterRouteFrom = A;
                Bal.starterRouteTo = B;
                Bal.wearPerDistanceUnit = 0f;

                Dev = new DevelopmentManager();
                Net = RailNetwork.FromDatabase(Db);
                Access = new NetworkAccess(Net, Dev);
                Access.SetQuestLookup(id => CompletedQuests.Contains(id));
                Fleet = new FleetManager(Db, Bal, Net, new Wallet(), Dev);
                Fleet.SetAccess(Access);
            }

            private StationDef Station(string id)
            {
                StationDef s = MakeDef<StationDef>(id);
                SetField(s, "region", Region);
                return s;
            }

            private static TrackDef Track(string id, StationDef a, StationDef b, int railLevel)
            {
                TrackDef t = MakeDef<TrackDef>(id);
                SetField(t, "stationA", a);
                SetField(t, "stationB", b);
                SetField(t, "length", 100f);
                SetField(t, "requiredRailLevel", railLevel);
                return t;
            }

            public void ReachWelfare(int level) =>
                Dev.RecordCargoDelivery(A, Region.WelfareLevels[level - 1].cargoRequired - Dev.GetRegionCargo(Region.Id));
        }

        [SetUp] public void SetUp() => EventBus.Clear();
        [TearDown] public void TearDown() => EventBus.Clear();

        [Test]
        public void Station_LockedUntilRegionWelfare_ThenAnnouncedOnce()
        {
            Rig rig = new Rig();
            var unlocked = new List<string>();
            EventBus.Subscribe<StationUnlocked>(e => unlocked.Add(e.StationId));

            Assert.IsTrue(rig.Access.IsStationUnlocked(rig.A));
            Assert.IsFalse(rig.Access.IsStationUnlocked(rig.WelfareStation));
            StringAssert.Contains("Welfare Lv.1", rig.Access.GetStationLockReason(rig.WelfareStation));
            Assert.AreEqual("Welfare 1", rig.Access.GetStationLockTag(rig.WelfareStation));
            Assert.AreEqual(rig.WelfareStation, rig.Access.GetNextWelfareUnlock(rig.Region));

            rig.ReachWelfare(1);

            Assert.IsTrue(rig.Access.IsStationUnlocked(rig.WelfareStation));
            CollectionAssert.AreEqual(new[] { "welfare_town" }, unlocked);

            rig.Access.AnnounceNewUnlocks(); // nothing new => no duplicate announcement
            Assert.AreEqual(1, unlocked.Count);
        }

        [Test]
        public void Station_LockedUntilContractClaimed()
        {
            Rig rig = new Rig();
            var unlocked = new List<string>();
            EventBus.Subscribe<StationUnlocked>(e => unlocked.Add(e.StationId));

            StringAssert.Contains("'survey'", rig.Access.GetStationLockReason(rig.QuestStation));
            Assert.AreEqual("Contract", rig.Access.GetStationLockTag(rig.QuestStation));

            rig.CompletedQuests.Add("survey");
            EventBus.Publish(new QuestCompleted("survey"));

            Assert.IsTrue(rig.Access.IsStationUnlocked(rig.QuestStation));
            CollectionAssert.Contains(unlocked, "quest_town");
        }

        [Test]
        public void Track_NeedsBothStationsOpenAndRailLevel()
        {
            Rig rig = new Rig();
            Assert.IsFalse(rig.Access.IsTrackUnlocked(rig.WR)); // welfare_town still locked

            rig.ReachWelfare(1); // Rail Lv.1
            Assert.IsTrue(rig.Access.IsTrackUnlocked(rig.BW));
            string reason = rig.Access.GetTrackLockReason(rig.WR);
            StringAssert.Contains("Rail Lv.2", reason);

            var tracks = new List<string>();
            EventBus.Subscribe<TrackUnlocked>(e => tracks.Add(e.TrackId));
            rig.ReachWelfare(2); // Rail Lv.2
            Assert.IsTrue(rig.Access.IsTrackUnlocked(rig.WR));
            CollectionAssert.Contains(tracks, "wr");
        }

        [Test]
        public void SetRoute_RefusesLockedStationWithReason_AndAcceptsOnceOpen()
        {
            Rig rig = new Rig();
            rig.Fleet.EnsureStarterFleet();
            int id = rig.Fleet.Trains[0].id;
            RouteData toWelfareTown = new RouteData { mode = RouteMode.PingPong, stops = new List<string> { "a", "b", "welfare_town" } };

            Assert.IsFalse(rig.Fleet.TrySetRoute(id, toWelfareTown, out string reason));
            StringAssert.Contains("Welfare Lv.1", reason);

            rig.ReachWelfare(1);
            Assert.IsTrue(rig.Fleet.TrySetRoute(id, toWelfareTown, out reason), reason);
        }

        [Test]
        public void Locomotive_NeedsRegionRailLevel()
        {
            Rig rig = new Rig(locoRailLevel: 1);
            RouteData route = new RouteData { mode = RouteMode.PingPong, stops = new List<string> { "a", "b" } };

            Assert.IsFalse(rig.Access.ValidateRouteAccess(route, rig.Loco, out string reason));
            StringAssert.Contains("Rail Lv.1", reason);

            rig.ReachWelfare(1);
            Assert.IsTrue(rig.Access.ValidateRouteAccess(route, rig.Loco, out reason), reason);
        }

        [Test]
        public void Locomotive_MustSupportRegionBiome()
        {
            Rig rig = new Rig(locoBiomes: Biome.Cold);
            RouteData route = new RouteData { mode = RouteMode.PingPong, stops = new List<string> { "a", "b" } };

            Assert.IsFalse(rig.Access.ValidateRouteAccess(route, rig.Loco, out string reason));
            StringAssert.Contains("Temperate", reason);
        }

        [Test]
        public void ResetBaseline_DoesNotReannounceStationsAlreadyOpen()
        {
            Rig rig = new Rig();
            rig.ReachWelfare(1);
            var unlocked = new List<string>();
            EventBus.Subscribe<StationUnlocked>(e => unlocked.Add(e.StationId));

            rig.Access.ResetBaseline();
            rig.Access.AnnounceNewUnlocks();

            Assert.AreEqual(0, unlocked.Count);
        }

        [Test]
        public void StationPassengerMix_FavoursCoachesOrParlorsPerStation()
        {
            Rig rig = new Rig();
            SetField(rig.A, "passengerLuxuryMultiplier", 2f);  // resort: luxury passengers
            SetField(rig.B, "passengerVolumeMultiplier", 2f);   // mill town: lots of workers

            TrainStats coach = new TrainStats { PassengerCapacity = 20f, Comfort = 1f, MoneyMultiplier = 1f };
            TrainStats parlor = new TrainStats { PassengerCapacity = 10f, Comfort = 2.5f, MoneyMultiplier = 1f };

            double coachAtResort = rig.Fleet.CalculateTripIncome(coach, 100f, rig.A).ToDouble();
            double parlorAtResort = rig.Fleet.CalculateTripIncome(parlor, 100f, rig.A).ToDouble();
            double coachAtMill = rig.Fleet.CalculateTripIncome(coach, 100f, rig.B).ToDouble();
            double parlorAtMill = rig.Fleet.CalculateTripIncome(parlor, 100f, rig.B).ToDouble();

            Assert.Greater(parlorAtResort, coachAtResort, "Parlors should win at a luxury stop");
            Assert.Greater(coachAtMill, parlorAtMill, "Coaches should win at a high-volume stop");
        }

        [Test]
        public void NewLineBonus_StartsOnUnlock_FadesLinearly_AndEnds()
        {
            Rig rig = new Rig();
            rig.Bal.newLineBonusPeak = 1f;
            rig.Bal.newLineBonusSeconds = 1000f;
            using NewLineBonus bonus = new NewLineBonus(rig.Bal);
            rig.Fleet.SetNewLineBonus(bonus);

            Assert.AreEqual(1d, bonus.GetPayoutMultiplier("welfare_town"), 1e-9);
            rig.ReachWelfare(1); // opens welfare_town -> StationUnlocked
            Assert.AreEqual(2d, bonus.GetPayoutMultiplier("welfare_town"), 1e-9);

            bonus.Simulate(500d);
            Assert.AreEqual(1.5d, bonus.GetPayoutMultiplier("welfare_town"), 1e-9);

            bonus.Simulate(600d);
            Assert.AreEqual(1d, bonus.GetPayoutMultiplier("welfare_town"), 1e-9);
            CollectionAssert.IsEmpty(new List<string>(bonus.ActiveStations));
        }

        [Test]
        public void NewLineBonus_BoostsDeliveriesToTheNewStation_AndIsSaved()
        {
            Rig rig = new Rig();
            rig.Bal.newLineBonusPeak = 1f;
            rig.Bal.newLineBonusSeconds = 1000f;
            using NewLineBonus bonus = new NewLineBonus(rig.Bal);

            TrainStats coach = new TrainStats { PassengerCapacity = 20f, Comfort = 1f, MoneyMultiplier = 1f };
            double before = rig.Fleet.CalculateTripIncome(coach, 100f, rig.WelfareStation).ToDouble();

            rig.Fleet.SetNewLineBonus(bonus);
            bonus.Start("welfare_town");
            bonus.Simulate(250d);
            double boosted = rig.Fleet.CalculateTripIncome(coach, 100f, rig.WelfareStation).ToDouble();
            Assert.AreEqual(before * 1.75d, boosted, before * 1e-6);
            Assert.AreEqual(before, rig.Fleet.CalculateTripIncome(coach, 100f, rig.B).ToDouble(), before * 1e-6, "Other stations unaffected");

            using NewLineBonus restored = new NewLineBonus(rig.Bal);
            restored.Restore(bonus.Capture());
            Assert.AreEqual(0.75d, restored.GetBonus("welfare_town"), 1e-9);
        }
    }
}
