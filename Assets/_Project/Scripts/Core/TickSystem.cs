using System;
using System.Collections.Generic;

namespace TrainIdle.Core
{
    /// <summary>A gameplay system advanced by the <see cref="TickSystem"/>.</summary>
    public interface ISimulated
    {
        /// <summary>
        /// Advance by <paramref name="deltaSeconds"/> of game time. The step size is NOT constant:
        /// offline fast-forward uses much larger steps, so implementations must compute results
        /// from the elapsed time (e.g. income = rate * dt, distance = speed * dt) and never
        /// assume a fixed step.
        /// </summary>
        void Simulate(double deltaSeconds);
    }

    /// <summary>
    /// A system that is a clock rather than work done by the trains (research): while the player is away it runs for the
    /// full time, not only for the share that <see cref="OfflineProgress"/> gives the trains.
    /// </summary>
    public interface IRunsInRealTime : ISimulated { }

    /// <summary>
    /// Fixed-step simulation clock. Online it runs at <see cref="TickInterval"/>;
    /// offline progress calls <see cref="FastForward"/> with coarser steps. Plain C#, no MonoBehaviour.
    /// </summary>
    public sealed class TickSystem
    {
        public const double DefaultTickInterval = 0.1;
        public const int MaxStepsPerUpdate = 50;

        /// <summary>Longest frame that <see cref="Update"/> simulates; anything longer is time away.</summary>
        public double LongestFrame => TickInterval * MaxStepsPerUpdate;

        /// <summary>True while away time is being caught up (no pop-up messages for things that happen in it).</summary>
        public bool IsFastForwarding { get; private set; }

        private readonly List<ISimulated> systems = new List<ISimulated>();
        private ISimulated[] snapshot = Array.Empty<ISimulated>();
        private bool snapshotDirty;
        private double accumulator;

        public TickSystem(double tickInterval = DefaultTickInterval)
        {
            if (tickInterval <= 0d) throw new ArgumentOutOfRangeException(nameof(tickInterval));
            TickInterval = tickInterval;
        }

        public double TickInterval { get; }

        /// <summary>Game speed multiplier (0 = paused, 2 = double speed). Applies to <see cref="Update"/> only.</summary>
        public double TimeScale { get; set; } = 1d;

        /// <summary>Total game seconds simulated this session (online + offline).</summary>
        public double SimulatedSeconds { get; private set; }

        public void Register(ISimulated system)
        {
            if (system == null) throw new ArgumentNullException(nameof(system));
            if (systems.Contains(system)) return;
            systems.Add(system);
            snapshotDirty = true;
        }

        public void Unregister(ISimulated system)
        {
            if (systems.Remove(system)) snapshotDirty = true;
        }

        /// <summary>Call every frame with the real (unscaled) frame time.</summary>
        public void Update(double realDeltaSeconds)
        {
            if (realDeltaSeconds <= 0d || TimeScale <= 0d) return;

            accumulator += realDeltaSeconds * TimeScale;

            int steps = 0;
            while (accumulator >= TickInterval && steps < MaxStepsPerUpdate)
            {
                Step(TickInterval);
                accumulator -= TickInterval;
                steps++;
            }

            // Hitch protection: drop the backlog instead of spiralling; long gaps are offline progress.
            if (steps == MaxStepsPerUpdate) accumulator = 0d;
        }

        /// <summary>
        /// Simulates <paramref name="seconds"/> of game time immediately, in at most
        /// <paramref name="maxSteps"/> steps (never smaller than <see cref="TickInterval"/>).
        /// </summary>
        public void FastForward(double seconds, int maxSteps = 600)
        {
            if (seconds <= 0d) return;
            if (maxSteps < 1) maxSteps = 1;

            double stepSize = Math.Max(TickInterval, seconds / maxSteps);
            double remaining = seconds;
            IsFastForwarding = true;
            try
            {
                while (remaining > 1e-9)
                {
                    double dt = Math.Min(stepSize, remaining);
                    Step(dt);
                    remaining -= dt;
                }
            }
            finally { IsFastForwarding = false; }
        }

        /// <summary>Runs only the systems that keep real time (<see cref="IRunsInRealTime"/>), for the part of an absence the trains sat out.</summary>
        public void FastForwardClocks(double seconds)
        {
            if (seconds <= 0d) return;
            IsFastForwarding = true;
            try
            {
                foreach (ISimulated system in systems.ToArray())
                    if (system is IRunsInRealTime) system.Simulate(seconds);
            }
            finally { IsFastForwarding = false; }
        }

        private void Step(double dt)
        {
            if (snapshotDirty)
            {
                snapshot = systems.ToArray();
                snapshotDirty = false;
            }

            for (int i = 0; i < snapshot.Length; i++) snapshot[i].Simulate(dt);
            SimulatedSeconds += dt;
        }
    }
}
