using System;
using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>Raised when a slot is researched or an upgrade gains a rank.</summary>
    public readonly struct TechResearched
    {
        public readonly string NodeId;
        public readonly int Rank;
        public TechResearched(string nodeId, int rank) { NodeId = nodeId; Rank = rank; }
    }

    /// <summary>Raised when the first model of a train set becomes craftable.</summary>
    public readonly struct TrainSetUnlocked
    {
        public readonly string SetId;
        public TrainSetUnlocked(string setId) { SetId = setId; }
    }

    /// <summary>Raised when a research project starts, finishes or is cancelled.</summary>
    public readonly struct ResearchChanged
    {
        public readonly string Id;
        public readonly bool Completed;
        public readonly string Title;
        public ResearchChanged(string id, bool completed, string title) { Id = id; Completed = completed; Title = title; }
    }

    public enum TechSlotState
    {
        /// <summary>Not shown (reveal = Hidden and what it needs isn't researched).</summary>
        Hidden,
        /// <summary>Unknown: a blacked-out box without details, until a model connected to it is researched.</summary>
        Silhouette,
        /// <summary>Visible but prerequisites / requirements not met.</summary>
        Locked,
        /// <summary>Can be researched now (cost aside).</summary>
        Available,
        Researching,
        Researched
    }

    /// <summary>A running research project (a slot or one rank of an upgrade).</summary>
    [Serializable]
    public class ActiveResearch
    {
        public string id;
        public bool isUpgrade;
        public float remaining;
        public float total;
        public double paidMoney;
        /// <summary>Paid for and in line: starts once a research slot is free.</summary>
        public bool waiting;

        public float Progress01 => total > 0.0001f ? Mathf.Clamp01(1f - remaining / total) : 1f;
    }

    /// <summary>
    /// Player progress through the tech trees (<see cref="TechTreeDef"/>): which model slots are researched
    /// (= craftable), upgrade ranks inside slots, and the research projects running in the limited research slots.
    /// Research takes game time, so it continues offline. Upgrade effects apply to every copy of their model
    /// (see <see cref="TrainStats"/>).
    /// </summary>
    public sealed partial class TechTreeManager : ISaveable, IRunsInRealTime
    {
        [Serializable]
        private class Snapshot
        {
            // Field names kept from Phase 5 so old saves restore their upgrade ranks.
            public List<string> nodeIds = new List<string>();
            public List<int> ranks = new List<int>();
            public List<string> researchedSlots = new List<string>();
            public List<ActiveResearch> active = new List<ActiveResearch>();
        }

        private readonly DefinitionDatabase definitions;
        private readonly Wallet wallet;
        private readonly InventoryManager inventory;
        private readonly DevelopmentManager development;
        private FleetManager fleet;
        private GameBalance balance;
        private ManagerProgression manager;
        private Func<string, bool> questCompleted;

        private readonly HashSet<string> researchedSlots = new HashSet<string>();
        private readonly Dictionary<string, int> ranks = new Dictionary<string, int>();
        private readonly List<ActiveResearch> active = new List<ActiveResearch>();
        private readonly Dictionary<GameDefinition, List<StatModifier>> modifierCache = new Dictionary<GameDefinition, List<StatModifier>>();
        private static readonly List<StatModifier> Empty = new List<StatModifier>();

        private List<TechTreeDef> treeCache;
        private Dictionary<string, (TechTreeDef, TechSlot)> slotIndex;
        private Dictionary<string, (TechTreeDef, TechSlot, TechUpgrade)> upgradeIndex;
        private Dictionary<GameDefinition, (TechTreeDef, TechSlot)> itemIndex;

        public TechTreeManager(DefinitionDatabase definitions, Wallet wallet, InventoryManager inventory,
            DevelopmentManager development)
        {
            this.definitions = definitions;
            this.wallet = wallet;
            this.inventory = inventory;
            this.development = development;
        }

        public string SaveKey => "techTree";

        public void SetFleet(FleetManager fleetManager) => fleet = fleetManager;
        public void SetBalance(GameBalance gameBalance) => balance = gameBalance;
        /// <summary>Manager levels add research slots and research speed, and back the ManagerLevel requirement.</summary>
        public void SetManager(ManagerProgression managerProgression) => manager = managerProgression;
        public void SetQuestLookup(Func<string, bool> isQuestCompleted) => questCompleted = isQuestCompleted;

        // ------------------------------------------------------------------ Lookup

        /// <summary>Tab trees in tab order (legacy-format assets are skipped).</summary>
        public IReadOnlyList<TechTreeDef> Trees
        {
            get
            {
                EnsureIndex();
                return treeCache;
            }
        }

        public TechTreeDef GetTree(TechTab tab)
        {
            foreach (TechTreeDef t in Trees)
                if (t.Tab == tab) return t;
            return null;
        }

        public bool TryFindSlot(string slotId, out TechTreeDef tree, out TechSlot slot)
        {
            EnsureIndex();
            if (slotId != null && slotIndex.TryGetValue(slotId, out var hit)) { tree = hit.Item1; slot = hit.Item2; return true; }
            tree = null; slot = null;
            return false;
        }

        public bool TryFindUpgrade(string upgradeId, out TechTreeDef tree, out TechSlot slot, out TechUpgrade upgrade)
        {
            EnsureIndex();
            if (upgradeId != null && upgradeIndex.TryGetValue(upgradeId, out var hit))
            {
                tree = hit.Item1; slot = hit.Item2; upgrade = hit.Item3;
                return true;
            }
            tree = null; slot = null; upgrade = null;
            return false;
        }

        public TechSlot FindSlotForItem(GameDefinition item, out TechTreeDef tree)
        {
            EnsureIndex();
            if (item != null && itemIndex.TryGetValue(item, out var hit)) { tree = hit.Item1; return hit.Item2; }
            tree = null;
            return null;
        }

        private void EnsureIndex()
        {
            if (treeCache != null) return;
            treeCache = new List<TechTreeDef>();
            slotIndex = new Dictionary<string, (TechTreeDef, TechSlot)>();
            upgradeIndex = new Dictionary<string, (TechTreeDef, TechSlot, TechUpgrade)>();
            itemIndex = new Dictionary<GameDefinition, (TechTreeDef, TechSlot)>();
            if (definitions == null) return;

            foreach (TechTreeDef t in definitions.All<TechTreeDef>())
                if (t != null && !t.IsLegacyFormat) treeCache.Add(t);
            treeCache.Sort((a, b) => a.TabOrder != b.TabOrder ? a.TabOrder.CompareTo(b.TabOrder) : a.Tab.CompareTo(b.Tab));

            foreach (TechTreeDef t in treeCache)
                foreach (TechSlot s in t.Slots)
                {
                    if (s == null || string.IsNullOrEmpty(s.id)) continue;
                    if (!slotIndex.ContainsKey(s.id)) slotIndex[s.id] = (t, s);
                    if (s.item != null && !itemIndex.ContainsKey(s.item)) itemIndex[s.item] = (t, s);
                    foreach (TechUpgrade u in s.upgrades)
                        if (u != null && !string.IsNullOrEmpty(u.id) && !upgradeIndex.ContainsKey(u.id))
                            upgradeIndex[u.id] = (t, s, u);
                }
        }

        // ------------------------------------------------------------------ Models & sets

        public bool IsSlotResearched(string slotId)
        {
            if (string.IsNullOrEmpty(slotId)) return false;
            if (researchedSlots.Contains(slotId)) return true;
            if (!TryFindSlot(slotId, out _, out TechSlot slot)) return false;
            if (slot.researchedAtStart) return true;
            foreach (string legacy in slot.legacyNodeIds)
                if (GetUpgradeRank(legacy) > 0) return true;
            return false;
        }

        /// <summary>
        /// Can this locomotive / wagon be crafted? Models in a tree need their slot researched; models without a slot
        /// follow their set's "Unlocked At Start" flag.
        /// </summary>
        public bool IsItemUnlocked(GameDefinition item)
        {
            if (item == null) return true;
            TechSlot slot = FindSlotForItem(item, out _);
            if (slot != null) return IsSlotResearched(slot.id);
            TrainSetDef set = item is LocomotiveDef l ? l.Set : (item is WagonDef w ? w.Set : null);
            return set == null || set.UnlockedAtStart;
        }

        /// <summary>True when a researched slot lists this model's slot under "obsoletes" (no new crafting).</summary>
        public bool IsItemObsolete(GameDefinition item, out string replacedBy)
        {
            replacedBy = null;
            TechSlot slot = FindSlotForItem(item, out _);
            if (slot == null) return false;
            foreach (TechTreeDef t in Trees)
                foreach (TechSlot s in t.Slots)
                    if (s != null && s.obsoletes != null && s.obsoletes.Contains(slot.id) && IsSlotResearched(s.id))
                    {
                        replacedBy = s.Title;
                        return true;
                    }
            return false;
        }

        /// <summary>A set counts as unlocked once any model of it is craftable.</summary>
        public bool IsSetUnlocked(TrainSetDef set)
        {
            if (set == null) return true;
            bool anyModelInTree = false;
            foreach (TechTreeDef t in Trees)
                foreach (TechSlot s in t.Slots)
                {
                    TrainSetDef itemSet = s?.item is LocomotiveDef l ? l.Set : (s?.item is WagonDef w ? w.Set : null);
                    if (itemSet != set) continue;
                    anyModelInTree = true;
                    if (IsSlotResearched(s.id)) return true;
                }
            return !anyModelInTree && set.UnlockedAtStart;
        }

        /// <summary>Extra train lines granted by researched milestones.</summary>
        public int BonusTrainLines
        {
            get
            {
                int n = 0;
                foreach (TechTreeDef t in Trees)
                    foreach (TechSlot s in t.Slots)
                        if (s != null && s.grantsTrainLines > 0 && IsSlotResearched(s.id)) n += s.grantsTrainLines;
                return n;
            }
        }

        public int ResearchSlotCount
        {
            get
            {
                int n = (balance != null ? Math.Max(1, balance.researchSlots) : 2) + (manager != null ? manager.BonusResearchSlots : 0);
                foreach (TechTreeDef t in Trees)
                    foreach (TechSlot s in t.Slots)
                        if (s != null && s.grantsResearchSlots > 0 && IsSlotResearched(s.id)) n += s.grantsResearchSlots;
                return n;
            }
        }

        public IReadOnlyList<ActiveResearch> Active => active;
        public int FreeResearchSlots => Math.Max(0, ResearchSlotCount - active.Count);
        public ActiveResearch GetActive(string id) => active.Find(a => a.id == id);
        public bool IsResearching(string id) => GetActive(id) != null;

        // ------------------------------------------------------------------ Slot state

        public TechSlotState GetSlotState(TechTreeDef tree, TechSlot slot)
        {
            if (slot == null) return TechSlotState.Hidden;
            if (IsSlotResearched(slot.id)) return TechSlotState.Researched;
            if (IsResearching(slot.id)) return TechSlotState.Researching;
            if (GetSlotLockReason(tree, slot) == null) return TechSlotState.Available;
            if (IsNextToResearched(tree, slot)) return TechSlotState.Locked;
            return slot.reveal == TechReveal.Hidden ? TechSlotState.Hidden : TechSlotState.Silhouette;
        }

        /// <summary>True when the player may see what this slot is. An unknown one is a black box without any details.</summary>
        public bool IsKnown(TechTreeDef tree, TechSlot slot)
        {
            TechSlotState state = GetSlotState(tree, slot);
            return state != TechSlotState.Silhouette && state != TechSlotState.Hidden;
        }

        /// <summary>True when the player may see what this slot is (looks in all trees).</summary>
        public bool IsKnown(string slotId) => !TryFindSlot(slotId, out TechTreeDef tree, out TechSlot slot) || IsKnown(tree, slot);

        /// <summary>A model directly connected to this one is researched (for Silhouette and Hidden slots: all it needs).</summary>
        private bool IsNextToResearched(TechTreeDef tree, TechSlot slot)
        {
            if (slot.reveal == TechReveal.Always) return true;
            if (slot.reveal != TechReveal.Visible) return PrerequisitesMet(slot);
            bool connected = false;
            foreach (string p in slot.prerequisites)
                if (!string.IsNullOrEmpty(p)) { if (IsSlotResearched(p)) return true; connected = true; }
            if (slot.anyOfPrerequisites != null)
                foreach (string p in slot.anyOfPrerequisites)
                    if (!string.IsNullOrEmpty(p)) { if (IsSlotResearched(p)) return true; connected = true; }
            if (connected) return false;
            // Connected to nothing: known from the start, or once its era is open.
            TechEra era = tree != null ? tree.EraOf(slot.tier) : null;
            return era == null || string.IsNullOrEmpty(era.gateSlotId) || era.gateSlotId == slot.id || IsSlotResearched(era.gateSlotId);
        }

        private bool PrerequisitesMet(TechSlot slot)
        {
            foreach (string p in slot.prerequisites)
                if (!string.IsNullOrEmpty(p) && !IsSlotResearched(p)) return false;
            if (slot.anyOfPrerequisites != null && slot.anyOfPrerequisites.Count > 0)
            {
                bool any = false;
                foreach (string p in slot.anyOfPrerequisites)
                    if (IsSlotResearched(p)) { any = true; break; }
                if (!any) return false;
            }
            return true;
        }

        /// <summary>Why the slot can't be started (ignoring cost and free research slots), or null.</summary>
        public string GetSlotLockReason(TechTreeDef tree, TechSlot slot)
        {
            if (slot == null) return "Unknown slot.";
            if (IsSlotResearched(slot.id)) return "Researched.";
            if (IsResearching(slot.id)) return "Researching.";

            TechEra era = tree != null ? tree.EraOf(slot.tier) : null;
            if (era != null && !string.IsNullOrEmpty(era.gateSlotId) && era.gateSlotId != slot.id && !IsSlotResearched(era.gateSlotId))
                return $"Needs {TitleOf(era.gateSlotId)} ({era.title}).";

            foreach (string p in slot.prerequisites)
                if (!string.IsNullOrEmpty(p) && !IsSlotResearched(p)) return $"Needs {TitleOf(p)}.";

            if (slot.anyOfPrerequisites != null && slot.anyOfPrerequisites.Count > 0)
            {
                bool any = false;
                List<string> names = new List<string>();
                foreach (string p in slot.anyOfPrerequisites)
                {
                    if (IsSlotResearched(p)) { any = true; break; }
                    names.Add(TitleOf(p));
                }
                if (!any) return $"Needs one of: {string.Join(" / ", names)}.";
            }

            if (!string.IsNullOrEmpty(slot.exclusiveGroup) && tree != null)
                foreach (TechSlot other in tree.Slots)
                    if (other != null && other != slot && other.exclusiveGroup == slot.exclusiveGroup &&
                        (IsSlotResearched(other.id) || IsResearching(other.id)))
                        return $"Chose {other.Title} instead.";

            foreach (TechRequirement r in slot.requirements)
                if (!IsRequirementMet(r)) return $"Needs {DescribeRequirement(r)}.";
            if (slot.kind == TechSlotKind.BuildRank && FreeBuildPoints <= 0) return "Needs a build point.";
            return null;
        }

        public BigNumber GetSlotMoneyCost(TechSlot slot) => slot != null ? new BigNumber(Math.Max(0d, slot.moneyCost)) : BigNumber.Zero;

        /// <summary>Research time after research speed and the ahead-of-time penalty.</summary>
        public float GetSlotResearchSeconds(TechSlot slot)
        {
            if (slot == null) return 0f;
            float seconds = slot.researchSeconds / ResearchSpeed;
            float penalty = balance != null ? balance.aheadOfTimePenaltyPerTier : 0.5f;
            int tiersAhead = slot.tier - (GetHighestRailLevel() + 1);
            if (tiersAhead > 0 && penalty > 0f) seconds *= 1f + penalty * tiersAhead;
            seconds *= NextTierFactor(slot);
            return Mathf.Max(0f, seconds);
        }

        public int TiersAhead(TechSlot slot) => slot != null ? Math.Max(0, slot.tier - (GetHighestRailLevel() + 1)) : 0;

        private float ResearchSpeed =>
            (balance != null ? Mathf.Max(0.01f, balance.researchSpeed) : 1f) * (1f + (manager != null ? manager.ResearchSpeedBonus : 0f));

        public bool CanAffordSlot(TechSlot slot, out string missing)
        {
            missing = null;
            BigNumber cost = GetSlotMoneyCost(slot);
            if (wallet != null && !wallet.CanAfford(cost)) { missing = $"Need ${cost}."; return false; }
            if (inventory != null && !inventory.CanAffordMaterials(slot.materials, out missing)) return false;
            return true;
        }

        public bool TryStartSlot(string slotId, out string message)
        {
            if (!TryFindSlot(slotId, out TechTreeDef tree, out TechSlot slot)) { message = "Unknown research."; return false; }
            message = GetSlotLockReason(tree, slot);
            if (message != null) return false;
            float seconds = GetSlotResearchSeconds(slot);
            if (seconds > 0f && FreeResearchSlots <= 0 && !CanQueueResearch) { message = $"All {ResearchSlotCount} research slots are busy."; return false; }
            if (!CanAffordSlot(slot, out message)) return false;

            BigNumber cost = GetSlotMoneyCost(slot);
            wallet?.TrySpend(cost);
            inventory?.TrySpendMaterials(slot.materials, out _);

            if (seconds <= 0f)
            {
                CompleteSlot(slot);
                message = $"{slot.Title} researched!";
                return true;
            }

            bool queued = FreeResearchSlots <= 0;
            active.Add(new ActiveResearch { id = slot.id, isUpgrade = false, remaining = seconds, total = seconds, paidMoney = (double)cost, waiting = queued });
            message = queued ? $"{slot.Title} is next in line." : $"Researching {slot.Title} ({FormatSeconds(seconds)}).";
            EventBus.Publish(new ResearchChanged(slot.id, false, slot.Title));
            return true;
        }

        // ------------------------------------------------------------------ Upgrades inside slots

        public int GetUpgradeRank(string upgradeId) => upgradeId != null && ranks.TryGetValue(upgradeId, out int r) ? r : 0;

        /// <summary>The upgrade already chosen in an exclusive line of this slot, or null.</summary>
        public TechUpgrade GetLineChoice(TechSlot slot, string line)
        {
            if (slot == null || string.IsNullOrEmpty(line)) return null;
            foreach (TechUpgrade u in slot.upgrades)
                if (u != null && u.line == line && (GetUpgradeRank(u.id) > 0 || IsResearching(u.id))) return u;
            return null;
        }

        public string GetUpgradeLockReason(TechSlot slot, TechUpgrade up)
        {
            if (slot == null || up == null) return "Unknown upgrade.";
            if (!IsSlotResearched(slot.id)) return $"Research {slot.Title} first.";
            if (GetUpgradeRank(up.id) >= Math.Max(1, up.maxRank)) return "Maxed.";
            if (IsResearching(up.id)) return "Researching.";

            foreach (string p in up.prerequisites)
            {
                if (string.IsNullOrEmpty(p)) continue;
                if (p.StartsWith(TechTreeDef.LinePrefix))
                {
                    string lineName = p.Substring(TechTreeDef.LinePrefix.Length);
                    TechUpgrade chosen = GetLineChoice(slot, lineName);
                    if (chosen == null || GetUpgradeRank(chosen.id) <= 0) return "First choose one of the \"Pick one\" upgrades.";
                    continue;
                }
                if (GetUpgradeRank(p) <= 0)
                {
                    TechUpgrade pre = slot.FindUpgrade(p);
                    return $"Needs {(pre != null ? pre.displayName : p)}.";
                }
            }

            if (!string.IsNullOrEmpty(up.line))
            {
                TechUpgrade chosen = GetLineChoice(slot, up.line);
                if (chosen != null && chosen != up) return $"You chose {chosen.displayName}.";
            }

            if (up.requiredModelLevel > 0 && GetBestModelLevel(slot.item) < up.requiredModelLevel)
                return $"Needs a {slot.Title} at Lv.{up.requiredModelLevel}.";

            foreach (TechRequirement r in up.requirements)
                if (!IsRequirementMet(r)) return $"Needs {DescribeRequirement(r)}.";
            return null;
        }

        public BigNumber GetUpgradeMoneyCost(TechUpgrade up) =>
            up != null ? new BigNumber(up.MoneyCostAtRank(GetUpgradeRank(up.id))) : BigNumber.Zero;

        public float GetUpgradeResearchSeconds(TechUpgrade up) =>
            up != null ? up.SecondsAtRank(GetUpgradeRank(up.id)) / ResearchSpeed : 0f;

        public bool CanAffordUpgrade(TechUpgrade up, out string missing)
        {
            missing = null;
            if (up == null) return false;
            BigNumber cost = GetUpgradeMoneyCost(up);
            if (wallet != null && !wallet.CanAfford(cost)) { missing = $"Need ${cost}."; return false; }
            if (inventory != null && !inventory.CanAffordMaterials(up.materials, out missing)) return false;
            return true;
        }

        public bool TryStartUpgrade(string upgradeId, out string message)
        {
            if (!TryFindUpgrade(upgradeId, out _, out TechSlot slot, out TechUpgrade up)) { message = "Unknown upgrade."; return false; }
            message = GetUpgradeLockReason(slot, up);
            if (message != null) return false;
            float seconds = GetUpgradeResearchSeconds(up);
            if (seconds > 0f && FreeResearchSlots <= 0 && !CanQueueResearch) { message = $"All {ResearchSlotCount} research slots are busy."; return false; }
            if (!CanAffordUpgrade(up, out message)) return false;

            BigNumber cost = GetUpgradeMoneyCost(up);
            wallet?.TrySpend(cost);
            inventory?.TrySpendMaterials(up.materials, out _);

            if (seconds <= 0f)
            {
                CompleteUpgrade(slot, up);
                message = $"{up.displayName} researched!";
                return true;
            }
            bool queued = FreeResearchSlots <= 0;
            active.Add(new ActiveResearch { id = up.id, isUpgrade = true, remaining = seconds, total = seconds, paidMoney = (double)cost, waiting = queued });
            message = queued ? $"{up.displayName} is next in line." : $"Researching {up.displayName} ({FormatSeconds(seconds)}).";
            EventBus.Publish(new ResearchChanged(up.id, false, up.displayName));
            return true;
        }

        /// <summary>Stops a project and refunds its money (GameBalance.researchCancelRefund) and materials.</summary>
        public bool CancelResearch(string id, out string message)
        {
            ActiveResearch a = GetActive(id);
            if (a == null) { message = "Not being researched."; return false; }
            active.Remove(a);
            StartWaiting();
            double refundRate = balance != null ? balance.researchCancelRefund : 1f;
            if (a.paidMoney > 0d && refundRate > 0d) wallet?.Add(new BigNumber(a.paidMoney * refundRate));

            List<ResourceAmount> mats = null;
            string title = id;
            if (a.isUpgrade && TryFindUpgrade(id, out _, out _, out TechUpgrade up)) { mats = up.materials; title = up.displayName; }
            else if (!a.isUpgrade && TryFindSlot(id, out _, out TechSlot slot)) { mats = slot.materials; title = slot.Title; }
            if (mats != null && inventory != null)
                foreach (ResourceAmount m in mats)
                    if (m.resource != null && m.amount > 0) inventory.Add(m.resource, m.amount);

            message = $"Cancelled {title}; refunded.";
            EventBus.Publish(new ResearchChanged(id, false, title));
            return true;
        }

        // ------------------------------------------------------------------ Simulation

        public void Simulate(double deltaSeconds)
        {
            if (deltaSeconds <= 0d || active.Count == 0) return;
            // From one finished project to the next, so that what waits in line starts at the right moment, offline too.
            StartWaiting();
            while (deltaSeconds > 0d && RunningResearch > 0)
            {
                double step = deltaSeconds;
                foreach (ActiveResearch a in active)
                    if (!a.waiting) step = Math.Min(step, Math.Max(0f, a.remaining));
                RunResearch(step);
                deltaSeconds -= step;
                StartWaiting();
            }
        }

        private void RunResearch(double seconds)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                ActiveResearch a = active[i];
                if (a.waiting) continue;
                a.remaining -= (float)seconds;
                if (a.remaining > 0f) continue;
                active.RemoveAt(i);
                if (a.isUpgrade)
                {
                    if (TryFindUpgrade(a.id, out _, out TechSlot slot, out TechUpgrade up)) CompleteUpgrade(slot, up);
                }
                else if (TryFindSlot(a.id, out _, out TechSlot slot))
                {
                    CompleteSlot(slot);
                }
            }
        }

        private void CompleteSlot(TechSlot slot)
        {
            TrainSetDef set = slot.item is LocomotiveDef l ? l.Set : (slot.item is WagonDef w ? w.Set : null);
            bool setWasOpen = set == null || IsSetUnlocked(set);

            researchedSlots.Add(slot.id);
            modifierCache.Clear();
            fleetEffects = null;
            if (slot.unlocksAutoRepair) fleet?.UnlockAutoRepair();

            EventBus.Publish(new ResearchChanged(slot.id, true, slot.Title));
            EventBus.Publish(new TechResearched(slot.id, 1));
            if (!setWasOpen && set != null) EventBus.Publish(new TrainSetUnlocked(set.Id));
            EventBus.Publish(new FleetChanged(0));
        }

        private void CompleteUpgrade(TechSlot slot, TechUpgrade up)
        {
            int rank = GetUpgradeRank(up.id) + 1;
            ranks[up.id] = rank;
            modifierCache.Clear();
            if (up.unlocksAutoRepair) fleet?.UnlockAutoRepair();
            EventBus.Publish(new ResearchChanged(up.id, true, up.displayName));
            EventBus.Publish(new TechResearched(up.id, rank));
            EventBus.Publish(new FleetChanged(0));
        }

        // ------------------------------------------------------------------ Effects

        /// <summary>Researched upgrade effects of a model's slot, already scaled by rank.</summary>
        public IReadOnlyList<StatModifier> GetModifiers(GameDefinition item)
        {
            if (item == null) return Empty;
            if (modifierCache.TryGetValue(item, out List<StatModifier> cached)) return cached;

            List<StatModifier> list = new List<StatModifier>();
            TechSlot slot = FindSlotForItem(item, out _);
            if (slot != null)
                foreach (TechUpgrade u in slot.upgrades)
                {
                    if (u == null || u.effects == null) continue;
                    int rank = GetUpgradeRank(u.id);
                    if (rank <= 0) continue;
                    foreach (StatModifier m in u.effects)
                    {
                        StatModifier scaled = m;
                        scaled.value = m.op == ModifierOp.Add ? m.value * rank : Mathf.Pow(m.value, rank);
                        list.Add(scaled);
                    }
                }
            modifierCache[item] = list;
            return list;
        }

        // ------------------------------------------------------------------ Requirements

        public bool IsRequirementMet(TechRequirement r)
        {
            if (r == null) return true;
            switch (r.type)
            {
                case TechRequirementType.WelfareLevel: return GetHighestWelfare() >= r.intValue;
                case TechRequirementType.RailLevel: return GetHighestRailLevel() >= r.intValue;
                case TechRequirementType.QuestCompleted:
                    return r.quest == null || (questCompleted != null && questCompleted(r.quest.Id));
                case TechRequirementType.SlotResearched: return string.IsNullOrEmpty(r.text) || IsSlotResearched(r.text);
                case TechRequirementType.ModelOwned: return CountOwned(r.model) >= Math.Max(1, r.intValue);
                case TechRequirementType.ModelAtLevel: return GetBestModelLevel(r.model) >= r.intValue;
                case TechRequirementType.TrainLines: return fleet != null && fleet.Trains.Count >= r.intValue;
                case TechRequirementType.LifetimeEarnings:
                    return wallet == null || wallet.LifetimeEarned >= new BigNumber(r.moneyValue);
                case TechRequirementType.UpgradeResearched: return GetUpgradeRank(r.text) >= Math.Max(1, r.intValue);
                case TechRequirementType.ManagerLevel: return manager == null || manager.Level >= r.intValue;
                case TechRequirementType.PathRank: return GetPathRank(r.text) >= Math.Max(1, r.intValue);
                default: return true;
            }
        }

        public string DescribeRequirement(TechRequirement r)
        {
            if (r == null) return "";
            if (!string.IsNullOrEmpty(r.customLabel)) return r.customLabel;
            string model = r.model != null ? r.model.DisplayName : "?";
            switch (r.type)
            {
                case TechRequirementType.WelfareLevel: return $"Welfare {r.intValue}";
                case TechRequirementType.RailLevel: return $"Rail Lv.{r.intValue} (now {GetHighestRailLevel()})";
                case TechRequirementType.QuestCompleted: return $"contract \"{(r.quest != null ? r.quest.DisplayName : "?")}\"";
                case TechRequirementType.SlotResearched: return $"{TitleOf(r.text)} researched";
                case TechRequirementType.ModelOwned: return $"{Math.Max(1, r.intValue)}× {model} owned";
                case TechRequirementType.ModelAtLevel: return $"a {model} at Lv.{r.intValue}";
                case TechRequirementType.TrainLines: return $"{r.intValue} train lines";
                case TechRequirementType.LifetimeEarnings: return $"${new BigNumber(r.moneyValue)} earned in total{(wallet != null ? $" (now ${wallet.LifetimeEarned})" : "")}";
                case TechRequirementType.UpgradeResearched:
                    return TryFindUpgrade(r.text, out _, out _, out TechUpgrade u)
                        ? $"{u.displayName}{(r.intValue > 1 ? $" rank {r.intValue}" : "")}" : $"upgrade {r.text}";
                case TechRequirementType.ManagerLevel: return $"Manager Lv.{r.intValue}";
                case TechRequirementType.PathRank: return $"{PathName(r.text)} rank {Math.Max(1, r.intValue)} (Builds)";
                default: return r.type.ToString();
            }
        }

        private int CountOwned(GameDefinition model)
        {
            if (fleet == null || model == null) return 0;
            int n = 0;
            foreach (TrainState t in fleet.Trains)
            {
                if (t.locomotiveId == model.Id) n++;
                foreach (WagonState w in t.wagons)
                    if (w.defId == model.Id) n++;
            }
            foreach (SpareLocomotive s in fleet.SpareLocomotives) if (s.defId == model.Id) n++;
            foreach (WagonState w in fleet.SpareWagons) if (w.defId == model.Id) n++;
            return n;
        }

        private int GetBestModelLevel(GameDefinition model)
        {
            if (fleet == null || model == null) return 0;
            int best = 0;
            foreach (TrainState t in fleet.Trains)
            {
                if (t.locomotiveId == model.Id) best = Math.Max(best, t.locomotiveLevel);
                foreach (WagonState w in t.wagons)
                    if (w.defId == model.Id) best = Math.Max(best, w.level);
            }
            foreach (SpareLocomotive s in fleet.SpareLocomotives) if (s.defId == model.Id) best = Math.Max(best, s.level);
            foreach (WagonState w in fleet.SpareWagons) if (w.defId == model.Id) best = Math.Max(best, w.level);
            return best;
        }

        private int GetHighestWelfare()
        {
            if (development == null || definitions == null) return 0;
            int best = 0;
            foreach (RegionDef r in definitions.All<RegionDef>())
                best = Math.Max(best, development.GetRegionWelfareLevel(r));
            return best;
        }

        private int GetHighestRailLevel()
        {
            if (development == null || definitions == null) return 0;
            int best = 0;
            foreach (RegionDef r in definitions.All<RegionDef>())
                best = Math.Max(best, development.GetRegionRailLevel(r));
            return best;
        }

        private string TitleOf(string slotId) =>
            TryFindSlot(slotId, out _, out TechSlot s) ? s.Title : slotId;

        // ------------------------------------------------------------------ Text helpers

        /// <summary>"+10% Speed, +1 Cargo Slots".</summary>
        public static string DescribeEffects(IReadOnlyList<StatModifier> effects)
        {
            if (effects == null) return "";
            List<string> parts = new List<string>();
            foreach (StatModifier m in effects)
            {
                string stat = StatLabel(m.stat);
                if (m.stat == StatType.ConditionFloor && m.op == ModifierOp.Add) { parts.Add($"{(m.value >= 0f ? "+" : "")}{m.value * 100f:0.#}% {stat}"); continue; }
                parts.Add(m.op == ModifierOp.Multiply
                    ? $"{(m.value >= 1f ? "+" : "")}{(m.value - 1f) * 100f:0.#}% {stat}"
                    : $"{(m.value >= 0f ? "+" : "")}{m.value:0.##} {stat}");
            }
            return string.Join(", ", parts);
        }

        public static string StatLabel(StatType stat)
        {
            switch (stat)
            {
                case StatType.CargoWeightCapacity: return "Cargo";
                case StatType.PassengerCapacity: return "Seats";
                case StatType.MoneyMultiplier: return "Income";
                case StatType.PassiveIncome: return "Passive Income";
                case StatType.MaintenanceRate: return "Wear";
                case StatType.WelfareRate: return "Town Growth";
                case StatType.StopPenalty: return "Station Time";
                case StatType.PassengerSlots: return "Passenger Slots";
                case StatType.CargoSlots: return "Cargo Slots";
                case StatType.WagonSlots: return "Wagon Slots";
                case StatType.ConditionFloor: return "Lowest Condition";
                case StatType.RestTime: return "Rest Time";
                case StatType.PlayerXp: return "XP";
                case StatType.PassengerPay: return "Fares";
                case StatType.CargoPay: return "Freight Pay";
                case StatType.ServicePay: return "Order Bonus";
                case StatType.LuxuryPay: return "Luxury Pay";
                case StatType.BuildPrice: return "Price";
                default: return stat.ToString();
            }
        }

        public static string FormatSeconds(float seconds)
        {
            int total = Mathf.Max(0, Mathf.RoundToInt(seconds));
            if (total >= 3600) return $"{total / 3600}h {(total % 3600) / 60:00}m";
            if (total >= 60) return $"{total / 60}m {total % 60:00}s";
            return $"{total}s";
        }

        // ------------------------------------------------------------------ Persistence

        public string Capture()
        {
            Snapshot snap = new Snapshot();
            foreach (KeyValuePair<string, int> kv in ranks)
            {
                snap.nodeIds.Add(kv.Key);
                snap.ranks.Add(kv.Value);
            }
            snap.researchedSlots.AddRange(researchedSlots);
            snap.active.AddRange(active);
            return JsonUtility.ToJson(snap);
        }

        public void Restore(string json)
        {
            ranks.Clear();
            researchedSlots.Clear();
            active.Clear();
            modifierCache.Clear();
            fleetEffects = null;

            Snapshot snap = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Snapshot>(json);
            if (snap != null)
            {
                if (snap.nodeIds != null)
                    for (int i = 0; i < snap.nodeIds.Count && i < snap.ranks.Count; i++)
                        if (!string.IsNullOrEmpty(snap.nodeIds[i]) && snap.ranks[i] > 0) ranks[snap.nodeIds[i]] = snap.ranks[i];
                if (snap.researchedSlots != null)
                    foreach (string s in snap.researchedSlots)
                        if (!string.IsNullOrEmpty(s)) researchedSlots.Add(s);
                if (snap.active != null)
                    foreach (ActiveResearch a in snap.active)
                        if (a != null && !string.IsNullOrEmpty(a.id)) active.Add(a);
            }

            // Re-apply one-off unlocks.
            if (fleet == null || fleet.AutoRepairUnlocked) return;
            foreach (TechTreeDef t in Trees)
                foreach (TechSlot s in t.Slots)
                {
                    if (s == null) continue;
                    bool unlock = s.unlocksAutoRepair && IsSlotResearched(s.id);
                    foreach (TechUpgrade u in s.upgrades)
                        if (u != null && u.unlocksAutoRepair && GetUpgradeRank(u.id) > 0) unlock = true;
                    if (unlock) { fleet.UnlockAutoRepair(); return; }
                }
        }

        /// <summary>Test / editor helper: forget the cached tree index after changing tree assets.</summary>
        public void InvalidateIndex()
        {
            treeCache = null;
            modifierCache.Clear();
            fleetEffects = null;
        }
    }
}
