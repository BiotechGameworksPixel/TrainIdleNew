using System;
using System.Collections.Generic;

namespace TrainIdle.Core
{
    /// <summary>
    /// Turns time away into game time. The longer the player is away, the less each further hour brings, until nothing:
    /// a curve of points (time away → how much of the normal pace is left) with straight lines in between. After the last
    /// point nothing more is added. A clock that was moved backwards gives nothing.
    /// Note: a local clock can always be tampered with; the curve keeps what that brings small.
    /// </summary>
    public sealed class OfflineProgress
    {
        /// <summary>Used when the game has no curve of its own (GameBalance ▸ Away rewards).</summary>
        public static readonly (double seconds, double rate)[] DefaultCurve =
        {
            (0d, 1d), (2d * 3600d, 1d), (8d * 3600d, 0.5d), (24d * 3600d, 0d)
        };

        public const double DefaultMinSeconds = 1d;

        private readonly (double seconds, double rate)[] curve;
        private readonly double minSeconds;

        public OfflineProgress(IReadOnlyList<(double seconds, double rate)> points = null, double minSeconds = DefaultMinSeconds)
        {
            if (points == null || points.Count == 0) points = DefaultCurve;
            List<(double seconds, double rate)> list = new List<(double seconds, double rate)>(points);
            list.Sort((a, b) => a.seconds.CompareTo(b.seconds));
            if (list[0].seconds > 0d) list.Insert(0, (0d, list[0].rate));
            curve = list.ToArray();
            this.minSeconds = minSeconds;
        }

        /// <summary>After this long away nothing more is added.</summary>
        public double EndSeconds => curve[curve.Length - 1].seconds;

        /// <summary>Share of the normal pace left after being away this long, 0 … 1.</summary>
        public double RateAt(double awaySeconds)
        {
            if (awaySeconds > EndSeconds) return 0d;
            for (int i = 1; i < curve.Length; i++)
                if (awaySeconds <= curve[i].seconds) return Lerp(curve[i - 1], curve[i], awaySeconds);
            return curve[curve.Length - 1].rate;
        }

        /// <summary>Game seconds that a time away is worth.</summary>
        public double WorthOf(double awaySeconds)
        {
            double worth = 0d;
            for (int i = 1; i < curve.Length; i++)
            {
                double from = curve[i - 1].seconds, to = Math.Min(curve[i].seconds, awaySeconds);
                if (to <= from) break;
                worth += (to - from) * (curve[i - 1].rate + Lerp(curve[i - 1], curve[i], to)) * 0.5d;
            }
            return worth;
        }

        private static double Lerp((double seconds, double rate) a, (double seconds, double rate) b, double at) =>
            b.seconds <= a.seconds ? b.rate : a.rate + (b.rate - a.rate) * (at - a.seconds) / (b.seconds - a.seconds);

        public readonly struct Result
        {
            /// <summary>Real seconds away.</summary>
            public readonly double AwaySeconds;
            /// <summary>Real seconds that counted (up to the end of the curve). Research runs for all of these.</summary>
            public readonly double CountedSeconds;
            /// <summary>Game seconds the trains ran for.</summary>
            public readonly double SimulatedSeconds;
            public bool WasReduced => SimulatedSeconds < AwaySeconds - 0.5d;

            public Result(double awaySeconds, double countedSeconds, double simulatedSeconds)
            {
                AwaySeconds = awaySeconds;
                CountedSeconds = countedSeconds;
                SimulatedSeconds = simulatedSeconds;
            }
        }

        public Result Calculate(DateTime lastSaveUtc, DateTime nowUtc)
        {
            double away = (nowUtc - lastSaveUtc).TotalSeconds;
            if (away < minSeconds) return new Result(Math.Max(0d, away), 0d, 0d);
            return new Result(away, Math.Min(away, EndSeconds), WorthOf(away));
        }

        /// <summary>Fast-forwards the simulation and publishes <see cref="GameEvents.OfflineProgressApplied"/>.</summary>
        public Result Apply(DateTime lastSaveUtc, ITimeProvider time, TickSystem ticks)
        {
            Result result = Calculate(lastSaveUtc, time.UtcNow);
            if (result.CountedSeconds <= 0d) return result;

            ticks.FastForward(result.SimulatedSeconds);
            ticks.FastForwardClocks(result.CountedSeconds - result.SimulatedSeconds);
            EventBus.Publish(new GameEvents.OfflineProgressApplied(result.AwaySeconds, result.SimulatedSeconds));
            return result;
        }
    }
}
