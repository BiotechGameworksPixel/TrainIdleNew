using System.Collections.Generic;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The regions drawn on a map: its named land areas (Map Maker ▸ Area), in the order they are listed there. Areas with
    /// the same RegionDef are one region. An area without a RegionDef is land for later: it has a name, nothing to play yet.
    /// </summary>
    public sealed class MapRegions
    {
        public sealed class Entry
        {
            public string Name;
            public RegionDef Region;
            public Rect Bounds;
            public readonly List<MapArea> Areas = new List<MapArea>();
            public bool IsPlayable => Region != null;
        }

        private readonly MapDef map;
        private readonly List<Entry> entries = new List<Entry>();

        public int Count => entries.Count;
        public Entry this[int index] => entries[index];

        public MapRegions(MapDef def, bool withLater = true)
        {
            map = def;
            if (def == null) return;
            foreach (MapArea a in def.areas)
            {
                if (a == null || a.hidden || a.kind != MapAreaKind.Land || a.points.Count < 3) continue;
                if (a.region == null && !withLater) continue;
                Vector2 min = a.points[0], max = min;
                foreach (Vector2 p in a.points) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
                Entry e = a.region != null ? entries.Find(x => x.Region == a.region) : null;
                if (e == null)
                {
                    e = new Entry { Region = a.region, Name = a.region != null ? a.region.DisplayName : a.name, Bounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y) };
                    entries.Add(e);
                }
                else e.Bounds = Rect.MinMaxRect(Mathf.Min(e.Bounds.xMin, min.x), Mathf.Min(e.Bounds.yMin, min.y), Mathf.Max(e.Bounds.xMax, max.x), Mathf.Max(e.Bounds.yMax, max.y));
                e.Areas.Add(a);
            }
        }

        /// <summary>The region at a point of the map (map units), or -1.</summary>
        public int IndexAt(Vector2 point)
        {
            MapArea a = map != null ? map.AreaAt(point, landOnly: true) : null;
            return a == null ? -1 : entries.FindIndex(e => e.Areas.Contains(a));
        }

        /// <summary>The region <paramref name="step"/> further, round and round.</summary>
        public int Step(int index, int step) => entries.Count == 0 ? -1 : ((Mathf.Max(0, index) + step) % entries.Count + entries.Count) % entries.Count;
    }
}
