using TMPro;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The plate over the train while it stands at a station: "Unloading 12s", "Loading 8s", "All aboard! 2s", with a bar
    /// that fills. An object in PF_BottomTrainStrip; <see cref="BottomStripWorldView"/> places and fills it.
    /// </summary>
    public sealed class StopSignView : MonoBehaviour
    {
        [SerializeField] private TMP_Text label;
        [Tooltip("Grows from the left end of its parent to the right.")]
        [SerializeField] private RectTransform fill;

        private float shown;

        public RectTransform Rect => (RectTransform)transform;

        public void Configure(TMP_Text text, RectTransform bar)
        {
            label = text;
            fill = bar;
        }

        public void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        public void Show(FleetManager fleet, TrainState train, float dt)
        {
            float progress = (float)FleetManager.GetStopProgress(train);
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
                shown = progress;
            }
            shown = progress < shown ? progress : Mathf.Lerp(shown, progress, 1f - Mathf.Exp(-dt * 12f));
            if (fill != null)
            {
                Vector2 end = new Vector2(Mathf.Clamp01(shown), fill.anchorMax.y);
                if (fill.anchorMax != end) fill.anchorMax = end;
            }
            if (label == null) return;
            string what = train.hurried ? "All aboard!" : FleetManager.GetStopPhase(train) == StopPhase.Unloading ? "Unloading" : "Loading";
            string text = $"{what} {System.Math.Ceiling(fleet.GetLoadingSecondsLeft(train)):0}s";
            if (label.text != text) label.text = text;
        }
    }
}
