using System.Collections.Generic;
using TMPro;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>Something the game makes that a tour can point at by name ("@rest"): list rows and Shop cards.</summary>
    public interface IUiTourTarget
    {
        string TourKey { get; }
    }

    /// <summary>
    /// The tour of a window (its i button): a frame around one thing at a time and a small plate beside it that explains it,
    /// with Prev, Next and a close button. One for all windows (WidgetHud ▸ PF_UiTour); the steps are in Data/Tours.
    /// The window works as usual meanwhile. While another window lies on top the tour is out of sight, and it ends with its
    /// window. Frame, plate and pointer are normal objects in the prefab; the code moves them and fills in the texts.
    /// </summary>
    [DefaultExecutionOrder(100)] // after the windows have moved
    public sealed class UiTour : MonoBehaviour
    {
        [SerializeField] private RectTransform frame;
        [SerializeField] private RectTransform plate;
        [Tooltip("Small arrow from the plate to the frame, drawn pointing up.")]
        [SerializeField] private RectTransform pointer;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text text;
        [SerializeField] private TMP_Text count;
        [SerializeField] private UiButton prevButton;
        [SerializeField] private UiButton nextButton;
        [SerializeField] private Button closeButton;

        [Header("Sizes in UI units (the HUD builder fills them in for the kit's pixel size)")]
        [Tooltip("Room between the frame and what it is around.")]
        [SerializeField, Min(0f)] private float padding = 5f;
        [Tooltip("Room between the frame and the plate, for the pointer.")]
        [SerializeField, Min(0f)] private float gap = 15f;
        [Tooltip("Height of the plate without its text.")]
        [SerializeField, Min(0f)] private float plateRoom = 85f;
        [SerializeField, Min(0.1f)] private float artPixel = 2.5f;

        private const float LookAgain = 0.2f; // seconds: rows come, go and change places while trains run
        private static readonly Vector3[] Corners = new Vector3[4];

        private readonly List<RectTransform> targets = new List<RectTransform>();
        private WidgetPanel panel;
        private int index;
        private float lookTimer;
        private string tabBefore, tabSet;
        private bool wired;

        /// <summary>The window whose tour is on; null = none.</summary>
        public WidgetPanel Panel => panel;
        public int Index => index;
        public bool IsShowing => plate != null && plate.gameObject.activeSelf;
        /// <summary>The step's own target is there (otherwise it points at its stand-in).</summary>
        public bool TargetFound { get; private set; }
        public RectTransform Plate => plate;
        public RectTransform Frame => frame;
        public TMP_Text Text => text;

        public void Configure(RectTransform ring, RectTransform tourPlate, RectTransform arrow, TMP_Text titleText, TMP_Text stepText, TMP_Text countText,
            UiButton prev, UiButton next, Button close, float ringPadding, float plateGap, float roomAroundText, float unitsPerArtPixel)
        {
            frame = ring; plate = tourPlate; pointer = arrow; title = titleText; text = stepText; count = countText;
            prevButton = prev; nextButton = next; closeButton = close;
            padding = ringPadding; gap = plateGap; plateRoom = roomAroundText; artPixel = unitsPerArtPixel;
        }

        private void OnEnable() => Show(false);
        private void OnDisable() => End();

        public void Begin(WidgetPanel window)
        {
            End();
            if (window == null || window.Tour == null || window.Tour.steps.Count == 0) return;
            if (!wired && closeButton != null)
            {
                wired = true;
                closeButton.onClick.AddListener(End);
            }
            panel = window;
            tabBefore = window.TourTab;
            tabSet = null;
            window.TourShown(true);
            Go(0);
        }

        public void End() => End(false);

        /// <param name="stay">Leaves the window on the tab it is on.</param>
        public void End(bool stay)
        {
            WidgetPanel was = panel;
            panel = null;
            targets.Clear();
            Show(false);
            if (was == null) return;
            // Back to the tab the player came from, unless they went to another one meanwhile.
            if (!stay && tabSet != null && tabBefore != null && was.TourTab == tabSet && tabSet != tabBefore) was.TourTab = tabBefore;
            was.TourShown(false);
        }

        public void Next()
        {
            if (panel == null) return;
            if (index + 1 < panel.Tour.steps.Count) Go(index + 1);
            else End();
        }

        public void Prev()
        {
            if (panel != null && index > 0) Go(index - 1);
        }

        private void Go(int step)
        {
            index = step;
            UiTourStep s = panel.Tour.steps[index];
            if (!string.IsNullOrEmpty(s.tab) && panel.TourTab != s.tab) panel.TourTab = s.tab;
            if (!string.IsNullOrEmpty(s.tab)) tabSet = s.tab;
            panel.PrepareTourStep(s.target);
            Canvas.ForceUpdateCanvases(); // new rows have their places
            Look();
            if (targets.Count > 0)
            {
                panel.RevealTourTarget(targets[0]);
                Canvas.ForceUpdateCanvases();
            }
            int last = panel.Tour.steps.Count - 1;
            prevButton.Set("Prev", Prev, index > 0, UiButtonStyle.Secondary);
            nextButton.Set(index < last ? "Next" : "Done", Next, true, UiButtonStyle.Primary);
            count.text = $"{index + 1}/{last + 1}";
            LateUpdate();
        }

        /// <summary>Finds what the step points at and says the text that goes with it.</summary>
        private void Look()
        {
            lookTimer = LookAgain;
            UiTourStep s = panel.Tour.steps[index];
            TargetFound = Find(s.target);
            if (!TargetFound && !Find(s.elsewhere)) targets.Add(panel.Rect);
            title.text = s.title;
            text.text = TargetFound || string.IsNullOrEmpty(s.textElsewhere) ? s.text : s.textElsewhere;
        }

        private bool Find(string where)
        {
            targets.Clear();
            if (string.IsNullOrEmpty(where)) return false;
            foreach (string option in where.Split('|'))
            {
                foreach (string part in option.Split('+'))
                {
                    RectTransform t = panel.FindTourTarget(part.Trim());
                    if (t != null) targets.Add(t);
                }
                if (targets.Count > 0) return true;
            }
            return false;
        }

        private void LateUpdate()
        {
            if (panel == null) return;
            bool top = panel.IsOpen && (panel.Hud == null || panel.Hud.TopPanel == panel);
            if (top != IsShowing) Show(top);
            if (!top) return;
            lookTimer -= Time.unscaledDeltaTime;
            if (lookTimer <= 0f || Gone()) Look();
            Place();
        }

        private bool Gone()
        {
            foreach (RectTransform t in targets)
                if (t == null || !t.gameObject.activeInHierarchy) return true;
            return false;
        }

        private void Show(bool on)
        {
            foreach (RectTransform part in new[] { frame, plate, pointer })
                if (part != null && part.gameObject.activeSelf != on) part.gameObject.SetActive(on);
        }

        // ------------------------------------------------------------------ Where things go

        private void Place()
        {
            RectTransform space = (RectTransform)transform;
            Canvas canvas = GetComponentInParent<Canvas>();
            Rect screen = canvas != null ? RectIn(space, (RectTransform)canvas.rootCanvas.transform) : space.rect;

            bool seen = Visible(space, out Rect around);
            if (!seen) around = RectIn(space, panel.Rect); // scrolled out of view by the player
            around = Rect.MinMaxRect(
                Mathf.Max(screen.xMin, Snap(around.xMin - padding, space.rect.xMin, false)), Mathf.Max(screen.yMin, Snap(around.yMin - padding, space.rect.yMin, false)),
                Mathf.Min(screen.xMax, Snap(around.xMax + padding, space.rect.xMin, true)), Mathf.Min(screen.yMax, Snap(around.yMax + padding, space.rect.yMin, true)));
            if (frame.gameObject.activeSelf != seen) frame.gameObject.SetActive(seen);
            Put(frame, around);

            float width = plate.rect.width - (text.rectTransform.offsetMin.x - text.rectTransform.offsetMax.x);
            Vector2 size = new Vector2(plate.sizeDelta.x, Mathf.Ceil((plateRoom + text.HeightFor(width)) / artPixel) * artPixel);
            Side side = PlaceBeside(around, size, screen, gap, out Rect at);
            at.position = new Vector2(Snap(at.xMin, space.rect.xMin, false), Snap(at.yMin, space.rect.yMin, false));
            Put(plate, at);
            PlacePointer(side, at, around, space.rect.min, seen);
        }

        private void PlacePointer(Side side, Rect at, Rect around, Vector2 origin, bool seen)
        {
            bool on = seen && side != Side.Over;
            if (pointer.gameObject.activeSelf != on) pointer.gameObject.SetActive(on);
            if (!on) return;
            float half = pointer.rect.width * 0.5f + 3f * artPixel; // clear of the plate's corners
            float x = Snap(Mathf.Clamp(around.center.x, at.xMin + half, at.xMax - half), origin.x, false);
            float y = Snap(Mathf.Clamp(around.center.y, at.yMin + half, at.yMax - half), origin.y, false);
            // Its foot covers the plate's edge.
            Vector2 foot = side == Side.Below ? new Vector2(x, at.yMax - artPixel) : side == Side.Above ? new Vector2(x, at.yMin + artPixel)
                : side == Side.Right ? new Vector2(at.xMin + artPixel, y) : new Vector2(at.xMax - artPixel, y);
            pointer.pivot = new Vector2(0.5f, 0f);
            pointer.localPosition = foot;
            pointer.localRotation = Quaternion.Euler(0f, 0f, side == Side.Below ? 0f : side == Side.Above ? 180f : side == Side.Right ? 90f : -90f);
        }

        /// <summary>The side of the target the plate is on.</summary>
        public enum Side { Below, Above, Right, Left, Over }

        /// <summary>The first side with room for the plate, in the middle of the target as far as the screen allows. Without room anywhere: over its lower right corner.</summary>
        public static Side PlaceBeside(Rect target, Vector2 size, Rect screen, float gap, out Rect at)
        {
            float x = Mathf.Clamp(target.center.x - size.x * 0.5f, screen.xMin, Mathf.Max(screen.xMin, screen.xMax - size.x));
            float y = Mathf.Clamp(target.center.y - size.y * 0.5f, screen.yMin, Mathf.Max(screen.yMin, screen.yMax - size.y));
            if (target.yMin - gap - size.y >= screen.yMin) { at = new Rect(new Vector2(x, target.yMin - gap - size.y), size); return Side.Below; }
            if (target.yMax + gap + size.y <= screen.yMax) { at = new Rect(new Vector2(x, target.yMax + gap), size); return Side.Above; }
            if (target.xMax + gap + size.x <= screen.xMax) { at = new Rect(new Vector2(target.xMax + gap, y), size); return Side.Right; }
            if (target.xMin - gap - size.x >= screen.xMin) { at = new Rect(new Vector2(target.xMin - gap - size.x, y), size); return Side.Left; }
            at = new Rect(new Vector2(Mathf.Clamp(target.xMax - gap - size.x, screen.xMin, Mathf.Max(screen.xMin, screen.xMax - size.x)),
                Mathf.Clamp(target.yMin + gap, screen.yMin, Mathf.Max(screen.yMin, screen.yMax - size.y))), size);
            return Side.Over;
        }

        /// <summary>The part of the targets you can see: a list shows only what is inside its view.</summary>
        private bool Visible(RectTransform space, out Rect all)
        {
            all = default;
            bool any = false;
            foreach (RectTransform t in targets)
            {
                Rect r = RectIn(space, t);
                for (Transform p = t.parent; p != null && p != panel.transform; p = p.parent)
                    if (p.TryGetComponent(out RectMask2D _))
                    {
                        Rect view = RectIn(space, (RectTransform)p);
                        r = Rect.MinMaxRect(Mathf.Max(r.xMin, view.xMin), Mathf.Max(r.yMin, view.yMin), Mathf.Min(r.xMax, view.xMax), Mathf.Min(r.yMax, view.yMax));
                    }
                if (r.width < artPixel || r.height < artPixel) continue;
                all = any ? Rect.MinMaxRect(Mathf.Min(all.xMin, r.xMin), Mathf.Min(all.yMin, r.yMin), Mathf.Max(all.xMax, r.xMax), Mathf.Max(all.yMax, r.yMax)) : r;
                any = true;
            }
            return any;
        }

        /// <summary>To a whole art pixel, counted from the widget's corner.</summary>
        private float Snap(float value, float origin, bool up)
        {
            float pixels = (value - origin) / artPixel;
            return origin + (up ? Mathf.Ceil(pixels - 0.01f) : Mathf.Floor(pixels + 0.01f)) * artPixel;
        }

        private static void Put(RectTransform rt, Rect r)
        {
            rt.pivot = Vector2.zero;
            if (rt.sizeDelta != r.size) rt.sizeDelta = r.size;
            rt.localPosition = new Vector3(r.xMin, r.yMin, 0f);
        }

        private static Rect RectIn(RectTransform space, RectTransform rt)
        {
            rt.GetWorldCorners(Corners);
            Vector2 a = space.InverseTransformPoint(Corners[0]), b = space.InverseTransformPoint(Corners[2]);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }
    }
}
