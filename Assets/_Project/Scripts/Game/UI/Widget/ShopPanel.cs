using System.Collections.Generic;
using System.Text;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Shop (left rail): wagons for the selected train on the left (set and tier rules apply), locomotives on the
    /// right — crafting one starts a new train line.
    /// </summary>
    public sealed class ShopPanel : WidgetPanel
    {
        public override WidgetPanelId Id => WidgetPanelId.Shop;
        public override string Title => "Shop";

        protected override void Refresh(GameContext ctx, TrainState train)
        {
            RefreshWagons(ctx, train);
            RefreshLocomotives(ctx, train);
        }

        private void RefreshWagons(GameContext ctx, TrainState train)
        {
            if (left == null) return;
            TrainStats stats = ctx.Fleet.GetStats(train);
            LocomotiveDef loco = ctx.Fleet.GetLocomotive(train);
            left.SetHeader($"Wagons for {train.name}");
            left.ShowBar(false);
            string slots = stats.UsesCategorySlots
                ? $"passenger {ctx.Fleet.CountWagons(train, WagonCategory.Passenger)}/{stats.PassengerSlots}, cargo {ctx.Fleet.CountWagons(train, WagonCategory.Cargo)}/{stats.CargoSlots}"
                : $"{train.wagons.Count}/{stats.WagonSlots} slots";
            int locoTier = loco != null && loco.Set != null ? loco.Set.Tier : 0;
            left.SetInfo($"{(loco != null ? loco.DisplayName : "Locomotive")} (Tier {locoTier}) pulls wagons up to Tier {locoTier} · {slots}.");

            List<WagonDef> wagons = new List<WagonDef>();
            if (ctx.Definitions != null) wagons.AddRange(ctx.Definitions.All<WagonDef>());
            wagons.Sort((a, b) => TierOf(a.Set).CompareTo(TierOf(b.Set)));

            left.BeginRows();
            foreach (WagonDef def in wagons)
            {
                WagonDef wagon = def;
                string block = ctx.Fleet.GetWagonAttachBlockReason(train, def);
                bool matsOk = ctx.Inventory == null || ctx.Inventory.CanAffordMaterials(def.CraftMaterials, out _);
                BigNumber price = new BigNumber(def.CraftMoney);
                bool canBuy = block == null && matsOk && ctx.Wallet.CanAfford(price);
                bool tierLocked = block != null && (block.Contains("locked") || block.Contains("Needs a Tier"));

                string kind = def.Category == WagonCategory.Passenger
                    ? $"{def.Capacity:0} seats · comfort x{def.Comfort:0.0}"
                    : $"{def.Capacity:0} cargo";
                string mats = FormatMaterials(ctx, def.CraftMaterials);
                string sub = $"Tier {TierOf(def.Set)} · {kind}{(string.IsNullOrEmpty(mats) ? "" : $" · {mats}")}";
                if (block != null) sub = $"{sub} — {block}";

                left.AddRow()
                    .SetIcon(def.Icon != null ? def.Icon : def.SideViewSprite)
                    .SetText(def.DisplayName, sub)
                    .SetButtonA(tierLocked ? "Locked" : $"${price}", () =>
                    {
                        Toast(ctx.Fleet.TryBuyWagon(train.id, wagon, out string r) ? $"Attached {wagon.DisplayName} to {train.name}." : r);
                        RefreshNow();
                    }, canBuy)
                    .SetState(false, tierLocked || !matsOk);
            }
            left.EndRows("No wagons for sale.");
            left.HideFootersFrom(0);
        }

        private void RefreshLocomotives(GameContext ctx, TrainState train)
        {
            if (right == null) return;
            StationDef buildAt = ctx.Fleet.GetCurrentStation(train);
            if (buildAt == null && ctx.Balance != null) buildAt = ctx.Balance.starterRouteFrom;
            right.SetHeader($"Locomotives  ·  lines {ctx.Fleet.Trains.Count}/{ctx.Fleet.MaxTrains}");
            right.ShowBar(false);
            right.SetInfo($"Each locomotive starts a NEW train line, built at {(buildAt != null ? buildAt.DisplayName : "the depot")}. A new tier's locomotive unlocks that tier's wagons.");

            List<LocomotiveDef> locos = new List<LocomotiveDef>();
            if (ctx.Definitions != null) locos.AddRange(ctx.Definitions.All<LocomotiveDef>());
            locos.Sort((a, b) => TierOf(a.Set).CompareTo(TierOf(b.Set)));

            right.BeginRows();
            foreach (LocomotiveDef def in locos)
            {
                LocomotiveDef loco = def;
                string block = ctx.Fleet.GetLocomotiveCraftBlockReason(def);
                bool affordable = ctx.Fleet.CanAffordLocomotive(def, out _);
                string slots = def.UsesCategorySlots ? $"{def.PassengerSlots}P + {def.CargoSlots}C slots" : $"{def.WagonSlots} slots";
                string mats = FormatMaterials(ctx, def.CraftMaterials);
                string sub = $"Tier {TierOf(def.Set)} · {def.Role} · {def.BaseSpeed:0.0} u/s · {slots} · floor {def.ConditionFloor * 100f:0}%";
                if (!string.IsNullOrEmpty(mats)) sub += $" · {mats}";
                if (block != null) sub += $" — {block}";
                bool setLocked = ctx.Tech != null && !ctx.Tech.IsSetUnlocked(def.Set);

                right.AddRow()
                    .SetIcon(def.Icon != null ? def.Icon : def.SideViewSprite)
                    .SetText(def.DisplayName, sub)
                    .SetButtonA(setLocked ? "Locked" : $"${new BigNumber(def.CraftMoney)}", () =>
                    {
                        bool ok = ctx.Fleet.TryCraftLocomotive(loco, buildAt != null ? buildAt.Id : null, out string r, out _);
                        Toast(r);
                        if (ok) Hud?.OpenPanel(WidgetPanelId.Route); // give the new line a route next
                        else RefreshNow();
                    }, block == null && affordable, UiButtonStyle.Accent)
                    .SetState(false, setLocked);
            }
            right.EndRows("No locomotives.");
            right.HideFootersFrom(0);
        }

        private static int TierOf(TrainSetDef set) => set != null ? set.Tier : 0;

        private static string FormatMaterials(GameContext ctx, IReadOnlyList<ResourceAmount> list)
        {
            if (list == null || list.Count == 0) return "";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < list.Count; i++)
            {
                ResourceAmount m = list[i];
                if (m.resource == null) continue;
                if (sb.Length > 0) sb.Append(", ");
                long have = ctx.Inventory != null ? ctx.Inventory.GetAmount(m.resource) : 0L;
                sb.Append($"{m.amount} {m.resource.DisplayName} ({have})");
            }
            return sb.ToString();
        }
    }
}
