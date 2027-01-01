using System;
using System.Collections.Generic;
using System.Text;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>
    /// Passive salvage: running trains collect upgrade materials while travelling (live and offline).
    /// Things that ask for a decision are random occurrences (<see cref="OccurrenceManager"/>).
    /// </summary>
    public sealed class EncounterManager : ISimulated, IDisposable
    {
        private readonly DefinitionDatabase definitions;
        private readonly GameBalance balance;
        private readonly InventoryManager inventory;
        private readonly FleetManager fleet;

        private bool subscribed;

        // Passive salvage: running trains slowly collect upgrade materials while travelling (live and offline).
        private double salvageTravelSeconds;
        private int salvageCursor;
        private List<ResourceDef> salvageMaterials;
        private readonly Dictionary<ResourceDef, long> salvageDuringFastForward = new Dictionary<ResourceDef, long>();

        public EncounterManager(
            DefinitionDatabase definitions,
            GameBalance balance,
            InventoryManager inventory,
            FleetManager fleet)
        {
            this.definitions = definitions;
            this.balance = balance;
            this.inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
            this.fleet = fleet ?? throw new ArgumentNullException(nameof(fleet));
            SubscribeEvents();
        }

        public string LastOfflineSalvageSummary { get; private set; }

        private void SubscribeEvents()
        {
            if (subscribed) return;
            subscribed = true;
            EventBus.Subscribe<GameEvents.OfflineProgressApplied>(OnOfflineProgressApplied);
        }

        public void Dispose()
        {
            if (!subscribed) return;
            subscribed = false;
            EventBus.Unsubscribe<GameEvents.OfflineProgressApplied>(OnOfflineProgressApplied);
        }

        public void Simulate(double deltaSeconds)
        {
            if (deltaSeconds <= 0d) return;

            // Coarse steps are a fast-forward: what they find is summed up for the time-away report.
            AccumulatePassiveSalvage(deltaSeconds, coarseStep: deltaSeconds >= 2.0d);
        }

        private void AccumulatePassiveSalvage(double deltaSeconds, bool coarseStep)
        {
            int runningTrains = 0;
            for (int i = 0; i < fleet.Trains.Count; i++)
            {
                TrainState t = fleet.Trains[i];
                if (t.route != null && t.route.stops.Count >= 2) runningTrains++;
            }
            if (runningTrains == 0) return;

            if (salvageMaterials == null)
            {
                salvageMaterials = new List<ResourceDef>();
                if (definitions != null)
                    foreach (ResourceDef r in definitions.All<ResourceDef>())
                        if (r != null && r.Category == ResourceCategory.UpgradeMaterial)
                            salvageMaterials.Add(r);
            }
            if (salvageMaterials.Count == 0) return;

            double secPerRoll = balance != null ? Math.Max(10d, balance.salvageTravelSecondsPerRoll) : 90d;
            salvageTravelSeconds += deltaSeconds * runningTrains;

            while (salvageTravelSeconds >= secPerRoll)
            {
                salvageTravelSeconds -= secPerRoll;
                ResourceDef mat = salvageMaterials[salvageCursor++ % salvageMaterials.Count];
                inventory.Add(mat, 1L, countAsGathered: true);
                if (coarseStep)
                {
                    salvageDuringFastForward.TryGetValue(mat, out long cur);
                    salvageDuringFastForward[mat] = cur + 1L;
                }
            }
        }

        /// <summary>Summarises the passive salvage collected during the offline fast-forward that just finished.</summary>
        private void OnOfflineProgressApplied(GameEvents.OfflineProgressApplied e)
        {
            StringBuilder sb = new StringBuilder();
            foreach (var kv in salvageDuringFastForward)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append($"+{kv.Value} {kv.Key.DisplayName}");
            }
            salvageDuringFastForward.Clear();
            LastOfflineSalvageSummary = sb.ToString();
        }
    }
}
