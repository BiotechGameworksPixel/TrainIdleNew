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
        [Tooltip("Sector of the region this town lies in (shown on its card).")]
        [SerializeField] private SectorDef sector;
        [Tooltip("2D pixel offset inside the bottom-right mini-map screen. You can also drag pins in the Scene and sync back.")]
        [SerializeField] private Vector2 mapPosition;
        [Tooltip("Optional custom map pin sprite for this city on the mini-map.")]
        [SerializeField] private Sprite mapPinSprite;
        [Tooltip("Tint color of this city's pin on the mini-map.")]
        [SerializeField] private Color mapPinColor = Color.white;
        [Tooltip("The town drawn on the map behind the pin, smallest first: it grows with the town level. One picture = always the same.")]
        [SerializeField] private List<Sprite> mapTownSprites = new List<Sprite>();

        [Header("Bottom Strip Station Building Visuals")]
        [Tooltip("Pixel-art depot/city building sprite shown in the bottom train strip when approaching or docked.")]
        [SerializeField] private Sprite buildingSprite;
        [Tooltip("Optional custom depot prefab override (must have StationVisualView).")]
        [SerializeField] private GameObject buildingPrefabOverride;
        [Tooltip("On-screen building size in reference UI pixels.")]
        [SerializeField] private Vector2 buildingSize = new Vector2(261f, 93f);
        [Tooltip("Color tint multiplied over the building sprite (use White for pure pixel-art colors).")]
        [SerializeField] private Color buildingTint = Color.white;

        [Header("Houses in the background (building kits)")]
        [Tooltip("House parts for this town. Empty = the kit on the background's layer.")]
        [SerializeField] private BuildingKitDef buildingKit;
        [Tooltip("Only houses of these styles (names from the kit). Empty = all of them.")]
        [SerializeField] private List<string> buildingStyles = new List<string>();
        [Tooltip("Another number = another street. Easier in TrainIdle ▸ Art ▸ Building Maker ▸ Towns.")]
        [SerializeField] private int buildingSeed;

        [Header("Wildlife (birds on the building)")]
        [Tooltip("No birds at this station.")]
        [SerializeField] private bool noBirds;
        [Tooltip("Own bird settings (species, how many, how skittish). Empty = the strip's default Station Wildlife.")]
        [SerializeField] private StationWildlifeDef wildlifeOverride;
        [Tooltip("Own perch spots on this building, 0..1 across its width and height. Empty = the default perches. Place them in TrainIdle ▸ Art ▸ Wildlife Editor.")]
        [SerializeField] private List<Vector2> birdPerches = new List<Vector2>();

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
        [Tooltip("Money that opens this station on the map once a neighbouring station is open (0 = not for sale: open from the start, or by the rules above). " +
                 "With a welfare level or contracts set too, reaching those opens it for free.")]
        [SerializeField, Min(0f)] private double openPrice;

        [Header("Town character (what this town pays for)")]
        [Tooltip("Labels for the town (Trade hub, Artisan town, Commuter town…). Right-click the asset ▸ Apply Town Trait Presets " +
                 "to set the sliders below from them. The sliders are what actually decide the pay.")]
        [SerializeField] private List<TownTrait> townTraits = new List<TownTrait>();
        [Tooltip("Passengers: left = they want comfort (parlors, sleepers pay), right = they want seats (crowds: coaches pay). Middle = balanced.")]
        [SerializeField, LeanSlider("Comfort", "Crowds")] private float passengerLean;
        [Tooltip("Cargo: left = delicate goods (careful vans pay, rough flatbeds break things), right = bulk (tonnes pay, rough is fine). Middle = balanced.")]
        [SerializeField, LeanSlider("Careful", "Bulk")] private float cargoLean;
        [Tooltip("How many travellers this town has (1 = normal, 0.5 = few, 1.5 = lots). Scales all passenger pay here.")]
        [SerializeField, Range(0.2f, 2f)] private float passengerDemand = 1f;
        [Tooltip("How much freight this town handles (1 = normal). Scales all cargo pay here.")]
        [SerializeField, Range(0.2f, 2f)] private float cargoDemand = 1f;
        [Tooltip("Per town level the passenger knob moves this far towards Comfort (the town gets posher as it grows). 0.03 = normal.")]
        [SerializeField, Range(0f, 0.15f)] private float poshPerLevel = TownTraits.DefaultPoshPerLevel;
        [Tooltip("Standing orders: the first counts from the start, the second from a town level set in TownServices. Pay and wagons: Data/TownServices.asset.")]
        [SerializeField] private List<TownService> services = new List<TownService>();
        [HideInInspector, SerializeField, Min(0.1f)] private float passengerVolumeMultiplier = 1f; // old hand-set mix (kept for old data)
        [HideInInspector, SerializeField, Min(0.1f)] private float passengerLuxuryMultiplier = 1f;

        [Header("City Workshop Services")]
        [Tooltip("If true, new locomotives can be crafted here once regional welfare meets RequiredWelfareToCraft.")]
        [SerializeField] private bool canCraftLocomotives;
        [Tooltip("Minimum regional welfare level needed before this city's locomotive foundry unlocks.")]
        [SerializeField, Min(0)] private int requiredWelfareToCraft;

        public RegionDef Region => region;
        public SectorDef Sector => sector;
        public Vector2 MapPosition => mapPosition;
        public Sprite MapPinSprite => mapPinSprite;
        public Color MapPinColor => mapPinColor;
        public IReadOnlyList<Sprite> MapTownSprites => mapTownSprites;
        public double OpenPrice => openPrice > 0d ? openPrice : 0d;

        /// <summary>The town's picture on the map at this level (null = none).</summary>
        public Sprite MapTownSpriteAt(int townLevel)
        {
            int n = mapTownSprites.Count;
            if (n == 0) return null;
            int most = Mathf.Max(1, maxTownLevel);
            return mapTownSprites[Mathf.Clamp(townLevel * n / most, 0, n - 1)];
        }
        public Sprite BuildingSprite => buildingSprite;
        public GameObject BuildingPrefabOverride => buildingPrefabOverride;
        public Vector2 BuildingSize => buildingSize.sqrMagnitude > 1f ? buildingSize : new Vector2(261f, 93f);
        public Color BuildingTint => buildingTint;
        public BuildingKitDef BuildingKit => buildingKit;
        public IReadOnlyList<string> BuildingStyles => buildingStyles;
        public int BuildingSeed => buildingSeed;

        /// <summary>This town's houses (Building Maker): its own kit or null, the styles it uses, and which street it has.</summary>
        public void SetBuildings(BuildingKitDef kit, IEnumerable<string> styles, int seed)
        {
            buildingKit = kit;
            buildingStyles = styles != null ? new List<string>(styles) : new List<string>();
            buildingSeed = seed;
        }

        public bool NoBirds => noBirds;
        public StationWildlifeDef WildlifeOverride => wildlifeOverride;
        public List<Vector2> BirdPerches => birdPerches;
        public IReadOnlyList<ResourceDef> Supplies => supplies;
        public IReadOnlyList<ResourceDef> Demands => demands;
        public double TownCargoPerLevel => townCargoPerLevel > 1d ? townCargoPerLevel : 120d;
        public float TownBonusPerLevel => townBonusPerLevel;
        public int MaxTownLevel => maxTownLevel;
        public int RequiredWelfareLevel => requiredWelfareLevel;
        public IReadOnlyList<QuestDef> UnlockQuests => unlockQuests;
        public float PassengerVolumeMultiplier => passengerVolumeMultiplier > 0f ? passengerVolumeMultiplier : 1f;
        public float PassengerLuxuryMultiplier => passengerLuxuryMultiplier > 0f ? passengerLuxuryMultiplier : 1f;

        /// <summary>What this town asks for, in the order it starts to.</summary>
        public IReadOnlyList<TownService> Services => services;
        public void SetServices(IEnumerable<TownService> list) => services = list != null ? new List<TownService>(list) : new List<TownService>();

        // ---- Town character

        public IReadOnlyList<TownTrait> TownTraitList => townTraits;
        public bool HasTownTraits { get { foreach (TownTrait t in townTraits) if (t != TownTrait.None) return true; return false; } }

        /// <summary>"Trade hub · Mining camp" (or "Ordinary town").</summary>
        public string TownTraitNames
        {
            get
            {
                List<string> names = new List<string>();
                foreach (TownTrait t in townTraits) if (t != TownTrait.None) names.Add(TownTraits.Name(t));
                return names.Count > 0 ? string.Join(" · ", names) : "Ordinary town";
            }
        }

        public void SetTownTraits(IEnumerable<TownTrait> traits)
        {
            townTraits = traits != null ? new List<TownTrait>(traits) : new List<TownTrait>();
        }

        public float PassengerLean => passengerLean;
        public float CargoLean => cargoLean;
        public float PassengerDemand => passengerDemand;
        public float CargoDemand => cargoDemand;
        public float PoshPerLevel => poshPerLevel;

        /// <summary>The passenger knob at this town level: the set position, moved towards Comfort as the town grows.</summary>
        public float PassengerLeanAt(int townLevel) => Mathf.Clamp(passengerLean - poshPerLevel * Mathf.Max(0, townLevel), -1f, 1f);

        public void SetSliders(float passenger, float cargo, float passengerAmount, float cargoAmount, float posh)
        {
            passengerLean = Mathf.Clamp(passenger, -1f, 1f);
            cargoLean = Mathf.Clamp(cargo, -1f, 1f);
            passengerDemand = Mathf.Clamp(passengerAmount, 0.2f, 2f);
            cargoDemand = Mathf.Clamp(cargoAmount, 0.2f, 2f);
            poshPerLevel = Mathf.Clamp(posh, 0f, 0.15f);
        }

        /// <summary>Sets the sliders from the town traits (several traits: averaged).</summary>
        [ContextMenu("Apply Town Trait Presets")]
        public void ApplyTraitPresets()
        {
            if (!TownTraits.Preset(townTraits, out float p, out float c, out float pd, out float cd, out float posh)) return;
            SetSliders(p, c, pd, cd, posh);
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
#endif
        }

        /// <summary>
        /// What arriving trains are paid for at this town level: seat pay, comfort-above-1 pay, cargo pay per tonne and
        /// how much careful handling matters — all from the two sliders and the demands.
        /// </summary>
        public void GetPayProfile(int townLevel, out float passengerVolume, out float passengerComfort, out float cargoVolume, out float careNeed)
        {
            TownTraits.PassengerPay(PassengerLeanAt(townLevel), passengerDemand, out passengerVolume, out passengerComfort);
            passengerVolume *= PassengerVolumeMultiplier;
            passengerComfort *= PassengerLuxuryMultiplier;
            TownTraits.CargoPay(cargoLean, cargoDemand, out cargoVolume, out careNeed);
        }

        /// <summary>"lots of seats, bulk loads" for this town level.</summary>
        public string Wants(int townLevel) => TownTraits.Wants(PassengerLeanAt(townLevel), cargoLean, passengerDemand, cargoDemand);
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
