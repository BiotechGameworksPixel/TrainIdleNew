using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>Gives the raster the pixels of a texture (the game reads unreadable textures through the GPU).</summary>
    public interface IMapPixelSource
    {
        /// <summary>Whole-texture pixels, bottom-up rows (like Texture2D.GetPixels32).</summary>
        bool GetPixels(Texture2D texture, out Color32[] pixels, out int width, out int height);
    }

    /// <summary>Uses Texture2D.GetPixels32 (only readable textures).</summary>
    public sealed class ReadableTextureSource : IMapPixelSource
    {
        private readonly Dictionary<Texture2D, (uint upd, Color32[] px)> cache = new Dictionary<Texture2D, (uint, Color32[])>();

        public bool GetPixels(Texture2D t, out Color32[] pixels, out int width, out int height)
        {
            pixels = null; width = height = 0;
            if (t == null || !t.isReadable) return false;
            if (!cache.TryGetValue(t, out var c) || c.upd != t.updateCount) { c = (t.updateCount, t.GetPixels32()); cache[t] = c; }
            pixels = c.px; width = t.width; height = t.height;
            return true;
        }
    }

    /// <summary>
    /// Draws a <see cref="MapDef"/> as pixel art: one pixel per <see cref="MapDef.pixelSize"/> map units. Areas (with
    /// wobbly natural edges, borders, patterns), lakes with shores, rivers/roads, sprites (resampled onto the grid, so
    /// any sprite becomes map pixel art), names in the pixel font, then colour grading (brightness, saturation, palette).
    /// Pure CPU, so the game, the Map Maker and the tests all produce the same image.
    /// Pixel (0,0) = bottom-left of the map.
    /// </summary>
    public sealed class MapRaster
    {
        public Color32[] Pixels = new Color32[0];
        public int Width, Height;
        public float PixelSize { get; private set; } = 1f;
        public Vector2 Origin { get; private set; }

        public bool ShowAreas = true, ShowLines = true, ShowProps = true, ShowLabels = true;
        /// <summary>Use this pixel size instead of the map's (preview).</summary>
        public float PixelSizeOverride;

        private int[] owner = new int[0];
        private byte[] scratch = new byte[0];
        private readonly List<Vector2> poly = new List<Vector2>();
        private readonly List<Vector2> path = new List<Vector2>();
        private readonly List<float> pathDist = new List<float>();
        private readonly List<int> order = new List<int>();

        // ------------------------------------------------------------------ Coordinates

        public Vector2 PixelCenter(int x, int y) => Origin + new Vector2((x + 0.5f) * PixelSize, (y + 0.5f) * PixelSize);
        public Vector2 ToPixel(Vector2 map) => (map - Origin) / PixelSize;

        // ------------------------------------------------------------------ Render

        public void Render(MapDef map, IMapPixelSource src)
        {
            if (map == null) return;
            PixelSize = Mathf.Max(0.25f, PixelSizeOverride > 0f ? PixelSizeOverride : map.pixelSize);
            Width = Mathf.Clamp(Mathf.CeilToInt(map.size.x / PixelSize - 0.001f), 1, 2048);
            Height = Mathf.Clamp(Mathf.CeilToInt(map.size.y / PixelSize - 0.001f), 1, 2048);
            Origin = -map.size * 0.5f;
            int n = Width * Height;
            if (Pixels.Length != n) Pixels = new Color32[n];
            if (owner.Length != n) owner = new int[n];
            System.Array.Clear(owner, 0, n);

            // Background
            Color32 bg = map.background;
            PatternSampler bgPat = PatternSampler.From(map.backgroundPattern, src);
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    Pixels[y * Width + x] = bgPat.Valid ? Blend(bg, bgPat.At(x, y)) : bg; // texture over the colour (its transparent pixels show the colour)

            if (ShowAreas)
            {
                for (int i = 0; i < map.areas.Count; i++) FillArea(map.areas[i], i + 1, src);
                for (int i = 0; i < map.areas.Count; i++) AreaEdges(map.areas[i], i + 1);
            }
            if (ShowLines) foreach (MapLine l in map.lines) if (l == null || l.kind != MapLineKind.Border) DrawLine(l);
            if (ShowProps) DrawProps(map, src);
            if (ShowLines) foreach (MapLine l in map.lines) if (l != null && l.kind == MapLineKind.Border) DrawLine(l); // over the painted ground
            if (ShowLabels)
            {
                foreach (MapArea a in map.areas)
                    if (a != null && !a.hidden && a.showLabel && !string.IsNullOrEmpty(a.name))
                        DrawText(a.name, a.Centroid() + a.labelOffset, 1, new Color(0.16f, 0.13f, 0.12f, 0.9f), new Color(1f, 1f, 1f, 0.45f));
                foreach (MapLabel l in map.labels)
                    if (l != null && !l.hidden) DrawText(l.text, l.position, l.size, l.color, l.shadow);
            }
            Grade(map);
        }

        /// <summary>Index into <see cref="MapDef.areas"/> drawn on top at pixel (x, y), or -1.</summary>
        public int AreaIndexAt(int x, int y) => x < 0 || y < 0 || x >= Width || y >= Height ? -1 : owner[y * Width + x] - 1;

        // ------------------------------------------------------------------ Areas

        private void FillArea(MapArea a, int id, IMapPixelSource src)
        {
            if (a == null || a.hidden || a.points == null || a.points.Count < 3) return;
            // Nothing to see (an area that only names a region over a painted ground): don't test every pixel for it.
            if (a.fill.a <= 0f && a.pattern == null && a.border.a <= 0.001f && a.shore.a <= 0.001f) return;
            MapGeometry.Outline(a.points, a.smooth, 8, poly);
            Rect b = BoundsOf(poly);
            float wob = a.edgeWobble * PixelSize;
            b.xMin -= wob; b.yMin -= wob; b.xMax += wob; b.yMax += wob;
            PixelRange(b, out int x0, out int y0, out int x1, out int y1);
            PatternSampler pat = PatternSampler.From(a.pattern, src);
            Color32 fill = a.fill;
            Color32 pt = a.patternTint;
            float cell = Mathf.Max(1f, a.wobbleSize);
            int seed = id * 7919;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 p = PixelCenter(x, y);
                    if (wob > 0f)
                        p += new Vector2(Noise(x / cell, y / cell, seed), Noise(x / cell, y / cell, seed + 101)) * wob;
                    if (!MapGeometry.Contains(poly, p)) continue;
                    int i = y * Width + x;
                    Color32 c = pat.Valid ? Mul(pat.At(x, y), pt) : fill;
                    if (pat.Valid && pt.a < 255) c = Blend(fill, c);
                    Pixels[i] = c.a >= 255 ? c : Blend(Pixels[i], c);
                    owner[i] = id;
                }
            }
        }

        private void AreaEdges(MapArea a, int id)
        {
            if (a == null || a.hidden) return;
            bool border = a.border.a > 0.001f, shore = a.kind == MapAreaKind.Water && a.shore.a > 0.001f;
            if (!border && !shore) return;
            int r = Mathf.Clamp(a.borderPixels, 1, 4);
            Color32 bc = a.border, sc = a.shore;
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    int i = y * Width + x;
                    bool mine = owner[i] == id;
                    if (border && mine && NearOther(x, y, id, r, true))
                    {
                        if (!a.dashedBorder || ((x + y) / 2) % 2 == 0) Pixels[i] = Blend(Pixels[i], bc);
                    }
                    else if (shore && !mine && NearOther(x, y, id, 1, false))
                        Pixels[i] = Blend(Pixels[i], sc);
                }
            }
        }

        /// <summary>mineInside: is any pixel within r NOT owned by id? else: is any pixel within 1 owned by id (4-neighbours)?</summary>
        private bool NearOther(int x, int y, int id, int r, bool mineInside)
        {
            if (!mineInside)
            {
                return (x > 0 && owner[y * Width + x - 1] == id) || (x < Width - 1 && owner[y * Width + x + 1] == id)
                    || (y > 0 && owner[(y - 1) * Width + x] == id) || (y < Height - 1 && owner[(y + 1) * Width + x] == id);
            }
            for (int dy = -r; dy <= r; dy++)
            {
                int yy = y + dy;
                if (yy < 0 || yy >= Height) continue;
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Mathf.Abs(dx) + Mathf.Abs(dy) > r) continue;
                    int xx = x + dx;
                    if (xx < 0 || xx >= Width) continue;
                    if (owner[yy * Width + xx] != id) return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ Lines

        private void DrawLine(MapLine l)
        {
            if (l == null || l.hidden || l.points == null || l.points.Count < 2) return;
            MapGeometry.Path(l.points, l.smooth, 8, path);
            pathDist.Clear();
            float total = 0f;
            pathDist.Add(0f);
            for (int i = 1; i < path.Count; i++) { total += Vector2.Distance(path[i - 1], path[i]); pathDist.Add(total); }
            if (total <= 0f) return;
            // Pixel space
            for (int i = 0; i < path.Count; i++) path[i] = ToPixel(path[i]);
            float maxW = Mathf.Max(l.widthStart, l.widthEnd);
            bool edge = l.edge.a > 0.001f;
            float pad = maxW * 0.5f + (edge ? 1.5f : 0.5f);
            Rect b = BoundsOf(path);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(b.xMin - pad)), y0 = Mathf.Max(0, Mathf.FloorToInt(b.yMin - pad));
            int x1 = Mathf.Min(Width - 1, Mathf.CeilToInt(b.xMax + pad)), y1 = Mathf.Min(Height - 1, Mathf.CeilToInt(b.yMax + pad));
            if (x1 < x0 || y1 < y0) return;
            int bw = x1 - x0 + 1, bh = y1 - y0 + 1;
            if (scratch.Length < bw * bh) scratch = new byte[bw * bh];
            System.Array.Clear(scratch, 0, bw * bh);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float best = float.MaxValue, at = 0f;
                    for (int s = 0; s < path.Count - 1; s++)
                    {
                        float d = MapGeometry.DistanceToSegment(p, path[s], path[s + 1], out float t);
                        if (d < best) { best = d; at = Mathf.Lerp(pathDist[s], pathDist[s + 1], t); }
                    }
                    float w = Mathf.Lerp(l.widthStart, l.widthEnd, at / total) * 0.5f;
                    if (l.dashed && ((int)(at / (PixelSize * 3f))) % 2 == 1) continue;
                    if (best <= Mathf.Max(0.5f, w)) scratch[(y - y0) * bw + (x - x0)] = 2;
                    else if (edge && best <= Mathf.Max(0.5f, w) + 1f) scratch[(y - y0) * bw + (x - x0)] = 1;
                }
            }
            Color32 core = l.color, ec = l.edge;
            for (int y = 0; y < bh; y++)
                for (int x = 0; x < bw; x++)
                {
                    byte m = scratch[y * bw + x];
                    if (m == 0) continue;
                    int i = (y + y0) * Width + (x + x0);
                    Pixels[i] = Blend(Pixels[i], m == 2 ? core : ec);
                }
        }

        // ------------------------------------------------------------------ Props

        private void DrawProps(MapDef map, IMapPixelSource src)
        {
            order.Clear();
            for (int i = 0; i < map.props.Count; i++)
            {
                MapProp p = map.props[i];
                if (p != null && !p.hidden && p.sprite != null) order.Add(i);
            }
            order.Sort((a, b) =>
            {
                MapProp pa = map.props[a], pb = map.props[b];
                if (pa.layer != pb.layer) return pa.layer.CompareTo(pb.layer);
                if (map.depthSortProps && pa.layer == 1 && !Mathf.Approximately(pa.position.y, pb.position.y)) return pb.position.y.CompareTo(pa.position.y);
                return a.CompareTo(b);
            });
            foreach (int i in order) DrawProp(map, map.props[i], src);
        }

        public static Vector2 PropSize(MapDef map, MapProp p) =>
            p.sprite == null ? Vector2.zero : p.sprite.rect.size * (map.spriteUnits * Mathf.Max(0.05f, p.scale));

        public static Rect PropRect(MapDef map, MapProp p)
        {
            Vector2 s = PropSize(map, p);
            return new Rect(p.position.x - s.x * 0.5f, p.position.y, s.x, s.y);
        }

        private void DrawProp(MapDef map, MapProp p, IMapPixelSource src)
        {
            Texture2D tex = p.sprite.texture;
            if (!src.GetPixels(tex, out Color32[] px, out int tw, out int th)) return;
            Rect tr = p.sprite.textureRect;
            int sx = Mathf.RoundToInt(tr.x), sy = Mathf.RoundToInt(tr.y), sw = Mathf.Max(1, Mathf.RoundToInt(tr.width)), sh = Mathf.Max(1, Mathf.RoundToInt(tr.height));
            Rect r = PropRect(map, p);
            PixelRange(r, out int x0, out int y0, out int x1, out int y1);
            if (x1 < x0 || y1 < y0) return;
            bool outline = p.outline && map.outlineColor.a > 0.001f;
            int ox0 = Mathf.Max(0, x0 - 1), oy0 = Mathf.Max(0, y0 - 1), ox1 = Mathf.Min(Width - 1, x1 + 1), oy1 = Mathf.Min(Height - 1, y1 + 1);
            int bw = ox1 - ox0 + 1, bh = oy1 - oy0 + 1;
            if (outline)
            {
                if (scratch.Length < bw * bh) scratch = new byte[bw * bh];
                System.Array.Clear(scratch, 0, bw * bh);
            }
            Color tint = p.tint;
            float cutoff = map.alphaCutoff;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 c = PixelCenter(x, y);
                    float u = (c.x - r.xMin) / r.width, v = (c.y - r.yMin) / r.height;
                    if (u < 0f || u >= 1f || v < 0f || v >= 1f) continue;
                    if (p.flipX) u = 0.99999f - u;
                    int tx = sx + Mathf.Min(sw - 1, (int)(u * sw)), ty = sy + Mathf.Min(sh - 1, (int)(v * sh));
                    if (tx < 0 || ty < 0 || tx >= tw || ty >= th) continue;
                    Color32 s = px[ty * tw + tx];
                    if (s.a == 0) continue;
                    Color sc = (Color)s * tint;
                    int i = y * Width + x;
                    if (cutoff > 0f)
                    {
                        if (sc.a < cutoff) continue;
                        sc.a = 1f;
                        Pixels[i] = sc;
                    }
                    else Pixels[i] = Blend(Pixels[i], sc);
                    if (outline) scratch[(y - oy0) * bw + (x - ox0)] = 1;
                }
            }
            if (!outline) return;
            Color32 oc = map.outlineColor;
            for (int y = 0; y < bh; y++)
                for (int x = 0; x < bw; x++)
                {
                    if (scratch[y * bw + x] != 0) continue;
                    bool near = (x > 0 && scratch[y * bw + x - 1] == 1) || (x < bw - 1 && scratch[y * bw + x + 1] == 1)
                        || (y > 0 && scratch[(y - 1) * bw + x] == 1) || (y < bh - 1 && scratch[(y + 1) * bw + x] == 1);
                    if (!near) continue;
                    int i = (y + oy0) * Width + (x + ox0);
                    Pixels[i] = Blend(Pixels[i], oc);
                }
        }

        // ------------------------------------------------------------------ Text

        /// <summary>Size of a label in map units.</summary>
        public static Vector2 TextSize(MapDef map, string text, int size)
        {
            Vector2Int m = MapPixelFont.Measure(text);
            return (Vector2)m * (Mathf.Max(1, size) * Mathf.Max(0.25f, map.pixelSize));
        }

        private void DrawText(string text, Vector2 center, int size, Color color, Color shadow)
        {
            if (string.IsNullOrEmpty(text)) return;
            shadowDone.Clear();
            size = Mathf.Clamp(size, 1, 4);
            Vector2Int m = MapPixelFont.Measure(text);
            Vector2 cp = ToPixel(center);
            int bx = Mathf.RoundToInt(cp.x - m.x * size * 0.5f), by = Mathf.RoundToInt(cp.y - m.y * size * 0.5f);
            Color32 ink = color, sh = shadow;
            if (sh.a > 0)
            {
                MapPixelFont.Render(text, (gx, gy) =>
                {
                    for (int dy = -1; dy <= size; dy++)
                        for (int dx = -1; dx <= size; dx++)
                            Plot(bx + gx * size + dx, by + gy * size + dy, sh, true);
                });
            }
            MapPixelFont.Render(text, (gx, gy) =>
            {
                for (int dy = 0; dy < size; dy++)
                    for (int dx = 0; dx < size; dx++)
                        Plot(bx + gx * size + dx, by + gy * size + dy, ink, false);
            });
        }

        private readonly HashSet<int> shadowDone = new HashSet<int>();

        private void Plot(int x, int y, Color32 c, bool once)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) return;
            int i = y * Width + x;
            if (once) { if (!shadowDone.Add(i)) return; }
            Pixels[i] = Blend(Pixels[i], c);
        }

        // ------------------------------------------------------------------ Grading

        private void Grade(MapDef map)
        {
            bool sat = !Mathf.Approximately(map.saturation, 1f), bri = Mathf.Abs(map.brightness) > 0.001f, post = map.posterize >= 2;
            if (!sat && !bri && !post) return;
            float levels = map.posterize - 1;
            for (int i = 0; i < Pixels.Length; i++)
            {
                Color c = Pixels[i];
                if (sat)
                {
                    float l = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                    c.r = l + (c.r - l) * map.saturation; c.g = l + (c.g - l) * map.saturation; c.b = l + (c.b - l) * map.saturation;
                }
                if (bri) { c.r += map.brightness; c.g += map.brightness; c.b += map.brightness; }
                if (post)
                {
                    c.r = Mathf.Round(Mathf.Clamp01(c.r) * levels) / levels;
                    c.g = Mathf.Round(Mathf.Clamp01(c.g) * levels) / levels;
                    c.b = Mathf.Round(Mathf.Clamp01(c.b) * levels) / levels;
                }
                c.a = 1f;
                Pixels[i] = c;
            }
        }

        // ------------------------------------------------------------------ Helpers

        private struct PatternSampler
        {
            public Color32[] Px; public int TexW, X, Y, W, H; public bool Valid;

            public static PatternSampler From(Sprite s, IMapPixelSource src)
            {
                if (s == null || s.texture == null || src == null || !src.GetPixels(s.texture, out Color32[] px, out int tw, out int th)) return default;
                Rect r = s.textureRect;
                return new PatternSampler
                {
                    Px = px, TexW = tw, X = Mathf.RoundToInt(r.x), Y = Mathf.RoundToInt(r.y),
                    W = Mathf.Max(1, Mathf.RoundToInt(r.width)), H = Mathf.Max(1, Mathf.RoundToInt(r.height)), Valid = true,
                };
            }

            public Color32 At(int x, int y) => Px[(Y + ((y % H) + H) % H) * TexW + X + ((x % W) + W) % W];
        }

        private void PixelRange(Rect mapRect, out int x0, out int y0, out int x1, out int y1)
        {
            Vector2 a = ToPixel(mapRect.min), b = ToPixel(mapRect.max);
            x0 = Mathf.Max(0, Mathf.FloorToInt(a.x)); y0 = Mathf.Max(0, Mathf.FloorToInt(a.y));
            x1 = Mathf.Min(Width - 1, Mathf.CeilToInt(b.x)); y1 = Mathf.Min(Height - 1, Mathf.CeilToInt(b.y));
        }

        private static Rect BoundsOf(List<Vector2> pts)
        {
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (Vector2 p in pts)
            {
                if (p.x < minX) minX = p.x; if (p.y < minY) minY = p.y;
                if (p.x > maxX) maxX = p.x; if (p.y > maxY) maxY = p.y;
            }
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        public static Color32 Blend(Color32 dst, Color32 src)
        {
            if (src.a == 255) return src;
            if (src.a == 0) return dst;
            float a = src.a / 255f;
            return new Color32((byte)(dst.r + (src.r - dst.r) * a), (byte)(dst.g + (src.g - dst.g) * a), (byte)(dst.b + (src.b - dst.b) * a),
                (byte)Mathf.Min(255, dst.a + src.a * (255 - dst.a) / 255));
        }

        private static Color32 Mul(Color32 a, Color32 b) =>
            new Color32((byte)(a.r * b.r / 255), (byte)(a.g * b.g / 255), (byte)(a.b * b.b / 255), (byte)(a.a * b.a / 255));

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 362437);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF * 2f - 1f;
            }
        }

        /// <summary>Smooth value noise in −1..1.</summary>
        public static float Noise(float x, float y, int seed)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Hash(ix, iy, seed), b = Hash(ix + 1, iy, seed), c = Hash(ix, iy + 1, seed), d = Hash(ix + 1, iy + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }
    }
}
