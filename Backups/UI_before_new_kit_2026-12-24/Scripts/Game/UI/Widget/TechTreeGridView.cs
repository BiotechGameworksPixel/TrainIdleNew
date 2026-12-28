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
        [SerializeField] private float connectorThickness = 4f;

        private readonly TechTreeLayout layout = new TechTreeLayout();
        private readonly Dictionary<string, TechSlotCard> cards = new Dictionary<string, TechSlotCard>();
        private readonly List<(UnityEngine.UI.Image img, string parentId, bool anyOf)> connectors =
            new List<(UnityEngine.UI.Image, string, bool)>();
        private TechTreeDef shownTree;

        public TechTreeDef ShownTree => shownTree;
        public event Action<TechSlot> SlotClicked;

        public void Configure(UnityEngine.UI.ScrollRect scrollRect, RectTransform contentRect, TechSlotCard card,
            UnityEngine.UI.Text template, Sprite connector, Sprite connectorActive, Sprite connectorAnyOf,
            Sprite eraFrame, Sprite laneHeader)
        {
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
                UnityEngine.UI.Text t = MakeLabel($"EraTitle_{kv.Key.id}",
                    new Rect(kv.Value.x + layout.CellWidth + 12f, kv.Value.y + 6f, 520f, 24f), kv.Key.title, TextAnchor.MiddleLeft);
                t.fontStyle = FontStyle.Bold;
            }

            // 2. Lane headers and tier labels.
            foreach (TechLane lane in tree.Lanes)
            {
                if (lane == null) continue;
                Rect r = layout.LaneRect(lane);
                if (laneHeaderSprite != null)
                {
                    UnityEngine.UI.Image bg = MakeImage($"Lane_{lane.id}", laneHeaderSprite, true, r);
                    bg.color = lane.tint;
                }
                MakeLabel($"LaneTitle_{lane.id}", r, lane.title, TextAnchor.MiddleCenter).fontStyle = FontStyle.Bold;
            }
            foreach (int tier in tree.SortedTiers())
            {
                TechTierRow row = tree.FindTier(tier);
                MakeLabel($"Tier_{tier}", layout.TierLabelRect(tier), row != null ? row.label : $"Tier {tier}", TextAnchor.MiddleLeft);
            }

            // 3. Connectors.
            foreach (TechSlot s in tree.Slots)
            {
                if (s == null) continue;
                foreach (string p in s.prerequisites) AddConnector(tree, p, s, false);
                foreach (string p in s.anyOfPrerequisites) AddConnector(tree, p, s, true);
            }

            // 4. Slot cards on top.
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
                bool lit = tech.IsSlotResearched(c.parentId);
                Sprite sp = lit && connectorActiveSprite != null ? connectorActiveSprite
                    : (c.anyOf && connectorAnyOfSprite != null ? connectorAnyOfSprite : connectorSprite);
                if (c.img.sprite != sp) c.img.sprite = sp;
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

        private void AddConnector(TechTreeDef tree, string parentId, TechSlot child, bool anyOf)
        {
            TechSlot parent = tree.FindSlot(parentId);
            if (parent == null) return;
            List<Vector2> pts = TechTreeLayout.ConnectorPoints(layout.SlotRect(parent), layout.SlotRect(child));
            for (int i = 1; i < pts.Count; i++)
            {
                Vector2 a = pts[i - 1], b = pts[i];
                float half = connectorThickness * 0.5f;
                Rect seg = Mathf.Abs(a.x - b.x) < 0.5f
                    ? new Rect(a.x - half, Mathf.Min(a.y, b.y) - half, connectorThickness, Mathf.Abs(b.y - a.y) + connectorThickness)
                    : new Rect(Mathf.Min(a.x, b.x) - half, a.y - half, Mathf.Abs(b.x - a.x) + connectorThickness, connectorThickness);
                UnityEngine.UI.Image img = MakeImage($"Link_{parentId}_{child.id}_{i}", connectorSprite, false, seg);
                if (anyOf) img.type = UnityEngine.UI.Image.Type.Tiled;
                connectors.Add((img, parentId, anyOf));
            }
        }

        private UnityEngine.UI.Image MakeImage(string name, Sprite sprite, bool sliced, Rect r)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(content, false);
            Place(rt, r);
            UnityEngine.UI.Image img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.type = sliced ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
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
