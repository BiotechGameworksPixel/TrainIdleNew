using System;

namespace TrainIdle.Core
{
    /// <summary>
    /// Converts "time since last save" into simulated game time.
    /// The cap keeps idle rewards bounded; a negative gap (clock moved backwards) yields nothing.
    /// Note: a local clock can always be tampered with; real protection needs server time (post-launch).
    /// </summary>
    public sealed class OfflineProgress
    {
        public const double DefaultMaxSeconds = 12d * 3600d;
        public const double DefaultMinSeconds = 1d;

        private readonly double maxSeconds;
        private readonly double minSeconds;

        public OfflineProgress(double maxSeconds = DefaultMaxSeconds, double minSeconds = DefaultMinSeconds)
        {
            this.maxSeconds = maxSeconds;
            this.minSeconds = minSeconds;
        }

        public readonly struct Result
        {
            public readonly double AwaySeconds;
            public readonly double SimulatedSeconds;
            public bool WasCapped => SimulatedSeconds < AwaySeconds;

            public Result(double awaySeconds, double simulatedSeconds)
            {
                AwaySeconds = awaySeconds;
                SimulatedSeconds = simulatedSeconds;
            }
        }

        public Result Calculate(DateTime lastSaveUtc, DateTime nowUtc)
        {
            double away = (nowUtc - lastSaveUtc).TotalSeconds;
            if (away < minSeconds) return new Result(Math.Max(0d, away), 0d);
            return new Result(away, Math.Min(away, maxSeconds));
        }

        /// <summary>Fast-forwards the simulation and publishes <see cref="GameEvents.OfflineProgressApplied"/>.</summary>
        public Result Apply(DateTime lastSaveUtc, ITimeProvider time, TickSystem ticks)
        {
            Result result = Calculate(lastSaveUtc, time.UtcNow);
            if (result.SimulatedSeconds <= 0d) return result;

            ticks.FastForward(result.SimulatedSeconds);
            EventBus.Publish(new GameEvents.OfflineProgressApplied(result.AwaySeconds, result.SimulatedSeconds));
            return result;
        }
    }
}
