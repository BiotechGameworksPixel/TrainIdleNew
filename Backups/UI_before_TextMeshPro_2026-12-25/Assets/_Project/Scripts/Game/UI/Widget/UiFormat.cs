using System.Collections.Generic;
using System.Text;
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

        /// <summary>"Train → Millbrook • 6m 12s" or "Docked at Oakridge (4s)".</summary>
        public static string TrainStatus(GameContext ctx, TrainState train)
        {
            if (ctx == null || train == null || train.route == null) return "";
            int n = train.route.stops.Count;
            if (n == 0) return "No route";
            if (train.docked || n < 2)
            {
                string st = Short(ctx.Network.Name(train.route.stops[UnityEngine.Mathf.Clamp(train.stopIndex, 0, n - 1)]));
                return $"Docked at {st} ({train.dockRemaining:0}s)";
            }
            string a = Short(ctx.Network.Name(train.route.stops[UnityEngine.Mathf.Clamp(train.stopIndex, 0, n - 1)]));
            string b = Short(ctx.Network.Name(train.route.stops[UnityEngine.Mathf.Clamp(train.nextStopIndex, 0, n - 1)]));
            return $"{a} → {b} • {Duration(ctx.Fleet.GetSecondsToNextStop(train))} left";
        }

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
