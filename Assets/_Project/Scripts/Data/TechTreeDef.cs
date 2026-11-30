using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>Which part of the train a tech node improves.</summary>
    public enum TechBranch
    {
        /// <summary>Applies to trains whose locomotive belongs to the tree's set.</summary>
        Locomotive,
        /// <summary>Applies to each passenger wagon of the tree's set.</summary>
        Passenger,
        /// <summary>Applies to each cargo wagon of the tree's set.</summary>
        Cargo
    }

    /// <summary>
    /// One node of a tier's tech tree. Edit everything in the Inspector:
    /// - <see cref="prerequisites"/>: node ids that must be researched first (any rank), or "line:Name" for any node of a line.
    /// - <see cref="line"/>: nodes sharing a line name are mutually exclusive — the player picks one
    ///   (e.g. "Loco Specialisation": Express vs Heavy Hauler). Leave empty for normal nodes.
    /// - <see cref="maxRank"/>: how many times it can be researched; effects stack per rank.
    /// - <see cref="unlocksSet"/>: a capstone node that unlocks the next tier's set (its locomotive first).
    /// </summary>
    [Serializable]
    public class TechNode
    {
        [Tooltip("Unique id inside the whole game (used by saves and prerequisites). Never rename after release.")]
        public string id = "node_id";
        public string displayName = "New Node";
        [TextArea(1, 3)] public string description;
        public Sprite icon;

        [Header("Placement")]
        public TechBranch branch = TechBranch.Locomotive;
        [Tooltip("Column / row in the tree view (row 0 = top). Used for ordering and a future graph view.")]
        public Vector2Int gridPosition;

        [Header("Requirements")]
        [Tooltip("Ids of nodes that must be researched first. \"line:<Line Name>\" = any node of that line.")]
        public List<string> prerequisites = new List<string>();
        [Tooltip("Mutually exclusive line: researching one node of a line locks the other nodes of the same line.")]
        public string line;
        [Tooltip("Minimum region welfare level needed to research this node (0 = none).")]
        [Min(0)] public int requiredWelfare;
        [Tooltip("Locomotive level (of a train with this set's locomotive) needed first. 0 = none. Use the set cap for 'at the wall' nodes.")]
        [Min(0)] public int requiredLocomotiveLevel;

        [Header("Cost (per rank)")]
        [Min(1)] public int maxRank = 1;
        [Min(0)] public double moneyCost = 100d;
        [Tooltip("Money cost multiplier for each further rank (cost = moneyCost * growth^rank).")]
        [Min(1f)] public double moneyGrowth = 1.5d;
        public List<ResourceAmount> materials = new List<ResourceAmount>();

        [Header("Effects (applied once per rank)")]
        [Tooltip("Add values stack per rank; Multiply values compound per rank (1.1 at rank 2 = x1.21).")]
        public List<StatModifier> effects = new List<StatModifier>();
        [Tooltip("Capstone: researching this unlocks this set (its locomotive can be crafted, then its wagons).")]
        public TrainSetDef unlocksSet;
        [Tooltip("Researching this unlocks station Auto-Repair for every train.")]
        public bool unlocksAutoRepair;

        public double MoneyCostAtRank(int currentRank) => Math.Max(0d, moneyCost * Math.Pow(Math.Max(1d, moneyGrowth), Math.Max(0, currentRank)));
    }

    /// <summary>
    /// The tech tree of one train set (tier). Three branches — Locomotive, Passenger and Cargo — sit on top of
    /// the level upgrades. Assets live in Assets/_Project/Data/TechTrees/.
    /// </summary>
    [CreateAssetMenu(menuName = "TrainIdle/Tech Tree", fileName = "Tech_")]
    public class TechTreeDef : GameDefinition
    {
        /// <summary>Prerequisite prefix meaning "any researched node of this line".</summary>
        public const string LinePrefix = "line:";

        [SerializeField] private TrainSetDef set;
        [SerializeField] private List<TechNode> nodes = new List<TechNode>();

        public TrainSetDef Set => set;
        public IReadOnlyList<TechNode> Nodes => nodes;

        public TechNode Find(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId)) return null;
            for (int i = 0; i < nodes.Count; i++)
                if (nodes[i] != null && nodes[i].id == nodeId) return nodes[i];
            return null;
        }

        /// <summary>Editor/test helper.</summary>
        public void SetContent(TrainSetDef treeSet, List<TechNode> treeNodes)
        {
            set = treeSet;
            nodes = treeNodes ?? new List<TechNode>();
        }

        /// <summary>Problems a designer should fix: duplicate ids, unknown prerequisites, cycles.</summary>
        public List<string> Validate()
        {
            List<string> errors = new List<string>();
            if (set == null) errors.Add($"Tech tree '{Id}' has no set.");
            HashSet<string> ids = new HashSet<string>();
            foreach (TechNode n in nodes)
            {
                if (n == null) continue;
                if (string.IsNullOrEmpty(n.id)) errors.Add($"Tech tree '{Id}' has a node without an id.");
                else if (!ids.Add(n.id)) errors.Add($"Tech tree '{Id}' has duplicate node id '{n.id}'.");
            }
            foreach (TechNode n in nodes)
            {
                if (n?.prerequisites == null) continue;
                foreach (string p in n.prerequisites)
                    if (!string.IsNullOrEmpty(p) && !p.StartsWith(LinePrefix) && !ids.Contains(p))
                        errors.Add($"Tech node '{n.id}' needs unknown node '{p}'.");
            }
            foreach (TechNode n in nodes)
                if (n != null && HasCycle(n.id, new HashSet<string>()))
                {
                    errors.Add($"Tech node '{n.id}' is part of a prerequisite loop.");
                    break;
                }
            return errors;
        }

        private bool HasCycle(string nodeId, HashSet<string> path)
        {
            if (!path.Add(nodeId)) return true;
            TechNode n = Find(nodeId);
            if (n?.prerequisites != null)
                foreach (string p in n.prerequisites)
                    if (Find(p) != null && HasCycle(p, path)) return true;
            path.Remove(nodeId);
            return false;
        }
    }
}
