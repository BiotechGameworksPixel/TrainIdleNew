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
        public float PassengerCapacity;
        public float Comfort;
        public float CargoCapacity;
        public double PassiveIncomePerSecond;
        public float MoneyMultiplier;
        public float MaintenanceRate;
        public float WelfareRateMultiplier;

        public static TrainStats Calculate(LocomotiveDef loco, int locoLevel,
            IReadOnlyList<WagonDef> wagons, IReadOnlyList<WagonState> wagonStates, GameBalance balance)
        {
            TrainStats s = default;
            s.MoneyMultiplier = 1f;
            s.MaintenanceRate = 1f;
            s.WelfareRateMultiplier = 1f;
            if (loco == null) return s;

            float speedPerLevel = balance != null ? balance.speedPerLevel : 0.08f;
            float capPerLevel = balance != null ? balance.capacityPerLevel : 0.15f;
            float wagonWearPerSlot = balance != null ? balance.wagonWearPerSlot : 0.06f;

            s.MaxSpeed = loco.BaseSpeed * (1f + speedPerLevel * locoLevel);
            s.Acceleration = loco.Acceleration;
            s.WagonSlots = loco.WagonSlots;

            ModifierTotals mods = new ModifierTotals();
            mods.AddAll(loco.Modifiers);

            float comfortWeighted = 0f;
            int activeWagons = 0;
            for (int i = 0; i < wagons.Count; i++)
            {
                WagonDef w = wagons[i];
                if (w == null) continue;
                activeWagons++;
                float levelMul = 1f + capPerLevel * wagonStates[i].level;

                switch (w.Category)
                {
                    case WagonCategory.Passenger:
                        float cap = w.Capacity * levelMul;
                        s.PassengerCapacity += cap;
                        comfortWeighted += cap * w.Comfort;
                        break;
                    case WagonCategory.Cargo:
                        s.CargoCapacity += w.Capacity * levelMul;
                        break;
                }

                s.PassiveIncomePerSecond += w.PassiveIncome * levelMul;
                mods.AddAll(w.Modifiers);
            }

            s.Comfort = s.PassengerCapacity > 0f ? comfortWeighted / s.PassengerCapacity : 0f;
            s.MaintenanceRate = loco.MaintenanceRate * (1f + wagonWearPerSlot * activeWagons);

            // Self-Sustaining role inherently halves wear if the asset left maintenanceRate at default 1.0
            if (loco.Role == LocomotiveRole.SelfSustaining && Mathf.Approximately(loco.MaintenanceRate, 1f))
                s.MaintenanceRate *= 0.5f;

            s.MaxSpeed = mods.Apply(StatType.Speed, s.MaxSpeed);
            s.Acceleration = mods.Apply(StatType.Acceleration, s.Acceleration);
            s.WagonSlots = Mathf.Max(0, Mathf.RoundToInt(mods.Apply(StatType.WagonSlots, s.WagonSlots)));
            s.PassengerCapacity = mods.Apply(StatType.PassengerCapacity, s.PassengerCapacity);
            s.Comfort = mods.Apply(StatType.Comfort, s.Comfort);
            s.CargoCapacity = mods.Apply(StatType.CargoWeightCapacity, s.CargoCapacity);
            s.MoneyMultiplier = mods.Apply(StatType.MoneyMultiplier, s.MoneyMultiplier);
            s.PassiveIncomePerSecond = mods.Apply(StatType.PassiveIncome, (float)s.PassiveIncomePerSecond);
            s.MaintenanceRate = Mathf.Max(0f, mods.Apply(StatType.MaintenanceRate, s.MaintenanceRate));
            s.WelfareRateMultiplier = Mathf.Max(0f, mods.Apply(StatType.WelfareRate, s.WelfareRateMultiplier));
            return s;
        }

        /// <summary>Sums Add modifiers and multiplies Multiply modifiers per stat: (base + add) * mul.</summary>
        private sealed class ModifierTotals
        {
            private readonly Dictionary<StatType, float> add = new Dictionary<StatType, float>();
            private readonly Dictionary<StatType, float> mul = new Dictionary<StatType, float>();

            public void AddAll(IReadOnlyList<StatModifier> modifiers)
            {
                if (modifiers == null) return;
                foreach (StatModifier m in modifiers)
                {
                    if (m.appliesToResource != null) continue;
                    if (m.op == ModifierOp.Add)
                        add[m.stat] = (add.TryGetValue(m.stat, out float a) ? a : 0f) + m.value;
                    else
                        mul[m.stat] = (mul.TryGetValue(m.stat, out float x) ? x : 1f) * m.value;
                }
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
