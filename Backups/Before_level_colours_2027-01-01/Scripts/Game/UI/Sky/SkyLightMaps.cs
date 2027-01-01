using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Light maps for the strip's sprites, made on the graphics card the first time a sprite shows: how close each pixel
    /// is to the open air on the left, above and on the right. With them the shader lights the sunny side of every hill,
    /// tree and roof at any time of day. Works with any sprite you put in; nothing has to be prepared.
    /// </summary>
    public static class SkyLightMaps
    {
        private sealed class Entry
        {
            public RenderTexture Map;
            public readonly HashSet<Rect> Done = new HashSet<Rect>();
            public uint Version;
        }

        private static readonly Dictionary<Texture, Entry> maps = new Dictionary<Texture, Entry>();
        private static readonly List<Texture> gone = new List<Texture>();
        private static readonly int RectId = Shader.PropertyToID("_SpriteRect");
        private static Material baker;

        public static int Count => maps.Count;

        /// <summary>The light map of the sheet this sprite is on, with this sprite drawn in. Null without a sprite.</summary>
        public static Texture For(Sprite sprite, Shader shader)
        {
            if (sprite == null || sprite.texture == null || shader == null) return null;
            Texture2D sheet = sprite.texture;
            if (!maps.TryGetValue(sheet, out Entry e)) maps[sheet] = e = new Entry();
            if (e.Map == null || !e.Map.IsCreated() || e.Map.width != sheet.width || e.Map.height != sheet.height || e.Version != sheet.updateCount)
            {
                if (e.Map != null) Free(e.Map);
                e.Map = new RenderTexture(sheet.width, sheet.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                {
                    name = sheet.name + " (light)", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave, useMipMap = false,
                };
                e.Map.Create();
                e.Done.Clear();
                e.Version = sheet.updateCount;
                RenderTexture was = RenderTexture.active;
                RenderTexture.active = e.Map;
                GL.Clear(false, true, new Color(0.5f, 0.5f, 0.5f, 0f));
                RenderTexture.active = was;
            }
            Rect r = sprite.packed ? sprite.textureRect : sprite.rect;
            if (e.Done.Add(r))
            {
                if (baker == null) baker = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                baker.SetVector(RectId, new Vector4(r.x, r.y, r.width, r.height));
                RenderTexture was = RenderTexture.active;
                Graphics.Blit(sheet, e.Map, baker); // only this sprite's pixels are written, the others stay
                RenderTexture.active = was;
            }
            return e.Map;
        }

        /// <summary>Drops the maps of sheets that no longer exist (houses of towns left behind).</summary>
        public static void Sweep()
        {
            gone.Clear();
            foreach (KeyValuePair<Texture, Entry> kv in maps) if (kv.Key == null) gone.Add(kv.Key);
            foreach (Texture t in gone)
            {
                Free(maps[t].Map);
                maps.Remove(t);
            }
        }

        public static void Clear()
        {
            foreach (Entry e in maps.Values) Free(e.Map);
            maps.Clear();
            if (baker != null) Object.DestroyImmediate(baker);
            baker = null;
        }

        private static void Free(RenderTexture t)
        {
            if (t == null) return;
            t.Release();
            if (Application.isPlaying) Object.Destroy(t);
            else Object.DestroyImmediate(t);
        }
    }
}
