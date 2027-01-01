using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>
    /// A row of houses made from a <see cref="BuildingKitDef"/>, drawn into one texture. Either a town's street (positions from
    /// the station outwards, thinning out towards its edge) or a band that repeats (houses in the countryside).
    /// The same kit, layer settings and seed always give the same street.
    /// </summary>
    public sealed class TownStreet : IDisposable
    {
        public struct House
        {
            public BuildingPlan Plan;
            public Sprite Sprite;
            /// <summary>Left edge in canvas pixels, from the middle of town (or the start of the band).</summary>
            public float X;
            public float Width, Height, YOffset, Shade;
            /// <summary>Drawn mirrored, the whole house as one picture.</summary>
            public bool Flip;
            /// <summary>0..1: how far the town must have grown for this house to stand (the middle of town first). Above 1: never.</summary>
            public float BuiltAt;
            /// <summary>Its pieces that move (smoke, flags), by number. Null when there are none.</summary>
            public List<int> Moving;
        }

        private readonly List<House> houses = new List<House>();
        private readonly List<Sprite> sprites = new List<Sprite>();
        private Texture2D texture;

        public IReadOnlyList<House> Houses => houses;
        public Texture2D Texture => texture;
        /// <summary>Length of a repeating band.</summary>
        public float Period { get; private set; }

        private const int MostPerSide = 60;

        /// <summary>
        /// A town's street. <paramref name="pixels"/> = canvas pixels per art pixel; <paramref name="landmarks"/> = its
        /// one-per-town houses may stand in this row (only the front one, or a town would have two churches).
        /// </summary>
        public static TownStreet ForTown(BuildingKitDef kit, ParallaxLayerDef layer, float pixels, IReadOnlyList<string> styles, int seed, bool landmarks = true)
        {
            TownStreet street = new TownStreet();
            if (kit == null || layer == null) return street;
            styles = Known(kit, styles);
            System.Random rng = new System.Random(BuildingGenerator.Mix(seed));
            HashSet<string> onlyOnce = new HashSet<string>();
            float range = Mathf.Max(50f, layer.townRange);

            // One house in the middle, then outwards on both sides.
            BuildingPlan first = street.Lot(kit, pixels, styles, rng, onlyOnce, null, 0f, range, landmarks, out float width);
            float start = -width * 0.5f + ((float)rng.NextDouble() - 0.5f) * 40f;
            if (first != null) street.Put(kit, layer, first, pixels, start, rng);
            for (int side = 0; side < 2; side++)
            {
                BuildingPlan before = first;
                float at = side == 0 ? start + width : start;
                int block = Block(layer, rng);
                for (int i = 0; i < MostPerSide; i++)
                {
                    float space = Space(layer, rng, ref block);
                    at += side == 0 ? space : -space;
                    float far = Mathf.Abs(at) / range;
                    if (far > 1f) break;
                    bool built = rng.NextDouble() < layer.townInside;
                    BuildingPlan next = street.Lot(kit, pixels, styles, rng, onlyOnce, before, Mathf.Abs(at), range, landmarks && built && far < 0.55f, out width);
                    if (side == 1) at -= width;
                    if (next != null && built) street.Put(kit, layer, next, pixels, at, rng);
                    if (side == 0) at += width;
                    if (next != null) before = next;
                }
            }
            street.SetBuildOrder(layer, range);
            street.Bake(kit);
            return street;
        }

        /// <summary>The town's styles that this kit has. None of them (another kit was put in): all of the kit's styles.</summary>
        private static IReadOnlyList<string> Known(BuildingKitDef kit, IReadOnlyList<string> styles)
        {
            if (styles == null || styles.Count == 0) return null;
            List<string> known = new List<string>();
            foreach (string s in styles) if (kit.parts.Exists(p => p != null && p.styles.Contains(s))) known.Add(s);
            return known.Count > 0 ? known : null;
        }

        private const int GrowthSteps = 40;

        /// <summary>How far a town that has grown this much reaches to each side.</summary>
        private static float Reach(float range, float grown) => range * Mathf.Lerp(0.3f, 1f, grown);

        /// <summary>
        /// Which houses stand at which size of the town. At every size the street is solid in the middle, and towards the edge
        /// each gap is at least as wide as the one before. Goes from the full town down to the smallest one and only ever takes
        /// houses away, so a growing town never loses one.
        /// </summary>
        private void SetBuildOrder(ParallaxLayerDef layer, float range)
        {
            List<int> right = new List<int>(), left = new List<int>();
            for (int i = 0; i < houses.Count; i++)
            {
                House h = houses[i];
                h.BuiltAt = i == 0 ? 0f : 2f;
                houses[i] = h;
                if (i > 0) (h.X > houses[0].X ? right : left).Add(i);
            }
            if (houses.Count == 0) return;
            right.Sort((a, b) => houses[a].X.CompareTo(houses[b].X));
            left.Sort((a, b) => houses[b].X.CompareTo(houses[a].X));
            for (int step = GrowthSteps; step >= 0; step--)
            {
                float grown = step / (float)GrowthSteps, reach = Reach(range, grown);
                Thin(right, 1, layer, range, reach, grown);
                Thin(left, -1, layer, range, reach, grown);
            }
            houses.RemoveAll(h => h.BuiltAt > 1f); // nobody would ever see them
        }

        /// <summary>Walks outwards along one side, and keeps the houses that stand when the town reaches this far.</summary>
        private void Thin(List<int> side, int direction, ParallaxLayerDef layer, float range, float reach, float grown)
        {
            float solid = reach * (1f - layer.edgeShare), last = 0f;
            float widest = layer.edgeGap * reach / range; // a small town has a short edge
            float end = direction > 0 ? houses[0].X + houses[0].Width : -houses[0].X; // outer end of the house before
            int kept = 0;
            for (int k = 0; k < side.Count; k++)
            {
                House h = houses[side[k]];
                float near = direction > 0 ? h.X : -h.X - h.Width, gap = near - end;
                if (near + h.Width * 0.5f > reach) break;
                if (near > solid)
                {
                    float t = Mathf.Clamp01((near - solid) / Mathf.Max(1f, reach - solid));
                    if (gap < Mathf.Max(last, widest * t)) continue;
                    last = gap;
                }
                end = near + h.Width;
                h.BuiltAt = grown;
                houses[side[k]] = h;
                side[kept++] = side[k];
            }
            side.RemoveRange(kept, side.Count - kept);
        }

        /// <summary>A band of <paramref name="count"/> houses that repeats: the countryside, or a layer without towns.</summary>
        public static TownStreet Band(BuildingKitDef kit, ParallaxLayerDef layer, float pixels, int seed, int count = 16)
        {
            TownStreet street = new TownStreet();
            if (kit == null || layer == null) return street;
            System.Random rng = new System.Random(BuildingGenerator.Mix(seed));
            float x = 0f;
            BuildingPlan before = null;
            int block = Block(layer, rng);
            for (int i = 0; i < count; i++)
            {
                BuildingPlan next = BuildingGenerator.Next(kit, rng, default, before, null);
                if (next == null) break;
                street.Put(kit, layer, next, pixels, x, rng);
                x += next.width * pixels + Space(layer, rng, ref block);
                before = next;
            }
            street.Period = x;
            street.Bake(kit);
            return street;
        }

        /// <summary>The next house for a spot this far from the middle of town.</summary>
        private BuildingPlan Lot(BuildingKitDef kit, float pixels, IReadOnlyList<string> styles, System.Random rng,
            HashSet<string> onlyOnce, BuildingPlan before, float distance, float range, bool landmarks, out float width)
        {
            BuildingWish wish = new BuildingWish { Styles = styles, NoLandmarks = !landmarks };
            if (kit.tallInTheMiddle && kit.maxFloors > 1)
            {
                float middle = 1f - Mathf.Clamp01(distance / range);
                float high = Mathf.Lerp(1f, kit.maxFloors, Mathf.Clamp01(middle * 1.5f + ((float)rng.NextDouble() - 0.5f) * 0.4f));
                wish.MaxFloors = Mathf.Clamp(Mathf.RoundToInt(high), Mathf.Min(kit.minFloors, kit.maxFloors), kit.maxFloors);
            }
            BuildingPlan plan = BuildingGenerator.Next(kit, rng, wish, before, onlyOnce);
            width = (plan != null ? plan.width : 40) * pixels;
            return plan;
        }

        /// <summary>How many houses stand close together before the next open space. Without open spaces no chance is used up: the streets stay as they were.</summary>
        private static int Block(ParallaxLayerDef layer, System.Random rng) =>
            layer.lotMax > 0f ? rng.Next(Mathf.Max(1, layer.blockMin), Mathf.Max(1, layer.blockMin, layer.blockMax) + 1) : 0;

        /// <summary>The space after a house: narrow within a block, a yard or an open lot after it.</summary>
        private static float Space(ParallaxLayerDef layer, System.Random rng, ref int block)
        {
            if (layer.lotMax <= 0f || --block > 0) return Gap(layer, rng);
            block = Block(layer, rng);
            float t = (float)rng.NextDouble();
            return Mathf.Lerp(Mathf.Min(layer.lotMin, layer.lotMax), layer.lotMax, t * t); // many yards, few wide lots
        }

        private static float Gap(ParallaxLayerDef layer, System.Random rng)
        {
            float lo = layer.gap, hi = layer.mode == ParallaxLayerMode.Scatter ? Mathf.Max(layer.gap, layer.gapMax) : layer.gap;
            return lo + (float)rng.NextDouble() * (hi - lo);
        }

        private static List<int> MovingPieces(BuildingKitDef kit, BuildingPlan plan)
        {
            List<int> list = null;
            for (int i = 0; i < plan.pieces.Count; i++)
            {
                BuildingPart part = kit.Find(plan.pieces[i].part);
                if (part != null && part.sprite != null && part.IsAnimated) (list ??= new List<int>()).Add(i);
            }
            return list;
        }

        private void Put(BuildingKitDef kit, ParallaxLayerDef layer, BuildingPlan plan, float pixels, float x, System.Random rng)
        {
            float w = plan.width * pixels;
            bool flip = rng.NextDouble() < 0.5;
            rng.NextDouble(); // keeps every town's street as it was
            float y = (float)rng.NextDouble() * 2f - 1f, shade = (float)rng.NextDouble() * 2f - 1f;
            houses.Add(new House
            {
                Plan = plan, X = x, Width = w, Height = plan.height * pixels,
                YOffset = Mathf.Round(y * layer.yJitter), Shade = shade * layer.shadeJitter, Flip = flip,
                Moving = MovingPieces(kit, plan),
            });
        }

        private void Bake(BuildingKitDef kit)
        {
            if (houses.Count == 0) return;
            List<BuildingPlan> plans = new List<BuildingPlan>(houses.Count);
            foreach (House h in houses) plans.Add(h.Plan);
            texture = BuildingBaker.Bake(kit, plans, sprites);
            BuildingPixels.ReleaseSheets();
            for (int i = 0; i < houses.Count; i++)
            {
                House h = houses[i];
                h.Sprite = sprites[i];
                houses[i] = h;
            }
        }

        public void Dispose()
        {
            BuildingBaker.Destroy(texture, sprites);
            texture = null;
            houses.Clear();
        }
    }

    /// <summary>A station as the scenery sees it: where it is now, which houses it has and how far it has grown.</summary>
    public struct ParallaxTown
    {
        /// <summary>Its settings (houses, styles, street number). Null = just a spot.</summary>
        public StationDef Station;
        /// <summary>Position in view pixels. NaN = no town.</summary>
        public float X;
        public int Level;

        public static ParallaxTown None => new ParallaxTown { X = float.NaN };
        public static ParallaxTown At(float x, StationDef station = null, int level = 0) => new ParallaxTown { X = x, Station = station, Level = level };

        public bool Exists => !float.IsNaN(X);
        /// <summary>Which street this town has: always the same one, unless its number is changed in the Building Maker.</summary>
        public int Seed => Station == null ? 1 : unchecked(BuildingGenerator.Hash(Station.Id) + Station.BuildingSeed * 7907);
        /// <summary>Share of its houses that stand at its level when a layer grows with the town: the ones nearest to the station.</summary>
        public float Grown => Station == null ? 1f : Mathf.Lerp(0.2f, 1f, Mathf.Clamp01(Level / (float)Mathf.Max(1, Station.MaxTownLevel)));
    }

    /// <summary>
    /// Where the houses of every <see cref="ParallaxLayerDef.buildings"/> layer, and the copies of every layer with the Town tag, are this frame. A town's street belongs to its
    /// station: with the train at the platform its middle is right there, and it comes and goes with the station at the
    /// layer's own parallax speed. Houses are solid: they come in from the side and leave by the side, never by fading. Streets are made when a town is first in reach and thrown away after it.
    /// </summary>
    public sealed class TownStreets
    {
        private sealed class Kept
        {
            public TownStreet Street;
            public int Key;
            public int Used;
        }

        /// <summary>One time that a town goes by. It moves with its layer until it has left the picture, whatever the train does.</summary>
        private sealed class Visit
        {
            public ParallaxTown Town;
            /// <summary>Middle of its street (view px).</summary>
            public float X;
            /// <summary>Houses left of this (px from the middle) were left out: they would have come up in view.</summary>
            public float From;
            public int Key;
            /// <summary>Per house: 0 not up yet, 1 it stands, -1 it doesn't. Decided outside the picture.</summary>
            public sbyte[] Stands;
            /// <summary>The same for the copies of a layer of sprites with the Town tag, by copy.</summary>
            public Dictionary<int, bool> Copies;
            public bool Wanted;
        }

        private sealed class LayerStreets
        {
            public readonly List<Kept> Towns = new List<Kept>();
            public readonly List<Visit> Visits = new List<Visit>();
            public float LastScroll;
            public Kept Band;
            // The countryside: which copies are there was decided when they first came up (off-screen).
            public readonly Dictionary<int, bool> Decided = new Dictionary<int, bool>();
        }

        private const int KeepStreets = 4;
        private readonly Dictionary<ParallaxLayerDef, LayerStreets> layers = new Dictionary<ParallaxLayerDef, LayerStreets>();
        private int frame;

        /// <summary>Streets that exist right now (tests).</summary>
        public int Count
        {
            get
            {
                int n = 0;
                foreach (LayerStreets l in layers.Values) n += l.Towns.Count + (l.Band != null ? 1 : 0);
                return n;
            }
        }

        public void Clear()
        {
            foreach (LayerStreets l in layers.Values)
            {
                foreach (Kept k in l.Towns) k.Street.Dispose();
                l.Band?.Street.Dispose();
            }
            layers.Clear();
        }

        public void GetPlacements(ParallaxBackgroundDef def, ParallaxLayerDef layer, float scroll, float time, float xMin, float xMax,
            ParallaxTown previous, ParallaxTown next, float dockX, float motion, List<ParallaxPlacement> results)
        {
            results.Clear();
            if (layer == null || !layer.enabled || (layer.buildings == null && !(layer.town && layer.sprite != null)) || layer.mode == ParallaxLayerMode.Occasional || layer.mode == ParallaxLayerMode.Stretch) return;
            if (!layers.TryGetValue(layer, out LayerStreets own)) layers[layer] = own = new LayerStreets();
            frame++;
            float pixels = Mathf.Max(0.05f, def.pixelScale) * Mathf.Max(0.05f, layer.scale);
            int settings = Settings(layer, pixels);
            float speed = layer.parallax * motion;

            if (layer.buildings != null && !layer.OnlyInTowns)
            {
                BuildingKitDef kit = layer.buildings;
                int key = Key(settings, kit, 0, null);
                if (own.Band == null || own.Band.Key != key)
                {
                    own.Band?.Street.Dispose();
                    own.Band = new Kept { Key = key, Street = TownStreet.Band(kit, layer, pixels, layer.seed * 7919 + 17) };
                    own.Decided.Clear();
                }
                DrawBand(layer, kit, own, ParallaxBackgroundDef.LayerScroll(layer, scroll, time), time, xMin, xMax, pixels,
                    StreetX(previous, dockX, speed), StreetX(next, dockX, speed), results);
            }
            if (!layer.HasTownStreets) return;

            bool one = previous.Exists && next.Exists && previous.Station == next.Station && Mathf.Abs(previous.X - next.X) < 1f;
            foreach (Visit v in own.Visits)
            {
                v.X -= (scroll - own.LastScroll) * layer.parallax;
                v.Wanted = false;
            }
            own.LastScroll = scroll;
            float previousX = StreetX(previous, dockX, speed), nextX = one ? float.NaN : StreetX(next, dockX, speed);
            Visit first = Follow(own, previous, previousX), second = Follow(own, next, nextX);
            // Another train, or a long time went by at once: a new picture, with every house in its place from the start.
            if (first == null && second == null) own.Visits.Clear();
            bool fresh = own.Visits.Count == 0;
            if (first == null && previous.Exists) Begin(own, layer, previous, previousX, fresh, xMax);
            if (second == null && next.Exists && !one) Begin(own, layer, next, nextX, fresh, xMax);

            bool front = FrontRow(def, layer);
            float reach = layer.townRange + (layer.buildings != null ? 300f * pixels : WidestCopy(def, layer));
            for (int i = own.Visits.Count - 1; i >= 0; i--)
            {
                Visit v = own.Visits[i];
                if (!v.Wanted && (v.X + reach < xMin || v.X - reach > xMax)) own.Visits.RemoveAt(i);
            }
            foreach (Visit v in own.Visits)
            {
                if (v.X + reach < xMin || v.X - reach > xMax) continue;
                if (layer.buildings != null) DrawTown(layer, own, settings, pixels, front, v, time, xMin, xMax, results);
                else DrawCopies(def, layer, settings, v, time, xMin, xMax, results);
            }
            Forget(own);
        }

        /// <summary>The nearest row of town houses in this background: churches and town halls stand in it.</summary>
        private static bool FrontRow(ParallaxBackgroundDef def, ParallaxLayerDef layer)
        {
            for (int i = def.layers.Count - 1; i >= 0; i--)
            {
                ParallaxLayerDef l = def.layers[i];
                if (l != null && l.enabled && l.buildings != null && l.HasTownStreets) return l == layer;
            }
            return true;
        }

        /// <summary>Where the middle of a town's street is: at the platform when the train is, and slower than the rails before and after.</summary>
        private static float StreetX(ParallaxTown town, float dockX, float speed) => town.Exists ? dockX + (town.X - dockX) * speed : float.NaN;

        /// <summary>The visit that is this town's, put where the town is now. Null: there is none yet.</summary>
        private static Visit Follow(LayerStreets own, ParallaxTown town, float x)
        {
            if (!town.Exists || float.IsNaN(x)) return null;
            Visit best = null;
            float nearest = 400f; // small corrections; further off it is another visit
            foreach (Visit v in own.Visits)
            {
                float d = Mathf.Abs(v.X - x);
                if (v.Wanted || v.Town.Station != town.Station || d > nearest) continue;
                nearest = d;
                best = v;
            }
            if (best == null) return null;
            best.Town = town;
            best.X = x;
            best.Wanted = true;
            return best;
        }

        /// <summary>
        /// A town comes up. Houses that would stand in the picture already (a short trip, a layer that hardly moves), or in the
        /// street of the town before, are left out: a house only ever comes in from the side.
        /// </summary>
        private static void Begin(LayerStreets own, ParallaxLayerDef layer, ParallaxTown town, float x, bool fresh, float xMax)
        {
            float from = fresh ? float.NegativeInfinity : xMax;
            foreach (Visit v in own.Visits) from = Mathf.Max(from, v.X + layer.townRange);
            own.Visits.Add(new Visit { Town = town, X = x, From = from - x, Wanted = true });
        }

        private void DrawTown(ParallaxLayerDef layer, LayerStreets own, int settings, float pixels, bool front, Visit visit,
            float time, float xMin, float xMax, List<ParallaxPlacement> results)
        {
            ParallaxTown town = visit.Town;
            BuildingKitDef kit = town.Station != null && town.Station.BuildingKit != null ? town.Station.BuildingKit : layer.buildings;
            IReadOnlyList<string> styles = town.Station != null ? town.Station.BuildingStyles : null;
            int seed = unchecked(town.Seed * 31 + layer.seed);
            int key = Key(front ? settings : ~settings, kit, seed, styles);
            Kept kept = null;
            foreach (Kept k in own.Towns) if (k.Key == key) kept = k;
            if (kept == null)
            {
                kept = new Kept { Key = key, Street = TownStreet.ForTown(kit, layer, pixels, styles, seed, front) };
                own.Towns.Add(kept);
            }
            kept.Used = frame;
            float grown = layer.growWithTown ? town.Grown : 1f;

            IReadOnlyList<TownStreet.House> houses = kept.Street.Houses;
            if (visit.Stands == null || visit.Key != key)
            {
                if (visit.Stands != null) visit.From = float.NegativeInfinity; // the kit or the layer was edited: show all of it
                visit.Stands = new sbyte[houses.Count];
                visit.Key = key;
            }
            for (int i = 0; i < houses.Count; i++)
            {
                TownStreet.House h = houses[i];
                float at = h.X - layer.startOffset, x = visit.X + at;
                if (x > xMax) { visit.Stands[i] = 0; continue; }
                if (x + h.Width < xMin) continue;
                // A level gained while the town is in view builds its houses for the next visit, or out of sight.
                if (visit.Stands[i] == 0) visit.Stands[i] = (sbyte)(at >= visit.From && grown >= h.BuiltAt - 0.001f ? 1 : -1);
                if (visit.Stands[i] > 0) Add(layer, kit, h, x, time, pixels, i, results);
            }
        }

        private static float WidestCopy(ParallaxBackgroundDef def, ParallaxLayerDef layer)
        {
            float w = 0f;
            for (int i = 0; i < layer.VariantCount; i++) w = Mathf.Max(w, def.SpriteSize(layer, i).x);
            return w * (1f + layer.scaleJitter);
        }

        /// <summary>
        /// A layer of sprites with the Town tag. Tile: the first copy stands in the middle of the station, the others to both
        /// sides of it. Scatter: every town shows another stretch of the layer. Drift (wind) doesn't move them.
        /// </summary>
        private void DrawCopies(ParallaxBackgroundDef def, ParallaxLayerDef layer, int settings, Visit visit, float time, float xMin, float xMax,
            List<ParallaxPlacement> results)
        {
            if (visit.Copies == null || visit.Key != settings)
            {
                if (visit.Copies != null) visit.From = float.NegativeInfinity; // edited: show all of it
                visit.Copies = new Dictionary<int, bool>();
                visit.Key = settings;
            }
            float along = layer.mode == ParallaxLayerMode.Tile ? def.SpriteSize(layer).x * 0.5f : (visit.Town.Seed & 127) * 977f;
            def.GetPlacements(layer, 0f, time, xMin, xMax, 0f, copies, along + layer.startOffset - visit.X - ParallaxBackgroundDef.LayerScroll(layer, 0f, time));
            foreach (ParallaxPlacement p in copies)
            {
                float at = p.X - visit.X;
                if (!visit.Copies.TryGetValue(p.CopyId, out bool there))
                    visit.Copies[p.CopyId] = there = at >= visit.From && Mathf.Abs(at + p.Width * 0.5f + layer.startOffset) <= Mathf.Max(layer.townRange, p.Width * 0.5f);
                if (there) results.Add(p);
            }
        }

        private readonly List<ParallaxPlacement> copies = new List<ParallaxPlacement>();

        private static void DrawBand(ParallaxLayerDef layer, BuildingKitDef kit, LayerStreets own, float scroll, float time, float xMin, float xMax,
            float pixels, float townA, float townB, List<ParallaxPlacement> results)
        {
            TownStreet band = own.Band.Street;
            if (band.Period < 1f) return;
            int cycle = Mathf.FloorToInt((scroll + xMin) / band.Period);
            for (int guard = 0; guard < 64; guard++, cycle++)
            {
                float start = cycle * band.Period - scroll;
                if (start > xMax) break;
                for (int i = 0; i < band.Houses.Count; i++)
                {
                    TownStreet.House h = band.Houses[i];
                    float x = start + h.X;
                    if (x > xMax) break;
                    if (x + h.Width < xMin) continue;
                    int id = unchecked(cycle * 4099 + i);
                    if (layer.HasTownStreets)
                    {
                        if (!own.Decided.TryGetValue(id, out bool there))
                        {
                            // In the open country only: a town has its own street.
                            bool inTown = Near(x + h.Width * 0.5f, townA, layer.townRange) || Near(x + h.Width * 0.5f, townB, layer.townRange);
                            there = !inTown && ParallaxBackgroundDef.Hash01(layer.seed + 913, id) < layer.townOutside;
                            own.Decided[id] = there;
                            if (own.Decided.Count > 2048) ForgetFar(own.Decided, cycle);
                        }
                        if (!there) continue;
                    }
                    Add(layer, kit, h, x, time, pixels, id, results);
                }
            }
        }

        /// <summary>Decisions about copies that scrolled away long ago.</summary>
        private static void ForgetFar(Dictionary<int, bool> decided, int cycle)
        {
            List<int> far = new List<int>();
            foreach (int id in decided.Keys)
                if (Mathf.Abs(Mathf.FloorToInt(id / 4099f) - cycle) > 8) far.Add(id);
            foreach (int id in far) decided.Remove(id);
        }

        private static bool Near(float x, float town, float range) => !float.IsNaN(town) && Mathf.Abs(x - town) < range;

        /// <summary>The house, and its animated parts on top of it.</summary>
        private static void Add(ParallaxLayerDef layer, BuildingKitDef kit, TownStreet.House h, float x, float time, float pixels, int id, List<ParallaxPlacement> results)
        {
            if (h.Sprite == null) return;
            float y = layer.y + h.YOffset;
            results.Add(new ParallaxPlacement
            {
                X = x, Y = y, Width = h.Width, Height = h.Height, Flip = h.Flip, Sprite = h.Sprite, Shade = h.Shade, AnimTime = time, CopyId = id, LayerX = h.X,
            });
            if (h.Moving == null) return;
            foreach (int i in h.Moving)
            {
                BuildingPiece p = h.Plan.pieces[i];
                BuildingPart part = kit.Find(p.part);
                if (part == null || part.sprite == null || !part.IsAnimated) continue;
                int f = part.anim.FrameAt(time, ParallaxBackgroundDef.Hash01(id + 77, i));
                Sprite s = f <= 0 || part.anim.frames[f - 1] == null ? part.sprite : part.anim.frames[f - 1];
                results.Add(new ParallaxPlacement
                {
                    X = h.Flip ? x + h.Width - (p.x + p.width) * pixels : x + p.x * pixels, Y = y + p.y * pixels,
                    Width = p.width * pixels, Height = p.height * pixels, Flip = p.flip != h.Flip,
                    Sprite = s, Shade = h.Shade, AnimTime = time, CopyId = id, LayerX = h.X,
                });
            }
        }

        private void Forget(LayerStreets own)
        {
            while (own.Towns.Count > KeepStreets)
            {
                Kept oldest = null;
                foreach (Kept k in own.Towns) if (k.Used != frame && (oldest == null || k.Used < oldest.Used)) oldest = k;
                if (oldest == null) return;
                oldest.Street.Dispose();
                own.Towns.Remove(oldest);
            }
        }

        /// <summary>Drops the streets of layers that are gone or don't show houses any more.</summary>
        public void Keep(ParallaxBackgroundDef def)
        {
            if (layers.Count == 0) return;
            List<ParallaxLayerDef> gone = null;
            foreach (ParallaxLayerDef l in layers.Keys)
                if (def == null || l.buildings == null || !def.layers.Contains(l)) (gone ??= new List<ParallaxLayerDef>()).Add(l);
            if (gone == null) return;
            foreach (ParallaxLayerDef l in gone)
            {
                foreach (Kept k in layers[l].Towns) k.Street.Dispose();
                layers[l].Band?.Street.Dispose();
                layers.Remove(l);
            }
        }

        /// <summary>Everything about the layer that changes which houses stand where.</summary>
        private static int Settings(ParallaxLayerDef l, float pixels)
        {
            unchecked
            {
                int h = l.seed * 31 + pixels.GetHashCode();
                h = h * 31 + l.gap.GetHashCode();
                h = h * 31 + l.gapMax.GetHashCode();
                h = h * 31 + l.blockMin * 101 + l.blockMax;
                h = h * 31 + l.lotMin.GetHashCode();
                h = h * 31 + l.lotMax.GetHashCode();
                h = h * 31 + l.edgeShare.GetHashCode();
                h = h * 31 + l.edgeGap.GetHashCode();
                h = h * 31 + l.townRange.GetHashCode();
                h = h * 31 + l.townInside.GetHashCode();
                h = h * 31 + l.townOutside.GetHashCode();
                h = h * 31 + l.yJitter.GetHashCode();
                h = h * 31 + l.shadeJitter.GetHashCode();
                return h * 31 + (int)l.mode * 2 + (l.HasTownStreets ? 1 : 0);
            }
        }

        private static int Key(int settings, BuildingKitDef kit, int seed, IReadOnlyList<string> styles)
        {
            unchecked
            {
                int h = settings * 31 + (kit != null ? kit.GetInstanceID() * 397 ^ kit.Version : 0);
                h = h * 31 + seed;
                if (styles != null) foreach (string s in styles) h = h * 31 + BuildingGenerator.Hash(s);
                return h;
            }
        }
    }
}
