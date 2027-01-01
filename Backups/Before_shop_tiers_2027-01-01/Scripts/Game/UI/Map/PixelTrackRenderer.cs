using System.Collections.Generic;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Draws every child <see cref="CurvedTrackGraphic"/> as real pixel art: the curves are rasterised into a small
    /// point-filtered texture whose pixels are exactly as big as the other map sprites' pixels (match a reference image,
    /// e.g. a station pin), so tracks sit on the same pixel grid instead of being smooth, rotated sprites.
    /// Also draws the selection outline (white line round the selected road; marching ants while planning) through
    /// the "TrainIdle/UI/Pixel Selection Outline" shader. Updates live in Edit mode when pins, curves, styles or
    /// pattern PNGs change. Put it on the map's TracksContainer (TrainIdle ▸ Scene ▸ Sync Scene With Game does).
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(RectTransform))]
    [AddComponentMenu("TrainIdle/Pixel Track Renderer")]
    public sealed class PixelTrackRenderer : MonoBehaviour
    {
        [Header("Resolution")]
        [Tooltip("Tracks get the same pixel size as this image's sprite (e.g. a station pin icon).")]
        [SerializeField] private Image pixelSizeReference;
        [Tooltip("Map units per track pixel, used when no reference image is set.")]
        [SerializeField, Min(0.25f)] private float pixelSize = 1.5f;

        [Header("Output (scene objects, editable)")]
        [SerializeField] private RawImage tracksImage;
        [SerializeField] private RawImage selectionImage;
        [Tooltip("Material for the selection outline (shader TrainIdle/UI/Pixel Selection Outline). Edit its colours, width, dash length and speed.")]
        [SerializeField] private Material selectionMaterial;

        [Header("Selection")]
        [Tooltip("Roads that get the outline. The map sets this in play; fill it by hand to preview in Edit mode.")]
        [SerializeField] private List<CurvedTrackGraphic> selection = new List<CurvedTrackGraphic>();
        [Tooltip("On = still planning (marching ants). Off = decided (solid line).")]
        [SerializeField] private bool planning;

        private static readonly int PlanningId = Shader.PropertyToID("_Planning");

        private readonly List<CurvedTrackGraphic> tracks = new List<CurvedTrackGraphic>();
        private readonly List<Vector2> pts = new List<Vector2>(96);
        private readonly List<float> dist = new List<float>(96);
        private readonly Dictionary<Sprite, CachedPattern> patterns = new Dictionary<Sprite, CachedPattern>();
        private readonly HashSet<CurvedTrackGraphic> selected = new HashSet<CurvedTrackGraphic>();
        private Texture2D colorTex, maskTex;
        private Color32[] colors;
        private byte[] mask;
        private Material selectionInstance;
        private int lastHash;
        private bool warnedUnreadable;

        private struct CachedPattern
        {
            public PixelTrackRaster.Pattern Pattern;
            public uint Update;
        }

        [System.NonSerialized] private float pixelSizeOverride;

        /// <summary>Use this pixel size (map units per pixel) instead of the reference image / field — set by MapPixelView so tracks share the map's grid. 0 = off.</summary>
        public void SetPixelSize(float size)
        {
            if (Mathf.Approximately(pixelSizeOverride, size)) return;
            pixelSizeOverride = size;
            lastHash = 0;
        }

        public float PixelSize
        {
            get
            {
                if (pixelSizeOverride > 0f) return Mathf.Max(0.25f, pixelSizeOverride);
                if (pixelSizeReference != null && pixelSizeReference.sprite != null && pixelSizeReference.sprite.rect.width > 0f)
                    return Mathf.Max(0.25f, pixelSizeReference.rectTransform.rect.width / pixelSizeReference.sprite.rect.width);
                return pixelSize;
            }
        }

        public bool Planning => planning;
        public Texture2D TracksTexture => colorTex;

        /// <summary>Roads to outline; <paramref name="isPlanning"/> = marching ants, else a solid line.</summary>
        public void SetSelection(IList<CurvedTrackGraphic> roads, bool isPlanning)
        {
            selection.Clear();
            if (roads != null) for (int i = 0; i < roads.Count; i++) if (roads[i] != null) selection.Add(roads[i]);
            planning = isPlanning;
        }

        public void ConfigureOutputs(RawImage tracksOut, RawImage selectionOut, Material outlineMaterial, Image reference)
        {
            tracksImage = tracksOut;
            selectionImage = selectionOut;
            selectionMaterial = outlineMaterial;
            pixelSizeReference = reference;
            lastHash = 0;
        }

        /// <summary>Redraws immediately (editor tools, tests).</summary>
        public void RenderNow()
        {
            if (Application.isPlaying) EnsureOutputs();
            if (tracksImage == null) return;
            Collect();
            UpdateSelectionMaterial();
            lastHash = ComputeHash(out int w, out int h);
            Render(w, h);
        }

        /// <summary>Redraws on the next update even if nothing seems to have changed.</summary>
        public void MarkDirty() => lastHash = 0;

        /// <summary>Reads the pattern PNGs again (they were repainted).</summary>
        public void ForgetPatterns()
        {
            patterns.Clear();
            lastHash = 0;
        }

        // ------------------------------------------------------------------ Lifecycle

        private void OnEnable()
        {
            lastHash = 0;
            // An image without its texture draws as a white box: keep it hidden until the first render.
            if (tracksImage != null && tracksImage.texture == null) tracksImage.enabled = false;
            if (selectionImage != null && selectionImage.texture == null) selectionImage.enabled = false;
        }

        private void OnDisable()
        {
            GetComponentsInChildren(true, tracks);
            foreach (CurvedTrackGraphic t in tracks) if (t != null) t.SetPixelDriven(false);
            Release(ref colorTex);
            Release(ref maskTex);
            if (selectionInstance != null)
            {
                if (Application.isPlaying) Destroy(selectionInstance); else DestroyImmediate(selectionInstance);
                selectionInstance = null;
            }
            if (tracksImage != null) { tracksImage.texture = null; tracksImage.enabled = false; }
            if (selectionImage != null) selectionImage.texture = null;
        }

        private static void Release(ref Texture2D t)
        {
            if (t == null) return;
            if (Application.isPlaying) Destroy(t); else DestroyImmediate(t);
            t = null;
        }

        private void LateUpdate()
        {
            if (Application.isPlaying) EnsureOutputs();
            if (tracksImage == null) return;
            Collect();
            UpdateSelectionMaterial();
            int hash = ComputeHash(out int w, out int h);
            MapFilter.Apply(tracksImage, colorTex, PixelSize);
            if (hash == lastHash && colorTex != null) return;
            lastHash = hash;
            Render(w, h);
        }

        private void EnsureOutputs()
        {
            if (tracksImage == null) tracksImage = MakeRawImage("PixelTracks");
            if (selectionImage == null) selectionImage = MakeRawImage("SelectionOutline");
        }

        private RawImage MakeRawImage(string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            go.transform.SetParent(transform, false);
            RawImage img = go.GetComponent<RawImage>();
            img.raycastTarget = false;
            return img;
        }

        private void Collect()
        {
            GetComponentsInChildren(false, tracks);
            for (int i = tracks.Count - 1; i >= 0; i--)
            {
                CurvedTrackGraphic t = tracks[i];
                if (t == null || t.Follow != null || !t.isActiveAndEnabled) { tracks.RemoveAt(i); continue; }
                t.SetPixelDriven(true);
            }
            selected.Clear();
            foreach (CurvedTrackGraphic s in selection) if (s != null) selected.Add(s);
        }

        private void UpdateSelectionMaterial()
        {
            if (selectionImage == null) return;
            if (selectionMaterial == null) { selectionImage.material = null; return; }
            if (selectionInstance == null)
            {
                selectionInstance = new Material(selectionMaterial) { name = selectionMaterial.name + " (runtime)", hideFlags = HideFlags.DontSave };
            }
            else
            {
                if (selectionInstance.shader != selectionMaterial.shader) selectionInstance.shader = selectionMaterial.shader;
                selectionInstance.CopyPropertiesFromMaterial(selectionMaterial); // live edits of the asset show at once
            }
            selectionInstance.SetFloat(PlanningId, planning ? 1f : 0f);
            if (selectionImage.material != selectionInstance) selectionImage.material = selectionInstance;
            bool show = selected.Count > 0;
            if (selectionImage.enabled != show) selectionImage.enabled = show;
        }

        // ------------------------------------------------------------------ Change detection

        private int ComputeHash(out int w, out int h)
        {
            RectTransform rt = (RectTransform)transform;
            float ps = PixelSize;
            Rect r = rt.rect;
            w = Mathf.Clamp(Mathf.CeilToInt(r.width / ps), 1, 2048);
            h = Mathf.Clamp(Mathf.CeilToInt(r.height / ps), 1, 2048);
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + w;
                hash = hash * 31 + h;
                hash = hash * 31 + Q(ps);
                hash = hash * 31 + Q(r.xMin) + Q(r.yMin) * 7;
                foreach (CurvedTrackGraphic t in tracks)
                {
                    t.GetWorldControlPoints(out Vector3 a, out Vector3 p1, out Vector3 p2, out Vector3 b);
                    hash = hash * 31 + V(rt.InverseTransformPoint(a));
                    hash = hash * 31 + V(rt.InverseTransformPoint(p1));
                    hash = hash * 31 + V(rt.InverseTransformPoint(p2));
                    hash = hash * 31 + V(rt.InverseTransformPoint(b));
                    Sprite s = t.EffectiveSprite;
                    hash = hash * 31 + (s != null ? s.GetInstanceID() : 0);
                    hash = hash * 31 + (s != null && s.texture != null ? (int)s.texture.updateCount : 0);
                    hash = hash * 31 + t.EffectiveTint.GetHashCode();
                    hash = hash * 31 + (t.FitWholeTiles ? 1 : 0);
                    TrackStyle st = t.Style;
                    if (st != null) hash = hash * 31 + st.underlayPixels * 13 + st.underlayColor.GetHashCode();
                    hash = hash * 31 + (selected.Contains(t) ? 977 : 0);
                }
                return hash == 0 ? 1 : hash;
            }
        }

        private static int Q(float v) => Mathf.RoundToInt(v * 8f);
        private static int V(Vector3 v) => Q(v.x) * 73856093 ^ Q(v.y) * 19349663;

        // ------------------------------------------------------------------ Drawing

        private void Render(int w, int h)
        {
            if (colorTex == null || colorTex.width != w || colorTex.height != h)
            {
                Release(ref colorTex);
                Release(ref maskTex);
                colorTex = new Texture2D(w, h, TextureFormat.RGBA32, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave, name = "PixelTracks" };
                maskTex = new Texture2D(w, h, TextureFormat.Alpha8, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave, name = "TrackSelectionMask" };
                colors = new Color32[w * h];
                mask = new byte[w * h];
            }
            System.Array.Clear(colors, 0, colors.Length);
            System.Array.Clear(mask, 0, mask.Length);

            RectTransform rt = (RectTransform)transform;
            Rect r = rt.rect;
            float ps = PixelSize;
            foreach (CurvedTrackGraphic t in tracks)
            {
                t.GetWorldControlPoints(out Vector3 wa, out Vector3 w1, out Vector3 w2, out Vector3 wb);
                Vector2 a = ToPixel(rt.InverseTransformPoint(wa), r, ps);
                Vector2 p1 = ToPixel(rt.InverseTransformPoint(w1), r, ps);
                Vector2 p2 = ToPixel(rt.InverseTransformPoint(w2), r, ps);
                Vector2 b = ToPixel(rt.InverseTransformPoint(wb), r, ps);
                TrackCurveMath.Sample(a, p1, p2, b, 1.5f, pts, dist);
                TrackStyle st = t.Style;
                PixelTrackRaster.Draw(colors, selected.Contains(t) ? mask : null, w, h, pts, dist, GetPattern(t.EffectiveSprite),
                    t.EffectiveTint, t.FitWholeTiles, st != null ? st.underlayPixels : 0, st != null ? st.underlayColor : Color.clear);
            }
            colorTex.SetPixels32(colors);
            colorTex.Apply(true);
            maskTex.LoadRawTextureData(mask);
            maskTex.Apply(false);

            Place(tracksImage, w, h, ps);
            tracksImage.texture = colorTex;
            tracksImage.enabled = true;
            tracksImage.color = Color.white;
            if (selectionImage != null)
            {
                Place(selectionImage, w, h, ps);
                selectionImage.texture = maskTex;
                selectionImage.color = Color.white;
            }
        }

        private static Vector2 ToPixel(Vector3 local, Rect r, float ps) => new Vector2((local.x - r.xMin) / ps, (local.y - r.yMin) / ps);

        private static void Place(RawImage img, int w, int h, float ps)
        {
            RectTransform irt = img.rectTransform;
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.zero;
            irt.pivot = Vector2.zero;
            irt.anchoredPosition = Vector2.zero;
            irt.sizeDelta = new Vector2(w * ps, h * ps);
            irt.localRotation = Quaternion.identity;
            irt.localScale = Vector3.one;
            img.uvRect = new Rect(0f, 0f, 1f, 1f);
            img.raycastTarget = false;
        }

        private PixelTrackRaster.Pattern GetPattern(Sprite s)
        {
            if (s == null || s.texture == null) return new PixelTrackRaster.Pattern { Pixels = null, Width = 6, Height = 4 };
            Texture2D tex = s.texture;
            uint upd = tex.updateCount;
            if (patterns.TryGetValue(s, out CachedPattern c) && c.Update == upd) return c.Pattern;
            Rect sr = s.rect;
            int pw = Mathf.Max(1, Mathf.RoundToInt(sr.width)), ph = Mathf.Max(1, Mathf.RoundToInt(sr.height));
            PixelTrackRaster.Pattern p = new PixelTrackRaster.Pattern { Width = pw, Height = ph };
            if (tex.isReadable)
            {
                Color[] px = tex.GetPixels(Mathf.RoundToInt(sr.x), Mathf.RoundToInt(sr.y), pw, ph);
                p.Pixels = new Color32[px.Length];
                for (int i = 0; i < px.Length; i++) p.Pixels[i] = px[i];
            }
            else if (!warnedUnreadable)
            {
                warnedUnreadable = true;
                Debug.LogWarning($"[TrainIdle] Track pattern '{s.name}' isn't readable, drawn as a solid line. Put it in Assets/_Project/Art/UI/MapTracks/ (Read/Write is switched on there) or tick Read/Write in its import settings.", s);
            }
            patterns[s] = new CachedPattern { Pattern = p, Update = upd };
            return p;
        }
    }
}
