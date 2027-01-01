using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>The colours of the sky and the light at one hour. The hours in between are mixed.</summary>
    [Serializable]
    public struct SkyKey
    {
        [Tooltip("0-24.")]
        [Range(0f, 24f)] public float hour;
        [Tooltip("Sky at the top, in the middle and at the horizon.")]
        public Color top, middle, horizon;
        [Tooltip("Sunlight (or moonlight).")]
        public Color light;
        [Range(0f, 1.5f)] public float lightStrength;
        [Tooltip("Light in the shade.")]
        public Color shade;
        [Tooltip("Colour of the air in front of far mountains, and how thick it is.")]
        public Color haze;
        [Range(0f, 1f)] public float hazeAmount;
        [Tooltip("Clouds: the bright side and the dark side.")]
        public Color cloudLight, cloudShade;
        [Tooltip("Glow around the sun.")]
        public Color glow;
        [Range(0f, 2f)] public float glowStrength;
        [Tooltip("1 = the land in midday colours (green), 0 = as it is painted (evening gold).")]
        [Range(0f, 1f)] public float midday;
        [Range(0f, 1f)] public float stars;
        [Tooltip("1 = night: colours fade, windows and lamps shine.")]
        [Range(0f, 1f)] public float night;

        public static SkyKey Mix(SkyKey a, SkyKey b, float t) => new SkyKey
        {
            hour = Mathf.Lerp(a.hour, b.hour, t),
            top = Color.Lerp(a.top, b.top, t), middle = Color.Lerp(a.middle, b.middle, t), horizon = Color.Lerp(a.horizon, b.horizon, t),
            light = Color.Lerp(a.light, b.light, t), lightStrength = Mathf.Lerp(a.lightStrength, b.lightStrength, t),
            shade = Color.Lerp(a.shade, b.shade, t),
            haze = Color.Lerp(a.haze, b.haze, t), hazeAmount = Mathf.Lerp(a.hazeAmount, b.hazeAmount, t),
            cloudLight = Color.Lerp(a.cloudLight, b.cloudLight, t), cloudShade = Color.Lerp(a.cloudShade, b.cloudShade, t),
            glow = Color.Lerp(a.glow, b.glow, t), glowStrength = Mathf.Lerp(a.glowStrength, b.glowStrength, t),
            midday = Mathf.Lerp(a.midday, b.midday, t), stars = Mathf.Lerp(a.stars, b.stars, t), night = Mathf.Lerp(a.night, b.night, t),
        };
    }

    public enum WeatherKind { Clear, Fair, Cloudy, Windy, Rain, Storm, Snow, Fog }

    /// <summary>How much of everything is in the air.</summary>
    [Serializable]
    public struct WeatherMix
    {
        [Range(0f, 1f)] public float rain, snow;
        [Tooltip("+ blows towards the left (against the train), - towards the right.")]
        [Range(-1f, 1f)] public float wind;
        [Range(0f, 1f)] public float fog;
        [Tooltip("How much of the sky is closed by clouds.")]
        [Range(0f, 1f)] public float cover;
        [Tooltip("Leaves in the air.")]
        [Range(0f, 1f)] public float leaves;

        public static WeatherMix Mix(WeatherMix a, WeatherMix b, float t) => new WeatherMix
        {
            rain = Mathf.Lerp(a.rain, b.rain, t), snow = Mathf.Lerp(a.snow, b.snow, t), wind = Mathf.Lerp(a.wind, b.wind, t),
            fog = Mathf.Lerp(a.fog, b.fog, t), cover = Mathf.Lerp(a.cover, b.cover, t), leaves = Mathf.Lerp(a.leaves, b.leaves, t),
        };

        /// <summary>
        /// From one weather to the next the way it comes and goes outside: clouds first, then the rain; the rain stops
        /// before the sky opens again.
        /// </summary>
        public static WeatherMix Change(WeatherMix a, WeatherMix b, float t)
        {
            float early = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.6f)), late = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.4f) / 0.6f)), even = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            float Fall(float x, float y) => Mathf.Lerp(x, y, y > x ? late : early);
            return new WeatherMix
            {
                rain = Fall(a.rain, b.rain), snow = Fall(a.snow, b.snow), leaves = Fall(a.leaves, b.leaves),
                cover = Mathf.Lerp(a.cover, b.cover, b.cover > a.cover ? early : late),
                wind = Mathf.Lerp(a.wind, b.wind, even), fog = Mathf.Lerp(a.fog, b.fog, even),
            };
        }
    }

    [Serializable]
    public class WeatherDef
    {
        public WeatherKind kind;
        public WeatherMix mix;
        public bool lightning;
        [Header("How often (compared to the others)")]
        [Min(0f)] public float temperate = 1f;
        [Min(0f)] public float cold = 1f, hot = 1f, mountain = 1f, coastal = 1f;

        public float ChanceIn(Biome biome)
        {
            switch (biome)
            {
                case Biome.Cold: return cold;
                case Biome.Hot: return hot;
                case Biome.Mountain: return mountain;
                case Biome.Coastal: return coastal;
                default: return temperate;
            }
        }
    }

    /// <summary>The colour of the window glass in one picture (sprite sheet).</summary>
    [Serializable]
    public class WindowGlass
    {
        public Texture2D picture;
        [Tooltip("Exactly the colour the glass is painted with.")]
        public Color glass = new Color32(196, 232, 248, 255);
    }

    /// <summary>
    /// Day and night, sun, moon and weather of the train strip. Edit it in TrainIdle ▸ Art ▸ Sky And Weather, with the
    /// scene as preview. Only for the eye: nothing in here changes what the trains earn.
    /// </summary>
    [CreateAssetMenu(menuName = "TrainIdle/Sky And Weather", fileName = "Sky")]
    public class SkyDef : ScriptableObject
    {
        [Header("The day")]
        [Tooltip("Real minutes a day in the game takes.")]
        [Min(1f)] public float dayMinutes = 30f;
        [Tooltip("How much of the time each part of the day gets, compared to the others: the golden hour can last longer than it does outside.")]
        [Min(0.1f)] public float dawnShare = 14f, dayShare = 34f, eveningShare = 28f, nightShare = 24f;
        [Tooltip("Hours at which the sun touches the horizon.")]
        public float sunrise = 6f, sunset = 19.2f;
        public float moonrise = 19.6f, moonset = 5.4f;
        [Tooltip("Nights from one full moon to the next (with \"My PC's clock\" the real moon is shown).")]
        [Min(1)] public int nightsPerMoon = 8;
        [Tooltip("Colours, by hour.")]
        public List<SkyKey> keys = new List<SkyKey>();

        [Header("Light and shadow")]
        [Tooltip("Rays fanning out from the sun while it is low, behind clouds and mountains. 0 = none.")]
        [Range(0f, 1.5f)] public float sunRays = 1f;
        [Tooltip("At noon the sun's middle is about this far below the top of the sky, the full moon's a little more (UI units). Room for the whole sun at the closest zoom.")]
        [Min(0f)] public float sunBelowTop = 22f;
        [Tooltip("Warm light around the lit windows of the train and the stations at night. 0 = only the glass is lit.")]
        [Range(0f, 1.5f)] public float windowGlow = 1f;
        [Tooltip("Pictures whose window glass is one named colour. Every other picture: clear blue is glass. Name it when a car or house is painted so blue that its walls light up at night, or when its glass is too pale to light up.")]
        public List<WindowGlass> windowGlass = new List<WindowGlass>();

        [Header("Life behind the windows (at night)")]
        [Tooltip("Seconds between two moments at which a window may change its light. Every window has its own beat around this number.")]
        [Min(5f)] public float windowEvery = 45f;
        [Tooltip("How often such a moment dims the window. 0 = the light never changes, 1 = every time.")]
        [Range(0f, 1f)] public float windowDims = 0.45f;
        [Tooltip("How dark a dimmed window gets at most. 1 = off.")]
        [Range(0f, 1f)] public float windowDimDepth = 0.65f;
        [Tooltip("Of the dimmed windows of buildings, how many go out for a while instead: nobody home.")]
        [Range(0f, 1f)] public float houseLightsOut = 0.25f;
        [Tooltip("Seconds the light takes to dim or come back. Keep it slow: this sits on the desktop while people work.")]
        [Min(0.5f)] public float windowFade = 1.8f;
        [Tooltip("Seconds between two moments at which someone may walk past a window of a building, or through a passenger wagon.")]
        [Min(5f)] public float personEvery = 40f;
        [Tooltip("How often someone does. 0 = nobody.")]
        [Range(0f, 1f)] public float personComes = 0.5f;
        [Tooltip("How fast they walk (sprite pixels per second).")]
        [Range(2f, 40f)] public float personSpeed = 9f;
        [Tooltip("How dark they are against the light.")]
        [Range(0f, 1f)] public float personDarkness = 0.8f;

        [Header("More light and shadow")]
        [Tooltip("Shadows of clouds wandering over the hills.")]
        [Range(0f, 1f)] public float cloudShadows = 0.85f;
        [Tooltip("Shadows of the train, trees and fences on the ground.")]
        [Range(0f, 1f)] public float castShadows = 1f;
        [Tooltip("How far land may turn from the painted evening gold to green at midday, for backgrounds that allow it (Green at noon of the background).")]
        [Range(0f, 1f)] public float greenAtNoon = 1f;
        [Tooltip("The locomotive's lamp when the locomotive has no Headlamp point of its own (Tech Tree Designer ▸ Look): how far it is in from the front (sprite pixels) and how high (share of the locomotive).")]
        public Vector2 lamp = new Vector2(5f, 0.54f);

        [Header("Weather")]
        [Tooltip("How many more of the background's own clouds come up in cloudy weather, rain, storm and snow. 0 = always the same number.")]
        [Range(0f, 1.5f)] public float moreClouds = 1f;
        [Tooltip("Real minutes one kind of weather lasts.")]
        [Min(1f)] public float weatherMinutes = 25f;
        [Tooltip("How far trees, bushes and grass bend in the wind. 0 = they stand still.")]
        [Range(0f, 1f)] public float treeSway = 0.3f;
        [Tooltip("Seconds the change from one weather to the next takes.")]
        [Min(1f)] public float changeSeconds = 70f;
        public List<WeatherDef> weathers = new List<WeatherDef>();
        [Tooltip("Snow by the real month (January first): how often compared to the chance above.")]
        public float[] snowByMonth = { 2.5f, 2.2f, 1f, 0.4f, 0f, 0f, 0f, 0f, 0f, 0.4f, 1f, 2.5f };
        [Tooltip("Seconds until the ground is wet, dry again, white and green again.")]
        [Min(1f)] public float wetSeconds = 40f, drySeconds = 240f, whiteSeconds = 170f, meltSeconds = 330f;
        [Tooltip("Seconds a rainbow stays when the sun comes out after rain.")]
        [Min(0f)] public float rainbowSeconds = 150f;
        [Tooltip("Seconds between two lightnings in a storm.")]
        public Vector2 lightningEvery = new Vector2(7f, 20f);

        [Header("Shaders")]
        public Shader litShader;
        public Shader skyShader;
        public Shader shadowShader;
        public Shader lightMapShader;
        public Shader glowShader;
        public Shader glowMapShader;
        public Shader windowMapShader;

        /// <summary>The hours at which dawn, day, evening and night begin (for the shares above).</summary>
        public const float DawnAt = 4.6f, DayAt = 8f, EveningAt = 16.4f, NightAt = 20.5f;

        public bool IsComplete => litShader != null && skyShader != null && shadowShader != null && lightMapShader != null && keys != null && keys.Count > 1;

        [NonSerialized] private int version;
        public int Version => version;
        public void MarkChanged() => version++;

        /// <summary>The glass colour named for this picture, for the shaders (w = 1). Zero: clear blue is glass.</summary>
        public Vector4 GlassOf(Texture picture)
        {
            if (picture != null && windowGlass != null)
                foreach (WindowGlass g in windowGlass)
                    if (g != null && g.picture == picture) return new Vector4(g.glass.r, g.glass.g, g.glass.b, 1f);
            return Vector4.zero;
        }

        public WeatherDef Find(WeatherKind kind)
        {
            foreach (WeatherDef w in weathers) if (w != null && w.kind == kind) return w;
            return null;
        }

        public WeatherMix MixOf(WeatherKind kind) => Find(kind)?.mix ?? new WeatherMix { wind = 0.12f };

        /// <summary>The colours at an hour (0-24), mixed from the two keys around it.</summary>
        public SkyKey At(float hour)
        {
            hour = Mathf.Repeat(hour, 24f);
            if (keys.Count == 0) return default;
            SkyKey before = keys[keys.Count - 1], after = keys[0];
            float from = before.hour - 24f, to = after.hour;
            bool found = false;
            for (int i = 0; i < keys.Count; i++)
            {
                if (keys[i].hour > hour) { after = keys[i]; to = after.hour; found = true; break; }
                before = keys[i];
                from = before.hour;
            }
            if (!found) { after = keys[0]; to = after.hour + 24f; }
            float t = to - from > 1e-4f ? Mathf.Clamp01((hour - from) / (to - from)) : 0f;
            return SkyKey.Mix(before, after, t * t * (3f - 2f * t));
        }

        private void OnValidate()
        {
            version++;
            if (snowByMonth == null || snowByMonth.Length != 12) Array.Resize(ref snowByMonth, 12);
            if (keys != null) keys.Sort((a, b) => a.hour.CompareTo(b.hour));
        }
    }
}
