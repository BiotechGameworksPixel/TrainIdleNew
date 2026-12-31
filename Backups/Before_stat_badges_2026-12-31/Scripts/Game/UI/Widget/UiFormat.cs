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

        /// <summary>What a wagon's comfort or care means, in the words of the town card's sliders. "" for an ordinary one.</summary>
        public static string Quality(WagonDef w)
        {
            if (w == null || w.Category == WagonCategory.Special) return "";
            bool cargo = w.Category == WagonCategory.Cargo;
            float q = cargo ? w.Care : w.Comfort;
            return q > 1.25f ? (cargo ? "Careful" : "Comfort") : q < 0.85f ? (cargo ? "Bulk" : "Crowds") : "";
        }

        /// <summary>"14 seats", "16 cargo", "" for a wagon that carries nothing.</summary>
        public static string Room(WagonDef w, float room) =>
            w == null || room <= 0f ? "" : $"{room:0} {(w.Category == WagonCategory.Cargo ? "cargo" : "seats")}";

        /// <summary>The parts that aren't empty, one per line.</summary>
        public static string Lines(params string[] parts)
        {
            StringBuilder sb = new StringBuilder();
            foreach (string p in parts)
            {
                if (string.IsNullOrEmpty(p)) continue;
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(p);
            }
            return sb.ToString();
        }

        /// <summary>"Asks for: Night trains +20%": the standing orders that are open now ("" without any).</summary>
        public static string Orders(FleetManager fleet, StationDef st)
        {
            List<TownOrder> orders = fleet != null ? fleet.GetTownOrders(st) : null;
            if (orders == null || orders.Count == 0) return "";
            List<string> parts = new List<string>();
            foreach (TownOrder o in orders)
                if (o.Open) parts.Add($"{o.Info.displayName} +{o.Bonus * 100f:0}%");
            return parts.Count > 0 ? "Asks for: " + string.Join(", ", parts) : "";
        }

        /// <summary>"+24% for this train" / "-30% for this train" / "Fits this train".</summary>
        public static string FitShort(float fit)
        {
            float d = fit - 1f;
            return Mathf.Abs(d) < 0.05f ? "Fits this train" : $"{(d > 0f ? "+" : "")}{d * 100f:0}% for this train";
        }

        /// <summary>"Busy: passengers -20%, freight -33%", or "" when the town pays in full.</summary>
        public static string Busy(FleetManager fleet, TownTraffic traffic)
        {
            string Less(string who, double points)
            {
                double less = 1d - fleet.GetBusyPay(points);
                return less < 0.005d ? null : $"{who} -{less * 100d:0}%";
            }
            string people = Less("passengers", traffic.Passengers), freight = Less("freight", traffic.Freight);
            if (people == null && freight == null) return "";
            return "Busy: " + (people == null ? freight : freight == null ? people : $"{people}, {freight}");
        }

        /// <summary>First word of a station name ("Oakridge Depot" -> "Oakridge").</summary>
        public static string Short(string name) => string.IsNullOrEmpty(name) ? "" : name.Split(' ')[0];

        /// <summary>"Welfare 2" -> "W2", "Contract" -> "Quest" for narrow labels.</summary>
        public static string ShortLockTag(string tag) =>
            string.IsNullOrEmpty(tag) ? "" : tag.StartsWith("Welfare ") ? "W" + tag.Substring(8) : (tag == "Contract" ? "Quest" : tag);

        /// <summary>A line's stops, without the stations it passes through.</summary>
        public static string Route(RailNetwork net, RouteData line)
        {
            List<string> stops = new List<string>();
            for (int i = 0; line != null && i < line.stops.Count; i++) if (!line.Passes(i)) stops.Add(line.stops[i]);
            return Route(net, stops, line != null ? line.mode : RouteMode.PingPong);
        }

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
        /// "Oakridge → Millbrook • 6m 12s", "Loading at Oakridge • 14s", "Resting at Oakridge • 6m 12s" or
        /// "Empty to Oakridge • 12m 40s" (on the way to the first stop of a new route).
        /// </summary>
        public static string TrainStatus(GameContext ctx, TrainState train)
        {
            if (ctx == null || train == null || train.route == null) return "";
            int n = train.route.stops.Count;
            if (n == 0) return "No route";
            string At(int stop) => Short(ctx.Network.Name(train.route.stops[Mathf.Clamp(stop, 0, n - 1)]));
            if (train.IsResting && train.restRemaining >= ctx.Fleet.GetLoadingSecondsLeft(train)) return $"Resting at {At(train.stopIndex)} • {Duration(train.restRemaining)}";
            if (train.breakdownRemaining > 0d) return $"Broken down • goes back in {Duration(train.breakdownRemaining)}";
            if (train.brokenDown && train.toStart) return $"Broke down, back to {At(n - 1)} • {Duration(ctx.Fleet.GetSecondsToStart(train))}";
            if (train.toStart && train.docked && train.dockUnload > 0d) return $"Unloading at {At(train.stopIndex)} • {Duration(System.Math.Ceiling(ctx.Fleet.GetLoadingSecondsLeft(train)))}";
            if (train.toStart) return $"Empty to {At(n - 1)} • {Duration(ctx.Fleet.GetSecondsToStart(train))}";
            if (n < 2) return $"Waits at {At(0)} for a route";
            if (train.docked)
                return $"{(FleetManager.GetStopPhase(train) == StopPhase.Unloading ? "Unloading" : "Loading")} at {At(train.stopIndex)} • {Duration(System.Math.Ceiling(ctx.Fleet.GetLoadingSecondsLeft(train)))}";
            return $"{At(train.stopIndex)} → {At(train.nextStopIndex)} • {Duration(ctx.Fleet.GetSecondsToNextStop(train))}";
        }

        /// <summary>A train's speed as the console and the map show it: "17.6".</summary>
        public static string Speed(double speed) => $"{speed:F1}";

        /// <summary>What the speed lever's place means: "Train 1 drives at 150%: ...".</summary>
        public static string SpeedAdvice(FleetManager fleet, TrainState train)
        {
            float speed = fleet.LeverSpeed(train.speedLever);
            GameBalance b = fleet.Balance;
            if (Mathf.Abs(speed - 1f) < 0.005f) return $"{train.name}: normal speed.";
            string text = $"{train.name}: {speed * 100f:0}% speed";
            double left = fleet.SecondsToBreakdown(speed, train.engineHeat);
            if (!double.IsInfinity(left)) return $"{text}, breaks down after {Duration(left)}.";
            if (b != null && speed < b.slowBelowSpeed) return $"{text}, passengers get bored after {Duration(b.slowPatienceMinutes * 60d)}.";
            return text + ".";
        }

        public static string BrakeAdvice(FleetManager fleet, TrainState train)
        {
            if (train.brake <= 0f) return $"{train.name}: brake off.";
            float speed = fleet.WantedDrive(train);
            GameBalance b = fleet.Balance;
            string text = $"{train.name}: {speed * 100f:0}% speed";
            return b != null && speed < b.slowBelowSpeed ? $"{text}, passengers get bored after {Duration(b.slowPatienceMinutes * 60d)}." : text + ".";
        }

        /// <summary>After a route change: "Train 1 starts its new line." or that it has to get to the first stop before that.</summary>
        public static string NewLine(GameContext ctx, TrainState train) => train.toStart
            ? $"{train.name} drives to {ctx.Network.Name(train.nextRoute.stops[0])} and starts there in {Duration(ctx.Fleet.GetSecondsToStart(train))}."
            : $"{train.name} starts its new line.";

        public const string NoChange = "same money";

        /// <summary>"+$120/min" / "-$35/min" / "same money".</summary>
        public static string Change(BigNumber now, BigNumber then)
        {
            BigNumber more = then - now;
            BigNumber size = more.IsNegative ? BigNumber.Zero - more : more;
            if (size.ToDouble() < 0.5d || size < now * new BigNumber(0.002d)) return NoChange;
            return $"{(more.IsNegative ? "-" : "+")}${size}/min";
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

        /// <summary>"2 Scrap Steel, 9 Brass Gears (have 4)": how many you have is only said when it is too few.</summary>
        public static string Materials(GameContext ctx, IReadOnlyList<ResourceAmount> list)
        {
            if (list == null) return "";
            StringBuilder sb = new StringBuilder();
            foreach (ResourceAmount m in list)
            {
                if (m.resource == null || m.amount <= 0) continue;
                if (sb.Length > 0) sb.Append(", ");
                long have = ctx?.Inventory != null ? ctx.Inventory.GetAmount(m.resource) : 0L;
                sb.Append($"{Count(m.amount)} {m.resource.DisplayName}{(have < m.amount ? $" (have {Count(have)})" : "")}");
            }
            return sb.ToString();
        }

        /// <summary>"24,546"; from a million on like money ("1.2M").</summary>
        public static string Count(double amount) =>
            amount < 1e6 ? amount.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture) : new BigNumber(amount).ToString();

        /// <summary>A wagon's special effects plus its train-wide stat changes, e.g. "+50% fares on long trips · -5% Speed".</summary>
        public static string WagonEffects(WagonDef def, int level)
        {
            if (def == null) return "";
            string fx = def.DescribeEffects(level);
            string mods = def.Modifiers != null && def.Modifiers.Count > 0 ? TechTreeManager.DescribeEffects(def.Modifiers) : "";
            if (string.IsNullOrEmpty(fx)) return mods;
            return string.IsNullOrEmpty(mods) ? fx : $"{fx}, {mods}";
        }

        /// <summary>True in the Editor and Development builds; debug tools are hidden otherwise.</summary>
        public static bool IsDevBuild => UnityEngine.Application.isEditor || UnityEngine.Debug.isDebugBuild;
    }
}
