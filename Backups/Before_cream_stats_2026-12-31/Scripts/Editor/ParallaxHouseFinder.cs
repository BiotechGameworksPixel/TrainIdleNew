using System.Collections.Generic;
using System.IO;
using TrainIdle.Data;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>Compares a layer's sprites with the same sprites without houses, and notes where each group of houses is.</summary>
    public static class ParallaxHouseFinder
    {
        /// <summary>Groups closer than this are one group (sprite pixels).</summary>
        private const int Together = 4;

        /// <summary>
        /// Pairs every sprite of the layer with the one at the same place in <paramref name="plain"/>. Null = the sheet has no
        /// sprite there, or it is not a picture file.
        /// </summary>
        public static List<ParallaxHouseSprite> Find(ParallaxLayerDef layer, Texture2D plain)
        {
            List<ParallaxHouseSprite> found = new List<ParallaxHouseSprite>();
            if (layer == null || plain == null) return null;
            List<Sprite> others = new List<Sprite>();
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(plain))) if (o is Sprite s) others.Add(s);
            Texture2D b = Load(plain);
            Dictionary<Texture2D, Texture2D> sheets = new Dictionary<Texture2D, Texture2D>();
            try
            {
                for (int v = 0; v < layer.VariantCount; v++)
                {
                    Sprite full = layer.GetSprite(v);
                    if (full == null || found.Exists(f => f.full == full)) continue;
                    Sprite twin = others.Find(o => o.rect == full.rect);
                    if (!sheets.TryGetValue(full.texture, out Texture2D a)) sheets[full.texture] = a = Load(full.texture);
                    if (twin == null || a == null || b == null || !Inside(a, full.rect) || !Inside(b, twin.rect)) return null;
                    found.Add(new ParallaxHouseSprite { full = full, plain = twin, groups = Groups(a, b, full.rect) });
                }
            }
            finally
            {
                foreach (Texture2D t in sheets.Values) if (t != null) Object.DestroyImmediate(t);
                if (b != null) Object.DestroyImmediate(b);
            }
            return found;
        }

        private static bool Inside(Texture2D t, Rect r) => r.xMax <= t.width && r.yMax <= t.height;

        private static List<Vector2Int> Groups(Texture2D a, Texture2D b, Rect r)
        {
            List<Vector2Int> groups = new List<Vector2Int>();
            int x0 = (int)r.x, y0 = (int)r.y, w = (int)r.width, h = (int)r.height;
            Color[] pa = a.GetPixels(x0, y0, w, h), pb = b.GetPixels(x0, y0, w, h);
            for (int x = 0; x < w; x++)
            {
                bool other = false;
                for (int y = 0; y < h && !other; y++)
                {
                    Color32 p = pa[y * w + x], q = pb[y * w + x];
                    other = (p.a > 0 || q.a > 0) && (p.r != q.r || p.g != q.g || p.b != q.b || p.a != q.a);
                }
                if (!other) continue;
                int last = groups.Count - 1;
                if (last >= 0 && x - (groups[last].x + groups[last].y) < Together) groups[last] = new Vector2Int(groups[last].x, x + 1 - groups[last].x);
                else groups.Add(new Vector2Int(x, 1));
            }
            return groups;
        }

        /// <summary>The picture file itself (the imported texture can't be read).</summary>
        private static Texture2D Load(Texture2D imported)
        {
            string path = AssetDatabase.GetAssetPath(imported);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (t.LoadImage(File.ReadAllBytes(path))) return t;
            Object.DestroyImmediate(t);
            return null;
        }
    }
}
