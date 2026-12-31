using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>How a car's frames play.</summary>
    public enum TrainAnimMode
    {
        [Tooltip("Wheels turn exactly as fast as the ground moves (no sliding). Stops when the train stops.")]
        MatchGroundSpeed,
        [Tooltip("Plays at a fixed fps while the train moves.")]
        FixedFpsWhileMoving,
        [Tooltip("Always plays at a fixed fps (also at stations).")]
        FixedFpsAlways,
    }

    /// <summary>
    /// The side-view look of a locomotive or wagon: its frames (one = still, more = animated wheels),
    /// how they play, and how it lines up with its neighbours. Sizes come from the sprite's own pixels × the
    /// TrainLook pixel scale, so cars sliced at their couplings sit exactly side by side.
    /// </summary>
    [Serializable]
    public class TrainSpriteLook
    {
        [Tooltip("Frames in play order. One sprite = no animation. Drop a sliced sheet on the model in the Tech Tree Designer to fill this.")]
        public List<Sprite> frames = new List<Sprite>();
        public TrainAnimMode mode = TrainAnimMode.MatchGroundSpeed;
        [Tooltip("Fixed fps modes: frames per second.")]
        [Min(0f)] public float fps = 10f;
        [Tooltip("Match ground speed: wheel diameter in sprite pixels (measure the wheel in your sprite).")]
        [Min(1f)] public float wheelDiameterPx = 12f;
        [Tooltip("Match ground speed: frames for one full wheel turn. 0 = all frames are one turn.")]
        [Min(0)] public int framesPerTurn;
        [Tooltip("Extra multiplier on the animation speed.")]
        [Min(0f)] public float speedMultiplier = 1f;
        [Tooltip("Moves the sprite up (+) or down (−) in sprite pixels. Use a negative value when the sprite has empty rows under the wheels.")]
        public int raisePx;
        [Tooltip("Locomotive: space behind it. Wagon: space in front of it (towards the locomotive). Sprite pixels; 0 = touching, negative = overlap.")]
        public int joinOffsetPx;

        public int FrameCount
        {
            get
            {
                int n = 0;
                if (frames != null) foreach (Sprite s in frames) if (s != null) n++;
                return n;
            }
        }

        public Sprite FirstFrame
        {
            get
            {
                if (frames != null) foreach (Sprite s in frames) if (s != null) return s;
                return null;
            }
        }

        /// <summary>Frame <paramref name="index"/> (wraps, skips empty entries); <paramref name="fallback"/> when there are none.</summary>
        public Sprite GetFrame(int index, Sprite fallback)
        {
            int n = FrameCount;
            if (n == 0) return fallback;
            int want = ((index % n) + n) % n;
            foreach (Sprite s in frames)
            {
                if (s == null) continue;
                if (want-- == 0) return s;
            }
            return fallback;
        }

        /// <summary>Frames per second for a ground speed in sprite pixels per second.</summary>
        public float FramesPerSecond(float groundSpritePxPerSec, bool moving)
        {
            int n = Mathf.Max(1, FrameCount);
            float k = Mathf.Max(0f, speedMultiplier);
            switch (mode)
            {
                case TrainAnimMode.FixedFpsAlways: return fps * k;
                case TrainAnimMode.FixedFpsWhileMoving: return moving ? fps * k : 0f;
                default:
                    if (!moving) return 0f;
                    float turn = Mathf.PI * Mathf.Max(1f, wheelDiameterPx);
                    int perTurn = framesPerTurn > 0 ? framesPerTurn : n;
                    return Mathf.Abs(groundSpritePxPerSec) / turn * perTurn * k;
            }
        }

        public void CopyFrom(TrainSpriteLook o)
        {
            if (o == null) return;
            frames = new List<Sprite>(o.frames ?? new List<Sprite>());
            mode = o.mode; fps = o.fps; wheelDiameterPx = o.wheelDiameterPx; framesPerTurn = o.framesPerTurn;
            speedMultiplier = o.speedMultiplier; raisePx = o.raisePx; joinOffsetPx = o.joinOffsetPx;
        }
    }

    /// <summary>
    /// The "engine working" feel: rumble, rail-joint clacks, shudders from time to time and an idle chug at stations.
    /// All distances are sprite pixels; the body only ever lifts (never sinks into the rails).
    /// </summary>
    [Serializable]
    public class TrainVibration
    {
        public bool enabled = true;
        [Tooltip("Overall strength of everything below (each locomotive also has its own Shake amount on top).")]
        [Range(0f, 2f)] public float strength = 1f;
        [Tooltip("Round the movement to whole sprite pixels (classic pixel-art pop, can look jittery). Off (default) = smooth sub-pixel movement.")]
        public bool wholePixels;
        [Tooltip("Softening (seconds): every car eases into each lift instead of snapping to it, so nothing pops. " +
                 "0 = raw and twitchy, 0.08 = soft (default), 0.2 = floaty.")]
        [Range(0f, 0.3f)] public float smoothing = 0.08f;
        [Tooltip("Ground speed (sprite px / s) where speed-based effects are at full strength.")]
        [Min(1f)] public float fastSpeedPxPerSec = 220f;

        [Header("Rumble while moving")]
        [Tooltip("How far the cars lift at most (sprite px). With whole pixels, below 0.5 never shows.")]
        [Min(0f)] public float rumblePx = 0.35f;
        [Tooltip("Rumble rate at low and at full speed (times per second). Slow = a gentle sway, fast = a buzz.")]
        public Vector2 rumbleHz = new Vector2(1.5f, 4.5f);
        [Tooltip("0 = all cars move together, 1 = every car on its own. Low values read as one train; high values look jittery.")]
        [Range(0f, 1f)] public float rumbleCarIndependence = 0.25f;
        [Tooltip("Delay per car (s): the rumble rolls back along the train like a wave instead of every car twitching at once.")]
        [Range(0f, 0.3f)] public float rumbleWaveDelay = 0.09f;

        [Header("Rail joints (clickety-clack)")]
        public bool railJoints = true;
        [Tooltip("Ground distance between rail joints (sprite px).")]
        [Min(4f)] public float jointSpacingPx = 180f;
        [Tooltip("Lift when a wheel goes over a joint (sprite px).")]
        [Min(0f)] public float jointBumpPx = 0.5f;
        [Tooltip("How long one bump lasts (s). Each bump rises and settles smoothly over this time.")]
        [Min(0.01f)] public float jointBumpSeconds = 0.14f;
        [Tooltip("Wheels sit this far in from each car's ends (sprite px); each car has a front and a back axle.")]
        [Min(0f)] public float axleInsetPx = 8f;

        [Header("Shudders from time to time")]
        public bool shuddersWhileMoving = true;
        public bool shuddersAtStations = true;
        [Tooltip("Seconds between shudders (random between min and max).")]
        public Vector2 shudderEverySeconds = new Vector2(14f, 32f);
        [Min(0.05f)] public float shudderSeconds = 0.7f;
        [Tooltip("Lift at the peak of a shudder (sprite px).")]
        [Min(0f)] public float shudderPx = 0.7f;
        [Tooltip("Shakes per second inside a shudder. Above ~10 it reads as a glitch rather than an engine.")]
        [Min(0.5f)] public float shudderHz = 6f;
        [Tooltip("Sideways shake of the whole train (sprite px). Cars stay coupled.")]
        [Min(0f)] public float shudderSidePx;
        [Tooltip("Delay per car, so the shudder ripples back through the train (s).")]
        [Min(0f)] public float shudderRippleDelay = 0.09f;
        [Tooltip("How strongly wagons follow the locomotive's shudder.")]
        [Range(0f, 1f)] public float shudderWagonStrength = 0.5f;

        [Header("Idle chug at stations")]
        [Tooltip("Gentle lift while docked (sprite px). 0 = off.")]
        [Min(0f)] public float idlePx = 0f;
        [Tooltip("Chugs per second.")]
        [Min(0.05f)] public float idleHz = 1.5f;
        public bool idleLocomotiveOnly = true;

        public void CopyFrom(TrainVibration o)
        {
            if (o == null) return;
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(o), this);
        }
    }

    /// <summary>
    /// Runs a <see cref="TrainVibration"/> over time. Shared by the strip, the Tech Tree Designer preview and the
    /// Parallax Simulator so they all move the same way.
    /// </summary>
    public sealed class TrainMotion
    {
        private float time;
        private float distancePx;      // ground travelled, sprite px
        private float speedPx;          // sprite px / s
        private bool moving;
        private float nextShudder = 2f;
        private float shudderStart = -999f;
        private System.Random rng;
        private TrainVibration v;
        private float amount = 1f;      // vibration strength × the locomotive's Shake amount
        private readonly float seed;
        // Softening: each car eases toward its target lift (see TrainVibration.smoothing).
        private float[] eased = new float[8];
        private float[] easedAt = new float[8];

        public TrainMotion(int seed = 12345)
        {
            rng = new System.Random(seed);
            this.seed = (seed % 1000) * 0.37f;
        }

        public float Time => time;
        public bool ShudderActive(int carCount) => v != null && time - shudderStart < v.shudderSeconds + v.shudderRippleDelay * Mathf.Max(0, carCount);

        /// <summary>
        /// Advance. <paramref name="groundSpritePxPerSec"/> = how fast the ground moves, in sprite pixels per second;
        /// <paramref name="shakeAmount"/> = the locomotive's Shake amount (0 = no shaking at all, 1 = normal).
        /// </summary>
        public void Step(TrainVibration vibration, float dt, float groundSpritePxPerSec, bool isMoving, float shakeAmount = 1f)
        {
            v = vibration;
            amount = Mathf.Max(0f, shakeAmount) * (vibration != null ? Mathf.Max(0f, vibration.strength) : 0f);
            dt = Mathf.Clamp(dt, 0f, 0.25f);
            time += dt;
            speedPx = Mathf.Abs(groundSpritePxPerSec);
            moving = isMoving && speedPx > 0.5f;
            if (moving) distancePx += speedPx * dt;
            if (v == null || !v.enabled) return;

            bool allowed = moving ? v.shuddersWhileMoving : v.shuddersAtStations;
            if (!allowed)
            {
                if (nextShudder < time) nextShudder = time + NextGap();
                return;
            }
            if (time >= nextShudder)
            {
                shudderStart = time;
                nextShudder = time + v.shudderSeconds + NextGap();
            }
        }

        public void TriggerShudder()
        {
            shudderStart = time;
            if (v != null) nextShudder = time + v.shudderSeconds + NextGap();
        }

        private float NextGap()
        {
            if (v == null) return 8f;
            float a = Mathf.Max(0.2f, Mathf.Min(v.shudderEverySeconds.x, v.shudderEverySeconds.y));
            float b = Mathf.Max(a, Mathf.Max(v.shudderEverySeconds.x, v.shudderEverySeconds.y));
            return a + (float)rng.NextDouble() * (b - a);
        }

        private float Speed01 => v == null ? 0f : Mathf.Clamp01(speedPx / Mathf.Max(1f, v.fastSpeedPxPerSec));

        /// <summary>Sideways shake of the whole train (sprite px).</summary>
        public float TrainOffsetX()
        {
            if (v == null || !v.enabled || v.shudderSidePx <= 0f || amount <= 0f) return 0f;
            float t = time - shudderStart;
            if (t < 0f || t > v.shudderSeconds) return 0f;
            float env = Mathf.Sin(Mathf.PI * t / v.shudderSeconds);
            float x = Mathf.Sin(2f * Mathf.PI * v.shudderHz * t) * v.shudderSidePx * env * env * amount;
            return v.wholePixels ? Mathf.Round(x) : x;
        }

        /// <summary>
        /// How far car <paramref name="carIndex"/> (0 = locomotive) lifts now, in sprite px. <paramref name="frontPx"/> is
        /// the distance from the train's nose to this car's front, <paramref name="widthPx"/> its length (both sprite px).
        /// </summary>
        public float CarLift(int carIndex, float frontPx, float widthPx)
        {
            if (v == null || !v.enabled || amount <= 0f) { ResetEasing(); return 0f; }
            float target = RawLift(Mathf.Max(0, carIndex), frontPx, widthPx) * amount;
            float lift = Ease(Mathf.Max(0, carIndex), target);
            return v.wholePixels ? Mathf.Floor(lift + 0.5f) : lift;
        }

        /// <summary>First-order easing per car: smooth, never overshoots, never sinks below the rail.</summary>
        private float Ease(int car, float target)
        {
            if (car >= eased.Length)
            {
                System.Array.Resize(ref eased, car + 8);
                System.Array.Resize(ref easedAt, car + 8);
            }
            float dt = time - easedAt[car];
            if (dt == 0f && easedAt[car] > 0f) return eased[car];          // asked twice in one frame
            easedAt[car] = time;
            float tau = v.smoothing;
            if (tau <= 0.0001f || dt < 0f || dt > 0.5f) return eased[car] = target; // off, or first frame / long gap
            eased[car] += (target - eased[car]) * (1f - Mathf.Exp(-dt / tau));
            return eased[car] = Mathf.Max(0f, eased[car]);
        }

        private void ResetEasing()
        {
            for (int i = 0; i < eased.Length; i++) { eased[i] = 0f; easedAt[i] = 0f; }
        }

        /// <summary>The target lift before strength and easing (sprite px). Every shape here is continuous: no jumps.</summary>
        private float RawLift(int carIndex, float frontPx, float widthPx)
        {
            float lift = 0f;

            if (moving)
            {
                float s01 = Speed01;
                if (v.rumblePx > 0f)
                {
                    // A slow sway that rolls back along the train; cars mostly agree, so it reads as one heavy train.
                    float hz = Mathf.Lerp(v.rumbleHz.x, v.rumbleHz.y, s01);
                    float lane = carIndex * 3.1f * v.rumbleCarIndependence;
                    float tt = time - carIndex * v.rumbleWaveDelay;
                    float n = Mathf.Clamp((Mathf.PerlinNoise(seed + tt * hz, lane) - 0.5f) * 2.6f, -1f, 1f);
                    lift += (0.5f + 0.5f * n) * v.rumblePx * Mathf.Lerp(0.4f, 1f, s01);
                }
                if (v.railJoints && v.jointBumpPx > 0f && speedPx > 1f)
                {
                    float front = frontPx + v.axleInsetPx;
                    float back = frontPx + Mathf.Max(v.axleInsetPx, widthPx - v.axleInsetPx);
                    lift += v.jointBumpPx * Mathf.Max(JointBump(front), JointBump(back));
                }
            }
            else if (v.idlePx > 0f && (!v.idleLocomotiveOnly || carIndex == 0))
            {
                float ph = time * v.idleHz - carIndex * 0.15f;
                float sn = Mathf.Sin(Mathf.PI * Mathf.Repeat(ph, 1f));
                lift += v.idlePx * sn * sn; // soft puff, no sharp corners
            }

            float t = time - shudderStart - v.shudderRippleDelay * carIndex;
            if (t >= 0f && t <= v.shudderSeconds && v.shudderPx > 0f)
            {
                float env = Mathf.Sin(Mathf.PI * t / v.shudderSeconds);
                float k = carIndex == 0 ? 1f : v.shudderWagonStrength;
                float w = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * v.shudderHz * t); // smooth 0..1 bounce, no cusps
                lift += w * v.shudderPx * env * env * k;
            }
            return lift;
        }

        /// <summary>A smooth 0 → 1 → 0 bump over the bump time after the axle passes a joint.</summary>
        private float JointBump(float axleBehindNosePx)
        {
            float g = distancePx - axleBehindNosePx;
            if (g < 0f) return 0f;
            float since = Mathf.Repeat(g, v.jointSpacingPx) / Mathf.Max(1f, speedPx);
            if (since >= v.jointBumpSeconds) return 0f;
            float s = Mathf.Sin(Mathf.PI * since / v.jointBumpSeconds);
            return s * s;
        }
    }

    /// <summary>One car for <see cref="TrainLayout"/>.</summary>
    public struct TrainCarInfo
    {
        public Sprite Sprite;          // still frame: its pixel size is the car's size
        public Vector2 LegacySize;     // UI px, used when there's no sprite or sprite sizing is off
        public float LegacyGap;        // UI px
        public int RaisePx;
        public int JoinOffsetPx;
        public bool IsLocomotive;

        public static TrainCarInfo From(LocomotiveDef l) => l == null ? new TrainCarInfo { LegacySize = new Vector2(132f, 76f), LegacyGap = 10f, IsLocomotive = true }
            : new TrainCarInfo { Sprite = l.SideViewSprite, LegacySize = l.VisualSize, LegacyGap = l.CouplerGap, RaisePx = l.Look.raisePx, JoinOffsetPx = l.Look.joinOffsetPx, IsLocomotive = true };

        public static TrainCarInfo From(WagonDef w) => w == null ? new TrainCarInfo { LegacySize = new Vector2(120f, 64f), LegacyGap = 10f }
            : new TrainCarInfo { Sprite = w.SideViewSprite, LegacySize = w.VisualSize, LegacyGap = w.CouplerGap, RaisePx = w.Look.raisePx, JoinOffsetPx = w.Look.joinOffsetPx };
    }

    /// <summary>
    /// Lines the cars up from the nose backwards. Train space: x = 0 is the front of the locomotive and grows to the
    /// left as negative numbers; y = 0 is the rail. Returned rects are in UI pixels (sprite px × pixel scale),
    /// built from whole sprite pixels so every join lands on the same pixel edge.
    /// </summary>
    public static class TrainLayout
    {
        public static void Compute(TrainLookDef look, IReadOnlyList<TrainCarInfo> cars, List<Rect> result)
        {
            result.Clear();
            if (cars == null) return;
            look = look != null ? look : TrainLookDef.Default;
            float k = look.PixelScale;
            float cursor = 0f; // right edge of the next car (UI px, ≤ 0)
            for (int i = 0; i < cars.Count; i++)
            {
                TrainCarInfo c = cars[i];
                bool spriteSized = look.sizeFromSprites && c.Sprite != null;
                float w, h, gapBefore;
                if (spriteSized)
                {
                    w = Mathf.Round(c.Sprite.rect.width) * k;
                    h = Mathf.Round(c.Sprite.rect.height) * k;
                }
                else
                {
                    w = c.LegacySize.x;
                    h = c.LegacySize.y;
                }

                if (i == 0) gapBefore = 0f;
                else if (look.snugCars)
                {
                    int px = c.JoinOffsetPx + (i == 1 ? cars[0].JoinOffsetPx : 0);
                    gapBefore = px * k;
                }
                else gapBefore = i == 1 ? cars[0].LegacyGap : c.LegacyGap;

                cursor -= gapBefore;
                float y = c.RaisePx * k;
                result.Add(new Rect(cursor - w, y, w, h));
                cursor -= w;
            }
        }
    }
}
