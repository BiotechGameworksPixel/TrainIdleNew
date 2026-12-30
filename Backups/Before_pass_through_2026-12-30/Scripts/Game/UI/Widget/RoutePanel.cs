using System.Collections.Generic;
using TrainIdle.Data;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Route builder (opened from the map's top-left route icon, or by clicking a station pin):
    /// the active route and the draft stop list on the left, every station with its lock state on the right.
    /// </summary>
    public sealed class RoutePanel : WidgetPanel
    {
        private readonly List<string> draftStops = new List<string>();
        private RouteMode draftMode = RouteMode.PingPong;
        private int draftTrainId = -1;

        public override WidgetPanelId Id => WidgetPanelId.Route;
        public override string Title => "Route";

        /// <summary>Adds a stop to the draft (used by station pins on the map too).</summary>
        public void AddDraftStop(StationDef station)
        {
            if (station == null) return;
            string locked = GameContext.Current?.Access?.GetStationLockReason(station);
            if (locked != null)
            {
                Toast(locked);
                return;
            }
            if (draftStops.Count > 0 && draftStops[draftStops.Count - 1] == station.Id)
            {
                Toast($"{station.DisplayName} is already the last stop.");
                return;
            }
            draftStops.Add(station.Id);
            if (IsOpen) RefreshNow();
        }

        protected override void Refresh(GameContext ctx, TrainState train)
        {
            if (train == null) return;
            if (train.id != draftTrainId)
            {
                // Drafts belong to one train; a brand-new line starts its draft at the station it was built.
                draftTrainId = train.id;
                draftStops.Clear();
                if (train.route != null && train.route.stops.Count == 1) draftStops.Add(train.route.stops[0]);
            }
            RefreshDraft(ctx, train);
            RefreshStations(ctx, train);
        }

        private void RefreshDraft(GameContext ctx, TrainState train)
        {
            if (left == null) return;
            left.SetHeader($"{train.name} — Active and draft route");
            left.ShowBar(false);
            left.SetInfo(
                $"Active: {UiFormat.Route(ctx.Network, FleetManager.LineOf(train).stops, FleetManager.LineOf(train).mode)}\n" +
                $"{UiFormat.TrainStatus(ctx, train)}\n" +
                (draftStops.Count == 0
                    ? "Draft: add stations from the list or click pins on the map."
                    : $"Draft: {UiFormat.Route(ctx.Network, draftStops, draftMode)}"));

            left.BeginRows();
            for (int i = 0; i < draftStops.Count; i++)
            {
                int index = i;
                StationDef st = ctx.Network.GetStation(draftStops[i]);
                left.AddRow()
                    .SetIcon(st != null ? st.Icon : null)
                    .SetText($"{i + 1}. {(st != null ? st.DisplayName : draftStops[i])}")
                    .SetButtonA("Remove", () =>
                    {
                        if (index < draftStops.Count) draftStops.RemoveAt(index);
                        RefreshNow();
                    }, true, UiButtonStyle.Danger);
            }
            left.EndRows("No draft stops yet.");

            left.SetFooter(0, draftMode == RouteMode.PingPong ? "Ping-Pong" : "Loop", () =>
            {
                draftMode = draftMode == RouteMode.PingPong ? RouteMode.Loop : RouteMode.PingPong;
                RefreshNow();
            }, true, UiButtonStyle.Secondary);
            left.SetFooter(1, "Clear", () =>
            {
                draftStops.Clear();
                RefreshNow();
            }, draftStops.Count > 0, UiButtonStyle.Secondary);
            left.SetFooter(2, "Apply Route", () =>
            {
                RouteData candidate = new RouteData { mode = draftMode, stops = new List<string>(draftStops) };
                if (!ctx.Fleet.TrySetRoute(train.id, candidate, out string reason))
                {
                    Toast(reason);
                    return;
                }
                draftStops.Clear();
                Toast(UiFormat.NewLine(ctx, train));
                RefreshNow();
            }, draftStops.Count >= 2, UiButtonStyle.Main);
            left.HideFootersFrom(3);

            // The map outlines the draft with marching ants while it's being planned.
            RoutePlanPreview.Set(draftStops, draftMode);
        }

        protected override void OnClosed() => RoutePlanPreview.Clear();

        private void RefreshStations(GameContext ctx, TrainState train)
        {
            if (right == null) return;
            right.SetHeader("Stations");
            right.ShowBar(false);

            RegionDef region = UiFormat.FirstRegion(ctx);
            StationDef next = region != null && ctx.Access != null ? ctx.Access.GetNextWelfareUnlock(region) : null;
            right.SetInfo(next != null ? $"Next unlock: {next.DisplayName} at Welfare {next.RequiredWelfareLevel}." : null);

            right.BeginRows();
            foreach (StationDef st in ctx.Network.Stations)
            {
                if (ctx.Access != null && !ctx.Access.IsStationVisible(st)) continue;
                StationDef station = st;
                string lockReason = ctx.Access != null ? ctx.Access.GetStationLockReason(st) : null;
                string lockTag = ctx.Access != null ? ctx.Access.GetStationLockTag(st) : null;
                double bonus = ctx.NewLines != null ? ctx.NewLines.GetBonus(st.Id) : 0d;
                int level = ctx.Development.GetStationLevel(st);

                string sub;
                string town = UiFormat.Town(ctx, st);
                if (lockReason != null) sub = lockReason;
                else if (bonus > 0.005d) sub = $"Town Lv.{level} • NEW line +{bonus * 100d:0}% for {UiFormat.Duration(ctx.NewLines.GetRemainingSeconds(st.Id))}";
                else sub = $"Town Lv.{level}";
                sub = $"{sub}\n{town}";

                right.AddRow()
                    .SetIcon(st.Icon)
                    .SetText(st.DisplayName, sub)
                    .SetBar(lockReason == null ? ctx.Development.GetStationProgress01(st) : -1f)
                    .SetButtonA(lockTag == null ? "+ Add" : UiFormat.ShortLockTag(lockTag), () => AddDraftStop(station),
                        lockTag == null)
                    .SetState(lockTag == null && bonus > 0.005d, lockTag != null);
            }
            right.EndRows("No stations.");
            right.HideFootersFrom(0);
        }
    }
}
