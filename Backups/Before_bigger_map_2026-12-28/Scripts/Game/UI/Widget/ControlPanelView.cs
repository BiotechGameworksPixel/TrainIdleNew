using TMPro;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The control panel between the train rail and the map, for the selected train line. The knob on top travels with the
    /// trip to the next stop. The left lever is the brake (up = off, pull it down), the right lever the speed (middle = normal,
    /// up = faster, down = slower; see FleetManager.Driving.cs). The plate shows what a lever does while the mouse is on it. The
    /// arrows switch between train lines. Every part is a normal object in PF_ControlPanel: leave a field empty and
    /// that part is only decoration.
    /// </summary>
    public sealed class ControlPanelView : MonoBehaviour
    {
        [Header("Instruments")]
        [Tooltip("Slides along its parent from left (just left) to right (arriving).")]
        [SerializeField] private RectTransform tripKnob;
        [Tooltip("How quickly the instruments follow.")]
        [SerializeField, Min(0.5f)] private float follow = 6f;
        [Tooltip("UI units per art pixel: the knob moves in whole art pixels.")]
        [SerializeField, Min(0.5f)] private float artPixel = 2f;

        [Header("Levers")]
        [Tooltip("Left: up = off, down = brakes as hard as it can.")]
        [SerializeField] private UiLever brakeLever;
        [Tooltip("Right: middle = normal speed.")]
        [SerializeField] private UiLever speedLever;
        [Tooltip("The speed lever clicks into the middle this close to it.")]
        [SerializeField, Range(0f, 0.2f)] private float middleCatch = 0.05f;
        [Tooltip("Red mark at the top of the speed track: the engine gets hot. Its height follows GameBalance.")]
        [SerializeField] private RectTransform hotMark;
        [Tooltip("Blue mark at the bottom of the speed track: passengers get bored. Its height follows GameBalance.")]
        [SerializeField] private RectTransform slowMark;

        [Header("Train line")]
        [SerializeField] private Button previousLine;
        [SerializeField] private Button nextLine;
        [SerializeField] private TMP_Text lineName;
        [Tooltip("\"2/3\" between the arrows.")]
        [SerializeField] private TMP_Text lineNumber;

        private float trip, toTrip, readTimer;
        private float brakeShown = 1f, speedShown = 0.5f;
        private bool started, marksLaid;

        public void Configure(RectTransform trip1, UiLever brake, UiLever speed, RectTransform hot, RectTransform slow, Button previous, Button next, TMP_Text line, TMP_Text number, float unitsPerArtPixel)
        {
            artPixel = unitsPerArtPixel;
            tripKnob = trip1; ConfigureLevers(brake, speed, hot, slow);
            previousLine = previous; nextLine = next; lineName = line; lineNumber = number;
        }

        public void ConfigureLevers(UiLever brake, UiLever speed, RectTransform hot, RectTransform slow)
        {
            brakeLever = brake; speedLever = speed; hotMark = hot; slowMark = slow;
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
            if (brakeLever != null)
            {
                brakeLever.Moved += OnBrake;
                brakeLever.Released += TellBrake;
            }
            if (speedLever != null)
            {
                speedLever.Moved += OnSpeed;
                speedLever.Released += TellSpeed;
            }
        }

        // ------------------------------------------------------------------ Levers

        private static TrainState Selected(out FleetManager fleet)
        {
            fleet = GameContext.Current?.Fleet;
            return fleet?.GetSelectedTrain();
        }

        private void OnBrake(float up)
        {
            TrainState train = Selected(out FleetManager fleet);
            if (train == null) return;
            float brake = 1f - up;
            fleet.SetBrake(train.id, brake < 0.05f ? 0f : brake);
            brakeLever.Show(brakeShown = 1f - train.brake);
            ShowPlate(fleet, train);
        }

        private void OnSpeed(float up)
        {
            TrainState train = Selected(out FleetManager fleet);
            if (train == null) return;
            fleet.SetSpeedLever(train.id, Mathf.Abs(up - 0.5f) <= middleCatch ? 0f : up * 2f - 1f);
            speedLever.Show(speedShown = (train.speedLever + 1f) * 0.5f);
            ShowPlate(fleet, train);
        }

        private void TellBrake()
        {
            TrainState train = Selected(out FleetManager fleet);
            if (train != null) Tell(train, UiFormat.BrakeAdvice(fleet, train));
        }

        private void TellSpeed()
        {
            TrainState train = Selected(out FleetManager fleet);
            if (train != null) Tell(train, UiFormat.SpeedAdvice(fleet, train));
        }

        private void Tell(TrainState train, string text)
        {
            WidgetHudController hud = GetComponentInParent<WidgetHudController>();
            if (hud != null) hud.ShowToast(text);
            EventBus.Publish(new FleetChanged(train.id)); // incomes and windows follow
        }

        /// <summary>The line's name; while the mouse is on a lever, what that lever is or does.</summary>
        private void ShowPlate(FleetManager fleet, TrainState train)
        {
            if (lineName == null) return;
            string text = train.name;
            if (speedLever != null && speedLever.Held) text = $"{fleet.LeverSpeed(train.speedLever) * 100f:0}%";
            else if (brakeLever != null && brakeLever.Held)
                text = train.brake <= 0f ? "Off" : $"-{(1f - fleet.WantedDrive(train) / fleet.LeverSpeed(train.speedLever)) * 100f:0}%";
            else if (speedLever != null && speedLever.Hovered) text = "Speed";
            else if (brakeLever != null && brakeLever.Hovered) text = "Brake";
            if (lineName.text != text) lineName.text = text;
        }

        // ------------------------------------------------------------------ Every frame

        private void Update()
        {
            GameContext ctx = GameContext.Current;
            if (ctx == null || ctx.Fleet == null || ctx.Fleet.Trains.Count == 0) return;
            TrainState train = ctx.Fleet.GetSelectedTrain();
            if (train == null) return;
            readTimer -= Time.unscaledDeltaTime;
            if (readTimer <= 0f)
            {
                readTimer = 0.2f; // read a few times a second, move every frame
                Read(ctx, train);
            }
            float k = started ? 1f - Mathf.Exp(-Time.unscaledDeltaTime * follow) : 1f;
            started = true;
            trip = Mathf.Lerp(trip, toTrip, k);
            Slide(tripKnob, trip);
            // Another line, or a breakdown: the levers go to their new places by themselves.
            brakeShown = Mathf.Lerp(brakeShown, 1f - train.brake, k);
            speedShown = Mathf.Lerp(speedShown, (train.speedLever + 1f) * 0.5f, k);
            if (brakeLever != null && !brakeLever.Held) brakeLever.Show(brakeShown);
            if (speedLever != null && !speedLever.Held) speedLever.Show(speedShown);
            ShowPlate(ctx.Fleet, train);
        }

        private void Read(GameContext ctx, TrainState train)
        {
            bool several = ctx.Fleet.Trains.Count > 1;
            if (previousLine != null && previousLine.interactable != several) previousLine.interactable = several;
            if (nextLine != null && nextLine.interactable != several) nextLine.interactable = several;
            if (lineNumber != null)
            {
                int at = 1;
                for (int i = 0; i < ctx.Fleet.Trains.Count; i++) if (ctx.Fleet.Trains[i] == train) at = i + 1;
                string text = $"{at}/{ctx.Fleet.Trains.Count}";
                if (lineNumber.text != text) lineNumber.text = text;
            }
            toTrip = train.docked ? 0f : ctx.Fleet.GetNormalizedProgress(train);
            if (!marksLaid && ctx.Balance != null) LayMarks(ctx.Balance);
        }

        /// <summary>The coloured ends of the speed track reach as far as GameBalance says.</summary>
        private void LayMarks(GameBalance b)
        {
            marksLaid = true;
            Lay(hotMark, b.minutesToBreakdown <= 0f ? 0f : 0.5f * Mathf.InverseLerp(b.fastestSpeed, 1f, b.hotAboveSpeed));
            Lay(slowMark, 0.5f * Mathf.InverseLerp(b.slowestSpeed, 1f, b.slowBelowSpeed));
        }

        private void Lay(RectTransform mark, float share)
        {
            if (mark == null || !(mark.parent is RectTransform track)) return;
            float height = Mathf.Round(share * track.rect.height / artPixel) * artPixel;
            if (mark.gameObject.activeSelf != height > 0f) mark.gameObject.SetActive(height > 0f);
            if (!Mathf.Approximately(mark.sizeDelta.y, height)) mark.sizeDelta = new Vector2(mark.sizeDelta.x, height);
        }

        /// <summary>Puts a knob at 0..1 along its parent, in whole art pixels.</summary>
        private void Slide(RectTransform knob, float t)
        {
            if (knob == null || !(knob.parent is RectTransform track)) return;
            float at = Mathf.Round((t - 0.5f) * track.rect.width / artPixel) * artPixel;
            Vector2 pos = new Vector2(at, knob.anchoredPosition.y);
            if (knob.anchoredPosition != pos) knob.anchoredPosition = pos;
        }
    }
}
