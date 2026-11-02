using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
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
        [Tooltip("+X max speed per locomotive level.")]
        public float speedPerLevel = 0.10f;
        [Tooltip("+X capacity / passive income per wagon level.")]
        public float capacityPerLevel = 0.16f;
        [Range(0f, 1f)] public float sellRefund = 0.5f;
        [Tooltip("Fallback upgrade cap for parts without a Train Set.")]
        [Min(1)] public int defaultUpgradeLimit = 6;

        [Header("Wear & Maintenance")]
        [Tooltip("Condition (0..1) lost per distance unit at 1.0 MaintenanceRate. 0 = disable wear.")]
        [Min(0f)] public float wearPerDistanceUnit = 0.00055f;
        [Tooltip("Additional wear multiplier per attached wagon (+0.06 = +6% wear per wagon).")]
        [Min(0f)] public float wagonWearPerSlot = 0.06f;
        [Tooltip("Below this condition [0..1], train speed starts tapering down.")]
        [Range(0.05f, 0.95f)] public float wornThreshold = 0.50f;
        [Tooltip("Minimum speed multiplier right before 0% breakdown.")]
        [Range(0.1f, 1f)] public float wornMinSpeedFactor = 0.55f;
        [Tooltip("Flat base fee for a full 0→100% repair.")]
        public double baseRepairFee = 12d;
        [Tooltip("Fraction of the train's total invested money charged for a full 0→100% repair.")]
        [Range(0f, 1f)] public float repairCostPerInvestedMoney = 0.12f;
        [Tooltip("Cost multiplier when repairing AFTER a 0% breakdown (proactive repair avoids this).")]
        [Min(1f)] public float emergencyRepairMultiplier = 1.35f;
        [Tooltip("Cost multiplier for scheduled Station Auto-Repair.")]
        [Range(0.5f, 1.5f)] public float autoRepairCostMultiplier = 0.90f;
        [Tooltip("Cost multiplier (relative to a full repair) for a Station Check-Up / Overhaul.")]
        [Min(1f)] public float overhaulCostMultiplier = 1.55f;
        [Tooltip("Distance units for which a Check-Up Overhaul buff lasts.")]
        [Min(0f)] public float overhaulBuffDistance = 600f;
        [Tooltip("Bonus speed multiplier while Check-Up Overhaul is active (+0.12 = +12% speed).")]
        [Range(0f, 1f)] public float overhaulSpeedBonus = 0.12f;
        [Tooltip("Wear rate multiplier while Check-Up Overhaul is active (0.5 = half wear).")]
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
        [Tooltip("Offline seconds per automatic salvage material roll into Universal Storage.")]
        [Min(30f)] public float offlineSecondsPerSalvageRoll = 120f;
        [Tooltip("Maximum offline salvage rolls awarded in a single offline return.")]
        [Min(0)] public int maxOfflineSalvageRolls = 20;

        [Header("Manager")]
        [Min(1)] public int maxTrains = 1;
    }
}
