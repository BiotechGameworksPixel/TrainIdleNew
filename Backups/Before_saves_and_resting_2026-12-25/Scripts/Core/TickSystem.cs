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
    /// Fixed-step simulation clock. Online it runs at <see cref="TickInterval"/>;
    /// offline progress calls <see cref="FastForward"/> with coarser steps. Plain C#, no MonoBehaviour.
    /// </summary>
    public sealed class TickSystem
    {
        public const double DefaultTickInterval = 0.1;
        public const int MaxStepsPerUpdate = 50;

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
            while (remaining > 1e-9)
            {
                double dt = Math.Min(stepSize, remaining);
                Step(dt);
                remaining -= dt;
            }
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
