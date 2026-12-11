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
    public sealed class ParallaxSimulation
    {
        private readonly Dictionary<ParallaxLayerDef, ParallaxEventRunner> runners = new Dictionary<ParallaxLayerDef, ParallaxEventRunner>();
        private readonly List<ParallaxLayerDef> stale = new List<ParallaxLayerDef>();
        private ParallaxBackgroundDef lastDef;
        private float lastScroll, lastTime;
        private bool started;

        /// <summary>Clears every running event (restart).</summary>
        public void Reset()
        {
            runners.Clear();
            started = false;
        }

        /// <summary>Moves events on to a new scroll distance and time. Call once per frame before drawing.</summary>
        public void Advance(ParallaxBackgroundDef def, float groundScroll, float time, float viewWidth, float viewHeight)
        {
            if (def != lastDef) { Reset(); lastDef = def; }
            if (def == null) return;
            if (!started) { lastScroll = groundScroll; lastTime = time; started = true; }
            float dt = Mathf.Clamp(time - lastTime, 0f, 0.25f);
            float ground = groundScroll - lastScroll;
            lastScroll = groundScroll;
            lastTime = time;

            foreach (ParallaxLayerDef layer in def.layers)
                if (layer != null && layer.mode == ParallaxLayerMode.Occasional)
                    Runner(layer).Update(def, layer, dt, ground, viewWidth, viewHeight);

            // Forget runners for layers that were deleted or changed mode.
            stale.Clear();
            foreach (KeyValuePair<ParallaxLayerDef, ParallaxEventRunner> kv in runners)
                if (kv.Key.mode != ParallaxLayerMode.Occasional || !def.layers.Contains(kv.Key)) stale.Add(kv.Key);
            foreach (ParallaxLayerDef l in stale) runners.Remove(l);
        }

        /// <summary>Like <see cref="ParallaxBackgroundDef.GetPlacements"/>, plus Occasional layers.</summary>
        public void GetPlacements(ParallaxBackgroundDef def, ParallaxLayerDef layer, float groundScroll, float time,
            float viewWidth, float viewHeight, List<ParallaxPlacement> results)
        {
            if (layer != null && layer.mode == ParallaxLayerMode.Occasional)
            {
                results.Clear();
                if (layer.enabled && layer.sprite != null && runners.TryGetValue(layer, out ParallaxEventRunner r)) r.GetPlacements(layer, results);
                return;
            }
            def.GetPlacements(layer, groundScroll, time, viewWidth, viewHeight, results);
        }

        /// <summary>Spawns an Occasional layer's sprite(s) right now (ignores the timer and Max At Once).</summary>
        public void Trigger(ParallaxBackgroundDef def, ParallaxLayerDef layer, float viewWidth, float viewHeight)
        {
            if (def == null || layer == null || layer.mode != ParallaxLayerMode.Occasional || layer.sprite == null) return;
            Runner(layer).Spawn(def, layer, viewWidth, viewHeight);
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
            public float X, BaseY, Width, Height, Age, Life, Vx, BobPhase, AnimPhase, Shade;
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

        public void Update(ParallaxBackgroundDef def, ParallaxLayerDef layer, float dt, float ground, float viewWidth, float viewHeight)
        {
            if (dt > 0f) speed = Mathf.Lerp(speed, ground / dt, 0.25f);
            bool moving = Mathf.Abs(speed) > 1f;

            if (layer.enabled && layer.autoSpawn && (!layer.onlyWhenMoving || moving))
            {
                timer -= dt;
                if (timer <= 0f)
                {
                    if (GroupsActive() < Mathf.Max(1, layer.maxActive)) Spawn(def, layer, viewWidth, viewHeight);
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
                bool inside = it.X < viewWidth && it.X + it.Width > 0f;
                if (inside) it.Entered = true;
                bool expired = it.Life > 0f && it.Age >= it.Life;
                bool left = it.Entered && !inside;
                bool lost = !it.Entered && it.Age > 120f; // never came into view (e.g. the train reversed)
                if (expired || left || lost || !layer.enabled) items.RemoveAt(i);
                else items[i] = it;
            }
        }

        /// <summary>Puts a new group on screen (or just off it, on the side it will come from).</summary>
        public void Spawn(ParallaxBackgroundDef def, ParallaxLayerDef layer, float viewWidth, float viewHeight)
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
            for (int k = 0; k < count; k++)
            {
                int v = Pick(layer);
                float s = 1f + (layer.scaleJitter > 0f ? Range(-layer.scaleJitter, layer.scaleJitter) : 0f);
                Vector2 size = def.SpriteSize(layer, layer.pick == ParallaxPickMode.Animate ? 0 : v) * s;
                // Group members queue up one after another, Group Spacing (±25%) apart.
                if (k > 0) edgeX += prevWidth + layer.groupSpacing * Range(0.75f, 1.25f);
                prevWidth = size.x;
                float x;
                if (fromEdge) x = screenV < 0f ? viewWidth + edgeX : -size.x - edgeX; // moving left → enter on the right
                else x = baseX + edgeX;

                bool flip;
                if (layer.faceMovement && Mathf.Abs(own) > 0.01f) flip = layer.spritesFaceRight ? own < 0f : own > 0f;
                else flip = layer.randomFlip ? rng.NextDouble() < 0.5 : false;

                float life = lifeHi > 0f ? Range(lifeLo, lifeHi) : 0f;
                if (!fromEdge && life <= 0f && Mathf.Abs(screenV) < 0.5f) life = 6f; // in place and not moving: don't stay forever

                items.Add(new Item
                {
                    X = Mathf.Round(x),
                    BaseY = layer.y + (layer.yJitter > 0f ? Mathf.Round(Range(-layer.yJitter, layer.yJitter)) : 0f),
                    Width = size.x,
                    Height = size.y,
                    Vx = own,
                    Life = life,
                    Variant = v,
                    Group = group,
                    Flip = flip,
                    BobPhase = Range(0f, Mathf.PI * 2f),
                    AnimPhase = layer.randomPhase ? Range(0f, layer.VariantCount) : 0f,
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
                    X = it.X, Y = Mathf.Round(it.BaseY + bob), Width = it.Width, Height = it.Height,
                    Flip = it.Flip, Shade = it.Shade, Fade = 1f - Mathf.Clamp01(a),
                    Variant = animate ? layer.AnimFrame(it.Age, it.AnimPhase) : it.Variant,
                });
            }
        }
    }
}
