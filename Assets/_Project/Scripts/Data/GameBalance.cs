using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>Global tuning numbers. One asset, referenced by the GameBootstrap.</summary>
    [CreateAssetMenu(menuName = "TrainIdle/Game Balance", fileName = "GameBalance")]
    public class GameBalance : ScriptableObject
    {
        [Header("New Game")]
        public double startingMoney;
        public LocomotiveDef starterLocomotive;
        public List<WagonDef> starterWagons = new List<WagonDef>();
        public StationDef starterRouteFrom;
        public StationDef starterRouteTo;

        [Header("Income")]
        [Tooltip("Money per passenger per distance unit, multiplied by comfort.")]
        public double passengerFarePerUnit = 0.05d;
        [Tooltip("Money per cargo capacity per distance unit, multiplied by the delivery value.")]
        public double cargoRatePerUnit = 0.03d;
        [Tooltip("What cargo wagons carry until the inventory system (Phase 3) exists.")]
        public ResourceDef defaultDelivery;

        [Header("Trains")]
        [Min(0f)] public float dockSeconds = 4f;
        [Tooltip("+X max speed per locomotive level.")]
        public float speedPerLevel = 0.08f;
        [Tooltip("+X capacity / passive income per wagon level.")]
        public float capacityPerLevel = 0.15f;
        [Range(0f, 1f)] public float sellRefund = 0.5f;
        [Tooltip("Fallback upgrade cap for parts without a Train Set.")]
        [Min(1)] public int defaultUpgradeLimit = 10;

        [Header("Manager")]
        [Min(1)] public int maxTrains = 1;
    }
}
