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
    /// <summary>What sets the locomotive types apart: leg lengths, stops, short and long wagons, and the sub-types.</summary>
    public class LocomotiveTypeTests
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

        private static LocomotiveDef Loco(string id, LocomotiveRole role = LocomotiveRole.Standard)
        {
            LocomotiveDef l = Def<LocomotiveDef>(id);
            Set(l, "role", role);
            Set(l, "baseSpeed", 10f);
            Set(l, "acceleration", 5f);
            Set(l, "passengerSlots", 2);
            Set(l, "cargoSlots", 2);
            return l;
        }

        private static WagonDef Wagon(string id, WagonCategory category, WagonKind kind, WagonLength length, float capacity, float comfort = 1f)
        {
            WagonDef w = Def<WagonDef>(id);
            Set(w, "category", category);
            Set(w, "kind", kind);
            Set(w, "length", length);
            Set(w, "capacity", capacity);
            Set(w, "comfort", comfort);
            return w;
        }

        /// <summary>a - b (short, 4000) - c (long, 9000).</summary>
        private static FleetManager Fleet(LocomotiveDef loco, params WagonDef[] wagons)
        {
            StationDef a = Def<StationDef>("a"), b = Def<StationDef>("b"), c = Def<StationDef>("c");
            TrackDef ab = Def<TrackDef>("ab"), bc = Def<TrackDef>("bc");
            Set(ab, "stationA", a); Set(ab, "stationB", b); Set(ab, "length", 4000f);
            Set(bc, "stationA", b); Set(bc, "stationB", c); Set(bc, "length", 9000f);
            List<GameDefinition> defs = new List<GameDefinition> { loco, a, b, c, ab, bc };
            defs.AddRange(wagons);
            DefinitionDatabase db = ScriptableObject.CreateInstance<DefinitionDatabase>();
            db.SetDefinitions(defs.ToArray());
            GameBalance bal = ScriptableObject.CreateInstance<GameBalance>();
            bal.starterLocomotive = loco;
            bal.starterWagons = new List<WagonDef>(wagons);
            bal.starterRouteFrom = a;
            bal.starterRouteTo = b;
            FleetManager fleet = new FleetManager(db, bal, RailNetwork.FromDatabase(db), new Wallet());
            fleet.EnsureStarterFleet();
            Assert.IsTrue(fleet.TrySetRoute(fleet.Trains[0].id, new RouteData { mode = RouteMode.PingPong, stops = new List<string> { "a", "b", "c" } }, out string why), why);
            for (int i = 0; i < 100000 && fleet.Trains[0].toStart; i++) fleet.Simulate(1d);
            return fleet;
        }

        [SetUp] public void SetUp() => EventBus.Clear();
        [TearDown] public void TearDown() => EventBus.Clear();

        [Test]
        public void LegSpeed_BlendsFromShortToLong()
        {
            LocomotiveDef l = Loco("l");
            Assert.AreEqual(1f, l.LegSpeed(100f));
            Assert.AreEqual(1f, l.LegSpeed(99999f), "an all-rounder doesn't care");
            Set(l, "shortLegSpeed", 0.8f);
            Set(l, "longLegSpeed", 1.4f);
            Assert.AreEqual(0.8f, l.LegSpeed(5000f), 1e-4f);
            Assert.AreEqual(1.1f, l.LegSpeed(6500f), 1e-4f);
            Assert.AreEqual(1.4f, l.LegSpeed(15000f), 1e-4f);
        }

        [Test]
        public void LongRunner_IsFasterOnTheLongLeg_InTheGameAndInTheEstimate()
        {
            LocomotiveDef plain = Loco("plain"), runner = Loco("runner", LocomotiveRole.LongRunner);
            Set(runner, "longLegSpeed", 1.5f);
            FleetManager one = Fleet(plain), two = Fleet(runner);
            Assert.Less(two.EstimateLine(two.Trains[0]).RoundSeconds, one.EstimateLine(one.Trains[0]).RoundSeconds);

            TrainState t = two.Trains[0];
            for (int i = 0; i < 100000 && !(t.stopIndex == 1 && !t.docked && t.nextStopIndex == 2); i++) two.Simulate(0.5d);
            Assert.AreEqual(two.EvaluateConditionSpeedFactor(t) * 1.5f, t.legSpeedFactor, 0.02f, "the long leg");
        }

        [Test]
        public void AwayTime_GivesTheSameAsWatching()
        {
            LocomotiveDef Make()
            {
                LocomotiveDef l = Loco("l", LocomotiveRole.LongRunner);
                Set(l, "shortLegSpeed", 0.8f);
                Set(l, "longLegSpeed", 1.5f);
                Set(l, "shortWagonCapacity", 1.5f);
                return l;
            }
            WagonDef coach = Wagon("coach", WagonCategory.Passenger, WagonKind.Coach, WagonLength.Standard, 10f);
            WagonDef vault = Wagon("vault", WagonCategory.Cargo, WagonKind.Vault, WagonLength.Short, 10f);
            FleetManager live = Fleet(Make(), coach, vault), away = Fleet(Make(), coach, vault);
            for (int i = 0; i < 20000; i++) live.Simulate(0.5d);
            away.Simulate(10000d);
            TrainState a = live.Trains[0], b = away.Trains[0];
            Assert.AreEqual(a.tripsCompleted, b.tripsCompleted);
            Assert.AreEqual(a.odometer, b.odometer, 0.5d);
            Assert.AreEqual(a.lifetimeEarnings.ToDouble(), b.lifetimeEarnings.ToDouble(), a.lifetimeEarnings.ToDouble() * 1e-6 + 1e-9);
        }

        [Test]
        public void StopTime_OfTheModelWins()
        {
            GameBalance bal = ScriptableObject.CreateInstance<GameBalance>();
            LocomotiveDef metro = Loco("metro", LocomotiveRole.RapidTransit);
            float Stop() => TrainStats.Calculate(metro, 0, new List<WagonDef>(), new List<WagonState>(), bal).StopTime;
            Assert.AreEqual(bal.rapidTransitStopTime, Stop(), 1e-4f);
            Set(metro, "stopTime", 0.3f);
            Assert.AreEqual(0.3f, Stop(), 1e-4f);
        }

        [Test]
        public void Shortstack_CarriesMoreInShortWagonsOnly()
        {
            LocomotiveDef stack = Loco("stack", LocomotiveRole.Shortstack);
            Set(stack, "shortWagonCapacity", 1.6f);
            WagonDef box = Wagon("box", WagonCategory.Cargo, WagonKind.Standard, WagonLength.Standard, 20f);
            WagonDef vault = Wagon("vault", WagonCategory.Cargo, WagonKind.Vault, WagonLength.Short, 10f);
            float Cargo(LocomotiveDef l, WagonDef w) =>
                TrainStats.Calculate(l, 0, new[] { w }, new[] { new WagonState { defId = w.Id } }, null).CargoCapacity;
            Assert.AreEqual(20f, Cargo(stack, box), 1e-3f);
            Assert.AreEqual(16f, Cargo(stack, vault), 1e-3f);
            Assert.AreEqual(10f, Cargo(Loco("plain"), vault), 1e-3f);
        }

        [Test]
        public void OnlyFullride_PullsLongWagons()
        {
            WagonDef sleeper = Wagon("long", WagonCategory.Passenger, WagonKind.Sleeper, WagonLength.Long, 30f);
            FleetManager plain = Fleet(Loco("plain")), ride = Fleet(Loco("ride", LocomotiveRole.Fullride));
            StringAssert.Contains("Fullride", plain.GetWagonAttachBlockReason(plain.Trains[0], sleeper));
            Assert.IsNull(ride.GetWagonAttachBlockReason(ride.Trains[0], sleeper));

            FleetManager loaded = Fleet(Loco("ride", LocomotiveRole.Fullride), sleeper);
            Assert.AreEqual(1, loaded.GetWagonsDroppedByLocomotive(loaded.Trains[0], Loco("plain")).Count, "another locomotive leaves it behind");
            Assert.AreEqual(0, loaded.GetWagonsDroppedByLocomotive(loaded.Trains[0], Loco("other", LocomotiveRole.Fullride)).Count);
        }

        [Test]
        public void ComfortRider_PaysForTheLuxuryShareOfTheFares()
        {
            LocomotiveDef l = Loco("l");
            WagonDef coach = Wagon("coach", WagonCategory.Passenger, WagonKind.Coach, WagonLength.Standard, 20f);
            WagonDef parlor = Wagon("parlor", WagonCategory.Passenger, WagonKind.Luxury, WagonLength.Standard, 10f, 2f);
            StatModifier[] comfort = { new StatModifier { stat = StatType.LuxuryPay, op = ModifierOp.Multiply, value = 1.4f } };
            float Pay(params WagonDef[] ws)
            {
                List<WagonState> st = new List<WagonState>();
                foreach (WagonDef w in ws) st.Add(new WagonState { defId = w.Id });
                return TrainStats.Calculate(l, 0, ws, st, null, d => d == l ? comfort : Array.Empty<StatModifier>()).PassengerFareMultiplier(6000f, false);
            }
            Assert.AreEqual(1f, Pay(coach), 1e-4f);
            Assert.AreEqual(1.4f, Pay(parlor), 1e-4f);
            Assert.AreEqual(1.2f, Pay(coach, parlor), 1e-4f, "half of the fares come from the parlor car");
        }
    }
}
