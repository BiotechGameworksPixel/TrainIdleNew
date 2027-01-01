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
        CarefulVan,   // little room, high Care: delicate goods for Artisan towns, Upscale cities, Resorts

        // Appended for the builds (docs/BUILDS.md)
        Versatile,    // cargo: more than its capacity in exchange for speed, several kinds of goods at once
        Fullback,     // cargo: carries more when it carries only one kind of goods
        MaxCapacity   // passenger: earns more the fuller it is
    }

    public enum LocomotiveRole
    {
        Standard,
        HeavyHauler,    // more cargo, fewer passenger wagons
        Express,        // less of each, much faster
        LongRunner,     // faster on long rides without stopping
        RapidTransit,   // faster acceleration, little stop penalty
        SelfSustaining, // less maintenance, lower cargo capacity
        // Append only: roles are saved by number.
        Shortstack,     // carries much more when it pulls short wagons
        Fullride        // carries less, but is the only one that can pull long wagons
    }

    /// <summary>How long a wagon is: Shortstack locomotives like short ones, only Fullride can pull long ones. Append only.</summary>
    public enum WagonLength
    {
        Standard,
        Short,
        Long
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
        RestTime,
        // Builds (docs/BUILDS.md)
        /// <summary>Fares of the train (or of the wagon kinds a build rank names).</summary>
        PassengerPay,
        /// <summary>Freight money of the train (or of the wagon kinds a build rank names).</summary>
        CargoPay,
        /// <summary>What towns add for their standing orders (x1.2 = a fifth more bonus).</summary>
        ServicePay,
        /// <summary>Comfort Rider: pay of Luxury wagons.</summary>
        LuxuryPay,
        /// <summary>Eco Loco: price of building and upgrading this model (x0.8 = 20% cheaper).</summary>
        BuildPrice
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
        GatherResource,
        /// <summary>amount = tier of the best locomotive researched.</summary>
        ResearchLocomotiveTier,
        /// <summary>amount = build ranks taken.</summary>
        TakeBuildRanks,
        /// <summary>amount = sectors opened besides the first.</summary>
        OpenSectors
    }
}
