using System.Collections.Generic;
using System.Text;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Quests (left rail): active and claimable contracts.
    /// </summary>
    public sealed class QuestsPanel : WidgetPanel
    {
        public override WidgetPanelId Id => WidgetPanelId.Quests;
        public override string Title => "Contracts";

        protected override void Refresh(GameContext ctx, TrainState train)
        {
            if (left == null) return;
            left.SetHeader(null); // the window's title says it
            left.ShowBar(false);
            if (ctx.Quests == null)
            {
                left.SetInfo(null);
                left.BeginRows();
                left.EndRows("No contracts.");
                left.HideFootersFrom(0);
                return;
            }

            left.SetInfo(null);

            left.BeginRows();
            List<QuestDef> quests = ctx.Quests.GetActiveAndClaimableQuests();
            for (int i = 0; i < quests.Count; i++)
            {
                QuestDef q = quests[i];
                bool claimable = ctx.Quests.CanClaim(q);
                float prog = ctx.Quests.GetQuestProgress01(q);

                StringBuilder sb = new StringBuilder();
                for (int o = 0; o < q.Objectives.Count; o++)
                {
                    if (o > 0) sb.Append('\n');
                    string line = ctx.Quests.FormatObjectiveLine(q, o);
                    ResourceDef what = q.Objectives[o].resource;
                    sb.Append(what != null ? line.Replace(what.DisplayName, Stat.Icon(what) + Stat.Tint(what, what.DisplayName)) : line);
                }

                Sprite icon = q.Icon;
                if (icon == null && q.Objectives.Count > 0 && q.Objectives[0].resource != null)
                    icon = q.Objectives[0].resource.Icon;

                QuestDef quest = q;
                UiListRow row = left.AddRow().SetKey("contract");
                // Beside the button it is clear what the box is, and the title needs the room.
                string pays = Stat.RewardsBeside(q, claimable ? null : "Pays", row.AsideFont, out float paysWidth);
                row.SetAside(pays, paysWidth)
                    .SetIcon(icon)
                    .SetText(q.DisplayName, sb.ToString())
                    .SetTooltip(UiFormat.Lines(q.Description, $"Pays {QuestManager.FormatRewardShort(q)}"))
                    .SetBar(prog)
                    .SetButtonA(claimable ? "Claim!" : null, () =>
                    {
                        ctx.Quests.TryClaim(quest, out string msg);
                        Toast(msg);
                        RefreshNow();
                    }, claimable)
                    .SetState(claimable);
            }
            left.EndRows("No contracts right now.");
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
    }
}
