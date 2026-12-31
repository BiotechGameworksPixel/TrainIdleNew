using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The shadow of a sprite on the ground: an image in the same place with the same sprite. It tells the Sun Shadow
    /// shader how high each corner is, and the shader lays it down away from the sun.
    /// </summary>
    public sealed class SkyShadow : Image
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            base.OnPopulateMesh(vh);
            Rect r = rectTransform.rect;
            UIVertex v = default;
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                v.uv1 = new Vector4(v.position.y - r.yMin, 0f, 0f, 0f);
                vh.SetUIVertex(v, i);
            }
        }
    }
}
