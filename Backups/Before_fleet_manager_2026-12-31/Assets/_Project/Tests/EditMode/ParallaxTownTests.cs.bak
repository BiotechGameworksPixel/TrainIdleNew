using System.Collections.Generic;
using NUnit.Framework;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Tests.EditMode
{
    /// <summary>Towns ▸ More near towns: thicker near stations, eased, and decided once per copy (no popping).</summary>
    public class ParallaxTownTests
    {
        private static List<ParallaxPlacement> Copies(int count, float step)
        {
            var list = new List<ParallaxPlacement>();
            for (int i = 0; i < count; i++)
                list.Add(new ParallaxPlacement { X = i * step, Width = 4f, CopyId = i, LayerX = i * step });
            return list;
        }

        [Test]
        public void ShareEasesBetweenCountrysideAndTown()
        {
            var layer = new ParallaxLayerDef { townDensity = true, townInside = 1f, townOutside = 0.2f };
            Assert.AreEqual(0.2f, layer.TownShare(0f), 1e-5f);
            Assert.AreEqual(1f, layer.TownShare(1f), 1e-5f);
            Assert.AreEqual(0.6f, layer.TownShare(0.5f), 1e-5f, "smoothstep midpoint");
            Assert.Less(layer.TownShare(0.1f) - 0.2f, 0.1f * 0.8f, "starts gently (eased)");
        }

        [Test]
        public void MoreCopiesNearTheTownNoneFarAway()
        {
            var layer = new ParallaxLayerDef { townDensity = true, townInside = 1f, townOutside = 0f, townRange = 600f, seed = 3 };
            var sim = new ParallaxSimulation();
            sim.SetTowns(0f, float.NaN);
            List<ParallaxPlacement> list = Copies(400, 10f); // 0..3990 px
            sim.ApplyTowns(layer, list);
            int near = 0, far = 0;
            foreach (ParallaxPlacement p in list)
            {
                if (p.X < 200f) near++;
                if (p.X > 700f) far++;
            }
            Assert.Greater(near, 10, "most copies right at the town");
            Assert.AreEqual(0, far, "none past the town's reach");
        }

        [Test]
        public void ACopyKeepsItsDecisionWhenTheTownMoves()
        {
            var layer = new ParallaxLayerDef { townDensity = true, townInside = 1f, townOutside = 0f, townRange = 800f, seed = 7 };
            var sim = new ParallaxSimulation();
            sim.SetTowns(0f, float.NaN);
            List<ParallaxPlacement> first = Copies(200, 10f);
            sim.ApplyTowns(layer, first);
            sim.SetTowns(5000f, float.NaN); // the train moved on: the town is far away now
            List<ParallaxPlacement> again = Copies(200, 10f);
            sim.ApplyTowns(layer, again);
            Assert.AreEqual(first.Count, again.Count, "copies already decided don't pop out");
            for (int i = 0; i < first.Count; i++) Assert.AreEqual(first[i].CopyId, again[i].CopyId);
        }

        [Test]
        public void OffLayersAreUntouched()
        {
            var layer = new ParallaxLayerDef { townDensity = false };
            var sim = new ParallaxSimulation();
            List<ParallaxPlacement> list = Copies(50, 10f);
            sim.ApplyTowns(layer, list);
            Assert.AreEqual(50, list.Count);
        }

        [Test]
        public void TownTag_StandsAtTheStation_AndComesAndGoesAtTheEdges()
        {
            Texture2D dot = new Texture2D(60, 20);
            Sprite sprite = Sprite.Create(dot, new Rect(0, 0, 60, 20), Vector2.zero, 1f);
            var def = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
            try
            {
                foreach (ParallaxLayerMode mode in new[] { ParallaxLayerMode.Tile, ParallaxLayerMode.Scatter })
                    foreach (float parallax in new[] { 0.3f, 1f })
                    {
                        var layer = new ParallaxLayerDef { name = "Town art", mode = mode, sprite = sprite, parallax = parallax, gap = 20f, gapMax = 90f, townRange = 500f, seed = 4 };
                        layer.SetTown(true);
                        def.layers.Clear();
                        def.layers.Add(layer);
                        def.MarkChanged();
                        var sim = new ParallaxSimulation();
                        var list = new List<ParallaxPlacement>();
                        const float dock = 600f, w = 1264f, trip = 20000f, step = 25f;
                        List<float> before = null;
                        bool empty = false;
                        for (float gone = 0f; gone <= trip; gone += step)
                        {
                            sim.SetTowns(ParallaxTown.At(dock - gone), ParallaxTown.At(dock + trip - gone), dock);
                            sim.GetPlacements(def, layer, gone, gone * 0.01f, w, 230f, list);
                            empty |= list.Count == 0;
                            if (before != null)
                            {
                                foreach (ParallaxPlacement p in list)
                                {
                                    Assert.AreEqual(0f, p.Fade);
                                    if (!before.Exists(x => Mathf.Abs(x - step * parallax - p.X) < 1f)) Assert.Greater(p.X, w - step - 1f, $"{mode} x{parallax}: came up in view at {gone}");
                                }
                                foreach (float x in before)
                                    if (!list.Exists(p => Mathf.Abs(x - step * parallax - p.X) < 1f)) Assert.Less(x + 60f, step + 1f, $"{mode} x{parallax}: went away in view at {gone}");
                            }
                            before = list.ConvertAll(p => p.X);
                            if (gone > 0f && gone < trip) continue;
                            Assert.Greater(list.Count, 5, "there at the station");
                            foreach (ParallaxPlacement p in list) Assert.LessOrEqual(Mathf.Abs(p.X + 30f - dock), 501f, "not further than its size");
                            if (mode == ParallaxLayerMode.Tile) Assert.IsTrue(list.Exists(p => Mathf.Abs(p.X + 30f - dock) < 1f), "one copy in the middle of the station");
                        }
                        Assert.IsTrue(empty, "nothing out in the country");
                        sim.SetTowns(float.NaN, float.NaN);
                        sim.GetPlacements(def, layer, trip + 9000f, 0f, w, 230f, list);
                        Assert.AreEqual(0, list.Count, "no station, no town");
                        sim.Dispose();
                    }
            }
            finally
            {
                Object.DestroyImmediate(def);
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(dot);
            }
        }

        [Test]
        public void TownTag_RandomAppearancesWaitForAStation()
        {
            Texture2D dot = new Texture2D(10, 10);
            Sprite sprite = Sprite.Create(dot, new Rect(0, 0, 10, 10), Vector2.zero, 1f);
            var def = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
            var layer = new ParallaxLayerDef { name = "Kite", mode = ParallaxLayerMode.Occasional, sprite = sprite, firstDelay = 0f, intervalMin = 1f, intervalMax = 1f, moveSpeed = 50f, townRange = 500f };
            layer.SetTown(true);
            def.layers.Add(layer);
            var sim = new ParallaxSimulation();
            sim.SetTowns(-9000f, 9000f);
            for (int i = 0; i < 60; i++) sim.Advance(def, 0f, i * 0.1f, 1264f, 230f);
            Assert.AreEqual(0, sim.SpawnCount(layer), "far from any station");
            sim.SetTowns(-9000f, 1500f);
            for (int i = 60; i < 80; i++) sim.Advance(def, 0f, i * 0.1f, 1264f, 230f);
            Assert.Greater(sim.SpawnCount(layer), 0, "a station is near");
            Object.DestroyImmediate(def);
            Object.DestroyImmediate(sprite);
            Object.DestroyImmediate(dot);
        }
    }
}
