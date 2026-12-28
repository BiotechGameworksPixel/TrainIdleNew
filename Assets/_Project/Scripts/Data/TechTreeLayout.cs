using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>
    /// Where everything of a <see cref="TechTreeDef"/> goes on the page, in pixels with the origin at the top-left and
    /// y pointing DOWN. Shared by the in-game research panel and the Tech Tree Designer so both look the same.
    /// Rows are tiers (top to bottom), columns come from lanes, and each era gets a header strip above its first tier
    /// where its gate milestone sits (like HOI4's "Jet Engines" box).
    /// </summary>
    public sealed class TechTreeLayout
    {
        /// <summary>Units per art pixel of the UI kit. Everything on the page is a whole number of art pixels.</summary>
        public float ArtPixel { get; private set; }
        /// <summary>The kit's TechPlate at its own size (88 × 46 art pixels), so it is never stretched.</summary>
        public float CellWidth { get; private set; }
        public float CellHeight { get; private set; }
        public float GapX { get; private set; }
        public float GapY { get; private set; }
        public float LabelWidth { get; private set; }
        public float HeaderHeight { get; private set; }
        /// <summary>Header strip of an era whose gate milestone is on this page, and of one with only its name.</summary>
        public float EraHeaderHeight { get; private set; }
        public float EraNameHeight { get; private set; }
        public float Padding { get; private set; }
        /// <summary>Lane and era names sit on name plates, 14 art pixels high.</summary>
        public float PlateHeight { get; private set; }

        public TechTreeLayout() => SetArtPixel(2f);

        /// <summary>Sizes the page for a pixel size (UiTheme.ArtPixel in the game; 2 in the designer, which zooms).</summary>
        public void SetArtPixel(float units)
        {
            ArtPixel = Mathf.Max(0.5f, units);
            CellWidth = 88f * ArtPixel;
            CellHeight = 46f * ArtPixel;
            GapX = 8f * ArtPixel;
            GapY = 16f * ArtPixel;
            LabelWidth = LabelPixels(ArtPixel) * ArtPixel;
            HeaderHeight = 20f * ArtPixel;
            EraHeaderHeight = 55f * ArtPixel;
            EraNameHeight = 22f * ArtPixel;
            Padding = 8f * ArtPixel;
            PlateHeight = 14f * ArtPixel;
        }

        /// <summary>Room for the tier names left of the grid: about 90 units whatever the pixel size, it's text.</summary>
        public static int LabelPixels(float units) => Mathf.CeilToInt(90f / Mathf.Max(0.5f, units));

        public float Width { get; private set; }
        public float Height { get; private set; }
        public int Columns { get; private set; }

        private readonly Dictionary<int, float> rowTop = new Dictionary<int, float>();
        private readonly Dictionary<TechEra, Rect> eraRects = new Dictionary<TechEra, Rect>();
        private readonly Dictionary<TechEra, float> eraHeaderTop = new Dictionary<TechEra, float>();
        private TechTreeDef tree;

        public IReadOnlyDictionary<int, float> RowTops => rowTop;
        public IReadOnlyDictionary<TechEra, Rect> EraRects => eraRects;

        public static TechTreeLayout Build(TechTreeDef tree, TechTreeLayout metrics = null)
        {
            TechTreeLayout l = metrics ?? new TechTreeLayout();
            l.Rebuild(tree);
            return l;
        }

        public void Rebuild(TechTreeDef treeDef)
        {
            tree = treeDef;
            rowTop.Clear();
            eraRects.Clear();
            eraHeaderTop.Clear();
            Columns = tree != null ? tree.ColumnCount : 1;

            float y = HeaderHeight;
            if (tree != null)
            {
                foreach (int tier in tree.SortedTiers())
                {
                    foreach (TechEra e in tree.Eras)
                        if (e != null && e.fromTier == tier && !eraHeaderTop.ContainsKey(e))
                        {
                            eraHeaderTop[e] = y;
                            y += HeaderHeightOf(e);
                        }
                    rowTop[tier] = y;
                    y += CellHeight + GapY;
                }

                foreach (TechEra e in tree.Eras)
                {
                    if (e == null || !eraHeaderTop.TryGetValue(e, out float top)) continue;
                    float bottom = top + HeaderHeightOf(e);
                    foreach (KeyValuePair<int, float> kv in rowTop)
                        if (kv.Key >= e.fromTier && kv.Key <= e.toTier) bottom = Mathf.Max(bottom, kv.Value + CellHeight + GapY * 0.5f);
                    float x0 = LabelWidth - GapX * 0.5f;
                    float above = 3f * ArtPixel;
                    eraRects[e] = new Rect(x0, top - above, ColumnX(Columns) - GapX * 0.5f - x0, bottom - top + above);
                }
            }

            Width = ColumnX(Columns) - GapX * 0.5f + 2f * ArtPixel; // up to the era frames' right edge
            Height = y + Padding;
        }

        public float ColumnX(int column) => LabelWidth + column * (CellWidth + GapX);

        public float RowTop(int tier) => rowTop.TryGetValue(tier, out float y) ? y : HeaderHeight;

        /// <summary>The era whose gate milestone this slot is, or null.</summary>
        public TechEra GateEraOf(TechSlot slot)
        {
            if (tree == null || slot == null) return null;
            foreach (TechEra e in tree.Eras)
                if (e != null && !string.IsNullOrEmpty(e.gateSlotId) && e.gateSlotId == slot.id) return e;
            return null;
        }

        /// <summary>The slot's box (top-left origin, y down). Era gate milestones sit in their era's header strip.</summary>
        public Rect SlotRect(TechSlot slot)
        {
            TechEra gate = GateEraOf(slot);
            if (gate != null && eraHeaderTop.TryGetValue(gate, out float headerTop))
                return new Rect(LabelWidth, GateTop(headerTop), CellWidth, CellHeight);
            int col = tree != null ? tree.ColumnOf(slot) : 0;
            return new Rect(ColumnX(col), RowTop(slot != null ? slot.tier : 0), CellWidth, CellHeight);
        }

        private bool GateIsHere(TechEra era) => tree != null && !string.IsNullOrEmpty(era.gateSlotId) && tree.FindSlot(era.gateSlotId) != null;

        private float HeaderHeightOf(TechEra era) => GateIsHere(era) ? EraHeaderHeight : EraNameHeight;

        /// <summary>The era's name plate: to the right of its gate milestone, or at the left edge without one.</summary>
        public Rect EraTitleRect(TechEra era)
        {
            if (era == null || !eraHeaderTop.TryGetValue(era, out float top)) return Rect.zero;
            return GateIsHere(era)
                ? new Rect(LabelWidth + CellWidth + GapX, GateTop(top), 520f, PlateHeight)
                : new Rect(LabelWidth, top + 4f * ArtPixel, 520f, PlateHeight);
        }

        private float GateTop(float headerTop) => headerTop + 4f * ArtPixel;

        /// <summary>Lane header box above the first row (a name plate).</summary>
        public Rect LaneRect(TechLane lane)
        {
            if (lane == null) return Rect.zero;
            float x = ColumnX(lane.column);
            float w = lane.width * CellWidth + (lane.width - 1) * GapX;
            return new Rect(x, ArtPixel, w, PlateHeight);
        }

        /// <summary>Tier label box at the left edge of a row.</summary>
        public Rect TierLabelRect(int tier) => new Rect(4f, RowTop(tier), LabelWidth - GapX - 8f, CellHeight);

        /// <summary>The cell under a point (for the designer's drag and drop). False outside the grid rows.</summary>
        public bool TryCellAt(Vector2 point, out int tier, out int column)
        {
            tier = 0;
            column = Mathf.FloorToInt((point.x - LabelWidth + GapX * 0.5f) / (CellWidth + GapX));
            if (column < 0) column = 0;
            foreach (KeyValuePair<int, float> kv in rowTop)
                if (point.y >= kv.Value - GapY * 0.5f && point.y < kv.Value + CellHeight + GapY * 0.5f)
                {
                    tier = kv.Key;
                    return true;
                }
            return false;
        }

        /// <summary>
        /// Elbow connector from a parent box to a child box as axis-aligned segments: down from the parent, across, and
        /// into the child: from above for a later tier, from below for a child on the parent's own row (its pipe would
        /// otherwise run behind the child's box). Points are box-edge centers. The two kinds cross at different heights
        /// (4 and 11 art pixels below the parent) so they don't lie on top of each other.
        /// </summary>
        public static List<Vector2> ConnectorPoints(Rect parent, Rect child, float artPixel = 2f)
        {
            bool below = child.yMin > parent.yMax;
            Vector2 a = new Vector2(parent.center.x, parent.yMax);
            Vector2 b = new Vector2(child.center.x, below ? child.yMin : child.yMax);
            List<Vector2> pts = new List<Vector2> { a };
            if (!below || Mathf.Abs(a.x - b.x) > 0.5f)
            {
                float gap = b.y - a.y;
                float midY = !below ? Mathf.Max(a.y, b.y) + 4f * artPixel : a.y + (gap >= 15f * artPixel ? 11f * artPixel : gap * 0.5f);
                pts.Add(new Vector2(a.x, midY));
                pts.Add(new Vector2(b.x, midY));
            }
            pts.Add(b);
            return pts;
        }
    }
}
