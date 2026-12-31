using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Two arrow buttons around either a value ("◀ 1: Main ▶") or a slider with the value in front of it
    /// ("80% ◀ ──●── ▶"). The slider moves in the same steps as the arrows.
    /// </summary>
    public sealed class UiStepper : MonoBehaviour
    {
        [SerializeField] private Button previous;
        [SerializeField] private Button next;
        [Tooltip("The value between the arrows (no slider).")]
        [SerializeField] private TMP_Text choiceText;
        [Tooltip("The value in front of the slider.")]
        [SerializeField] private TMP_Text sliderText;
        [SerializeField] private Slider slider;
        [Tooltip("Fades the whole thing while it can't be used.")]
        [SerializeField] private CanvasGroup group;

        private Action onPrevious, onNext;
        private Action<int> onSlide;
        private bool wired, filling;

        public void Configure(Button left, Button right, TMP_Text choice, TMP_Text sliderValue, Slider sliderBar, CanvasGroup canvasGroup)
        {
            previous = left; next = right; choiceText = choice; sliderText = sliderValue; slider = sliderBar; group = canvasGroup;
        }

        /// <summary>Arrows around a value.</summary>
        public void SetChoice(string value, Action back, Action forward, bool enabled = true)
        {
            Fill(value, false, back, forward, enabled, enabled);
            Fade(!enabled);
        }

        /// <summary>Arrows around a slider with <paramref name="count"/> stops; <paramref name="pick"/> gets the new stop.</summary>
        public void SetSlider(string value, int index, int count, Action<int> pick, bool enabled = true)
        {
            int last = Mathf.Max(1, count - 1);
            int at = Mathf.Clamp(index, 0, last);
            onSlide = pick;
            if (slider != null)
            {
                filling = true;
                slider.wholeNumbers = true;
                slider.minValue = 0f;
                slider.maxValue = last;
                slider.SetValueWithoutNotify(at);
                slider.interactable = enabled;
                filling = false;
            }
            Fill(value, true, () => pick?.Invoke(Mathf.Max(0, at - 1)), () => pick?.Invoke(Mathf.Min(last, at + 1)), enabled && at > 0, enabled && at < last);
            Fade(!enabled);
        }

        public void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        private void Fill(string value, bool withSlider, Action back, Action forward, bool canBack, bool canForward)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            onPrevious = back;
            onNext = forward;
            Wire();
            if (previous != null) previous.interactable = canBack;
            if (next != null) next.interactable = canForward;
            Show(slider != null ? slider.gameObject : null, withSlider);
            Show(choiceText != null ? choiceText.gameObject : null, !withSlider);
            Show(sliderText != null ? sliderText.gameObject : null, withSlider);
            TMP_Text t = withSlider ? sliderText : choiceText;
            if (t != null) t.text = value ?? "";
        }

        private void Fade(bool off)
        {
            if (group != null) group.alpha = off ? 0.5f : 1f;
        }

        private void Wire()
        {
            if (wired) return;
            wired = true;
            if (previous != null) previous.onClick.AddListener(() => onPrevious?.Invoke());
            if (next != null) next.onClick.AddListener(() => onNext?.Invoke());
            if (slider != null) slider.onValueChanged.AddListener(v => { if (!filling) onSlide?.Invoke(Mathf.RoundToInt(v)); });
        }

        private static void Show(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on) go.SetActive(on);
        }
    }
}
