using System.Collections.Generic;
using NUnit.Framework;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Tests.EditMode
{
    /// <summary>Painted land with houses: the land stays, the groups of houses get more towards a town, and nothing changes in view.</summary>
    public class ParallaxHouseGroupTests
    {
        private const float W = 1264f, Dock = 600f, Trip = 100000f;
        private Texture2D sheet;
        private Sprite full, plain;
        private ParallaxBackgroundDef def;
        private ParallaxLayerDef layer;
        private ParallaxSimulation sim;
        private readonly List<ParallaxPlacement> list = new List<ParallaxPlacement>();

        [SetUp]
        public void SetUp()
        {
            sheet = new Texture2D(816, 96);
            full = Sprite.Create(sheet, new Rect(0, 0, 816, 48), Vector2.zero, 1f);
            plain = Sprite.Create(sheet, new Rect(0, 48, 816, 48), Vector2.zero, 1f);
            ParallaxHouseSprite set = new ParallaxHouseSprite { full = full, plain = plain };
            for (int i = 0; i < 8; i++) set.groups.Add(new Vector2Int(20 + i * 100, 40));
            def = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
            layer = new ParallaxLayerDef
            {
                name = "TownHills", mode = ParallaxLayerMode.Tile, sprite = full, parallax = 0.1f, seed = 3,
                townDensity = true, townInside = 1f, townOutside = 0.1f, townRange = 1600f, houseSprites = new List<ParallaxHouseSprite> { set },
            };
            def.layers.Add(layer);
            sim = new ParallaxSimulation();
        }

        [TearDown]
        public void TearDown()
        {
            sim.Dispose();
            Object.DestroyImmediate(def);
            Object.DestroyImmediate(full);
            Object.DestroyImmediate(plain);
            Object.DestroyImmediate(sheet);
        }

        private Dictionary<int, float> Look(float gone)
        {
            sim.SetTowns(ParallaxTown.At(Dock - gone), ParallaxTown.At(Dock + Trip - gone), Dock);
            sim.GetPlacements(def, layer, gone, 0f, 0f, W, 230f, list);
            Dictionary<int, float> houses = new Dictionary<int, float>();
            float land = 0f;
            foreach (ParallaxPlacement p in list)
            {
                if (p.Sprite == plain) land += Mathf.Min(W, p.X + p.Width) - Mathf.Max(0f, p.X);
                else
                {
                    Assert.AreEqual(40f, p.Width, 0.01f);
                    houses.Add(p.CopyId, p.X);
                }
            }
            Assert.AreEqual(W, land, 0.5f, "the land is everywhere");
            return houses;
        }

        [Test]
        public void MoreHousesTowardsATown_AFewInTheOpen_NothingChangesInView()
        {
            int station = 0, open = 0, looks = 0, arrival = 0;
            Dictionary<int, float> before = null;
            for (float gone = 0f; gone <= Trip; gone += 200f) // 20 px of the layer
            {
                Dictionary<int, float> now = Look(gone);
                if (before != null)
                {
                    foreach (KeyValuePair<int, float> h in now) if (!before.ContainsKey(h.Key)) Assert.Greater(h.Value, W - 21f, "came up in view");
                    foreach (KeyValuePair<int, float> h in before) if (!now.ContainsKey(h.Key)) Assert.Less(h.Value + 40f, 21f, "went away in view");
                }
                before = now;
                if (gone == 0f) station = now.Count;
                arrival = now.Count;
                if (gone < 40000f || gone > 60000f) continue;
                open += now.Count;
                looks++;
            }
            float inOpen = open / (float)looks;
            Assert.Greater(station, 8, "nearly all of them at the station");
            Assert.Greater(arrival, 8, "and at the next one");
            Assert.Greater(inOpen, 0.2f, "one now and then");
            Assert.Less(inOpen, 3f, "but only now and then");
        }

        [Test]
        public void WithoutThePlainLand_ItStaysAsItWas()
        {
            layer.houseSprites.Clear();
            layer.townDensity = false;
            sim.GetPlacements(def, layer, 0f, 0f, 0f, W, 230f, list);
            Assert.AreEqual(2, list.Count);
            Assert.IsNull(list[0].Sprite);
        }
    }
}
