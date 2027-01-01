using System;
using System.Collections.Generic;
using TMPro;
using TrainIdle.Data;
using UnityEngine;
using Image = UnityEngine.UI.Image;
using Random = UnityEngine.Random;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Day and night and the weather of the train strip. Works out what the sky looks like now (<see cref="SkyClock"/>,
    /// <see cref="SkyState"/>), hands it to the shaders, draws the sky, the sun's glow, rain, snow, leaves and mist, the
    /// locomotive's lamp and the train's shadow, and lights the train, the station.
    /// The layers of the landscape are lit by <see cref="ParallaxBackgroundView"/> with materials from here.
    /// Everything it adds is made while running (or for the edited scene) and never saved.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(60)] // after the strip has moved everything
    public sealed class SkyView : MonoBehaviour
    {
        [Tooltip("Colours, light, weather. Edit it in TrainIdle ▸ Art ▸ Sky And Weather.")]
        [SerializeField] private SkyDef def;

        private const int Sky = 0, Veil = 1, Far = 2, Near = 3, Beam = 4;
        private static readonly string[] Parts = { "_PART_SKY", "_PART_VEIL", "_PART_FAR", "_PART_NEAR", "_PART_BEAM" };
        private static readonly int
            LightMapId = Shader.PropertyToID("_LightMap"), LayerId = Shader.PropertyToID("_Layer"), ShiftId = Shader.PropertyToID("_Shift"),
            RailId = Shader.PropertyToID("_RailY"), BeamId = Shader.PropertyToID("_BeamAt"), BaseId = Shader.PropertyToID("_Base"),
            ToPxId = Shader.PropertyToID("_TIWorldToPx"), ToWorldId = Shader.PropertyToID("_TIPxToWorld"), WindowGlowId = Shader.PropertyToID("_TIWindowGlow"),
            WindowMapId = Shader.PropertyToID("_WindowMap"), LifeId = Shader.PropertyToID("_TILife"), LifePeopleId = Shader.PropertyToID("_TILifePeople"), LifeHouseId = Shader.PropertyToID("_TILifeHouse"), GlassPaintId = Shader.PropertyToID("_GlassPaint");

        private BottomStripWorldView strip;
        private ParallaxBackgroundView land;
        private readonly SkyQuad[] quads = new SkyQuad[5];
        private readonly Material[] materials = new Material[5];
        private readonly Dictionary<Texture, Material> things = new Dictionary<Texture, Material>();
        private readonly List<Image> images = new List<Image>(), cars = new List<Image>();
        private Material groundShadow, trainShadow;
        private RectTransform trainShadows;
        private readonly List<SkyShadow> carShadows = new List<SkyShadow>();
        private RectTransform trainGlows;
        private readonly List<SkyGlow> carGlows = new List<SkyGlow>();
        private readonly List<StationVisualView> stations = new List<StationVisualView>();
        private readonly Vector3[] corners = new Vector3[4];

        private readonly SkyGround ground = new SkyGround();
        private bool warm, wasOn;
        private double warmFor;
        private Biome? warmIn;
        private WeatherKind? testKind;
        private WeatherMix testFrom;
        private float testSince;
        private float seconds, windTravel, rainTravel, snowTravel, airTravel, worldTravel, rainPast, lean, sweepIn;
        private float boltAge = 99f, boltIn = 5f, boltAt, boltShape;
        private float testHour;
        private float pathLow, pathTop, pathUnit; // the way of sun and moon (px)
        private Matrix4x4 toPx = Matrix4x4.identity, toWorld = Matrix4x4.identity;

        public SkyDef Def => def;
        public SkyState State { get; private set; }
        public float Hour { get; private set; }
        public float Moon { get; private set; }
        public WeatherKind Weather { get; private set; }
        public WeatherMix Mix { get; private set; }
        public SkyGround Ground => ground;
        /// <summary>Colour of the light on steam and smoke.</summary>
        public Color SteamLight => wasOn ? State.Tint : Color.white;

        public void Configure(SkyDef sky) => def = sky;

        private static WidgetSettings Settings => WidgetSettingsStore.Current;

        /// <summary>False: the background is shown as painted, without day and weather.</summary>
        public bool IsOn
        {
            get
            {
                if (def == null || !def.IsComplete || !isActiveAndEnabled || SkyTest.Off) return false;
                if (Application.isPlaying && Settings.dayCycle == DayCycle.Painted) return false;
                if (land == null) land = GetComponentInChildren<ParallaxBackgroundView>(true);
                return land != null && land.Active != null && !land.Active.keepPaintedSky;
            }
        }

        // ------------------------------------------------------------------ Materials

        /// <summary>A material for one layer of the landscape and one sprite sheet. The caller destroys it.</summary>
        public Material NewLayerMaterial(ParallaxLayerDef layer, ParallaxLightKind kind)
        {
            Material m = new Material(def.litShader) { name = "Lit " + layer.name, hideFlags = HideFlags.HideAndDontSave };
            Describe(m, layer, kind, def);
            return m;
        }

        /// <summary>Tells the material what kind of layer it draws (also after the layer was edited).</summary>
        public static void Describe(Material m, ParallaxLayerDef layer, ParallaxLightKind kind, SkyDef def)
        {
            m.SetVector(LayerId, new Vector4(kind == ParallaxLightKind.Cloud ? 2f : kind == ParallaxLightKind.Thing ? (SkyLayers.HasWindows(layer) ? 1f : 0.75f) : 0f, SkyLayers.FarOf(layer), layer.isGround && kind == ParallaxLightKind.Land ? 1f : 0f, SkyLayers.SwayOf(layer) * (def != null ? def.treeSway : 1f)));
        }

        public static void Move(Material m, float shift) => m.SetFloat(ShiftId, shift);

        /// <summary>Makes sure the sprite's light map is there and in the material.</summary>
        public void Light(Material m, Sprite sprite)
        {
            Texture map = SkyLightMaps.For(sprite, def.lightMapShader);
            if (map != null && m.GetTexture(LightMapId) != map) m.SetTexture(LightMapId, map);
            float kind = m.GetVector(LayerId).x;
            if (kind < 0.9f || kind > 1.5f) return; // the same as TI_HasWindows
            Texture windows = SkyWindowMaps.For(sprite, def.glowMapShader, def.windowMapShader, def.GlassOf(sprite != null ? sprite.texture : null));
            if (windows != null && m.GetTexture(WindowMapId) != windows) m.SetTexture(WindowMapId, windows);
            Vector4 glass = def.GlassOf(sprite != null ? sprite.texture : null);
            if (m.GetVector(GlassPaintId) != glass) m.SetVector(GlassPaintId, glass);
        }

        /// <summary>Somebody on the platform, in the light of the day. People have no windows: their yellow and blue is only paint.</summary>
        /// <param name="otherwise">What they are drawn with while the sky is off.</param>
        public Material PersonMaterial(Sprite sprite, Material otherwise)
        {
            Material m = wasOn ? ThingMaterial(sprite, 0.75f) : null;
            return m != null ? m : otherwise;
        }

        /// <param name="kind">1 = with windows, 0.75 = without (TI_HasWindows).</param>
        private Material ThingMaterial(Sprite sprite, float kind = 1f)
        {
            if (sprite == null || sprite.texture == null) return null;
            if (!things.TryGetValue(sprite.texture, out Material m) || m == null)
            {
                m = new Material(def.litShader) { name = "Lit " + sprite.texture.name, hideFlags = HideFlags.HideAndDontSave };
                m.SetVector(LayerId, new Vector4(kind, 0f, 0f, 0f));
                things[sprite.texture] = m;
            }
            Light(m, sprite);
            return m;
        }

        /// <summary>Shadows of trees and houses lie on the ground just below the track.</summary>
        public Material GroundShadow(float groundLine)
        {
            if (groundShadow == null) groundShadow = new Material(def.shadowShader) { name = "Ground shadow", hideFlags = HideFlags.HideAndDontSave };
            groundShadow.SetFloat(BaseId, groundLine);
            return groundShadow;
        }

        private static float Density => Application.isPlaying ? Settings.weatherDensity / 100f : 1f;

        /// <summary>0 = only the clouds that are always there .. 1 = a sky full of the background's own clouds.</summary>
        public float MoreClouds => wasOn ? Mathf.Clamp(Mathf.InverseLerp(0.28f, 0.95f, Mix.cover) * def.moreClouds * Mathf.Min(1.25f, Density), 0f, 1.5f) : 0f;

        public bool HasShadows => State.Shadow.z > 0.01f;

        // ------------------------------------------------------------------ Every frame

        private void LateUpdate()
        {
            if (Application.isPlaying) Step(Mathf.Min(0.1f, Time.unscaledDeltaTime));
        }

        /// <summary>Works out and draws the sky <paramref name="dt"/> seconds later.</summary>
        public void Step(float dt)
        {
            if (strip == null) strip = GetComponent<BottomStripWorldView>();
            bool on = IsOn && strip != null && land.BackRoot != null;
            if (!on)
            {
                if (wasOn) TurnOff();
                return;
            }
            if (!wasOn) ClearLeftovers();
            wasOn = true;

            RectTransform back = land.BackRoot;
            Vector3 corner = back.rect.min;
            toPx = Matrix4x4.Translate(-corner) * back.worldToLocalMatrix;
            toWorld = back.localToWorldMatrix * Matrix4x4.Translate(corner);
            Shader.SetGlobalMatrix(ToPxId, toPx);
            Shader.SetGlobalMatrix(ToWorldId, toWorld);

            // What shows of the world: all of it, and the part between the buttons while the console's map is there. Sun and moon
            // go by that part, so they stay where they are when the map slides away.
            RectTransform own = (RectTransform)transform;
            Rect r = own.rect;
            Vector3 a = toPx.MultiplyPoint3x4(own.TransformPoint(new Vector3(r.xMin, r.yMin))), b = toPx.MultiplyPoint3x4(own.TransformPoint(new Vector3(r.xMax, r.yMax)));
            Vector3 left = toPx.MultiplyPoint3x4(own.TransformPoint(new Vector3(r.xMin + strip.CoveredLeft, r.yMin))), right = toPx.MultiplyPoint3x4(own.TransformPoint(new Vector3(r.xMin + strip.RestWidth - strip.CoveredRight, r.yMin)));
            Rect all = Rect.MinMaxRect(a.x, a.y, b.x, b.y), open = Rect.MinMaxRect(left.x, a.y, Mathf.Max(left.x + 50f, right.x), b.y);

            // Their way starts where the hills end when you look from furthest away, and stays there on the screen at any zoom.
            float High(float y) => toPx.MultiplyPoint3x4(own.TransformPoint(new Vector3(r.xMin, r.yMin + y))).y;
            float rise = SkyLayers.HorizonOf(land.Active) - strip.GroundDrop;
            pathLow = High(rise);
            pathTop = High(Mathf.Max(rise + 20f, r.height - def.sunBelowTop));
            pathUnit = (pathTop - pathLow) / Mathf.Max(1f, Mathf.Max(20f, r.height - def.sunBelowTop - rise));

            Now(dt);
            Evaluate(open, dt);
            SkyNoise.Apply();
            State.Apply();
            DrawQuads(all, dt);
            LightThings();
            sweepIn -= dt;
            if (sweepIn <= 0f) { sweepIn = 20f; Sweep(); }
        }

        private float HourOf(DateTime utc)
        {
            WidgetSettings s = Settings;
            switch (s.dayCycle)
            {
                case DayCycle.MyClock: return SkyClock.RealHour(utc.ToLocalTime());
                case DayCycle.AlwaysDay: return 11f;
                case DayCycle.AlwaysGolden: return 18.1f;
                case DayCycle.AlwaysNight: return 23.6f;
                default: return SkyClock.HourAt(def, SkyClock.Days(utc, s.dayMinutes));
            }
        }

        private WeatherMix WeatherOf(DateTime utc, out WeatherKind kind)
        {
            WeatherLevel level = Settings.weather;
            if (level == WeatherLevel.Off) { kind = WeatherKind.Fair; return Dry(def.MixOf(WeatherKind.Fair)); }
            WeatherMix m = SkyClock.WeatherAt(def, Climate, utc, HourOf, out kind);
            if (level == WeatherLevel.Gentle)
            {
                m.rain = Mathf.Min(m.rain, 0.25f); m.snow = Mathf.Min(m.snow, 0.4f); m.fog = Mathf.Min(m.fog, 0.4f);
                m.wind = Mathf.Clamp(m.wind, -0.4f, 0.4f); m.cover = Mathf.Min(m.cover, 0.7f); m.leaves *= 0.5f;
                if (kind == WeatherKind.Storm) kind = WeatherKind.Rain;
            }
            return m;
        }

        private Biome Climate => SkyTest.Climate ?? (strip != null ? strip.Biome : Biome.Temperate);

        /// <summary>The weather that comes after <paramref name="spells"/> more changes, and in how many minutes.</summary>
        public WeatherKind Coming(int spells, out double minutes)
        {
            DateTime utc = DateTime.UtcNow.AddMinutes(SkyTest.Ahead);
            minutes = SkyClock.UntilNext(def, utc) + (spells - 1) * Math.Max(1.0, def.weatherMinutes);
            WeatherOf(utc.AddMinutes(minutes + 0.01), out WeatherKind kind);
            return kind;
        }

        private static WeatherMix Dry(WeatherMix m) { m.rain = m.snow = m.fog = m.leaves = 0f; return m; }

        /// <summary>The hour, the moon and the weather of this moment.</summary>
        private void Now(float dt)
        {
            DateTime utc = DateTime.UtcNow.AddMinutes(SkyTest.Ahead);
            WeatherMix before = Mix;
            if (Application.isPlaying)
            {
                if (warmFor != SkyTest.Ahead || warmIn != SkyTest.Climate) { warm = false; warmFor = SkyTest.Ahead; warmIn = SkyTest.Climate; }
                Hour = HourOf(utc);
                bool moving = Settings.dayCycle == DayCycle.Moving;
                Moon = moving ? SkyClock.MoonAt(def, SkyClock.Days(utc, Settings.dayMinutes)) : Settings.dayCycle == DayCycle.AlwaysNight ? 0.5f : SkyClock.RealMoon(utc);
                Mix = WeatherOf(utc, out WeatherKind kind);
                Weather = kind;
                if (!warm)
                {
                    // The land shows what the last half hour was like: wet, white or dry from the first moment.
                    warm = true;
                    ground.Clear();
                    for (int i = 360; i > 0; i--) ground.Step(def, WeatherOf(utc.AddSeconds(-5 * i), out _), 0.5f, 5f);
                }
            }
            if (SkyTest.Hour >= 0f)
            {
                if (SkyTest.Speed > 0f) { SkyTest.Hour = Mathf.Repeat(SkyTest.Hour + SkyTest.Speed * dt, 24f); SkyTest.Version++; }
                Hour = SkyTest.Hour;
            }
            if (SkyTest.Moon >= 0f) Moon = SkyTest.Moon;
            if (SkyTest.Weather.HasValue)
            {
                if (testKind != SkyTest.Weather) { testKind = SkyTest.Weather; testFrom = before; testSince = 0f; }
                testSince += dt;
                Weather = SkyTest.Weather.Value;
                Mix = SkyTest.ChangeSeconds > 0f ? WeatherMix.Change(testFrom, def.MixOf(Weather), testSince / SkyTest.ChangeSeconds) : def.MixOf(Weather);
            }
            else testKind = null;
            if (SkyTest.Mix.HasValue) Mix = SkyTest.Mix.Value;
            // A weather chosen by hand shows on the land soon.
            ground.Step(def, Mix, Mathf.Sin(Mathf.PI * Mathf.InverseLerp(def.sunrise, def.sunset, Hour)), SkyTest.Weather.HasValue || SkyTest.Mix.HasValue ? dt * 15f : dt);
            if (SkyTest.Wet >= 0f) ground.Wet = SkyTest.Wet;
            if (SkyTest.White >= 0f) ground.White = SkyTest.White;
            if (SkyTest.Rainbow >= 0f) ground.Rainbow = SkyTest.Rainbow;
        }

        private void Evaluate(Rect open, float dt)
        {
            WidgetSettings s = Settings;
            bool calm = Application.isPlaying && s.reduceMotion;
            WeatherMix m = Mix;
            if (calm) { m.wind *= 0.3f; m.leaves = 0f; }
            float speed = Application.isPlaying ? strip.PixelSpeed : 0f;
            float blow = (6f + 90f * Mathf.Abs(m.wind)) * (m.wind < 0f ? -1f : 1f);
            seconds = Wrap(seconds + dt, 100000f);
            windTravel = Wrap(windTravel + blow * dt, 1000000f);
            rainTravel = Wrap(rainTravel + SkyState.RainFall * dt, 1000000f);
            snowTravel = Wrap(snowTravel + 17f * dt, 1000000f);
            airTravel = Wrap(airTravel + (blow + 2f) * dt, 100000f);
            // The weather hangs in the world, not on the camera: it passes like the land when the train drives and when you look
            // around. Rain shows driving as a slant (so its streaks point where it falls), and beyond that slant by moving along.
            float passed = Application.isPlaying ? speed * Time.unscaledDeltaTime : 0f;
            const float fall = SkyState.RainFall, depth = SkyState.RainDepth;
            lean = Mathf.Lerp(lean, Mathf.Clamp(speed * depth / fall, -0.45f, 0.45f), 1f - Mathf.Exp(-dt * 2f));
            worldTravel = Wrap(worldTravel + passed, 100000f);
            rainPast = Wrap(rainPast + passed * depth - lean * fall * dt, 100000f);
            float look = Application.isPlaying ? strip.ViewOffset : 0f;
            Lightning(m, dt, calm, out float flash, out float bolt);

            SkyState state = SkyState.Evaluate(def, new SkyInput
            {
                Hour = Hour, Moon = Moon, Weather = m, Wet = ground.Wet, White = ground.White, Rainbow = ground.Rainbow,
                Flash = flash, Bolt = bolt, BoltAt = boltAt, BoltShape = boltShape, Aurora = NorthernLights(m), Green = def.greenAtNoon * land.Active.greenAtNoon, Density = Density,
                View = open, Horizon = SkyLayers.HorizonOf(land.Active), PathLow = pathLow, PathTop = pathTop, PathUnit = pathUnit,
                Time = seconds, WindTravel = windTravel, RainTravel = rainTravel, SnowTravel = snowTravel, AirTravel = airTravel, Lean = lean, World = worldTravel + look, RainPast = rainPast + look * SkyState.RainDepth,
            });
            if (SkyTest.NoCloudShadows) state.CloudDark.w = 0f;
            if (SkyTest.NoGroundShadows) { state.Shadow.z = 0f; state.ShadowColor.a = 0f; }
            State = state;
        }

        private static float Wrap(float x, float at) => x > at ? x - at : x < -at ? x + at : x;

        /// <summary>Two short pulses and a fading glow; no more than that in seven seconds, and none with Reduce motion.</summary>
        private void Lightning(WeatherMix m, float dt, bool calm, out float flash, out float bolt)
        {
            WeatherDef w = def.Find(Weather);
            boltAge += dt;
            bool storm = w != null && w.lightning && m.rain > 0.5f && (Settings.weather == WeatherLevel.All || SkyTest.Weather.HasValue);
            if (storm) boltIn -= dt;
            if ((storm && boltIn <= 0f) || SkyTest.Lightning)
            {
                SkyTest.Lightning = false;
                boltIn = Random.Range(Mathf.Max(3f, def.lightningEvery.x), Mathf.Max(4f, def.lightningEvery.y));
                boltAge = 0f;
                boltAt = Random.Range(0.08f, 0.92f);
                boltShape = Mathf.Floor(Random.Range(1f, 900f));
            }
            flash = bolt = 0f;
            if (boltAge > 0.9f || calm) return;
            bolt = boltAge < 0.09f ? 1f : boltAge < 0.14f ? 0.25f : boltAge < 0.24f ? 0.9f : 0f;
            flash = boltAge < 0.09f ? 0.5f : boltAge < 0.14f ? 0.12f : 0.38f * Mathf.Clamp01(1f - (boltAge - 0.14f) / 0.7f);
        }

        private float NorthernLights(WeatherMix m)
        {
            if (SkyTest.Aurora >= 0f) return SkyTest.Aurora;
            float dark = Mathf.InverseLerp(0.75f, 1f, State.Night), clear = Mathf.Clamp01(1f - m.cover * 3f);
            bool cold = ground.White > 0.35f || Climate == Biome.Cold;
            return cold ? dark * clear * Mathf.Clamp01(Mathf.PerlinNoise(seconds * 0.004f, 3.3f) * 2.4f - 0.9f) : 0f;
        }

        // ------------------------------------------------------------------ Pictures

        private void DrawQuads(Rect all, float dt)
        {
            WeatherMix m = Mix;
            bool far = m.rain > 0.005f || m.snow > 0.005f || m.fog > 0.005f || m.leaves > 0.005f, near = far || Mathf.Abs(m.wind) > 0.36f;
            Place(Quad(Sky, land.BackRoot, true), all, true);
            Place(Quad(Veil, land.BackRoot, false), all, State.Glow.w * State.Sun.w > 0.01f);
            Place(Quad(Far, land.BackRoot, false), all, far);
            Place(Quad(Near, land.FrontRoot != null ? land.FrontRoot : land.BackRoot, false), all, near);
            materials[Near].SetFloat(RailId, land.GroundLine);
            // The sky changes slowly and doesn't move with the view, so it is painted less often than the weather.
            bool moving = Application.isPlaying, flash = State.SkyLow.w > 0.001f || State.Bolt.z > 0.001f || SkyTest.Any;
            PaintQuad(Sky, dt, moving && !flash ? 30f : 0f);
            PaintQuad(Veil, dt, moving && !flash ? 15f : 0f);
            PaintQuad(Far, dt, moving ? 75f : 0f);
            PaintQuad(Near, dt, moving ? 75f : 0f);
            quads[Sky].rectTransform.SetAsFirstSibling();
            KeepLast(quads[Veil], 1);
            KeepLast(quads[Far], 0);
            KeepLast(quads[Near], 0);
        }

        private void PaintQuad(int part, float dt, float perSecond)
        {
            SkyQuad q = quads[part];
            if (!q.enabled) { q.Age = 1f; return; }
            RectTransform rt = q.rectTransform;
            q.Paint(materials[part], new Rect(rt.anchoredPosition, rt.sizeDelta), dt, perSecond);
        }

        private static void KeepLast(SkyQuad q, int before)
        {
            Transform t = q.transform;
            int at = t.parent.childCount - 1 - before;
            if (t.GetSiblingIndex() != at) t.SetSiblingIndex(at);
        }

        private SkyQuad Quad(int part, RectTransform parent, bool first)
        {
            if (materials[part] == null)
            {
                materials[part] = new Material(def.skyShader) { name = "Sky " + Parts[part], hideFlags = HideFlags.HideAndDontSave };
                foreach (string p in Parts) materials[part].DisableKeyword(p);
                materials[part].EnableKeyword(Parts[part]);
                if (part == Beam) { materials[part].SetFloat("_From", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); materials[part].SetFloat("_Onto", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); }
            }
            SkyQuad q = quads[part];
            if (q == null)
            {
                GameObject go = new GameObject("Sky" + Parts[part], typeof(RectTransform));
                go.hideFlags = Application.isPlaying ? HideFlags.None : HideFlags.HideAndDontSave;
                RectTransform rt = (RectTransform)go.transform;
                rt.SetParent(parent, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
                if (first) rt.SetAsFirstSibling();
                quads[part] = q = go.AddComponent<SkyQuad>();
                q.raycastTarget = false;
            }
            if (part == Beam && q.material != materials[part]) q.material = materials[part];
            return q;
        }

        /// <summary>In steps, so zooming doesn't need a new texture every frame. What sticks out is cut off by the strip.</summary>
        private static float RoundUp(float px) => Mathf.Ceil(px / 64f) * 64f;

        private static void Place(SkyQuad q, Rect at, bool show)
        {
            if (q.enabled != show) q.enabled = show;
            RectTransform rt = q.rectTransform;
            Vector2 pos = new Vector2(Mathf.Floor(at.x) - 1f, Mathf.Floor(at.y) - 1f), size = new Vector2(RoundUp(at.width + 3f), RoundUp(at.height + 3f));
            if (rt.anchoredPosition != pos) rt.anchoredPosition = pos;
            if (rt.sizeDelta != size) rt.sizeDelta = size;
        }

        // ------------------------------------------------------------------ Train, station

        private void LightThings()
        {
            cars.Clear();
            strip.CollectCars(cars);
            if (Application.isPlaying) foreach (Image i in cars) Dress(i);
            if (Application.isPlaying) ForExtras(dress ??= Dress);
            LiveInCars();
            DrawBeam();
            DrawTrainShadows();
            DrawWindowGlows();
        }

        /// <summary>Every car has its own number, also when two look the same. People only walk about where passengers ride.</summary>
        private void LiveInCars()
        {
            bool still = Application.isPlaying && Settings.reduceMotion;
            Shader.SetGlobalVector(LifeId, new Vector4(def.windowEvery, still ? 0f : def.windowDims, def.windowDimDepth, def.windowFade));
            Shader.SetGlobalVector(LifePeopleId, new Vector4(def.personEvery, still ? 0f : def.personComes, def.personSpeed, def.personDarkness));
            Shader.SetGlobalVector(LifeHouseId, new Vector4(def.houseLightsOut, 0f, 0f, 0f));
            for (int i = 0; i < cars.Count; i++)
            {
                if (cars[i] == null || !cars[i].TryGetComponent(out PixelEdges edges)) continue;
                WagonVisualView wagon = i > 0 ? cars[i].GetComponentInParent<WagonVisualView>() : null;
                bool passengers = wagon != null && wagon.PreviewDefinition != null && wagon.PreviewDefinition.Category == WagonCategory.Passenger;
                edges.SetLife(i * 131 + 7, passengers ? PixelEdges.Life.Carriage : PixelEdges.Life.LightOnly);
            }
        }

        private Action<Image> dress;

        private void ForExtras(Action<Image> what)
        {
            foreach (GameObject g in land.SmoothExtras) ForImages(g, what);
            if (strip != null) ForImages(strip.StationCopy, what);
        }

        private void ForImages(GameObject g, Action<Image> what)
        {
            if (g == null || !g.activeInHierarchy) return;
            g.GetComponentsInChildren(false, images);
            foreach (Image i in images)
                if (i.transform.childCount == 0 || i.GetComponentInChildren<TMP_Text>(true) == null) what(i); // name plates stay readable at night
        }

        private void Dress(Image i)
        {
            Material m = i.sprite != null ? ThingMaterial(i.sprite) : null;
            if (m == null || i.material == m) return;
            i.material = m;
            PixelEdges.On(i);
        }

        /// <summary>The body of the locomotive in world px: x to the nose, y the bottom, z the height.</summary>
        private bool TryGetLoco(out Vector3 at)
        {
            at = default;
            if (cars.Count == 0 || cars[0] == null) return false;
            cars[0].rectTransform.GetWorldCorners(corners);
            Vector3 a = toPx.MultiplyPoint3x4(corners[0]), b = toPx.MultiplyPoint3x4(corners[2]);
            at = new Vector3(Mathf.Max(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Abs(b.y - a.y));
            return at.z > 1f;
        }

        private void DrawBeam()
        {
            RectTransform train = strip.TrainRoot;
            bool dark = State.Night > 0.2f || Mix.fog > 0.5f || Mix.rain > 0.8f;
            if (train == null || !TryGetLoco(out Vector3 loco) || (!dark && quads[Beam] == null)) return;
            SkyQuad q = Quad(Beam, train, false);
            if (q.enabled != dark) q.enabled = dark;
            if (!dark) return;
            Vector2 lamp = new Vector2(Mathf.Round(loco.x - def.lamp.x), Mathf.Round(loco.y + loco.z * def.lamp.y));
            LocomotiveDef engine = strip.Locomotive;
            if (engine != null && engine.HasLampPoint && cars[0].sprite != null)
            {
                float k = loco.z / Mathf.Max(1f, cars[0].sprite.rect.height); // world px per sprite pixel
                lamp = new Vector2(Mathf.Round(loco.x - (cars[0].sprite.rect.width - engine.LampPointPx.x) * k), Mathf.Round(loco.y + engine.LampPointPx.y * k));
            }
            materials[Beam].SetVector(BeamId, lamp);
            RectTransform rt = q.rectTransform;
            rt.sizeDelta = new Vector2(286f, 130f);
            Vector3 p = train.InverseTransformPoint(toWorld.MultiplyPoint3x4(new Vector3(lamp.x - 17f, lamp.y - 65f)));
            rt.localPosition = new Vector3(p.x, p.y, 0f);
            KeepLast(q, 0);
        }

        // ------------------------------------------------------------------ Light around the windows

        /// <summary>The same moment as in the shader (TI_WindowsOn).</summary>
        private bool WindowsLit => def.windowGlow > 0.01f && def.glowShader != null && State.Night + Mix.rain * 0.12f > 0.18f;

        private void DrawWindowGlows()
        {
            bool lit = WindowsLit;
            Shader.SetGlobalFloat(WindowGlowId, def.windowGlow);

            // Over all cars, so the light of one also falls on the end of the next.
            RectTransform train = strip.TrainRoot;
            if (lit && train != null && trainGlows == null)
            {
                GameObject go = new GameObject("SkyTrainGlow", typeof(RectTransform));
                go.hideFlags = Application.isPlaying ? HideFlags.None : HideFlags.HideAndDontSave;
                trainGlows = (RectTransform)go.transform;
                trainGlows.SetParent(train, false);
                trainGlows.anchorMin = trainGlows.anchorMax = trainGlows.pivot = Vector2.zero;
                trainGlows.sizeDelta = Vector2.zero;
                carGlows.Clear();
            }
            if (trainGlows != null)
            {
                if (trainGlows.gameObject.activeSelf != lit) trainGlows.gameObject.SetActive(lit);
                if (lit)
                {
                    int last = trainGlows.parent.childCount - 1;
                    if (quads[Beam] != null && quads[Beam].transform.parent == trainGlows.parent) last--; // the lamp stays in front
                    if (trainGlows.GetSiblingIndex() != last) trainGlows.SetSiblingIndex(last);
                    for (int i = 0; i < Mathf.Max(cars.Count, carGlows.Count); i++)
                    {
                        if (i == carGlows.Count) carGlows.Add(SkyGlow.Make(trainGlows));
                        Glow(carGlows[i], i < cars.Count ? cars[i] : null);
                    }
                }
            }

            // Between the building and its name plate.
            stations.Clear();
            foreach (GameObject g in land.SmoothExtras) AddStation(g);
            AddStation(strip.StationCopy);
            foreach (StationVisualView s in stations)
            {
                Image building = s.BuildingImage;
                if (building == null) continue;
                // By its picture: a copied station shows the same light as the one it stands in for.
                if (building.sprite != null && building.TryGetComponent(out PixelEdges edges)) edges.SetLife(BuildingGenerator.Hash(building.sprite.name), PixelEdges.Life.Building);
                Transform parent = building.transform.parent, there = parent.Find(SkyGlow.ObjectName); // a copied station brings its own
                SkyGlow glow = there != null ? there.GetComponent<SkyGlow>() : null;
                if (glow == null)
                {
                    if (!lit) continue;
                    glow = SkyGlow.Make(parent);
                    glow.transform.SetSiblingIndex(building.transform.GetSiblingIndex() + 1);
                }
                Glow(glow, lit ? building : null);
            }
        }

        private void AddStation(GameObject g)
        {
            if (g == null || !g.activeInHierarchy) return;
            StationVisualView s = g.GetComponentInChildren<StationVisualView>();
            if (s != null && !stations.Contains(s)) stations.Add(s);
        }

        private void Glow(SkyGlow glow, Image over)
        {
            if (glow == null) return;
            Material look = over != null && over.isActiveAndEnabled ? SkyGlowMaps.For(over.sprite, def.glowShader, def.glowMapShader, over.sprite != null ? def.GlassOf(over.sprite.texture) : default, def.windowMapShader) : null;
            if (look == null) { if (glow.enabled) glow.enabled = false; }
            else glow.Over(over, look);
        }

        private void DrawTrainShadows()
        {
            RectTransform train = strip.TrainRoot;
            bool show = train != null && HasShadows && TryGetLoco(out _);
            if (!show)
            {
                if (trainShadows != null && trainShadows.gameObject.activeSelf) trainShadows.gameObject.SetActive(false);
                return;
            }
            if (trainShadows == null)
            {
                GameObject go = new GameObject("SkyTrainShadow", typeof(RectTransform));
                go.hideFlags = Application.isPlaying ? HideFlags.None : HideFlags.HideAndDontSave;
                trainShadows = (RectTransform)go.transform;
                trainShadows.SetParent(train, false);
                trainShadows.anchorMin = trainShadows.anchorMax = trainShadows.pivot = Vector2.zero;
                trainShadows.sizeDelta = Vector2.zero;
                carShadows.Clear();
            }
            if (!trainShadows.gameObject.activeSelf) trainShadows.gameObject.SetActive(true);
            if (trainShadows.GetSiblingIndex() != 0) trainShadows.SetAsFirstSibling();
            if (trainShadow == null) trainShadow = new Material(def.shadowShader) { name = "Train shadow", hideFlags = HideFlags.HideAndDontSave };
            TryGetLoco(out Vector3 loco);
            trainShadow.SetFloat(BaseId, Mathf.Round(loco.y) + 1f);
            for (int i = 0; i < Mathf.Max(cars.Count, carShadows.Count); i++)
            {
                SkyShadow s = i < carShadows.Count ? carShadows[i] : null;
                bool has = i < cars.Count && cars[i] != null && cars[i].sprite != null && cars[i].isActiveAndEnabled;
                if (!has) { if (s != null && s.enabled) s.enabled = false; continue; }
                if (s == null)
                {
                    s = NewShadow("Shadow", trainShadows, trainShadow);
                    if (i < carShadows.Count) carShadows[i] = s;
                    else carShadows.Add(s);
                }
                if (!s.enabled) s.enabled = true;
                cars[i].rectTransform.GetWorldCorners(corners);
                Vector3 p = trainShadows.InverseTransformPoint(corners[0]);
                Rect size = cars[i].rectTransform.rect;
                Lay(s, cars[i].sprite, new Vector2(p.x, p.y), size.size, false);
            }
        }

        public static SkyShadow NewShadow(string name, RectTransform parent, Material material)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.hideFlags = Application.isPlaying ? HideFlags.None : HideFlags.HideAndDontSave;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0f);
            Canvas canvas = parent.GetComponentInParent<Canvas>();
            if (Application.isPlaying && canvas != null && (canvas.additionalShaderChannels & AdditionalCanvasShaderChannels.TexCoord1) == 0)
                canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1; // SkyShadow's corner heights
            SkyShadow s = go.AddComponent<SkyShadow>();
            s.raycastTarget = false;
            s.material = material;
            return s;
        }

        public static void Lay(SkyShadow s, Sprite sprite, Vector2 corner, Vector2 size, bool flip)
        {
            if (s.sprite != sprite) s.sprite = sprite;
            RectTransform rt = s.rectTransform;
            if (rt.sizeDelta != size) { rt.sizeDelta = size; s.SetVerticesDirty(); }
            rt.anchoredPosition = new Vector2(corner.x + size.x * 0.5f, corner.y);
            Vector3 scale = new Vector3(flip ? -1f : 1f, 1f, 1f);
            if (rt.localScale != scale) rt.localScale = scale;
        }

        // ------------------------------------------------------------------ Off

        private void Sweep()
        {
            SkyLightMaps.Sweep();
            SkyGlowMaps.Sweep();
            SkyWindowMaps.Sweep();
            List<Texture> gone = null;
            foreach (KeyValuePair<Texture, Material> kv in things) if (kv.Key == null) (gone ??= new List<Texture>()).Add(kv.Key);
            if (gone == null) return;
            foreach (Texture t in gone) { Kill(things[t]); things.Remove(t); }
        }

        private void TurnOff()
        {
            wasOn = false;
            if (Application.isPlaying)
            {
                foreach (Image i in cars) if (i != null) i.material = null;
                if (land != null) ForExtras(i => i.material = land.SmoothMaterial);
            }
            else
            {
                // The edited scene's own images get their own material back (only their renderers had ours).
                foreach (Image i in cars) if (i != null) i.SetMaterialDirty();
                if (land != null) ForExtras(i => i.SetMaterialDirty());
            }
            for (int i = 0; i < quads.Length; i++)
            {
                if (quads[i] != null) quads[i].enabled = false;
                Remove(quads[i] != null ? quads[i].gameObject : null);
                quads[i] = null;
                Kill(materials[i]);
                materials[i] = null;
            }
            foreach (SkyShadow s in carShadows) if (s != null) s.enabled = false;
            Remove(trainShadows != null ? trainShadows.gameObject : null);
            trainShadows = null;
            carShadows.Clear();
            Remove(trainGlows != null ? trainGlows.gameObject : null);
            trainGlows = null;
            carGlows.Clear();
            foreach (SkyGlow g in GetComponentsInChildren<SkyGlow>(true)) Remove(g.gameObject);
            foreach (Material m in things.Values) Kill(m);
            things.Clear();
            Kill(groundShadow); Kill(trainShadow);
            groundShadow = trainShadow = null;
            SkyLightMaps.Clear();
            SkyGlowMaps.Clear();
            SkyWindowMaps.Clear();
        }

        /// <summary>Objects can't be destroyed while the edited scene is being switched off: a moment later then.</summary>
        private static void Remove(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) { Destroy(go); return; }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall += () => { if (go != null) DestroyImmediate(go); };
#endif
        }

        /// <summary>Pictures of an earlier editor session (after scripts reloaded) are found by their names.</summary>
        private void ClearLeftovers()
        {
            if (Application.isPlaying) return;
            foreach (Transform root in new Transform[] { land.BackRoot, land.FrontRoot, strip.TrainRoot })
            {
                if (root == null) continue;
                for (int i = root.childCount - 1; i >= 0; i--)
                {
                    GameObject c = root.GetChild(i).gameObject;
                    if ((c.hideFlags & HideFlags.DontSaveInEditor) != 0 && (c.name.StartsWith("Sky_PART") || c.name == "SkyTrainShadow" || c.name == "SkyTrainGlow")) DestroyImmediate(c);
                }
            }
            foreach (SkyGlow g in GetComponentsInChildren<SkyGlow>(true)) if (g != null) DestroyImmediate(g.gameObject);
        }

        private static void Kill(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        private void OnEnable()
        {
#if UNITY_EDITOR
            if (Application.isPlaying) return;
            if (!SkyTest.Any) SkyTest.AsPainted();
            UnityEditor.EditorApplication.update -= EditorTick;
            UnityEditor.EditorApplication.update += EditorTick;
#endif
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= EditorTick;
            Canvas.willRenderCanvases -= PaintSceneThings;
#endif
            if (wasOn) TurnOff();
        }

#if UNITY_EDITOR
        private int shownTest = -1, shownDef = -1, shownLand = -1;
        private Vector3 shownPlace;
        private double lastTick;

        /// <summary>The layers of the landscape were drawn again: put the sky's pictures back in place.</summary>
        public void MarkPreviewDirty() => redraw = true;
        private bool redraw;

        /// <summary>Set while the Sky And Weather window plays: the edited scene moves.</summary>
        public static bool PlayInEditor;

        /// <summary>The edited scene shows the sky chosen in the Sky And Weather window, redrawn when something changes.</summary>
        private void EditorTick()
        {
            if (this == null) { UnityEditor.EditorApplication.update -= EditorTick; return; }
            if (Application.isPlaying || UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode || !isActiveAndEnabled || def == null) return;
            double now = UnityEditor.EditorApplication.timeSinceStartup;
            float dt = Mathf.Clamp((float)(now - lastTick), 0f, 0.1f);
            RectTransform own = (RectTransform)transform;
            Vector3 place = new Vector3(own.rect.width, own.lossyScale.x * 1000f, own.position.x + own.position.y);
            if (land == null) land = GetComponentInChildren<ParallaxBackgroundView>(true);
            int landVersion = land != null && land.Active != null ? land.Active.Version * 31 + land.Active.GetInstanceID() : 0;
            bool changed = redraw || shownTest != SkyTest.Version || shownDef != def.Version || shownLand != landVersion || place != shownPlace || quads[Sky] == null != !wasOn;
            if (!changed && !(PlayInEditor && now - lastTick > 0.03)) return;
            lastTick = now;
            redraw = false;
            bool mine = shownTest != SkyTest.Version || shownDef != def.Version || shownLand != landVersion;
            shownTest = SkyTest.Version;
            shownDef = def.Version;
            shownLand = landVersion;
            shownPlace = place;
            Step(PlayInEditor ? dt : 0f);
            if (land != null && PlayInEditor) land.ScrubPreview(dt * 60f, dt);
            else if (land != null && mine) land.MarkPreviewDirty(); // shadows and colours of the layers follow
            Canvas.willRenderCanvases -= PaintSceneThings; // last in the row, after the images were rebuilt
            Canvas.willRenderCanvases += PaintSceneThings;
            UnityEditor.SceneView.RepaintAll();
            UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
        }

        /// <summary>The scene's own train and station are lit without touching what is saved: only their renderers get the material.</summary>
        private void PaintSceneThings()
        {
            if (this == null || Application.isPlaying) { Canvas.willRenderCanvases -= PaintSceneThings; return; }
            if (!wasOn || strip == null || land == null) return;
            foreach (Image i in cars) Paint(i);
            ForExtras(Paint);
        }

        private void Paint(Image i)
        {
            if (i == null || i.sprite == null || !i.isActiveAndEnabled) return;
            Material m = ThingMaterial(i.sprite);
            if (m == null) return;
            i.canvasRenderer.materialCount = 1;
            i.canvasRenderer.SetMaterial(m, i.mainTexture);
        }
#endif
    }
}
