using System;
using System.Collections.Generic;
using NUnit.Framework;
using TrainIdle.Data;
using TrainIdle.EditorTools;
using TrainIdle.Game;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>Day and night, the moon and the weather: the clock, the changes, the colours and what each layer is.</summary>
    public class SkyTests
    {
        private SkyDef def;
        private static readonly DateTime Noon = new DateTime(2026, 7, 1, 12, 0, 0, DateTimeKind.Utc);

        [SetUp]
        public void Make()
        {
            def = ScriptableObject.CreateInstance<SkyDef>();
            SkyContent.FillDefaults(def);
        }

        [TearDown]
        public void Drop() => UnityEngine.Object.DestroyImmediate(def);

        [Test]
        public void Day_RunsThroughAllHoursInOrder()
        {
            float before = -0.001f;
            int golden = 0, night = 0;
            for (int i = 0; i < 1000; i++)
            {
                float h = SkyClock.HourAt(def, 5 + i / 1000.0);
                Assert.Greater(h, before, "time never stands still or jumps back");
                Assert.Less(h - before, 0.1f, "and never jumps ahead");
                before = h;
                if (h > SkyDef.EveningAt && h < SkyDef.NightAt) golden++;
                if (h < SkyDef.DawnAt || h > SkyDef.NightAt) night++;
            }
            Assert.Greater(before, 23.9f);
            Assert.AreEqual(280, golden, 3, "the evening gets its share");
            Assert.AreEqual(240, night, 3);
        }

        [Test]
        public void Moon_StaysTheSameFromDuskToDawn_AndGoesThroughAllPhases()
        {
            List<string> seen = new List<string>();
            for (int day = 0; day < def.nightsPerMoon; day++)
            {
                float dusk = SkyClock.MoonAt(def, day + 0.9), dawn = SkyClock.MoonAt(def, day + 1.05);
                Assert.AreEqual(dusk, dawn, 1e-5f, "one night, one moon");
                string name = SkyClock.MoonName(dusk);
                if (!seen.Contains(name)) seen.Add(name);
            }
            Assert.AreEqual(8, seen.Count);
            Assert.AreEqual("Full moon", SkyClock.MoonName(0.5f));
        }

        [Test]
        public void RealMoon_KnowsAFullMoon()
        {
            // Full moon of 21 January 2000 (04:40 UTC), new moon of 12 August 2026 (17:36 UTC, a solar eclipse).
            Assert.AreEqual(0.5f, SkyClock.RealMoon(new DateTime(2000, 1, 21, 4, 40, 0, DateTimeKind.Utc)), 0.03f);
            float p = SkyClock.RealMoon(new DateTime(2026, 8, 12, 17, 36, 0, DateTimeKind.Utc));
            Assert.Less(Mathf.Min(p, 1f - p), 0.03f);
        }

        [Test]
        public void Weather_IsTheSameForTheSameMoment_AndChangesSmoothly()
        {
            float Hour(DateTime t) => SkyClock.HourAt(def, SkyClock.Days(t, 30f));
            WeatherMix last = SkyClock.WeatherAt(def, Biome.Temperate, Noon, Hour, out _);
            List<WeatherKind> kinds = new List<WeatherKind>();
            for (int s = 1; s < 60 * 60 * 24; s++)
            {
                DateTime t = Noon.AddSeconds(s);
                WeatherMix m = SkyClock.WeatherAt(def, Biome.Temperate, t, Hour, out WeatherKind kind);
                if (s % 997 == 0) Assert.AreEqual(m.rain, SkyClock.WeatherAt(def, Biome.Temperate, t, Hour, out _).rain, "no dice at runtime");
                Assert.Less(Mathf.Abs(m.rain - last.rain) + Mathf.Abs(m.cover - last.cover) + Mathf.Abs(m.wind - last.wind) + Mathf.Abs(m.snow - last.snow), 0.25f, "no jumps");
                last = m;
                if (!kinds.Contains(kind)) kinds.Add(kind);
            }
            CollectionAssert.DoesNotContain(kinds, WeatherKind.Snow, "no snow in July");
            CollectionAssert.Contains(kinds, WeatherKind.Rain);
            Assert.GreaterOrEqual(kinds.Count, 6, "a day of play shows nearly everything");
        }

        [Test]
        public void Weather_ComesAsOftenAsItsChance_AndSnowsInWinter()
        {
            int snow = 0, clear = 0;
            const int n = 4000;
            for (int i = 0; i < n; i++)
            {
                WeatherKind k = SkyClock.KindOf(def, Biome.Cold, i, 12f, 7);
                if (k == WeatherKind.Snow) snow++;
                if (SkyClock.KindOf(def, Biome.Hot, i, 12f, 1) == WeatherKind.Snow) Assert.Fail("snow in the desert");
                if (SkyClock.KindOf(def, Biome.Temperate, i, 12f, 6) == WeatherKind.Clear) clear++;
            }
            Assert.AreEqual(0.30f, snow / (float)n, 0.06f, "cold land has snow all year");
            Assert.AreEqual(0.36f, clear / (float)n, 0.06f);
        }

        [Test]
        public void Rain_WaitsForTheClouds()
        {
            WeatherMix a = def.MixOf(WeatherKind.Clear), b = def.MixOf(WeatherKind.Rain);
            Assert.AreEqual(0f, WeatherMix.Change(a, b, 0.35f).rain, 1e-4f);
            Assert.Greater(WeatherMix.Change(a, b, 0.35f).cover, 0.4f);
            Assert.Less(WeatherMix.Change(b, a, 0.55f).rain, 0.02f, "and stops before the sky opens");
            Assert.Greater(WeatherMix.Change(b, a, 0.55f).cover, 0.5f);
        }

        [Test]
        public void Ground_GetsWetAndDry_WhiteAndGreen_AndARainbowFollowsTheRain()
        {
            SkyGround g = new SkyGround();
            for (int i = 0; i < 120; i++) g.Step(def, def.MixOf(WeatherKind.Rain), 1f, 1f);
            Assert.AreEqual(1f, g.Wet, 0.05f);
            Assert.AreEqual(0f, g.Rainbow, 1e-4f, "not while it pours");
            for (int i = 0; i < 40; i++) g.Step(def, def.MixOf(WeatherKind.Clear), 1f, 1f);
            Assert.AreEqual(1f, g.Rainbow, 1e-3f);
            for (int i = 0; i < 400; i++) g.Step(def, def.MixOf(WeatherKind.Clear), 1f, 1f);
            Assert.AreEqual(0f, g.Wet, 1e-3f);
            Assert.AreEqual(0f, g.Rainbow, 1e-3f);
            for (int i = 0; i < 300; i++) g.Step(def, def.MixOf(WeatherKind.Snow), 1f, 1f);
            Assert.Greater(g.White, 0.9f);
            for (int i = 0; i < 400; i++) g.Step(def, def.MixOf(WeatherKind.Clear), 1f, 1f);
            Assert.AreEqual(0f, g.White, 1e-3f);
        }

        [Test]
        public void Light_IsSaneAtEveryHourInEveryWeather()
        {
            void Check(string what, Vector4 v, float high)
            {
                for (int i = 0; i < 4; i++) Assert.IsTrue(v[i] >= -0.001f && v[i] <= high, $"{what}: {v}");
            }
            foreach (WeatherKind k in Enum.GetValues(typeof(WeatherKind)))
                for (float h = 0f; h < 24f; h += 0.25f)
                {
                    SkyState s = SkyState.Evaluate(def, new SkyInput { Hour = h, Moon = 0.5f, Weather = def.MixOf(k), View = new Rect(200f, 0f, 780f, 153f), Horizon = 84f, Density = 1.5f, Green = 1f });
                    string at = $"{k} {h}";
                    Check(at + " top", s.SkyTop, 1.01f);
                    Check(at + " low", s.SkyLow, 1.01f);
                    Check(at + " shade", s.Ambient, 1.2f);
                    Check(at + " haze", s.Haze, 1.2f);
                    Assert.IsTrue(s.Ambient.x + s.Ambient.y + s.Ambient.z > 0.4f, "never too dark to see: " + at);
                    Assert.IsTrue(Mathf.Abs(s.Shadow.x) <= 1.51f && s.Shadow.y <= 0.47f, "shadows stay short: " + at);
                }
        }

        [Test]
        public void Light_NeverFlickers_BetweenTwoMoments()
        {
            SkyState last = default;
            for (float h = 0f; h < 24f; h += 0.02f)
            {
                SkyState s = SkyState.Evaluate(def, new SkyInput { Hour = h, Moon = 0.5f, Weather = def.MixOf(WeatherKind.Clear), View = new Rect(0f, 0f, 780f, 153f), Horizon = 84f });
                if (h > 0f)
                {
                    Assert.Less((s.SkyMid - last.SkyMid).magnitude, 0.05f, $"sky at {h}");
                    Assert.Less((s.Key - last.Key).magnitude, 0.06f, $"light at {h}");
                    Assert.Less((s.Ambient - last.Ambient).magnitude, 0.05f, $"shade at {h}");
                }
                last = s;
            }
        }

        [Test]
        public void Layers_OfTheGamesBackground_AreRecognised()
        {
            ParallaxBackgroundDef mellow = null;
            foreach (string guid in AssetDatabase.FindAssets("t:ParallaxBackgroundDef"))
            {
                ParallaxBackgroundDef d = AssetDatabase.LoadAssetAtPath<ParallaxBackgroundDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (d != null && d.name.IndexOf("Mellow", StringComparison.OrdinalIgnoreCase) >= 0) mellow = d;
            }
            if (mellow == null) Assert.Ignore("no MellowForest in the project");
            int sky = 0, clouds = 0, sways = 0, shadows = 0;
            foreach (ParallaxLayerDef l in mellow.layers)
            {
                if (l == null) continue;
                ParallaxLightKind k = SkyLayers.KindOf(l);
                if (k == ParallaxLightKind.Sky) sky++;
                if (k == ParallaxLightKind.Cloud) clouds++;
                if (SkyLayers.SwayOf(l) > 0f) sways++;
                if (SkyLayers.ThrowsShadow(l)) shadows++;
                Assert.IsFalse(l.isGround && SkyLayers.ThrowsShadow(l), "the ground throws no shadow: " + l.name);
            }
            Assert.AreEqual(1, sky, "one painted sky");
            Assert.GreaterOrEqual(clouds, 1);
            Assert.GreaterOrEqual(sways, 1, "trees bend");
            Assert.GreaterOrEqual(shadows, 1, "things near the track throw shadows");
            Assert.That(SkyLayers.HorizonOf(mellow), Is.InRange(40f, 140f));
        }

        [Test]
        public void Project_HasTheSkyOnTheStrip()
        {
            SkyDef sky = AssetDatabase.LoadAssetAtPath<SkyDef>(SkyContent.SkyPath);
            Assert.IsNotNull(sky, "TrainIdle > Setup > Ensure Sky And Weather");
            Assert.IsTrue(sky.IsComplete, "all shaders");
            Assert.IsTrue(sky.glowShader != null && sky.glowMapShader != null, "window glow");
            foreach (Shader s in new[] { sky.litShader, sky.skyShader, sky.shadowShader, sky.lightMapShader, sky.glowShader, sky.glowMapShader }) Assert.IsFalse(ShaderUtil.ShaderHasError(s), s.name);
            GameObject strip = AssetDatabase.LoadAssetAtPath<GameObject>(WidgetPrefabAndSceneBuilder.BottomStripPrefabPath);
            Assert.IsTrue(strip.TryGetComponent(out SkyView view) && view.Def == sky);
        }

        private static Color[] Read(RenderTexture t)
        {
            RenderTexture was = RenderTexture.active;
            RenderTexture.active = t;
            Texture2D copy = new Texture2D(t.width, t.height, TextureFormat.RGBAFloat, false, true);
            copy.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0);
            RenderTexture.active = was;
            Color[] px = copy.GetPixels();
            UnityEngine.Object.DestroyImmediate(copy);
            return px;
        }

        [Test]
        public void WindowGlow_FollowsTheGlassNamedForAPicture()
        {
            SkyDef sky = AssetDatabase.LoadAssetAtPath<SkyDef>(SkyContent.SkyPath);
            Assert.Greater(sky.windowGlass.Count, 0);
            foreach (WindowGlass named in sky.windowGlass)
            {
                Assert.IsNotNull(named.picture);
                Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GetAssetPath(named.picture));
                Texture2D file = new Texture2D(2, 2);
                try
                {
                    file.LoadImage(System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(named.picture)));
                    Assert.IsNotNull(SkyGlowMaps.For(s, sky.glowShader, sky.glowMapShader, sky.GlassOf(s.texture)));
                    RenderTexture map = SkyGlowMaps.MapOf(s);
                    Color[] px = Read(map);
                    int panes = 0;
                    for (int y = 0; y < (int)s.rect.height; y++)
                        for (int x = 0; x < (int)s.rect.width; x++)
                        {
                            Color c = file.GetPixel((int)s.rect.x + x, (int)s.rect.y + y);
                            bool glass = c.a > 0.5f && Mathf.Abs(c.r - named.glass.r) < 0.02f && Mathf.Abs(c.g - named.glass.g) < 0.02f && Mathf.Abs(c.b - named.glass.b) < 0.02f;
                            if (glass) panes++;
                            Assert.AreEqual(glass, px[(y + SkyGlowMaps.Margin) * map.width + x + SkyGlowMaps.Margin].b > 0.5f, $"{s.name} at {x}, {y}");
                        }
                    Assert.Greater(panes, 0, s.name + " has nothing in the named colour");
                }
                finally
                {
                    SkyGlowMaps.Clear();
                    UnityEngine.Object.DestroyImmediate(file);
                }
            }
        }

        [Test]
        public void Windows_AreFoundWithTheirPanes_AndKeptApart()
        {
            SkyDef sky = AssetDatabase.LoadAssetAtPath<SkyDef>(SkyContent.SkyPath);
            Assert.IsNotNull(sky.windowMapShader, "Sky.asset needs the window map shader");
            Color32 wall = new Color32(120, 40, 40, 255), glass = new Color32(108, 156, 192, 255);
            Texture2D t = new Texture2D(64, 32, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            // The sprite starts at 4, 2 on its sheet. One window of two panes with 2 px of frame, then 3 px of wall, then another.
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 64; x++)
                {
                    bool high = y >= 10 && y < 20, pane = (x >= 14 && x < 19) || (x >= 21 && x < 26) || (x >= 29 && x < 37);
                    t.SetPixel(x, y, high && pane ? glass : wall);
                }
            t.Apply();
            Sprite s = Sprite.Create(t, new Rect(4, 2, 50, 28), new Vector2(0.5f, 0.5f), 1f);
            try
            {
                Color[] px = Read((RenderTexture)SkyWindowMaps.For(s, sky.glowMapShader, sky.windowMapShader));
                Vector4 At(int x, int y) { Color c = px[y * 64 + x]; return new Vector4(Mathf.Round(c.r * 255f), Mathf.Round(c.g * 255f), Mathf.Round(c.b * 255f), Mathf.Round(c.a * 255f)); }
                Assert.AreEqual(new Vector4(1, 1, 12, 10), At(14, 10), "both panes are one window");
                Assert.AreEqual(new Vector4(12, 10, 1, 1), At(25, 19), "seen from its other corner");
                Assert.AreEqual(new Vector4(1, 1, 8, 10), At(29, 10), "the next window is its own");
                Assert.AreEqual(Vector4.zero, At(19, 12), "the frame is not glass");
                Assert.AreEqual(Vector4.zero, At(5, 5), "the wall is not glass");
            }
            finally
            {
                SkyWindowMaps.Clear();
                UnityEngine.Object.DestroyImmediate(s);
                UnityEngine.Object.DestroyImmediate(t);
            }
        }

        [Test]
        public void YellowWindows_AreLamplight_NotCreamWallsOrGoldRoofs()
        {
            SkyDef sky = AssetDatabase.LoadAssetAtPath<SkyDef>(SkyContent.SkyPath);
            // Plaster of the example kit as painted and in its warmest tints, the parlor cars' gold roof, then lamplight, the darkest and palest tints last.
            Color32[] paint =
            {
                new Color32(223, 197, 155, 255), new Color32(223, 177, 121, 255), new Color32(223, 165, 124, 255), new Color32(204, 170, 82, 255),
                new Color32(255, 217, 140, 255), new Color32(243, 183, 95, 255), new Color32(209, 168, 90, 255), new Color32(224, 204, 112, 255),
            };
            for (int i = 0; i < paint.Length; i++)
            {
                Texture2D t = new Texture2D(24, 24, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                for (int y = 0; y < 24; y++)
                    for (int x = 0; x < 24; x++)
                        t.SetPixel(x, y, x >= 7 && x < 17 && y >= 7 && y < 17 ? paint[i] : new Color32(120, 40, 40, 255));
                t.Apply();
                Sprite s = Sprite.Create(t, new Rect(0, 0, 24, 24), new Vector2(0.5f, 0.5f), 1f);
                try
                {
                    Color[] px = Read((RenderTexture)SkyWindowMaps.For(s, sky.glowMapShader, sky.windowMapShader));
                    Assert.AreEqual(i >= 4, px[12 * 24 + 12].r > 0f, $"{paint[i]}");
                }
                finally
                {
                    SkyWindowMaps.Clear();
                    UnityEngine.Object.DestroyImmediate(s);
                    UnityEngine.Object.DestroyImmediate(t);
                }
            }
        }

        [Test]
        public void WindowGlow_ComesFromBlueGlassOnly()
        {
            SkyDef sky = AssetDatabase.LoadAssetAtPath<SkyDef>(SkyContent.SkyPath);
            Color32 wall = new Color32(120, 40, 40, 255), frame = new Color32(40, 40, 60, 255), glass = new Color32(108, 156, 192, 255), shine = new Color32(201, 232, 239, 255);
            float[] close = new float[2], mark = new float[2];
            for (int n = 0; n < 2; n++)
            {
                Texture2D t = new Texture2D(40, 30, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                for (int y = 0; y < 30; y++)
                    for (int x = 0; x < 40; x++)
                    {
                        bool f = x >= 14 && x < 26 && y >= 9 && y < 21, g = x >= 15 && x < 25 && y >= 10 && y < 20;
                        t.SetPixel(x, y, n == 1 && g ? (x == y ? shine : glass) : n == 1 && f ? frame : wall);
                    }
                t.Apply();
                Sprite s = Sprite.Create(t, new Rect(0, 0, 40, 30), new Vector2(0.5f, 0.5f), 1f);
                try
                {
                    Assert.IsNotNull(SkyGlowMaps.For(s, sky.glowShader, sky.glowMapShader));
                    RenderTexture map = SkyGlowMaps.MapOf(s);
                    Color[] px = Read(map);
                    Color At(int x, int y) => px[(y + SkyGlowMaps.Margin) * map.width + x + SkyGlowMaps.Margin];
                    close[n] = At(12, 15).r;
                    mark[n] = At(16, 16).b;
                    if (n == 1)
                    {
                        Assert.Greater(At(12, 15).r, At(4, 15).r, "brightest next to the window");
                        Assert.Greater(At(-4, 15).g, 0.005f, "a soft shine past the wall");
                        Assert.Less(At(12, 15).b, 0.01f, "the wall is not glass");
                    }
                }
                finally
                {
                    SkyGlowMaps.Clear();
                    UnityEngine.Object.DestroyImmediate(s);
                    UnityEngine.Object.DestroyImmediate(t);
                }
            }
            Assert.AreEqual(0f, close[0], 1e-4f, "a red wall without glass");
            Assert.Greater(close[1], 0.05f);
            Assert.Greater(mark[1], 0.99f, "the painted reflection belongs to the glass");
        }

        [Test]
        public void Weather_PassesWithTheGround()
        {
            // Far less than a drop's width of the pattern may change when the world moves on and the picture with it.
            SkyDef sky = AssetDatabase.LoadAssetAtPath<SkyDef>(SkyContent.SkyPath);
            Material m = new Material(sky.skyShader);
            GameObject go = new GameObject("quad", typeof(RectTransform));
            try
            {
                m.DisableKeyword("_PART_SKY");
                m.EnableKeyword("_PART_NEAR");
                m.SetFloat("_RailY", 500f); // splashes all over: they lie on the ground
                SkyQuad quad = go.AddComponent<SkyQuad>();
                SkyNoise.Apply();
                Color[] Paint(float world)
                {
                    SkyInput i = new SkyInput { Hour = 12f, Moon = 0.5f, Density = 1f, View = new Rect(0, 0, 200, 100), Horizon = 60f, Time = 10f, World = world, RainPast = world };
                    i.Weather.rain = 1f;
                    i.Weather.cover = 1f;
                    SkyState.Evaluate(sky, i).Apply();
                    quad.Paint(m, new Rect(0, 0, 200, 100), 1f, 0f);
                    return Read(quad.Picture);
                }
                Color[] a = Paint(0f), b = Paint(20f);
                int same = 0, other = 0, still = 0;
                for (int y = 0; y < 100; y++)
                    for (int x = 0; x < 180; x++)
                    {
                        if (a[y * 200 + x + 20].a < 0.7f) continue; // a splash, 20 px further on
                        if (b[y * 200 + x].a > 0.6f) same++; else other++;
                        if (b[y * 200 + x + 20].a > 0.6f) still++;
                    }
                Assert.Greater(same, 20);
                Assert.Greater(same, other * 5, "splashes stay on their spot of ground");
                Assert.Less(still, same / 2, "and not on their spot of the screen");
                Assert.AreEqual(200, quad.Picture.width, "one texel per art pixel");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                UnityEngine.Object.DestroyImmediate(m);
            }
        }

        [Test]
        public void Clock_KnowsWhenTheNextWeatherComes()
        {
            for (int i = 0; i < 50; i++)
            {
                DateTime t = Noon.AddSeconds(i * 137);
                double wait = SkyClock.UntilNext(def, t);
                Assert.That(wait, Is.InRange(0.0, def.weatherMinutes));
                Assert.AreEqual(def.weatherMinutes, SkyClock.UntilNext(def, t.AddMinutes(wait + 0.001)), 0.01, "then a full spell again");
            }
        }

        [Test]
        public void TestSwitches_AreAllForgotten()
        {
            try
            {
                SkyTest.Hour = 5f; SkyTest.Weather = WeatherKind.Storm; SkyTest.Mix = new WeatherMix { rain = 1f }; SkyTest.Climate = Biome.Cold; SkyTest.Ahead = 30d;
                SkyTest.Off = SkyTest.NoCloudShadows = SkyTest.NoGroundShadows = SkyTest.Lightning = true;
                SkyTest.FollowSky();
                Assert.AreEqual(30d, SkyTest.Ahead, "skipping ahead keeps the place in time");
                Assert.AreEqual(Biome.Cold, SkyTest.Climate);
                Assert.IsNull(SkyTest.Weather);
                Assert.IsFalse(SkyTest.Off);
                SkyTest.FollowTheClock();
                Assert.IsFalse(SkyTest.Any);
            }
            finally { SkyTest.AsPainted(); }
        }

        [Test]
        public void Backgrounds_KeepTheirPaintedColours()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:ParallaxBackgroundDef", new[] { "Assets/_Project/Data" }))
            {
                ParallaxBackgroundDef d = AssetDatabase.LoadAssetAtPath<ParallaxBackgroundDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (d.name.Contains("Mellow") || d.name.Contains("Autumn")) Assert.AreEqual(0f, d.greenAtNoon, d.name + " is an autumn land");
            }
            SkyState s = SkyState.Evaluate(def, new SkyInput { Hour = 12f, Weather = def.MixOf(WeatherKind.Clear), View = new Rect(0f, 0f, 780f, 153f), Horizon = 84f, Density = 1f });
            Assert.AreEqual(0f, s.SkyTop.w, "no green without asking for it");
        }

        [Test]
        public void BlueBalloonsAreNotWindows()
        {
            ParallaxLayerDef balloons = new ParallaxLayerDef { mode = ParallaxLayerMode.Occasional };
            Assert.AreEqual(ParallaxLightKind.Thing, SkyLayers.KindOf(balloons));
            Assert.IsFalse(SkyLayers.HasWindows(balloons), "their paint doesn't light up at night");
            balloons.light = ParallaxLightKind.Thing;
            Assert.IsTrue(SkyLayers.HasWindows(balloons), "chosen by hand: an airship");
            Assert.IsTrue(SkyLayers.HasWindows(new ParallaxLayerDef { mode = ParallaxLayerMode.Scatter }), "houses keep their windows");
        }

        [Test]
        public void Density_ThinsTheRain_NotTheClouds()
        {
            SkyInput i = new SkyInput { Hour = 12f, Weather = def.MixOf(WeatherKind.Rain), View = new Rect(0f, 0f, 780f, 153f), Horizon = 84f, Density = 1f };
            SkyState full = SkyState.Evaluate(def, i);
            i.Density = 0.5f;
            SkyState half = SkyState.Evaluate(def, i);
            Assert.AreEqual(full.Weather.x * 0.5f, half.Weather.x, 1e-4f);
            Assert.AreEqual(full.CloudLit.w, half.CloudLit.w, 1e-4f);
            Assert.AreEqual(full.Ambient, half.Ambient);
        }

        [Test]
        public void Settings_KeepOldFilesWorking()
        {
            WidgetSettings s = JsonUtility.FromJson<WidgetSettings>("{\"version\":3}");
            s.Sanitize();
            Assert.AreEqual(DayCycle.Moving, s.dayCycle);
            Assert.AreEqual(WeatherLevel.All, s.weather);
            Assert.AreEqual(30, s.dayMinutes);
            Assert.AreEqual(100, s.weatherDensity);
            s.dayMinutes = 0;
            s.dayCycle = (DayCycle)99;
            s.Sanitize();
            Assert.GreaterOrEqual(s.dayMinutes, 1);
            Assert.AreEqual(DayCycle.Moving, s.dayCycle);
        }
    }
}
