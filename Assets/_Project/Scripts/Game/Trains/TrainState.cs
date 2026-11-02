using System;
using System.Collections.Generic;
using TrainIdle.Core;

namespace TrainIdle.Game
{
    [Serializable]
    public class WagonState
    {
        public string defId;
        public int level;
    }

    /// <summary>Persisted state of one train (composition + where it is on its route).</summary>
    [Serializable]
    public class TrainState
    {
        public int id;
        public string name;
        public string locomotiveId;
        public int locomotiveLevel;
        public List<WagonState> wagons = new List<WagonState>();
        public RouteData route = new RouteData();

        // Motion
        public int stopIndex;
        public int nextStopIndex;
        public int direction = 1;
        public bool docked = true;
        public double dockRemaining;
        public double segmentTime;

        // Stats
        public double odometer;
        public BigNumber lifetimeEarnings;
        public BigNumber lastTripIncome;
        public int tripsCompleted;
    }

    public readonly struct TrainArrived
    {
        public readonly int TrainId;
        public readonly string StationId;
        public readonly BigNumber Income;

        public TrainArrived(int trainId, string stationId, BigNumber income)
        {
            TrainId = trainId;
            StationId = stationId;
            Income = income;
        }
    }

    public readonly struct TrainDeparted
    {
        public readonly int TrainId;
        public readonly string FromStationId;
        public readonly string ToStationId;

        public TrainDeparted(int trainId, string from, string to)
        {
            TrainId = trainId;
            FromStationId = from;
            ToStationId = to;
        }
    }

    /// <summary>Composition, route or train list changed (UI should rebuild).</summary>
    public readonly struct FleetChanged
    {
        public readonly int TrainId;
        public FleetChanged(int trainId) { TrainId = trainId; }
    }
}
