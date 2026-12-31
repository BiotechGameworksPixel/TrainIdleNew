using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>A sprite with houses painted on it, the same sprite without them, and where on it each group of houses is.</summary>
    [Serializable]
    public class ParallaxHouseSprite
    {
        public Sprite full;
        public Sprite plain;
        [Tooltip("Each group of houses: first column and width (sprite pixels). Found by the Parallax Simulator.")]
        public List<Vector2Int> groups = new List<Vector2Int>();
    }

    /// <summary>
    /// Layers of painted land with houses on it (<see cref="ParallaxLayerDef.houseSprites"/>). The land is always there, drawn
    /// without houses; every group of houses is put back on its own: nearly all of them at a station, fewer and further apart
    /// away from it, one now and then in the open. A group is decided before it comes into the picture and stays as it is.
    /// </summary>
    public sealed class ParallaxHouseGroups
    {
        private sealed class LayerGroups
        {
            public Dictionary<long, bool> Decided = new Dictionary<long, bool>(), Before = new Dictionary<long, bool>();
            public int Settings;
        }

        private readonly Dictionary<ParallaxLayerDef, LayerGroups> layers = new Dictionary<ParallaxLayerDef, LayerGroups>();
        private readonly Dictionary<(Sprite, int, int), Sprite> pieces = new Dictionary<(Sprite, int, int), Sprite>();
        private readonly List<ParallaxPlacement> land = new List<ParallaxPlacement>();
        private readonly List<ParallaxLayerDef> gone = new List<ParallaxLayerDef>();

        public void Clear()
        {
            layers.Clear();
            foreach (Sprite s in pieces.Values)
            {
                if (s == null) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(s);
                else UnityEngine.Object.DestroyImmediate(s);
            }
            pieces.Clear();
        }

        public void Keep(ParallaxBackgroundDef def)
        {
            if (layers.Count == 0) return;
            gone.Clear();
            foreach (ParallaxLayerDef l in layers.Keys) if (def == null || !l.HasHouseGroups || !def.layers.Contains(l)) gone.Add(l);
            foreach (ParallaxLayerDef l in gone) layers.Remove(l);
        }

        /// <summary>Takes the houses off the layer's copies and puts back the groups that stand there.</summary>
        public void Apply(ParallaxLayerDef layer, float xMin, float xMax, ParallaxTown previous, ParallaxTown next, float dockX, float motion,
            List<ParallaxPlacement> results)
        {
            if (!layers.TryGetValue(layer, out LayerGroups own)) layers[layer] = own = new LayerGroups();
            int settings = layer.seed ^ (layer.townInside.GetHashCode() * 31) ^ (layer.townOutside.GetHashCode() * 17) ^ layer.townRange.GetHashCode();
            if (own.Settings != settings) own.Decided.Clear(); // edited in the simulator: decide again
            own.Settings = settings;
            (own.Before, own.Decided) = (own.Decided, own.Before);
            own.Decided.Clear();

            float speed = layer.parallax * motion;
            float townA = previous.Exists ? dockX + (previous.X - dockX) * speed : float.NaN, townB = next.Exists ? dockX + (next.X - dockX) * speed : float.NaN;
            land.Clear();
            land.AddRange(results);
            results.Clear();
            foreach (ParallaxPlacement copy in land)
            {
                ParallaxHouseSprite set = layer.HouseSprite(layer.GetSprite(copy.Variant));
                ParallaxPlacement p = copy;
                if (set != null) p.Sprite = set.plain;
                results.Add(p);
            }
            // After all of the land, so a group at the end of one copy is never under the next one.
            foreach (ParallaxPlacement copy in land)
            {
                ParallaxHouseSprite set = layer.HouseSprite(layer.GetSprite(copy.Variant));
                if (set == null) continue;
                float px = copy.Width / Mathf.Max(1f, set.full.rect.width);
                for (int i = 0; i < set.groups.Count; i++)
                {
                    Vector2Int g = set.groups[i];
                    float width = g.y * px, x = copy.X + (copy.Flip ? copy.Width - (g.x + g.y) * px : g.x * px);
                    if (x > xMax || x + width < xMin) continue;
                    long id = copy.CopyId * 64L + i;
                    if (!own.Before.TryGetValue(id, out bool there))
                    {
                        float middle = x + width * 0.5f, d = float.MaxValue;
                        if (!float.IsNaN(townA)) d = Mathf.Min(d, Mathf.Abs(middle - townA));
                        if (!float.IsNaN(townB)) d = Mathf.Min(d, Mathf.Abs(middle - townB));
                        there = Turn(layer.seed, copy.CopyId, i) < layer.TownShare(1f - Mathf.Clamp01(d / Mathf.Max(1f, layer.townRange)));
                    }
                    own.Decided[id] = there;
                    if (!there) continue;
                    ParallaxPlacement house = copy;
                    house.Sprite = Piece(set.full, g);
                    house.X = x;
                    house.Width = width;
                    house.LayerX = copy.LayerX + (x - copy.X);
                    house.CopyId = unchecked((int)(id * 31 + 7));
                    results.Add(house);
                }
            }
        }

        /// <summary>0..1, spread evenly along the layer (golden ratio), so fewer groups means wider gaps instead of random clumps.</summary>
        private static float Turn(int seed, int copy, int group)
        {
            double v = (copy * 9.0 + group) * 0.6180339887498949 + ParallaxBackgroundDef.Hash01(seed, 71);
            return (float)(v - Math.Floor(v));
        }

        private Sprite Piece(Sprite full, Vector2Int g)
        {
            var key = (full, g.x, g.y);
            if (pieces.TryGetValue(key, out Sprite s) && s != null) return s;
            Rect r = full.rect;
            float x = Mathf.Clamp(g.x, 0f, r.width - 1f);
            s = Sprite.Create(full.texture, new Rect(r.x + x, r.y, Mathf.Clamp(g.y, 1f, r.width - x), r.height), new Vector2(0.5f, 0.5f), full.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            s.name = full.name + "_houses_" + g.x;
            s.hideFlags = HideFlags.HideAndDontSave;
            pieces[key] = s;
            return s;
        }
    }
}
