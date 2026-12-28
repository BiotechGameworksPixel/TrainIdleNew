using System;
using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;

namespace TrainIdle.Game
{
    [Serializable]
    public class WagonState
    {
        public string defId;
        public int level;
        /// <summary>Crafting wagons: distance travelled toward the next conversion.</summary>
        public double workProgress;
    }

    /// <summary>Persisted state of one train (composition, route, motion, and maintenance).</summary>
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
        public float legSpeedFactor = 1f;

        // Wear & Maintenance (trains never break down: wear only slows them, down to the Condition Floor)
        public double condition = 1d;
        public bool autoRepair;
        public double overhaulDistanceRemaining;
        public BigNumber lifetimeMaintenanceSpent;

        // Cargo Hold & Station Transfer Rules
        public List<ResourceStack> cargo = new List<ResourceStack>();
        public bool autoStoreMaterialsAtStop;
        public bool storeMaterialsNextStop;

        // Stats
        public double odometer;
        public BigNumber lifetimeEarnings;
        public BigNumber lastTripIncome;
        public int tripsCompleted;
    }

    public readonly struct SetWallStatus
    {
        public readonly TrainSetDef Set;
        public readonly int UpgradeLimit;
        public readonly bool IsLocomotiveAtCap;
        public readonly int WagonsAtCap;
        public readonly int TotalWagons;
        public readonly string Message;

        public bool IsAnyPartAtCap => IsLocomotiveAtCap || WagonsAtCap > 0;
        public bool IsEntireTrainAtCap => IsLocomotiveAtCap && WagonsAtCap >= TotalWagons;

        public SetWallStatus(TrainSetDef set, int limit, bool locoAtCap, int wagonsAtCap, int totalWagons, string message)
        {
            Set = set;
            UpgradeLimit = limit;
            IsLocomotiveAtCap = locoAtCap;
            WagonsAtCap = wagonsAtCap;
            TotalWagons = totalWagons;
            Message = message;
        }
    }

    /// <summary>A crafting wagon finished conversions (output already in Universal Storage).</summary>
    public readonly struct WagonWorkDone
    {
        public readonly int TrainId;
        public readonly string ResourceId;
        public readonly long Amount;

        public WagonWorkDone(int trainId, string resourceId, long amount)
        {
            TrainId = trainId;
            ResourceId = resourceId;
            Amount = amount;
        }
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


    public readonly struct TrainRepaired
    {
        public readonly int TrainId;
        public readonly BigNumber Cost;
        public readonly bool WasOverhaul;
        public readonly bool WasAuto;

        public TrainRepaired(int trainId, BigNumber cost, bool wasOverhaul, bool wasAuto)
        {
            TrainId = trainId;
            Cost = cost;
            WasOverhaul = wasOverhaul;
            WasAuto = wasAuto;
        }
    }

    /// <summary>Composition, maintenance, route or train list changed (UI should rebuild).</summary>
    /// <summary>The HUD's current train changed (strip, map and train panels follow it).</summary>
    public readonly struct SelectedTrainChanged
    {
        public readonly int TrainId;
        public SelectedTrainChanged(int trainId) { TrainId = trainId; }
    }

    /// <summary>A new train line started (a locomotive was crafted).</summary>
    public readonly struct TrainCreated
    {
        public readonly int TrainId;
        public TrainCreated(int trainId) { TrainId = trainId; }
    }

    /// <summary>A line got a new locomotive (old one traded in; wagons that no longer fit were sold).</summary>
    public readonly struct TrainLocomotiveReplaced
    {
        public readonly int TrainId;
        public readonly string OldLocomotiveId;
        public readonly string NewLocomotiveId;
        public TrainLocomotiveReplaced(int trainId, string oldId, string newId) { TrainId = trainId; OldLocomotiveId = oldId; NewLocomotiveId = newId; }
    }

    /// <summary>A train line was retired (sold).</summary>
    public readonly struct TrainRetired
    {
        public readonly int TrainId;
        public TrainRetired(int trainId) { TrainId = trainId; }
    }

    public readonly struct FleetChanged
    {
        public readonly int TrainId;
        public FleetChanged(int trainId) { TrainId = trainId; }
    }

    public readonly struct ResourceDelivered
    {
        public readonly int TrainId;
        public readonly string StationId;
        public readonly string ResourceId;
        public readonly long Amount;
        public readonly double Weight;

        public ResourceDelivered(int trainId, string stationId, string resourceId, long amount, double weight)
        {
            TrainId = trainId;
            StationId = stationId;
            ResourceId = resourceId;
            Amount = amount;
            Weight = weight;
        }
    }

    public readonly struct PassengersTransported
    {
        public readonly int TrainId;
        public readonly string StationId;
        public readonly int Count;

        public PassengersTransported(int trainId, string stationId, int count)
        {
            TrainId = trainId;
            StationId = stationId;
            Count = count;
        }
    }

    public readonly struct TrainPartUpgraded
    {
        public readonly int TrainId;
        public readonly bool IsLocomotive;
        public readonly int NewLevel;

        public TrainPartUpgraded(int trainId, bool isLocomotive, int newLevel)
        {
            TrainId = trainId;
            IsLocomotive = isLocomotive;
            NewLevel = newLevel;
        }
    }
}
