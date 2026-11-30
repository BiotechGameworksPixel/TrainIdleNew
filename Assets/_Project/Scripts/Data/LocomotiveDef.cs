using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    [CreateAssetMenu(menuName = "TrainIdle/Locomotive", fileName = "Loco_")]
    public class LocomotiveDef : GameDefinition
    {
        [Header("Classification")]
        [Tooltip("Train Set that determines this locomotive's tier and max upgrade level wall.")]
        [SerializeField] private TrainSetDef set;
        [Tooltip("Archetype role (Standard, HeavyHauler, Express, LongRunner, RapidTransit, SelfSustaining).")]
        [SerializeField] private LocomotiveRole role;

        [Header("Pixel Art & Scene Visuals")]
        [Tooltip("Side-view pixel-art sprite rendered in the bottom train strip.")]
        [SerializeField] private Sprite sideViewSprite;
        [Tooltip("Optional custom prefab override (must have LocomotiveVisualView). Leave empty to use PF_LocomotiveView.")]
        [SerializeField] private GameObject visualPrefabOverride;
        [Tooltip("On-screen size in reference UI pixels (1920x1080 canvas).")]
        [SerializeField] private Vector2 visualSize = new Vector2(132f, 76f);
        [Tooltip("Color tint multiplied over the side-view sprite (use White for pure pixel-art colors).")]
        [SerializeField] private Color visualTint = Color.white;
        [Tooltip("Offset from locomotive bottom-left corner (in UI pixels) where chimney steam puffs spawn.")]
        [SerializeField] private Vector2 smokeEmitterOffset = new Vector2(96f, 76f);
        [Tooltip("Horizontal gap (in UI pixels) between the back of this locomotive and the first wagon.")]
        [SerializeField] private float couplerGap = 10f;

        [Header("Performance")]
        [Tooltip("Base cruising speed in track distance units per second at Level 0.")]
        [SerializeField, Min(0f)] private float baseSpeed = 1f;
        [Tooltip("Acceleration & braking rate in units/s².")]
        [SerializeField, Min(0f)] private float acceleration = 1f;
        [Tooltip("Legacy / fallback: wagons of any kind. Used only when Passenger Slots and Cargo Slots are both 0.")]
        [SerializeField, Min(1)] private int wagonSlots = 3;
        [Tooltip("Wagon kinds this locomotive can pull (e.g. an Express that refuses Heavy Flatbeds). Empty = any kind.")]
        [SerializeField] private List<WagonKind> allowedWagonKinds = new List<WagonKind>();
        [Tooltip("Passenger wagons this locomotive can pull (slots per category). 0 + 0 = use Wagon Slots for any kind.")]
        [SerializeField, Min(0)] private int passengerSlots;
        [Tooltip("Cargo wagons this locomotive can pull (slots per category).")]
        [SerializeField, Min(0)] private int cargoSlots;

        [Header("Requirements")]
        [Tooltip("Minimum region Railroad Level required to run on routes there.")]
        [SerializeField, Min(0)] private int requiredRailLevel;
        [Tooltip("Biome flags this locomotive is equipped to traverse.")]
        [SerializeField] private Biome supportedBiomes = Biome.Temperate;

        [Header("Crafting & Upgrades")]
        [Tooltip("Money cost to craft/buy this locomotive (also scales repair value).")]
        [SerializeField] private double craftMoney;
        [Tooltip("Special crafting materials required to build this locomotive.")]
        [SerializeField] private List<ResourceAmount> craftMaterials = new List<ResourceAmount>();
        [Tooltip("Welfare level a station's region needs before this can be crafted there.")]
        [SerializeField, Min(0)] private int craftMinWelfare;
        [Tooltip("Level cap for this model. 0 = use its Train Set's upgrade limit.")]
        [SerializeField, Min(0)] private int levelCapOverride;
        [Tooltip("Geometric cost curve for upgrading this locomotive up to its Train Set limit.")]
        [SerializeField] private UpgradeCostCurve upgradeCost = new UpgradeCostCurve();

        [Header("Maintenance & Effects")]
        [Tooltip("Wear rate multiplier (1.0 = normal wear, 0.4 = 60% slower wear).")]
        [SerializeField, Min(0f)] private float maintenanceRate = 1f;
        [Tooltip("Lowest condition this locomotive can wear down to (0.3-0.6). Higher = sturdier: a train at its floor keeps running, just slower.")]
        [SerializeField, Range(0.3f, 0.6f)] private float conditionFloor = 0.4f;
        [Tooltip("Additional stat modifiers granted by this locomotive.")]
        [SerializeField] private List<StatModifier> modifiers = new List<StatModifier>();

        public TrainSetDef Set => set;
        public LocomotiveRole Role => role;
        public Sprite SideViewSprite => sideViewSprite;
        public GameObject VisualPrefabOverride => visualPrefabOverride;
        public Vector2 VisualSize => visualSize.sqrMagnitude > 1f ? visualSize : new Vector2(132f, 76f);
        public Color VisualTint => visualTint;
        public Vector2 SmokeEmitterOffset => smokeEmitterOffset;
        public float CouplerGap => couplerGap;
        public float BaseSpeed => baseSpeed;
        public float Acceleration => acceleration;
        /// <summary>Total wagons: passenger + cargo slots, or the legacy shared count.</summary>
        public int WagonSlots => UsesCategorySlots ? passengerSlots + cargoSlots : wagonSlots;
        public bool UsesCategorySlots => passengerSlots + cargoSlots > 0;
        public int PassengerSlots => passengerSlots;
        public IReadOnlyList<WagonKind> AllowedWagonKinds => allowedWagonKinds;
        public int LevelCapOverride => levelCapOverride;

        /// <summary>True if this locomotive may pull the wagon's kind (empty list = any).</summary>
        public bool CanPullKind(WagonKind kind) =>
            allowedWagonKinds == null || allowedWagonKinds.Count == 0 || allowedWagonKinds.Contains(kind);
        public int CargoSlots => cargoSlots;
        public int RequiredRailLevel => requiredRailLevel;
        public Biome SupportedBiomes => supportedBiomes;
        public double CraftMoney => craftMoney;
        public IReadOnlyList<ResourceAmount> CraftMaterials => craftMaterials;
        public int CraftMinWelfare => craftMinWelfare;
        public UpgradeCostCurve UpgradeCost => upgradeCost;
        public float MaintenanceRate => maintenanceRate;
        public float ConditionFloor => Mathf.Clamp(conditionFloor, 0.3f, 0.6f);
        public IReadOnlyList<StatModifier> Modifiers => modifiers;

        /// <summary>True if this locomotive can run in a region of the given biome.</summary>
        public bool CanOperateIn(Biome biome) => (supportedBiomes & biome) != 0;
    }
}
