using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace TrainIdle.Data
{
    /// <summary>After this many hours away the trains work at this share of their normal pace.</summary>
    [Serializable]
    public struct AwayPoint
    {
        [Min(0f)] public float hours;
        [Range(0f, 1f)] public float pace;
    }

    /// <summary>Global tuning numbers. One asset, referenced by the GameBootstrap.</summary>
    [CreateAssetMenu(menuName = "TrainIdle/Game Balance", fileName = "GameBalance")]
    public class GameBalance : ScriptableObject
    {
        [Header("New Game")]
        public double startingMoney = 25d;
        public LocomotiveDef starterLocomotive;
        public List<WagonDef> starterWagons = new List<WagonDef>();
        public StationDef starterRouteFrom;
        public StationDef starterRouteTo;

        [Header("Train look (pixel scale, snug cars, vibration)")]
        [Tooltip("Shared look of every train in the strip. Empty = built-in defaults (pixel scale 2, snug, default vibration).")]
        public TrainLookDef trainLook;

        [Header("Income")]
        [Tooltip("Money per passenger per distance unit, multiplied by comfort & region suitability.")]
        public double passengerFarePerUnit = 0.025d;
        [Tooltip("Extra passenger bonus per point of comfort above 1.0 on scenic tracks.")]
        [Range(0f, 2f)] public float scenicComfortBonus = 0.35f;
        [Tooltip("Money per cargo capacity per distance unit, multiplied by the delivery value.")]
        public double cargoRatePerUnit = 0.018d;
        [Tooltip("What cargo wagons carry until the inventory system (Phase 3) exists.")]
        public ResourceDef defaultDelivery;

        [Header("Trains & Upgrades")]
        [Min(0f)] public float dockSeconds = 3.5f;
        [Tooltip("Trains ease into stations: braking from top speed to a stop takes this many seconds (never harsher than the locomotive's acceleration). 0 = brake as hard as they accelerate (old behaviour). Adds about half this time to each trip.")]
        [Min(0f)] public float arrivalBrakeSeconds;
        [Tooltip("+X max speed per locomotive level.")]
        public float speedPerLevel = 0.10f;
        [Tooltip("+X capacity / passive income per wagon level.")]
        public float capacityPerLevel = 0.16f;
        [Range(0f, 1f)] public float sellRefund = 0.5f;
        [Tooltip("Fallback upgrade cap for parts without a Train Set.")]
        [Min(1)] public int defaultUpgradeLimit = 6;

        [Header("Locomotive Crafting & Train Lines (Phase 5)")]
        [Tooltip("Fallback train-line limit, used only when Manager Levels (below) is empty.")]
        [Min(1)] public int maxTrains = 4;

        [Header("Manager / Conductor (Phase 6)")]
        [Tooltip("XP sources and the level table (train lines, research slots, Auto-Repair, …). Data/ManagerLevels.asset.")]
        public ManagerLevelsDef managerLevels;

        [Header("Fleet attention flags (Phase 6)")]
        [Tooltip("Flag a line when its hold is more than this share full of upgrade materials (they could be stored).")]
        [Range(0.05f, 1f)] public float attentionMaterialsShare = 0.25f;
        [Tooltip("Flag lines that have a free wagon slot.")]
        public bool attentionFreeWagonSlot = true;

        [Header("Research (Tech Tree)")]
        [Tooltip("How many research projects run at the same time. Milestones can add more.")]
        [Min(1)] public int researchSlots = 2;
        [Tooltip("Global research speed (2 = twice as fast). Useful for testing and difficulty.")]
        [Min(0.01f)] public float researchSpeed = 1f;
        [Tooltip("Ahead-of-time penalty: extra research time per tier the slot is above the highest region Railroad Level + 1 (0.5 = +50% per tier).")]
        [Min(0f)] public float aheadOfTimePenaltyPerTier = 0.5f;
        [Tooltip("Share of the research money refunded when a project is cancelled.")]
        [Range(0f, 1f)] public float researchCancelRefund = 1f;

        [Header("Wear & Maintenance")]
        [Tooltip("Condition (0..1) lost per distance unit at 1.0 MaintenanceRate. 0 = disable wear.")]
        [Min(0f)] public float wearPerDistanceUnit = 0.00055f;
        [Tooltip("Additional wear multiplier per attached wagon (+0.06 = +6% wear per wagon).")]
        [Min(0f)] public float wagonWearPerSlot = 0.06f;
        [Tooltip("Speed lost per point of condition lost (0.5 = every 1% condition lost makes the train 0.5% slower). Trains never stop; condition can't drop below the locomotive's Condition Floor.")]
        [Range(0f, 1f)] public float speedLossPerConditionLost = 0.5f;
        [Tooltip("UI only: below this condition a train is shown as 'worn' (warning colours).")]
        [Range(0.05f, 0.99f)] public float wornThreshold = 0.75f;

        [Header("Rest at the end of the line")]
        [Tooltip("Minutes a locomotive rests when it arrives at 40% condition. Twice as worn = four times as long, so 70% needs a quarter of this. " +
                 "Locomotives with their own Rest Minutes use those. 0 = no resting, a worn train stays worn.")]
        [Min(0f)] public float restMinutes = 20f;
        [Tooltip("Price for ending a rest at once: this share of what the train would earn in the time saved.")]
        [Min(0f)] public float finishRestPrice = 0.8f;
        [Tooltip("With Auto-Repair a rest takes this share of its normal time.")]
        [Range(0f, 1f)] public float autoRepairRestTime = 0.5f;
        [Tooltip("What Auto-Repair charges per rest: this share of what the train earns in the time saved.")]
        [Range(0f, 1f)] public float autoRepairPrice = 0.4f;
        [Tooltip("Auto-Repair from the start instead of as a Manager level reward (for testing).")]
        public bool autoRepairUnlockedAtStart = false;

        [Header("Lines")]
        [Tooltip("The most a line can earn extra for connecting many stations (0.6 = +60%).")]
        [Min(0f)] public float stationBonusMax = 0.6f;
        [Tooltip("How much of what is still missing to that each station after the second adds (0.35: 3 stations +21%, 4 +35%, 5 +44%).")]
        [Range(0f, 1f)] public float stationBonusStep = 0.35f;

        [Header("Busy towns")]
        [Tooltip("Traffic points every line brings, split into passengers and freight by its wagons and over its stops by how often it calls there. " +
                 "A two-town line with as many passenger as cargo wagons brings 0.5 of each to both towns.")]
        [Min(0f)] public float trafficPerLine = 2f;
        [Tooltip("This many points of passengers, and as many of freight, are paid in full at a town.")]
        [Min(0f)] public float townFreeTraffic = 1f;
        [Tooltip("Above that, pay there is divided by 1 + this × the extra points (0.5: one point too many = 33% less). 0 = towns are never busy.")]
        [Min(0f)] public float busyTownPenalty = 0.5f;

        [Header("Check-Up (a paid boost)")]
        [Tooltip("Minutes of driving a check-up lasts.")]
        [Min(0f)] public float overhaulMinutes = 30f;
        [Tooltip("Price: this many minutes of the line's income.")]
        [Min(0f)] public float overhaulPriceMinutes = 5f;
        [Tooltip("Bonus speed multiplier after a Check-Up (+0.12 = +12% speed).")]
        [Range(0f, 1f)] public float overhaulSpeedBonus = 0.12f;
        [Tooltip("Wear rate multiplier after a Check-Up (0.5 = half wear).")]
        [Range(0.05f, 1f)] public float overhaulWearMultiplier = 0.50f;

        [Header("Cargo, Overloading & Encounters")]
        [Tooltip("Extra cargo weight ratio allowed above normal capacity when picking up items mid-route (0.10 = +10% overload; pickups beyond this throw out equal-weight deliveries).")]
        [Range(0f, 0.25f)] public float overloadBufferRatio = 0.10f;
        [Tooltip("Bonus delivery payout multiplier when a destination station explicitly demands that resource.")]
        [Range(1f, 2f)] public float demandedDeliveryBonus = 1.25f;
        [Tooltip("Seconds of active train travel between trackside ground pickups spawning.")]
        [Min(3f)] public float groundPickupIntervalSeconds = 11f;
        [Tooltip("Seconds a trackside ground pickup stays clickable before scrolling past.")]
        [Min(4f)] public float groundPickupLifetimeSeconds = 16f;
        [Tooltip("Seconds of active train travel between random travel event prompts.")]
        [Min(8f)] public float travelEventIntervalSeconds = 28f;
        [Tooltip("Seconds a travel event prompt stays open before safely auto-resolving Choice B.")]
        [Min(8f)] public float travelEventExpirySeconds = 35f;
        [Tooltip("Seconds of travel (per running train, live or offline) per passive salvage roll: +1 upgrade material into Universal Storage. Keeps idle players progressing; clicking trackside pickups is the faster, active way.")]
        [FormerlySerializedAs("offlineSecondsPerSalvageRoll")]
        [Min(10f)] public float salvageTravelSecondsPerRoll = 90f;

        [Header("Preview / testing")]
        [Tooltip("Every station and track is open from the start (ignores Welfare and contract unlocks). " +
                 "For building and testing the map and train lines; switch off for the real progression.")]
        public bool previewUnlockAll;

        [Header("Away rewards (game closed, or the PC asleep)")]
        [Tooltip("How fast the trains still work after being away this long. Straight lines in between; after the last point nothing is added. " +
                 "Research keeps its full speed until the last point.")]
        public List<AwayPoint> awayRewards = new List<AwayPoint>
        {
            new AwayPoint { hours = 0f, pace = 1f },
            new AwayPoint { hours = 2f, pace = 1f },
            new AwayPoint { hours = 8f, pace = 0.5f },
            new AwayPoint { hours = 24f, pace = 0f },
        };

        /// <summary><see cref="awayRewards"/> in seconds.</summary>
        public List<(double seconds, double rate)> AwayCurve()
        {
            List<(double seconds, double rate)> curve = new List<(double seconds, double rate)>();
            if (awayRewards != null)
                foreach (AwayPoint p in awayRewards) curve.Add((p.hours * 3600d, p.pace));
            return curve;
        }

        [Header("Network Expansion")]
        [Tooltip("Extra payout for deliveries to a newly opened station (1.0 = +100%), fading to 0 over newLineBonusSeconds.")]
        [Min(0f)] public float newLineBonusPeak = 1.0f;
        [Tooltip("Game-time seconds (live and offline) for the new-station bonus to fade from its peak to nothing.")]
        [Min(60f)] public float newLineBonusSeconds = 10800f;
    }
}
