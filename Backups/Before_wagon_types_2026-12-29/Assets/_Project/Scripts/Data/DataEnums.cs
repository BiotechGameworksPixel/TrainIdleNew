using System;

namespace TrainIdle.Data
{
    [Flags]
    public enum Biome
    {
        None = 0,
        Temperate = 1 << 0,
        Cold = 1 << 1,
        Hot = 1 << 2,
        Mountain = 1 << 3,
        Coastal = 1 << 4,
        All = ~0
    }

    public enum ResourceCategory
    {
        /// <summary>Steel, gears, ... consumed by crafting and upgrades.</summary>
        UpgradeMaterial,

        /// <summary>Goods carried between stations; the amount carried defines income.</summary>
        Delivery
    }

    public enum WagonCategory { Passenger, Cargo, Special }

    public enum WagonKind
    {
        Standard,

        // Passenger
        Coach,        // more passengers, lower comfort
        Luxury,       // fewer passengers, higher comfort
        Sleeper,      // longer rides pay more
        DiningSalon,  // no capacity upgrade, multiplies money per passenger
        Tourist,      // more money on scenic routes

        // Cargo
        HeavyFlatbed, // carries more, slows the locomotive
        LiquidTanker, // future region development resources
        Vault,        // carries more valuable goods

        // Special
        Caboose,      // more player XP
        Crafting,     // transforms resources using the train's momentum

        // Cargo (appended: kinds are saved by number)
        CarefulVan    // little room, high Care: delicate goods for Artisan towns, Upscale cities, Resorts
    }

    public enum LocomotiveRole
    {
        Standard,
        HeavyHauler,    // more cargo, fewer passenger wagons
        Express,        // less of each, much faster
        LongRunner,     // faster on long rides without stopping
        RapidTransit,   // faster acceleration, little stop penalty
        SelfSustaining  // less maintenance, lower cargo capacity
    }

    public enum StatType
    {
        Speed,
        Acceleration,
        WagonSlots,
        PassengerCapacity,
        Comfort,
        CargoWeightCapacity,
        MoneyMultiplier,
        PassiveIncome,
        PlayerXp,
        MaintenanceRate,
        WelfareRate,
        /// <summary>How long a train stands at a station (x0.9 = 10% shorter).</summary>
        StopPenalty,
        // Phase 5 (append only: values are serialized by index)
        PassengerSlots,
        CargoSlots,
        ConditionFloor,
        /// <summary>How long a locomotive rests at the end of its line (x0.9 = 10% shorter).</summary>
        RestTime
    }

    public enum ModifierOp
    {
        /// <summary>Flat addition.</summary>
        Add,

        /// <summary>Multiplier applied after additions (1.1 = +10%).</summary>
        Multiply
    }

    public enum ObjectiveType
    {
        DeliverResource,
        TransportPassengers,
        UpgradeAnyTrain,
        ReachWelfareLevel,
        ReachManagerLevel,
        CraftLocomotive,
        GatherResource
    }
}
