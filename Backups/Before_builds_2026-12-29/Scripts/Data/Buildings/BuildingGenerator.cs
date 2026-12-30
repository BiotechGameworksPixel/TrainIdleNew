using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>Limits for one house (all optional).</summary>
    public struct BuildingWish
    {
        /// <summary>Not higher than this many floors (0 = the kit's own limit).</summary>
        public int MaxFloors;
        /// <summary>Only parts of these styles (null or empty = all).</summary>
        public IReadOnlyList<string> Styles;
        /// <summary>Only houses that use this part (Building Maker: "show houses with it").</summary>
        public BuildingPart Must;
        /// <summary>No one-per-town houses here (the edge of town, a row behind another one).</summary>
        public bool NoLandmarks;
    }

    /// <summary>
    /// Puts random houses together from a <see cref="BuildingKitDef"/>. The same kit, seed and wish always give the same house.
    /// A ground floor, then upper floors and a roof that go with everything below and match its width; then a door,
    /// windows in columns, and extras on the roof, the walls and the ground.
    /// </summary>
    public static class BuildingGenerator
    {
        /// <summary>A house that doesn't work out (no roof fits) is started again this many times.</summary>
        public const int Tries = 40;

        /// <summary>Spreads neighbouring seeds apart.</summary>
        public static int Mix(int seed)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B1u ^ 0x5bd1e995u;
                h ^= h >> 15; h *= 0x85EBCA77u; h ^= h >> 13; h *= 0xC2B2AE3Du; h ^= h >> 16;
                return (int)(h & 0x7FFFFFFF);
            }
        }

        /// <summary>The same number for the same text on every machine (string.GetHashCode isn't).</summary>
        public static int Hash(string text)
        {
            unchecked
            {
                uint h = 2166136261u;
                if (text != null) foreach (char c in text) h = (h ^ c) * 16777619u;
                return (int)(h & 0x7FFFFFFF);
            }
        }

        /// <summary>A random house, or null when the kit's parts don't make one.</summary>
        public static BuildingPlan Make(BuildingKitDef kit, int seed, BuildingWish wish = default) => Make(kit, seed, wish, out _);

        /// <summary>Like the other one; <paramref name="why"/> says what was missing when it returns null.</summary>
        public static BuildingPlan Make(BuildingKitDef kit, int seed, BuildingWish wish, out string why)
        {
            why = null;
            if (kit == null) { why = "No kit."; return null; }
            System.Random rng = new System.Random(Mix(seed));
            for (int t = 0; t < Tries; t++)
            {
                BuildingPlan plan = new Builder(kit, rng, wish).Build(out string problem);
                if (plan != null) { plan.seed = seed; return plan; }
                why = problem;
            }
            return null;
        }

        /// <summary>A whole-house sprite as a plan.</summary>
        public static BuildingPlan Whole(BuildingPart part, System.Random rng)
        {
            BuildingPlan plan = new BuildingPlan { name = part.Label, width = part.W, height = part.H, floors = 1 };
            plan.pieces.Add(new BuildingPiece { part = part.id, width = part.W, height = part.H, flip = part.canFlip && rng != null && rng.NextDouble() < 0.5 });
            return plan;
        }

        /// <summary>Are all of a saved house's parts still in the kit, switched on, and of the wanted styles?</summary>
        public static bool CanUse(BuildingKitDef kit, BuildingPlan plan, IReadOnlyList<string> styles)
        {
            if (plan == null || plan.pieces.Count == 0) return false;
            foreach (BuildingPiece p in plan.pieces)
            {
                BuildingPart part = kit.Find(p.part);
                if (part == null || part.sprite == null || !part.enabled || !BuildingKitDef.ShareStyle(part.styles, styles)) return false;
            }
            return true;
        }

        /// <summary>
        /// The next house along a street: now and then a saved or a whole one, and not a twin of the one before it.
        /// <paramref name="onlyOnce"/> collects one-per-town houses that already stand.
        /// </summary>
        public static BuildingPlan Next(BuildingKitDef kit, System.Random rng, BuildingWish wish, BuildingPlan before, HashSet<string> onlyOnce)
        {
            double r = rng.NextDouble(), r2 = rng.NextDouble();
            int pick = rng.Next();
            if (wish.Must == null)
            {
                if (kit.saved.Count > 0 && r < kit.savedHouses)
                {
                    int n = kit.saved.Count;
                    for (int i = 0; i < n; i++)
                    {
                        BuildingPlan s = kit.saved[(pick % n + i) % n];
                        if (CanUse(kit, s, wish.Styles) && !s.LooksLike(before)) return s;
                    }
                }
                if (r2 < kit.wholeHouses)
                {
                    BuildingPart whole = PickWeighted(kit.parts, new System.Random(Mix(pick)), p => p.kind == BuildingPartKind.WholeHouse && p.Usable
                        && BuildingKitDef.ShareStyle(p.styles, wish.Styles) && !(p.onePerTown && (wish.NoLandmarks || (onlyOnce != null && onlyOnce.Contains(p.id))))
                        && !(before != null && before.pieces.Count == 1 && before.pieces[0].part == p.id));
                    if (whole != null)
                    {
                        if (whole.onePerTown) onlyOnce?.Add(whole.id);
                        return Whole(whole, new System.Random(Mix(pick + 1)));
                    }
                }
            }
            else if (wish.Must.kind == BuildingPartKind.WholeHouse) return Whole(wish.Must, new System.Random(Mix(pick)));

            BuildingPlan house = null;
            for (int i = 0; i < 4; i++)
            {
                house = Make(kit, unchecked(pick + i * 7919), wish);
                if (house == null || before == null || !Twins(house, before)) break;
            }
            return house;
        }

        /// <summary>Same walls, same roof, same colours: too alike to stand next to each other.</summary>
        private static bool Twins(BuildingPlan a, BuildingPlan b)
        {
            if (a.floors != b.floors || Mathf.Abs(a.width - b.width) > 6) return false;
            int same = 0;
            foreach (BuildingPiece p in a.pieces)
                foreach (BuildingPiece q in b.pieces)
                    if (p.part == q.part && p.colour == q.colour) { same++; break; }
            return same >= a.pieces.Count * 0.8f;
        }

        /// <summary>Picks by <see cref="BuildingPart.often"/> among the parts that pass the test.</summary>
        public static BuildingPart PickWeighted(List<BuildingPart> parts, System.Random rng, Func<BuildingPart, bool> ok)
        {
            float total = 0f;
            foreach (BuildingPart p in parts) if (p != null && p.Usable && ok(p)) total += p.often;
            if (total <= 0f) return null;
            float at = (float)rng.NextDouble() * total;
            BuildingPart last = null;
            foreach (BuildingPart p in parts)
            {
                if (p == null || !p.Usable || !ok(p)) continue;
                last = p;
                at -= p.often;
                if (at < 0f) return p;
            }
            return last;
        }

        // ------------------------------------------------------------------ Widths

        /// <summary>Can this wall stand on something <paramref name="below"/> pixels wide? 0 below = it is the ground floor.</summary>
        public static bool WallFits(BuildingKitDef kit, BuildingPart wall, int below)
        {
            switch (wall.width)
            {
                case BuildingPartWidth.OnePiece: return wall.W <= below + 1 && wall.W >= below - 2 * kit.maxStep;
                case BuildingPartWidth.RepeatMiddle: return wall.CanStretch ? below > wall.BorderLeft + wall.BorderRight : wall.W <= below + 1 && wall.W >= below - 2 * kit.maxStep;
                default: return wall.W <= below;
            }
        }

        /// <summary>Does this roof go on a wall <paramref name="wall"/> pixels wide?</summary>
        public static bool RoofFits(BuildingKitDef kit, BuildingPart roof, int wall)
        {
            if (roof.CanStretch) return wall + 2 * roof.overhang > roof.BorderLeft + roof.BorderRight;
            if (roof.width == BuildingPartWidth.SideBySide) return roof.W <= wall + 2 * Mathf.Max(0, roof.overhang);
            return roof.W >= wall - 2 && roof.W <= wall + 2 * Mathf.Max(kit.maxOverhang, roof.overhang);
        }

        // ------------------------------------------------------------------ One house

        private sealed class Builder
        {
            private readonly BuildingKitDef kit;
            private readonly System.Random rng;
            private readonly BuildingWish wish;
            private readonly List<BuildingPart> chosen = new List<BuildingPart>();
            private readonly List<Level> levels = new List<Level>();
            private readonly Dictionary<BuildingColour, int> colours = new Dictionary<BuildingColour, int>();
            // Drawing order, back to front.
            private readonly List<BuildingPiece> behind = new List<BuildingPiece>(), walls = new List<BuildingPiece>(),
                openings = new List<BuildingPiece>(), onWalls = new List<BuildingPiece>(), roofs = new List<BuildingPiece>(),
                front = new List<BuildingPiece>();

            private struct Level
            {
                public BuildingPart Part;
                public int X, Y, W, H;
            }

            public Builder(BuildingKitDef kit, System.Random rng, BuildingWish wish)
            {
                this.kit = kit;
                this.rng = rng;
                this.wish = wish;
            }

            public BuildingPlan Build(out string problem)
            {
                problem = null;
                int cap = Mathf.Max(1, wish.MaxFloors > 0 ? Mathf.Min(kit.maxFloors, wish.MaxFloors) : kit.maxFloors);
                int floors = Mathf.Clamp(kit.minFloors, 1, cap);
                double higher = Mathf.Lerp(0.1f, 0.92f, kit.height);
                while (floors < cap && rng.NextDouble() < higher) floors++;
                if (wish.Must != null)
                {
                    if (wish.Must.kind == BuildingPartKind.Floor) floors = Mathf.Max(floors, 2);
                    floors = Mathf.Clamp(floors, wish.Must.minFloors, Mathf.Max(wish.Must.minFloors, wish.Must.maxFloors));
                }

                // Ground floor and, when it can be any width, the roof that decides the width.
                BuildingPart ground = Pick(BuildingPartKind.GroundFloor, p => HeightOk(p, floors));
                if (ground == null) { problem = $"No ground floor for a house with {Floors(floors)}."; return null; }
                chosen.Add(ground);
                bool wantsRoof = Has(BuildingPartKind.Roof);
                BuildingPart roof = null;
                int width;
                bool flexible = ground.CanStretch || ground.width == BuildingPartWidth.SideBySide;
                if (flexible)
                {
                    if (wantsRoof)
                    {
                        roof = Pick(BuildingPartKind.Roof, p => HeightOk(p, floors) && Reachable(p));
                        if (roof == null) { problem = $"No roof goes with “{ground.Label}”."; return null; }
                    }
                    int lo = Mathf.Min(kit.minWidth, kit.maxWidth), hi = Mathf.Max(kit.minWidth, kit.maxWidth);
                    if (roof != null && !roof.CanStretch && roof.width == BuildingPartWidth.OnePiece)
                        width = Mathf.Max(8, roof.W - 2 * Mathf.Max(0, roof.overhang));
                    else width = rng.Next(lo, hi + 1);
                    if (ground.CanStretch) width = Mathf.Max(width, ground.BorderLeft + ground.BorderRight + 1);
                }
                else width = ground.W;

                if (!AddWall(ground, width, 0)) { problem = $"“{ground.Label}” doesn't make a row {width} pixels wide."; return null; }

                // Upper floors.
                BuildingPart floor = null;
                for (int i = 1; i < floors; i++)
                {
                    Level below = levels[levels.Count - 1];
                    BuildingPart next = kit.sameFloors && floor != null && WallFits(kit, floor, below.W) ? floor
                        : Pick(BuildingPartKind.Floor, p => HeightOk(p, floors) && WallFits(kit, p, below.W));
                    if (next == null) break;
                    if (!chosen.Contains(next)) chosen.Add(next);
                    if (!AddWall(next, next.width == BuildingPartWidth.OnePiece || !Flexible(next) ? next.W : below.W, below.Y + below.H - next.overlap)) break;
                    floor = next;
                }
                if (levels.Count != floors && (!HeightOk(ground, levels.Count) || (roof != null && !HeightOk(roof, levels.Count)) || levels.Count < kit.minFloors))
                {
                    problem = $"No upper floor goes on “{ground.Label}” ({levels[levels.Count - 1].W} pixels wide).";
                    return null;
                }
                if (wish.Must != null && wish.Must.kind == BuildingPartKind.Floor && !chosen.Contains(wish.Must)) { problem = $"“{wish.Must.Label}” doesn't go on any ground floor."; return null; }

                // Roof.
                Level top = levels[levels.Count - 1];
                if (wantsRoof)
                {
                    if (roof == null || !RoofFits(kit, roof, top.W) || !GoesWithAll(roof))
                        roof = Pick(BuildingPartKind.Roof, p => HeightOk(p, levels.Count) && RoofFits(kit, p, top.W));
                    if (roof == null) { problem = $"No roof fits on “{top.Part.Label}” ({top.W} pixels wide)."; return null; }
                    chosen.Add(roof);
                    AddRoof(roof, top);
                }

                AddDoorAndWindows();
                AddRoofExtras(top);
                AddThingsBeside();
                if (wish.Must != null && !chosen.Contains(wish.Must)) { problem = $"“{wish.Must.Label}” found no place."; return null; }
                return Finish();
            }

            private static string Floors(int n) => n == 1 ? "1 floor" : n + " floors";
            private static bool HeightOk(BuildingPart p, int floors) => floors >= p.minFloors && floors <= Mathf.Max(p.minFloors, p.maxFloors);
            private static bool Flexible(BuildingPart p) => p.CanStretch || p.width == BuildingPartWidth.SideBySide;

            /// <summary>A one-piece roof only decides a width the kit allows.</summary>
            private bool Reachable(BuildingPart roof)
            {
                if (roof.CanStretch || roof.width == BuildingPartWidth.SideBySide) return true;
                int w = roof.W - 2 * Mathf.Max(0, roof.overhang);
                return w >= Mathf.Min(kit.minWidth, kit.maxWidth) - 2 * kit.maxOverhang && w <= Mathf.Max(kit.minWidth, kit.maxWidth) + 2;
            }

            private bool Has(BuildingPartKind kind) => kit.parts.Exists(p => p != null && p.kind == kind && p.Usable && BuildingKitDef.ShareStyle(p.styles, wish.Styles));

            private bool GoesWithAll(BuildingPart p)
            {
                if (!BuildingKitDef.ShareStyle(p.styles, wish.Styles)) return false;
                foreach (BuildingPart c in chosen) if (!BuildingKitDef.GoTogether(p, c)) return false;
                return wish.Must == null || BuildingKitDef.GoTogether(p, wish.Must);
            }

            private BuildingPart Pick(BuildingPartKind kind, Func<BuildingPart, bool> ok)
            {
                if (wish.Must != null && wish.Must.kind == kind)
                    return wish.Must.Usable && ok(wish.Must) && GoesWithAll(wish.Must) ? wish.Must : null;
                return PickWeighted(kit.parts, rng, p => p.kind == kind && GoesWithAll(p) && ok(p));
            }

            private int ColourOf(BuildingPart p)
            {
                List<Color> list = kit.ColoursOf(p.colour);
                if (list == null || list.Count == 0) return 0;
                if (!colours.TryGetValue(p.colour, out int c)) colours[p.colour] = c = rng.Next(1, list.Count + 1);
                return c;
            }

            private bool Coin => rng.NextDouble() < 0.5;

            private BuildingPiece Piece(BuildingPart p, int x, int y, int w, bool flip) => new BuildingPiece
            {
                part = p.id, x = x, y = Mathf.Max(0, y + p.raise), width = w, height = p.H, flip = flip, colour = ColourOf(p),
            };

            // ---------------------------------------------------------- Walls and roof

            private bool AddWall(BuildingPart p, int width, int y)
            {
                if (p.width == BuildingPartWidth.SideBySide)
                {
                    List<BuildingPart> row = Row(p, width);
                    if (row == null) return false;
                    int total = 0;
                    foreach (BuildingPart s in row) total += s.W;
                    int x = levels.Count == 0 ? 0 : Centre(total);
                    levels.Add(new Level { Part = p, X = x, Y = y, W = total, H = p.H });
                    AddRow(walls, row, x, y);
                    return true;
                }
                int left = levels.Count == 0 ? 0 : Centre(width);
                levels.Add(new Level { Part = p, X = left, Y = y, W = width, H = p.H });
                walls.Add(Piece(p, left, y, width, p.canFlip && Coin));
                return true;
            }

            /// <summary>Left edge of something this wide in the middle of the ground floor.</summary>
            private int Centre(int width) => Mathf.FloorToInt((levels[0].W - width) * 0.5f);

            private void AddRow(List<BuildingPiece> to, List<BuildingPart> row, int x, int y)
            {
                for (int i = 0; i < row.Count; i++)
                {
                    BuildingPart s = row[i];
                    bool flip = s.rowPlace == BuildingRowPlace.Ends ? i == row.Count - 1 : s.canFlip && s.rowPlace != BuildingRowPlace.LeftEnd && s.rowPlace != BuildingRowPlace.RightEnd && Coin;
                    to.Add(Piece(s, x, y, s.W, flip));
                    x += s.W;
                }
            }

            /// <summary>Side-by-side pieces like <paramref name="first"/> that together are (about) <paramref name="width"/> wide.</summary>
            private List<BuildingPart> Row(BuildingPart first, int width)
            {
                bool Same(BuildingPart p) => p.kind == first.kind && p.width == BuildingPartWidth.SideBySide && p.H == first.H && GoesWithAll(p);
                List<BuildingPart> best = null;
                int bestOff = int.MaxValue;
                for (int t = 0; t < 12 && bestOff > 0; t++)
                {
                    List<BuildingPart> row = new List<BuildingPart>();
                    Dictionary<string, int> count = new Dictionary<string, int>();
                    bool Free(BuildingPart p) => p.most <= 0 || !count.TryGetValue(p.id, out int c) || c < p.most;
                    void Put(BuildingPart p) { row.Add(p); count[p.id] = count.TryGetValue(p.id, out int c) ? c + 1 : 1; }

                    BuildingPart left = PickWeighted(kit.parts, rng, p => Same(p) && (p.rowPlace == BuildingRowPlace.LeftEnd || p.rowPlace == BuildingRowPlace.Ends));
                    BuildingPart right = PickWeighted(kit.parts, rng, p => Same(p) && (p.rowPlace == BuildingRowPlace.RightEnd || p.rowPlace == BuildingRowPlace.Ends));
                    int total = right != null ? right.W : 0;
                    if (left != null) { Put(left); total += left.W; }
                    bool firstDone = first.rowPlace != BuildingRowPlace.Anywhere && first.rowPlace != BuildingRowPlace.Middle;
                    int at = firstDone ? -1 : rng.Next(0, 3);
                    for (int guard = 0; guard < 64 && total < width; guard++)
                    {
                        int room = width - total;
                        BuildingPart s = !firstDone && (row.Count >= at || room < first.W * 2) ? first
                            : PickWeighted(kit.parts, rng, p => Same(p) && (p.rowPlace == BuildingRowPlace.Anywhere || p.rowPlace == BuildingRowPlace.Middle) && Free(p) && p.W <= room);
                        if (s == null) break;
                        if (s == first) firstDone = true;
                        Put(s);
                        total += s.W;
                    }
                    if (right != null) row.Add(right);
                    int off = Mathf.Abs(width - total);
                    if (row.Count == 0 || off >= bestOff) continue;
                    // Upper floors have to match; a ground floor may end up a piece narrower than asked.
                    if (levels.Count > 0 && (total > width + 1 || total < width - 2 * kit.maxStep)) continue;
                    best = row;
                    bestOff = off;
                }
                return best;
            }

            private void AddRoof(BuildingPart roof, Level top)
            {
                int y = top.Y + top.H - roof.overlap;
                int centre2 = top.X * 2 + top.W; // twice the middle, so nothing is lost to rounding
                if (roof.width == BuildingPartWidth.SideBySide)
                {
                    List<BuildingPart> row = Row(roof, top.W + 2 * Mathf.Max(0, roof.overhang));
                    if (row == null) row = new List<BuildingPart> { roof };
                    int total = 0;
                    foreach (BuildingPart s in row) total += s.W;
                    AddRow(roofs, row, Mathf.FloorToInt((centre2 - total) * 0.5f), y);
                    return;
                }
                int w = roof.CanStretch ? top.W + 2 * roof.overhang : roof.W;
                roofs.Add(Piece(roof, Mathf.FloorToInt((centre2 - w) * 0.5f), y, w, roof.canFlip && Coin));
            }

            // ---------------------------------------------------------- Door, windows, things on the wall

            private struct Hole
            {
                public int X, Y, W, H;
                public bool Upstairs;
            }

            private void AddDoorAndWindows()
            {
                List<Hole> windows = new List<Hole>();
                Level g = levels[0];
                BuildingPart door = !g.Part.takesDoor ? null
                    : Pick(BuildingPartKind.Door, p => p.H <= g.H && p.W <= g.W - 2 * Mathf.Min(g.Part.sideMargin, (g.W - p.W) / 2));
                if (door != null) chosen.Add(door);

                // Window columns, from the narrowest wall, so they line up through all floors.
                int narrow = int.MaxValue, low = int.MaxValue, margin = 0;
                foreach (Level l in levels)
                    if (l.Part.takesWindows) { narrow = Mathf.Min(narrow, l.W); low = Mathf.Min(low, l.H); margin = Mathf.Max(margin, l.Part.sideMargin); }
                bool any = narrow != int.MaxValue;
                bool Room(BuildingPart p) => p.W <= narrow - 2 * margin && p.H <= low - 1;
                BuildingPart window = any ? Pick(BuildingPartKind.Window, Room) : null;
                if (window != null) chosen.Add(window);
                int n = 0, pitch = 0, span = 0;
                if (window != null)
                {
                    int usable = narrow - 2 * margin;
                    int most = Mathf.Max(1, (usable + kit.windowGap) / (window.W + Mathf.Max(1, kit.windowGap)));
                    float density = Mathf.Clamp01(kit.windowDensity + ((float)rng.NextDouble() - 0.5f) * 0.35f);
                    n = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(1f, most, density)), 1, most);
                    int between = Mathf.Max(kit.windowGap, (usable - n * window.W) / (n + 1));
                    pitch = window.W + between;
                    span = n * window.W + (n - 1) * between;
                }

                Hole doorHole = default;
                if (door != null)
                {
                    int x;
                    if (n > 0 && g.Part.takesWindows && !(n % 2 == 0 && rng.NextDouble() < 0.35))
                    {
                        // The door takes the place of a window (the middle one more often).
                        int column = n % 2 == 1 && Coin ? n / 2 : rng.Next(0, n);
                        x = Mathf.FloorToInt((g.W - span) * 0.5f) + column * pitch + Mathf.FloorToInt((window.W - door.W) * 0.5f);
                    }
                    else x = rng.NextDouble() < 0.6 ? Mathf.FloorToInt((g.W - door.W) * 0.5f) : rng.Next(g.Part.sideMargin, Mathf.Max(g.Part.sideMargin, g.W - g.Part.sideMargin - door.W) + 1);
                    x = Mathf.Clamp(x, 0, Mathf.Max(0, g.W - door.W));
                    openings.Add(Piece(door, x, 0, door.W, door.canFlip && Coin));
                    doorHole = new Hole { X = x, Y = 0, W = door.W, H = door.H };
                }

                if (window != null)
                {
                    bool flip = window.canFlip && Coin;
                    for (int i = 0; i < levels.Count; i++)
                    {
                        Level l = levels[i];
                        if (!l.Part.takesWindows) continue;
                        BuildingPart w = window;
                        if (!kit.sameWindows && i > 0)
                        {
                            BuildingPart other = Pick(BuildingPartKind.Window, p => p.W == window.W && Room(p));
                            if (other != null) { w = other; if (!chosen.Contains(w)) chosen.Add(w); }
                        }
                        int start = l.X + Mathf.FloorToInt((l.W - span) * 0.5f);
                        int inWall = l.Part.windowHeight >= 0 ? l.Part.windowHeight
                            : i == 0 && door != null ? door.H - w.H // tops of door and windows line up
                            : (l.H - w.H + 1) / 2;
                        int y = l.Y + Mathf.Clamp(inWall, 1, Mathf.Max(1, l.H - w.H - 1));
                        for (int k = 0; k < n; k++)
                        {
                            int x = start + k * pitch;
                            if (i == 0 && door != null && x < doorHole.X + doorHole.W + 1 && x + w.W > doorHole.X - 1) continue;
                            openings.Add(Piece(w, x, y, w.W, flip));
                            windows.Add(new Hole { X = x, Y = y, W = w.W, H = w.H, Upstairs = i > 0 });
                        }
                    }
                }
                AddWallExtras(door != null, doorHole, windows);
            }

            private bool WantsExtra(BuildingPart p) => p == wish.Must || rng.NextDouble() < p.share;

            private void AddWallExtras(bool hasDoor, Hole door, List<Hole> windows)
            {
                Level g = levels[0];
                bool overDoor = false, beside = false;
                // Their own dice: whether one finds a place or not, the rest of the house comes out the same.
                List<(BuildingPart part, bool wants, int roll)> order = new List<(BuildingPart, bool, int)>();
                foreach (BuildingPart p in Shuffled(BuildingPartKind.OnWall)) order.Add((p, WantsExtra(p), rng.Next()));
                // What belongs to the door looks for its place first, things that can hang anywhere come last.
                for (int spot = 0; spot < 5; spot++)
                foreach ((BuildingPart p, bool wants, int roll) in order)
                {
                    if ((int)p.spot != SpotOrder[spot]) continue;
                    System.Random own = new System.Random(Mix(roll));
                    if (!wants || !GoesWithAll(p)) continue;
                    int count = p.most <= 0 ? int.MaxValue : p.most;
                    switch (p.spot)
                    {
                        case BuildingWallSpot.OverDoor:
                        {
                            if (!hasDoor || overDoor) continue;
                            int y = door.Y + door.H - p.overlap, middle = door.X + Mathf.FloorToInt((door.W - p.W) * 0.5f);
                            // Something wider than the door may move a little to stay on the wall and off the windows.
                            int free = Mathf.Max(0, (p.W - door.W) / 2), x = middle, least = int.MaxValue;
                            for (int k = 0; k <= free * 2; k++)
                            {
                                int at = middle + (k % 2 == 0 ? k / 2 : -(k + 1) / 2);
                                int bad = Covered(windows, at, y, p.W, p.H) * 4 + (Mathf.Max(0, -at) + Mathf.Max(0, at + p.W - g.W)) * 6;
                                if (bad >= least) continue;
                                least = bad;
                                x = at;
                            }
                            // A window that's still behind it makes room, if the ground floor has others.
                            List<Hole> hit = windows.FindAll(h => Covered(h, x, y, p.W, p.H) > 1);
                            if (hit.Count > 0)
                            {
                                if (p != wish.Must && hit.Count >= windows.FindAll(h => !h.Upstairs).Count) continue;
                                foreach (Hole h in hit) TakeOut(h, windows);
                            }
                            overDoor = true;
                            onWalls.Add(Piece(p, x, y, p.W, p.canFlip && own.NextDouble() < 0.5));
                            break;
                        }
                        case BuildingWallSpot.BesideDoor:
                        {
                            if (!hasDoor || beside) continue;
                            int y = Mathf.Max(0, door.H - p.H), x = 0;
                            bool right = own.NextDouble() < 0.5, found = false;
                            for (int go = 0; go < 4 && !found; go++, right = found ? right : !right)
                            {
                                // Between the door and the next window or corner, close to the door. When both sides are
                                // full, a window makes room if the ground floor has others.
                                bool makeRoom = go >= 2;
                                int wall = right ? g.W - door.X - door.W : door.X, room = wall;
                                if (!makeRoom)
                                    foreach (Hole h in windows)
                                        if (!h.Upstairs && h.Y < y + p.H && h.Y + h.H > y && (right ? h.X >= door.X + door.W : h.X + h.W <= door.X))
                                            room = Mathf.Min(room, right ? h.X - door.X - door.W : door.X - h.X - h.W);
                                if (room < p.W + 2) continue;
                                int gap = Mathf.Clamp((room - p.W) / 2, 1, 2), at = right ? door.X + door.W + gap : door.X - gap - p.W;
                                if (Hits(onWalls, at, y, p)) continue;
                                if (makeRoom)
                                {
                                    List<Hole> hit = windows.FindAll(h => Covered(h, at, y, p.W, p.H) > 0);
                                    if (hit.Count >= windows.FindAll(h => !h.Upstairs).Count) continue;
                                    foreach (Hole h in hit) TakeOut(h, windows);
                                }
                                x = at;
                                found = true;
                            }
                            if (!found)
                            {
                                if (p != wish.Must) continue;
                                right = door.X - 2 - p.W < 0;
                                x = right ? door.X + door.W + 2 : door.X - 2 - p.W;
                            }
                            beside = true;
                            onWalls.Add(Piece(p, x, y, p.W, !right && p.canFlip));
                            break;
                        }
                        case BuildingWallSpot.UnderWindows:
                        {
                            List<Hole> spots = windows.FindAll(h => h.Upstairs);
                            if (spots.Count == 0) spots = new List<Hole>(windows);
                            for (int i = spots.Count - 1; i > 0; i--) { int k = own.Next(i + 1); (spots[i], spots[k]) = (spots[k], spots[i]); }
                            int put = 0;
                            foreach (Hole h in spots)
                            {
                                if (put >= count) break;
                                int x = h.X + Mathf.FloorToInt((h.W - p.W) * 0.5f), y = h.Y - p.H + p.overlap;
                                if (Hits(onWalls, x, y, p)) continue;
                                onWalls.Add(Piece(p, x, y, p.W, p.canFlip && own.NextDouble() < 0.5));
                                put++;
                            }
                            if (put == 0) continue;
                            break;
                        }
                        case BuildingWallSpot.SideEdge:
                        {
                            Level l = levels[own.Next(levels.Count)];
                            bool leftSide = p.canFlip && own.NextDouble() < 0.5; // drawn for the right side, mirrored on the left
                            int y = l.Y + Mathf.Max(0, (l.H - p.H) / 2);
                            onWalls.Add(Piece(p, leftSide ? l.X - p.W + p.overlap : l.X + l.W - p.overlap, y, p.W, leftSide));
                            break;
                        }
                        default:
                        {
                            int put = Mathf.Min(count, 3);
                            put = put <= 1 ? 1 : own.Next(1, put + 1);
                            bool placed = false;
                            for (int c = 0; c < put; c++)
                                for (int t = 0; t < 10; t++)
                                {
                                    Level l = levels[own.Next(levels.Count)];
                                    if (p.W > l.W - 2 || p.H > l.H - 2) continue;
                                    int x = l.X + own.Next(1, l.W - p.W), y = l.Y + own.Next(1, l.H - p.H);
                                    if (Hits(openings, x, y, p) || Hits(onWalls, x, y, p)) continue;
                                    onWalls.Add(Piece(p, x, y, p.W, p.canFlip && own.NextDouble() < 0.5));
                                    placed = true;
                                    break;
                                }
                            if (!placed) continue;
                            break;
                        }
                    }
                    chosen.Add(p);
                }
            }

            private static readonly int[] SpotOrder = { (int)BuildingWallSpot.OverDoor, (int)BuildingWallSpot.BesideDoor, (int)BuildingWallSpot.UnderWindows, (int)BuildingWallSpot.SideEdge, (int)BuildingWallSpot.Anywhere };

            /// <summary>How many columns of a window something would hide.</summary>
            private static int Covered(Hole h, int x, int y, int w, int height) =>
                y < h.Y + h.H && y + height > h.Y ? Mathf.Max(0, Mathf.Min(h.X + h.W, x + w) - Mathf.Max(h.X, x)) : 0;

            private static int Covered(List<Hole> windows, int x, int y, int w, int height)
            {
                int sum = 0;
                foreach (Hole h in windows) sum += Covered(h, x, y, w, height);
                return sum;
            }

            private void TakeOut(Hole h, List<Hole> windows)
            {
                windows.Remove(h);
                openings.RemoveAll(o => o.x == h.X && o.y == h.Y && o.width == h.W && o.height == h.H);
            }

            private static bool Hits(List<BuildingPiece> list, int x, int y, BuildingPart p)
            {
                foreach (BuildingPiece o in list)
                    if (x < o.x + o.width + 1 && x + p.W > o.x - 1 && y < o.y + o.height + 1 && y + p.H > o.y - 1) return true;
                return false;
            }

            private List<BuildingPart> Shuffled(BuildingPartKind kind)
            {
                List<BuildingPart> list = kit.parts.FindAll(p => p != null && p.kind == kind && p.Usable);
                for (int i = list.Count - 1; i > 0; i--) { int k = rng.Next(i + 1); (list[i], list[k]) = (list[k], list[i]); }
                return list;
            }

            // ---------------------------------------------------------- On the roof, next to the house

            private void AddRoofExtras(Level top)
            {
                List<(int from, int to)> taken = new List<(int, int)>();
                foreach (BuildingPart p in Shuffled(BuildingPartKind.OnRoof))
                {
                    bool wants = WantsExtra(p);
                    System.Random own = new System.Random(Mix(rng.Next()));
                    if (!wants || !GoesWithAll(p)) continue;
                    int put = p.most <= 1 ? (p.most == 1 ? 1 : 2) : own.Next(1, p.most + 1);
                    bool placed = false;
                    for (int c = 0; c < put; c++)
                        for (int t = 0; t < 8; t++)
                        {
                            int x0 = top.X, w = top.W;
                            if (roofs.Count > 0) { x0 = roofs[0].x; w = roofs[roofs.Count - 1].x + roofs[roofs.Count - 1].width - x0; }
                            int from = x0 + Mathf.RoundToInt(w * 0.14f), to = x0 + w - Mathf.RoundToInt(w * 0.14f) - p.W;
                            if (to < from) from = to = x0 + (w - p.W) / 2;
                            int x = own.Next(from, to + 1);
                            if (taken.Exists(o => x < o.to + 2 && x + p.W > o.from - 2)) continue;
                            // Its foot stands on the lowest bit of roof under it.
                            int y = int.MaxValue;
                            for (int cx = x; cx < x + p.W; cx++) y = Mathf.Min(y, RoofTop(cx, top));
                            BuildingPiece piece = Piece(p, x, y - p.overlap, p.W, p.canFlip && own.NextDouble() < 0.5);
                            (p.behindRoof ? behind : front).Add(piece);
                            taken.Add((x, x + p.W));
                            placed = true;
                            break;
                        }
                    if (placed) chosen.Add(p);
                }
            }

            /// <summary>How high the roof (or a flat top) is at a column.</summary>
            private int RoofTop(int x, Level top)
            {
                foreach (BuildingPiece r in roofs)
                {
                    if (x < r.x || x >= r.x + r.width) continue;
                    BuildingPart part = kit.Find(r.part);
                    BuildingPixels.Image img = part != null ? BuildingPixels.Of(part.sprite) : null;
                    if (img == null) return r.y + r.height;
                    int column = BuildingPixels.SourceColumn(x - r.x, r.width, img.W, part.CanStretch ? part.BorderLeft : 0, part.CanStretch ? part.BorderRight : 0, r.flip);
                    return r.y + img.Top[column];
                }
                return top.Y + top.H;
            }

            private void AddThingsBeside()
            {
                int left = 0, right = levels[0].W, count = 0;
                foreach (BuildingPart p in Shuffled(BuildingPartKind.Beside))
                {
                    bool wants = WantsExtra(p);
                    System.Random own = new System.Random(Mix(rng.Next()));
                    if (!wants || (count >= 3 && p != wish.Must) || !GoesWithAll(p)) continue;
                    int gap = own.Next(0, 4) - p.overlap;
                    bool onRight = own.NextDouble() < 0.5;
                    int x = onRight ? right + gap : left - gap - p.W;
                    if (onRight) right = x + p.W; else left = x;
                    front.Add(Piece(p, x, 0, p.W, p.canFlip && own.NextDouble() < 0.5));
                    chosen.Add(p);
                    count++;
                }
            }

            private BuildingPlan Finish()
            {
                BuildingPlan plan = new BuildingPlan { floors = levels.Count };
                foreach (List<BuildingPiece> list in new[] { behind, walls, openings, onWalls, roofs, front }) plan.pieces.AddRange(list);
                int min = int.MaxValue, max = int.MinValue, high = 1;
                foreach (BuildingPiece p in plan.pieces)
                {
                    min = Mathf.Min(min, p.x);
                    max = Mathf.Max(max, p.x + p.width);
                    high = Mathf.Max(high, p.y + p.height);
                }
                for (int i = 0; i < plan.pieces.Count; i++)
                {
                    BuildingPiece p = plan.pieces[i];
                    p.x -= min;
                    plan.pieces[i] = p;
                }
                plan.width = max - min;
                plan.height = high;
                return plan;
            }
        }
    }
}
