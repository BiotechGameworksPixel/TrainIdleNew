using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>A plain rectangle for the sky's own pictures (sky, glow, rain, lamp): all the drawing is in its material.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SkyQuad : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            Rect r = GetPixelAdjustedRect();
            vh.Clear();
            Color32 c = color;
            vh.AddVert(new Vector3(r.xMin, r.yMin), c, new Vector2(0f, 0f));
            vh.AddVert(new Vector3(r.xMin, r.yMax), c, new Vector2(0f, 1f));
            vh.AddVert(new Vector3(r.xMax, r.yMax), c, new Vector2(1f, 1f));
            vh.AddVert(new Vector3(r.xMax, r.yMin), c, new Vector2(1f, 0f));
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }
    }
}
