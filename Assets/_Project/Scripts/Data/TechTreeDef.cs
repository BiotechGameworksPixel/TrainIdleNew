using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace TrainIdle.Data
{
    /// <summary>The three pages of the research screen (tabs along the top).</summary>
    public enum TechTab
    {
        Locomotives,
        PassengerWagons,
        CargoWagons,
        /// <summary>The build paths: one lane per path, ranks cost build points. (Append only: saved by number.)</summary>
        Builds
    }

    /// <summary>What a slot in the tree is.</summary>
    public enum TechSlotKind
    {
        /// <summary>A locomotive or wagon model. Researching it unlocks crafting it in the Shop.</summary>
        Model,
        /// <summary>A milestone with no model (e.g. "Diesel Engines"): gates an era, can grant research slots / train lines.</summary>
        Milestone,
        /// <summary>One rank of a build path (its lane is the path). Costs a build point and changes the whole railway.</summary>
        BuildRank
    }

    /// <summary>When a slot stops being an unknown, blacked-out box. (Append new ones at the end: saved by index.)</summary>
    public enum TechReveal
    {
        /// <summary>The usual: unknown until one of the models it is directly connected to is researched.</summary>
        Visible,
        /// <summary>Unknown until everything it is connected to is researched.</summary>
        Silhouette,
        /// <summary>Not even a box until everything it is connected to is researched.</summary>
        Hidden,
        /// <summary>Never unknown: readable from the start.</summary>
        Always
    }

    /// <summary>Extra unlock conditions on a slot or upgrade (all must be met).</summary>
    public enum TechRequirementType
    {
        /// <summary>Any region at Welfare Level ≥ Int Value.</summary>
        WelfareLevel,
        /// <summary>Any region at Railroad Level ≥ Int Value.</summary>
        RailLevel,
        /// <summary>The contract in Quest is completed.</summary>
        QuestCompleted,
        /// <summary>The slot with id Text is researched (works across tabs).</summary>
        SlotResearched,
        /// <summary>The fleet owns ≥ Int Value of Model (locomotives or wagons).</summary>
        ModelOwned,
        /// <summary>Some owned Model has reached level ≥ Int Value (e.g. "Red Tank at its Lv.6 cap").</summary>
        ModelAtLevel,
        /// <summary>The player runs ≥ Int Value train lines.</summary>
        TrainLines,
        /// <summary>Lifetime earnings ≥ Money Value.</summary>
        LifetimeEarnings,
        /// <summary>The upgrade with id Text has rank ≥ Int Value (default 1).</summary>
        UpgradeResearched,
        /// <summary>Manager (Conductor) level ≥ Int Value. (Append new types at the end: saved by index.)</summary>
        ManagerLevel,
        /// <summary>The build path with lane id Text (Builds tab) has rank ≥ Int Value.</summary>
        PathRank
    }

    /// <summary>
    /// What a rank of a build path does to the whole railway. Roles empty = every train. Kinds are for Passenger Pay and
    /// Cargo Pay: then only that share of the seats / freight counts that rides in wagons of these kinds.
    /// </summary>
    [Serializable]
    public class BuildEffect
    {
        public StatType stat;
        public ModifierOp op = ModifierOp.Multiply;
        public float value = 1f;
        [Tooltip("Only trains with these locomotives. Empty = every train.")]
        public List<LocomotiveRole> roles = new List<LocomotiveRole>();
        [Tooltip("Passenger Pay / Cargo Pay only: counts for the share of the load in wagons of these kinds. Empty = all of it.")]
        public List<WagonKind> kinds = new List<WagonKind>();

        public StatModifier Modifier => new StatModifier { stat = stat, op = op, value = value };
        public bool AppliesTo(LocomotiveRole role) => roles == null || roles.Count == 0 || roles.Contains(role);
    }

    [Serializable]
    public class TechRequirement
    {
        public TechRequirementType type = TechRequirementType.WelfareLevel;
        [Tooltip("Level / count / rank, depending on the type.")]
        public int intValue = 1;
        [Tooltip("LifetimeEarnings only.")]
        public double moneyValue;
        [Tooltip("SlotResearched / UpgradeResearched: the id.")]
        public string text;
        [Tooltip("ModelOwned / ModelAtLevel: the locomotive or wagon.")]
        public GameDefinition model;
        [Tooltip("QuestCompleted: the contract.")]
        public QuestDef quest;
        [Tooltip("Optional text shown to the player instead of the automatic one.")]
        public string customLabel;
    }

    /// <summary>A vertical lane (column group) on a tab, e.g. "Express" or "Sleeper".</summary>
    [Serializable]
    public class TechLane
    {
        public string id = "lane";
        public string title = "Lane";
        [Tooltip("Column where the lane starts (0 = leftmost).")]
        [Min(0)] public int column;
        [Tooltip("How many columns the lane takes (2 = room for two models side by side).")]
        [Min(1)] public int width = 1;
        public Color tint = Color.white;
        [TextArea(1, 3)] public string description;
    }

    /// <summary>A horizontal row of the tree: one tier (like the years in HOI4).</summary>
    [Serializable]
    public class TechTierRow
    {
        public int tier;
        public string label = "Tier 0";
        [Tooltip("The set (upgrade cap, tier number) models on this row belong to. Informational for the designer.")]
        public TrainSetDef set;
    }

    /// <summary>
    /// A framed block of tiers (like HOI4's "Jet Engines" box). Every slot inside needs the gate milestone researched.
    /// </summary>
    [Serializable]
    public class TechEra
    {
        public string id = "era";
        public string title = "New Era";
        public int fromTier = 3;
        public int toTier = 4;
        [Tooltip("Id of the Milestone slot that opens this era. On this tab it is drawn at the top-left of the frame; it may also be a slot on another tab (e.g. wagon eras gated by the Locomotives milestone).")]
        public string gateSlotId;
        public Color tint = new Color(0.82f, 0.42f, 0.15f, 1f);
    }

    /// <summary>
    /// An upgrade that lives INSIDE a slot (its model). Effects apply to every copy of that model.
    /// Upgrades in the same <see cref="line"/> are a choice: researching one locks the others.
    /// </summary>
    [Serializable]
    public class TechUpgrade
    {
        [Tooltip("Unique id across the whole game (saves use it). Never rename after release.")]
        public string id = "upgrade_id";
        public string displayName = "New Upgrade";
        [TextArea(1, 3)] public string description;
        public Sprite icon;

        [Header("Requirements")]
        [Tooltip("Upgrade ids (same slot) researched first, or \"line:<Line Name>\" = any upgrade of that line.")]
        public List<string> prerequisites = new List<string>();
        [Tooltip("Exclusive line inside this slot (e.g. \"Specialisation\").")]
        public string line;
        [Tooltip("Some owned copy of this model must be at least this level (0 = none).")]
        [Min(0)] public int requiredModelLevel;
        public List<TechRequirement> requirements = new List<TechRequirement>();

        [Header("Cost & Time (per rank)")]
        [Min(1)] public int maxRank = 1;
        [Min(0)] public double moneyCost = 100d;
        [Tooltip("Cost multiplier per further rank.")]
        [Min(1f)] public double moneyGrowth = 1.5d;
        public List<ResourceAmount> materials = new List<ResourceAmount>();
        [Tooltip("Research time in game seconds (runs offline too). 0 = instant.")]
        [Min(0)] public float researchSeconds = 300f;
        [Min(1f)] public float researchGrowth = 1.3f;

        [Header("Effects (per rank)")]
        [Tooltip("Add values stack per rank; Multiply values compound per rank.")]
        public List<StatModifier> effects = new List<StatModifier>();
        public bool unlocksAutoRepair;

        public double MoneyCostAtRank(int currentRank) =>
            Math.Max(0d, moneyCost * Math.Pow(Math.Max(1d, moneyGrowth), Math.Max(0, currentRank)));

        public float SecondsAtRank(int currentRank) =>
            Mathf.Max(0f, researchSeconds * Mathf.Pow(Mathf.Max(1f, researchGrowth), Mathf.Max(0, currentRank)));
    }

    /// <summary>
    /// One box in the tree. A Model slot points at a <see cref="LocomotiveDef"/> or <see cref="WagonDef"/> whose stats
    /// (speed, slots, capacity, level cap, allowed wagon kinds, …) are edited on that asset — the Tech Tree Designer
    /// shows them inline.
    /// </summary>
    [Serializable]
    public class TechSlot
    {
        [Tooltip("Unique id across the whole game (saves use it). Never rename after release.")]
        public string id = "slot_id";
        public TechSlotKind kind = TechSlotKind.Model;
        [Tooltip("Model slots: the LocomotiveDef or WagonDef this unlocks.")]
        public GameDefinition item;
        [Tooltip("Milestones (or to rename a model in the tree only).")]
        public string displayName;
        [TextArea(1, 4)] public string description;
        [Tooltip("Milestone icon (models use the model's icon).")]
        public Sprite icon;

        [Header("Placement")]
        public string laneId = "lane";
        public int tier;
        [Tooltip("Column inside the lane (0 = first), for lanes wider than one.")]
        [Min(0)] public int subColumn;

        [Header("Unlocking")]
        [Tooltip("Already researched in a new game (starter models).")]
        public bool researchedAtStart;
        [Tooltip("All of these slot ids must be researched (solid connectors).")]
        public List<string> prerequisites = new List<string>();
        [Tooltip("At least one of these slot ids must be researched (dotted connectors).")]
        public List<string> anyOfPrerequisites = new List<string>();
        [Tooltip("Slots sharing a group are a choice: researching one locks the rest.")]
        public string exclusiveGroup;
        public List<TechRequirement> requirements = new List<TechRequirement>();
        public TechReveal reveal = TechReveal.Visible;

        [Header("Research Cost & Time")]
        [Min(0)] public double moneyCost = 500d;
        public List<ResourceAmount> materials = new List<ResourceAmount>();
        [Tooltip("Research time in game seconds (runs offline too). 0 = instant.")]
        [Min(0)] public float researchSeconds = 1200f;

        [Header("Upgrades inside this slot")]
        public List<TechUpgrade> upgrades = new List<TechUpgrade>();

        [Header("Milestone rewards / misc")]
        [Tooltip("Extra research slots (parallel research) once researched.")]
        [Min(0)] public int grantsResearchSlots;
        [Tooltip("Extra train lines (max trains) once researched.")]
        [Min(0)] public int grantsTrainLines;
        [Tooltip("Build points (Builds tab) once researched.")]
        [Min(0)] public int grantsBuildPoints;
        [Tooltip("Build Rank slots: what this rank does to the whole railway.")]
        public List<BuildEffect> fleetEffects = new List<BuildEffect>();
        public bool unlocksAutoRepair;
        [Tooltip("Slot ids whose models can no longer be crafted once this is researched (owned ones keep running).")]
        public List<string> obsoletes = new List<string>();

        [Header("Designer")]
        [Tooltip("Old Phase 5 node ids: if a save researched any of these, this slot counts as researched.")]
        public List<string> legacyNodeIds = new List<string>();
        [TextArea(2, 6)] public string designerNotes;

        public string Title => !string.IsNullOrEmpty(displayName) ? displayName : (item != null ? item.DisplayName : id);
        public Sprite Icon
        {
            get
            {
                if (icon != null || item == null) return icon;
                if (item.Icon != null) return item.Icon;
                if (item is LocomotiveDef l) return l.SideViewSprite;
                if (item is WagonDef w) return w.SideViewSprite;
                return null;
            }
        }

        public TechUpgrade FindUpgrade(string upgradeId)
        {
            if (string.IsNullOrEmpty(upgradeId) || upgrades == null) return null;
            foreach (TechUpgrade u in upgrades)
                if (u != null && u.id == upgradeId) return u;
            return null;
        }
    }

    /// <summary>
    /// One tab of the research screen (Locomotives / Passenger Wagons / Cargo Wagons), laid out like HOI4:
    /// tier rows top to bottom, lanes left to right, model slots in the cells, connectors from prerequisites,
    /// and era frames that need a gate milestone. Edit it with TrainIdle ▸ Tech Tree Designer.
    /// </summary>
    [CreateAssetMenu(menuName = "TrainIdle/Tech Tree", fileName = "Tech_")]
    public class TechTreeDef : GameDefinition
    {
        /// <summary>Prerequisite prefix meaning "any researched upgrade of this line".</summary>
        public const string LinePrefix = "line:";

        [SerializeField] private TechTab tab = TechTab.Locomotives;
        [Tooltip("Order of the tab buttons (lowest first).")]
        [SerializeField] private int tabOrder;
        [SerializeField] private List<TechLane> lanes = new List<TechLane>();
        [SerializeField] private List<TechTierRow> tiers = new List<TechTierRow>();
        [SerializeField] private List<TechEra> eras = new List<TechEra>();
        [SerializeField] private List<TechSlot> slots = new List<TechSlot>();

        // Phase 5 format (one tree per set, flat stat nodes). Read only by the migration in the example generator.
        [FormerlySerializedAs("set"), SerializeField, HideInInspector] private TrainSetDef legacySet;
        [FormerlySerializedAs("nodes"), SerializeField, HideInInspector] private List<TechNode> legacyNodes = new List<TechNode>();

        public TechTab Tab => tab;
        public int TabOrder => tabOrder;
        public IReadOnlyList<TechLane> Lanes => lanes;
        public IReadOnlyList<TechTierRow> Tiers => tiers;
        public IReadOnlyList<TechEra> Eras => eras;
        public IReadOnlyList<TechSlot> Slots => slots;
        public TrainSetDef LegacySet => legacySet;
        public IReadOnlyList<TechNode> LegacyNodes => legacyNodes;
        public bool IsLegacyFormat => (slots == null || slots.Count == 0) && legacyNodes != null && legacyNodes.Count > 0;

        /// <summary>Editor/test helper.</summary>
        public void SetContent(TechTab treeTab, List<TechLane> treeLanes, List<TechTierRow> treeTiers,
            List<TechEra> treeEras, List<TechSlot> treeSlots, int order = 0)
        {
            tab = treeTab;
            tabOrder = order;
            lanes = treeLanes ?? new List<TechLane>();
            tiers = treeTiers ?? new List<TechTierRow>();
            eras = treeEras ?? new List<TechEra>();
            slots = treeSlots ?? new List<TechSlot>();
        }

        // ---- Designer editing helpers (the Tech Tree Designer records Undo before calling these).

        public void AddSlot(TechSlot slot)
        {
            if (slot == null) return;
            if (slots == null) slots = new List<TechSlot>();
            slots.Add(slot);
        }

        /// <summary>Removes a slot and every reference to it (prerequisites, any-of, obsoletes, era gates).</summary>
        public bool RemoveSlot(string slotId)
        {
            TechSlot s = FindSlot(slotId);
            if (s == null) return false;
            slots.Remove(s);
            foreach (TechSlot o in slots)
            {
                if (o == null) continue;
                o.prerequisites.RemoveAll(p => p == slotId);
                o.anyOfPrerequisites.RemoveAll(p => p == slotId);
                o.obsoletes.RemoveAll(p => p == slotId);
            }
            foreach (TechEra e in eras)
                if (e != null && e.gateSlotId == slotId) e.gateSlotId = "";
            return true;
        }

        public void AddLane(TechLane lane)
        {
            if (lane == null) return;
            if (lanes == null) lanes = new List<TechLane>();
            lanes.Add(lane);
        }

        public void AddTier(TechTierRow row)
        {
            if (row == null) return;
            if (tiers == null) tiers = new List<TechTierRow>();
            tiers.Add(row);
        }

        public void AddEra(TechEra era)
        {
            if (era == null) return;
            if (eras == null) eras = new List<TechEra>();
            eras.Add(era);
        }

        /// <summary>The lane covering a grid column, or null.</summary>
        public TechLane LaneAtColumn(int column)
        {
            if (lanes == null) return null;
            foreach (TechLane l in lanes)
                if (l != null && column >= l.column && column < l.column + Mathf.Max(1, l.width)) return l;
            return null;
        }

        /// <summary>The slot drawn in this cell (era gates excluded), or null.</summary>
        public TechSlot SlotAtCell(int tier, int column)
        {
            if (slots == null) return null;
            foreach (TechSlot s in slots)
                if (s != null && s.tier == tier && ColumnOf(s) == column && !IsEraGate(s.id)) return s;
            return null;
        }

        /// <summary>Slots that list this one as a prerequisite (solid or any-of).</summary>
        public List<TechSlot> ChildrenOf(string slotId)
        {
            List<TechSlot> list = new List<TechSlot>();
            if (slots == null || string.IsNullOrEmpty(slotId)) return list;
            foreach (TechSlot s in slots)
                if (s != null && (s.prerequisites.Contains(slotId) || s.anyOfPrerequisites.Contains(slotId))) list.Add(s);
            return list;
        }

        public void ClearLegacy()
        {
            legacySet = null;
            legacyNodes = new List<TechNode>();
        }

        public TechSlot FindSlot(string slotId)
        {
            if (string.IsNullOrEmpty(slotId) || slots == null) return null;
            foreach (TechSlot s in slots)
                if (s != null && s.id == slotId) return s;
            return null;
        }

        public TechSlot FindSlotForItem(GameDefinition item)
        {
            if (item == null || slots == null) return null;
            foreach (TechSlot s in slots)
                if (s != null && s.item == item) return s;
            return null;
        }

        public TechLane FindLane(string laneId)
        {
            if (lanes == null) return null;
            foreach (TechLane l in lanes)
                if (l != null && l.id == laneId) return l;
            return null;
        }

        /// <summary>Row index of a tier (rows are sorted by tier), or -1.</summary>
        public int RowOf(int tier)
        {
            List<int> sorted = SortedTiers();
            return sorted.IndexOf(tier);
        }

        public List<int> SortedTiers()
        {
            List<int> list = new List<int>();
            if (tiers != null)
                foreach (TechTierRow r in tiers)
                    if (r != null && !list.Contains(r.tier)) list.Add(r.tier);
            list.Sort();
            return list;
        }

        public TechTierRow FindTier(int tier)
        {
            if (tiers == null) return null;
            foreach (TechTierRow r in tiers)
                if (r != null && r.tier == tier) return r;
            return null;
        }

        /// <summary>Grid column of a slot (lane start + sub column).</summary>
        public int ColumnOf(TechSlot slot)
        {
            TechLane lane = slot != null ? FindLane(slot.laneId) : null;
            return lane != null ? lane.column + Mathf.Clamp(slot.subColumn, 0, Mathf.Max(0, lane.width - 1)) : 0;
        }

        public int ColumnCount
        {
            get
            {
                int n = 1;
                if (lanes != null)
                    foreach (TechLane l in lanes)
                        if (l != null) n = Mathf.Max(n, l.column + Mathf.Max(1, l.width));
                return n;
            }
        }

        /// <summary>The era a tier belongs to, or null.</summary>
        public TechEra EraOf(int tier)
        {
            if (eras == null) return null;
            foreach (TechEra e in eras)
                if (e != null && tier >= e.fromTier && tier <= e.toTier) return e;
            return null;
        }

        /// <summary>Problems a designer should fix. Cross-tree id clashes are checked by the DefinitionDatabase.</summary>
        public List<string> Validate()
        {
            List<string> errors = new List<string>();
            string me = $"Tech tree '{Id}'";
            if (IsLegacyFormat) errors.Add($"{me} is in the old Phase 5 format: run TrainIdle ▸ Tech Tree ▸ Create / Migrate Example Trees.");

            HashSet<string> laneIds = new HashSet<string>();
            foreach (TechLane l in lanes)
                if (l != null && !laneIds.Add(l.id)) errors.Add($"{me}: duplicate lane id '{l.id}'.");

            HashSet<string> ids = new HashSet<string>();
            HashSet<string> upgradeIds = new HashSet<string>();
            Dictionary<(int, int), string> cells = new Dictionary<(int, int), string>();
            Dictionary<GameDefinition, string> items = new Dictionary<GameDefinition, string>();

            foreach (TechSlot s in slots)
            {
                if (s == null) continue;
                if (string.IsNullOrEmpty(s.id)) { errors.Add($"{me}: a slot has no id."); continue; }
                if (!ids.Add(s.id)) errors.Add($"{me}: duplicate slot id '{s.id}'.");
                if (FindLane(s.laneId) == null) errors.Add($"Slot '{s.id}': unknown lane '{s.laneId}'.");
                if (RowOf(s.tier) < 0) errors.Add($"Slot '{s.id}': tier {s.tier} has no row.");

                // An era's gate milestone is drawn in the era header strip, not in a cell.
                if (!IsEraGate(s.id))
                {
                    (int, int) cell = (s.tier, ColumnOf(s));
                    if (cells.TryGetValue(cell, out string other)) errors.Add($"Slots '{other}' and '{s.id}' share the same cell.");
                    else cells[cell] = s.id;
                }

                if (s.kind == TechSlotKind.Model)
                {
                    if (s.item == null) errors.Add($"Slot '{s.id}' is a Model slot without a model.");
                    else
                    {
                        if (items.TryGetValue(s.item, out string dup)) errors.Add($"'{s.item.name}' is in two slots ('{dup}', '{s.id}').");
                        else items[s.item] = s.id;
                        if (tab == TechTab.Locomotives && !(s.item is LocomotiveDef))
                            errors.Add($"Slot '{s.id}': the Locomotives tab can only hold locomotives.");
                        if (tab == TechTab.Builds) errors.Add($"Slot '{s.id}': the Builds tab holds only build ranks.");
                        else if (tab != TechTab.Locomotives && !(s.item is WagonDef))
                            errors.Add($"Slot '{s.id}': wagon tabs can only hold wagons.");
                        if (s.item is WagonDef w && w.Category != WagonCategory.Special)
                        {
                            bool cargoTab = tab == TechTab.CargoWagons;
                            if ((w.Category == WagonCategory.Cargo) != cargoTab)
                                errors.Add($"Slot '{s.id}': {w.Category} wagon on the {tab} tab.");
                        }
                    }
                }

                foreach (TechUpgrade u in s.upgrades)
                {
                    if (u == null) continue;
                    if (string.IsNullOrEmpty(u.id)) errors.Add($"Slot '{s.id}': an upgrade has no id.");
                    else if (!upgradeIds.Add(u.id)) errors.Add($"{me}: duplicate upgrade id '{u.id}'.");
                    foreach (string p in u.prerequisites)
                        if (!string.IsNullOrEmpty(p) && !p.StartsWith(LinePrefix) && s.FindUpgrade(p) == null)
                            errors.Add($"Upgrade '{u.id}' needs unknown upgrade '{p}' (must be in the same slot).");
                }
            }

            bool loopReported = false;
            foreach (TechSlot s in slots)
            {
                if (s == null) continue;
                foreach (string p in s.prerequisites)
                    if (!string.IsNullOrEmpty(p) && FindSlot(p) == null) errors.Add($"Slot '{s.id}' needs unknown slot '{p}'.");
                foreach (string p in s.anyOfPrerequisites)
                    if (!string.IsNullOrEmpty(p) && FindSlot(p) == null) errors.Add($"Slot '{s.id}' (any-of) needs unknown slot '{p}'.");
                if (!loopReported && HasCycle(s.id, new HashSet<string>()))
                {
                    loopReported = true;
                    errors.Add($"Slot '{s.id}' is part of a prerequisite loop.");
                }
            }

            foreach (TechEra e in eras)
            {
                if (e == null) continue;
                // The gate may live on another tab (wagon eras gated by a Locomotives milestone); the
                // DefinitionDatabase checks that it exists somewhere.
                if (e.fromTier > e.toTier) errors.Add($"Era '{e.id}': fromTier is after toTier.");
            }
            return errors;
        }

        /// <summary>True if this slot opens an era on this tab (drawn in the era header).</summary>
        public bool IsEraGate(string slotId)
        {
            if (string.IsNullOrEmpty(slotId) || eras == null) return false;
            foreach (TechEra e in eras)
                if (e != null && e.gateSlotId == slotId) return true;
            return false;
        }

        private bool HasCycle(string slotId, HashSet<string> path)
        {
            if (!path.Add(slotId)) return true;
            TechSlot s = FindSlot(slotId);
            if (s != null)
            {
                foreach (string p in s.prerequisites)
                    if (FindSlot(p) != null && HasCycle(p, path)) return true;
                foreach (string p in s.anyOfPrerequisites)
                    if (FindSlot(p) != null && HasCycle(p, path)) return true;
            }
            path.Remove(slotId);
            return false;
        }
    }

    // ------------------------------------------------------------------ Phase 5 format (migration only)

    /// <summary>Phase 5 node branch (kept so old tree assets can be read and migrated).</summary>
    public enum TechBranch { Locomotive, Passenger, Cargo }

    /// <summary>Phase 5 flat tech node (kept so old tree assets can be read and migrated into slot upgrades).</summary>
    [Serializable]
    public class TechNode
    {
        public string id;
        public string displayName;
        [TextArea(1, 3)] public string description;
        public Sprite icon;
        public TechBranch branch;
        public Vector2Int gridPosition;
        public List<string> prerequisites = new List<string>();
        public string line;
        public int requiredWelfare;
        public int requiredLocomotiveLevel;
        public int maxRank = 1;
        public double moneyCost;
        public double moneyGrowth = 1.5d;
        public List<ResourceAmount> materials = new List<ResourceAmount>();
        public List<StatModifier> effects = new List<StatModifier>();
        public TrainSetDef unlocksSet;
        public bool unlocksAutoRepair;
    }
}
