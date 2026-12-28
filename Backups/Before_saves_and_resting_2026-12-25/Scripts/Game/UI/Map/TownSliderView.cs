using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// A read-only slider for a town: "People  Comfort ───●─── Crowds". The knob sits in the middle for a balanced
    /// town and moves left or right with the town's lean; the track gets fainter when the town has little of it.
    /// Part of the town card in PF_Panel_Map.
    /// </summary>
    public sealed class TownSliderView : MonoBehaviour
    {
        [SerializeField] private RectTransform track;
        [SerializeField] private RectTransform knob;
        [SerializeField] private Image trackImage;
        [Tooltip("UI units per art pixel: the knob sits on whole art pixels.")]
        [SerializeField, Min(0.5f)] private float artPixel = 2f;

        public void Configure(RectTransform trackRect, RectTransform knobRect, Image image, float unitsPerArtPixel)
        {
            track = trackRect; knob = knobRect; trackImage = image; artPixel = unitsPerArtPixel;
        }

        /// <summary>Lean −1..1 (left word … right word); amount 0.2..2 shows as the track's strength.</summary>
        public void Set(float lean, float amount)
        {
            if (track == null || knob == null) return;
            float at = Mathf.Clamp(lean, -1f, 1f) * 0.5f * track.rect.width; // from the middle of the track
            knob.anchorMin = knob.anchorMax = new Vector2(0.5f, 0.5f);
            knob.anchoredPosition = new Vector2(Mathf.Round(at / artPixel) * artPixel, knob.anchoredPosition.y);
            if (trackImage != null)
            {
                Color c = trackImage.color;
                c.a = Mathf.Lerp(0.45f, 1f, Mathf.InverseLerp(0.3f, 1.2f, amount));
                trackImage.color = c;
            }
        }
    }
}
