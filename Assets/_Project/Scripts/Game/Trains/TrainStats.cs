using System.Collections.Generic;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>Derived numbers of a train, recomputed whenever its composition or levels change.</summary>
    public struct TrainStats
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
        public double PassiveIncomePerSecond;
        public float MoneyMultiplier;
        public float MaintenanceRate;
        public float WelfareRateMultiplier;
        /// <summary>Lowest condition (0.3-0.6) the train can wear down to. Comes from the locomotive.</summary>
        public float ConditionFloor;

        public static TrainStats Calculate(LocomotiveDef loco, int locoLevel,
            IReadOnlyList<WagonDef> wagons, IReadOnlyList<WagonState> wagonStates, GameBalance balance)
            => Calculate(loco, locoLevel, wagons, wagonStates, balance, null);

        /// <param name="techModifiers">Researched tech effects for (set, branch); null = no tech tree.
        /// Locomotive-branch effects apply train-wide. Passenger / Cargo effects on Seats, Comfort, Cargo and
        /// Passive Income apply to each wagon of that set and category; their other stats apply once per train.</param>
        public static TrainStats Calculate(LocomotiveDef loco, int locoLevel,
            IReadOnlyList<WagonDef> wagons, IReadOnlyList<WagonState> wagonStates, GameBalance balance,
            System.Func<TrainSetDef, TechBranch, IReadOnlyList<StatModifier>> techModifiers)
        {
            TrainStats s = default;
            s.MoneyMultiplier = 1f;
            s.MaintenanceRate = 1f;
            s.WelfareRateMultiplier = 1f;
            s.ConditionFloor = 0.4f;
            if (loco == null) return s;
            s.ConditionFloor = loco.ConditionFloor;

            float speedPerLevel = balance != null ? balance.speedPerLevel : 0.08f;
            float capPerLevel = balance != null ? balance.capacityPerLevel : 0.15f;
            float wagonWearPerSlot = balance != null ? balance.wagonWearPerSlot : 0.06f;

            s.MaxSpeed = loco.BaseSpeed * (1f + speedPerLevel * locoLevel);
            s.Acceleration = loco.Acceleration;
            s.WagonSlots = loco.WagonSlots;

            ModifierTotals mods = new ModifierTotals();
            mods.AddAll(loco.Modifiers);
            if (techModifiers != null) mods.AddAll(techModifiers(loco.Set, TechBranch.Locomotive));
            HashSet<(TrainSetDef, TechBranch)> trainWideApplied = new HashSet<(TrainSetDef, TechBranch)>();

            float comfortWeighted = 0f;
            int activeWagons = 0;
            for (int i = 0; i < wagons.Count; i++)
            {
                WagonDef w = wagons[i];
                if (w == null) continue;
                activeWagons++;
                float levelMul = 1f + capPerLevel * wagonStates[i].level;

                // Per-wagon tech effects (this wagon's set + category branch).
                ModifierTotals wagonMods = null;
                TechBranch branch = w.Category == WagonCategory.Cargo ? TechBranch.Cargo : TechBranch.Passenger;
                if (techModifiers != null && w.Category != WagonCategory.Special)
                {
                    IReadOnlyList<StatModifier> tm = techModifiers(w.Set, branch);
                    if (tm != null && tm.Count > 0)
                    {
                        wagonMods = new ModifierTotals();
                        List<StatModifier> trainWide = new List<StatModifier>();
                        foreach (StatModifier m in tm)
                        {
                            if (IsPerWagonStat(m.stat)) wagonMods.Add(m);
                            else trainWide.Add(m);
                        }
                        if (trainWide.Count > 0 && trainWideApplied.Add((w.Set, branch))) mods.AddAll(trainWide);
                    }
                }

                switch (w.Category)
                {
                    case WagonCategory.Passenger:
                        float cap = w.Capacity * levelMul;
                        float comfort = w.Comfort;
                        if (wagonMods != null)
                        {
                            cap = wagonMods.Apply(StatType.PassengerCapacity, cap);
                            comfort = wagonMods.Apply(StatType.Comfort, comfort);
                        }
                        s.PassengerCapacity += cap;
                        comfortWeighted += cap * comfort;
                        break;
                    case WagonCategory.Cargo:
                        float cargo = w.Capacity * levelMul;
                        if (wagonMods != null) cargo = wagonMods.Apply(StatType.CargoWeightCapacity, cargo);
                        s.CargoCapacity += cargo;
                        break;
                }

                double passive = w.PassiveIncome * levelMul;
                if (wagonMods != null) passive = wagonMods.Apply(StatType.PassiveIncome, (float)passive);
                s.PassiveIncomePerSecond += passive;
                mods.AddAll(w.Modifiers);
            }

            s.Comfort = s.PassengerCapacity > 0f ? comfortWeighted / s.PassengerCapacity : 0f;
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
            s.PassengerCapacity = mods.Apply(StatType.PassengerCapacity, s.PassengerCapacity);
            s.Comfort = mods.Apply(StatType.Comfort, s.Comfort);
            s.CargoCapacity = mods.Apply(StatType.CargoWeightCapacity, s.CargoCapacity);
            s.MoneyMultiplier = mods.Apply(StatType.MoneyMultiplier, s.MoneyMultiplier);
            s.PassiveIncomePerSecond = mods.Apply(StatType.PassiveIncome, (float)s.PassiveIncomePerSecond);
            s.MaintenanceRate = Mathf.Max(0f, mods.Apply(StatType.MaintenanceRate, s.MaintenanceRate));
            s.WelfareRateMultiplier = Mathf.Max(0f, mods.Apply(StatType.WelfareRate, s.WelfareRateMultiplier));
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
