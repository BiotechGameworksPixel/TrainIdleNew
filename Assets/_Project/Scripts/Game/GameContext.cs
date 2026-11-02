using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>
    /// Holds the long-lived services of a play session. Plain C#, created by <see cref="GameBootstrap"/>.
    /// Add new systems here and register them with <see cref="Ticks"/> / <see cref="Saves"/>.
    /// </summary>
    public sealed class GameContext
    {
        public static GameContext Current { get; private set; }

        public ITimeProvider Time { get; }
        public TickSystem Ticks { get; }
        public SaveManager Saves { get; }
        public OfflineProgress Offline { get; }
        public Wallet Wallet { get; }
        public DefinitionDatabase Definitions { get; }

        public GameContext(DefinitionDatabase definitions, ITimeProvider time, SaveSystem saveSystem)
        {
            Definitions = definitions;
            Time = time;
            Ticks = new TickSystem();
            Saves = new SaveManager(saveSystem, time);
            Offline = new OfflineProgress();
            Wallet = new Wallet();

            Saves.Register(Wallet);
        }

        public static GameContext Create(DefinitionDatabase definitions, ITimeProvider time, SaveSystem saveSystem)
        {
            Current = new GameContext(definitions, time, saveSystem);
            return Current;
        }

        public static void Clear() => Current = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => Clear();
    }
}
