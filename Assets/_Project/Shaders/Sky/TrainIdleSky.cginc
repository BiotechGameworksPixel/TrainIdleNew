#ifndef TRAINIDLE_SKY
#define TRAINIDLE_SKY
#define TI_NOISE_MAP

// ---------------------------------------------------------------------------------------------------------------
// Sky, light and weather of the train strip. One art pixel = one unit; everything is worked out per art pixel, so
// it stays pixel art at any zoom. Colours in here are sRGB; the shaders convert at their edges.
// Written so the same text also runs as GLSL (look tests outside Unity): no fancy HLSL, no arrays.
// ---------------------------------------------------------------------------------------------------------------

uniform float4 _TITime;     // x seconds, y how far the wind has blown (px), z how far rain fell (px), w how far snow fell (px)
uniform float4 _TIView;     // xy lower left corner of the visible world, zw its size (px)
uniform float4 _TISun;      // xy where (px), z height above the horizon 0-1, w how visible
uniform float4 _TIMoon;     // xy where (px), z phase 0-1 (0 new, 0.5 full), w how visible
uniform float4 _TILightDir; // x -1 from the left .. 1 from the right, y 0 along the ground .. 1 from above, z y of the horizon (px), w moonlight 0-1
uniform float4 _TIKey;      // rgb sunlight or moonlight, w strength
uniform float4 _TIAmbient;  // rgb light in the shade, w night 0-1
uniform float4 _TIHaze;     // rgb air between here and the mountains, w how thick
uniform float4 _TISkyTop;   // rgb, w how strongly the land is turned from the painted evening colours to daylight ones
uniform float4 _TISkyMid;   // rgb, w stars 0-1
uniform float4 _TISkyLow;   // rgb, w lightning flash 0-1
uniform float4 _TIGlow;     // rgb glow around the sun, w strength
uniform float4 _TICloudLit; // rgb, w cloud cover 0-1
uniform float4 _TICloudDark;// rgb, w cloud shadows on the land 0-1
uniform float4 _TIWeather;  // x rain 0-1, y snowfall 0-1, z wind -1..1, w fog 0-1
uniform float4 _TIGround;   // x wet 0-1, y snow lying 0-1, z leaves in the wind 0-1, w rainbow 0-1
uniform float4 _TIAir;      // x how far the wind carried things in the air (px), y how much rain and snow lean because of the driving, z how far the land turns green at noon (0 = keeps its painted colours), w rays of the sun
uniform float4 _TIWorld;    // x how far the ground came past (px: driving and looking around), y the same for rain, as far as its slant doesn't show it already
uniform float4 _TIBolt;     // x where (px), y shape number, z strength 0-1, w northern lights 0-1

