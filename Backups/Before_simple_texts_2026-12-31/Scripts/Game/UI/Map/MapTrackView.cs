using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Ties a curved map track to its <see cref="TrackDef"/>. The mini-map keeps these scene objects (and your edits to
    /// their sprite, thickness and curve) instead of redrawing straight lines at start-up.
    /// </summary>
    [RequireComponent(typeof(CurvedTrackGraphic))]
    [DisallowMultipleComponent]
    [AddComponentMenu("TrainIdle/Map Track")]
    public sealed class MapTrackView : MonoBehaviour
    {
        [SerializeField] private TrackDef track;

        public TrackDef Track => track;
        public CurvedTrackGraphic Curve => GetComponent<CurvedTrackGraphic>();

        public void Configure(TrackDef def) => track = def;

        /// <summary>Creates a curved track object under <paramref name="parent"/>, stretched over it.</summary>
        public static MapTrackView Create(TrackDef def, RectTransform parent, RectTransform fromPin, RectTransform toPin,
            Sprite sprite, float thickness)
        {
            GameObject go = new GameObject($"Track_{(def != null ? def.Id : "new")}", typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            CurvedTrackGraphic curve = go.AddComponent<CurvedTrackGraphic>();
            curve.raycastTarget = false;
            curve.Sprite = sprite;
            curve.Thickness = thickness;
            curve.SetEnds(fromPin, toPin);
            MapTrackView view = go.AddComponent<MapTrackView>();
            view.track = def;
            return view;
        }
    }
}
