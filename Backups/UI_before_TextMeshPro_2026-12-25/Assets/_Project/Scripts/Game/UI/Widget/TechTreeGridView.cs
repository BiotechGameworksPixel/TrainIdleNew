using System;
using System.Collections.Generic;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The scrolling HOI4-style grid of one tech tree tab: lane headers along the top, tier labels on the left,
    /// era frames, elbow connectors (solid = required, dotted = any-of) and a <see cref="TechSlotCard"/> per slot.
    /// Layout comes from <see cref="TechTreeLayout"/>; every visual is a sprite from the builder (UiTheme).
    /// </summary>
    public sealed class TechTreeGridView : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.ScrollRect scroll;
        [SerializeField] private RectTransform content;
        [SerializeField] private TechSlotCard cardPrefab;
        [Tooltip("Inactive Text used as the template for lane headers and tier labels.")]
        [SerializeField] private UnityEngine.UI.Text labelTemplate;

        [Header("Sprites")]
        [SerializeField] private Sprite connectorSprite;
        [SerializeField] private Sprite connectorActiveSprite;
        [SerializeField] private Sprite connectorAnyOfSprite;
        [SerializeField] private Sprite eraFrameSprite;
        [SerializeField] private Sprite laneHeaderSprite;
        [Tooltip("UI units per art pixel of the kit: boxes, gaps and pipes are sized with it.")]
        [SerializeField, Min(0.5f)] private float artPixel = 2f;
        [Tooltip("How much of the lane's own colour (Tech Tree Designer) shows on its title plate.")]
        [SerializeField, Range(0f, 1f)] private float laneTintStrength = 0.35f;
        [Tooltip("Text on the lane title plates.")]
        [SerializeField] private Color laneTitleColor = new Color(0.16f, 0.07f, 0.09f, 1f);

        private readonly TechTreeLayout layout = new TechTreeLayout();
        private readonly Dictionary<string, TechSlotCard> cards = new Dictionary<string, TechSlotCard>();
        private readonly List<(UnityEngine.UI.Image img, string parentId, string childId, bool anyOf)> connectors =
            new List<(UnityEngine.UI.Image, string, string, bool)>();
        private TechTreeDef shownTree;
        private RectTransform links;

        public TechTreeDef ShownTree => shownTree;
        public event Action<TechSlot> SlotClicked;

        public void Configure(UnityEngine.UI.ScrollRect scrollRect, RectTransform contentRect, TechSlotCard card,
            UnityEngine.UI.Text template, Sprite connector, Sprite connectorActive, Sprite connectorAnyOf,
            Sprite eraFrame, Sprite laneHeader, float unitsPerArtPixel)
        {
            artPixel = unitsPerArtPixel;
            scroll = scrollRect; content = contentRect; cardPrefab = card; labelTemplate = template;
            connectorSprite = connector; connectorActiveSprite = connectorActive; connectorAnyOfSprite = connectorAnyOf;
            eraFrameSprite = eraFrame; laneHeaderSprite = laneHeader;
        }

        /// <summary>Lays out the whole tab. Call when the tab changes; use <see cref="RefreshStates"/> otherwise.</summary>
        public void Rebuild(TechTreeDef tree)
        {
            shownTree = tree;
            cards.Clear();
            connectors.Clear();
            if (content == null) return;
            for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);
            if (tree == null) return;

            layout.SetArtPixel(artPixel);
            layout.Rebuild(tree);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, 1f);
            content.sizeDelta = new Vector2(layout.Width, layout.Height);
            content.anchoredPosition = Vector2.zero;

            // 1. Era frames (behind everything).
            foreach (KeyValuePair<TechEra, Rect> kv in layout.EraRects)
            {
                UnityEngine.UI.Image frame = MakeImage($"Era_{kv.Key.id}", eraFrameSprite, true, kv.Value);
                frame.color = kv.Key.tint;
            }

            // 2. Lane headers and tier labels.
            foreach (TechLane lane in tree.Lanes)
            {
                if (lane == null) continue;
                Rect r = layout.LaneRect(lane);
                if (laneHeaderSprite != null)
                {
                    UnityEngine.UI.Image bg = MakeImage($"Lane_{lane.id}", laneHeaderSprite, true, r);
                    bg.color = Color.Lerp(Color.white, Brighten(lane.tint), laneTintStrength);
                }
                UnityEngine.UI.Text laneTitle = MakeLabel($"LaneTitle_{lane.id}", r, lane.title, TextAnchor.MiddleCenter);
                laneTitle.fontStyle = FontStyle.Bold;
                if (laneHeaderSprite != null) laneTitle.color = laneTitleColor;
            }
            foreach (int tier in tree.SortedTiers())
            {
                TechTierRow row = tree.FindTier(tier);
                MakeLabel($"Tier_{tier}", layout.TierLabelRect(tier), row != null ? row.label : $"Tier {tier}", TextAnchor.MiddleLeft);
            }

            // 3. Connectors, in their own layer so lit ones can go over dark ones without covering the cards.
            GameObject linksGo = new GameObject("Links", typeof(RectTransform));
            links = (RectTransform)linksGo.transform;
            links.SetParent(content, false);
            links.anchorMin = Vector2.zero;
            links.anchorMax = Vector2.one;
            links.offsetMin = Vector2.zero;
            links.offsetMax = Vector2.zero;
            foreach (TechSlot s in tree.Slots)
            {
                if (s == null) continue;
                foreach (string p in s.prerequisites) AddConnector(tree, p, s, false);
                foreach (string p in s.anyOfPrerequisites) AddConnector(tree, p, s, true);
            }

            // 4. Era names on plates of their own, so no pipe runs through the text.
            foreach (TechEra era in layout.EraRects.Keys)
            {
                Rect r = layout.EraTitleRect(era);
                UnityEngine.UI.Image plate = MakeImage($"EraPlate_{era.id}", laneHeaderSprite, true, r);
                plate.color = Color.Lerp(Color.white, Brighten(era.tint), laneTintStrength);
                UnityEngine.UI.Text t = MakeLabel($"EraTitle_{era.id}", r, era.title, TextAnchor.MiddleCenter);
                t.fontStyle = FontStyle.Bold;
                t.color = laneTitleColor;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                r.width = Mathf.Max(layout.CellWidth, Mathf.Ceil((t.preferredWidth + 20f * artPixel) / artPixel) * artPixel);
                Place(plate.rectTransform, r);
                Place(t.rectTransform, r);
            }

            // 5. Slot cards on top.
            foreach (TechSlot s in tree.Slots)
            {
                if (s == null || string.IsNullOrEmpty(s.id) || cardPrefab == null) continue;
                TechSlotCard card = Instantiate(cardPrefab, content, false);
                card.name = $"Slot_{s.id}";
                Rect r = layout.SlotRect(s);
                Place(card.Rect, r);
                TechSlot captured = s;
                card.SetClick(() => SlotClicked?.Invoke(captured));
                cards[s.id] = card;
            }
        }

        /// <summary>Updates card states, progress and connector highlights without rebuilding.</summary>
        public void RefreshStates(TechTreeManager tech, TechSlot selected)
        {
            if (shownTree == null || tech == null) return;
            foreach (TechSlot s in shownTree.Slots)
            {
                if (s == null || !cards.TryGetValue(s.id, out TechSlotCard card) || card == null) continue;
                TechSlotState state = tech.GetSlotState(shownTree, s);
                bool visible = state != TechSlotState.Hidden;
                if (card.gameObject.activeSelf != visible) card.gameObject.SetActive(visible);
                if (!visible) continue;

                ActiveResearch a = tech.GetActive(s.id);
                string status;
                switch (state)
                {
                    case TechSlotState.Researched:
                        int ups = 0, upsDone = 0;
                        foreach (TechUpgrade u in s.upgrades) { if (u == null) continue; ups++; if (tech.GetUpgradeRank(u.id) > 0) upsDone++; }
                        status = ups > 0 ? $"Researched · upgrades {upsDone}/{ups}" : "Researched";
                        break;
                    case TechSlotState.Researching:
                        status = a != null ? $"{TechTreeManager.FormatSeconds(a.remaining)} left" : "Researching";
                        break;
                    default:
                        status = $"${tech.GetSlotMoneyCost(s)} · {TechTreeManager.FormatSeconds(tech.GetSlotResearchSeconds(s))}";
                        break;
                }
                card.Bind(state, s.Title, s.Icon, status, a != null ? a.Progress01 : 0f, selected == s);
            }

            foreach (var c in connectors)
            {
                if (c.img == null) continue;
                // A model that isn't shown yet has no pipe either.
                bool shown = !cards.TryGetValue(c.childId, out TechSlotCard child) || child == null || child.gameObject.activeSelf;
                if (c.img.gameObject.activeSelf != shown) c.img.gameObject.SetActive(shown);
                bool lit = tech.IsSlotResearched(c.parentId) && connectorActiveSprite != null;
                bool dashed = !lit && c.anyOf && connectorAnyOfSprite != null;
                Sprite sp = lit ? connectorActiveSprite : dashed ? connectorAnyOfSprite : connectorSprite;
                if (c.img.sprite == sp) continue;
                c.img.sprite = sp;
                c.img.type = dashed ? UnityEngine.UI.Image.Type.Tiled : UnityEngine.UI.Image.Type.Sliced;
                if (lit) c.img.transform.SetAsLastSibling();
            }
        }

        /// <summary>Scrolls so the slot is in view.</summary>
        public void ScrollTo(TechSlot slot)
        {
            if (scroll == null || content == null || slot == null || shownTree == null) return;
            Rect r = layout.SlotRect(slot);
            RectTransform viewport = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            float maxX = Mathf.Max(1f, layout.Width - viewport.rect.width);
            float maxY = Mathf.Max(1f, layout.Height - viewport.rect.height);
            scroll.horizontalNormalizedPosition = Mathf.Clamp01((r.center.x - viewport.rect.width * 0.5f) / maxX);
            scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01((r.center.y - viewport.rect.height * 0.5f) / maxY);
        }

        // ------------------------------------------------------------------ Helpers

        /// <summary>The colour at full brightness, so a dark lane colour tints the plate instead of darkening it.</summary>
        private static Color Brighten(Color c)
        {
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            return max > 0.01f ? new Color(c.r / max, c.g / max, c.b / max, 1f) : Color.white;
        }

        private void AddConnector(TechTreeDef tree, string parentId, TechSlot child, bool anyOf)
        {
            TechSlot parent = tree.FindSlot(parentId);
            if (parent == null) return;
            List<Vector2> pts = TechTreeLayout.ConnectorPoints(layout.SlotRect(parent), layout.SlotRect(child), artPixel);
            for (int i = 1; i < pts.Count; i++)
            {
                Vector2 a = pts[i - 1], b = pts[i];
                float half = 1.5f * artPixel; // a pipe is 3 art pixels thick
                Rect seg = Mathf.Abs(a.x - b.x) < 0.5f
                    ? Rect.MinMaxRect(a.x - half, Mathf.Min(a.y, b.y) - half, a.x + half, Mathf.Max(a.y, b.y) + half)
                    : Rect.MinMaxRect(Mathf.Min(a.x, b.x) - half, a.y - half, Mathf.Max(a.x, b.x) + half, a.y + half);
                seg = OnPixels(seg);
                UnityEngine.UI.Image img = MakeImage($"Link_{parentId}_{child.id}_{i}", connectorSprite, true, seg, links);
                connectors.Add((img, parentId, child.id, anyOf));
            }
        }

        /// <summary>Edges on whole art pixels, so a pipe never comes out a screen pixel thinner than its neighbour.</summary>
        private Rect OnPixels(Rect r) => Rect.MinMaxRect(Down(r.xMin), Down(r.yMin), Down(r.xMax), Down(r.yMax));

        private float Down(float v) => Mathf.Floor(v / artPixel + 0.01f) * artPixel;

        private UnityEngine.UI.Image MakeImage(string name, Sprite sprite, bool sliced, Rect r, RectTransform parent = null)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent != null ? parent : content, false);
            Place(rt, r);
            UnityEngine.UI.Image img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.type = sliced ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.pixelsPerUnitMultiplier = 2f / artPixel; // the kit is imported at 2 units per art pixel
            img.raycastTarget = false;
            return img;
        }

        private UnityEngine.UI.Text MakeLabel(string name, Rect r, string text, TextAnchor anchor)
        {
            UnityEngine.UI.Text t;
            if (labelTemplate != null)
            {
                t = Instantiate(labelTemplate, content, false);
                t.gameObject.SetActive(true);
            }
            else
            {
                GameObject go = new GameObject(name, typeof(RectTransform));
                go.transform.SetParent(content, false);
                t = go.AddComponent<UnityEngine.UI.Text>();
                t.font = UiBuilder.DefaultFont;
                t.fontSize = 12;
            }
            t.name = name;
            t.text = text;
            t.alignment = anchor;
            t.raycastTarget = false;
            Place(t.rectTransform, r);
            return t;
        }

        /// <summary>Places a rect given in layout space (top-left origin, y down).</summary>
        private static void Place(RectTransform rt, Rect r)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(r.x, -r.y);
            rt.sizeDelta = new Vector2(r.width, r.height);
        }
    }
}
