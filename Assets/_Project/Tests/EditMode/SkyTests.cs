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
            Assert.IsTrue(sky.IsComplete, "all four shaders");
            foreach (Shader s in new[] { sky.litShader, sky.skyShader, sky.shadowShader, sky.lightMapShader }) Assert.IsFalse(ShaderUtil.ShaderHasError(s), s.name);
            GameObject strip = AssetDatabase.LoadAssetAtPath<GameObject>(WidgetPrefabAndSceneBuilder.BottomStripPrefabPath);
            Assert.IsTrue(strip.TryGetComponent(out SkyView view) && view.Def == sky);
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
