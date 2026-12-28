using System.Collections.Generic;
using System.Text;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>Shared text formatting for the widget UI.</summary>
    public static class UiFormat
    {
        /// <summary>"6m 12s" / "45s" / "1h 04m".</summary>
        public static string Duration(double seconds)
        {
            if (seconds < 0d) seconds = 0d;
            int total = (int)System.Math.Round(seconds);
            if (total >= 3600) return $"{total / 3600}h {(total % 3600) / 60:00}m";
            if (total >= 60) return $"{total / 60}m {total % 60:00}s";
            return $"{total}s";
        }

        /// <summary>First word of a station name ("Oakridge Depot" -> "Oakridge").</summary>
        /// <summary>Cargo Care in words: "care x0.6 (rough)", "care x2.0 (gentle)".</summary>
        public static string Care(float care) =>
            $"care x{care:0.0#}{(care < 0.85f ? " (rough)" : care > 1.4f ? " (gentle)" : "")}";

        /// <summary>"Commuter town · wants lots of seats, any cargo" for the station's current town level.</summary>
        public static string Town(GameContext ctx, StationDef st)
        {
            if (st == null) return "";
            int level = ctx != null && ctx.Development != null ? ctx.Development.GetStationLevel(st) : 0;
            return $"{st.TownTraitNames} · wants {st.Wants(level)}";
        }

        /// <summary>"fits this train +24%" / "-30%" / "" (about the same).</summary>
        public static string Fit(float fit)
        {
            float d = fit - 1f;
            if (Mathf.Abs(d) < 0.05f) return "fits this train";
            return d > 0f ? $"this train earns +{d * 100f:0}% here" : $"this train earns {d * 100f:0}% here";
        }

        public static string Short(string name) => string.IsNullOrEmpty(name) ? "" : name.Split(' ')[0];

        /// <summary>"Welfare 2" -> "W2", "Contract" -> "Quest" for narrow labels.</summary>
        public static string ShortLockTag(string tag) =>
            string.IsNullOrEmpty(tag) ? "" : tag.StartsWith("Welfare ") ? "W" + tag.Substring(8) : (tag == "Contract" ? "Quest" : tag);

        /// <summary>"Oakridge ↔ Millbrook" (ping-pong) or "A → B → C ↻" (loop).</summary>
        public static string Route(RailNetwork net, IReadOnlyList<string> stops, RouteMode mode)
        {
            if (stops == null || stops.Count == 0) return "None";
            StringBuilder sb = new StringBuilder();
            string sep = mode == RouteMode.Loop ? " → " : " ↔ ";
            for (int i = 0; i < stops.Count; i++)
            {
                if (i > 0) sb.Append(sep);
                sb.Append(Short(net != null ? net.Name(stops[i]) : stops[i]));
            }
            if (mode == RouteMode.Loop && stops.Count >= 3) sb.Append(" ↻");
            return sb.ToString();
        }

        /// <summary>The one active region (the world map comes later).</summary>
        public static RegionDef FirstRegion(GameContext ctx)
        {
            if (ctx?.Definitions == null) return null;
            foreach (RegionDef r in ctx.Definitions.All<RegionDef>()) return r;
            return null;
        }

        /// <summary>
        /// "Oakridge → Millbrook • 6m 12s left", "At Oakridge (4s)", "Resting at Oakridge • 6m 12s left" or
        /// "Going to Oakridge to start • 12m 40s".
        /// </summary>
        public static string TrainStatus(GameContext ctx, TrainState train)
        {
            if (ctx == null || train == null || train.route == null) return "";
            int n = train.route.stops.Count;
            if (n == 0) return "No route";
            string At(int stop) => Short(ctx.Network.Name(train.route.stops[Mathf.Clamp(stop, 0, n - 1)]));
            if (train.IsResting) return $"Resting at {At(train.stopIndex)} • {Duration(train.restRemaining)} left";
            if (train.toStart) return $"Going to {At(n - 1)} to start • {Duration(ctx.Fleet.GetSecondsToStart(train))}";
            if (n < 2) return $"Waits at {At(0)} for a route";
            if (train.docked) return $"At {At(train.stopIndex)} ({train.dockRemaining:0}s)";
            return $"{At(train.stopIndex)} → {At(train.nextStopIndex)} • {Duration(ctx.Fleet.GetSecondsToNextStop(train))} left";
        }

        /// <summary>After a route change: "Train 1 starts its new line." or that it has to get to the first stop before that.</summary>
        public static string NewLine(GameContext ctx, TrainState train) => train.toStart
            ? $"{train.name} drives to {ctx.Network.Name(train.nextRoute.stops[0])} first, the new line starts there in {Duration(ctx.Fleet.GetSecondsToStart(train))}."
            : $"{train.name} starts its new line.";

        /// <summary>"Round 41m 20s · rests 12% of it · 4 stations +35%".</summary>
        public static string Line(LineEstimate line)
        {
            if (!line.IsValid) return "";
            StringBuilder sb = new StringBuilder($"Round {Duration(line.RoundSeconds)}");
            if (line.RestShare >= 0.005d) sb.Append($" · rests {line.RestShare * 100d:0}% of it");
            sb.Append($" · {line.Stations} stations");
            if (line.StationBonus >= 0.005d) sb.Append($" +{line.StationBonus * 100d:0}% pay");
            return sb.ToString();
        }

        /// <summary>"rests up to 18 min": a new locomotive that comes in as worn as it can get.</summary>
        public static string LongestRest(GameContext ctx, LocomotiveDef loco)
        {
            TrainStats stats = TrainStats.Calculate(loco, 0, System.Array.Empty<WagonDef>(), System.Array.Empty<WagonState>(), ctx.Balance,
                ctx.Tech != null ? ctx.Tech.GetModifiers : (System.Func<GameDefinition, IReadOnlyList<StatModifier>>)null);
            double seconds = ctx.Fleet.GetRestSeconds(stats, stats.ConditionFloor, false);
            return seconds < 600d ? $"rests up to {Duration(seconds)}" : $"rests up to {seconds / 60d:0} min";
        }

        /// <summary>"+$120/m" / "-$35/m" / "about the same".</summary>
        public static string Change(BigNumber now, BigNumber then)
        {
            BigNumber more = then - now;
            BigNumber size = more.IsNegative ? BigNumber.Zero - more : more;
            if (size.ToDouble() < 0.5d || size < now * new BigNumber(0.002d)) return "about the same money";
            return $"{(more.IsNegative ? "-" : "+")}${size}/m";
        }

        /// <summary>"SelfSustaining" → "Self Sustaining".</summary>
        public static string Words(string name)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in name)
            {
                if (char.IsUpper(c) && sb.Length > 0) sb.Append(' ');
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>"2 Scrap Steel (have 35), 1 Brass Gears (have 4)".</summary>
        public static string Materials(GameContext ctx, IReadOnlyList<ResourceAmount> list)
        {
            if (list == null) return "";
            StringBuilder sb = new StringBuilder();
            foreach (ResourceAmount m in list)
            {
                if (m.resource == null || m.amount <= 0) continue;
                if (sb.Length > 0) sb.Append(", ");
                long have = ctx?.Inventory != null ? ctx.Inventory.GetAmount(m.resource) : 0L;
                sb.Append($"{m.amount} {m.resource.DisplayName} (have {Count(have)})");
            }
            return sb.ToString();
        }

        /// <summary>"24,546"; from a million on like money ("1.2M").</summary>
        public static string Count(double amount) =>
            amount < 1e6 ? amount.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture) : new BigNumber(amount).ToString();

        /// <summary>A wagon's special effects plus its train-wide stat changes, e.g. "Its seats earn +50% on legs of 7000+ · -5% Speed".</summary>
        public static string WagonEffects(WagonDef def, int level)
        {
            if (def == null) return "";
            string fx = def.DescribeEffects(level);
            string mods = def.Modifiers != null && def.Modifiers.Count > 0 ? TechTreeManager.DescribeEffects(def.Modifiers) : "";
            if (string.IsNullOrEmpty(fx)) return mods;
            return string.IsNullOrEmpty(mods) ? fx : $"{fx} · {mods}";
        }

        /// <summary>Short summary of what a train's special wagons add ("" when none).</summary>
        public static string TrainEffects(TrainStats s)
        {
            List<string> parts = new List<string>();
            if (s.FareBonus > 0f) parts.Add($"fares +{s.FareBonus * 100f:0}%");
            if (s.LongRideBonus > 0f) parts.Add($"long rides ({s.LongRideThreshold:0}+) +{s.LongRideBonus * 100f:0}%");
            if (s.ScenicFareBonus > 0f) parts.Add($"scenic +{s.ScenicFareBonus * 100f:0}%");
            if (s.TownValueBonus > 0f) parts.Add($"cargo +{s.TownValueBonus * 100f:0.#}%/town Lv");
            if (s.DevelopmentBonus > 0f) parts.Add($"town growth +{s.DevelopmentBonus * 100f:0}%");
            if (s.ManagerXpBonus > 0f) parts.Add($"XP +{s.ManagerXpBonus * 100f:0}%");
            if (s.HasConverters) parts.Add("crafts on the move");
            return string.Join(" · ", parts);
        }

        /// <summary>True in the Editor and Development builds; debug tools are hidden otherwise.</summary>
        public static bool IsDevBuild => UnityEngine.Application.isEditor || UnityEngine.Debug.isDebugBuild;
    }
}
