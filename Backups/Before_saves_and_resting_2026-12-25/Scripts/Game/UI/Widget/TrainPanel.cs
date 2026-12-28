using System.Collections.Generic;
using System.Text;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Train (train rail button 2):
    /// - Left: level upgrades of the selected train's locomotive and each wagon (capped per model), plus a shortcut
    ///   into the Research tree where each model's own upgrades live.
    /// - Right: the selected train — stats, condition, maintenance (repair, check-up, auto-repair) and wagons (sell).
    /// </summary>
    public sealed class TrainPanel : WidgetPanel
    {
        public override WidgetPanelId Id => WidgetPanelId.Train;
        public override string Title => "Train & Upgrades";

        private int retireArmedTrain = -1;
        private float retireArmedUntil;

        protected override void Refresh(GameContext ctx, TrainState train)
        {
            if (train == null) return;
            LocomotiveDef loco = ctx.Fleet.GetLocomotive(train);
            RefreshLevels(ctx, train, loco);
            RefreshTrain(ctx, train, loco);
        }

        // ------------------------------------------------------------ Left: level upgrades

        private void RefreshLevels(GameContext ctx, TrainState train, LocomotiveDef loco)
        {
            if (left == null) return;
            left.SetHeader("Level Upgrades");
            left.ShowBar(false);
            left.SetInfo("Each model levels up to its own cap. Model upgrades (Express Valves, Sturdy Boiler, …) are researched in the Tech Tree.");

            left.BeginRows();
            if (loco != null)
            {
                int maxLv = ctx.Fleet.GetLocomotiveMaxLevel(train);
                bool atCap = train.locomotiveLevel >= maxLv;
                BigNumber cost = ctx.Fleet.GetLocomotiveUpgradeCost(train);
                left.AddRow()
                    .SetIcon(loco.Icon != null ? loco.Icon : loco.SideViewSprite)
                    .SetText($"{loco.DisplayName}  Lv.{train.locomotiveLevel}/{maxLv}",
                        atCap ? "At its cap — research a newer locomotive." : MaterialHint(ctx, loco.UpgradeCost, train.locomotiveLevel, "speed"))
                    .SetBar(maxLv > 0 ? (float)train.locomotiveLevel / maxLv : -1f)
                    .SetButtonA(atCap ? "Cap" : $"Up ${cost}", () =>
                    {
                        Toast(ctx.Fleet.TryUpgradeLocomotive(train.id, out string r) ? "Locomotive upgraded!" : r);
                        RefreshNow();
                    }, !atCap && ctx.Wallet.CanAfford(cost))
                    .SetButtonB("Tech", () => Hud?.OpenResearchFor(loco), true, UiButtonStyle.Accent);
            }

            List<WagonDef> defs = ctx.Fleet.GetWagonDefs(train);
            for (int i = 0; i < train.wagons.Count; i++)
            {
                WagonDef def = i < defs.Count ? defs[i] : null;
                if (def == null) continue;
                int index = i;
                WagonState ws = train.wagons[i];
                int maxLv = ctx.Fleet.GetWagonMaxLevel(def);
                bool canUp = ws.level < maxLv;
                BigNumber cost = ctx.Fleet.GetWagonUpgradeCost(train, index);
                string what = def.Category == WagonCategory.Cargo ? "cargo" : (def.Category == WagonCategory.Special ? "effect" : "seats");
                string sub = canUp ? MaterialHint(ctx, def.UpgradeCost, ws.level, what) : "At its cap.";
                string fx = UiFormat.WagonEffects(def, ws.level);
                if (!string.IsNullOrEmpty(fx))
                {
                    float work = ctx.Fleet.GetWagonWorkProgress(train, index);
                    sub = $"{sub}\n{fx}{(work >= 0f ? $" · {work * 100f:0}%" : "")}";
                }
                left.AddRow()
                    .SetIcon(def.Icon != null ? def.Icon : def.SideViewSprite)
                    .SetText($"{def.DisplayName}  Lv.{ws.level}/{maxLv}", sub)
                    .SetBar(maxLv > 0 ? (float)ws.level / maxLv : -1f)
                    .SetButtonA(canUp ? $"Up ${cost}" : "Cap", () =>
                    {
                        if (!ctx.Fleet.TryUpgradeWagon(train.id, index, out string r)) Toast(r);
                        RefreshNow();
                    }, canUp && ctx.Wallet.CanAfford(cost))
                    .SetButtonB("Tech", () => Hud?.OpenResearchFor(def), true, UiButtonStyle.Accent);
            }
            left.EndRows("No locomotive.");

            left.SetFooter(0, "Open Tech Tree", () => Hud?.OpenPanel(WidgetPanelId.Research), true, UiButtonStyle.Main);
            left.HideFootersFrom(1);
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
                $"Speed {ctx.Fleet.GetEffectiveMaxSpeed(train, stats):0.0} u/s · Seats {stats.PassengerCapacity:0} (x{stats.Comfort:0.00}) · Cargo {stats.CargoCapacity:0}{(stats.CargoCapacity > 0f ? $" (care x{stats.CargoCare:0.0#})" : "")}\n" +
                $"{slots} · +${gross}/m, wear -${wear}/m{(slow >= 0.005f ? $" · {slow * 100f:0}% slower" : "")}" +
                (string.IsNullOrEmpty(UiFormat.TrainEffects(stats)) ? "" : $"\nSpecial wagons: {UiFormat.TrainEffects(stats)}"));

            right.ShowBar(true);
            if (right.Bar != null)
            {
                // Green while fine, orange once wear slows the train, red close to its floor.
                float c = (float)train.condition, worn = ctx.Balance != null ? ctx.Balance.wornThreshold : 0.75f;
                bool fine = c >= worn, bad = !fine && c <= Mathf.Lerp(floor, worn, 0.35f);
                right.Bar.SetSegments(fine ? c : 0f, !fine && !bad ? c : 0f, bad ? c : 0f);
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
                }, ctx.Wallet.CanAfford(ovCost));

            bool unlocked = ctx.Fleet.AutoRepairUnlocked;
            right.AddRow()
                .SetText("Auto-Repair", unlocked
                    ? $"Repairs at stations below {ctx.Fleet.AutoRepairTriggerCondition * 100f:0}%."
                    : "Locked — unlocked by a contract or tech node later.")
                .SetToggle(train.autoRepair, () =>
                {
                    if (!ctx.Fleet.SetAutoRepair(train.id, !train.autoRepair)) Toast("Auto-Repair is locked.");
                    RefreshNow();
                }, unlocked)
                .SetState(false, !unlocked);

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
            // Retire the line (two clicks): frees a line slot for a newer locomotive.
            string retireBlock = ctx.Fleet.GetRetireBlockReason(train);
            bool armed = retireArmedTrain == train.id && UnityEngine.Time.unscaledTime < retireArmedUntil;
            right.AddRow()
                .SetText("Retire line", retireBlock ?? $"Sell {train.name} with all wagons and upgrades (+${ctx.Fleet.GetRetireValue(train)}). Or swap its locomotive in the Shop.")
                .SetButtonA(armed ? "Sure?" : "Retire", () =>
                {
                    if (retireArmedTrain == train.id && UnityEngine.Time.unscaledTime < retireArmedUntil)
                    {
                        retireArmedTrain = -1;
                        Toast(ctx.Fleet.TryRetireTrain(train.id, out string r) ? r : r);
                    }
                    else
                    {
                        retireArmedTrain = train.id;
                        retireArmedUntil = UnityEngine.Time.unscaledTime + 4f;
                        Toast("Click Retire again to sell this line.");
                    }
                    RefreshNow();
                }, retireBlock == null, UiButtonStyle.Danger);
            right.EndRows();

            bool freeSlot = train.wagons.Count < stats.WagonSlots;
            right.SetFooter(0, freeSlot ? "Free slot! Open Shop" : "Open Shop",
                () => Hud?.OpenPanel(WidgetPanelId.Shop), true, freeSlot ? UiButtonStyle.Main : UiButtonStyle.Accent);
            right.HideFootersFrom(1);
        }

        // ------------------------------------------------------------ Helpers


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
