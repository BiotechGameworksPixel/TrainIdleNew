using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>Draws a parallax factor with a logarithmic slider (fine control near 0) in the Inspector.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class ParallaxFactorAttribute : PropertyAttribute { }

    /// <summary>
    /// Parallax factors live on a log scale: 0.001 and 0.01 look very different on screen while 0.5 and 0.51 don't.
    /// These helpers map a factor to a 0..1 slider position (with a "fixed" snap zone at the left) and back.
    /// </summary>
    public static class ParallaxDepth
    {
        public const float Min = 0.0005f;   // smallest non-zero factor on the slider
        public const float Max = 3f;        // largest factor on the slider (the number field allows more)
        public const float ZeroZone = 0.03f; // left part of the slider that means "fixed" (0)

        public static readonly (string label, float value, string hint)[] Presets =
        {
            ("Fixed", 0f, "Doesn't move with the train (sky, sun)"),
            ("Horizon", 0.002f, "Very far: distant ranges, big clouds"),
            ("Far", 0.008f, "Mountains"),
            ("Hills", 0.03f, "Hills, far forest"),
            ("Mid", 0.1f, "Forests, towns"),
            ("Near", 0.35f, "Bushes, near trees"),
            ("Rails", 1f, "Moves exactly with the track"),
            ("Front", 1.5f, "Foreground in front of the train"),
        };

        /// <summary>Factor → slider position 0..1.</summary>
        public static float ToSlider(float value)
        {
            if (value <= 0f) return 0f;
            float t = Mathf.Log(Mathf.Max(value, Min) / Min) / Mathf.Log(Max / Min);
            return Mathf.Clamp01(ZeroZone + (1f - ZeroZone) * t);
        }

        /// <summary>Slider position 0..1 → factor, rounded to 3 significant digits so values stay readable.</summary>
        public static float FromSlider(float t)
        {
            if (t <= ZeroZone * 0.5f) return 0f;
            float u = Mathf.Clamp01((t - ZeroZone) / (1f - ZeroZone));
            return RoundSig(Min * Mathf.Pow(Max / Min, u), 3);
        }

        /// <summary>Multiply a factor by <paramref name="step"/> (e.g. 1.1 = 10% faster); from 0 it jumps to <see cref="Min"/>.</summary>
        public static float Nudge(float value, float step)
        {
            if (value <= 0f) return step > 1f ? Min : 0f;
            float v = value * step;
            return v < Min * 0.75f ? 0f : RoundSig(v, 3);
        }

        public static float RoundSig(float v, int digits)
        {
            if (v == 0f || float.IsNaN(v) || float.IsInfinity(v)) return v;
            double scale = Math.Pow(10, Math.Floor(Math.Log10(Math.Abs(v))) + 1 - digits);
            return (float)(Math.Round(v / scale) * scale);
        }

        /// <summary>Short text with enough decimals for small factors: 0, 0.0015, 0.012, 0.35, 1.2.</summary>
        public static string Format(float v)
        {
            if (v == 0f) return "0";
            float a = Mathf.Abs(v);
            if (a < 0.001f) return v.ToString("0.00000", CultureInfo.InvariantCulture);
            if (a < 0.01f) return v.ToString("0.0000", CultureInfo.InvariantCulture);
            if (a < 0.1f) return v.ToString("0.000", CultureInfo.InvariantCulture);
            if (a < 10f) return v.ToString("0.00#", CultureInfo.InvariantCulture);
            return v.ToString("0.#", CultureInfo.InvariantCulture);
        }

        /// <summary>Nearest preset name for a factor ("Far", "Mid"...).</summary>
        public static string Describe(float v)
        {
            if (v <= 0f) return "Fixed";
            string best = Presets[1].label;
            float bestD = float.MaxValue;
            for (int i = 1; i < Presets.Length; i++)
            {
                float d = Mathf.Abs(Mathf.Log(v) - Mathf.Log(Presets[i].value));
                if (d < bestD) { bestD = d; best = Presets[i].label; }
            }
            return best;
        }
    }

    public enum ParallaxProblemLevel { Info, Warning, Error }

    /// <summary>Something odd about a background or one of its layers (shown in the Parallax Simulator).</summary>
    public struct ParallaxProblem
    {
        public int Layer; // -1 = whole background
        public ParallaxProblemLevel Level;
        public string Message;
    }

    public static class ParallaxValidation
    {
        public const float StripWidth = 1264f;
        /// <summary>How high the train strip is in the game (UI units).</summary>
        public const float StripHeight = 200f;
        /// <summary>About the shortest way between two stations (px of track).</summary>
        private const float ShortTrip = 79000f;

        public static void FindProblems(ParallaxBackgroundDef def, List<ParallaxProblem> results)
        {
            results.Clear();
            if (def == null) return;
            if (def.layers == null || def.layers.Count == 0)
            {
                results.Add(new ParallaxProblem { Layer = -1, Level = ParallaxProblemLevel.Info, Message = "No layers yet: drag sprites onto the simulator." });
                return;
            }
            bool anyEnabled = false, anyGround = false;
            float lastBackParallax = -1f, lastFrontParallax = -1f;
            for (int i = 0; i < def.layers.Count; i++)
            {
                ParallaxLayerDef l = def.layers[i];
                if (l == null) continue;
                if (!l.enabled) continue;
                anyEnabled = true;
                void Add(ParallaxProblemLevel lv, string m) => results.Add(new ParallaxProblem { Layer = i, Level = lv, Message = m });

                if (l.isGround && !l.inFrontOfTrain) anyGround = true;
                if (l.OnlyInTowns && l.mode == ParallaxLayerMode.Stretch)
                    Add(ParallaxProblemLevel.Warning, "Town tag: Stretch layers fill the picture and never move, so it stays there all the time. Use Tile, Scatter or Row.");
                else if (l.OnlyInTowns && l.mode != ParallaxLayerMode.Occasional && l.parallax * ShortTrip < StripWidth + 2f * l.townRange)
                    Add(ParallaxProblemLevel.Info, $"Town tag at ×{ParallaxDepth.Format(l.parallax)}: so far away that a town may not be out of the picture when the next one comes, and parts of the next are left out then. Nearer layers (from about ×{(StripWidth + 2f * l.townRange) / ShortTrip:0.##}) have room.");
                if (l.buildings != null)
                {
                    if (l.mode == ParallaxLayerMode.Stretch || l.mode == ParallaxLayerMode.Occasional || l.mode == ParallaxLayerMode.Row)
                        Add(ParallaxProblemLevel.Warning, "Houses need Tile or Scatter: nothing shows in this mode.");
                    else if (BuildingGenerator.Make(l.buildings, 1, default, out string why) == null && !l.buildings.parts.Exists(p => p != null && p.Usable && p.kind == BuildingPartKind.WholeHouse))
                        Add(ParallaxProblemLevel.Warning, $"\"{l.buildings.name}\" makes no houses: {why} Open the Building Maker.");
                    continue;
                }
                if (l.sprite == null) { Add(ParallaxProblemLevel.Error, "No sprite."); continue; }
                if (l.isGround && l.inFrontOfTrain)
                    Add(ParallaxProblemLevel.Info, "Ground and In front of train are both on: it's drawn in front of the train.");
                if (l.isGround && !l.inFrontOfTrain && l.mode != ParallaxLayerMode.Stretch && Mathf.Abs(l.parallax - 1f) > 0.001f)
                    Add(ParallaxProblemLevel.Info, $"Ground layer at ×{ParallaxDepth.Format(l.parallax)}: ground usually uses ×1 so it stays with the rails.");
                if (l.spriteAnims != null)
                {
                    if (l.pick == ParallaxPickMode.Animate && l.HasSpriteAnims)
                        Add(ParallaxProblemLevel.Info, "Pick is Animate (the sprites are frames of one animation): the per-sprite animations are ignored.");
                    for (int a = 0; a < l.spriteAnims.Count && a < l.VariantCount; a++)
                    {
                        ParallaxSpriteAnim an = l.spriteAnims[a];
                        Sprite still = l.GetSprite(a);
                        if (an == null || an.frames == null || an.frames.Count == 0 || still == null) continue;
                        if (an.frames.Exists(f => f == null)) { Add(ParallaxProblemLevel.Info, $"Sprite {a + 1}'s animation has empty frames: they show sprite {a + 1} itself."); break; }
                        if (an.fps <= 0f) { Add(ParallaxProblemLevel.Warning, $"Sprite {a + 1}'s animation has 0 fps: it never moves."); break; }
                        if (an.frames.Exists(f => f != null && f.rect.size != still.rect.size))
                        { Add(ParallaxProblemLevel.Info, $"Sprite {a + 1}'s animation frames aren't all {still.rect.width:0}×{still.rect.height:0}: they're stretched to it."); break; }
                    }
                }
                Vector2 size = def.SpriteSize(l);
                if (l.mode != ParallaxLayerMode.Stretch)
                {
                    if (l.y >= StripHeight) Add(ParallaxProblemLevel.Warning, $"Y {l.y:0} is above the train strip ({StripHeight:0}): only seen while the player's sky is higher than that.");
                    else if (l.y + size.y <= 0f) Add(ParallaxProblemLevel.Warning, "Entirely below the strip: invisible.");
                    float total = def.pixelScale * l.scale;
                    if (Mathf.Abs(total - Mathf.Round(total)) > 0.01f && total > 0.99f)
                        Add(ParallaxProblemLevel.Info, $"Scale ×{total:0.##} isn't a whole number: pixels will look uneven.");
                }
                else if (l.parallax != 0f || l.drift != 0f)
                    Add(ParallaxProblemLevel.Info, "Stretch layers don't scroll: Parallax and Drift are ignored.");

                if (l.mode == ParallaxLayerMode.Row)
                {
                    if (l.VariantCount < 3)
                        Add(ParallaxProblemLevel.Warning, "Row needs three sprites in this order: start, middle, end. More sprites in between are other middles.");
                    for (int v = 2; v < l.VariantCount - 1; v++)
                        if (Mathf.Abs(def.SpriteSize(l, v).x - def.SpriteSize(l, 1).x) > 0.01f) { Add(ParallaxProblemLevel.Warning, "The middle sprites have different widths: they won't meet."); break; }
                    if (l.parallax <= 0f) Add(ParallaxProblemLevel.Warning, "Row doesn't move with the train (parallax 0): the groups never change.");
                    if (l.drift != 0f) Add(ParallaxProblemLevel.Info, "Rows stand on the ground: Drift is ignored.");
                }
                if (l.mode == ParallaxLayerMode.Scatter && l.gapMax < l.gap)
                    Add(ParallaxProblemLevel.Warning, "Gap Max is smaller than Gap.");
                if (l.mode == ParallaxLayerMode.Tile && l.parallax == 0f && l.drift == 0f && size.x + l.gap < StripWidth && l.gap > 0f)
                    Add(ParallaxProblemLevel.Info, "Fixed tile layer with gaps: the gaps never move.");
                if (l.inFrontOfTrain && l.parallax < 1f && l.mode != ParallaxLayerMode.Stretch)
                    Add(ParallaxProblemLevel.Info, "In front of the train but slower than the rails: usually foreground is ≥ 1.");

                if (l.variants != null && l.variants.Exists(v => v == null))
                    Add(ParallaxProblemLevel.Info, "Some sprite slots are empty: they're skipped.");
                if (l.VariantCount > 1 && l.pick != ParallaxPickMode.Animate && l.pick != ParallaxPickMode.Sequence)
                {
                    float total = 0f;
                    for (int v = 0; v < l.VariantCount; v++) total += l.Weight(v);
                    if (total <= 0f) Add(ParallaxProblemLevel.Warning, "Every sprite weight is 0: they're picked evenly.");
                }
                if (l.pick == ParallaxPickMode.Animate && l.VariantCount > 1)
                {
                    Vector2 first = def.SpriteSize(l, 0);
                    for (int v = 1; v < l.VariantCount; v++)
                        if (l.GetSprite(v) != null && def.SpriteSize(l, v) != first) { Add(ParallaxProblemLevel.Info, "Animation frames have different sizes: copies are laid out by the first frame."); break; }
                    if (l.frameRate <= 0f) Add(ParallaxProblemLevel.Warning, "Animate with a frame rate of 0: it never moves.");
                }
                if (l.mode == ParallaxLayerMode.Occasional)
                {
                    if (l.intervalMax < l.intervalMin) Add(ParallaxProblemLevel.Info, "Interval Max is smaller than Min: they're swapped.");
                    if (!l.autoSpawn) Add(ParallaxProblemLevel.Info, "Auto spawn is off: it only appears when the game triggers it.");
                    bool still = l.parallax == 0f && l.drift == 0f && l.moveSpeed == 0f;
                    if (l.spawnArea == ParallaxSpawnArea.FromEdge && still)
                        Add(ParallaxProblemLevel.Warning, "Comes from the edge but nothing moves it (parallax, drift and speed are 0): it appears in view instead.");
                    if (l.groupMax < l.groupMin) Add(ParallaxProblemLevel.Info, "Group Max is smaller than Min: they're swapped.");
                    continue;
                }

                if (l.mode == ParallaxLayerMode.Stretch || (l.isGround && !l.inFrontOfTrain)) continue;
                float last = l.inFrontOfTrain ? lastFrontParallax : lastBackParallax;
                if (last > l.parallax + 1e-6f)
                    Add(ParallaxProblemLevel.Info, $"Drawn over a faster layer (×{ParallaxDepth.Format(last)}): depth looks inverted. Try \"Sort by depth\".");
                if (l.inFrontOfTrain) lastFrontParallax = Mathf.Max(last, l.parallax);
                else lastBackParallax = Mathf.Max(last, l.parallax);
            }
            if (!anyEnabled) results.Add(new ParallaxProblem { Layer = -1, Level = ParallaxProblemLevel.Warning, Message = "Every layer is disabled." });
            if (def.customGround && !anyGround)
                results.Add(new ParallaxProblem { Layer = -1, Level = ParallaxProblemLevel.Warning, Message = "Own ground is on but no Ground layer is enabled: the strip shows no ground under the train." });
            if (!def.customGround && anyGround)
                results.Add(new ParallaxProblem { Layer = -1, Level = ParallaxProblemLevel.Info, Message = "Ground layers draw over the strip's built-in ground. Turn on \"Own ground\" to hide the built-in one." });
        }

        /// <summary>
        /// Reorders layers so slower (farther) layers draw first: Stretch layers, then by parallax; layers in front of
        /// the train stay a separate group. Ties keep their current order. Returns true if anything moved.
        /// </summary>
        public static bool SortByDepth(ParallaxBackgroundDef def)
        {
            if (def?.layers == null || def.layers.Count < 2) return false;
            List<(ParallaxLayerDef layer, int index)> items = new List<(ParallaxLayerDef, int)>();
            for (int i = 0; i < def.layers.Count; i++) items.Add((def.layers[i], i));
            items.Sort((a, b) =>
            {
                int c = Key(a.layer).CompareTo(Key(b.layer));
                if (c != 0) return c;
                float pa = a.layer?.parallax ?? 0f, pb = b.layer?.parallax ?? 0f;
                c = pa.CompareTo(pb);
                return c != 0 ? c : a.index.CompareTo(b.index);
            });
            bool moved = false;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].index != i) moved = true;
                def.layers[i] = items[i].layer;
            }
            if (moved) def.MarkChanged();
            return moved;

            static int Key(ParallaxLayerDef l) => l == null ? 4 : (l.inFrontOfTrain ? 3 : l.isGround ? 2 : (l.mode == ParallaxLayerMode.Stretch ? 0 : 1));
        }
    }
}
