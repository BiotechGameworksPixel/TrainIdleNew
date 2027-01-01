using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Tells the strip's pixel shaders where a sprite ends on its sheet (second UV: left, bottom, right, top). Between
    /// two screen pixels they mix neighbouring texels; without this the outermost row is mixed with the sprite next to
    /// it on the sheet, which shows as thin lines at some screen sizes, or as strange pixels when a tree bends.
    /// Also carries which car or house it is, for the life behind its windows (first UV, z and w).
    /// Added by code to the strip's images; the canvas needs the TexCoord1 channel.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PixelEdges : BaseMeshEffect
    {
        /// <summary>What lives behind the windows of a car or building (numbers as in TrainIdleSky.cginc).</summary>
        public enum Life { None = 0, LightOnly = 1, Building = 2, Carriage = 3 }

        private Vector2 who;

        /// <summary>x the number of the car or house, y its <see cref="Life"/>.</summary>
        public Vector2 Who => who;

        /// <summary>Gives the windows their own light. Houses with different numbers don't change together; the same number always looks the same.</summary>
        public void SetLife(int number, Life life)
        {
            Vector2 now = new Vector2(1 + (number & 0x7fffffff) % 997, (float)life);
            if (now == who) return;
            who = now;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || !(graphic is Image image) || image.overrideSprite == null) return;
            Vector4 edges = UnityEngine.Sprites.DataUtility.GetOuterUV(image.overrideSprite);
            UIVertex v = default;
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                v.uv1 = edges;
                v.uv0 = new Vector4(v.uv0.x, v.uv0.y, who.x, who.y);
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
