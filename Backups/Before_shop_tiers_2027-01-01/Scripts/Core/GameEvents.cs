namespace TrainIdle.Core
{
    /// <summary>Core events published through <see cref="EventBus"/>. Gameplay assemblies add their own.</summary>
    public static class GameEvents
    {
        public readonly struct GameLoaded { }

        public readonly struct GameSaved { }

        /// <summary>The disk refused the save (full, write-protected). Published once until saving works again.</summary>
        public readonly struct SaveFailed
        {
            public readonly string Reason;
            public SaveFailed(string reason) { Reason = reason; }
        }

        public readonly struct OfflineProgressApplied
        {
            /// <summary>Real seconds the player was away.</summary>
            public readonly double AwaySeconds;

            /// <summary>Seconds that were actually simulated (less than the time away, see <see cref="OfflineProgress"/>).</summary>
            public readonly double SimulatedSeconds;

            public OfflineProgressApplied(double awaySeconds, double simulatedSeconds)
            {
                AwaySeconds = awaySeconds;
                SimulatedSeconds = simulatedSeconds;
            }
        }
    }
}
