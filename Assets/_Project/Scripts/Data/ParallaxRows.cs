using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>
    /// Layers in Row mode: things made of a start, a repeating middle and an end (electric poles with wires, fences, walls).
    /// Out in the country they stand in groups with open land between them; around a station one line runs through without a
    /// gap. Everything stands on a grid of middle pieces, so the pieces always meet. What is there is decided outside the
    /// picture: a row that can be seen never changes.
    /// </summary>
    public sealed class ParallaxRows
    {
        /// <summary>A line of pieces, in cells of the grid (both ends included).</summary>
        private struct Run
        {
            public int From, To;
        }

        /// <summary>The line around one station.</summary>
        private sealed class TownLine
        {
            public StationDef Station;
            /// <summary>Middle of the town (px along the layer).</summary>
            public float Middle;
            public Run Run;
            public bool Wanted;
        }

        private sealed class Layout
        {
            public int Version = -1;
            public float Step;
            /// <summary>Groups in the country; the pattern repeats after <see cref="Period"/> cells.</summary>
            public readonly List<Run> Groups = new List<Run>();
            public int Period;
            public int MinGap, Longest;
            public readonly List<TownLine> Towns = new List<TownLine>();
        }

        private const int GroupsPerPeriod = 24;
        private readonly Dictionary<ParallaxLayerDef, Layout> layouts = new Dictionary<ParallaxLayerDef, Layout>();
        private readonly List<Run> lines = new List<Run>();

        public void Clear() => layouts.Clear();

        /// <summary>Forgets layers that are gone or have another mode now.</summary>
        public void Keep(ParallaxBackgroundDef def)
        {
            if (layouts.Count == 0) return;
            List<ParallaxLayerDef> gone = null;
            foreach (ParallaxLayerDef l in layouts.Keys)
                if (l.mode != ParallaxLayerMode.Row || !def.layers.Contains(l)) (gone ??= new List<ParallaxLayerDef>()).Add(l);
            if (gone != null) foreach (ParallaxLayerDef l in gone) layouts.Remove(l);
        }

        public void GetPlacements(ParallaxBackgroundDef def, ParallaxLayerDef layer, float groundScroll, float time, float xMin, float xMax,
            ParallaxTown previous, ParallaxTown next, float dockX, float motion, List<ParallaxPlacement> results)
        {
            results.Clear();
            if (def == null || layer == null || !layer.enabled || layer.sprite == null) return;
            if (!layouts.TryGetValue(layer, out Layout own)) layouts[layer] = own = new Layout();
            if (own.Version != def.Version) Build(def, layer, own);

            float scroll = ParallaxBackgroundDef.LayerScroll(layer, groundScroll, time);
            int first = Mathf.FloorToInt((scroll + xMin) / own.Step), last = Mathf.FloorToInt((scroll + xMax) / own.Step);
            if (layer.town || layer.rowThroughTowns) FollowTowns(layer, own, scroll, first, last, previous, next, dockX, layer.parallax * motion);
            else own.Towns.Clear();

            CollectLines(own);
            foreach (Run line in lines) AddRun(def, layer, own, line, first, last, scroll, time, results);
            if (layer.town) return; // Town tag: nothing out in the country
            int cycle = Mathf.FloorToInt((float)(first - own.Longest) / own.Period), end = Mathf.FloorToInt((float)last / own.Period);
            for (; cycle <= end; cycle++)
                foreach (Run g in own.Groups)
                {
                    Run group = new Run { From = g.From + cycle * own.Period, To = g.To + cycle * own.Period };
                    if (group.To < first || group.From > last || NearLine(group, own.MinGap)) continue;
                    AddRun(def, layer, own, group, first, last, scroll, time, results);
                }
        }

        private static void Build(ParallaxBackgroundDef def, ParallaxLayerDef layer, Layout own)
        {
            own.Version = def.Version;
            own.Towns.Clear();
            own.Groups.Clear();
            own.Step = Mathf.Max(4f, def.SpriteSize(layer, layer.VariantCount > 2 ? 1 : 0).x);
            int shortest = Mathf.Max(2, Mathf.Min(layer.rowMin, layer.rowMax));
            own.Longest = Mathf.Max(shortest, Mathf.Max(layer.rowMin, layer.rowMax));
            own.MinGap = Mathf.Max(1, Mathf.RoundToInt(Mathf.Min(layer.gap, layer.gapMax) / own.Step));
            int maxGap = Mathf.Max(own.MinGap, Mathf.RoundToInt(Mathf.Max(layer.gap, layer.gapMax) / own.Step));
            System.Random rng = new System.Random(layer.seed * 7919 + 17);
            int at = 0;
            for (int i = 0; i < GroupsPerPeriod; i++)
            {
                int count = rng.Next(shortest, own.Longest + 1);
                own.Groups.Add(new Run { From = at, To = at + count - 1 });
                at += count + rng.Next(own.MinGap, maxGap + 1);
            }
            own.Period = at;
        }

        // ------------------------------------------------------------------ Towns

        private static void FollowTowns(ParallaxLayerDef layer, Layout own, float scroll, int first, int last,
            ParallaxTown previous, ParallaxTown next, float dockX, float speed)
        {
            foreach (TownLine t in own.Towns) t.Wanted = false;
            bool one = previous.Exists && next.Exists && previous.Station == next.Station && Mathf.Abs(previous.X - next.X) < 1f;
            bool hasNext = next.Exists && !one;
            float previousAt = previous.Exists ? scroll + dockX + (previous.X - dockX) * speed : 0f;
            float nextAt = hasNext ? scroll + dockX + (next.X - dockX) * speed : 0f;
            bool knowsPrevious = previous.Exists && Follow(layer, own, previous, previousAt, first, last);
            bool knowsNext = hasNext && Follow(layer, own, next, nextAt, first, last);
            // Another train, or a long time went by at once: a new picture, complete from the start.
            if (!knowsPrevious && !knowsNext) own.Towns.Clear();
            bool fresh = own.Towns.Count == 0;
            if (previous.Exists && !knowsPrevious) Begin(layer, own, previous, previousAt, fresh, first, last);
            if (hasNext && !knowsNext) Begin(layer, own, next, nextAt, fresh, first, last);

            int pad = own.Longest + own.MinGap; // a group in the picture may be left out because of a line just outside it
            for (int i = own.Towns.Count - 1; i >= 0; i--)
            {
                TownLine t = own.Towns[i];
                if (!t.Wanted && !Touches(t.Run, first - pad, last + pad)) own.Towns.RemoveAt(i);
            }
        }

        /// <summary>The line this station has already. It stays where it is while it can be seen.</summary>
        private static bool Follow(ParallaxLayerDef layer, Layout own, ParallaxTown town, float middle, int first, int last)
        {
            TownLine best = null;
            float nearest = 400f + own.Step; // further off it is another visit
            foreach (TownLine t in own.Towns)
            {
                float d = Mathf.Abs(t.Middle - middle);
                if (t.Wanted || t.Station != town.Station || d > nearest) continue;
                nearest = d;
                best = t;
            }
            if (best == null) return false;
            best.Wanted = true;
            int pad = own.Longest + own.MinGap;
            Run moved = Around(layer, own, middle);
            if (nearest > own.Step && !Touches(best.Run, first - pad, last + pad) && !Touches(moved, first - pad, last + pad))
            {
                best.Middle = middle;
                best.Run = moved;
            }
            return true;
        }

        private static void Begin(ParallaxLayerDef layer, Layout own, ParallaxTown town, float middle, bool fresh, int first, int last)
        {
            Run run = Around(layer, own, middle);
            if (!fresh)
            {
                // It comes in from the side only, and keeps clear of what is in the picture already.
                int from = last + 1;
                foreach (TownLine t in own.Towns)
                    if (t.Run.To >= t.Run.From && t.Run.To <= last && t.Run.To >= first) from = Mathf.Max(from, t.Run.To + own.MinGap + 1);
                if (!layer.town)
                    for (int cycle = Mathf.FloorToInt((float)(first - own.Longest) / own.Period); cycle * own.Period <= last; cycle++)
                        foreach (Run g in own.Groups)
                        {
                            int a = g.From + cycle * own.Period, b = g.To + cycle * own.Period;
                            if (a <= last && b >= first) from = Mathf.Max(from, b + own.MinGap + 1);
                        }
                if (from > run.From) run.From = from;
                if (run.To - run.From < 1) run = new Run { From = 0, To = -1 }; // no room for it
            }
            own.Towns.Add(new TownLine { Station = town.Station, Middle = middle, Run = run, Wanted = true });
        }

        private static Run Around(ParallaxLayerDef layer, Layout own, float middle)
        {
            int at = Mathf.FloorToInt(middle / own.Step), reach = Mathf.Max(1, Mathf.RoundToInt(layer.townRange / own.Step));
            return new Run { From = at - reach, To = at + reach };
        }

        private static bool Touches(Run r, int first, int last) => r.To >= r.From && r.To >= first && r.From <= last;

        /// <summary>The lines around the stations; two that (nearly) meet are one.</summary>
        private void CollectLines(Layout own)
        {
            lines.Clear();
            foreach (TownLine t in own.Towns)
            {
                if (t.Run.To < t.Run.From) continue;
                Run r = t.Run;
                for (int i = lines.Count - 1; i >= 0; i--)
                {
                    if (lines[i].To + own.MinGap < r.From || r.To + own.MinGap < lines[i].From) continue;
                    r = new Run { From = Mathf.Min(r.From, lines[i].From), To = Mathf.Max(r.To, lines[i].To) };
                    lines.RemoveAt(i);
                }
                lines.Add(r);
            }
        }

        private bool NearLine(Run group, int gap)
        {
            foreach (Run l in lines) if (group.To + gap >= l.From && l.To + gap >= group.From) return true;
            return false;
        }

        // ------------------------------------------------------------------ Pieces

        private static void AddRun(ParallaxBackgroundDef def, ParallaxLayerDef layer, Layout own, Run run, int first, int last,
            float scroll, float time, List<ParallaxPlacement> results)
        {
            int from = Mathf.Max(run.From, first - 1), to = Mathf.Min(run.To, last + 1), slots = layer.VariantCount;
            for (int cell = from; cell <= to; cell++)
            {
                bool start = cell == run.From, end = cell == run.To;
                int slot = start ? 0 : end ? slots - 1 : Middle(layer, cell);
                Vector2 size = def.SpriteSize(layer, slot);
                float left = cell * own.Step;
                results.Add(new ParallaxPlacement
                {
                    // The start piece ends where the next one begins; the others begin where the one before ended.
                    X = (start ? left + own.Step - size.x : left) - scroll, Y = layer.y, Width = size.x, Height = size.y,
                    Variant = slot, AnimTime = time, AnimPhase = ParallaxBackgroundDef.Hash01(layer.seed + 101, cell), CopyId = cell, LayerX = left,
                });
            }
        }

        /// <summary>One of the sprites between the first and the last, by chance.</summary>
        private static int Middle(ParallaxLayerDef layer, int cell)
        {
            int n = layer.VariantCount - 2;
            if (n <= 0) return 0;
            if (n == 1) return 1;
            float total = 0f;
            for (int i = 1; i <= n; i++) total += layer.Weight(i);
            if (total <= 0f) return 1;
            float r = ParallaxBackgroundDef.Hash01(layer.seed + 211, cell) * total;
            for (int i = 1; i <= n; i++)
            {
                r -= layer.Weight(i);
                if (r < 0f) return i;
            }
            return 1;
        }
    }
}
