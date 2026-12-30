using System;
using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>What driving too fast or too slow did to a train (see <see cref="TrainTrouble"/>).</summary>
    public enum TroubleKind
    {
        /// <summary>The engine is getting too hot: it breaks down soon unless it goes slower.</summary>
        RunningHot,
        /// <summary>It broke down, lost its load and goes back to the first station of its line.</summary>
        BrokeDown,
        /// <summary>It has been so slow for so long that passengers and freight pay less.</summary>
        TooSlow,
    }

    public readonly struct TrainTrouble
    {
        public readonly int TrainId;
        public readonly TroubleKind Kind;
        public TrainTrouble(int trainId, TroubleKind kind) { TrainId = trainId; Kind = kind; }
    }

    /// <summary>
    /// Driving by hand with the console's levers. The speed lever (kept per line) and the brake make one number, the
    /// <see cref="Drive"/>: 1 = the train's normal speed. Fast wears the locomotive more per distance (so it rests longer) and,
    /// near full speed, heats the engine until it breaks down. Slow wears less, but after a while the passengers get
    /// bored and freight loses value. All numbers: GameBalance ▸ Driving by hand.
    /// </summary>
    public sealed partial class FleetManager
    {
        /// <summary>From here on the player is warned about the engine (0..1).</summary>
        public const double HotWarning = 0.7d;
        /// <summary>How quickly a train picks up or loses speed after a lever moved (share of its normal speed per second).</summary>
        private const double DriveChangePerSecond = 0.35d;

        // ------------------------------------------------------------------ Levers

        /// <summary>Speed for a lever position, −1 (slowest) .. 0 (normal) .. 1 (fastest).</summary>
        public float LeverSpeed(float lever)
        {
            float slow = balance != null ? balance.slowestSpeed : 0.5f, fast = balance != null ? balance.fastestSpeed : 1.5f;
            return lever >= 0f ? Mathf.Lerp(1f, Mathf.Max(1f, fast), lever) : Mathf.Lerp(1f, Mathf.Clamp(slow, 0.05f, 1f), -lever);
        }

        /// <summary>The speed both levers ask for.</summary>
        public float WantedDrive(TrainState train)
        {
            float strength = balance != null ? Mathf.Clamp(balance.brakeStrength, 0f, 0.95f) : 0.75f;
            return LeverSpeed(train.speedLever) * (1f - strength * Mathf.Clamp01(train.brake));
        }

        /// <summary>The speed it is driven at now, as a share of its normal speed. Follows the levers within a few seconds.</summary>
        public static double Drive(TrainState train) => train.drive > 0f ? train.drive : 1d;

        /// <summary>Moves a train's speed lever, −1..1. It stays there until it is moved again (or the train breaks down).</summary>
        public void SetSpeedLever(int trainId, float lever)
        {
            TrainState train = GetTrain(trainId);
            if (train != null && !float.IsNaN(lever)) train.speedLever = Mathf.Clamp(lever, -1f, 1f);
        }

        /// <summary>Brakes a train, 0..1. For a look at the scenery: it isn't saved, and lets go when another line is selected.</summary>
        public void SetBrake(int trainId, float brake)
        {
            TrainState train = GetTrain(trainId);
            if (train != null && !float.IsNaN(brake)) train.brake = Mathf.Clamp01(brake);
        }

        private void FollowLevers(TrainState train, double seconds)
        {
            float wanted = WantedDrive(train);
            double now = Drive(train);
            if (Math.Abs(now - wanted) < 1e-5) return;
            double position = CaptureCurrentSegmentPosition(train);
            double most = DriveChangePerSecond * seconds;
            train.drive = (float)(now + Math.Clamp(wanted - now, -most, most));
            ResyncSegmentForNewSpeed(train, position);
        }

        /// <summary>Speed of the trip: wear and check-up × how it is driven × how the locomotive likes a leg this long.</summary>
        private float EvaluateSpeedFactor(TrainState train)
        {
            if (train == null) return 0f;
            RailLeg leg = train.docked ? default : GetCurrentLeg(train);
            return EvaluateConditionSpeedFactor(train) * (float)Drive(train) * (leg.Exists ? GetLegSpeed(train, leg.Length) : 1f);
        }

        /// <summary>What a leg of this length does to the train's speed (Long Runner: faster on long ones; Rapid Transit: on short ones).</summary>
        public float GetLegSpeed(TrainState train, float length)
        {
            LocomotiveDef loco = GetLocomotive(train);
            return loco != null ? loco.LegSpeed(length) : 1f;
        }

        // ------------------------------------------------------------------ Wear

        /// <summary>Wear per distance at this speed (1.5 = half as much again).</summary>
        public double GetSpeedWear(double drive) =>
            Math.Pow(Math.Max(0d, drive), balance != null ? Math.Max(0f, balance.speedWearExponent) : 1.5d);

        // ------------------------------------------------------------------ Too fast: the engine gets hot

        /// <summary>Engine heat per second: up near full speed, down otherwise.</summary>
        private double HeatPerSecond(double drive)
        {
            if (balance == null || balance.minutesToBreakdown <= 0f) return -1d;
            double hot = balance.hotAboveSpeed, top = Math.Max(hot + 0.01d, balance.fastestSpeed);
            if (drive <= hot + 1e-6) return -1d / (60d * Math.Max(0.1d, balance.minutesToCoolDown));
            return Math.Min(1d, (drive - hot) / (top - hot)) / (60d * balance.minutesToBreakdown);
        }

        /// <summary>Seconds of driving at this speed until a train with a cool engine breaks down; infinite when it never does.</summary>
        public double SecondsToBreakdown(double drive, double heat = 0d)
        {
            double perSecond = HeatPerSecond(drive);
            return perSecond > 0d ? Math.Max(0d, 1d - heat) / perSecond : double.PositiveInfinity;
        }

        /// <summary>Seconds until this train breaks down if it goes on like now.</summary>
        public double GetSecondsToBreakdown(TrainState train) =>
            train == null || train.docked || train.breakdownRemaining > 0d ? double.PositiveInfinity : SecondsToBreakdown(Drive(train), train.engineHeat);

        // ------------------------------------------------------------------ Too slow: passengers and freight

        private double Patience => balance != null ? Math.Max(0f, balance.slowPatienceMinutes) * 60d : 120d;
        private double SlowFull => Math.Max(Patience + 1d, balance != null ? balance.slowFullMinutes * 60d : 720d);
        private bool IsTooSlow(double drive) => drive < (balance != null ? balance.slowBelowSpeed : 0.75f) - 1e-6;

        /// <summary>0 = nobody minds yet .. 1 = as bad as it gets, after this many seconds of going too slow.</summary>
        private double SlowEffect(double slowSeconds) => Math.Clamp((slowSeconds - Patience) / (SlowFull - Patience), 0d, 1d);

        /// <summary>How bored the passengers of this line are, 0..1.</summary>
        public double GetBoredom(TrainState train) => train == null ? 0d : SlowEffect(train.slowSeconds);

        /// <summary>How many of this line's usual passengers still come, 0..1.</summary>
        public double GetPassengerShare(TrainState train) => PassengerShare(GetBoredom(train));

        /// <summary>How many of the usual passengers still come.</summary>
        private double PassengerShare(double bored) => 1d - bored * (balance != null ? Mathf.Clamp01(balance.boredPassengerLoss) : 0d);

        /// <summary>What is left of the fares: fewer passengers, and each pays less.</summary>
        private double FareShare(double bored) => PassengerShare(bored) * (1d - bored * (balance != null ? Mathf.Clamp01(balance.boredFareLoss) : 0d));

        /// <summary>What is left of the freight's value after this many slow seconds on the trip. Delicate goods go bad.</summary>
        private double FreightShare(double slowSeconds, StationDef town)
        {
            if (balance == null) return 1d;
            return 1d - SlowEffect(slowSeconds) * Mathf.Clamp01(WantsDelicateFreight(town) ? balance.spoiledFreightLoss : balance.lateFreightLoss);
        }

        /// <summary>Towns that pay for careful handling get delicate goods (GameBalance ▸ Delicate Care Need).</summary>
        public bool WantsDelicateFreight(StationDef town)
        {
            if (town == null || balance == null) return false;
            town.GetPayProfile(development != null ? development.GetStationLevel(town) : 0, out _, out _, out _, out float need);
            return need >= balance.delicateCareNeed;
        }

        /// <summary>What the fares bring now (1 = all) and what the freight aboard will still bring at the next town.</summary>
        public (double fares, double freight) GetSlowShares(TrainState train)
        {
            if (train == null) return (1d, 1d);
            StationDef next = !train.docked && train.route != null && train.nextStopIndex < train.route.stops.Count
                ? network.GetStation(train.route.stops[train.nextStopIndex]) : null;
            return (FareShare(GetBoredom(train)), FreightShare(train.freightSlowSeconds, next));
        }

        /// <summary>Engine heat and patience over some seconds of driving or standing.</summary>
        private void AdvanceDriving(TrainState train, double seconds, bool driving)
        {
            if (seconds <= 0d) return;
            double drive = Drive(train);
            double heatBefore = train.engineHeat, slowBefore = Math.Max(train.slowSeconds, train.freightSlowSeconds);

            // Standing with the lever still in the red doesn't cool it: full speed breaks down on every line, however often it stops.
            double heat = HeatPerSecond(driving ? drive : WantedDrive(train));
            if (!driving && heat > 0d) heat = 0d;
            train.engineHeat = Math.Clamp(train.engineHeat + heat * seconds, 0d, 1d);

            bool loaded = !train.toStart || train.toStartLoaded;
            if (driving && loaded && IsTooSlow(drive))
            {
                train.slowSeconds = Math.Min(SlowFull, train.slowSeconds + seconds);
                train.freightSlowSeconds = Math.Min(SlowFull, train.freightSlowSeconds + seconds);
            }
            else train.slowSeconds = Math.Max(0d, train.slowSeconds - seconds);

            if (heatBefore < HotWarning && train.engineHeat >= HotWarning) EventBus.Publish(new TrainTrouble(train.id, TroubleKind.RunningHot));
            if (slowBefore <= Patience && Math.Max(train.slowSeconds, train.freightSlowSeconds) > Patience)
                EventBus.Publish(new TrainTrouble(train.id, TroubleKind.TooSlow));
        }

        // ------------------------------------------------------------------ Breaking down

        /// <summary>
        /// The engine gave up: passengers and freight are lost, the train stands for a moment and then drives back empty to the
        /// first station of its line, worn out, where it rests. Both levers go back to normal, so it happens once.
        /// </summary>
        public void BreakDown(TrainState train)
        {
            if (train == null || train.docked || train.breakdownRemaining > 0d) return;
            if (!GetCurrentLeg(train).Exists) return;
            double position = CaptureCurrentSegmentPosition(train);

            UnloadDeliveries(train);
            train.condition = Math.Min(train.condition, GetConditionFloor(train));
            train.engineHeat = 0d;
            train.freightSlowSeconds = 0d;
            train.speedLever = train.brake = 0f;
            train.drive = 1f;
            train.brokenDown = true;
            train.hurried = false;
            train.breakdownRemaining = balance != null ? Math.Max(0f, balance.breakdownStopSeconds) : 60d;

            // On its way to a new line it just goes on, empty.
            if (!train.toStart) TurnBack(train, ref position);
            train.toStartLoaded = false;
            ResyncSegmentForNewSpeed(train, position);

            EventBus.Publish(new TrainTrouble(train.id, TroubleKind.BrokeDown));
            EventBus.Publish(new FleetChanged(train.id));
        }

        /// <summary>From the middle of a trip back to the first stop of the line, whichever way is shorter.</summary>
        private void TurnBack(TrainState train, ref double position)
        {
            RouteData line = train.route;
            TrainPlace place = GetPlace(train); // it can turn at a station it only passes through, too
            string behind = place.From, ahead = place.To, start = line.stops[0];
            List<string> back = WayAlongOpenTracks(behind, start), forth = WayAlongOpenTracks(ahead, start);
            if (back == null && forth == null) return;
            double left = Math.Max(0d, place.Length - place.Position);
            bool onwards = back == null || (forth != null && left + WayLength(forth) <= place.Position + WayLength(back));

            List<string> way = new List<string> { onwards ? behind : ahead };
            way.AddRange(onwards ? forth : back);
            position = onwards ? place.Position : left;

            train.nextRoute = line;
            train.route = new RouteData { mode = RouteMode.PingPong, stops = way };
            train.toStart = true;
            train.stopIndex = 0;
            train.nextStopIndex = 1;
            train.direction = 1;
        }

        private List<string> WayAlongOpenTracks(string from, string to) =>
            network.FindPath(from, to, t => access == null || access.IsTrackUnlocked(t)) ?? network.FindPath(from, to);

        private double WayLength(List<string> way)
        {
            double length = 0d;
            for (int i = 0; i + 1 < way.Count; i++) length += network.FindTrack(way[i], way[i + 1])?.Length ?? 0f;
            return length;
        }

        /// <summary>Loaded saves: every value in its range.</summary>
        private static void SanitizeDriving(TrainState t)
        {
            t.speedLever = float.IsNaN(t.speedLever) ? 0f : Mathf.Clamp(t.speedLever, -1f, 1f);
            t.drive = float.IsNaN(t.drive) ? 0f : Mathf.Clamp(t.drive, 0f, 5f);
            t.engineHeat = Math.Clamp(t.engineHeat, 0d, 1d);
            t.slowSeconds = Math.Max(0d, t.slowSeconds);
            t.freightSlowSeconds = Math.Max(0d, t.freightSlowSeconds);
            t.breakdownRemaining = Math.Max(0d, t.breakdownRemaining);
            // Saves from before stops took loading time have no totals: the seconds left are all there is.
            t.dockRemaining = Math.Max(0d, t.dockRemaining);
            t.dockTotal = Math.Max(t.dockRemaining, t.dockTotal);
            t.dockUnload = Math.Clamp(t.dockUnload, 0d, t.dockTotal);
        }
    }
}
