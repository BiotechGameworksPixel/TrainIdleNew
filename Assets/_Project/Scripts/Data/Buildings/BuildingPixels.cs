using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>
    /// Pixels of sprites as arrays, for putting houses together. Works for textures without Read/Write too (they are read
    /// back through a render texture), so the sprites need no special import settings.
    /// </summary>
    public static class BuildingPixels
    {
        public sealed class Image
        {
            public int W, H;
            /// <summary>Row by row from the bottom left.</summary>
            public Color32[] Px;
            private int[] top;

            /// <summary>Per column: how high the drawing goes (0 = empty column).</summary>
            public int[] Top
            {
                get
                {
                    if (top != null) return top;
                    top = new int[W];
                    for (int x = 0; x < W; x++)
                        for (int y = H - 1; y >= 0; y--)
                            if (Px[y * W + x].a > 127) { top[x] = y + 1; break; }
                    return top;
                }
            }
        }

        private static readonly Dictionary<Sprite, Image> Sprites = new Dictionary<Sprite, Image>();
        private static readonly Dictionary<Texture2D, Color32[]> Textures = new Dictionary<Texture2D, Color32[]>();

        /// <summary>Pixels of the sprite's rectangle (empty edges included). Null without a sprite.</summary>
        public static Image Of(Sprite s)
        {
            if (s == null || s.texture == null) return null;
            if (Sprites.TryGetValue(s, out Image known)) return known;

            Texture2D tex = s.texture;
            Color32[] all = Read(tex);
            int w = Mathf.Max(1, Mathf.RoundToInt(s.rect.width)), h = Mathf.Max(1, Mathf.RoundToInt(s.rect.height));
            Image img = new Image { W = w, H = h, Px = new Color32[w * h] };
            // A sprite packed into an atlas can have its empty edges cut off: put it back where it was.
            Rect r = s.textureRect;
            int sx = Mathf.RoundToInt(r.x), sy = Mathf.RoundToInt(r.y);
            int rw = Mathf.RoundToInt(r.width), rh = Mathf.RoundToInt(r.height);
            int ox = Mathf.RoundToInt(s.textureRectOffset.x), oy = Mathf.RoundToInt(s.textureRectOffset.y);
            for (int y = 0; y < rh; y++)
            {
                int ty = y + oy, py = y + sy;
                if (ty < 0 || ty >= h || py < 0 || py >= tex.height) continue;
                for (int x = 0; x < rw; x++)
                {
                    int tx = x + ox, px = x + sx;
                    if (tx < 0 || tx >= w || px < 0 || px >= tex.width) continue;
                    img.Px[ty * w + tx] = all[py * tex.width + px];
                }
            }
            Sprites[s] = img;
            return img;
        }

        private static Color32[] Read(Texture2D tex)
        {
            if (Textures.TryGetValue(tex, out Color32[] known)) return known;
            Color32[] px;
            if (tex.isReadable) px = tex.GetPixels32();
            else
            {
                RenderTexture rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                RenderTexture before = RenderTexture.active;
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                Texture2D copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0f, 0f, tex.width, tex.height), 0, 0);
                copy.Apply();
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(rt);
                px = copy.GetPixels32();
                if (Application.isPlaying) Object.Destroy(copy); else Object.DestroyImmediate(copy);
            }
            Textures[tex] = px;
            return px;
        }

        /// <summary>Lets go of the big sheets once the sprites are cut out of them (after making a street).</summary>
        public static void ReleaseSheets() => Textures.Clear();

        /// <summary>Forgets everything: a sprite was painted again.</summary>
        public static void Forget()
        {
            Sprites.Clear();
            Textures.Clear();
        }

        /// <summary>Which column of the sprite shows at column <paramref name="x"/> of a piece that is <paramref name="width"/> wide.</summary>
        public static int SourceColumn(int x, int width, int spriteWidth, int left, int right, bool flip)
        {
            if (flip) x = width - 1 - x;
            if (width == spriteWidth) return Mathf.Clamp(x, 0, spriteWidth - 1);
            int middle = spriteWidth - left - right;
            if (middle <= 0) return Mathf.Clamp(x, 0, spriteWidth - 1);
            if (x < left) return x;
            if (x >= width - right) return spriteWidth - (width - x);
            return left + (x - left) % middle;
        }
    }

    /// <summary>Finds the corner of a wall that is drawn at an angle.</summary>
    public static class BuildingCorner
    {
        /// <summary>
        /// The column where the light changes most (the second face starts there), or the middle when it's the same all over.
        /// <paramref name="leftIsLighter"/>: the left face gets more light.
        /// </summary>
        public static int Find(BuildingPixels.Image img, out bool leftIsLighter)
        {
            leftIsLighter = true;
            if (img == null || img.W < 8) return img != null ? img.W / 2 : 0;
            float[] sum = new float[img.W + 1];
            for (int x = 0; x < img.W; x++)
            {
                float light = 0f;
                int n = 0;
                for (int y = img.H / 5; y < Mathf.Max(img.H / 5 + 1, img.H * 3 / 5); y++) // the wall itself, not its gable
                {
                    Color32 c = img.Px[y * img.W + x];
                    if (c.a < 128) continue;
                    light += c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                    n++;
                }
                sum[x + 1] = sum[x] + (n > 0 ? light / n : 0f);
            }
            int around = Mathf.Max(2, img.W / 12), best = img.W / 2;
            float most = 8f; // less is just texture
            for (int x = Mathf.Max(around + 1, img.W / 6); x <= Mathf.Min(img.W - around - 1, img.W * 5 / 6); x++)
            {
                float step = (sum[x] - sum[x - around] - (sum[x + around] - sum[x])) / around;
                if (Mathf.Abs(step) <= most) continue;
                most = Mathf.Abs(step);
                best = x;
                leftIsLighter = step > 0f;
            }
            return best;
        }
    }

    /// <summary>Draws house plans into textures.</summary>
    public static class BuildingBaker
    {
        /// <summary>Empty pixels between two houses in a texture: the smooth scrolling shader looks a pixel around itself.</summary>
        private const int Padding = 2;

        /// <summary>
        /// Draws a house into <paramref name="buffer"/> with its bottom left corner at <paramref name="ox"/>, <paramref name="oy"/>.
        /// Animated parts are left out unless <paramref name="withAnimated"/> (they are drawn live on top).
        /// </summary>
        public static void Draw(BuildingKitDef kit, BuildingPlan plan, Color32[] buffer, int bufferWidth, int bufferHeight, int ox, int oy, bool withAnimated)
        {
            if (kit == null || plan == null) return;
            foreach (BuildingPiece piece in plan.pieces)
            {
                BuildingPart part = kit.Find(piece.part);
                if (part == null || part.sprite == null || (part.IsAnimated && !withAnimated)) continue;
                BuildingPixels.Image img = BuildingPixels.Of(part.sprite);
                if (img == null) continue;
                Color tint = Tint(kit, part, piece.colour);
                bool tinted = tint != Color.white;
                int left = part.CanStretch ? part.BorderLeft : 0, right = part.CanStretch ? part.BorderRight : 0;
                int h = Mathf.Min(piece.height, img.H);
                for (int x = 0; x < piece.width; x++)
                {
                    int bx = ox + piece.x + x;
                    if (bx < 0 || bx >= bufferWidth) continue;
                    int sx = BuildingPixels.SourceColumn(x, piece.width, img.W, left, right, piece.flip);
                    for (int y = 0; y < h; y++)
                    {
                        int by = oy + piece.y + y;
                        if (by < 0 || by >= bufferHeight) continue;
                        Color32 c = img.Px[y * img.W + sx];
                        if (c.a == 0) continue;
                        if (tinted) c = new Color32((byte)(c.r * tint.r), (byte)(c.g * tint.g), (byte)(c.b * tint.b), (byte)(c.a * tint.a));
                        int i = by * bufferWidth + bx;
                        buffer[i] = c.a == 255 ? c : Over(c, buffer[i]);
                    }
                }
            }
        }

        public static Color Tint(BuildingKitDef kit, BuildingPart part, int colour)
        {
            List<Color> list = colour > 0 ? kit.ColoursOf(part.colour) : null;
            return list != null && colour <= list.Count ? list[colour - 1] : Color.white;
        }

        private static Color32 Over(Color32 s, Color32 d)
        {
            if (d.a == 0) return s;
            float sa = s.a / 255f, da = d.a / 255f, a = sa + da * (1f - sa);
            if (a <= 0f) return default;
            float k = da * (1f - sa);
            return new Color32((byte)Mathf.RoundToInt((s.r * sa + d.r * k) / a), (byte)Mathf.RoundToInt((s.g * sa + d.g * k) / a),
                (byte)Mathf.RoundToInt((s.b * sa + d.b * k) / a), (byte)Mathf.RoundToInt(a * 255f));
        }

        /// <summary>One texture with every house in it (so a whole street is a single draw call), and a sprite for each.</summary>
        public static Texture2D Bake(BuildingKitDef kit, IReadOnlyList<BuildingPlan> plans, List<Sprite> sprites, bool withAnimated = false)
        {
            sprites.Clear();
            if (kit == null || plans == null || plans.Count == 0) return null;

            // Rows ("shelves") up to 2048 wide.
            int max = 512;
            foreach (BuildingPlan p in plans) if (p != null) max = Mathf.Max(max, p.width + 2 * Padding);
            int area = 0;
            foreach (BuildingPlan p in plans) if (p != null) area += (p.width + Padding) * (p.height + Padding);
            max = Mathf.Clamp(Mathf.Max(max, Mathf.CeilToInt(Mathf.Sqrt(area) * 1.4f)), 16, 2048);
            Vector2Int[] at = new Vector2Int[plans.Count];
            int cx = Padding, cy = Padding, row = 0, w = 1;
            for (int i = 0; i < plans.Count; i++)
            {
                if (plans[i] == null) continue;
                if (cx + plans[i].width + Padding > max && cx > Padding) { cx = Padding; cy += row + Padding; row = 0; }
                at[i] = new Vector2Int(cx, cy);
                cx += plans[i].width + Padding;
                row = Mathf.Max(row, plans[i].height);
                w = Mathf.Max(w, cx);
            }
            int h = cy + row + Padding;

            Color32[] buffer = new Color32[w * h];
            for (int i = 0; i < plans.Count; i++)
                if (plans[i] != null) Draw(kit, plans[i], buffer, w, h, at[i].x, at[i].y, withAnimated);

            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = kit.name + " houses", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
            };
            tex.SetPixels32(buffer);
            tex.Apply(false, Application.isPlaying); // the game doesn't need the copy in memory any more
            for (int i = 0; i < plans.Count; i++)
            {
                if (plans[i] == null) { sprites.Add(null); continue; }
                Sprite s = Sprite.Create(tex, new Rect(at[i].x, at[i].y, Mathf.Max(1, plans[i].width), Mathf.Max(1, plans[i].height)),
                    new Vector2(0.5f, 0f), 100f, 0, SpriteMeshType.FullRect);
                s.name = string.IsNullOrEmpty(plans[i].name) ? "House" : plans[i].name;
                s.hideFlags = HideFlags.HideAndDontSave;
                sprites.Add(s);
            }
            return tex;
        }

        public static void Destroy(Texture2D tex, List<Sprite> sprites)
        {
            void Kill(Object o)
            {
                if (o == null) return;
                if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
            }
            if (sprites != null) { foreach (Sprite s in sprites) Kill(s); sprites.Clear(); }
            Kill(tex);
        }
    }
}
