using TrainIdle.Core;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Settings (left rail): widget display options on the left; developer tools (time scale,
    /// +1h offline, manual save) on the right, shown only in the Editor and Development builds.
    /// </summary>
    public sealed class SettingsPanel : WidgetPanel
    {
        public override WidgetPanelId Id => WidgetPanelId.Settings;
        public override string Title => "Settings";

        protected override void Refresh(GameContext ctx, TrainState train)
        {
            RefreshWidget();
            RefreshDeveloper(ctx);
        }

        private void RefreshWidget()
        {
            if (left == null) return;
            left.SetHeader("Widget");
            left.ShowBar(false);
            left.SetInfo("The game saves automatically and keeps running while you are away (up to 12 h).");

            DesktopWidgetWindow window = DesktopWidgetWindow.Instance;
            left.BeginRows();
            if (window != null)
            {
                bool editorPreview = UnityEngine.Application.isEditor;
                bool on = editorPreview ? window.ShowSimulatedDesktop : window.IsOverlayActive;
                left.AddRow()
                    .SetText(editorPreview ? "Desktop preview" : "Desktop overlay",
                        editorPreview ? "Starry stand-in for your desktop (F11)." : "Borderless, always on top, click-through (F11).")
                    .SetButtonA(on ? "ON" : "OFF", () =>
                    {
                        window.ToggleOverlayMode();
                        RefreshNow();
                    }, true, on ? UiButtonStyle.Accent : UiButtonStyle.Secondary);
            }
            left.AddRow().SetText("Audio", "Music and sound settings arrive with audio.")
                .SetButtonA("Soon", null, false, UiButtonStyle.Secondary).SetState(false, true);
            left.EndRows();
            left.HideFootersFrom(0);
        }

        private void RefreshDeveloper(GameContext ctx)
        {
            if (right == null) return;
            right.SetHeader("Developer");
            right.ShowBar(false);
            right.BeginRows();
            if (!UiFormat.IsDevBuild)
            {
                right.SetInfo("Developer tools are hidden in release builds.");
                right.EndRows();
                right.HideFootersFrom(0);
                return;
            }

            right.SetInfo("Editor / Development builds only.");
            double scale = ctx.Ticks.TimeScale;
            right.AddRow()
                .SetText("Time scale", $"Simulation runs at {scale:0}x.")
                .SetButtonA($"{scale:0}x", () =>
                {
                    double cur = ctx.Ticks.TimeScale;
                    // Trips are 5-20 minutes long, so a 60x step helps test a whole route quickly.
                    ctx.Ticks.TimeScale = cur < 2d ? 5d : (cur < 10d ? 20d : (cur < 30d ? 60d : 1d));
                    RefreshNow();
                }, true, UiButtonStyle.Secondary);
            right.AddRow()
                .SetText("Simulate +1h offline", "Runs the offline catch-up for one hour.")
                .SetButtonA("+1h", () =>
                {
                    BigNumber before = ctx.Wallet.Money;
                    ctx.Offline.Apply(ctx.Time.UtcNow.AddSeconds(-3600d), ctx.Time, ctx.Ticks);
                    BigNumber gained = ctx.Wallet.Money - before;
                    string salvage = ctx.Encounters != null && !string.IsNullOrEmpty(ctx.Encounters.LastOfflineSalvageSummary)
                        ? $" • {ctx.Encounters.LastOfflineSalvageSummary}" : "";
                    Toast($"+1h simulated: net ${gained}{salvage}");
                    RefreshNow();
                }, true, UiButtonStyle.Secondary);
            right.AddRow()
                .SetText("Save now", "Writes the save file immediately.")
                .SetButtonA("Save", () =>
                {
                    ctx.Saves.Save();
                    Toast("Game saved.");
                }, true, UiButtonStyle.Secondary);
            right.EndRows();
            right.HideFootersFrom(0);
        }
    }
}
