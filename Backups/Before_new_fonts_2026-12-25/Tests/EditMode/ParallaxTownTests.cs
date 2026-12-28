using System.Collections.Generic;
using NUnit.Framework;
using TrainIdle.Data;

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
    }
}
