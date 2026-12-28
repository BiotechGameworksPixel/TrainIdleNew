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
            BigNumber now = ctx.Fleet.EstimateLine(train).NetPerMinute;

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
                string sub = $"Tier {TierOf(def.Set)} · {kind}";
                string fx = UiFormat.WagonEffects(def, 0);
                if (!string.IsNullOrEmpty(fx)) sub += $"\n{fx}";
                if (block != null) sub += unresearched ? "" : $"\n{block}"; // the Research button says the rest
                else
                {
                    if (FleetManager.HasLine(train)) sub += $"\n{UiFormat.Change(now, With(ctx, train, def))} on {train.name}";
                    string mats = UiFormat.Materials(ctx, def.CraftMaterials);
                    if (!string.IsNullOrEmpty(mats)) sub += $"\n{mats}";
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
            BigNumber now = ctx.Fleet.EstimateLine(train).NetPerMinute;

            right.BeginRows();
            foreach (LocomotiveDef def in locos)
            {
                if (!ShowInShop(ctx, def)) continue;
                LocomotiveDef loco = def;
                string block = ctx.Fleet.GetLocomotiveCraftBlockReason(def);
                bool affordable = ctx.Fleet.CanAffordLocomotive(def, out _);
                string slots = def.UsesCategorySlots ? $"{def.PassengerSlots} passenger + {def.CargoSlots} cargo" : $"{def.WagonSlots}";
                string sub = $"Tier {TierOf(def.Set)} {UiFormat.Words(def.Role.ToString())} · speed {def.BaseSpeed:0.#} · {UiFormat.LongestRest(ctx, def)}\nPulls {slots}";
                bool setLocked = ctx.Tech != null && !ctx.Tech.IsItemUnlocked(def);
                if (block != null && !setLocked) sub += $"\n{block}"; // the Research button says the rest
                string swapBlock = setLocked ? "locked" : ctx.Fleet.GetReplaceLocomotiveBlockReason(train, def);
                bool canSwap = swapBlock == null && affordable;
                int dropped = swapBlock == null ? ctx.Fleet.GetWagonsDroppedByLocomotive(train, def).Count : 0;
                if (swapBlock == null)
                {
                    if (FleetManager.HasLine(train))
                        sub += $"\nSwap: {UiFormat.Change(now, ctx.Fleet.EstimateLine(ctx.Fleet.SketchWithLocomotive(train, def)).NetPerMinute)} on {train.name} (at Lv.0), ${ctx.Fleet.GetLocomotiveTradeInValue(train)} back";
                    if (dropped > 0) sub += $"\nSwap sells {dropped} wagon{(dropped > 1 ? "s" : "")} that won't fit";
                }
                string mats = UiFormat.Materials(ctx, def.CraftMaterials);
                if (!setLocked && !string.IsNullOrEmpty(mats)) sub += $"\n{mats}";
                string swapKey = "swap " + def.Id;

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
                    .SetButtonB(setLocked || train.locomotiveId == def.Id ? null : IsAsking(swapKey) ? "Sure?" : "Swap", () =>
                    {
                        if (!Sure(swapKey)) return;
                        ctx.Fleet.TryReplaceLocomotive(train.id, loco, out string r);
                        Toast(r);
                        RefreshNow();
                    }, canSwap, IsAsking(swapKey) ? UiButtonStyle.Danger : UiButtonStyle.Secondary)
                    .SetState(false, setLocked);
            }
            right.EndRows("No locomotives.");
            right.HideFootersFrom(0);
        }

        /// <summary>What the line would earn with one more wagon of this model.</summary>
        private static BigNumber With(GameContext ctx, TrainState train, WagonDef wagon)
        {
            TrainState t = FleetManager.Sketch(train);
            t.wagons.Add(new WagonState { defId = wagon.Id });
            return ctx.Fleet.EstimateLine(t).NetPerMinute;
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

    }
}
