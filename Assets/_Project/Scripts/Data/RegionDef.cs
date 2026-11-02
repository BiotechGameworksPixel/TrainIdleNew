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
        [SerializeField] private Biome biome = Biome.Temperate;
        [SerializeField] private int mapOrder;
        [SerializeField] private List<WelfareLevel> welfareLevels = new List<WelfareLevel>();
        [SerializeField] private UnlockRequirements unlock = new UnlockRequirements();

        [Header("Passenger Suitability")]
        [Tooltip("Multiplier on seat volume (higher favors high-capacity Coach wagons).")]
        [SerializeField, Min(0.1f)] private float passengerVolumeWeight = 1f;
        [Tooltip("Multiplier on comfort above 1.0 (higher favors Luxury / Parlor wagons).")]
        [SerializeField, Min(0.1f)] private float passengerLuxuryWeight = 1f;

        public Biome Biome => biome;
        public int MapOrder => mapOrder;
        public IReadOnlyList<WelfareLevel> WelfareLevels => welfareLevels;
        public UnlockRequirements Unlock => unlock;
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

        /// <summary>Suitability multiplier applied to passenger comfort in this region.</summary>
        public double EvaluateComfortSuitability(float comfort)
        {
            double clamped = Math.Max(0.25d, comfort);
            double luxuryExtra = Math.Max(0d, clamped - 1d) * passengerLuxuryWeight;
            double basePart = Math.Min(1d, clamped);
            return passengerVolumeWeight * (basePart + luxuryExtra);
        }
    }
}
