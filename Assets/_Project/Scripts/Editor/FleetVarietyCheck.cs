using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.Game;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Is there more than one good answer? Searches the best fleet a player could own in a tier (everything at its level
    /// cap, towns at Lv.10, Auto-Repair on, no research upgrades) and counts how many different lines, locomotives and
    /// wagons it uses. One line or one locomotive means the route puzzle is solved once.
    /// Each train carries one kind of passenger wagon and one kind of cargo wagon.
    /// Menu: TrainIdle ▸ Balance ▸ Fleet Variety Check.
    /// </summary>
    public static class FleetVarietyCheck
    {
        private const string DatabasePath = "Assets/_Project/Data/DefinitionDatabase.asset";
        private const string BalancePath = "Assets/_Project/Data/GameBalance.asset";

        private sealed class Option
        {
            public LocomotiveDef Loco;
            public WagonDef Passenger, Cargo;
            public RouteData Line;
            /// <summary>Money per minute that arrives at each town, at full pay, and the traffic brought there.</summary>
            public double[] PassengerPay, FreightPay, PassengerPoints, FreightPoints;
            public double Rest;
            /// <summary>Money per minute with no other line around.</summary>
            public double Alone;
            public string Route;
        }

        public sealed class Result
        {
            public int Tier, Lines;
            public double Income;
            /// <summary>What the same number of copies of the best single train would earn.</summary>
            public double CopiesIncome;
            public int Routes, Locomotives, WagonKinds;
            public readonly List<string> Trains = new List<string>();
            /// <summary>Best single train of every locomotive, alone on the network.</summary>
            public readonly List<string> BestPerLocomotive = new List<string>();
            /// <summary>Paying wagons of this tier that the best fleet uses / that are the best choice somewhere.</summary>
            public readonly HashSet<string> WagonsUsed = new HashSet<string>();
            public readonly List<string> WagonsNeverBest = new List<string>();

            public override string ToString()
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine($"### Tier {Tier}, {Lines} lines: ${Income:N0}/min, {Routes} different lines, {Locomotives} locomotives, {WagonKinds} wagon models; {Lines} copies of the best train earn {(Income > 0 ? CopiesIncome / Income * 100 : 0):0}% of it");
                foreach (string t in Trains) sb.AppendLine("- " + t);
                sb.AppendLine("Best train of each locomotive, alone:");
                foreach (string t in BestPerLocomotive) sb.AppendLine("- " + t);
                sb.AppendLine($"Wagons never best for any locomotive on any line: {(WagonsNeverBest.Count == 0 ? "none" : string.Join(", ", WagonsNeverBest))}");
                return sb.ToString();
            }
        }

        [MenuItem("TrainIdle/Balance/Fleet Variety Check", priority = 54)]
        public static void RunFromMenu()
        {
            string report = "# Fleet variety\n\n" + string.Join("\n", new[] { (1, 4), (2, 6), (3, 8), (4, 10) }.Select(t => Run(t.Item1, t.Item2).ToString()));
            File.WriteAllText("Temp/FleetVariety.md", report);
            Debug.Log(report);
        }

        public static Result Run(int tier, int lineCount)
        {
            DefinitionDatabase db = AssetDatabase.LoadAssetAtPath<DefinitionDatabase>(DatabasePath);
            GameBalance balance = AssetDatabase.LoadAssetAtPath<GameBalance>(BalancePath);
            RailNetwork network = RailNetwork.FromDatabase(db);
            DevelopmentManager towns = new DevelopmentManager();
            foreach (StationDef s in network.Stations) towns.RecordCargoDelivery(s, 1e7);
            FleetManager fleet = new FleetManager(db, balance, network, new Wallet(), towns, null);
            fleet.UnlockAutoRepair();

            List<string> ids = network.Stations.Select(s => s.Id).ToList();
            List<Option> options = Options(db, balance, fleet, network, ids, tier);
            Result r = new Result { Tier = tier, Lines = lineCount };

            foreach (IGrouping<LocomotiveDef, Option> g in options.GroupBy(o => o.Loco))
            {
                Option best = g.OrderByDescending(o => o.Alone).First();
                r.BestPerLocomotive.Add($"{g.Key.DisplayName}: ${best.Alone:N0}/min, {Name(best.Passenger)} + {Name(best.Cargo)}, {best.Route}");
            }
            HashSet<WagonDef> everBest = new HashSet<WagonDef>();
            foreach (var g in options.GroupBy(o => (o.Loco, o.Route)))
            {
                Option best = g.OrderByDescending(o => o.Alone).First();
                everBest.Add(best.Passenger);
                everBest.Add(best.Cargo);
            }
            r.WagonsNeverBest.AddRange(options.SelectMany(o => new[] { o.Passenger, o.Cargo }).Where(w => w != null && w.Set != null && w.Set.Tier == tier && !everBest.Contains(w)).Distinct().Select(Name));

            // Add the best train one by one, then keep replacing single trains until nothing helps.
            List<Option> chosen = new List<Option>();
            for (int i = 0; i < lineCount; i++) chosen.Add(BestFor(chosen, options, fleet, ids.Count));
            for (int round = 0; round < 20; round++)
            {
                bool better = false;
                for (int i = 0; i < chosen.Count; i++)
                {
                    double before = Total(chosen, fleet, ids.Count);
                    Option old = chosen[i];
                    chosen.RemoveAt(i);
                    chosen.Insert(i, BestFor(chosen, options, fleet, ids.Count));
                    if (Total(chosen, fleet, ids.Count) > before * 1.0001d) better = true;
                    else chosen[i] = old;
                }
                if (!better) break;
            }

            r.Income = Total(chosen, fleet, ids.Count);
            r.CopiesIncome = options.OrderByDescending(o => o.Alone).Take(1).Select(o => Total(Enumerable.Repeat(o, lineCount).ToList(), fleet, ids.Count)).First();
            r.Routes = chosen.Select(o => o.Route).Distinct().Count();
            r.Locomotives = chosen.Select(o => o.Loco).Distinct().Count();
            foreach (Option o in chosen)
                foreach (WagonDef w in new[] { o.Passenger, o.Cargo })
                    if (w != null) r.WagonsUsed.Add(w.Id);
            r.WagonKinds = r.WagonsUsed.Count;
            foreach (var g in chosen.GroupBy(o => $"{o.Loco.DisplayName}, {Name(o.Passenger)} + {Name(o.Cargo)}, {o.Route}").OrderByDescending(g => g.Count()))
                r.Trains.Add($"{g.Count()}× {g.Key}");
            return r;
        }

        private static string Name(WagonDef w) => w != null ? w.DisplayName : "–";

        private static Option BestFor(List<Option> others, List<Option> options, FleetManager fleet, int towns)
        {
            double[] people = new double[towns], freight = new double[towns], peoplePay = new double[towns], freightPay = new double[towns];
            foreach (Option o in others)
                for (int i = 0; i < towns; i++)
                {
                    people[i] += o.PassengerPoints[i]; freight[i] += o.FreightPoints[i];
                    peoplePay[i] += o.PassengerPay[i]; freightPay[i] += o.FreightPay[i];
                }
            Option best = null;
            double top = double.MinValue;
            foreach (Option o in options)
            {
                double v = o.Rest;
                for (int i = 0; i < towns; i++)
                    v += (peoplePay[i] + o.PassengerPay[i]) * fleet.GetBusyPay(people[i] + o.PassengerPoints[i])
                         + (freightPay[i] + o.FreightPay[i]) * fleet.GetBusyPay(freight[i] + o.FreightPoints[i]);
                if (v > top) { top = v; best = o; }
            }
            return best;
        }

        private static double Total(List<Option> trains, FleetManager fleet, int towns)
        {
            double total = trains.Sum(o => o.Rest);
            for (int i = 0; i < towns; i++)
                total += trains.Sum(o => o.PassengerPay[i]) * fleet.GetBusyPay(trains.Sum(o => o.PassengerPoints[i]))
                         + trains.Sum(o => o.FreightPay[i]) * fleet.GetBusyPay(trains.Sum(o => o.FreightPoints[i]));
            return total;
        }

        private static List<Option> Options(DefinitionDatabase db, GameBalance balance, FleetManager fleet, RailNetwork network, List<string> ids, int tier)
        {
            List<Option> list = new List<Option>();
            List<RouteData> lines = AllLines(network);
            List<WagonDef> wagons = db.All<WagonDef>().Where(w => w.Category != WagonCategory.Special && w.Set != null && w.Set.Tier <= tier).ToList();
            const double Blocked = 1e15; // so busy that a town pays nothing

            foreach (LocomotiveDef loco in db.All<LocomotiveDef>().Where(l => l.Set != null && l.Set.Tier == tier))
            {
                List<WagonDef> Fits(WagonCategory c, int slots) => slots <= 0 ? new List<WagonDef> { null }
                    : wagons.Where(w => w.Category == c && loco.CanPullKind(w.Kind)).DefaultIfEmpty(null).ToList();
                foreach (WagonDef p in Fits(WagonCategory.Passenger, loco.PassengerSlots))
                    foreach (WagonDef c in Fits(WagonCategory.Cargo, loco.CargoSlots))
                    {
                        TrainState t = new TrainState { id = -1, name = "probe", locomotiveId = loco.Id, locomotiveLevel = fleet.GetUpgradeLimit(loco), autoRepair = true, autoStoreMaterialsAtStop = true };
                        for (int i = 0; p != null && i < loco.PassengerSlots; i++) t.wagons.Add(new WagonState { defId = p.Id, level = fleet.GetUpgradeLimit(p) });
                        for (int i = 0; c != null && i < loco.CargoSlots; i++) t.wagons.Add(new WagonState { defId = c.Id, level = fleet.GetUpgradeLimit(c) });
                        if (t.wagons.Count == 0) continue;

                        foreach (RouteData line in lines)
                        {
                            // The estimate is a sum over towns, so blocking all but one shows what that town brings.
                            Dictionary<string, TownTraffic> none = ids.ToDictionary(s => s, s => new TownTraffic { Passengers = Blocked, Freight = Blocked });
                            LineEstimate e = fleet.EstimateLine(t, line, none);
                            if (!e.IsValid) continue;
                            Dictionary<string, TownTraffic> traffic = fleet.GetTraffic(t, line);
                            Option o = new Option
                            {
                                Loco = loco, Passenger = p, Cargo = c, Line = line, Rest = e.NetPerMinute.ToDouble(),
                                PassengerPay = new double[ids.Count], FreightPay = new double[ids.Count],
                                PassengerPoints = new double[ids.Count], FreightPoints = new double[ids.Count],
                                Route = string.Join(line.mode == RouteMode.Loop ? " > " : " - ", line.stops.Select(s => network.Name(s).Split(' ')[0])) + (line.mode == RouteMode.Loop ? " (loop)" : "")
                            };
                            foreach (string stop in line.stops)
                            {
                                int i = ids.IndexOf(stop);
                                o.PassengerPoints[i] = traffic[stop].Passengers;
                                o.FreightPoints[i] = traffic[stop].Freight;
                                none[stop] = new TownTraffic { Freight = Blocked };
                                if (p != null) o.PassengerPay[i] = fleet.EstimateLine(t, line, none).NetPerMinute.ToDouble() - o.Rest;
                                none[stop] = new TownTraffic { Passengers = Blocked };
                                if (c != null) o.FreightPay[i] = fleet.EstimateLine(t, line, none).NetPerMinute.ToDouble() - o.Rest;
                                none[stop] = new TownTraffic { Passengers = Blocked, Freight = Blocked };
                            }
                            o.Alone = Total(new List<Option> { o }, fleet, ids.Count);
                            list.Add(o);
                        }
                    }
            }
            return list;
        }

        /// <summary>Every line there and back with up to six towns (three on a big map, or it takes hours), and every loop (all tracks open).</summary>
        private static List<RouteData> AllLines(RailNetwork network)
        {
            List<RouteData> lines = new List<RouteData>();
            Dictionary<string, List<string>> next = new Dictionary<string, List<string>>();
            foreach (TrackDef t in network.Tracks)
                foreach ((string a, string b) in new[] { (t.StationA.Id, t.StationB.Id), (t.StationB.Id, t.StationA.Id) })
                {
                    if (!next.TryGetValue(a, out List<string> to)) next[a] = to = new List<string>();
                    to.Add(b);
                }
            int longest = next.Count > 10 ? 3 : 6;
            void Walk(List<string> way)
            {
                foreach (string to in next[way[way.Count - 1]])
                {
                    if (way.Count >= 3 && to == way[0] && way.All(s => string.CompareOrdinal(way[0], s) <= 0))
                        lines.Add(new RouteData { mode = RouteMode.Loop, stops = new List<string>(way) });
                    if (way.Contains(to)) continue;
                    way.Add(to);
                    if (string.CompareOrdinal(way[0], to) < 0) lines.Add(new RouteData { mode = RouteMode.PingPong, stops = new List<string>(way) });
                    if (way.Count < longest) Walk(way);
                    way.RemoveAt(way.Count - 1);
                }
            }
            foreach (string from in next.Keys) Walk(new List<string> { from });
            return lines;
        }
    }
}
