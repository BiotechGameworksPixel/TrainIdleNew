using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.Game;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.Editor
{
    /// <summary>
    /// Is every locomotive type worth choosing? Compares each model with the all-rounder of its tier on a sample of lines with
    /// 2 to 5 stops, each pulling the wagons that pay best there, using the game's own line estimate. Changes nothing.
    /// "usual" is the middle line of the sample, "home" its best tenth. Report: Temp/LocomotiveTypes.txt.
    /// Not counted: research, build ranks, standing orders and the town growth of tankers.
    /// </summary>
    public static class LocomotiveTypeCheck
    {
        public const string ResultPath = "Temp/LocomotiveTypes.txt";
        private const int Lines = 110;

        [MenuItem("TrainIdle/Tests/Compare Locomotive Types", priority = 60)]
        public static void RunFromMenu() => Debug.Log(Run());

        public static string Run()
        {
            double started = EditorApplication.timeSinceStartup;
            List<LocomotiveDef> locos = Load<LocomotiveDef>();
            List<WagonDef> wagons = Load<WagonDef>();
            List<StationDef> stations = Load<StationDef>();
            List<TrackDef> tracks = Load<TrackDef>();
            GameBalance balance = Load<GameBalance>().First();
            StringBuilder report = new StringBuilder();

            // Tier 4 has no all-rounder: one step further from the Diesel Workhorse, only for this comparison.
            LocomotiveDef standard4 = UnityEngine.Object.Instantiate(locos.First(l => l.Id == "diesel_workhorse"));
            Set(standard4, "id", "standard4");
            Set(standard4, "baseSpeed", 33f);
            Set(standard4, "acceleration", 19f);
            Set(standard4, "passengerSlots", 6);
            Set(standard4, "cargoSlots", 4);
            Set(standard4, "restMinutes", 9.5f);
            Set(standard4, "set", locos.First(l => l.Id == "electric_express").Set);
            locos.Add(standard4);

            DefinitionDatabase db = ScriptableObject.CreateInstance<DefinitionDatabase>();
            db.SetDefinitions(locos.Cast<GameDefinition>().Concat(wagons).Concat(stations).Concat(tracks).ToList());
            try
            {
                RailNetwork network = RailNetwork.FromDatabase(db);
                List<List<string>> lines = SampleLines(tracks);
                for (int tier = 1; tier <= 4; tier++)
                {
                    DevelopmentManager towns = TownsAtLevel(stations, tier * 2);
                    FleetManager fleet = new FleetManager(db, balance, network, new Wallet(), towns);
                    int level = 3 + tier;
                    LocomotiveDef standard = locos.First(l => l.Id == new[] { "", "iron_mare", "steel_duke", "diesel_workhorse", "standard4" }[tier]);
                    List<WagonDef> pool = wagons.Where(w => w.Set != null && w.Set.Tier == tier && w.Category != WagonCategory.Special &&
                                                            w.Kind != WagonKind.Crafting && w.Kind != WagonKind.DiningSalon).ToList();
                    double[] usual = lines.Select(l => Best(fleet, standard, pool, level, l, out _)).ToArray();
                    report.AppendLine($"Tier {tier}, everything at Lv.{level}, towns at Lv.{towns.GetStationLevel(stations[0])}. {standard.DisplayName} = 1.00");
                    foreach (LocomotiveDef loco in locos.Where(l => l.Set != null && l.Set.Tier == tier && l != standard).OrderBy(l => l.Role))
                    {
                        List<(double ratio, int line, string wagons)> r = new List<(double, int, string)>();
                        for (int i = 0; i < lines.Count; i++) r.Add((Best(fleet, loco, pool, level, lines[i], out string with) / usual[i], i, with));
                        r.Sort((a, b) => a.ratio.CompareTo(b.ratio));
                        var best = r[r.Count - 1];
                        report.AppendLine($"  {loco.Role,-14} {loco.Id,-20} worst {r[0].ratio:0.00}  usual {r[r.Count / 2].ratio:0.00}  home {r[r.Count * 9 / 10].ratio:0.00}  best {best.ratio:0.00}  " +
                                          $"{string.Join(" > ", lines[best.line])} with {best.wagons}");
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(standard4);
                UnityEngine.Object.DestroyImmediate(db);
            }
            report.AppendLine($"{EditorApplication.timeSinceStartup - started:0.0} s");
            File.WriteAllText(ResultPath, report.ToString());
            return report.ToString();
        }

        /// <summary>Net money per minute with the passenger and the cargo wagon that pay best on this line.</summary>
        private static double Best(FleetManager fleet, LocomotiveDef loco, List<WagonDef> pool, int level, List<string> stops, out string with)
        {
            double Pay(WagonDef passenger, WagonDef cargo)
            {
                TrainState t = new TrainState
                {
                    id = -1, locomotiveId = loco.Id, locomotiveLevel = level, autoStoreMaterialsAtStop = true,
                    route = new RouteData { mode = RouteMode.PingPong, stops = stops }
                };
                if (passenger != null) for (int i = 0; i < loco.PassengerSlots; i++) t.wagons.Add(new WagonState { defId = passenger.Id, level = level });
                if (cargo != null) for (int i = 0; i < loco.CargoSlots; i++) t.wagons.Add(new WagonState { defId = cargo.Id, level = level });
                return fleet.EstimateLine(t).IncomePerMinute.ToDouble();
            }
            WagonDef Pick(WagonCategory category, int slots) => slots <= 0 ? null : pool.Where(w => w.Category == category && loco.CanPull(w))
                .OrderByDescending(w => category == WagonCategory.Passenger ? Pay(w, null) : Pay(null, w)).FirstOrDefault();
            WagonDef p = Pick(WagonCategory.Passenger, loco.PassengerSlots), c = Pick(WagonCategory.Cargo, loco.CargoSlots);
            with = $"{(p != null ? p.Id : "-")} + {(c != null ? c.Id : "-")}";
            return Pay(p, c);
        }

        private static List<List<string>> SampleLines(List<TrackDef> tracks)
        {
            Dictionary<string, List<string>> next = new Dictionary<string, List<string>>();
            void Join(string a, string b)
            {
                if (!next.TryGetValue(a, out List<string> l)) next[a] = l = new List<string>();
                l.Add(b);
            }
            foreach (TrackDef t in tracks) { Join(t.StationA.Id, t.StationB.Id); Join(t.StationB.Id, t.StationA.Id); }
            List<List<string>> all = new List<List<string>>();
            void Walk(List<string> stops)
            {
                if (stops.Count >= 2 && string.CompareOrdinal(stops[0], stops[stops.Count - 1]) < 0) all.Add(new List<string>(stops));
                if (stops.Count == 5) return;
                foreach (string n in next[stops[stops.Count - 1]])
                {
                    if (stops.Contains(n)) continue;
                    stops.Add(n);
                    Walk(stops);
                    stops.RemoveAt(stops.Count - 1);
                }
            }
            foreach (string s in next.Keys.OrderBy(s => s, StringComparer.Ordinal)) Walk(new List<string> { s });
            System.Random random = new System.Random(5); // the same lines every time
            return all.OrderBy(_ => random.Next()).Take(Lines).ToList();
        }

        private static DevelopmentManager TownsAtLevel(List<StationDef> stations, int level)
        {
            DevelopmentManager towns = new DevelopmentManager();
            for (double cargo = 1d; cargo < 1e12d; cargo *= 1.3d)
            {
                string amount = cargo.ToString("R", CultureInfo.InvariantCulture);
                towns.Restore("{\"stations\":[" + string.Join(",", stations.Select(s => $"{{\"id\":\"{s.Id}\",\"cargo\":{amount}}}")) + "],\"regions\":[]}");
                if (towns.GetStationLevel(stations[0]) >= level) break;
            }
            return towns;
        }

        private static List<T> Load<T>() where T : UnityEngine.Object =>
            AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets/_Project/Data" })
                .Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g))).Where(a => a != null).ToList();

        private static void Set(object target, string field, object value)
        {
            for (Type t = target.GetType(); t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
                if (f == null) continue;
                f.SetValue(target, value);
                return;
            }
        }
    }
}
