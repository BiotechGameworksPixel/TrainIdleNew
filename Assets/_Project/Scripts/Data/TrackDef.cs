using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>A rail connection between two stations.</summary>
    [CreateAssetMenu(menuName = "TrainIdle/Track", fileName = "Track_")]
    public class TrackDef : GameDefinition
    {
        [Header("Connected Cities / Stations")]
        [SerializeField] private StationDef stationA;
        [SerializeField] private StationDef stationB;

        [Header("Track Distance & Rules")]
        [Tooltip("Length in distance units (train speed is in units per second).")]
        [SerializeField, Min(1f)] private float length = 60f;
        [Tooltip("Minimum regional Railroad Level needed to use this track.")]
        [SerializeField, Min(0)] private int requiredRailLevel;
        [Tooltip("Scenic tracks pay bonus passenger fares for high-comfort / Tourist / Parlor wagons.")]
        [SerializeField] private bool scenic;

        [Header("Mini-Map Line Appearance")]
        [Tooltip("Line thickness in UI pixels on the regional mini-map.")]
        [SerializeField, Min(1f)] private float mapLineThickness = 5f;
        [Tooltip("Custom track line color on the mini-map (leave alpha 0 to use default normal/scenic colors).")]
        [SerializeField] private Color customMapColor = new Color(0f, 0f, 0f, 0f);

        [Header("Map Shape (Map Maker)")]
        [Tooltip("On: the mini-map draws this track with the shape below (set in TrainIdle ▸ Map ▸ Map Maker). Off: the scene's curve is kept as it is.")]
        [SerializeField] private bool useMapShape;
        [SerializeField] private MapCurveMode curveMode = MapCurveMode.Auto;
        [SerializeField, Range(0f, 1f)] private float curveTension = 0.35f;
        [SerializeField, Range(-1f, 1f)] private float curveBend;
        [Tooltip("Manual mode: control handle offsets from station A and station B (map units).")]
        [SerializeField] private Vector2 handleA = new Vector2(35f, 0f);
        [SerializeField] private Vector2 handleB = new Vector2(-35f, 0f);
        [Tooltip("Pattern / colour of this track on the map (empty = the map's default style).")]
        [SerializeField] private TrackStyle mapStyle;
        [Tooltip("Travel time you set in the Map Maker (seconds, for the map's reference locomotive). Length is worked out from it. 0 = not set.")]
        [SerializeField, Min(0f)] private float designSeconds;

        public StationDef StationA => stationA;
        public bool UseMapShape => useMapShape;
        public MapCurveMode CurveMode => curveMode;
        public float CurveTension => curveTension;
        public float CurveBend => curveBend;
        public Vector2 HandleA => handleA;
        public Vector2 HandleB => handleB;
        public TrackStyle MapStyle => mapStyle;
        public float DesignSeconds => designSeconds;
        public StationDef StationB => stationB;
        public float Length => length;
        public int RequiredRailLevel => requiredRailLevel;
        public bool Scenic => scenic;
        public float MapLineThickness => mapLineThickness > 0.5f ? mapLineThickness : 5f;
        public Color CustomMapColor => customMapColor;

        public bool Connects(string a, string b)
        {
            if (stationA == null || stationB == null) return false;
            return (stationA.Id == a && stationB.Id == b) || (stationA.Id == b && stationB.Id == a);
        }

        public StationDef Other(string stationId)
        {
            if (stationA != null && stationA.Id == stationId) return stationB;
            if (stationB != null && stationB.Id == stationId) return stationA;
            return null;
        }
    }
}
