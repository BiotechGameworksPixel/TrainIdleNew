using System.Collections.Generic;
using NUnit.Framework;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Tests
{
    public sealed class ParallaxAnimGroundTests
    {
        private readonly List<Object> made = new List<Object>();

        private Sprite MakeSprite(int w, int h)
        {
            Texture2D t = new Texture2D(w, h);
            Sprite s = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 16f);
            made.Add(t);
            made.Add(s);
            return s;
        }

        [TearDown]
        public void Clean()
        {
            foreach (Object o in made) if (o != null) Object.DestroyImmediate(o);
            made.Clear();
        }

        [Test]
        public void SpriteAnimLoopsAndPingPongs()
        {
            var a = new ParallaxSpriteAnim { fps = 1f, randomStart = false, frames = new List<Sprite> { null, null } }; // 3 frames
            Assert.AreEqual(new[] { 0, 1, 2, 0 }, new[] { a.FrameAt(0.1f, 0f), a.FrameAt(1.1f, 0f), a.FrameAt(2.1f, 0f), a.FrameAt(3.1f, 0f) });
            a.pingPong = true; // 0 1 2 1 0 1 ...
            Assert.AreEqual(new[] { 0, 1, 2, 1, 0 }, new[] { a.FrameAt(0.1f, 0f), a.FrameAt(1.1f, 0f), a.FrameAt(2.1f, 0f), a.FrameAt(3.1f, 0f), a.FrameAt(4.1f, 0f) });
            a.pingPong = false;
            a.randomStart = true;
            Assert.AreEqual(1, a.FrameAt(0.1f, 1f / 3f + 0.01f)); // phase shifts the start
        }

        [Test]
        public void OnlyTheAnimatedSlotChangesOverTime()
        {
            Sprite house = MakeSprite(8, 8), mill0 = MakeSprite(8, 8), mill1 = MakeSprite(8, 8), mill2 = MakeSprite(8, 8);
            var layer = new ParallaxLayerDef { sprite = house, variants = new List<Sprite> { mill0 } };
            layer.spriteAnims = new List<ParallaxSpriteAnim> { null, new ParallaxSpriteAnim { fps = 2f, randomStart = false, frames = new List<Sprite> { mill1, mill2 } } };

            Assert.IsTrue(layer.HasSpriteAnims);
            Assert.IsNull(layer.SpriteAnim(0));
            for (float t = 0f; t < 3f; t += 0.37f) Assert.AreSame(house, layer.GetSpriteAt(0, t, 0.5f)); // still slot stays still
            Assert.AreSame(mill0, layer.GetSpriteAt(1, 0.1f, 0f));
            Assert.AreSame(mill1, layer.GetSpriteAt(1, 0.6f, 0f));
            Assert.AreSame(mill2, layer.GetSpriteAt(1, 1.1f, 0f));
            Assert.AreSame(mill0, layer.GetSpriteAt(1, 1.6f, 0f));

            layer.pick = ParallaxPickMode.Animate; // whole-layer animation: slots are frames, per-slot anims ignored
            Assert.AreSame(mill0, layer.GetSpriteAt(1, 0.6f, 0f));
        }

        [Test]
        public void PlacementsCarryAnimationClockAndAStablePhase()
        {
            var def = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
            made.Add(def);
            Sprite s = MakeSprite(40, 10);
            var layer = new ParallaxLayerDef { sprite = s, mode = ParallaxLayerMode.Tile, parallax = 1f, gap = 10f };
            def.layers.Add(layer);
            var a = new List<ParallaxPlacement>();
            var b = new List<ParallaxPlacement>();
            def.GetPlacements(layer, 0f, 2.5f, 400f, 230f, a);
            def.GetPlacements(layer, 0f, 2.5f, 400f, 230f, b);
            Assert.Greater(a.Count, 3);
            Assert.AreEqual(2.5f, a[0].AnimTime);
            for (int i = 0; i < a.Count; i++) Assert.AreEqual(a[i].AnimPhase, b[i].AnimPhase);
            Assert.AreNotEqual(a[0].AnimPhase, a[1].AnimPhase); // copies don't all start on the same frame
        }

        [Test]
        public void WiderGeneratedAreaCoversBothSides()
        {
            var def = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
            made.Add(def);
            var tile = new ParallaxLayerDef { sprite = MakeSprite(40, 10), mode = ParallaxLayerMode.Tile, parallax = 0.5f, gap = 10f };
            var scatter = new ParallaxLayerDef { sprite = MakeSprite(20, 10), mode = ParallaxLayerMode.Scatter, parallax = 1f, gap = 30f, gapMax = 40f, seed = 4 };
            def.layers.Add(tile);
            def.layers.Add(scatter);
            var p = new List<ParallaxPlacement>();
            foreach (ParallaxLayerDef layer in new[] { tile, scatter })
            {
                def.GetPlacements(layer, 1234f, 0f, -500f, 1400f, 230f, p);
                Assert.Greater(p.Count, 0);
                float min = float.MaxValue, max = float.MinValue;
                foreach (ParallaxPlacement q in p) { min = Mathf.Min(min, q.X); max = Mathf.Max(max, q.X + q.Width); }
                Assert.LessOrEqual(min, -500f + 60f, layer.mode + " reaches the left edge");
                Assert.GreaterOrEqual(max, 1400f - 60f, layer.mode + " reaches the right edge");
            }
            // The old overload is the same as starting at 0.
            var a = new List<ParallaxPlacement>();
            var b = new List<ParallaxPlacement>();
            def.GetPlacements(tile, 77f, 0f, 400f, 230f, a);
            def.GetPlacements(tile, 77f, 0f, 0f, 400f, 230f, b);
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++) Assert.AreEqual(a[i].X, b[i].X);
        }

        [Test]
        public void GroundLayersFollowTheRailScrollAndDrawUnderTheTrain()
        {
            var def = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
            made.Add(def);
            var scenery = new ParallaxLayerDef { name = "Hills" };
            var ground = new ParallaxLayerDef { name = "Grass", isGround = true };
            var front = new ParallaxLayerDef { name = "Bush", inFrontOfTrain = true, isGround = true };
            Assert.AreEqual(0, scenery.DrawGroup);
            Assert.AreEqual(1, ground.DrawGroup);
            Assert.AreEqual(2, front.DrawGroup); // front wins over ground

            // Occasional ground items move with the rails, not with the (slowed) scenery.
            Sprite s = MakeSprite(10, 10);
            var critter = new ParallaxLayerDef { sprite = s, mode = ParallaxLayerMode.Occasional, isGround = true, parallax = 1f, autoSpawn = false, spawnArea = ParallaxSpawnArea.InView, lifeMin = 100f, lifeMax = 100f, fadeIn = 0f };
            def.layers.Add(critter);
            var sim = new ParallaxSimulation();
            sim.Advance(def, 0f, 0f, 1264f, 230f, 0f);
            sim.Trigger(def, critter, 1264f, 230f);
            var p = new List<ParallaxPlacement>();
            sim.GetPlacements(def, critter, 0f, 0f, 1264f, 230f, p);
            float x0 = p[0].X;
            sim.Advance(def, 0f, 0.1f, 1264f, 230f, 50f); // scenery stopped, rails moved 50 px
            sim.GetPlacements(def, critter, 0f, 0.1f, 1264f, 230f, p);
            Assert.AreEqual(x0 - 50f, p[0].X, 1.01f);
        }

        [Test]
        public void ChecksWarnWhenOwnGroundHasNoGroundLayers()
        {
            var def = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
            made.Add(def);
            def.layers.Add(new ParallaxLayerDef { name = "Hills", sprite = MakeSprite(8, 8) });
            var problems = new List<ParallaxProblem>();
            def.customGround = true;
            ParallaxValidation.FindProblems(def, problems);
            Assert.IsTrue(problems.Exists(x => x.Message.Contains("Own ground")));

            def.layers.Add(new ParallaxLayerDef { name = "Grass", isGround = true, parallax = 1f, sprite = MakeSprite(8, 8) });
            ParallaxValidation.FindProblems(def, problems);
            Assert.IsFalse(problems.Exists(x => x.Message.Contains("Own ground")));
        }

        [Test]
        public void SortByDepthKeepsGroundBetweenSceneryAndFront()
        {
            var def = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
            made.Add(def);
            var front = new ParallaxLayerDef { name = "Bush", inFrontOfTrain = true, parallax = 1.4f };
            var ground = new ParallaxLayerDef { name = "Grass", isGround = true, parallax = 1f };
            var hills = new ParallaxLayerDef { name = "Hills", parallax = 0.1f };
            var sky = new ParallaxLayerDef { name = "Sky", mode = ParallaxLayerMode.Stretch, parallax = 0f };
            def.layers.AddRange(new[] { front, ground, hills, sky });
            ParallaxValidation.SortByDepth(def);
            Assert.AreEqual(new[] { "Sky", "Hills", "Grass", "Bush" }, def.layers.ConvertAll(l => l.name).ToArray());
        }
    }
}
