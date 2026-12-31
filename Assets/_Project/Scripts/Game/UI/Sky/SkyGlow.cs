using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>The light of one car's or station's windows, drawn over it and a margin around it (material from <see cref="SkyGlowMaps"/>).</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SkyGlow : MaskableGraphic
    {
        public const string ObjectName = "SkyWindowGlow";

        private Sprite shown;
        private Vector2 who;

        public override Texture mainTexture => shown != null ? shown.texture : s_WhiteTexture;

        /// <summary>Puts a glow with this look exactly over the picture.</summary>
        public void Over(Image picture, Material look)
        {
            if (shown != picture.sprite) { shown = picture.sprite; SetMaterialDirty(); }
            if (material != look) material = look;
            Vector2 life = picture.TryGetComponent(out PixelEdges edges) ? edges.Who : Vector2.zero;
            if (life != who) { who = life; SetVerticesDirty(); }
            RectTransform from = picture.rectTransform, to = rectTransform;
            Rect r = from.rect, art = shown.packed ? shown.textureRect : shown.rect;
            Vector2 margin = new Vector2(SkyGlowMaps.Margin * r.width / Mathf.Max(1f, art.width), SkyGlowMaps.Margin * r.height / Mathf.Max(1f, art.height));
            Vector2 size = r.size + margin * 2f;
            if (to.sizeDelta != size) to.sizeDelta = size;
            Vector3 middle = to.parent.InverseTransformPoint(from.TransformPoint(r.center));
            if (to.localPosition != middle) to.localPosition = middle;
            if (to.rotation != from.rotation) to.rotation = from.rotation;
            Vector3 a = from.lossyScale, b = to.parent.lossyScale;
            Vector3 scale = new Vector3(b.x != 0f ? a.x / b.x : 1f, b.y != 0f ? a.y / b.y : 1f, 1f);
            if (to.localScale != scale) to.localScale = scale;
            if (!enabled) enabled = true;
        }

        public static SkyGlow Make(Transform parent)
        {
            GameObject go = new GameObject(ObjectName, typeof(RectTransform));
            go.hideFlags = Application.isPlaying ? HideFlags.None : HideFlags.HideAndDontSave;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            SkyGlow g = go.AddComponent<SkyGlow>();
            g.raycastTarget = false;
            return g;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            Rect r = rectTransform.rect; // not rounded to screen pixels, or it would slide against the car
            vh.Clear();
            Color32 c = color;
            vh.AddVert(new Vector3(r.xMin, r.yMin), c, new Vector4(0f, 0f, who.x, who.y));
            vh.AddVert(new Vector3(r.xMin, r.yMax), c, new Vector4(0f, 1f, who.x, who.y));
            vh.AddVert(new Vector3(r.xMax, r.yMax), c, new Vector4(1f, 1f, who.x, who.y));
            vh.AddVert(new Vector3(r.xMax, r.yMin), c, new Vector4(1f, 0f, who.x, who.y));
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }
    }
}
