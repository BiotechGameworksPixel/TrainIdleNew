using System.Collections.Generic;
using System.Text;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Quests (left rail): active and claimable contracts on the left, the current travel event
    /// with its two choices on the right.
    /// </summary>
    public sealed class QuestsPanel : WidgetPanel
    {
        public override WidgetPanelId Id => WidgetPanelId.Quests;
        public override string Title => "Contracts and Events";

        protected override void Refresh(GameContext ctx, TrainState train)
        {
            RefreshContracts(ctx);
            RefreshEvent(ctx, train);
        }

        private void RefreshContracts(GameContext ctx)
        {
            if (left == null) return;
            left.SetHeader("Contracts");
            left.ShowBar(false);
            if (ctx.Quests == null)
            {
                left.SetInfo(null);
                left.BeginRows();
                left.EndRows("No contracts.");
                left.HideFootersFrom(0);
                return;
            }

            left.SetInfo(ctx.Manager != null && ctx.Manager.HasLevelTable
                ? $"Manager Lv.{ctx.Manager.Level} • contracts give Manager XP • {ctx.Quests.CompletedQuestIds.Count} completed"
                : $"Conductor XP {ctx.Quests.ClaimedConductorXp} • {ctx.Quests.CompletedQuestIds.Count} completed");

            left.BeginRows();
            List<QuestDef> quests = ctx.Quests.GetActiveAndClaimableQuests();
            for (int i = 0; i < quests.Count; i++)
            {
                QuestDef q = quests[i];
                bool claimable = ctx.Quests.CanClaim(q);
                float prog = ctx.Quests.GetQuestProgress01(q);

                StringBuilder sb = new StringBuilder();
                if (!string.IsNullOrEmpty(q.Description)) sb.Append(q.Description).Append('\n');
                for (int o = 0; o < q.Objectives.Count; o++)
                {
                    if (o > 0) sb.Append('\n');
                    sb.Append(ctx.Quests.FormatObjectiveLine(q, o));
                }
                sb.Append("\nPays ").Append(QuestManager.FormatRewardShort(q));

                Sprite icon = q.Icon;
                if (icon == null && q.Objectives.Count > 0 && q.Objectives[0].resource != null)
                    icon = q.Objectives[0].resource.Icon;

                QuestDef quest = q;
                left.AddRow()
                    .SetIcon(icon)
                    .SetText(q.DisplayName, sb.ToString())
                    .SetBar(prog)
                    .SetButtonA(claimable ? "Claim!" : $"{Mathf.FloorToInt(prog * 100f)}%", () =>
                    {
                        ctx.Quests.TryClaim(quest, out string msg);
                        Toast(msg);
                        RefreshNow();
                    }, claimable)
                    .SetState(claimable);
            }
            left.EndRows("No open contracts right now.");
            int ready = ctx.Quests.CountClaimableQuests();
            if (ready > 1)
                left.SetFooter(0, $"Claim all {ready}", () =>
                {
                    ctx.Quests.ClaimAll(out string all);
                    Toast(all);
                    RefreshNow();
                }, true, UiButtonStyle.Main);
            left.HideFootersFrom(ready > 1 ? 1 : 0);
        }

        private void RefreshEvent(GameContext ctx, TrainState train)
        {
            if (right == null) return;
            right.SetHeader("Travel Event");
            right.BeginRows();
            right.EndRows();
            right.ShowList(false);

            ActiveTravelEvent ev = ctx.Encounters != null ? ctx.Encounters.CurrentEvent : default;
            if (!ev.IsActive)
            {
                right.ShowBar(false);
                right.SetInfo("The line is clear. Events pop up while the train travels.");
                right.HideFootersFrom(0);
                return;
            }

            TravelEventDef def = ev.Definition;
            right.SetInfo($"{def.DisplayName}\n{def.Description}");
            right.ShowBar(true);
            if (right.Bar != null)
            {
                right.Bar.SetValue(ev.TotalSeconds > 0.01f ? ev.RemainingSeconds / ev.TotalSeconds : 0f);
                right.Bar.SetMarker(0, -1f);
                right.Bar.SetText($"{ev.RemainingSeconds:0}s left");
            }

            string costTag = def.ChoiceAMoneyCost > 0d && !def.ChoiceALabel.Contains("$") ? $" (-${def.ChoiceAMoneyCost:0})" : "";
            bool canA = def.ChoiceAMoneyCost <= 0d || ctx.Wallet.CanAfford(new BigNumber(def.ChoiceAMoneyCost));
            right.SetFooter(0, def.ChoiceALabel + costTag, () => Resolve(ctx, train, true), canA, UiButtonStyle.Main);
            right.SetFooter(1, def.ChoiceBLabel, () => Resolve(ctx, train, false), true, UiButtonStyle.Secondary);
            right.HideFootersFrom(2);
        }

        private void Resolve(GameContext ctx, TrainState train, bool chooseA)
        {
            if (ctx.Encounters == null) return;
            ctx.Encounters.TryResolveTravelEvent(train.id, chooseA, out string summary);
            Toast(summary);
            RefreshNow();
        }
    }
}
