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
        public GameBalance Balance { get; }
        public RailNetwork Network { get; }
        public DevelopmentManager Development { get; }
        public FleetManager Fleet { get; }

        public GameContext(DefinitionDatabase definitions, ITimeProvider time, SaveSystem saveSystem)
            : this(definitions, null, time, saveSystem)
        {
        }

        public GameContext(DefinitionDatabase definitions, GameBalance balance, ITimeProvider time, SaveSystem saveSystem)
        {
            Definitions = definitions;
            Balance = balance;
            Time = time;
            Ticks = new TickSystem();
            Saves = new SaveManager(saveSystem, time);
            Offline = new OfflineProgress();
            Wallet = new Wallet();
            Development = new DevelopmentManager();
            Network = RailNetwork.FromDatabase(definitions);
            Fleet = new FleetManager(definitions, balance, Network, Wallet, Development);

            Saves.Register(Wallet);
            Saves.Register(Development);
            Saves.Register(Fleet);
            Ticks.Register(Fleet);
        }

        public static GameContext Create(DefinitionDatabase definitions, GameBalance balance, ITimeProvider time, SaveSystem saveSystem)
        {
            Current = new GameContext(definitions, balance, time, saveSystem);
            return Current;
        }

        public static void Clear() => Current = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => Clear();
    }
}
