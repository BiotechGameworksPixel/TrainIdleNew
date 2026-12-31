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
    /// - Right: the selected train — stats, condition, resting (finish it, check-up, auto-repair) and wagons (sell).
    /// </summary>
    public sealed class TrainPanel : WidgetPanel
    {
        public override WidgetPanelId Id => WidgetPanelId.Train;
        public override string Title => "Train and Upgrades";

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
            left.SetInfo(null);

            left.BeginRows();
            if (loco != null)
            {
                int maxLv = ctx.Fleet.GetLocomotiveMaxLevel(train);
                bool atCap = train.locomotiveLevel >= maxLv;
                BigNumber cost = ctx.Fleet.GetLocomotiveUpgradeCost(train);
                left.AddRow().SetKey("loco")
                    .SetIcon(loco.Icon != null ? loco.Icon : loco.SideViewSprite)
                    .SetText($"{loco.DisplayName}  Lv.{train.locomotiveLevel}/{maxLv}",
                        atCap ? "At its cap — research a newer locomotive." : NextLevel(ctx, loco.UpgradeCost, train.locomotiveLevel, "speed", train, t => t.locomotiveLevel++))
                    .SetBar(maxLv > 0 ? (float)train.locomotiveLevel / maxLv : -1f)
                    .SetButtonA(atCap ? "Cap" : $"Up ${cost}", () =>
                    {
                        Toast(ctx.Fleet.TryUpgradeLocomotive(train.id, out string r) ? "Locomotive upgraded!" : r);
                        RefreshNow();
                    }, !atCap && ctx.Wallet.CanAfford(cost), UiButtonStyle.Buy)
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
                string sub = canUp ? NextLevel(ctx, def.UpgradeCost, ws.level, what, train, t => t.wagons[index].level++) : "At its cap.";
                string fx = UiFormat.WagonEffects(def, ws.level);
                if (!string.IsNullOrEmpty(fx))
                {
                    float work = ctx.Fleet.GetWagonWorkProgress(train, index);
                    sub = $"{sub}\n{fx}{(work >= 0f ? $" · {work * 100f:0}%" : "")}";
                }
                left.AddRow().SetKey("wagon")
                    .SetIcon(def.Icon != null ? def.Icon : def.SideViewSprite)
                    .SetText($"{def.DisplayName}  Lv.{ws.level}/{maxLv}", sub)
                    .SetBar(maxLv > 0 ? (float)ws.level / maxLv : -1f)
                    .SetButtonA(canUp ? $"Up ${cost}" : "Cap", () =>
                    {
                        if (!ctx.Fleet.TryUpgradeWagon(train.id, index, out string r)) Toast(r);
                        RefreshNow();
                    }, canUp && ctx.Wallet.CanAfford(cost), UiButtonStyle.Buy)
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
            LineEstimate line = ctx.Fleet.EstimateLine(train);
            float floor = ctx.Fleet.GetConditionFloor(train);
            float slow = ctx.Fleet.GetWearSlowdown(train);

            right.SetHeader($"{train.name} — {(loco != null ? loco.DisplayName : "Locomotive")}");
            string slots = stats.UsesCategorySlots
                ? $"Passenger {ctx.Fleet.CountWagons(train, WagonCategory.Passenger)}/{stats.PassengerSlots} · Cargo {ctx.Fleet.CountWagons(train, WagonCategory.Cargo)}/{stats.CargoSlots}"
                : $"Wagons {train.wagons.Count}/{stats.WagonSlots}";
            string special = UiFormat.TrainEffects(stats);
            string driving = UiFormat.Driving(ctx.Fleet, train);
            right.SetInfo(
                $"{UiFormat.TrainStatus(ctx, train)}\n" +
                $"Speed {ctx.Fleet.GetEffectiveMaxSpeed(train, stats):0.0}{(slow >= 0.005f ? $" (-{slow * 100f:0}%)" : "")} · Seats {stats.PassengerCapacity:0} (x{stats.Comfort:0.00}) · Cargo {stats.CargoCapacity:0}{(stats.CargoCapacity > 0f ? $" (care x{stats.CargoCare:0.0#})" : "")}\n" +
                $"{slots} · +${line.NetPerMinute}/min" +
                (line.IsValid ? $"\n{UiFormat.Line(line)}" : "") +
                (driving.Length > 0 ? $"\n{driving}" : "") +
                (string.IsNullOrEmpty(special) ? "" : $"\nSpecial wagons: {special}"));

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
            StopRow(ctx, train, stats);
            RestRow(ctx, train, line);
            CheckUpRow(ctx, train);
            AutoRepairRow(ctx, train, line);

            List<WagonDef> defs = ctx.Fleet.GetWagonDefs(train);
            for (int i = 0; i < train.wagons.Count; i++)
            {
                int index = i;
                WagonDef def = i < defs.Count ? defs[i] : null;
                BigNumber refund = ctx.Fleet.GetWagonSellRefund(def);
                string tierTag = def != null && def.Set != null ? $"Tier {def.Set.Tier} · " : "";
                right.AddRow().SetKey("sell")
                    .SetIcon(def != null ? (def.Icon != null ? def.Icon : def.SideViewSprite) : null)
                    .SetText($"{(def != null ? def.DisplayName : train.wagons[i].defId)}  Lv.{train.wagons[i].level}",
                        $"{tierTag}{(def != null ? def.Category.ToString() : "")}")
                    .SetButtonA(IsAsking("sell " + index) ? "Sure?" : $"Sell ${refund}", () =>
                    {
                        if (!Sure("sell " + index)) return;
                        if (!ctx.Fleet.TrySellWagon(train.id, index, out string r)) Toast(r);
                        RefreshNow();
                    }, true, UiButtonStyle.Danger);
            }
            // Retire the line (two clicks): frees a line slot for a newer locomotive.
            string retireBlock = ctx.Fleet.GetRetireBlockReason(train);
            string retire = "retire " + train.id;
            right.AddRow().SetKey("retire")
                .SetText("Retire line", retireBlock ?? $"Sell {train.name} with all wagons and upgrades (+${ctx.Fleet.GetRetireValue(train)}). Or swap its locomotive in the Shop.")
                .SetButtonA(IsAsking(retire) ? "Sure?" : "Retire", () =>
                {
                    if (!Sure(retire)) return;
                    ctx.Fleet.TryRetireTrain(train.id, out string r);
                    Toast(r);
                    RefreshNow();
                }, retireBlock == null, UiButtonStyle.Danger);
            right.EndRows();

            bool freeSlot = train.wagons.Count < stats.WagonSlots;
            right.SetFooter(0, freeSlot ? "Free slot! Open Shop" : "Open Shop",
                () => Hud?.OpenShop(ShopPanel.TabForFreeSlot(ctx.Fleet, train)), true, freeSlot ? UiButtonStyle.Main : UiButtonStyle.Accent);
            right.HideFootersFrom(1);
        }

        private void StopRow(GameContext ctx, TrainState train, TrainStats stats)
        {
            if (stats.LoadSeconds <= 0f) return; // nothing to load yet
            double full = ctx.Fleet.GetStopSeconds(stats);
            StopPhase phase = FleetManager.GetStopPhase(train);
            bool now = phase == StopPhase.Unloading || phase == StopPhase.Loading;
            string text = now
                ? $"{phase}, {UiFormat.Duration(ctx.Fleet.GetLoadingSecondsLeft(train))} left{(train.hurried ? ". Everybody hurries!" : ". The horn makes it faster.")}"
                : $"Unloading and loading takes {UiFormat.Duration(full)}, with the horn {UiFormat.Duration(full / ctx.Fleet.HornHurry)}.";
            right.AddRow().SetKey("stops")
                .SetText("Stops at stations", text)
                .SetBar(now ? (float)FleetManager.GetStopProgress(train) : -1f)
                .SetState(now);
        }

        private void RestRow(GameContext ctx, TrainState train, LineEstimate line)
        {
            BigNumber cost = ctx.Fleet.GetFinishRestCost(train);
            string text;
            if (train.IsResting) text = $"Fresh again in {UiFormat.Duration(train.restRemaining)}.";
            else if (!line.IsValid) text = "At the end of its line it rests until it is fresh.";
            else if (line.RestSeconds < 1d) text = "Hardly worn on this line: no rest needed.";
            else
            {
                int ends = FleetManager.LineOf(train).mode == RouteMode.PingPong ? 2 : 1;
                text = $"Gets there with {line.LowestCondition * 100d:0}% and rests about {UiFormat.Duration(line.RestSeconds / ends)}." +
                       (line.WornOut ? " That is worn out: a shorter line would rest less." : "");
            }
            right.AddRow().SetKey("rest")
                .SetText("Rest at the end of the line", text)
                .SetBar(train.IsResting ? (float)(1d - train.restRemaining / train.restTotal) : -1f)
                .SetButtonA(train.IsResting ? $"Finish ${cost}" : null, () =>
                {
                    Toast(ctx.Fleet.TryFinishRest(train.id, out string r) ? $"{train.name} is fresh and on its way!" : r);
                    RefreshNow();
                }, ctx.Wallet.CanAfford(cost), UiButtonStyle.Buy)
                .SetState(train.IsResting);
        }

        private void CheckUpRow(GameContext ctx, TrainState train)
        {
            GameBalance bal = ctx.Balance;
            double left = ctx.Fleet.GetOverhaulMinutesLeft(train);
            BigNumber cost = ctx.Fleet.GetOverhaulCost(train);
            bool hasLine = FleetManager.HasLine(train), running = bal != null && left > bal.overhaulMinutes * 0.5f;
            right.AddRow().SetKey("checkup")
                .SetText("Check-Up", (bal != null ? $"+{bal.overhaulSpeedBonus * 100f:0}% speed and {(1f - bal.overhaulWearMultiplier) * 100f:0}% less wear for {bal.overhaulMinutes:0} min of driving." : "") +
                                     (left > 0d ? $" {left:0} min left." : ""))
                .SetButtonA(running ? "Active" : $"${cost}", () =>
                {
                    Toast(ctx.Fleet.TryOverhaulTrain(train.id, out string r) ? "Check-up done! The train runs better for a while." : r);
                    RefreshNow();
                }, hasLine && !running && ctx.Wallet.CanAfford(cost), UiButtonStyle.Buy);
        }

        private void AutoRepairRow(GameContext ctx, TrainState train, LineEstimate line)
        {
            bool unlocked = ctx.Fleet.AutoRepairUnlocked;
            string text;
            if (unlocked)
            {
                float shorter = ctx.Balance != null ? (1f - ctx.Balance.autoRepairRestTime) * 100f : 50f;
                text = $"Rests take {shorter:0}% less time" + (train.autoRepair && line.IsValid ? $", for ${line.RepairPerMinute}/min." : ", for a small fee each time.");
            }
            else
            {
                int level = ctx.Manager != null && ctx.Manager.HasLevelTable ? ctx.Manager.Table.FirstLevelWithAutoRepair() : 0;
                text = level > 0 ? $"Shorter rests. Comes with Manager Lv.{level}." : "Shorter rests. Not unlocked yet.";
            }
            right.AddRow().SetKey("autorepair")
                .SetText("Auto-Repair", text)
                .SetToggle(train.autoRepair, () =>
                {
                    ctx.Fleet.SetAutoRepair(train.id, !train.autoRepair);
                    RefreshNow();
                }, unlocked)
                .SetState(false, !unlocked);
        }

        // ------------------------------------------------------------ Helpers

        /// <summary>"Next level: +$35/min · 2 Scrap Steel (have 10)": what the level brings on this train's line and what it takes.</summary>
        private static string NextLevel(GameContext ctx, UpgradeCostCurve curve, int level, string what, TrainState train, System.Action<TrainState> raise)
        {
            string text = $"Next level: more {what}";
            if (FleetManager.HasLine(train))
            {
                TrainState next = FleetManager.Sketch(train);
                raise(next);
                text += $", {UiFormat.Change(ctx.Fleet.EstimateLine(train).NetPerMinute, ctx.Fleet.EstimateLine(next).NetPerMinute)}";
            }
            if (curve == null || !curve.RequiresMaterialsAt(level) || curve.materials == null || curve.materials.Count == 0) return text;

            List<ResourceAmount> mats = new List<ResourceAmount>();
            foreach (ResourceAmount m in curve.materials)
                mats.Add(new ResourceAmount { resource = m.resource, amount = curve.MaterialCostAt(m, level) });
            return $"{text}\n{UiFormat.Materials(ctx, mats)}";
        }
    }
}
