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
            left.SetInfo(notice != null && away != null ? $"{notice}\n{PaceText(ctx, away)}" : notice ?? PaceText(ctx, away));

            left.BeginRows();
            if (away != null) Rows(ctx, away);
            left.EndRows();
            left.SetFooter(0, "Go on", () => Hud?.ClosePanel(this), true, UiButtonStyle.Main);
            left.HideFootersFrom(1);
        }

        private static string PaceText(GameContext ctx, AwayReport away)
        {
            if (away == null) return "";
            OfflineProgress.Result t = away.Time;
            if (!t.WasReduced) return "The trains ran at full pace all the time.";
            string text = $"The trains slow down while you are away: they did {UiFormat.Duration(t.SimulatedSeconds)} of work.";
            if (t.AwaySeconds > t.CountedSeconds) text += $" After {UiFormat.Duration(ctx.Offline.EndSeconds)} they stop.";
            return text;
        }

        private void Rows(GameContext ctx, AwayReport away)
        {
            if (away.Trips > 0)
                left.AddRow().SetText($"+${away.Earned}", $"{UiFormat.Count(away.Trips)} trips · {UiFormat.Count(away.Passengers)} passengers · {UiFormat.Count(away.Cargo)} t of freight").SetState(true);
            if (away.BrokeDown.Count > 0)
                left.AddRow().SetText("Broke down on the way", $"{string.Join(", ", away.BrokeDown)}: driven too fast for too long. The load was lost and the speed lever is back in the middle.");
            if (away.Materials.Count > 0)
                left.AddRow().SetIcon(away.Materials[0].resource.Icon)
                    .SetText("Collected on the way", string.Join(", ", away.Materials.Select(m => $"{UiFormat.Count(m.amount)} {m.resource.DisplayName}")));
            if (away.ManagerLevelsGained > 0)
                left.AddRow().SetText($"Manager Lv.{ctx.Manager.Level}", $"{ctx.Manager.Title}: {away.ManagerLevelsGained} level{(away.ManagerLevelsGained > 1 ? "s" : "")} up. Your Profile shows the rewards.")
                    .SetButtonA("Look", () => { Hud?.GetPanel<ProfilePanel>()?.ShowTab(ProfileTab.Manager); Hud?.OpenPanel(WidgetPanelId.Profile); }, true, UiButtonStyle.Accent);
            if (away.Research.Count > 0)
                left.AddRow().SetText("Research finished", string.Join(", ", away.Research))
                    .SetButtonA("Look", () => Hud?.OpenPanel(WidgetPanelId.Research), true, UiButtonStyle.Accent);
            if (away.NewStations.Count > 0)
                left.AddRow().SetText("New stations", string.Join(", ", away.NewStations))
                    .SetButtonA("Map", () => Hud?.OpenPanel(WidgetPanelId.Map), true, UiButtonStyle.Accent);
            if (away.NewWelfareLevel > 0)
                left.AddRow().SetText($"Region Welfare Lv.{away.NewWelfareLevel}", "The whole region grew.");
            if (away.Towns.Count > 0)
                left.AddRow().SetText("Towns grew", string.Join(", ", away.Towns.Select(t => $"{UiFormat.Short(ctx.Network.Name(t.Key))} Lv.{t.Value}")));
            if (away.Ended.Count > 0)
                left.AddRow().SetText("Your decisions ran out", string.Join(", ", away.Ended));
            int ready = ctx.Quests.CountClaimableQuests();
            if (ready > 0)
                left.AddRow().SetText($"{ready} contract{(ready > 1 ? "s" : "")} finished", "Collect the pay in Contracts.")
                    .SetButtonA("Look", () => Hud?.OpenPanel(WidgetPanelId.Quests), true, UiButtonStyle.Accent);
        }

        /// <summary>What the player should know about how the save was loaded; null when all went well.</summary>
        private static string NoticeText(GameContext ctx)
        {
            switch (ctx.StartNotice)
            {
                case SaveLoadResult.LoadedOlderCopy:
                    return $"Your last save was damaged, so the copy from {SaveTime(ctx.Saves.LoadedFrom)} was loaded. The damaged file is kept in the save folder.";
                case SaveLoadResult.AllDamaged:
                    return "Your save could not be read, and no older copy either, so a new game was started. The files are kept in the folder \"damaged\" (Settings, Saves, Open folder).";
                case SaveLoadResult.TooNew:
                    return "Your save is from a newer version of the game, so a new game was started. The save is kept in the folder \"damaged\": update the game and it can be used again.";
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
