using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>
    /// Runs a <see cref="ParallaxBackgroundDef"/> over time. Tile / Stretch / Scatter layers are pure functions of the
    /// scroll distance and time (<see cref="ParallaxBackgroundDef.GetPlacements"/>); Occasional layers have state
    /// (what is on screen, when the next one comes), kept here in one <see cref="ParallaxEventRunner"/> per layer.
    /// The game view and the Parallax Simulator both use this, so events behave the same in both.
    /// </summary>
    public sealed class ParallaxSimulation : System.IDisposable
    {
        private readonly Dictionary<ParallaxLayerDef, ParallaxEventRunner> runners = new Dictionary<ParallaxLayerDef, ParallaxEventRunner>();
        private readonly List<ParallaxLayerDef> stale = new List<ParallaxLayerDef>();
        private ParallaxBackgroundDef lastDef;
        private float lastScroll, lastTime, lastRail;
        private bool started;

        /// <summary>
        /// Extra canvas pixels beyond each side of the view that still count as "on screen" (the strip keeps a wider
        /// area alive so you can drag to look around). 0 = exactly the view.
        /// </summary>
        public float Margin { get; set; }

        /// <summary>Clears every running event (restart).</summary>
        public void Reset()
        {
            runners.Clear();
            started = false;
            townMemory.Clear();
            streets.Clear();
            rows.Clear();
            houseGroups.Clear();
        }

        /// <summary>Frees the textures of the houses it made.</summary>
        public void Dispose()
        {
            streets.Clear();
            houseGroups.Clear();
        }

        /// <summary>Moves events on to a new scroll distance and time. Call once per frame before drawing.</summary>
        public void Advance(ParallaxBackgroundDef def, float groundScroll, float time, float viewWidth, float viewHeight) =>
            Advance(def, groundScroll, time, viewWidth, viewHeight, groundScroll);

        /// <summary>
        /// Like <see cref="Advance(ParallaxBackgroundDef, float, float, float, float)"/>, with a separate scroll for
        /// Ground layers (<paramref name="railScroll"/>: the rails always move, scenery can be slowed in Settings).
        /// </summary>
        public void Advance(ParallaxBackgroundDef def, float groundScroll, float time, float viewWidth, float viewHeight, float railScroll)
        {
            if (def != lastDef) { Reset(); lastDef = def; }
            if (def == null) return;
            if (!started) { lastScroll = groundScroll; lastRail = railScroll; lastTime = time; started = true; }
            float dt = Mathf.Clamp(time - lastTime, 0f, 0.25f);
            float ground = groundScroll - lastScroll;
            float rail = railScroll - lastRail;
            lastScroll = groundScroll;
            lastRail = railScroll;
            lastTime = time;

            foreach (ParallaxLayerDef layer in def.layers)
                if (layer != null && layer.mode == ParallaxLayerMode.Occasional)
                    Runner(layer).Update(def, layer, dt, layer.isGround ? rail : ground, viewWidth, viewHeight, Margin, !layer.town || StationAround(viewWidth, layer.townRange));

            // Forget runners for layers that were deleted or changed mode.
            stale.Clear();
            foreach (KeyValuePair<ParallaxLayerDef, ParallaxEventRunner> kv in runners)
                if (kv.Key.mode != ParallaxLayerMode.Occasional || !def.layers.Contains(kv.Key)) stale.Add(kv.Key);
            foreach (ParallaxLayerDef l in stale) runners.Remove(l);
            streets.Keep(def);
            rows.Keep(def);
            houseGroups.Keep(def);
        }

        /// <summary>
        /// Like <see cref="ParallaxBackgroundDef.GetPlacements"/>, plus Occasional layers, layers that thicken near towns
        /// and the houses of building kits.
        /// </summary>
        public void GetPlacements(ParallaxBackgroundDef def, ParallaxLayerDef layer, float groundScroll, float time,
            float viewWidth, float viewHeight, List<ParallaxPlacement> results) =>
            GetPlacements(def, layer, groundScroll, time, 0f, viewWidth, viewHeight, results);

        /// <summary>The same for the span <paramref name="xMin"/>..<paramref name="xMax"/> (Occasional layers have their own <see cref="Margin"/>).</summary>
        public void GetPlacements(ParallaxBackgroundDef def, ParallaxLayerDef layer, float groundScroll, float time,
            float xMin, float xMax, float viewHeight, List<ParallaxPlacement> results)
        {
            if (layer != null && layer.mode == ParallaxLayerMode.Occasional)
            {
                results.Clear();
                if (layer.enabled && layer.sprite != null && runners.TryGetValue(layer, out ParallaxEventRunner r)) r.GetPlacements(layer, results);
                return;
            }
            if (layer != null && layer.mode == ParallaxLayerMode.Row)
            {
                rows.GetPlacements(def, layer, groundScroll, time, xMin, xMax, previousTown, nextTown, dockX, motion, results);
                return;
            }
            if (layer != null && (layer.buildings != null || layer.town && layer.mode != ParallaxLayerMode.Stretch))
            {
                streets.GetPlacements(def, layer, groundScroll, time, xMin, xMax, previousTown, nextTown, dockX, motion, results);
                return;
            }
            def.GetPlacements(layer, groundScroll, time, xMin, xMax, viewHeight, results);
            if (layer != null && layer.HasHouseGroups) houseGroups.Apply(layer, xMin, xMax, previousTown, nextTown, dockX, motion, results);
            else ApplyTowns(layer, results);
        }

        // ------------------------------------------------------------------ Towns

        private const float TownBucket = 48f;
        private const int TownSlots = 1024;

        private sealed class TownMemory
        {
            public readonly long[] Keys = new long[TownSlots];   // bucket + 1 (0 = empty)
            public readonly float[] Share = new float[TownSlots];
            public int Settings;
        }

        private readonly Dictionary<ParallaxLayerDef, TownMemory> townMemory = new Dictionary<ParallaxLayerDef, TownMemory>();
        private readonly TownStreets streets = new TownStreets();
        private readonly ParallaxRows rows = new ParallaxRows();
        private readonly ParallaxHouseGroups houseGroups = new ParallaxHouseGroups();
        private ParallaxTown previousTown = ParallaxTown.None, nextTown = ParallaxTown.None;
        private float prevTownX = float.NaN, nextTownX = float.NaN;
        private float dockX = 632f, motion = 1f;

        /// <summary>
        /// Where the stations are now, in view pixels (NaN = none): the one the train left (or is docked at) and the
        /// next one. Layers with Towns ▸ More near towns thicken around these.
        /// </summary>
        public void SetTowns(float previousStationX, float nextStationX) =>
            SetTowns(ParallaxTown.At(previousStationX), ParallaxTown.At(nextStationX), dockX, motion);

        /// <summary>
        /// The same with the stations themselves, so each town gets its own houses. <paramref name="dock"/> = where a station
        /// is while the train stands at it; <paramref name="sceneryMotion"/> = WidgetSettings.backgroundMotion (1 = full).
        /// </summary>
        public void SetTowns(ParallaxTown previous, ParallaxTown next, float dock, float sceneryMotion = 1f)
        {
            previousTown = previous;
            nextTown = next;
            prevTownX = previous.X;
            nextTownX = next.X;
            dockX = dock;
            motion = sceneryMotion;
        }

        /// <summary>Is a station in view, or not further than <paramref name="range"/> outside it?</summary>
        private bool StationAround(float viewWidth, float range) =>
            (prevTownX > -range && prevTownX < viewWidth + range) || (nextTownX > -range && nextTownX < viewWidth + range); // NaN = none: false

        /// <summary>0 = no station within <paramref name="range"/> of <paramref name="x"/>, 1 = right at one.</summary>
        public float TownPresence(float x, float range)
        {
            float d = float.MaxValue;
            if (!float.IsNaN(prevTownX)) d = Mathf.Min(d, Mathf.Abs(x - prevTownX));
            if (!float.IsNaN(nextTownX)) d = Mathf.Min(d, Mathf.Abs(x - nextTownX));
            return d == float.MaxValue ? 0f : 1f - Mathf.Clamp01(d / Mathf.Max(1f, range));
        }

        /// <summary>
        /// Keeps the share of copies the town presence asks for. Each stretch of the layer (48 px) decides its share
        /// the first time it is generated — off-screen — and keeps it, so copies never pop while you can see them;
        /// the count rises as a town comes in and falls after it.
        /// </summary>
        public void ApplyTowns(ParallaxLayerDef layer, List<ParallaxPlacement> results)
        {
            if (layer == null || !layer.townDensity || results.Count == 0) return;
            if (!townMemory.TryGetValue(layer, out TownMemory mem)) townMemory[layer] = mem = new TownMemory();
            int settings = layer.seed ^ (layer.townInside.GetHashCode() * 31) ^ (layer.townOutside.GetHashCode() * 17) ^ layer.townRange.GetHashCode();
            if (mem.Settings != settings)
            {
                System.Array.Clear(mem.Keys, 0, TownSlots); // edited in the simulator: decide again
                mem.Settings = settings;
            }
            int write = 0;
            for (int i = 0; i < results.Count; i++)
            {
                ParallaxPlacement p = results[i];
                long bucket = (long)Mathf.Floor(p.LayerX / TownBucket);
                int slot = (int)(((bucket % TownSlots) + TownSlots) % TownSlots);
                float share;
                if (mem.Keys[slot] == bucket + 1) share = mem.Share[slot];
                else
                {
                    share = layer.TownShare(TownPresence(p.X + p.Width * 0.5f, layer.townRange));
                    mem.Keys[slot] = bucket + 1;
                    mem.Share[slot] = share;
                }
                if (ParallaxBackgroundDef.Hash01(layer.seed + 913, p.CopyId) < share) results[write++] = p;
            }
            if (write < results.Count) results.RemoveRange(write, results.Count - write);
        }

        /// <summary>Forget every town decision (all copies are decided again from where they are now).</summary>
        public void ResetTowns() => townMemory.Clear();

        /// <summary>Spawns an Occasional layer's sprite(s) right now (ignores the timer and Max At Once).</summary>
        public void Trigger(ParallaxBackgroundDef def, ParallaxLayerDef layer, float viewWidth, float viewHeight)
        {
            if (def == null || layer == null || layer.mode != ParallaxLayerMode.Occasional || layer.sprite == null) return;
            Runner(layer).Spawn(def, layer, viewWidth, viewHeight, Margin * def.LookDepth(layer));
        }

        /// <summary>Seconds until the layer's next automatic appearance (-1 if it isn't running).</summary>
        public float NextIn(ParallaxLayerDef layer) => layer != null && runners.TryGetValue(layer, out ParallaxEventRunner r) ? r.NextIn : -1f;

        /// <summary>Sprites of the layer currently on screen.</summary>
        public int ActiveCount(ParallaxLayerDef layer) => layer != null && runners.TryGetValue(layer, out ParallaxEventRunner r) ? r.ActiveCount : 0;

        /// <summary>How many times the layer has appeared since the last reset.</summary>
        public int SpawnCount(ParallaxLayerDef layer) => layer != null && runners.TryGetValue(layer, out ParallaxEventRunner r) ? r.SpawnCount : 0;

        private ParallaxEventRunner Runner(ParallaxLayerDef layer)
        {
            if (!runners.TryGetValue(layer, out ParallaxEventRunner r))
            {
                r = new ParallaxEventRunner(layer);
                runners[layer] = r;
            }
            return r;
        }
    }

    /// <summary>State of one Occasional layer: a timer and the sprites currently on screen.</summary>
    public sealed class ParallaxEventRunner
    {
        private struct Item
        {
            public float X, BaseY, Width, Height, Age, Life, Vx, Vy, BobPhase, AnimPhase, Shade, SpritePhase;
            public int Variant, Group;
            public bool Flip, Entered;
        }

        private readonly List<Item> items = new List<Item>();
        private readonly System.Random rng;
        private float timer;
        private float speed;      // smoothed ground speed (px/s) to know which side things come from
        private int lastVariant = -1;
        private int sequence;
        private int nextGroup;

        public float NextIn => Mathf.Max(0f, timer);
        public int ActiveCount => items.Count;
        public int SpawnCount { get; private set; }

        public ParallaxEventRunner(ParallaxLayerDef layer)
        {
            rng = new System.Random(layer.seed * 7919 + 101);
            timer = layer.firstDelay;
        }

        private float Range(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        private int GroupsActive()
        {
            int groups = 0, last = int.MinValue;
            foreach (Item it in items) if (it.Group != last) { groups++; last = it.Group; }
            return groups;
        }

        public void Update(ParallaxBackgroundDef def, ParallaxLayerDef layer, float dt, float ground, float viewWidth, float viewHeight,
            float margin = 0f, bool allowed = true)
        {
            if (dt > 0f) speed = Mathf.Lerp(speed, ground / dt, 0.25f);
            bool moving = Mathf.Abs(speed) > 1f;

            if (layer.enabled && layer.autoSpawn && (!layer.onlyWhenMoving || moving))
            {
                timer -= dt;
                if (timer <= 0f && allowed) // Town tag: it waits for the next station
                {
                    if (GroupsActive() < Mathf.Max(1, layer.maxActive)) Spawn(def, layer, viewWidth, viewHeight, margin > 0f ? margin * def.LookDepth(layer) : 0f);
                    float lo = Mathf.Max(0.05f, Mathf.Min(layer.intervalMin, layer.intervalMax));
                    float hi = Mathf.Max(lo, Mathf.Max(layer.intervalMin, layer.intervalMax));
                    timer = Range(lo, hi);
                }
            }

            float scrollDx = -ground * layer.parallax - layer.drift * dt;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                Item it = items[i];
                it.Age += dt;
                it.X += scrollDx + it.Vx * dt;
                it.BaseY += it.Vy * dt;
                bool inside = it.X < viewWidth + margin && it.X + it.Width > -margin && it.BaseY < viewHeight + 20f && it.BaseY + it.Height > -20f;
                if (inside) it.Entered = true;
                bool expired = it.Life > 0f && it.Age >= it.Life;
                bool left = it.Entered && !inside;
                bool lost = !it.Entered && it.Age > 120f; // never came into view (e.g. the train reversed)
                if (expired || left || lost || !layer.enabled) items.RemoveAt(i);
                else items[i] = it;
            }
        }

        /// <summary>Puts a new group on screen (or just off it, on the side it will come from).</summary>
        /// <param name="beyond">How far past the edges looking around can show (px): it starts outside that too.</param>
        public void Spawn(ParallaxBackgroundDef def, ParallaxLayerDef layer, float viewWidth, float viewHeight, float beyond = 0f)
        {
            int count = rng.Next(Mathf.Max(1, Mathf.Min(layer.groupMin, layer.groupMax)), Mathf.Max(1, Mathf.Max(layer.groupMin, layer.groupMax)) + 1);
            float dir = layer.moveDirection == ParallaxMoveDirection.Right ? 1f
                : layer.moveDirection == ParallaxMoveDirection.Left ? -1f
                : (rng.NextDouble() < 0.5 ? -1f : 1f);
            float own = layer.moveSpeed * dir;
            float screenV = -speed * layer.parallax - layer.drift + own;
            bool fromEdge = layer.spawnArea == ParallaxSpawnArea.FromEdge && Mathf.Abs(screenV) > 0.5f;
            float lifeLo = Mathf.Min(layer.lifeMin, layer.lifeMax), lifeHi = Mathf.Max(layer.lifeMin, layer.lifeMax);
            float baseX = Range(viewWidth * 0.05f, viewWidth * 0.8f);
            int group = nextGroup++;
            SpawnCount++;

            float edgeX = 0f, prevWidth = 0f;
            float climbLo = Mathf.Min(layer.climbMin, layer.climbMax), climbHi = Mathf.Max(layer.climbMin, layer.climbMax);
            for (int k = 0; k < count; k++)
            {
                int v = Pick(layer);
                float s = 1f + (layer.scaleJitter > 0f ? Range(-layer.scaleJitter, layer.scaleJitter) : 0f);
                Vector2 size = def.SpriteSize(layer, layer.pick == ParallaxPickMode.Animate ? 0 : v) * s;
                float formY = 0f;
                switch (layer.formation)
                {
                    case ParallaxFormation.V:
                    {
                        // Leader first, then pairs trailing behind on alternate sides.
                        int row = (k + 1) / 2;
                        float side = (k & 1) == 1 ? 1f : -1f;
                        edgeX = row * (size.x * 0.5f + layer.groupSpacing);
                        formY = k == 0 ? 0f : side * row * Mathf.Max(2f, layer.groupSpacing * 0.45f);
                        break;
                    }
                    case ParallaxFormation.Cluster:
                        edgeX = k == 0 ? 0f : Range(0f, Mathf.Max(1f, layer.groupSpacing) * Mathf.Sqrt(count) * 1.5f);
                        formY = k == 0 ? 0f : Range(-layer.groupSpacing, layer.groupSpacing);
                        break;
                    default:
                        // Group members queue up one after another, Group Spacing (±25%) apart.
                        if (k > 0) edgeX += prevWidth + layer.groupSpacing * Range(0.75f, 1.25f);
                        break;
                }
                prevWidth = size.x;
                float x;
                if (fromEdge) x = screenV < 0f ? viewWidth + beyond + edgeX : -size.x - beyond - edgeX; // moving left → enter on the right
                else x = baseX + (screenV > 0f && layer.formation == ParallaxFormation.V ? -edgeX : edgeX); // a V trails behind its leader

                bool flip;
                if (layer.faceMovement && Mathf.Abs(own) > 0.01f) flip = layer.spritesFaceRight ? own < 0f : own > 0f;
                else flip = layer.randomFlip ? rng.NextDouble() < 0.5 : false;

                float life = lifeHi > 0f ? Range(lifeLo, lifeHi) : 0f;
                if (!fromEdge && life <= 0f && Mathf.Abs(screenV) < 0.5f) life = 6f; // in place and not moving: don't stay forever

                items.Add(new Item
                {
                    X = Mathf.Round(x),
                    BaseY = layer.y + formY + (layer.yJitter > 0f ? Mathf.Round(Range(-layer.yJitter, layer.yJitter)) : 0f),
                    Width = size.x,
                    Height = size.y,
                    Vx = own * (layer.speedJitter > 0f ? 1f + Range(-layer.speedJitter, layer.speedJitter) : 1f),
                    Vy = climbHi > climbLo || climbLo != 0f ? Range(climbLo, climbHi) : 0f,
                    Life = life,
                    Variant = v,
                    Group = group,
                    Flip = flip,
                    BobPhase = Range(0f, Mathf.PI * 2f),
                    AnimPhase = layer.randomPhase ? Range(0f, layer.VariantCount) : 0f,
                    SpritePhase = ParallaxBackgroundDef.Hash01(layer.seed + 303, SpawnCount * 16 + k),
                    Shade = layer.shadeJitter > 0f ? Range(-layer.shadeJitter, layer.shadeJitter) : 0f,
                });
            }
        }

        private int Pick(ParallaxLayerDef layer)
        {
            int n = layer.VariantCount;
            if (n <= 1) return 0;
            int v;
            switch (layer.pick)
            {
                case ParallaxPickMode.Sequence:
                    v = 0;
                    for (int k = 0; k < n; k++)
                    {
                        v = (sequence + k) % n;
                        if (layer.Weight(v) > 0f) break;
                    }
                    sequence = v + 1;
                    break;
                case ParallaxPickMode.NoRepeat:
                    v = layer.PickWeighted(rng.NextDouble());
                    for (int tries = 0; v == lastVariant && tries < 6; tries++) v = layer.PickWeighted(rng.NextDouble());
                    break;
                case ParallaxPickMode.Animate:
                    v = 0;
                    break;
                default:
                    v = layer.PickWeighted(rng.NextDouble());
                    break;
            }
            lastVariant = v;
            return v;
        }

        public void GetPlacements(ParallaxLayerDef layer, List<ParallaxPlacement> results)
        {
            bool animate = layer.pick == ParallaxPickMode.Animate && layer.VariantCount > 1;
            foreach (Item it in items)
            {
                float a = 1f;
                if (layer.fadeIn > 0f) a = Mathf.Min(a, it.Age / layer.fadeIn);
                if (it.Life > 0f && layer.fadeOut > 0f) a = Mathf.Min(a, (it.Life - it.Age) / layer.fadeOut);
                float bob = layer.bobAmplitude > 0f ? Mathf.Sin(it.BobPhase + it.Age * Mathf.PI * 2f * layer.bobFrequency) * layer.bobAmplitude : 0f;
                results.Add(new ParallaxPlacement
                {
                    X = it.X, Y = it.BaseY + bob, Width = it.Width, Height = it.Height,
                    Flip = it.Flip, Shade = it.Shade, Fade = 1f - Mathf.Clamp01(a),
                    Variant = animate ? layer.AnimFrame(it.Age, it.AnimPhase) : it.Variant,
                    AnimTime = it.Age,
                    AnimPhase = it.SpritePhase,
                });
            }
        }
    }
}
