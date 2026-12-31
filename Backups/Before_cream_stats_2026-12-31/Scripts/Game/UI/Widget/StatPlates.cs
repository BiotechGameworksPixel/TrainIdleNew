using TMPro;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The coloured plates behind the important numbers of a text. <see cref="Stat.Mark"/> marks a number in the text; this
    /// object, which stands right before the text in the prefab so it is drawn behind it, draws a sliced sprite under every
    /// marked part and gives its letters their colour. It keeps itself on the text's place.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StatPlates : MaskableGraphic
    {
        [SerializeField] private TMP_Text text;
        [Tooltip("In the order of StatKind: Good, Speed, Room, Cost, Bad, Plain. All sprites from one image.")]
        [SerializeField] private UiStat[] looks = new UiStat[0];
        [Tooltip("UI units per art pixel of the kit (HUD builder).")]
        [SerializeField, Min(0.1f)] private float artPixel = 2.5f;
        [Tooltip("How far a plate goes over and under the capitals, in art pixels.")]
        [SerializeField, Min(0f)] private float over = 2f;

        private static readonly VertexHelper Quads = new VertexHelper();
        private Mesh plates;
        private bool dirty;

        public TMP_Text Text => text;
        public int LookCount => looks != null ? looks.Length : 0;
        /// <summary>How many plates show now.</summary>
        public int Shown { get; private set; }

        public void Configure(TMP_Text of, UiStat[] kinds, float unitsPerArtPixel)
        {
            text = of; looks = kinds; artPixel = unitsPerArtPixel;
            raycastTarget = false;
        }

        public override Texture mainTexture =>
            looks != null && looks.Length > 0 && looks[0].plate != null ? looks[0].plate.texture : base.mainTexture;

        protected override void OnEnable()
        {
            base.OnEnable();
            if (text != null) text.OnPreRenderText += Colour;
            Canvas.willRenderCanvases += Draw; // after the canvas has laid out and made its texts
            dirty = true;
        }

        protected override void OnDisable()
        {
            if (text != null) text.OnPreRenderText -= Colour;
            Canvas.willRenderCanvases -= Draw;
            base.OnDisable();
        }

        protected override void OnDestroy()
        {
            if (plates != null) { if (Application.isPlaying) Destroy(plates); else DestroyImmediate(plates); }
            base.OnDestroy();
        }

        /// <summary>The plates are drawn in <see cref="Draw"/>: the text is not ready yet when the canvas asks for this.</summary>
        protected override void UpdateGeometry() => dirty = true;

        private bool TryLook(TMP_LinkInfo link, out UiStat look)
        {
            look = default;
            if (!int.TryParse(link.GetLinkID(), out int kind) || looks == null || kind < 0 || kind >= looks.Length) return false;
            look = looks[kind];
            return look.plate != null;
        }

        private void Colour(TMP_TextInfo info)
        {
            dirty = true;
            for (int l = 0; l < info.linkCount; l++)
            {
                TMP_LinkInfo link = info.linkInfo[l];
                if (!TryLook(link, out UiStat look)) continue;
                Color32 ink = new Color(look.text.r, look.text.g, look.text.b, look.text.a * text.color.a);
                for (int i = 0; i < link.linkTextLength; i++)
                {
                    TMP_CharacterInfo c = info.characterInfo[link.linkTextfirstCharacterIndex + i];
                    if (!c.isVisible) continue;
                    Color32[] colours = info.meshInfo[c.materialReferenceIndex].colors32;
                    for (int v = 0; v < 4; v++) colours[c.vertexIndex + v] = ink;
                }
            }
        }

        private void Draw()
        {
            if (text == null) return;
            bool show = text.isActiveAndEnabled && !string.IsNullOrEmpty(text.text); // an empty text keeps its last letters' places
            if (show) Follow();
            if (!dirty && show == (Shown >= 0)) return;
            dirty = false;
            Quads.Clear();
            Shown = show ? 0 : -1;
            if (show) Fill(text.textInfo);
            if (plates == null) plates = new Mesh { name = "Stat plates", hideFlags = HideFlags.HideAndDontSave };
            Quads.FillMesh(plates);
            canvasRenderer.SetMesh(plates);
        }

        /// <summary>Same parent, same place: the letters' positions count for the plates too.</summary>
        private void Follow()
        {
            RectTransform to = text.rectTransform, me = rectTransform;
            if (me.anchorMin != to.anchorMin) me.anchorMin = to.anchorMin;
            if (me.anchorMax != to.anchorMax) me.anchorMax = to.anchorMax;
            if (me.pivot != to.pivot) me.pivot = to.pivot;
            if (me.sizeDelta != to.sizeDelta) me.sizeDelta = to.sizeDelta;
            if (me.anchoredPosition != to.anchoredPosition) me.anchoredPosition = to.anchoredPosition;
        }

        private void Fill(TMP_TextInfo info)
        {
            float side = Stat.Side * text.fontSize, cap = text.font.faceInfo.capLine * text.fontSize / text.font.faceInfo.pointSize * text.font.faceInfo.scale;
            for (int l = 0; l < info.linkCount; l++)
            {
                TMP_LinkInfo link = info.linkInfo[l];
                if (!TryLook(link, out UiStat look)) continue;
                int from = link.linkTextfirstCharacterIndex, end = Mathf.Min(from + link.linkTextLength, info.characterCount);
                while (from < end)
                {
                    // One plate for each line it is on; marked parts stay together unless they are wider than the text.
                    int line = info.characterInfo[from].lineNumber, to = from;
                    while (to + 1 < end && info.characterInfo[to + 1].lineNumber == line) to++;
                    TMP_CharacterInfo a = info.characterInfo[from], b = info.characterInfo[to];
                    if (a.isVisible || b.isVisible)
                    {
                        AddPlate(look.plate, Rect.MinMaxRect(Whole(a.origin - side), Whole(a.baseLine - over * artPixel),
                            Whole(b.xAdvance + side), Whole(a.baseLine + cap + over * artPixel)));
                        Shown++;
                    }
                    from = to + 1;
                }
            }
        }

        /// <summary>On whole screen pixels, like the letters.</summary>
        private static float Whole(float units)
        {
            float scale = PixelText.CanvasScale;
            return scale > 0f ? Mathf.Round(units * scale) / scale : units;
        }

        private static readonly float[] X = new float[4], Y = new float[4], U = new float[4], V = new float[4];

        /// <summary>A sprite stretched by its borders.</summary>
        private void AddPlate(Sprite s, Rect r)
        {
            Vector4 outer = UnityEngine.Sprites.DataUtility.GetOuterUV(s), inner = UnityEngine.Sprites.DataUtility.GetInnerUV(s), edge = s.border * artPixel;
            X[0] = r.xMin; X[1] = r.xMin + edge.x; X[2] = r.xMax - edge.z; X[3] = r.xMax;
            Y[0] = r.yMin; Y[1] = r.yMin + edge.y; Y[2] = r.yMax - edge.w; Y[3] = r.yMax;
            U[0] = outer.x; U[1] = inner.x; U[2] = inner.z; U[3] = outer.z;
            V[0] = outer.y; V[1] = inner.y; V[2] = inner.w; V[3] = outer.w;
            Color32 tint = color;
            for (int x = 0; x < 3; x++)
                for (int y = 0; y < 3; y++)
                {
                    int i = Quads.currentVertCount;
                    Quads.AddVert(new Vector3(X[x], Y[y]), tint, new Vector4(U[x], V[y]));
                    Quads.AddVert(new Vector3(X[x], Y[y + 1]), tint, new Vector4(U[x], V[y + 1]));
                    Quads.AddVert(new Vector3(X[x + 1], Y[y + 1]), tint, new Vector4(U[x + 1], V[y + 1]));
                    Quads.AddVert(new Vector3(X[x + 1], Y[y]), tint, new Vector4(U[x + 1], V[y]));
                    Quads.AddTriangle(i, i + 1, i + 2);
                    Quads.AddTriangle(i + 2, i + 3, i);
                }
        }
    }
}
