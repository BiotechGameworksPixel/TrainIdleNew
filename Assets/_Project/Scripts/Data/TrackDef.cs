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

        public StationDef StationA => stationA;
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
