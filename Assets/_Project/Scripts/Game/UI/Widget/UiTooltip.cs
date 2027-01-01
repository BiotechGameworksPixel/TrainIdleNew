using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The one tooltip of the widget (WidgetHud ▸ Tooltip): shows the text of the <see cref="UiTooltipTarget"/> the mouse has
    /// been on for <see cref="delay"/> seconds, on a plate under it (above it when there is no room below). The plate is
    /// a normal object: restyle it, or change the text's margins, in the scene. It never takes the mouse.
    /// </summary>
    public sealed class UiTooltip : MonoBehaviour
    {
        [SerializeField] private RectTransform plate;
        [SerializeField] private TMP_Text text;
        [Tooltip("Seconds the mouse has to stay on something.")]
        [SerializeField, Min(0f)] private float delay = 1f;
        [Tooltip("Widest a line of text gets (UI units). Longer texts take more lines.")]
        [SerializeField, Min(50f)] private float textWidth = 500f;
        [Tooltip("Space between the plate and what it belongs to (UI units).")]
        [SerializeField, Min(0f)] private float gap = 5f;
        [Tooltip("UI units per art pixel of the kit (HUD builder).")]
        [SerializeField, Min(0.1f)] private float artPixel = 2.5f;

        private static readonly Vector3[] Corners = new Vector3[4];

        private UiTooltipTarget target;
        private float waited;

        public static UiTooltip Current { get; private set; }
        public bool IsShowing => plate != null && plate.gameObject.activeSelf;
        public RectTransform Plate => plate;

        public void Configure(RectTransform tooltipPlate, TMP_Text label, float widestText, float space, float unitsPerArtPixel)
        {
            plate = tooltipPlate; text = label; textWidth = widestText; gap = space; artPixel = unitsPerArtPixel;
        }

        private void OnEnable()
        {
            Current = this;
            Hide();
        }

        private void OnDisable()
        {
            target = null;
            Hide();
            if (Current == this) Current = null;
        }

        public void Enter(UiTooltipTarget t)
        {
            if (t == target) return;
            // Unity tells the button first and then the row it is in: the button's own tooltip wins.
            if (target != null && target.transform.IsChildOf(t.transform)) return;
            target = t;
            waited = 0f;
            Hide();
        }

        public void Leave(UiTooltipTarget t)
        {
            if (t != target) return;
            // Back to what it lies in, if that has one. When the mouse leaves that too, its own call follows.
            Transform around = t.transform.parent;
            target = around != null && around.gameObject.activeInHierarchy ? around.GetComponentInParent<UiTooltipTarget>() : null;
            waited = 0f;
            Hide();
        }

        private void Update()
        {
            if (target == null) return;
            // Over the desktop the mouse is Windows' business and nobody tells us that it left.
            DesktopWidgetWindow window = DesktopWidgetWindow.Instance;
            if (window != null && !window.PointerOverWidget)
            {
                waited = 0f;
                Hide();
                return;
            }
            bool pressed = Mouse.current != null && Mouse.current.leftButton.isPressed;
            Tick(Time.unscaledDeltaTime, pressed);
        }

        /// <summary>Counts the time on the target; a held button (dragging a slider) starts it again.</summary>
        public void Tick(float seconds, bool pressed)
        {
            if (target == null) return;
            if (string.IsNullOrEmpty(target.Text))
            {
                waited = 0f;
                Hide();
                return;
            }
            if (!IsShowing)
            {
                waited = pressed ? 0f : waited + seconds;
                if (waited < (target.Wait >= 0f ? target.Wait : delay)) return;
            }
            Show(target.Text, (RectTransform)target.transform);
        }

        private void Hide()
        {
            if (IsShowing) plate.gameObject.SetActive(false);
        }

        /// <summary>Also keeps up with a text that changes, or a row that scrolls, while the plate shows.</summary>
        private void Show(string content, RectTransform over)
        {
            if (plate == null || text == null) return;
            if (!IsShowing)
            {
                plate.gameObject.SetActive(true);
                transform.SetAsLastSibling(); // over the windows and messages
                text.text = null;
            }
            if (text.text != content)
            {
                text.text = content;
                Vector2 margins = text.rectTransform.offsetMin - text.rectTransform.offsetMax;
                float width = Up(Mathf.Min(textWidth, text.GetPreferredValues(content, textWidth, 100000f).x) + artPixel);
                plate.sizeDelta = new Vector2(Up(width + margins.x), Up(text.HeightFor(width) + margins.y));
            }
            RectTransform space = (RectTransform)transform;
            Canvas canvas = GetComponentInParent<Canvas>();
            Rect screen = canvas != null ? RectIn(space, (RectTransform)canvas.rootCanvas.transform) : space.rect;
            Vector2 corner = PlaceBeside(RectIn(space, over), plate.sizeDelta, screen, gap);
            plate.pivot = new Vector2(0f, 1f);
            plate.localPosition = new Vector3(corner.x, corner.y, 0f);
        }

        private float Up(float units) => Mathf.Ceil(units / artPixel - 0.01f) * artPixel;

        /// <summary>Top left corner of a plate: under the target from its left edge, above it when there is no room below, always on the screen.</summary>
        public static Vector2 PlaceBeside(Rect over, Vector2 size, Rect screen, float gap)
        {
            float top = over.yMin - gap;
            if (top - size.y < screen.yMin) top = over.yMax + gap + size.y;
            top = Mathf.Max(Mathf.Min(top, screen.yMax), screen.yMin + size.y);
            float left = Mathf.Max(Mathf.Min(over.xMin, screen.xMax - size.x), screen.xMin);
            return new Vector2(left, top);
        }

        private static Rect RectIn(RectTransform space, RectTransform rt)
        {
            rt.GetWorldCorners(Corners);
            Vector2 a = space.InverseTransformPoint(Corners[0]), b = space.InverseTransformPoint(Corners[2]);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }
    }
}
