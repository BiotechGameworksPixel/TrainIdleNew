namespace TrainIdle.Core
{
    /// <summary>Core events published through <see cref="EventBus"/>. Gameplay assemblies add their own.</summary>
    public static class GameEvents
    {
        public readonly struct GameLoaded { }

        public readonly struct GameSaved { }

        public readonly struct OfflineProgressApplied
        {
            /// <summary>Real seconds the player was away.</summary>
            public readonly double AwaySeconds;

            /// <summary>Seconds that were actually simulated (away time clamped to the offline cap).</summary>
            public readonly double SimulatedSeconds;

            public bool WasCapped => SimulatedSeconds < AwaySeconds;

            public OfflineProgressApplied(double awaySeconds, double simulatedSeconds)
            {
                AwaySeconds = awaySeconds;
                SimulatedSeconds = simulatedSeconds;
            }
        }
    }
}
