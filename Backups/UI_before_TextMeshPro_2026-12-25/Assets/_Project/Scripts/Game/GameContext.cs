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
        public NetworkAccess Access { get; }
        public NewLineBonus NewLines { get; }
        public DevelopmentManager Development { get; }
        public InventoryManager Inventory { get; }
        public FleetManager Fleet { get; }
        public TechTreeManager Tech { get; }
        public QuestManager Quests { get; }
        public ManagerProgression Manager { get; }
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
            Access = new NetworkAccess(Network, Development);
            NewLines = new NewLineBonus(balance);
            Fleet = new FleetManager(definitions, balance, Network, Wallet, Development, Inventory);
            Fleet.SetAccess(Access);
            Fleet.SetNewLineBonus(NewLines);
            Tech = new TechTreeManager(definitions, Wallet, Inventory, Development);
            Tech.SetFleet(Fleet);
            Tech.SetBalance(balance);
            Fleet.SetTechTree(Tech);
            Quests = new QuestManager(definitions, Wallet, Inventory, Development, Fleet);
            Access.SetQuestLookup(Quests.IsCompleted);
            Tech.SetQuestLookup(Quests.IsCompleted);
            Encounters = new EncounterManager(definitions, balance, Wallet, Inventory, Fleet);
            Manager = new ManagerProgression(balance != null ? balance.managerLevels : null, definitions, Wallet, Fleet, Quests, Development);
            Manager.SetTechTree(Tech);
            Quests.SetManagerLevelLookup(() => Manager.Level);
            Fleet.SetManager(Manager);
            Tech.SetManager(Manager);

            Saves.Register(Wallet);
            Saves.Register(Development);
            Saves.Register(Inventory);
            Saves.Register(Fleet);
            Saves.Register(Tech); // after Fleet: restoring re-applies tech unlocks (e.g. Auto-Repair) to the fleet
            Saves.Register(Quests);
            Saves.Register(NewLines);
            Saves.Register(Manager); // last: old saves rebuild Manager XP from the restored fleet, research and contracts

            Ticks.Register(Fleet);
            Ticks.Register(Encounters);
            Ticks.Register(NewLines);
            Ticks.Register(Tech); // research projects keep running offline
        }

        public void Dispose()
        {
            Manager?.Dispose();
            Quests?.Dispose();
            Encounters?.Dispose();
            Access?.Dispose();
            NewLines?.Dispose();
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
