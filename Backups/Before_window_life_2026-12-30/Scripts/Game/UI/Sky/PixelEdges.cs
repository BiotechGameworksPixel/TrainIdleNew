using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Tells the strip's pixel shaders where a sprite ends on its sheet (second UV: left, bottom, right, top). Between
    /// two screen pixels they mix neighbouring texels; without this the outermost row is mixed with the sprite next to
    /// it on the sheet, which shows as thin lines at some screen sizes, or as strange pixels when a tree bends.
    /// Added by code to the strip's images; the canvas needs the TexCoord1 channel.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PixelEdges : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || !(graphic is Image image) || image.overrideSprite == null) return;
            Vector4 edges = UnityEngine.Sprites.DataUtility.GetOuterUV(image.overrideSprite);
            UIVertex v = default;
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                v.uv1 = edges;
                vh.SetUIVertex(v, i);
            }
        }

        /// <summary>Makes sure the image has it, and its canvas hands the numbers on. Only in the running game.</summary>
        public static void On(Image image)
        {
            if (image == null || !Application.isPlaying || image.TryGetComponent(out PixelEdges _)) return;
            image.gameObject.AddComponent<PixelEdges>();
            Channel(image.canvas);
        }

        public static void Channel(Canvas canvas)
        {
            if (canvas != null && Application.isPlaying && (canvas.additionalShaderChannels & AdditionalCanvasShaderChannels.TexCoord1) == 0)
                canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
        }
    }
}
