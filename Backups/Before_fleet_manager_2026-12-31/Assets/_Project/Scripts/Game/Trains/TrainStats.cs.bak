using System.Collections.Generic;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>Derived numbers of a train, recomputed whenever its composition or levels change.</summary>
    public partial struct TrainStats
    {
        public float MaxSpeed;
        public float Acceleration;
        public int WagonSlots;
        /// <summary>True when the locomotive has separate passenger / cargo slots (Phase 5 rule).</summary>
        public bool UsesCategorySlots;
        public int PassengerSlots;
        public int CargoSlots;
        public float PassengerCapacity;
        public float Comfort;
        public float CargoCapacity;
        /// <summary>Tonne-weighted Care of the cargo wagons (1 = plain boxcars; 0 without cargo wagons).</summary>
        public float CargoCare;
        public double PassiveIncomePerSecond;
        public float MoneyMultiplier;
        public float MaintenanceRate;
        public float WelfareRateMultiplier;
        /// <summary>Lowest condition (0.3-0.6) the train can wear down to. Comes from the locomotive.</summary>
        public float ConditionFloor;
        /// <summary>Seconds of rest after arriving at 40% condition (FleetManager.GetRestSeconds).</summary>
        public float RestSeconds;
        /// <summary>Seconds a full unloading and loading takes at a station (StopTime is in it already).</summary>
        public float LoadSeconds;
        /// <summary>How long its stops are, 1 = normal (Rapid Transit less, upgrades change it).</summary>
        public float StopTime;

        // ---- Phase 7 wagon effects (see WagonEffect). Seat / cargo shares are fractions of the train's total.
        /// <summary>Dining: + on every passenger fare.</summary>
        public float FareBonus;
        /// <summary>Sleeper: + on fares for a leg of <see cref="LongRideThreshold"/>, growing with longer legs, weighted by the sleepers' seat share.</summary>
        public float LongRideBonus;
        public float LongRideThreshold;
        /// <summary>Comfort Rider locomotives: + on every fare, weighted by the Luxury wagons' share of the fares.</summary>
        public float LuxuryPayBonus;
        /// <summary>Tourist: + on fares for scenic legs, weighted by seat share.</summary>
        public float ScenicFareBonus;
        /// <summary>Vault: + on cargo money per destination town level, weighted by cargo share.</summary>
        public float TownValueBonus;
        /// <summary>Tanker: + town growth from this train's deliveries, weighted by cargo share.</summary>
        public float DevelopmentBonus;
        /// <summary>Caboose: + Conductor XP per trip.</summary>
        public float ManagerXpBonus;
        /// <summary>Max Capacity: + on fares of a full train, weighted by seat share.</summary>
        public float FullTrainBonus;
        /// <summary>Luxury: + on fares × the line's luxury (FleetManager.GetLineLuxury), weighted by seat share.</summary>
        public float LuxuryLineBonus;
        /// <summary>Fullback: the part of <see cref="CargoCapacity"/> that is only there while the hold has one kind of goods.</summary>
        public float SingleGoodsCargo;
        /// <summary>Versatile: normal room of these wagons (part of <see cref="CargoCapacity"/>).</summary>
        public float VersatileCargo;
        /// <summary>Versatile: room over their capacity (part of <see cref="CargoCapacity"/>).</summary>
        public float OverloadCargo;
        /// <summary>True when a wagon converts materials while travelling.</summary>
        public bool HasConverters;

        /// <summary>Multiplier on passenger money for one leg.</summary>
        /// <param name="fullness">How full the train is, 0..1 (FleetManager.GetFullness).</param>
        /// <param name="lineLuxury">How luxurious the towns of its line are, 0 = ordinary (FleetManager.GetLineLuxury).</param>
        public float PassengerFareMultiplier(float trackLength, bool scenic, float fullness = 1f, float lineLuxury = 0f)
        {
            float m = 1f + FareBonus + LuxuryPayBonus;
            if (LongRideBonus > 0f && trackLength >= LongRideThreshold) m += LongRideBonus * (LongRideThreshold > 0f ? trackLength / LongRideThreshold : 1f);
            if (scenic) m += ScenicFareBonus;
            m += FullTrainBonus * Mathf.Clamp01(fullness) + LuxuryLineBonus * Mathf.Max(0f, lineLuxury);
            return m;
        }

        /// <summary>Multiplier on cargo money delivered to a town of this level.</summary>
        public float CargoValueMultiplier(int townLevel) => 1f + TownValueBonus * Mathf.Max(0, townLevel);

        public static TrainStats Calculate(LocomotiveDef loco, int locoLevel,
            IReadOnlyList<WagonDef> wagons, IReadOnlyList<WagonState> wagonStates, GameBalance balance)
            => Calculate(loco, locoLevel, wagons, wagonStates, balance, null, null);

        /// <param name="techModifiers">Researched upgrade effects of a model's tech slot; null = no tech tree.
        /// Locomotive upgrades apply train-wide. Wagon upgrades on Seats, Comfort, Cargo and Passive Income apply to
        /// each copy of that wagon model; their other stats apply once per train.</param>
        public static TrainStats Calculate(LocomotiveDef loco, int locoLevel,
            IReadOnlyList<WagonDef> wagons, IReadOnlyList<WagonState> wagonStates, GameBalance balance,
            System.Func<GameDefinition, IReadOnlyList<StatModifier>> techModifiers, IReadOnlyList<BuildEffect> build = null)
        {
            TrainStats s = default;
            s.MoneyMultiplier = 1f;
            s.MaintenanceRate = 1f;
            s.WelfareRateMultiplier = 1f;
            s.ConditionFloor = 0.4f;
            s.StopTime = 1f;
            if (loco == null) return s;
            s.ConditionFloor = loco.ConditionFloor;

            float speedPerLevel = balance != null ? balance.speedPerLevel : 0.08f;
            float capPerLevel = balance != null ? balance.capacityPerLevel : 0.15f;
            float wagonWearPerSlot = balance != null ? balance.wagonWearPerSlot : 0.06f;

            s.MaxSpeed = loco.BaseSpeed * (1f + speedPerLevel * locoLevel);
            s.Acceleration = loco.Acceleration;
            // Levels make a locomotive faster; its rests get shorter in step, so they stay the same share of the day.
            float restMinutes = loco.RestMinutes > 0f ? loco.RestMinutes : (balance != null ? balance.restMinutes : 20f);
            s.RestSeconds = restMinutes * 60f / (1f + speedPerLevel * locoLevel);
            s.WagonSlots = loco.WagonSlots;

            ModifierTotals mods = new ModifierTotals();
            mods.AddAll(loco.Modifiers);
            if (techModifiers != null) mods.AddAll(techModifiers(loco));
            AddBuild(mods, build, loco.Role);
            float[] kindSeats = new float[KindCount], kindCargo = new float[KindCount];
            int[] kindWagons = new int[KindCount];
            HashSet<WagonDef> trainWideApplied = new HashSet<WagonDef>();

            float comfortWeighted = 0f;
            float careWeighted = 0f;
            float luxuryFares = 0f;
            int activeWagons = 0, passengerWagons = 0, cargoWagons = 0;
            float longRideSeats = 0f, scenicSeats = 0f, vaultCargo = 0f, devCargo = 0f, fullSeats = 0f, luxurySeats = 0f;
            float rawSeats = 0f, rawCargo = 0f;
            float longThreshold = float.MaxValue;
            List<float> dining = null;
            for (int i = 0; i < wagons.Count; i++)
            {
                WagonDef w = wagons[i];
                if (w == null) continue;
                activeWagons++;
                float levelMul = w.FixedCapacity ? 1f : 1f + capPerLevel * wagonStates[i].level;
                float wagonSeats = 0f, wagonCargo = 0f;

                // Per-wagon tech effects (upgrades researched inside this wagon model's slot).
                ModifierTotals wagonMods = null;
                if (techModifiers != null)
                {
                    IReadOnlyList<StatModifier> tm = techModifiers(w);
                    if (tm != null && tm.Count > 0)
                    {
                        wagonMods = new ModifierTotals();
                        List<StatModifier> trainWide = new List<StatModifier>();
                        foreach (StatModifier m in tm)
                        {
                            if (IsPerWagonStat(m.stat)) wagonMods.Add(m);
                            else trainWide.Add(m);
                        }
                        if (trainWide.Count > 0 && trainWideApplied.Add(w)) mods.AddAll(trainWide);
                    }
                }

                switch (w.Category)
                {
                    case WagonCategory.Passenger:
                        passengerWagons++;
                        float cap = w.Capacity * levelMul * loco.WagonCapacity(w.Length);
                        float comfort = w.Comfort;
                        if (wagonMods != null)
                        {
                            cap = wagonMods.Apply(StatType.PassengerCapacity, cap);
                            comfort = wagonMods.Apply(StatType.Comfort, comfort);
                        }
                        s.PassengerCapacity += cap;
                        comfortWeighted += cap * comfort;
                        if (w.Kind == WagonKind.Luxury) luxuryFares += cap * comfort;
                        wagonSeats = cap;
                        break;
                    case WagonCategory.Cargo:
                        cargoWagons++;
                        float cargo = w.Capacity * levelMul * loco.WagonCapacity(w.Length);
                        if (wagonMods != null) cargo = wagonMods.Apply(StatType.CargoWeightCapacity, cargo);
                        s.CargoCapacity += cargo;
                        careWeighted += cargo * w.Care;
                        wagonCargo = cargo;
                        break;
                }
                rawSeats += wagonSeats;
                rawCargo += wagonCargo;
                kindSeats[(int)w.Kind] += wagonSeats;
                kindCargo[(int)w.Kind] += wagonCargo;
                kindWagons[(int)w.Kind]++;
                float wagonExtra = 0f;

                if (w.HasEffects)
                {
                    int lv = wagonStates[i].level;
                    foreach (WagonEffect e in w.Effects)
                    {
                        if (e == null) continue;
                        float v = e.ValueAt(lv);
                        switch (e.type)
                        {
                            case WagonEffectType.PassengerIncome: (dining ?? (dining = new List<float>())).Add(v); break;
                            case WagonEffectType.LongRideFare:
                                longRideSeats += wagonSeats * v;
                                if (wagonSeats > 0f) longThreshold = Mathf.Min(longThreshold, Mathf.Max(0f, e.threshold));
                                break;
                            case WagonEffectType.ScenicFare: scenicSeats += wagonSeats * v; break;
                            case WagonEffectType.TownValueCargo: vaultCargo += wagonCargo * v; break;
                            case WagonEffectType.DevelopmentBoost: devCargo += wagonCargo * v; break;
                            case WagonEffectType.ManagerXp: s.ManagerXpBonus += v; break;
                            case WagonEffectType.FullTrainFare: fullSeats += wagonSeats * v; break;
                            case WagonEffectType.LuxuryLineFare: luxurySeats += wagonSeats * v; break;
                            case WagonEffectType.SingleGoodsCapacity:
                                s.SingleGoodsCargo += wagonCargo * v;
                                wagonExtra += wagonCargo * v;
                                break;
                            case WagonEffectType.Overload:
                                s.VersatileCargo += wagonCargo;
                                s.OverloadCargo += wagonCargo * v;
                                wagonExtra += wagonCargo * v;
                                break;
                            case WagonEffectType.ConvertMaterial: if (e.IsValidConversion) s.HasConverters = true; break;
                        }
                    }
                }

                // Extra room counts like the wagon's own for Care and for the shares of vaults and tankers.
                s.CargoCapacity += wagonExtra;
                careWeighted += wagonExtra * w.Care;
                rawCargo += wagonExtra;

                double passive = w.PassiveIncome * (1f + capPerLevel * wagonStates[i].level);
                if (wagonMods != null) passive = wagonMods.Apply(StatType.PassiveIncome, (float)passive);
                s.PassiveIncomePerSecond += passive;
                mods.AddAll(w.Modifiers);
            }

            // Best salon first, so the order of the wagons doesn't matter; each further one adds less.
            s.repeatFactor = balance != null ? Mathf.Clamp01(balance.furtherSalonFactor) : 0.5f;
            if (dining != null)
            {
                dining.Sort((a, b) => b.CompareTo(a));
                float part = 1f;
                foreach (float bonus in dining) { s.FareBonus += bonus * part; part *= s.repeatFactor; }
            }

            s.Comfort = s.PassengerCapacity > 0f ? comfortWeighted / s.PassengerCapacity : 0f;
            s.CargoCare = s.CargoCapacity > 0f ? careWeighted / s.CargoCapacity : 0f;
            if (rawSeats > 0f)
            {
                s.LongRideBonus = longRideSeats / rawSeats;
                s.ScenicFareBonus = scenicSeats / rawSeats;
                s.FullTrainBonus = fullSeats / rawSeats;
                s.LuxuryLineBonus = luxurySeats / rawSeats;
            }
            if (rawCargo > 0f)
            {
                s.TownValueBonus = vaultCargo / rawCargo;
                s.DevelopmentBonus = devCargo / rawCargo;
            }
            // Comfort Rider: counts for the share of the fares that Luxury wagons bring in.
            if (comfortWeighted > 0f) s.LuxuryPayBonus = (mods.Apply(StatType.LuxuryPay, 1f) - 1f) * luxuryFares / comfortWeighted;
            s.SetBuildPay(mods, build, loco.Role, kindSeats, kindCargo, kindWagons, rawSeats, rawCargo);
            s.LongRideThreshold = s.LongRideBonus > 0f ? longThreshold : 0f;
            s.MaintenanceRate = loco.MaintenanceRate * (1f + wagonWearPerSlot * activeWagons);

            // Self-Sustaining role inherently halves wear if the asset left maintenanceRate at default 1.0
            if (loco.Role == LocomotiveRole.SelfSustaining && Mathf.Approximately(loco.MaintenanceRate, 1f))
                s.MaintenanceRate *= 0.5f;

            s.MaxSpeed = mods.Apply(StatType.Speed, s.MaxSpeed);
            s.Acceleration = mods.Apply(StatType.Acceleration, s.Acceleration);
            s.UsesCategorySlots = loco.UsesCategorySlots;
            if (s.UsesCategorySlots)
            {
                s.PassengerSlots = Mathf.Max(0, Mathf.RoundToInt(mods.Apply(StatType.PassengerSlots, loco.PassengerSlots)));
                s.CargoSlots = Mathf.Max(0, Mathf.RoundToInt(mods.Apply(StatType.CargoSlots, loco.CargoSlots)));
                s.WagonSlots = s.PassengerSlots + s.CargoSlots;
            }
            else
            {
                s.WagonSlots = Mathf.Max(0, Mathf.RoundToInt(mods.Apply(StatType.WagonSlots, s.WagonSlots)));
                s.PassengerSlots = s.WagonSlots;
                s.CargoSlots = s.WagonSlots;
            }
            s.ConditionFloor = Mathf.Clamp(mods.Apply(StatType.ConditionFloor, s.ConditionFloor), 0.2f, 0.8f);
            s.RestSeconds = Mathf.Max(0f, mods.Apply(StatType.RestTime, s.RestSeconds));
            s.PassengerCapacity = mods.Apply(StatType.PassengerCapacity, s.PassengerCapacity);
            s.Comfort = mods.Apply(StatType.Comfort, s.Comfort);
            float cargoBefore = s.CargoCapacity;
            s.CargoCapacity = mods.Apply(StatType.CargoWeightCapacity, s.CargoCapacity);
            float cargoScale = cargoBefore > 0f ? s.CargoCapacity / cargoBefore : 1f;
            s.SingleGoodsCargo *= cargoScale;
            s.VersatileCargo *= cargoScale;
            s.OverloadCargo *= cargoScale;
            s.MoneyMultiplier = mods.Apply(StatType.MoneyMultiplier, s.MoneyMultiplier);
            s.PassiveIncomePerSecond = mods.Apply(StatType.PassiveIncome, (float)s.PassiveIncomePerSecond);
            s.MaintenanceRate = Mathf.Max(0f, mods.Apply(StatType.MaintenanceRate, s.MaintenanceRate));
            s.WelfareRateMultiplier = Mathf.Max(0f, mods.Apply(StatType.WelfareRate, s.WelfareRateMultiplier));

            float stopTime = loco.StopTime > 0f ? loco.StopTime : loco.Role == LocomotiveRole.RapidTransit && balance != null ? balance.rapidTransitStopTime : 1f;
            s.StopTime = Mathf.Max(0f, mods.Apply(StatType.StopPenalty, stopTime));
            if (balance != null && passengerWagons + cargoWagons > 0 && s.MaxSpeed > 0f)
                s.LoadSeconds = (balance.loadSeconds + balance.loadSecondsPerPassengerWagon * passengerWagons + balance.loadSecondsPerCargoWagon * cargoWagons)
                                * balance.loadReferenceSpeed / s.MaxSpeed * s.StopTime;
            return s;
        }

        private static bool IsPerWagonStat(StatType stat) =>
            stat == StatType.PassengerCapacity || stat == StatType.Comfort ||
            stat == StatType.CargoWeightCapacity || stat == StatType.PassiveIncome;

        /// <summary>Sums Add modifiers and multiplies Multiply modifiers per stat: (base + add) * mul.</summary>
        private sealed class ModifierTotals
        {
            private readonly Dictionary<StatType, float> add = new Dictionary<StatType, float>();
            private readonly Dictionary<StatType, float> mul = new Dictionary<StatType, float>();

            public void AddAll(IReadOnlyList<StatModifier> modifiers)
            {
                if (modifiers == null) return;
                foreach (StatModifier m in modifiers) Add(m);
            }

            public void Add(StatModifier m)
            {
                if (m.appliesToResource != null) return;
                if (m.op == ModifierOp.Add)
                    add[m.stat] = (add.TryGetValue(m.stat, out float a) ? a : 0f) + m.value;
                else
                    mul[m.stat] = (mul.TryGetValue(m.stat, out float x) ? x : 1f) * m.value;
            }

            public float Apply(StatType stat, float value)
            {
                if (add.TryGetValue(stat, out float a)) value += a;
                if (mul.TryGetValue(stat, out float x)) value *= x;
                return value;
            }
        }
    }
}
