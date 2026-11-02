using System;
using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>
    /// Owns and simulates the player's trains: movement along tracks, docking, passenger &amp; delivery
    /// payouts, town/region cargo development, wear &amp; maintenance (proactive repair, overhaul buff,
    /// station auto-repair, breakdown halt), wagon shop, set upgrade walls, and route assignment.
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
        private readonly DevelopmentManager development;

        private readonly List<TrainState> trains = new List<TrainState>();
        private int nextTrainId = 1;

        public FleetManager(DefinitionDatabase definitions, GameBalance balance, RailNetwork network, Wallet wallet)
            : this(definitions, balance, network, wallet, null)
        {
        }

        public FleetManager(DefinitionDatabase definitions, GameBalance balance, RailNetwork network,
            Wallet wallet, DevelopmentManager development)
        {
            this.definitions = definitions;
            this.balance = balance;
            this.network = network ?? new RailNetwork(null, null);
            this.wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            this.development = development;
        }

        public string SaveKey => "fleet";
        public IReadOnlyList<TrainState> Trains => trains;
        public RailNetwork Network => network;
        public GameBalance Balance => balance;
        public DevelopmentManager Development => development;

        public double DockDuration => balance != null ? Math.Max(0d, balance.dockSeconds) : 4d;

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
                condition = 1f,
                brokenDown = false,
                autoRepair = false,
                autoRepairThreshold = 0.5f,
                legSpeedFactor = 1f,
                docked = true,
                dockRemaining = 0.5d
            };

            if (balance.starterWagons != null)
            {
                foreach (WagonDef w in balance.starterWagons)
                    if (w != null) starter.wagons.Add(new WagonState { defId = w.Id, level = 0 });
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
                    starter.docked = false;
                    starter.dockRemaining = 0d;
                    starter.segmentTime = 0d;
                    starter.legSpeedFactor = EvaluateConditionSpeedFactor(starter);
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

        /// <summary>Speed multiplier from condition (worn taper / 0 if broken) and active Check-Up Overhaul buff.</summary>
        public float EvaluateConditionSpeedFactor(TrainState train)
        {
            if (train == null || train.brokenDown || train.condition <= 1e-6f) return 0f;

            float threshold = balance != null ? Mathf.Clamp(balance.wornThreshold, 0.05f, 0.99f) : 0.5f;
            float minFactor = balance != null ? Mathf.Clamp(balance.wornMinSpeedFactor, 0.1f, 1f) : 0.55f;

            float factor = train.condition >= threshold
                ? 1f
                : Mathf.Lerp(minFactor, 1f, Mathf.Clamp01((float)(train.condition / threshold)));

            if (train.overhaulDistanceRemaining > 1e-6)
                factor *= 1f + (balance != null ? Mathf.Max(0f, balance.overhaulSpeedBonus) : 0.12f);

            return factor;
        }

        public float GetEffectiveMaxSpeed(TrainState train, TrainStats stats)
        {
            if (train == null || train.brokenDown) return 0f;
            float factor = train.docked
                ? EvaluateConditionSpeedFactor(train)
                : (train.legSpeedFactor > 0f ? train.legSpeedFactor : EvaluateConditionSpeedFactor(train));
            return stats.MaxSpeed * factor;
        }

        public TravelProfile GetCurrentProfile(TrainState train)
        {
            TrackDef track = GetCurrentTrack(train);
            if (track == null || train.brokenDown) return default;
            TrainStats stats = GetStats(train);
            float effectiveSpeed = GetEffectiveMaxSpeed(train, stats);
            if (effectiveSpeed <= 0f) return default;
            return new TravelProfile(track.Length, effectiveSpeed, stats.Acceleration);
        }

        /// <summary>0 at departure station, 1 at destination station.</summary>
        public float GetNormalizedProgress(TrainState train)
        {
            if (train == null || train.docked) return 0f;
            TrackDef track = GetCurrentTrack(train);
            if (track == null || track.Length <= 0f) return 1f;
            TrainStats stats = GetStats(train);
            float factor = train.legSpeedFactor > 0f ? train.legSpeedFactor : 1f;
            TravelProfile profile = new TravelProfile(track.Length, stats.MaxSpeed * factor, stats.Acceleration);
            return Mathf.Clamp01((float)(profile.PositionAt(train.segmentTime) / profile.Distance));
        }

        public double GetCurrentSpeed(TrainState train)
        {
            if (train == null || train.docked || train.brokenDown) return 0d;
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
            if (train.brokenDown) return;

            TrainStats stats = GetStats(train);
            if (stats.MaxSpeed <= 0f) return;

            double wearBase = GetBaseWearPerUnit(stats);
            double remaining = deltaSeconds;
            int guard = 0;

            while (remaining > 1e-9 && !train.brokenDown && guard++ < MaxTransitionsPerStep)
            {
                if (train.docked)
                {
                    if (train.autoRepair && train.condition <= train.autoRepairThreshold)
                        TryAutoRepairAtStation(train);

                    double step = Math.Min(remaining, Math.Max(0d, train.dockRemaining));
                    train.dockRemaining -= step;
                    remaining -= step;
                    CreditPassiveIncome(train, stats, step);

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

                    float speedFactor = train.legSpeedFactor > 0f ? train.legSpeedFactor : EvaluateConditionSpeedFactor(train);
                    if (speedFactor <= 0f)
                    {
                        TriggerBreakdown(train);
                        break;
                    }

                    TravelProfile profile = new TravelProfile(track.Length, stats.MaxSpeed * speedFactor, stats.Acceleration);
                    if (profile.TotalTime <= 1e-9)
                    {
                        Arrive(train, track, stats);
                        if (DockDuration <= 1e-9) break;
                        continue;
                    }

                    double posBefore = profile.PositionAt(train.segmentTime);
                    double distToStation = Math.Max(0d, profile.Distance - posBefore);
                    double maxDistBeforeBreak = MaxDistanceBeforeBreakdown(train, wearBase);

                    if (maxDistBeforeBreak < distToStation - 1e-9)
                    {
                        // Train will wear down to 0% before reaching the next station unless remaining dt ends earlier.
                        double breakPos = posBefore + maxDistBeforeBreak;
                        double breakSegTime = profile.TimeAtPosition(breakPos);
                        double dtToBreak = Math.Max(0d, breakSegTime - train.segmentTime);

                        if (remaining < dtToBreak)
                        {
                            train.segmentTime += remaining;
                            double dist = Math.Max(0d, profile.PositionAt(train.segmentTime) - posBefore);
                            train.odometer += dist;
                            ConsumeWearForDistance(train, dist, wearBase);
                            CreditPassiveIncome(train, stats, remaining);
                            remaining = 0d;
                        }
                        else
                        {
                            train.segmentTime = breakSegTime;
                            train.odometer += maxDistBeforeBreak;
                            ConsumeWearForDistance(train, maxDistBeforeBreak, wearBase);
                            CreditPassiveIncome(train, stats, dtToBreak);
                            TriggerBreakdown(train);
                            remaining = 0d;
                            break;
                        }
                    }
                    else
                    {
                        double timeLeft = Math.Max(0d, profile.TotalTime - train.segmentTime);
                        if (remaining < timeLeft)
                        {
                            train.segmentTime += remaining;
                            double dist = Math.Max(0d, profile.PositionAt(train.segmentTime) - posBefore);
                            train.odometer += dist;
                            ConsumeWearForDistance(train, dist, wearBase);
                            CreditPassiveIncome(train, stats, remaining);
                            remaining = 0d;
                        }
                        else
                        {
                            train.odometer += distToStation;
                            ConsumeWearForDistance(train, distToStation, wearBase);
                            CreditPassiveIncome(train, stats, timeLeft);
                            remaining -= timeLeft;
                            Arrive(train, track, stats);
                        }
                    }
                }
            }
        }

        private void CreditPassiveIncome(TrainState train, TrainStats stats, double dt)
        {
            if (dt <= 0d || stats.PassiveIncomePerSecond <= 0d) return;
            double passive = stats.PassiveIncomePerSecond * stats.MoneyMultiplier * dt;
            if (passive <= 0d) return;

            BigNumber amount = new BigNumber(passive);
            wallet.Add(amount);
            train.lifetimeEarnings += amount;
        }

        private bool TryDepart(TrainState train)
        {
            if (train.brokenDown || train.condition <= 1e-6f)
            {
                TriggerBreakdown(train);
                return false;
            }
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
            train.legSpeedFactor = EvaluateConditionSpeedFactor(train);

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

            string stationId = train.route.stops[train.stopIndex];
            StationDef destStation = network.GetStation(stationId);

            BigNumber payout = CalculateTripIncome(stats, track.Length, destStation, track.Scenic);
            if (!payout.IsZero)
            {
                wallet.Add(payout);
                train.lastTripIncome = payout;
                train.lifetimeEarnings += payout;
            }

            if (development != null && destStation != null && stats.CargoCapacity > 0f)
                development.RecordCargoDelivery(destStation, stats.CargoCapacity * stats.WelfareRateMultiplier);

            if (train.autoRepair && train.condition <= train.autoRepairThreshold)
                TryAutoRepairAtStation(train);
            else if (train.condition <= 1e-6f)
                TriggerBreakdown(train);

            EventBus.Publish(new TrainArrived(train.id, stationId, payout));
        }

        // ---- Wear & Maintenance ----

        public double GetBaseWearPerUnit(TrainStats stats)
        {
            double rate = balance != null ? Math.Max(0f, balance.wearPerDistanceUnit) : 0d;
            return rate * Math.Max(0f, stats.MaintenanceRate);
        }

        private double MaxDistanceBeforeBreakdown(TrainState train, double wearBase)
        {
            if (wearBase <= 1e-12) return double.PositiveInfinity;
            if (train.condition <= 1e-6f) return 0d;

            double ovMul = balance != null ? Math.Max(0.05d, balance.overhaulWearMultiplier) : 0.5d;
            double ovRate = wearBase * ovMul;
            double maxDuringOv = train.condition / ovRate;

            if (maxDuringOv <= train.overhaulDistanceRemaining)
                return maxDuringOv;

            double condAfterOv = train.condition - train.overhaulDistanceRemaining * ovRate;
            return train.overhaulDistanceRemaining + condAfterOv / wearBase;
        }

        private void ConsumeWearForDistance(TrainState train, double dist, double wearBase)
        {
            if (dist <= 0d) return;

            double ovPart = Math.Min(dist, Math.Max(0d, train.overhaulDistanceRemaining));
            double normalPart = dist - ovPart;
            train.overhaulDistanceRemaining = Math.Max(0d, train.overhaulDistanceRemaining - ovPart);

            if (wearBase <= 1e-12) return;

            double ovMul = balance != null ? Math.Max(0.05d, balance.overhaulWearMultiplier) : 0.5d;
            double wear = ovPart * wearBase * ovMul + normalPart * wearBase;
            train.condition = Math.Clamp(train.condition - wear, 0d, 1d);
        }

        private static void TriggerBreakdown(TrainState train)
        {
            train.condition = 0f;
            if (train.brokenDown) return;
            train.brokenDown = true;
            train.breakdownCount++;
            EventBus.Publish(new TrainBrokenDown(train.id));
        }

        /// <summary>Total money invested in this train's locomotive, wagons, and upgrade levels.</summary>
        public BigNumber GetInvestedValue(TrainState train)
        {
            if (train == null) return BigNumber.Zero;
            BigNumber total = BigNumber.Zero;

            LocomotiveDef loco = GetLocomotive(train);
            if (loco != null)
            {
                total += new BigNumber(Math.Max(0d, loco.CraftMoney));
                for (int lv = 0; lv < train.locomotiveLevel; lv++)
                    total += loco.UpgradeCost.MoneyCostAt(lv);
            }

            List<WagonDef> wagonDefs = GetWagonDefs(train);
            for (int i = 0; i < wagonDefs.Count; i++)
            {
                WagonDef w = wagonDefs[i];
                if (w == null) continue;
                total += new BigNumber(Math.Max(0d, w.CraftMoney));
                for (int lv = 0; lv < train.wagons[i].level; lv++)
                    total += w.UpgradeCost.MoneyCostAt(lv);
            }

            return total;
        }

        private BigNumber GetFullRepairBaseCost(TrainState train)
        {
            double flat = balance != null ? Math.Max(0d, balance.baseRepairFee) : 12d;
            float share = balance != null ? Mathf.Max(0f, balance.repairCostPerInvestedMoney) : 0.12f;
            return new BigNumber(flat) + GetInvestedValue(train) * new BigNumber(share);
        }

        public BigNumber GetRepairCost(TrainState train, bool isAutoStationRepair = false)
        {
            if (train == null) return BigNumber.Zero;
            double missing = Math.Clamp(1d - train.condition, 0d, 1d);
            if (missing <= 1e-4d && !train.brokenDown) return BigNumber.Zero;

            BigNumber cost = GetFullRepairBaseCost(train) * new BigNumber(Math.Max(0.05d, missing));

            if (train.brokenDown)
            {
                float emergency = balance != null ? Mathf.Max(1f, balance.emergencyRepairMultiplier) : 1.35f;
                cost *= new BigNumber(emergency);
            }
            else if (isAutoStationRepair)
            {
                float autoMul = balance != null ? Mathf.Max(0.1f, balance.autoRepairCostMultiplier) : 0.90f;
                cost *= new BigNumber(autoMul);
            }

            return cost;
        }

        public BigNumber GetOverhaulCost(TrainState train)
        {
            if (train == null) return BigNumber.Zero;
            float ovMul = balance != null ? Mathf.Max(1f, balance.overhaulCostMultiplier) : 1.55f;
            BigNumber cost = GetFullRepairBaseCost(train) * new BigNumber(ovMul);
            if (train.brokenDown)
            {
                float emergency = balance != null ? Mathf.Max(1f, balance.emergencyRepairMultiplier) : 1.35f;
                cost *= new BigNumber(emergency);
            }
            return cost;
        }

        public bool TryRepairTrain(int trainId, out string reason)
        {
            TrainState train = GetTrain(trainId);
            if (train == null) { reason = "Train not found."; return false; }
            if (!train.brokenDown && train.condition >= 0.999f)
            {
                reason = "Train is already at 100% condition.";
                return false;
            }

            BigNumber cost = GetRepairCost(train, isAutoStationRepair: false);
            if (!wallet.TrySpend(cost))
            {
                reason = $"Need ${cost} to repair.";
                return false;
            }

            double preservedPos = CaptureCurrentSegmentPosition(train);
            train.condition = 1f;
            train.brokenDown = false;
            train.lifetimeMaintenanceSpent += cost;
            ResyncSegmentForNewSpeed(train, preservedPos);

            reason = null;
            EventBus.Publish(new TrainRepaired(train.id, cost, wasOverhaul: false, wasAuto: false));
            EventBus.Publish(new FleetChanged(train.id));
            return true;
        }

        /// <summary>Restores 100% condition and grants a temporary Check-Up Overhaul buff (+speed, half wear).</summary>
        public bool TryOverhaulTrain(int trainId, out string reason)
        {
            TrainState train = GetTrain(trainId);
            if (train == null) { reason = "Train not found."; return false; }

            BigNumber cost = GetOverhaulCost(train);
            if (!wallet.TrySpend(cost))
            {
                reason = $"Need ${cost} for Check-Up Overhaul.";
                return false;
            }

            double preservedPos = CaptureCurrentSegmentPosition(train);
            train.condition = 1f;
            train.brokenDown = false;
            train.overhaulDistanceRemaining = balance != null ? Math.Max(0d, balance.overhaulBuffDistance) : 600d;
            train.lifetimeMaintenanceSpent += cost;
            ResyncSegmentForNewSpeed(train, preservedPos);

            reason = null;
            EventBus.Publish(new TrainRepaired(train.id, cost, wasOverhaul: true, wasAuto: false));
            EventBus.Publish(new FleetChanged(train.id));
            return true;
        }

        public void SetAutoRepair(int trainId, bool enabled, float threshold = 0.5f)
        {
            TrainState train = GetTrain(trainId);
            if (train == null) return;
            train.autoRepair = enabled;
            train.autoRepairThreshold = Mathf.Clamp(threshold, 0.1f, 0.95f);
            EventBus.Publish(new FleetChanged(train.id));
        }

        private bool TryAutoRepairAtStation(TrainState train)
        {
            if (train.condition >= 0.999f && !train.brokenDown) return false;
            BigNumber cost = GetRepairCost(train, isAutoStationRepair: true);
            if (!wallet.TrySpend(cost)) return false;

            train.condition = 1f;
            train.brokenDown = false;
            train.lifetimeMaintenanceSpent += cost;
            EventBus.Publish(new TrainRepaired(train.id, cost, wasOverhaul: false, wasAuto: true));
            return true;
        }

        private double CaptureCurrentSegmentPosition(TrainState train)
        {
            if (train == null || train.docked) return 0d;
            TrackDef track = GetCurrentTrack(train);
            if (track == null) return 0d;
            TrainStats stats = GetStats(train);
            float oldFactor = train.legSpeedFactor > 0f ? train.legSpeedFactor : 1f;
            TravelProfile oldProfile = new TravelProfile(track.Length, stats.MaxSpeed * oldFactor, stats.Acceleration);
            return oldProfile.PositionAt(train.segmentTime);
        }

        private void ResyncSegmentForNewSpeed(TrainState train, double preservedPosition)
        {
            train.legSpeedFactor = EvaluateConditionSpeedFactor(train);
            if (train.docked) return;
            TrackDef track = GetCurrentTrack(train);
            if (track == null || train.legSpeedFactor <= 0f) return;
            TrainStats stats = GetStats(train);
            TravelProfile newProfile = new TravelProfile(track.Length, stats.MaxSpeed * train.legSpeedFactor, stats.Acceleration);
            train.segmentTime = newProfile.TimeAtPosition(preservedPosition);
        }

        // ---- Economy & Estimates ----

        public BigNumber CalculateTripIncome(TrainStats stats, float trackLength, StationDef destination = null, bool scenicTrack = false)
        {
            double passengerFare = balance != null ? balance.passengerFarePerUnit : 0.05d;
            double cargoRate = balance != null ? balance.cargoRatePerUnit : 0.03d;
            double deliveryValue = balance != null && balance.defaultDelivery != null
                ? Math.Max(0.1d, balance.defaultDelivery.BaseValue)
                : 1d;

            RegionDef region = destination != null ? destination.Region : null;
            double comfortFactor = region != null
                ? region.EvaluateComfortSuitability(stats.Comfort)
                : Math.Max(0.25d, stats.Comfort);

            if (scenicTrack && stats.Comfort > 1f)
            {
                float scenicBonus = balance != null ? Mathf.Max(0f, balance.scenicComfortBonus) : 0.35f;
                comfortFactor *= 1d + (stats.Comfort - 1d) * scenicBonus;
            }

            double passengerMoney = stats.PassengerCapacity * trackLength * passengerFare * comfortFactor;
            double cargoMoney = stats.CargoCapacity * trackLength * cargoRate * deliveryValue;

            double townMul = development != null && destination != null
                ? development.GetStationPayoutMultiplier(destination)
                : 1d;

            double total = (passengerMoney + cargoMoney) * townMul * Math.Max(0f, stats.MoneyMultiplier);
            return total > 0d ? new BigNumber(total) : BigNumber.Zero;
        }

        public BigNumber EstimateIncomePerMinute(TrainState train)
        {
            if (train == null || train.route == null || train.route.stops.Count < 2 || train.brokenDown)
                return BigNumber.Zero;

            TrainStats stats = GetStats(train);
            float effectiveSpeed = stats.MaxSpeed * Mathf.Max(0.1f, EvaluateConditionSpeedFactor(train));
            if (effectiveSpeed <= 0f) return BigNumber.Zero;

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

                StationDef dest = network.GetStation(train.route.stops[next]);
                TravelProfile profile = new TravelProfile(track.Length, effectiveSpeed, stats.Acceleration);
                cycleTime += profile.TotalTime + DockDuration;
                cyclePayout += CalculateTripIncome(stats, track.Length, dest, track.Scenic);
                idx = next;
            }

            if (cycleTime <= 1e-6) return BigNumber.Zero;

            BigNumber tripRatePerMin = cyclePayout * new BigNumber(60d / cycleTime);
            BigNumber passivePerMin = new BigNumber(stats.PassiveIncomePerSecond * stats.MoneyMultiplier * 60d);
            return tripRatePerMin + passivePerMin;
        }

        public BigNumber EstimateMaintenanceCostPerMinute(TrainState train)
        {
            if (train == null || train.route == null || train.route.stops.Count < 2 || train.brokenDown)
                return BigNumber.Zero;

            TrainStats stats = GetStats(train);
            double wearPerUnit = GetBaseWearPerUnit(stats);
            if (wearPerUnit <= 1e-12) return BigNumber.Zero;
            if (train.overhaulDistanceRemaining > 1e-6 && balance != null)
                wearPerUnit *= balance.overhaulWearMultiplier;

            float effectiveSpeed = stats.MaxSpeed * Mathf.Max(0.1f, EvaluateConditionSpeedFactor(train));
            int count = train.route.stops.Count;
            int legs = train.route.mode == RouteMode.Loop ? count : 2 * (count - 1);
            int idx = 0, dir = 1;
            double cycleTime = 0d, cycleDist = 0d;

            for (int i = 0; i < legs; i++)
            {
                int next = RailNetwork.NextStopIndex(train.route, idx, ref dir);
                TrackDef track = network.FindTrack(train.route.stops[idx], train.route.stops[next]);
                if (track == null) return BigNumber.Zero;
                TravelProfile profile = new TravelProfile(track.Length, effectiveSpeed, stats.Acceleration);
                cycleTime += profile.TotalTime + DockDuration;
                cycleDist += track.Length;
                idx = next;
            }

            if (cycleTime <= 1e-6) return BigNumber.Zero;
            double wearPerMin = cycleDist * wearPerUnit * (60d / cycleTime);
            float rateMul = train.autoRepair && balance != null ? balance.autoRepairCostMultiplier : 1f;
            return GetFullRepairBaseCost(train) * new BigNumber(wearPerMin * rateMul);
        }

        // ---- Upgrades, Set Wall, Wagons, Routes ----

        public int GetUpgradeLimit(TrainSetDef set)
        {
            if (set != null) return set.UpgradeLimit;
            return balance != null ? balance.defaultUpgradeLimit : 6;
        }

        public SetWallStatus GetSetWallStatus(TrainState train)
        {
            if (train == null) return default;
            LocomotiveDef loco = GetLocomotive(train);
            TrainSetDef set = loco != null ? loco.Set : null;
            int limit = GetUpgradeLimit(set);
            bool locoAtCap = train.locomotiveLevel >= limit;

            List<WagonDef> wagonDefs = GetWagonDefs(train);
            int wagonsAtCap = 0;
            for (int i = 0; i < train.wagons.Count; i++)
            {
                int wLim = wagonDefs[i] != null ? GetUpgradeLimit(wagonDefs[i].Set) : limit;
                if (train.wagons[i].level >= wLim) wagonsAtCap++;
            }

            string setName = set != null ? set.DisplayName : "Starter Set";
            string msg;
            if (locoAtCap && wagonsAtCap >= train.wagons.Count)
                msg = $"★ {setName} MAXED (Lv.{limit}/{limit})! Develop towns & craft the Tier {(set != null ? set.Tier + 1 : 2)} Locomotive to unlock higher wagon sets.";
            else if (locoAtCap)
                msg = $"Locomotive hit {setName} cap (Lv.{limit}). Finish upgrading wagons ({wagonsAtCap}/{train.wagons.Count} maxed) or prepare Tier {(set != null ? set.Tier + 1 : 2)} crafting.";
            else
                msg = $"{setName} Tier {(set != null ? set.Tier : 1)} • Upgrade cap Lv.{limit}";

            return new SetWallStatus(set, limit, locoAtCap, wagonsAtCap, train.wagons.Count, msg);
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
                string setName = loco.Set != null ? loco.Set.DisplayName : "current set";
                reason = $"Upgrade Wall: {setName} cap is Lv.{maxLevel}. Craft the next tier locomotive to progress!";
                return false;
            }

            BigNumber cost = loco.UpgradeCost.MoneyCostAt(train.locomotiveLevel);
            if (!wallet.TrySpend(cost))
            {
                reason = $"Need ${cost}.";
                return false;
            }

            double preservedPos = CaptureCurrentSegmentPosition(train);
            train.locomotiveLevel++;
            ResyncSegmentForNewSpeed(train, preservedPos);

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
                string setName = def.Set != null ? def.Set.DisplayName : "current set";
                reason = $"Upgrade Wall: {setName} cap is Lv.{maxLevel}. Unlock the next locomotive set!";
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

            double preservedPos = CaptureCurrentSegmentPosition(train);
            train.wagons.Add(new WagonState { defId = wagonDef.Id, level = 0 });
            ResyncSegmentForNewSpeed(train, preservedPos);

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

            double preservedPos = CaptureCurrentSegmentPosition(train);
            train.wagons.RemoveAt(wagonIndex);
            ResyncSegmentForNewSpeed(train, preservedPos);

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
            train.legSpeedFactor = EvaluateConditionSpeedFactor(train);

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
                if (snap.trains != null)
                {
                    foreach (TrainState t in snap.trains)
                    {
                        if (!t.brokenDown && t.condition <= 0f) t.condition = 1f;
                        if (t.autoRepairThreshold <= 0f) t.autoRepairThreshold = 0.5f;
                        if (t.legSpeedFactor <= 0f) t.legSpeedFactor = EvaluateConditionSpeedFactor(t);
                        trains.Add(t);
                    }
                }
            }
            EventBus.Publish(new FleetChanged(0));
        }
    }
}