float TI_Hash(float2 p)
{
    float3 p3 = frac(float3(p.x, p.y, p.x) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float TI_Hash1(float n) { return TI_Hash(float2(n, n * 0.731 + 17.0)); }

#ifdef TI_NOISE_MAP
sampler2D _TINoise; // the same dice as TI_Hash, thrown once (SkyNoise): one look-up in place of four dice per pixel
#endif

float TI_Noise(float2 p)
{
    float2 i = floor(p), f = p - i;
    f = f * f * (3.0 - 2.0 * f);
#ifdef TI_NOISE_MAP
    return tex2Dlod(_TINoise, float4((i + f + 0.5) / 256.0, 0.0, 0.0)).a;
#else
    float a = TI_Hash(i), b = TI_Hash(i + float2(1.0, 0.0)), c = TI_Hash(i + float2(0.0, 1.0)), d = TI_Hash(i + float2(1.0, 1.0));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
#endif
}

float TI_Fbm(float2 p) { return TI_Noise(p) * 0.55 + TI_Noise(p * 2.1 + 7.3) * 0.3 + TI_Noise(p * 4.3 + 3.1) * 0.15; }

float TI_Bayer2(float2 a) { a = floor(a); return frac(a.x * 0.5 + a.y * a.y * 0.75); }
float TI_Bayer(float2 a) { return TI_Bayer2(a * 0.5) * 0.25 + TI_Bayer2(a) + 0.03125; } // 4 x 4, 0..1

// A smooth value drawn in a few flat steps with a dithered edge between them.
float TI_Steps(float v, float n, float dither) { return floor(saturate(v) * n + dither) / n; }

float TI_Lum(float3 c) { return dot(c, float3(0.299, 0.587, 0.114)); }

// Window glass by its painted colour: clear blue, and the paler or darker blues that count only next to clear blue.
// A picture can name its glass instead (Sky And Weather > Window glass): then only that colour is glass, whatever else is blue.
float4 _GlassPaint; // rgb the colour as painted, a = 1: named
bool TI_IsGlass(float3 c) { return _GlassPaint.a > 0.5 ? all(abs(c - _GlassPaint.rgb) < 0.02) : c.b - c.r > 0.225; }
bool TI_MayBeGlass(float3 c) { return _GlassPaint.a > 0.5 ? TI_IsGlass(c) : c.g - c.r > 0.03 && c.b - c.r > 0.10 && TI_Lum(c) > 0.24; }
// Windows painted yellow (houses, stations), 0 or 1. Lamplight has red minus blue above 0.42; cream walls stay below it, tinted
// ones too (0.40 at most in the example kit; its palest lamplight has 0.44). Red above 0.81: the parlor cars' gold roofs have 0.80.
float TI_IsYellowWindow(float3 c) { return step(0.81, c.r) * step(0.60, c.g) * step(c.b, 0.66) * step(0.42, c.r - c.b); }
// The light of every window at night: a soft, warm cream. TI_ROOM_AIR: the same light on the walls and in the air around it.
#define TI_ROOM_LIGHT float3(0.86, 0.72, 0.53)
#define TI_ROOM_AIR float3(0.94, 0.71, 0.47)
// Windows painted yellow take most of that colour and keep their painted light and dark.
float3 TI_MellowWindow(float3 art) { return lerp(art * float3(0.96, 0.92, 0.90), TI_ROOM_LIGHT * (0.35 + 0.80 * TI_Lum(art)), 0.70); }
// Balloons, birds and animals (kind 0.75) have no windows: their blue and yellow is only paint.
bool TI_HasWindows(float kind) { return kind > 0.9 && kind < 1.5; }
float TI_WindowsOn() { return smoothstep(0.18, 0.5, _TIAmbient.w + _TIWeather.x * 0.12); }

float3 TI_ToHsv(float3 c)
{
    float4 p = c.g < c.b ? float4(c.b, c.g, -1.0, 2.0 / 3.0) : float4(c.g, c.b, 0.0, -1.0 / 3.0);
    float4 q = c.r < p.x ? float4(p.x, p.y, p.w, c.r) : float4(c.r, p.y, p.z, p.x);
    float d = q.x - min(q.w, q.y);
    return float3(abs(q.z + (q.w - q.y) / (6.0 * d + 1e-5)), d / (q.x + 1e-5), q.x);
}

float3 TI_ToRgb(float3 c)
{
    float3 p = abs(frac(float3(c.x, c.x, c.x) + float3(1.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0);
    return c.z * lerp(float3(1.0, 1.0, 1.0), saturate(p - 1.0), c.y);
}

// ---------------------------------------------------------------- Life behind the windows

uniform float4 _TILife;       // x s between two changes of a window's light, y share of them that dim it 0-1, z how dark 0-1, w s a change takes
uniform float4 _TILifePeople; // x s between two people at a window, y share of the times someone comes 0-1, z how fast they walk (px / s), w how dark they are 0-1
uniform float4 _TILifeHouse;  // x share of the dimmed windows of a building where the light goes out

// window: left, bottom, right, top in its sprite (px). who: x number of the car or house, y 0 nothing, 1 only light (engine, freight), 2 building, 3 carriage.
// Lamps, bands of gold and whole roofs are lit like glass but are no windows.
bool TI_IsWindow(float4 window)
{
    float2 s = window.zw - window.xy;
    return s.x > 3.5 && s.x < 40.5 && s.y > 3.5 && s.y < 40.5;
}

// How bright a window is now. Each has its own beat.
float TI_WindowLevel(float4 window, float2 who)
{
    if (who.y < 0.5 || _TILife.y <= 0.0 || !TI_IsWindow(window)) return 1.0;
    float id = TI_Hash(window.xy + float2(who.x * 3.0, who.x * 7.0));
    float every = max(_TILife.x * (0.6 + 0.8 * id), _TILife.w * 3.0);
    float u = _TITime.x / every + id * 31.0, turn = floor(u), t = (u - turn) * every;
    if (TI_Hash(float2(turn + id * 97.0, who.x + window.x)) >= _TILife.y) return 1.0;
    float how = TI_Hash(float2(who.x + window.y, turn + id * 53.0));
    float deep = who.y > 1.5 && who.y < 2.5 && how < _TILifeHouse.x ? 0.94 : _TILife.z * (0.45 + 0.55 * how);
    float end = lerp(_TILife.w * 2.0, every, 0.25 + 0.75 * TI_Hash(float2(turn + 5.0, id * 71.0)));
    return 1.0 - deep * smoothstep(0.0, _TILife.w, t) * (1.0 - smoothstep(end - _TILife.w, end, t));
}

// 1 where someone stands in front of the light. at = the pixel in its sprite, width = of the sprite (px).
// In a building they cross one window, and some stop for a moment. In a carriage they walk through all of it, from window to window.
float TI_WindowPerson(float4 window, float2 who, float2 at, float width)
{
    if (who.y < 1.5 || _TILifePeople.y <= 0.0 || !TI_IsWindow(window)) return 0.0;
    bool car = who.y > 2.5;
    float2 place = car ? float2(5.0, window.y) : window.xy;
    float id = TI_Hash(place + float2(who.x * 11.0, who.x * 5.0) + 3.0);
    float from = (car ? 0.0 : window.x) - 4.0, way = (car ? width : window.z) + 4.0 - from;
    float speed = max(1.0, _TILifePeople.z * (0.8 + 0.4 * id));
    float every = max(_TILifePeople.x * (0.6 + 0.8 * id), way / speed + 8.0);
    float u = _TITime.x / every + id * 17.0, turn = floor(u), t = (u - turn) * every;
    if (TI_Hash(float2(turn + id * 89.0, who.x + place.x)) >= _TILifePeople.y) return 0.0;
    float how = TI_Hash(float2(id * 61.0, turn + 7.0));
    float stop = way * (0.3 + 0.4 * how), rest = !car && how > 0.5 ? 1.5 + 10.0 * (how - 0.5) : 0.0;
    float gone = min(t * speed, stop) + max(0.0, t - stop / speed - rest) * speed;
    if (gone >= way) return 0.0;
    float x = floor(from + (TI_Hash(float2(turn, id * 43.0)) > 0.5 ? gone : way - gone)) + 0.5;
    float step_ = frac(gone / 6.0) > 0.5 ? 1.0 : 0.0;
    float top = window.y + min(window.w - window.y - 1.0, 13.0) - step_;
    float2 d = float2(abs(at.x - x), top - at.y);
    if (d.y < 0.0) return 0.0;
    return d.x < (d.y < 3.0 ? 1.6 : 2.6) ? 1.0 : 0.0; // head, shoulders
}

// ---------------------------------------------------------------- Daylight

// The scenery is painted in evening light: gold grass, orange hills, violet mountains. This gives the same picture
// its midday colours: green grass, olive hills, blue-grey rock. Whites and greys stay.
float3 TI_Midday(float3 c)
{
    float3 h = TI_ToHsv(c);
    float deg = h.x * 360.0;
    float gold = smoothstep(17.0, 34.0, deg) * (1.0 - smoothstep(62.0, 90.0, deg)) * smoothstep(0.22, 0.45, h.y);
    float violet = max(smoothstep(255.0, 290.0, deg), 1.0 - smoothstep(12.0, 24.0, deg)) * (1.0 - smoothstep(0.45, 0.62, h.y));
    // Grass: the paler and lighter, the fresher the green. Dark needles go blue-green.
    float3 g = h;
    g.x = lerp(112.0, 84.0, smoothstep(0.35, 0.78, h.z)) / 360.0 + (deg - 38.0) * 0.0012;
    g.y = h.y * lerp(0.80, 0.94, smoothstep(0.40, 0.75, h.z));
    g.z = lerp(h.z, 0.66, smoothstep(0.55, 0.95, h.z) * 0.65);
    float3 grass = TI_ToRgb(g);
    float3 v = h;
    float3 rock = lerp(TI_Lum(c) * float3(0.92, 1.0, 1.12), c, 0.18) * 1.12;
    return lerp(lerp(c, grass, gold), rock, violet * (1.0 - gold));
}

// ---------------------------------------------------------------- Sky

float TI_SkyDither(float2 px)
{
    // Rows, like the painted sky, loosened with a few dots.
    float row = frac(px.y * 0.5) < 0.25 ? 0.28 : 0.72;
    return lerp(row, TI_Bayer(px), 0.45);
}

float3 TI_SkyGradient(float2 px)
{
    float top = _TIView.y + _TIView.w, h = _TILightDir.z;
    float t = saturate((px.y - h + 6.0) / max(1.0, top - h + 6.0));
    float s = TI_Steps(t, 11.0, TI_SkyDither(px));
    float3 c = s < 0.42 ? lerp(_TISkyLow.rgb, _TISkyMid.rgb, smoothstep(0.0, 1.0, s / 0.42)) : lerp(_TISkyMid.rgb, _TISkyTop.rgb, smoothstep(0.0, 1.0, (s - 0.42) / 0.58));
    return c;
}

// Light spreading from the sun: wide along the horizon when it is low.
float TI_SunSpread(float2 px)
{
    float low = 1.0 - _TISun.z;
    float2 d = px - _TISun.xy;
    d.x *= lerp(1.0, 0.52, low);
    d.y *= lerp(1.0, 1.25, low);
    float r = length(d);
    return exp(-r / lerp(26.0, 64.0, low));
}

float3 TI_MoonDisc(float2 px, float3 sky, inout float light)
{
    const float R = 10.5;
    float2 d = px - floor(_TIMoon.xy) - 0.5;
    float r = length(d);
    float phase = _TIMoon.z;
    float full = 0.5 - 0.5 * cos(phase * 6.2831853);
    // Halo
    float halo = exp(-max(0.0, r - R) / 15.0) * (0.12 + 0.55 * full) * _TIMoon.w;
    sky += _TIGlow.rgb * TI_Steps(halo, 9.0, TI_Bayer(px)) * 0.8;
    if (r > R + 0.35) return sky;
    float2 n = d / R;
    float z = sqrt(max(0.0, 1.0 - dot(n, n)));
    // Seas and craters
    float seas = smoothstep(0.50, 0.62, TI_Noise(d * 0.21 + 11.7) * 0.75 + TI_Noise(d * 0.5 + 4.0) * 0.3);
    float3 face = lerp(float3(0.98, 0.97, 0.90), float3(0.74, 0.76, 0.80), seas * 0.8);
    float2 c1 = d - float2(3.5, -3.0), c2 = d - float2(-4.0, 4.0), c3 = d - float2(-2.0, -5.5);
    if (dot(c1, c1) < 3.4 || dot(c2, c2) < 2.2 || dot(c3, c3) < 1.6) face *= 0.86;
    if (dot(c1 + float2(0.9, -0.9), c1 + float2(0.9, -0.9)) < 1.2) face *= 1.10;
    // Where the sun stands as seen from the moon: grows from the right, shrinks to the left.
    float a = phase * 6.2831853;
    float lite = dot(float3(n.x, n.y, z), float3(sin(a), 0.0, -cos(a)));
    float m = step(0.035, lite + (TI_Bayer(px) - 0.5) * 0.10);
    float3 dark = lerp(sky, float3(0.20, 0.23, 0.36), 0.42);
    float3 disc = lerp(dark, face * lerp(0.86, 1.0, TI_Steps(lite, 3.0, 0.5)), m);
    light = m * _TIMoon.w;
    return lerp(sky, disc, _TIMoon.w);
}

float3 TI_Stars(float2 px, float3 sky, float hidden)
{
    float amount = _TISkyMid.w * (1.0 - hidden);
    if (amount < 0.01) return sky;
    float up = saturate((px.y - _TILightDir.z) / max(1.0, _TIView.y + _TIView.w - _TILightDir.z));
    // The milky way: a faint band across, full of small stars
    float band = 1.0 - saturate(abs(px.y - (_TIView.y + _TIView.w) + 24.0 - (px.x - _TIView.x) * 0.055 + 12.0 * TI_Noise(px * 0.02)) / 17.0);
    float milk = band * band * (0.55 + 0.45 * TI_Noise(px * 0.09));
    sky += float3(0.17, 0.17, 0.27) * TI_Steps(milk, 5.0, TI_Bayer(px)) * amount * 0.75;
    float h = TI_Hash(px + 3.0);
    float limit = lerp(0.0035, 0.0125, up) + milk * 0.016;
    if (h < limit)
    {
        float big = TI_Hash(px + 41.0);
        float tw = 0.62 + 0.38 * sin(_TITime.x * (1.1 + big * 2.3) + big * 60.0);
        float3 tint = big > 0.8 ? float3(1.0, 0.86, 0.72) : (big > 0.55 ? float3(0.78, 0.86, 1.0) : float3(1.0, 1.0, 1.0));
        sky = lerp(sky, tint, amount * tw * (big > 0.7 ? 0.95 : 0.5 + big * 0.3));
    }
    // A few big ones with four rays
    float2 cell = floor(px / 47.0), at = floor(float2(TI_Hash(cell + 5.0), TI_Hash(cell + 9.0)) * 39.0) + 4.0 + cell * 47.0;
    if (TI_Hash(cell + 1.0) > 0.52 && at.y > _TILightDir.z + 22.0)
    {
        float2 q = abs(px - at);
        float tw = 0.5 + 0.5 * sin(_TITime.x * 0.9 + at.x);
        if (q.x + q.y < 0.5) sky = lerp(sky, float3(1.0, 1.0, 1.0), amount);
        else if (min(q.x, q.y) < 0.5 && q.x + q.y < 1.5) sky = lerp(sky, float3(0.8, 0.88, 1.0), amount * (0.25 + 0.45 * tw));
    }
    // Now and then a shooting star
    float turn = floor(_TITime.x / 17.0), age = frac(_TITime.x / 17.0) * 17.0;
    if (TI_Hash1(turn) > 0.45 && age < 0.8)
    {
        float2 from = float2(_TIView.x + _TIView.z * (0.15 + 0.7 * TI_Hash1(turn + 3.0)), _TIView.y + _TIView.w - 4.0 - 16.0 * TI_Hash1(turn + 8.0));
        float2 d = px - from - float2(-1.0, -0.42) * age * 95.0;
        float along = dot(d, normalize(float2(1.0, 0.42)));
        float across = abs(d.y - floor(along * 0.386 + 0.5));
        if (across < 0.6 && along > 0.0 && along < 26.0) sky = lerp(sky, float3(1.0, 1.0, 1.0), amount * (1.0 - along / 26.0) * saturate((0.8 - age) * 4.0));
    }
    return sky;
}

// The closed cloud deck of grey days, in flat pixel steps. Returns rgb and how much it covers.
float4 TI_CloudDeck(float2 px)
{
    float cover = _TICloudLit.w;
    if (cover < 0.02) return float4(0.0, 0.0, 0.0, 0.0);
    float top = _TIView.y + _TIView.w;
    float up = saturate((px.y - _TILightDir.z) / max(1.0, top - _TILightDir.z));
    float2 p = float2((px.x + _TITime.y * 0.10) * 0.011, px.y * 0.036);
    float n = TI_Fbm(p + float2(0.0, 0.0)) * 0.72 + TI_Fbm(p * 2.7 + float2(_TITime.y * 0.0004, 4.0)) * 0.28;
    float edge = lerp(1.05, 0.20, cover) - up * 0.34;
    float body = (n - edge) * 4.2;
    float a = step(0.5, saturate(body + 0.5) + (TI_Bayer(px) - 0.5) * 0.5);
    float above = TI_Fbm(p + float2(_TILightDir.x * 0.05, 0.16));
    float lite = saturate(0.5 + (n - above) * 3.4 + (1.0 - cover) * 0.2);
    float s = TI_Steps(lite, 4.0, TI_Bayer(px));
    float3 c = lerp(_TICloudDark.rgb, lerp(_TICloudDark.rgb, _TICloudLit.rgb, 0.8), s);
    return float4(c, a * saturate(cover * 1.6));
}

float3 TI_Rainbow(float2 px, float3 sky)
{
    if (_TIGround.w < 0.01) return sky;
    float cx = _TISun.x > _TIView.x + _TIView.z * 0.5 ? _TIView.x + _TIView.z * 0.27 : _TIView.x + _TIView.z * 0.73;
    float2 d = px - float2(cx, _TILightDir.z - 62.0);
    float r = length(d);
    float t = (r - 112.0) / 15.0;
    if (t < 0.0 || t > 1.0) return sky;
    t = TI_Steps(t, 6.0, TI_Bayer(px) * 0.6 + 0.2);
    float3 c = TI_ToRgb(float3(lerp(0.76, 0.0, t), 0.75, 1.0));
    float a = _TIGround.w * saturate((px.y - _TILightDir.z + 10.0) / 30.0) * smoothstep(0.0, 0.12, t + 0.06);
    // Warm bands take the blue out of the sky, or they would turn grey on it.
    return lerp(sky, sky * lerp(float3(0.80, 0.80, 0.84), float3(0.92, 0.70, 0.52), smoothstep(0.45, 0.85, t)) + c * float3(0.34, 0.27, 0.26), a * 0.78);
}

float TI_BoltShape(float2 px, float x0, float seed)
{
    float top = _TIView.y + _TIView.w, h = _TILightDir.z - 6.0;
    float t = (top - px.y) / max(1.0, top - h);
    float seg = floor(t * 7.0), f = frac(t * 7.0);
    float a = (TI_Hash1(seed + seg) - 0.5) * 34.0 * min(1.0, seg), b = (TI_Hash1(seed + seg + 1.0) - 0.5) * 34.0;
    float x = x0 + lerp(a, b, f);
    float trunk = step(abs(px.x - x), t < 0.55 ? 1.1 : 0.6);
    // One branch
    float bt = t - 0.38;
    float bx = x0 + (TI_Hash1(seed + 3.0) - 0.5) * 34.0 + (TI_Hash1(seed + 20.0) > 0.5 ? 1.0 : -1.0) * bt * 90.0 + (TI_Hash1(seed + 30.0 + floor(t * 13.0)) - 0.5) * 7.0;
    return max(trunk, step(0.0, bt) * step(bt, 0.34) * step(abs(px.x - bx), 0.6) * 0.8);
}

float3 TI_Aurora(float2 px, float3 sky)
{
    float a = _TIBolt.w;
    if (a < 0.01) return sky;
    float top = _TIView.y + _TIView.w;
    float x = px.x * 0.012 + _TITime.x * 0.02;
    float wave = TI_Noise(float2(x, 1.0)) * 26.0 + TI_Noise(float2(x * 3.1, 6.0)) * 9.0;
    float base = _TILightDir.z + 16.0 + wave;
    float u = (px.y - base) / 34.0;
    float ray = 0.55 + 0.45 * TI_Noise(float2(px.x * 0.16 + _TITime.x * 0.3, 2.0));
    float v = step(0.0, u) * saturate(1.0 - u) * ray * smoothstep(0.35, 0.7, TI_Noise(float2(px.x * 0.008 - _TITime.x * 0.013, 9.0)));
    float3 c = lerp(float3(0.30, 0.95, 0.62), float3(0.55, 0.42, 0.95), saturate(u));
    return sky + c * TI_Steps(v, 6.0, TI_Bayer(px)) * a * 0.55;
}

// Rays of the sun: flat wedges fanning out from it. Drawn in the sky, so mountains and clouds stand in front of them
// and the light comes from behind the ridge. Strongest while the sun is low.
float TI_SunRays(float2 px)
{
    float power = _TIGlow.w * _TISun.w * _TIAir.w * (1.0 - saturate(_TICloudLit.w * 1.3 - 0.2));
    if (power < 0.01) return 0.0;
    float2 d = px - _TISun.xy;
    float r = length(d);
    float ang = atan2(d.x, d.y); // the seam points straight down, behind the land
    float t = _TITime.x;
    float broad = smoothstep(0.50, 0.62, TI_Noise(float2(ang * 4.6 + t * 0.012, 1.0)));
    float thin = smoothstep(0.56, 0.66, TI_Noise(float2(ang * 11.0 - t * 0.021, 4.0)));
    float glimmer = 0.75 + 0.25 * TI_Noise(float2(ang * 3.0, t * 0.22));
    float high = _TISun.z * 52.0 - 3.0; // by the hour, not in px: the sky can be low or high
    float reach = lerp(205.0, 85.0, saturate(high / 60.0));
    float fall = saturate(1.0 - r / reach);
    float low = 1.0 - smoothstep(28.0, 62.0, high);
    return saturate((broad * 0.62 + thin * 0.38) * fall * (0.35 + 0.65 * fall) * glimmer * (0.18 + 0.82 * low) * power * 1.05);
}

float3 TI_Sky(float2 px)
{
    // Under the hills: where two layers leave a gap, a field shows through and not the sky.
    if (px.y < _TILightDir.z - 30.0)
    {
        float3 field = float3(0.62, 0.43, 0.22);
        field = lerp(lerp(field, TI_Midday(field), _TISkyTop.w), float3(0.80, 0.86, 0.96), _TIGround.y);
        return field * (_TIAmbient.rgb + _TIKey.rgb * _TIKey.w * 0.6);
    }
    float3 c = TI_SkyGradient(px);
    float cover = _TICloudLit.w;
    float hidden = saturate(cover * 1.35 - 0.2);
    // No stars in front of the dark part of the moon
    float2 onMoon = px - floor(_TIMoon.xy) - 0.5;
    c = TI_Stars(px, c, _TIMoon.w > 0.5 && dot(onMoon, onMoon) < 119.0 ? 1.0 : hidden);
    c = TI_Aurora(px, c);
    float moon = 0.0;
    if (_TIMoon.w > 0.01) c = TI_MoonDisc(px, c, moon);

    // Sun: glow in flat rings, then the disc
    float clear = 1.0 - hidden * 0.85;
    float spread = TI_SunSpread(px) * _TIGlow.w * step(0.01, _TISun.w);
    float g = TI_Steps(saturate(spread), 12.0, TI_SkyDither(px)) * clear;
    c = lerp(c, max(c, _TIGlow.rgb), saturate(g * 1.15));
    float beams = TI_Steps(TI_SunRays(px), 7.0, 0.5 + (TI_SkyDither(px) - 0.5) * 0.35);
    c = lerp(c, lerp(_TIGlow.rgb, float3(1.0, 0.96, 0.82), 0.55), beams * 0.80);
    float R = lerp(12.5, 8.5, _TISun.z);
    float2 d = px - floor(_TISun.xy) - 0.5;
    float r = length(d);
    float seen = _TISun.w * clear;
    if (r < R + 3.0) c = lerp(c, lerp(_TIGlow.rgb, float3(1.0, 1.0, 1.0), 0.35), seen * 0.55 * step(TI_Bayer(px), 0.6));
    if (r < R) c = lerp(c, lerp(_TIGlow.rgb, float3(1.0, 0.99, 0.92), lerp(0.62, 0.95, _TISun.z)), seen);

    c = TI_Rainbow(px, c);
    float4 deck = TI_CloudDeck(px);
    c = lerp(c, deck.rgb, deck.a);
    if (_TIBolt.z > 0.01) c = lerp(c, float3(0.97, 0.97, 1.0), TI_BoltShape(px, _TIBolt.x, _TIBolt.y) * _TIBolt.z);
    c += float3(0.42, 0.44, 0.58) * _TISkyLow.w * (0.35 + deck.a * 0.5);
    return c;
}

// ---------------------------------------------------------------- Light on the land and the train

// open = how open the pixel is towards the left / up / right (1 = at the edge, 0 = deep behind the ridge),
//        and how high it is in its sprite (x 128 px). Made once per sprite by the light map.
// kind: 0 land painted in evening light, 0.75 things without windows (balloons, birds), 1 things in neutral colours (train, station), 2 clouds.
// far: 0 at the rails .. 1 the farthest mountains. land = the pixel's place in the layer (px), texel = in its sprite.
float4 TI_LightCloud(float4 art, float4 open, float flip, float far, float2 world)
{
    float3 c = art.rgb;
    float a = art.a, dith = 0.5;
    if (flip < 0.0) open.xyz = open.zyx;
    // Clouds: their light and shade parts take the sky's colours; the edge towards the light shines.
    float l = smoothstep(0.62, 0.93, TI_Lum(c));
    float edge = max(open.x * saturate(-_TILightDir.x), max(open.z * saturate(_TILightDir.x), open.y * 0.75));
    l = saturate(l * 0.82 + smoothstep(0.86, 0.98, edge) * 0.45);
    // Under a closed sky they are dark rain clouds with a little light on top, not white ones.
    float closed = smoothstep(0.45, 0.95, _TICloudLit.w);
    l = lerp(l, 0.05 + l * 0.50, closed);
    float3 cl = lerp(_TICloudDark.rgb, _TICloudLit.rgb, TI_Steps(l, 5.0, dith));
    cl *= 1.0 - 0.15 * closed;
    float near = TI_SunSpread(world) * _TIGlow.w * _TISun.w;
    cl = lerp(cl, _TIGlow.rgb, saturate(near * 0.7) * (0.35 + 0.65 * l));
    cl = lerp(cl, _TIHaze.rgb, far * _TIHaze.w * 0.35);
    cl += float3(0.40, 0.42, 0.52) * _TISkyLow.w * l;
    return float4(max(cl, 0.012), a);
    
}

float4 TI_LightThing(float4 art, float3 paint, float4 open, float flip, float kind, float far, float2 land, float2 texel, float2 world, float ground, float pane, float2 life)
{
    float3 c = art.rgb;
    float a = art.a;
    float dith = kind > 0.5 ? 0.5 : TI_Bayer(texel);
    float night = _TIAmbient.w;
    if (flip < 0.0) open.xyz = open.zyx;

    // Lamps: their painted glow only shows in the dark.
    float lamp = 0.0;
    if (kind < 0.5 && a < 0.97 && a > 0.001 && TI_Lum(c) > 0.78) { lamp = 1.0; a = saturate(a * 1.7) * smoothstep(0.12, 0.5, night); }
    float glass = TI_HasWindows(kind) ? max(_GlassPaint.a > 0.5 ? 0.0 : smoothstep(0.20, 0.25, paint.b - paint.r), pane) : 0.0; // paint: before the tint, so a blue tint makes no windows. pane: a reflection painted on glass, found by the shader

    if (kind < 0.5 && _TISkyTop.w > 0.002) c = lerp(c, TI_Midday(c), _TISkyTop.w);

    // Snow lies where the pixel is open to the sky, first on what is painted light.
    float snow = _TIGround.y;
    if (snow > 0.01)
    {
        if (kind < 0.5) c = lerp(c, TI_Lum(c) * float3(0.62, 0.80, 0.84), snow * 0.72); // what still shows is dark and cold, not summer green
        float bare = TI_Noise(land * float2(0.10, 0.24)) * 0.55 + TI_Lum(art.rgb) * 0.45;
        float woods = smoothstep(0.30, 0.42, TI_Lum(art.rgb)); // needles stay dark under their caps
        float deep = kind > 0.5 ? 0.0 : woods * smoothstep(1.02 - snow * 0.95, 1.10 - snow * 0.72, bare + open.y * 0.35);
        float cap = smoothstep(1.0 - snow * (kind > 0.5 ? 0.075 : 0.20), 1.0 - snow * (kind > 0.5 ? 0.030 : 0.09), open.y + (dith - 0.5) * 0.02);
        if (ground > 0.5) { cap = 0.0; deep = smoothstep(1.0 - snow * 0.98, 1.08 - snow * 0.80, bare + 0.16); }
        float white = step(0.5, max(cap, deep) + (dith - 0.5) * 0.35);
        float ink = TI_Lum(art.rgb) + (open.y - 0.6) * 0.16 + (dith - 0.5) * 0.05; // the drawing shows through as blue shade
        float3 sn = ink > 0.60 ? float3(0.93, 0.95, 0.99) : (ink > 0.47 ? float3(0.80, 0.86, 0.96) : float3(0.66, 0.74, 0.90));
        c = lerp(c, sn, white * (1.0 - lamp));
    }

    // Sunlight: raking over the ridges when it is low, from above at noon.
    float side = lerp(open.x, open.z, saturate(_TILightDir.x * 2.5 + 0.5));
    float up = _TILightDir.y;
    float high = open.y * 0.40 + (open.x + open.z) * 0.30;
    float expose = lerp(side, high, saturate(up * 1.15));
    expose = kind > 0.5 ? lerp(0.45, 1.0, smoothstep(0.35, 0.98, lerp(side, open.y, 0.45))) : smoothstep(0.08, 0.92, expose);
    if (ground > 0.5) expose = 0.62;
    float shade = 0.0;
    if (kind < 0.5 && _TICloudDark.w > 0.01)
    {
        // Shadows of clouds wander over the hills with the wind.
        float2 sp = float2((land.x + _TITime.y * 0.55) * 0.0062, land.y * 0.020 + far * 9.0);
        shade = smoothstep(0.49, 0.58, TI_Fbm(sp) + (dith - 0.5) * 0.05) * _TICloudDark.w;
    }
    float key = TI_Steps(expose, 5.0, dith) * (1.0 - shade);
    float rim = smoothstep(0.945, 0.985, max(side * (1.0 - up), open.y * 0.98)) * (1.0 - shade) * (ground > 0.5 ? 0.0 : 1.0);

    float3 keyLight = _TIKey.rgb * _TIKey.w;
    float3 light = (_TIAmbient.rgb + keyLight * key) * (1.0 - 0.14 * shade);
    // A biome that keeps its painted colours (autumn) gets bright or dark light, but hardly any blue: that turned its gold to olive.
    float keep = kind < 0.5 ? 1.0 - _TIAir.z : 0.0;
    light = lerp(light, TI_Lum(light) * float3(1.10, 1.0, 0.84), keep * lerp(0.88, 0.22, night) * (1.0 - snow));
    // At night colours fade before they darken.
    float grey = TI_Lum(c);
    c = lerp(c, float3(grey, grey, grey) * float3(0.86, 0.95, 1.12), night * lerp(0.45, 0.25, keep));

    // Wet things are darker and catch the sky.
    float wet = _TIGround.x;
    c *= lerp(1.0, kind > 0.5 ? 0.90 : 0.80, wet);
    float3 lite = c * light;
    lite += c * keyLight * rim * (kind > 0.5 ? 0.35 : 0.55) + keyLight * rim * 0.10 * _TIGlow.w;
    if (wet > 0.05)
    {
        if (ground > 0.5)
        {
            float puddle = smoothstep(0.60, 0.63, TI_Noise(land * float2(0.033, 0.20)) * 0.7 + TI_Noise(land * float2(0.10, 0.5) + 5.0) * 0.35 + wet * 0.10 - 0.09) * smoothstep(0.35, 0.8, wet);
            float ripple = TI_Noise(float2(land.x * 0.35, land.y * 1.7 + _TITime.x * 1.6));
            float3 mirror = lerp(_TISkyLow.rgb, _TISkyMid.rgb, 0.35 + 0.3 * TI_Steps(ripple, 3.0, dith));
            lite = lerp(lite, lerp(lite, mirror, 0.62), puddle);
        }
        else lite += _TISkyMid.rgb * smoothstep(0.93, 0.985, open.y) * wet * 0.22;
        // Drops bursting on roofs and edges
        if (_TIWeather.x > 0.02 && open.y > 0.955 && far < 0.35)
        {
            float beat = floor(_TITime.x * 14.0);
            if (TI_Hash(texel + beat * 7.0) < _TIWeather.x * 0.16) lite = lerp(lite, _TISkyLow.rgb + 0.2, 0.75);
        }
    }

    // Windows light up at dusk. Windows painted yellow (houses, stations) keep their light at night.
    float yellow = TI_HasWindows(kind) ? TI_IsYellowWindow(paint) : 0.0;
    yellow *= smoothstep(0.10, 0.45, night);
    float3 room = float3(0.15, 0.12, 0.17); // a dark room behind the glass: what a window dims towards
    lite = lerp(lite, lerp(room, TI_MellowWindow(art.rgb), life.x), yellow);
    float shine = yellow;
    if (glass > 0.0)
    {
        float on = TI_WindowsOn() * glass;
        lite = lerp(lite, lerp(room, TI_ROOM_LIGHT, life.x), on); // one colour: the reflections of the day are gone when it shines from inside
        shine = max(shine, on);
    }
    lite = lerp(lite, float3(0.17, 0.10, 0.09), shine * life.y * _TILifePeople.w); // someone in front of the light
    if (lamp > 0.5) lite = float3(1.0, 0.86, 0.56);

    // Air: far things take the colour of the horizon, more in haze and rain.
    float air = saturate(far * far * _TIHaze.w + far * _TIWeather.w * 0.75 + far * _TIWeather.x * 0.30);
    float nearSun = TI_SunSpread(world) * _TIGlow.w * _TISun.w;
    float3 haze = lerp(_TIHaze.rgb, _TIGlow.rgb, saturate(nearSun * 0.25));
    // Land in front of the sun: its body is in its own shade, only the edge catches fire.
    lite *= 1.0 - 0.20 * saturate(nearSun * 1.4) * saturate(far * 1.6);
    lite = lerp(lite, haze, air * (1.0 - lamp));
    float fire = smoothstep(0.955, 0.985, open.y) * saturate(nearSun * 1.7) * smoothstep(0.42, 0.75, far) * (1.0 - _TISun.z * 0.7);
    lite = lerp(lite, lerp(_TIGlow.rgb, float3(1.0, 0.93, 0.74), 0.50), fire * 0.85 * (ground > 0.5 ? 0.0 : 1.0));
    lite += float3(0.34, 0.37, 0.50) * _TISkyLow.w * (0.35 + 0.65 * open.y) * (1.0 - far * 0.5);
    return float4(max(lite, 0.012), a);
}

// paint: the colour in the picture itself, art: the same with the Image's tint. life: x how bright its window is now, y someone in front of the light.
float4 TI_Light(float4 art, float3 paint, float4 open, float flip, float kind, float far, float2 land, float2 texel, float2 world, float ground, float pane, float2 life)
{
    float4 r;
    if (kind > 1.5) r = TI_LightCloud(art, open, flip, far, world);
    else r = TI_LightThing(art, paint, open, flip, kind, far, land, texel, world, ground, pane, life);
    return r;
}

// How far a pixel of a tree or grass is pushed aside by the wind (whole px). high = height in its sprite (px).
float TI_Sway(float2 land, float high, float strength)
{
    float w = abs(_TIWeather.z);
    float gust = TI_Noise(float2(land.x * 0.012 - _TITime.y * 0.012, 3.0));
    float bend = high * high * 0.0016 * strength;
    float s = sin(_TITime.x * (1.6 + 2.2 * w) + land.x * 0.07) * (0.35 + 0.65 * w) + _TIWeather.z * (0.6 + 1.2 * gust);
    return floor(bend * s * (0.35 + 1.4 * w) + 0.5);
}

// ---------------------------------------------------------------- Glow over the far land

float4 TI_SunVeil(float2 px)
{
    // In front of the hills only a breath of light close to the sun: the mountains stay solid.
    float s = TI_SunSpread(px);
    float v = s * s * _TIGlow.w * _TISun.w * (1.0 - saturate(_TICloudLit.w * 1.2 - 0.2));
    v = TI_Steps(saturate(v), 14.0, TI_Bayer(px));
    return float4(_TIGlow.rgb, v * 0.13 * (1.0 - _TISun.z * 0.6));
}

// ---------------------------------------------------------------- Rain, snow, leaves, mist

// One sheet of rain. size = px between drops, len = length of a streak, speed = how much faster than _TITime.z.
float TI_RainSheet(float2 px, float size, float len, float speed, float seed, float amount)
{
    float slant = clamp(_TIWeather.z * 0.55 + _TIAir.y, -1.15, 1.15) + 0.04;
    float x = px.x + _TIWorld.y * speed - (px.y - _TIView.y) * slant; // near rain passes faster than far rain, like the land
    float col = floor(x);
    float h = TI_Hash1(col + seed * 113.0);
    float y = px.y + _TITime.z * speed * (0.86 + 0.28 * h) + h * 977.0;
    float period = size * (0.8 + 0.6 * TI_Hash1(col * 1.7 + seed));
    float cell = floor(y / period), f = y - cell * period;
    float on = step(TI_Hash(float2(col, cell) + seed), amount);
    return on * step(f, len) * (0.45 + 0.55 * f / len);
}

float TI_Splash(float2 px, float amount, float seed)
{
    // Small crowns where drops hit the ground: a dot, then two drops flying apart.
    float2 size = float2(9.0, 5.0);
    float beat = _TITime.x * 5.0;
    float2 cell = floor(px / size);
    float off = TI_Hash(cell + seed);
    float t = beat + off * 7.0, turn = floor(t), age = t - turn;
    if (TI_Hash(cell + turn * 3.1 + seed) > amount * 0.26) return 0.0;
    float2 at = float2(2.0 + floor(TI_Hash(cell + turn + 1.0) * 5.0), floor(TI_Hash(cell + turn + 2.0) * 3.0));
    float2 q = floor(px) - cell * size - at;
    if (age < 0.3) return step(abs(q.x), 0.4) * step(abs(q.y), 0.4);
    if (age < 0.65) return step(abs(abs(q.x) - 1.0), 0.4) * step(abs(q.y - 1.0), 0.4);
    return 0.0;
}

float TI_SnowSheet(float2 px, float size, float big, float speed, float seed, float amount)
{
    float2 p = px;
    p.x += _TIAir.x * speed * 0.8 + _TIWorld.x * (0.25 + 0.75 * speed) + sin(_TITime.x * 0.7 + seed) * 3.0;
    p.y += _TITime.w * speed;
    float2 cell = floor(p / size);
    float h = TI_Hash(cell + seed);
    if (h > amount) return 0.0;
    float sway = sin(_TITime.x * (0.8 + h * 1.4) + h * 40.0) * size * 0.16;
    float2 at = float2(0.2 + 0.6 * TI_Hash(cell + seed + 3.0), 0.2 + 0.6 * TI_Hash(cell + seed + 6.0)) * size + float2(sway, 0.0);
    float2 q = floor(p - cell * size) - floor(at);
    float r = TI_Hash(cell + seed + 9.0) < 0.4 ? big : big - 1.0;
    return step(0.0, q.x) * step(q.x, r) * step(0.0, q.y) * step(q.y, r) * (q.x * q.y > 0.5 && r > 1.5 && q.x > 1.5 && q.y > 1.5 ? 0.0 : 1.0);
}

float4 TI_Leaves(float2 px, float speed, float size, float seed, float amount)
{
    float2 p = px;
    p.x += _TIAir.x * speed + _TIWorld.x * (0.2 + 0.8 * speed);
    float2 cell = floor(p / size);
    float h = TI_Hash(cell + seed);
    if (h > amount) return float4(0.0, 0.0, 0.0, 0.0);
    float t = _TITime.x * (1.3 + h * 5.0) + h * 80.0;
    float2 at = float2(0.5, 0.5) * size + float2(cos(t * 0.6) * 3.0, sin(t) * size * 0.24 + sin(t * 0.37) * size * 0.12);
    float2 q = floor(p - cell * size - at);
    float turn = floor(frac(t * 0.8) * 4.0);
    float on = 0.0;
    if (turn < 0.5) on = step(abs(q.y), 0.1) * step(-0.1, q.x) * step(q.x, 1.1);
    else if (turn < 1.5) on = (q.x == q.y && q.x > -0.1 && q.x < 1.1) ? 1.0 : 0.0;
    else if (turn < 2.5) on = step(abs(q.x), 0.1) * step(-0.1, q.y) * step(q.y, 1.1);
    else on = (q.x == -q.y && q.x > -0.1 && q.x < 1.1) ? 1.0 : 0.0;
    float k = TI_Hash(cell + seed + 2.0);
    float3 evening = k < 0.35 ? float3(0.86, 0.52, 0.18) : (k < 0.7 ? float3(0.93, 0.74, 0.28) : float3(0.72, 0.32, 0.18));
    float3 day = k < 0.5 ? float3(0.55, 0.72, 0.26) : float3(0.80, 0.80, 0.34);
    float3 c = lerp(evening, day, _TISkyTop.w * 0.8) * (_TIAmbient.rgb + _TIKey.rgb * _TIKey.w * 0.7);
    return float4(c, on);
}

// Long thin lines of wind that curl a little.
float TI_WindLines(float2 px, float seed)
{
    float w = saturate((abs(_TIWeather.z) - 0.35) * 1.7);
    if (w < 0.01) return 0.0;
    px.x += _TIWorld.x;
    float y0 = px.y + sin((px.x + _TIAir.x * 1.4) * 0.028 + seed) * 4.0;
    float lane = floor(y0 / 13.0), f = floor(y0 - lane * 13.0);
    float x = px.x + _TIAir.x * (1.5 + 0.7 * TI_Hash1(lane + seed));
    float seg = floor(x / 210.0), u = frac(x / 210.0);
    float h = TI_Hash(float2(seg, lane) + seed);
    if (h > 0.30 * w || f != floor(3.0 + h * 20.0)) return 0.0;
    float a = saturate(u * 5.0) * saturate((0.55 - u) * 5.0);
    return step(TI_Bayer(px), a) * 0.34 * w;
}

float TI_Mist(float2 px, float scale, float rise, float seed, float deep)
{
    float n = TI_Fbm(float2((px.x + _TIAir.x * 0.12 * scale + _TIWorld.x * deep) * 0.010 / scale + seed, px.y * 0.045 / scale - seed));
    float low = saturate(1.0 - (px.y - rise) / 62.0);
    return saturate((n * 1.3 - 0.35) * low * 1.5 + low * low * 0.35);
}

// Over the scenery, behind the train.
float4 TI_WeatherFar(float2 px)
{
    float4 o = float4(0.0, 0.0, 0.0, 0.0);
    float3 bright = lerp(_TISkyLow.rgb, _TICloudLit.rgb, 0.4);
    float fog = _TIWeather.w;
    if (fog > 0.01)
    {
        float m = TI_Steps(TI_Mist(px, 1.6, _TILightDir.z - 34.0, 2.0, 0.45) * fog * 1.15, 8.0, TI_Bayer(px));
        o = float4(lerp(_TIHaze.rgb, _TISkyLow.rgb, 0.35), m * 0.88);
    }
    float rain = _TIWeather.x;
    if (rain > 0.01)
    {
        float gust = 0.72 + 0.5 * TI_Noise(float2((px.x + _TIWorld.x * 0.6) * 0.006 + _TIAir.x * 0.004, _TITime.x * 0.35));
        float veil = TI_Steps(TI_Noise(float2((px.x + _TIWorld.x * 0.5 - px.y * (_TIWeather.z * 0.55 + _TIAir.y + 0.04)) * 0.018 + _TIAir.x * 0.004, _TITime.x * 0.12)) * rain * 0.55, 6.0, TI_Bayer(px));
        o = lerp(o, float4(_TIHaze.rgb, 1.0), veil * 0.42 * (1.0 - o.a));
        o.a = max(o.a, veil * 0.42);
        float r = max(TI_RainSheet(px, 26.0, 4.0, 0.62, 1.0, rain * 0.62 * gust) * 0.30, TI_RainSheet(px, 34.0, 6.0, 0.80, 2.0, rain * 0.55 * gust) * 0.42);
        o = r > o.a * 0.6 ? float4(lerp(o.rgb * step(0.01, o.a) + bright * step(o.a, 0.01), bright + 0.12, 0.85), saturate(o.a + r)) : o;
    }
    float snow = _TIWeather.y;
    if (snow > 0.01)
    {
        float s = max(TI_SnowSheet(px, 9.0, 1.0, 0.45, 11.0, snow * 0.55), TI_SnowSheet(px, 13.0, 1.0, 0.66, 12.0, snow * 0.60));
        float3 w = float3(0.93, 0.95, 1.0) * saturate(_TIAmbient.rgb * 0.9 + _TIKey.rgb * _TIKey.w * 0.5 + 0.12);
        if (s > 0.5) o = float4(w, 0.82);
    }
    float4 l = TI_Leaves(px, 1.0, 31.0, 21.0, _TIGround.z * 0.85);
    if (l.a > 0.5) o = l;
    return o;
}

// In front of the train.
float4 TI_WeatherNear(float2 px, float railY)
{
    float4 o = float4(0.0, 0.0, 0.0, 0.0);
    float3 bright = lerp(_TISkyLow.rgb, float3(0.90, 0.95, 1.0), 0.45) * lerp(1.0, 0.62, _TIAmbient.w);
    float fog = _TIWeather.w;
    if (fog > 0.01)
    {
        float m = TI_Steps(TI_Mist(px, 2.6, 6.0, 7.0, 1.0) * fog * 0.62, 20.0, TI_Bayer(px));
        o = float4(lerp(_TIHaze.rgb, _TISkyLow.rgb, 0.3), m * 0.8);
    }
    float rain = _TIWeather.x;
    if (rain > 0.01)
    {
        float gust = 0.72 + 0.5 * TI_Noise(float2((px.x + _TIWorld.x) * 0.006 + _TIAir.x * 0.004 + 3.0, _TITime.x * 0.35));
        float r = max(TI_RainSheet(px, 62.0, 11.0, 1.15, 3.0, rain * 0.46 * gust) * 0.46, TI_RainSheet(px, 90.0, 17.0, 1.5, 4.0, rain * 0.30 * gust) * 0.42);
        if (px.y < railY + 3.0) r = max(r, TI_Splash(float2(floor(px.x + _TIWorld.x) + 0.5, px.y), rain, 31.0) * 0.72);
        if (r > 0.02) o = float4(bright, max(o.a, r));
    }
    float snow = _TIWeather.y;
    if (snow > 0.01)
    {
        float s = max(TI_SnowSheet(px, 21.0, 2.0, 1.0, 13.0, snow * 0.50), TI_SnowSheet(px, 37.0, 3.0, 1.45, 14.0, snow * 0.36));
        float3 w = float3(0.96, 0.97, 1.0) * saturate(_TIAmbient.rgb + _TIKey.rgb * _TIKey.w * 0.55 + 0.15);
        if (s > 0.5) o = float4(w, 0.95);
    }
    float line_ = TI_WindLines(px, 5.0);
    if (line_ > o.a) o = float4(lerp(_TISkyLow.rgb, float3(1.0, 1.0, 1.0), 0.6), line_);
    float4 l = TI_Leaves(px, 1.45, 58.0, 22.0, _TIGround.z * 0.75);
    if (l.a > 0.5) o = l;
    return o;
}

// The locomotive's lamp: a cone whose light fades out smoothly (no dots), thicker in rain, snow and fog. p = px from the lamp, x ahead.
float4 TI_Beam(float2 p)
{
    float on = smoothstep(0.22, 0.55, _TIAmbient.w + _TIWeather.w * 0.25 + _TIWeather.x * 0.10);
    if (on < 0.01) return float4(0.0, 0.0, 0.0, 0.0);
    float w = 2.0 + max(p.x, 0.0) * 0.20;
    float across = abs(p.y + p.x * 0.05) / w;
    float v = smoothstep(0.0, 1.0, 1.0 - across) * exp(-p.x / 82.0) * smoothstep(0.0, 1.0, (262.0 - p.x) / 160.0) * step(0.0, p.x); // gone before the picture ends
    float thick = 0.42 + 0.30 * _TIWeather.w + 0.22 * _TIWeather.x + 0.15 * _TIWeather.y;
    float core = exp(-dot(p, p) / 30.0); // the shine around the lamp itself, also behind it
    v = saturate(v * thick + core * 0.9);
    return float4(1.0, 0.88, 0.60, v * on * 0.85);
}

// ---------------------------------------------------------------- Unity's side

float4x4 _TIWorldToPx; // world position -> px of the strip's world (0,0 = its lower left corner)
float4x4 _TIPxToWorld;

// These run in a linear project: textures arrive linear, the maths above is in sRGB.
float3 TI_In(float3 c)
{
#ifdef UNITY_COLORSPACE_GAMMA
    return c;
#else
    c = max(c, 0.0);
    return lerp(c * 12.92, 1.055 * pow(max(c, 1e-6), 1.0 / 2.4) - 0.055, step(0.0031308, c));
#endif
}

float3 TI_Out(float3 c)
{
#ifdef UNITY_COLORSPACE_GAMMA
    return max(c, 0.0);
#else
    c = max(c, 0.0);
    return lerp(c / 12.92, pow((c + 0.055) / 1.055, 2.4), step(0.04045, c));
#endif
}

#endif
