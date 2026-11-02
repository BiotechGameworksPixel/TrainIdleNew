using System;
using System.Collections.Generic;
using TrainIdle.Core;
using UnityEngine;

namespace TrainIdle.Data
{
    [Serializable]
    public struct ResourceAmount
    {
        public ResourceDef resource;
        public long amount;
    }

    /// <summary>
    /// Data-driven stat change. Wagons, locomotives, special wagons and upgrades are all just lists of
    /// these, so new content is data and not code.
    /// </summary>
    [Serializable]
    public struct StatModifier
    {
        public StatType stat;
        public ModifierOp op;
        public float value;

        [Tooltip("Optional: only applies to this resource (e.g. a multiplier on one cargo type).")]
        public ResourceDef appliesToResource;
    }

    /// <summary>Money (and optional material) cost per upgrade level: cost(level) = base * growth^level.</summary>
    [Serializable]
    public class UpgradeCostCurve
    {
        public double baseMoney = 100d;
        public double growth = 1.15d;

        [Tooltip("Material cost at level 0.")]
        public List<ResourceAmount> materials = new List<ResourceAmount>();
        public double materialGrowth = 1.2d;

        public BigNumber MoneyCostAt(int level)
        {
            if (level < 0) level = 0;
            return new BigNumber(baseMoney) * BigNumber.Pow(new BigNumber(growth > 0d ? growth : 1d), level);
        }

        public long MaterialCostAt(ResourceAmount baseAmount, int level)
        {
            if (level < 0) level = 0;
            double g = materialGrowth > 0d ? materialGrowth : 1d;
            return (long)Math.Ceiling(baseAmount.amount * Math.Pow(g, level));
        }
    }

    [Serializable]
    public class UnlockRequirements
    {
        public int managerLevel;
        public List<QuestDef> completedQuests = new List<QuestDef>();
        public List<ResourceAmount> deliveredResources = new List<ResourceAmount>();
    }
}
