using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;

namespace TrainIdle.Game.UI
{
    /// <summary>One thing that makes a train better or worse, in a few words: "+10% Fares: City Lines".</summary>
    public readonly struct Buff
    {
        public readonly string Text;
        public readonly bool Good;
        /// <summary>The bad side of something good: "+10% Wear". Null = none.</summary>
        public readonly string Drawback;
        /// <summary>What it changes ("Speed") and by how much (1.12 = +12%), so several can be added up. Null = can't be.</summary>
        public readonly string Stat;
        public readonly double Factor;
        public Buff(string text, bool good, string drawback = null) { Text = text; Good = good; Drawback = drawback; Stat = null; Factor = 1d; }
        public Buff(string stat, double factor, string from, bool moreIsGood = true)
        {
            Stat = stat; Factor = factor; Drawback = null;
            Good = factor >= 1d == moreIsGood;
            Text = $"{Percent(factor)} {stat}{(string.IsNullOrEmpty(from) ? "" : $": {from}")}";
        }

        public static string Percent(double factor) => $"{(factor >= 1d ? "+" : "")}{(factor - 1d) * 100d:0.#}%";
        public override string ToString() => string.IsNullOrEmpty(Drawback) ? Text : $"{Text}, {Drawback}";
    }

    /// <summary>
    /// Collects what works on a train right now, for the Fleet manager. What counts for the whole line and what counts for
    /// one kind of wagon only are kept apart, so nothing is listed twice.
    /// </summary>
    public static class TrainBuffs
    {
        /// <summary>Everything that works on the whole train or its line, the good things first.</summary>
        public static List<Buff> OfLine(GameContext ctx, TrainState train, LineEstimate line)
        {
            List<Buff> list = new List<Buff>();
            LocomotiveDef loco = ctx.Fleet.GetLocomotive(train);
            if (line.IsValid && line.StationBonus >= 0.005d) list.Add(new Buff(Income, 1d + line.StationBonus, $"{line.Stations} stations"));
            if (loco != null) AddBuild(ctx, list, loco.Role, null);
            if (loco != null) AddEvents(ctx, list, loco.Role, null);

            GameBalance bal = ctx.Balance;
            double checkUp = ctx.Fleet.GetOverhaulMinutesLeft(train);
            if (bal != null && checkUp > 0d)
            {
                list.Add(new Buff(Speed, 1d + bal.overhaulSpeedBonus, "Check-Up"));
                list.Add(new Buff(TechTreeManager.StatLabel(StatType.MaintenanceRate), bal.overhaulWearMultiplier, "Check-Up", false));
            }

            RouteData route = FleetManager.LineOf(train);
            if (ctx.NewLines != null && route != null)
                foreach (string id in ctx.NewLines.ActiveStations)
                    if (route.stops.Contains(id))
                        list.Add(new Buff($"{Income} in {UiFormat.Short(ctx.Network.Name(id))}", 1d + ctx.NewLines.GetBonus(id), "new station"));

            if (line.IsValid && line.BusyLoss >= 0.005d) list.Add(new Buff(Income, 1d - line.BusyLoss, "busy towns"));
            float slow = ctx.Fleet.GetWearSlowdown(train);
            if (slow >= 0.005f) list.Add(new Buff(Speed, 1d - slow, "wear"));
            (double fares, double freight) = ctx.Fleet.GetSlowShares(train);
            if (fares < 0.995d) list.Add(new Buff(TechTreeManager.StatLabel(StatType.PassengerPay), fares, "bored passengers"));
            if (freight < 0.995d) list.Add(new Buff(TechTreeManager.StatLabel(StatType.CargoPay), freight, "too slow"));

            List<Buff> sorted = list.FindAll(b => b.Good);
            sorted.AddRange(list.FindAll(b => !b.Good));
            return sorted;
        }

        private static string Income => TechTreeManager.StatLabel(StatType.MoneyMultiplier);
        private static string Speed => TechTreeManager.StatLabel(StatType.Speed);

        /// <summary>One entry per stat, whatever it comes from: "+42% Income", "-6% Speed". What adds up to nothing is left out.</summary>
        public static List<Buff> Totals(List<Buff> list)
        {
            List<Buff> totals = new List<Buff>();
            HashSet<string> done = new HashSet<string>();
            foreach (Buff b in list)
            {
                if (b.Stat == null) { totals.Add(b); continue; }
                if (!done.Add(b.Stat)) continue;
                double factor = 1d;
                foreach (Buff same in list) if (same.Stat == b.Stat) factor *= same.Factor;
                if (System.Math.Abs(factor - 1d) >= 0.005d) totals.Add(new Buff(b.Stat, factor, null, b.Good == b.Factor >= 1d));
            }
            List<Buff> sorted = totals.FindAll(b => b.Good);
            sorted.AddRange(totals.FindAll(b => !b.Good));
            return sorted;
        }

