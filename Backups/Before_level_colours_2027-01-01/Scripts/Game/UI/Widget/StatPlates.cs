using TMPro;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// One plate behind each group of stats in a text. <see cref="Stat.Mark"/> marks a stat in the text; this object, which
    /// stands right before the text in the prefab so it is drawn behind it, gives the marked letters their colour and draws a
    /// sliced sprite behind all lines with stats that follow each other. It keeps itself on the text's place.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StatPlates : MaskableGraphic
    {
        [SerializeField] private TMP_Text text;
        [Tooltip("In the order of StatKind: Good, Speed, Room, Cost, Bad, Plain, Xp, Lead.")]
        [SerializeField] private UiStat[] looks = new UiStat[0];
        [Tooltip("The plate behind a group. Empty: only the colours, for texts that stand on a plate already.")]
        [SerializeField] private Sprite group;
        [Tooltip("UI units per art pixel of the kit (HUD builder).")]
        [SerializeField, Min(0.1f)] private float artPixel = 2.5f;
        [Tooltip("How far a plate goes over and under the capitals, in art pixels.")]
        [SerializeField, Min(0f)] private float over = 2f;

        private int fromLine, toLine = int.MaxValue;

        private static readonly VertexHelper Quads = new VertexHelper();
        private Mesh plates;
        private bool dirty;

        public TMP_Text Text => text;
        /// <summary>Draws the plate behind a group itself, instead of standing on one.</summary>
        public bool HasPlate => group != null;
        public int LookCount => looks != null ? looks.Length : 0;
        /// <summary>How many groups show now.</summary>
        public int Shown { get; private set; }

        /// <summary>
        /// Plates only behind some of the text's lines (a wrapped sentence is one line), <paramref name="to"/> not included:
        /// another object with another plate has the rest.
        /// </summary>
        public void Only(int from, int to = int.MaxValue)
        {
            if (from == fromLine && to == toLine) return;
            fromLine = from;
            toLine = to;
            dirty = true;
        }

        public void Configure(TMP_Text of, UiStat[] kinds, Sprite plate, float unitsPerArtPixel)
        {
            text = of; looks = kinds; group = plate; artPixel = unitsPerArtPixel;
            raycastTarget = false;
        }

        public void SetLooks(UiStat[] kinds) => looks = kinds;

        public override Texture mainTexture => group != null ? group.texture : base.mainTexture;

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

        private static readonly string Lead = ((int)StatKind.Lead).ToString();

        private bool TryLook(TMP_LinkInfo link, out UiStat look)
        {
            look = default;
            string id = link.GetLinkID();
            int own = id.IndexOf('#'); // "3#46586E": this one has its own colour
            if (!int.TryParse(own < 0 ? id : id.Substring(0, own), out int kind) || looks == null || kind < 0 || kind >= looks.Length) return false;
            look = looks[kind];
            if (own >= 0 && ColorUtility.TryParseHtmlString(id.Substring(own), out Color colour)) look.text = colour;
            return true;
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
            if (show && group != null) Fill(text.textInfo);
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
            if (info.linkCount == 0) return;
            float unit = text.fontSize / text.font.faceInfo.pointSize * text.font.faceInfo.scale, cap = text.font.faceInfo.capLine * unit;
            float side = Stat.Side * text.fontSize, up = over * artPixel;
            Rect box = default;
            bool open = false, under = false;
            int line = -1;
            for (int first = 0; first < info.lineCount;)
            {
                // A sentence that goes on in the next line belongs together.
                int last = first;
                while (last + 1 < info.lineCount && info.characterInfo[info.lineInfo[last].lastCharacterIndex].character != '\n') last++;
                bool stats = HasStat(info, first, last);
                line++;
                if (stats && (line < fromLine || line >= toLine))
                {
                    // On the other object's plate. The lower one starts a pixel later, for a gap.
                    if (open) AddGroup(box);
                    open = false;
                    under = true;
                    first = last + 1;
                    continue;
                }
                if (!stats) under = false;
                int start = stats ? PlateStart(info, first, last) : -1; // after a word in front, or where the line starts
                if (stats && open && start >= 0 && text.horizontalAlignment == HorizontalAlignmentOptions.Left
                    && Mathf.Abs(info.characterInfo[start].origin - side - box.xMin) > side)
                {
                    // Another indent is another plate; the two leave a gap between them.
                    AddGroup(Rect.MinMaxRect(box.xMin, box.yMin + artPixel, box.xMax, box.yMax));
                    open = false;
                    under = true;
                }
                if (!stats && open) { AddGroup(box); open = false; }
                for (int l = first; stats && l <= last; l++)
                {
                    TMP_LineInfo row = info.lineInfo[l];
                    if (row.visibleCharacterCount == 0) continue;
                    TMP_CharacterInfo a = info.characterInfo[Mathf.Max(row.firstVisibleCharacterIndex, start)], b = info.characterInfo[row.lastVisibleCharacterIndex];
                    Rect r = Rect.MinMaxRect(a.origin - side, a.baseLine - up, b.xAdvance + side, a.baseLine + cap + up);
                    for (int i = row.firstVisibleCharacterIndex; i <= row.lastVisibleCharacterIndex; i++)
                    {
                        // A picture in the line is higher than the letters: one art pixel of plate stays around it.
                        TMP_CharacterInfo c = info.characterInfo[i];
                        if (c.elementType != TMP_TextElementType.Sprite) continue;
                        r.yMax = Mathf.Max(r.yMax, c.topLeft.y + artPixel);
                        r.yMin = Mathf.Min(r.yMin, c.bottomLeft.y - artPixel);
                    }
                    if (under) { r.yMax -= artPixel; under = false; }
                    box = open ? Rect.MinMaxRect(Mathf.Min(box.xMin, r.xMin), r.yMin, Mathf.Max(box.xMax, r.xMax), box.yMax) : r;
                    open = true;
                }
                first = last + 1;
            }
            if (open) AddGroup(box);
        }

        private void AddGroup(Rect r)
        {
            AddPlate(group, Rect.MinMaxRect(Whole(r.xMin), Whole(r.yMin), Whole(r.xMax), Whole(r.yMax)));
            Shown++;
        }

        /// <summary>The first letter that belongs on the plate.</summary>
        private static int PlateStart(TMP_TextInfo info, int firstLine, int lastLine)
        {
            int from = info.lineInfo[firstLine].firstVisibleCharacterIndex, to = info.lineInfo[lastLine].lastCharacterIndex;
            for (int l = 0; l < info.linkCount; l++)
            {
                TMP_LinkInfo link = info.linkInfo[l];
                if (link.linkTextfirstCharacterIndex != from || link.GetLinkID() != Lead) continue;
                for (int i = from + link.linkTextLength; i <= to; i++) if (info.characterInfo[i].isVisible) return i;
            }
            return from;
        }

        private bool HasStat(TMP_TextInfo info, int firstLine, int lastLine)
        {
            int from = info.lineInfo[firstLine].firstCharacterIndex, to = info.lineInfo[lastLine].lastCharacterIndex;
            for (int l = 0; l < info.linkCount; l++)
            {
                int at = info.linkInfo[l].linkTextfirstCharacterIndex;
                if (at >= from && at <= to && info.linkInfo[l].GetLinkID() != Lead && TryLook(info.linkInfo[l], out _)) return true;
            }
            return false;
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
