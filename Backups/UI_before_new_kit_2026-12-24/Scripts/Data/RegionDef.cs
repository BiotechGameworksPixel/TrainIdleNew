using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    [Serializable]
    public struct WelfareLevel
    {
        [Tooltip("Total cargo capacity delivered needed to reach this level.")]
        public double cargoRequired;

        [Tooltip("Railroad level this welfare level unlocks (limits which trains may run).")]
        public int railLevel;
    }

    [CreateAssetMenu(menuName = "TrainIdle/Region", fileName = "Region_")]
    public class RegionDef : GameDefinition
    {
        [Header("Biome & Progression")]
        [Tooltip("Environmental biome of this region (locomotives must support this biome to operate here).")]
        [SerializeField] private Biome biome = Biome.Temperate;
        [Tooltip("Display/unlock order on the global map (0 = starter region).")]
        [SerializeField] private int mapOrder;
        [Tooltip("Cumulative cargo milestones that raise Welfare Level and Railroad Level.")]
        [SerializeField] private List<WelfareLevel> welfareLevels = new List<WelfareLevel>();
        [Tooltip("Requirements to unlock travel into this region.")]
        [SerializeField] private UnlockRequirements unlock = new UnlockRequirements();

        [Header("Pixel Art Parallax & Mini-Map Visuals")]
        [Tooltip("Pixel-art regional map background displayed inside the bottom-right mini-map screen.")]
        [SerializeField] private Sprite miniMapBackgroundSprite;
        [Tooltip("Tint applied to the regional mini-map background.")]
        [SerializeField] private Color miniMapTint = Color.white;
        [Tooltip("Far parallax mountain sprite for this region's bottom strip.")]
        [SerializeField] private Sprite mountainSprite;
        [Tooltip("Drifting cloud sprite for this region's bottom strip.")]
        [SerializeField] private Sprite cloudSprite;
        [Tooltip("Midground tree/foliage parallax sprite for this region's bottom strip.")]
        [SerializeField] private Sprite treeSprite;
        [Tooltip("Foreground ground/grass strip sprite for this region's bottom strip.")]
        [SerializeField] private Sprite groundSprite;
        [Tooltip("Layered parallax background for this region's strip (overrides the default). Edit it in TrainIdle ▸ Art ▸ Parallax Simulator.")]
        [SerializeField] private ParallaxBackgroundDef parallaxBackground;

        [Header("Passenger Suitability")]
        [Tooltip("Multiplier on seat volume (higher favors high-capacity Coach wagons).")]
        [SerializeField, Min(0.1f)] private float passengerVolumeWeight = 1f;
        [Tooltip("Multiplier on comfort above 1.0 (higher favors Luxury / Parlor wagons).")]
        [SerializeField, Min(0.1f)] private float passengerLuxuryWeight = 1f;

        public Biome Biome => biome;
        public int MapOrder => mapOrder;
        public IReadOnlyList<WelfareLevel> WelfareLevels => welfareLevels;
        public UnlockRequirements Unlock => unlock;
        public Sprite MiniMapBackgroundSprite => miniMapBackgroundSprite;
        public Color MiniMapTint => miniMapTint;
        public Sprite MountainSprite => mountainSprite;
        public Sprite CloudSprite => cloudSprite;
        public Sprite TreeSprite => treeSprite;
        public Sprite GroundSprite => groundSprite;
        public ParallaxBackgroundDef ParallaxBackground => parallaxBackground;
        public float PassengerVolumeWeight => passengerVolumeWeight;
        public float PassengerLuxuryWeight => passengerLuxuryWeight;

        /// <summary>Welfare level (0..WelfareLevels.Count) earned for a cumulative amount of delivered cargo.</summary>
        public int EvaluateWelfareLevel(double totalCargoDelivered)
        {
            int level = 0;
            for (int i = 0; i < welfareLevels.Count; i++)
            {
                if (totalCargoDelivered >= welfareLevels[i].cargoRequired) level = i + 1;
                else break;
            }
            return level;
        }

        /// <summary>Railroad level granted at a welfare level (0 = starter tracks only). Welfare is 1-based.</summary>
        public int RailLevelAt(int welfare)
        {
            if (welfare <= 0 || welfareLevels.Count == 0) return 0;
            int index = Mathf.Min(welfare, welfareLevels.Count) - 1;
            return welfareLevels[index].railLevel;
        }

        /// <summary>Normalized progress [0..1] towards the next welfare level (1 if maxed).</summary>
        public float EvaluateWelfareProgress01(double totalCargoDelivered)
        {
            if (welfareLevels.Count == 0) return 1f;
            int level = EvaluateWelfareLevel(totalCargoDelivered);
            if (level >= welfareLevels.Count) return 1f;

            double prev = level > 0 ? welfareLevels[level - 1].cargoRequired : 0d;
            double next = welfareLevels[level].cargoRequired;
            double span = Math.Max(1e-6, next - prev);
            return Mathf.Clamp01((float)((totalCargoDelivered - prev) / span));
        }

        /// <summary>
        /// Suitability multiplier applied to passenger fares in this region: the "volume" part (comfort up to 1.0)
        /// scales with the volume weights, the "luxury" part (comfort above 1.0) with the luxury weights.
        /// Optional station multipliers let each stop favour Coaches or Parlors.
        /// </summary>
        public double EvaluateComfortSuitability(float comfort, float stationVolumeMultiplier = 1f, float stationLuxuryMultiplier = 1f)
        {
            double clamped = Math.Max(0.25d, comfort);
            double basePart = Math.Min(1d, clamped) * passengerVolumeWeight * Math.Max(0.1f, stationVolumeMultiplier);
            double luxuryExtra = Math.Max(0d, clamped - 1d) * passengerLuxuryWeight * Math.Max(0.1f, stationLuxuryMultiplier);
            return basePart + luxuryExtra;
        }
    }
}