        /// <summary>What works on this kind of wagon only: build paths and events.</summary>
        public static List<Buff> OfWagon(GameContext ctx, TrainState train, WagonDef wagon)
        {
            List<Buff> list = new List<Buff>();
            LocomotiveDef loco = ctx.Fleet.GetLocomotive(train);
            if (loco == null || wagon == null) return list;
            AddBuild(ctx, list, loco.Role, wagon);
            AddEvents(ctx, list, loco.Role, wagon);
            return list;
        }

        /// <summary>The researched upgrades of a model, each with its rank and what it does: "Seat Layout 2/3: +16% Seats".</summary>
        public static List<Buff> OfUpgrades(TechTreeManager tech, GameDefinition model, out int researched, out int all)
        {
            List<Buff> list = new List<Buff>();
            researched = all = 0;
            TechSlot slot = tech != null && model != null ? tech.FindSlotForItem(model, out _) : null;
            if (slot == null || slot.upgrades == null) return list;
            HashSet<string> choices = new HashSet<string>();
            foreach (TechUpgrade u in slot.upgrades)
            {
                if (u == null) continue;
                if (string.IsNullOrEmpty(u.line) || choices.Add(u.line)) all++; // of the upgrades in a line you only get one
                int rank = tech.GetUpgradeRank(u.id);
                if (rank <= 0) continue;
                researched++;
                List<StatModifier> good = new List<StatModifier>(), bad = new List<StatModifier>();
                if (u.effects != null)
                    foreach (StatModifier m in u.effects)
                        (OccurrenceDef.IsGood(new BuildEffect { stat = m.stat, op = m.op, value = m.value }) ? good : bad).Add(Times(m, rank));
                string what = TechTreeManager.DescribeEffects(good);
                list.Add(new Buff($"{u.displayName}{(u.maxRank > 1 ? $" {rank}/{u.maxRank}" : "")}{(what.Length > 0 ? $": {what}" : "")}", true,
                    TechTreeManager.DescribeEffects(bad)));
            }
            return list;
        }

        private static StatModifier Times(StatModifier m, int rank)
        {
            m.value = m.op == ModifierOp.Add ? m.value * rank : UnityEngine.Mathf.Pow(m.value, rank);
            return m;
        }

        // ---- Build ranks and events: a list of BuildEffects with a name

        private static void AddBuild(GameContext ctx, List<Buff> list, LocomotiveRole role, WagonDef wagon)
        {
            TechTreeDef tree = ctx.Tech != null ? ctx.Tech.GetTree(TechTab.Builds) : null;
            if (tree == null) return;
            List<string> paths = new List<string>();
            Dictionary<string, List<BuildEffect>> perPath = new Dictionary<string, List<BuildEffect>>();
            foreach (TechSlot s in tree.Slots)
            {
                if (s == null || s.kind != TechSlotKind.BuildRank || s.fleetEffects == null || !ctx.Tech.IsSlotResearched(s.id)) continue;
                string path = s.laneId ?? "";
                if (!perPath.TryGetValue(path, out List<BuildEffect> effects)) { perPath[path] = effects = new List<BuildEffect>(); paths.Add(path); }
                effects.AddRange(s.fleetEffects);
            }
            foreach (string path in paths) AddEffects(list, perPath[path], role, wagon, ctx.Tech.PathName(path), "");
        }

        private static void AddEvents(GameContext ctx, List<Buff> list, LocomotiveRole role, WagonDef wagon)
        {
            if (ctx.Occurrences == null) return;
            foreach (ActiveOccurrence a in ctx.Occurrences.Active)
            {
                if (a == null || a.Definition == null || a.Choice == null || a.Choice.effects == null) continue;
                AddEffects(list, a.Choice.effects.FindAll(e => e != null && OccurrenceDef.Allowed(e.stat)), role, wagon,
                    a.Definition.DisplayName, $", {System.Math.Ceiling(a.SecondsLeft / 60d):0} min");
            }
        }

        /// <summary>One entry per stat: the ranks of a path add up.</summary>
        private static void AddEffects(List<Buff> list, List<BuildEffect> effects, LocomotiveRole role, WagonDef wagon, string from, string time)
        {
            List<BuildEffect> sums = new List<BuildEffect>();
            foreach (BuildEffect e in effects)
            {
                if (e == null || !e.AppliesTo(role) || e.stat == StatType.BuildPrice) continue; // the price of the next thing is nothing on this train
                bool perKind = e.kinds != null && e.kinds.Count > 0;
                if (wagon == null ? perKind : !perKind || !e.kinds.Contains(wagon.Kind)) continue;
                BuildEffect sum = sums.Find(s => s.stat == e.stat && s.op == e.op);
                if (sum == null) sums.Add(new BuildEffect { stat = e.stat, op = e.op, value = e.value });
                else if (e.op == ModifierOp.Multiply) sum.value *= e.value;
                else sum.value += e.value;
            }
            foreach (BuildEffect s in sums)
                list.Add(s.op == ModifierOp.Multiply
                    ? new Buff(TechTreeManager.StatLabel(s.stat), s.value, from + time, OccurrenceDef.IsGood(s) == s.value >= 1f)
                    : new Buff($"{TechTreeManager.DescribeEffects(new[] { s.Modifier })}: {from}{time}", OccurrenceDef.IsGood(s)));
        }
    }
}
