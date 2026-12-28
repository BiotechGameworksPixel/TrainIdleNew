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
        public float CellWidth = 170f;
        public float CellHeight = 74f;
        public float GapX = 22f;
        public float GapY = 30f;
        public float LabelWidth = 96f;
        public float HeaderHeight = 40f;
        public float EraHeaderHeight = 92f;
        public float Padding = 16f;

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
                            y += EraHeaderHeight;
                        }
                    rowTop[tier] = y;
                    y += CellHeight + GapY;
                }

                foreach (TechEra e in tree.Eras)
                {
                    if (e == null || !eraHeaderTop.TryGetValue(e, out float top)) continue;
                    float bottom = top + EraHeaderHeight;
                    foreach (KeyValuePair<int, float> kv in rowTop)
                        if (kv.Key >= e.fromTier && kv.Key <= e.toTier) bottom = Mathf.Max(bottom, kv.Value + CellHeight + GapY * 0.5f);
                    float x0 = LabelWidth - GapX * 0.5f;
                    eraRects[e] = new Rect(x0, top - 6f, ColumnX(Columns) - GapX * 0.5f - x0, bottom - top + 6f);
                }
            }

            Width = ColumnX(Columns) + Padding;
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
                return new Rect(LabelWidth - GapX * 0.5f - 4f, headerTop + (EraHeaderHeight - CellHeight) * 0.5f, CellWidth, CellHeight);
            int col = tree != null ? tree.ColumnOf(slot) : 0;
            return new Rect(ColumnX(col), RowTop(slot != null ? slot.tier : 0), CellWidth, CellHeight);
        }

        /// <summary>Lane header box above the first row.</summary>
        public Rect LaneRect(TechLane lane)
        {
            if (lane == null) return Rect.zero;
            float x = ColumnX(lane.column);
            float w = lane.width * CellWidth + (lane.width - 1) * GapX;
            return new Rect(x, 4f, w, HeaderHeight - 8f);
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
        /// Elbow connector from a parent box to a child box as up to three axis-aligned segments
        /// (down from the parent, across, down into the child). Points are box-edge centers.
        /// </summary>
        public static List<Vector2> ConnectorPoints(Rect parent, Rect child)
        {
            Vector2 a = new Vector2(parent.center.x, parent.yMax);
            Vector2 b = new Vector2(child.center.x, child.yMin);
            List<Vector2> pts = new List<Vector2> { a };
            if (Mathf.Abs(a.x - b.x) > 0.5f)
            {
                float midY = b.y > a.y ? a.y + Mathf.Min(14f, (b.y - a.y) * 0.5f) : a.y + 10f;
                pts.Add(new Vector2(a.x, midY));
                pts.Add(new Vector2(b.x, midY));
            }
            pts.Add(b);
            return pts;
        }
    }
}
