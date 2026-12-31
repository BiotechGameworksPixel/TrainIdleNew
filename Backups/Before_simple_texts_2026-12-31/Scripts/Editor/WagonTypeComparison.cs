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
    /// What each wagon model earns against the plain coach / boxcar of its tier: three of a kind behind the tier's standard
    /// locomotive, on every track of the map, at Lv.0 in a fresh game. Changes nothing; writes Temp/WagonTypes.txt.
    /// </summary>
    public static class WagonTypeComparison
    {
        public const string ResultPath = "Temp/WagonTypes.txt";

        [MenuItem("TrainIdle/Tests/Compare Wagon Types")]
        public static void RunFromMenu() => Debug.Log(Run());

        public static string Run()
        {
            DefinitionDatabase db = AssetDatabase.LoadAssetAtPath<DefinitionDatabase>("Assets/_Project/Data/DefinitionDatabase.asset");
            GameBalance balance = AssetDatabase.LoadAssetAtPath<GameBalance>("Assets/_Project/Data/GameBalance.asset");
            string save = Path.Combine(Path.GetTempPath(), $"trainidle_wagons_{System.Guid.NewGuid():N}.json");
            GameContext ctx = new GameContext(db, balance, new SystemTimeProvider(), new SaveSystem(save));
            StringBuilder sb = new StringBuilder("Income of three wagons ÷ three plain wagons of the tier (coach or boxcar), per track.\n");
            try
            {
                ctx.Fleet.EnsureStarterFleet(true);
                List<TrackDef> tracks = db.All<TrackDef>().Where(t => t.StationA != null && t.StationB != null).ToList();
                foreach (WagonDef w in db.All<WagonDef>().Where(x => x.Category != WagonCategory.Special && x.Set != null)
                             .OrderBy(x => x.Set.Tier).ThenBy(x => x.Category).ThenBy(x => x.Kind))
                {
                    int tier = w.Set.Tier;
                    LocomotiveDef loco = db.All<LocomotiveDef>().Where(l => l.Set != null && l.Role == LocomotiveRole.Standard && l.Set.Tier <= tier)
                        .OrderByDescending(l => l.Set.Tier).First();
                    WagonKind plainKind = w.Category == WagonCategory.Passenger ? WagonKind.Coach : WagonKind.Standard;
                    WagonDef plain = db.All<WagonDef>().First(x => x.Set != null && x.Set.Tier == tier && x.Category == w.Category && x.Kind == plainKind);
                    if (plain == w) continue;
                    List<(double ratio, string track)> r = tracks
                        .Select(t => (Money(ctx, loco, t, w) / System.Math.Max(1e-9, Money(ctx, loco, t, plain)), t.Id.Replace("track_", "")))
                        .OrderBy(x => x.Item1).ToList();
                    sb.AppendLine($"T{tier} {w.Id,-22} {w.Kind,-12} low {r[0].ratio:0.00}  median {r[r.Count / 2].ratio:0.00}  best " +
                                  string.Join(", ", r.AsEnumerable().Reverse().Take(4).Select(x => $"{x.ratio:0.00} {x.track}")));
                }
            }
            finally
            {
                ctx.Dispose();
                new SaveSystem(save).Delete();
            }
            File.WriteAllText(ResultPath, sb.ToString());
            return sb.ToString();
        }

        private static double Money(GameContext ctx, LocomotiveDef loco, TrackDef track, WagonDef wagon)
        {
            TrainState t = new TrainState { id = 9000, sketchOf = ctx.Fleet.Trains[0].id, locomotiveId = loco.Id, autoStoreMaterialsAtStop = true };
            for (int i = 0; i < 3; i++) t.wagons.Add(new WagonState { defId = wagon.Id });
            t.route.stops.Add(track.StationA.Id);
            t.route.stops.Add(track.StationB.Id);
            return ctx.Fleet.EstimateIncomePerMinute(t).ToDouble();
        }
    }
}
