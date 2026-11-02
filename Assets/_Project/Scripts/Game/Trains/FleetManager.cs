using System;
using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>
    /// Owns and simulates the player's trains: movement along tracks, docking, passenger &amp; delivery
    /// payouts, wagon purchases, upgrades, and route assignment.
    /// Step-size independent so live frames and offline fast-forwards produce identical results.
    /// </summary>
    public sealed class FleetManager : ISimulated, ISaveable
    {
        private const int MaxTransitionsPerStep = 100_000;

        [Serializable]
        private class Snapshot
        {
            public int nextTrainId = 1;
            public List<TrainState> trains = new List<TrainState>();
        }

        private readonly DefinitionDatabase definitions;
        private readonly GameBalance balance;
        private readonly RailNetwork network;
        private readonly Wallet wallet;

        private readonly List<TrainState> trains = new List<TrainState>();
        private int nextTrainId = 1;

        public FleetManager(DefinitionDatabase definitions, GameBalance balance, RailNetwork network, Wallet wallet)
        {
            this.definitions = definitions;
            this.balance = balance;
            this.network = network ?? new RailNetwork(null, null);
            this.wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
        }

        public string SaveKey => "fleet";
        public IReadOnlyList<TrainState> Trains => trains;
        public RailNetwork Network => network;
        public GameBalance Balance => balance;

        public double DockDuration => balance != null ? Math.Max(0d, balance.dockSeconds) : 4d;

        /// <summary>
        /// Spawns the starter train (1 locomotive + starter wagons + initial A↔B route) on a new game,
        /// or if an older save had no fleet yet.
        /// </summary>
        public void EnsureStarterFleet(bool grantStartingMoney = false)
        {
            if (grantStartingMoney && balance != null && balance.startingMoney > 0d)
                wallet.Add(new BigNumber(balance.startingMoney));

            if (trains.Count > 0 || balance == null || balance.starterLocomotive == null) return;

            TrainState starter = new TrainState
            {
                id = nextTrainId++,
                name = "Train 1",
                locomotiveId = balance.starterLocomotive.Id,
                locomotiveLevel = 0,
                docked = true,
                dockRemaining = 0.5d
            };

            if (balance.starterWagons != null)
            {
                foreach (WagonDef w in balance.starterWagons)
                {
                    if (w != null)
                        starter.wagons.Add(new WagonState { defId = w.Id, level = 0 });
                }
            }

            if (balance.starterRouteFrom != null && balance.starterRouteTo != null)
            {
                RouteData initialRoute = new RouteData
                {
                    mode = RouteMode.PingPong,
                    stops = new List<string> { balance.starterRouteFrom.Id, balance.starterRouteTo.Id }
                };

                if (network.ValidateRoute(initialRoute, out _))
                {
                    starter.route = initialRoute;
                    starter.stopIndex = 0;
                    starter.nextStopIndex = 1;
                    starter.direction = 1;
                    // Start rolling right away so first-time launch feels alive.
                    starter.docked = false;
                    starter.dockRemaining = 0d;
                    starter.segmentTime = 0d;
                }
            }

            trains.Add(starter);
            EventBus.Publish(new FleetChanged(starter.id));
        }

        public TrainState GetTrain(int trainId) => trains.Find(t => t.id == trainId);

        public LocomotiveDef GetLocomotive(TrainState train)
        {
            if (train == null || definitions == null || string.IsNullOrEmpty(train.locomotiveId)) return null;
            definitions.TryGet(train.locomotiveId, out LocomotiveDef loco);
            return loco;
        }

        public List<WagonDef> GetWagonDefs(TrainState train)
        {
            List<WagonDef> list = new List<WagonDef>(train != null ? train.wagons.Count : 0);
            if (train == null) return list;

            foreach (WagonState ws in train.wagons)
            {
                WagonDef def = null;
                if (definitions != null && !string.IsNullOrEmpty(ws.defId))
                    definitions.TryGet(ws.defId, out def);
                list.Add(def);
            }
            return list;
        }

        public TrainStats GetStats(TrainState train)
        {
            if (train == null) return default;
            LocomotiveDef loco = GetLocomotive(train);
            List<WagonDef> wagonDefs = GetWagonDefs(train);
            return TrainStats.Calculate(loco, train.locomotiveLevel, wagonDefs, train.wagons, balance);
        }

        public TrackDef GetCurrentTrack(TrainState train)
        {
            if (train == null || train.route == null || train.route.stops.Count < 2) return null;
            if (train.stopIndex < 0 || train.stopIndex >= train.route.stops.Count) return null;
            if (train.nextStopIndex < 0 || train.nextStopIndex >= train.route.stops.Count) return null;

            return network.FindTrack(train.route.stops[train.stopIndex], train.route.stops[train.nextStopIndex]);
        }

        public TravelProfile GetCurrentProfile(TrainState train)
        {
            TrackDef track = GetCurrentTrack(train);
            if (track == null) return default;
            TrainStats stats = GetStats(train);
            return new TravelProfile(track.Length, stats.MaxSpeed, stats.Acceleration);
        }

        /// <summary>0 at departure station, 1 at destination station.</summary>
        public float GetNormalizedProgress(TrainState train)
        {
            if (train == null || train.docked) return 0f;
            TravelProfile profile = GetCurrentProfile(train);
            if (profile.Distance <= 0d) return 1f;
            return Mathf.Clamp01((float)(profile.PositionAt(train.segmentTime) / profile.Distance));
        }

        public double GetCurrentSpeed(TrainState train)
        {
            if (train == null || train.docked) return 0d;
            return GetCurrentProfile(train).SpeedAt(train.segmentTime);
        }

        // ---- Simulation ----

        public void Simulate(double deltaSeconds)
        {
            if (deltaSeconds <= 0d) return;

            for (int i = 0; i < trains.Count; i++)
                SimulateTrain(trains[i], deltaSeconds);
        }

        private void SimulateTrain(TrainState train, double deltaSeconds)
        {
            if (train.route == null || train.route.stops.Count < 2) return;

            TrainStats stats = GetStats(train);
            if (stats.MaxSpeed <= 0f) return;

            // Cargo generates a small passive stream while the train is in active service.
            if (stats.PassiveIncomePerSecond > 0d)
            {
                double passive = stats.PassiveIncomePerSecond * stats.MoneyMultiplier * deltaSeconds;
                if (passive > 0d)
                {
                    BigNumber amount = new BigNumber(passive);
                    wallet.Add(amount);
                    train.lifetimeEarnings += amount;
                }
            }

            double remaining = deltaSeconds;
            int guard = 0;

            while (remaining > 1e-9 && guard++ < MaxTransitionsPerStep)
            {
                if (train.docked)
                {
                    double step = Math.Min(remaining, Math.Max(0d, train.dockRemaining));
                    train.dockRemaining -= step;
                    remaining -= step;

                    if (train.dockRemaining > 1e-9) break;

                    if (!TryDepart(train)) break;
                }
                else
                {
                    TrackDef track = GetCurrentTrack(train);
                    if (track == null)
                    {
                        train.docked = true;
                        train.dockRemaining = DockDuration;
                        train.segmentTime = 0d;
                        break;
                    }

                    TravelProfile profile = new TravelProfile(track.Length, stats.MaxSpeed, stats.Acceleration);
                    if (profile.TotalTime <= 1e-9)
                    {
                        Arrive(train, track, stats);
                        if (DockDuration <= 1e-9) break;
                        continue;
                    }

                    double timeLeft = Math.Max(0d, profile.TotalTime - train.segmentTime);
                    if (remaining < timeLeft)
                    {
                        double before = profile.PositionAt(train.segmentTime);
                        train.segmentTime += remaining;
                        train.odometer += Math.Max(0d, profile.PositionAt(train.segmentTime) - before);
                        remaining = 0d;
                    }
                    else
                    {
                        double before = profile.PositionAt(train.segmentTime);
                        train.odometer += Math.Max(0d, profile.Distance - before);
                        remaining -= timeLeft;
                        Arrive(train, track, stats);
                    }
                }
            }
        }

        private bool TryDepart(TrainState train)
        {
            if (train.route == null || train.route.stops.Count < 2) return false;
            if (train.stopIndex < 0 || train.stopIndex >= train.route.stops.Count) train.stopIndex = 0;

            int dir = train.direction;
            int nextIndex = RailNetwork.NextStopIndex(train.route, train.stopIndex, ref dir);
            string fromId = train.route.stops[train.stopIndex];
            string toId = train.route.stops[nextIndex];

            if (network.FindTrack(fromId, toId) == null) return false;

            train.direction = dir;
            train.nextStopIndex = nextIndex;
            train.docked = false;
            train.dockRemaining = 0d;
            train.segmentTime = 0d;

            EventBus.Publish(new TrainDeparted(train.id, fromId, toId));
            return true;
        }

        private void Arrive(TrainState train, TrackDef track, TrainStats stats)
        {
            train.stopIndex = train.nextStopIndex;
            train.docked = true;
            train.dockRemaining = DockDuration;
            train.segmentTime = 0d;
            train.tripsCompleted++;

            BigNumber payout = CalculateTripIncome(stats, track.Length);
            if (!payout.IsZero)
            {
                wallet.Add(payout);
                train.lastTripIncome = payout;
                train.lifetimeEarnings += payout;
            }

            string stationId = train.route.stops[train.stopIndex];
            EventBus.Publish(new TrainArrived(train.id, stationId, payout));
        }

        // ---- Economy & Estimates ----

        public BigNumber CalculateTripIncome(TrainStats stats, float trackLength)
        {
            double passengerFare = balance != null ? balance.passengerFarePerUnit : 0.05d;
            double cargoRate = balance != null ? balance.cargoRatePerUnit : 0.03d;
            double deliveryValue = balance != null && balance.defaultDelivery != null
                ? Math.Max(0.1d, balance.defaultDelivery.BaseValue)
                : 1d;

            double comfortFactor = Math.Max(0.25d, stats.Comfort);
            double passengerMoney = stats.PassengerCapacity * trackLength * passengerFare * comfortFactor;
            double cargoMoney = stats.CargoCapacity * trackLength * cargoRate * deliveryValue;
            double total = (passengerMoney + cargoMoney) * Math.Max(0f, stats.MoneyMultiplier);

            return total > 0d ? new BigNumber(total) : BigNumber.Zero;
        }

        public BigNumber EstimateIncomePerMinute(TrainState train)
        {
            if (train == null || train.route == null || train.route.stops.Count < 2) return BigNumber.Zero;
            TrainStats stats = GetStats(train);
            if (stats.MaxSpeed <= 0f) return BigNumber.Zero;

            // Walk one full cycle of legs (N legs for a loop, 2*(N-1) legs for ping-pong).
            int count = train.route.stops.Count;
            int legs = train.route.mode == RouteMode.Loop ? count : 2 * (count - 1);
            int idx = 0;
            int dir = 1;

            double cycleTime = 0d;
            BigNumber cyclePayout = BigNumber.Zero;

            for (int i = 0; i < legs; i++)
            {
                int next = RailNetwork.NextStopIndex(train.route, idx, ref dir);
                TrackDef track = network.FindTrack(train.route.stops[idx], train.route.stops[next]);
                if (track == null) return BigNumber.Zero;

                TravelProfile profile = new TravelProfile(track.Length, stats.MaxSpeed, stats.Acceleration);
                cycleTime += profile.TotalTime + DockDuration;
                cyclePayout += CalculateTripIncome(stats, track.Length);
                idx = next;
            }

            if (cycleTime <= 1e-6) return BigNumber.Zero;

            BigNumber tripRatePerMin = cyclePayout * new BigNumber(60d / cycleTime);
            BigNumber passivePerMin = new BigNumber(stats.PassiveIncomePerSecond * stats.MoneyMultiplier * 60d);
            return tripRatePerMin + passivePerMin;
        }

        // ---- Upgrades, Wagons, Routes ----

        public int GetUpgradeLimit(TrainSetDef set)
        {
            if (set != null) return set.UpgradeLimit;
            return balance != null ? balance.defaultUpgradeLimit : 10;
        }

        public int GetLocomotiveMaxLevel(TrainState train)
        {
            LocomotiveDef loco = GetLocomotive(train);
            return loco != null ? GetUpgradeLimit(loco.Set) : 0;
        }

        public BigNumber GetLocomotiveUpgradeCost(TrainState train)
        {
            LocomotiveDef loco = GetLocomotive(train);
            return loco != null ? loco.UpgradeCost.MoneyCostAt(train.locomotiveLevel) : BigNumber.Zero;
        }

        public bool TryUpgradeLocomotive(int trainId, out string reason)
        {
            TrainState train = GetTrain(trainId);
            LocomotiveDef loco = GetLocomotive(train);
            if (train == null || loco == null) { reason = "Train not found."; return false; }

            int maxLevel = GetUpgradeLimit(loco.Set);
            if (train.locomotiveLevel >= maxLevel)
            {
                reason = $"Reached set upgrade cap (Lv.{maxLevel}).";
                return false;
            }

            BigNumber cost = loco.UpgradeCost.MoneyCostAt(train.locomotiveLevel);
            if (!wallet.TrySpend(cost))
            {
                reason = $"Need ${cost}.";
                return false;
            }

            train.locomotiveLevel++;
            reason = null;
            EventBus.Publish(new FleetChanged(train.id));
            return true;
        }

        public int GetWagonMaxLevel(WagonDef wagon) => wagon != null ? GetUpgradeLimit(wagon.Set) : 0;

        public BigNumber GetWagonUpgradeCost(TrainState train, int wagonIndex)
        {
            if (train == null || wagonIndex < 0 || wagonIndex >= train.wagons.Count) return BigNumber.Zero;
            if (definitions == null || !definitions.TryGet(train.wagons[wagonIndex].defId, out WagonDef def))
                return BigNumber.Zero;
            return def.UpgradeCost.MoneyCostAt(train.wagons[wagonIndex].level);
        }

        public bool TryUpgradeWagon(int trainId, int wagonIndex, out string reason)
        {
            TrainState train = GetTrain(trainId);
            if (train == null || wagonIndex < 0 || wagonIndex >= train.wagons.Count)
            {
                reason = "Wagon not found.";
                return false;
            }

            WagonState ws = train.wagons[wagonIndex];
            if (definitions == null || !definitions.TryGet(ws.defId, out WagonDef def))
            {
                reason = "Wagon definition missing.";
                return false;
            }

            int maxLevel = GetUpgradeLimit(def.Set);
            if (ws.level >= maxLevel)
            {
                reason = $"Reached set upgrade cap (Lv.{maxLevel}).";
                return false;
            }

            BigNumber cost = def.UpgradeCost.MoneyCostAt(ws.level);
            if (!wallet.TrySpend(cost))
            {
                reason = $"Need ${cost}.";
                return false;
            }

            ws.level++;
            reason = null;
            EventBus.Publish(new FleetChanged(train.id));
            return true;
        }

        public bool TryBuyWagon(int trainId, WagonDef wagonDef, out string reason)
        {
            TrainState train = GetTrain(trainId);
            if (train == null || wagonDef == null) { reason = "Invalid train or wagon."; return false; }

            TrainStats stats = GetStats(train);
            if (train.wagons.Count >= stats.WagonSlots)
            {
                reason = $"No free wagon slots ({train.wagons.Count}/{stats.WagonSlots}).";
                return false;
            }

            BigNumber cost = new BigNumber(Math.Max(0d, wagonDef.CraftMoney));
            if (!wallet.TrySpend(cost))
            {
                reason = $"Need ${cost}.";
                return false;
            }

            train.wagons.Add(new WagonState { defId = wagonDef.Id, level = 0 });
            reason = null;
            EventBus.Publish(new FleetChanged(train.id));
            return true;
        }

        public BigNumber GetWagonSellRefund(WagonDef wagonDef)
        {
            if (wagonDef == null) return BigNumber.Zero;
            float rate = balance != null ? Mathf.Clamp01(balance.sellRefund) : 0.5f;
            return new BigNumber(Math.Max(0d, wagonDef.CraftMoney * rate));
        }

        public bool TrySellWagon(int trainId, int wagonIndex, out string reason)
        {
            TrainState train = GetTrain(trainId);
            if (train == null || wagonIndex < 0 || wagonIndex >= train.wagons.Count)
            {
                reason = "Wagon not found.";
                return false;
            }

            WagonDef def = null;
            if (definitions != null) definitions.TryGet(train.wagons[wagonIndex].defId, out def);

            train.wagons.RemoveAt(wagonIndex);
            BigNumber refund = GetWagonSellRefund(def);
            if (!refund.IsZero) wallet.Add(refund);

            reason = null;
            EventBus.Publish(new FleetChanged(train.id));
            return true;
        }

        public bool TrySetRoute(int trainId, RouteData newRoute, out string reason)
        {
            TrainState train = GetTrain(trainId);
            if (train == null) { reason = "Train not found."; return false; }

            if (!network.ValidateRoute(newRoute, out reason)) return false;

            string currentStation = null;
            if (train.route != null && train.stopIndex >= 0 && train.stopIndex < train.route.stops.Count)
                currentStation = train.route.stops[train.stopIndex];

            train.route = newRoute.Clone();
            int keepIndex = currentStation != null ? train.route.stops.IndexOf(currentStation) : -1;
            train.stopIndex = keepIndex >= 0 ? keepIndex : 0;
            train.direction = 1;
            int dir = train.direction;
            train.nextStopIndex = RailNetwork.NextStopIndex(train.route, train.stopIndex, ref dir);
            train.direction = dir;
            train.docked = false;
            train.dockRemaining = 0d;
            train.segmentTime = 0d;

            reason = null;
            EventBus.Publish(new FleetChanged(train.id));
            return true;
        }

        // ---- Persistence ----

        public string Capture()
        {
            return JsonUtility.ToJson(new Snapshot
            {
                nextTrainId = nextTrainId,
                trains = new List<TrainState>(trains)
            });
        }

        public void Restore(string json)
        {
            Snapshot snap = JsonUtility.FromJson<Snapshot>(json);
            trains.Clear();
            if (snap != null)
            {
                nextTrainId = Math.Max(1, snap.nextTrainId);
                if (snap.trains != null) trains.AddRange(snap.trains);
            }
            EventBus.Publish(new FleetChanged(0));
        }
    }
}
