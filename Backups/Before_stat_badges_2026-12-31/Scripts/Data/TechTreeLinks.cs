using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>
    /// The lines of a tech tree, worked out and painted pixel by pixel (one pixel = one art pixel of the kit).
    /// Every model has one line that branches to all models it leads to. Lines run in the gaps between the rows; when
    /// several need the same stretch they get a track each, and where they cross one passes over the other.
    /// A model on the same row is reached from the side, not from below. Dashed = one of several is enough.
    /// Coordinates are in art pixels, origin at the top-left, y down.
    /// </summary>
    public sealed class TechTreeLinks
    {
        /// <summary>A box of the tree. <see cref="row"/> counts from the top; a gate stands above the row it opens.</summary>
        public struct Box
        {
            public string id;
            public int row, column;
            public bool gate;
            public RectInt rect;
        }

        public struct Need
        {
            public string parent, child;
            public bool anyOf;
            public Need(string parent, string child, bool anyOf) { this.parent = parent; this.child = child; this.anyOf = anyOf; }
        }

        [Serializable]
        public struct Colors
        {
            [Tooltip("Line from a researched model: lit edge and shaded edge.")]
            public Color32 lit, litShade;
            [Tooltip("Line from a model that isn't researched yet.")]
            public Color32 dim, dimShade;
            [Tooltip("Dark edge round every line; it also shows which one passes over at a crossing.")]
            public Color32 edge;
            [Tooltip("Between the dashes of a line where one of several models is enough.")]
            public Color32 dashGap;

            public static Colors Default => new Colors
            {
                lit = new Color32(0xF8, 0xC4, 0x62, 0xFF), litShade = new Color32(0xD9, 0x7C, 0x33, 0xFF),
                dim = new Color32(0x8E, 0x9C, 0xBC, 0xFF), dimShade = new Color32(0x6B, 0x79, 0x9C, 0xFF),
                edge = new Color32(0x25, 0x28, 0x42, 0xFF), dashGap = new Color32(0x33, 0x3B, 0x5C, 0xFF)
            };
        }

        /// <summary>One branch: from a box to one it leads to. The line is 2 pixels thick; points are its upper left pixels.</summary>
        public sealed class Branch
        {
            public string child;
            public bool anyOf;
            /// <summary>Column (x) at which it goes into the box from above; −1 when it comes from the side.</summary>
            public int dropX = -1;
            public readonly List<Vector2Int> points = new List<Vector2Int>();
        }

        /// <summary>All branches of one box that start on the same side.</summary>
        public sealed class Line
        {
            public string parent;
            public int track;
            public readonly List<Branch> branches = new List<Branch>();
        }

        private sealed class Gap
        {
            public int top, height;
            public readonly List<Run> runs = new List<Run>();
        }

        /// <summary>The level stretch of a line in a gap, with where it is joined from above and from below.</summary>
        private sealed class Run
        {
            public Line line;
            public int from = int.MaxValue, to = int.MinValue, y;
            public readonly List<int> above = new List<int>(), below = new List<int>();
            public void Reach(int x) { from = Math.Min(from, x); to = Math.Max(to, x); }
        }

        private const int ArrowLength = 3;

        public int Width { get; private set; }
        public int Height { get; private set; }
        public IReadOnlyList<Line> Lines => lines;
        private readonly List<Line> lines = new List<Line>();

        // ------------------------------------------------------------------ Where the lines run

        public static TechTreeLinks From(TechTreeDef tree, TechTreeLayout layout)
        {
            float px = layout.ArtPixel;
            RectInt Pixels(Rect r) => new RectInt(Mathf.RoundToInt(r.x / px), Mathf.RoundToInt(r.y / px), Mathf.RoundToInt(r.width / px), Mathf.RoundToInt(r.height / px));
            List<int> tiers = new List<int>(tree.SortedTiers());
            List<Vector2Int> rows = new List<Vector2Int>();
            foreach (int t in tiers)
            {
                int top = Mathf.RoundToInt(layout.RowTop(t) / px);
                rows.Add(new Vector2Int(top, top + Mathf.RoundToInt(layout.CellHeight / px)));
            }
            List<Box> boxes = new List<Box>();
            List<Need> needs = new List<Need>();
            foreach (TechSlot s in tree.Slots)
            {
                if (s == null || string.IsNullOrEmpty(s.id) || !tiers.Contains(s.tier)) continue;
                bool gate = layout.GateEraOf(s) != null;
                boxes.Add(new Box { id = s.id, row = tiers.IndexOf(s.tier), column = gate ? 0 : tree.ColumnOf(s), gate = gate, rect = Pixels(layout.SlotRect(s)) });
                foreach (string p in s.prerequisites) needs.Add(new Need(p, s.id, false));
                foreach (string p in s.anyOfPrerequisites) needs.Add(new Need(p, s.id, true));
            }
            int plateBottom = Mathf.RoundToInt((layout.ArtPixel + layout.PlateHeight) / px);
            return new TechTreeLinks(boxes, needs, rows, plateBottom, Mathf.RoundToInt(layout.GapY / px),
                Mathf.CeilToInt(layout.Width / px), Mathf.CeilToInt(layout.Height / px));
        }

        /// <param name="rows">Top and bottom of every row.</param>
        /// <param name="above">Where the free space above the first row starts.</param>
        /// <param name="gapHeight">Free space below a row.</param>
        public TechTreeLinks(IReadOnlyList<Box> boxes, IReadOnlyList<Need> needs, IReadOnlyList<Vector2Int> rows, int above, int gapHeight, int width, int height)
        {
            Width = width;
            Height = height;
            Dictionary<string, Box> byId = new Dictionary<string, Box>();
            HashSet<Vector2Int> taken = new HashSet<Vector2Int>();
            foreach (Box b in boxes)
            {
                byId[b.id] = b;
                if (!b.gate) taken.Add(new Vector2Int(b.column, b.row));
            }

            // The space below every row, and above it: the same space unless an era's name strip lies between.
            Gap[] below = new Gap[rows.Count], over = new Gap[rows.Count];
            for (int r = 0; r < rows.Count; r++)
            {
                below[r] = new Gap { top = rows[r].y, height = gapHeight };
                if (r == 0) over[r] = new Gap { top = above, height = rows[r].x - above };
                else if (rows[r].x - rows[r - 1].y <= gapHeight + 1) over[r] = below[r - 1];
                else over[r] = new Gap { top = rows[r].x - 9, height = 9 };
            }

            bool Free(int column, int fromRow, int toRow)
            {
                for (int r = fromRow; r <= toRow; r++) if (taken.Contains(new Vector2Int(column, r))) return false;
                return true;
            }

            List<Action> finish = new List<Action>();
            foreach (Box parent in boxes)
            {
                Line down = null;
                Line[] side = new Line[2];
                Dictionary<Gap, Run> downRuns = new Dictionary<Gap, Run>();
                Run[] sideRuns = new Run[2];
                Line NewLine() { Line l = new Line { parent = parent.id }; lines.Add(l); return l; }
                Run NewRun(Line l, Gap g) { Run run = new Run { line = l }; g.runs.Add(run); return run; }

                foreach (Need n in needs)
                {
                    if (n.parent != parent.id || !byId.TryGetValue(n.child, out Box child) || child.id == parent.id) continue;
                    Branch b = new Branch { child = n.child, anyOf = n.anyOf };
                    int px = parent.rect.x + parent.rect.width / 2 - 1, cx = child.rect.x + child.rect.width / 2 - 1;
                    if (child.rect.y >= parent.rect.yMax)
                    {
                        (down ??= NewLine()).branches.Add(b);
                        b.dropX = cx;
                        if (px == cx)
                        {
                            b.points.Add(new Vector2Int(px, parent.rect.yMax));
                            b.points.Add(new Vector2Int(px, child.rect.y - 1));
                            continue;
                        }
                        // Across right below the parent, or right above the child if other boxes stand in the way there.
                        int last = child.gate ? child.row - 1 : child.row - 1;
                        Gap gap = !parent.gate && (last <= parent.row || Free(child.column, parent.row + 1, last) || !Free(parent.column, parent.row + 1, last))
                            ? below[parent.row]
                            : parent.gate && child.row == parent.row ? over[child.row] : below[Mathf.Max(0, last)];
                        if (!downRuns.TryGetValue(gap, out Run run)) downRuns[gap] = run = NewRun(down, gap);
                        run.Reach(px); run.Reach(cx);
                        if (!run.above.Contains(px)) run.above.Add(px);
                        if (!run.below.Contains(cx)) run.below.Add(cx);
                        finish.Add(() =>
                        {
                            b.points.Add(new Vector2Int(px, parent.rect.yMax));
                            b.points.Add(new Vector2Int(px, run.y));
                            b.points.Add(new Vector2Int(cx, run.y));
                            b.points.Add(new Vector2Int(cx, child.rect.y - 1));
                        });
                        continue;
                    }

                    // Same row (or above): out of the side.
                    int s = child.rect.x >= parent.rect.x ? 1 : 0;
                    if (side[s] == null) side[s] = NewLine();
                    side[s].branches.Add(b);
                    int start = s == 1 ? parent.rect.xMax : parent.rect.x - 1;
                    int midY = parent.rect.y + parent.rect.height / 2 - 1;
                    if (child.row == parent.row && Mathf.Abs(child.column - parent.column) == 1 && !child.gate && !parent.gate)
                    {
                        b.points.Add(new Vector2Int(start, midY));
                        b.points.Add(new Vector2Int(s == 1 ? child.rect.x - 1 : child.rect.xMax, midY));
                        continue;
                    }
                    int gapX = s == 1 ? parent.rect.xMax + 3 : parent.rect.x - 5;
                    if (sideRuns[s] == null) sideRuns[s] = NewRun(side[s], over[child.row]);
                    Run sideRun = sideRuns[s];
                    b.dropX = cx;
                    sideRun.Reach(gapX); sideRun.Reach(cx);
                    if (!sideRun.below.Contains(gapX)) sideRun.below.Add(gapX);
                    if (!sideRun.below.Contains(cx)) sideRun.below.Add(cx);
                    finish.Add(() =>
                    {
                        b.points.Add(new Vector2Int(start, midY));
                        b.points.Add(new Vector2Int(gapX, midY));
                        b.points.Add(new Vector2Int(gapX, sideRun.y));
                        b.points.Add(new Vector2Int(cx, sideRun.y));
                        b.points.Add(new Vector2Int(cx, child.rect.y - 1));
                    });
                }
            }

            foreach (Gap g in below) GiveTracks(g);
            foreach (Gap g in over) GiveTracks(g);
            foreach (Action a in finish) a();
            lines.Sort((a, b) => a.track.CompareTo(b.track));
        }

        /// <summary>Puts the level stretches of a gap under each other, in the order with the fewest crossings.</summary>
        private static void GiveTracks(Gap gap)
        {
            List<Run> runs = gap.runs;
            if (runs.Count == 0 || runs[0].y != 0) return; // empty, or done already (shared with the row below)
            List<Run> best = null;
            int bestCost = int.MaxValue;
            void Try(List<Run> order, int done)
            {
                if (done == order.Count)
                {
                    int cost = 0;
                    for (int i = 0; i < order.Count; i++)
                        for (int k = i + 1; k < order.Count; k++) cost += Crossings(order[i], order[k]);
                    if (cost < bestCost) { bestCost = cost; best = new List<Run>(order); }
                    return;
                }
                for (int i = done; i < order.Count; i++)
                {
                    (order[done], order[i]) = (order[i], order[done]);
                    Try(order, done + 1);
                    (order[done], order[i]) = (order[i], order[done]);
                }
            }
            if (runs.Count <= 6) Try(new List<Run>(runs), 0);
            else best = runs;

            int tracks = 0;
            for (int i = 0; i < best.Count; i++)
            {
                int track = 0;
                for (int k = 0; k < i; k++)
                    if (best[k].from <= best[i].to + 4 && best[i].from <= best[k].to + 4) track = Math.Max(track, best[k].line.track + 1);
                best[i].line.track = track;
                tracks = Math.Max(tracks, track + 1);
            }
            // Room for the 2 pixel lines with their edges, above the arrow heads.
            int room = gap.height - ArrowLength - 2;
            int step = tracks > 1 ? Mathf.Clamp((room - 3) / (tracks - 1), 2, 6) : 0;
            int first = gap.top + 1 + Math.Max(0, (room - 3 - step * (tracks - 1)) / 2);
            foreach (Run r in best) r.y = Math.Min(first + r.line.track * step + 1, gap.top + gap.height - 3);
        }

        /// <summary>How bad it is to have <paramref name="a"/> above <paramref name="b"/>.</summary>
        private static int Crossings(Run a, Run b)
        {
            int cost = 0;
            foreach (int x in a.below)
            {
                if (b.above.Contains(x)) cost += 20; // two lines on top of each other
                else if (x >= b.from && x <= b.to && !b.below.Contains(x)) cost += 2;
            }
            foreach (int x in b.above)
                if (x >= a.from && x <= a.to && !a.below.Contains(x)) cost += 2;
            return cost;
        }

        // ------------------------------------------------------------------ Painting

        /// <summary>
        /// Paints the lines. Rows come bottom to top, the way a texture wants them. <paramref name="shown"/>: is there a box
        /// to go to; <paramref name="lit"/>: is the box a line starts from researched.
        /// </summary>
        public Color32[] Paint(Func<string, bool> shown, Func<string, bool> lit, Colors colors)
        {
            int w = Width, h = Height;
            Color32[] image = new Color32[w * h];
            int[] owner = new int[w * h]; // line + 1 whose core is there
            byte[] core = new byte[w * h]; // 1 = dashed, 2 = solid, of the line being painted
            List<int> cells = new List<int>();

            void Put(int x, int y, byte kind)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) return;
                int i = y * w + x;
                if (core[i] == 0) cells.Add(i);
                if (kind > core[i]) core[i] = kind;
            }
            void Bar(int x0, int y0, int x1, int y1, byte kind)
            {
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) Put(x, y, kind);
            }

            for (int pass = 0; pass < 2; pass++) // lit lines over dark ones
                for (int n = 0; n < lines.Count; n++)
                {
                    Line line = lines[n];
                    bool on = lit(line.parent);
                    if (on != (pass == 1)) continue;
                    cells.Clear();
                    foreach (Branch b in line.branches)
                    {
                        if (!shown(b.child)) continue;
                        byte kind = b.anyOf ? (byte)1 : (byte)2;
                        for (int k = 1; k < b.points.Count; k++)
                        {
                            Vector2Int p = b.points[k - 1], q = b.points[k];
                            bool level = p.y == q.y, first = k == 1, last = k == b.points.Count - 1;
                            // The end points are the first and last pixel, all others the upper left one of 2 × 2.
                            int x0 = Math.Min(p.x, q.x), y0 = Math.Min(p.y, q.y), x1 = Math.Max(p.x, q.x), y1 = Math.Max(p.y, q.y);
                            if (level) { y1++; if (!((first && p.x > q.x) || (last && q.x > p.x))) x1++; }
                            else { x1++; if (!((first && p.y > q.y) || (last && q.y > p.y))) y1++; }
                            Bar(x0, y0, x1, y1, kind);
                        }
                        // Arrow head into the box.
                        Vector2Int end = b.points[b.points.Count - 1];
                        for (int k = 0; k < ArrowLength; k++)
                        {
                            if (b.dropX >= 0) Bar(end.x - k, end.y - k, end.x + 1 + k, end.y - k, 2);
                            else
                            {
                                int back = end.x > b.points[0].x ? -k : k;
                                Bar(end.x + back, end.y - k, end.x + back, end.y + 1 + k, 2);
                            }
                        }
                    }
                    if (cells.Count == 0) continue;

                    foreach (int i in cells)
                    {
                        int x = i % w, y = i / w;
                        for (int d = 0; d < 4; d++)
                        {
                            int ex = x + (d == 0 ? 1 : d == 1 ? -1 : 0), ey = y + (d == 2 ? 1 : d == 3 ? -1 : 0);
                            if (ex < 0 || ey < 0 || ex >= w || ey >= h) continue;
                            int e = ey * w + ex;
                            if (core[e] != 0 || (owner[e] != 0 && Meet(line, lines[owner[e] - 1], ex))) continue;
                            image[e] = colors.edge;
                            owner[e] = 0;
                        }
                    }
                    foreach (int i in cells)
                    {
                        int x = i % w, y = i / w;
                        bool Core(int cx, int cy) => cx >= 0 && cy >= 0 && cx < w && cy < h && core[cy * w + cx] != 0;
                        bool top = !Core(x, y - 1) || !Core(x - 1, y);
                        bool gap = core[i] == 1 && (Core(x - 2, y) || Core(x + 2, y) ? x % 6 >= 4 : y % 6 >= 4);
                        image[i] = gap ? colors.dashGap : on ? (top ? colors.lit : colors.litShade) : (top ? colors.dim : colors.dimShade);
                        owner[i] = n + 1;
                    }
                    foreach (int i in cells) core[i] = 0;
                }

            for (int y = 0; y < h / 2; y++)
                for (int x = 0; x < w; x++)
                    (image[y * w + x], image[(h - 1 - y) * w + x]) = (image[(h - 1 - y) * w + x], image[y * w + x]);
            return image;
        }

        /// <summary>Both lines go into the same box here: they join instead of passing over each other.</summary>
        private static bool Meet(Line a, Line b, int x)
        {
            foreach (Branch p in a.branches)
                if (p.dropX >= 0 && x >= p.dropX - 1 && x <= p.dropX + 2)
                    foreach (Branch q in b.branches) if (q.child == p.child) return true;
            return false;
        }
    }
}
