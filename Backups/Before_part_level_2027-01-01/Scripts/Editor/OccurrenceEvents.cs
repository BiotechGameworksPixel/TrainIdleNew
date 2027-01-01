using System.Collections.Generic;
using System.Linq;
using TrainIdle.Data;

namespace TrainIdle.EditorTools
{
    /// <summary>Picture of an occurrence, from the UI kit.</summary>
    public enum OccurrenceIcon { Star, Money, People, Freight, Train, Works, Repair, Travel }

    /// <summary>The table the occurrence assets are first made from (<see cref="OccurrenceContent"/>).</summary>
    public static partial class OccurrenceEvents
    {
        public sealed class Entry
        {
            public string Id, Name, Story;
            public OccurrenceKind Kind;
            public OccurrenceIcon Icon;
            public float Weight = 1f;
            public int ManagerLevel, Lines;
            public WagonKind[] Needs = new WagonKind[0];
            public OccurrenceChoice A, B;
        }

        public static IReadOnlyList<Entry> All => Table;

        // ---- Words for the table: every number is a factor (1.2 = +20%, 0.9 = -10%)

        private static OccurrenceChoice Answer(string label, string result, float minutes, params BuildEffect[] effects) =>
            new OccurrenceChoice { label = label, result = result, minutes = minutes, effects = effects.ToList() };

        /// <summary>Adds what happens right away: money (minutes of income, below 0 = price), materials (minutes of salvage), condition.</summary>
        private static OccurrenceChoice Now(this OccurrenceChoice c, float money = 0f, float materials = 0f, float condition = 0f)
        {
            c.moneyMinutes = money; c.materialMinutes = materials; c.condition = condition;
            return c;
        }

        private static BuildEffect X(StatType stat, float factor, params WagonKind[] kinds) =>
            new BuildEffect { stat = stat, op = ModifierOp.Multiply, value = factor, kinds = kinds.ToList() };

        private static BuildEffect Fares(float f, params WagonKind[] kinds) => X(StatType.PassengerPay, f, kinds);
        private static BuildEffect FreightPay(float f, params WagonKind[] kinds) => X(StatType.CargoPay, f, kinds);
        private static BuildEffect Income(float f) => X(StatType.MoneyMultiplier, f);
        private static BuildEffect Seats(float f) => X(StatType.PassengerCapacity, f);
        private static BuildEffect Comfort(float f) => X(StatType.Comfort, f);
        private static BuildEffect CargoRoom(float f) => X(StatType.CargoWeightCapacity, f);
        private static BuildEffect Speed(float f) => X(StatType.Speed, f);
        private static BuildEffect Acceleration(float f) => X(StatType.Acceleration, f);
        private static BuildEffect Wear(float f) => X(StatType.MaintenanceRate, f);
        private static BuildEffect TownGrowth(float f) => X(StatType.WelfareRate, f);
        private static BuildEffect StationTime(float f) => X(StatType.StopPenalty, f);
        private static BuildEffect RestTime(float f) => X(StatType.RestTime, f);
        private static BuildEffect StandingOrders(float f) => X(StatType.ServicePay, f);
        private static BuildEffect LuxuryWagonPay(float f) => X(StatType.LuxuryPay, f);
    }
}
