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
        [Tooltip("Archetype role (Standard, HeavyHauler, Express, LongRunner, RapidTransit, SelfSustaining, Shortstack, Fullride). Only a Fullride pulls Long wagons.")]
        [SerializeField] private LocomotiveRole role;

        [Header("Pixel Art & Scene Visuals")]
        [Tooltip("Side-view pixel-art sprite rendered in the bottom train strip (the first animation frame when Look has frames).")]
        [SerializeField] private Sprite sideViewSprite;
        [Tooltip("Frames (animated wheels), how they play, raise and join offset. Easiest: Tech Tree Designer ▸ select the box ▸ Look.")]
        [SerializeField] private TrainSpriteLook look = new TrainSpriteLook();
        [Tooltip("Where chimney smoke starts, in sprite pixels from the sprite's bottom-left. (-1, -1) = use Smoke Emitter Offset.")]
        [SerializeField] private Vector2 smokePointPx = new Vector2(-1f, -1f);
        [Tooltip("Where the headlamp shines from at night, in sprite pixels from the sprite's bottom-left. (-1, -1) = the usual place (Sky And Weather ▸ Light and shadow).")]
        [SerializeField] private Vector2 lampPointPx = new Vector2(-1f, -1f);
        [Tooltip("How much this locomotive shakes: 0 = not at all (bullet train), 1 = normal, 2 = double. Multiplies the vibration.")]
        [SerializeField, Range(0f, 2f)] private float shakeAmount = 1f;
        [Tooltip("Off = the shared vibration in TrainLook. On = this locomotive's own vibration below.")]
        [SerializeField] private bool customVibration;
        [SerializeField] private TrainVibration vibration = new TrainVibration();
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

        [Header("Horn")]
        [Tooltip("This locomotive's own horn. Empty = the horn of its Train Set.")]
        [SerializeField] private AudioClip hornSound;

        [Header("Performance")]
        [Tooltip("Base cruising speed in track distance units per second at Level 0.")]
        [SerializeField, Min(0f)] private float baseSpeed = 1f;
        [Tooltip("Acceleration & braking rate in units/s².")]
        [SerializeField, Min(0f)] private float acceleration = 1f;
        [Tooltip("Speed on short legs (1.3 = 30% faster). A leg is the track between two stops. In between, the speed blends from the short to the long value.")]
        [SerializeField, Min(0.1f)] private float shortLegSpeed = 1f;
        [Tooltip("Speed on long legs (1.4 = 40% faster).")]
        [SerializeField, Min(0.1f)] private float longLegSpeed = 1f;
        [Tooltip("Legs up to X long count as short, legs from Y on as long.")]
        [SerializeField] private Vector2 shortAndLongLeg = new Vector2(5000f, 8000f);
        [Tooltip("How long its stops take (0.3 = 70% shorter). 0 = normal, or GameBalance ▸ Rapid Transit Stop Time for that role.")]
        [SerializeField, Min(0f)] private float stopTime;
        [Tooltip("Room in short wagons (tankers, vaults, careful vans): 1.5 = half as much again. Shortstack locomotives.")]
        [SerializeField, Min(0.1f)] private float shortWagonCapacity = 1f;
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
        [Tooltip("Minutes it rests at the end of its line when it arrives at 40% condition (twice as worn = four times as long). " +
                 "Levels shorten it as they make it faster. 0 = GameBalance ▸ Rest Minutes.")]
        [SerializeField, Min(0f)] private float restMinutes;
        [Tooltip("Additional stat modifiers granted by this locomotive.")]
        [SerializeField] private List<StatModifier> modifiers = new List<StatModifier>();

        public TrainSetDef Set => set;
        public LocomotiveRole Role => role;
        /// <summary>Still sprite: the first animation frame, else the side-view sprite.</summary>
        public Sprite SideViewSprite => look != null && look.FirstFrame != null ? look.FirstFrame : sideViewSprite;
        public TrainSpriteLook Look => look ??= new TrainSpriteLook();
        public bool HasSmokePoint => smokePointPx.x >= 0f && smokePointPx.y >= 0f;
        public Vector2 SmokePointPx => smokePointPx;
        public bool HasLampPoint => lampPointPx.x >= 0f && lampPointPx.y >= 0f;
        public Vector2 LampPointPx => lampPointPx;
        public bool CustomVibration => customVibration;
        /// <summary>0 = no shaking, 1 = normal, 2 = double (multiplies the vibration).</summary>
        public float ShakeAmount => Mathf.Clamp(shakeAmount, 0f, 2f);
        public void SetShakeAmount(float v) => shakeAmount = Mathf.Clamp(v, 0f, 2f);
        public TrainVibration Vibration => vibration ??= new TrainVibration();

        /// <summary>The vibration this locomotive uses (its own or the shared default).</summary>
        public TrainVibration VibrationOrDefault(TrainLookDef shared) =>
            customVibration ? Vibration : (shared != null ? shared : TrainLookDef.Default).defaultVibration;

        /// <summary>Editor helper: replace the frames (the first also becomes the side-view sprite).</summary>
        public void SetFrames(IList<Sprite> frames)
        {
            Look.frames = frames != null ? new List<Sprite>(frames) : new List<Sprite>();
            if (Look.FirstFrame != null) sideViewSprite = Look.FirstFrame;
        }

        public void SetSmokePointPx(Vector2 p) => smokePointPx = p;
        public void SetLampPointPx(Vector2 p) => lampPointPx = p;
        public void SetCustomVibration(bool on) => customVibration = on;
        public AudioClip HornSound => hornSound != null ? hornSound : set != null ? set.HornSound : null;
        /// <summary>A steam whistle blows steam.</summary>
        public bool HornSteam => set != null && set.HornSteam;
        public GameObject VisualPrefabOverride => visualPrefabOverride;
        public Vector2 VisualSize => visualSize.sqrMagnitude > 1f ? visualSize : new Vector2(132f, 76f);
        public Color VisualTint => visualTint;
        public Vector2 SmokeEmitterOffset => smokeEmitterOffset;
        public float CouplerGap => couplerGap;
        public float BaseSpeed => baseSpeed;
        public float Acceleration => acceleration;
        public float ShortLegSpeed => shortLegSpeed;
        public float LongLegSpeed => longLegSpeed;
        /// <summary>X: legs up to this length are short. Y: from here on they are long.</summary>
        public Vector2 ShortAndLongLeg => shortAndLongLeg;
        /// <summary>Speed multiplier for a whole leg of this length. The same from start to end, so any simulation step size agrees.</summary>
        public float LegSpeed(float length) => Mathf.Lerp(shortLegSpeed, longLegSpeed, Mathf.InverseLerp(shortAndLongLeg.x, shortAndLongLeg.y, length));
        /// <summary>0 = not set here.</summary>
        public float StopTime => stopTime;
        /// <summary>Capacity multiplier for a wagon of this length.</summary>
        public float WagonCapacity(WagonLength length) => length == WagonLength.Short ? shortWagonCapacity : 1f;
        public float ShortWagonCapacity => shortWagonCapacity;
        /// <summary>Total wagons: passenger + cargo slots, or the legacy shared count.</summary>
        public int WagonSlots => UsesCategorySlots ? passengerSlots + cargoSlots : wagonSlots;
        public bool UsesCategorySlots => passengerSlots + cargoSlots > 0;
        public int PassengerSlots => passengerSlots;
        public IReadOnlyList<WagonKind> AllowedWagonKinds => allowedWagonKinds;
        public int LevelCapOverride => levelCapOverride;

        /// <summary>True if this locomotive may pull the wagon's kind (empty list = any).</summary>
        public bool CanPullKind(WagonKind kind) =>
            allowedWagonKinds == null || allowedWagonKinds.Count == 0 || allowedWagonKinds.Contains(kind);
        public bool CanPullLength(WagonLength length) => length != WagonLength.Long || role == LocomotiveRole.Fullride;
        /// <summary>Kind and length. Tier and free slots are the fleet's business.</summary>
        public bool CanPull(WagonDef wagon) => wagon != null && CanPullKind(wagon.Kind) && CanPullLength(wagon.Length);
        public int CargoSlots => cargoSlots;
        public int RequiredRailLevel => requiredRailLevel;
        public Biome SupportedBiomes => supportedBiomes;
        public double CraftMoney => craftMoney;
        public IReadOnlyList<ResourceAmount> CraftMaterials => craftMaterials;
        public int CraftMinWelfare => craftMinWelfare;
        public UpgradeCostCurve UpgradeCost => upgradeCost;
        public float MaintenanceRate => maintenanceRate;
        public float ConditionFloor => Mathf.Clamp(conditionFloor, 0.3f, 0.6f);
        public float RestMinutes => restMinutes;
        public IReadOnlyList<StatModifier> Modifiers => modifiers;

        /// <summary>What this model is good at, for the player: "+40% speed on legs of 8000+ · stops 70% shorter". "" for an all-rounder.</summary>
        public string DescribeStrengths()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            void Add(string s) { if (sb.Length > 0) sb.Append(" · "); sb.Append(s); }
            string Pct(float x) => $"{(x >= 1f ? "+" : "-")}{Mathf.Abs(x - 1f) * 100f:0}%";
            if (Mathf.Abs(shortLegSpeed - 1f) > 0.005f) Add($"{Pct(shortLegSpeed)} speed on legs up to {shortAndLongLeg.x:0}");
            if (Mathf.Abs(longLegSpeed - 1f) > 0.005f) Add($"{Pct(longLegSpeed)} speed on legs of {shortAndLongLeg.y:0}+");
            if (Mathf.Abs(shortWagonCapacity - 1f) > 0.005f) Add($"{Pct(shortWagonCapacity)} room in short wagons (tankers, vaults, careful vans)");
            if (role == LocomotiveRole.Fullride) Add("pulls long wagons");
            foreach (StatModifier m in modifiers)
                if (m.stat == StatType.CargoWeightCapacity && m.op == ModifierOp.Multiply) Add($"{Pct(m.value)} cargo");
            return sb.ToString();
        }

        /// <summary>True if this locomotive can run in a region of the given biome.</summary>
        public bool CanOperateIn(Biome biome) => (supportedBiomes & biome) != 0;
    }
}
