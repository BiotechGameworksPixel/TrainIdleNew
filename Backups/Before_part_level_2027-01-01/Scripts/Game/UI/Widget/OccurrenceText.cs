using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>Answers of an occurrence in words, the good sides first.</summary>
    public static class OccurrenceText
    {
        /// <summary>"+20% Fares", or "+20% Sleeper, Luxury pay" for some wagons only.</summary>
        public static string Effect(BuildEffect e)
        {
            List<string> who = new List<string>();
            if (e.kinds != null) foreach (WagonKind k in e.kinds) who.Add(UiFormat.Words(k.ToString()));
            if (e.roles != null) foreach (LocomotiveRole r in e.roles) who.Add(UiFormat.Words(r.ToString()));
            string part = Percent(e.value - 1f), what = Label(e.stat), names = string.Join(", ", who);
            if (who.Count == 0) return $"{part} {what}";
            return e.stat == StatType.CargoPay || e.stat == StatType.PassengerPay ? $"{part} {names} pay" : $"{part} {what} ({names})";
        }

        private static string Percent(float part) => $"{(part >= 0f ? "+" : "-")}{Mathf.Abs(part) * 100f:0.#}%";

        private static string Label(StatType stat)
        {
            switch (stat)
            {
                case StatType.StopPenalty: return "Station time";
                case StatType.RestTime: return "Rest time";
                case StatType.WelfareRate: return "Town growth";
                case StatType.ServicePay: return "Order bonus";
                case StatType.LuxuryPay: return "Luxury pay";
                case StatType.CargoPay: return "Freight pay";
                case StatType.CargoWeightCapacity: return "Cargo room";
                default: return TechTreeManager.StatLabel(stat);
            }
        }

        /// <summary>Everything an answer does, one line each and in its colour, and for how long: the tooltip of its button.</summary>
        public static string Choice(OccurrenceManager manager, OccurrenceChoice c, bool can, Color good, Color bad)
        {
            List<string> up = new List<string>(), down = new List<string>();
            BigNumber money = manager.GetMoney(c);
            if (c.moneyMinutes > 0f) up.Add($"+${money} now");
            if (c.moneyMinutes < 0f) down.Add($"Costs ${-money}");
            long materials = manager.GetMaterials(c);
            if (materials > 0L) up.Add($"+{materials} materials now");
            if (c.condition > 0f) up.Add($"Trains repaired {c.condition * 100f:0}%");
            if (c.condition < 0f) down.Add($"Trains worn {-c.condition * 100f:0}%");
            if (c.HasLasting)
                foreach (BuildEffect e in c.effects)
                    if (e != null) (OccurrenceDef.IsGood(e) ? up : down).Add(Effect(e));
            List<string> lines = new List<string>();
            foreach (string s in up) lines.Add(Colored(s, good));
            foreach (string s in down) lines.Add(Colored(s, bad));
            if (c.HasLasting) lines.Add($"for {Left(c.minutes * 60d)}");
            if (!can) lines.Add("Not enough money");
            return string.Join("\n", lines);
        }

        /// <summary>Only what goes on for a while, one line each and in its colour.</summary>
        public static string Lasting(OccurrenceChoice c, Color good, Color bad)
        {
            List<string> lines = new List<string>();
            foreach (BuildEffect e in c.effects) if (e != null && OccurrenceDef.IsGood(e)) lines.Add(Colored(Effect(e), good));
            foreach (BuildEffect e in c.effects) if (e != null && !OccurrenceDef.IsGood(e)) lines.Add(Colored(Effect(e), bad));
            return string.Join("\n", lines);
        }

        private static string Colored(string text, Color c) => $"<color=#{ColorUtility.ToHtmlStringRGB(c)}>{text}</color>";

        /// <summary>"25 min", "1 h 5 min", "40 s".</summary>
        public static string Left(double seconds)
        {
            if (seconds < 60d) return $"{Mathf.CeilToInt((float)seconds)}s";
            int minutes = Mathf.CeilToInt((float)(seconds / 60d));
            return minutes < 60 ? $"{minutes}m" : $"{minutes / 60}h {minutes % 60:00}m";
        }
    }
}
