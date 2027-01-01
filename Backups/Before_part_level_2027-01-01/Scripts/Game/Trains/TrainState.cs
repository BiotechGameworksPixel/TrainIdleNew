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
        /// <summary>Levels taken over from the locomotive before it: nobody paid for them, so they are never refunded.</summary>
        public int inheritedLevels;
        /// <summary>Levels of this locomotive that already counted once for a newer one (see FleetManager.Spares.cs).</summary>
        public int locomotiveHandedOn;
        public List<WagonState> wagons = new List<WagonState>();
        /// <summary>The stops it drives along right now: its line, or the way to the start of a new one (<see cref="toStart"/>).</summary>
        public RouteData route = new RouteData();

        // On the way to the first stop of a new line
        public bool toStart;
        /// <summary>The trip under way still carries the passengers and freight of the line before.</summary>
        public bool toStartLoaded;
        /// <summary>The line that begins when it gets there.</summary>
        public RouteData nextRoute = new RouteData();

        // Motion
        public int stopIndex;
        public int nextStopIndex;
        public int direction = 1;
        public bool docked = true;
        /// <summary>Seconds this stop still takes at the normal pace (FleetManager.Stops.cs). After the horn they pass faster.</summary>
        public double dockRemaining;
        /// <summary>Seconds of the whole stop, and how many of them pass until everybody is off and everything unloaded.</summary>
        public double dockTotal;
        public double dockUnload;
        /// <summary>The horn was blown: the stop (or the one just ahead) goes faster.</summary>
        public bool hurried;
        public double segmentTime;
        public float legSpeedFactor = 1f;

        // Driving by hand (FleetManager.Driving.cs)
        /// <summary>The console's speed lever: −1 slowest, 0 normal, 1 fastest.</summary>
        public float speedLever;
        /// <summary>The console's brake, 0..1. Not saved.</summary>
        [NonSerialized] public float brake;
        /// <summary>Speed it is driven at now, 1 = normal (0 in older saves: also normal).</summary>
        public float drive;
        /// <summary>0 = cool .. 1 = breaks down.</summary>
        public double engineHeat;
        /// <summary>Seconds of going too slow that the passengers remember.</summary>
        public double slowSeconds;
        /// <summary>Seconds this trip's freight went too slow.</summary>
        public double freightSlowSeconds;
        /// <summary>Broke down: empty and on its way back to the first stop, until it gets there.</summary>
        public bool brokenDown;
        /// <summary>Seconds it still stands on the track after breaking down.</summary>
        public double breakdownRemaining;

        // Wear & rest (wear alone never stops a train: it slows it, down to the Condition Floor, and at the ends of the line it rests)
        public double condition = 1d;
        /// <summary>Seconds of rest left (0 = not resting).</summary>
        public double restRemaining;
        public double restTotal;
        /// <summary>Condition it arrived with.</summary>
        public double restFrom;
        /// <summary>The horn already shortened this rest.</summary>
        public bool restHurried;
        /// <summary>Auto-Repair: shorter rests for a fee.</summary>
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

        /// <summary>For a sketch ("what would it earn?"): the train it stands for, so that one isn't counted twice. 0 = a real train.</summary>
        [NonSerialized] public int sketchOf;

        public bool IsResting => docked && restRemaining > 0d;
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

        /// <summary>1 = a full trip, less for very short ones (GameBalance ▸ Full Trip Length).</summary>
        public readonly float Share;

        public TrainArrived(int trainId, string stationId, BigNumber income, float share = 1f)
        {
            Share = share;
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

    /// <summary>A line got a new locomotive (the old one and wagons that no longer fit are spares now).</summary>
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

        /// <summary>1 = a full trip, less for very short ones.</summary>
        public readonly float Share;

        public ResourceDelivered(int trainId, string stationId, string resourceId, long amount, double weight, float share = 1f)
        {
            Share = share;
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
