using System.Collections.Generic;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The route being made, in a window beside the big map: Ping-Pong or Loop, its stops, and Cancel / Clear / Apply.
    /// <see cref="MapPanel"/> has the plan and opens and closes this window with it; what the route brings is on the map's side.
    /// </summary>
    public sealed class RoutePanel : WidgetPanel
    {
        [Header("Ping-Pong / Loop (above the stops)")]
        [SerializeField] private UiButton pingPongButton;
        [SerializeField] private UiButton loopButton;

        public override WidgetPanelId Id => WidgetPanelId.Route;
        public override string Title => "New route";

        public void ConfigureMode(UiButton pingPong, UiButton loop)
        {
            pingPongButton = pingPong; loopButton = loop;
        }

        private MapPanel Map => Hud != null ? Hud.GetPanel<MapPanel>() : null;

        /// <summary>Never without the map: that is where you click the stations.</summary>
        private void LateUpdate()
        {
            MapPanel map = Map;
            if (map == null || !map.IsOpen) Hud?.ClosePanel(this);
        }

        protected override void Refresh(GameContext ctx, TrainState train)
        {
            MapPanel map = Map;
            if (train == null || left == null || map == null || !map.IsPlanning) return;
            if (TitleText != null) TitleText.text = map.IsEditing ? "Edit route" : Title;
            pingPongButton?.Set("Ping-Pong", () => map.SetMode(RouteMode.PingPong), true, UiButtonStyle.Secondary).SetChosen(map.DraftMode == RouteMode.PingPong);
            loopButton?.Set("Loop", () => map.SetMode(RouteMode.Loop), true, UiButtonStyle.Secondary).SetChosen(map.DraftMode == RouteMode.Loop);

            RouteData line = map.PlannedLine(ctx);
            left.SetHeader(null);
            left.ShowBar(false);
            left.SetInfo(map.Draft.Count == 1 ? "Click the next station on the map." : null);

            // How busy each town is with this plan running.
            Dictionary<string, TownTraffic> traffic = ctx.Fleet.GetTraffic(train, map.Draft.Count >= 2 ? line : null);
            left.BeginRows();
            for (int i = 0, number = 1; i < line.stops.Count; i++)
            {
                int index = i;
                StationDef st = ctx.Network.GetStation(line.stops[i]);
                string name = st != null ? st.DisplayName : line.stops[i];
                if (line.Passes(i))
                {
                    left.AddRow()
                        .SetText(name, "Drives through")
                        .SetTooltip("Click to stop here")
                        .SetClick(() => map.ToggleStop(index), opens: false)
                        .SetState(false, true);
                    continue;
                }
                traffic.TryGetValue(line.stops[i], out TownTraffic here);
                bool atEnd = i == 0 || (line.mode == RouteMode.PingPong && i == line.stops.Count - 1);
                left.AddRow()
                    .SetText($"{number++}. {name}",
                        st != null ? Stat.Amounts(UiFormat.Lines(UiFormat.FitShort(ctx.Fleet.GetTownFit(train, st)), UiFormat.Busy(ctx.Fleet, here))) : null)
                    .SetTooltip(UiFormat.Lines(st != null ? UiFormat.Orders(ctx.Fleet, st) : null, atEnd ? null : "Click to drive through"))
                    .SetButtonA("✗", () => map.RemoveStopAt(index), true, UiButtonStyle.Danger)
                    .SetClick(atEnd ? null : () => map.ToggleStop(index), opens: false);
            }
            left.EndRows("Click the first station on the map.");

            left.SetFooter(0, "Cancel", map.CancelPlan, true, UiButtonStyle.Danger);
            left.SetFooter(1, "Clear", map.ClearDraft, map.Draft.Count > 0, UiButtonStyle.Secondary);
            left.SetFooter(2, "Apply", () =>
            {
                if (map.ApplyDraft(out string reason)) Toast(UiFormat.NewLine(ctx, train));
                else Toast(reason);
            }, map.CanApply(ctx), UiButtonStyle.Main);
            left.HideFootersFrom(3);
        }
    }
}
