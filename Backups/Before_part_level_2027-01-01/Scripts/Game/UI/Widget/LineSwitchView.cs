using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Under the console's map: the selected train line between two arrows that go to the line before and after it. While the
    /// mouse is on a town of the map, the plate shows that town (<see cref="Note"/>). Every part is a normal object in
    /// PF_MiniMapDevice ▸ DeviceFrame ▸ LineSwitch; a part left empty is only decoration.
    /// </summary>
    public sealed class LineSwitchView : MonoBehaviour
    {
        [SerializeField] private Button previousLine;
        [SerializeField] private Button nextLine;
        [Tooltip("\"Train 2  ·  2/3\"; the number shows with more than one line.")]
        [SerializeField] private TMP_Text label;

        private string note;
        private float readTimer;

        /// <summary>Shown in place of the line's name until it is null again.</summary>
        public string Note
        {
            get => note;
            set { if (note == value) return; note = value; Refresh(); }
        }

        public void Configure(Button previous, Button next, TMP_Text text)
        {
            previousLine = previous; nextLine = next; label = text;
        }

        private void Start()
        {
            if (previousLine != null) previousLine.onClick.AddListener(() => Step(-1));
            if (nextLine != null) nextLine.onClick.AddListener(() => Step(1));
        }

        private void Step(int by)
        {
            ControlPanelView.StepLine(by);
            Refresh();
        }

        private void Update()
        {
            readTimer -= Time.unscaledDeltaTime;
            if (readTimer > 0f) return;
            readTimer = 0.2f;
            Refresh();
        }

        public void Refresh()
        {
            FleetManager fleet = GameContext.Current?.Fleet;
            if (fleet == null || fleet.Trains.Count == 0) return;
            TrainState train = fleet.GetSelectedTrain();
            if (train == null) return;
            int count = fleet.Trains.Count, at = 1;
            for (int i = 0; i < count; i++) if (fleet.Trains[i] == train) at = i + 1;
            string text = !string.IsNullOrEmpty(note) ? note : count > 1 ? $"{train.name}  ·  {at}/{count}" : train.name;
            if (label != null && label.text != text) label.text = text;
            if (previousLine != null && previousLine.interactable != count > 1) previousLine.interactable = count > 1;
            if (nextLine != null && nextLine.interactable != count > 1) nextLine.interactable = count > 1;
        }
    }
}
