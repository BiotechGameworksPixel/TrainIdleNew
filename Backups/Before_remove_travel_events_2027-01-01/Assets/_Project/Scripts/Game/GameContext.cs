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
        public OccurrenceManager Occurrences { get; }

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
            Offline = new OfflineProgress(balance != null ? balance.AwayCurve() : null);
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
            Quests.SetPlanLookups(() => Tech.BestLocomotiveTier, () => Tech.SpentBuildPoints, () => Access.OpenedSectorCount);
            if (balance != null)
                Access.SetSectorRules(balance.sectorPrices, balance.sectorsNeedSlot, Tech.IsSlotResearched,
                    id => Tech.TryFindSlot(id, out _, out TechSlot s) ? s.Title : id);
            Tech.SetQuestLookup(Quests.IsCompleted);
            Encounters = new EncounterManager(definitions, balance, Wallet, Inventory, Fleet);
            Occurrences = new OccurrenceManager(definitions, balance, Wallet, Inventory, Fleet);
            Fleet.SetTemporaryEffects(Occurrences);
            Manager = new ManagerProgression(balance != null ? balance.managerLevels : null, definitions, Wallet, Fleet, Quests, Development);
            Manager.SetTechTree(Tech);
            Quests.SetManagerLevelLookup(() => Manager.Level);
            Occurrences.SetManagerLevelLookup(() => Manager.Level);
            Fleet.SetManager(Manager);
            Tech.SetManager(Manager);

            Saves.Register(Wallet);
            Saves.Register(Development);
            Saves.Register(Inventory);
            Saves.Register(Fleet);
            Saves.Register(Tech); // after Fleet: restoring re-applies tech unlocks (e.g. Auto-Repair) to the fleet
            Saves.Register(Quests);
            Saves.Register(Access);
            Saves.Register(NewLines);
            Saves.Register(Occurrences);
            Saves.Register(Manager); // last: old saves rebuild Manager XP from the restored fleet, research and contracts

            Ticks.Register(Fleet);
            Ticks.Register(Encounters);
            Ticks.Register(Occurrences); // only brings new ones up; the effects run on the fleet's clock
            Ticks.Register(NewLines);
            Ticks.Register(Tech); // a clock: research runs for all of the time away, trains only for a share of it

            Saves.Describe = () => new SaveInfo { money = Wallet.Money.ToString(), managerLevel = Manager.Level, trainLines = Fleet.Trains.Count };
            WatchForSaves(true);
        }

        /// <summary>Something the player should know about how the save was loaded (damaged, too new). NewGame / Loaded = nothing.</summary>
        public SaveLoadResult StartNotice { get; set; } = SaveLoadResult.Loaded;

        /// <summary>What happened during the last absence (null when there was none worth telling). The Welcome back window shows it once.</summary>
        public AwayReport Away { get; set; }

        /// <summary>
        /// Gives the player the time since <paramref name="sinceUtc"/>: the game was closed, or the PC slept. The trains run
        /// for a share of it that shrinks with its length (GameBalance ▸ Away rewards), research for all of it.
        /// </summary>
        public AwayReport CatchUp(DateTime sinceUtc)
        {
            AwayReport report;
            using (AwayRecorder recorder = new AwayRecorder(this))
                report = recorder.Finish(Offline.Apply(sinceUtc, Time, Ticks));
            if (!report.IsWorthTelling) return report;
            Away = report;
            EventBus.Publish(new AwayReportReady(report));
            return report;
        }

        // ---- Big moments are saved right after they happen, not at the next autosave ----

        private void WatchForSaves(bool on)
        {
            Watch<QuestCompleted>(on, OnQuestCompleted);
            Watch<TrainCreated>(on, OnTrainCreated);
            Watch<TrainLocomotiveReplaced>(on, OnLocomotiveReplaced);
            Watch<TrainRetired>(on, OnTrainRetired);
            Watch<ManagerLevelUp>(on, OnManagerLevelUp);
            Watch<RegionWelfareChanged>(on, OnWelfareChanged);
            Watch<ResearchChanged>(on, OnResearchChanged);
            Watch<StationUnlocked>(on, OnStationUnlocked);
            Watch<SectorOpened>(on, OnSectorOpened);
            Watch<OccurrenceAnswered>(on, OnOccurrenceAnswered);
        }

        private static void Watch<T>(bool on, Action<T> handler) where T : struct
        {
            if (on) EventBus.Subscribe(handler);
            else EventBus.Unsubscribe(handler);
        }

        private void OnQuestCompleted(QuestCompleted _) => Saves.RequestSave();
        private void OnTrainCreated(TrainCreated _) => Saves.RequestSave();
        private void OnLocomotiveReplaced(TrainLocomotiveReplaced _) => Saves.RequestSave();
        private void OnTrainRetired(TrainRetired _) => Saves.RequestSave();
        private void OnManagerLevelUp(ManagerLevelUp _) => Saves.RequestSave();
        private void OnWelfareChanged(RegionWelfareChanged _) => Saves.RequestSave();
        private void OnResearchChanged(ResearchChanged _) => Saves.RequestSave();
        private void OnStationUnlocked(StationUnlocked _) => Saves.RequestSave();
        private void OnSectorOpened(SectorOpened _) => Saves.RequestSave();
        private void OnOccurrenceAnswered(OccurrenceAnswered _) => Saves.RequestSave();

        /// <summary>
        /// Saves from before stations had a price: every station a line stops at, or that already got freight, stays open.
        /// Harmless for newer saves (a locked station can have neither).
        /// </summary>
        public void KeepUsedStationsOpen()
        {
            foreach (TrainState t in Fleet.Trains)
                if (t.route != null && t.route.stops != null)
                    foreach (string id in t.route.stops) Access.KeepOpen(id);
            foreach (StationDef s in Network.Stations)
                if (!Access.IsStationUnlocked(s) && Development.GetStationCargo(s.Id) > 0d) Access.KeepOpen(s.Id);
        }

        public void Dispose()
        {
            WatchForSaves(false);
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
