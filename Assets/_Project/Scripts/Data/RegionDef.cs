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

        public Biome Biome => biome;
        public int MapOrder => mapOrder;
        public IReadOnlyList<WelfareLevel> WelfareLevels => welfareLevels;
        public UnlockRequirements Unlock => unlock;

        /// <summary>Railroad level granted at a welfare level (0 = none). Welfare is 1-based; 0 means undeveloped.</summary>
        public int RailLevelAt(int welfare)
        {
            if (welfare <= 0 || welfareLevels.Count == 0) return 0;
            int index = Mathf.Min(welfare, welfareLevels.Count) - 1;
            return welfareLevels[index].railLevel;
        }
    }
}
