using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>A rail connection between two stations.</summary>
    [CreateAssetMenu(menuName = "TrainIdle/Track", fileName = "Track_")]
    public class TrackDef : GameDefinition
    {
        [SerializeField] private StationDef stationA;
        [SerializeField] private StationDef stationB;
        [Tooltip("Length in distance units (train speed is in units per second).")]
        [SerializeField, Min(1f)] private float length = 60f;
        [SerializeField, Min(0)] private int requiredRailLevel;
        [Tooltip("Scenic tracks pay more with Tourist wagons (later phase).")]
        [SerializeField] private bool scenic;

        public StationDef StationA => stationA;
        public StationDef StationB => stationB;
        public float Length => length;
        public int RequiredRailLevel => requiredRailLevel;
        public bool Scenic => scenic;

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
