using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>
    /// Tier price and research-time scaling (Data/EconomyScaling.asset). Edit the target multipliers per tier and run
    /// TrainIdle ▸ Balance ▸ Apply Tier Scaling: every locomotive / wagon (build + upgrade money and materials) and every
    /// research box / upgrade (money, materials, time) of that tier is rescaled from what was applied last time, so the
    /// assets always hold the final numbers the player sees, and applying twice changes nothing.
    /// Index = tier (0 = starter set … 4 = Electric).
    /// </summary>
    [CreateAssetMenu(menuName = "TrainIdle/Economy Scaling", fileName = "EconomyScaling")]
    public class EconomyScalingDef : ScriptableObject
    {
        [Tooltip("Money multiplier per tier (build, upgrade and research prices).")]
        public float[] money = { 1f, 1f, 1f, 1f, 1f };
        [Tooltip("Material multiplier per tier (build, upgrade and research materials).")]
        public float[] materials = { 1f, 1f, 1f, 1f, 1f };
        [Tooltip("Research time multiplier per tier (boxes and their upgrades).")]
        public float[] researchTime = { 1f, 1f, 1f, 1f, 1f };
        [Tooltip("Seats and cargo of the wagons per tier.")]
        public float[] capacity = { 1f, 1f, 1f, 1f, 1f };
        [Tooltip("Extra multiplier on the build price of wagons per tier (on top of Money).")]
        public float[] wagonBuild = { 1f, 1f, 1f, 1f, 1f };
        [Tooltip("Extra multiplier on the price of levels per tier, locomotives and wagons (on top of Money).")]
        public float[] levelPrice = { 1f, 1f, 1f, 1f, 1f };
        [Tooltip("Extra multiplier on the materials of levels per tier (on top of Materials).")]
        public float[] levelMaterials = { 1f, 1f, 1f, 1f, 1f };
        [Tooltip("Each level needs this many times the materials of the one before (all locomotives and wagons). 0 = leave the assets alone.")]
        public float materialGrowth;

        [Header("Applied (written by Apply Tier Scaling — don't edit)")]
        public float[] appliedMoney = { 1f, 1f, 1f, 1f, 1f };
        public float[] appliedMaterials = { 1f, 1f, 1f, 1f, 1f };
        public float[] appliedResearchTime = { 1f, 1f, 1f, 1f, 1f };
        public float[] appliedCapacity = { 1f, 1f, 1f, 1f, 1f };
        public float[] appliedWagonBuild = { 1f, 1f, 1f, 1f, 1f };
        public float[] appliedLevelPrice = { 1f, 1f, 1f, 1f, 1f };
        public float[] appliedLevelMaterials = { 1f, 1f, 1f, 1f, 1f };
        public float appliedMaterialGrowth;
        [Tooltip("One-time pacing migrations already applied (Manager XP table, welfare targets, contract sizes).")]
        public int pacingRevision;

        public static float At(float[] table, int tier)
        {
            if (table == null || table.Length == 0) return 1f;
            return Mathf.Max(0.0001f, table[Mathf.Clamp(tier, 0, table.Length - 1)]);
        }
    }
}
