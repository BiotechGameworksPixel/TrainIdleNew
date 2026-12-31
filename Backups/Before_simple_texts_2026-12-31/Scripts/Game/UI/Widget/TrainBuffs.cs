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
        public Buff(string text, bool good, string drawback = null) { Text = text; Good = good; Drawback = drawback; }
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
            TrainStats stats = ctx.Fleet.GetStats(train);
            if (line.IsValid && line.StationBonus >= 0.005d) list.Add(new Buff($"+{line.StationBonus * 100d:0}% pay: {line.Stations} stations", true));
            if (loco != null) AddBuild(ctx, list, loco.Role, null);
            if (loco != null) AddEvents(ctx, list, loco.Role, null);

            GameBalance bal = ctx.Balance;
            double checkUp = ctx.Fleet.GetOverhaulMinutesLeft(train);
            if (bal != null && checkUp > 0d)
                list.Add(new Buff($"+{bal.overhaulSpeedBonus * 100f:0}% speed, -{(1f - bal.overhaulWearMultiplier) * 100f:0}% wear: Check-Up, {checkUp:0} min", true));

            RouteData route = FleetManager.LineOf(train);
            if (ctx.NewLines != null && route != null)
                foreach (string id in ctx.NewLines.ActiveStations)
                    if (route.stops.Contains(id))
                        list.Add(new Buff($"+{ctx.NewLines.GetBonus(id) * 100d:0}% pay in {UiFormat.Short(ctx.Network.Name(id))}: new station", true));

            string special = UiFormat.TrainEffects(stats);
            if (special.Length > 0) list.Add(new Buff($"Special wagons: {special}", true));

            if (line.IsValid && line.BusyLoss >= 0.005d) list.Add(new Buff($"-{line.BusyLoss * 100d:0}% pay: busy towns", false));
            float slow = ctx.Fleet.GetWearSlowdown(train);
            if (slow >= 0.005f) list.Add(new Buff($"-{slow * 100f:0}% speed: wear", false));
            (double fares, double freight) = ctx.Fleet.GetSlowShares(train);
            if (fares < 0.995d) list.Add(new Buff($"-{(1d - fares) * 100d:0}% fares: bored passengers", false));
            if (freight < 0.995d) list.Add(new Buff($"-{(1d - freight) * 100d:0}% freight pay: too slow", false));

            List<Buff> sorted = list.FindAll(b => b.Good);
            sorted.AddRange(list.FindAll(b => !b.Good));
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
                list.Add(new Buff($"{TechTreeManager.DescribeEffects(new[] { s.Modifier })}: {from}{time}", OccurrenceDef.IsGood(s)));
        }
    }
}
