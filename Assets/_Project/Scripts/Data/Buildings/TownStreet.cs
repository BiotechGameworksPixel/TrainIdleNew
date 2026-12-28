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
            /// <summary>0..1: houses with a low number are there first when a town fades in.</summary>
            public float Dice;
            /// <summary>0..1: the order they are built in as the town grows (the middle of town first).</summary>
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
            if (first != null) street.Put(kit, layer, first, pixels, start, range, rng);
            for (int side = 0; side < 2; side++)
            {
                BuildingPlan before = first;
                float at = side == 0 ? start + width : start;
                for (int i = 0; i < MostPerSide; i++)
                {
                    at += side == 0 ? Gap(layer, rng) : -Gap(layer, rng);
                    float far = Mathf.Abs(at) / range;
                    if (far > 1f) break;
                    // A solid middle, then fewer and fewer houses towards the edge of town.
                    bool built = rng.NextDouble() < layer.TownShare((1f - far) * 1.7f);
                    BuildingPlan next = street.Lot(kit, pixels, styles, rng, onlyOnce, before, Mathf.Abs(at), range, landmarks && built && far < 0.55f, out width);
                    if (side == 1) at -= width;
                    if (next != null && built) street.Put(kit, layer, next, pixels, at, range, rng);
                    if (side == 0) at += width;
                    if (next != null) before = next;
                }
            }
            street.SetBuildOrder();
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

        /// <summary>Spreads the order evenly over the town's levels: at half of its growth half of the houses stand.</summary>
        private void SetBuildOrder()
        {
            List<int> order = new List<int>(houses.Count);
            for (int i = 0; i < houses.Count; i++) order.Add(i);
            order.Sort((a, b) => houses[a].BuiltAt.CompareTo(houses[b].BuiltAt));
            for (int k = 0; k < order.Count; k++)
            {
                House h = houses[order[k]];
                h.BuiltAt = (k + 1) / (float)order.Count;
                houses[order[k]] = h;
            }
        }

        /// <summary>A band of <paramref name="count"/> houses that repeats: the countryside, or a layer without towns.</summary>
        public static TownStreet Band(BuildingKitDef kit, ParallaxLayerDef layer, float pixels, int seed, int count = 16)
        {
            TownStreet street = new TownStreet();
            if (kit == null || layer == null) return street;
            System.Random rng = new System.Random(BuildingGenerator.Mix(seed));
            float x = 0f;
            BuildingPlan before = null;
            for (int i = 0; i < count; i++)
            {
                BuildingPlan next = BuildingGenerator.Next(kit, rng, default, before, null);
                if (next == null) break;
                street.Put(kit, layer, next, pixels, x, 1f, rng);
                x += next.width * pixels + Gap(layer, rng);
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

        private void Put(BuildingKitDef kit, ParallaxLayerDef layer, BuildingPlan plan, float pixels, float x, float range, System.Random rng)
        {
            float w = plan.width * pixels;
            float dice = (float)rng.NextDouble(), order = (float)rng.NextDouble();
            float y = (float)rng.NextDouble() * 2f - 1f, shade = (float)rng.NextDouble() * 2f - 1f;
            houses.Add(new House
            {
                Plan = plan, X = x, Width = w, Height = plan.height * pixels,
                YOffset = Mathf.Round(y * layer.yJitter), Shade = shade * layer.shadeJitter,
                Dice = dice,
                // From the station outwards, with a little chance in it so the edge of a growing town is loose.
                BuiltAt = Mathf.Lerp(Mathf.Clamp01(Mathf.Abs(x + w * 0.5f) / range), order, 0.15f),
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
    /// Where the houses of every <see cref="ParallaxLayerDef.buildings"/> layer are this frame. A town's street belongs to its
    /// station: with the train at the platform its middle is right there, and it comes and goes with the station at the
    /// layer's own parallax speed. Streets are made when a town is first in reach and thrown away after it.
    /// </summary>
    public sealed class TownStreets
    {
        private sealed class Kept
        {
            public TownStreet Street;
            public int Key;
            public int Used;
            public float Grown = -1f;
        }

        private sealed class LayerStreets
        {
            public readonly List<Kept> Towns = new List<Kept>();
            public Kept Band;
            // The countryside: which copies are there was decided when they first came up (off-screen).
            public readonly Dictionary<int, bool> Decided = new Dictionary<int, bool>();
        }

        private const int KeepStreets = 4;
        private readonly Dictionary<ParallaxLayerDef, LayerStreets> layers = new Dictionary<ParallaxLayerDef, LayerStreets>();
        private int frame;
        private float lastTime;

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
            if (layer == null || !layer.enabled || layer.buildings == null || layer.mode == ParallaxLayerMode.Occasional || layer.mode == ParallaxLayerMode.Stretch) return;
            if (!layers.TryGetValue(layer, out LayerStreets own)) layers[layer] = own = new LayerStreets();
            frame++;
            float dt = Mathf.Clamp(time - lastTime, 0f, 0.25f);
            lastTime = time;
            float pixels = Mathf.Max(0.05f, def.pixelScale) * Mathf.Max(0.05f, layer.scale);
            int settings = Settings(layer, pixels);
            float speed = layer.parallax * motion;

            if (!layer.townDensity || layer.townOutside > 0f)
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
            if (!layer.townDensity) return;

            bool one = previous.Exists && next.Exists && previous.Station == next.Station && Mathf.Abs(previous.X - next.X) < 1f;
            float fadePrevious = 1f, fadeNext = 1f;
            if (layer.townFadeIn > 0f)
            {
                // The town appears as the train arrives and goes after it has left.
                float trip = previous.Exists && next.Exists && !one ? next.X - previous.X : float.MaxValue;
                if (previous.Exists) fadePrevious = layer.TownArrival(previous.X - dockX, trip);
                if (next.Exists) fadeNext = layer.TownArrival(next.X - dockX, trip);
            }
            else if (previous.Exists && next.Exists && !one)
            {
                // Far, slow layers barely move on a trip: both towns would be in view at once, or one would jump in. They
                // change over half way instead, house by house.
                float apart = (next.X - previous.X) * speed;
                if (apart < (xMax - xMin) + 2f * layer.townRange)
                {
                    float trip = Mathf.Clamp01((dockX - previous.X) / Mathf.Max(1f, next.X - previous.X));
                    fadePrevious = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.6f, trip));
                    fadeNext = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 0.7f, trip));
                }
            }
            bool front = FrontRow(def, layer);
            DrawTown(layer, own, settings, pixels, front, previous, StreetX(previous, dockX, speed), fadePrevious, dt, time, xMin, xMax, results);
            if (!one) DrawTown(layer, own, settings, pixels, front, next, StreetX(next, dockX, speed), fadeNext, dt, time, xMin, xMax, results);
            Forget(own);
        }

        /// <summary>The nearest row of town houses in this background: churches and town halls stand in it.</summary>
        private static bool FrontRow(ParallaxBackgroundDef def, ParallaxLayerDef layer)
        {
            for (int i = def.layers.Count - 1; i >= 0; i--)
            {
                ParallaxLayerDef l = def.layers[i];
                if (l != null && l.enabled && l.buildings != null && l.townDensity) return l == layer;
            }
            return true;
        }

        /// <summary>Where the middle of a town's street is: at the platform when the train is, and slower than the rails before and after.</summary>
        private static float StreetX(ParallaxTown town, float dockX, float speed) => town.Exists ? dockX + (town.X - dockX) * speed : float.NaN;

        private void DrawTown(ParallaxLayerDef layer, LayerStreets own, int settings, float pixels, bool front, ParallaxTown town, float middle, float fade,
            float dt, float time, float xMin, float xMax, List<ParallaxPlacement> results)
        {
            if (!town.Exists || fade <= 0.001f) return;
            float reach = layer.townRange + 300f * pixels;
            if (middle + reach < xMin || middle - reach > xMax) return;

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
            kept.Grown = kept.Grown < 0f ? grown : Mathf.MoveTowards(kept.Grown, grown, dt * 0.05f); // a new level: houses fade in one by one

            IReadOnlyList<TownStreet.House> houses = kept.Street.Houses;
            for (int i = 0; i < houses.Count; i++)
            {
                TownStreet.House h = houses[i];
                float x = middle + h.X - layer.startOffset;
                if (x + h.Width < xMin || x > xMax) continue;
                float show = Mathf.Clamp01(fade * 2.5f - h.Dice * 1.5f) * Mathf.Clamp01((kept.Grown - h.BuiltAt) / 0.05f + 1f);
                if (show <= 0.001f) continue;
                Add(layer, kit, h, x, 1f - show, time, pixels, i, results);
            }
        }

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
                    if (layer.townDensity)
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
                    Add(layer, kit, h, x, 0f, time, pixels, id, results);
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
        private static void Add(ParallaxLayerDef layer, BuildingKitDef kit, TownStreet.House h, float x, float fade, float time, float pixels, int id, List<ParallaxPlacement> results)
        {
            if (h.Sprite == null) return;
            float y = layer.y + h.YOffset;
            results.Add(new ParallaxPlacement
            {
                X = x, Y = y, Width = h.Width, Height = h.Height, Sprite = h.Sprite, Shade = h.Shade, Fade = fade, AnimTime = time, CopyId = id, LayerX = h.X,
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
                    X = x + p.x * pixels, Y = y + p.y * pixels, Width = p.width * pixels, Height = p.height * pixels, Flip = p.flip,
                    Sprite = s, Shade = h.Shade, Fade = fade, AnimTime = time, CopyId = id, LayerX = h.X,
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
                h = h * 31 + l.townRange.GetHashCode();
                h = h * 31 + l.townInside.GetHashCode();
                h = h * 31 + l.townOutside.GetHashCode();
                h = h * 31 + l.yJitter.GetHashCode();
                h = h * 31 + l.shadeJitter.GetHashCode();
                return h * 31 + (int)l.mode * 2 + (l.townDensity ? 1 : 0);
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
