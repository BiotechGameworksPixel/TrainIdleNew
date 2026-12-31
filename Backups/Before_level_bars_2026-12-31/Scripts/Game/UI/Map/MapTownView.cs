using TrainIdle.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The town drawn behind a station's pin on the map (StationDef ▸ Map Town Sprites). It is a scene object of its own and
    /// not part of the painted map, so towns you haven't reached stay hidden and open ones can grow with their level.
    /// </summary>
    [RequireComponent(typeof(Image))]
    [DisallowMultipleComponent]
    [AddComponentMenu("TrainIdle/Map Town")]
    public sealed class MapTownView : MonoBehaviour
    {
        /// <summary>The object on the region layer that holds the towns: over the map art, under the tracks.</summary>
        public const string LayerName = "TownsContainer";

        [SerializeField] private StationDef station;
        [Tooltip("Map units per pixel of the picture (the map's own pixel size).")]
        [SerializeField, Min(0.25f)] private float unitsPerPixel = 2.5f;
        [Tooltip("Where the bottom of the town sits, in pixels from the station.")]
        [SerializeField] private Vector2 offset = new Vector2(0f, 3f);
        [Tooltip("Tint while the station is locked.")]
        [SerializeField] private Color lockedTint = new Color(0.86f, 0.8f, 0.86f, 0.72f);

        public StationDef Station => station;

        public static RectTransform EnsureLayer(RectTransform regionLayer, Transform tracks)
        {
            if (regionLayer.Find(LayerName) is RectTransform found) return found;
            GameObject go = new GameObject(LayerName, typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(regionLayer, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            if (tracks != null && tracks.parent == regionLayer) rt.SetSiblingIndex(tracks.GetSiblingIndex());
            return rt;
        }

        public static MapTownView Create(StationDef def, RectTransform layer, float mapPixelSize)
        {
            GameObject go = new GameObject($"Town_{def.Id}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(layer, false);
            go.GetComponent<Image>().raycastTarget = false;
            MapTownView view = go.AddComponent<MapTownView>();
            view.station = def;
            view.unitsPerPixel = Mathf.Max(0.25f, mapPixelSize);
            return view;
        }

        /// <summary>Picture for this level at the station's pin; greyed while locked.</summary>
        public void Refresh(int townLevel, bool locked, Vector2 pinPosition)
        {
            Image image = GetComponent<Image>();
            Sprite picture = station != null ? station.MapTownSpriteAt(townLevel) : null;
            if (image.sprite != picture) image.sprite = picture;
            image.enabled = picture != null;
            if (picture == null) return;
            image.color = locked ? lockedTint : Color.white;
            RectTransform rt = (RectTransform)transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = picture.rect.size * unitsPerPixel;
            // An odd width sits half a pixel to the side, so its pixels stay on the map's grid.
            float odd = Mathf.RoundToInt(picture.rect.width) % 2 == 1 ? 0.5f : 0f;
            rt.anchoredPosition = pinPosition + (offset + new Vector2(odd, 0f)) * unitsPerPixel;
        }
    }
}
