using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The light around the windows of a car or station, worked out on the graphics card from the glass in its picture the
    /// first time it shows. Works with any sprite you put in: glass is painted blue with a darker or brown frame.
    /// </summary>
    public static class SkyGlowMaps
    {
        /// <summary>How far the light reaches past the sprite's edges (sprite px).</summary>
        public const int Margin = 28;

        private sealed class Entry
        {
            public RenderTexture Map, Near;
            public Material Look;
            public uint Version;
            public Vector4 Glass;
        }

        private static readonly Dictionary<Sprite, Entry> maps = new Dictionary<Sprite, Entry>();
        private static readonly List<Sprite> gone = new List<Sprite>();
        private static readonly int RectId = Shader.PropertyToID("_SpriteRect"), SizeId = Shader.PropertyToID("_Size"), WayId = Shader.PropertyToID("_Way"), GlowId = Shader.PropertyToID("_Glow"), NearId = Shader.PropertyToID("_Near"), GlassId = Shader.PropertyToID("_GlassPaint");
        private static Material baker;

        /// <summary>The material that draws the glow of this sprite. Null without a sprite or shaders.</summary>
        /// <param name="glass">The glass colour named for this picture (<see cref="TrainIdle.Data.SkyDef.GlassOf"/>); zero = clear blue is glass.</param>
        public static Material For(Sprite sprite, Shader look, Shader bake, Vector4 glass = default, Shader windows = null)
        {
            if (sprite == null || sprite.texture == null || look == null || bake == null) return null;
            if (!maps.TryGetValue(sprite, out Entry e)) maps[sprite] = e = new Entry();
            if (e.Map != null && e.Map.IsCreated() && e.Look != null && e.Version == sprite.texture.updateCount && e.Glass == glass) return e.Look;

            Kill(e.Map);
            Kill(e.Near);
            Rect r = sprite.packed ? sprite.textureRect : sprite.rect;
            Vector4 rect = new Vector4(r.x, r.y, r.width, r.height);
            int w = Mathf.CeilToInt(r.width) + 2 * Margin, h = Mathf.CeilToInt(r.height) + 2 * Margin;
            Vector4 size = new Vector4(w, h, Margin, 0f);
            e.Map = Picture(w, h);
            e.Map.name = sprite.name + " (glow)";
            e.Version = sprite.texture.updateCount;
            e.Glass = glass;
            if (baker == null) baker = new Material(bake) { hideFlags = HideFlags.HideAndDontSave };
            RenderTexture was = RenderTexture.active, panes = Picture(w, h), half = Picture(w, h);
            baker.SetVector(RectId, rect);
            baker.SetVector(GlassId, glass);
            baker.SetVector(SizeId, size);
            Graphics.Blit(sprite.texture, panes, baker, 0);
            baker.SetVector(WayId, new Vector4(1f / w, 0f));
            Graphics.Blit(panes, half, baker, 1);
            baker.SetVector(WayId, new Vector4(0f, 1f / h));
            Graphics.Blit(half, e.Map, baker, 1);
            RenderTexture.active = was;
            Kill(panes);
            Kill(half);

            if (e.Look == null) e.Look = new Material(look) { name = "Glow " + sprite.name, hideFlags = HideFlags.HideAndDontSave };
            e.Look.SetTexture(GlowId, e.Map);
            e.Near = SkyWindowMaps.Nearest(sprite, bake, windows, glass);
            e.Look.SetTexture(NearId, e.Near);
            e.Look.SetVector(RectId, rect);
            e.Look.SetVector(SizeId, size);
            return e.Look;
        }

        /// <summary>The glow map itself (for tests): x light close to the glass, y light around it, z glass.</summary>
        public static RenderTexture MapOf(Sprite sprite) => sprite != null && maps.TryGetValue(sprite, out Entry e) ? e.Map : null;

        /// <summary>Drops the maps of sprites that no longer exist.</summary>
        public static void Sweep()
        {
            gone.Clear();
            foreach (KeyValuePair<Sprite, Entry> kv in maps) if (kv.Key == null) gone.Add(kv.Key);
            foreach (Sprite s in gone) { Drop(maps[s]); maps.Remove(s); }
        }

        public static void Clear()
        {
            foreach (Entry e in maps.Values) Drop(e);
            maps.Clear();
            Kill(baker);
            baker = null;
        }

        private static RenderTexture Picture(int w, int h)
        {
            RenderTexture t = new RenderTexture(w, h, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave, useMipMap = false,
            };
            t.Create();
            return t;
        }

        private static void Drop(Entry e) { Kill(e.Map); Kill(e.Near); Kill(e.Look); }

        private static void Kill(Object o)
        {
            if (o == null) return;
            if (o is RenderTexture t) t.Release();
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
