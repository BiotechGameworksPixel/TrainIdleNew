using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    [CreateAssetMenu(menuName = "TrainIdle/Station (City)", fileName = "Station_")]
    public class StationDef : GameDefinition
    {
        [Header("Region & Mini-Map Placement")]
        [Tooltip("Region this city/station belongs to.")]
        [SerializeField] private RegionDef region;
        [Tooltip("2D pixel offset inside the bottom-right mini-map screen. You can also drag pins in the Scene and sync back.")]
        [SerializeField] private Vector2 mapPosition;
        [Tooltip("Optional custom map pin sprite for this city on the mini-map.")]
        [SerializeField] private Sprite mapPinSprite;
        [Tooltip("Tint color of this city's pin on the mini-map.")]
        [SerializeField] private Color mapPinColor = Color.white;

        [Header("Bottom Strip Station Building Visuals")]
        [Tooltip("Pixel-art depot/city building sprite shown in the bottom train strip when approaching or docked.")]
        [SerializeField] private Sprite buildingSprite;
        [Tooltip("Optional custom depot prefab override (must have StationVisualView).")]
        [SerializeField] private GameObject buildingPrefabOverride;
        [Tooltip("On-screen building size in reference UI pixels.")]
        [SerializeField] private Vector2 buildingSize = new Vector2(248f, 112f);
        [Tooltip("Color tint multiplied over the building sprite (use White for pure pixel-art colors).")]
        [SerializeField] private Color buildingTint = Color.white;

        [Header("Economy & Town Development")]
        [Tooltip("Resources this station sells/loads onto trains.")]
        [SerializeField] private List<ResourceDef> supplies = new List<ResourceDef>();
        [Tooltip("Resources this station buys (delivery destinations).")]
        [SerializeField] private List<ResourceDef> demands = new List<ResourceDef>();
        [Tooltip("Cargo delivered to reach Town Level 1 (subsequent levels scale by 1.5x).")]
        [SerializeField] private double townCargoPerLevel = 120d;
        [Tooltip("Payout bonus granted per Town Development Level at this station (0.06 = +6%/level).")]
        [SerializeField, Range(0f, 0.5f)] private float townBonusPerLevel = 0.06f;
        [Tooltip("Maximum Town Development Level this city can reach.")]
        [SerializeField, Min(1)] private int maxTownLevel = 10;

        [Header("Unlocking (Phase 4)")]
        [Tooltip("Region Welfare Level needed before trains can stop here (0 = open from the start).")]
        [SerializeField, Min(0)] private int requiredWelfareLevel;
        [Tooltip("Contracts that must be claimed before this station opens.")]
        [SerializeField] private List<QuestDef> unlockQuests = new List<QuestDef>();

        [Header("Passenger Mix")]
        [Tooltip("Multiplier on seat volume for passengers arriving here (higher favours high-capacity Coaches).")]
        [SerializeField, Min(0.1f)] private float passengerVolumeMultiplier = 1f;
        [Tooltip("Multiplier on comfort above 1.0 for passengers arriving here (higher favours Luxury / Parlor wagons).")]
        [SerializeField, Min(0.1f)] private float passengerLuxuryMultiplier = 1f;

        [Header("City Workshop Services")]
        [Tooltip("If true, new locomotives can be crafted here once regional welfare meets RequiredWelfareToCraft.")]
        [SerializeField] private bool canCraftLocomotives;
        [Tooltip("Minimum regional welfare level needed before this city's locomotive foundry unlocks.")]
        [SerializeField, Min(0)] private int requiredWelfareToCraft;

        public RegionDef Region => region;
        public Vector2 MapPosition => mapPosition;
        public Sprite MapPinSprite => mapPinSprite;
        public Color MapPinColor => mapPinColor;
        public Sprite BuildingSprite => buildingSprite;
        public GameObject BuildingPrefabOverride => buildingPrefabOverride;
        public Vector2 BuildingSize => buildingSize.sqrMagnitude > 1f ? buildingSize : new Vector2(248f, 112f);
        public Color BuildingTint => buildingTint;
        public IReadOnlyList<ResourceDef> Supplies => supplies;
        public IReadOnlyList<ResourceDef> Demands => demands;
        public double TownCargoPerLevel => townCargoPerLevel > 1d ? townCargoPerLevel : 120d;
        public float TownBonusPerLevel => townBonusPerLevel;
        public int MaxTownLevel => maxTownLevel;
        public int RequiredWelfareLevel => requiredWelfareLevel;
        public IReadOnlyList<QuestDef> UnlockQuests => unlockQuests;
        public float PassengerVolumeMultiplier => passengerVolumeMultiplier > 0f ? passengerVolumeMultiplier : 1f;
        public float PassengerLuxuryMultiplier => passengerLuxuryMultiplier > 0f ? passengerLuxuryMultiplier : 1f;
        public bool CanCraftLocomotives => canCraftLocomotives;
        public int RequiredWelfareToCraft => requiredWelfareToCraft;

#if UNITY_EDITOR
        public void SetMapPositionInEditor(Vector2 newMapPosition)
        {
            mapPosition = newMapPosition;
        }
#endif
    }
}
