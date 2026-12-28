using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    public enum MapAreaKind
    {
        [Tooltip("Ground: a biome / region (forest, plains, desert, snow…).")]
        Land,
        [Tooltip("Lakes, sea, ponds. Drawn over land, with a shore line.")]
        Water,
    }

    public enum MapLineKind { River, Road, Path, Border, Cliff }

    public enum MapLabelStyle { Place, Region, Water, Small }

    public enum MapCurveMode
    {
        [Tooltip("Bends so trains flow through stations (worked out from the other tracks).")]
        Auto,
        Straight,
        [Tooltip("You place the two control handles.")]
        Manual,
    }

    /// <summary>One biome / region outline (or a lake). Points are map units, (0,0) = map centre, y up.</summary>
    [Serializable]
    public class MapArea
    {
        public string name = "Area";
        public MapAreaKind kind = MapAreaKind.Land;
        [Tooltip("Biome of the ground here (also used for defaults).")]
        public Biome biome = Biome.Temperate;
        [Tooltip("Game region this area belongs to. Stations inside it can be given this region (Map Maker ▸ Assign regions).")]
        public RegionDef region;
        public List<Vector2> points = new List<Vector2>();
        [Tooltip("Round the outline through its points (off = straight edges).")]
        public bool smooth = true;

        [Header("Look")]
        public Color fill = new Color(0.45f, 0.62f, 0.33f, 1f);
        [Tooltip("Optional texture tiled inside the area at the map's pixel size (grass, sand, snow…). Tinted by Pattern Tint.")]
        public Sprite pattern;
        public Color patternTint = Color.white;
        [Tooltip("Border line colour (alpha 0 = no border).")]
        public Color border = new Color(0f, 0f, 0f, 0f);
        [Range(1, 4)] public int borderPixels = 1;
        public bool dashedBorder;
        [Tooltip("Wobble of the edge in pixels (natural-looking borders). 0 = exact outline.")]
        [Range(0f, 6f)] public float edgeWobble = 1.5f;
        [Tooltip("Size of the wobbles in pixels.")]
        [Range(2f, 24f)] public float wobbleSize = 6f;
        [Tooltip("Water: a lighter line along the shore (alpha 0 = none).")]
        public Color shore = new Color(0f, 0f, 0f, 0f);

        [Header("Name on the map")]
        public bool showLabel;
        public Vector2 labelOffset;

        [Header("Editor")]
        public bool hidden;
        public bool locked;

        public MapArea Clone()
        {
            MapArea c = (MapArea)MemberwiseClone();
            c.points = new List<Vector2>(points);
            return c;
        }

        public Vector2 Centroid()
        {
            if (points == null || points.Count == 0) return Vector2.zero;
            Vector2 s = Vector2.zero;
            foreach (Vector2 p in points) s += p;
            return s / points.Count;
        }
    }

    /// <summary>A river, road, path, border or cliff line.</summary>
    [Serializable]
    public class MapLine
    {
        public string name = "River";
        public MapLineKind kind = MapLineKind.River;
        public List<Vector2> points = new List<Vector2>();
        public bool smooth = true;
        [Tooltip("Width in pixels at the start and at the end (rivers widen towards the sea).")]
        [Range(1f, 12f)] public float widthStart = 2f;
        [Range(1f, 12f)] public float widthEnd = 3f;
        public Color color = new Color(0.33f, 0.56f, 0.82f, 1f);
        [Tooltip("1-pixel edge on both sides (alpha 0 = none).")]
        public Color edge = new Color(0f, 0f, 0f, 0f);
        public bool dashed;
        public bool hidden;
        public bool locked;

        public MapLine Clone()
        {
            MapLine c = (MapLine)MemberwiseClone();
            c.points = new List<Vector2>(points);
            return c;
        }
    }

    /// <summary>Any sprite on the map (trees, mountains, towns, lakes…). Position = its bottom-centre.</summary>
    [Serializable]
    public class MapProp
    {
        public Sprite sprite;
        public Vector2 position;
        [Min(0.05f)] public float scale = 1f;
        public bool flipX;
        public Color tint = Color.white;
        [Tooltip("0 = flat on the ground (fields, lakes, decals), 1 = objects (trees, houses), 2 = on top (clouds).")]
        [Range(0, 2)] public int layer = 1;
        [Tooltip("1-pixel outline around it (uses the map's outline colour).")]
        public bool outline;
        public bool hidden;
        public bool locked;

        public MapProp Clone() => (MapProp)MemberwiseClone();
    }

    /// <summary>A name written on the map in the built-in pixel font.</summary>
    [Serializable]
    public class MapLabel
    {
        public string text = "Name";
        public Vector2 position;
        public MapLabelStyle style = MapLabelStyle.Place;
        [Range(1, 4)] public int size = 1;
        public Color color = new Color(0.16f, 0.13f, 0.12f, 1f);
        [Tooltip("1-pixel shadow / halo (alpha 0 = none).")]
        public Color shadow = new Color(1f, 1f, 1f, 0.55f);
        public bool hidden;
        public bool locked;

        public MapLabel Clone() => (MapLabel)MemberwiseClone();
    }

    /// <summary>
    /// The region map shown on the mini-map: biome areas, lakes, rivers/roads, any sprites (trees, mountains, towns),
    /// names — composited into one pixel-art image at <see cref="pixelSize"/> (change it and everything is re-pixelated).
    /// Stations and tracks stay game definitions (StationDef / TrackDef); the Map Maker edits them together with this.
    /// Edit in TrainIdle ▸ Map ▸ Map Maker. Coordinates: map units, (0,0) = map centre, y up (same as the pins).
    /// </summary>
    [CreateAssetMenu(menuName = "TrainIdle/Map/Map", fileName = "Map_")]
    public sealed class MapDef : ScriptableObject
    {
        public string displayName = "Pine Valley";
        [Tooltip("Map area in map units (the mini-map's region layer).")]
        public Vector2 size = new Vector2(408f, 247f);
        [Tooltip("Map units per pixel: bigger = chunkier pixels. Everything (areas, sprites, names, tracks) is redrawn on this grid.")]
        [Min(0.25f)] public float pixelSize = 1.5f;
        [Tooltip("Map units per SOURCE pixel of a sprite at scale 1 (sprites keep their physical size when Pixel Size changes).")]
        [Min(0.05f)] public float spriteUnits = 1.5f;
        [Tooltip("Ground colour under every area.")]
        public Color background = new Color(0.53f, 0.68f, 0.38f, 1f);
        [Tooltip("Optional texture tiled over the whole background (drawn as is; its transparent pixels show the ground colour).")]
        public Sprite backgroundPattern;

        [Header("Style")]
        [Tooltip("Colour of sprite outlines (props with Outline on).")]
        public Color outlineColor = new Color(0.14f, 0.12f, 0.12f, 1f);
        [Tooltip("Props further up are drawn behind lower ones (depth).")]
        public bool depthSortProps = true;
        [Tooltip("Sprite pixels at least this opaque are drawn fully, below it they're skipped (crisp pixel art). 0 = smooth blending.")]
        [Range(0f, 1f)] public float alphaCutoff = 0.5f;
        [Tooltip("Reduce colours to this many levels per channel (0 = off). Gives a limited-palette look.")]
        [Range(0, 32)] public int posterize;
        [Tooltip("Lighten (+) or darken (−) the whole map.")]
        [Range(-0.5f, 0.5f)] public float brightness;
        [Tooltip("Colour saturation (1 = unchanged).")]
        [Range(0f, 2f)] public float saturation = 1f;

        [Header("Content")]
        public List<MapArea> areas = new List<MapArea>();
        public List<MapLine> lines = new List<MapLine>();
        public List<MapProp> props = new List<MapProp>();
        public List<MapLabel> labels = new List<MapLabel>();

        [Header("Tracks & time")]
        [Tooltip("Road times you type in the Map Maker are for this locomotive at level 0.")]
        public LocomotiveDef referenceLocomotive;
        [Tooltip("Style for new tracks.")]
        public TrackStyle defaultTrackStyle;

        [Header("Brush palette (Map Maker)")]
        public List<Sprite> palette = new List<Sprite>();

        [NonSerialized] public int version;

        public Vector2Int PixelDims => new Vector2Int(
            Mathf.Clamp(Mathf.CeilToInt(size.x / Mathf.Max(0.25f, pixelSize) - 0.001f), 1, 2048),
            Mathf.Clamp(Mathf.CeilToInt(size.y / Mathf.Max(0.25f, pixelSize) - 0.001f), 1, 2048));

        public Rect Bounds => new Rect(-size * 0.5f, size);

        /// <summary>Call after any change: views redraw.</summary>
        public void MarkChanged() => version++;

        private void OnValidate() => version++;

        /// <summary>Top-most visible area containing <paramref name="p"/> (water first), or null.</summary>
        public MapArea AreaAt(Vector2 p, bool landOnly = false)
        {
            for (int i = areas.Count - 1; i >= 0; i--)
            {
                MapArea a = areas[i];
                if (a == null || a.hidden || (landOnly && a.kind != MapAreaKind.Land)) continue;
                if (MapGeometry.Contains(MapGeometry.Outline(a.points, a.smooth), p)) return a;
            }
            return null;
        }

        /// <summary>Region of the top-most land area at <paramref name="p"/> that has one.</summary>
        public RegionDef RegionAt(Vector2 p)
        {
            for (int i = areas.Count - 1; i >= 0; i--)
            {
                MapArea a = areas[i];
                if (a == null || a.kind != MapAreaKind.Land || a.region == null) continue;
                if (MapGeometry.Contains(MapGeometry.Outline(a.points, a.smooth), p)) return a.region;
            }
            return null;
        }

        /// <summary>Default colours for a new area of this biome.</summary>
        public static Color BiomeColor(Biome b, MapAreaKind kind = MapAreaKind.Land)
        {
            if (kind == MapAreaKind.Water) return new Color(0.36f, 0.6f, 0.82f, 1f);
            switch (b)
            {
                case Biome.Cold: return new Color(0.88f, 0.92f, 0.95f, 1f);
                case Biome.Hot: return new Color(0.89f, 0.78f, 0.52f, 1f);
                case Biome.Mountain: return new Color(0.6f, 0.58f, 0.55f, 1f);
                case Biome.Coastal: return new Color(0.82f, 0.82f, 0.6f, 1f);
                default: return new Color(0.42f, 0.6f, 0.32f, 1f);
            }
        }
    }

    /// <summary>Outline / polyline helpers shared by the map raster, the game and the Map Maker.</summary>
    public static class MapGeometry
    {
        /// <summary>The closed outline to draw: the points, or a Catmull-Rom curve through them.</summary>
        public static List<Vector2> Outline(IReadOnlyList<Vector2> pts, bool smooth, int stepsPerSegment = 8, List<Vector2> into = null)
        {
            List<Vector2> r = into ?? new List<Vector2>();
            r.Clear();
            if (pts == null) return r;
            int n = pts.Count;
            if (!smooth || n < 3) { for (int i = 0; i < n; i++) r.Add(pts[i]); return r; }
            for (int i = 0; i < n; i++)
            {
                Vector2 p0 = pts[(i - 1 + n) % n], p1 = pts[i], p2 = pts[(i + 1) % n], p3 = pts[(i + 2) % n];
                for (int s = 0; s < stepsPerSegment; s++) r.Add(CatmullRom(p0, p1, p2, p3, s / (float)stepsPerSegment));
            }
            return r;
        }

        /// <summary>An open polyline through the points (optionally curved).</summary>
        public static List<Vector2> Path(IReadOnlyList<Vector2> pts, bool smooth, int stepsPerSegment = 8, List<Vector2> into = null)
        {
            List<Vector2> r = into ?? new List<Vector2>();
            r.Clear();
            if (pts == null) return r;
            int n = pts.Count;
            if (!smooth || n < 3) { for (int i = 0; i < n; i++) r.Add(pts[i]); return r; }
            for (int i = 0; i < n - 1; i++)
            {
                Vector2 p0 = pts[Mathf.Max(0, i - 1)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(n - 1, i + 2)];
                for (int s = 0; s < stepsPerSegment; s++) r.Add(CatmullRom(p0, p1, p2, p3, s / (float)stepsPerSegment));
            }
            r.Add(pts[n - 1]);
            return r;
        }

        public static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }

        /// <summary>Even-odd point-in-polygon.</summary>
        public static bool Contains(IReadOnlyList<Vector2> poly, Vector2 p)
        {
            bool inside = false;
            int n = poly.Count;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                Vector2 a = poly[i], b = poly[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }

        public static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b, out float t)
        {
            Vector2 ab = b - a;
            float l2 = ab.sqrMagnitude;
            t = l2 > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>Index of the edge (i → i+1) of a closed outline nearest to <paramref name="p"/>.</summary>
        public static int NearestEdge(IReadOnlyList<Vector2> pts, Vector2 p, bool closed, out float distance)
        {
            int best = -1;
            distance = float.MaxValue;
            int n = pts.Count;
            int edges = closed ? n : n - 1;
            for (int i = 0; i < edges; i++)
            {
                float d = DistanceToSegment(p, pts[i], pts[(i + 1) % n], out _);
                if (d < distance) { distance = d; best = i; }
            }
            return best;
        }

        public static float SignedArea(IReadOnlyList<Vector2> pts)
        {
            float a = 0f;
            for (int i = 0, j = pts.Count - 1; i < pts.Count; j = i++) a += (pts[j].x * pts[i].y - pts[i].x * pts[j].y);
            return a * 0.5f;
        }
    }
}
