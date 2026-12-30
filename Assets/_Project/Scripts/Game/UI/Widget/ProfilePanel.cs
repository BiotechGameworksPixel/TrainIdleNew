using TrainIdle.Core;
using TrainIdle.Data;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Profile (left rail, also the map's money tab): conductor totals on the left,
    /// region welfare progress, unlocks and new-line bonuses on the right.
    /// </summary>
    public sealed class ProfilePanel : WidgetPanel
    {
        public override WidgetPanelId Id => WidgetPanelId.Profile;
        public override string Title => "Profile";

        protected override void Refresh(GameContext ctx, TrainState train)
        {
            RefreshConductor(ctx, train);
            RefreshRegion(ctx);
        }

        private void RefreshConductor(GameContext ctx, TrainState train)
        {
            if (left == null) return;
            BigNumber gross = BigNumber.Zero;
            BigNumber wear = BigNumber.Zero;
            int trips = 0;
            foreach (TrainState t in ctx.Fleet.Trains)
            {
                gross += ctx.Fleet.EstimateIncomePerMinute(t);
                wear += ctx.Fleet.EstimateMaintenanceCostPerMinute(t);
                trips += t.tripsCompleted;
            }
            BigNumber net = gross > wear ? gross - wear : BigNumber.Zero;

            left.SetHeader(ctx.Manager != null && ctx.Manager.HasLevelTable ? $"{ctx.Manager.Title} (Manager Lv.{ctx.Manager.Level})" : "Conductor");
            left.ShowBar(false);
            left.SetInfo(
                $"Money ${ctx.Wallet.Money}\n" +
                $"Income +${net}/min net (trains +${gross}/min, Auto-Repair -${wear}/min)\n" +
                $"Lifetime earned ${ctx.Wallet.LifetimeEarned}");

            left.BeginRows();
            left.AddRow().SetKey("lines").SetText($"Train lines {ctx.Fleet.Trains.Count}/{ctx.Fleet.MaxTrains}",
                $"{UiFormat.Count(trips)} trips completed · {ManagerLine(ctx)}");
            foreach (TrainState t in ctx.Fleet.Trains)
            {
                TrainState line = t;
                LocomotiveDef loco = ctx.Fleet.GetLocomotive(t);
                bool selected = t == train;
                left.AddRow().SetKey(selected ? "shown" : "line")
                    .SetIcon(loco != null ? (loco.Icon != null ? loco.Icon : loco.SideViewSprite) : null)
                    .SetText($"{t.name} — {(loco != null ? loco.DisplayName : "?")}",
                        $"{UiFormat.TrainStatus(ctx, t)}\n+${ctx.Fleet.EstimateLine(t).NetPerMinute}/min")
                    .SetButtonA(selected ? "Shown" : "Show", () => ctx.Fleet.SelectTrain(line.id), !selected, UiButtonStyle.Secondary)
                    .SetState(selected);
            }
            left.EndRows();
            left.HideFootersFrom(0);
        }

        private void RefreshRegion(GameContext ctx)
        {
            if (right == null) return;
            RegionDef region = UiFormat.FirstRegion(ctx);
            if (region == null)
            {
                right.SetHeader("Region");
                right.SetInfo("No region.");
                right.ShowBar(false);
                right.BeginRows();
                right.EndRows();
                right.HideFootersFrom(0);
                return;
            }

            int welfare = ctx.Development.GetRegionWelfareLevel(region);
            int rail = ctx.Development.GetRegionRailLevel(region);
            double delivered = ctx.Development.GetRegionCargo(region.Id);
            double target = ctx.Development.GetRegionNextCargoTarget(region);
            StationDef next = ctx.Access != null ? ctx.Access.GetNextWelfareUnlock(region) : null;

            right.SetHeader($"{region.DisplayName}  Welfare {welfare} • Rail {rail}");
            right.SetInfo(next != null
                ? $"Next unlock: {next.DisplayName} at Welfare {next.RequiredWelfareLevel}."
                : "Every welfare unlock in this region is open.");
            right.ShowBar(true);
            if (right.Bar != null)
            {
                right.Bar.SetValue(ctx.Development.GetRegionWelfareProgress01(region));
                right.Bar.SetMarker(0, -1f);
                right.Bar.SetText($"Freight {UiFormat.Count(delivered)} / {UiFormat.Count(target)}");
            }

            right.BeginRows();
            if (ctx.NewLines != null)
            {
                foreach (string id in ctx.NewLines.ActiveStations)
                {
                    StationDef st = ctx.Network.GetStation(id);
                    double bonus = ctx.NewLines.GetBonus(id);
                    right.AddRow().SetKey("newline")
                        .SetIcon(st != null ? st.Icon : null)
                        .SetText($"NEW line: {ctx.Network.Name(id)} +{bonus * 100d:0}%",
                            $"Fades out over {UiFormat.Duration(ctx.NewLines.GetRemainingSeconds(id))}")
                        .SetBar((float)(ctx.NewLines.Peak > 0d ? bonus / ctx.NewLines.Peak : 0d))
                        .SetState(true);
                }
            }
            right.EndRows("No new-line bonuses active.");
            right.HideFootersFrom(0);
        }
    
        private static string ManagerLine(GameContext ctx)
        {
            ManagerProgression m = ctx.Manager;
            if (m == null || !m.HasLevelTable) return $"Conductor XP {(ctx.Quests != null ? ctx.Quests.ClaimedConductorXp : 0)}";
            m.GetLevelProgress(out double into, out double needed);
            return m.IsMaxLevel ? $"Manager Lv.{m.Level} (max)" : $"Manager Lv.{m.Level} · {UiFormat.Count(into)}/{UiFormat.Count(needed)} XP";
        }
    }
}
