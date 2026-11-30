using System;
using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>Raised after a tech node gains a rank.</summary>
    public readonly struct TechResearched
    {
        public readonly string NodeId;
        public readonly int Rank;
        public TechResearched(string nodeId, int rank) { NodeId = nodeId; Rank = rank; }
    }

    /// <summary>Raised when a capstone node unlocks a train set (its locomotive becomes craftable).</summary>
    public readonly struct TrainSetUnlocked
    {
        public readonly string SetId;
        public TrainSetUnlocked(string setId) { SetId = setId; }
    }

    /// <summary>
    /// Player progress through the per-tier tech trees (<see cref="TechTreeDef"/>): node ranks, exclusive
    /// line choices, capstone set unlocks and the stat effects the researched nodes give.
    /// Effects are scoped by branch: Locomotive nodes affect trains pulled by that set's locomotive,
    /// Passenger / Cargo nodes affect each wagon of that set and category (see <see cref="TrainStats"/>).
    /// </summary>
    public sealed class TechTreeManager : ISaveable
    {
        [Serializable]
        private class Snapshot
        {
            public List<string> nodeIds = new List<string>();
            public List<int> ranks = new List<int>();
        }

        private readonly DefinitionDatabase definitions;
        private readonly Wallet wallet;
        private readonly InventoryManager inventory;
        private readonly DevelopmentManager development;
        private FleetManager fleet;

        private readonly Dictionary<string, int> ranks = new Dictionary<string, int>();
        private readonly Dictionary<(TrainSetDef, TechBranch), List<StatModifier>> modifierCache =
            new Dictionary<(TrainSetDef, TechBranch), List<StatModifier>>();
        private static readonly List<StatModifier> Empty = new List<StatModifier>();

        public TechTreeManager(DefinitionDatabase definitions, Wallet wallet, InventoryManager inventory,
            DevelopmentManager development)
        {
            this.definitions = definitions;
            this.wallet = wallet;
            this.inventory = inventory;
            this.development = development;
        }

        public string SaveKey => "techTree";

        /// <summary>Lets nodes check locomotive levels and unlock Auto-Repair.</summary>
        public void SetFleet(FleetManager fleetManager) => fleet = fleetManager;

        public IEnumerable<TechTreeDef> Trees =>
            definitions != null ? definitions.All<TechTreeDef>() : Array.Empty<TechTreeDef>();

        public TechTreeDef GetTree(TrainSetDef set)
        {
            if (set == null) return null;
            foreach (TechTreeDef t in Trees)
                if (t != null && t.Set == set) return t;
            return null;
        }

        public bool TryFindNode(string nodeId, out TechTreeDef tree, out TechNode node)
        {
            foreach (TechTreeDef t in Trees)
            {
                TechNode n = t?.Find(nodeId);
                if (n == null) continue;
                tree = t;
                node = n;
                return true;
            }
            tree = null;
            node = null;
            return false;
        }

        public int GetRank(string nodeId) => nodeId != null && ranks.TryGetValue(nodeId, out int r) ? r : 0;
        public int GetRank(TechNode node) => node != null ? GetRank(node.id) : 0;

        /// <summary>The node already chosen in an exclusive line, or null.</summary>
        public TechNode GetLineChoice(TechTreeDef tree, string line)
        {
            if (tree == null || string.IsNullOrEmpty(line)) return null;
            foreach (TechNode n in tree.Nodes)
                if (n != null && n.line == line && GetRank(n) > 0) return n;
            return null;
        }

        // ---- Sets ----

        /// <summary>A set is open if it starts unlocked or a researched capstone unlocks it.</summary>
        public bool IsSetUnlocked(TrainSetDef set)
        {
            if (set == null || set.UnlockedAtStart) return true;
            foreach (TechTreeDef t in Trees)
            {
                if (t == null) continue;
                foreach (TechNode n in t.Nodes)
                    if (n != null && n.unlocksSet == set && GetRank(n) > 0) return true;
            }
            return false;
        }

        /// <summary>The capstone node that unlocks <paramref name="set"/>, for "how do I get this" hints.</summary>
        public TechNode FindUnlockingNode(TrainSetDef set, out TechTreeDef tree)
        {
            foreach (TechTreeDef t in Trees)
            {
                if (t == null) continue;
                foreach (TechNode n in t.Nodes)
                    if (n != null && n.unlocksSet == set) { tree = t; return n; }
            }
            tree = null;
            return null;
        }

        // ---- Research ----

        /// <summary>Why the node can't be researched right now (ignoring cost), or null.</summary>
        public string GetLockReason(TechTreeDef tree, TechNode node)
        {
            if (tree == null || node == null) return "Unknown node.";
            int rank = GetRank(node);
            if (rank >= Math.Max(1, node.maxRank)) return "Maxed.";
            if (!IsSetUnlocked(tree.Set)) return $"{SetName(tree.Set)} is locked.";

            if (node.prerequisites != null)
                foreach (string p in node.prerequisites)
                {
                    if (string.IsNullOrEmpty(p)) continue;
                    if (p.StartsWith(TechTreeDef.LinePrefix))
                    {
                        string lineName = p.Substring(TechTreeDef.LinePrefix.Length);
                        if (GetLineChoice(tree, lineName) == null) return $"Pick a {lineName} node first.";
                        continue;
                    }
                    if (GetRank(p) > 0) continue;
                    TechNode pre = tree.Find(p);
                    if (pre == null) TryFindNode(p, out _, out pre);
                    return $"Needs {(pre != null ? pre.displayName : p)}.";
                }

            if (!string.IsNullOrEmpty(node.line))
            {
                TechNode chosen = GetLineChoice(tree, node.line);
                if (chosen != null && chosen != node) return $"Line chosen: {chosen.displayName}.";
            }

            if (node.requiredWelfare > 0 && GetHighestWelfare() < node.requiredWelfare)
                return $"Needs Welfare {node.requiredWelfare}.";

            if (node.requiredLocomotiveLevel > 0 && GetBestLocomotiveLevel(tree.Set) < node.requiredLocomotiveLevel)
                return $"Needs a {SetName(tree.Set)} locomotive at Lv.{node.requiredLocomotiveLevel}.";

            return null;
        }

        public BigNumber GetMoneyCost(TechNode node) =>
            node != null ? new BigNumber(node.MoneyCostAtRank(GetRank(node))) : BigNumber.Zero;

        public bool CanAfford(TechNode node, out string missing)
        {
            missing = null;
            if (node == null) return false;
            BigNumber cost = GetMoneyCost(node);
            if (wallet != null && !wallet.CanAfford(cost)) { missing = $"Need ${cost}."; return false; }
            if (inventory != null && !inventory.CanAffordMaterials(node.materials, out missing)) return false;
            return true;
        }

        public bool CanResearch(TechTreeDef tree, TechNode node, out string reason)
        {
            reason = GetLockReason(tree, node);
            if (reason != null) return false;
            return CanAfford(node, out reason);
        }

        public bool TryResearch(string nodeId, out string message)
        {
            if (!TryFindNode(nodeId, out TechTreeDef tree, out TechNode node))
            {
                message = "Unknown tech node.";
                return false;
            }
            if (!CanResearch(tree, node, out message)) return false;

            BigNumber cost = GetMoneyCost(node);
            wallet?.TrySpend(cost);
            inventory?.TrySpendMaterials(node.materials, out _);

            int rank = GetRank(node) + 1;
            ranks[node.id] = rank;
            modifierCache.Clear();

            message = node.maxRank > 1 ? $"{node.displayName} rank {rank}/{node.maxRank} researched!" : $"{node.displayName} researched!";
            if (node.unlocksSet != null && rank == 1)
            {
                message = $"{node.displayName} researched — {SetName(node.unlocksSet)} unlocked! Craft its locomotive in the Shop.";
                EventBus.Publish(new TrainSetUnlocked(node.unlocksSet.Id));
            }
            if (node.unlocksAutoRepair) fleet?.UnlockAutoRepair();

            EventBus.Publish(new TechResearched(node.id, rank));
            EventBus.Publish(new FleetChanged(0)); // stats changed
            return true;
        }

        // ---- Effects ----

        /// <summary>Researched effects of one set and branch, already scaled by rank.</summary>
        public IReadOnlyList<StatModifier> GetModifiers(TrainSetDef set, TechBranch branch)
        {
            if (set == null) return Empty;
            if (modifierCache.TryGetValue((set, branch), out List<StatModifier> cached)) return cached;

            List<StatModifier> list = new List<StatModifier>();
            TechTreeDef tree = GetTree(set);
            if (tree != null)
            {
                foreach (TechNode n in tree.Nodes)
                {
                    if (n == null || n.branch != branch || n.effects == null) continue;
                    int rank = GetRank(n);
                    if (rank <= 0) continue;
                    foreach (StatModifier m in n.effects)
                    {
                        StatModifier scaled = m;
                        scaled.value = m.op == ModifierOp.Add ? m.value * rank : Mathf.Pow(m.value, rank);
                        list.Add(scaled);
                    }
                }
            }
            modifierCache[(set, branch)] = list;
            return list;
        }

        /// <summary>Plain-language summary of a node's effects, e.g. "+10% Speed, +2 Cargo Slots".</summary>
        public static string DescribeEffects(TechNode node)
        {
            if (node == null) return "";
            List<string> parts = new List<string>();
            if (node.effects != null)
                foreach (StatModifier m in node.effects)
                {
                    string stat = StatLabel(m.stat);
                    parts.Add(m.op == ModifierOp.Multiply
                        ? $"{(m.value >= 1f ? "+" : "")}{(m.value - 1f) * 100f:0.#}% {stat}"
                        : $"{(m.value >= 0f ? "+" : "")}{m.value:0.##} {stat}");
                }
            if (node.unlocksSet != null) parts.Add($"unlocks {SetName(node.unlocksSet)}");
            if (node.unlocksAutoRepair) parts.Add("unlocks Auto-Repair");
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
                case StatType.WelfareRate: return "Welfare Gain";
                case StatType.StopPenalty: return "Stop Penalty";
                case StatType.PassengerSlots: return "Passenger Slots";
                case StatType.CargoSlots: return "Cargo Slots";
                case StatType.WagonSlots: return "Wagon Slots";
                case StatType.ConditionFloor: return "Condition Floor";
                case StatType.PlayerXp: return "XP";
                default: return stat.ToString();
            }
        }

        // ---- Helpers ----

        private int GetHighestWelfare()
        {
            if (development == null || definitions == null) return 0;
            int best = 0;
            foreach (RegionDef r in definitions.All<RegionDef>())
                best = Math.Max(best, development.GetRegionWelfareLevel(r));
            return best;
        }

        private int GetBestLocomotiveLevel(TrainSetDef set)
        {
            if (fleet == null) return 0;
            int best = 0;
            foreach (TrainState t in fleet.Trains)
            {
                LocomotiveDef loco = fleet.GetLocomotive(t);
                if (loco != null && loco.Set == set) best = Math.Max(best, t.locomotiveLevel);
            }
            return best;
        }

        private static string SetName(TrainSetDef set) => set != null ? set.DisplayName : "This set";

        // ---- Persistence ----

        public string Capture()
        {
            Snapshot snap = new Snapshot();
            foreach (KeyValuePair<string, int> kv in ranks)
            {
                snap.nodeIds.Add(kv.Key);
                snap.ranks.Add(kv.Value);
            }
            return JsonUtility.ToJson(snap);
        }

        public void Restore(string json)
        {
            ranks.Clear();
            modifierCache.Clear();
            Snapshot snap = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Snapshot>(json);
            if (snap?.nodeIds != null)
                for (int i = 0; i < snap.nodeIds.Count && i < snap.ranks.Count; i++)
                    if (!string.IsNullOrEmpty(snap.nodeIds[i]) && snap.ranks[i] > 0)
                        ranks[snap.nodeIds[i]] = snap.ranks[i];

            // Re-apply one-off unlocks from researched nodes.
            foreach (TechTreeDef t in Trees)
                if (t != null)
                    foreach (TechNode n in t.Nodes)
                        if (n != null && n.unlocksAutoRepair && GetRank(n) > 0 && fleet != null && !fleet.AutoRepairUnlocked)
                            fleet.UnlockAutoRepair();
        }
    }
}
