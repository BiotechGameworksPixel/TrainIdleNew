using System.Collections.Generic;
using NUnit.Framework;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>Parallax background placement math (shared by the strip view and the Parallax Simulator).</summary>
    public class ParallaxTests
    {
        private static Sprite MakeSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 100f);
        }

        private static ParallaxBackgroundDef Def(params ParallaxLayerDef[] layers)
        {
            ParallaxBackgroundDef d = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
            d.pixelScale = 1f;
            d.layers = new List<ParallaxLayerDef>(layers);
            return d;
        }

        [Test]
        public void Tile_CoversTheWholeView_AndScrollsByParallax()
        {
            ParallaxLayerDef layer = new ParallaxLayerDef { sprite = MakeSprite(100, 20), parallax = 0.5f, y = 10f };
            ParallaxBackgroundDef d = Def(layer);
            List<ParallaxPlacement> p = new List<ParallaxPlacement>();

            d.GetPlacements(layer, 0f, 0f, 1264f, 230f, p);
            Assert.AreEqual(13, p.Count, "0..1300 in 100 px steps");
            Assert.AreEqual(0f, p[0].X, 1e-3);
            Assert.AreEqual(10f, p[0].Y, 1e-3);

            d.GetPlacements(layer, 60f, 0f, 1264f, 230f, p); // ground moved 60 → layer moved 30
            Assert.AreEqual(-30f, p[0].X, 1e-3);
            Assert.LessOrEqual(p[0].X, 0f);
            Assert.GreaterOrEqual(p[p.Count - 1].X + p[p.Count - 1].Width, 1264f);
        }

        [Test]
        public void Tile_GapScaleAndFlip()
        {
            ParallaxLayerDef layer = new ParallaxLayerDef { sprite = MakeSprite(50, 10), parallax = 1f, gap = 50f, scale = 2f, flipAlternate = true };
            ParallaxBackgroundDef d = Def(layer);
            d.pixelScale = 1f;
            List<ParallaxPlacement> p = new List<ParallaxPlacement>();
            d.GetPlacements(layer, 0f, 0f, 500f, 230f, p);
            Assert.AreEqual(100f, p[0].Width, 1e-3, "scale 2");
            Assert.AreEqual(150f, p[1].X - p[0].X, 1e-3, "width + gap");
            Assert.AreNotEqual(p[0].Flip, p[1].Flip);
        }

        [Test]
        public void Drift_MovesWithoutTrainSpeed_AndStretchFillsView()
        {
            ParallaxLayerDef clouds = new ParallaxLayerDef { sprite = MakeSprite(100, 20), parallax = 0f, drift = 10f };
            ParallaxLayerDef sky = new ParallaxLayerDef { sprite = MakeSprite(8, 8), mode = ParallaxLayerMode.Stretch, y = 0f };
            ParallaxBackgroundDef d = Def(sky, clouds);
            List<ParallaxPlacement> p = new List<ParallaxPlacement>();
            d.GetPlacements(clouds, 1000f, 2f, 1264f, 230f, p);
            Assert.AreEqual(-20f, p[0].X, 1e-3, "parallax 0 ignores the train, drift 10 px/s × 2 s");

            d.GetPlacements(sky, 999f, 9f, 1264f, 230f, p);
            Assert.AreEqual(1, p.Count);
            Assert.AreEqual(1264f, p[0].Width, 1e-3);
            Assert.AreEqual(230f, p[0].Height, 1e-3);
        }

        [Test]
        public void Scatter_IsDeterministic_RespectsGaps_AndSkipsDisabled()
        {
            ParallaxLayerDef layer = new ParallaxLayerDef
            {
                sprite = MakeSprite(10, 10), mode = ParallaxLayerMode.Scatter, gap = 50f, gapMax = 120f, seed = 4, parallax = 1f,
                variants = new List<Sprite> { MakeSprite(20, 10) },
            };
            ParallaxBackgroundDef d = Def(layer);
            List<ParallaxPlacement> a = new List<ParallaxPlacement>();
            List<ParallaxPlacement> b = new List<ParallaxPlacement>();
            d.GetPlacements(layer, 300f, 0f, 1264f, 230f, a);
            d.GetPlacements(layer, 300f, 0f, 1264f, 230f, b);
            Assert.Greater(a.Count, 3);
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++) Assert.AreEqual(a[i].X, b[i].X, 1e-3);
            for (int i = 1; i < a.Count; i++)
                Assert.GreaterOrEqual(a[i].X - (a[i - 1].X + a[i - 1].Width), 50f - 1e-3, "at least Gap between items");

            layer.enabled = false;
            d.GetPlacements(layer, 300f, 0f, 1264f, 230f, a);
            Assert.AreEqual(0, a.Count);
        }
            [Test]
        public void LogSlider_RoundTrips_AndGivesSmallFactorsRoom()
        {
            Assert.AreEqual(0f, ParallaxDepth.ToSlider(0f));
            Assert.AreEqual(0f, ParallaxDepth.FromSlider(0f));
            foreach (float v in new[] { 0.001f, 0.0035f, 0.01f, 0.05f, 0.36f, 1f, 1.4f })
                Assert.AreEqual(v, ParallaxDepth.FromSlider(ParallaxDepth.ToSlider(v)), v * 0.01f, $"round trip {v}");
            // 0.001 → 0.01 must cover as much slider as 0.1 → 1 (it was 0.5% of a linear 0..2 slider).
            float small = ParallaxDepth.ToSlider(0.01f) - ParallaxDepth.ToSlider(0.001f);
            float big = ParallaxDepth.ToSlider(1f) - ParallaxDepth.ToSlider(0.1f);
            Assert.AreEqual(big, small, 1e-4f);
            Assert.Greater(small, 0.2f, "a decade is over a fifth of the slider");
            Assert.Less(ParallaxDepth.ToSlider(0.001f), ParallaxDepth.ToSlider(0.0011f));
        }

        [Test]
        public void Nudge_And_Format_HandleTinyFactors()
        {
            Assert.AreEqual(0.0011f, ParallaxDepth.Nudge(0.001f, 1.1f), 1e-7f);
            Assert.AreEqual(ParallaxDepth.Min, ParallaxDepth.Nudge(0f, 1.1f));
            Assert.AreEqual(0f, ParallaxDepth.Nudge(0f, 0.9f));
            Assert.AreEqual(0f, ParallaxDepth.Nudge(ParallaxDepth.Min, 0.5f), "below the minimum snaps to fixed");
            Assert.AreEqual("0.0015", ParallaxDepth.Format(0.0015f));
            Assert.AreEqual("0.012", ParallaxDepth.Format(0.012f));
            Assert.AreEqual("0.36", ParallaxDepth.Format(0.36f));
            Assert.AreEqual("0", ParallaxDepth.Format(0f));
            Assert.AreEqual("Far", ParallaxDepth.Describe(0.008f));
            Assert.AreEqual("Rails", ParallaxDepth.Describe(0.95f));
        }

        [Test]
        public void SortByDepth_OrdersFarToNear_KeepsFrontGroupLast()
        {
            ParallaxLayerDef sky = new ParallaxLayerDef { name = "sky", sprite = MakeSprite(8, 8), mode = ParallaxLayerMode.Stretch, parallax = 0f };
            ParallaxLayerDef forest = new ParallaxLayerDef { name = "forest", sprite = MakeSprite(8, 8), parallax = 0.2f };
            ParallaxLayerDef mountains = new ParallaxLayerDef { name = "mountains", sprite = MakeSprite(8, 8), parallax = 0.01f };
            ParallaxLayerDef bush = new ParallaxLayerDef { name = "bush", sprite = MakeSprite(8, 8), parallax = 1.5f, inFrontOfTrain = true };
            ParallaxLayerDef grass = new ParallaxLayerDef { name = "grass", sprite = MakeSprite(8, 8), parallax = 1.2f, inFrontOfTrain = true };
            ParallaxBackgroundDef d = Def(bush, forest, sky, grass, mountains);

            List<ParallaxProblem> problems = new List<ParallaxProblem>();
            ParallaxValidation.FindProblems(d, problems);
            Assert.IsTrue(problems.Exists(p => p.Message.Contains("inverted")), "unsorted order is reported");

            Assert.IsTrue(ParallaxValidation.SortByDepth(d));
            CollectionAssert.AreEqual(new[] { "sky", "mountains", "forest", "grass", "bush" }, d.layers.ConvertAll(l => l.name));
            Assert.IsFalse(ParallaxValidation.SortByDepth(d), "already sorted");

            ParallaxValidation.FindProblems(d, problems);
            Assert.IsFalse(problems.Exists(p => p.Message.Contains("inverted")));
        }

        [Test]
        public void Validation_FlagsMissingSpritesAndInvisibleLayers()
        {
            ParallaxLayerDef none = new ParallaxLayerDef { name = "none" };
            ParallaxLayerDef high = new ParallaxLayerDef { name = "high", sprite = MakeSprite(8, 8), y = 300f };
            ParallaxLayerDef off = new ParallaxLayerDef { name = "off", enabled = false };
            ParallaxBackgroundDef d = Def(none, high, off);
            List<ParallaxProblem> problems = new List<ParallaxProblem>();
            ParallaxValidation.FindProblems(d, problems);
            Assert.IsTrue(problems.Exists(p => p.Layer == 0 && p.Level == ParallaxProblemLevel.Error));
            Assert.IsTrue(problems.Exists(p => p.Layer == 1 && p.Level == ParallaxProblemLevel.Warning));
            Assert.IsFalse(problems.Exists(p => p.Layer == 2), "disabled layers aren't checked");
        }
            // ------------------------------------------------------------------ Several sprites, variation

        [Test]
        public void Tile_WithVariants_PicksByWeight_AndSkipsZeroWeight()
        {
            Sprite a = MakeSprite(40, 10), b = MakeSprite(60, 10), c = MakeSprite(50, 10);
            ParallaxLayerDef layer = new ParallaxLayerDef { sprite = a, variants = new List<Sprite> { b, c }, weights = new List<float> { 1f, 3f, 0f }, parallax = 1f, seed = 7 };
            ParallaxBackgroundDef d = Def(layer);
            List<ParallaxPlacement> p = new List<ParallaxPlacement>();
            int[] counts = new int[3];
            for (float scroll = 0f; scroll < 20000f; scroll += 1264f)
            {
                d.GetPlacements(layer, scroll, 0f, 1264f, 230f, p);
                for (int i = 1; i < p.Count; i++) Assert.AreEqual(p[i - 1].X + p[i - 1].Width, p[i].X, 0.01f, "tiles touch (gap 0)");
                foreach (ParallaxPlacement pl in p) counts[pl.Variant]++;
            }
            Assert.AreEqual(0, counts[2], "weight 0 never shows");
            Assert.Greater(counts[1], counts[0], "weight 3 shows more than weight 1");
            Assert.Greater(counts[0], 0);

            // Deterministic
            List<ParallaxPlacement> q = new List<ParallaxPlacement>();
            d.GetPlacements(layer, 777f, 0f, 1264f, 230f, p);
            d.GetPlacements(layer, 777f, 0f, 1264f, 230f, q);
            Assert.AreEqual(p.Count, q.Count);
            for (int i = 0; i < p.Count; i++) Assert.AreEqual(p[i].Variant, q[i].Variant);
        }

        [Test]
        public void Sequence_And_Animate_PickModes()
        {
            Sprite a = MakeSprite(10, 10), b = MakeSprite(10, 10), c = MakeSprite(10, 10);
            ParallaxLayerDef seq = new ParallaxLayerDef { sprite = a, variants = new List<Sprite> { b, c }, pick = ParallaxPickMode.Sequence, parallax = 1f };
            ParallaxBackgroundDef d = Def(seq);
            List<ParallaxPlacement> p = new List<ParallaxPlacement>();
            d.GetPlacements(seq, 0f, 0f, 200f, 230f, p);
            for (int i = 0; i < 9; i++) Assert.AreEqual(i % 3, p[i].Variant, "0,1,2,0,1,2…");

            ParallaxLayerDef anim = new ParallaxLayerDef { sprite = a, variants = new List<Sprite> { b, c }, pick = ParallaxPickMode.Animate, frameRate = 10f, randomPhase = false, parallax = 1f };
            d = Def(anim);
            d.GetPlacements(anim, 0f, 0f, 100f, 230f, p);
            Assert.AreEqual(0, p[0].Variant);
            Assert.IsTrue(p.TrueForAll(x => x.Variant == 0), "same frame everywhere without random start");
            d.GetPlacements(anim, 0f, 0.15f, 100f, 230f, p);
            Assert.AreEqual(1, p[0].Variant, "0.15 s at 10 fps = frame 1");
            d.GetPlacements(anim, 0f, 0.25f, 100f, 230f, p);
            Assert.AreEqual(2, p[0].Variant);
            Assert.AreEqual(10f, p[1].X - p[0].X, 1e-3, "animated tiles keep plain spacing");
        }

        [Test]
        public void Variation_StaysWithinLimits()
        {
            ParallaxLayerDef layer = new ParallaxLayerDef { sprite = MakeSprite(20, 20), mode = ParallaxLayerMode.Scatter, gap = 10f, gapMax = 30f, yJitter = 8f, scaleJitter = 0.25f, shadeJitter = 0.2f, randomFlip = true, y = 50f, parallax = 1f };
            ParallaxBackgroundDef d = Def(layer);
            List<ParallaxPlacement> p = new List<ParallaxPlacement>();
            d.GetPlacements(layer, 0f, 0f, 1264f, 230f, p);
            bool anyFlip = false, anyNoFlip = false, anyMoved = false;
            foreach (ParallaxPlacement pl in p)
            {
                Assert.That(pl.Y, Is.InRange(42f, 58f));
                Assert.That(pl.Width, Is.InRange(15f - 1e-3f, 25f + 1e-3f));
                Assert.That(pl.Shade, Is.InRange(-0.2f, 0.2f));
                anyFlip |= pl.Flip; anyNoFlip |= !pl.Flip; anyMoved |= Mathf.Abs(pl.Y - 50f) > 0.5f;
            }
            Assert.IsTrue(anyFlip && anyNoFlip && anyMoved);
            Color c = new ParallaxPlacement { Shade = 0.5f, Fade = 0.5f }.ColorFor(new Color(0.4f, 0.4f, 0.4f, 1f));
            Assert.AreEqual(0.6f, c.r, 1e-4f);
            Assert.AreEqual(0.5f, c.a, 1e-4f);
        }

        // ------------------------------------------------------------------ Occasional (random times)

        private static void Run(ParallaxSimulation sim, ParallaxBackgroundDef d, ref float scroll, ref float time, float seconds, float speed, float step = 0.1f)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += step)
            {
                scroll += speed * step;
                time += step;
                sim.Advance(d, scroll, time, 1264f, 230f);
            }
        }

        [Test]
        public void Occasional_AppearsAfterDelay_EntersFromTheRight_AndLeaves()
        {
            ParallaxLayerDef deer = new ParallaxLayerDef
            {
                name = "Deer", mode = ParallaxLayerMode.Occasional, sprite = MakeSprite(30, 20), parallax = 1f, y = 50f,
                firstDelay = 2f, intervalMin = 100f, intervalMax = 100f, fadeIn = 0f,
            };
            ParallaxBackgroundDef d = Def(deer);
            ParallaxSimulation sim = new ParallaxSimulation();
            List<ParallaxPlacement> p = new List<ParallaxPlacement>();
            float scroll = 0f, time = 0f;
            sim.Advance(d, scroll, time, 1264f, 230f);
            Run(sim, d, ref scroll, ref time, 1.5f, 300f);
            sim.GetPlacements(d, deer, scroll, time, 1264f, 230f, p);
            Assert.AreEqual(0, p.Count, "not before First After");
            d.GetPlacements(deer, scroll, time, 1264f, 230f, p);
            Assert.AreEqual(0, p.Count, "the stateless path never draws Occasional layers");

            Run(sim, d, ref scroll, ref time, 0.7f, 300f);
            sim.GetPlacements(d, deer, scroll, time, 1264f, 230f, p);
            Assert.AreEqual(1, p.Count);
            Assert.That(p[0].X, Is.InRange(1264f - 130f, 1264f), "spawned just off the right edge (train moving forward)");
            Assert.AreEqual(50f, p[0].Y, 1e-3);

            Run(sim, d, ref scroll, ref time, 5f, 300f); // 1500 px later it has crossed the strip
            Assert.AreEqual(0, sim.ActiveCount(deer), "removed after leaving on the left");
            Assert.AreEqual(1, sim.SpawnCount(deer));
            Assert.That(sim.NextIn(deer), Is.InRange(90f, 100f));
        }

        [Test]
        public void Occasional_IntervalGroupsMaxActive_AndOnlyWhenMoving()
        {
            ParallaxLayerDef birds = new ParallaxLayerDef
            {
                mode = ParallaxLayerMode.Occasional, sprite = MakeSprite(8, 6), parallax = 0f, moveSpeed = 50f, moveDirection = ParallaxMoveDirection.Right,
                firstDelay = 0f, intervalMin = 2f, intervalMax = 4f, groupMin = 3, groupMax = 5, groupSpacing = 10f, maxActive = 100, y = 150f, fadeIn = 0f,
            };
            ParallaxBackgroundDef d = Def(birds);
            ParallaxSimulation sim = new ParallaxSimulation();
            List<ParallaxPlacement> p = new List<ParallaxPlacement>();
            float scroll = 0f, time = 0f;
            sim.Advance(d, scroll, time, 1264f, 230f);
            Run(sim, d, ref scroll, ref time, 0.1f, 0f);
            sim.GetPlacements(d, birds, scroll, time, 1264f, 230f, p);
            Assert.That(p.Count, Is.InRange(3, 5), "a whole group at once");
            foreach (ParallaxPlacement pl in p) Assert.Less(pl.X, 0f, "moving right with the train stopped → enters on the left");
            Assert.IsFalse(p[0].Flip, "drawn facing right, moving right");

            Run(sim, d, ref scroll, ref time, 60f, 0f);
            Assert.That(sim.SpawnCount(birds), Is.InRange(15, 32), "every 2–4 s for 60 s");

            // Max at once: the timer waits while full.
            birds.maxActive = 1; birds.moveSpeed = 1f; d.MarkChanged();
            sim.Reset();
            sim.Advance(d, scroll, time, 1264f, 230f);
            Run(sim, d, ref scroll, ref time, 20f, 0f);
            Assert.AreEqual(1, sim.SpawnCount(birds), "slow group never leaves → no second group");

            // Only while moving
            birds.onlyWhenMoving = true; birds.firstDelay = 1f;
            sim.Reset();
            sim.Advance(d, scroll, time, 1264f, 230f);
            Run(sim, d, ref scroll, ref time, 10f, 0f);
            Assert.AreEqual(0, sim.SpawnCount(birds), "train stopped: timer paused");
            Run(sim, d, ref scroll, ref time, 2f, 200f);
            Assert.AreEqual(1, sim.SpawnCount(birds));
        }

        [Test]
        public void Occasional_InView_FadesAndExpires_AndTriggerWorks()
        {
            ParallaxLayerDef pop = new ParallaxLayerDef
            {
                mode = ParallaxLayerMode.Occasional, sprite = MakeSprite(16, 16), parallax = 0f, spawnArea = ParallaxSpawnArea.InView,
                autoSpawn = false, lifeMin = 2f, lifeMax = 2f, fadeIn = 0.5f, fadeOut = 0.5f, y = 60f,
            };
            ParallaxBackgroundDef d = Def(pop);
            ParallaxSimulation sim = new ParallaxSimulation();
            List<ParallaxPlacement> p = new List<ParallaxPlacement>();
            float scroll = 0f, time = 0f;
            sim.Advance(d, scroll, time, 1264f, 230f);
            Run(sim, d, ref scroll, ref time, 30f, 100f);
            Assert.AreEqual(0, sim.SpawnCount(pop), "auto spawn off");

            sim.Trigger(d, pop, 1264f, 230f);
            Run(sim, d, ref scroll, ref time, 0.25f, 100f);
            sim.GetPlacements(d, pop, scroll, time, 1264f, 230f, p);
            Assert.AreEqual(1, p.Count);
            Assert.That(p[0].X, Is.InRange(0f, 1264f), "appears inside the strip");
            Assert.That(p[0].Fade, Is.InRange(0.3f, 0.7f), "half-way through the fade-in");
            Run(sim, d, ref scroll, ref time, 1.0f, 100f);
            sim.GetPlacements(d, pop, scroll, time, 1264f, 230f, p);
            Assert.AreEqual(0f, p[0].Fade, 1e-3, "fully visible in the middle");
            Run(sim, d, ref scroll, ref time, 1.0f, 100f);
            Assert.AreEqual(0, sim.ActiveCount(pop), "gone after its 2 s lifetime");
        }
    }
}
