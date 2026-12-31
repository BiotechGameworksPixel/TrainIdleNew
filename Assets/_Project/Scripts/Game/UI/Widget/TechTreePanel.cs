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
                tabButtons[i].Set(t.DisplayName, () => { tab = tTab; selected = null; RefreshNow(); }, true,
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
                    .SetText(title, $"{a.Progress01 * 100f:0}% · {TechTreeManager.FormatSeconds(a.remaining)} left")
                    .SetBar(a.Progress01)
                    .SetButtonA("Cancel", () => { tech.CancelResearch(id, out string m); Toast(m); RefreshNow(); }, true, UiButtonStyle.Danger);
            }
            right.EndRows("No projects running. Pick a box in the tree to start one.");
            right.HideFootersFrom(0);
        }

        /// <summary>The Builds page with nothing selected: points, the four paths and taking points back.</summary>
        private void RefreshBuildOverview(TechTreeManager tech, TechTreeDef tree)
        {
            if (right == null || tree == null) return;
            right.SetHeader("Your build");
            right.SetInfo(tech.BuildPoints == 0
                ? "Your first build point comes with the Tier 1 standard locomotive. Until then, try what you like."
                : tech.BuildIsSpreadTooThin ? "All points are spent and no path has the rank its next locomotives need. Take your points back below and put more of them into one path."
                : "Every rank costs a build point. Higher ranks open that path's later models and make its trains and wagons better. There are far more ranks than points, so choose what your railway is good at.");
            right.ShowBar(false);
            right.BeginRows();
            foreach (TechLane lane in tree.Lanes)
            {
                if (lane == null) continue;
                int rank = tech.GetPathRank(lane.id), ranks = 0;
                foreach (TechSlot s in tree.Slots) if (s != null && s.laneId == lane.id) ranks++;
                right.AddRow().SetKey("path").SetText($"{lane.title}  {rank}/{ranks}", lane.description).SetState(rank > 0, false);
            }
            if (tech.SpentBuildPoints > 0)
            {
                BigNumber price = tech.BuildResetPrice;
                right.AddRow().SetKey("reset").SetText("Change the build", $"Gives all {tech.SpentBuildPoints} points back. Researched models stay.")
                    .SetButtonA($"${price}", () => { tech.TryResetBuild(out string m); Toast(m); RefreshNow(); },
                        GameContext.Current != null && GameContext.Current.Wallet.CanAfford(price), UiButtonStyle.Danger);
            }
            right.EndRows();
            right.HideFootersFrom(0);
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
                                right.AddRow().SetIcon(tech.IsKnown(t, s) ? s.Icon : null).SetText(tech.IsKnown(t, s) ? $"Opens {s.Title}" : "Opens an unknown model", $"Tier {s.tier} · {t.DisplayName}");
        }

        private static string BuildStatus(TechTreeManager tech) =>
            $"Build points: {tech.FreeBuildPoints} free of {tech.BuildPoints}";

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
                string desc = !string.IsNullOrEmpty(slot.description) ? slot.description : (slot.item != null ? slot.item.Description : "");
                if (!string.IsNullOrEmpty(desc)) info.Append(info.Length > 0 ? "\n" : "").Append(desc);
                if (slot.grantsResearchSlots > 0) info.Append($"\n+{slot.grantsResearchSlots} research slot(s).");
                if (slot.kind == TechSlotKind.BuildRank) info.Append(info.Length > 0 ? "\n" : "").Append(TechTreeManager.DescribeBuildEffects(slot.fleetEffects));
                if (slot.grantsBuildPoints > 0) info.Append($"\n+{slot.grantsBuildPoints} build point(s) for the Builds page.");
                if (slot.grantsTrainLines > 0) info.Append($"\n+{slot.grantsTrainLines} train line(s).");
                if (slot.unlocksAutoRepair) info.Append("\nUnlocks Auto-Repair: rests at the end of the line take less time.");
            }
            else info.Append("Research a model that is connected to it to learn more.");
            int ahead = tech.TiersAhead(slot);
            if (!silhouette && state != TechSlotState.Researched && ahead > 0 && slot.kind != TechSlotKind.BuildRank)
                info.Append($"\nAhead of its time: +{ahead * (ctx.Balance != null ? ctx.Balance.aheadOfTimePenaltyPerTier : 0.5f) * 100f:0}% research time (raise Railroad Level).");
            right.SetInfo(info.ToString());

            ActiveResearch a = tech.GetActive(slot.id);
            right.ShowBar(a != null);
            if (a != null && right.Bar != null)
            {
                right.Bar.SetValue(a.Progress01);
                right.Bar.SetMarker(0, -1f);
                right.Bar.SetText($"{a.Progress01 * 100f:0}% · {TechTreeManager.FormatSeconds(a.remaining)} left");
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
                right.SetFooter(0, state == TechSlotState.Researched ? "Chosen" : lockReason == null ? "Choose (1 build point)" : lockReason.TrimEnd('.'),
                    () => { tech.TryStartSlot(slot.id, out string m); Toast(m); RefreshNow(); }, lockReason == null, UiButtonStyle.Main);
            }
            else if (state == TechSlotState.Researched)
            {
                bool craftable = slot.kind == TechSlotKind.Model;
                right.SetFooter(0, craftable ? "Researched — Craft in Shop" : "Researched", () => Hud?.OpenShop(ShopPanel.TabFor(slot.item)),
                    craftable, UiButtonStyle.Main);
            }
            else if (state == TechSlotState.Researching)
            {
                right.SetFooter(0, "Cancel research (refund)", () => { tech.CancelResearch(slot.id, out string m); Toast(m); RefreshNow(); },
                    true, UiButtonStyle.Danger);
            }
            else
            {
                bool affordable = tech.CanAffordSlot(slot, out string missing);
                bool slotFree = tech.FreeResearchSlots > 0 || tech.GetSlotResearchSeconds(slot) <= 0f;
                string label = lockReason == null
                    ? (!slotFree ? "All research slots busy" : $"Research  ${tech.GetSlotMoneyCost(slot)} · {TechTreeManager.FormatSeconds(tech.GetSlotResearchSeconds(slot))}")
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
                AddCheck(tech.IsSlotResearched(era.gateSlotId), tech.IsKnown(era.gateSlotId) ? $"{TitleOf(tech, era.gateSlotId)} ({era.title})" : era.title);
            foreach (string p in slot.prerequisites)
                if (!string.IsNullOrEmpty(p)) AddCheck(tech.IsSlotResearched(p), TitleOf(tech, p));
            if (slot.anyOfPrerequisites.Count > 0)
            {
                bool any = false;
                List<string> names = new List<string>();
                foreach (string p in slot.anyOfPrerequisites) { names.Add(TitleOf(tech, p)); any |= tech.IsSlotResearched(p); }
                AddCheck(any, "One of: " + string.Join(" / ", names));
            }
            foreach (TechRequirement r in slot.requirements)
                AddCheck(tech.IsRequirementMet(r), GivesAway(tech, r) ? Unknown : tech.DescribeRequirement(r));
            if (!string.IsNullOrEmpty(slot.exclusiveGroup))
                right.AddRow().SetText($"Choice: {slot.exclusiveGroup}", "Researching this locks the other models of this choice.");

            if (slot.materials != null && slot.materials.Count > 0)
                right.AddRow().SetText("Materials", FormatMaterials(slot.materials));
        }

        private void AddCheck(bool met, string label)
        {
            right.AddRow().SetKey("requirement")
                .SetText($"{(met ? "✓" : "✗")}  {label}", met ? "Done" : "Needed")
                .SetState(met, !met);
        }

        private void AddUpgradeRows(GameContext ctx, TechTreeManager tech, TechSlot slot)
        {
            if (slot.upgrades == null || slot.upgrades.Count == 0) return;
            right.AddRow().SetText("Upgrades inside this model");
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
                if (!string.IsNullOrEmpty(u.line)) sub.Append($"Line «{u.line}» · ");
                sub.Append(TechTreeManager.DescribeEffects(u.effects));
                if (u.unlocksAutoRepair) sub.Append(", unlocks Auto-Repair");
                if (active != null) sub.Append($" — {TechTreeManager.FormatSeconds(active.remaining)} left");
                else if (lockReason != null) sub.Append($" — {lockReason}");
                else if (!maxed && u.materials.Count > 0) sub.Append($" — {FormatMaterials(u.materials)}");

                string title = maxRank > 1 ? $"{u.displayName}  ({rank}/{maxRank})" : u.displayName;
                UiListRow row = right.AddRow().SetKey("upgrade")
                    .SetIcon(u.icon)
                    .SetText(title, sub.ToString())
                    .SetBar(active != null ? active.Progress01 : (maxRank > 1 ? (float)rank / maxRank : -1f))
                    .SetState(rank > 0, lockReason != null && lockReason.StartsWith("Line chosen"));

                if (active != null)
                    row.SetButtonA("Cancel", () => { tech.CancelResearch(u.id, out string m); Toast(m); RefreshNow(); }, true, UiButtonStyle.Danger);
                else if (maxed)
                    row.SetButtonA("Done", null, false);
                else
                {
                    bool canStart = lockReason == null && tech.CanAffordUpgrade(u, out _) &&
                                    (tech.FreeResearchSlots > 0 || tech.GetUpgradeResearchSeconds(u) <= 0f);
                    row.SetButtonA(lockReason != null ? "Locked" : $"${tech.GetUpgradeMoneyCost(u)}",
                        () => { tech.TryStartUpgrade(u.id, out string m); Toast(m); RefreshNow(); }, canStart, UiButtonStyle.Buy);
                }
            }
        }

        // ------------------------------------------------------------------ Text

        private static string ResearchStatus(TechTreeManager tech)
        {
            StringBuilder sb = new StringBuilder($"Research {tech.Active.Count}/{tech.ResearchSlotCount}");
            foreach (ActiveResearch a in tech.Active)
            {
                string title = a.id;
                if (a.isUpgrade && tech.TryFindUpgrade(a.id, out _, out _, out TechUpgrade u)) title = u.displayName;
                else if (tech.TryFindSlot(a.id, out _, out TechSlot s)) title = s.Title;
                sb.Append($"  ·  {title} {a.Progress01 * 100f:0}% ({TechTreeManager.FormatSeconds(a.remaining)})");
            }
            if (tech.FreeResearchSlots > 0) sb.Append($"  ·  {tech.FreeResearchSlots} free");
            return sb.ToString();
        }

        /// <summary>Model stats shown in the detail pane (edited on the LocomotiveDef / WagonDef asset).</summary>
        private static string ModelStats(GameContext ctx, GameDefinition item)
        {
            if (item is LocomotiveDef l)
            {
                string slots = l.UsesCategorySlots ? $"{l.PassengerSlots} passenger + {l.CargoSlots} cargo slots" : $"{l.WagonSlots} wagon slots";
                string kinds = l.AllowedWagonKinds != null && l.AllowedWagonKinds.Count > 0 ? string.Join(", ", System.Linq.Enumerable.Select(l.AllowedWagonKinds, k => UiFormat.Words(k.ToString()))) : (l.CanPullLength(WagonLength.Long) ? "any wagons" : "any wagons but long ones");
                int cap = ctx.Fleet.GetUpgradeLimit(l);
                return $"Tier {(l.Set != null ? l.Set.Tier : 0)} {UiFormat.Words(l.Role.ToString())} · {l.BaseSpeed:0.#} u/s · accel {l.Acceleration:0.#}\n" +
                       $"{slots} · pulls {kinds}\n" + (l.DescribeStrengths() is { Length: > 0 } good ? good + "\n" : "") +
                       $"Level cap {cap} · worn at most to {l.ConditionFloor * 100f:0}% · wear x{l.MaintenanceRate:0.##} · {UiFormat.LongestRest(ctx, l)}\n" +
                       $"Build: ${ctx.Fleet.GetBuildPrice(l)}{MaterialsSuffix(l.CraftMaterials)}{(l.CraftMinWelfare > 0 ? $" · Welfare {l.CraftMinWelfare}" : "")}";
            }
            if (item is WagonDef w)
            {
                string cap = w.Category == WagonCategory.Cargo ? $"{w.Capacity:0} cargo · {UiFormat.Care(w.Care)}" : (w.Capacity > 0f ? $"{w.Capacity:0} seats · comfort x{w.Comfort:0.0#}" : $"comfort x{w.Comfort:0.0#}");
                string passive = w.PassiveIncome > 0d ? $" · +${w.PassiveIncome:0.##}/s passive" : "";
                string mods = w.Modifiers != null && w.Modifiers.Count > 0 ? $"\nTrain effect: {TechTreeManager.DescribeEffects(w.Modifiers)}" : "";
                if (w.HasEffects) mods += $"\nSpecial: {w.DescribeEffects()}";
                return $"Tier {(w.Set != null ? w.Set.Tier : 0)} {w.Category} · {UiFormat.Words(w.Kind.ToString())} · {cap}{passive}{mods}\n" +
                       $"Level cap {ctx.Fleet.GetUpgradeLimit(w)} · Build: ${new BigNumber(w.CraftMoney)}{MaterialsSuffix(w.CraftMaterials)}";
            }
            return null;
        }

        private static string MaterialsSuffix(IReadOnlyList<ResourceAmount> mats)
        {
            string m = FormatMaterials(mats);
            return string.IsNullOrEmpty(m) ? "" : $" + {m}";
        }

        private static string FormatMaterials(IReadOnlyList<ResourceAmount> mats) => UiFormat.Materials(GameContext.Current, mats);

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
