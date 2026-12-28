using System;
using System.Collections.Generic;
using TrainIdle.Core;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>One row of the Manager (Conductor) level table. Rewards are granted when the level is reached.</summary>
    [Serializable]
    public class ManagerLevel
    {
        [Tooltip("Total XP needed to reach this level (Level 1 = 0).")]
        [Min(0)] public long totalXp;
        [Tooltip("Rank name shown in Profile / Fleet (e.g. \"Dispatcher\"). Empty keeps the previous title.")]
        public string title;

        [Header("Rewards")]
        [Tooltip("Extra train lines from this level (added on top of Base Train Lines).")]
        [Min(0)] public int trainLines;
        [Tooltip("Extra research slots (parallel research) from this level.")]
        [Min(0)] public int researchSlots;
        [Tooltip("Faster research from this level (0.1 = +10%, stacks additively).")]
        [Min(0f)] public float researchSpeedBonus;
        [Tooltip("Unlocks Station Auto-Repair for every train.")]
        public bool unlocksAutoRepair;
        [Tooltip("One-off money bonus when the level is reached.")]
        [Min(0)] public double moneyReward;
        [Tooltip("Optional line shown with the rewards (\"New contracts in Ironvale\", …).")]
        public string note;
    }

    /// <summary>
    /// The Manager (Conductor) progression: where XP comes from and what each level unlocks.
    /// One asset (Data/ManagerLevels.asset), referenced by GameBalance ▸ Manager Levels.
    /// Train lines come from here once it is assigned (GameBalance.maxTrains is only the fallback).
    /// </summary>
    [CreateAssetMenu(menuName = "TrainIdle/Manager Levels", fileName = "ManagerLevels")]
    public class ManagerLevelsDef : ScriptableObject
    {
        [Header("XP sources")]
        [Tooltip("XP per arrival that earned money (every train, live and offline).")]
        [Min(0)] public int xpPerTrip = 3;
        [Tooltip("XP per delivery stack unloaded at a station.")]
        [Min(0)] public int xpPerDelivery = 1;
        [Tooltip("Multiplier on the XP written on each contract (QuestDef ▸ Reward Xp).")]
        [Min(0f)] public float contractXpMultiplier = 1f;
        [Tooltip("XP per model (locomotive / wagon / milestone) researched, multiplied by (tier + 1).")]
        [Min(0)] public int xpPerResearchedModel = 10;
        [Tooltip("XP per upgrade rank researched inside a model.")]
        [Min(0)] public int xpPerResearchedUpgrade = 3;
        [Tooltip("XP for crafting a locomotive (= starting a new train line).")]
        [Min(0)] public int xpPerNewLine = 25;
        [Tooltip("XP when a town gains a level, multiplied by the new level.")]
        [Min(0)] public int xpPerTownLevel = 5;
        [Tooltip("XP when a region's Welfare Level rises, multiplied by the new level.")]
        [Min(0)] public int xpPerRegionWelfareLevel = 40;

        [Header("Levels")]
        [Tooltip("Train lines at Level 1 (before any level rewards).")]
        [Min(1)] public int baseTrainLines = 1;
        [Tooltip("Level 1 is the first row (Total Xp 0). Rows must have rising Total Xp.")]
        public List<ManagerLevel> levels = new List<ManagerLevel>();

        public int MaxLevel => Mathf.Max(1, levels != null ? levels.Count : 1);

        /// <summary>Level (1-based) for a total XP.</summary>
        public int LevelForXp(double xp)
        {
            int level = 1;
            if (levels == null) return level;
            for (int i = 0; i < levels.Count; i++)
                if (levels[i] != null && xp >= levels[i].totalXp) level = i + 1;
            return level;
        }

        public ManagerLevel Get(int level) =>
            levels != null && level >= 1 && level <= levels.Count ? levels[level - 1] : null;

        /// <summary>Total XP needed for a level (Level 1 = 0; past the last level = -1).</summary>
        public long XpForLevel(int level)
        {
            ManagerLevel l = Get(level);
            return l != null ? l.totalXp : -1;
        }

        public string TitleAt(int level)
        {
            string title = "Conductor";
            for (int i = 1; i <= level; i++)
            {
                ManagerLevel l = Get(i);
                if (l != null && !string.IsNullOrEmpty(l.title)) title = l.title;
            }
            return title;
        }

        public int TrainLinesAt(int level)
        {
            int n = baseTrainLines;
            for (int i = 1; i <= level; i++) n += Get(i)?.trainLines ?? 0;
            return n;
        }

        public int ResearchSlotsAt(int level)
        {
            int n = 0;
            for (int i = 1; i <= level; i++) n += Get(i)?.researchSlots ?? 0;
            return n;
        }

        public float ResearchSpeedBonusAt(int level)
        {
            float b = 0f;
            for (int i = 1; i <= level; i++) b += Get(i)?.researchSpeedBonus ?? 0f;
            return b;
        }

        /// <summary>The level that brings Auto-Repair, 0 = none does.</summary>
        public int FirstLevelWithAutoRepair()
        {
            for (int i = 1; i <= MaxLevel; i++)
                if (AutoRepairAt(i)) return i;
            return 0;
        }

        public bool AutoRepairAt(int level)
        {
            for (int i = 1; i <= level; i++)
                if (Get(i)?.unlocksAutoRepair == true) return true;
            return false;
        }

        /// <summary>"+1 train line, +1 research slot, Auto-Repair" for a level's rewards.</summary>
        public string DescribeRewards(int level)
        {
            ManagerLevel l = Get(level);
            if (l == null) return "";
            List<string> parts = new List<string>();
            if (l.trainLines > 0) parts.Add($"+{l.trainLines} train line{(l.trainLines > 1 ? "s" : "")}");
            if (l.researchSlots > 0) parts.Add($"+{l.researchSlots} research slot{(l.researchSlots > 1 ? "s" : "")}");
            if (l.researchSpeedBonus > 0f) parts.Add($"+{l.researchSpeedBonus * 100f:0}% research speed");
            if (l.unlocksAutoRepair) parts.Add("Auto-Repair");
            if (l.moneyReward > 0d) parts.Add($"${new BigNumber(l.moneyReward)}");
            if (!string.IsNullOrEmpty(l.note)) parts.Add(l.note);
            return string.Join(", ", parts);
        }

        /// <summary>Problems a designer should fix (empty = fine).</summary>
        public List<string> Validate()
        {
            List<string> errors = new List<string>();
            if (levels == null || levels.Count == 0) { errors.Add("Manager Levels: no levels."); return errors; }
            if (levels[0] != null && levels[0].totalXp != 0) errors.Add("Manager Levels: Level 1 must need 0 XP.");
            for (int i = 1; i < levels.Count; i++)
                if (levels[i] != null && levels[i - 1] != null && levels[i].totalXp <= levels[i - 1].totalXp)
                    errors.Add($"Manager Levels: Level {i + 1} needs more XP than Level {i}.");
            return errors;
        }
    }
}
