using System;
using TrainIdle.Data;

namespace TrainIdle.Game
{
    /// <summary>
    /// Know-how: the next tier takes much longer to research until the player has researched enough models and upgrades of
    /// the tier they are in. So upgrades are the way forward while the next tier is still out of reach.
    /// The time is fixed when a project starts.
    /// </summary>
    public sealed partial class TechTreeManager
    {
        /// <summary>Researched models and milestones of this tier, plus every upgrade rank inside them.</summary>
        public int KnowHow(int tier)
        {
            int n = 0;
            foreach (TechTreeDef t in Trees)
                foreach (TechSlot s in t.Slots)
                {
                    if (s == null || s.tier != tier || s.kind == TechSlotKind.BuildRank || !IsSlotResearched(s.id)) continue;
                    n++;
                    foreach (TechUpgrade u in s.upgrades)
                        if (u != null) n += GetUpgradeRank(u.id);
                }
            return n;
        }

        /// <summary>Know-how of this tier that brings the next one down to its normal time (0 = no wait).</summary>
        public int KnowHowNeeded(int tier) =>
            balance != null && balance.knowHowNeeded != null && tier >= 0 && tier < balance.knowHowNeeded.Count ? Math.Max(0, balance.knowHowNeeded[tier]) : 0;

        /// <summary>1 = normal time. Less for models of older tiers. More for models above the best locomotive researched so far, less with every bit of know-how.</summary>
        public float NextTierFactor(TechSlot slot)
        {
            if (slot == null || balance == null || slot.kind == TechSlotKind.BuildRank) return 1f;
            if (slot.tier <= HighestLocomotiveTier) return slot.tier > 0 && slot.tier < HighestLocomotiveTier ? Math.Max(0.05f, Math.Min(1f, balance.olderTierResearchFactor)) : 1f;
            int needed = KnowHowNeeded(slot.tier - 1);
            if (needed <= 0) return 1f;
            float missing = 1f - Math.Min(1f, KnowHow(slot.tier - 1) / (float)needed);
            return 1f + Math.Max(0f, balance.nextTierResearchFactor - 1f) * missing;
        }

        public int BestLocomotiveTier => HighestLocomotiveTier;

        /// <summary>The Builds page opens with the first build point (or with ranks from an older save).</summary>
        public bool BuildsOpen => BuildPoints > 0 || SpentBuildPoints > 0;
    }
}
