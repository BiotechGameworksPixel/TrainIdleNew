using System;
using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    [Serializable]
    public class ResourceStack
    {
        public string resourceId;
        public long amount;
    }

    public readonly struct InventoryChanged { }

    public readonly struct ResourceObtained
    {
        public readonly string ResourceId;
        public readonly long Amount;

        public ResourceObtained(string resourceId, long amount)
        {
            ResourceId = resourceId;
            Amount = amount;
        }
    }

    public readonly struct CargoOverloadJettisoned
    {
        public readonly int TrainId;
        public readonly string JettisonedResourceId;
        public readonly long JettisonedAmount;

        public CargoOverloadJettisoned(int trainId, string resourceId, long amount)
        {
            TrainId = trainId;
            JettisonedResourceId = resourceId;
            JettisonedAmount = amount;
        }
    }

    /// <summary>
    /// Manages global Universal Storage (accessible when trains are docked at stations),
    /// per-train cargo hold weight &amp; +5–10% overload calculations, delivery jettison on excess
    /// mid-route pickups, and material spending for crafting/upgrades/quests.
    /// </summary>
    public sealed class InventoryManager : ISaveable
    {
        [Serializable]
        private class Snapshot
        {
            public List<ResourceStack> universal = new List<ResourceStack>();
        }

        private readonly DefinitionDatabase definitions;
        private readonly List<ResourceStack> universalStacks = new List<ResourceStack>();

        public InventoryManager(DefinitionDatabase definitions)
        {
            this.definitions = definitions;
        }

        public string SaveKey => "inventory";
        public IReadOnlyList<ResourceStack> UniversalStacks => universalStacks;

        public ResourceDef GetResourceDef(string resourceId)
        {
            if (definitions == null || string.IsNullOrEmpty(resourceId)) return null;
            definitions.TryGet(resourceId, out ResourceDef def);
            return def;
        }

        // ---- Universal Storage ----

        public long GetAmount(ResourceDef def) => def != null ? GetAmount(def.Id) : 0L;

        public long GetAmount(string resourceId)
        {
            if (string.IsNullOrEmpty(resourceId)) return 0L;
            for (int i = 0; i < universalStacks.Count; i++)
            {
                if (universalStacks[i].resourceId == resourceId)
                    return universalStacks[i].amount;
            }
            return 0L;
        }

        public void Add(ResourceDef def, long amount, bool countAsGathered = false)
        {
            if (def == null || amount <= 0L) return;
            Add(def.Id, amount, countAsGathered);
        }

        public void Add(string resourceId, long amount, bool countAsGathered = false)
        {
            if (string.IsNullOrEmpty(resourceId) || amount <= 0L) return;
            AddToCargoList(universalStacks, resourceId, amount);
            if (countAsGathered)
                EventBus.Publish(new ResourceObtained(resourceId, amount));
            EventBus.Publish(new InventoryChanged());
        }

        public bool TryConsume(ResourceDef def, long amount) =>
            def != null && TryConsume(def.Id, amount);

        public bool TryConsume(string resourceId, long amount)
        {
            if (amount <= 0L) return true;
            if (GetAmount(resourceId) < amount) return false;
            RemoveFromCargoList(universalStacks, resourceId, amount);
            EventBus.Publish(new InventoryChanged());
            return true;
        }

        public bool CanAffordMaterials(IReadOnlyList<ResourceAmount> costs, out string missingSummary)
        {
            missingSummary = null;
            if (costs == null || costs.Count == 0) return true;

            for (int i = 0; i < costs.Count; i++)
            {
                ResourceAmount req = costs[i];
                if (req.resource == null || req.amount <= 0L) continue;
                long have = GetAmount(req.resource.Id);
                if (have < req.amount)
                {
                    missingSummary = $"Need {req.amount} {req.resource.DisplayName} in Universal Storage (have {have}).";
                    return false;
                }
            }
            return true;
        }

        public bool TrySpendMaterials(IReadOnlyList<ResourceAmount> costs, out string missingSummary)
        {
            if (!CanAffordMaterials(costs, out missingSummary)) return false;
            if (costs == null || costs.Count == 0) return true;

            for (int i = 0; i < costs.Count; i++)
            {
                ResourceAmount req = costs[i];
                if (req.resource == null || req.amount <= 0L) continue;
                RemoveFromCargoList(universalStacks, req.resource.Id, req.amount);
            }
            EventBus.Publish(new InventoryChanged());
            return true;
        }

        public bool CanAffordUpgradeCurveMaterials(UpgradeCostCurve curve, int level, out string missingSummary)
        {
            missingSummary = null;
            if (curve == null || curve.materials == null || curve.materials.Count == 0) return true;

            for (int i = 0; i < curve.materials.Count; i++)
            {
                ResourceAmount baseReq = curve.materials[i];
                if (baseReq.resource == null || baseReq.amount <= 0L) continue;
                long needed = curve.MaterialCostAt(baseReq, level);
                long have = GetAmount(baseReq.resource.Id);
                if (have < needed)
                {
                    missingSummary = $"Need {needed} {baseReq.resource.DisplayName} in Universal Storage (have {have}).";
                    return false;
                }
            }
            return true;
        }

        public bool TrySpendUpgradeCurveMaterials(UpgradeCostCurve curve, int level, out string missingSummary)
        {
            if (!CanAffordUpgradeCurveMaterials(curve, level, out missingSummary)) return false;
            if (curve == null || curve.materials == null || curve.materials.Count == 0) return true;

            for (int i = 0; i < curve.materials.Count; i++)
            {
                ResourceAmount baseReq = curve.materials[i];
                if (baseReq.resource == null || baseReq.amount <= 0L) continue;
                long needed = curve.MaterialCostAt(baseReq, level);
                if (needed > 0L)
                    RemoveFromCargoList(universalStacks, baseReq.resource.Id, needed);
            }
            EventBus.Publish(new InventoryChanged());
            return true;
        }

        // ---- Per-Train Cargo Weight & Overload Math ----

        public static long GetTrainCargoAmount(TrainState train, string resourceId)
        {
            if (train == null || train.cargo == null || string.IsNullOrEmpty(resourceId)) return 0L;
            for (int i = 0; i < train.cargo.Count; i++)
            {
                if (train.cargo[i].resourceId == resourceId)
                    return train.cargo[i].amount;
            }
            return 0L;
        }

        public float GetTrainTotalWeight(TrainState train)
        {
            if (train == null || train.cargo == null) return 0f;
            float total = 0f;
            for (int i = 0; i < train.cargo.Count; i++)
            {
                ResourceStack s = train.cargo[i];
                if (s.amount <= 0L) continue;
                ResourceDef def = GetResourceDef(s.resourceId);
                float unitW = def != null ? def.WeightPerUnit : 1f;
                total += s.amount * unitW;
            }
            return total;
        }

        public float GetTrainCategoryWeight(TrainState train, ResourceCategory category)
        {
            if (train == null || train.cargo == null) return 0f;
            float total = 0f;
            for (int i = 0; i < train.cargo.Count; i++)
            {
                ResourceStack s = train.cargo[i];
                if (s.amount <= 0L) continue;
                ResourceDef def = GetResourceDef(s.resourceId);
                if (def == null || def.Category != category) continue;
                total += s.amount * def.WeightPerUnit;
            }
            return total;
        }

        public float GetTrainMaterialsWeight(TrainState train) =>
            GetTrainCategoryWeight(train, ResourceCategory.UpgradeMaterial);

        public float GetTrainDeliveriesWeight(TrainState train) =>
            GetTrainCategoryWeight(train, ResourceCategory.Delivery);

        public static float GetMaxOverloadWeight(float normalCapacity, float overloadBufferRatio) =>
            Mathf.Max(0f, normalCapacity) * (1f + Mathf.Clamp(overloadBufferRatio, 0f, 0.5f));

        public bool IsTrainOverloaded(TrainState train, float normalCapacity) =>
            GetTrainTotalWeight(train) > Mathf.Max(0f, normalCapacity) + 1e-3f;

        /// <summary>
        /// Loads ground pickups or travel-event salvage into a train's cargo hold.
        /// Allows total weight up to <c>normalCapacity * (1 + overloadBufferRatio)</c>.
        /// Beyond that limit, each pickup throws out carried <see cref="ResourceCategory.Delivery"/> items
        /// equal in weight to the excess. If packed with materials alone, excess cannot fit.
        /// </summary>
        public bool TryAddPickupToTrain(
            TrainState train,
            float normalCapacity,
            float overloadBufferRatio,
            ResourceDef item,
            long amount,
            out long addedAmount,
            out long jettisonedDeliveries,
            out string feedback)
        {
            addedAmount = 0L;
            jettisonedDeliveries = 0L;

            if (train == null || item == null || amount <= 0L)
            {
                feedback = "Invalid pickup.";
                return false;
            }

            if (normalCapacity <= 0.01f)
            {
                feedback = "Attach a Cargo Wagon to carry trackside pickups!";
                return false;
            }

            float maxOverload = GetMaxOverloadWeight(normalCapacity, overloadBufferRatio);
            float unitW = item.WeightPerUnit;
            double itemValuePerWeight = item.Category == ResourceCategory.Delivery
                ? item.BaseValue / Math.Max(0.01d, unitW)
                : double.PositiveInfinity;

            string lastTossedName = "Deliveries";

            for (long u = 0; u < amount; u++)
            {
                float currentWeight = GetTrainTotalWeight(train);
                float candidateWeight = currentWeight + unitW;

                if (candidateWeight <= maxOverload + 1e-4f)
                {
                    AddToCargoList(train.cargo, item.Id, 1L);
                    addedAmount++;
                    continue;
                }

                // Candidate exceeds max overload capacity -> must throw out equal-weight carried Deliveries
                float excessToFree = candidateWeight - maxOverload;
                if (!CanFreeDeliveryWeight(train, excessToFree, itemValuePerWeight))
                    break;

                long tossedThisUnit = JettisonDeliveriesForWeight(train, excessToFree, itemValuePerWeight, out string tossedName);
                if (!string.IsNullOrEmpty(tossedName)) lastTossedName = tossedName;
                jettisonedDeliveries += tossedThisUnit;

                AddToCargoList(train.cargo, item.Id, 1L);
                addedAmount++;
            }

            if (addedAmount <= 0L)
            {
                feedback = $"{item.DisplayName} too heavy — cargo hold is packed with materials!";
                return false;
            }

            EventBus.Publish(new ResourceObtained(item.Id, addedAmount));
            EventBus.Publish(new FleetChanged(train.id));
            EventBus.Publish(new InventoryChanged());

            bool overloaded = IsTrainOverloaded(train, normalCapacity);
            if (jettisonedDeliveries > 0L)
            {
                feedback = $"+{addedAmount} {item.DisplayName} (Overload! Tossed {jettisonedDeliveries} {lastTossedName})";
            }
            else if (overloaded)
            {
                float pct = ((GetTrainTotalWeight(train) / normalCapacity) - 1f) * 100f;
                feedback = $"+{addedAmount} {item.DisplayName} (OVERLOADED +{pct:0}%)";
            }
            else
            {
                feedback = $"+{addedAmount} {item.DisplayName} loaded aboard!";
            }

            return true;
        }

        private bool CanFreeDeliveryWeight(TrainState train, float requiredWeight, double incomingValuePerWeight)
        {
            float available = 0f;
            for (int i = 0; i < train.cargo.Count; i++)
            {
                ResourceStack s = train.cargo[i];
                if (s.amount <= 0L) continue;
                ResourceDef def = GetResourceDef(s.resourceId);
                if (def == null || def.Category != ResourceCategory.Delivery) continue;

                double existingVpw = def.BaseValue / Math.Max(0.01d, def.WeightPerUnit);
                if (existingVpw + 1e-6d >= incomingValuePerWeight) continue;

                available += s.amount * def.WeightPerUnit;
                if (available + 1e-4f >= requiredWeight) return true;
            }
            return available + 1e-4f >= requiredWeight;
        }

        private long JettisonDeliveriesForWeight(
            TrainState train, float requiredWeight, double incomingValuePerWeight, out string lastTossedName)
        {
            lastTossedName = null;
            long totalTossed = 0L;
            float remaining = requiredWeight;

            while (remaining > 1e-4f)
            {
                int cheapestIndex = -1;
                double cheapestVpw = double.PositiveInfinity;
                ResourceDef cheapestDef = null;

                for (int i = 0; i < train.cargo.Count; i++)
                {
                    ResourceStack s = train.cargo[i];
                    if (s.amount <= 0L) continue;
                    ResourceDef def = GetResourceDef(s.resourceId);
                    if (def == null || def.Category != ResourceCategory.Delivery) continue;

                    double vpw = def.BaseValue / Math.Max(0.01d, def.WeightPerUnit);
                    if (vpw + 1e-6d >= incomingValuePerWeight) continue;

                    if (vpw < cheapestVpw)
                    {
                        cheapestVpw = vpw;
                        cheapestIndex = i;
                        cheapestDef = def;
                    }
                }

                if (cheapestIndex < 0 || cheapestDef == null) break;

                ResourceStack target = train.cargo[cheapestIndex];
                float unitW = cheapestDef.WeightPerUnit;
                long unitsNeeded = Math.Max(1L, (long)Math.Ceiling((remaining - 1e-4f) / unitW));
                long toDrop = Math.Min(target.amount, unitsNeeded);

                target.amount -= toDrop;
                string droppedId = target.resourceId;
                if (target.amount <= 0L)
                    train.cargo.RemoveAt(cheapestIndex);

                remaining -= toDrop * unitW;
                totalTossed += toDrop;
                lastTossedName = cheapestDef.DisplayName;
                EventBus.Publish(new CargoOverloadJettisoned(train.id, droppedId, toDrop));
            }

            return totalTossed;
        }

        // ---- Station Transfers (Docked Only) ----

        public bool TryStoreFromTrainToUniversal(
            TrainState train, string resourceId, long amount, out long transferred, out string reason)
        {
            transferred = 0L;
            if (train == null) { reason = "Train not found."; return false; }
            if (!train.docked)
            {
                reason = "Wait until docked at a station (or queue Store @ Next Stop).";
                return false;
            }

            long onTrain = GetTrainCargoAmount(train, resourceId);
            if (onTrain <= 0L || amount <= 0L)
            {
                reason = "Nothing to store.";
                return false;
            }

            transferred = Math.Min(onTrain, amount);
            RemoveFromCargoList(train.cargo, resourceId, transferred);
            AddToCargoList(universalStacks, resourceId, transferred);

            ResourceDef def = GetResourceDef(resourceId);
            reason = $"Stored {transferred}x {(def != null ? def.DisplayName : resourceId)} in Universal Storage.";
            EventBus.Publish(new InventoryChanged());
            EventBus.Publish(new FleetChanged(train.id));
            return true;
        }

        /// <param name="anywhere">Also while travelling (used when a line is retired or gets a new locomotive).</param>
        public long StoreAllMaterialsFromTrain(TrainState train, out string summary, bool anywhere = false)
        {
            if (train == null || (!train.docked && !anywhere))
            {
                summary = "Train must be docked at a station to unload into Universal Storage.";
                return 0L;
            }

            long totalMoved = 0L;
            for (int i = train.cargo.Count - 1; i >= 0; i--)
            {
                ResourceStack s = train.cargo[i];
                if (s.amount <= 0L)
                {
                    train.cargo.RemoveAt(i);
                    continue;
                }

                ResourceDef def = GetResourceDef(s.resourceId);
                if (def != null && def.Category == ResourceCategory.Delivery)
                    continue;

                AddToCargoList(universalStacks, s.resourceId, s.amount);
                totalMoved += s.amount;
                train.cargo.RemoveAt(i);
            }

            if (totalMoved > 0L)
            {
                summary = $"Unloaded {totalMoved} material(s) to Universal Storage.";
                EventBus.Publish(new InventoryChanged());
                EventBus.Publish(new FleetChanged(train.id));
            }
            else
            {
                summary = "No upgrade materials on train to store.";
            }

            return totalMoved;
        }

        public bool TryWithdrawFromUniversalToTrain(
            TrainState train, float normalCapacity, string resourceId, long amount,
            out long transferred, out string reason)
        {
            transferred = 0L;
            if (train == null) { reason = "Train not found."; return false; }
            if (!train.docked)
            {
                reason = "Can only load from Universal Storage while docked at a station.";
                return false;
            }

            long available = GetAmount(resourceId);
            if (available <= 0L || amount <= 0L)
            {
                reason = "Item not in Universal Storage.";
                return false;
            }

            ResourceDef def = GetResourceDef(resourceId);
            float unitW = def != null ? def.WeightPerUnit : 1f;
            float nonDeliveryWeight = GetTrainMaterialsWeight(train);
            float currentTotalWeight = GetTrainTotalWeight(train);

            // If withdrawing an UpgradeMaterial while docked, auto-loaded station Deliveries can yield space back to the platform
            bool canDisplaceDockedDeliveries = def == null || def.Category == ResourceCategory.UpgradeMaterial;
            float effectiveUsed = canDisplaceDockedDeliveries ? nonDeliveryWeight : currentTotalWeight;
            float freeForItem = Mathf.Max(0f, normalCapacity - effectiveUsed);
            long maxFit = (long)Math.Floor((freeForItem + 1e-4f) / unitW);

            if (maxFit <= 0L)
            {
                reason = $"Not enough cargo weight capacity ({normalCapacity:0.0} max).";
                return false;
            }

            transferred = Math.Min(Math.Min(available, amount), maxFit);
            float addedWeight = transferred * unitW;

            if (canDisplaceDockedDeliveries && currentTotalWeight + addedWeight > normalCapacity + 1e-4f)
            {
                float displaceNeeded = (currentTotalWeight + addedWeight) - normalCapacity;
                UnloadDockedDeliveriesToPlatform(train, displaceNeeded);
            }

            RemoveFromCargoList(universalStacks, resourceId, transferred);
            AddToCargoList(train.cargo, resourceId, transferred);

            reason = $"Loaded {transferred}x {(def != null ? def.DisplayName : resourceId)} onto {train.name}.";
            EventBus.Publish(new InventoryChanged());
            EventBus.Publish(new FleetChanged(train.id));
            return true;
        }

        private void UnloadDockedDeliveriesToPlatform(TrainState train, float weightToClear)
        {
            float remaining = weightToClear;
            for (int i = train.cargo.Count - 1; i >= 0 && remaining > 1e-4f; i--)
            {
                ResourceStack s = train.cargo[i];
                ResourceDef def = GetResourceDef(s.resourceId);
                if (def == null || def.Category != ResourceCategory.Delivery) continue;

                long drop = Math.Min(s.amount, Math.Max(1L, (long)Math.Ceiling((remaining - 1e-4f) / def.WeightPerUnit)));
                s.amount -= drop;
                remaining -= drop * def.WeightPerUnit;
                if (s.amount <= 0L) train.cargo.RemoveAt(i);
            }
        }

        // ---- Stack List Helpers ----

        public static void AddToCargoList(List<ResourceStack> list, string resourceId, long amount)
        {
            if (list == null || string.IsNullOrEmpty(resourceId) || amount <= 0L) return;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].resourceId == resourceId)
                {
                    list[i].amount += amount;
                    return;
                }
            }
            list.Add(new ResourceStack { resourceId = resourceId, amount = amount });
        }

        public static long RemoveFromCargoList(List<ResourceStack> list, string resourceId, long maxAmount)
        {
            if (list == null || string.IsNullOrEmpty(resourceId) || maxAmount <= 0L) return 0L;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].resourceId != resourceId) continue;
                long removed = Math.Min(list[i].amount, maxAmount);
                list[i].amount -= removed;
                if (list[i].amount <= 0L) list.RemoveAt(i);
                return removed;
            }
            return 0L;
        }

        // ---- Persistence ----

        public string Capture()
        {
            Snapshot snap = new Snapshot();
            for (int i = 0; i < universalStacks.Count; i++)
            {
                if (universalStacks[i].amount > 0L && !string.IsNullOrEmpty(universalStacks[i].resourceId))
                    snap.universal.Add(new ResourceStack
                    {
                        resourceId = universalStacks[i].resourceId,
                        amount = universalStacks[i].amount
                    });
            }
            return JsonUtility.ToJson(snap);
        }

        public void Restore(string json)
        {
            universalStacks.Clear();
            Snapshot snap = JsonUtility.FromJson<Snapshot>(json);
            if (snap?.universal != null)
            {
                for (int i = 0; i < snap.universal.Count; i++)
                {
                    ResourceStack s = snap.universal[i];
                    if (!string.IsNullOrEmpty(s.resourceId) && s.amount > 0L)
                        AddToCargoList(universalStacks, s.resourceId, s.amount);
                }
            }
            EventBus.Publish(new InventoryChanged());
        }
    }
}
