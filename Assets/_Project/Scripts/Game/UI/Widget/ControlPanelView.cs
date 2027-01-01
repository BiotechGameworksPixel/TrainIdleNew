using TMPro;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.Serialization;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The control panel between the train rail and the map, for the selected train line. The slider under the round buttons shows how worn out
    /// the train is: left = fresh, right = as worn as it gets, with the percent under it. The left lever is the brake (up = off, pull it down), the right lever the speed (middle = normal,
    /// up = faster, down = slower; see FleetManager.Driving.cs). While the mouse is on a lever, the text shows what that lever
    /// does. The small screen at the bottom shows how fast the train is going right now. The arrows between train lines are under the map (<see cref="LineSwitchView"/>). Every part is a normal object in PF_ControlPanel: leave a field empty and
    /// that part is only decoration.
    /// </summary>
    public sealed class ControlPanelView : MonoBehaviour
    {
        [Header("Instruments")]
        [Tooltip("Slides along its parent from left (fresh) to right (worn out: at its slowest).")]
        [FormerlySerializedAs("tripKnob")]
        [SerializeField] private RectTransform wearKnob;
        [Tooltip("Coloured part of the bar, from its left end to the knob.")]
        [SerializeField] private UnityEngine.UI.Image wearFill;
        [SerializeField] private Color freshColor = new Color32(0x6F, 0xB5, 0x4A, 0xFF);
        [SerializeField] private Color halfWornColor = new Color32(0xF0, 0xB0, 0x3C, 0xFF);
        [SerializeField] private Color wornColor = new Color32(0xE8, 0x3B, 0x2E, 0xFF);
        [Tooltip("\"Worn 43%\"; \"Speed 125%\" and \"Brake -40%\" while the mouse is on a lever.")]
        [SerializeField] private TMP_Text readout;
        [Tooltip("The speed meter's digits, left to right: how fast the train is going right now, in km/h. 0 while it stands.")]
        [SerializeField] private UnityEngine.UI.Image[] speedDigits = new UnityEngine.UI.Image[0];
        [Tooltip("The pictures of 0 to 9.")]
        [SerializeField] private Sprite[] digitSprites = new Sprite[0];
        [Tooltip("On the speed's screen: also says how fast the train can go now.")]
        [SerializeField] private UiTooltipTarget speedTip;
        [Tooltip("How quickly the instruments follow.")]
        [SerializeField, Min(0.5f)] private float follow = 6f;
        [Tooltip("UI units per art pixel: the knob moves in whole art pixels.")]
        [SerializeField, Min(0.5f)] private float artPixel = 2f;

        [Header("Levers")]
        [Tooltip("Left: up = off, down = brakes as hard as it can.")]
        [SerializeField] private UiLever brakeLever;
        [Tooltip("Right: middle = normal speed.")]
        [SerializeField] private UiLever speedLever;
        [Tooltip("Under the brake: lets it go (lever up).")]
        [SerializeField] private UnityEngine.UI.Button brakeReset;
        [Tooltip("Under the speed lever: back to normal speed (lever in the middle).")]
        [SerializeField] private UnityEngine.UI.Button speedReset;
        [Tooltip("The speed lever clicks into the middle this close to it.")]
        [SerializeField, Range(0f, 0.2f)] private float middleCatch = 0.05f;
        [Tooltip("Red mark at the top of the speed track: the engine gets hot. Its height follows GameBalance. Switch the object off if the track's picture shows it already.")]
        [SerializeField] private RectTransform hotMark;
        [Tooltip("Blue mark at the bottom of the speed track: passengers get bored. Its height follows GameBalance. Switch the object off if the track's picture shows it already.")]
        [SerializeField] private RectTransform slowMark;

        private float wear, toWear, readTimer;
        private float brakeShown = 1f, speedShown = 0.5f;
        private bool started, marksLaid;

        public void Configure(UiLever brake, UiLever speed, RectTransform hot, RectTransform slow, float unitsPerArtPixel)
        {
            artPixel = unitsPerArtPixel;
            ConfigureLevers(brake, speed, hot, slow);
        }

        public void ConfigureWear(RectTransform knob, UnityEngine.UI.Image fill, TMP_Text text)
        {
            wearKnob = knob; wearFill = fill; readout = text;
        }

        public void ConfigureSpeed(UnityEngine.UI.Image[] digits, Sprite[] zeroToNine, UiTooltipTarget tip)
        {
            speedDigits = digits; digitSprites = zeroToNine; speedTip = tip;
        }

        public void ConfigureResets(UnityEngine.UI.Button brake, UnityEngine.UI.Button speed)
        {
            brakeReset = brake; speedReset = speed;
        }

        /// <summary>
        /// How worn out the train is, 0..1: 0 = fresh, 1 = its condition is at the lowest its locomotive lets it get, where it
        /// drives slowest and rests longest.
        /// </summary>
        public static float WornOut(FleetManager fleet, TrainState train)
        {
            if (fleet == null || train == null) return 0f;
            float floor = Mathf.Min(0.99f, fleet.GetConditionFloor(train));
            return Mathf.Clamp01((1f - (float)train.condition) / (1f - floor));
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
            if (brakeReset != null) brakeReset.onClick.AddListener(ResetBrake);
            if (speedReset != null) speedReset.onClick.AddListener(ResetSpeed);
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
            ShowReadout(fleet, train);
        }

        private void OnSpeed(float up)
        {
            TrainState train = Selected(out FleetManager fleet);
            if (train == null) return;
            fleet.SetSpeedLever(train.id, Mathf.Abs(up - 0.5f) <= middleCatch ? 0f : up * 2f - 1f);
            speedLever.Show(speedShown = (train.speedLever + 1f) * 0.5f);
            ShowReadout(fleet, train);
        }

        /// <summary>Lets the brake go; the lever glides up.</summary>
        public void ResetBrake()
        {
            TrainState train = Selected(out FleetManager fleet);
            if (train == null || train.brake <= 0f) return;
            fleet.SetBrake(train.id, 0f);
            TellBrake();
        }

        /// <summary>Back to normal speed; the lever glides to the middle.</summary>
        public void ResetSpeed()
        {
            TrainState train = Selected(out FleetManager fleet);
            if (train == null || train.speedLever == 0f) return;
            fleet.SetSpeedLever(train.id, 0f);
            TellSpeed();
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

        /// <summary>How worn out the train is; while the mouse is on a lever, what that lever does.</summary>
        private void ShowReadout(FleetManager fleet, TrainState train)
        {
            if (readout == null) return;
            string text;
            if (speedLever != null && (speedLever.Held || (speedLever.Hovered && !(brakeLever != null && brakeLever.Held))))
                text = $"Speed {fleet.LeverSpeed(train.speedLever) * 100f:0}%";
            else if (brakeLever != null && (brakeLever.Held || brakeLever.Hovered))
                text = train.brake <= 0f ? "Brake off" : $"Brake -{(1f - fleet.WantedDrive(train) / fleet.LeverSpeed(train.speedLever)) * 100f:0}%";
            else text = $"Worn {toWear * 100f:0}%";
            if (readout.text != text) readout.text = text;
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
            wear = Mathf.Lerp(wear, toWear, k);
            float knobAt = Slide(wearKnob, wear);
            if (wearFill != null)
            {
                RectTransform fill = wearFill.rectTransform;
                Vector2 end = new Vector2(knobAt, fill.anchorMax.y);
                if ((fill.anchorMax - end).sqrMagnitude > 1e-6f) fill.anchorMax = end;
                Color c = wear < 0.5f ? Color.Lerp(freshColor, halfWornColor, wear * 2f) : Color.Lerp(halfWornColor, wornColor, wear * 2f - 1f);
                if (wearFill.color != c) wearFill.color = c;
            }
            // Another line, or a breakdown: the levers go to their new places by themselves.
            brakeShown = Mathf.Lerp(brakeShown, 1f - train.brake, k);
            speedShown = Mathf.Lerp(speedShown, (train.speedLever + 1f) * 0.5f, k);
            if (brakeLever != null && !brakeLever.Held) brakeLever.Show(brakeShown);
            if (speedLever != null && !speedLever.Held) speedLever.Show(speedShown);
            ShowReadout(ctx.Fleet, train);
        }

        private void Read(GameContext ctx, TrainState train)
        {
            toWear = WornOut(ctx.Fleet, train);
            ShowSpeed(ctx.Fleet, train);
            if (!marksLaid && ctx.Balance != null) LayMarks(ctx.Balance);
        }

        private void ShowSpeed(FleetManager fleet, TrainState train)
        {
            ShowDigits(UiFormat.WholeSpeed(fleet.GetCurrentSpeed(train)));
            if (speedTip == null) return;
            string tip = $"Speed now. Top speed: {UiFormat.Speed(fleet.GetEffectiveMaxSpeed(train, fleet.GetStats(train)))}";
            if (speedTip.Text != tip) speedTip.Text = tip;
        }

        /// <summary>Puts a number on the speed meter, from the right; places it doesn't need stay dark.</summary>
        public void ShowDigits(int number)
        {
            if (speedDigits == null || speedDigits.Length == 0 || digitSprites == null || digitSprites.Length < 10) return;
            int most = 1;
            foreach (UnityEngine.UI.Image _ in speedDigits) most *= 10;
            int left = Mathf.Clamp(number, 0, most - 1);
            for (int i = speedDigits.Length - 1; i >= 0; i--, left /= 10)
            {
                UnityEngine.UI.Image digit = speedDigits[i];
                if (digit == null) continue;
                bool on = left > 0 || i == speedDigits.Length - 1;
                if (digit.enabled != on) digit.enabled = on;
                Sprite s = digitSprites[left % 10];
                if (on && digit.sprite != s) digit.sprite = s;
            }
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
            if (mark == null || !mark.gameObject.activeSelf || !(mark.parent is RectTransform track)) return; // switched off by hand: stays off
            float height = Mathf.Round(share * track.rect.height / artPixel) * artPixel;
            if (height <= 0f) mark.gameObject.SetActive(false);
            if (!Mathf.Approximately(mark.sizeDelta.y, height)) mark.sizeDelta = new Vector2(mark.sizeDelta.x, height);
        }

        /// <summary>
        /// Puts a knob at 0..1 along its parent, in whole art pixels; at both ends it stays on the bar. Returns where on the
        /// bar it stands (0..1).
        /// </summary>
        private float Slide(RectTransform knob, float t)
        {
            if (knob == null || !(knob.parent is RectTransform track) || track.rect.width < 1f) return t;
            float room = Mathf.Max(0f, track.rect.width - knob.rect.width * 0.8f);
            float at = Mathf.Round((t - 0.5f) * room / artPixel) * artPixel;
            Vector2 pos = new Vector2(at, knob.anchoredPosition.y);
            if (knob.anchoredPosition != pos) knob.anchoredPosition = pos;
            return 0.5f + at / track.rect.width;
        }
    }
}
