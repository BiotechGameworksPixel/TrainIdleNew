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

        [Header("Stops at stations and the horn")]
        [Tooltip("Seconds of every stop in which nobody gets on or off: doors, signals. An empty train passing through stops only this long.")]
        [Min(0f)] public float dockSeconds = 3.5f;
        [Tooltip("Seconds that unloading and loading take on top of that, for a locomotive at the speed below. Faster trains also load faster, so a stop stays the same share of the trip. 0 (with the two below) = no loading time.")]
        [Min(0f)] public float loadSeconds;
        [Tooltip("More of those seconds for every passenger wagon.")]
        [Min(0f)] public float loadSecondsPerPassengerWagon;
        [Tooltip("More of those seconds for every cargo wagon.")]
        [Min(0f)] public float loadSecondsPerCargoWagon;
        [Tooltip("The loading seconds above are for this top speed (14 = Red Tank Engine without levels). Twice as fast = half the time.")]
        [Min(0.1f)] public float loadReferenceSpeed = 14f;
        [Tooltip("How much of the loading time is getting off and unloading; the rest is getting on and loading.")]
        [Range(0f, 1f)] public float unloadShare = 0.45f;
        [Tooltip("Rapid Transit locomotives need only this share of a stop's time.")]
        [Range(0.05f, 1f)] public float rapidTransitStopTime = 0.7f;
        [Tooltip("After the horn the rest of the stop goes this many times faster. 1 = the horn is only a noise.")]
        [Min(1f)] public float hornHurry = 5f;
        [Tooltip("Blown this many seconds before it arrives, the horn already counts for the stop ahead.")]
        [Min(0f)] public float hornAheadSeconds = 15f;
        [Tooltip("Blown while the locomotive rests at the end of its line, the horn takes away this share of the rest that is left, once per rest. It still gets fresh. 0.5 = half, 0 = the horn doesn't shorten rests.")]
        [Range(0f, 1f)] public float hornRestCut = 0.5f;

        [Header("Trains & Upgrades")]
        [Tooltip("Trains ease into stations: braking from top speed to a stop takes this many seconds (never harsher than the locomotive's acceleration). 0 = brake as hard as they accelerate (old behaviour). Adds about half this time to each trip.")]
        [Min(0f)] public float arrivalBrakeSeconds;
        [Tooltip("+X max speed per locomotive level.")]
        public float speedPerLevel = 0.10f;
        [Tooltip("+X capacity / passive income per wagon level.")]
        public float capacityPerLevel = 0.12f;
        [Range(0f, 1f)] public float sellRefund = 0.5f;
        [Tooltip("Share of its levels a locomotive hands to the one that takes over its line (0.5: a Lv.10 one gives Lv.5). " +
                 "Kept levels aren't paid back. 0 = the new locomotive starts at Lv.0.")]
        [Range(0f, 1f)] public float swapKeepsLevels = 0.67f;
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
        [Tooltip("Research of the next tier takes this many times as long without any know-how (5 = five times). It falls to 1 while the player researches models and upgrades of the current tier. 1 = off.")]
        [Min(1f)] public float nextTierResearchFactor = 1f;
        [Tooltip("Models of a tier below the best researched locomotive take this share of their time (0.4 = 40%), so a player who changes the build catches up quickly. 1 = off.")]
        [Range(0.05f, 1f)] public float olderTierResearchFactor = 1f;
        [Tooltip("Know-how for the normal time, per current tier (0 first): every researched model and every upgrade rank of that tier counts 1.")]
        public System.Collections.Generic.List<int> knowHowNeeded = new System.Collections.Generic.List<int>();
        [Tooltip("Projects that may wait in line while all research slots are busy. They are paid at once and start by themselves, offline too.")]
        [Min(0)] public int researchQueue;
        [Header("Short trips")]
        [Tooltip("Trips shorter than this bring less XP, Welfare and town growth, in proportion (the short first track). 0 = off. Money follows the distance anyway.")]
        [Min(0f)] public float fullTripLength;
        [Header("Sectors")]
        [Tooltip("What the first, second, third … sector costs to open, in whatever order. Empty = every sector is open.")]
        public System.Collections.Generic.List<double> sectorPrices = new System.Collections.Generic.List<double>();
        [Tooltip("Sectors can be opened once this slot is researched (empty = from the start).")]
        public string sectorsNeedSlot;
        [Header("Research (Tech Tree), continued")]
        [Tooltip("Taking back all build points costs this many minutes of the whole railway's income.")]
        [Min(0f)] public float buildResetMinutes = 30f;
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

        [Header("Driving by hand (the console's levers)")]
        [Tooltip("Speed with the speed lever at the bottom (0.5 = half the normal speed). The middle is always the normal speed.")]
        [Range(0.05f, 1f)] public float slowestSpeed = 0.5f;
        [Tooltip("Speed with the speed lever at the top (1.5 = half as fast again).")]
        [Range(1f, 3f)] public float fastestSpeed = 1.5f;
        [Tooltip("How much speed the brake takes away when it is pulled all the way (0.75 = 75% slower). It never stops the train.")]
        [Range(0f, 0.95f)] public float brakeStrength = 0.75f;
        [Tooltip("Wear per distance = speed to the power of this (1.5: 150% speed wears 1.8x as fast, 75% speed only 0.65x). Rests grow with the square of the wear.")]
        [Range(0f, 4f)] public float speedWearExponent = 1.5f;
        [Tooltip("Above this speed the engine gets hot (1.25 = the upper half of the way to 150%).")]
        [Min(1f)] public float hotAboveSpeed = 1.25f;
        [Tooltip("Minutes of driving at the fastest speed until the train breaks down; a bit slower takes longer. 0 = trains never break down.")]
        [Min(0f)] public float minutesToBreakdown = 15f;
        [Tooltip("Minutes until a hot engine is cool again, once the speed lever is out of the red.")]
        [Min(0.1f)] public float minutesToCoolDown = 10f;
        [Tooltip("Seconds a broken-down train stands on the track before it drives back, empty, to the first station of its line.")]
        [Min(0f)] public float breakdownStopSeconds = 60f;
        [Tooltip("Below this speed passengers get bored and freight comes late (0.75 = 75% of the normal speed). Wear doesn't count, only the levers.")]
        [Range(0f, 1f)] public float slowBelowSpeed = 0.75f;
        [Tooltip("Minutes of going too slow before anybody minds: time for a picture.")]
        [Min(0f)] public float slowPatienceMinutes = 2f;
        [Tooltip("Minutes of going too slow until the losses below are complete.")]
        [Min(0f)] public float slowFullMinutes = 12f;
        [Tooltip("Bored passengers pay this much less.")]
        [Range(0f, 1f)] public float boredFareLoss = 0.3f;
        [Tooltip("And this share of them doesn't come any more.")]
        [Range(0f, 1f)] public float boredPassengerLoss = 0.4f;
        [Tooltip("Ordinary freight loses this much of its value when it comes late.")]
        [Range(0f, 1f)] public float lateFreightLoss = 0.1f;
        [Tooltip("Delicate freight goes bad and loses this much.")]
        [Range(0f, 1f)] public float spoiledFreightLoss = 0.9f;
        [Tooltip("Freight for towns whose need for careful handling is at least this is delicate (ordinary town 0.5, all the way to Careful 2).")]
        [Min(0f)] public float delicateCareNeed = 1f;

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

        [Header("Standing orders (what towns ask for)")]
        [Tooltip("The services, which wagons provide them and what towns pay for them. Data/TownServices.asset. Empty = no standing orders.")]
        public TownServicesDef townServices;

        [Header("Random occurrences (decisions in a pop-up)")]
        [Tooltip("How often they come up and how the kinds are mixed. Data/OccurrenceSettings.asset. Empty = none.")]
        public OccurrenceSettingsDef occurrences;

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
        [Tooltip("Extra cargo weight ratio allowed above normal capacity for items from travel events (0.10 = +10% overload; anything beyond this throws out equal-weight deliveries).")]
        [Range(0f, 0.25f)] public float overloadBufferRatio = 0.10f;
        [Tooltip("Bonus delivery payout multiplier when a destination station explicitly demands that resource.")]
        [Range(1f, 2f)] public float demandedDeliveryBonus = 1.25f;
        [Tooltip("How much a town that leans to Crowds fills trains (0.5 = +50% at full Crowds). A train is full at 1: passenger demand × this × how busy the town is. Max Capacity wagons earn by it.")]
        [Range(0f, 1f)] public float crowdsFillTrains = 0.5f;
        [Tooltip("Several Dining Salons on one train: the best one counts fully, each further one this much of the one before (0.5 = 100%, 50%, 25% …; 1 = they all count fully). Also for the First class standing order. The wagon's text says 'half as much'.")]
        [Range(0f, 1f)] public float furtherSalonFactor = 0.5f;
        [Tooltip("Seconds of active train travel between random travel event prompts.")]
        [Min(8f)] public float travelEventIntervalSeconds = 28f;
        [Tooltip("Seconds a travel event prompt stays open before safely auto-resolving Choice B.")]
        [Min(8f)] public float travelEventExpirySeconds = 35f;
        [Tooltip("Seconds of travel (per running train, live or offline) per passive salvage roll: +1 upgrade material into Universal Storage. The main source of materials, next to travel events and contracts.")]
        [FormerlySerializedAs("offlineSecondsPerSalvageRoll")]
        [Min(10f)] public float salvageTravelSecondsPerRoll = 60f;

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
