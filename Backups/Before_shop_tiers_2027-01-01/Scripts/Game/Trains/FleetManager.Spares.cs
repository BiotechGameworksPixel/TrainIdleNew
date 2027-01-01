using System;
using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;

namespace TrainIdle.Game
{
    /// <summary>A locomotive the player owns that pulls no train.</summary>
    [Serializable]
    public class SpareLocomotive
    {
        public string defId;
        public int level;
        /// <summary>Levels nobody paid for on this one, or that moved on to another: never refunded.</summary>
        public int inheritedLevels;
        /// <summary>Levels that already counted once for a newer locomotive.</summary>
        public int handedOn;
        public double condition = 1d;
        public double overhaulDistance;
        /// <summary>Bought and never on a train: it still takes over part of the levels of the one it replaces.</summary>
        public bool unused;
    }

    /// <summary>
    /// Spares: locomotives and wagons that are on no train (the Inventory lists them). A locomotive that is replaced and a
    /// wagon that is taken off or doesn't fit any more come here with their level, and can go on a train again or be sold.
    /// Nothing happens to them over time.
    /// </summary>
    public sealed partial class FleetManager
    {
        private readonly List<SpareLocomotive> spareLocomotives = new List<SpareLocomotive>();
        private readonly List<WagonState> spareWagons = new List<WagonState>();

        public IReadOnlyList<SpareLocomotive> SpareLocomotives => spareLocomotives;
        public IReadOnlyList<WagonState> SpareWagons => spareWagons;

        public LocomotiveDef GetLocomotive(SpareLocomotive spare) =>
            spare != null && definitions != null && !string.IsNullOrEmpty(spare.defId) && definitions.TryGet(spare.defId, out LocomotiveDef d) ? d : null;

        public WagonDef GetWagon(WagonState wagon) =>
            wagon != null && definitions != null && !string.IsNullOrEmpty(wagon.defId) && definitions.TryGet(wagon.defId, out WagonDef d) ? d : null;

        public int GetLocomotiveMaxLevel(LocomotiveDef loco) => loco != null ? GetUpgradeLimit(loco) : 0;

        /// <summary>The spare of this model with the highest level, or null.</summary>
        public SpareLocomotive FindSpare(LocomotiveDef model)
        {
            SpareLocomotive best = null;
            if (model == null) return null;
            foreach (SpareLocomotive s in spareLocomotives)
                if (s.defId == model.Id && (best == null || s.level > best.level)) best = s;
            return best;
        }

        // ---- Locomotives

        /// <summary>Why this spare can't pull the train, or null. What it takes to build one doesn't matter any more.</summary>
        public string GetUseSpareBlockReason(TrainState train, SpareLocomotive spare)
        {
            LocomotiveDef loco = GetLocomotive(spare);
            return train == null || loco == null ? "Unknown train or locomotive." : GetRouteBlockReason(train, loco);
        }

        /// <summary>Puts a spare in front of a train. The one that pulled it becomes a spare, and so do wagons that don't fit.</summary>
        public bool TryUseSpare(int trainId, SpareLocomotive spare, out string reason)
        {
            TrainState train = GetTrain(trainId);
            reason = GetUseSpareBlockReason(train, spare);
            if (reason != null) return false;
            if (!spareLocomotives.Remove(spare)) { reason = "It isn't in the Inventory."; return false; }
            reason = PutInFront(train, spare);
            return true;
        }

        /// <summary>Starts a new train line with a spare.</summary>
        public bool TryStartLine(SpareLocomotive spare, string stationId, out string reason, out TrainState created)
        {
            created = null;
            LocomotiveDef loco = GetLocomotive(spare);
            if (loco == null || !spareLocomotives.Contains(spare)) { reason = "It isn't in the Inventory."; return false; }
            if (trains.Count >= MaxTrains) { reason = $"No free train line ({trains.Count}/{MaxTrains})."; return false; }
            StationDef station = StartStation(stationId);
            if (station == null) { reason = "No station to start at."; return false; }

            spareLocomotives.Remove(spare);
            created = AddLine(spare, station);
            reason = $"{loco.DisplayName} waits at {station.DisplayName}. {created.name} needs wagons and a route.";
            return true;
        }

        /// <summary>Buys a locomotive for later, for when every train line is taken.</summary>
        public bool TryBuySpare(LocomotiveDef loco, out string reason)
        {
            reason = GetBuildBlockReason(loco);
            if (reason != null) return false;
            if (!CanAffordLocomotive(loco, out reason)) return false;
            wallet.TrySpend(GetBuildPrice(loco));
            inventory?.TrySpendMaterials(loco.CraftMaterials, out _);
            spareLocomotives.Add(NewLocomotive(loco));
            reason = $"{loco.DisplayName} is in your Inventory.";
            EventBus.Publish(new FleetChanged(0));
            return true;
        }

        private static SpareLocomotive NewLocomotive(LocomotiveDef loco) => new SpareLocomotive { defId = loco.Id, unused = true };

