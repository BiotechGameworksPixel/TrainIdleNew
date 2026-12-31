using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>What kind of decision an occurrence is. How often each kind comes up is set in <see cref="OccurrenceSettingsDef"/>. Append only.</summary>
    public enum OccurrenceKind
    {
        /// <summary>Every answer helps one thing and hurts another: the best one depends on the player's build.</summary>
        TradeOff = 0,
        /// <summary>One answer is simply better for whoever reads it well.</summary>
        ClearAnswer = 1,
        /// <summary>Good news: every answer only helps.</summary>
        BothGood = 2,
        /// <summary>Bad luck: every answer hurts, the player picks the smaller harm.</summary>
        BothBad = 3
    }

    /// <summary>One answer to an occurrence: what it does for a while, and what happens right away.</summary>
    [Serializable]
    public class OccurrenceChoice
    {
        [Tooltip("The answer in a few words.")]
        public string label = "Yes";
        [Tooltip("What the player reads after picking it.")]
        [TextArea] public string result = "";

        [Header("For a while")]
        [Tooltip("Minutes of game time the effects last (time away counts at the trains' pace).")]
        [Min(0f)] public float minutes = 30f;
        [Tooltip("Changes to the whole railway while it lasts. Only stats from OccurrenceDef.Allowed do anything.")]
        public List<BuildEffect> effects = new List<BuildEffect>();

        [Header("Right away")]
        [Tooltip("Money, in minutes of the railway's income. Below 0 = a price (the answer can't be picked without the money).")]
        public float moneyMinutes;
        [Tooltip("Upgrade materials, in minutes of what the running trains collect by themselves.")]
        [Min(0f)] public float materialMinutes;
        [Tooltip("Condition of every train: 0.2 = repaired by 20%, -0.1 = worn by 10% (never below the locomotive's floor).")]
        [Range(-0.5f, 1f)] public float condition;

        public bool HasLasting => minutes > 0f && effects != null && effects.Count > 0;
    }

    /// <summary>
    /// A decision that comes up now and then in a pop-up: a short story with two answers. The answers change the whole
    /// railway for a while (<see cref="BuildEffect"/>, the same as build ranks) and can pay, cost, repair or wear at once.
    /// </summary>
    [CreateAssetMenu(menuName = "TrainIdle/Occurrence", fileName = "Occurrence_")]
    public class OccurrenceDef : GameDefinition
    {
        [Header("When")]
        [SerializeField] private OccurrenceKind kind = OccurrenceKind.TradeOff;
        [Tooltip("How often it comes up compared with the others of its kind.")]
        [SerializeField, Min(0f)] private float weight = 1f;
        [Tooltip("Only from this Manager level on.")]
        [SerializeField, Min(0)] private int fromManagerLevel;
        [Tooltip("Only with at least this many train lines.")]
        [SerializeField, Min(0)] private int fromLines;
        [Tooltip("Only when a train pulls one of these wagons. Empty = always.")]
        [SerializeField] private List<WagonKind> needsWagons = new List<WagonKind>();

        [Header("The answers (two)")]
        [SerializeField] private List<OccurrenceChoice> choices = new List<OccurrenceChoice>();

        public OccurrenceKind Kind => kind;
        public float Weight => weight;
        public int FromManagerLevel => fromManagerLevel;
        public int FromLines => fromLines;
        public IReadOnlyList<WagonKind> NeedsWagons => needsWagons;
        public IReadOnlyList<OccurrenceChoice> Choices => choices;

        /// <summary>
        /// Stats an occurrence may change for a while. Slots are out (wagons would have to leave the train) and so are prices
        /// (building cheap and selling dear).
        /// </summary>
        public static bool Allowed(StatType stat)
        {
            switch (stat)
            {
                case StatType.Speed:
                case StatType.Acceleration:
                case StatType.PassengerCapacity:
                case StatType.Comfort:
                case StatType.CargoWeightCapacity:
                case StatType.MoneyMultiplier:
                case StatType.MaintenanceRate:
                case StatType.WelfareRate:
                case StatType.StopPenalty:
                case StatType.RestTime:
                case StatType.PassengerPay:
                case StatType.CargoPay:
                case StatType.ServicePay:
                case StatType.LuxuryPay:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Less of it is better: wear, time at stations, rests.</summary>
        public static bool LowerIsBetter(StatType stat) =>
            stat == StatType.MaintenanceRate || stat == StatType.StopPenalty || stat == StatType.RestTime;

        /// <summary>Does this effect help the player?</summary>
        public static bool IsGood(BuildEffect e)
        {
            bool more = e.op == ModifierOp.Multiply ? e.value >= 1f : e.value >= 0f;
            return more != LowerIsBetter(e.stat);
        }

        /// <summary>Does the answer have a good side / a bad side?</summary>
        public static void Sides(OccurrenceChoice c, out bool good, out bool bad)
        {
            good = c.moneyMinutes > 0f || c.materialMinutes > 0f || c.condition > 0f;
            bad = c.moneyMinutes < 0f || c.condition < 0f;
            if (c.minutes <= 0f || c.effects == null) return;
            foreach (BuildEffect e in c.effects)
            {
                if (e == null) continue;
                if (IsGood(e)) good = true;
                else bad = true;
            }
        }

        /// <summary>What is wrong with it (null = fine). Tests and the editor use it.</summary>
        public string Problem()
        {
            if (string.IsNullOrEmpty(Description)) return "has no story";
            if (choices == null || choices.Count != 2) return "needs two answers";
            bool free = false;
            foreach (OccurrenceChoice c in choices)
            {
                if (c == null || string.IsNullOrEmpty(c.label) || string.IsNullOrEmpty(c.result)) return "an answer has no text";
                if (c.moneyMinutes >= 0f) free = true;
                if (c.effects != null)
                    foreach (BuildEffect e in c.effects)
                    {
                        if (e == null || !Allowed(e.stat)) return $"'{c.label}' changes a stat it can't";
                        if (e.op != ModifierOp.Multiply || e.value <= 0f) return $"'{c.label}': effects multiply";
                    }
                if (c.effects != null && c.effects.Count > 0 && c.minutes <= 0f) return $"'{c.label}' lasts no time";
                Sides(c, out bool good, out bool bad);
                if (kind == OccurrenceKind.TradeOff && !(good && bad)) return $"'{c.label}' needs a good and a bad side";
                if (kind == OccurrenceKind.BothGood && (!good || bad)) return $"'{c.label}' should only help";
                if (kind == OccurrenceKind.BothBad && (good || !bad)) return $"'{c.label}' should only hurt";
            }
            return free ? null : "needs an answer that costs no money";
        }

#if UNITY_EDITOR
        /// <summary>Fills a new asset (Editor/OccurrenceContent).</summary>
        public void EditorFill(OccurrenceKind newKind, float newWeight, int managerLevel, int lines, IEnumerable<WagonKind> wagons, params OccurrenceChoice[] answers)
        {
            kind = newKind; weight = newWeight; fromManagerLevel = managerLevel; fromLines = lines;
            needsWagons = new List<WagonKind>(wagons ?? new WagonKind[0]);
            choices = new List<OccurrenceChoice>(answers);
        }
#endif
    }
}
