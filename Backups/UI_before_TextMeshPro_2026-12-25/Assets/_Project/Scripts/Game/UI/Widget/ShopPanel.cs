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
                if (!ShowInShop(ctx, def)) continue;
                WagonDef wagon = def;
                string block = ctx.Fleet.GetWagonAttachBlockReason(train, def);
                bool matsOk = ctx.Inventory == null || ctx.Inventory.CanAffordMaterials(def.CraftMaterials, out _);
                BigNumber price = new BigNumber(def.CraftMoney);
                bool canBuy = block == null && matsOk && ctx.Wallet.CanAfford(price);
                bool unresearched = ctx.Tech != null && !ctx.Tech.IsItemUnlocked(def);
                bool tierLocked = unresearched || (block != null && block.Contains("Needs a Tier"));

                string kind = def.Category == WagonCategory.Passenger
                    ? $"{def.Capacity:0} seats · comfort x{def.Comfort:0.0}"
                    : def.Category == WagonCategory.Special && def.Capacity <= 0f ? "special (any slot)" : $"{def.Capacity:0} cargo · {UiFormat.Care(def.Care)}";
                string mats = FormatMaterials(ctx, def.CraftMaterials);
                string sub = $"Tier {TierOf(def.Set)} · {kind}{(string.IsNullOrEmpty(mats) ? "" : $" · {mats}")}";
                if (block != null && !unresearched) sub = $"{sub} — {block}"; // the Research button says the rest
                else
                {
                    string fx = UiFormat.WagonEffects(def, 0);
                    if (!string.IsNullOrEmpty(fx)) sub = $"{sub}\n{fx}";
                }

                left.AddRow()
                    .SetIcon(def.Icon != null ? def.Icon : def.SideViewSprite)
                    .SetText(def.DisplayName, sub)
                    .SetButtonA(unresearched ? "Research ▸" : (tierLocked ? "Locked" : $"${price}"), () =>
                    {
                        if (unresearched) { Hud?.OpenResearchFor(wagon); return; }
                        Toast(ctx.Fleet.TryBuyWagon(train.id, wagon, out string r) ? $"Attached {wagon.DisplayName} to {train.name}." : r);
                        RefreshNow();
                    }, canBuy || unresearched, unresearched ? UiButtonStyle.Accent : UiButtonStyle.Primary)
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
            right.SetInfo($"Build = a NEW train line at {(buildAt != null ? buildAt.DisplayName : "the depot")}. " +
                          $"Swap = put it in front of {train.name} instead (old locomotive traded in for {ctx.Fleet.TradeInRate * 100f:0}%, wagons and route kept).");

            List<LocomotiveDef> locos = new List<LocomotiveDef>();
            if (ctx.Definitions != null) locos.AddRange(ctx.Definitions.All<LocomotiveDef>());
            locos.Sort((a, b) => TierOf(a.Set).CompareTo(TierOf(b.Set)));

            right.BeginRows();
            foreach (LocomotiveDef def in locos)
            {
                if (!ShowInShop(ctx, def)) continue;
                LocomotiveDef loco = def;
                string block = ctx.Fleet.GetLocomotiveCraftBlockReason(def);
                bool affordable = ctx.Fleet.CanAffordLocomotive(def, out _);
                string slots = def.UsesCategorySlots ? $"{def.PassengerSlots}P + {def.CargoSlots}C slots" : $"{def.WagonSlots} slots";
                string mats = FormatMaterials(ctx, def.CraftMaterials);
                string sub = $"Tier {TierOf(def.Set)} · {def.Role} · {def.BaseSpeed:0.0} u/s · {slots} · floor {def.ConditionFloor * 100f:0}%";
                if (!string.IsNullOrEmpty(mats)) sub += $" · {mats}";
                bool setLocked = ctx.Tech != null && !ctx.Tech.IsItemUnlocked(def);
                if (block != null && !setLocked) sub += $" — {block}"; // the Research button says the rest
                string swapBlock = setLocked ? "locked" : ctx.Fleet.GetReplaceLocomotiveBlockReason(train, def);
                bool canSwap = swapBlock == null && affordable;
                if (swapBlock == null)
                {
                    int dropped = ctx.Fleet.GetWagonsDroppedByLocomotive(train, def).Count;
                    sub += $" · swap: +${ctx.Fleet.GetLocomotiveTradeInValue(train)} back{(dropped > 0 ? $", sells {dropped} wagon(s)" : "")}";
                }

                right.AddRow()
                    .SetIcon(def.Icon != null ? def.Icon : def.SideViewSprite)
                    .SetText(def.DisplayName, sub)
                    .SetButtonA(setLocked ? "Research ▸" : $"${new BigNumber(def.CraftMoney)}", () =>
                    {
                        if (setLocked) { Hud?.OpenResearchFor(loco); return; }
                        bool ok = ctx.Fleet.TryCraftLocomotive(loco, buildAt != null ? buildAt.Id : null, out string r, out _);
                        Toast(r);
                        if (ok) Hud?.OpenRoutePlanner(); // give the new line a route next
                        else RefreshNow();
                    }, (block == null && affordable) || setLocked, setLocked ? UiButtonStyle.Accent : UiButtonStyle.Primary)
                    .SetButtonB(setLocked || train.locomotiveId == def.Id ? null : "Swap", () =>
                    {
                        Toast(ctx.Fleet.TryReplaceLocomotive(train.id, loco, out string r) ? r : r);
                        RefreshNow();
                    }, canSwap, UiButtonStyle.Secondary)
                    .SetState(false, setLocked);
            }
            right.EndRows("No locomotives.");
            right.HideFootersFrom(0);
        }

        private static int TierOf(TrainSetDef set) => set != null ? set.Tier : 0;

        /// <summary>Craftable models, plus the next ones you could research (so the Shop isn't the whole tree).</summary>
        private static bool ShowInShop(GameContext ctx, GameDefinition def)
        {
            TechTreeManager tech = ctx.Tech;
            if (tech == null || tech.IsItemUnlocked(def)) return true;
            TechSlot slot = tech.FindSlotForItem(def, out TechTreeDef tree);
            if (slot == null) return false;
            TechSlotState state = tech.GetSlotState(tree, slot);
            return state == TechSlotState.Available || state == TechSlotState.Researching;
        }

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
