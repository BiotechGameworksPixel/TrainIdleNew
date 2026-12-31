using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Which glass belongs to which window, worked out on the graphics card the first time a sprite shows. With it the
    /// shaders give every window its own light, and people walk past behind it. Works with any sprite you put in: the
    /// glass is found by the same rule as the glow (<see cref="SkyGlowMaps"/>).
    /// </summary>
    public static class SkyWindowMaps
    {
        private sealed class Entry
        {
            public RenderTexture Map;
            public readonly HashSet<Rect> Done = new HashSet<Rect>();
            public uint Version;
            public Vector4 Glass;
        }

        private const int Margin = SkyGlowMaps.Margin;
        /// <summary>Each round joins glass up to 3 px apart: enough for windows of 40 px, the widest that counts as one.</summary>
        private const int Rounds = 24;

        private static readonly Dictionary<Texture, Entry> maps = new Dictionary<Texture, Entry>();
        private static readonly List<Texture> gone = new List<Texture>();
        private static readonly int RectId = Shader.PropertyToID("_SpriteRect"), SizeId = Shader.PropertyToID("_Size"), WayId = Shader.PropertyToID("_Way"), GlassId = Shader.PropertyToID("_Glass"), PaintId = Shader.PropertyToID("_GlassPaint");
        private static Material glassBaker, baker;

        /// <summary>The window map of the sheet this sprite is on, with this sprite drawn in. Null without a sprite or shaders.</summary>
        /// <param name="paint">The glass colour named for this picture (<see cref="TrainIdle.Data.SkyDef.GlassOf"/>); zero = clear blue is glass.</param>
        public static Texture For(Sprite sprite, Shader glass, Shader rects, Vector4 paint = default)
        {
            if (sprite == null || sprite.texture == null || glass == null || rects == null) return null;
            Texture2D sheet = sprite.texture;
            if (!maps.TryGetValue(sheet, out Entry e)) maps[sheet] = e = new Entry();
            RenderTexture was = RenderTexture.active;
            if (e.Map == null || !e.Map.IsCreated() || e.Map.width != sheet.width || e.Map.height != sheet.height || e.Version != sheet.updateCount || e.Glass != paint)
            {
                Kill(e.Map);
                e.Map = Picture(sheet.width, sheet.height, RenderTextureFormat.ARGB32);
                e.Map.name = sheet.name + " (windows)";
                e.Done.Clear();
                e.Version = sheet.updateCount;
                e.Glass = paint;
                RenderTexture.active = e.Map;
                GL.Clear(false, true, Color.clear);
            }
            Rect r = RectOf(sprite);
            if (e.Done.Add(r))
            {
                RenderTexture windows = Windows(sprite, glass, rects, paint, false);
                baker.SetVector(RectId, new Vector4(r.x, r.y, r.width, r.height));
                baker.SetVector(WayId, new Vector4(0f, 0f, sheet.width, sheet.height));
                Graphics.Blit(windows, e.Map, baker, 4); // only this sprite's pixels are written, the others stay
                Kill(windows);
            }
            RenderTexture.active = was;
            return e.Map;
        }

        /// <summary>For the glow: every pixel of the sprite and the margin around it knows the nearest window with blue glass. The caller destroys it.</summary>
        public static RenderTexture Nearest(Sprite sprite, Shader glass, Shader rects, Vector4 paint = default)
        {
            if (sprite == null || sprite.texture == null || glass == null || rects == null) return null;
            RenderTexture was = RenderTexture.active, map = Windows(sprite, glass, rects, paint, true);
            RenderTexture.active = was;
            map.name = sprite.name + " (nearest window)";
            return map;
        }

        private static RenderTexture Windows(Sprite sprite, Shader glassShader, Shader rects, Vector4 paint, bool nearest)
        {
            if (glassBaker == null) glassBaker = new Material(glassShader) { hideFlags = HideFlags.HideAndDontSave };
            if (baker == null) baker = new Material(rects) { hideFlags = HideFlags.HideAndDontSave };
            Rect r = RectOf(sprite);
            int w = Mathf.CeilToInt(r.width) + 2 * Margin, h = Mathf.CeilToInt(r.height) + 2 * Margin;
            Vector4 size = new Vector4(w, h, Margin, 0f);
            RenderTexture glass = Picture(w, h, RenderTextureFormat.ARGBHalf), a = Picture(w, h, RenderTextureFormat.ARGBHalf), b = Picture(w, h, RenderTextureFormat.ARGBHalf);
            glassBaker.SetVector(RectId, new Vector4(r.x, r.y, r.width, r.height));
            glassBaker.SetVector(SizeId, size);
            glassBaker.SetVector(PaintId, paint);
            Graphics.Blit(sprite.texture, glass, glassBaker, 0);
            baker.SetVector(SizeId, size);
            baker.SetTexture(GlassId, glass);
            Graphics.Blit(glass, a, baker, 0);
            void Draw(int pass) { Graphics.Blit(a, b, baker, pass); (a, b) = (b, a); }
            for (int i = 0; i < Rounds; i++) Draw(1);
            if (nearest)
            {
                Draw(2);
                foreach (int step in new[] { 64, 32, 16, 8, 4, 2, 1, 1 })
                {
                    baker.SetVector(WayId, new Vector4(step, 0f));
                    Draw(3);
                }
            }
            baker.SetTexture(GlassId, null);
            Kill(glass);
            Kill(b);
            return a;
        }

        private static Rect RectOf(Sprite sprite) => sprite.packed ? sprite.textureRect : sprite.rect;

        /// <summary>Drops the maps of sheets that no longer exist (houses of towns left behind).</summary>
        public static void Sweep()
        {
            gone.Clear();
            foreach (KeyValuePair<Texture, Entry> kv in maps) if (kv.Key == null) gone.Add(kv.Key);
            foreach (Texture t in gone) { Kill(maps[t].Map); maps.Remove(t); }
        }

        public static void Clear()
        {
            foreach (Entry e in maps.Values) Kill(e.Map);
            maps.Clear();
            Kill(glassBaker);
            Kill(baker);
            glassBaker = baker = null;
        }

        private static RenderTexture Picture(int w, int h, RenderTextureFormat format)
        {
            RenderTexture t = new RenderTexture(w, h, 0, format, RenderTextureReadWrite.Linear)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave, useMipMap = false,
            };
            t.Create();
            return t;
        }

        private static void Kill(Object o)
        {
            if (o == null) return;
            if (o is RenderTexture t) t.Release();
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
