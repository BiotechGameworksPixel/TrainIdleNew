using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>Tries a kit out and says what is missing or never used (Building Maker).</summary>
    public static class BuildingKitCheck
    {
        public struct Problem
        {
            public bool Serious;
            public string Message;
            /// <summary>The part it is about (id), or null.</summary>
            public string Part;
        }

        public sealed class Report
        {
            public int Tried, Made;
            /// <summary>In how many of the tried houses each part is (by id).</summary>
            public readonly Dictionary<string, int> Used = new Dictionary<string, int>();
            public readonly List<Problem> Problems = new List<Problem>();

            /// <summary>Share of the houses with this part (0..1).</summary>
            public float Share(string part) => Made > 0 && part != null && Used.TryGetValue(part, out int n) ? n / (float)Made : 0f;
        }

        public static Report Check(BuildingKitDef kit, int tries = 200)
        {
            Report r = new Report();
            if (kit == null) return r;
            void Add(bool serious, string message, BuildingPart part = null) => r.Problems.Add(new Problem { Serious = serious, Message = message, Part = part?.id });

            bool whole = kit.parts.Exists(p => p != null && p.Usable && p.kind == BuildingPartKind.WholeHouse);
            bool ground = kit.parts.Exists(p => p != null && p.Usable && p.kind == BuildingPartKind.GroundFloor);
            int unsorted = kit.parts.Count(p => p != null && p.kind == BuildingPartKind.NotSorted);
            if (unsorted > 0) Add(false, unsorted == 1 ? "One sprite isn't sorted yet: say what it is." : $"{unsorted} sprites aren't sorted yet: say what they are.", kit.parts.Find(p => p != null && p.kind == BuildingPartKind.NotSorted));
            foreach (BuildingPart p in kit.parts)
                if (p != null && p.enabled && p.sprite == null) Add(false, $"“{p.Label}” has no sprite.", p);
            if (!ground)
            {
                if (!whole) Add(true, "No ground floor yet: every house starts with one.");
                return r;
            }

            // Houses at an angle: faces that were forgotten, and faces nothing is drawn for.
            List<BuildingPart> walls = kit.parts.FindAll(p => p != null && p.Usable && p.IsWall);
            if (walls.Exists(p => p.HasFaces))
            {
                foreach (BuildingPart p in walls)
                    if (!p.HasFaces) Add(false, $"“{p.Label}” has no faces marked: all of it counts as front.", p);
                foreach (BuildingFace f in new[] { BuildingFace.Front, BuildingFace.Side })
                    if (walls.Exists(p => p.takesWindows && p.faces.Exists(r => r.face == f)) && kit.parts.Exists(p => p != null && p.Usable && p.kind == BuildingPartKind.Window)
                        && !kit.parts.Exists(p => p != null && p.Usable && p.kind == BuildingPartKind.Window && p.Fits(f)))
                        Add(false, $"No window is drawn for {(f == BuildingFace.Side ? "side" : "front")} faces: they stay empty.");
            }

            Dictionary<string, int> reasons = new Dictionary<string, int>();
            HashSet<string> inHouse = new HashSet<string>();
            for (int i = 0; i < tries; i++)
            {
                r.Tried++;
                BuildingPlan plan = BuildingGenerator.Make(kit, i * 131 + 7, default, out string why);
                if (plan == null)
                {
                    if (why != null) reasons[why] = reasons.TryGetValue(why, out int n) ? n + 1 : 1;
                    continue;
                }
                r.Made++;
                inHouse.Clear();
                foreach (BuildingPiece piece in plan.pieces) inHouse.Add(piece.part);
                foreach (string id in inHouse) r.Used[id] = r.Used.TryGetValue(id, out int n) ? n + 1 : 1;
            }
            string most = reasons.Count > 0 ? reasons.OrderByDescending(k => k.Value).First().Key : null;
            if (r.Made == 0) { Add(true, "No house works out. " + most); return r; }
            if (r.Made < r.Tried * 0.9f) Add(false, $"{Mathf.RoundToInt(100f * (r.Tried - r.Made) / r.Tried)}% of the houses don't work out. {most}");

            foreach (BuildingPart p in kit.parts)
            {
                if (p == null || !p.Usable || p.kind == BuildingPartKind.WholeHouse || r.Used.ContainsKey(p.id)) continue;
                bool extra = p.kind == BuildingPartKind.OnRoof || p.kind == BuildingPartKind.OnWall || p.kind == BuildingPartKind.Beside;
                if (extra && p.share <= 0f) continue;
                string why = NoFace(walls, p);
                if (why != null) { Add(false, $"“{p.Label}” is never used. {why}", p); continue; }
                bool possible = false;
                for (int i = 0; i < 6 && !possible; i++) possible = BuildingGenerator.Make(kit, i * 977 + 3, new BuildingWish { Must = p }, out why) != null;
                if (!possible) Add(false, $"“{p.Label}” is never used. {why}", p);
            }
            return r;
        }

        /// <summary>Why no wall has a place for a door, window or sign that is drawn for one face, or null.</summary>
        private static string NoFace(List<BuildingPart> walls, BuildingPart p)
        {
            if (!p.SitsOnFace) return null;
            string name = p.face == BuildingFace.Side ? "side" : p.face == BuildingFace.Front ? "front" : "marked";
            List<BuildingPart> able = walls.FindAll(w => w.TakesFaceOf(p) && (p.kind != BuildingPartKind.Door || w.kind == BuildingPartKind.GroundFloor));
            if (able.Count == 0) return $"No {(p.kind == BuildingPartKind.Door ? "ground floor" : "wall")} has a {name} face.";
            if (able.Exists(w => !w.HasFaces || w.width != BuildingPartWidth.OnePiece)) return null; // can be any width
            int widest = 0;
            foreach (BuildingPart w in able) foreach (BuildingFaceRegion r in w.faces) if (p.Fits(r.face)) widest = Mathf.Max(widest, r.width);
            int past = p.kind == BuildingPartKind.Window ? 0 : 2 * Mathf.Max(0, p.overhang);
            return p.W > widest + past ? $"It's {p.W} pixels wide, the widest {name} face only {widest}." : null;
        }

        /// <summary>
        /// Why two parts can't be in one house, or null when they can. Sizes only matter for what stands on each other.
        /// </summary>
        public static string WhyNot(BuildingKitDef kit, BuildingPart a, BuildingPart b)
        {
            if (kit == null || a == null || b == null) return null;
            if (!BuildingKitDef.GoTogether(a, b))
                return a.never.Contains(b.id) || b.never.Contains(a.id) ? "Switched off by hand." : $"Different styles: {string.Join(", ", a.styles)} / {string.Join(", ", b.styles)}.";
            BuildingPart wall = a.IsWall ? a : b.IsWall ? b : null, other = wall == a ? b : a;
            if (wall == null) return null;
            bool any = wall.CanStretch || wall.width == BuildingPartWidth.SideBySide;
            if (other.kind == BuildingPartKind.Roof && !any && !BuildingGenerator.RoofFits(kit, other, wall.W))
                return other.W < wall.W ? $"Too narrow: {other.W} pixels on a wall of {wall.W}." : $"Too wide: {other.W} pixels on a wall of {wall.W}.";
            if (other.SitsOnFace && !wall.TakesFaceOf(other)) return $"“{wall.Label}” has no {(other.face == BuildingFace.Side ? "side" : "front")} face.";
            if (a.kind != b.kind && other.IsWall)
            {
                int Storey(BuildingPart p) => p.kind == BuildingPartKind.GroundFloor ? 0 : p.kind == BuildingPartKind.Floor ? 1 : 2;
                BuildingPart below = Storey(a) < Storey(b) ? a : b, above = below == a ? b : a;
                bool belowAny = below.CanStretch || below.width == BuildingPartWidth.SideBySide;
                if (!belowAny && !BuildingGenerator.WallFits(kit, above, below.W)) return $"The widths don't match: {above.W} pixels on {below.W}.";
            }
            if (other.kind == BuildingPartKind.Door && wall.kind == BuildingPartKind.GroundFloor && other.H > wall.H) return $"Too high: {other.H} pixels in a wall of {wall.H}.";
            if (other.kind == BuildingPartKind.Window && other.H > wall.H - 1) return $"Too high: {other.H} pixels in a wall of {wall.H}.";
            return null;
        }
    }
}
