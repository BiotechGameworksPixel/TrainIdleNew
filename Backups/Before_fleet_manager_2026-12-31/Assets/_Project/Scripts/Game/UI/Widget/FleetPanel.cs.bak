using System.Text;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Fleet (train rail ▸ Train lines button; the arrows on the control panel switch between lines).
    /// - Left: every train line — status, next stop, income per minute, share of time resting and "needs attention"
    ///   flags with a one-click fix (Route, Hold, Wagon). "Show" makes it the selected train.
    /// - Right: the Manager (Conductor) — level, title, XP bar, what the next levels unlock, and where XP came from.
    /// </summary>
    public sealed class FleetPanel : WidgetPanel
    {
        public override WidgetPanelId Id => WidgetPanelId.Fleet;
        public override string Title => "Fleet and Manager";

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
            foreach (TrainState t in fleet.Trains) total += fleet.EstimateLine(t).NetPerMinute;
            int urgent = TrainAttentionRules.CountUrgent(ctx);

            left.SetHeader($"Train lines {fleet.Trains.Count}/{fleet.MaxTrains}");
            left.ShowBar(false);
            left.SetInfo(urgent > 0
                ? $"{urgent} line{(urgent > 1 ? "s need" : " needs")} attention · all lines +${total}/min"
                : $"All lines running · +${total}/min");

            left.BeginRows();
            for (int i = 0; i < fleet.Trains.Count; i++)
            {
                TrainState t = fleet.Trains[i];
                TrainState line = t;
                LocomotiveDef loco = fleet.GetLocomotive(t);
                TrainAttention flags = TrainAttentionRules.Evaluate(ctx, t);
                bool isSelected = t == selected;
                LineEstimate e = fleet.EstimateLine(t);

                StringBuilder sub = new StringBuilder();
                if (flags != TrainAttention.None) sub.Append($"Needs: {TrainAttentionRules.Describe(flags)}\n");
                sub.Append(e.IsValid ? $"{UiFormat.TrainStatus(ctx, t)}\n+${e.NetPerMinute}/min · rests {e.RestShare * 100d:0}%{(e.BusyLoss >= 0.005d ? $"\n{e.Stations} stations · busy towns -{e.BusyLoss * 100d:0}%" : $" · {e.Stations} stations")}" : "No route");
                string title = $"{t.name} · {(loco != null ? loco.DisplayName : "?")} Lv.{t.locomotiveLevel}";

                UiListRow row = left.AddRow()
                    .SetIcon(loco != null ? (loco.Icon != null ? loco.Icon : loco.SideViewSprite) : null)
                    .SetText(title, sub.ToString())
                    .SetButtonA("Upgrades", () => { fleet.SelectTrain(line.id); Hud?.OpenPanel(WidgetPanelId.Train); }, true, UiButtonStyle.Accent)
                    .SetState(isSelected || TrainAttentionRules.IsUrgent(flags));
                bool needs = SetFixButton(ctx, row, line, flags);
                row.SetKey(needs ? "needs" : isSelected ? "line" : "other");
                if (!needs && !isSelected)
                    row.SetButtonB("Show", () => { fleet.SelectTrain(line.id); RefreshNow(); }, true, UiButtonStyle.Secondary);
            }
            left.EndRows("No train lines.");

            bool canCraft = fleet.Trains.Count < fleet.MaxTrains;
            left.SetFooter(0, canCraft ? "Start a new line (Shop ▸ Locomotives)" : "Line limit reached — level up for more",
                () => Hud?.OpenShop(ShopTab.Locomotives), canCraft, UiButtonStyle.Main);
            left.HideFootersFrom(1);
        }

        /// <summary>Button B: the most useful fix for the line's most urgent flag. False when there's nothing to fix.</summary>
        private bool SetFixButton(GameContext ctx, UiListRow row, TrainState line, TrainAttention flags)
        {
            FleetManager fleet = ctx.Fleet;
            if ((flags & (TrainAttention.RunningHot | TrainAttention.TooSlow)) != 0)
            {
                row.SetButtonB((flags & TrainAttention.RunningHot) != 0 ? "Slow down" : "Speed up", () => { fleet.SetSpeedLever(line.id, 0f); fleet.SetBrake(line.id, 0f); RefreshNow(); }, true, UiButtonStyle.Accent);
                return true;
            }
            if ((flags & TrainAttention.NoRoute) != 0)
            {
                row.SetButtonB("Route", () => { fleet.SelectTrain(line.id); Hud?.OpenRoutePlanner(); }, true, UiButtonStyle.Accent);
                return true;
            }
            if ((flags & (TrainAttention.Overloaded | TrainAttention.HoldClogged)) != 0)
            {
                row.SetButtonB("Hold", () => { fleet.SelectTrain(line.id); Hud?.GetPanel<InventoryPanel>()?.ShowTab(InventoryTab.Materials); Hud?.OpenPanel(WidgetPanelId.Inventory); }, true, UiButtonStyle.Accent);
                return true;
            }
            if ((flags & TrainAttention.FreeWagonSlot) != 0)
            {
                row.SetButtonB("Wagon", () => { fleet.SelectTrain(line.id); Hud?.OpenShop(ShopPanel.TabForFreeSlot(fleet, line)); }, true, UiButtonStyle.Accent);
                return true;
            }
            if ((flags & TrainAttention.LineTooLong) != 0)
            {
                row.SetButtonB("Route", () => { fleet.SelectTrain(line.id); Hud?.OpenRoutePlanner(); }, true, UiButtonStyle.Accent);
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
                          (m.ResearchSpeedBonus > 0f ? $" · research +{m.ResearchSpeedBonus * 100f:0}% faster" : ""));

            right.ShowBar(true);
            if (right.Bar != null)
            {
                m.GetLevelProgress(out double into, out double needed);
                right.Bar.SetValue(m.Progress01);
                right.Bar.SetMarker(0, -1f);
                right.Bar.SetText(m.IsMaxLevel ? $"Max level · {m.Xp:0} XP" : $"{UiFormat.Count(into)} / {UiFormat.Count(needed)} XP to Lv.{m.Level + 1}");
            }

            right.BeginRows();
            int shown = 0;
            for (int lv = m.Level + 1; lv <= m.MaxLevel && shown < 4; lv++, shown++)
            {
                ManagerLevel l = table.Get(lv);
                string rewards = table.DescribeRewards(lv);
                right.AddRow().SetKey("level")
                    .SetText($"Lv.{lv}{(l != null && !string.IsNullOrEmpty(l.title) ? $" — {l.title}" : "")}",
                        $"{(string.IsNullOrEmpty(rewards) ? "—" : rewards)} · at {UiFormat.Count(table.XpForLevel(lv))} XP")
                    .SetState(shown == 0, shown > 0);
            }
            if (m.IsMaxLevel) right.AddRow().SetKey("level").SetText("Top of the table", "Every level reward is yours.").SetState(true);

            if (m.XpBySource.Count > 0)
            {
                StringBuilder sb = new StringBuilder();
                foreach (var kv in m.XpBySource)
                {
                    if (sb.Length > 0) sb.Append(" · ");
                    sb.Append($"{kv.Key} {UiFormat.Count(kv.Value)}");
                }
                right.AddRow().SetKey("xp").SetText($"Total {UiFormat.Count(m.Xp)} XP", sb.ToString());
            }
            right.EndRows();
            right.HideFootersFrom(0);
        }
    }
}
