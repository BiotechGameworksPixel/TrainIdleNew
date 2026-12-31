using System.Collections.Generic;
using NUnit.Framework;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Tests.EditMode
{
    /// <summary>Row mode (electric poles): start, middles, end; groups in the country, one line through towns, nothing changes in view.</summary>
    public class ParallaxRowTests
    {
        private const float W = 1264f, Dock = 600f, Trip = 60000f;
        private Texture2D dot;
        private Sprite start, middle, end;
        private ParallaxBackgroundDef def;
        private ParallaxLayerDef layer;
        private ParallaxSimulation sim;
        private readonly List<ParallaxPlacement> list = new List<ParallaxPlacement>();

        [SetUp]
        public void SetUp()
        {
            dot = new Texture2D(200, 48);
            start = Sprite.Create(dot, new Rect(0, 0, 83, 48), Vector2.zero, 1f);
            middle = Sprite.Create(dot, new Rect(0, 0, 144, 48), Vector2.zero, 1f);
            end = Sprite.Create(dot, new Rect(0, 0, 84, 48), Vector2.zero, 1f);
            def = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
            layer = new ParallaxLayerDef
            {
                name = "Poles", mode = ParallaxLayerMode.Row, sprite = start, variants = new List<Sprite> { middle, end },
                parallax = 0.236f, gap = 700f, gapMax = 3000f, townRange = 2300f, seed = 5,
            };
            def.layers.Add(layer);
            sim = new ParallaxSimulation();
        }

        [TearDown]
        public void TearDown()
        {
            sim.Dispose();
            Object.DestroyImmediate(def);
            Object.DestroyImmediate(start);
            Object.DestroyImmediate(middle);
            Object.DestroyImmediate(end);
            Object.DestroyImmediate(dot);
        }

        [Test]
        public void GroupsHaveAStartAnEndAndFourToEightPieces()
        {
            sim.SetTowns(float.NaN, float.NaN);
            sim.GetPlacements(def, layer, 0f, 0f, 0f, 60000f, 230f, list);
            var sizes = new HashSet<int>();
            int size = 0;
            float groupEnd = float.NaN;
            foreach (ParallaxPlacement p in list)
            {
                if (p.Variant == 0)
                {
                    Assert.AreEqual(0, size, "a new group only after the end of the one before");
                    if (!float.IsNaN(groupEnd)) Assert.GreaterOrEqual(p.X - groupEnd, 600f, "open land in between");
                }
                else Assert.AreEqual(groupEnd, p.X, 0.01f, "the pieces meet");
                size++;
                groupEnd = p.X + p.Width;
                if (p.Variant != 2) continue;
                Assert.That(size, Is.InRange(4, 8));
                sizes.Add(size);
                size = 0;
            }
            Assert.Greater(sizes.Count, 2, "different lengths");
        }

        [TestCase(0.236f, false)]
        [TestCase(1f, false)]
        [TestCase(0.05f, false)]
        [TestCase(0.236f, true)]
        public void UnbrokenThroughTowns_AndNothingChangesInView(float parallax, bool townTag)
        {
            layer.parallax = parallax;
            layer.town = townTag;
            const float step = 40f;
            Dictionary<int, ParallaxPlacement> before = null;
            bool open = false;
            // Four stations; at each the next trip becomes known, like in the game.
            for (float gone = 0f; gone <= Trip * 3f; gone += step)
            {
                int leg = Mathf.Min(2, Mathf.FloorToInt(gone / Trip));
                sim.SetTowns(ParallaxTown.At(Dock + leg * Trip - gone), ParallaxTown.At(Dock + (leg + 1) * Trip - gone), Dock);
                sim.GetPlacements(def, layer, gone, 0f, W, 230f, list);
                var now = new Dictionary<int, ParallaxPlacement>();
                foreach (ParallaxPlacement p in list) now.Add(p.CopyId, p);
                if (before != null)
                {
                    foreach (ParallaxPlacement p in list)
                        if (before.TryGetValue(p.CopyId, out ParallaxPlacement old)) Assert.AreEqual(old.Variant, p.Variant, $"another piece at {gone}");
                        else Assert.Greater(p.X + p.Width, W - step - 1f, $"came up in view at {gone}");
                    foreach (ParallaxPlacement p in before.Values)
                        if (!now.ContainsKey(p.CopyId)) Assert.Less(p.X, step + 1f, $"went away in view at {gone}");
                }
                before = now;
                open |= list.Count == 0;
                float toTown = Mathf.Min(Mathf.Abs(gone - leg * Trip), Mathf.Abs((leg + 1) * Trip - gone)) * parallax;
                if (parallax < 0.2f || toTown > 1400f) continue; // further off the end of the line may show
                Assert.IsTrue(list.TrueForAll(p => p.Variant == 1 || p.X + p.Width < 0f || p.X > W), $"a gap or an end near the station at {gone}");
                Assert.GreaterOrEqual(list.Count, 9, "the line fills the picture");
            }
            if (parallax > 0.2f) Assert.IsTrue(open, "not always out in the country"); // far layers: the towns are close together
        }

        [Test]
        public void TownTag_NothingInTheCountry_AndSwitchedOffNoLine()
        {
            layer.town = true;
            sim.SetTowns(float.NaN, float.NaN);
            sim.GetPlacements(def, layer, 0f, 0f, 0f, 60000f, 230f, list);
            Assert.AreEqual(0, list.Count);

            layer.town = false;
            layer.rowThroughTowns = false;
            layer.gap = layer.gapMax = 2000f;
            def.MarkChanged();
            sim.SetTowns(Dock, float.NaN);
            sim.GetPlacements(def, layer, 0f, 0f, 0f, 60000f, 230f, list);
            int inARow = 0;
            foreach (ParallaxPlacement p in list)
            {
                inARow = p.Variant == 0 ? 1 : inARow + 1;
                Assert.LessOrEqual(inARow, 8);
            }
        }
    }
}
