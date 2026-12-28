using System;
using System.Collections.Generic;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>Why a train line needs the player (Phase 6 "needs attention" flags).</summary>
    [Flags]
    public enum TrainAttention
    {
        None = 0,
        /// <summary>Condition below GameBalance.wornThreshold: noticeably slower, repair it.</summary>
        Worn = 1 << 0,
        /// <summary>No route (fewer than two stops): the line earns nothing.</summary>
        NoRoute = 1 << 1,
        /// <summary>A wagon slot is free (GameBalance.attentionFreeWagonSlot).</summary>
        FreeWagonSlot = 1 << 2,
        /// <summary>Cargo above normal capacity (the +10% overload buffer is in use).</summary>
        Overloaded = 1 << 3,
        /// <summary>Upgrade materials fill a big share of the hold (GameBalance.attentionMaterialsShare): store them.</summary>
        HoldClogged = 1 << 4,
    }

    /// <summary>Evaluates <see cref="TrainAttention"/> flags for the Fleet panel, rail badge and map markers.</summary>
    public static class TrainAttentionRules
    {
        public static TrainAttention Evaluate(GameContext ctx, TrainState train) =>
            ctx != null ? Evaluate(ctx.Fleet, ctx.Inventory, ctx.Balance, train) : TrainAttention.None;

        public static TrainAttention Evaluate(FleetManager fleet, InventoryManager inventory, GameBalance bal, TrainState train)
        {
            if (fleet == null || train == null) return TrainAttention.None;
            TrainAttention flags = TrainAttention.None;

            float worn = bal != null ? bal.wornThreshold : 0.75f;
            if (train.condition < worn) flags |= TrainAttention.Worn;

            if (train.route == null || train.route.stops == null || train.route.stops.Count < 2) flags |= TrainAttention.NoRoute;

            TrainStats stats = fleet.GetStats(train);
            if ((bal == null || bal.attentionFreeWagonSlot) && train.wagons.Count < stats.WagonSlots) flags |= TrainAttention.FreeWagonSlot;

            if (inventory != null)
            {
                float capacity = Mathf.Max(0f, stats.CargoCapacity);
                float total = inventory.GetTrainTotalWeight(train);
                if (total > capacity + 1e-3f) flags |= TrainAttention.Overloaded;
                float share = bal != null ? bal.attentionMaterialsShare : 0.25f;
                if (capacity > 0f && inventory.GetTrainMaterialsWeight(train) >= capacity * share) flags |= TrainAttention.HoldClogged;
            }
            return flags;
        }

        /// <summary>Flags that should light the rail badge / map marker (free wagon slots are only a hint).</summary>
        public static bool IsUrgent(TrainAttention flags) =>
            (flags & (TrainAttention.Worn | TrainAttention.NoRoute | TrainAttention.Overloaded | TrainAttention.HoldClogged)) != 0;

        public static string Describe(TrainAttention flags)
        {
            if (flags == TrainAttention.None) return "";
            List<string> parts = new List<string>();
            if ((flags & TrainAttention.NoRoute) != 0) parts.Add("no route");
            if ((flags & TrainAttention.Worn) != 0) parts.Add("worn");
            if ((flags & TrainAttention.Overloaded) != 0) parts.Add("overloaded");
            if ((flags & TrainAttention.HoldClogged) != 0) parts.Add("materials in hold");
            if ((flags & TrainAttention.FreeWagonSlot) != 0) parts.Add("free wagon slot");
            return string.Join(", ", parts);
        }

        /// <summary>How many lines have urgent flags.</summary>
        public static int CountUrgent(GameContext ctx)
        {
            if (ctx?.Fleet == null) return 0;
            int n = 0;
            foreach (TrainState t in ctx.Fleet.Trains)
                if (IsUrgent(Evaluate(ctx, t))) n++;
            return n;
        }
    }
}
