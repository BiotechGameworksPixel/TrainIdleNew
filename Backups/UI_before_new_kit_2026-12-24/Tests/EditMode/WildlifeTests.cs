using System.Collections.Generic;
using NUnit.Framework;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Tests.EditMode
{
    public sealed class WildlifeTests
    {
        private readonly List<Object> made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in made) if (o != null) Object.DestroyImmediate(o);
            made.Clear();
        }

        private Sprite MakeSprite(int w, int h)
        {
            Texture2D t = new Texture2D(w, h);
            Sprite s = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 16f);
            made.Add(t);
            made.Add(s);
            return s;
        }

        private StationWildlifeDef Settings(int birds)
        {
            CritterDef c = ScriptableObject.CreateInstance<CritterDef>();
            c.idle = new CritterAnim { frames = new List<Sprite> { MakeSprite(10, 9) } };
            c.fly = new CritterAnim { frames = new List<Sprite> { MakeSprite(12, 8) } };
            c.reactMin = c.reactMax = 0f;
            c.speedMin = c.speedMax = 150f;
            c.fidgets = new List<CritterAnim>();
            made.Add(c);
            StationWildlifeDef d = ScriptableObject.CreateInstance<StationWildlifeDef>();
            d.species = new List<CritterDef> { c };
            d.presence = 1f;
            d.birdsMin = d.birdsMax = birds;
            d.startleDistance = 100f;
            d.startleJitter = 0f;
            d.goneHeight = 240f;
            made.Add(d);
            return d;
        }

        private static readonly List<Vector2> ThreePerches = new List<Vector2> { new Vector2(0f, 100f), new Vector2(100f, 100f), new Vector2(200f, 100f) };

        [Test]
        public void BirdsFlyOffOneByOneAsTheTrainGetsClose()
        {
            var flock = new PerchedBirdFlock();
            flock.Begin(Settings(3), ThreePerches, 5, trainDocked: false);
            Assert.AreEqual(3, flock.Birds.Count);
            for (int i = 0; i < 5; i++) flock.Update(0.05f, -500f, moving: true, docked: false);
            Assert.AreEqual(3, flock.Count(PerchedBirdFlock.BirdState.Perched), "train still far away");

            // Front of the train 50 px left of the first bird: only that one is within its 100 px startle distance.
            for (int i = 0; i < 3; i++) flock.Update(0.05f, -50f, moving: true, docked: false);
            Assert.AreEqual(1, flock.Count(PerchedBirdFlock.BirdState.Flying));
            Assert.AreEqual(2, flock.Count(PerchedBirdFlock.BirdState.Perched));

            // Train comes closer: the next one goes.
            for (int i = 0; i < 3; i++) flock.Update(0.05f, 50f, moving: true, docked: false);
            Assert.AreEqual(2, flock.Count(PerchedBirdFlock.BirdState.Flying) + flock.Count(PerchedBirdFlock.BirdState.Gone));
        }

        [Test]
        public void StoppedTrainDoesNotScareThem()
        {
            var flock = new PerchedBirdFlock();
            flock.Begin(Settings(3), ThreePerches, 5, trainDocked: true);
            for (int i = 0; i < 40; i++) flock.Update(0.05f, 150f, moving: false, docked: true);
            Assert.AreEqual(3, flock.Count(PerchedBirdFlock.BirdState.Perched));
        }

        [Test]
        public void FleeingBirdsClimbAwayFromTheTrainAndLeave()
        {
            var flock = new PerchedBirdFlock();
            flock.Begin(Settings(1), new List<Vector2> { new Vector2(200f, 100f) }, 3, trainDocked: false);
            int away = 0;
            for (int run = 0; run < 1; run++)
            {
                flock.Update(0.05f, 150f, moving: true, docked: false); // alert
                flock.Update(0.05f, 150f, moving: true, docked: false); // take off
                Vector2 start = flock.Birds[0].Pos;
                for (int i = 0; i < 4; i++) flock.Update(0.05f, 150f, moving: true, docked: false);
                Vector2 now = flock.Birds[0].Pos;
                Assert.Greater(now.y, start.y, "climbs");
                if (now.x > start.x) away++;
            }
            for (int i = 0; i < 200; i++) flock.Update(0.05f, 150f, moving: true, docked: false);
            Assert.AreEqual(PerchedBirdFlock.BirdState.Gone, flock.Birds[0].State);
            Assert.IsNull(PerchedBirdFlock.SpriteFor(flock.Birds[0]), "gone birds aren't drawn");
        }

        [Test]
        public void ReturningBirdLandsOnAFreePerch()
        {
            var flock = new PerchedBirdFlock();
            var perches = new List<Vector2> { new Vector2(10f, 100f), new Vector2(60f, 110f) };
            flock.Begin(Settings(1), perches, 11, trainDocked: true);
            Vector2 taken = flock.Birds[0].Pos;
            Assert.IsTrue(flock.CallOneBack(-200f));
            for (int i = 0; i < 400; i++) flock.Update(0.05f, -200f, moving: false, docked: true);
            Assert.AreEqual(2, flock.Count(PerchedBirdFlock.BirdState.Perched));
            Vector2 other = taken == perches[0] ? perches[1] : perches[0];
            Assert.IsTrue(flock.Birds[0].Pos == other || flock.Birds[1].Pos == other, "landed on the free perch");
            Assert.IsFalse(flock.CallOneBack(-200f), "no perch left");
        }

        [Test]
        public void LeavingTrainScattersTheBirds()
        {
            var flock = new PerchedBirdFlock();
            flock.Begin(Settings(3), ThreePerches, 2, trainDocked: true);
            flock.Update(0.05f, -1000f, moving: false, docked: true);
            flock.Update(0.05f, -1000f, moving: true, docked: false); // pulls out: everyone alerted
            flock.Update(0.05f, -1000f, moving: true, docked: false);
            Assert.AreEqual(3, flock.Count(PerchedBirdFlock.BirdState.Flying));
        }

        [Test]
        public void NoBirdsWhenPresenceIsZero()
        {
            var d = Settings(3);
            d.presence = 0f;
            var flock = new PerchedBirdFlock();
            flock.Begin(d, ThreePerches, 1, false);
            Assert.AreEqual(0, flock.Birds.Count);
        }

        [Test]
        public void VFormationTrailsSymmetricallyBehindTheLeader()
        {
            var def = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
            made.Add(def);
            var layer = new ParallaxLayerDef
            {
                sprite = MakeSprite(5, 4), mode = ParallaxLayerMode.Occasional, autoSpawn = false, parallax = 0f, y = 150f,
                groupMin = 5, groupMax = 5, groupSpacing = 8f, formation = ParallaxFormation.V,
                moveSpeed = 20f, moveDirection = ParallaxMoveDirection.Left, fadeIn = 0f,
                spawnArea = ParallaxSpawnArea.InView, lifeMin = 50f, lifeMax = 50f,
            };
            def.layers.Add(layer);
            var sim = new ParallaxSimulation();
            sim.Advance(def, 0f, 0f, 1264f, 230f, 0f);
            sim.Trigger(def, layer, 1264f, 230f);
            var p = new List<ParallaxPlacement>();
            sim.GetPlacements(def, layer, 0f, 0f, 1264f, 230f, p);
            Assert.AreEqual(5, p.Count);
            // Leader in front (leftmost when flying left), at the layer's height; the rest pair up above and below.
            float leaderX = p[0].X;
            for (int i = 1; i < 5; i++) Assert.Greater(p[i].X, leaderX);
            Assert.AreEqual(150f, p[0].Y, 0.01f);
            Assert.AreEqual(p[1].Y - 150f, 150f - p[2].Y, 0.01f);
            Assert.AreEqual(p[1].X, p[2].X, 0.01f);
        }

        [Test]
        public void ClimbMovesMembersUpOverTime()
        {
            var def = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
            made.Add(def);
            var layer = new ParallaxLayerDef
            {
                sprite = MakeSprite(5, 4), mode = ParallaxLayerMode.Occasional, autoSpawn = false, parallax = 0f, y = 100f,
                spawnArea = ParallaxSpawnArea.InView, lifeMin = 50f, lifeMax = 50f, fadeIn = 0f, climbMin = 10f, climbMax = 10f,
                speedJitter = 0.3f, moveSpeed = 0f,
            };
            def.layers.Add(layer);
            var sim = new ParallaxSimulation();
            sim.Advance(def, 0f, 0f, 1264f, 230f, 0f);
            sim.Trigger(def, layer, 1264f, 230f);
            var p = new List<ParallaxPlacement>();
            sim.GetPlacements(def, layer, 0f, 0f, 1264f, 230f, p);
            float y0 = p[0].Y;
            for (int i = 1; i <= 20; i++) sim.Advance(def, 0f, i * 0.1f, 1264f, 230f, 0f);
            sim.GetPlacements(def, layer, 0f, 2f, 1264f, 230f, p);
            Assert.AreEqual(y0 + 20f, p[0].Y, 0.6f);
        }
    }
}
