using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The control panel between the train rail and the map: instruments for the selected train line. The knob on top
    /// travels with the trip to the next stop, the left lever follows the speed, the right lever the condition; the
    /// arrows and name plate switch between train lines. Every part is a normal object in PF_ControlPanel: leave a
    /// field empty and that part is only decoration.
    /// </summary>
    public sealed class ControlPanelView : MonoBehaviour
    {
        [Header("Instruments")]
        [Tooltip("Slides along its parent from left (just left) to right (arriving).")]
        [SerializeField] private RectTransform tripKnob;
        [Tooltip("Rides up its parent: standing still at the bottom, top speed at the top.")]
        [SerializeField] private RectTransform speedLever;
        [Tooltip("Rides up its parent: worn out at the bottom, like new at the top.")]
        [SerializeField] private RectTransform conditionLever;
        [Tooltip("How quickly the instruments follow.")]
        [SerializeField, Min(0.5f)] private float follow = 6f;
        [Tooltip("UI units per art pixel: knob and levers move in whole art pixels.")]
        [SerializeField, Min(0.5f)] private float artPixel = 2f;

        [Header("Train line")]
        [SerializeField] private Button previousLine;
        [SerializeField] private Button nextLine;
        [SerializeField] private TMP_Text lineName;
        [Tooltip("\"2/3\" between the arrows.")]
        [SerializeField] private TMP_Text lineNumber;

        private float trip, speed, condition;
        private float toTrip, toSpeed, toCondition, readTimer;
        private bool started;

        public void Configure(RectTransform trip1, RectTransform speed1, RectTransform condition1, Button previous, Button next, TMP_Text line, TMP_Text number, float unitsPerArtPixel)
        {
            artPixel = unitsPerArtPixel;
            tripKnob = trip1; speedLever = speed1; conditionLever = condition1;
            previousLine = previous; nextLine = next; lineName = line; lineNumber = number;
        }

        /// <summary>Selects the train line <paramref name="step"/> places further on (wraps around).</summary>
        public static void StepLine(int step)
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet == null) return;
            int count = ctx.Fleet.Trains.Count;
            if (count < 2) return;
            TrainState selected = ctx.Fleet.GetSelectedTrain();
            int at = 0;
            for (int i = 0; i < count; i++) if (ctx.Fleet.Trains[i] == selected) at = i;
            ctx.Fleet.SelectTrain(ctx.Fleet.Trains[((at + step) % count + count) % count].id);
        }

        private void Start()
        {
            if (previousLine != null) previousLine.onClick.AddListener(() => StepLine(-1));
            if (nextLine != null) nextLine.onClick.AddListener(() => StepLine(1));
        }

        private void Update()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet == null || ctx.Fleet.Trains.Count == 0) return;
            readTimer -= Time.unscaledDeltaTime;
            if (readTimer <= 0f)
            {
                readTimer = 0.2f; // read a few times a second, move every frame
                Read(ctx);
            }
            float k = started ? 1f - Mathf.Exp(-Time.unscaledDeltaTime * follow) : 1f;
            started = true;
            trip = Mathf.Lerp(trip, toTrip, k);
            speed = Mathf.Lerp(speed, toSpeed, k);
            condition = Mathf.Lerp(condition, toCondition, k);
            Slide(tripKnob, trip, false);
            Slide(speedLever, speed, true);
            Slide(conditionLever, condition, true);
        }

        private void Read(GameContext ctx)
        {
            TrainState train = ctx.Fleet.GetSelectedTrain();
            if (train == null) return;
            bool several = ctx.Fleet.Trains.Count > 1;
            if (previousLine != null && previousLine.interactable != several) previousLine.interactable = several;
            if (nextLine != null && nextLine.interactable != several) nextLine.interactable = several;
            if (lineName != null && lineName.text != train.name) lineName.text = train.name;
            if (lineNumber != null)
            {
                int at = 1;
                for (int i = 0; i < ctx.Fleet.Trains.Count; i++) if (ctx.Fleet.Trains[i] == train) at = i + 1;
                string text = $"{at}/{ctx.Fleet.Trains.Count}";
                if (lineNumber.text != text) lineNumber.text = text;
            }

            float top = ctx.Fleet.GetEffectiveMaxSpeed(train, ctx.Fleet.GetStats(train));
            toTrip = train.docked ? 0f : ctx.Fleet.GetNormalizedProgress(train);
            toSpeed = train.docked || top <= 0.01f ? 0f : Mathf.Clamp01((float)ctx.Fleet.GetCurrentSpeed(train) / top);
            toCondition = Mathf.Clamp01((float)train.condition);
        }

        /// <summary>Puts a knob at 0..1 along its parent, in whole art pixels.</summary>
        private void Slide(RectTransform knob, float t, bool upwards)
        {
            if (knob == null || !(knob.parent is RectTransform track)) return;
            float room = upwards ? track.rect.height : track.rect.width;
            float at = Mathf.Round((t - 0.5f) * room / artPixel) * artPixel;
            Vector2 pos = upwards ? new Vector2(knob.anchoredPosition.x, at) : new Vector2(at, knob.anchoredPosition.y);
            if (knob.anchoredPosition != pos) knob.anchoredPosition = pos;
        }
    }
}
