using System;
using System.Collections.Generic;
using TMPro;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The HOI4-style grid of one tech tree tab on its board: lane headers along the top, tier labels on the left, era
    /// frames, lines (<see cref="TechTreeLinks"/>: solid = required, dashed = one is enough) and a <see cref="TechSlotCard"/>
    /// per slot. Moved by dragging with the left or the middle mouse button. Layout comes from <see cref="TechTreeLayout"/>.
    /// </summary>
    public sealed class TechTreeGridView : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.ScrollRect scroll;
        [SerializeField] private RectTransform content;
        [SerializeField] private TechSlotCard cardPrefab;
        [Tooltip("Inactive Text used as the template for lane headers and tier labels.")]
        [SerializeField] private TMP_Text labelTemplate;

        [Header("Sprites")]
        [SerializeField] private Sprite eraFrameSprite;
        [SerializeField] private Sprite laneHeaderSprite;
        [Tooltip("UI units per art pixel of the kit: boxes, gaps and pipes are sized with it.")]
        [SerializeField, Min(0.5f)] private float artPixel = 2f;
        [Tooltip("How much of the lane's own colour (Tech Tree Designer) shows on its title plate.")]
        [SerializeField, Range(0f, 1f)] private float laneTintStrength = 0.35f;
        [Tooltip("Text on the lane title plates.")]
        [SerializeField] private Color laneTitleColor = new Color(1f, 0.98f, 0.94f, 1f);

        [Header("Lines")]
        [SerializeField] private TechTreeLinks.Colors lineColors = TechTreeLinks.Colors.Default;

        [Header("Board")]
        [Tooltip("The pattern behind the tree. It moves along with the tree and repeats without end.")]
        [SerializeField] private RectTransform pattern;
        [Tooltip("Size of one repeat of the pattern in UI units.")]
        [SerializeField, Min(1f)] private float patternSize = 80f;

        private readonly TechTreeLayout layout = new TechTreeLayout();
        private readonly Dictionary<string, TechSlotCard> cards = new Dictionary<string, TechSlotCard>();
        private TechTreeDef shownTree;
        private TechTreeLinks links;
        private UnityEngine.UI.RawImage linkImage;
        private Texture2D linkPicture;
        private readonly System.Text.StringBuilder linkState = new System.Text.StringBuilder();
        private string paintedState;

        public TechTreeDef ShownTree => shownTree;
        public event Action<TechSlot> SlotClicked;

        public void Configure(UnityEngine.UI.ScrollRect scrollRect, RectTransform contentRect, TechSlotCard card,
            TMP_Text template, Sprite eraFrame, Sprite laneHeader, float unitsPerArtPixel)
        {
            artPixel = unitsPerArtPixel;
            scroll = scrollRect; content = contentRect; cardPrefab = card; labelTemplate = template;
            eraFrameSprite = eraFrame; laneHeaderSprite = laneHeader;
        }

        public void ConfigureBoard(RectTransform patternRect, float repeat, Color plateText)
        {
            laneTitleColor = plateText;
            pattern = patternRect;
            patternSize = repeat;
        }

        private void LateUpdate()
        {
            if (pattern == null || content == null) return;
            Vector2 at = content.anchoredPosition;
            at = new Vector2(Mathf.Repeat(at.x, patternSize) - patternSize, Mathf.Repeat(at.y, patternSize));
            if ((pattern.anchoredPosition - at).sqrMagnitude > 1e-4f) pattern.anchoredPosition = at;
        }

        private void OnDestroy()
        {
            if (linkPicture != null) Remove(linkPicture);
        }

        private static void Remove(UnityEngine.Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        /// <summary>Lays out the whole tab. Call when the tab changes; use <see cref="RefreshStates"/> otherwise.</summary>
        public void Rebuild(TechTreeDef tree)
        {
            shownTree = tree;
            cards.Clear();
            links = null;
            linkImage = null;
            paintedState = null;
            if (content == null) return;
            for (int i = content.childCount - 1; i >= 0; i--) Remove(content.GetChild(i).gameObject);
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
                TMP_Text laneTitle = MakeLabel($"LaneTitle_{lane.id}", r, lane.title, TextAnchor.MiddleCenter);
                if (laneHeaderSprite != null) laneTitle.color = laneTitleColor;
            }
            foreach (int tier in tree.SortedTiers())
            {
                TechTierRow row = tree.FindTier(tier);
                MakeLabel($"Tier_{tier}", layout.TierLabelRect(tier), row != null ? row.label : $"Tier {tier}", TextAnchor.MiddleLeft);
            }

            // 3. All lines in one picture; RefreshStates paints it.
            links = TechTreeLinks.From(tree, layout);
            GameObject linksGo = new GameObject("Lines", typeof(RectTransform));
            linksGo.transform.SetParent(content, false);
            linkImage = linksGo.AddComponent<UnityEngine.UI.RawImage>();
            linkImage.raycastTarget = false;
            linkImage.enabled = false; // nothing painted yet
            Place(linkImage.rectTransform, new Rect(0f, 0f, links.Width * artPixel, links.Height * artPixel));

            // 4. Era names on plates of their own, so no line runs through the text.
            foreach (TechEra era in layout.EraRects.Keys)
            {
                Rect r = layout.EraTitleRect(era);
                UnityEngine.UI.Image plate = MakeImage($"EraPlate_{era.id}", laneHeaderSprite, true, r);
                plate.color = Color.Lerp(Color.white, Brighten(era.tint), laneTintStrength);
                TMP_Text t = MakeLabel($"EraTitle_{era.id}", r, era.title, TextAnchor.MiddleCenter);
                t.color = laneTitleColor;
                t.OneLine(false);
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
                        if (s.kind == TechSlotKind.BuildRank) { status = "Chosen"; break; }
                        int ups = 0, upsDone = 0;
                        foreach (TechUpgrade u in s.upgrades) { if (u == null) continue; ups++; if (tech.GetUpgradeRank(u.id) > 0) upsDone++; }
                        status = ups > 0 ? $"Researched · upgrades {upsDone}/{ups}" : "Researched";
                        break;
                    case TechSlotState.Researching:
                        status = a != null ? $"{TechTreeManager.FormatSeconds(a.remaining)} left" : "Researching";
                        break;
                    default:
                        if (s.kind == TechSlotKind.BuildRank) { status = state == TechSlotState.Available ? "1 build point" : ""; break; }
                        status = $"${tech.GetSlotMoneyCost(s)} · {TechTreeManager.FormatSeconds(tech.GetSlotResearchSeconds(s))}";
                        break;
                }
                card.Bind(state, s.Title, s.Icon, status, a != null ? a.Progress01 : 0f, selected == s);
            }

            PaintLinks(tech);
        }

        /// <summary>Paints the lines again when something they show has changed.</summary>
        private void PaintLinks(TechTreeManager tech)
        {
            if (links == null || linkImage == null) return;
            linkState.Clear();
            foreach (TechSlot s in shownTree.Slots)
                if (s != null) linkState.Append(tech.IsSlotResearched(s.id) ? 'R' : IsShown(s.id) ? 's' : '-');
            string now = linkState.ToString();
            if (now == paintedState) return;
            paintedState = now;

            if (linkPicture == null || linkPicture.width != links.Width || linkPicture.height != links.Height)
            {
                if (linkPicture != null) Remove(linkPicture);
                linkPicture = new Texture2D(links.Width, links.Height, TextureFormat.RGBA32, false)
                {
                    name = "Tech tree lines", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
                };
            }
            linkPicture.SetPixels32(links.Paint(IsShown, tech.IsSlotResearched, lineColors));
            linkPicture.Apply(false);
            linkImage.texture = linkPicture;
            linkImage.enabled = true;
        }

        /// <summary>A model that isn't shown yet has no line either.</summary>
        private bool IsShown(string slotId) => cards.TryGetValue(slotId, out TechSlotCard card) && card != null && card.gameObject.activeSelf;

        /// <summary>The box of a slot, null while it isn't shown.</summary>
        public Transform BoxOf(TechSlot slot) => slot != null && IsShown(slot.id) ? cards[slot.id].transform : null;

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

        private UnityEngine.UI.Image MakeImage(string name, Sprite sprite, bool sliced, Rect r)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(content, false);
            Place(rt, r);
            UnityEngine.UI.Image img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.type = sliced ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.pixelsPerUnitMultiplier = 2f / artPixel; // the kit is imported at 2 units per art pixel
            img.raycastTarget = false;
            return img;
        }

        private TMP_Text MakeLabel(string name, Rect r, string text, TextAnchor anchor)
        {
            TMP_Text t;
            if (labelTemplate != null)
            {
                t = Instantiate(labelTemplate, content, false);
                t.gameObject.SetActive(true);
            }
            else
            {
                GameObject go = new GameObject(name, typeof(RectTransform));
                go.transform.SetParent(content, false);
                t = go.AddComponent<TextMeshProUGUI>();
                t.fontSize = 12f;
            }
            t.name = name;
            t.text = text;
            t.alignment = UiText.Align(anchor);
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
