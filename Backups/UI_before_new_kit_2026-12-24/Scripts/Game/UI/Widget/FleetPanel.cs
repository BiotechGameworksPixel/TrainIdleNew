using System.Text;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Fleet (train rail ▸ Switch Train button; its small arrow still cycles lines).
    /// - Left: every train line — status, next stop, condition / slowdown, income per minute and "needs attention"
    ///   flags with a one-click fix (Route, Repair, Hold, Shop). "Show" makes it the selected train.
    /// - Right: the Manager (Conductor) — level, title, XP bar, what the next levels unlock, and where XP came from.
    /// </summary>
    public sealed class FleetPanel : WidgetPanel
    {
        public override WidgetPanelId Id => WidgetPanelId.Fleet;
        public override string Title => "Fleet & Manager";

        protected override void Refresh(GameContext ctx, TrainState train)
        {
            RefreshLines(ctx, train);
            RefreshManager(ctx);
        }

        // ------------------------------------------------------------------ Left: train lines

        private void RefreshLines(GameContext ctx, TrainState selected)
        {
            if (left == null) return;
            FleetManager fleet = ctx.Fleet;
            BigNumber total = BigNumber.Zero;
            foreach (TrainState t in fleet.Trains) total += fleet.EstimateIncomePerMinute(t);
            int urgent = TrainAttentionRules.CountUrgent(ctx);

            left.SetHeader($"Train lines {fleet.Trains.Count}/{fleet.MaxTrains}");
            left.ShowBar(false);
            left.SetInfo(urgent > 0
                ? $"{urgent} line{(urgent > 1 ? "s need" : " needs")} attention · fleet +${total}/m gross"
                : $"All lines running · fleet +${total}/m gross");

            left.BeginRows();
            for (int i = 0; i < fleet.Trains.Count; i++)
            {
                TrainState t = fleet.Trains[i];
                TrainState line = t;
                LocomotiveDef loco = fleet.GetLocomotive(t);
                TrainAttention flags = TrainAttentionRules.Evaluate(ctx, t);
                bool isSelected = t == selected;
                float slow = fleet.GetWearSlowdown(t);

                StringBuilder sub = new StringBuilder();
                if (flags != TrainAttention.None) sub.Append($"Needs: {TrainAttentionRules.Describe(flags)}\n");
                sub.Append(t.route != null && t.route.stops.Count >= 2 ? UiFormat.TrainStatus(ctx, t) : "No route");
                sub.Append($" · {t.condition * 100d:0}%");
                if (slow >= 0.005f) sub.Append($" (-{slow * 100f:0}% speed)");
                sub.Append($" · +${fleet.EstimateIncomePerMinute(t)}/m");
                sub.Append($" · {t.wagons.Count} wagons");
                string title = $"{t.name} · {(loco != null ? loco.DisplayName : "?")} Lv.{t.locomotiveLevel}";

                UiListRow row = left.AddRow()
                    .SetIcon(loco != null ? (loco.Icon != null ? loco.Icon : loco.SideViewSprite) : null)
                    .SetText(title, sub.ToString())
                    .SetButtonA("Upgrades", () => { fleet.SelectTrain(line.id); Hud?.OpenPanel(WidgetPanelId.Train); }, true, UiButtonStyle.Secondary)
                    .SetState(isSelected || TrainAttentionRules.IsUrgent(flags));
                if (!SetFixButton(ctx, row, line, flags) && !isSelected)
                    row.SetButtonB("Show", () => { fleet.SelectTrain(line.id); RefreshNow(); }, true, UiButtonStyle.Secondary);
            }
            left.EndRows("No train lines.");

            bool canCraft = fleet.Trains.Count < fleet.MaxTrains;
            left.SetFooter(0, canCraft ? "Start a new line (Shop ▸ Locomotives)" : "Line limit reached — level up for more",
                () => Hud?.OpenPanel(WidgetPanelId.Shop), canCraft, canCraft ? UiButtonStyle.Accent : UiButtonStyle.Secondary);
            left.HideFootersFrom(1);
        }

        /// <summary>Button B: the most useful fix for the line's most urgent flag. False when there's nothing to fix.</summary>
        private bool SetFixButton(GameContext ctx, UiListRow row, TrainState line, TrainAttention flags)
        {
            FleetManager fleet = ctx.Fleet;
            if ((flags & TrainAttention.NoRoute) != 0)
            {
                row.SetButtonB("Route", () => { fleet.SelectTrain(line.id); Hud?.OpenRoutePlanner(); }, true, UiButtonStyle.Accent);
                return true;
            }
            if ((flags & TrainAttention.Worn) != 0)
            {
                BigNumber cost = fleet.GetRepairCost(line);
                row.SetButtonB($"Repair ${cost}", () =>
                {
                    Toast(fleet.TryRepairTrain(line.id, out string r) ? $"{line.name} repaired to 100%!" : r);
                    RefreshNow();
                }, ctx.Wallet.CanAfford(cost), UiButtonStyle.Primary);
                return true;
            }
            if ((flags & (TrainAttention.Overloaded | TrainAttention.HoldClogged)) != 0)
            {
                row.SetButtonB("Hold", () => { fleet.SelectTrain(line.id); Hud?.OpenPanel(WidgetPanelId.Inventory); }, true, UiButtonStyle.Primary);
                return true;
            }
            if ((flags & TrainAttention.FreeWagonSlot) != 0)
            {
                row.SetButtonB("Wagon", () => { fleet.SelectTrain(line.id); Hud?.OpenPanel(WidgetPanelId.Shop); }, true, UiButtonStyle.Secondary);
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ Right: manager

        private void RefreshManager(GameContext ctx)
        {
            if (right == null) return;
            ManagerProgression m = ctx.Manager;
            if (m == null || !m.HasLevelTable)
            {
                right.SetHeader("Manager");
                right.SetInfo("No Manager level table (GameBalance ▸ Manager Levels). Run TrainIdle ▸ Setup ▸ Ensure Manager Levels.");
                right.ShowBar(false);
                right.BeginRows();
                right.EndRows();
                right.HideFootersFrom(0);
                return;
            }

            ManagerLevelsDef table = m.Table;
            right.SetHeader($"{m.Title} — Manager Lv.{m.Level}/{m.MaxLevel}");
            int researchSlots = ctx.Tech != null ? ctx.Tech.ResearchSlotCount : 0;
            right.SetInfo($"Train lines {ctx.Fleet.Trains.Count}/{ctx.Fleet.MaxTrains} · research slots {researchSlots}" +
                          (m.ResearchSpeedBonus > 0f ? $" · research +{m.ResearchSpeedBonus * 100f:0}% faster" : "") +
                          $"\nXP from trips, deliveries, contracts, research, new lines and welfare.");

            right.ShowBar(true);
            if (right.Bar != null)
            {
                m.GetLevelProgress(out double into, out double needed);
                right.Bar.SetValue(m.Progress01);
                right.Bar.SetMarker(0, -1f);
                right.Bar.SetText(m.IsMaxLevel ? $"Max level · {m.Xp:0} XP" : $"{into:0} / {needed:0} XP to Lv.{m.Level + 1}");
            }

            right.BeginRows();
            int shown = 0;
            for (int lv = m.Level + 1; lv <= m.MaxLevel && shown < 4; lv++, shown++)
            {
                ManagerLevel l = table.Get(lv);
                string rewards = table.DescribeRewards(lv);
                right.AddRow()
                    .SetText($"Lv.{lv}{(l != null && !string.IsNullOrEmpty(l.title) ? $" — {l.title}" : "")}",
                        $"{(string.IsNullOrEmpty(rewards) ? "—" : rewards)} · at {table.XpForLevel(lv)} XP")
                    .SetState(shown == 0, shown > 0);
            }
            if (m.IsMaxLevel) right.AddRow().SetText("Top of the table", "Every level reward is yours.").SetState(true);

            if (m.XpBySource.Count > 0)
            {
                StringBuilder sb = new StringBuilder();
                foreach (var kv in m.XpBySource)
                {
                    if (sb.Length > 0) sb.Append(" · ");
                    sb.Append($"{kv.Key} {kv.Value:0}");
                }
                right.AddRow().SetText($"Total {m.Xp:0} XP", sb.ToString());
            }
            right.EndRows();
            right.HideFootersFrom(0);
        }
    }
}
