using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Random numbers for clouds, cloud shadows, puddles, mist and gusts, thrown once into a small texture. The shaders look
    /// them up in place of working them out again for every pixel, which weak graphics cards are slow at.
    /// </summary>
    public static class SkyNoise
    {
        private const int Size = 256;
        private static readonly int Id = Shader.PropertyToID("_TINoise");
        private static Texture2D map;

        /// <summary>Hands the numbers to the shaders (again: another scene or editor tool may have cleared them).</summary>
        public static void Apply()
        {
            if (map == null)
            {
                map = new Texture2D(Size, Size, TextureFormat.Alpha8, false, true)
                {
                    name = "Sky noise", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave,
                };
                byte[] px = new byte[Size * Size];
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                        px[y * Size + x] = (byte)Mathf.Clamp(Mathf.RoundToInt(Hash(x, y) * 255f), 0, 255);
                map.SetPixelData(px, 0);
                map.Apply(false, true);
            }
            Shader.SetGlobalTexture(Id, map);
        }

        /// <summary>The same dice as TI_Hash in TrainIdleSky.cginc.</summary>
        public static float Hash(float x, float y)
        {
            float a = Frac(x * 0.1031f), b = Frac(y * 0.1031f), c = a;
            float d = a * (b + 33.33f) + b * (c + 33.33f) + c * (a + 33.33f);
            a += d; b += d; c += d;
            return Frac((a + b) * c);
        }

        private static float Frac(float v) => v - Mathf.Floor(v);
    }
}
