using System.Collections.Generic;
using System.Text;
using TMPro;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Research (train rail): the HOI4-style tech tree. The tree lies on a board of its own on the left, to move with the
    /// mouse, with its tabs (Locomotives / Passenger / Cargo) on the board's upper edge, and a detail pane on the right for the selected box: model stats, what it
    /// needs, research cost and time, and the upgrades inside that model.
    /// </summary>
    public sealed class TechTreePanel : WidgetPanel
    {
        [Header("Research layout")]
        [SerializeField] private TechTreeGridView grid;
        [SerializeField] private UiButton[] tabButtons = new UiButton[0];
        [SerializeField] private TMP_Text statusText;

        private TechTab tab = TechTab.Locomotives;
        private TechSlot selected;
        private TechSlot pendingScroll;
        private bool wired;

        public override WidgetPanelId Id => WidgetPanelId.Research;
        public override string Title => "Research";

        public void ConfigureResearch(TechTreeGridView gridView, UiButton[] tabs, TMP_Text status)
        {
            grid = gridView;
            tabButtons = tabs ?? new UiButton[0];
            statusText = status;
        }

        /// <summary>Opens on the tab of this model and selects its box (used by the Shop's "Research" buttons).</summary>
        public void Focus(GameDefinition item)
        {
            TechTreeManager tech = GameContext.Current?.Tech;
            if (tech == null) return;
            TechSlot slot = tech.FindSlotForItem(item, out TechTreeDef tree);
            if (slot == null || tree == null) return;
            tab = tree.Tab;
            selected = slot;
            pendingScroll = slot;
            if (IsOpen) RefreshNow();
        }

        public override string TourTab
        {
            get => GameContext.Current?.Tech?.GetTree(tab)?.DisplayName;
            set
            {
                TechTreeManager tech = GameContext.Current?.Tech;
                if (tech == null) return;
                foreach (TechTreeDef t in tech.Trees)
                    if (t.DisplayName == value && t.Tab != tab) { tab = t.Tab; selected = null; }
                if (IsOpen) RefreshNow();
            }
        }

        /// <summary>The steps about a model pick a box if none is picked, those about the build need the page without one.</summary>
        public override void PrepareTourStep(string target)
        {
            bool build = target.Contains("@path") || target.Contains("@reset");
            bool model = target.Contains("DetailColumn") || target.Contains("@requirement") || target.Contains("@upgrade");
            if (build && selected != null) selected = null;
            else if (model && selected == null) selected = SlotFor("box");
            else return;
            RefreshNow();
        }

        protected override Transform TourObject(string key) =>
            key == "box" || key == "unknown" ? (grid != null ? grid.BoxOf(SlotFor(key)) : null) : base.TourObject(key);

        /// <summary>"unknown": a black box. "box": one you can research, or else the first you know.</summary>
        private TechSlot SlotFor(string key)
        {
            TechTreeManager tech = GameContext.Current?.Tech;
            TechTreeDef tree = tech?.GetTree(tab);
            if (tree == null) return null;
            TechSlot known = null;
            foreach (TechSlot s in tree.Slots)
            {
                if (s == null) continue;
                TechSlotState state = tech.GetSlotState(tree, s);
                if (key == "unknown") { if (state == TechSlotState.Silhouette) return s; continue; }
                if (state == TechSlotState.Available) return s;
                if (known == null && state != TechSlotState.Silhouette && state != TechSlotState.Hidden) known = s;
            }
            return known;
        }

        protected override void OnOpened()
        {
            if (!wired && grid != null)
            {
                wired = true;
                grid.SlotClicked += s => { selected = s; RefreshNow(); };
            }
        }

        protected override void Refresh(GameContext ctx, TrainState train)
        {
            TechTreeManager tech = ctx.Tech;
            if (tech == null) return;

            // Tabs: one button per tree, in tab order.
            IReadOnlyList<TechTreeDef> trees = tech.Trees;
            if (tech.GetTree(tab) == null && trees.Count > 0) tab = trees[0].Tab;
            for (int i = 0; i < tabButtons.Length; i++)
            {
                if (tabButtons[i] == null) continue;
                if (i >= trees.Count) { tabButtons[i].Hide(); continue; }
                TechTreeDef t = trees[i];
                TechTab tTab = t.Tab;
                bool shown = tTab == tab;
                tabButtons[i].Set(t.DisplayName, () =>
                    {
                        if (tTab == TechTab.Builds && !tech.BuildsOpen) { Toast("The Builds page opens with the Tier 1 standard locomotive."); return; }
                        tab = tTab; selected = null; RefreshNow();
                    }, true,
                    shown ? UiButtonStyle.Accent : UiButtonStyle.Secondary).SetChosen(shown);
            }

            TechTreeDef tree = tech.GetTree(tab);
            if (grid != null)
            {
                if (grid.ShownTree != tree) grid.Rebuild(tree);
                grid.RefreshStates(tech, selected);
                if (pendingScroll != null) { grid.ScrollTo(pendingScroll); pendingScroll = null; }
            }

            if (statusText != null) statusText.text = tab == TechTab.Builds ? BuildStatus(tech) : ResearchStatus(tech);
            if (selected != null && tree != null && tree.FindSlot(selected.id) == null) selected = null;

            if (selected == null && tab == TechTab.Builds) RefreshBuildOverview(tech, tree);
            else if (selected == null) RefreshOverview(tech);
            else RefreshSlot(ctx, tech, tree, selected);
        }

        // ------------------------------------------------------------------ Detail pane

        private void RefreshOverview(TechTreeManager tech)
        {
            if (right == null) return;
            right.SetHeader("Research projects");
            right.SetInfo(null);
            right.ShowBar(false);
            right.BeginRows();
            foreach (ActiveResearch a in tech.Active)
            {
                string id = a.id;
                string title = id;
                Sprite icon = null;
                if (a.isUpgrade && tech.TryFindUpgrade(id, out _, out TechSlot s1, out TechUpgrade u)) { title = $"{u.displayName} ({s1.Title})"; icon = u.icon != null ? u.icon : s1.Icon; }
                else if (tech.TryFindSlot(id, out _, out TechSlot s2)) { title = s2.Title; icon = s2.Icon; }
                right.AddRow()
                    .SetIcon(icon)
                    .SetText(title, a.waiting ? "Next in line" : $"{TechTreeManager.FormatSeconds(a.remaining)} left")
                    .SetBar(a.Progress01)
                    .SetButtonA("Cancel", () => { tech.CancelResearch(id, out string m); Toast(m); RefreshNow(); }, true, UiButtonStyle.Danger);
            }
            right.EndRows("Pick a box in the tree.");
            right.HideFootersFrom(0);
        }

        /// <summary>The Builds page with nothing selected: points, the four paths and taking points back.</summary>
        private void RefreshBuildOverview(TechTreeManager tech, TechTreeDef tree)
        {
            if (right == null || tree == null) return;
            right.SetHeader("Your build");
            right.SetInfo(tech.BuildPoints == 0
                ? "Your first build point comes with the Tier 1 standard locomotive."
                : tech.BuildIsSpreadTooThin ? "No path is far enough for its next locomotives. Take your points back and put more into one path."
                : "Choose what your railway is good at. One path taken far beats a bit of each.");
            right.ShowBar(false);
            right.BeginRows();
            foreach (TechLane lane in tree.Lanes)
            {
                if (lane == null) continue;
                int rank = tech.GetPathRank(lane.id), ranks = 0;
                foreach (TechSlot s in tree.Slots) if (s != null && s.laneId == lane.id) ranks++;
                right.AddRow().SetKey("path").SetText($"{lane.title}  {rank}/{ranks}", lane.description + WantedIn(lane.id)).SetState(rank > 0, false);
            }
            if (tech.SpentBuildPoints > 0)
            {
                BigNumber price = tech.BuildResetPrice;
                right.AddRow().SetKey("reset").SetText("Change the build", $"Gives {tech.SpentBuildPoints} points back")
                    .SetButtonA($"${price}", () => { tech.TryResetBuild(out string m); Toast(m); RefreshNow(); },
                        GameContext.Current != null && GameContext.Current.Wallet.CanAfford(price), UiButtonStyle.Danger);
            }
            right.EndRows();
            right.HideFootersFrom(0);
        }

        /// <summary>" Most towns for it: Quarryside (closed)." The sector that leans towards this path.</summary>
        private static string WantedIn(string pathId)
        {
            GameContext ctx = GameContext.Current;
            if (ctx?.Network == null) return "";
            foreach (StationDef s in ctx.Network.Stations)
                if (s.Sector != null && s.Sector.LeansTo == pathId)
                    return $" Most towns for it: {s.Sector.DisplayName}{(ctx.Access != null && !ctx.Access.IsSectorOpen(s.Sector) ? " (closed)" : "")}.";
            return "";
        }

        /// <summary>The models that ask for exactly this rank.</summary>
        private void AddOpensRows(TechTreeManager tech, TechTreeDef tree, TechSlot slot)
        {
            int rank = 0;
            foreach (TechSlot s in tree.Slots) if (s != null && s.laneId == slot.laneId && s.tier <= slot.tier) rank++;
            foreach (TechTreeDef t in tech.Trees)
                foreach (TechSlot s in t.Slots)
                    if (s != null)
                        foreach (TechRequirement r in s.requirements)
                            if (r != null && r.type == TechRequirementType.PathRank && r.text == slot.laneId && r.intValue == rank)
                                right.AddRow().SetIcon(tech.IsKnown(t, s) ? s.Icon : null).SetText(tech.IsKnown(t, s) ? $"Opens {s.Title}" : "Opens an unknown model");
        }

        private static string BuildStatus(TechTreeManager tech) =>
            $"Build points: {tech.FreeBuildPoints}/{tech.BuildPoints}";

        private void RefreshSlot(GameContext ctx, TechTreeManager tech, TechTreeDef tree, TechSlot slot)
        {
            if (right == null) return;
            TechSlotState state = tech.GetSlotState(tree, slot);
            bool silhouette = state == TechSlotState.Silhouette || state == TechSlotState.Hidden;

            right.SetHeader(silhouette ? "Unknown model" : slot.Title);

            StringBuilder info = new StringBuilder();
            if (!silhouette)
            {
                string stats = ModelStats(ctx, slot.item);
                if (!string.IsNullOrEmpty(stats)) info.Append(stats);
                string desc = UiFormat.Lines(slot.item != null ? slot.item.Description : null, slot.description);
                if (!string.IsNullOrEmpty(desc) && slot.kind != TechSlotKind.BuildRank) info.Append(info.Length > 0 ? "\n" : "").Append(desc);
                if (slot.grantsResearchSlots > 0) info.Append('\n').Append(Stat.Good($"+{slot.grantsResearchSlots} research slot{(slot.grantsResearchSlots > 1 ? "s" : "")}"));
                if (slot.kind == TechSlotKind.BuildRank) info.Append(info.Length > 0 ? "\n" : "").Append(BuildEffects(slot.fleetEffects));
                if (slot.grantsBuildPoints > 0) info.Append('\n').Append(Stat.Good($"+{slot.grantsBuildPoints} build point{(slot.grantsBuildPoints > 1 ? "s" : "")}"));
                if (slot.grantsTrainLines > 0) info.Append('\n').Append(Stat.Good($"+{slot.grantsTrainLines} train line{(slot.grantsTrainLines > 1 ? "s" : "")}"));
                if (slot.unlocksAutoRepair) info.Append("\nAuto-Repair: shorter rests");
            }
            else info.Append("Research the model before it first.");
            int ahead = tech.TiersAhead(slot);
            if (!silhouette && state != TechSlotState.Researched && ahead > 0 && slot.kind != TechSlotKind.BuildRank)
                info.Append($"\nToo early: {Stat.Bad($"+{ahead * (ctx.Balance != null ? ctx.Balance.aheadOfTimePenaltyPerTier : 0.5f) * 100f:0}%")} research time until Welfare is higher");
            float factor = tech.NextTierFactor(slot);
            if (!silhouette && state != TechSlotState.Researched && factor > 1.005f)
                info.Append($"\nTakes {factor:0.0}x as long. Tier {slot.tier - 1} research makes it quicker ({tech.KnowHow(slot.tier - 1)}/{tech.KnowHowNeeded(slot.tier - 1)}).");
            if (!silhouette && state != TechSlotState.Researched && factor < 0.995f)
                info.Append($"\nOlder tier: takes {factor * 100f:0}% of the time.");
            right.SetInfo(info.ToString().TrimStart('\n'));

            ActiveResearch a = tech.GetActive(slot.id);
            right.ShowBar(a != null);
            if (a != null && right.Bar != null)
            {
                right.Bar.SetValue(a.Progress01);
                right.Bar.SetMarker(0, -1f);
                right.Bar.SetText(a.waiting ? "Next in line" : $"{TechTreeManager.FormatSeconds(a.remaining)} left");
            }

            right.BeginRows();
            if (!silhouette)
            {
                AddRequirementRows(tech, tree, slot);
                AddUpgradeRows(ctx, tech, slot);
                if (slot.kind == TechSlotKind.BuildRank) AddOpensRows(tech, tree, slot);
            }
            right.EndRows();

            // Main action.
            string lockReason = tech.GetSlotLockReason(tree, slot);
            if (slot.kind == TechSlotKind.BuildRank)
            {
                right.SetFooter(0, state == TechSlotState.Researched ? "Chosen" : lockReason == null ? "Choose (1 point)" : lockReason.TrimEnd('.'),
                    () => { tech.TryStartSlot(slot.id, out string m); Toast(m); RefreshNow(); }, lockReason == null, UiButtonStyle.Main);
            }
            else if (state == TechSlotState.Researched)
            {
                bool craftable = slot.kind == TechSlotKind.Model;
                right.SetFooter(0, craftable ? "Build it in the Shop" : "Researched", () => Hud?.OpenShop(ShopPanel.TabFor(slot.item)),
                    craftable, UiButtonStyle.Main);
            }
            else if (state == TechSlotState.Researching)
            {
                right.SetFooter(0, "Cancel", () => { tech.CancelResearch(slot.id, out string m); Toast(m); RefreshNow(); },
                    true, UiButtonStyle.Danger);
            }
            else
            {
                bool affordable = tech.CanAffordSlot(slot, out string missing);
                bool slotFree = tech.FreeResearchSlots > 0 || tech.CanQueueResearch || tech.GetSlotResearchSeconds(slot) <= 0f;
                string label = lockReason == null
                    ? (!slotFree ? "All research slots busy" : $"{(tech.CanQueueResearch ? "Next in line" : "Research")}  ${tech.GetSlotMoneyCost(slot)} · {TechTreeManager.FormatSeconds(tech.GetSlotResearchSeconds(slot))}")
                    : "Locked";
                string path = silhouette ? null : tech.PathMissingFor(tree, slot);
                if (path != null) right.SetFooter(0, $"Show {tech.PathName(path)}", () => { tab = TechTab.Builds; selected = null; RefreshNow(); }, true, UiButtonStyle.Main);
                else right.SetFooter(0, label, () => { tech.TryStartSlot(slot.id, out string m); Toast(m); RefreshNow(); },
                    lockReason == null && affordable && slotFree, UiButtonStyle.Buy);
            }
            right.HideFootersFrom(1);
        }

        private void AddRequirementRows(TechTreeManager tech, TechTreeDef tree, TechSlot slot)
        {
            if (tech.IsSlotResearched(slot.id)) return;

            TechEra era = tree != null ? tree.EraOf(slot.tier) : null;
            if (era != null && !string.IsNullOrEmpty(era.gateSlotId) && era.gateSlotId != slot.id)
                AddCheck(tech.IsSlotResearched(era.gateSlotId), tech.IsKnown(era.gateSlotId) ? TitleOf(tech, era.gateSlotId) : era.title);
            foreach (string p in slot.prerequisites)
                if (!string.IsNullOrEmpty(p)) AddCheck(tech.IsSlotResearched(p), TitleOf(tech, p));
            if (slot.anyOfPrerequisites.Count > 0)
            {
                bool any = false;
                List<string> names = new List<string>();
                foreach (string p in slot.anyOfPrerequisites) { names.Add(TitleOf(tech, p)); any |= tech.IsSlotResearched(p); }
                AddCheck(any, string.Join(" or ", names));
            }
            foreach (TechRequirement r in slot.requirements)
                AddCheck(tech.IsRequirementMet(r), GivesAway(tech, r) ? Unknown : tech.DescribeRequirement(r));
            if (!string.IsNullOrEmpty(slot.exclusiveGroup))
                right.AddRow().SetText("Locks the other choice");

            if (slot.materials != null && slot.materials.Count > 0)
                right.AddRow().SetText("Research takes", FormatMaterials(slot.materials));
        }

        /// <summary>Only what is still missing: what is done needs no line.</summary>
        private void AddCheck(bool met, string label)
        {
            if (!met) right.AddRow().SetKey("requirement").SetText("Needs", label);
        }

        private void AddUpgradeRows(GameContext ctx, TechTreeManager tech, TechSlot slot)
        {
            if (slot.upgrades == null || slot.upgrades.Count == 0) return;
            bool known = tech.IsSlotResearched(slot.id);
            foreach (TechUpgrade up in slot.upgrades)
            {
                if (up == null) continue;
                TechUpgrade u = up;
                int rank = tech.GetUpgradeRank(u.id);
                int maxRank = Mathf.Max(1, u.maxRank);
                bool maxed = rank >= maxRank;
                ActiveResearch active = tech.GetActive(u.id);
                string lockReason = maxed || active != null ? null : tech.GetUpgradeLockReason(slot, u);

                StringBuilder sub = new StringBuilder();
                if (!string.IsNullOrEmpty(u.line)) sub.Append("Pick one:\n");
                sub.Append(Stat.Effects(u.effects));
                if (u.unlocksAutoRepair) sub.Append(", Auto-Repair");
                if (active != null && active.waiting) sub.Append("\nNext in line");
                else if (active != null) sub.Append($"\n{TechTreeManager.FormatSeconds(active.remaining)} left");
                else if (!known) { } // all of them would say the same
                else if (lockReason != null) sub.Append($"\n{lockReason.TrimEnd('.')}");
                else if (!maxed && u.materials.Count > 0) sub.Append($"\nTakes {FormatMaterials(u.materials)}");

                string title = maxRank > 1 ? $"{u.displayName}  ({rank}/{maxRank})" : u.displayName;
                UiListRow row = right.AddRow().SetKey("upgrade")
                    .SetIcon(u.icon)
                    .SetText(title, sub.ToString())
                    .SetBar(active != null ? active.Progress01 : (maxRank > 1 ? (float)rank / maxRank : -1f))
                    .SetState(rank > 0, lockReason != null && lockReason.StartsWith("You chose"));

                if (active != null)
                    row.SetButtonA("Cancel", () => { tech.CancelResearch(u.id, out string m); Toast(m); RefreshNow(); }, true, UiButtonStyle.Danger);
                else if (maxed)
                    row.SetButtonA("Done", null, false);
                else
                {
                    bool canStart = lockReason == null && tech.CanAffordUpgrade(u, out _) &&
                                    (tech.FreeResearchSlots > 0 || tech.CanQueueResearch || tech.GetUpgradeResearchSeconds(u) <= 0f);
                    row.SetButtonA(lockReason != null ? null : $"${tech.GetUpgradeMoneyCost(u)}",
                        () => { tech.TryStartUpgrade(u.id, out string m); Toast(m); RefreshNow(); }, canStart, UiButtonStyle.Buy);
                }
            }
        }

        // ------------------------------------------------------------------ Text

        private static string ResearchStatus(TechTreeManager tech)
        {
            // Which ones run: the boxes say it, and the list beside the tree while no box is picked.
            return $"Research {tech.RunningResearch}/{tech.ResearchSlotCount}";
        }

        /// <summary>Model stats shown in the detail pane (edited on the LocomotiveDef / WagonDef asset).</summary>
        private static string ModelStats(GameContext ctx, GameDefinition item)
        {
            // Two lines: what it can do, and what one costs to build. The rest is in its description.
            if (item is LocomotiveDef l)
            {
                int slots = l.UsesCategorySlots ? l.PassengerSlots + l.CargoSlots : l.WagonSlots;
                return $"{Stat.Speed($"Speed {l.BaseSpeed:0}")}\n{Stat.Room($"{slots} wagons")}\nBuild: {Stat.Cost($"${ctx.Fleet.GetBuildPrice(l)}")}";
            }
            if (item is WagonDef w)
            {
                string room = Stat.Room(UiFormat.Room(w, w.Capacity)), quality = Stat.Plain(UiFormat.Quality(w));
                if (room.Length > 0 && quality.Length > 0) room += $"\n{quality}";
                return UiFormat.Lines(room, Stat.Effects(w, 0), $"Build: {Stat.Cost($"${new BigNumber(w.CraftMoney)}")}");
            }
            return null;
        }

        private static string FormatMaterials(IReadOnlyList<ResourceAmount> mats) => Stat.Materials(GameContext.Current, mats);

        /// <summary>"+10% Fares" marked, and for whom. One line per effect.</summary>
        private static string BuildEffects(IReadOnlyList<BuildEffect> effects)
        {
            StringBuilder sb = new StringBuilder();
            if (effects == null) return "";
            foreach (BuildEffect e in effects)
            {
                if (e == null) continue;
                string line = TechTreeManager.DescribeBuildEffects(new[] { e });
                int who = line.IndexOf(": ", System.StringComparison.Ordinal);
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(Stat.Mark(OccurrenceDef.IsGood(e) ? StatKind.Good : StatKind.Bad, who > 0 ? line.Substring(0, who) : line));
                if (who > 0) sb.Append(' ').Append(line.Substring(who + 2));
            }
            return sb.ToString();
        }

        private const string Unknown = "An unknown model";

        /// <summary>The name of a slot, unless the player doesn't know it yet.</summary>
        private static string TitleOf(TechTreeManager tech, string slotId) =>
            !tech.TryFindSlot(slotId, out TechTreeDef tree, out TechSlot s) ? slotId : tech.IsKnown(tree, s) ? s.Title : Unknown;

        /// <summary>True when the text of a condition would name a model the player doesn't know yet.</summary>
        private static bool GivesAway(TechTreeManager tech, TechRequirement r)
        {
            if (r == null || !string.IsNullOrEmpty(r.customLabel)) return false;
            switch (r.type)
            {
                case TechRequirementType.SlotResearched: return !tech.IsKnown(r.text);
                case TechRequirementType.UpgradeResearched:
                    return tech.TryFindUpgrade(r.text, out TechTreeDef tree, out TechSlot of, out _) && !tech.IsKnown(tree, of);
                case TechRequirementType.ModelOwned:
                case TechRequirementType.ModelAtLevel:
                    TechSlot slot = r.model != null ? tech.FindSlotForItem(r.model, out TechTreeDef home) : FindNone(out home);
                    return slot != null && !tech.IsKnown(home, slot);
                default: return false;
            }
        }

        private static TechSlot FindNone(out TechTreeDef tree)
        {
            tree = null;
            return null;
        }
    }
}
