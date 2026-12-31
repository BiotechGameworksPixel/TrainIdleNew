using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>
    /// The birds on one station visit: they sit on perches and fidget, notice the train one by one as its front comes
    /// within each bird's own startle distance, take off away from it and climb out of view; while the train waits some
    /// fly back and land on free perches; when it leaves, the ones sitting there flee again.
    /// Pure simulation in the station's local pixels (x right, y up, 0 = the building's bottom-left), shared by the game
    /// (StationWildlifeView) and the Wildlife Editor preview, so both behave the same.
    /// </summary>
    public sealed class PerchedBirdFlock
    {
        public enum BirdState { Perched, Alert, Flying, Incoming, Landing, Gone }

        public struct Bird
        {
            public CritterDef Species;
            public BirdState State;
            public int Perch;
            public Vector2 Pos;
            public Vector2 Dir;
            public float Speed;
            public float Timer;
            public float AnimTime;
            public float Age;
            public int Fidget;          // -1 = idle
            public float NextFidget;
            public float StartleAt;
            public bool FaceRight;
            public float Shade;
            public float WobblePhase;
        }

        private readonly List<Bird> birds = new List<Bird>();
        private readonly List<Vector2> perches = new List<Vector2>();
        private readonly List<int> scratch = new List<int>();
        private System.Random rng = new System.Random(1);
        private StationWildlifeDef def;
        private bool wasDocked, returnScheduled;
        private float returnTimer;
        private int returnsLeft;

        public IReadOnlyList<Bird> Birds => birds;
        public IReadOnlyList<Vector2> Perches => perches;
        public StationWildlifeDef Settings => def;

        public int Count(BirdState state)
        {
            int n = 0;
            foreach (Bird b in birds) if (b.State == state) n++;
            return n;
        }

        public void Clear()
        {
            birds.Clear();
            returnScheduled = false;
        }

        /// <summary>Starts a station visit: rolls whether birds are there, how many, which species, which perches.</summary>
        public void Begin(StationWildlifeDef settings, IReadOnlyList<Vector2> perchPositions, int seed, bool trainDocked)
        {
            def = settings;
            rng = new System.Random(seed);
            birds.Clear();
            perches.Clear();
            if (perchPositions != null) perches.AddRange(perchPositions);
            wasDocked = trainDocked;
            returnScheduled = false;
            if (def == null || perches.Count == 0 || def.species == null || def.species.Count == 0) return;
            if (rng.NextDouble() >= def.presence) return;

            int lo = Mathf.Min(def.birdsMin, def.birdsMax), hi = Mathf.Max(def.birdsMin, def.birdsMax);
            int count = Mathf.Clamp(rng.Next(lo, hi + 1), 0, perches.Count);
            CritterDef groupSpecies = PickSpecies();
            scratch.Clear();
            for (int i = 0; i < perches.Count; i++) scratch.Add(i);
            for (int k = 0; k < count; k++)
            {
                int j = rng.Next(k, scratch.Count);
                (scratch[k], scratch[j]) = (scratch[j], scratch[k]);
                CritterDef sp = def.mixSpecies ? PickSpecies() : groupSpecies;
                if (sp == null) continue;
                birds.Add(NewPerched(sp, scratch[k]));
            }
        }

        /// <summary>Perch spots moved (building resized): sitting birds move with them.</summary>
        public void SetPerches(IReadOnlyList<Vector2> perchPositions)
        {
            if (perchPositions == null || perchPositions.Count != perches.Count) return;
            for (int i = 0; i < perches.Count; i++) perches[i] = perchPositions[i];
            for (int i = 0; i < birds.Count; i++)
            {
                Bird b = birds[i];
                if ((b.State == BirdState.Perched || b.State == BirdState.Alert) && b.Perch >= 0 && b.Perch < perches.Count) { b.Pos = perches[b.Perch]; birds[i] = b; }
            }
        }

        /// <summary>
        /// Advances the visit. <paramref name="noseX"/> = the train's front, in the same local pixels.
        /// <paramref name="moving"/> = the train is rolling (loud); <paramref name="docked"/> = it's stopped at this station.
        /// </summary>
        public void Update(float dt, float noseX, bool moving, bool docked)
        {
            if (def == null) return;
            dt = Mathf.Clamp(dt, 0f, 0.25f);

            // Leaving: everyone still sitting takes off.
            if (wasDocked && !docked && def.fleeOnDeparture) StartleAll(noseX);
            // Stopped: maybe some come back after a while (once per stop).
            if (docked && !wasDocked) ScheduleReturn();
            wasDocked = docked;
            if (docked && returnScheduled)
            {
                returnTimer -= dt;
                if (returnTimer <= 0f)
                {
                    if (returnsLeft > 0 && CallOneBack(noseX)) returnsLeft--;
                    returnTimer = Mathf.Max(0.05f, def.returnSpacing * Range(0.7f, 1.3f));
                    if (returnsLeft <= 0) returnScheduled = false;
                }
            }

            for (int i = 0; i < birds.Count; i++)
            {
                Bird b = birds[i];
                CritterDef sp = b.Species;
                b.AnimTime += dt;
                switch (b.State)
                {
                    case BirdState.Perched:
                        TickFidget(ref b, dt);
                        if (moving && !docked && b.Pos.x - noseX < b.StartleAt) Alert(ref b);
                        break;
                    case BirdState.Alert:
                        TickFidget(ref b, dt);
                        b.Timer -= dt;
                        if (b.Timer <= 0f) TakeOff(ref b, noseX);
                        break;
                    case BirdState.Flying:
                    {
                        b.Age += dt;
                        float ramp = Mathf.Clamp01(b.Age / Mathf.Max(0.01f, sp.takeoffTime));
                        b.Pos += b.Dir * (b.Speed * (0.3f + 0.7f * ramp) * dt);
                        if (b.Pos.y > def.goneHeight || Mathf.Abs(b.Pos.x) > 2500f) b.State = BirdState.Gone;
                        break;
                    }
                    case BirdState.Incoming:
                        b.Timer -= dt;
                        if (b.Timer <= 0f) { b.State = BirdState.Landing; b.AnimTime = 0f; }
                        break;
                    case BirdState.Landing:
                    {
                        if (b.Perch < 0 || b.Perch >= perches.Count) { b.State = BirdState.Gone; break; }
                        Vector2 target = perches[b.Perch];
                        Vector2 to = target - b.Pos;
                        float dist = to.magnitude;
                        // Glide in, slowing down for the last few pixels.
                        float v = sp.landingSpeed * Mathf.Clamp(dist / 40f, 0.25f, 1f);
                        if (dist <= v * dt || dist < 0.75f)
                        {
                            b.Pos = target;
                            b.State = BirdState.Perched;
                            b.AnimTime = 0f;
                            b.Fidget = -1;
                            b.NextFidget = Range(sp.fidgetEveryMin, sp.fidgetEveryMax);
                            b.StartleAt = StartleDistance();
                        }
                        else
                        {
                            b.Pos += to / dist * (v * dt);
                            if (Mathf.Abs(to.x) > 0.5f) b.FaceRight = to.x > 0f;
                        }
                        break;
                    }
                }
                birds[i] = b;
            }
        }

        /// <summary>Every sitting bird notices the train now (a whistle, the train leaving).</summary>
        public void StartleAll(float noseX)
        {
            for (int i = 0; i < birds.Count; i++)
            {
                Bird b = birds[i];
                if (b.State == BirdState.Perched) { Alert(ref b); birds[i] = b; }
                else if (b.State == BirdState.Landing || b.State == BirdState.Incoming) { TakeOff(ref b, noseX); birds[i] = b; }
            }
        }

        /// <summary>One bird flies in to a free perch (from the side away from the train). False if no perch is free.</summary>
        public bool CallOneBack(float noseX)
        {
            if (def == null || perches.Count == 0) return false;
            scratch.Clear();
            for (int p = 0; p < perches.Count; p++) if (!PerchTaken(p)) scratch.Add(p);
            if (scratch.Count == 0) return false;
            int perch = scratch[rng.Next(scratch.Count)];
            CritterDef sp = null;
            int reuse = -1;
            for (int i = 0; i < birds.Count; i++) if (birds[i].State == BirdState.Gone) { reuse = i; sp = birds[i].Species; break; }
            if (sp == null) sp = PickSpecies();
            if (sp == null) return false;
            Vector2 target = perches[perch];
            float side = target.x >= noseX ? 1f : -1f;
            Bird b = new Bird
            {
                Species = sp,
                State = BirdState.Landing,
                Perch = perch,
                Pos = new Vector2(target.x + side * Range(160f, 320f), Mathf.Max(target.y + 60f, def.goneHeight * Range(0.6f, 0.9f))),
                FaceRight = side < 0f,
                Fidget = -1,
                Shade = Range(-sp.shadeJitter, sp.shadeJitter),
                WobblePhase = Range(0f, Mathf.PI * 2f),
                StartleAt = StartleDistance(),
            };
            if (reuse >= 0) birds[reuse] = b; else birds.Add(b);
            return true;
        }

        /// <summary>Sprite to draw for a bird right now (null = not visible).</summary>
        public static Sprite SpriteFor(in Bird b)
        {
            CritterDef sp = b.Species;
            if (sp == null) return null;
            switch (b.State)
            {
                case BirdState.Perched:
                case BirdState.Alert:
                    if (b.Fidget >= 0 && sp.fidgets != null && b.Fidget < sp.fidgets.Count && sp.fidgets[b.Fidget].HasFrames)
                        return sp.fidgets[b.Fidget].FrameAt(b.AnimTime);
                    return sp.idle.HasFrames ? sp.idle.FrameAt(b.AnimTime) : sp.fly.FrameAt(0f);
                case BirdState.Flying:
                case BirdState.Landing:
                    return sp.fly.HasFrames ? sp.fly.FrameAt(b.AnimTime) : sp.idle.FrameAt(0f);
                default:
                    return null;
            }
        }

        /// <summary>Where to draw a bird (its feet / bottom-centre), with the flight wobble.</summary>
        public static Vector2 DrawPosition(in Bird b)
        {
            if (b.State != BirdState.Flying && b.State != BirdState.Landing) return b.Pos;
            CritterDef sp = b.Species;
            if (sp == null || sp.wobble <= 0f) return b.Pos;
            float ramp = b.State == BirdState.Flying ? Mathf.Clamp01(b.Age / Mathf.Max(0.01f, sp.takeoffTime)) : 1f;
            return b.Pos + new Vector2(0f, Mathf.Sin(b.WobblePhase + b.AnimTime * sp.wobbleRate * Mathf.PI * 2f) * sp.wobble * ramp);
        }

        /// <summary>True when the sprite should be mirrored (it faces left but was drawn facing right, or the other way).</summary>
        public static bool Mirrored(in Bird b) => b.Species != null && b.FaceRight != b.Species.spritesFaceRight;

        // ------------------------------------------------------------------ internals

        private Bird NewPerched(CritterDef sp, int perch) => new Bird
        {
            Species = sp,
            State = BirdState.Perched,
            Perch = perch,
            Pos = perches[perch],
            FaceRight = rng.NextDouble() < 0.5,
            Fidget = -1,
            NextFidget = Range(0.2f, Mathf.Max(0.3f, sp.fidgetEveryMax)),
            AnimTime = Range(0f, 2f),
            Shade = Range(-sp.shadeJitter, sp.shadeJitter),
            WobblePhase = Range(0f, Mathf.PI * 2f),
            StartleAt = StartleDistance(),
        };

        private void TickFidget(ref Bird b, float dt)
        {
            CritterDef sp = b.Species;
            if (b.Fidget >= 0)
            {
                CritterAnim f = b.Fidget < sp.fidgets.Count ? sp.fidgets[b.Fidget] : null;
                float dur = f != null ? (f.loop ? Mathf.Max(f.Duration, 0.6f) * 2f : f.Duration) : 0f;
                if (f == null || b.AnimTime >= dur)
                {
                    b.Fidget = -1;
                    b.AnimTime = 0f;
                    b.NextFidget = Range(sp.fidgetEveryMin, Mathf.Max(sp.fidgetEveryMin, sp.fidgetEveryMax));
                    if (rng.NextDouble() < 0.25) b.FaceRight = !b.FaceRight; // turns around now and then
                }
                return;
            }
            b.NextFidget -= dt;
            if (b.NextFidget > 0f || sp.fidgets == null || sp.fidgets.Count == 0) return;
            int k = rng.Next(sp.fidgets.Count);
            if (!sp.fidgets[k].HasFrames) { b.NextFidget = Range(sp.fidgetEveryMin, Mathf.Max(sp.fidgetEveryMin, sp.fidgetEveryMax)); return; }
            b.Fidget = k;
            b.AnimTime = 0f;
        }

        private void Alert(ref Bird b)
        {
            CritterDef sp = b.Species;
            b.State = BirdState.Alert;
            b.Timer = Range(Mathf.Min(sp.reactMin, sp.reactMax), Mathf.Max(sp.reactMin, sp.reactMax));
        }

        private void TakeOff(ref Bird b, float noseX)
        {
            CritterDef sp = b.Species;
            // Mostly away from the train; now and then one panics the other way.
            float away = b.Pos.x >= noseX ? 1f : -1f;
            if (rng.NextDouble() < 0.15) away = -away;
            float climb = sp.climb * Range(0.75f, 1.25f);
            b.Dir = new Vector2(away, climb).normalized;
            b.Speed = Range(Mathf.Min(sp.speedMin, sp.speedMax), Mathf.Max(sp.speedMin, sp.speedMax));
            b.FaceRight = away > 0f;
            b.State = BirdState.Flying;
            b.Age = 0f;
            b.AnimTime = 0f;
            b.Fidget = -1;
            b.Perch = -1;
        }

        private void ScheduleReturn()
        {
            returnScheduled = false;
            if (def == null || def.returnMax <= 0 || rng.NextDouble() >= def.returnChance) return;
            returnScheduled = true;
            returnTimer = Range(Mathf.Min(def.returnDelayMin, def.returnDelayMax), Mathf.Max(def.returnDelayMin, def.returnDelayMax));
            returnsLeft = rng.Next(1, def.returnMax + 1);
        }

        private bool PerchTaken(int p)
        {
            foreach (Bird b in birds)
                if (b.Perch == p && b.State != BirdState.Gone && b.State != BirdState.Flying) return true;
            return false;
        }

        private float StartleDistance() => def == null ? 200f : Mathf.Max(0f, def.startleDistance + Range(-def.startleJitter, def.startleJitter));

        private CritterDef PickSpecies()
        {
            if (def == null || def.species == null || def.species.Count == 0) return null;
            float total = 0f;
            for (int i = 0; i < def.species.Count; i++) if (def.species[i] != null) total += def.Weight(i);
            if (total <= 0f) return def.species.Find(s => s != null);
            float r = (float)rng.NextDouble() * total;
            for (int i = 0; i < def.species.Count; i++)
            {
                if (def.species[i] == null) continue;
                r -= def.Weight(i);
                if (r < 0f) return def.species[i];
            }
            return def.species.FindLast(s => s != null);
        }

        private float Range(float a, float b) => a + (float)rng.NextDouble() * (b - a);
    }
}
