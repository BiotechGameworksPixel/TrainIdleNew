using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>What a town can ask for (its standing orders). Append only: saved by number on the StationDef.</summary>
    public enum TownService
    {
        None = 0,
        CommuterRuns = 1,
        NightTrains = 2,
        Sightseeing = 3,
        FirstClass = 4,
        BulkFreight = 5,
        MixedGoods = 6,
        Liquids = 7,
        Valuables = 8,
        FragileGoods = 9,
    }

    /// <summary>One service: which wagons provide it, and when.</summary>
    [Serializable]
    public class TownServiceInfo
    {
        public TownService service;
        public string displayName;
        [TextArea(1, 2)] public string description;
        [Tooltip("On: part of the passenger fares. Off: part of the freight money.")]
        public bool passengers = true;
        [Tooltip("Wagon kinds that provide it. The bonus counts for their share of the train's seats / freight room.")]
        public List<WagonKind> kinds = new List<WagonKind>();
        [Tooltip("Kinds with hardly any seats of their own (Dining Salon): every such wagon covers this share of the train instead.")]
        public List<WagonKind> perWagonKinds = new List<WagonKind>();
        [Range(0f, 1f)] public float sharePerWagon = 0.25f;
        [Tooltip("Only on legs at least this long (0 = any).")]
        [Min(0f)] public float minLegLength;
        [Tooltip("1 = the usual bonus. More for services that are harder to provide.")]
        [Min(0f)] public float bonusFactor = 1f;
        [Tooltip("The bonus grows with the trip from one stop to the next: x1 up to the first length, the full factor from the second.")]
        public Vector2 longTrip = new Vector2(5000f, 12000f);
        [Tooltip("What the bonus is multiplied by on a long trip (1 = the length doesn't matter).")]
        [Min(1f)] public float longTripFactor = 1f;

        /// <summary>1 on short trips, up to the long trip factor.</summary>
        public float TripFactor(float length) => Mathf.Lerp(1f, Mathf.Max(1f, longTripFactor), Mathf.InverseLerp(longTrip.x, longTrip.y, length));
    }

    /// <summary>
    /// Standing orders: towns ask for services (StationDef ▸ Services) and pay a bonus on the part of a train's load that
    /// provides them. The bonus grows with the town level. Referenced by GameBalance.
    /// </summary>
    [CreateAssetMenu(menuName = "TrainIdle/Town Services", fileName = "TownServices")]
    public class TownServicesDef : ScriptableObject
    {
        [Tooltip("Bonus at town level 0 (0.15 = +15%).")]
        [Min(0f)] public float baseBonus = 0.15f;
        [Tooltip("Added per town level (0.015 = +1.5%).")]
        [Min(0f)] public float bonusPerTownLevel = 0.015f;
        [Tooltip("Town level from which a town's second service counts.")]
        [Min(0)] public int secondServiceLevel = 3;
        [Tooltip("Services with a long trip factor: freight traffic a town gives the full bonus for (one line brings up to 1 to each end). More of it shares the bonus.")]
        [Min(0.1f)] public float specialOrders = 0.5f;
        public List<TownServiceInfo> services = new List<TownServiceInfo>();

        public TownServiceInfo Find(TownService service)
        {
            foreach (TownServiceInfo i in services)
                if (i != null && i.service == service) return i;
            return null;
        }

        /// <summary>Extra pay for a load that provides the service completely.</summary>
        public float BonusAt(TownServiceInfo info, int townLevel) =>
            info == null ? 0f : (baseBonus + bonusPerTownLevel * Mathf.Max(0, townLevel)) * info.bonusFactor;
    }
}
