using System;
using System.Collections.Generic;
using TMPro;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.EventSystems;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The HOI4-style grid of one tech tree tab on its board: lane headers along the top, tier labels on the left, era
    /// frames, lines (<see cref="TechTreeLinks"/>: solid = required, dashed = one is enough) and a <see cref="TechSlotCard"/>
    /// per slot. Moved by dragging with the left or the middle mouse button, zoomed with the wheel at the mouse or the + and −
    /// buttons, in steps that keep the letters sharp (<see cref="ZoomSteps"/>). Layout comes from <see cref="TechTreeLayout"/>.
    /// </summary>
    public sealed class TechTreeGridView : MonoBehaviour, IScrollHandler, IInitializePotentialDragHandler, IBeginDragHandler, IEndDragHandler
    {
        [SerializeField] private UnityEngine.UI.ScrollRect scroll;
        [SerializeField] private RectTransform content;
        [SerializeField] private TechSlotCard cardPrefab;
        [Tooltip("Inactive Text used as the template for lane headers and tier labels.")]
        [SerializeField] private TMP_Text labelTemplate;

        [Header("Sprites")]
        [SerializeField] private Sprite eraFrameSprite;
        [Tooltip("Plate behind the era names.")]
        [SerializeField] private Sprite eraPlateSprite;
        [Tooltip("Plate behind the lane titles, quieter than the era names.")]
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

        [Header("Zoom")]
        [SerializeField] private UnityEngine.UI.Button zoomInButton;
        [SerializeField] private UnityEngine.UI.Button zoomOutButton;
        [Tooltip("Furthest and closest zoom, 1 = the boxes at their own size.")]
        [SerializeField, Range(0.1f, 1f)] private float minZoom = 0.3f;
        [SerializeField, Range(1f, 4f)] private float maxZoom = 2f;
        [Tooltip("Zoomed out further than this, the boxes show only their picture.")]
        [SerializeField, Range(0f, 1f)] private float textFromZoom = 0.45f;
        [Tooltip("How quickly the view eases to the new zoom (higher = snappier).")]
        [SerializeField, Min(1f)] private float zoomSmoothing = 18f;
        [Tooltip("Free space right of the tree in UI units, so that you can move it out from under the zoom buttons.")]
        [SerializeField, Min(0f)] private float roomForButtons = 62.5f;

        private const float WheelPause = 0.06f; // a touchpad sends many small turns

        private float zoom = 1f, targetZoom = 1f, stepsFor = -1f, lastWheel = -1f;
        private Vector2 zoomAt, zoomPoint; // this point of the tree stays at this place of the board
        private List<float> steps;
        private bool dragging, buttonsWired;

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

        /// <summary>The zoom the view has or is on its way to; 1 = the boxes at their own size.</summary>
        public float Zoom => targetZoom;
        public bool IsBrief => targetZoom < textFromZoom;

        public void Configure(UnityEngine.UI.ScrollRect scrollRect, RectTransform contentRect, TechSlotCard card,
            TMP_Text template, Sprite eraFrame, Sprite eraPlate, Sprite laneHeader, float unitsPerArtPixel)
        {
            artPixel = unitsPerArtPixel;
            scroll = scrollRect; content = contentRect; cardPrefab = card; labelTemplate = template;
            eraFrameSprite = eraFrame; eraPlateSprite = eraPlate; laneHeaderSprite = laneHeader;
        }

        public void ConfigureBoard(RectTransform patternRect, float repeat, Color plateText)
        {
            laneTitleColor = plateText;
            pattern = patternRect;
            patternSize = repeat;
        }

        public void ConfigureZoom(UnityEngine.UI.Button plus, UnityEngine.UI.Button minus, float buttonRoom)
        {
            zoomInButton = plus; zoomOutButton = minus;
            roomForButtons = buttonRoom;
        }

        private void Awake()
        {
            if (buttonsWired) return;
            buttonsWired = true;
            if (zoomInButton != null) zoomInButton.onClick.AddListener(ZoomIn);
            if (zoomOutButton != null) zoomOutButton.onClick.AddListener(ZoomOut);
        }

        private void OnDisable()
        {
            dragging = false;
            FinishZoom();
        }

        private void LateUpdate()
        {
            if (content == null) return;
            if (!Mathf.Approximately(stepsFor, PixelText.CanvasScale)) FitZoomToScreen();
            if (zoom != targetZoom)
            {
                float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * zoomSmoothing);
                ShowZoom(Mathf.Abs(zoom - targetZoom) < 0.004f ? targetZoom : Mathf.Lerp(zoom, targetZoom, k));
            }
            if (pattern == null) return;
            float repeat = patternSize * zoom;
            Vector2 at = content.anchoredPosition;
            at = new Vector2(Mathf.Repeat(at.x, repeat) - repeat, Mathf.Repeat(at.y, repeat));
            if ((pattern.anchoredPosition - at).sqrMagnitude > 1e-4f) pattern.anchoredPosition = at;
        }

        // ------------------------------------------------------------------ Zoom

        /// <summary>
        /// The zooms at which a font pixel is a whole number of screen pixels and as big as the boxes ask for, and 1.
        /// <paramref name="fontPixel"/> = UI units of a font pixel at zoom 1, <paramref name="scale"/> = screen pixels per
        /// unit (0 = not known). On a small screen, where the letters can't get any smaller, there is still one step to
        /// see more of the tree.
        /// </summary>
        public static List<float> ZoomSteps(float fontPixel, float scale, float min, float max)
        {
            List<float> all = new List<float>();
            float one = fontPixel * scale;
            for (int n = 1; one > 0f && n <= one * max + 0.01f; n++)
            {
                float z = n / one;
                if (z >= min && Mathf.Abs(z - 1f) > 0.12f) all.Add(z);
            }
            all.Add(1f);
            all.Sort();
            if (all[0] > 0.6f) all.Insert(0, Mathf.Max(min, 0.5f));
            if (all[all.Count - 1] < 1.2f) all.Add(Mathf.Min(max, 1.5f));
            return all;
        }

        public void ZoomIn() => ZoomStep(1, ViewSize * new Vector2(0.5f, -0.5f));
        public void ZoomOut() => ZoomStep(-1, ViewSize * new Vector2(0.5f, -0.5f));

        /// <summary>One step closer (1) or further away (-1); <paramref name="at"/>, from the board's upper left corner, stays in place.</summary>
        public void ZoomStep(int direction, Vector2 at)
        {
            if (content == null) return;
            FitZoomToScreen();
            int to = Nearest(targetZoom) + direction;
            if (to < 0 || to >= steps.Count) return;
            if (scroll != null) scroll.StopMovement();
            zoomAt = at;
            zoomPoint = (at - content.anchoredPosition) / zoom;
            targetZoom = steps[to];
            DressForZoom();
            DesktopWidgetWindow.Instance?.NoteActivity();
        }

        private Vector2 ViewSize => ((RectTransform)content.parent).rect.size;

        private int Nearest(float z)
        {
            int best = 0;
            for (int i = 1; i < steps.Count; i++)
                if (Mathf.Abs(steps[i] - z) < Mathf.Abs(steps[best] - z)) best = i;
            return best;
        }

        /// <summary>Another UI size has other steps: goes to the nearest one.</summary>
        private void FitZoomToScreen()
        {
            if (steps != null && Mathf.Approximately(stepsFor, PixelText.CanvasScale)) return;
            stepsFor = PixelText.CanvasScale;
            float fontPixel = labelTemplate != null && labelTemplate.TryGetComponent(out PixelText p) ? p.FontPixelUnits : 0.8f * artPixel;
            steps = ZoomSteps(fontPixel, stepsFor, minZoom, maxZoom);
            FinishZoom();
            float to = steps[Nearest(targetZoom)];
            zoomAt = Vector2.zero;
            zoomPoint = -content.anchoredPosition / zoom;
            targetZoom = to;
            ShowZoom(to);
            DressForZoom();
        }

        private void FinishZoom()
        {
            if (content != null && zoom != targetZoom) ShowZoom(targetZoom);
        }

        private void ShowZoom(float z)
        {
            zoom = z;
            content.localScale = new Vector3(z, z, 1f);
            content.sizeDelta = new Vector2(layout.Width + roomForButtons / z, layout.Height);
            MoveTo(zoomAt - zoomPoint * z);
            if (pattern == null) return;
            // As big as the board and one repeat more, whatever its scale.
            pattern.localScale = content.localScale;
            pattern.sizeDelta = ViewSize * (1f / z - 1f) + Vector2.one * patternSize;
        }

        /// <summary>Moves the tree, as far as the board allows.</summary>
        private void MoveTo(Vector2 position)
        {
            Vector2 over = Vector2.Max(Vector2.zero, content.sizeDelta * zoom - ViewSize);
            content.anchoredPosition = new Vector2(Mathf.Clamp(position.x, -over.x, 0f), Mathf.Clamp(position.y, 0f, over.y));
        }

        /// <summary>Texts, boxes and buttons for the zoom the view goes to.</summary>
        private void DressForZoom()
        {
            foreach (PixelText t in content.GetComponentsInChildren<PixelText>(true)) t.SetZoom(targetZoom);
            foreach (TechSlotCard card in cards.Values) if (card != null) card.SetBrief(IsBrief);
            if (steps == null) return;
            int at = Nearest(targetZoom);
            if (zoomInButton != null) zoomInButton.interactable = at < steps.Count - 1;
            if (zoomOutButton != null) zoomOutButton.interactable = at > 0;
        }

        public void OnScroll(PointerEventData e)
        {
            if (content == null || dragging || Mathf.Approximately(e.scrollDelta.y, 0f) || Time.unscaledTime - lastWheel < WheelPause) return;
            lastWheel = Time.unscaledTime;
            RectTransform view = (RectTransform)content.parent;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(view, e.position, e.enterEventCamera, out Vector2 at)) return;
            ZoomStep(e.scrollDelta.y > 0f ? 1 : -1, at - new Vector2(view.rect.xMin, view.rect.yMax));
        }

        public void OnInitializePotentialDrag(PointerEventData e) => FinishZoom();
        public void OnBeginDrag(PointerEventData e) { FinishZoom(); dragging = e.button != PointerEventData.InputButton.Right; }
        public void OnEndDrag(PointerEventData e) => dragging = false;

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
            zoomAt = zoomPoint = Vector2.zero;
            ShowZoom(targetZoom);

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
                UnityEngine.UI.Image plate = MakeImage($"EraPlate_{era.id}", eraPlateSprite, true, r);
                plate.color = Color.Lerp(Color.white, Brighten(era.tint), laneTintStrength);
                TMP_Text t = MakeLabel($"EraTitle_{era.id}", r, era.title, TextAnchor.MiddleCenter);
                t.color = laneTitleColor;
                t.OneLine(false);
                // The room the name takes before its letters are rounded down to the screen, so it fits at every zoom.
                float full = t.TryGetComponent(out PixelText p) ? p.FontPixelUnits * t.font.faceInfo.pointSize / t.fontSize : 1f;
                r.width = Mathf.Max(layout.CellWidth, Mathf.Ceil((t.preferredWidth * Mathf.Max(1f, full) + 20f * artPixel) / artPixel) * artPixel);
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
            DressForZoom();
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
                        status = ups > 0 ? $"Upgrades {upsDone}/{ups}" : "Researched"; // the green plate says that it is researched
                        break;
                    case TechSlotState.Researching:
                        status = a != null ? $"{TechTreeManager.FormatSeconds(a.remaining)} left" : "Researching";
                        break;
                    default:
                        if (s.kind == TechSlotKind.BuildRank) { status = state == TechSlotState.Available ? "1 build point" : ""; break; }
                        status = $"${tech.GetSlotMoneyCost(s)} · {Rough(tech.GetSlotResearchSeconds(s))}";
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
            FinishZoom();
            scroll.StopMovement();
            Vector2 view = ViewSize;
            MoveTo(new Vector2(view.x * 0.5f - r.center.x * zoom, r.center.y * zoom - view.y * 0.5f));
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

        /// <summary>Time on a box: no seconds from ten minutes up, there is no room for them. The exact time is on the button beside the tree.</summary>
        private static string Rough(float seconds) =>
            seconds >= 600f && seconds < 3570f ? $"{Mathf.RoundToInt(seconds / 60f)}m" : TechTreeManager.FormatSeconds(seconds);
    }
}
