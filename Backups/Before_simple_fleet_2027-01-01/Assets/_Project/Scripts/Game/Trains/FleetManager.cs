using System;
using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>
    /// Owns and simulates the player's trains: movement along tracks, docking, passenger &amp; delivery
    /// payouts, town/region cargo development, wear (it slows trains down to their locomotive's Condition Floor but never
    /// stops them; they rest at the ends of their line, see FleetManager.Lines.cs), wagon shop and set upgrade walls.
    /// Step-size independent so live frames and offline fast-forwards produce identical results.
    /// </summary>
    public sealed partial class FleetManager : ISimulated, ISaveable
    {
        private const int MaxTransitionsPerStep = 100_000;

        [Serializable]
        private class Snapshot
        {
            public int nextTrainId = 1;
            public bool autoRepairUnlocked;
            public int selectedTrainId;
            public List<TrainState> trains = new List<TrainState>();
            public List<SpareLocomotive> spareLocomotives = new List<SpareLocomotive>();
            public List<WagonState> spareWagons = new List<WagonState>();
        }

        private readonly DefinitionDatabase definitions;
        private readonly GameBalance balance;
        private readonly RailNetwork network;
        private readonly Wallet wallet;
        private readonly DevelopmentManager development;
        private readonly InventoryManager inventory;

        private readonly List<TrainState> trains = new List<TrainState>();
        private int nextTrainId = 1;
        private bool autoRepairUnlocked;
        private NetworkAccess access;
        private NewLineBonus newLineBonus;
        private TechTreeManager techTree;
        private ManagerProgression manager;
        private int selectedTrainId;

        public FleetManager(DefinitionDatabase definitions, GameBalance balance, RailNetwork network, Wallet wallet)
            : this(definitions, balance, network, wallet, null, null)
        {
        }

        public FleetManager(DefinitionDatabase definitions, GameBalance balance, RailNetwork network,
            Wallet wallet, DevelopmentManager development)
            : this(definitions, balance, network, wallet, development, null)
        {
        }

        public FleetManager(DefinitionDatabase definitions, GameBalance balance, RailNetwork network,
            Wallet wallet, DevelopmentManager development, InventoryManager inventory)
        {
            this.definitions = definitions;
            this.balance = balance;
            this.network = network ?? new RailNetwork(null, null);
            this.wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            this.development = development;
            this.inventory = inventory;
            autoRepairUnlocked = balance != null && balance.autoRepairUnlockedAtStart;
        }

        public string SaveKey => "fleet";
        public IReadOnlyList<TrainState> Trains => trains;
        public RailNetwork Network => network;
        public GameBalance Balance => balance;
        public DevelopmentManager Development => development;

        /// <summary>Unlock / rail-level rules for stations, tracks and locomotives (optional; null = everything open).</summary>
        public NetworkAccess Access => access;
        public void SetAccess(NetworkAccess networkAccess) => access = networkAccess;

        /// <summary>Temporary payout boost for newly opened stations (optional).</summary>
        public NewLineBonus NewLineBonus => newLineBonus;
        public void SetNewLineBonus(NewLineBonus bonus) => newLineBonus = bonus;

        /// <summary>Town Development multiplier × new-line bonus for deliveries arriving at a station.</summary>
        public double GetDestinationPayoutMultiplier(StationDef destination)
        {
            if (destination == null) return 1d;
            double town = development != null ? development.GetStationPayoutMultiplier(destination) : 1d;
            double fresh = newLineBonus != null ? newLineBonus.GetPayoutMultiplier(destination.Id) : 1d;
            return town * fresh;
        }
        public InventoryManager Inventory => inventory;

        public TechTreeManager TechTree => techTree;
        public void SetTechTree(TechTreeManager tree) => techTree = tree;
        /// <summary>Manager (Conductor) levels decide how many train lines you can run.</summary>
        public void SetManager(ManagerProgression managerProgression) => manager = managerProgression;

        // ---- Train selection (the HUD shows one train at a time) ----

        public int SelectedTrainId => GetSelectedTrain()?.id ?? 0;

        /// <summary>The train the HUD is showing; falls back to the first train.</summary>
        public TrainState GetSelectedTrain()
        {
            TrainState t = GetTrain(selectedTrainId);
            return t ?? (trains.Count > 0 ? trains[0] : null);
        }

        public void SelectTrain(int trainId)
        {
            if (GetTrain(trainId) == null || trainId == selectedTrainId) return;
            TrainState before = GetSelectedTrain();
            if (before != null && before.id != trainId) before.brake = 0f; // nobody is holding it any more
            selectedTrainId = trainId;
            EventBus.Publish(new SelectedTrainChanged(trainId));
        }

        /// <summary>Selects the next (or previous) train in the fleet, wrapping around.</summary>
        public void SelectNextTrain(int step = 1)
        {
            if (trains.Count == 0) return;
            int idx = Math.Max(0, trains.IndexOf(GetSelectedTrain()));
            int next = ((idx + step) % trains.Count + trains.Count) % trains.Count;
            SelectTrain(trains[next].id);
        }

        public double DockDuration => balance != null ? Math.Max(0d, balance.dockSeconds) : 4d;

        /// <summary>Auto-Repair (Manager level reward, research milestone or GameBalance.autoRepairUnlockedAtStart): rests take less time, for a fee.</summary>
        public bool AutoRepairUnlocked => autoRepairUnlocked;

        /// <summary>Unlocks Auto-Repair and switches it on for every line.</summary>
        public void UnlockAutoRepair()
        {
            if (autoRepairUnlocked) return;
            autoRepairUnlocked = true;
            foreach (TrainState t in trains) t.autoRepair = true;
            EventBus.Publish(new FleetChanged(0));
        }

        public void EnsureStarterFleet(bool grantStartingMoney = false)
        {
            if (grantStartingMoney && balance != null && balance.startingMoney > 0d)
                wallet.Add(new BigNumber(balance.startingMoney));

            if (trains.Count > 0 || balance == null || balance.starterLocomotive == null) return;

            TrainState starter = new TrainState
            {
                id = nextTrainId++,
                name = "Train 1", // the player can rename it (RenameLine)
                locomotiveId = balance.starterLocomotive.Id,
                locomotiveLevel = 0,
                condition = 1f,
                autoRepair = autoRepairUnlocked,
                autoStoreMaterialsAtStop = true,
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
                    starter.legSpeedFactor = EvaluateSpeedFactor(starter);
                    RestockTrainDeliveriesAtStation(starter, balance.starterRouteFrom);
                }
            }
            else if (balance.starterRouteFrom != null)
            {
                RestockTrainDeliveriesAtStation(starter, balance.starterRouteFrom);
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
            return TrainStats.Calculate(loco, train.locomotiveLevel, wagonDefs, train.wagons, balance,
                techTree != null ? techTree.GetModifiers : (Func<GameDefinition, IReadOnlyList<StatModifier>>)null, CurrentEffects);
        }

        /// <summary>Lowest condition this train can wear down to (from its locomotive).</summary>
        public float GetConditionFloor(TrainState train) => train != null ? GetStats(train).ConditionFloor : 0.4f;

        /// <summary>Speed lost from wear, 0..1 (0.2 = 20% slower). Every 1% condition lost costs speedLossPerConditionLost %.</summary>
        public float GetWearSlowdown(TrainState train)
        {
            if (train == null) return 0f;
            float lossPerPoint = balance != null ? Mathf.Clamp01(balance.speedLossPerConditionLost) : 0.5f;
            return Mathf.Clamp01((float)(1d - train.condition) * lossPerPoint);
        }

        /// <summary>Speed multiplier from wear slowdown and the active Check-Up Overhaul buff. Never 0: trains never stop.</summary>
        public float EvaluateConditionSpeedFactor(TrainState train)
        {
            if (train == null) return 0f;
            float factor = Mathf.Max(0.05f, 1f - GetWearSlowdown(train));

            if (train.overhaulDistanceRemaining > 1e-6)
                factor *= 1f + (balance != null ? Mathf.Max(0f, balance.overhaulSpeedBonus) : 0.12f);

            return factor;
        }

        public float GetEffectiveMaxSpeed(TrainState train, TrainStats stats)
        {
            if (train == null) return 0f;
            float factor = train.docked
                ? EvaluateConditionSpeedFactor(train) * WantedDrive(train)
                : (train.legSpeedFactor > 0f ? train.legSpeedFactor : EvaluateSpeedFactor(train));
            return stats.MaxSpeed * factor;
        }

        /// <summary>Accelerate → cruise → brake for a leg; braking eases into the station (GameBalance.arrivalBrakeSeconds).</summary>
        public TravelProfile MakeProfile(double length, double maxSpeed, double acceleration)
        {
            double brakeSeconds = balance != null ? balance.arrivalBrakeSeconds : 0d;
            double decel = acceleration;
            if (brakeSeconds > 0d && maxSpeed > 0d) decel = Math.Min(acceleration > 0d ? acceleration : double.PositiveInfinity, maxSpeed / brakeSeconds);
            return new TravelProfile(length, maxSpeed, acceleration, decel);
        }

        public TravelProfile GetCurrentProfile(TrainState train)
        {
            RailLeg leg = GetCurrentLeg(train);
            if (!leg.Exists) return default;
            TrainStats stats = GetStats(train);
            float effectiveSpeed = GetEffectiveMaxSpeed(train, stats);
            if (effectiveSpeed <= 0f) return default;
            return MakeProfile(leg.Length, effectiveSpeed, stats.Acceleration);
        }

        /// <summary>0 at departure station, 1 at destination station.</summary>
        public float GetNormalizedProgress(TrainState train)
        {
            if (train == null || train.docked) return 0f;
            RailLeg leg = GetCurrentLeg(train);
            if (!leg.Exists || leg.Length <= 0f) return 1f;
            TrainStats stats = GetStats(train);
            float factor = train.legSpeedFactor > 0f ? train.legSpeedFactor : 1f;
            TravelProfile profile = MakeProfile(leg.Length, stats.MaxSpeed * factor, stats.Acceleration);
            return Mathf.Clamp01((float)(profile.PositionAt(train.segmentTime) / profile.Distance));
        }

        public double GetCurrentSpeed(TrainState train)
        {
            if (train == null || train.docked || train.breakdownRemaining > 0d) return 0d;
            return GetCurrentProfile(train).SpeedAt(train.segmentTime);
        }

        /// <summary>Seconds until the train reaches its next station (0 at a station).</summary>
        public double GetSecondsToNextStop(TrainState train)
        {
            if (train == null || train.docked) return 0d;
            TravelProfile profile = GetCurrentProfile(train);
            return Math.Max(0d, profile.TotalTime - train.segmentTime) + train.breakdownRemaining;
        }

        // ---- Simulation ----

        // Simulate(seconds) is in FleetManager.Temporary.cs.

        /// <param name="away">Part of a big step: nobody is at the levers.</param>
        private void SimulateTrain(TrainState train, double deltaSeconds, bool away)
        {
            if (train.route == null || train.route.stops.Count < 2) return;

            TrainStats stats = GetStats(train);
            if (stats.MaxSpeed <= 0f) return;

            double wearBase = GetBaseWearPerUnit(stats);
            double floor = stats.ConditionFloor;
            if (away) train.brake = 0f; // live steps are short: this is time away, nobody holds the brake
            if (!train.docked && train.breakdownRemaining <= 0d) FollowLevers(train, deltaSeconds);
            double remaining = deltaSeconds;
            int guard = 0;

            while (remaining > 1e-9 && guard++ < MaxTransitionsPerStep)
            {
                if (train.docked)
                {
                    double pace = StopPace(train);
                    double step = Math.Min(remaining, Math.Max(0d, Math.Max(train.dockRemaining / pace, train.restRemaining)));
                    train.dockRemaining = Math.Max(0d, train.dockRemaining - step * pace);
                    AdvanceRest(train, step);
                    AdvanceDriving(train, step, false);
                    remaining -= step;
                    CreditPassiveIncome(train, stats, step);

                    if (train.dockRemaining > 1e-9 || train.restRemaining > 0d) break;
                    if (!TryDepart(train)) break;
                }
                else
                {
                    RailLeg leg = GetCurrentLeg(train);
                    if (!leg.Exists)
                    {
                        train.docked = true;
                        BeginStop(train, stats, false, false);
                        train.segmentTime = 0d;
                        break;
                    }

                    if (train.breakdownRemaining > 0d)
                    {
                        double stand = Math.Min(remaining, train.breakdownRemaining);
                        train.breakdownRemaining -= stand;
                        remaining -= stand;
                        CreditPassiveIncome(train, stats, stand);
                        if (train.breakdownRemaining > 1e-9) break;
                        train.breakdownRemaining = 0d;
                        // Pulls away slowly again.
                        double position = CaptureCurrentSegmentPosition(train);
                        train.drive = 0.05f;
                        ResyncSegmentForNewSpeed(train, position);
                        FollowLevers(train, remaining);
                        continue;
                    }

                    float speedFactor = train.legSpeedFactor > 0f ? train.legSpeedFactor : EvaluateSpeedFactor(train);

                    TravelProfile profile = MakeProfile(leg.Length, stats.MaxSpeed * speedFactor, stats.Acceleration);
                    if (profile.TotalTime <= 1e-9)
                    {
                        Arrive(train, leg, stats);
                        if (train.dockRemaining <= 1e-9) break;
                        continue;
                    }

                    double posBefore = profile.PositionAt(train.segmentTime);
                    double distToStation = Math.Max(0d, profile.Distance - posBefore);
                    double timeLeft = Math.Max(0d, profile.TotalTime - train.segmentTime);
                    double toBreakdown = SecondsToBreakdown(Drive(train), train.engineHeat);
                    bool breaks = toBreakdown < Math.Min(remaining, timeLeft);
                    if (breaks || remaining < timeLeft)
                    {
                        double step = breaks ? toBreakdown : remaining;
                        train.segmentTime += step;
                        double dist = Math.Max(0d, profile.PositionAt(train.segmentTime) - posBefore);
                        train.odometer += dist;
                        ConsumeWearForDistance(train, dist, wearBase, floor);
                        if (stats.HasConverters) AdvanceWagonWork(train, dist);
                        CreditPassiveIncome(train, stats, step);
                        AdvanceDriving(train, step, true);
                        remaining -= step;
                        if (breaks) BreakDown(train);
                    }
                    else
                    {
                        train.odometer += distToStation;
                        ConsumeWearForDistance(train, distToStation, wearBase, floor);
                        if (stats.HasConverters) AdvanceWagonWork(train, distToStation);
                        CreditPassiveIncome(train, stats, timeLeft);
                        AdvanceDriving(train, timeLeft, true);
                        remaining -= timeLeft;
                        Arrive(train, leg, stats);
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
            if (train.route == null || train.route.stops.Count < 2) return false;
            if (train.stopIndex < 0 || train.stopIndex >= train.route.stops.Count) train.stopIndex = 0;

            int dir = train.direction;
            int nextIndex = RailNetwork.NextStopIndex(train.route, train.stopIndex, ref dir);
            string fromId = train.route.stops[train.stopIndex];
            string toId = train.route.stops[nextIndex];

            if (!network.GetLeg(train.route, train.stopIndex, nextIndex).Exists) return false;

            if (!train.toStart) RestockTrainDeliveriesAtStation(train, network.GetStation(fromId));

            train.direction = dir;
            train.nextStopIndex = nextIndex;
            train.docked = false;
            EndStop(train);
            train.segmentTime = 0d;
            train.drive = WantedDrive(train);
            train.legSpeedFactor = EvaluateSpeedFactor(train);

            EventBus.Publish(new TrainDeparted(train.id, fromId, toId));
            return true;
        }

        /// <summary>How much of a full trip this leg counts for XP and Welfare.</summary>
        private float TripShare(float length) =>
            balance != null && balance.fullTripLength > 0f ? Mathf.Clamp01(length / balance.fullTripLength) : 1f;

        private void Arrive(TrainState train, RailLeg leg, TrainStats stats)
        {
            string originId = train.route.stops[Mathf.Clamp(train.stopIndex, 0, train.route.stops.Count - 1)];
            train.stopIndex = train.nextStopIndex;
            train.docked = true;
            train.segmentTime = 0d;
            bool unloads = !train.toStart || train.toStartLoaded;

            string stationId = train.route.stops[train.stopIndex];
            StationDef destStation = network.GetStation(stationId);

            // On its way to a new line only the trip it was already on has passengers and freight aboard.
            BigNumber payout = BigNumber.Zero;
            if (!train.toStart || train.toStartLoaded)
            {
                train.tripsCompleted++;
                payout = UnloadAndScoreArrival(train, stats, leg.Length, originId, stationId, destStation, leg.Scenic,
                    out double deliveredCargoWeight);
                if (!payout.IsZero)
                {
                    wallet.Add(payout);
                    train.lastTripIncome = payout;
                    train.lifetimeEarnings += payout;
                }

                if (development != null && destStation != null && deliveredCargoWeight > 0d)
                    development.RecordCargoDelivery(destStation, TripShare(leg.Length) * deliveredCargoWeight * stats.WelfareRateMultiplier * (1d + stats.DevelopmentBonus));
                train.toStartLoaded = false;
            }
            train.freightSlowSeconds = 0d;

            if (inventory != null && (train.autoStoreMaterialsAtStop || train.storeMaterialsNextStop))
            {
                train.storeMaterialsNextStop = false;
                inventory.StoreAllMaterialsFromTrain(train, out _);
            }

            if (!train.toStart) RestockTrainDeliveriesAtStation(train, destStation);
            else if (train.stopIndex == train.route.stops.Count - 1) StartLine(train, train.nextRoute);

            BeginStop(train, stats, unloads, !train.toStart);
            if (!train.toStart && IsEndOfLine(train.route, train.stopIndex)) StartRest(train, stats);

            EventBus.Publish(new TrainArrived(train.id, stationId, payout, TripShare(leg.Length)));
        }

        // ---- Wear ----

        public double GetBaseWearPerUnit(TrainStats stats)
        {
            double rate = balance != null ? Math.Max(0f, balance.wearPerDistanceUnit) : 0d;
            return rate * Math.Max(0f, stats.MaintenanceRate);
        }

        private void ConsumeWearForDistance(TrainState train, double dist, double wearBase, double floor)
        {
            if (dist <= 0d) return;

            double ovPart = Math.Min(dist, Math.Max(0d, train.overhaulDistanceRemaining));
            double normalPart = dist - ovPart;
            train.overhaulDistanceRemaining = Math.Max(0d, train.overhaulDistanceRemaining - ovPart);

            if (wearBase <= 1e-12) return;

            double ovMul = balance != null ? Math.Max(0.05d, balance.overhaulWearMultiplier) : 0.5d;
            double wear = (ovPart * ovMul + normalPart) * wearBase * GetSpeedWear(Drive(train));
            // Wear never takes a train below its locomotive's Condition Floor (it keeps running, just slower).
            double lowest = Math.Min(train.condition, floor);
            train.condition = Math.Clamp(train.condition - wear, lowest, 1d);
        }

        /// <summary>Total money invested in this train's locomotive, wagons, and upgrade levels.</summary>
        public BigNumber GetInvestedValue(TrainState train)
        {
            if (train == null) return BigNumber.Zero;
            BigNumber total = BigNumber.Zero;

            LocomotiveDef loco = GetLocomotive(train);
            if (loco != null)
            {
                total += GetBuildPrice(loco);
                for (int lv = train.inheritedLevels; lv < train.locomotiveLevel; lv++)
                    total += GetLevelPrice(loco, lv);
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

        private double CaptureCurrentSegmentPosition(TrainState train)
        {
            if (train == null || train.docked) return 0d;
            RailLeg leg = GetCurrentLeg(train);
            if (!leg.Exists) return 0d;
            TrainStats stats = GetStats(train);
            float oldFactor = train.legSpeedFactor > 0f ? train.legSpeedFactor : 1f;
            TravelProfile oldProfile = MakeProfile(leg.Length, stats.MaxSpeed * oldFactor, stats.Acceleration);
            return oldProfile.PositionAt(train.segmentTime);
        }

        private void ResyncSegmentForNewSpeed(TrainState train, double preservedPosition)
        {
            train.legSpeedFactor = EvaluateSpeedFactor(train);
            if (train.docked) return;
            RailLeg leg = GetCurrentLeg(train);
            if (!leg.Exists || train.legSpeedFactor <= 0f) return;
            TrainStats stats = GetStats(train);
            TravelProfile newProfile = MakeProfile(leg.Length, stats.MaxSpeed * train.legSpeedFactor, stats.Acceleration);
            train.segmentTime = newProfile.TimeAtPosition(preservedPosition);
        }

        // ---- Cargo Hold, Auto-Restock, Deliveries & Station Transfers ----

        public StationDef GetCurrentStation(TrainState train)
        {
            if (train == null || train.route == null || train.route.stops.Count == 0) return null;
            int idx = Mathf.Clamp(train.stopIndex, 0, train.route.stops.Count - 1);
            return network.GetStation(train.route.stops[idx]);
        }

        public ResourceDef GetResourceDef(string resourceId)
        {
            if (definitions == null || string.IsNullOrEmpty(resourceId)) return null;
            definitions.TryGet(resourceId, out ResourceDef def);
            return def;
        }

        public float GetTrainTotalCargoWeight(TrainState train)
        {
            if (train == null || train.cargo == null) return 0f;
            float total = 0f;
            for (int i = 0; i < train.cargo.Count; i++)
            {
                ResourceStack s = train.cargo[i];
                if (s.amount <= 0L) continue;
                ResourceDef def = GetResourceDef(s.resourceId);
                total += s.amount * (def != null ? def.WeightPerUnit : 1f);
            }
            return total;
        }

        public float GetTrainMaterialsWeight(TrainState train)
        {
            if (train == null || train.cargo == null) return 0f;
            float total = 0f;
            for (int i = 0; i < train.cargo.Count; i++)
            {
                ResourceStack s = train.cargo[i];
                if (s.amount <= 0L) continue;
                ResourceDef def = GetResourceDef(s.resourceId);
                if (def != null && def.Category == ResourceCategory.UpgradeMaterial)
                    total += s.amount * def.WeightPerUnit;
            }
            return total;
        }

        public ResourceDef ResolveStationDeliverySupply(StationDef station)
        {
            if (station != null && station.Supplies != null)
            {
                for (int i = 0; i < station.Supplies.Count; i++)
                {
                    ResourceDef r = station.Supplies[i];
                    if (r != null && r.Category == ResourceCategory.Delivery)
                        return r;
                }
            }
            return balance != null && balance.defaultDelivery != null &&
                   balance.defaultDelivery.Category == ResourceCategory.Delivery
                ? balance.defaultDelivery
                : null;
        }

        private bool UsesDiscreteCargo(TrainState train)
        {
            if (train != null && train.cargo != null && train.cargo.Count > 0) return true;
            if (balance != null && balance.defaultDelivery != null) return true;
            foreach (StationDef st in network.Stations)
            {
                if (st != null && st.Supplies != null)
                {
                    for (int i = 0; i < st.Supplies.Count; i++)
                        if (st.Supplies[i] != null && st.Supplies[i].Category == ResourceCategory.Delivery)
                            return true;
                }
            }
            return false;
        }

        private static bool IsDemandedByStation(StationDef station, ResourceDef resource)
        {
            if (station == null || resource == null || station.Demands == null || station.Demands.Count == 0)
                return false;
            for (int i = 0; i < station.Demands.Count; i++)
                if (station.Demands[i] == resource) return true;
            return false;
        }

        /// <summary>
        /// Auto-restocks free normal cargo capacity with the station's supplied Delivery resource.
        /// Any UpgradeMaterials left in the train's hold reduce how many Deliveries fit.
        /// </summary>
        public void RestockTrainDeliveriesAtStation(TrainState train, StationDef station)
        {
            if (train == null) return;
            if (train.cargo == null) train.cargo = new List<ResourceStack>();

            TrainStats stats = GetStats(train);
            bool otherGoods = false; // anything aboard that this station doesn't load rules out Fullback's extra room
            ResourceDef main = ResolveStationDeliverySupply(station);
            if (main == null) return;
            foreach (ResourceStack s in train.cargo)
                if (s.amount > 0L && s.resourceId != main.Id) otherGoods = true;

            List<LoadPart> plan = PlanLoad(stats, station, GetNextStation(train), otherGoods, GetTrainMaterialsWeight(train), out float room);
            float free = room - GetTrainTotalCargoWeight(train);
            foreach (LoadPart part in plan)
            {
                if (free <= 1e-4f) break;
                float aboard = 0f;
                foreach (ResourceStack s in train.cargo)
                    if (s.resourceId == part.Goods.Id) aboard += s.amount * part.Goods.WeightPerUnit;
                long units = (long)Math.Floor((Math.Min(free, part.Weight - aboard) + 1e-4f) / part.Goods.WeightPerUnit);
                if (units <= 0L) continue;
                InventoryManager.AddToCargoList(train.cargo, part.Goods.Id, units);
                free -= units * part.Goods.WeightPerUnit;
            }
        }

        /// <summary>The station this train goes to next (null without a line).</summary>
        private StationDef GetNextStation(TrainState train)
        {
            if (train.route == null || train.route.stops.Count < 2) return null;
            int dir = train.direction;
            int at = Mathf.Clamp(train.stopIndex, 0, train.route.stops.Count - 1);
            return network.GetStation(train.route.stops[RailNetwork.NextStopIndex(train.route, at, ref dir)]);
        }

        /// <summary>Goods to have aboard when leaving a station.</summary>
        private struct LoadPart
        {
            public ResourceDef Goods;
            public float Weight;
        }

        /// <summary>
        /// What a train loads: the station's first supply. Versatile wagons fill their own room with the goods that pay best
        /// at the next town and their overload with the next best, if the station has several. Fullback's extra room is only
        /// there while all of it is one kind. Live trips and estimates both load by this plan.
        /// </summary>
        private List<LoadPart> PlanLoad(TrainStats stats, StationDef origin, StationDef destination, bool otherGoods, float materials, out float room)
        {
            List<LoadPart> plan = new List<LoadPart>();
            room = Mathf.Max(0f, stats.CargoCapacity);
            ResourceDef main = ResolveStationDeliverySupply(origin);
            if (main == null) return plan;

            ResourceDef best = null, second = null;
            if (stats.OverloadCargo > 0f && origin != null && origin.Supplies != null)
            {
                foreach (ResourceDef r in origin.Supplies)
                {
                    if (r == null || r.Category != ResourceCategory.Delivery || r == best || r == second) continue;
                    if (best == null || GoodsPay(r, destination) > GoodsPay(best, destination)) { second = best; best = r; }
                    else if (second == null || GoodsPay(r, destination) > GoodsPay(second, destination)) second = r;
                }
            }

            bool mixed = second != null;
            if (mixed || otherGoods) room = Mathf.Max(0f, room - stats.SingleGoodsCargo);
            float left = Mathf.Max(0f, room - materials);
            if (mixed)
            {
                left -= AddLoad(plan, best, Mathf.Min(left, stats.VersatileCargo));
                left -= AddLoad(plan, second, Mathf.Min(left, stats.OverloadCargo));
            }
            AddLoad(plan, main, left);
            return plan;
        }

        /// <summary>Adds whole units to the plan and returns their weight.</summary>
        private static float AddLoad(List<LoadPart> plan, ResourceDef goods, float weight)
        {
            float whole = (float)Math.Floor((weight + 1e-4f) / goods.WeightPerUnit) * goods.WeightPerUnit;
            if (whole <= 0f) return 0f;
            for (int i = 0; i < plan.Count; i++)
            {
                if (plan[i].Goods != goods) continue;
                plan[i] = new LoadPart { Goods = goods, Weight = plan[i].Weight + whole };
                return whole;
            }
            plan.Add(new LoadPart { Goods = goods, Weight = whole });
            return whole;
        }

        /// <summary>Pay per tonne of these goods at a town: their value × the bonus if the town asks for them.</summary>
        private double GoodsPay(ResourceDef goods, StationDef town)
        {
            double demandBonus = balance != null ? Math.Max(1d, balance.demandedDeliveryBonus) : 1.25d;
            return Math.Max(0.1d, goods.BaseValue) * (IsDemandedByStation(town, goods) ? demandBonus : 1d);
        }

        private BigNumber UnloadAndScoreArrival(
            TrainState train, TrainStats stats, float trackLength,
            string originId, string stationId, StationDef destination, float scenic,
            out double deliveredCargoWeight)
        {
            double bored = GetBoredom(train);
            double passengerMoney = EvaluatePassengerMoney(stats, trackLength, destination, scenic,
                stats.FullTrainBonus > 0f ? GetFullness(network.GetStation(originId), GetTownTraffic(originId)) : 1f,
                stats.LuxuryLineBonus > 0f ? GetLineLuxury(train.route) : 0f) * FareShare(bored);
            int passengers = Mathf.RoundToInt(stats.PassengerCapacity * (float)PassengerShare(bored));
            if (stats.PassengerCapacity >= 0.5f && passengers > 0)
                EventBus.Publish(new PassengersTransported(train.id, stationId, passengers));

            double cargoRate = balance != null ? balance.cargoRatePerUnit : 0.03d;
            double cargoMoney = 0d;
            deliveredCargoWeight = 0d;

            if (!UsesDiscreteCargo(train))
            {
                deliveredCargoWeight = Math.Max(0d, stats.CargoCapacity);
                cargoMoney = deliveredCargoWeight * trackLength * cargoRate * 1d;
            }
            else if (train.cargo != null)
            {
                double demandBonus = balance != null ? Math.Max(1d, balance.demandedDeliveryBonus) : 1.25d;
                for (int i = train.cargo.Count - 1; i >= 0; i--)
                {
                    ResourceStack s = train.cargo[i];
                    if (s.amount <= 0L)
                    {
                        train.cargo.RemoveAt(i);
                        continue;
                    }

                    ResourceDef def = GetResourceDef(s.resourceId);
                    if (def == null || def.Category != ResourceCategory.Delivery)
                        continue;

                    double stackWeight = s.amount * def.WeightPerUnit;
                    double demandMul = IsDemandedByStation(destination, def) ? demandBonus : 1d;
                    cargoMoney += stackWeight * trackLength * cargoRate * Math.Max(0.1d, def.BaseValue) * demandMul;
                    deliveredCargoWeight += stackWeight;

                    EventBus.Publish(new ResourceDelivered(train.id, stationId, def.Id, s.amount, stackWeight, TripShare(trackLength)));
                    train.cargo.RemoveAt(i);
                }
            }

            cargoMoney *= CargoEffectMultiplier(stats, destination, trackLength, GetTownTraffic(stationId).Freight) * CargoSuitability(stats.CargoCare, destination)
                * FreightShare(train.freightSlowSeconds, destination);
            TownTraffic busy = GetTownTraffic(stationId);
            passengerMoney *= GetBusyPay(busy.Passengers);
            cargoMoney *= GetBusyPay(busy.Freight);
            double townMul = GetDestinationPayoutMultiplier(destination);

            double line = train.toStart ? 1d : 1d + GetStationBonus(CountStations(train.route));
            double total = (passengerMoney + cargoMoney) * townMul * line * Math.Max(0f, stats.MoneyMultiplier);
            return total > 0d ? new BigNumber(total) : BigNumber.Zero;
        }

        public bool TryStoreCargoItem(int trainId, string resourceId, long amount, out string message)
        {
            TrainState train = GetTrain(trainId);
            if (train == null || inventory == null)
            {
                message = "Storage unavailable.";
                return false;
            }

            if (!inventory.TryStoreFromTrainToUniversal(train, resourceId, amount, out _, out message))
                return false;

            if (train.docked)
                RestockTrainDeliveriesAtStation(train, GetCurrentStation(train));

            EventBus.Publish(new FleetChanged(train.id));
            return true;
        }

        public bool TryStoreAllMaterialsOrQueue(int trainId, out string message)
        {
            TrainState train = GetTrain(trainId);
            if (train == null || inventory == null)
            {
                message = "Storage unavailable.";
                return false;
            }

            if (train.docked)
            {
                train.storeMaterialsNextStop = false;
                long moved = inventory.StoreAllMaterialsFromTrain(train, out message);
                if (moved > 0L)
                {
                    RestockTrainDeliveriesAtStation(train, GetCurrentStation(train));
                    EventBus.Publish(new FleetChanged(train.id));
                }
                return moved > 0L;
            }

            train.storeMaterialsNextStop = !train.storeMaterialsNextStop;
            message = train.storeMaterialsNextStop
                ? "Queued: Materials will unload to Universal Storage at the next station stop!"
                : "Cancelled queued station material unload.";
            EventBus.Publish(new FleetChanged(train.id));
            return true;
        }

        public void SetAutoStoreMaterials(int trainId, bool enabled)
        {
            TrainState train = GetTrain(trainId);
            if (train == null) return;
            train.autoStoreMaterialsAtStop = enabled;
            if (enabled) train.storeMaterialsNextStop = false;

            if (enabled && train.docked && inventory != null)
            {
                long moved = inventory.StoreAllMaterialsFromTrain(train, out _);
                if (moved > 0L)
                    RestockTrainDeliveriesAtStation(train, GetCurrentStation(train));
            }
            EventBus.Publish(new FleetChanged(train.id));
        }

        public bool TryWithdrawCargoItem(int trainId, string resourceId, long amount, out string message)
        {
            TrainState train = GetTrain(trainId);
            if (train == null || inventory == null)
            {
                message = "Storage unavailable.";
                return false;
            }

            float cap = Mathf.Max(0f, GetStats(train).CargoCapacity);
            return inventory.TryWithdrawFromUniversalToTrain(train, cap, resourceId, amount, out _, out message);
        }

        // ---- Economy & Estimates ----

        /// <summary>
        /// How full a train leaves a town, 0..1: its passenger demand, more where it leans to crowds, less when many of
        /// your lines share it (docs/BUILDS.md). Only Max Capacity wagons ask.
        /// </summary>
        public float GetFullness(StationDef origin, TownTraffic busy)
        {
            if (origin == null) return 1f;
            float lean = Mathf.Max(0f, origin.PassengerLeanAt(development != null ? development.GetStationLevel(origin) : 0));
            float crowds = balance != null ? balance.crowdsFillTrains : 0.5f;
            return Mathf.Clamp01(origin.PassengerDemand * (1f + crowds * lean) * (float)GetBusyPay(busy.Passengers));
        }

        /// <summary>How luxurious a line is: the average comfort pay of its stations above an ordinary town (0 = ordinary or less).</summary>
        public float GetLineLuxury(RouteData line)
        {
            if (line == null) return 0f;
            float sum = 0f;
            int n = 0;
            foreach (string id in line.StationsServed())
            {
                StationDef town = network.GetStation(id);
                if (town == null) continue;
                town.GetPayProfile(development != null ? development.GetStationLevel(town) : 0, out _, out float comfortPay, out _, out _);
                sum += comfortPay;
                n++;
            }
            return n > 0 ? Mathf.Max(0f, sum / n - 1f) : 0f;
        }

        /// <param name="scenic">Share of the way on scenic tracks, 0..1: that part pays as a scenic trip.</param>
        private double EvaluatePassengerMoney(TrainStats stats, float trackLength, StationDef destination, float scenic,
            float fullness = 1f, float lineLuxury = 0f)
        {
            double plain = scenic < 1f ? PassengerMoneyOn(false, stats, trackLength, destination, fullness, lineLuxury) : 0d;
            double nice = scenic > 0f ? PassengerMoneyOn(true, stats, trackLength, destination, fullness, lineLuxury) : 0d;
            return scenic <= 0f ? plain : scenic >= 1f ? nice : plain + (nice - plain) * scenic;
        }

        private double PassengerMoneyOn(bool scenicTrack, TrainStats stats, float trackLength, StationDef destination, float fullness, float lineLuxury)
        {
            double passengerFare = balance != null ? balance.passengerFarePerUnit : 0.05d;
            double comfortFactor = PassengerSuitability(stats.Comfort, destination);

            if (scenicTrack && stats.Comfort > 1f)
            {
                float scenicBonus = balance != null ? Mathf.Max(0f, balance.scenicComfortBonus) : 0.35f;
                comfortFactor *= 1d + (stats.Comfort - 1d) * scenicBonus;
            }

            return stats.PassengerCapacity * trackLength * passengerFare * comfortFactor * stats.PassengerFareMultiplier(trackLength, scenicTrack, fullness, lineLuxury)
                * PayFactor(stats.PassengerPay) * ServiceFactor(stats, destination, trackLength, passengers: true);
        }

        /// <summary>
        /// How well the train's seats suit a town (town traits + town level): base part (comfort up to 1) × the town's
        /// seat pay, comfort above 1 × its comfort pay, both × the region's weights. Null town = neutral.
        /// </summary>
        public double PassengerSuitability(float comfort, StationDef town)
        {
            if (town == null) return Math.Max(0.25d, comfort);
            town.GetPayProfile(development != null ? development.GetStationLevel(town) : 0, out float pv, out float pc, out _, out _);
            RegionDef region = town.Region;
            if (region != null) return region.EvaluateComfortSuitability(comfort, pv, pc);
            double clamped = Math.Max(0.25d, comfort);
            return Math.Min(1d, clamped) * pv + Math.Max(0d, clamped - 1d) * pc;
        }

        /// <summary>How well the train's cargo wagons suit a town: its pay per tonne × careful handling (cargo Care).</summary>
        public double CargoSuitability(float care, StationDef town)
        {
            if (town == null) return TownTraits.CargoSuitability(care <= 0f ? 1f : care, 1f, TownTraits.DefaultCareNeed);
            town.GetPayProfile(development != null ? development.GetStationLevel(town) : 0, out _, out _, out float cv, out float need);
            return TownTraits.CargoSuitability(care <= 0f ? 1f : care, cv, need);
        }

        /// <summary>
        /// How much this train earns at <paramref name="town"/> compared with an ordinary town (1 = the same, 1.3 = +30%),
        /// from its seats, comfort, cargo tonnes and Care. Shown on the map when planning lines.
        /// </summary>
        public float GetTownFit(TrainState train, StationDef town)
        {
            if (train == null || town == null) return 1f;
            TrainStats stats = GetStats(train);
            double fare = balance != null ? balance.passengerFarePerUnit : 0.05d;
            double rate = balance != null ? balance.cargoRatePerUnit : 0.03d;
            double here = stats.PassengerCapacity * fare * PassengerSuitability(stats.Comfort, town) * ServiceFactor(stats, town, float.MaxValue, passengers: true)
                          + stats.CargoCapacity * rate * CargoSuitability(stats.CargoCare, town) * ServiceFactor(stats, town, 0f, passengers: false);
            double neutral = stats.PassengerCapacity * fare * Math.Max(0.25d, stats.Comfort)
                             + stats.CargoCapacity * rate * CargoSuitability(stats.CargoCare, null);
            return neutral > 1e-9 ? (float)(here / neutral) : 1f;
        }

        /// <summary>Vault wagons: cargo pays more at bigger towns.</summary>
        private double CargoEffectMultiplier(TrainStats stats, StationDef destination, float tripLength, double townFreight)
        {
            double pay = PayFactor(stats.CargoPay) * ServiceFactor(stats, destination, tripLength, passengers: false, townFreight);
            if (stats.TownValueBonus <= 0f || destination == null || development == null) return pay;
            return pay * stats.CargoValueMultiplier(development.GetStationLevel(destination));
        }

        // ---- Phase 7: wagons that work while travelling (Crafting wagons) ----

        /// <summary>
        /// Crafting wagons: each wagon's first Convert Material effect turns input from Universal Storage into
        /// output every N distance travelled (offline too, since it runs in the simulation). It only takes what is spare:
        /// it works while storage holds more input than output, so it never eats the steel the next tier needs.
        /// Without spare input the wagon waits with a full progress bar.
        /// </summary>
        private void AdvanceWagonWork(TrainState train, double dist)
        {
            if (dist <= 0d || inventory == null || definitions == null) return;
            for (int i = 0; i < train.wagons.Count; i++)
            {
                WagonState ws = train.wagons[i];
                if (ws == null || string.IsNullOrEmpty(ws.defId) || !definitions.TryGet(ws.defId, out WagonDef def) || def == null) continue;
                WagonEffect work = GetConversion(def);
                if (work == null) continue;

                double cycle = work.DistanceAt(ws.level);
                ws.workProgress += dist;
                long cycles = (long)Math.Floor(ws.workProgress / cycle);
                if (cycles <= 0L) continue;

                if (work.input != null && work.inputAmount > 0L)
                {
                    long spare = inventory.GetAmount(work.input) - (work.output != null ? inventory.GetAmount(work.output) : 0L);
                    long affordable = Math.Max(0L, spare) / (work.inputAmount + work.outputAmount);
                    if (affordable < cycles) cycles = affordable;
                    if (cycles <= 0L)
                    {
                        ws.workProgress = cycle; // stalled: ready as soon as input arrives
                        continue;
                    }
                    inventory.TryConsume(work.input, work.inputAmount * cycles);
                }
                ws.workProgress = Math.Min(cycle, Math.Max(0d, ws.workProgress - cycles * cycle));
                long made = work.outputAmount * cycles;
                inventory.Add(work.output, made);
                EventBus.Publish(new WagonWorkDone(train.id, work.output.Id, made));
            }
        }

        public static WagonEffect GetConversion(WagonDef def)
        {
            if (def == null || !def.HasEffects) return null;
            foreach (WagonEffect e in def.Effects)
                if (e != null && e.IsValidConversion) return e;
            return null;
        }

        /// <summary>0..1 progress of a crafting wagon's current conversion (-1 if it doesn't craft).</summary>
        public float GetWagonWorkProgress(TrainState train, int wagonIndex)
        {
            if (train == null || wagonIndex < 0 || wagonIndex >= train.wagons.Count || definitions == null) return -1f;
            WagonState ws = train.wagons[wagonIndex];
            if (!definitions.TryGet(ws.defId, out WagonDef def)) return -1f;
            WagonEffect work = GetConversion(def);
            if (work == null) return -1f;
            return Mathf.Clamp01((float)(ws.workProgress / work.DistanceAt(ws.level)));
        }

        /// <summary>Pay for one trip to a town that isn't busy.</summary>
        public BigNumber CalculateTripIncome(TrainStats stats, float trackLength, StationDef destination = null, bool scenicTrack = false) =>
            CalculateTripIncome(stats, trackLength, destination, scenicTrack ? 1f : 0f, default, 1d, 1d, 1f, 0f, out _);

        private BigNumber CalculateTripIncome(TrainStats stats, float trackLength, StationDef destination, float scenic,
            TownTraffic busy, double fareShare, double freightShare, float fullness, float lineLuxury, out BigNumber fullPay)
        {
            double cargoRate = balance != null ? balance.cargoRatePerUnit : 0.03d;
            double deliveryValue = balance != null && balance.defaultDelivery != null
                ? Math.Max(0.1d, balance.defaultDelivery.BaseValue)
                : 1d;

            double passengerMoney = EvaluatePassengerMoney(stats, trackLength, destination, scenic, fullness, lineLuxury) * fareShare;
            double cargoMoney = stats.CargoCapacity * trackLength * cargoRate * deliveryValue * CargoEffectMultiplier(stats, destination, trackLength, busy.Freight)
                * CargoSuitability(stats.CargoCare, destination) * freightShare;
            return PayForLeg(stats, destination, passengerMoney, cargoMoney, busy, out fullPay);
        }

        /// <param name="fullPay">The same trip to a town that isn't busy.</param>
        private BigNumber PayForLeg(TrainStats stats, StationDef destination, double passengerMoney, double cargoMoney,
            TownTraffic busy, out BigNumber fullPay)
        {
            double mul = GetDestinationPayoutMultiplier(destination) * Math.Max(0f, stats.MoneyMultiplier);
            double full = (passengerMoney + cargoMoney) * mul;
            double paid = (passengerMoney * GetBusyPay(busy.Passengers) + cargoMoney * GetBusyPay(busy.Freight)) * mul;
            fullPay = full > 0d ? new BigNumber(full) : BigNumber.Zero;
            return paid > 0d ? new BigNumber(paid) : BigNumber.Zero;
        }

        private BigNumber EstimateLegIncomeForTrain(
            TrainState train, TrainStats stats, float trackLength,
            StationDef origin, StationDef destination, float scenic, TownTraffic busy, double fareShare, double freightShare,
            float fullness, float lineLuxury, out BigNumber fullPay)
        {
            if (!UsesDiscreteCargo(train))
                return CalculateTripIncome(stats, trackLength, destination, scenic, busy, fareShare, freightShare, fullness, lineLuxury, out fullPay);

            ResourceDef supply = ResolveStationDeliverySupply(origin);
            if (supply == null)
                return CalculateTripIncome(stats, trackLength, destination, scenic, busy, fareShare, freightShare, fullness, lineLuxury, out fullPay);

            float matWeight = (train.autoStoreMaterialsAtStop || train.storeMaterialsNextStop)
                ? 0f
                : GetTrainMaterialsWeight(train);
            List<LoadPart> plan = PlanLoad(stats, origin, destination, matWeight > 0f, matWeight, out _);

            double cargoRate = balance != null ? balance.cargoRatePerUnit : 0.03d;
            double value = 0d;
            foreach (LoadPart part in plan) value += part.Weight * GoodsPay(part.Goods, destination);

            double passengerMoney = EvaluatePassengerMoney(stats, trackLength, destination, scenic, fullness, lineLuxury) * fareShare;
            double cargoMoney = value * trackLength * cargoRate
                * CargoEffectMultiplier(stats, destination, trackLength, busy.Freight) * CargoSuitability(stats.CargoCare, destination) * freightShare;
            return PayForLeg(stats, destination, passengerMoney, cargoMoney, busy, out fullPay);
        }

        // ---- Upgrades, Set Wall, Wagons ----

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
            int limit = GetUpgradeLimit(loco);
            bool locoAtCap = train.locomotiveLevel >= limit;

            List<WagonDef> wagonDefs = GetWagonDefs(train);
            int wagonsAtCap = 0;
            for (int i = 0; i < train.wagons.Count; i++)
            {
                int wLim = wagonDefs[i] != null ? GetUpgradeLimit(wagonDefs[i]) : limit;
                if (train.wagons[i].level >= wLim) wagonsAtCap++;
            }

            string setName = set != null ? set.DisplayName : "Starter Set";
            string msg;
            if (locoAtCap && wagonsAtCap >= train.wagons.Count)
                msg = $"★ {setName} MAXED (Lv.{limit}/{limit})! Research the next locomotive in the Tech Tree.";
            else if (locoAtCap)
                msg = $"Locomotive at its cap (Lv.{limit}). Finish the wagons ({wagonsAtCap}/{train.wagons.Count} maxed) or research the next model.";
            else
                msg = $"{setName} Tier {(set != null ? set.Tier : 1)} • Upgrade cap Lv.{limit}";

            return new SetWallStatus(set, limit, locoAtCap, wagonsAtCap, train.wagons.Count, msg);
        }

        public int GetLocomotiveMaxLevel(TrainState train)
        {
            LocomotiveDef loco = GetLocomotive(train);
            return loco != null ? GetUpgradeLimit(loco) : 0;
        }

        /// <summary>The model's own level cap if set, else its Train Set's cap.</summary>
        public int GetUpgradeLimit(LocomotiveDef loco) =>
            loco != null && loco.LevelCapOverride > 0 ? loco.LevelCapOverride : GetUpgradeLimit(loco != null ? loco.Set : null);

        public int GetUpgradeLimit(WagonDef wagon) =>
            wagon != null && wagon.LevelCapOverride > 0 ? wagon.LevelCapOverride : GetUpgradeLimit(wagon != null ? wagon.Set : null);

        /// <summary>Eco Loco: share of the usual price that this model costs to build and to upgrade (1 = all of it).</summary>
        public double GetPriceShare(LocomotiveDef loco)
        {
            double add = 0d, mul = 1d;
            IReadOnlyList<StatModifier> researched = loco != null && techTree != null ? techTree.GetModifiers(loco) : null;
            if (researched != null)
                foreach (StatModifier m in researched)
                {
                    if (m.stat != StatType.BuildPrice) continue;
                    if (m.op == ModifierOp.Add) add += m.value;
                    else mul *= m.value;
                }
            return Math.Clamp((1d + add) * mul, 0.1d, 10d);
        }

        public BigNumber GetBuildPrice(LocomotiveDef loco) =>
            loco == null ? BigNumber.Zero : new BigNumber(Math.Max(0d, loco.CraftMoney) * GetPriceShare(loco));

        /// <summary>Money for the step from this level to the next.</summary>
        public BigNumber GetLevelPrice(LocomotiveDef loco, int level) =>
            loco == null ? BigNumber.Zero : loco.UpgradeCost.MoneyCostAt(level) * new BigNumber(GetPriceShare(loco));

        public BigNumber GetLocomotiveUpgradeCost(TrainState train)
        {
            LocomotiveDef loco = GetLocomotive(train);
            return loco != null ? GetLevelPrice(loco, train.locomotiveLevel) : BigNumber.Zero;
        }

        public bool TryUpgradeLocomotive(int trainId, out string reason)
        {
            TrainState train = GetTrain(trainId);
            LocomotiveDef loco = GetLocomotive(train);
            if (train == null || loco == null) { reason = "Train not found."; return false; }

            int maxLevel = GetUpgradeLimit(loco);
            if (train.locomotiveLevel >= maxLevel)
            {
                reason = $"{loco.DisplayName} is at its highest level. Research a newer one.";
                return false;
            }

            BigNumber cost = GetLevelPrice(loco, train.locomotiveLevel);
            if (!wallet.CanAfford(cost))
            {
                reason = $"Need ${cost}.";
                return false;
            }

            if (inventory != null && !inventory.CanAffordUpgradeCurveMaterials(loco.UpgradeCost, train.locomotiveLevel, out reason))
                return false;

            wallet.TrySpend(cost);
            inventory?.TrySpendUpgradeCurveMaterials(loco.UpgradeCost, train.locomotiveLevel, out _);

            double preservedPos = CaptureCurrentSegmentPosition(train);
            train.locomotiveLevel++;
            ResyncSegmentForNewSpeed(train, preservedPos);

            reason = null;
            EventBus.Publish(new TrainPartUpgraded(train.id, isLocomotive: true, train.locomotiveLevel));
            EventBus.Publish(new FleetChanged(train.id));
            return true;
        }

        public int GetWagonMaxLevel(WagonDef wagon) => wagon != null ? GetUpgradeLimit(wagon) : 0;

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

            int maxLevel = GetUpgradeLimit(def);
            if (ws.level >= maxLevel)
            {
                reason = $"{def.DisplayName} is at its highest level. Research a newer one.";
                return false;
            }

            BigNumber cost = def.UpgradeCost.MoneyCostAt(ws.level);
            if (!wallet.CanAfford(cost))
            {
                reason = $"Need ${cost}.";
                return false;
            }

            if (inventory != null && !inventory.CanAffordUpgradeCurveMaterials(def.UpgradeCost, ws.level, out reason))
                return false;

            wallet.TrySpend(cost);
            inventory?.TrySpendUpgradeCurveMaterials(def.UpgradeCost, ws.level, out _);

            ws.level++;
            if (train.docked && def.Category == WagonCategory.Cargo)
                RestockTrainDeliveriesAtStation(train, GetCurrentStation(train));

            reason = null;
            EventBus.Publish(new TrainPartUpgraded(train.id, isLocomotive: false, ws.level));
            EventBus.Publish(new FleetChanged(train.id));
            return true;
        }

        /// <summary>
        /// Phase 5 set rules: the wagon's set must be unlocked, a locomotive can't pull wagons from a newer tier
        /// than its own, and passenger / cargo wagons need a free slot of their category. Null = can attach.
        /// </summary>
        public string GetWagonAttachBlockReason(TrainState train, WagonDef wagonDef)
        {
            if (train == null || wagonDef == null) return "Invalid train or wagon.";
            if (techTree != null && !techTree.IsItemUnlocked(wagonDef))
                return $"Research {wagonDef.DisplayName} in the Tech Tree first.";
            if (techTree != null && techTree.IsItemObsolete(wagonDef, out string newer))
                return $"Replaced by {newer} — no longer built.";
            return GetWagonFitBlockReason(train, wagonDef);
        }

        /// <summary>The part of it that also counts for a wagon the player already owns: can this locomotive pull it, and is there a slot?</summary>
        public string GetWagonFitBlockReason(TrainState train, WagonDef wagonDef)
        {
            if (train == null || wagonDef == null) return "Invalid train or wagon.";
            LocomotiveDef loco = GetLocomotive(train);
            if (loco != null && !loco.CanPullKind(wagonDef.Kind))
                return $"{loco.DisplayName} can't pull {wagonDef.Kind} wagons.";
            if (loco != null && !loco.CanPullLength(wagonDef.Length))
                return $"{wagonDef.DisplayName} is a long wagon: only a Fullride locomotive can pull it.";
            if (loco != null && loco.Set != null && wagonDef.Set != null && wagonDef.Set.Tier > loco.Set.Tier)
                return $"Needs a Tier {wagonDef.Set.Tier} locomotive ({loco.DisplayName} is Tier {loco.Set.Tier}).";

            TrainStats stats = GetStats(train);
            if (train.wagons.Count >= stats.WagonSlots)
                return $"No free wagon slots ({train.wagons.Count}/{stats.WagonSlots}).";
            if (stats.UsesCategorySlots && wagonDef.Category != WagonCategory.Special)
            {
                int used = CountWagons(train, wagonDef.Category);
                int slots = wagonDef.Category == WagonCategory.Cargo ? stats.CargoSlots : stats.PassengerSlots;
                if (used >= slots)
                    return $"No free {(wagonDef.Category == WagonCategory.Cargo ? "cargo" : "passenger")} slots ({used}/{slots}).";
            }
            return null;
        }

        public int CountWagons(TrainState train, WagonCategory category)
        {
            if (train == null) return 0;
            int n = 0;
            foreach (WagonDef d in GetWagonDefs(train))
                if (d != null && d.Category == category) n++;
            return n;
        }

        public bool TryBuyWagon(int trainId, WagonDef wagonDef, out string reason)
        {
            TrainState train = GetTrain(trainId);
            reason = GetWagonAttachBlockReason(train, wagonDef);
            if (reason != null) return false;

            BigNumber cost = new BigNumber(Math.Max(0d, wagonDef.CraftMoney));
            if (!wallet.CanAfford(cost))
            {
                reason = $"Need ${cost}.";
                return false;
            }

            if (inventory != null && !inventory.CanAffordMaterials(wagonDef.CraftMaterials, out reason))
                return false;

            wallet.TrySpend(cost);
            inventory?.TrySpendMaterials(wagonDef.CraftMaterials, out _);

            AttachWagon(train, wagonDef, new WagonState { defId = wagonDef.Id, level = 0 });
            reason = null;
            return true;
        }

        private void AttachWagon(TrainState train, WagonDef def, WagonState wagon)
        {
            double preservedPos = CaptureCurrentSegmentPosition(train);
            train.wagons.Add(wagon);
            ResyncSegmentForNewSpeed(train, preservedPos);

            if (train.docked && def.Category == WagonCategory.Cargo)
                RestockTrainDeliveriesAtStation(train, GetCurrentStation(train));
            EventBus.Publish(new FleetChanged(train.id));
        }

        public BigNumber GetWagonSellRefund(WagonDef wagonDef)
        {
            if (wagonDef == null) return BigNumber.Zero;
            float rate = balance != null ? Mathf.Clamp01(balance.sellRefund) : 0.5f;
            return new BigNumber(Math.Max(0d, wagonDef.CraftMoney * rate));
        }

        public bool TrySellWagon(int trainId, int wagonIndex, out string reason)
        {
            if (!TryDetachWagon(trainId, wagonIndex, out WagonState sold, out reason)) return false;
            BigNumber refund = GetWagonSellRefund(GetWagon(sold));
            if (!refund.IsZero) wallet.Add(refund);
            EventBus.Publish(new FleetChanged(trainId));
            return true;
        }

        private bool TryDetachWagon(int trainId, int wagonIndex, out WagonState wagon, out string reason)
        {
            wagon = null;
            TrainState train = GetTrain(trainId);
            if (train == null || wagonIndex < 0 || wagonIndex >= train.wagons.Count)
            {
                reason = "Wagon not found.";
                return false;
            }

            WagonDef def = null;
            if (definitions != null) definitions.TryGet(train.wagons[wagonIndex].defId, out def);

            if (def != null && def.Category == WagonCategory.Cargo && !train.docked && GetTrainMaterialsWeight(train) > 0.01f)
            {
                reason = "Unload carried materials at a station before taking off a Cargo Wagon.";
                return false;
            }

            double preservedPos = CaptureCurrentSegmentPosition(train);
            wagon = train.wagons[wagonIndex];
            train.wagons.RemoveAt(wagonIndex);
            ResyncSegmentForNewSpeed(train, preservedPos);

            TrimCargoAfterCapacityDrop(train);
            reason = null;
            return true;
        }

        private void TrimCargoAfterCapacityDrop(TrainState train)
        {
            if (train == null || train.cargo == null || train.cargo.Count == 0) return;

            float newCap = Mathf.Max(0f, GetStats(train).CargoCapacity);
            if (train.docked && inventory != null && GetTrainMaterialsWeight(train) > newCap + 1e-4f)
                inventory.StoreAllMaterialsFromTrain(train, out _);

            float excess = GetTrainTotalCargoWeight(train) - newCap;
            for (int i = train.cargo.Count - 1; i >= 0 && excess > 1e-4f; i--)
            {
                ResourceStack s = train.cargo[i];
                ResourceDef r = GetResourceDef(s.resourceId);
                if (r == null || r.Category != ResourceCategory.Delivery) continue;

                long drop = Math.Min(s.amount, Math.Max(1L, (long)Math.Ceiling((excess - 1e-4f) / r.WeightPerUnit)));
                s.amount -= drop;
                excess -= drop * r.WeightPerUnit;
                if (s.amount <= 0L) train.cargo.RemoveAt(i);
            }
        }

        // ---- Locomotive crafting: every new locomotive starts its own train line ----

        /// <summary>
        /// Train-line limit: Manager level lines (or GameBalance.maxTrains without a level table) plus research milestones.
        /// </summary>
        public int MaxTrains =>
            (manager != null && manager.HasLevelTable ? manager.TrainLines : (balance != null ? Math.Max(1, balance.maxTrains) : 4))
            + (techTree != null ? techTree.BonusTrainLines : 0);

        /// <summary>Why this locomotive can't be crafted now (ignoring cost), or null.</summary>
        public string GetLocomotiveCraftBlockReason(LocomotiveDef loco) =>
            GetBuildBlockReason(loco) ?? (trains.Count >= MaxTrains ? $"No free train line ({trains.Count}/{MaxTrains})." : null);

        /// <summary>Why this model can't be built at all (ignoring cost), or null.</summary>
        public string GetBuildBlockReason(LocomotiveDef loco)
        {
            if (loco == null) return "Unknown locomotive.";
            if (techTree != null && !techTree.IsItemUnlocked(loco))
                return $"Research {loco.DisplayName} in the Tech Tree first.";
            if (techTree != null && techTree.IsItemObsolete(loco, out string newer))
                return $"Replaced by {newer} — no longer built.";
            if (loco.CraftMinWelfare > 0 && GetHighestWelfare() < loco.CraftMinWelfare)
                return $"Needs Welfare {loco.CraftMinWelfare} to build.";
            return null;
        }

        public bool CanAffordLocomotive(LocomotiveDef loco, out string missing)
        {
            missing = null;
            if (loco == null) return false;
            BigNumber cost = GetBuildPrice(loco);
            if (!wallet.CanAfford(cost)) { missing = $"Need ${cost}."; return false; }
            if (inventory != null && !inventory.CanAffordMaterials(loco.CraftMaterials, out missing)) return false;
            return true;
        }

        /// <summary>
        /// Crafts a locomotive as a NEW train line, docked at <paramref name="stationId"/> with no wagons and no route yet.
        /// The new train becomes the selected one.
        /// </summary>
        public bool TryCraftLocomotive(LocomotiveDef loco, string stationId, out string reason, out TrainState created)
        {
            created = null;
            reason = GetLocomotiveCraftBlockReason(loco);
            if (reason != null) return false;
            if (!CanAffordLocomotive(loco, out reason)) return false;

            StationDef station = StartStation(stationId);
            if (station == null) { reason = "No station to build at."; return false; }

            wallet.TrySpend(GetBuildPrice(loco));
            inventory?.TrySpendMaterials(loco.CraftMaterials, out _);

            created = AddLine(NewLocomotive(loco), station);
            reason = $"{loco.DisplayName} built at {station.DisplayName}! {created.name} needs wagons and a route.";
            return true;
        }

        private StationDef StartStation(string stationId)
        {
            StationDef station = network.GetStation(stationId);
            return station == null && balance != null ? balance.starterRouteFrom : station;
        }

        /// <summary>A new line with this locomotive, docked at the station. It becomes the selected one.</summary>
        private TrainState AddLine(SpareLocomotive loco, StationDef station)
        {
            TrainState created = new TrainState
            {
                id = nextTrainId++,
                locomotiveId = loco.defId,
                locomotiveLevel = loco.level,
                inheritedLevels = loco.inheritedLevels,
                locomotiveHandedOn = loco.handedOn,
                condition = loco.condition,
                overhaulDistanceRemaining = loco.overhaulDistance,
                legSpeedFactor = 1f,
                docked = true,
                dockRemaining = 0d,
                autoRepair = autoRepairUnlocked,
                autoStoreMaterialsAtStop = true,
                route = new RouteData { mode = RouteMode.PingPong, stops = new List<string> { station.Id } }
            };
            created.name = DefaultLineName(created);
            trains.Add(created);
            selectedTrainId = created.id;

            EventBus.Publish(new TrainCreated(created.id));
            EventBus.Publish(new SelectedTrainChanged(created.id));
            EventBus.Publish(new FleetChanged(created.id));
            return created;
        }

        // ---- Line management: put a newer locomotive in front of a line, or retire a line ----

        /// <summary>Share of a locomotive's craft + upgrade money paid back when it is traded in or a line is retired.</summary>
        public float TradeInRate => balance != null ? Mathf.Clamp01(balance.sellRefund) : 0.5f;

        /// <summary>The level a locomotive starts at when it takes over this line (GameBalance ▸ Swap Keeps Levels).</summary>
        public int GetLevelAfterSwap(TrainState train, LocomotiveDef loco)
        {
            if (train == null || loco == null || balance == null) return 0;
            return Mathf.Clamp(LevelsToHandOn(train), 0, GetUpgradeLimit(loco));
        }

        /// <summary>Levels a new locomotive gets from this one. Levels that already went to another one don't count again.</summary>
        private int LevelsToHandOn(TrainState train) =>
            Mathf.FloorToInt(Math.Max(0, train.locomotiveLevel - train.locomotiveHandedOn) * (balance != null ? Mathf.Clamp01(balance.swapKeepsLevels) : 0f) + 1e-4f);

        /// <summary>Levels of this locomotive that are not paid back once a new one has taken over its share.</summary>
        private int UnpaidAfterSwap(TrainState train)
        {
            int moved = LevelsToHandOn(train);
            return Math.Min(train.locomotiveLevel, train.locomotiveHandedOn > 0 ? train.inheritedLevels + moved : Math.Max(train.inheritedLevels, moved));
        }

        /// <summary>What the current locomotive sells for after a new one took its place: its build price and the levels that don't move on.</summary>
        public BigNumber GetLocomotiveTradeInValue(TrainState train)
        {
            LocomotiveDef loco = GetLocomotive(train);
            if (loco == null) return BigNumber.Zero;
            BigNumber total = GetBuildPrice(loco);
            for (int lv = UnpaidAfterSwap(train); lv < train.locomotiveLevel; lv++) total += GetLevelPrice(loco, lv);
            return total * new BigNumber(TradeInRate);
        }

        /// <summary>Why this locomotive can't take over this line (ignoring cost), or null.</summary>
        public string GetReplaceLocomotiveBlockReason(TrainState train, LocomotiveDef loco)
        {
            if (train == null || loco == null) return "Unknown train or locomotive.";
            if (train.locomotiveId == loco.Id) return "Already pulls this line.";
            if (techTree != null && !techTree.IsItemUnlocked(loco))
                return $"Research {loco.DisplayName} in the Tech Tree first.";
            if (techTree != null && techTree.IsItemObsolete(loco, out string newer))
                return $"Replaced by {newer} — no longer built.";
            if (loco.CraftMinWelfare > 0 && GetHighestWelfare() < loco.CraftMinWelfare)
                return $"Needs Welfare {loco.CraftMinWelfare} to build.";
            return GetRouteBlockReason(train, loco);
        }

        private string GetRouteBlockReason(TrainState train, LocomotiveDef loco) =>
            access != null && train.route != null && train.route.stops.Count >= 2 &&
            !access.ValidateRouteAccess(train.route, loco, out string routeReason) ? routeReason : null;

        /// <summary>Wagons (indexes) that would go to the Inventory if this locomotive took over the line.</summary>
        public List<int> GetWagonsDroppedByLocomotive(TrainState train, LocomotiveDef loco)
        {
            List<int> drop = new List<int>();
            if (train == null || loco == null) return drop;
            List<WagonDef> defs = GetWagonDefs(train);
            int locoTier = loco.Set != null ? loco.Set.Tier : 0;
            int passenger = 0, cargo = 0, total = 0;
            // Locomotive slot upgrades researched in the tech tree count too.
            ModifierPreview(loco, out int pSlots, out int cSlots, out int wSlots);
            int totalSlots = loco.UsesCategorySlots ? pSlots + cSlots : wSlots;

            for (int i = 0; i < defs.Count; i++)
            {
                WagonDef w = defs[i];
                bool keep = loco.CanPull(w) && (w.Set == null || w.Set.Tier <= locoTier) && total < totalSlots;
                if (keep && loco.UsesCategorySlots)
                {
                    if (w.Category == WagonCategory.Passenger) keep = passenger < pSlots;
                    else if (w.Category == WagonCategory.Cargo) keep = cargo < cSlots;
                }
                if (!keep) { drop.Add(i); continue; }
                total++;
                if (w.Category == WagonCategory.Passenger) passenger++;
                else if (w.Category == WagonCategory.Cargo) cargo++;
            }
            return drop;
        }

        private void ModifierPreview(LocomotiveDef loco, out int passengerSlots, out int cargoSlots, out int wagonSlots)
        {
            TrainStats s = TrainStats.Calculate(loco, 0, new List<WagonDef>(), new List<WagonState>(), balance,
                techTree != null ? techTree.GetModifiers : (Func<GameDefinition, IReadOnlyList<StatModifier>>)null, techTree?.FleetEffects);
            passengerSlots = s.PassengerSlots;
            cargoSlots = s.CargoSlots;
            wagonSlots = s.WagonSlots;
        }

        /// <summary>
        /// Puts a newly built <paramref name="loco"/> in front of an existing line: pays its build cost, keeps the
        /// route and every wagon that still fits. The old locomotive and the other wagons become spares. The new locomotive takes over part of the levels and starts in perfect condition.
        /// </summary>
        public bool TryReplaceLocomotive(int trainId, LocomotiveDef loco, out string reason)
        {
            TrainState train = GetTrain(trainId);
            reason = GetReplaceLocomotiveBlockReason(train, loco);
            if (reason != null) return false;
            if (!CanAffordLocomotive(loco, out reason)) return false;

            wallet.TrySpend(GetBuildPrice(loco));
            inventory?.TrySpendMaterials(loco.CraftMaterials, out _);
            reason = PutInFront(train, NewLocomotive(loco));
            return true;
        }

        /// <summary>Money back when retiring a whole line (<see cref="TradeInRate"/> of everything invested).</summary>
        public BigNumber GetRetireValue(TrainState train) => GetInvestedValue(train) * new BigNumber(TradeInRate);

        public string GetRetireBlockReason(TrainState train)
        {
            if (train == null) return "Train not found.";
            if (trains.Count <= 1) return "You need at least one line.";
            return null;
        }

        /// <summary>Sells a whole line (locomotive, wagons and upgrades) to free a line slot. Materials in its hold are stored.</summary>
        public bool TryRetireTrain(int trainId, out string reason)
        {
            TrainState train = GetTrain(trainId);
            reason = GetRetireBlockReason(train);
            if (reason != null) return false;

            BigNumber refund = GetRetireValue(train);
            if (inventory != null && train.cargo != null && train.cargo.Count > 0) inventory.StoreAllMaterialsFromTrain(train, out _, anywhere: true);
            trains.Remove(train);
            if (!refund.IsZero) wallet.Add(refund);
            if (selectedTrainId == train.id && trains.Count > 0) selectedTrainId = trains[0].id;

            reason = $"{train.name} retired: +${refund}";
            EventBus.Publish(new TrainRetired(train.id));
            EventBus.Publish(new SelectedTrainChanged(selectedTrainId));
            EventBus.Publish(new FleetChanged(0));
            return true;
        }

        private int GetHighestWelfare()
        {
            if (development == null || definitions == null) return 0;
            int best = 0;
            foreach (RegionDef r in definitions.All<RegionDef>())
                best = Math.Max(best, development.GetRegionWelfareLevel(r));
            return best;
        }

        // ---- Persistence ----

        public string Capture()
        {
            return JsonUtility.ToJson(new Snapshot
            {
                nextTrainId = nextTrainId,
                autoRepairUnlocked = autoRepairUnlocked,
                selectedTrainId = selectedTrainId,
                trains = new List<TrainState>(trains),
                spareLocomotives = new List<SpareLocomotive>(spareLocomotives),
                spareWagons = new List<WagonState>(spareWagons)
            });
        }

        public void Restore(string json)
        {
            Snapshot snap = JsonUtility.FromJson<Snapshot>(json);
            trains.Clear();
            RestoreSpares(snap);
            if (snap != null)
            {
                nextTrainId = Math.Max(1, snap.nextTrainId);
                autoRepairUnlocked = snap.autoRepairUnlocked || (balance != null && balance.autoRepairUnlockedAtStart);
                selectedTrainId = snap.selectedTrainId;
                if (snap.trains != null)
                {
                    foreach (TrainState t in snap.trains)
                    {
                        if (string.IsNullOrWhiteSpace(t.name)) t.name = DefaultLineName(t);
                        if (t.cargo == null) t.cargo = new List<ResourceStack>();
                        // Old saves could hold broken-down trains at 0%: lift them to their Condition Floor.
                        t.condition = Math.Clamp(t.condition, GetConditionFloor(t), 1d);
                        if (!autoRepairUnlocked) t.autoRepair = false;
                        if (t.nextRoute == null) t.nextRoute = new RouteData();
                        if (t.route == null) t.route = new RouteData();
                        if (t.route.pass == null) t.route.pass = new List<bool>();
                        if (t.nextRoute.pass == null) t.nextRoute.pass = new List<bool>();
                        SanitizeDriving(t);
                        if (t.legSpeedFactor <= 0f) t.legSpeedFactor = EvaluateSpeedFactor(t);
                        trains.Add(t);
                    }
                }
            }
            EventBus.Publish(new FleetChanged(0));
        }
    }
}
