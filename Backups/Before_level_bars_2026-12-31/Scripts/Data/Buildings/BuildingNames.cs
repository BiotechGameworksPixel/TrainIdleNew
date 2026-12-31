using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace TrainIdle.Data
{
    /// <summary>
    /// Works out what a building sprite is from its name ("Roof_Red", "wall-brick-left", "ShopSign2"), so a whole folder can
    /// be dropped into the Building Maker at once. Only a first guess: everything can be changed there.
    /// </summary>
    public static class BuildingNames
    {
        /// <summary>"Wall_BrickLeft2" → wall, brick, left.</summary>
        public static List<string> Words(string name)
        {
            List<string> words = new List<string>();
            StringBuilder word = new StringBuilder();
            char before = '\0';
            foreach (char c in name ?? "")
            {
                bool letter = char.IsLetter(c);
                if (word.Length > 0 && (!letter || (char.IsUpper(c) && char.IsLower(before)))) { words.Add(word.ToString()); word.Clear(); }
                if (letter) word.Append(char.ToLowerInvariant(c));
                before = c;
            }
            if (word.Length > 0) words.Add(word.ToString());
            return words;
        }

        /// <summary>A word that starts or ends with one of the keys (flowerbox, firstfloor); keys with "=" have to match exactly.</summary>
        private static bool Has(List<string> words, params string[] keys)
        {
            foreach (string w in words)
                foreach (string k in keys)
                    if (k[0] == '=' ? w == k.Substring(1) : w != "design" && (w.StartsWith(k, StringComparison.Ordinal) || w.EndsWith(k, StringComparison.Ordinal))) return true;
            return false;
        }

        private static readonly string[] GroundWords = { "ground", "base", "bottom", "body", "shopfront", "storefront" };
        private static readonly string[] WallWords = { "wall", "floor", "storey", "story", "facade", "middle", "upper", "ground", "base", "bottom", "body", "shopfront", "storefront" };
        private static readonly string[] Landmarks = { "church", "chapel", "tower", "hall", "castle", "mill", "temple", "school", "station", "silo", "monument", "cathedral" };

        public static BuildingPartKind KindOf(string name)
        {
            List<string> w = Words(name);
            for (int i = w.Count - 2; i >= 0; i--) w.Add(w[i] + w[i + 1]); // "Lamp_Post" is a lamppost, "ShopFront" a shopfront
            if (Has(w, "chimney", "antenna", "=vane", "weathervane", "weathercock", "dormer", "=smoke", "satellite")) return BuildingPartKind.OnRoof;
            if (Has(w, "barrel", "crate", "fence", "bush", "hedge", "bench", "lamppost", "streetlamp", "streetlight", "=tree", "=trees", "statue", "hydrant",
                    "mailbox", "letterbox", "ladder", "bicycle", "=bike", "=well", "=cart", "=bin", "=pot", "=box", "=hay", "=sack", "=stall")) return BuildingPartKind.Beside;
            if (Has(w, "sign", "signs", "signboard", "awning", "canopy", "marquee", "lantern", "lamp", "flower", "planter", "balcony", "banner", "poster", "=ivy", "=vine", "=vines", "=pipe", "=clock"))
                if (!(Has(w, "=clock") && Has(w, "tower"))) return BuildingPartKind.OnWall;
            if (Has(w, "rooffloor", "floorroof", "attic", "=loft", "garret")) return BuildingPartKind.RoofFloor;
            if (Has(w, "roof", "gable", "eaves")) return BuildingPartKind.Roof;
            if (Has(w, WallWords)) return Has(w, GroundWords) ? BuildingPartKind.GroundFloor : BuildingPartKind.Floor;
            if (Has(w, "door", "doors", "gate", "entrance")) return BuildingPartKind.Door;
            if (Has(w, "window", "windows", "shutter", "shutters")) return BuildingPartKind.Window;
            if (Has(w, Landmarks) || Has(w, "house", "houses", "home", "barn", "shed", "building", "=hut", "cabin", "cottage", "=inn", "tavern", "shop", "store", "villa", "apartment", "hotel", "factory"))
                return BuildingPartKind.WholeHouse;
            return BuildingPartKind.NotSorted;
        }

        /// <summary>Settings a name gives away: where a lamp hangs, that a wall has its windows drawn on it, the left, middle and right piece of a row.</summary>
        /// <param name="all">Names of all parts, to see which pieces belong together.</param>
        public static void Apply(BuildingPart p, IEnumerable<string> all)
        {
            List<string> w = Words(p.sprite != null ? p.sprite.name : p.name);
            if (p.SitsOnFace) p.face = w.Contains("side") ? BuildingFace.Side : w.Contains("front") ? BuildingFace.Front : BuildingFace.Any;
            switch (p.kind)
            {
                case BuildingPartKind.OnWall:
                    if (Has(w, "lantern", "lamp")) p.spot = BuildingWallSpot.BesideDoor;
                    else if (Has(w, "flower", "planter", "balcony")) { p.spot = BuildingWallSpot.UnderWindows; p.most = 0; p.overlap = 1; }
                    else if (Has(w, "awning", "canopy", "marquee")) p.overlap = 2;
                    else if (Has(w, "poster", "=ivy", "=vine", "=vines", "=pipe", "=clock")) p.spot = BuildingWallSpot.Anywhere;
                    break;
                case BuildingPartKind.WholeHouse:
                    p.onePerTown = Has(w, Landmarks);
                    break;
                case BuildingPartKind.GroundFloor:
                case BuildingPartKind.Floor:
                case BuildingPartKind.RoofFloor:
                    if (Has(w, "window", "windows")) p.takesWindows = false;
                    if (Has(w, "door", "doors")) p.takesDoor = false;
                    SideBySide(p, w, all);
                    break;
                case BuildingPartKind.Roof:
                    SideBySide(p, w, all);
                    break;
            }
        }

        private static readonly string[] Left = { "left", "l" }, Right = { "right", "r" }, Mid = { "mid", "middle", "center", "centre", "m", "c" }, End = { "end", "corner", "edge", "side" };

        private static void SideBySide(BuildingPart p, List<string> words, IEnumerable<string> all)
        {
            if (p.CanStretch) return;
            string[] own = new[] { Left, Right, Mid, End }.FirstOrDefault(set => words.Any(set.Contains));
            if (own == null) return;
            // Only when there's another piece for the same row: "Wall_Left" with "Wall_Right" or "Wall_Mid".
            string rest = Rest(words);
            bool partner = all.Any(n => { List<string> o = Words(n); return Rest(o) == rest && new[] { Left, Right, Mid, End }.Any(set => set != own && o.Any(set.Contains)); });
            if (!partner) return;
            p.width = BuildingPartWidth.SideBySide;
            p.rowPlace = own == Left ? BuildingRowPlace.LeftEnd : own == Right ? BuildingRowPlace.RightEnd : own == End ? BuildingRowPlace.Ends : BuildingRowPlace.Middle;
            p.most = 0;
            p.canFlip = own == Mid;
        }

        private static string Rest(List<string> words) => string.Join(" ", words.Where(x => !Left.Contains(x) && !Right.Contains(x) && !Mid.Contains(x) && !End.Contains(x)));
    }
}
