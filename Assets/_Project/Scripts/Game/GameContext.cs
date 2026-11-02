using System;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>
    /// Holds the long-lived services of a play session. Plain C#, created by <see cref="GameBootstrap"/>.
    /// Add new systems here and register them with <see cref="Ticks"/> / <see cref="Saves"/>.
    /// </summary>
    public sealed class GameContext : IDisposable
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
        public InventoryManager Inventory { get; }
        public FleetManager Fleet { get; }
        public QuestManager Quests { get; }
        public EncounterManager Encounters { get; }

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
            Inventory = new InventoryManager(definitions);
            Network = RailNetwork.FromDatabase(definitions);
            Fleet = new FleetManager(definitions, balance, Network, Wallet, Development, Inventory);
            Quests = new QuestManager(definitions, Wallet, Inventory, Development, Fleet);
            Encounters = new EncounterManager(definitions, balance, Wallet, Inventory, Fleet);

            Saves.Register(Wallet);
            Saves.Register(Development);
            Saves.Register(Inventory);
            Saves.Register(Fleet);
            Saves.Register(Quests);

            Ticks.Register(Fleet);
            Ticks.Register(Encounters);
        }

        public void Dispose()
        {
            Quests?.Dispose();
            Encounters?.Dispose();
        }

        public static GameContext Create(DefinitionDatabase definitions, GameBalance balance, ITimeProvider time, SaveSystem saveSystem)
        {
            Current?.Dispose();
            Current = new GameContext(definitions, balance, time, saveSystem);
            return Current;
        }

        public static void Clear()
        {
            Current?.Dispose();
            Current = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => Clear();
    }
}
