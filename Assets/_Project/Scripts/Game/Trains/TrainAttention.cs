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
        /// <summary>The line is so long that the locomotive is worn out before it gets to rest: a hint, it still earns.</summary>
        LineTooLong = 1 << 0,
        /// <summary>No route (fewer than two stops): the line earns nothing.</summary>
        NoRoute = 1 << 1,
        /// <summary>A wagon slot is free (GameBalance.attentionFreeWagonSlot).</summary>
        FreeWagonSlot = 1 << 2,
        /// <summary>Cargo above normal capacity (the +10% overload buffer is in use).</summary>
        Overloaded = 1 << 3,
        /// <summary>Upgrade materials fill a big share of the hold (GameBalance.attentionMaterialsShare): store them.</summary>
        HoldClogged = 1 << 4,
        /// <summary>Driven so fast that it breaks down soon.</summary>
        RunningHot = 1 << 5,
        /// <summary>Driven so slowly that passengers and freight pay less.</summary>
        TooSlow = 1 << 6,
        /// <summary>Broke down and goes back to the start of its line: nothing to do, it starts again by itself.</summary>
        BrokenDown = 1 << 7,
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

            if (!FleetManager.HasLine(train)) flags |= TrainAttention.NoRoute;
            else if (fleet.EstimateLine(train).WornOut) flags |= TrainAttention.LineTooLong;

            if (train.brokenDown) flags |= TrainAttention.BrokenDown;
            else if (train.engineHeat >= FleetManager.HotWarning && fleet.LeverSpeed(train.speedLever) > (bal != null ? bal.hotAboveSpeed : 1.25f)) flags |= TrainAttention.RunningHot;
            else if (fleet.GetBoredom(train) > 0d && fleet.LeverSpeed(train.speedLever) < (bal != null ? bal.slowBelowSpeed : 0.75f)) flags |= TrainAttention.TooSlow;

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
            (flags & (TrainAttention.NoRoute | TrainAttention.Overloaded | TrainAttention.HoldClogged | TrainAttention.RunningHot | TrainAttention.TooSlow)) != 0;

        /// <summary>The player can do something about it. Not for a breakdown alone: the train starts again by itself.</summary>
        public static bool NeedsPlayer(TrainAttention flags) => (flags & ~TrainAttention.BrokenDown) != 0;

        public static string Describe(TrainAttention flags)
        {
            if (flags == TrainAttention.None) return "";
            List<string> parts = new List<string>();
            if ((flags & TrainAttention.NoRoute) != 0) parts.Add("no route");
            if ((flags & TrainAttention.BrokenDown) != 0) parts.Add("broke down");
            if ((flags & TrainAttention.RunningHot) != 0) parts.Add("runs hot");
            if ((flags & TrainAttention.TooSlow) != 0) parts.Add("too slow");
            if ((flags & TrainAttention.LineTooLong) != 0) parts.Add("route too long");
            if ((flags & TrainAttention.Overloaded) != 0) parts.Add("overloaded");
            if ((flags & TrainAttention.HoldClogged) != 0) parts.Add("hold is full");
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
