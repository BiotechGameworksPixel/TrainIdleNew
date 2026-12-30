using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>
    /// What a special wagon does (Phase 7). New wagons combine these on their WagonDef asset — no code needed.
    /// Append only: values are serialized by index.
    /// </summary>
    public enum WagonEffectType
    {
        /// <summary>Dining: every passenger fare of the train earns +value.</summary>
        PassengerIncome,
        /// <summary>Sleeper: this wagon's seats earn +value on legs <c>threshold</c> long, and more the longer the leg (twice as long = twice the bonus). Nothing on shorter legs.</summary>
        LongRideFare,
        /// <summary>Tourist: this wagon's seats earn +value on scenic legs.</summary>
        ScenicFare,
        /// <summary>Vault: this wagon's cargo earns +value per town level of the destination.</summary>
        TownValueCargo,
        /// <summary>Tanker: this wagon's cargo counts +value extra toward town growth (welfare).</summary>
        DevelopmentBoost,
        /// <summary>Caboose: +value Conductor XP per trip of this train.</summary>
        ManagerXp,
        /// <summary>Crafting: every <c>distance</c> travelled, turns input into output in Universal Storage.</summary>
        ConvertMaterial,
        /// <summary>Versatile: carries +value over its capacity (the price is a Speed modifier on the wagon), and that room takes a second kind of goods where the town has one.</summary>
        Overload,
        /// <summary>Fullback: carries +value while everything in the train's hold is one kind of goods.</summary>
        SingleGoodsCapacity,
        /// <summary>Max Capacity: this wagon's seats earn +value when the train is full, less the emptier it is.</summary>
        FullTrainFare,
        /// <summary>Luxury: this wagon's seats earn +value × how luxurious the towns of the line are together.</summary>
        LuxuryLineFare,
    }

    /// <summary>One effect of a wagon. Strength grows with the wagon's level by <see cref="valuePerLevel"/>.</summary>
    [Serializable]
    public class WagonEffect
    {
        public WagonEffectType type;
        [Tooltip("Strength at Lv.0 (0.25 = +25%). Not used by Convert Material.")]
        public float value = 0.25f;
        [Tooltip("Added per wagon level. Convert Material: +x work speed per level (0.05 = 5% shorter cycles).")]
        public float valuePerLevel;
        [Tooltip("Long Ride Fare: shortest leg that counts as a long ride. The bonus is Value there and grows in step with the length.")]
        public float threshold = 7000f;

        [Header("Convert Material")]
        public ResourceDef input;
        [Min(0)] public long inputAmount = 2;
        public ResourceDef output;
        [Min(1)] public long outputAmount = 1;
        [Tooltip("Distance travelled per conversion at Lv.0.")]
        [Min(1f)] public float distance = 3000f;

        public float ValueAt(int level) => Mathf.Max(0f, value + valuePerLevel * Mathf.Max(0, level));

        /// <summary>Distance per conversion at a wagon level (upgrades make the workshop faster).</summary>
        public float DistanceAt(int level) => Mathf.Max(1f, distance) / (1f + Mathf.Max(0f, valuePerLevel) * Mathf.Max(0, level));

        public bool IsValidConversion => type == WagonEffectType.ConvertMaterial && output != null && outputAmount > 0;

        /// <summary>Player-facing line, e.g. "Its seats earn +50% on legs of 7000+".</summary>
        public string Describe(int level)
        {
            string pct = $"+{ValueAt(level) * 100f:0.#}%";
            switch (type)
            {
                case WagonEffectType.PassengerIncome: return $"{pct} on every fare of the train; each further one adds half as much";
                case WagonEffectType.LongRideFare: return $"Its seats earn {pct} on legs of {threshold:0}+, more the longer the ride";
                case WagonEffectType.ScenicFare: return $"Its seats earn {pct} on scenic legs";
                case WagonEffectType.TownValueCargo: return $"Its cargo earns {pct} per town level at the destination";
                case WagonEffectType.DevelopmentBoost: return $"Its cargo grows towns {pct} faster";
                case WagonEffectType.ManagerXp: return $"{pct} Conductor XP per trip";
                case WagonEffectType.ConvertMaterial:
                    string inPart = input != null && inputAmount > 0 ? $"{inputAmount} {input.DisplayName}" : "nothing";
                    string outPart = output != null ? $"{outputAmount} {output.DisplayName}" : "?";
                    return $"Turns {inPart} into {outPart} every {DistanceAt(level):0} travelled, while you have more {(input != null ? input.DisplayName : "of it")} than {(output != null ? output.DisplayName : "?")}";
                case WagonEffectType.Overload: return $"Carries {pct} over its capacity, and a second kind of goods where a town has one";
                case WagonEffectType.SingleGoodsCapacity: return $"Carries {pct} while the train holds one kind of goods";
                case WagonEffectType.FullTrainFare: return $"Its seats earn up to {pct}, the fuller the train";
                case WagonEffectType.LuxuryLineFare: return $"Its seats earn up to {pct}, the more luxurious the towns of the line";
                default: return type.ToString();
            }
        }

        /// <summary>All effects as one text ("…; …"), or "" when there are none.</summary>
        public static string DescribeAll(IReadOnlyList<WagonEffect> effects, int level)
        {
            if (effects == null || effects.Count == 0) return "";
            StringBuilder sb = new StringBuilder();
            foreach (WagonEffect e in effects)
            {
                if (e == null) continue;
                if (sb.Length > 0) sb.Append("; ");
                sb.Append(e.Describe(level));
            }
            return sb.ToString();
        }
    }
}
