using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>Everything the sky's shaders need to know, worked out for one moment.</summary>
    public struct SkyInput
    {
        public float Hour, Moon;
        public WeatherMix Weather;
        public float Wet, White, Rainbow;
        /// <summary>0-1: how bright the flash is, the bolt, where it is (0-1 across) and its shape.</summary>
        public float Flash, Bolt, BoltAt, BoltShape;
        public float Aurora;
        /// <summary>How far the land turns green at noon, and how much of the rain, snow and leaves is drawn (1 = as set).</summary>
        public float Green, Density;
        /// <summary>The part of the world that shows (px, y from the bottom of the world) and where the land ends and the sky begins.</summary>
        public Rect View;
        public float Horizon;
        /// <summary>
        /// The way of sun and moon: where it starts and how high it goes (px), and how many px one step on the screen is. They
        /// hang on the screen, not in the landscape, so zooming doesn't move them. PathUnit 0 = from Horizon to the top of View.
        /// </summary>
        public float PathLow, PathTop, PathUnit;
        /// <summary>Seconds, how far wind / rain / snow / air came (px), and how much falling things lean because the train drives.</summary>
        public float Time, WindTravel, RainTravel, SnowTravel, AirTravel, Lean;
        /// <summary>How far the ground came past the picture (px; driving and looking around), and the part of it that the rain's slant doesn't show.</summary>
        public float World, RainPast;
    }

    public struct SkyState
    {
        /// <summary>How fast rain falls (px a second) and how far it moves with the land at that speed; nearer sheets do both faster.</summary>
        public const float RainFall = 190f, RainDepth = 0.87f;

        public Vector4 World;
        public Vector4 Time, View, Sun, Moon, LightDir, Key, Ambient, Haze, SkyTop, SkyMid, SkyLow, Glow, CloudLit, CloudDark, Weather, Ground, Air, Bolt;
        /// <summary>Shadows on the ground: x how far they lean per px of height, y how long per px of height, z how dark.</summary>
        public Vector4 Shadow;
        public Color ShadowColor;
        /// <summary>Light on small things that are only tinted (steam).</summary>
        public Color Tint;
        public float Night;
        /// <summary>0 at the horizon .. 1 at noon.</summary>
        public float SunUp;

        private static readonly int
            IdTime = Shader.PropertyToID("_TITime"), IdView = Shader.PropertyToID("_TIView"), IdSun = Shader.PropertyToID("_TISun"), IdMoon = Shader.PropertyToID("_TIMoon"),
            IdDir = Shader.PropertyToID("_TILightDir"), IdKey = Shader.PropertyToID("_TIKey"), IdAmbient = Shader.PropertyToID("_TIAmbient"), IdHaze = Shader.PropertyToID("_TIHaze"),
            IdTop = Shader.PropertyToID("_TISkyTop"), IdMid = Shader.PropertyToID("_TISkyMid"), IdLow = Shader.PropertyToID("_TISkyLow"), IdGlow = Shader.PropertyToID("_TIGlow"),
            IdLit = Shader.PropertyToID("_TICloudLit"), IdDark = Shader.PropertyToID("_TICloudDark"), IdWeather = Shader.PropertyToID("_TIWeather"), IdGround = Shader.PropertyToID("_TIGround"),
            IdAir = Shader.PropertyToID("_TIAir"), IdBolt = Shader.PropertyToID("_TIBolt"), IdWorld = Shader.PropertyToID("_TIWorld"), IdShadow = Shader.PropertyToID("_TIShadow"), IdShadowColor = Shader.PropertyToID("_TIShadowColor");

        public void Apply()
        {
            Shader.SetGlobalVector(IdTime, Time); Shader.SetGlobalVector(IdView, View); Shader.SetGlobalVector(IdSun, Sun); Shader.SetGlobalVector(IdMoon, Moon);
            Shader.SetGlobalVector(IdDir, LightDir); Shader.SetGlobalVector(IdKey, Key); Shader.SetGlobalVector(IdAmbient, Ambient); Shader.SetGlobalVector(IdHaze, Haze);
            Shader.SetGlobalVector(IdTop, SkyTop); Shader.SetGlobalVector(IdMid, SkyMid); Shader.SetGlobalVector(IdLow, SkyLow); Shader.SetGlobalVector(IdGlow, Glow);
            Shader.SetGlobalVector(IdLit, CloudLit); Shader.SetGlobalVector(IdDark, CloudDark); Shader.SetGlobalVector(IdWeather, Weather); Shader.SetGlobalVector(IdGround, Ground);
            Shader.SetGlobalVector(IdAir, Air); Shader.SetGlobalVector(IdBolt, Bolt); Shader.SetGlobalVector(IdWorld, World); Shader.SetGlobalVector(IdShadow, Shadow);
            Shader.SetGlobalVector(IdShadowColor, new Vector4(ShadowColor.r, ShadowColor.g, ShadowColor.b, ShadowColor.a)); // as sRGB numbers, like all of these
        }

        private static float Smooth(float a, float b, float x)
        {
            x = Mathf.Clamp01((x - a) / (b - a));
            return x * x * (3f - 2f * x);
        }

        private static Vector4 V(Color c, float w) => new Vector4(c.r, c.g, c.b, w);

        public static SkyState Evaluate(SkyDef def, SkyInput i)
        {
            SkyKey k = def.At(i.Hour);
            WeatherMix w = i.Weather;
            Rect v = i.View;
            float cover = Mathf.Clamp01(w.cover), rain2 = w.rain * w.rain, night = k.night;

            // Sun: up on the left, highest at noon, down on the right.
            float day = Mathf.Max(0.1f, def.sunset - def.sunrise), u = (i.Hour - def.sunrise) / day;
            float up = Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Clamp01(u)));
            bool own = i.PathUnit > 0f;
            float unit = own ? i.PathUnit : 1f, low0 = own ? i.PathLow : i.Horizon, skyHeight = Mathf.Max(20f * unit, (own ? i.PathTop : v.yMax) - low0);
            float sunX = v.x + v.width * (0.13f + 0.74f * u), sunY = low0 - 3f * unit + Mathf.Sin(Mathf.PI * u) * (skyHeight - 7f * unit);
            float sunSeen = u > -0.03f && u < 1.03f ? 1f : 0f;

            // Moon: the same way through the night.
            float nightLength = Mathf.Max(0.1f, def.moonset + 24f - def.moonrise), late = i.Hour < 12f ? i.Hour + 24f : i.Hour, m = (late - def.moonrise) / nightLength;
            float moonSeen = Smooth(-0.02f, 0.06f, m) * (1f - Smooth(0.94f, 1.02f, m));
            float moonX = v.x + v.width * (0.12f + 0.76f * m), moonY = low0 - 6f * unit + Mathf.Sin(Mathf.PI * Mathf.Clamp01(m)) * (skyHeight - 19f * unit);
            float full = 0.5f - 0.5f * Mathf.Cos(i.Moon * 2f * Mathf.PI);
            float byMoon = Smooth(0.45f, 0.75f, night); // the light changes hands at dusk and dawn

            // Clouds take the colour out of the light, rain clouds most of it.
            float wetGloom = w.rain * cover, mix = Mathf.Min(1f, cover * (0.86f + 0.12f * w.rain)), gloom = 1f - 0.6f * night;
            float dim = 1f - 0.24f * cover - 0.34f * cover * rain2 * gloom;
            Color Grey(Color c, float bright)
            {
                float l = (c.r * 0.299f + c.g * 0.587f + c.b * 0.114f) * bright;
                return new Color(l * (0.95f - 0.10f * wetGloom - 0.10f * night), l * (1f - 0.04f * wetGloom), l * (1.07f + 0.06f * wetGloom + 0.22f * night)); // nights stay blue
            }
            Color top = Color.LerpUnclamped(k.top, Grey(Color.LerpUnclamped(k.top, k.horizon, 0.55f), dim), mix);
            Color mid = Color.LerpUnclamped(k.middle, Grey(Color.LerpUnclamped(k.middle, k.horizon, 0.5f), dim * 1.02f), mix);
            Color low = Color.LerpUnclamped(k.horizon, Grey(k.horizon, dim * 1.05f), mix * 0.92f);
            Color haze = Color.LerpUnclamped(k.haze, Grey(k.haze, dim * 1.05f), mix);
            Color cloudLight = Color.LerpUnclamped(k.cloudLight, Grey(k.cloudLight, 1f - 0.24f * cover - 0.26f * cover * rain2), mix);
            Color cloudShade = Color.LerpUnclamped(k.cloudShade, Grey(k.cloudShade, 1f - 0.38f * cover - 0.22f * cover * rain2), mix);
            Color shade = Color.LerpUnclamped(k.shade, Grey(k.shade, 1.10f - 0.34f * rain2 * gloom), mix * 0.95f);
            shade *= 1f - 0.06f * i.White;
            float light = k.lightStrength * Mathf.Lerp(1f, 0.25f + 1.25f * full, byMoon) * (1f - 0.86f * cover);

            SkyState s = default;
            s.Night = night;
            s.SunUp = up;
            s.Time = new Vector4(i.Time, i.WindTravel, i.RainTravel, i.SnowTravel);
            s.Air = new Vector4(i.AirTravel, Mathf.Clamp(i.Lean, -0.9f, 0.9f), i.Green, def.sunRays);
            s.World = new Vector4(i.World, i.RainPast, 0f, 0f);
            s.View = new Vector4(v.x, v.y, v.width, v.height);
            s.Sun = new Vector4(sunX, sunY, up, sunSeen);
            s.Moon = new Vector4(moonX, moonY, i.Moon, moonSeen);
            s.LightDir = new Vector4(Mathf.Lerp(Mathf.Clamp((u - 0.5f) * 2f, -1f, 1f), Mathf.Clamp((m - 0.5f) * 2f, -1f, 1f), byMoon), Mathf.Lerp(up, 0.5f, byMoon), i.Horizon, byMoon);
            s.Key = V(k.light, light);
            s.Ambient = V(shade, night);
            s.Haze = V(haze, k.hazeAmount * (1f + 0.5f * cover));
            s.SkyTop = V(top, k.midday * i.Green);
            s.SkyMid = V(mid, k.stars);
            s.SkyLow = V(low, i.Flash);
            s.Glow = V(k.glow, k.glowStrength * (1f - cover));
            s.CloudLit = V(cloudLight, cover);
            s.CloudDark = V(cloudShade, def.cloudShadows * (1f - cover) * Mathf.Lerp(1f, 0.3f, byMoon));
            s.Weather = new Vector4(w.rain * i.Density, w.snow * i.Density, w.wind, Mathf.Min(1f, w.fog * i.Density));
            s.Ground = new Vector4(i.Wet, i.White, w.leaves * i.Density, i.Rainbow);
            s.Bolt = new Vector4(v.x + v.width * i.BoltAt, i.BoltShape, i.Bolt, i.Aurora);

            float dirX = s.LightDir.x, height = Mathf.Max(0.2f, s.LightDir.y);
            float dark = Mathf.Clamp01(s.Key.w * 1.25f) * Mathf.Lerp(1f, 0.5f, byMoon) * (1f - cover) * (1f - 0.7f * w.fog) * def.castShadows * 0.62f;
            s.Shadow = new Vector4(-Mathf.Sign(dirX) * Mathf.Min(1.5f, Mathf.Abs(dirX) * 0.42f / height), Mathf.Min(0.46f, 0.16f + 0.075f / height), dark, 0f);
            s.ShadowColor = new Color(shade.r * 0.22f, shade.g * 0.20f, shade.b * 0.34f, dark);
            s.Tint = new Color(Mathf.Clamp01(shade.r + k.light.r * light * 0.7f), Mathf.Clamp01(shade.g + k.light.g * light * 0.7f), Mathf.Clamp01(shade.b + k.light.b * light * 0.7f), 1f);
            return s;
        }
    }
}
