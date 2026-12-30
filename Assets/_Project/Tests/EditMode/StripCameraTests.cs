using System.Collections.Generic;
using NUnit.Framework;
using TrainIdle.Data;
using TrainIdle.Game;
using TrainIdle.Game.UI;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>The view of the train strip and of the console's map: zooming, moving, and what stays where it is.</summary>
    public class StripCameraTests
    {
        private GameObject root;

        [TearDown]
        public void Drop() { if (root != null) Object.DestroyImmediate(root); }

        [Test]
        public void Zoom_KeepsTheRailsAndTheBorders()
        {
            foreach (float drop in new[] { 0f, 20f })
                foreach (float z in new[] { 1f, 1.37f, 2f, 4f })
                {
                    StripCamera c = new StripCamera(z, 996f, 29f, drop);
                    Assert.AreEqual(29f - drop, c.Y(29f), 1e-3f, "the rails stay at their height");
                    Assert.AreEqual(996f, c.X(996f), 1e-3f, "the middle stays");
                    Assert.LessOrEqual(c.X(0f), 1e-3f, "no gap on the left");
                    Assert.GreaterOrEqual(c.X(2135f), 2135f - 1e-2f, "no gap on the right");
                    Assert.LessOrEqual(c.Y(0f), 1e-3f, "no gap below");
                    Assert.GreaterOrEqual(c.Y(200f + drop), 200f - 1e-2f, "no gap above");
                }
        }

        [Test]
        public void Wheel_GoesInSmallStepsAndEndsAtTheLimits()
        {
            float z = StripCamera.Wheel(1f, 1f);
            Assert.That(z, Is.InRange(1.05f, 1.15f));
            Assert.AreEqual(1f, StripCamera.Wheel(z, -1f), 1e-4f, "one back = exactly as before");
            Assert.AreEqual(StripCamera.Closest, StripCamera.Wheel(2.9f, 4f));
            Assert.AreEqual(StripCamera.Furthest, StripCamera.Wheel(1.1f, -4f));
            Assert.Greater(StripCamera.Wheel(1f, 0.2f), 1f, "touchpads scroll in parts of a notch");
            Assert.AreEqual(1f, StripCamera.Notches(120f), 1e-4f);
            Assert.AreEqual(-1f, StripCamera.Notches(-1f), 1e-4f);
        }

        [Test]
        public void View_FindsTheTrainInWhatYouCanSee()
        {
            const float middle = 996f, length = 600f;
            foreach (float z in new[] { 1f, 2f })
            {
                StripCamera c = new StripCamera(z, middle, 29f, 0f);
                float nose = middle + length * 0.5f; // placed once
                // The map slides away: what you see reaches 420 further right. Later the train gets 160 longer.
                foreach (float longer in new[] { 0f, 160f })
                {
                    float view = c.CentreOnTrain(210f, longer);
                    float trainMiddle = c.X(nose - (length + longer) * 0.5f - view);
                    Assert.AreEqual(middle + 210f, trainMiddle, 1e-2f);
                }
            }
        }

        [Test]
        public void MapSlidingAway_LeavesTheSkysPartOfTheStripAlone()
        {
            root = new GameObject("Frame", typeof(RectTransform));
            ((RectTransform)root.transform).sizeDelta = new Vector2(2560f, 1440f);
            RectTransform strip = Child(root.transform, "Strip", Vector2.zero, Vector2.right, Vector2.zero);
            strip.offsetMin = Vector2.zero;
            strip.offsetMax = new Vector2(-425f, 200f);
            BottomStripWorldView view = strip.gameObject.AddComponent<BottomStripWorldView>();
            view.ConfigureCovered(72.5f, 215f);
            RectTransform map = Child(root.transform, "Map", Vector2.right, Vector2.right, Vector2.right);
            map.sizeDelta = new Vector2(457.5f, 337.5f);
            MapDrawer drawer = Child(root.transform, "Key", Vector2.right, Vector2.right, Vector2.right).gameObject.AddComponent<MapDrawer>();
            drawer.Configure(null, default, default, map, view, new List<RectTransform>());
            drawer.JumpTo(false);
            float width = view.RestWidth;
            Assert.AreEqual(2135f, width, 1e-2f);
            drawer.JumpTo(true);
            Assert.AreEqual(2560f, strip.rect.width, 1e-2f, "the strip fills the gap");
            Assert.AreEqual(width, view.RestWidth, 1e-2f, "sun and moon keep to the usual width");
            Assert.AreEqual(215f, view.CoveredRight, 1e-2f);
            drawer.JumpTo(false);
            Assert.AreEqual(width, view.RestWidth, 1e-2f);
        }

        private MiniMapWidgetView MakeMap(out RectTransform region)
        {
            root = new GameObject("Device", typeof(RectTransform));
            RectTransform screen = Child(root.transform, "Screen", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            screen.sizeDelta = new Vector2(380f, 225f);
            region = Child(screen, "Region", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            region.sizeDelta = new Vector2(1730f, 1060f);
            MiniMapWidgetView map = root.AddComponent<MiniMapWidgetView>();
            map.ConfigureSceneReferences(null, null, null, null, null, null, null, null, null, null, null, null, region, null, null, null, null, null, null, null, null, null, null);
            map.SetZoomState(MiniMapWidgetView.MapZoomState.Region);
            return map;
        }

        [Test]
        public void SmallMap_ZoomsBitByBitBetweenTheWorldAndClose()
        {
            MiniMapWidgetView map = MakeMap(out RectTransform region);
            Assert.AreEqual(1f, map.RegionScale, 1e-4f);
            int steps = 0;
            while (map.ZoomTarget > map.WholeScale + 0.001f && steps < 50) { float was = map.ZoomTarget; map.ZoomBy(1f / 1.25f); Assert.Greater(map.ZoomTarget, was * 0.7f, "never a big jump"); steps++; }
            Assert.That(steps, Is.InRange(4, 12));
            float before = map.RegionScale;
            map.StepView(0.016f);
            Assert.Less(map.RegionScale, before, "on its way");
            Assert.Greater(map.RegionScale, map.WholeScale + 0.2f, "but not there at once");
            for (int i = 0; i < 200; i++) map.StepView(0.016f);
            Assert.AreEqual(map.WholeScale, map.RegionScale, 1e-3f);
            Assert.AreEqual(0f, region.anchoredPosition.magnitude, 0.5f * 60f, "the world fills the screen");
            for (int i = 0; i < 50; i++) map.ZoomBy(1.25f);
            Assert.AreEqual(2f, map.ZoomTarget, 1e-3f);
        }

        [Test]
        public void SmallMap_ZoomsAtTheMouse_AndMovesWithTheHand()
        {
            MiniMapWidgetView map = MakeMap(out RectTransform region);
            Vector2 mouse = new Vector2(120f, -60f);
            Vector2 Under() => (mouse - region.anchoredPosition) / region.localScale.x;
            Vector2 spot = Under();
            map.ZoomBy(1.15f, mouse);
            map.ZoomBy(1.15f, mouse);
            for (int i = 0; i < 120; i++)
            {
                map.StepView(0.016f);
                Assert.Less((Under() - spot).magnitude, 2.5f, "what is under the mouse stays under it, frame " + i);
            }
            Assert.IsFalse(map.Following);

            Vector2 from = region.anchoredPosition;
            map.PanBy(new Vector2(30f, 10f));
            Assert.AreEqual(from.x + 30f, region.anchoredPosition.x, 0.01f);
            Assert.AreEqual(from.y + 10f, region.anchoredPosition.y, 0.01f);
            map.PanBy(new Vector2(99999f, 0f));
            Assert.AreEqual((1730f * map.RegionScale - 380f) * 0.5f, region.anchoredPosition.x, 0.5f, "never past the map's edge");

            map.FollowTrain();
            for (int i = 0; i < 300; i++) map.StepView(0.016f);
            Assert.AreEqual(0f, map.Centre.magnitude, 0.5f, "back where the train is");
        }

        private static RectTransform Child(Transform parent, string name, Vector2 min, Vector2 max, Vector2 pivot)
        {
            RectTransform rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.pivot = pivot;
            return rt;
        }

        [Test]
        public void SkyHeight_GoesFromTheStripToTheWindows_ButNotOffTheScreen()
        {
            Assert.AreEqual(200f, BottomStripWorldView.SkyTop(200f, 728f, 0, 1440f));
            Assert.AreEqual(728f, BottomStripWorldView.SkyTop(200f, 728f, 100, 1440f));
            Assert.AreEqual(464f, BottomStripWorldView.SkyTop(200f, 728f, 50, 1440f));
            Assert.AreEqual(600f, BottomStripWorldView.SkyTop(200f, 728f, 100, 600f), "a low screen");
            Assert.AreEqual(200f, BottomStripWorldView.SkyTop(200f, 728f, 100, 100f), "never less than the strip");
            WidgetSettings old = JsonUtility.FromJson<WidgetSettings>("{\"version\":3,\"sceneZoomPercent\":200}");
            old.Sanitize();
            Assert.AreEqual(-1, old.skyHeightPercent, "older settings get the game's default");
            old.skyHeightPercent = 300;
            old.Sanitize();
            Assert.AreEqual(-1, old.skyHeightPercent);
        }

        [Test]
        public void SunAndMoon_StayWhereTheyAreOnTheScreenAtAnyZoom()
        {
            SkyDef def = UnityEditor.AssetDatabase.LoadAssetAtPath<SkyDef>("Assets/_Project/Data/Sky.asset");
            const float height = 675f, horizon = 84f, rails = 29f, middle = 996f, top = height - 22f;
            foreach (float drop in new[] { 0f, 39f })
                foreach (float hour in new[] { 6.5f, 9f, 12f, 17f, 23f, 2f })
                {
                    Vector2? sun = null, moon = null;
                    foreach (float z in new[] { 1f, 1.5f, 2.2f, 3f })
                    {
                        StripCamera c = new StripCamera(z, middle, rails, drop);
                        float World(float y) => (y - c.Origin.y) / z;
                        SkyState s = SkyState.Evaluate(def, new SkyInput
                        {
                            Hour = hour, Moon = 0.5f, Weather = def.MixOf(WeatherKind.Clear), Density = 1f, Horizon = horizon,
                            View = Rect.MinMaxRect((72f - c.Origin.x) / z, World(0f), (1900f - c.Origin.x) / z, World(height)),
                            PathLow = World(horizon - drop), PathTop = World(top), PathUnit = 1f / z,
                        });
                        Vector2 a = new Vector2(c.X(s.Sun.x), c.Y(s.Sun.y)), b = new Vector2(c.X(s.Moon.x), c.Y(s.Moon.y));
                        if (sun.HasValue) { Assert.Less((a - sun.Value).magnitude, 0.1f, $"sun, {hour} h, zoom {z}"); Assert.Less((b - moon.Value).magnitude, 0.1f, $"moon, {hour} h, zoom {z}"); }
                        sun = a;
                        moon = b;
                    }
                }
        }

        [Test]
        public void LookingAround_BalloonsGoWithTheHillsTheyHangBetween()
        {
            ParallaxBackgroundDef def = ScriptableObject.CreateInstance<ParallaxBackgroundDef>();
            Texture2D dot = new Texture2D(4, 4);
            Sprite sprite = Sprite.Create(dot, new Rect(0, 0, 4, 4), Vector2.zero);
            ParallaxLayerDef Add(string name, float parallax, ParallaxLayerMode mode = ParallaxLayerMode.Tile)
            {
                ParallaxLayerDef l = new ParallaxLayerDef { name = name, parallax = parallax, mode = mode, sprite = sprite };
                def.layers.Add(l);
                return l;
            }
            try
            {
                ParallaxLayerDef sky = Add("Sky", 0f), first = Add("Clouds", 0.001f), hills = Add("Hills", 0.1f), balloons = Add("Balloons", 0.024f, ParallaxLayerMode.Occasional),
                    near = Add("Near hills", 0.25f), ground = Add("Ground", 1f);
                ground.isGround = true;
                Assert.AreEqual(0f, def.LookDepth(sky));
                Assert.AreEqual(0.001f, def.LookDepth(first), 1e-5f, "clouds behind everything stay far away");
                Assert.AreEqual(0.1f, def.LookDepth(hills), 1e-5f);
                Assert.That(def.LookDepth(balloons), Is.InRange(0.1f, 0.25f));
                Assert.AreEqual(0.25f, def.LookDepth(near), 1e-5f);
                Assert.AreEqual(1f, def.LookDepth(ground));
                balloons.lookParallax = 0.5f;
                Assert.AreEqual(0.5f, def.LookDepth(balloons), "chosen by hand");
            }
            finally
            {
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(dot);
                Object.DestroyImmediate(def);
            }
        }
    }
}
