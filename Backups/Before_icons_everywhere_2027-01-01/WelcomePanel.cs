using System;
using System.Linq;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Welcome back: opens by itself after a longer absence (game closed, or the PC asleep) and lists what the trains did
    /// (<see cref="AwayReport"/>). Also tells the player when a save was damaged and an older copy had to be loaded.
    /// </summary>
    public sealed class WelcomePanel : WidgetPanel
    {
        public override WidgetPanelId Id => WidgetPanelId.Welcome;
        public override string Title => "Welcome back";

        /// <summary>True when there is something to show.</summary>
        public static bool HasNews(GameContext ctx) => ctx != null && (ctx.Away != null || NoticeText(ctx) != null);

        private bool shown;

        protected override void OnOpened() => shown = true;

        protected override void OnClosed()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || !shown) return; // the HUD closes every window once at the start
            shown = false;
            ctx.Away = null; // seen
            ctx.StartNotice = SaveLoadResult.Loaded;
        }

        protected override void Refresh(GameContext ctx, TrainState train)
        {
            if (left == null) return;
            AwayReport away = ctx.Away;
            string notice = NoticeText(ctx);

            left.SetHeader(away != null ? $"You were away for {UiFormat.Duration(away.Time.AwaySeconds)}" : "About your save");
            left.ShowBar(false);
            left.SetInfo(notice);

            left.BeginRows();
            if (away != null) Rows(ctx, away);
            left.EndRows();
            left.SetFooter(0, "Go on", () => Hud?.ClosePanel(this), true, UiButtonStyle.Main);
            left.HideFootersFrom(1);
        }

        private void Rows(GameContext ctx, AwayReport away)
        {
            if (away.Trips > 0)
            {
                UiListRow row = left.AddRow();
                row.SetText("Earned", $"{row.LineIcon("money")}{Stat.Good($"+${away.Earned}")} {UiFormat.Count(away.Trips)} trips").SetState(true);
            }
            if (away.BrokeDown.Count > 0)
                left.AddRow().SetText("Broke down", $"{string.Join(", ", away.BrokeDown)}: too fast for too long");
            if (away.Materials.Count > 0)
            {
                UiListRow row = left.AddRow();
                row.SetText("Materials", string.Join("\n", away.Materials.Select(m =>
                    row.LineIcon(m.resource.Id) + Stat.Of(m.resource, $"+{UiFormat.Count(m.amount)} {m.resource.DisplayName}", StatKind.Good))));
            }
            if (away.ManagerLevelsGained > 0)
                left.AddRow().SetText($"Manager Lv.{ctx.Manager.Level}", ctx.Manager.Title)
                    .SetButtonA("Look", () => { Hud?.GetPanel<ProfilePanel>()?.ShowTab(ProfileTab.Manager); Hud?.OpenPanel(WidgetPanelId.Profile); }, true, UiButtonStyle.Accent);
            if (away.Research.Count > 0)
                left.AddRow().SetText("Research finished", string.Join(", ", away.Research))
                    .SetButtonA("Look", () => Hud?.OpenPanel(WidgetPanelId.Research), true, UiButtonStyle.Accent);
            if (away.NewStations.Count > 0)
                left.AddRow().SetText("New stations", string.Join(", ", away.NewStations))
                    .SetButtonA("Map", () => Hud?.OpenPanel(WidgetPanelId.Map), true, UiButtonStyle.Accent);
            if (away.NewWelfareLevel > 0)
                left.AddRow().SetText($"Region Welfare Lv.{away.NewWelfareLevel}");
            if (away.Towns.Count > 0)
                left.AddRow().SetText("Towns grew", string.Join(", ", away.Towns.Select(t => $"{UiFormat.Short(ctx.Network.Name(t.Key))} Lv.{t.Value}")));
            if (away.Ended.Count > 0)
                left.AddRow().SetText("Your decisions ran out", string.Join(", ", away.Ended));
            int ready = ctx.Quests.CountClaimableQuests();
            if (ready > 0)
                left.AddRow().SetText($"{ready} contract{(ready > 1 ? "s" : "")} finished")
                    .SetButtonA("Look", () => Hud?.OpenPanel(WidgetPanelId.Quests), true, UiButtonStyle.Accent);
        }

        /// <summary>What the player should know about how the save was loaded; null when all went well.</summary>
        private static string NoticeText(GameContext ctx)
        {
            switch (ctx.StartNotice)
            {
                case SaveLoadResult.LoadedOlderCopy:
                    return $"Your last save was damaged, so the copy from {SaveTime(ctx.Saves.LoadedFrom)} was loaded. The damaged file is kept.";
                case SaveLoadResult.AllDamaged:
                    return "Your save could not be read, so a new game was started. The files are in the folder \"damaged\" (Settings, Saves, Open folder).";
                case SaveLoadResult.TooNew:
                    return "Your save is from a newer version of the game, so a new game was started. Update the game to use it again: it is in the folder \"damaged\".";
                default:
                    return null;
            }
        }

        /// <summary>"today 14:25", "yesterday 21:03", "22 Dec 18:40".</summary>
        public static string SaveTime(DateTime local)
        {
            double days = (DateTime.Now.Date - local.Date).TotalDays;
            string clock = local.ToString("HH:mm");
            return days == 0d ? $"today {clock}" : days == 1d ? $"yesterday {clock}" : local.ToString("d MMM ") + clock;
        }
    }
}
