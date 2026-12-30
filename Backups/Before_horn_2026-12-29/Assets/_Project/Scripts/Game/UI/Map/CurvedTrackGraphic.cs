using System.Collections.Generic;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// A UI line that curves smoothly between two points (usually two map pins) and repeats a sprite along its length,
    /// so a small tile (rails with sleepers, a dirt road, cobbles…) becomes a continuous patterned track that bends.
    /// Works with atlased sprites (each tile maps the sprite's full rect), updates live in Edit mode when the pins move,
    /// and can copy another track's shape (used for the route highlight). Scene View handles: see CurvedTrackGraphicEditor.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(CanvasRenderer))]
    [AddComponentMenu("TrainIdle/Curved Track (UI)")]
    public sealed class CurvedTrackGraphic : MaskableGraphic
    {
        public enum CurveMode
        {
            [Tooltip("Bends so trains flow through stations (CurvedTrackNetwork on the parent works out the directions).")]
            Auto,
            Straight,
            [Tooltip("You place the two control handles (drag them in the Scene View).")]
            Manual
        }

        public enum TileFit
        {
            [Tooltip("Tiles at their exact length; the last one is cut.")]
            Repeat,
            [Tooltip("Tiles stretch slightly so a whole number fits between the ends.")]
            FitWhole,
            [Tooltip("One copy of the sprite stretched over the whole track.")]
            Stretch
        }

        [Header("Ends")]
        [Tooltip("Start of the track (e.g. a map pin). Empty = use From Point.")]
        [SerializeField] private RectTransform from;
        [SerializeField] private RectTransform to;
        [Tooltip("Used when From is empty (this object's local space).")]
        [SerializeField] private Vector2 fromPoint;
        [SerializeField] private Vector2 toPoint = new Vector2(100f, 0f);
        [Tooltip("Shortens both ends (units), e.g. so the track starts at the pin's edge.")]
        [SerializeField, Min(0f)] private float endInset;

        [Header("Shape")]
        [SerializeField] private CurveMode mode = CurveMode.Auto;
        [Tooltip("How far the curve's handles reach, as a share of the track length. 0 = straight.")]
        [SerializeField, Range(0f, 1f)] private float tension = 0.35f;
        [Tooltip("Pushes the middle of the track sideways (share of the length; negative = other side).")]
        [SerializeField, Range(-1f, 1f)] private float bend;
        [Tooltip("Manual mode: handle offsets from the start and the end (local units).")]
        [SerializeField] private Vector2 handleA = new Vector2(35f, 0f);
        [SerializeField] private Vector2 handleB = new Vector2(-35f, 0f);
        [Tooltip("Copy this track's shape instead (route highlight). Ends and shape settings above are then ignored.")]
        [SerializeField] private CurvedTrackGraphic follow;
        [Tooltip("Run the copied shape from its end to its start (pattern and scrolling go the other way).")]
        [SerializeField] private bool reverse;
        [SerializeField, HideInInspector] private Vector2 autoTangentA;
        [SerializeField, HideInInspector] private Vector2 autoTangentB;

        [Header("Pattern")]
        [Tooltip("Shared look (pattern sprite, tint). When set it wins over the Sprite below; edit the asset to restyle every track using it.")]
        [SerializeField] private TrackStyle style;
        [Tooltip("One tile of the pattern, repeated along the track (left→right = along the track). Used when no Style is set.")]
        [SerializeField] private Sprite sprite;
        [SerializeField, Min(0.5f)] private float thickness = 8f;
        [Tooltip("Length of one tile along the track. 0 = keep the sprite's proportions at this thickness. " +
                 "(Ignored under a Pixel Track Renderer: it draws 1 sprite pixel = 1 map pixel.)")]
        [SerializeField, Min(0f)] private float tileLength;
        [SerializeField] private TileFit fit = TileFit.FitWhole;
        [Tooltip("Tiles per second the pattern moves along the track (0 = still).")]
        [SerializeField] private float scrollSpeed;
        [Tooltip("Shifts the pattern along the track (in tiles).")]
        [SerializeField] private float scrollOffset;
        [Tooltip("Longest straight piece used to draw the curve (units). Smaller = smoother.")]
        [SerializeField, Range(1f, 16f)] private float resolution = 3f;

        private readonly List<Vector2> points = new List<Vector2>(64);
        private readonly List<float> distances = new List<float>(64);
        private readonly List<float> breaks = new List<float>(128);
        private Vector3 lastFrom, lastTo, lastSelfPos, lastSelfScale;
        private Quaternion lastSelfRot;
        private int lastFollowVersion = -1;
        private float scrollTime;

        /// <summary>Bumps whenever the shape is rebuilt (lets followers notice).</summary>
        public int ShapeVersion { get; private set; }

        public RectTransform From => from;
        public RectTransform To => to;
        public CurveMode Mode { get => mode; set { if (mode == value) return; mode = value; SetVerticesDirty(); } }
        public float Tension { get => tension; set { tension = Mathf.Clamp01(value); SetVerticesDirty(); } }
        public float Bend { get => bend; set { bend = Mathf.Clamp(value, -1f, 1f); SetVerticesDirty(); } }
        public Vector2 HandleA { get => handleA; set { handleA = value; SetVerticesDirty(); } }
        public Vector2 HandleB { get => handleB; set { handleB = value; SetVerticesDirty(); } }
        public CurvedTrackGraphic Follow { get => follow; set { follow = value; lastFollowVersion = -1; SetVerticesDirty(); } }
        public bool Reverse { get => reverse; set { reverse = value; SetVerticesDirty(); } }
        public float Thickness { get => thickness; set { thickness = Mathf.Max(0.5f, value); SetVerticesDirty(); } }
        public float TileLength { get => tileLength; set { tileLength = Mathf.Max(0f, value); SetVerticesDirty(); } }
        public TileFit Fit { get => fit; set { fit = value; SetVerticesDirty(); } }
        public float ScrollSpeed { get => scrollSpeed; set => scrollSpeed = value; }
        public float EndInset { get => endInset; set { endInset = Mathf.Max(0f, value); SetVerticesDirty(); } }

        public Sprite Sprite
        {
            get => sprite;
            set
            {
                if (sprite == value) return;
                sprite = value;
                SetAllDirty();
            }
        }

        public TrackStyle Style { get => style; set { if (style == value) return; style = value; SetAllDirty(); } }

        /// <summary>The pattern actually drawn: the Style's sprite when a Style is set, else Sprite.</summary>
        public Sprite EffectiveSprite => style != null && style.pattern != null ? style.pattern : sprite;

        /// <summary>Graphic colour (lock / scenic tint from the map) times the Style's tint.</summary>
        public Color EffectiveTint => style != null ? color * style.tint : color;

        public bool FitWholeTiles => style != null ? style.fitWholeTiles : fit != TileFit.Repeat;

        /// <summary>True while a <see cref="PixelTrackRenderer"/> draws this track (the graphic itself then draws nothing).</summary>
        public bool PixelDriven { get; private set; }

        public void SetPixelDriven(bool on)
        {
            if (PixelDriven == on) return;
            PixelDriven = on;
            SetVerticesDirty();
        }

        public override Texture mainTexture
        {
            get
            {
                Sprite s = EffectiveSprite;
                return s != null ? s.texture : s_WhiteTexture;
            }
        }

        public void SetEnds(RectTransform start, RectTransform end)
        {
            if (from == start && to == end) return;
            from = start;
            to = end;
            SetVerticesDirty();
        }

        public void SetEndPoints(Vector2 start, Vector2 end)
        {
            fromPoint = start;
            toPoint = end;
            SetVerticesDirty();
        }

        /// <summary>Directions (this object's local space) the track leaves its two ends in Auto mode; set by CurvedTrackNetwork.</summary>
        public void SetAutoTangents(Vector2 atStart, Vector2 atEnd)
        {
            if ((autoTangentA - atStart).sqrMagnitude < 1e-6f && (autoTangentB - atEnd).sqrMagnitude < 1e-6f) return;
            autoTangentA = atStart;
            autoTangentB = atEnd;
            SetVerticesDirty();
        }

        /// <summary>Freezes the current shape into Manual handles (so it can be fine-tuned by hand).</summary>
        public void ConvertToManual()
        {
            GetLocalControlPoints(out Vector2 a, out Vector2 p1, out Vector2 p2, out Vector2 b);
            handleA = p1 - a;
            handleB = p2 - b;
            bend = 0f;
            mode = CurveMode.Manual;
            SetVerticesDirty();
        }

        // ------------------------------------------------------------------ Shape

        /// <summary>The curve's start, two control points and end in this object's local space.</summary>
        public void GetLocalControlPoints(out Vector2 a, out Vector2 p1, out Vector2 p2, out Vector2 b)
        {
            if (follow != null && follow != this)
            {
                follow.GetWorldControlPoints(out Vector3 wa, out Vector3 w1, out Vector3 w2, out Vector3 wb);
                RectTransform rt = rectTransform;
                a = rt.InverseTransformPoint(wa);
                p1 = rt.InverseTransformPoint(w1);
                p2 = rt.InverseTransformPoint(w2);
                b = rt.InverseTransformPoint(wb);
                if (reverse) { (a, b) = (b, a); (p1, p2) = (p2, p1); }
                return;
            }

            a = LocalOf(from, fromPoint);
            b = LocalOf(to, toPoint);
            switch (mode)
            {
                case CurveMode.Straight:
                    TrackCurveMath.ControlPoints(a, b, Vector2.zero, Vector2.zero, 1f / 3f, bend, out p1, out p2);
                    break;
                case CurveMode.Manual:
                    p1 = a + handleA;
                    p2 = b + handleB;
                    break;
                default:
                    TrackCurveMath.ControlPoints(a, b, autoTangentA, autoTangentB, tension, bend, out p1, out p2);
                    break;
            }
        }

        public void GetWorldControlPoints(out Vector3 a, out Vector3 p1, out Vector3 p2, out Vector3 b)
        {
            GetLocalControlPoints(out Vector2 la, out Vector2 l1, out Vector2 l2, out Vector2 lb);
            RectTransform rt = rectTransform;
            a = rt.TransformPoint(la);
            p1 = rt.TransformPoint(l1);
            p2 = rt.TransformPoint(l2);
            b = rt.TransformPoint(lb);
        }

        /// <summary>World position at <paramref name="normalized"/> (0 = start, 1 = end) of the track's length.</summary>
        public Vector3 GetWorldPointAt(float normalized)
        {
            GetLocalControlPoints(out Vector2 a, out Vector2 p1, out Vector2 p2, out Vector2 b);
            float total = TrackCurveMath.Sample(a, p1, p2, b, resolution, points, distances);
            Vector2 p = TrackCurveMath.PointAtDistance(points, distances, Mathf.Clamp01(normalized) * total, out _);
            return rectTransform.TransformPoint(p);
        }

        /// <summary>Length of the track in this object's local units.</summary>
        public float GetLength()
        {
            GetLocalControlPoints(out Vector2 a, out Vector2 p1, out Vector2 p2, out Vector2 b);
            return TrackCurveMath.Sample(a, p1, p2, b, resolution, points, distances);
        }

        private Vector2 LocalOf(RectTransform t, Vector2 fallback) =>
            t != null ? (Vector2)rectTransform.InverseTransformPoint(t.position) : fallback;

        // ------------------------------------------------------------------ Mesh

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            ShapeVersion++;
            if (PixelDriven) return;
            Sprite sprite = EffectiveSprite;
            GetLocalControlPoints(out Vector2 a, out Vector2 p1, out Vector2 p2, out Vector2 b);
            float total = TrackCurveMath.Sample(a, p1, p2, b, resolution, points, distances);
            float inset = Mathf.Min(endInset, total * 0.45f);
            float start = inset, end = total - inset, usable = end - start;
            if (usable <= 0.01f) return;

            float baseTile = tileLength > 0f ? tileLength
                : sprite != null && sprite.rect.height > 0f ? thickness * sprite.rect.width / sprite.rect.height
                : thickness * 2f;
            float tile = fit == TileFit.Stretch ? usable : TrackCurveMath.FittedTileLength(usable, baseTile, fit == TileFit.FitWhole);
            float shift = Mod((scrollOffset + scrollTime * scrollSpeed) * tile, tile);

            // Break the strip at every sample point and every tile seam (each tile maps the sprite's whole rect).
            breaks.Clear();
            breaks.Add(start);
            for (int i = 1; i < distances.Count - 1; i++)
                if (distances[i] > start && distances[i] < end) breaks.Add(distances[i]);
            for (float s = start + shift; s < end; s += tile)
                if (s > start) breaks.Add(s);
            breaks.Add(end);
            breaks.Sort();

            Vector4 uv = sprite != null ? DataUtility.GetOuterUV(sprite) : new Vector4(0f, 0f, 1f, 1f);
            Color32 c = EffectiveTint;
            float half = thickness * 0.5f;

            for (int i = 1; i < breaks.Count; i++)
            {
                float d0 = breaks[i - 1], d1 = breaks[i];
                if (d1 - d0 < 1e-4f) continue;
                float k = Mathf.Floor(((d0 + d1) * 0.5f - start - shift) / tile);
                float u0 = Mathf.Clamp01((d0 - start - shift) / tile - k);
                float u1 = Mathf.Clamp01((d1 - start - shift) / tile - k);

                Vector2 q0 = PointAndNormal(d0, out Vector2 n0);
                Vector2 q1 = PointAndNormal(d1, out Vector2 n1);
                float x0 = Mathf.Lerp(uv.x, uv.z, u0), x1 = Mathf.Lerp(uv.x, uv.z, u1);

                int v = vh.currentVertCount;
                vh.AddVert(q0 - n0 * half, c, new Vector2(x0, uv.y));
                vh.AddVert(q0 + n0 * half, c, new Vector2(x0, uv.w));
                vh.AddVert(q1 + n1 * half, c, new Vector2(x1, uv.w));
                vh.AddVert(q1 - n1 * half, c, new Vector2(x1, uv.y));
                vh.AddTriangle(v, v + 1, v + 2);
                vh.AddTriangle(v + 2, v + 3, v);
            }
        }

        private Vector2 PointAndNormal(float d, out Vector2 normal)
        {
            Vector2 p = TrackCurveMath.PointAtDistance(points, distances, d, out _);
            Vector2 back = TrackCurveMath.PointAtDistance(points, distances, d - 0.75f, out _);
            Vector2 ahead = TrackCurveMath.PointAtDistance(points, distances, d + 0.75f, out _);
            Vector2 dir = ahead - back;
            dir = dir.sqrMagnitude > 1e-8f ? dir.normalized : Vector2.right;
            normal = new Vector2(-dir.y, dir.x);
            return p;
        }

        private static float Mod(float x, float m) => m <= 0f ? 0f : x - m * Mathf.Floor(x / m);

        // ------------------------------------------------------------------ Live updates

        private void Update()
        {
            RectTransform rt = rectTransform;
            bool dirty = false;
            Vector3 fa = from != null ? from.position : Vector3.zero;
            Vector3 fb = to != null ? to.position : Vector3.zero;
            if (fa != lastFrom || fb != lastTo) { lastFrom = fa; lastTo = fb; dirty = true; }
            if (rt.position != lastSelfPos || rt.rotation != lastSelfRot || rt.lossyScale != lastSelfScale)
            {
                lastSelfPos = rt.position;
                lastSelfRot = rt.rotation;
                lastSelfScale = rt.lossyScale;
                dirty = true;
            }
            if (follow != null && follow.ShapeVersion != lastFollowVersion) { lastFollowVersion = follow.ShapeVersion; dirty = true; }
            if (Mathf.Abs(scrollSpeed) > 1e-4f && Application.isPlaying)
            {
                scrollTime += Time.unscaledDeltaTime;
                if (scrollTime > 10000f) scrollTime = 0f;
                dirty = true;
            }
            if (dirty) SetVerticesDirty();
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            SetAllDirty();
        }
#endif
    }
}
