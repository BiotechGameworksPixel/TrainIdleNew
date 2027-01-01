using System;
using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>What a line brings in over a full round, resting included. See <see cref="FleetManager.EstimateLine"/>.</summary>
    public readonly struct LineEstimate
    {
        /// <summary>Money per minute over the whole round (driving, stops and rests).</summary>
        public readonly BigNumber IncomePerMinute;
        /// <summary>What Auto-Repair charges per minute for the shorter rests.</summary>
        public readonly BigNumber RepairPerMinute;
        /// <summary>One round: there and back, or once around the loop.</summary>
        public readonly double RoundSeconds;
        public readonly double RestSeconds;
        public readonly int Legs;
        /// <summary>Condition just before the train gets to rest, 0..1.</summary>
        public readonly double LowestCondition;
        /// <summary>The line is so long that the locomotive is worn out before it can rest.</summary>
        public readonly bool WornOut;
        /// <summary>Different stations the line stops at.</summary>
        public readonly int Stations;
        /// <summary>Extra pay for visiting that many stations (0.35 = +35%).</summary>
        public readonly double StationBonus;
        /// <summary>How much of its pay the line loses because its towns are busy (0.2 = 20% less).</summary>
        public readonly double BusyLoss;

        public LineEstimate(BigNumber incomePerMinute, BigNumber repairPerMinute, double roundSeconds, double restSeconds,
            int legs, double lowestCondition, bool wornOut, int stations, double stationBonus, double busyLoss)
        {
            IncomePerMinute = incomePerMinute;
            RepairPerMinute = repairPerMinute;
            RoundSeconds = roundSeconds;
            RestSeconds = restSeconds;
            Legs = legs;
            LowestCondition = lowestCondition;
            WornOut = wornOut;
            Stations = stations;
            StationBonus = stationBonus;
            BusyLoss = busyLoss;
        }

        public bool IsValid => RoundSeconds > 0d;
        /// <summary>Share of the round spent resting, 0..1.</summary>
        public double RestShare => RoundSeconds > 0d ? RestSeconds / RoundSeconds : 0d;
        public BigNumber NetPerMinute => IncomePerMinute > RepairPerMinute ? IncomePerMinute - RepairPerMinute : BigNumber.Zero;
    }

    /// <summary>
    /// How a train line runs: resting at its ends, extra pay for more stations, what a line earns over a full round, and
    /// how a train gets to the start of a new route.
    /// </summary>
    public sealed partial class FleetManager
    {
        /// <summary>LocomotiveDef ▸ Rest Minutes are given for a train that arrives with this condition.</summary>
        public const double RestReferenceCondition = 0.4d;

        // ---- The line's name (TrainState.name): every text that mentions a line uses it

        /// <summary>Most letters of a name: as many as fit on the plate under the map.</summary>
        public const int LineNameLength = 18;

        private static string DefaultLineName(TrainState train) => $"Train {train.id}";

        /// <summary>False for line breaks and for what texts would read as a tag.</summary>
        public static bool IsLineNameLetter(char c) => c != '<' && c != '>' && !char.IsControl(c) && !char.IsSurrogate(c);

        /// <summary>Gives a line the player's name. Nothing but spaces: back to "Train 2".</summary>
        public bool RenameLine(int trainId, string name)
        {
            TrainState train = GetTrain(trainId);
            if (train == null) return false;
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            foreach (char c in name ?? "")
                if (IsLineNameLetter(c) && !(char.IsWhiteSpace(c) && (sb.Length == 0 || sb[sb.Length - 1] == ' ')))
                    sb.Append(char.IsWhiteSpace(c) ? ' ' : c);
            if (sb.Length > LineNameLength) sb.Length = LineNameLength;
            string clean = sb.ToString().TrimEnd();
            if (clean.Length == 0) clean = DefaultLineName(train);
            if (clean == train.name) return false;
            train.name = clean;
            EventBus.Publish(new FleetChanged(train.id));
            return true;
        }

        /// <summary>A train this close to new doesn't need a rest.</summary>
        private const double FreshEnough = 0.995d;

        // ------------------------------------------------------------------ Resting

        /// <summary>
        /// True at a stop where the train rests: both ends of a ping-pong line, the first stop of a loop.
        /// </summary>
        public static bool IsEndOfLine(RouteData line, int stopIndex) =>
            line != null && line.stops.Count >= 2 && (stopIndex == 0 || (line.mode == RouteMode.PingPong && stopIndex == line.stops.Count - 1));

        /// <summary>
        /// How long a train rests when it arrives with this condition. Being twice as worn takes four times as long, so a
        /// line that wears the locomotive down pays for it.
        /// </summary>
        public double GetRestSeconds(TrainStats stats, double condition, bool withAutoRepair)
        {
            if (condition >= FreshEnough) return 0d;
            double worn = (1d - condition) / (1d - RestReferenceCondition);
            double seconds = stats.RestSeconds * worn * worn;
            if (withAutoRepair) seconds *= balance != null ? Mathf.Clamp01(balance.autoRepairRestTime) : 0.5d;
            return seconds;
        }

        private bool UsesAutoRepair(TrainState train) => autoRepairUnlocked && train.autoRepair;

        private void StartRest(TrainState train, TrainStats stats)
        {
            double full = GetRestSeconds(stats, train.condition, false);
            if (full <= 0d) return;
            double seconds = full;
            if (UsesAutoRepair(train))
            {
                double shorter = GetRestSeconds(stats, train.condition, true);
                BigNumber fee = ValueOfTime(train, full - shorter) * new BigNumber(balance != null ? Math.Max(0f, balance.autoRepairPrice) : 0.4d);
                if (wallet.TrySpend(fee)) // no money: a normal rest
                {
                    seconds = shorter;
                    train.lifetimeMaintenanceSpent += fee;
                }
            }
            train.restTotal = train.restRemaining = seconds;
            train.restFrom = train.condition;
            train.restHurried = false;
        }

        /// <summary>
        /// Takes away a share of the rest that is left. The whole rest shrinks in step, so the condition goes on from where it
        /// is, only faster, and still gets to 100%.
        /// </summary>
        private static void ShortenRest(TrainState train, double share)
        {
            double keep = 1d - share;
            train.restRemaining *= keep;
            train.restTotal *= keep;
            train.restHurried = true;
            if (train.restRemaining <= 1e-9) EndRest(train);
        }

        private static void AdvanceRest(TrainState train, double seconds)
        {
            if (train.restRemaining <= 0d) return;
            train.restRemaining -= seconds;
            if (train.restRemaining <= 1e-9) EndRest(train);
            else train.condition = 1d - (1d - train.restFrom) * (train.restRemaining / train.restTotal);
        }

        private static void EndRest(TrainState train)
        {
            train.restRemaining = train.restTotal = 0d;
            train.restHurried = false;
            train.condition = 1d;
        }

        /// <summary>What the line earns in that many seconds, at normal speed (so the levers don't change prices).</summary>
        private BigNumber ValueOfTime(TrainState train, double seconds) =>
            EstimateLine(train, null, null, 1d).IncomePerMinute * new BigNumber(Math.Max(0d, seconds) / 60d);

        /// <summary>Price for ending the rest right now (zero when the train isn't resting).</summary>
        public BigNumber GetFinishRestCost(TrainState train)
        {
            if (train == null || !train.IsResting) return BigNumber.Zero;
            return ValueOfTime(train, train.restRemaining) * new BigNumber(balance != null ? Math.Max(0f, balance.finishRestPrice) : 0.8d);
        }

        /// <summary>Pays to have a resting train back at 100% and on its way.</summary>
        public bool TryFinishRest(int trainId, out string reason)
        {
            TrainState train = GetTrain(trainId);
            if (train == null) { reason = "Train not found."; return false; }
            if (!train.IsResting) { reason = $"{train.name} isn't resting."; return false; }
            BigNumber cost = GetFinishRestCost(train);
            if (!wallet.TrySpend(cost)) { reason = $"Need ${cost}."; return false; }
            train.lifetimeMaintenanceSpent += cost;
            EndRest(train);
            reason = null;
            EventBus.Publish(new FleetChanged(train.id));
            return true;
        }

        /// <summary>Turns Auto-Repair on/off for a train. Fails while it is still locked.</summary>
        public bool SetAutoRepair(int trainId, bool enabled)
        {
            TrainState train = GetTrain(trainId);
            if (train == null) return false;
            if (enabled && !autoRepairUnlocked) return false;
            train.autoRepair = enabled;
            EventBus.Publish(new FleetChanged(train.id));
            return true;
        }

        // ------------------------------------------------------------------ Check-Up

        public BigNumber GetOverhaulCost(TrainState train) =>
            train == null ? BigNumber.Zero : ValueOfTime(train, (balance != null ? Math.Max(0f, balance.overhaulPriceMinutes) : 5f) * 60d);

        /// <summary>Check-Up: a while of extra speed and slower wear, paid with a few minutes of the line's income.</summary>
        public bool TryOverhaulTrain(int trainId, out string reason)
        {
            TrainState train = GetTrain(trainId);
            if (train == null) { reason = "Train not found."; return false; }

            double full = GetOverhaulDistance(train);
            if (train.overhaulDistanceRemaining > full * 0.5d) { reason = $"{train.name} still runs well from its last check-up."; return false; }
            BigNumber cost = GetOverhaulCost(train);
            if (!wallet.TrySpend(cost)) { reason = $"Need ${cost} for a check-up."; return false; }

            double preservedPos = CaptureCurrentSegmentPosition(train);
            train.overhaulDistanceRemaining = full;
            train.lifetimeMaintenanceSpent += cost;
            ResyncSegmentForNewSpeed(train, preservedPos);

            reason = null;
            EventBus.Publish(new FleetChanged(train.id));
            return true;
        }

        /// <summary>The check-up lasts this far: its minutes at the train's top speed.</summary>
        private double GetOverhaulDistance(TrainState train)
        {
            float minutes = balance != null ? Mathf.Max(0f, balance.overhaulMinutes) : 30f;
            float faster = 1f + (balance != null ? Mathf.Max(0f, balance.overhaulSpeedBonus) : 0.12f);
            return minutes * 60d * GetStats(train).MaxSpeed * faster;
        }

        /// <summary>Minutes of driving the check-up still lasts.</summary>
        public double GetOverhaulMinutesLeft(TrainState train)
        {
            if (train == null || train.overhaulDistanceRemaining <= 1e-6) return 0d;
            float minutes = balance != null ? balance.overhaulMinutes : 30f;
            return minutes * train.overhaulDistanceRemaining / Math.Max(1d, GetOverhaulDistance(train));
        }

        // ------------------------------------------------------------------ Lines

        /// <summary>The line this train belongs to. While it is still driving to the start of a new one: the new one.</summary>
        public static RouteData LineOf(TrainState train) => train == null ? null : train.toStart ? train.nextRoute : train.route;

        public static bool HasLine(TrainState train)
        {
            RouteData line = LineOf(train);
            return line != null && line.stops.Count >= 2;
        }

        /// <summary>Different stations it stops at; the ones it passes through don't count.</summary>
        public static int CountStations(RouteData line) => line == null ? 0 : line.StationsServed().Count;

        /// <summary>
        /// Extra pay for a line that connects more towns, because more people and goods have somewhere to go: nothing for two
        /// stations, then each further one adds a smaller step (GameBalance ▸ Lines).
        /// </summary>
        public double GetStationBonus(int stations)
        {
            if (balance == null || stations <= 2) return 0d;
            return Math.Max(0f, balance.stationBonusMax) * (1d - Math.Pow(1d - Mathf.Clamp01(balance.stationBonusStep), stations - 2));
        }

        /// <summary>
        /// What a train earns on a line over a full round, starting fresh: wear slows it leg by leg, and at the ends it rests.
        /// Without <paramref name="line"/> the train's own. Counts the speed lever, but not the brake, the horn or breakdowns.
        /// </summary>
        public LineEstimate EstimateLine(TrainState train, RouteData line = null) => EstimateLine(train, line, null);

        /// <param name="traffic">How busy the towns are (<see cref="GetTraffic"/>); null = with this train on this line.</param>
        public LineEstimate EstimateLine(TrainState train, RouteData line, Dictionary<string, TownTraffic> traffic) =>
            EstimateLine(train, line, traffic, train != null ? LeverSpeed(train.speedLever) : 1d);

        /// <param name="drive">Speed it is driven at, 1 = normal.</param>
        private LineEstimate EstimateLine(TrainState train, RouteData line, Dictionary<string, TownTraffic> traffic, double drive)
        {
            if (line == null) line = LineOf(train);
            if (train == null || line == null || line.stops.Count < 2) return default;
            TrainStats stats = GetStats(train);
            if (stats.MaxSpeed <= 0f) return default;
            if (traffic == null) traffic = GetTraffic(train, line);

            int calls = line.StopCount;
            if (calls < 2) return default;
            int legs = line.mode == RouteMode.Loop ? calls : 2 * (calls - 1);
            bool autoRepair = UsesAutoRepair(train);
            double wear = GetBaseWearPerUnit(stats) * GetSpeedWear(drive);
            bool slow = IsTooSlow(drive);
            float luxury = stats.LuxuryLineBonus > 0f ? GetLineLuxury(line) : 0f;
            double fares = FareShare(slow ? 1d : 0d);
            double loss = balance != null ? Mathf.Clamp01(balance.speedLossPerConditionLost) : 0.5d;

            double condition = 1d, lowest = 1d, seconds = 0d, rest = 0d, saved = 0d;
            BigNumber pay = BigNumber.Zero, fullPay = BigNumber.Zero;
            int at = 0, dir = 1;
            for (int i = 0; i < legs; i++)
            {
                int next = RailNetwork.NextStopIndex(line, at, ref dir);
                RailLeg leg = network.GetLeg(line, at, next);
                if (!leg.Exists) return default;

                double speed = stats.MaxSpeed * drive * GetLegSpeed(train, leg.Length) * Math.Max(0.05d, 1d - (1d - condition) * loss);
                double trip = MakeProfile(leg.Length, speed, stats.Acceleration).TotalTime;
                seconds += trip;
                condition = Math.Max(stats.ConditionFloor, condition - wear * leg.Length);
                lowest = Math.Min(lowest, condition);
                traffic.TryGetValue(line.stops[next], out TownTraffic busy);
                traffic.TryGetValue(line.stops[at], out TownTraffic busyHere);
                float fullness = stats.FullTrainBonus > 0f ? GetFullness(network.GetStation(line.stops[at]), busyHere) : 1f;
                pay += EstimateLegIncomeForTrain(train, stats, leg.Length, network.GetStation(line.stops[at]), network.GetStation(line.stops[next]), leg.Scenic, busy,
                    fares, slow ? FreightShare(trip, network.GetStation(line.stops[next])) : 1d, fullness, luxury, out BigNumber full);
                fullPay += full;

                double stop = GetStopSeconds(stats);
                if (IsEndOfLine(line, next))
                {
                    double sleep = GetRestSeconds(stats, condition, autoRepair);
                    if (sleep > 0d)
                    {
                        if (autoRepair) saved += GetRestSeconds(stats, condition, false) - sleep;
                        rest += sleep;
                        stop = Math.Max(stop, sleep);
                        condition = 1d;
                    }
                }
                seconds += stop;
                at = next;
            }
            if (seconds <= 1e-6) return default;

            int stations = CountStations(line);
            double bonus = GetStationBonus(stations);
            BigNumber perMinute = pay * new BigNumber((1d + bonus) * 60d / seconds) + new BigNumber(stats.PassiveIncomePerSecond * stats.MoneyMultiplier * 60d);
            double price = balance != null ? Math.Max(0f, balance.autoRepairPrice) : 0.4d;
            BigNumber repair = perMinute * new BigNumber(price * saved / seconds);
            double busyLoss = fullPay.IsZero ? 0d : Math.Max(0d, 1d - pay.ToDouble() / fullPay.ToDouble());
            return new LineEstimate(perMinute, repair, seconds, rest, legs, lowest, lowest <= stats.ConditionFloor + 1e-6, stations, bonus, busyLoss);
        }

        /// <summary>
        /// A copy of the train to try something on ("what would this wagon bring?"): change it, then ask
        /// <see cref="EstimateLine"/>. The real train is not touched.
        /// </summary>
        public static TrainState Sketch(TrainState train)
        {
            TrainState copy = new TrainState
            {
                id = -1, sketchOf = train.sketchOf != 0 ? train.sketchOf : train.id, name = train.name, locomotiveId = train.locomotiveId, locomotiveLevel = train.locomotiveLevel,
                speedLever = train.speedLever, autoRepair = train.autoRepair, autoStoreMaterialsAtStop = true, route = LineOf(train) ?? new RouteData()
            };
            foreach (WagonState w in train.wagons) copy.wagons.Add(new WagonState { defId = w.defId, level = w.level });
            return copy;
        }

        /// <summary>The train as it would be with this locomotive in front: wagons that don't fit are left out.</summary>
        /// <param name="spare">The one it would be; null = a new one.</param>
        public TrainState SketchWithLocomotive(TrainState train, LocomotiveDef loco, SpareLocomotive spare = null)
        {
            TrainState copy = Sketch(train);
            List<int> drop = GetWagonsDroppedByLocomotive(train, loco);
            for (int k = drop.Count - 1; k >= 0; k--) copy.wagons.RemoveAt(drop[k]);
            copy.locomotiveId = loco.Id;
            copy.locomotiveLevel = GetLevelOnTrain(train, loco, spare);
            return copy;
        }

        /// <summary>Money per minute over a full round of the line, rests included.</summary>
        public BigNumber EstimateIncomePerMinute(TrainState train) => EstimateLine(train).IncomePerMinute;

        /// <summary>What Auto-Repair charges per minute.</summary>
        public BigNumber EstimateMaintenanceCostPerMinute(TrainState train) => EstimateLine(train).RepairPerMinute;

        /// <summary>Trips between two stations per minute, rests included; 0 without a route.</summary>
        public double EstimateTripsPerMinute(TrainState train)
        {
            LineEstimate e = EstimateLine(train);
            return e.IsValid ? e.Legs * 60d / e.RoundSeconds : 0d;
        }

        /// <summary>
        /// Town growth (welfare points of delivered cargo) per minute: cargo per trip × welfare rate × tanker bonus.
        /// </summary>
        public double EstimateTownGrowthPerMinute(TrainState train)
        {
            TrainStats stats = GetStats(train);
            if (stats.CargoCapacity <= 0f) return 0d;
            return EstimateTripsPerMinute(train) * stats.CargoCapacity * stats.WelfareRateMultiplier * (1d + stats.DevelopmentBonus);
        }

        // ------------------------------------------------------------------ Changing the route

        /// <summary>
        /// Gives a train a new line. The train finishes the trip it is on, then drives to the first stop of the new line
        /// without passengers or freight, and starts there.
        /// </summary>
        public bool TrySetRoute(int trainId, RouteData newRoute, out string reason)
        {
            TrainState train = GetTrain(trainId);
            if (train == null) { reason = "Train not found."; return false; }

            if (!network.ValidateRoute(newRoute, out reason)) return false;
            if (access != null && !access.ValidateRouteAccess(newRoute, GetLocomotive(train), out reason)) return false;

            string start = newRoute.stops[0];
            bool driving = !train.docked && train.route.stops.Count >= 2;
            List<string> stops = train.route.stops;
            // Where it can turn towards the new line: the station it stands at, or the one it is about to reach.
            string from = stops.Count == 0 ? start : stops[Mathf.Clamp(driving ? train.nextStopIndex : train.stopIndex, 0, stops.Count - 1)];
            List<string> way = network.FindPath(from, start, t => access == null || access.IsTrackUnlocked(t));
            if (way == null)
            {
                reason = $"No open track leads from {network.Name(from)} to {network.Name(start)}.";
                return false;
            }

            if (!driving && way.Count == 1)
            {
                StartLine(train, newRoute.Clone());
            }
            else
            {
                // The trip under way first, through the same stations as before.
                RouteData drive = new RouteData { mode = RouteMode.PingPong };
                if (driving)
                    for (int at = Mathf.Clamp(train.stopIndex, 0, stops.Count - 1), to = Mathf.Clamp(train.nextStopIndex, 0, stops.Count - 1); at != to; at = train.route.Towards(at, to))
                        drive.Add(stops[at], drive.stops.Count > 0);
                int next = driving ? drive.stops.Count : 1;
                foreach (string id in way) drive.Add(id);
                // Passengers and freight of the trip under way still arrive (and pay); after that it runs empty.
                train.toStartLoaded = driving && (!train.toStart || train.toStartLoaded);
                train.toStart = true;
                train.nextRoute = newRoute.Clone();
                train.route = drive;
                train.stopIndex = 0;
                train.nextStopIndex = next;
                train.direction = 1;
                if (!driving) UnloadDeliveries(train);
            }

            reason = null;
            EventBus.Publish(new FleetChanged(train.id));
            return true;
        }

        /// <summary>The train stands at the first stop of its line, ready to go.</summary>
        private void StartLine(TrainState train, RouteData line)
        {
            train.route = line;
            train.nextRoute = new RouteData();
            train.toStart = train.toStartLoaded = train.brokenDown = false;
            train.stopIndex = 0;
            train.direction = 1;
            int dir = 1;
            train.nextStopIndex = RailNetwork.NextStopIndex(line, 0, ref dir);
            RestockTrainDeliveriesAtStation(train, GetCurrentStation(train));
            // Standing there without a stop under way: people and goods get on first.
            TrainStats stats = GetStats(train);
            if (train.docked && train.dockRemaining <= 1e-9 && stats.LoadSeconds > 0f) BeginStop(train, stats, false, true);
        }

        /// <summary>Seconds until a train on its way to a new line gets to its start (0 when it isn't).</summary>
        public double GetSecondsToStart(TrainState train)
        {
            if (train == null || !train.toStart) return 0d;
            TrainStats stats = GetStats(train);
            double seconds = train.docked ? GetSecondsToDeparture(train) : GetSecondsToNextStop(train);
            float speed = stats.MaxSpeed * EvaluateConditionSpeedFactor(train) * (float)(train.docked ? WantedDrive(train) : Drive(train));
            for (int i = train.docked ? train.stopIndex : train.nextStopIndex; i + 1 < train.route.stops.Count; i++)
            {
                TrackDef track = network.FindTrack(train.route.stops[i], train.route.stops[i + 1]);
                if (track != null) seconds += MakeProfile(track.Length, speed * GetLegSpeed(train, track.Length), stats.Acceleration).TotalTime + GetStopSeconds(stats, false, false);
            }
            return seconds;
        }

        private void UnloadDeliveries(TrainState train)
        {
            if (train.cargo == null) return;
            train.cargo.RemoveAll(s => GetResourceDef(s.resourceId)?.Category == ResourceCategory.Delivery);
        }
    }
}
