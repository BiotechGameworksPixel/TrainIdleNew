using System;
using TMPro;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Keeps a TextMeshPro text with the pixel font in proportion to the UI at any UI size, and sharp where that is possible:
    /// close to a whole number of screen pixels per font pixel it takes that, in between the shader softens the edges. It sets the text's font size; change <see cref="size"/> here to make a text bigger or smaller, or
    /// remove this component to set the font size by hand.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TMP_Text))]
    [AddComponentMenu("TrainIdle/Pixel Text")]
    public sealed class PixelText : MonoBehaviour
    {
        [Tooltip("Size of one font pixel in art pixels of the UI kit: 1.07 = as big as the kit's own pixels (window titles), " +
                 "0.8 = normal text. On screen it is rounded down to whole pixels when they are close, so it always fits.")]
        [SerializeField, Range(0.25f, 4f)] private float size = 0.8f;
        [Tooltip("UI units per art pixel of the kit (the HUD builder fills it in).")]
        [SerializeField, Min(0.1f)] private float artPixel = 2.5f;
        [Tooltip("How much bigger the thing this text sits in is drawn: 1.5 for signs in the train strip, 1 everywhere else.")]
        [SerializeField, Min(0.1f)] private float drawnAt = 1f;

        private static float canvasScale;
        private float zoom = 1f;
        private static event Action ScaleChanged;

        private TMP_Text text;

        public float Size => size;

        /// <summary>UI units one font pixel takes before it is rounded to the screen.</summary>
        public float FontPixelUnits => size * artPixel;

        /// <summary>Screen pixels per UI unit; 0 = not known yet.</summary>
        public static float CanvasScale => canvasScale;

        /// <summary>For a text inside something the player zooms by scaling it: the letters keep whole screen pixels.</summary>
        public void SetZoom(float value)
        {
            if (Mathf.Approximately(zoom, value) || value <= 0f) return;
            zoom = value;
            Apply();
        }

        /// <summary>Screen pixels per UI unit (WidgetLayoutController). Texts that show follow at once, the others when they show.</summary>
        public static void SetCanvasScale(float scale)
        {
            if (Mathf.Approximately(scale, canvasScale)) return;
            canvasScale = scale;
            ScaleChanged?.Invoke();
        }

        /// <summary>
        /// UI units one font pixel takes: <paramref name="size"/> art pixels, rounded down to whole screen pixels when that makes
        /// it at most <see cref="Rounding"/> smaller, and never less than one screen pixel. Further away it stays as it is, so
        /// text never jumps in size. An unknown scale (0) leaves it as it is too.
        /// </summary>
        public static float UnitsPerFontPixel(float size, float artPixel, float scale)
        {
            float units = size * artPixel;
            if (scale <= 0f) return units;
            float pixels = units * scale, whole = Mathf.Floor(pixels + 0.05f);
            return Mathf.Max(1f, whole >= pixels * (1f - Rounding) ? whole : pixels) / scale;
        }

        /// <summary>The most a text may shrink to land on whole screen pixels.</summary>
        public const float Rounding = 0.07f;

        public void Configure(float fontPixel, float unitsPerArtPixel, float zoom = 1f)
        {
            size = fontPixel; artPixel = unitsPerArtPixel; drawnAt = zoom;
            Apply();
        }

        private void OnEnable()
        {
            ScaleChanged -= Apply;
            ScaleChanged += Apply;
            Apply();
        }

        private void OnDisable() => ScaleChanged -= Apply;

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (isActiveAndEnabled) Apply();
        }
#endif

        private void Apply()
        {
            if (text == null && !TryGetComponent(out text)) return;
            TMP_FontAsset font = text.font;
            // Only for a pixel font: its letters are stored at their own size, so the point size is the font's height in pixels.
            if (font == null || font.material == null || font.material.HasProperty(ShaderUtilities.ID_GradientScale)) return;
            float s = UnitsPerFontPixel(size * zoom, artPixel, canvasScale) * font.faceInfo.pointSize / (drawnAt * zoom);
            if (!Mathf.Approximately(text.fontSize, s)) text.fontSize = s;
        }
    }
}
