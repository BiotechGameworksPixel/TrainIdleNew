using System;
using System.Collections.Generic;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The button at the left edge of the map device: puts the map away and brings it back. The console (train rail, control
    /// panel, map and this button) slides to the right until the map is off the widget; the train strip grows along, so
    /// there is no gap. The button stays at the edge of the screen. The choice is kept in settings.json (mapHidden).
    /// Everything starts from where it stands in the scene, so moving the parts by hand is fine.
    /// </summary>
    public sealed class MapDrawer : MonoBehaviour
    {
        [SerializeField] private Button button;
        [Tooltip("The button's look while the map is there: press to put it away.")]
        [SerializeField] private UiStates hideLook;
        [Tooltip("The button's look while the map is away: press to bring it back.")]
        [SerializeField] private UiStates showLook;

        [Tooltip("The map device. Its width is how far everything slides.")]
        [SerializeField] private RectTransform map;
        [Tooltip("What slides along with the map: control panel, train rail and this button.")]
        [SerializeField] private List<RectTransform> movesAlong = new List<RectTransform>();
        [Tooltip("Grows by what the console gives free.")]
        [SerializeField] private BottomStripWorldView strip;
        [Tooltip("Seconds the slide takes (Settings ▸ Scenery ▸ Reduce motion: at once).")]
        [SerializeField] private float slideSeconds = 0.35f;

        private readonly List<Vector2> rest = new List<Vector2>();
        private Vector2 mapRest;
        private float stripRest, coveredRest;
        private bool restKnown;
        private CanvasGroup mapGroup;
        private Canvas canvas;
        private float away; // 0 = map there, 1 = map away

        /// <summary>The map is on its way in or out, or has just arrived.</summary>
        public event Action Changed;

        public RectTransform Rect => (RectTransform)transform;
        public RectTransform Map => map;
        /// <summary>Where the map is going (or is): away?</summary>
        public bool MapHidden { get; private set; }
        /// <summary>How far the console stands to the right of its usual place once the slide is over (UI units).</summary>
        public float Shift => MapHidden ? Distance : 0f;
        private float Distance => map != null ? map.rect.width : 0f;

        public void Configure(Button toggle, UiStates hide, UiStates show, RectTransform mapDevice, BottomStripWorldView trainStrip, List<RectTransform> along)
        {
            button = toggle; hideLook = hide; showLook = show; map = mapDevice; strip = trainStrip;
            movesAlong = along ?? new List<RectTransform>();
            restKnown = false;
        }

        private void Awake() => RememberRest();

        private void Start()
        {
            if (button != null)
            {
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(Toggle);
            }
            WidgetSettingsStore.Changed += OnSettings;
            corner = WidgetSettingsStore.Current.cornerMode;
            JumpTo(Hidden(WidgetSettingsStore.Current));
        }

        private void OnDestroy() => WidgetSettingsStore.Changed -= OnSettings;

        private void Toggle()
        {
            DesktopWidgetWindow.Instance?.NoteActivity(); // full frame rate for the slide
            WidgetSettingsStore.Edit(s => s.mapHidden = !s.mapHidden);
        }

        private bool corner;

        /// <summary>Corner mode is the map, so there it is never away.</summary>
        private static bool Hidden(WidgetSettings s) => s.mapHidden && !s.cornerMode;

        private void OnSettings(WidgetSettings s)
        {
            bool switched = corner != s.cornerMode;
            corner = s.cornerMode;
            if (Hidden(s) == MapHidden && !switched) return;
            if (switched || s.reduceMotion || slideSeconds <= 0f) { JumpTo(Hidden(s)); return; }
            MapHidden = Hidden(s);
            ShowLook();
            Changed?.Invoke();
        }

        private void Update()
        {
            float target = MapHidden ? 1f : 0f;
            if (away == target) return;
            // A slow frame doesn't skip the slide.
            away = Mathf.MoveTowards(away, target, Mathf.Min(Time.unscaledDeltaTime, 0.05f) / Mathf.Max(0.01f, slideSeconds));
            Lay();
            if (away == target) Changed?.Invoke();
        }

        /// <summary>Puts the map away or back without the slide.</summary>
        public void JumpTo(bool hidden)
        {
            MapHidden = hidden;
            away = hidden ? 1f : 0f;
            ShowLook();
            Lay();
            Changed?.Invoke();
        }

        /// <summary>Where everything stands with the map there: as placed in the scene.</summary>
        private void RememberRest()
        {
            if (restKnown) return;
            restKnown = true;
            rest.Clear();
            foreach (RectTransform r in movesAlong) rest.Add(r != null ? r.anchoredPosition : Vector2.zero);
            if (map != null) mapRest = map.anchoredPosition;
            if (strip != null)
            {
                stripRest = ((RectTransform)strip.transform).offsetMax.x;
                coveredRest = strip.CoveredRight;
            }
        }

        private void Lay()
        {
            RememberRest();
            float shift = Distance * Mathf.SmoothStep(0f, 1f, away);
            if (canvas == null) canvas = GetComponentInParent<Canvas>();
            float scale = canvas != null ? canvas.rootCanvas.scaleFactor : 1f;
            if (away > 0f && away < 1f && scale > 0f) shift = Mathf.Round(shift * scale) / scale; // whole screen pixels on the way

            Vector2 right = new Vector2(shift, 0f);
            for (int i = 0; i < movesAlong.Count; i++)
                if (movesAlong[i] != null) movesAlong[i].anchoredPosition = rest[i] + right;
            if (strip != null)
            {
                RectTransform rt = (RectTransform)strip.transform;
                (float edge, float covered) = WidgetLayoutMath.StripBesideConsole(stripRest, coveredRest, shift);
                rt.offsetMax = new Vector2(edge, rt.offsetMax.y);
                strip.FollowConsole(edge - stripRest, covered);
            }
            if (map == null) return;
            map.anchoredPosition = mapRest + right;
            // Away = not drawn and not clickable: with a narrow widget there is still screen to the right of it.
            // The object stays on, because the big map and the badges use it.
            if (mapGroup == null && !map.TryGetComponent(out mapGroup)) mapGroup = map.gameObject.AddComponent<CanvasGroup>();
            mapGroup.alpha = away >= 1f ? 0f : EndsAtScreenEdge() ? 1f : 1f - away;
            mapGroup.blocksRaycasts = !MapHidden;
        }

        /// <summary>Does the widget reach the right edge of the screen? Then the map slides out of sight by itself.</summary>
        private bool EndsAtScreenEdge()
        {
            RectTransform frame = map.parent as RectTransform;
            if (frame == null || canvas == null) return true;
            RectTransform screen = (RectTransform)canvas.rootCanvas.transform;
            float edge = screen.InverseTransformPoint(frame.TransformPoint(new Vector3(frame.rect.xMax, 0f, 0f))).x;
            return edge >= screen.rect.xMax - 1f;
        }

        private void ShowLook()
        {
            UiStates look = MapHidden ? showLook : hideLook;
            if (button == null || !look.IsSet) return;
            if (button.targetGraphic is Image face) face.sprite = look.normal;
            SpriteState s = button.spriteState;
            s.highlightedSprite = look.hover;
            s.pressedSprite = look.pressed;
            s.disabledSprite = look.pressed;
            button.spriteState = s;
        }
    }
}