        /// <summary>The locomotive of a train as a spare. <paramref name="handsOn"/>: part of its levels moved on to the next one.</summary>
        private SpareLocomotive TakeOut(TrainState train, bool handsOn) => new SpareLocomotive
        {
            defId = train.locomotiveId,
            level = train.locomotiveLevel,
            inheritedLevels = handsOn ? UnpaidAfterSwap(train) : train.inheritedLevels,
            handedOn = handsOn ? train.locomotiveLevel : train.locomotiveHandedOn,
            condition = train.condition,
            overhaulDistance = train.overhaulDistanceRemaining
        };

        private string PutInFront(TrainState train, SpareLocomotive next)
        {
            LocomotiveDef loco = GetLocomotive(next);
            string oldId = train.locomotiveId;
            LocomotiveDef old = GetLocomotive(train);
            List<int> drop = GetWagonsDroppedByLocomotive(train, loco);
            int level = GetLevelOnTrain(train, loco, next);

            if (inventory != null && train.cargo != null && train.cargo.Count > 0) inventory.StoreAllMaterialsFromTrain(train, out _, anywhere: true);

            double preservedPos = CaptureCurrentSegmentPosition(train);
            foreach (int i in drop) spareWagons.Add(train.wagons[i]);
            for (int k = drop.Count - 1; k >= 0; k--) train.wagons.RemoveAt(drop[k]);
            if (old != null) spareLocomotives.Add(TakeOut(train, next.unused));

            train.locomotiveId = next.defId;
            train.locomotiveLevel = level;
            train.inheritedLevels = next.unused ? level : next.inheritedLevels;
            train.locomotiveHandedOn = next.handedOn;
            EndRest(train);
            train.condition = next.condition; // as worn as it was left
            train.overhaulDistanceRemaining = next.overhaulDistance;
            ResyncSegmentForNewSpeed(train, preservedPos);
            TrimCargoAfterCapacityDrop(train);
            if (train.docked) RestockTrainDeliveriesAtStation(train, GetCurrentStation(train));

            EventBus.Publish(new TrainLocomotiveReplaced(train.id, oldId, loco.Id));
            EventBus.Publish(new FleetChanged(train.id));
            string kept = old == null ? "" : $" {old.DisplayName}{(drop.Count > 0 ? $" and {drop.Count} wagon{(drop.Count > 1 ? "s" : "")}" : "")} went to the Inventory.";
            return $"{loco.DisplayName} now pulls {train.name}!{kept}";
        }

        /// <summary>Level a locomotive has in front of this train: a new one takes over part of the old one's, a used one keeps its own.</summary>
        private int GetLevelOnTrain(TrainState train, LocomotiveDef loco, SpareLocomotive spare) =>
            spare == null || spare.unused ? GetLevelAfterSwap(train, loco) : spare.level;

        /// <summary>Money for a spare: <see cref="TradeInRate"/> of its build price and of the levels paid for on it.</summary>
        public BigNumber GetSellValue(SpareLocomotive spare)
        {
            LocomotiveDef loco = GetLocomotive(spare);
            if (loco == null) return BigNumber.Zero;
            BigNumber total = GetBuildPrice(loco);
            for (int lv = spare.inheritedLevels; lv < spare.level; lv++) total += GetLevelPrice(loco, lv);
            return total * new BigNumber(TradeInRate);
        }

        public bool TrySellSpare(SpareLocomotive spare)
        {
            BigNumber value = GetSellValue(spare);
            if (!spareLocomotives.Remove(spare)) return false;
            if (!value.IsZero) wallet.Add(value);
            EventBus.Publish(new FleetChanged(0));
            return true;
        }

        // ---- Wagons

        /// <summary>Takes a wagon off a train and keeps it.</summary>
        public bool TryTakeOffWagon(int trainId, int wagonIndex, out string reason)
        {
            if (!TryDetachWagon(trainId, wagonIndex, out WagonState wagon, out reason)) return false;
            spareWagons.Add(wagon);
            EventBus.Publish(new FleetChanged(trainId));
            return true;
        }

        /// <summary>Puts a spare wagon on a train, with its level.</summary>
        public bool TryUseSpare(int trainId, WagonState spare, out string reason)
        {
            TrainState train = GetTrain(trainId);
            WagonDef def = GetWagon(spare);
            reason = GetWagonFitBlockReason(train, def);
            if (reason != null) return false;
            if (!spareWagons.Remove(spare)) { reason = "It isn't in the Inventory."; return false; }
            AttachWagon(train, def, spare);
            return true;
        }

        public bool TrySellSpare(WagonState spare)
        {
            if (!spareWagons.Remove(spare)) return false;
            BigNumber value = GetWagonSellRefund(GetWagon(spare));
            if (!value.IsZero) wallet.Add(value);
            EventBus.Publish(new FleetChanged(0));
            return true;
        }

        // ---- Saves (older ones have no spares)

        private void RestoreSpares(Snapshot snap)
        {
            spareLocomotives.Clear();
            spareWagons.Clear();
            if (snap == null) return;
            if (snap.spareLocomotives != null)
                foreach (SpareLocomotive s in snap.spareLocomotives)
                {
                    if (s == null || string.IsNullOrEmpty(s.defId)) continue;
                    s.condition = Math.Clamp(s.condition, 0d, 1d);
                    spareLocomotives.Add(s);
                }
            if (snap.spareWagons != null)
                foreach (WagonState w in snap.spareWagons)
                    if (w != null && !string.IsNullOrEmpty(w.defId)) spareWagons.Add(w);
        }
    }
}
