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
    /// Do the four builds want different lines, and do those cross sectors? For every tier from 2 on, each build's own
    /// locomotives and wagons are tried on every line of up to five towns, with the game's own estimate (standing orders
    /// included, build ranks and research not). Changes nothing. Report: Temp/Sectors.txt.
    /// </summary>
    public static class SectorCheck
    {
        public const string ResultPath = "Temp/Sectors.txt";
        private const int Top = 10;

        private static readonly (string name, LocomotiveRole[] locos, WagonKind[] wagons)[] Builds =
        {
            ("freight", new[] { LocomotiveRole.HeavyHauler }, new[] { WagonKind.HeavyFlatbed, WagonKind.Fullback, WagonKind.Versatile }),
            ("city", new[] { LocomotiveRole.Express, LocomotiveRole.RapidTransit }, new[] { WagonKind.MaxCapacity, WagonKind.Coach }),
            ("tour", new[] { LocomotiveRole.LongRunner, LocomotiveRole.Fullride }, new[] { WagonKind.Sleeper, WagonKind.Tourist, WagonKind.Luxury }),
            ("valley", new[] { LocomotiveRole.SelfSustaining, LocomotiveRole.Shortstack }, new[] { WagonKind.LiquidTanker, WagonKind.Vault, WagonKind.CarefulVan }),
        };

        [MenuItem("TrainIdle/Tests/Compare Builds on the Sectors", priority = 62)]
        public static void RunFromMenu() => Debug.Log(Run());

        public static string Run(double maxSeconds = 55d)
        {
            double started = EditorApplication.timeSinceStartup;
            List<LocomotiveDef> locos = Load<LocomotiveDef>();
            List<WagonDef> wagons = Load<WagonDef>();
            List<StationDef> stations = Load<StationDef>();
            List<TrackDef> tracks = Load<TrackDef>();
            GameBalance balance = Load<GameBalance>().First();
            Dictionary<string, StationDef> town = stations.ToDictionary(s => s.Id);
            DefinitionDatabase db = ScriptableObject.CreateInstance<DefinitionDatabase>();
            db.SetDefinitions(locos.Cast<GameDefinition>().Concat(wagons).Concat(stations).Concat(tracks).ToList());
            StringBuilder sb = new StringBuilder();
            try
            {
                RailNetwork network = RailNetwork.FromDatabase(db);
                List<RouteData> lines = Lines(tracks);
                sb.AppendLine($"{lines.Count} lines. Money per minute of the best line, average of the best {Top}, sectors those cross, towns in them.");
                for (int tier = 2; tier <= 4; tier++)
                {
                    DevelopmentManager towns = new DevelopmentManager();
                    towns.Restore("{\"stations\":[" + string.Join(",", stations.Select(s => $"{{\"id\":\"{s.Id}\",\"cargo\":{CargoFor(s, tier * 2)}}}")) + "],\"regions\":[]}");
                    FleetManager fleet = new FleetManager(db, balance, network, new Wallet(), towns);
                    int level = 3 + tier;
                    sb.AppendLine($"Tier {tier}, everything at Lv.{level}, towns at Lv.{towns.GetStationLevel(stations[0])}");
                    Dictionary<string, HashSet<string>> visited = new Dictionary<string, HashSet<string>>();
                    foreach (var b in Builds)
                    {
                        // A tier without a wagon of the build's own for one half of the train uses the plain one.
                        List<WagonDef> ofTier = wagons.Where(w => w.Set != null && w.Set.Tier == tier).ToList();
                        List<WagonDef> own = ofTier.Where(w => b.wagons.Contains(w.Kind)).ToList();
                        List<WagonDef> people = own.Where(w => w.Category == WagonCategory.Passenger).ToList(), cargo = own.Where(w => w.Category == WagonCategory.Cargo).ToList();
                        if (people.Count == 0) people = ofTier.Where(w => w.Category == WagonCategory.Passenger && w.Kind == WagonKind.Coach).ToList();
                        if (cargo.Count == 0) cargo = ofTier.Where(w => w.Category == WagonCategory.Cargo && w.Kind == WagonKind.Standard).ToList();
                        List<(double pay, RouteData line, string with)> r = new List<(double, RouteData, string)>();
                        List<LocomotiveDef> mine = locos.Where(l => l.Set != null && l.Set.Tier == tier && b.locos.Contains(l.Role)).ToList();
                        foreach (RouteData line in lines)
                        {
                            if (EditorApplication.timeSinceStartup - started > maxSeconds) { sb.AppendLine("STOPPED: out of time, numbers incomplete"); break; }
                            (double pay, RouteData line, string with) best = (0d, line, "");
                            foreach (LocomotiveDef l in mine)
                            {
                                double Pay(WagonDef p, WagonDef c)
                                {
                                    TrainState t = new TrainState { id = -1, locomotiveId = l.Id, locomotiveLevel = level, autoStoreMaterialsAtStop = true, route = line };
                                    if (p != null) for (int i = 0; i < l.PassengerSlots; i++) t.wagons.Add(new WagonState { defId = p.Id, level = level });
                                    if (c != null) for (int i = 0; i < l.CargoSlots; i++) t.wagons.Add(new WagonState { defId = c.Id, level = level });
                                    return fleet.EstimateLine(t).IncomePerMinute.ToDouble();
                                }
                                WagonDef bp = l.PassengerSlots > 0 ? people.Where(l.CanPull).OrderByDescending(w => Pay(w, null)).FirstOrDefault() : null;
                                WagonDef bc = l.CargoSlots > 0 ? cargo.Where(l.CanPull).OrderByDescending(w => Pay(null, w)).FirstOrDefault() : null;
                                double pay = Pay(bp, bc);
                                if (pay > best.pay) best = (pay, line, $"{l.Id}: {(bp != null ? bp.Id : "-")} + {(bc != null ? bc.Id : "-")}");
                            }
                            r.Add(best);
                        }
                        List<(double pay, RouteData line, string with)> top = r.OrderByDescending(x => x.pay).Take(Top).ToList();
                        if (top.Count == 0) { sb.AppendLine($"  {b.name}: no locomotive"); continue; }
                        visited[b.name] = new HashSet<string>(top.SelectMany(x => x.line.stops));
                        double sectors = top.Average(x => x.line.stops.Select(s => town[s].Sector).Distinct().Count());
                        sb.AppendLine($"  {b.name,-8} best {top[0].pay,12:N0}  top {top.Average(x => x.pay),12:N0}  middle {r.OrderBy(x => x.pay).ElementAt(r.Count / 2).pay,12:N0}  sectors {sectors:0.0}  [{top[0].with}]");
                        foreach (var x in top.Take(3)) sb.AppendLine($"           {x.pay,12:N0} {x.line.mode} {string.Join(" > ", x.line.stops)}");
                    }
                    foreach (string a in visited.Keys)
                        foreach (string c in visited.Keys)
                            if (string.CompareOrdinal(a, c) < 0) sb.AppendLine($"  {a} and {c} share {visited[a].Intersect(visited[c]).Count()} of {visited[a].Union(visited[c]).Count()} towns");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(db); }
            sb.AppendLine($"{EditorApplication.timeSinceStartup - started:0.0} s");
            File.WriteAllText(ResultPath, sb.ToString());
            return sb.ToString();
        }

        /// <summary>Freight that brings a town to this level (each level takes 1.5 times the one before).</summary>
        private static string CargoFor(StationDef s, int level)
        {
            double sum = 0d, step = s.TownCargoPerLevel;
            for (int i = 0; i < level; i++) { sum += step; step *= 1.5d; }
            return (sum + 1d).ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>There and back over up to five towns, and every loop of three to five.</summary>
        private static List<RouteData> Lines(List<TrackDef> tracks)
        {
            Dictionary<string, List<string>> next = new Dictionary<string, List<string>>();
            void Join(string a, string b) { if (!next.TryGetValue(a, out List<string> l)) next[a] = l = new List<string>(); l.Add(b); }
            foreach (TrackDef t in tracks) { Join(t.StationA.Id, t.StationB.Id); Join(t.StationB.Id, t.StationA.Id); }
            List<RouteData> all = new List<RouteData>();
            void Walk(List<string> way)
            {
                foreach (string to in next[way[way.Count - 1]])
                {
                    if (way.Count >= 3 && to == way[0] && way.All(s => string.CompareOrdinal(way[0], s) <= 0) && string.CompareOrdinal(way[1], way[way.Count - 1]) < 0)
                        all.Add(new RouteData { mode = RouteMode.Loop, stops = new List<string>(way) });
                    if (way.Contains(to) || way.Count >= 5) continue;
                    way.Add(to);
                    if (string.CompareOrdinal(way[0], to) < 0) all.Add(new RouteData { mode = RouteMode.PingPong, stops = new List<string>(way) });
                    Walk(way);
                    way.RemoveAt(way.Count - 1);
                }
            }
            foreach (string s in next.Keys) Walk(new List<string> { s });
            return all;
        }

        private static List<T> Load<T>() where T : UnityEngine.Object =>
            AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets/_Project/Data" })
                .Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g))).Where(a => a != null).ToList();
    }
}
