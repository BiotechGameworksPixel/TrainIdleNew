using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    [CreateAssetMenu(menuName = "TrainIdle/Wagon", fileName = "Wagon_")]
    public class WagonDef : GameDefinition
    {
        [Header("Classification")]
        [Tooltip("Train Set that determines this wagon's tier and max upgrade level wall.")]
        [SerializeField] private TrainSetDef set;
        [Tooltip("Broad category: Passenger (fares), Cargo (town/region welfare + deliveries), or Special (buffs).")]
        [SerializeField] private WagonCategory category;
        [Tooltip("Specific wagon subtype (Coach, Luxury, Sleeper, Dining, Tourist, HeavyFlatbed,Caboose, Crafting, ...).")]
        [SerializeField] private WagonKind kind;
        [Tooltip("Short wagons suit a Shortstack locomotive. Long ones can only be pulled by a Fullride.")]
        [SerializeField] private WagonLength length;

        [Header("Pixel Art & Scene Visuals")]
        [Tooltip("Side-view pixel-art sprite rendered behind the locomotive in the bottom train strip (the first animation frame when Look has frames).")]
        [SerializeField] private Sprite sideViewSprite;
        [Tooltip("Frames (optional animated wheels), how they play, raise and join offset. Easiest: Tech Tree Designer ▸ select the box ▸ Look.")]
        [SerializeField] private TrainSpriteLook look = new TrainSpriteLook();
        [Tooltip("Optional custom prefab override (must have WagonVisualView). Leave empty to use PF_WagonView.")]
        [SerializeField] private GameObject visualPrefabOverride;
        [Tooltip("On-screen size in reference UI pixels (1920x1080 canvas).")]
        [SerializeField] private Vector2 visualSize = new Vector2(120f, 64f);
        [Tooltip("Color tint multiplied over the side-view sprite (use White for pure pixel-art colors).")]
        [SerializeField] private Color visualTint = Color.white;
        [Tooltip("Horizontal gap (in UI pixels) between this wagon and the car ahead of it.")]
        [SerializeField] private float couplerGap = 10f;

        [Header("Capacity & Income")]
        [Tooltip("Passengers for passenger wagons, weight capacity for cargo wagons.")]
        [SerializeField, Min(0f)] private float capacity = 10f;
        [Tooltip("On: levels don't add capacity (Dining Salons: levels raise their effect instead).")]
        [SerializeField] private bool fixedCapacity;
        [Tooltip("Passenger comfort multiplier (higher benefits luxury regions and scenic routes).")]
        [SerializeField, Min(0f)] private float comfort = 1f;
        [Tooltip("Small passive income per second from cargo, independent of deliveries.")]
        [SerializeField] private double passiveIncome;

        [Header("Requirements")]
        [Tooltip("Minimum region Railroad Level required to pull this wagon.")]
        [SerializeField, Min(0)] private int requiredRailLevel;

        [Header("Shop / Crafting & Upgrades")]
        [Tooltip("Money cost to purchase/craft this wagon.")]
        [SerializeField] private double craftMoney;
        [Tooltip("Optional crafting materials required to build this wagon.")]
        [SerializeField] private List<ResourceAmount> craftMaterials = new List<ResourceAmount>();
        [Tooltip("Level cap for this model. 0 = use its Train Set's upgrade limit.")]
        [SerializeField, Min(0)] private int levelCapOverride;
        [Tooltip("Geometric cost curve for upgrading this wagon up to its Train Set limit.")]
        [SerializeField] private UpgradeCostCurve upgradeCost = new UpgradeCostCurve();

        [Header("Special Effects")]
        [Tooltip("Stat modifiers applied to the whole train when this wagon is attached.")]
        [SerializeField] private List<StatModifier> modifiers = new List<StatModifier>();
        [Tooltip("Phase 7 wagon effects (dining, sleeper, tourist, vault, tanker, caboose, crafting). Data only: mix freely.")]
        [SerializeField] private List<WagonEffect> effects = new List<WagonEffect>();

        public TrainSetDef Set => set;
        public WagonCategory Category => category;
        public WagonKind Kind => kind;
        public WagonLength Length => length;
        /// <summary>Still sprite: the first animation frame, else the side-view sprite.</summary>
        public Sprite SideViewSprite => look != null && look.FirstFrame != null ? look.FirstFrame : sideViewSprite;
        public TrainSpriteLook Look => look ??= new TrainSpriteLook();

        /// <summary>Editor helper: replace the frames (the first also becomes the side-view sprite).</summary>
        public void SetFrames(IList<Sprite> frames)
        {
            Look.frames = frames != null ? new List<Sprite>(frames) : new List<Sprite>();
            if (Look.FirstFrame != null) sideViewSprite = Look.FirstFrame;
        }
        public GameObject VisualPrefabOverride => visualPrefabOverride;
        public Vector2 VisualSize => visualSize.sqrMagnitude > 1f ? visualSize : new Vector2(120f, 64f);
        public Color VisualTint => visualTint;
        public float CouplerGap => couplerGap;
        public float Capacity => capacity;
        /// <summary>True when wagon levels don't add capacity.</summary>
        public bool FixedCapacity => fixedCapacity;
        public float Comfort => comfort;
        /// <summary>
        /// Cargo wagons: how gently they carry goods (1 = a plain boxcar, below 1 = rough flatbeds and hoppers,
        /// above 1 = padded / insulated vans). Stored in the comfort field. Matters at towns that want careful cargo.
        /// </summary>
        public float Care => category == WagonCategory.Cargo ? (comfort > 0f ? comfort : 1f) : 1f;
        public double PassiveIncome => passiveIncome;
        public int RequiredRailLevel => requiredRailLevel;
        public double CraftMoney => craftMoney;
        public IReadOnlyList<ResourceAmount> CraftMaterials => craftMaterials;
        public UpgradeCostCurve UpgradeCost => upgradeCost;
        public int LevelCapOverride => levelCapOverride;
        public IReadOnlyList<StatModifier> Modifiers => modifiers;
        public IReadOnlyList<WagonEffect> Effects => effects;
        public bool HasEffects => effects != null && effects.Count > 0;

        /// <summary>Player-facing text of this wagon's effects at a level ("" when it has none).</summary>
        public string DescribeEffects(int level = 0) => WagonEffect.DescribeAll(effects, level);

        /// <summary>Editor / test helper.</summary>
        public void SetEffects(List<WagonEffect> list) => effects = list ?? new List<WagonEffect>();
    }
}
