using System.Collections.Generic;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Reads texture pixels for the map raster. Readable textures are read directly; others are copied through the GPU
    /// once (so any sprite can go on the map without changing its import settings). Cached until the texture changes.
    /// </summary>
    public sealed class MapTextureSource : IMapPixelSource
    {
        private struct Entry { public uint Update; public Color32[] Pixels; }
        private readonly Dictionary<Texture2D, Entry> cache = new Dictionary<Texture2D, Entry>();

        public static readonly MapTextureSource Shared = new MapTextureSource();

        public bool GetPixels(Texture2D t, out Color32[] pixels, out int width, out int height)
        {
            pixels = null; width = height = 0;
            if (t == null) return false;
            width = t.width; height = t.height;
            if (cache.TryGetValue(t, out Entry e) && e.Update == t.updateCount && e.Pixels != null) { pixels = e.Pixels; return true; }
            pixels = t.isReadable ? t.GetPixels32() : ReadBack(t);
            if (pixels == null) return false;
            cache[t] = new Entry { Update = t.updateCount, Pixels = pixels };
            return true;
        }

        public void Clear() => cache.Clear();

        private static Color32[] ReadBack(Texture2D t)
        {
            RenderTexture rt = RenderTexture.GetTemporary(t.width, t.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture prev = RenderTexture.active;
            try
            {
                Graphics.Blit(t, rt);
                RenderTexture.active = rt;
                Texture2D copy = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false, false);
                copy.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0, false);
                copy.Apply(false);
                Color32[] px = copy.GetPixels32();
                if (Application.isPlaying) Object.Destroy(copy); else Object.DestroyImmediate(copy);
                return px;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[TrainIdle] Map: couldn't read texture '{t.name}': {ex.Message}");
                return null;
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }

    /// <summary>
    /// Shows a <see cref="MapDef"/> on the mini-map as pixel art (areas, lakes, rivers, any sprites, names), redrawn
    /// whenever the map or its Pixel Size changes — in Edit mode too. Lives on the region layer, under the tracks.
    /// Also makes the pixel tracks use the same pixel size, so roads and land share one grid.
    /// Edit the map in TrainIdle ▸ Map ▸ Map Maker.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform))]
    public sealed class MapPixelView : MonoBehaviour
    {
        [SerializeField] private MapDef map;
        [Tooltip("Where the map is drawn (created if empty).")]
        [SerializeField] private RawImage image;
        [Tooltip("Pixel tracks on the map: they're redrawn at the map's pixel size.")]
        [SerializeField] private PixelTrackRenderer trackRenderer;
        [SerializeField] private bool matchTrackPixelSize = true;
        [Tooltip("The old region background image: hidden while a map is shown.")]
        [SerializeField] private Image legacyBackground;

        private readonly MapRaster raster = new MapRaster();
        private Texture2D tex;
        private int lastVersion = -1;
        private float lastPixelSize = -1f;
        private Vector2 lastSize;
        private int lastHash;

        public MapDef Map => map;
        public MapRaster Raster => raster;
        public Texture2D Texture => tex;

        public void Configure(MapDef def, RawImage target, PixelTrackRenderer tracks, Image background)
        {
            map = def;
            image = target;
            trackRenderer = tracks;
            legacyBackground = background;
            Redraw();
        }

        public void SetMap(MapDef def)
        {
            map = def;
            Redraw();
        }

        /// <summary>Redraw now.</summary>
        public void Redraw()
        {
            lastVersion = -1;
            Refresh();
        }

        private void OnEnable() => Redraw();

        private void OnDisable()
        {
            if (legacyBackground != null) legacyBackground.enabled = true;
            if (image != null) { image.texture = null; image.enabled = false; }
            if (tex != null)
            {
                if (Application.isPlaying) Destroy(tex); else DestroyImmediate(tex);
                tex = null;
            }
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            if (map == null)
            {
                if (image != null) image.enabled = false;
                if (legacyBackground != null) legacyBackground.enabled = true;
                return;
            }
            int hash = ContentHash();
            if (map.version == lastVersion && Mathf.Approximately(map.pixelSize, lastPixelSize) && map.size == lastSize && hash == lastHash && tex != null)
            {
                MapFilter.Apply(image, tex, map.pixelSize);
                return;
            }
            lastVersion = map.version;
            lastPixelSize = map.pixelSize;
            lastSize = map.size;
            lastHash = hash;

            EnsureImage();
            raster.Render(map, MapTextureSource.Shared);
            if (tex == null || tex.width != raster.Width || tex.height != raster.Height)
            {
                if (tex != null) { if (Application.isPlaying) Destroy(tex); else DestroyImmediate(tex); }
                tex = new Texture2D(raster.Width, raster.Height, TextureFormat.RGBA32, true)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave, name = "MapPixels" };
            }
            tex.SetPixels32(raster.Pixels);
            tex.Apply(true);

            RectTransform irt = image.rectTransform;
            irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 0.5f);
            irt.pivot = new Vector2(0.5f, 0.5f);
            irt.anchoredPosition = Vector2.zero;
            irt.sizeDelta = new Vector2(raster.Width, raster.Height) * raster.PixelSize;
            image.texture = tex;
            image.uvRect = new Rect(0f, 0f, 1f, 1f);
            image.color = Color.white;
            image.raycastTarget = false;
            image.enabled = true;
            MapFilter.Apply(image, tex, map.pixelSize);
            if (legacyBackground != null) legacyBackground.enabled = false;
            if (matchTrackPixelSize && trackRenderer != null) trackRenderer.SetPixelSize(map.pixelSize);
        }

        /// <summary>Catches inspector edits of the map asset and of sprites used on it.</summary>
        private int ContentHash()
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + map.areas.Count;
                h = h * 31 + map.lines.Count;
                h = h * 31 + map.props.Count;
                h = h * 31 + map.labels.Count;
                foreach (Texture2D t in UsedTextures())
                    if (t != null) h = h * 31 + (int)t.updateCount;
                return h;
            }
        }

        private readonly HashSet<Texture2D> used = new HashSet<Texture2D>();
        private int usedVersion = -1, usedCount = -1;

        /// <summary>Every picture on the map once, so a repainted PNG shows at once, whichever sprite it is.</summary>
        private HashSet<Texture2D> UsedTextures()
        {
            if (usedVersion == map.version && usedCount == map.props.Count && !used.Contains(null)) return used;
            usedVersion = map.version;
            usedCount = map.props.Count;
            used.Clear();
            foreach (MapProp p in map.props)
                if (p != null && p.sprite != null && p.sprite.texture != null) used.Add(p.sprite.texture);
            return used;
        }

        private void EnsureImage()
        {
            if (image != null) return;
            Transform t = transform.Find("MapPixels");
            if (t != null) image = t.GetComponent<RawImage>();
            if (image != null) return;
            GameObject go = new GameObject("MapPixels", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            go.transform.SetParent(transform, false);
            go.transform.SetAsFirstSibling();
            image = go.GetComponent<RawImage>();
        }
    }
}
