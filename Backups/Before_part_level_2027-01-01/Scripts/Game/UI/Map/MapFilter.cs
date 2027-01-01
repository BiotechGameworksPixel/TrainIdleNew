using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Map pictures are drawn with hard pixels, but when the whole world is shrunk into a small screen hard pixels flicker
    /// and thin rails break up. Below one screen pixel per map pixel the smaller, averaged copies of the picture are used.
    /// </summary>
    public static class MapFilter
    {
        public static void Apply(RawImage image, Texture texture, float unitsPerPixel)
        {
            if (image == null || texture == null) return;
            Canvas canvas = image.canvas != null ? image.canvas.rootCanvas : null;
            float canvasScale = canvas != null ? canvas.transform.lossyScale.x : 0f;
            float onCanvas = canvasScale > 1e-6f ? image.transform.lossyScale.x / canvasScale : 1f;
            float screenPixels = unitsPerPixel * onCanvas * (canvas != null ? canvas.scaleFactor : 1f);
            FilterMode want = screenPixels < 0.99f ? FilterMode.Trilinear : FilterMode.Point;
            if (texture.filterMode != want) texture.filterMode = want;
        }
    }
}
