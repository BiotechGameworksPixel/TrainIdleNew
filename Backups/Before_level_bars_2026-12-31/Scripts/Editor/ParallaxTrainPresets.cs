using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Example trains for the Parallax Simulator, built from the old TrainIdler sprites in
    /// Art/Trains/TrainIdler. Preview only — nothing here changes the game's locomotive / wagon defs.
    /// </summary>
    public static class ParallaxTrainPresets
    {
        public const string Folder = "Assets/_Project/Art/Trains/TrainIdler";

        public sealed class Car
        {
            public Sprite[] Frames;   // 1 = still, more = animated (wheels)
            public float Lift;        // source pixels of empty space under the wheels
        }

        public sealed class Preset
        {
            public string Name;
            public readonly List<Car> Cars = new List<Car>(); // front (locomotive) first
            public bool IsValid => Cars.Count > 0 && Cars[0].Frames.Length > 0;
        }

        private struct CarSpec
        {
            public string Sheet; public string[] Slices; public float Lift;
            public CarSpec(string sheet, float lift, params string[] slices) { Sheet = sheet; Lift = lift; Slices = slices; }
        }

        private static readonly string[] Anim1 = Frames("OlderTrain1Animation", 6);
        private static readonly string[] Anim2 = Frames("OlderTrain2Animation", 6);

        private static readonly (string name, CarSpec[] cars)[] Specs =
        {
            ("Steam + covered wagons", new[]
            {
                new CarSpec("OlderTrain1Animation", 7f, Anim1),
                new CarSpec("WagonOlder", 0f, "WagonOlder_0"),
                new CarSpec("WagonOlder", 0f, "WagonOlder_1"),
                new CarSpec("WagonOlder", 0f, "WagonOlder_2"),
            }),
            ("Old passenger", new[]
            {
                new CarSpec("OldTrainLocomotive", 0f, "OldTrainLocomotive"),
                new CarSpec("OldTrainWagon", 0f, "OldTrainWagon"),
                new CarSpec("OldTrainWagon", 0f, "OldTrainWagon"),
            }),
            ("Steam freight + caboose", new[]
            {
                new CarSpec("OlderTrain2Animation", 7f, Anim2),
                new CarSpec("FreightWagons", 0f, "FreightWagons_4"),
                new CarSpec("FreightWagons", 0f, "FreightWagons_5"),
                new CarSpec("WagonsOld", 0f, "WagonsOld_1"),
                new CarSpec("OlderLocomotives", 0f, "OlderLocomotives_1"),
            }),
            ("Logging", new[]
            {
                new CarSpec("OlderTrain1Animation", 7f, Anim1),
                new CarSpec("LogWagons", 0f, "LogWagons_3"),
                new CarSpec("LogWagons", 0f, "LogWagons_4"),
                new CarSpec("OlderLocomotives", 0f, "OlderLocomotives_0"),
            }),
            ("Diesel passenger", new[]
            {
                new CarSpec("WagonsNew", 0f, "WagonsNew_4"),
                new CarSpec("WagonsNew", 0f, "WagonsNew_3"),
                new CarSpec("WagonsNew", 0f, "WagonsNew_8"),
                new CarSpec("WagonsNew", 0f, "WagonsNew_2"),
            }),
            ("Modern intercity", new[]
            {
                new CarSpec("WagonsMidShin", 0f, "WagonsMidShin_4"),
                new CarSpec("WagonsMidShin", 0f, "WagonsMidShin_3"),
                new CarSpec("WagonsMidShin", 0f, "WagonsMidShin_2"),
            }),
            ("Bullet train", new[]
            {
                new CarSpec("WagonsShin", 0f, "WagonsShin_2"),
                new CarSpec("WagonsShin", 0f, "WagonsShin_1"),
                new CarSpec("WagonsShin", 0f, "WagonsShin_0"),
            }),
        };

        private static List<Preset> cache;

        private static string[] Frames(string sheet, int n)
        {
            string[] r = new string[n];
            for (int i = 0; i < n; i++) r[i] = sheet + "_" + i;
            return r;
        }

        public static IReadOnlyList<Preset> All
        {
            get
            {
                if (cache == null || cache.Exists(p => !p.IsValid || p.Cars[0].Frames[0] == null)) cache = Build();
                return cache;
            }
        }

        public static void Reload() => cache = null;

        private static List<Preset> Build()
        {
            List<Preset> result = new List<Preset>();
            Dictionary<string, Dictionary<string, Sprite>> sheets = new Dictionary<string, Dictionary<string, Sprite>>();
            foreach ((string name, CarSpec[] cars) in Specs)
            {
                Preset p = new Preset { Name = name };
                foreach (CarSpec c in cars)
                {
                    Dictionary<string, Sprite> sheet = Sheet(sheets, c.Sheet);
                    List<Sprite> frames = new List<Sprite>();
                    foreach (string s in c.Slices)
                        if (sheet.TryGetValue(s, out Sprite sp)) frames.Add(sp);
                    if (frames.Count > 0) p.Cars.Add(new Car { Frames = frames.ToArray(), Lift = c.Lift });
                }
                if (p.IsValid) result.Add(p);
            }
            return result;
        }

        private static Dictionary<string, Sprite> Sheet(Dictionary<string, Dictionary<string, Sprite>> cacheBySheet, string sheet)
        {
            if (cacheBySheet.TryGetValue(sheet, out Dictionary<string, Sprite> d)) return d;
            d = new Dictionary<string, Sprite>();
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath($"{Folder}/{sheet}.png"))
                if (o is Sprite s) d[s.name] = s;
            cacheBySheet[sheet] = d;
            return d;
        }
    }
}
