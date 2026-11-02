using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    [CreateAssetMenu(menuName = "TrainIdle/Station", fileName = "Station_")]
    public class StationDef : GameDefinition
    {
        [SerializeField] private RegionDef region;
        [SerializeField] private Vector2 mapPosition;

        [Header("Economy & Town Development")]
        [Tooltip("Resources this station sells/loads onto trains.")]
        [SerializeField] private List<ResourceDef> supplies = new List<ResourceDef>();
        [Tooltip("Resources this station buys (delivery destinations).")]
        [SerializeField] private List<ResourceDef> demands = new List<ResourceDef>();
        [Tooltip("Cargo delivered to reach Town Level 1 (subsequent levels scale by 1.5x).")]
        [SerializeField] private double townCargoPerLevel = 120d;
        [Tooltip("Payout bonus granted per Town Development Level at this station (0.06 = +6%/level).")]
        [SerializeField, Range(0f, 0.5f)] private float townBonusPerLevel = 0.06f;
        [SerializeField, Min(1)] private int maxTownLevel = 10;

        [Header("Services")]
        [SerializeField] private bool canCraftLocomotives;
        [SerializeField, Min(0)] private int requiredWelfareToCraft;

        public RegionDef Region => region;
        public Vector2 MapPosition => mapPosition;
        public IReadOnlyList<ResourceDef> Supplies => supplies;
        public IReadOnlyList<ResourceDef> Demands => demands;
        public double TownCargoPerLevel => townCargoPerLevel > 1d ? townCargoPerLevel : 120d;
        public float TownBonusPerLevel => townBonusPerLevel;
        public int MaxTownLevel => maxTownLevel;
        public bool CanCraftLocomotives => canCraftLocomotives;
        public int RequiredWelfareToCraft => requiredWelfareToCraft;
    }
}
