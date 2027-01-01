using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// A plain rectangle for the sky's own pictures. Sky, glow and weather are painted into a small texture first, one texel
    /// per art pixel, and shown here enlarged; the lamp is drawn by its material.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SkyQuad : MaskableGraphic
    {
        /// <summary>What was painted; null = the material draws by itself.</summary>
        public RenderTexture Picture { get; private set; }
        /// <summary>Seconds since it was painted.</summary>
        public float Age { get; set; }
        private Rect painted;

        public override Texture mainTexture => Picture != null ? Picture : s_WhiteTexture;

        /// <summary>
        /// Paints the part <paramref name="at"/> of the world (whole px) with the material, at most <paramref name="perSecond"/> times
        /// a second (0 = always).
        /// </summary>
        public void Paint(Material by, Rect at, float dt, float perSecond)
        {
            Age += dt;
            int w = Mathf.Clamp((int)at.width, 1, 8192), h = Mathf.Clamp((int)at.height, 1, 4096);
            if (Picture == null || Picture.width != w || Picture.height != h)
            {
                Drop();
                Picture = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                {
                    name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave, useMipMap = false,
                };
                SetMaterialDirty();
            }
            bool lost = !Picture.IsCreated(); // the graphics card may throw it away, for example after the PC slept
            if (!lost && perSecond > 0f && painted == at && Age < 1f / perSecond - 0.002f) return;
            Age = 0f;
            painted = at;
            by.SetVector(PaintId, new Vector4(at.x, at.y, w, h));
            RenderTexture was = RenderTexture.active;
            Graphics.Blit(null, Picture, by);
            RenderTexture.active = was;
        }

        private static readonly int PaintId = Shader.PropertyToID("_Paint");

        private void Drop()
        {
            if (Picture == null) return;
            Picture.Release();
            if (Application.isPlaying) Destroy(Picture);
            else DestroyImmediate(Picture);
            Picture = null;
        }

        protected override void OnDestroy()
        {
            Drop();
            base.OnDestroy();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            Rect r = rectTransform.rect; // not rounded to screen pixels: its pixels lie on the land's
            vh.Clear();
            Color32 c = color;
            vh.AddVert(new Vector3(r.xMin, r.yMin), c, new Vector2(0f, 0f));
            vh.AddVert(new Vector3(r.xMin, r.yMax), c, new Vector2(0f, 1f));
            vh.AddVert(new Vector3(r.xMax, r.yMax), c, new Vector2(1f, 1f));
            vh.AddVert(new Vector3(r.xMax, r.yMin), c, new Vector2(1f, 0f));
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }
    }
}
