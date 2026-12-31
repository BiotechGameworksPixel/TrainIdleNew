using NUnit.Framework;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Tests.EditMode
{
    /// <summary>Background ▸ Lower ground: whole pixels, never negative, 0 by default.</summary>
    public class ParallaxGroundDropTests
    {
        [Test]
        public void LowerGroundIsWholePixelsAndNeverNegative()
        {
            var def = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
            try
            {
                Assert.AreEqual(0f, def.GroundDrop, "off by default");
                def.groundDrop = 24.6f;
                Assert.AreEqual(25f, def.GroundDrop);
                def.groundDrop = -10f;
                Assert.AreEqual(0f, def.GroundDrop);
            }
            finally { Object.DestroyImmediate(def); }
        }

        [Test]
        public void StretchSkyFillsTheTallerViewAfterLowering()
        {
            var def = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
            var tex = new Texture2D(4, 4);
            try
            {
                var sky = new ParallaxLayerDef { name = "Sky", mode = ParallaxLayerMode.Stretch, y = 0f,
                    sprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), Vector2.zero) };
                def.layers.Add(sky);
                def.groundDrop = 30f;
                var list = new System.Collections.Generic.List<ParallaxPlacement>();
                def.GetPlacements(sky, 0f, 0f, 0f, 1264f, 230f + def.GroundDrop, list);
                Assert.AreEqual(1, list.Count);
                Assert.AreEqual(260f, list[0].Height, 0.01f, "sky reaches the strip top after the scene moves down 30");
            }
            finally { Object.DestroyImmediate(def); Object.DestroyImmediate(tex); }
        }
    }
}
