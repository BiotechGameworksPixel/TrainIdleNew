using System;
using System.Collections.Generic;
using System.Text;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    public readonly struct ActiveGroundPickup
    {
        public readonly ResourceDef Resource;
        public readonly long Amount;
        public readonly float RemainingSeconds;
        public readonly float TotalSeconds;

        public bool IsActive => Resource != null && Amount > 0L && RemainingSeconds > 0f;

        /// <summary>1.0 at spawn (right edge of strip) scrolling smoothly to 0.0 (left edge).</summary>
        public float NormalizedScrollX => TotalSeconds > 0.01f
            ? Mathf.Clamp01(RemainingSeconds / TotalSeconds)
            : 0.5f;

        public ActiveGroundPickup(ResourceDef resource, long amount, float remainingSeconds, float totalSeconds)
        {
            Resource = resource;
            Amount = amount;
            RemainingSeconds = remainingSeconds;
            TotalSeconds = totalSeconds;
        }
    }

    public readonly struct ActiveTravelEvent
    {
        public readonly TravelEventDef Definition;
        public readonly float RemainingSeconds;
        public readonly float TotalSeconds;

        public bool IsActive => Definition != null && RemainingSeconds > 0f;

        public ActiveTravelEvent(TravelEventDef definition, float remainingSeconds, float totalSeconds)
        {
            Definition = definition;
            RemainingSeconds = remainingSeconds;
            TotalSeconds = totalSeconds;
        }
    }

    public readonly struct GroundPickupCollected
    {
        public readonly ResourceDef Resource;
        public readonly long AddedAmount;
        public readonly long JettisonedDeliveries;
        public readonly string Summary;

        public GroundPickupCollected(ResourceDef resource, long added, long jettisoned, string summary)
        {
            Resource = resource;
            AddedAmount = added;
            JettisonedDeliveries = jettisoned;
            Summary = summary;
        }
    }

    public readonly struct TravelEventChanged { }

    /// <summary>
    /// Spawns clickable trackside ground pickups along the bottom train strip and random 2-choice
    /// <see cref="TravelEventDef"/> encounters while trains are moving, plus passive salvage that running trains collect while travelling (live and offline).
    /// Designed for an AFK desktop widget: trains never freeze when an event appears, and unclicked
    /// events safely auto-resolve Choice B upon expiry.
    /// </summary>
    public sealed class EncounterManager : ISimulated, IDisposable
    {
        private readonly DefinitionDatabase definitions;
        private readonly GameBalance balance;
        private readonly Wallet wallet;
        private readonly InventoryManager inventory;
        private readonly FleetManager fleet;
        private readonly System.Random rng;

        private ActiveGroundPickup currentPickup;
        private ActiveTravelEvent currentEvent;
        private double pickupSpawnTimer;
        private double eventSpawnTimer;
        private bool subscribed;

        // Passive salvage: running trains slowly collect upgrade materials while travelling (live and offline).
        private double salvageTravelSeconds;
        private int salvageCursor;
        private List<ResourceDef> salvageMaterials;
        private readonly Dictionary<ResourceDef, long> salvageDuringFastForward = new Dictionary<ResourceDef, long>();

        public EncounterManager(
            DefinitionDatabase definitions,
            GameBalance balance,
            Wallet wallet,
            InventoryManager inventory,
            FleetManager fleet,
            int? seed = null)
        {
            this.definitions = definitions;
            this.balance = balance;
            this.wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            this.inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
            this.fleet = fleet ?? throw new ArgumentNullException(nameof(fleet));
            rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();

            // Spawn the very first trackside pickup fairly quickly so players see it right away!
            pickupSpawnTimer = Math.Min(4.5d, GetPickupInterval() * 0.45d);
            eventSpawnTimer = GetEventInterval() * 0.65d;

            SubscribeEvents();
        }

        public ActiveGroundPickup CurrentPickup => currentPickup;
        public ActiveTravelEvent CurrentEvent => currentEvent;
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

        private float GetPickupInterval() => balance != null ? Mathf.Max(3f, balance.groundPickupIntervalSeconds) : 11f;
        private float GetPickupLifetime() => balance != null ? Mathf.Max(4f, balance.groundPickupLifetimeSeconds) : 16f;
        private float GetEventInterval() => balance != null ? Mathf.Max(8f, balance.travelEventIntervalSeconds) : 28f;
        private float GetEventExpiry() => balance != null ? Mathf.Max(8f, balance.travelEventExpirySeconds) : 35f;
        private float GetOverloadRatio() => balance != null ? Mathf.Clamp(balance.overloadBufferRatio, 0f, 0.25f) : 0.10f;

        public void Simulate(double deltaSeconds)
        {
            if (deltaSeconds <= 0d) return;

            bool coarseStep = deltaSeconds >= 2.0d;
            AccumulatePassiveSalvage(deltaSeconds, coarseStep);

            // Skip ephemeral UI encounter spawning during coarse FastForward / offline steps
            if (coarseStep) return;

            TrainState movingTrain = FindMovingTrain();
            bool anyMoving = movingTrain != null;

            // 1. Trackside Ground Pickup timer
            if (currentPickup.IsActive)
            {
                // Scroll faster while moving, hold steady briefly if docked right as you reach a station
                float drain = anyMoving ? (float)deltaSeconds : (float)deltaSeconds * 0.35f;
                float nextRem = currentPickup.RemainingSeconds - drain;
                currentPickup = nextRem > 0f
                    ? new ActiveGroundPickup(currentPickup.Resource, currentPickup.Amount, nextRem, currentPickup.TotalSeconds)
                    : default;
            }
            else if (anyMoving)
            {
                pickupSpawnTimer -= deltaSeconds;
                if (pickupSpawnTimer <= 0d)
                {
                    SpawnRandomGroundPickup();
                    pickupSpawnTimer = GetPickupInterval();
                }
            }

            // 2. Random Travel Event timer
            if (currentEvent.IsActive)
            {
                float nextRem = currentEvent.RemainingSeconds - (float)deltaSeconds;
                if (nextRem > 0f)
                {
                    currentEvent = new ActiveTravelEvent(currentEvent.Definition, nextRem, currentEvent.TotalSeconds);
                }
                else
                {
                    // AFK safe auto-resolve (Choice B)
                    TrainState target = movingTrain ?? (fleet.Trains.Count > 0 ? fleet.Trains[0] : null);
                    if (target != null)
                        TryResolveTravelEvent(target.id, chooseOptionA: false, out _);
                    else
                    {
                        currentEvent = default;
                        EventBus.Publish(new TravelEventChanged());
                    }
                }
            }
            else if (anyMoving)
            {
                eventSpawnTimer -= deltaSeconds;
                if (eventSpawnTimer <= 0d)
                {
                    SpawnRandomTravelEvent();
                    eventSpawnTimer = GetEventInterval();
                }
            }
        }

        private TrainState FindMovingTrain()
        {
            for (int i = 0; i < fleet.Trains.Count; i++)
            {
                TrainState t = fleet.Trains[i];
                if (!t.docked && t.route != null && t.route.stops.Count >= 2)
                    return t;
            }
            return null;
        }

        public void ForceSpawnGroundPickup(ResourceDef resource, long amount)
        {
            if (resource == null || amount <= 0L) return;
            float life = GetPickupLifetime();
            currentPickup = new ActiveGroundPickup(resource, amount, life, life);
        }

        public void ForceSpawnTravelEvent(TravelEventDef eventDef)
        {
            if (eventDef == null) return;
            float exp = GetEventExpiry();
            currentEvent = new ActiveTravelEvent(eventDef, exp, exp);
            EventBus.Publish(new TravelEventChanged());
        }

        private void SpawnRandomGroundPickup()
        {
            if (definitions == null) return;

            List<ResourceDef> materials = new List<ResourceDef>();
            List<ResourceDef> deliveries = new List<ResourceDef>();
            foreach (ResourceDef r in definitions.All<ResourceDef>())
            {
                if (r == null) continue;
                if (r.Category == ResourceCategory.UpgradeMaterial) materials.Add(r);
                else deliveries.Add(r);
            }

            ResourceDef chosen = null;
            long amount = 1L;

            if (materials.Count > 0 && (deliveries.Count == 0 || rng.NextDouble() < 0.78d))
            {
                chosen = materials[rng.Next(materials.Count)];
                amount = chosen.WeightPerUnit <= 1.2f ? rng.Next(1, 3) : 1L;
            }
            else if (deliveries.Count > 0)
            {
                chosen = deliveries[rng.Next(deliveries.Count)];
                amount = rng.Next(1, 3);
            }

            if (chosen != null)
                ForceSpawnGroundPickup(chosen, amount);
        }

        private void SpawnRandomTravelEvent()
        {
            if (definitions == null) return;

            List<TravelEventDef> pool = new List<TravelEventDef>();
            float totalWeight = 0f;
            foreach (TravelEventDef ev in definitions.All<TravelEventDef>())
            {
                if (ev == null || ev.SelectionWeight <= 0f) continue;
                pool.Add(ev);
                totalWeight += ev.SelectionWeight;
            }

            if (pool.Count == 0 || totalWeight <= 0f) return;

            float roll = (float)(rng.NextDouble() * totalWeight);
            TravelEventDef picked = pool[pool.Count - 1];
            float cursor = 0f;
            for (int i = 0; i < pool.Count; i++)
            {
                cursor += pool[i].SelectionWeight;
                if (roll <= cursor)
                {
                    picked = pool[i];
                    break;
                }
            }

            ForceSpawnTravelEvent(picked);
        }

        public bool TryCollectGroundPickup(int trainId, out string summary)
        {
            if (!currentPickup.IsActive)
            {
                summary = "That trackside crate already rolled past!";
                return false;
            }

            TrainState train = fleet.GetTrain(trainId);
            if (train == null)
            {
                summary = "Train not found.";
                return false;
            }

            ActiveGroundPickup pickup = currentPickup;
            float normalCap = Mathf.Max(0f, fleet.GetStats(train).CargoCapacity);

            if (!inventory.TryAddPickupToTrain(
                    train, normalCap, GetOverloadRatio(), pickup.Resource, pickup.Amount,
                    out long added, out long jettisoned, out summary))
            {
                return false;
            }

            currentPickup = default;
            pickupSpawnTimer = GetPickupInterval();
            EventBus.Publish(new GroundPickupCollected(pickup.Resource, added, jettisoned, summary));
            return true;
        }

        public bool TryResolveTravelEvent(int trainId, bool chooseOptionA, out string summary)
        {
            if (!currentEvent.IsActive)
            {
                summary = "No active travel encounter.";
                return false;
            }

            TrainState train = fleet.GetTrain(trainId);
            if (train == null)
            {
                summary = "Train not found.";
                return false;
            }

            TravelEventDef ev = currentEvent.Definition;

            if (chooseOptionA)
            {
                if (ev.ChoiceAMoneyCost > 0d)
                {
                    BigNumber fee = new BigNumber(ev.ChoiceAMoneyCost);
                    if (!wallet.TrySpend(fee))
                    {
                        summary = $"Need ${fee} for '{ev.ChoiceALabel}'.";
                        return false;
                    }
                }

                if (ev.ChoiceAConditionCost > 0f)
                {
                    // Event wear respects the locomotive's Condition Floor, like normal wear.
                    double floor = Math.Min(train.condition, fleet.GetConditionFloor(train));
                    train.condition = Math.Max(floor, train.condition - ev.ChoiceAConditionCost);
                }
            }

            double moneyReward = chooseOptionA ? ev.ChoiceAMoneyReward : ev.ChoiceBMoneyReward;
            IReadOnlyList<ResourceAmount> cargoRewards = chooseOptionA ? ev.ChoiceACargoRewards : ev.ChoiceBCargoRewards;
            string baseText = chooseOptionA ? ev.ChoiceAResultText : ev.ChoiceBResultText;

            StringBuilder sb = new StringBuilder();
            if (!string.IsNullOrEmpty(baseText)) sb.Append(baseText);

            if (moneyReward > 0d)
            {
                BigNumber cash = new BigNumber(moneyReward);
                wallet.Add(cash);
                if (sb.Length > 0) sb.Append("  ");
                sb.Append($"+${cash}");
            }

            if (cargoRewards != null && cargoRewards.Count > 0)
            {
                float normalCap = Mathf.Max(0f, fleet.GetStats(train).CargoCapacity);
                float ovRatio = GetOverloadRatio();

                for (int i = 0; i < cargoRewards.Count; i++)
                {
                    ResourceAmount r = cargoRewards[i];
                    if (r.resource == null || r.amount <= 0L) continue;
                    inventory.TryAddPickupToTrain(train, normalCap, ovRatio, r.resource, r.amount,
                        out _, out _, out string itemNote);
                    if (!string.IsNullOrEmpty(itemNote))
                    {
                        if (sb.Length > 0) sb.Append("  ");
                        sb.Append(itemNote);
                    }
                }
            }

            currentEvent = default;
            eventSpawnTimer = GetEventInterval();
            summary = sb.ToString();
            EventBus.Publish(new TravelEventChanged());
            EventBus.Publish(new FleetChanged(train.id));
            return true;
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
