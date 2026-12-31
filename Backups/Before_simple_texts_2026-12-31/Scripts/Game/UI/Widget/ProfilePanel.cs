using System.Collections.Generic;
using System.Text;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    public enum ProfileTab { Lines, Manager, Region }

    /// <summary>
    /// Profile (left rail, also the map's money tab), in three tabs. Lines: the money and every train line with what it needs,
    /// and the button for a new one. Manager: level, XP and what the next levels bring. Region: welfare progress, unlocks and
    /// new-line bonuses. One line in full is in the <see cref="FleetPanel"/>.
    /// </summary>
    public sealed class ProfilePanel : WidgetPanel
    {
        public override WidgetPanelId Id => WidgetPanelId.Profile;
        public override string Title => "Profile";

        [Header("Tabs")]
        [Tooltip("Lines, Manager, Region.")]
        [SerializeField] private UiButton[] tabButtons = new UiButton[0];
        [SerializeField] private PanelColumn managerColumn;

        private static readonly string[] TabNames = { "Lines", "Manager", "Region" };
        private ProfileTab tab = ProfileTab.Lines;

        public bool HasTabs => managerColumn != null && tabButtons.Length >= TabNames.Length;

        public void ConfigureTabs(UiButton[] tabs, PanelColumn manager)
        {
            tabButtons = tabs; managerColumn = manager;
        }

        public override string TourTab
        {
            get => HasTabs ? TabNames[(int)tab] : null;
            set { int i = System.Array.IndexOf(TabNames, value); if (i >= 0) ShowTab((ProfileTab)i); }
        }

        /// <summary>Goes to a tab; the window opens on it if it is closed.</summary>
        public void ShowTab(ProfileTab which)
        {
            tab = which;
            if (IsOpen) { RefreshNow(); FitNow(); }
        }

        protected override void Refresh(GameContext ctx, TrainState train)
        {
            if (!HasTabs) return;
            for (int i = 0; i < TabNames.Length; i++)
            {
                ProfileTab t = (ProfileTab)i;
                bool open = t == tab;
                tabButtons[i].Set(TabNames[i], () => ShowTab(t), true, open ? UiButtonStyle.Accent : UiButtonStyle.Secondary).SetChosen(open);
            }
            Show(left, tab == ProfileTab.Lines);
            Show(managerColumn, tab == ProfileTab.Manager);
            Show(right, tab == ProfileTab.Region);
            if (tab == ProfileTab.Lines) RefreshLines(ctx, train);
            else if (tab == ProfileTab.Manager) RefreshManager(ctx);
            else RefreshRegion(ctx);
        }

        private static void Show(PanelColumn column, bool on)
        {
            if (column != null && column.gameObject.activeSelf != on) column.gameObject.SetActive(on);
        }

        // ------------------------------------------------------------------ Lines

        private void RefreshLines(GameContext ctx, TrainState selected)
        {
            if (left == null) return;
            FleetManager fleet = ctx.Fleet;
            BigNumber gross = BigNumber.Zero, repair = BigNumber.Zero;
            int trips = 0;
            foreach (TrainState t in fleet.Trains)
            {
                gross += fleet.EstimateIncomePerMinute(t);
                repair += fleet.EstimateMaintenanceCostPerMinute(t);
                trips += t.tripsCompleted;
            }
            BigNumber net = gross > repair ? gross - repair : BigNumber.Zero;
            int urgent = TrainAttentionRules.CountUrgent(ctx);

            left.SetHeader(ctx.Manager != null && ctx.Manager.HasLevelTable ? $"{ctx.Manager.Title} (Manager Lv.{ctx.Manager.Level})" : "Conductor");
            left.ShowBar(false);
            left.SetInfo(
                $"Money ${ctx.Wallet.Money}\n" +
                $"Income +${net}/min" + (repair > BigNumber.Zero ? $" · Auto-Repair -${repair}\n" : "\n") +
                $"Earned so far ${ctx.Wallet.LifetimeEarned} · {UiFormat.Count(trips)} trips\n" +
                $"Train lines {fleet.Trains.Count}/{fleet.MaxTrains}" + (urgent > 0 ? $" · {urgent} need{(urgent > 1 ? "" : "s")} you" : ""));

            left.BeginRows();
            foreach (TrainState t in fleet.Trains)
            {
                TrainState line = t;
                LocomotiveDef loco = fleet.GetLocomotive(t);
                TrainAttention flags = TrainAttentionRules.Evaluate(ctx, t);
                bool shown = t == selected;
                LineEstimate e = fleet.EstimateLine(t);

                StringBuilder sub = new StringBuilder();
                if (e.IsValid) sub.Append($"+${e.NetPerMinute}/min\n");
                sub.Append(flags != TrainAttention.None ? $"Needs: {TrainAttentionRules.Describe(flags)}" : UiFormat.TrainStatus(ctx, t));

                UiListRow row = left.AddRow()
                    .SetIcon(loco != null ? (loco.Icon != null ? loco.Icon : loco.SideViewSprite) : null)
                    .SetText($"{t.name} · {(loco != null ? loco.DisplayName : "?")} Lv.{t.locomotiveLevel}", sub.ToString())
                    .SetButtonA("Open", () => { fleet.SelectTrain(line.id); Hud?.OpenPanel(WidgetPanelId.Fleet); }, true, UiButtonStyle.Accent)
                    .SetState(shown || TrainAttentionRules.IsUrgent(flags));
                if (LineFix.TryGet(Hud, ctx, line, flags, out string label, out System.Action fix))
                    row.SetKey("needs").SetButtonB(label, () => { fix(); RefreshNow(); }, true, UiButtonStyle.Accent);
                else if (!shown)
                    row.SetKey("line").SetButtonB("Show", () => { fleet.SelectTrain(line.id); RefreshNow(); }, true, UiButtonStyle.Secondary);
                else row.SetKey("shown");
            }
            bool free = fleet.Trains.Count < fleet.MaxTrains;
            string more = free ? null : MoreLines(ctx);
            if (more != null) left.AddRow().SetKey("more").SetText("More train lines", more);
            left.EndRows("No train lines.");
            left.SetFooter(0, free ? "Start a new line" : "No free line", () => Hud?.OpenShop(ShopTab.Locomotives), free, UiButtonStyle.Main);
            left.HideFootersFrom(1);
        }

        /// <summary>What brings the next line, read from the Manager's levels and the tech tree. Null when nothing does.</summary>
        public static string MoreLines(GameContext ctx)
        {
            List<string> ways = new List<string>();
            ManagerProgression m = ctx.Manager;
            if (m != null && m.HasLevelTable)
                for (int lv = m.Level + 1; lv <= m.MaxLevel; lv++)
                    if (m.Table.Get(lv) is ManagerLevel l && l.trainLines > 0) { ways.Add($"Manager Lv.{lv}"); break; }
            if (ctx.Tech != null)
            {
                TechSlot next = null;
                foreach (TechTreeDef tree in ctx.Tech.Trees)
                    foreach (TechSlot s in tree.Slots)
                        if (s != null && s.grantsTrainLines > 0 && !ctx.Tech.IsSlotResearched(s.id) && ctx.Tech.IsKnown(tree, s)
                            && (next == null || s.tier < next.tier)) next = s;
                if (next != null) ways.Add($"researching {next.Title}");
            }
            return ways.Count > 0 ? $"The next one comes with {string.Join(", or with ", ways)}." : null;
        }

        // ------------------------------------------------------------------ Manager

        private void RefreshManager(GameContext ctx)
        {
            if (managerColumn == null) return;
            ManagerProgression m = ctx.Manager;
            if (m == null || !m.HasLevelTable)
            {
                managerColumn.SetHeader("Manager");
                managerColumn.SetInfo("No Manager level table (GameBalance ▸ Manager Levels). Run TrainIdle ▸ Setup ▸ Ensure Manager Levels.");
                managerColumn.ShowBar(false);
                managerColumn.BeginRows();
                managerColumn.EndRows();
                managerColumn.HideFootersFrom(0);
                return;
            }

            ManagerLevelsDef table = m.Table;
            managerColumn.SetHeader($"{m.Title} — Manager Lv.{m.Level}/{m.MaxLevel}");
            int researchSlots = ctx.Tech != null ? ctx.Tech.ResearchSlotCount : 0;
            managerColumn.SetInfo($"Train lines {ctx.Fleet.Trains.Count}/{ctx.Fleet.MaxTrains} · research slots {researchSlots}" +
                          (m.ResearchSpeedBonus > 0f ? $" · research +{m.ResearchSpeedBonus * 100f:0}% faster" : ""));

            managerColumn.ShowBar(true);
            if (managerColumn.Bar != null)
            {
                m.GetLevelProgress(out double into, out double needed);
                managerColumn.Bar.SetValue(m.Progress01);
                managerColumn.Bar.SetMarker(0, -1f);
                managerColumn.Bar.SetText(m.IsMaxLevel ? $"Max level · {m.Xp:0} XP" : $"{UiFormat.Count(into)} / {UiFormat.Count(needed)} XP to Lv.{m.Level + 1}");
            }

            managerColumn.BeginRows();
            int shown = 0;
            for (int lv = m.Level + 1; lv <= m.MaxLevel && shown < 4; lv++, shown++)
            {
                ManagerLevel l = table.Get(lv);
                string rewards = table.DescribeRewards(lv);
                managerColumn.AddRow().SetKey("level")
                    .SetText($"Lv.{lv}{(l != null && !string.IsNullOrEmpty(l.title) ? $" — {l.title}" : "")}",
                        $"{(string.IsNullOrEmpty(rewards) ? "—" : rewards)} · at {UiFormat.Count(table.XpForLevel(lv))} XP")
                    .SetState(shown == 0, shown > 0);
            }
            if (m.IsMaxLevel) managerColumn.AddRow().SetKey("level").SetText("Top of the table", "Every level reward is yours.").SetState(true);

            if (m.XpBySource.Count > 0)
            {
                StringBuilder sb = new StringBuilder();
                foreach (var kv in m.XpBySource)
                {
                    if (sb.Length > 0) sb.Append(" · ");
                    sb.Append($"{kv.Key} {UiFormat.Count(kv.Value)}");
                }
                managerColumn.AddRow().SetKey("xp").SetText($"Total {UiFormat.Count(m.Xp)} XP", sb.ToString());
            }
            managerColumn.EndRows();
            managerColumn.HideFootersFrom(0);
        }

        // ------------------------------------------------------------------ Region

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
    }
}
