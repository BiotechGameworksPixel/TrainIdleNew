using System.Collections.Generic;
using System.Text;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Train &amp; Tech Tree (train rail button 2), one merged tab:
    /// - Left: the tier's tech tree, one branch at a time (Locomotive / Passenger / Cargo). Each branch starts with
    ///   the level upgrades of that part of the selected train, followed by the branch's tech nodes.
    ///   The 4th footer button switches between the trees of unlocked tiers.
    /// - Right: the selected train — stats, condition, maintenance (repair, check-up, auto-repair) and wagons (sell).
    /// </summary>
    public sealed class TrainPanel : WidgetPanel
    {
        private TechBranch branch = TechBranch.Locomotive;
        private TrainSetDef viewedSet;
        private int lastTrainId = -1;

        public override WidgetPanelId Id => WidgetPanelId.Train;
        public override string Title => "Train & Tech Tree";

        protected override void Refresh(GameContext ctx, TrainState train)
        {
            if (train == null) return;
            LocomotiveDef loco = ctx.Fleet.GetLocomotive(train);
            if (train.id != lastTrainId || viewedSet == null)
            {
                lastTrainId = train.id;
                viewedSet = loco != null ? loco.Set : null;
            }

            RefreshTree(ctx, train, loco);
            RefreshTrain(ctx, train, loco);
        }

        // ------------------------------------------------------------ Left: levels + tech tree

        private void RefreshTree(GameContext ctx, TrainState train, LocomotiveDef loco)
        {
            if (left == null) return;
            TechTreeManager tech = ctx.Tech;
            TechTreeDef tree = tech != null ? tech.GetTree(viewedSet) : null;
            string setName = viewedSet != null ? viewedSet.DisplayName : "Starter Set";
            int tier = viewedSet != null ? viewedSet.Tier : 0;

            left.SetHeader($"Tier {tier} · {setName} — {BranchName(branch)}");
            left.ShowBar(false);
            left.SetInfo(tree == null
                ? "No tech tree for this tier yet (create one under Data/TechTrees)."
                : "Level upgrades first, then this branch's tech. Nodes marked 'Line' are a choice: picking one locks the others in that line.");

            left.BeginRows();
            AddLevelRows(ctx, train, loco);
            if (tree != null) AddNodeRows(ctx, tech, tree);
            left.EndRows("Nothing in this branch yet.");

            left.SetFooter(0, "Locomotive", () => SetBranch(TechBranch.Locomotive), true,
                branch == TechBranch.Locomotive ? UiButtonStyle.Primary : UiButtonStyle.Secondary);
            left.SetFooter(1, "Passenger", () => SetBranch(TechBranch.Passenger), true,
                branch == TechBranch.Passenger ? UiButtonStyle.Primary : UiButtonStyle.Secondary);
            left.SetFooter(2, "Cargo", () => SetBranch(TechBranch.Cargo), true,
                branch == TechBranch.Cargo ? UiButtonStyle.Primary : UiButtonStyle.Secondary);

            List<TrainSetDef> sets = GetViewableSets(ctx);
            if (sets.Count > 1)
            {
                int idx = Mathf.Max(0, sets.IndexOf(viewedSet));
                TrainSetDef next = sets[(idx + 1) % sets.Count];
                left.SetFooter(3, $"Tier {next.Tier} ▸", () => { viewedSet = next; RefreshNow(); }, true, UiButtonStyle.Accent);
            }
            else left.HideFootersFrom(3);
        }

        /// <summary>Level upgrades of the selected train's parts that belong to the viewed set and branch.</summary>
        private void AddLevelRows(GameContext ctx, TrainState train, LocomotiveDef loco)
        {
            if (branch == TechBranch.Locomotive)
            {
                if (loco == null || loco.Set != viewedSet) return;
                int maxLv = ctx.Fleet.GetLocomotiveMaxLevel(train);
                bool atCap = train.locomotiveLevel >= maxLv;
                BigNumber cost = ctx.Fleet.GetLocomotiveUpgradeCost(train);
                left.AddRow()
                    .SetIcon(loco.Icon != null ? loco.Icon : loco.SideViewSprite)
                    .SetText($"{loco.DisplayName}  Lv.{train.locomotiveLevel}/{maxLv}",
                        atCap ? "Set cap reached — research this tier's capstone to move on." : MaterialHint(ctx, loco.UpgradeCost, train.locomotiveLevel, "speed"))
                    .SetBar(maxLv > 0 ? (float)train.locomotiveLevel / maxLv : -1f)
                    .SetButtonA(atCap ? "Cap" : $"Up ${cost}", () =>
                    {
                        Toast(ctx.Fleet.TryUpgradeLocomotive(train.id, out string r) ? "Locomotive upgraded!" : r);
                        RefreshNow();
                    }, !atCap && ctx.Wallet.CanAfford(cost));
                return;
            }

            WagonCategory category = branch == TechBranch.Cargo ? WagonCategory.Cargo : WagonCategory.Passenger;
            List<WagonDef> defs = ctx.Fleet.GetWagonDefs(train);
            for (int i = 0; i < train.wagons.Count; i++)
            {
                WagonDef def = i < defs.Count ? defs[i] : null;
                if (def == null || def.Category != category || def.Set != viewedSet) continue;
                int index = i;
                WagonState ws = train.wagons[i];
                int maxLv = ctx.Fleet.GetWagonMaxLevel(def);
                bool canUp = ws.level < maxLv;
                BigNumber cost = ctx.Fleet.GetWagonUpgradeCost(train, index);
                left.AddRow()
                    .SetIcon(def.Icon != null ? def.Icon : def.SideViewSprite)
                    .SetText($"{def.DisplayName}  Lv.{ws.level}/{maxLv}",
                        canUp ? MaterialHint(ctx, def.UpgradeCost, ws.level, category == WagonCategory.Cargo ? "cargo" : "seats") : "Set cap reached.")
                    .SetBar(maxLv > 0 ? (float)ws.level / maxLv : -1f)
                    .SetButtonA(canUp ? $"Up ${cost}" : "Cap", () =>
                    {
                        if (!ctx.Fleet.TryUpgradeWagon(train.id, index, out string r)) Toast(r);
                        RefreshNow();
                    }, canUp && ctx.Wallet.CanAfford(cost));
            }
        }

        private void AddNodeRows(GameContext ctx, TechTreeManager tech, TechTreeDef tree)
        {
            List<TechNode> nodes = new List<TechNode>();
            foreach (TechNode n in tree.Nodes)
                if (n != null && n.branch == branch) nodes.Add(n);
            nodes.Sort((a, b) => a.gridPosition.y != b.gridPosition.y
                ? a.gridPosition.y.CompareTo(b.gridPosition.y)
                : a.gridPosition.x.CompareTo(b.gridPosition.x));

            foreach (TechNode node in nodes)
            {
                TechNode n = node;
                int rank = tech.GetRank(n);
                int maxRank = Mathf.Max(1, n.maxRank);
                bool maxed = rank >= maxRank;
                string lockReason = maxed ? null : tech.GetLockReason(tree, n);
                bool affordable = tech.CanAfford(n, out string missing);

                StringBuilder sub = new StringBuilder();
                if (!string.IsNullOrEmpty(n.line)) sub.Append($"Line «{n.line}» · ");
                sub.Append(TechTreeManager.DescribeEffects(n));
                if (lockReason != null) sub.Append($" — {lockReason}");
                else if (!maxed && n.materials != null && n.materials.Count > 0) sub.Append($" — {FormatMaterials(ctx, n.materials)}");

                string title = maxRank > 1 ? $"{n.displayName}  ({rank}/{maxRank})" : n.displayName;
                string button = maxed ? "Done" : (lockReason != null ? "Locked" : $"${tech.GetMoneyCost(n)}");
                bool lineLost = lockReason != null && lockReason.StartsWith("Line chosen");

                left.AddRow()
                    .SetIcon(n.icon)
                    .SetText(title, sub.ToString())
                    .SetBar(maxRank > 1 ? (float)rank / maxRank : -1f)
                    .SetButtonA(button, () =>
                    {
                        tech.TryResearch(n.id, out string msg);
                        Toast(msg);
                        RefreshNow();
                    }, !maxed && lockReason == null && affordable,
                        maxed ? UiButtonStyle.Accent : (n.unlocksSet != null ? UiButtonStyle.Accent : UiButtonStyle.Primary))
                    .SetState(rank > 0, lineLost || (lockReason != null && !maxed && rank == 0 && !lockReason.StartsWith("Needs Welfare")));
            }
        }

        private void SetBranch(TechBranch b)
        {
            branch = b;
            RefreshNow();
        }

        /// <summary>Tiers whose tree you can look at: unlocked sets that have a tree, by tier.</summary>
        private static List<TrainSetDef> GetViewableSets(GameContext ctx)
        {
            List<TrainSetDef> sets = new List<TrainSetDef>();
            if (ctx.Tech == null) return sets;
            foreach (TechTreeDef t in ctx.Tech.Trees)
                if (t != null && t.Set != null && ctx.Tech.IsSetUnlocked(t.Set) && !sets.Contains(t.Set)) sets.Add(t.Set);
            sets.Sort((a, b) => a.Tier.CompareTo(b.Tier));
            return sets;
        }

        // ------------------------------------------------------------ Right: the train

        private void RefreshTrain(GameContext ctx, TrainState train, LocomotiveDef loco)
        {
            if (right == null) return;
            TrainStats stats = ctx.Fleet.GetStats(train);
            BigNumber gross = ctx.Fleet.EstimateIncomePerMinute(train);
            BigNumber wear = ctx.Fleet.EstimateMaintenanceCostPerMinute(train);
            float floor = ctx.Fleet.GetConditionFloor(train);
            float slow = ctx.Fleet.GetWearSlowdown(train);

            right.SetHeader($"{train.name} — {(loco != null ? loco.DisplayName : "Locomotive")}");
            string slots = stats.UsesCategorySlots
                ? $"Passenger {ctx.Fleet.CountWagons(train, WagonCategory.Passenger)}/{stats.PassengerSlots} · Cargo {ctx.Fleet.CountWagons(train, WagonCategory.Cargo)}/{stats.CargoSlots}"
                : $"Wagons {train.wagons.Count}/{stats.WagonSlots}";
            right.SetInfo(
                $"{UiFormat.TrainStatus(ctx, train)}\n" +
                $"Speed {ctx.Fleet.GetEffectiveMaxSpeed(train, stats):0.0} u/s · Seats {stats.PassengerCapacity:0} (x{stats.Comfort:0.00}) · Cargo {stats.CargoCapacity:0}\n" +
                $"{slots} · +${gross}/m, wear -${wear}/m{(slow >= 0.005f ? $" · {slow * 100f:0}% slower" : "")}");

            right.ShowBar(true);
            if (right.Bar != null)
            {
                right.Bar.SetValue((float)train.condition);
                right.Bar.SetMarker(0, floor);
                right.Bar.SetText($"Condition {train.condition * 100d:0}% (floor {floor * 100f:0}%)");
            }

            right.BeginRows();
            BigNumber repairCost = ctx.Fleet.GetRepairCost(train);
            bool needsRepair = train.condition < 0.995d;
            right.AddRow()
                .SetText("Repair", needsRepair ? (train.docked ? "Back to 100%." : "Back to 100% (extra cost away from a station).") : "Condition is fine.")
                .SetButtonA(needsRepair ? $"${repairCost}" : "OK", () =>
                {
                    Toast(ctx.Fleet.TryRepairTrain(train.id, out string r) ? "Train repaired to 100%!" : r);
                    RefreshNow();
                }, needsRepair && ctx.Wallet.CanAfford(repairCost));

            BigNumber ovCost = ctx.Fleet.GetOverhaulCost(train);
            GameBalance bal = ctx.Balance;
            right.AddRow()
                .SetText("Check-Up", $"+{(bal != null ? bal.overhaulSpeedBonus * 100f : 12f):0}% speed, {(bal != null ? bal.overhaulWearMultiplier * 100f : 50f):0}% wear for a while.")
                .SetButtonA($"${ovCost}", () =>
                {
                    Toast(ctx.Fleet.TryOverhaulTrain(train.id, out string r) ? "Check-up done! The train runs tuned for a while." : r);
                    RefreshNow();
                }, ctx.Wallet.CanAfford(ovCost), UiButtonStyle.Secondary);

            bool unlocked = ctx.Fleet.AutoRepairUnlocked;
            right.AddRow()
                .SetText("Auto-Repair", unlocked
                    ? $"Repairs at stations below {ctx.Fleet.AutoRepairTriggerCondition * 100f:0}%."
                    : "Locked — unlocked by a contract or tech node later.")
                .SetButtonA(!unlocked ? "Locked" : (train.autoRepair ? "ON" : "OFF"), () =>
                {
                    if (!ctx.Fleet.SetAutoRepair(train.id, !train.autoRepair)) Toast("Auto-Repair is locked.");
                    RefreshNow();
                }, unlocked, train.autoRepair ? UiButtonStyle.Accent : UiButtonStyle.Secondary)
                .SetState(train.autoRepair, !unlocked);

            List<WagonDef> defs = ctx.Fleet.GetWagonDefs(train);
            for (int i = 0; i < train.wagons.Count; i++)
            {
                int index = i;
                WagonDef def = i < defs.Count ? defs[i] : null;
                BigNumber refund = ctx.Fleet.GetWagonSellRefund(def);
                string tierTag = def != null && def.Set != null ? $"Tier {def.Set.Tier} · " : "";
                right.AddRow()
                    .SetIcon(def != null ? (def.Icon != null ? def.Icon : def.SideViewSprite) : null)
                    .SetText($"{(def != null ? def.DisplayName : train.wagons[i].defId)}  Lv.{train.wagons[i].level}",
                        $"{tierTag}{(def != null ? def.Category.ToString() : "")}")
                    .SetButtonA($"Sell ${refund}", () =>
                    {
                        if (!ctx.Fleet.TrySellWagon(train.id, index, out string r)) Toast(r);
                        RefreshNow();
                    }, true, UiButtonStyle.Danger);
            }
            right.EndRows();

            right.SetFooter(0, train.wagons.Count < stats.WagonSlots ? "Free slot! Open Shop" : "Open Shop",
                () => Hud?.OpenPanel(WidgetPanelId.Shop), true, UiButtonStyle.Secondary);
            right.HideFootersFrom(1);
        }

        // ------------------------------------------------------------ Helpers

        private static string BranchName(TechBranch b) =>
            b == TechBranch.Locomotive ? "Locomotive" : (b == TechBranch.Passenger ? "Passenger" : "Cargo");

        private static string MaterialHint(GameContext ctx, UpgradeCostCurve curve, int level, string what)
        {
            if (curve == null || !curve.RequiresMaterialsAt(level) || curve.materials == null || curve.materials.Count == 0)
                return $"Next level: more {what}.";
            List<ResourceAmount> mats = new List<ResourceAmount>();
            foreach (ResourceAmount m in curve.materials)
                mats.Add(new ResourceAmount { resource = m.resource, amount = curve.MaterialCostAt(m, level) });
            return $"Next level: more {what} · {FormatMaterials(ctx, mats)}";
        }

        private static string FormatMaterials(GameContext ctx, IReadOnlyList<ResourceAmount> mats)
        {
            StringBuilder sb = new StringBuilder();
            foreach (ResourceAmount m in mats)
            {
                if (m.resource == null || m.amount <= 0) continue;
                if (sb.Length > 0) sb.Append(", ");
                long have = ctx.Inventory != null ? ctx.Inventory.GetAmount(m.resource) : 0L;
                sb.Append($"{m.amount} {m.resource.DisplayName} ({have})");
            }
            return sb.ToString();
        }
    }
}
