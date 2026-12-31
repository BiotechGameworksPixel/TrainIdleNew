using System;
using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;

namespace TrainIdle.Game
{
    /// <summary>What happened while the player was away (game closed, or the PC asleep). Shown by the Welcome back window.</summary>
    public sealed class AwayReport
    {
        /// <summary>Shorter absences are caught up without a window.</summary>
        public const double WorthTellingSeconds = 300d;

        public OfflineProgress.Result Time { get; internal set; }
        public BigNumber Earned { get; internal set; }
        public int Trips { get; internal set; }
        public long Passengers { get; internal set; }
        public double Cargo { get; internal set; }
        public int ManagerLevelsGained { get; internal set; }
        /// <summary>New region Welfare level, 0 when it didn't change.</summary>
        public int NewWelfareLevel { get; internal set; }
        public readonly List<(ResourceDef resource, long amount)> Materials = new List<(ResourceDef, long)>();
        /// <summary>Trains that were driven too fast and broke down.</summary>
        public readonly List<string> BrokeDown = new List<string>();
        public readonly List<string> Research = new List<string>();
        public readonly List<string> NewStations = new List<string>();
        /// <summary>Occurrences whose effects ran out.</summary>
        public readonly List<string> Ended = new List<string>();
        /// <summary>Station id → its town level now, for towns that grew.</summary>
        public readonly Dictionary<string, int> Towns = new Dictionary<string, int>();

        public bool IsWorthTelling => Time.AwaySeconds >= WorthTellingSeconds;
    }

    /// <summary>A long enough absence was caught up while the game was running (the PC slept).</summary>
    public readonly struct AwayReportReady
    {
        public readonly AwayReport Report;
        public AwayReportReady(AwayReport report) { Report = report; }
    }

    /// <summary>Listens in while away time is simulated and fills an <see cref="AwayReport"/>.</summary>
    internal sealed class AwayRecorder : IDisposable
    {
        private readonly GameContext ctx;
        private readonly AwayReport report = new AwayReport();
        private readonly BigNumber earnedBefore;
        private readonly int managerBefore;
        private readonly Dictionary<string, long> storageBefore = new Dictionary<string, long>();

        public AwayRecorder(GameContext context)
        {
            ctx = context;
            earnedBefore = ctx.Wallet.LifetimeEarned;
            managerBefore = ctx.Manager.Level;
            foreach (ResourceStack s in ctx.Inventory.UniversalStacks) storageBefore[s.resourceId] = s.amount;
            EventBus.Subscribe<TrainArrived>(OnArrived);
            EventBus.Subscribe<PassengersTransported>(OnPassengers);
            EventBus.Subscribe<ResourceDelivered>(OnDelivered);
            EventBus.Subscribe<ResearchChanged>(OnResearch);
            EventBus.Subscribe<StationUnlocked>(OnStation);
            EventBus.Subscribe<TownLevelChanged>(OnTown);
            EventBus.Subscribe<TrainTrouble>(OnTrouble);
            EventBus.Subscribe<RegionWelfareChanged>(OnWelfare);
            EventBus.Subscribe<OccurrenceEnded>(OnEnded);
        }

        public void Dispose()
        {
            EventBus.Unsubscribe<TrainArrived>(OnArrived);
            EventBus.Unsubscribe<PassengersTransported>(OnPassengers);
            EventBus.Unsubscribe<ResourceDelivered>(OnDelivered);
            EventBus.Unsubscribe<ResearchChanged>(OnResearch);
            EventBus.Unsubscribe<StationUnlocked>(OnStation);
            EventBus.Unsubscribe<TownLevelChanged>(OnTown);
            EventBus.Unsubscribe<TrainTrouble>(OnTrouble);
            EventBus.Unsubscribe<RegionWelfareChanged>(OnWelfare);
            EventBus.Unsubscribe<OccurrenceEnded>(OnEnded);
        }

        public AwayReport Finish(OfflineProgress.Result time)
        {
            report.Time = time;
            report.Earned = ctx.Wallet.LifetimeEarned - earnedBefore;
            report.ManagerLevelsGained = ctx.Manager.Level - managerBefore;
            foreach (ResourceStack s in ctx.Inventory.UniversalStacks)
            {
                storageBefore.TryGetValue(s.resourceId, out long before);
                ResourceDef def = ctx.Inventory.GetResourceDef(s.resourceId);
                if (def != null && s.amount > before) report.Materials.Add((def, s.amount - before));
            }
            return report;
        }

        private void OnArrived(TrainArrived e) { if (e.Income > BigNumber.Zero) report.Trips++; }
        private void OnPassengers(PassengersTransported e) => report.Passengers += e.Count;
        private void OnDelivered(ResourceDelivered e) => report.Cargo += e.Weight;
        private void OnResearch(ResearchChanged e) { if (e.Completed) report.Research.Add(e.Title); }
        private void OnStation(StationUnlocked e) => report.NewStations.Add(ctx.Network.Name(e.StationId));
        private void OnTrouble(TrainTrouble e)
        {
            TrainState train = e.Kind == TroubleKind.BrokeDown ? ctx.Fleet.GetTrain(e.TrainId) : null;
            if (train != null) report.BrokeDown.Add(train.name);
        }
        private void OnTown(TownLevelChanged e) => report.Towns[e.StationId] = e.NewLevel;
        private void OnEnded(OccurrenceEnded e) => report.Ended.Add(e.Definition.DisplayName);
        private void OnWelfare(RegionWelfareChanged e) => report.NewWelfareLevel = e.NewWelfareLevel;
    }
}
