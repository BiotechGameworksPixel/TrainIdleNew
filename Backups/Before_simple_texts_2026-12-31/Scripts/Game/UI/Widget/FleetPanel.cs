using System;
using System.Collections.Generic;
using System.Text;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Fleet manager (train rail, T, F, or a click on the train): everything about the line the player is looking at. It
    /// follows the line arrows.
    /// - Left: the line: where the train is, what it earns, condition, what helps and hurts it, stops, rest, Check-Up,
    ///   Auto-Repair, retiring the line. A button takes the player to another line that needs something.
    /// - Right: a <see cref="TrainPartCard"/> for the locomotive and for each wagon with its level, upgrades and bonuses.
    /// The list of all lines and the Manager are in the <see cref="ProfilePanel"/>.
    /// </summary>
    public sealed class FleetPanel : WidgetPanel
    {
        public override WidgetPanelId Id => WidgetPanelId.Fleet;
        public override string Title => "Fleet manager";

        [Header("Parts of the train")]
        [SerializeField] private TrainPartCard partPrefab;
        [Tooltip("The cards are made in here: the right column's list.")]
        [SerializeField] private RectTransform partsContent;
        [Tooltip("Text colour of what helps the train.")]
        [SerializeField] private Color goodColor = new Color32(0x1E, 0x5E, 0x2E, 0xFF);
        [Tooltip("Text colour of what hurts it.")]
        [SerializeField] private Color badColor = new Color32(0x8E, 0x1F, 0x22, 0xFF);

        private readonly List<TrainPartCard> pool = new List<TrainPartCard>();
        private int usedCards;

        public bool HasParts => partPrefab != null && partsContent != null;

        public void ConfigureParts(TrainPartCard card, RectTransform content)
        {
            partPrefab = card; partsContent = content;
        }

        private int shownTrain = int.MinValue;

        protected override void OnOpened()
        {
            GameContext ctx = GameContext.Current;
            if (ctx?.Fleet != null) shownTrain = ctx.Fleet.SelectedTrainId;
            if (partsContent != null) partsContent.anchoredPosition = new Vector2(partsContent.anchoredPosition.x, 0f);
        }

        protected override void Refresh(GameContext ctx, TrainState train)
        {
            if (train == null) return;
            bool other = shownTrain != train.id;
            shownTrain = train.id;
            LineEstimate line = ctx.Fleet.EstimateLine(train);
            RefreshLine(ctx, train, line);
            RefreshParts(ctx, train, line);
            if (!other || partsContent == null) return;
            partsContent.anchoredPosition = new Vector2(partsContent.anchoredPosition.x, 0f); // another line starts at its locomotive
            FitNow();
        }

        private string Coloured(Buff b) => In(b.Good ? goodColor : badColor, b.Text) + (string.IsNullOrEmpty(b.Drawback) ? "" : In(badColor, $", {b.Drawback}"));

        private static string In(Color c, string text) => $"<color=#{ColorUtility.ToHtmlStringRGB(c)}>{text}</color>";

        private string Lines(List<Buff> buffs)
        {
            StringBuilder sb = new StringBuilder();
            foreach (Buff b in buffs)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(Coloured(b));
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ Left: the line

        private void RefreshLine(GameContext ctx, TrainState train, LineEstimate line)
        {
            if (left == null) return;
            FleetManager fleet = ctx.Fleet;
            TrainStats stats = fleet.GetStats(train);
            int number = 0;
            for (int i = 0; i < fleet.Trains.Count; i++) if (fleet.Trains[i] == train) number = i + 1;
            left.SetHeader(fleet.Trains.Count > 1 ? $"{train.name} - {number}/{fleet.Trains.Count}" : train.name);

            StringBuilder info = new StringBuilder(UiFormat.TrainStatus(ctx, train));
            info.Append($"\n+${line.NetPerMinute}/min · speed {UiFormat.Speed(fleet.GetEffectiveMaxSpeed(train, stats))}");
            if (line.IsValid)
                info.Append($"\n{line.Stations} stations · round {UiFormat.Duration(line.RoundSeconds)}");
            if (stats.PassengerCapacity > 0f) info.Append($"\n{stats.PassengerCapacity:0} seats · comfort x{stats.Comfort:0.00}");
            if (stats.CargoCapacity > 0f) info.Append($"\n{stats.CargoCapacity:0} cargo · {UiFormat.Care(stats.CargoCare)}");
            string driving = UiFormat.Driving(fleet, train);
            if (driving.Length > 0) info.Append($"\n{driving}");
            left.SetInfo(info.ToString());

            RefreshCondition(ctx, train);

            left.BeginRows();
            NeedsRow(ctx, train);
            List<Buff> buffs = TrainBuffs.OfLine(ctx, train, line);
            left.AddRow().SetKey("bonuses").SetText("Bonuses of this line", buffs.Count > 0 ? Lines(buffs) : "None yet. More stations, builds and events give some.");
            StopRow(ctx, train, stats);
            RestRow(ctx, train, line);
            CheckUpRow(ctx, train);
            AutoRepairRow(ctx, train, line);
            RetireRow(ctx, train);
            left.EndRows();

            TrainState needy = null;
            foreach (TrainState t in fleet.Trains)
                if (t != train && TrainAttentionRules.IsUrgent(TrainAttentionRules.Evaluate(ctx, t))) { needy = t; break; }
            left.SetFooter(0, needy != null ? $"{needy.name} needs you" : null, () => { fleet.SelectTrain(needy.id); RefreshNow(); }, true, UiButtonStyle.Main);
        }

        private void RefreshCondition(GameContext ctx, TrainState train)
        {
            left.ShowBar(true);
            if (left.Bar == null) return;
            // Green while fine, orange once wear slows the train, red close to its floor.
            float floor = ctx.Fleet.GetConditionFloor(train);
            float c = (float)train.condition, worn = ctx.Balance != null ? ctx.Balance.wornThreshold : 0.75f;
            bool fine = c >= worn, bad = !fine && c <= Mathf.Lerp(floor, worn, 0.35f);
            left.Bar.SetSegments(fine ? c : 0f, !fine && !bad ? c : 0f, bad ? c : 0f);
            left.Bar.SetMarker(0, floor);
            left.Bar.SetText($"Condition {train.condition * 100d:0}% (floor {floor * 100f:0}%)");
        }

        private void NeedsRow(GameContext ctx, TrainState train)
        {
            TrainAttention flags = TrainAttentionRules.Evaluate(ctx, train);
            if (flags == TrainAttention.None) return;
            UiListRow row = left.AddRow().SetKey("needs")
                .SetText("Needs you", TrainAttentionRules.Describe(flags))
                .SetState(TrainAttentionRules.IsUrgent(flags));
            if (LineFix.TryGet(Hud, ctx, train, flags, out string label, out Action fix))
                row.SetButtonA(label, () => { fix(); RefreshNow(); }, true, UiButtonStyle.Accent);
        }

        private void StopRow(GameContext ctx, TrainState train, TrainStats stats)
        {
            if (stats.LoadSeconds <= 0f) return; // nothing to load yet
            double full = ctx.Fleet.GetStopSeconds(stats);
            StopPhase phase = FleetManager.GetStopPhase(train);
            bool now = phase == StopPhase.Unloading || phase == StopPhase.Loading;
            string text = now
                ? $"{phase}, {UiFormat.Duration(ctx.Fleet.GetLoadingSecondsLeft(train))} left{(train.hurried ? ". Everybody hurries!" : ". The horn makes it faster.")}"
                : $"{UiFormat.Duration(full)} each, with the horn {UiFormat.Duration(full / ctx.Fleet.HornHurry)}.";
            left.AddRow().SetKey("stops")
                .SetText("Stops at stations", text)
                .SetBar(now ? (float)FleetManager.GetStopProgress(train) : -1f)
                .SetState(now);
        }

        private void RestRow(GameContext ctx, TrainState train, LineEstimate line)
        {
            BigNumber cost = ctx.Fleet.GetFinishRestCost(train);
            string text;
            if (train.IsResting) text = $"Fresh again in {UiFormat.Duration(train.restRemaining)}.";
            else if (!line.IsValid) text = "It rests there until it is fresh.";
            else if (line.RestSeconds < 1d) text = "Hardly worn on this line: no rest needed.";
            else
            {
                int ends = FleetManager.LineOf(train).mode == RouteMode.PingPong ? 2 : 1;
                text = $"Gets there with {line.LowestCondition * 100d:0}%, rests about {UiFormat.Duration(line.RestSeconds / ends)}. That is {line.RestShare * 100d:0}% of its time." +
                       (line.WornOut ? " Worn out: a shorter line would rest less." : "");
            }
            left.AddRow().SetKey("rest")
                .SetText("Rest at the end", text)
                .SetBar(train.IsResting ? (float)(1d - train.restRemaining / train.restTotal) : -1f)
                .SetButtonA(train.IsResting ? $"Finish ${cost}" : null, () =>
                {
                    Toast(ctx.Fleet.TryFinishRest(train.id, out string r) ? $"{train.name} is fresh and on its way!" : r);
                    RefreshNow();
                }, ctx.Wallet.CanAfford(cost), UiButtonStyle.Buy)
                .SetState(train.IsResting);
        }

        private void CheckUpRow(GameContext ctx, TrainState train)
        {
            GameBalance bal = ctx.Balance;
            double minutes = ctx.Fleet.GetOverhaulMinutesLeft(train);
            BigNumber cost = ctx.Fleet.GetOverhaulCost(train);
            bool hasLine = FleetManager.HasLine(train), running = bal != null && minutes > bal.overhaulMinutes * 0.5f;
            left.AddRow().SetKey("checkup")
                .SetText("Check-Up", (bal != null ? $"+{bal.overhaulSpeedBonus * 100f:0}% speed, {(1f - bal.overhaulWearMultiplier) * 100f:0}% less wear, {bal.overhaulMinutes:0} min." : "") +
                                     (minutes > 0d ? $" {minutes:0} min left." : ""))
                .SetButtonA(running ? "Active" : $"${cost}", () =>
                {
                    Toast(ctx.Fleet.TryOverhaulTrain(train.id, out string r) ? "Check-up done! The train runs better for a while." : r);
                    RefreshNow();
                }, hasLine && !running && ctx.Wallet.CanAfford(cost), UiButtonStyle.Buy);
        }

        private void AutoRepairRow(GameContext ctx, TrainState train, LineEstimate line)
        {
            bool unlocked = ctx.Fleet.AutoRepairUnlocked;
            string text;
            if (unlocked)
            {
                float shorter = ctx.Balance != null ? (1f - ctx.Balance.autoRepairRestTime) * 100f : 50f;
                text = $"Rests take {shorter:0}% less time" + (train.autoRepair && line.IsValid ? $", for ${line.RepairPerMinute}/min." : ", for a small fee each time.");
            }
            else
            {
                int level = ctx.Manager != null && ctx.Manager.HasLevelTable ? ctx.Manager.Table.FirstLevelWithAutoRepair() : 0;
                text = level > 0 ? $"Shorter rests. Comes with Manager Lv.{level}." : "Shorter rests. Not unlocked yet.";
            }
            left.AddRow().SetKey("autorepair")
                .SetText("Auto-Repair", text)
                .SetToggle(train.autoRepair, () =>
                {
                    ctx.Fleet.SetAutoRepair(train.id, !train.autoRepair);
                    RefreshNow();
                }, unlocked)
                .SetState(false, !unlocked);
        }

        /// <summary>Two clicks: frees a line slot for a newer locomotive.</summary>
        private void RetireRow(GameContext ctx, TrainState train)
        {
            string block = ctx.Fleet.GetRetireBlockReason(train);
            string retire = "retire " + train.id;
            left.AddRow().SetKey("retire")
                .SetText("Retire line", block ?? $"Sells the whole train for ${ctx.Fleet.GetRetireValue(train)}. The Shop can swap only its locomotive.")
                .SetButtonA(IsAsking(retire) ? "Sure?" : "Retire", () =>
                {
                    if (!Sure(retire)) return;
                    ctx.Fleet.TryRetireTrain(train.id, out string r);
                    Toast(r);
                    RefreshNow();
                }, block == null, UiButtonStyle.Danger);
        }

        // ------------------------------------------------------------------ Right: the parts

        private void RefreshParts(GameContext ctx, TrainState train, LineEstimate line)
        {
            if (right == null || !HasParts) return;
            TrainStats stats = ctx.Fleet.GetStats(train);
            right.SetHeader("Parts of this train");
            right.SetInfo(stats.UsesCategorySlots
                ? $"Passenger wagons {ctx.Fleet.CountWagons(train, WagonCategory.Passenger)}/{stats.PassengerSlots} · Cargo wagons {ctx.Fleet.CountWagons(train, WagonCategory.Cargo)}/{stats.CargoSlots}"
                : $"Wagons {train.wagons.Count}/{stats.WagonSlots}");
            right.ShowBar(false);

            usedCards = 0;
            LocomotiveCard(ctx, train, line);
            List<WagonDef> defs = ctx.Fleet.GetWagonDefs(train);
            for (int i = 0; i < train.wagons.Count; i++)
                if (i < defs.Count && defs[i] != null) WagonCard(ctx, train, line, defs[i], i);
            for (int i = usedCards; i < pool.Count; i++)
                if (pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false);
            right.BeginRows(); // the cards are the list: only the column's hint
            right.EndRows(usedCards > 0 ? null : "No locomotive.");

            bool freeSlot = train.wagons.Count < stats.WagonSlots;
            right.SetFooter(0, freeSlot ? "Free slot! Shop" : "Shop",
                () => Hud?.OpenShop(ShopPanel.TabForFreeSlot(ctx.Fleet, train)), true, freeSlot ? UiButtonStyle.Main : UiButtonStyle.Accent);
            right.SetFooter(1, "Tech Tree", () => Hud?.OpenPanel(WidgetPanelId.Research), true, UiButtonStyle.Accent);
        }

        private TrainPartCard NextCard()
        {
            if (usedCards == pool.Count)
            {
                TrainPartCard made = Instantiate(partPrefab, partsContent, false);
                made.name = $"Part_{pool.Count}";
                pool.Add(made);
            }
            TrainPartCard card = pool[usedCards++];
            if (!card.gameObject.activeSelf) card.gameObject.SetActive(true);
            return card;
        }

        private void LocomotiveCard(GameContext ctx, TrainState train, LineEstimate line)
        {
            LocomotiveDef loco = ctx.Fleet.GetLocomotive(train);
            if (loco == null) return;
            int level = train.locomotiveLevel, cap = ctx.Fleet.GetLocomotiveMaxLevel(train);
            bool atCap = level >= cap;
            BigNumber cost = ctx.Fleet.GetLocomotiveUpgradeCost(train);
            TrainStats stats = ctx.Fleet.GetStats(train);

            StringBuilder sb = new StringBuilder();
            string role = loco.Role == LocomotiveRole.Standard ? "" : $" {UiFormat.Words(loco.Role.ToString())}";
            sb.Append($"{(loco.Set != null ? $"Tier {loco.Set.Tier}" : "")}{role} locomotive · speed {UiFormat.Speed(stats.MaxSpeed)} · {stats.WagonSlots} wagons".TrimStart());
            string strengths = loco.DescribeStrengths();
            if (strengths.Length > 0) sb.Append($"\n{Coloured(new Buff(strengths, true))}");
            AddUpgrades(ctx, sb, loco);
            sb.Append('\n').Append(atCap ? "At its highest level."
                : NextLevel(ctx, loco.UpgradeCost, level, "speed", train, line, t => t.locomotiveLevel++));

            NextCard().SetKey("loco")
                .SetIcon(loco.Icon != null ? loco.Icon : loco.SideViewSprite)
                .SetText($"{loco.DisplayName}  Lv.{level}/{cap}", sb.ToString(), cap > 0 ? (float)level / cap : 0f)
                .SetUp(atCap ? "Cap" : $"Up ${cost}", () =>
                {
                    Toast(ctx.Fleet.TryUpgradeLocomotive(train.id, out string r) ? "Locomotive upgraded!" : r);
                    RefreshNow();
                }, !atCap && ctx.Wallet.CanAfford(cost))
                .SetTech("Tech", () => Hud?.OpenResearchFor(loco))
                .SetSell(null, null)
                .PlaceButtons();
        }

        private void WagonCard(GameContext ctx, TrainState train, LineEstimate line, WagonDef def, int index)
        {
            WagonState wagon = train.wagons[index];
            int cap = ctx.Fleet.GetWagonMaxLevel(def);
            bool atCap = wagon.level >= cap;
            BigNumber cost = ctx.Fleet.GetWagonUpgradeCost(train, index);
            string what = def.Category == WagonCategory.Cargo ? "cargo" : def.Category == WagonCategory.Special ? "effect" : "seats";

            StringBuilder sb = new StringBuilder();
            sb.Append($"{(def.Set != null ? $"Tier {def.Set.Tier} " : "")}{def.Category.ToString().ToLowerInvariant()} wagon");
            float room = Room(ctx, train, def, wagon);
            if (room > 0f) sb.Append($" · {room:0} {(def.Category == WagonCategory.Cargo ? "cargo" : "seats")}");
            string effects = UiFormat.WagonEffects(def, wagon.level);
            if (!string.IsNullOrEmpty(effects))
            {
                float work = ctx.Fleet.GetWagonWorkProgress(train, index);
                sb.Append($"\n{Coloured(new Buff(effects, true))}{(work >= 0f ? $" · {work * 100f:0}%" : "")}");
            }
            AddUpgrades(ctx, sb, def);
            List<Buff> buffs = TrainBuffs.OfWagon(ctx, train, def);
            if (buffs.Count > 0) sb.Append('\n').Append(Lines(buffs));
            sb.Append('\n').Append(atCap ? "At its highest level." : NextLevel(ctx, def.UpgradeCost, wagon.level, what, train, line, t => t.wagons[index].level++));

            string sell = $"sell {train.id} {index}";
            NextCard().SetKey("wagon")
                .SetIcon(def.Icon != null ? def.Icon : def.SideViewSprite)
                .SetText($"{def.DisplayName}  Lv.{wagon.level}/{cap}", sb.ToString(), cap > 0 ? (float)wagon.level / cap : 0f)
                .SetUp(atCap ? "Cap" : $"Up ${cost}", () =>
                {
                    if (!ctx.Fleet.TryUpgradeWagon(train.id, index, out string r)) Toast(r);
                    RefreshNow();
                }, !atCap && ctx.Wallet.CanAfford(cost))
                .SetTech("Tech", () => Hud?.OpenResearchFor(def))
                .SetSell(IsAsking(sell) ? "Sure?" : $"Sell ${ctx.Fleet.GetWagonSellRefund(def)}", () =>
                {
                    if (!Sure(sell)) return;
                    if (!ctx.Fleet.TrySellWagon(train.id, index, out string r)) Toast(r);
                    RefreshNow();
                })
                .PlaceButtons();
        }

        private void AddUpgrades(GameContext ctx, StringBuilder sb, GameDefinition model)
        {
            List<Buff> upgrades = TrainBuffs.OfUpgrades(ctx.Tech, model, out int have, out int all);
            if (all == 0) return;
            sb.Append('\n').Append(have > 0 ? Lines(upgrades) : $"Upgrades: none yet, 0/{all}");
        }

        /// <summary>Seats or cargo of this one wagon with its level and upgrades, pulled by this locomotive.</summary>
        private static float Room(GameContext ctx, TrainState train, WagonDef def, WagonState wagon)
        {
            if (def.Category == WagonCategory.Special) return 0f;
            TrainStats alone = TrainStats.Calculate(ctx.Fleet.GetLocomotive(train), train.locomotiveLevel, new[] { def }, new[] { wagon }, ctx.Balance,
                ctx.Tech != null ? ctx.Tech.GetModifiers : (Func<GameDefinition, IReadOnlyList<StatModifier>>)null);
            return def.Category == WagonCategory.Cargo ? alone.CargoCapacity : alone.PassengerCapacity;
        }

        /// <summary>"Next level: +$35/min" and the materials it takes: what the level brings on this train's line.</summary>
        private static string NextLevel(GameContext ctx, UpgradeCostCurve curve, int level, string what, TrainState train, LineEstimate now, Action<TrainState> raise)
        {
            string text = $"Next level: more {what}";
            if (FleetManager.HasLine(train))
            {
                TrainState next = FleetManager.Sketch(train);
                raise(next);
                text += $", {UiFormat.Change(now.NetPerMinute, ctx.Fleet.EstimateLine(next).NetPerMinute)}";
            }
            if (curve == null || !curve.RequiresMaterialsAt(level) || curve.materials == null || curve.materials.Count == 0) return text;

            List<ResourceAmount> mats = new List<ResourceAmount>();
            foreach (ResourceAmount m in curve.materials)
                mats.Add(new ResourceAmount { resource = m.resource, amount = curve.MaterialCostAt(m, level) });
            return $"{text}\n{UiFormat.Materials(ctx, mats)}";
        }
    }
}
