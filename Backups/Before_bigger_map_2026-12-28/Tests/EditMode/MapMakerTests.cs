using System.Collections.Generic;
using NUnit.Framework;
using TrainIdle.Data;
using TrainIdle.Game;
using UnityEngine;

namespace TrainIdle.Tests.EditMode
{
    public sealed class MapMakerTests
    {
        private readonly List<Object> made = new List<Object>();
        private readonly ReadableTextureSource src = new ReadableTextureSource();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in made) if (o != null) Object.DestroyImmediate(o);
            made.Clear();
        }

        private MapDef Map(float w = 400f, float h = 200f, float ps = 2f)
        {
            MapDef m = ScriptableObject.CreateInstance<MapDef>();
            m.size = new Vector2(w, h);
            m.pixelSize = ps;
            m.background = Color.black;
            m.palette = new List<Sprite>();
            made.Add(m);
            return m;
        }

        private Sprite Sprite2x2(Color a, Color b, Color c, Color d)
        {
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.SetPixels(new[] { a, b, c, d }); // bottom-left, bottom-right, top-left, top-right
            t.Apply();
            made.Add(t);
            Sprite s = Sprite.Create(t, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0f), 16f);
            made.Add(s);
            return s;
        }

        private static Color32 At(MapRaster r, Vector2 mapPoint)
        {
            Vector2 p = r.ToPixel(mapPoint);
            return r.Pixels[Mathf.FloorToInt(p.y) * r.Width + Mathf.FloorToInt(p.x)];
        }

        private static bool Same(Color32 a, Color b) => Mathf.Abs(a.r - b.r * 255f) < 2f && Mathf.Abs(a.g - b.g * 255f) < 2f && Mathf.Abs(a.b - b.b * 255f) < 2f;

        [Test]
        public void TravelTimeAndLengthAreExactInverses()
        {
            foreach (double d in new[] { 1d, 5d, 40d, 60d, 300d, 2000d })
            {
                double t = TravelTime.SecondsFor(d, 4d, 1.5d);
                Assert.AreEqual(d, TravelTime.DistanceFor(t, 4d, 1.5d), 1e-6, $"distance {d}");
            }
            Assert.AreEqual(30d, TravelTime.SecondsFor(TravelTime.DistanceFor(30d, 2.2d, 0.8d), 2.2d, 0.8d), 1e-6);
            Assert.AreEqual(0d, TravelTime.DistanceFor(0d, 3d, 1d));
        }

        [Test]
        public void GentleBrakingProfileStaysConsistent()
        {
            // 13 u/s top speed, accel 10, braking from top speed in 4 s (decel 3.25).
            double decel = TravelTime.Deceleration(13d, 10d, 4d);
            Assert.AreEqual(3.25d, decel, 1e-9);
            var p = new TravelProfile(500d, 13d, 10d, decel);
            Assert.AreEqual(4d, p.BrakeTime, 1e-9);
            Assert.AreEqual(1.3d, p.AccelTime, 1e-9);
            Assert.AreEqual(500d, p.PositionAt(p.TotalTime), 1e-9);
            foreach (double pos in new[] { 1d, 8d, 100d, 480d, 495d, 499.9d })
                Assert.AreEqual(pos, p.PositionAt(p.TimeAtPosition(pos)), 1e-6, $"pos {pos}");
            Assert.AreEqual(3.25d * 1d, p.SpeedAt(p.TotalTime - 1d), 1e-9, "speed 1 s before the stop");
            // Same as the old symmetric motion when braking = accelerating.
            var a = new TravelProfile(300d, 13d, 10d);
            var b = new TravelProfile(300d, 13d, 10d, 10d);
            Assert.AreEqual(a.TotalTime, b.TotalTime, 1e-12);
            // Time ↔ length still exact with braking, on long and short legs.
            foreach (double d in new[] { 3d, 20d, 500d, 6400d })
                Assert.AreEqual(d, TravelTime.DistanceFor(TravelTime.SecondsFor(d, 13d, 10d, decel), 13d, 10d, decel), 1e-6, $"d {d}");
        }

        [Test]
        public void PixelSizeSetsTheImageResolution()
        {
            MapDef m = Map(400f, 200f, 2f);
            MapRaster r = new MapRaster();
            r.Render(m, src);
            Assert.AreEqual(200, r.Width);
            Assert.AreEqual(100, r.Height);
            m.pixelSize = 4f;
            r.Render(m, src);
            Assert.AreEqual(100, r.Width);
            Assert.AreEqual(50, r.Height);
            Assert.AreEqual(new Vector2Int(100, 50), m.PixelDims);
        }

        [Test]
        public void AreasFillTheirOutlineAndKnowTheirRegion()
        {
            MapDef m = Map();
            RegionDef region = ScriptableObject.CreateInstance<RegionDef>();
            made.Add(region);
            m.areas.Add(new MapArea
            {
                name = "West", fill = Color.red, edgeWobble = 0f, smooth = false, region = region,
                points = new List<Vector2> { new Vector2(-200f, -100f), new Vector2(0f, -100f), new Vector2(0f, 100f), new Vector2(-200f, 100f) },
            });
            MapRaster r = new MapRaster();
            r.Render(m, src);
            Assert.IsTrue(Same(At(r, new Vector2(-100f, 0f)), Color.red));
            Assert.IsTrue(Same(At(r, new Vector2(100f, 0f)), Color.black));
            Vector2 px = r.ToPixel(new Vector2(-100f, 0f));
            Assert.AreEqual(0, r.AreaIndexAt((int)px.x, (int)px.y));
            Assert.AreEqual(region, m.RegionAt(new Vector2(-50f, 20f)));
            Assert.IsNull(m.RegionAt(new Vector2(50f, 20f)));
        }

        [Test]
        public void WaterGetsAShoreLine()
        {
            MapDef m = Map();
            m.areas.Add(new MapArea
            {
                kind = MapAreaKind.Water, fill = Color.blue, shore = Color.white, edgeWobble = 0f, smooth = false,
                points = new List<Vector2> { new Vector2(-50f, -50f), new Vector2(50f, -50f), new Vector2(50f, 50f), new Vector2(-50f, 50f) },
            });
            MapRaster r = new MapRaster();
            r.Render(m, src);
            Assert.IsTrue(Same(At(r, Vector2.zero), Color.blue));
            Assert.IsTrue(Same(At(r, new Vector2(51f, 0f)), Color.white), "one pixel outside the water is shore");
            Assert.IsTrue(Same(At(r, new Vector2(60f, 0f)), Color.black));
        }

        [Test]
        public void SpritesAreResampledOntoTheMapGridAndCanFlip()
        {
            MapDef m = Map(40f, 40f, 5f);
            m.spriteUnits = 10f; // a 2×2 sprite is 20×20 map units = 4×4 map pixels
            Sprite s = Sprite2x2(Color.red, Color.green, Color.blue, Color.white);
            m.props.Add(new MapProp { sprite = s, position = new Vector2(0f, -20f) });
            MapRaster r = new MapRaster();
            r.Render(m, src);
            Assert.IsTrue(Same(At(r, new Vector2(-5f, -15f)), Color.red), "bottom-left");
            Assert.IsTrue(Same(At(r, new Vector2(5f, -15f)), Color.green), "bottom-right");
            Assert.IsTrue(Same(At(r, new Vector2(-5f, -5f)), Color.blue), "top-left");
            m.props[0].flipX = true;
            r.Render(m, src);
            Assert.IsTrue(Same(At(r, new Vector2(-5f, -15f)), Color.green), "flipped");
            Assert.IsTrue(Same(At(r, new Vector2(15f, 15f)), Color.black), "outside the sprite");
        }

        [Test]
        public void LowerSpritesAreDrawnInFront()
        {
            MapDef m = Map(40f, 40f, 1f);
            m.spriteUnits = 10f;
            Sprite red = Sprite2x2(Color.red, Color.red, Color.red, Color.red);
            Sprite green = Sprite2x2(Color.green, Color.green, Color.green, Color.green);
            m.props.Add(new MapProp { sprite = red, position = new Vector2(0f, -15f) });   // front (lower)
            m.props.Add(new MapProp { sprite = green, position = new Vector2(0f, -10f) }); // behind, added later
            MapRaster r = new MapRaster();
            r.Render(m, src);
            Assert.IsTrue(Same(At(r, new Vector2(0f, -2f)), Color.red));
            m.depthSortProps = false;
            r.Render(m, src);
            Assert.IsTrue(Same(At(r, new Vector2(0f, -2f)), Color.green), "list order without depth sorting");
        }

        [Test]
        public void RiversAndNamesAreDrawn()
        {
            MapDef m = Map(200f, 100f, 1f);
            m.lines.Add(new MapLine { color = Color.cyan, widthStart = 3f, widthEnd = 3f, smooth = false, points = new List<Vector2> { new Vector2(-100f, 0f), new Vector2(100f, 0f) } });
            m.labels.Add(new MapLabel { text = "AB", position = new Vector2(0f, 30f), color = Color.yellow, shadow = Color.clear });
            MapRaster r = new MapRaster();
            r.Render(m, src);
            Assert.IsTrue(Same(At(r, new Vector2(20f, 0.5f)), Color.cyan));
            Assert.IsTrue(Same(At(r, new Vector2(20f, 10f)), Color.black));
            int yellow = 0;
            foreach (Color32 c in r.Pixels) if (Same(c, Color.yellow)) yellow++;
            Assert.Greater(yellow, 10, "label ink");
            Assert.AreEqual(new Vector2Int(11, 7), MapPixelFont.Measure("AB"));
        }

        [Test]
        public void SmoothOutlinesPassThroughTheirPoints()
        {
            List<Vector2> pts = new List<Vector2> { new Vector2(0f, 0f), new Vector2(10f, 0f), new Vector2(10f, 10f), new Vector2(0f, 10f) };
            List<Vector2> o = MapGeometry.Outline(pts, true, 8);
            Assert.AreEqual(32, o.Count);
            Assert.AreEqual(pts[1], o[8]);
            Assert.IsTrue(MapGeometry.Contains(o, new Vector2(5f, 5f)));
            Assert.IsFalse(MapGeometry.Contains(o, new Vector2(15f, 5f)));
            Assert.Greater(MapGeometry.SignedArea(pts), 0f);
        }

        [Test]
        public void PosterizeLimitsTheColours()
        {
            MapDef m = Map(20f, 20f, 1f);
            m.background = new Color(0.3f, 0.55f, 0.81f);
            m.posterize = 2;
            MapRaster r = new MapRaster();
            r.Render(m, src);
            Color32 c = r.Pixels[0];
            Assert.IsTrue(c.r == 0 || c.r == 255);
            Assert.IsTrue(c.g == 0 || c.g == 255);
            Assert.IsTrue(c.b == 0 || c.b == 255);
        }
    }
}
