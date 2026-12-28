using System;
using System.Collections.Generic;
using TrainIdle.Data;

namespace TrainIdle.Game
{
    public enum RouteMode
    {
        /// <summary>A → B → C → B → A ...</summary>
        PingPong,

        /// <summary>A → B → C → A ... (last stop must connect to the first).</summary>
        Loop
    }

    [Serializable]
    public class RouteData
    {
        public List<string> stops = new List<string>();
        public RouteMode mode;

        public RouteData Clone() => new RouteData { stops = new List<string>(stops), mode = mode };
    }

    /// <summary>Stations and tracks of the world, looked up by stable ids.</summary>
    public sealed class RailNetwork
    {
        private readonly Dictionary<string, StationDef> stations = new Dictionary<string, StationDef>();
        private readonly List<TrackDef> tracks = new List<TrackDef>();

        public RailNetwork(IEnumerable<StationDef> stationDefs, IEnumerable<TrackDef> trackDefs)
        {
            if (stationDefs != null)
                foreach (StationDef s in stationDefs)
                    if (s != null && !string.IsNullOrEmpty(s.Id)) stations[s.Id] = s;

            if (trackDefs != null)
                foreach (TrackDef t in trackDefs)
                    if (t != null && t.StationA != null && t.StationB != null) tracks.Add(t);
        }

        public static RailNetwork FromDatabase(DefinitionDatabase db) =>
            db == null ? new RailNetwork(null, null) : new RailNetwork(db.All<StationDef>(), db.All<TrackDef>());

        public IEnumerable<StationDef> Stations => stations.Values;
        public IReadOnlyList<TrackDef> Tracks => tracks;

        public StationDef GetStation(string id) =>
            id != null && stations.TryGetValue(id, out StationDef s) ? s : null;

        public TrackDef FindTrack(string a, string b)
        {
            foreach (TrackDef t in tracks)
                if (t.Connects(a, b)) return t;
            return null;
        }

        public IEnumerable<StationDef> Neighbors(string stationId)
        {
            foreach (TrackDef t in tracks)
            {
                StationDef other = t.Other(stationId);
                if (other != null) yield return other;
            }
        }

        public bool ValidateRoute(RouteData route, out string error)
        {
            error = null;
            if (route == null || route.stops.Count < 2) { error = "A route needs at least 2 stops."; return false; }

            for (int i = 0; i < route.stops.Count; i++)
            {
                if (GetStation(route.stops[i]) == null) { error = $"Unknown station '{route.stops[i]}'."; return false; }
                if (i > 0 && FindTrack(route.stops[i - 1], route.stops[i]) == null)
                {
                    error = $"No track between {Name(route.stops[i - 1])} and {Name(route.stops[i])}.";
                    return false;
                }
            }

            if (route.mode == RouteMode.Loop)
            {
                if (route.stops.Count < 3) { error = "A loop needs at least 3 stops."; return false; }
                if (FindTrack(route.stops[route.stops.Count - 1], route.stops[0]) == null)
                {
                    error = "Loop: the last stop must connect back to the first.";
                    return false;
                }
            }

            return true;
        }

        /// <summary>Index of the stop after <paramref name="index"/>; updates the ping-pong direction.</summary>
        public static int NextStopIndex(RouteData route, int index, ref int direction)
        {
            int count = route.stops.Count;
            if (count < 2) return index;

            if (route.mode == RouteMode.Loop) return (index + 1) % count;

            if (direction == 0) direction = 1;
            int next = index + direction;
            if (next < 0 || next >= count)
            {
                direction = -direction;
                next = index + direction;
            }
            return next;
        }

        public string Name(string stationId) => GetStation(stationId)?.DisplayName ?? stationId;

        /// <summary>
        /// Shortest way along the tracks from <paramref name="fromId"/> to <paramref name="toId"/> (both included), by
        /// track length (a track without a length counts as 1). <paramref name="usable"/> can skip locked tracks.
        /// Null when nothing connects them.
        /// </summary>
        public List<string> FindPath(string fromId, string toId, Func<TrackDef, bool> usable = null)
        {
            if (GetStation(fromId) == null || GetStation(toId) == null) return null;
            if (fromId == toId) return new List<string> { fromId };
            Dictionary<string, float> dist = new Dictionary<string, float> { [fromId] = 0f };
            Dictionary<string, string> prev = new Dictionary<string, string>();
            HashSet<string> done = new HashSet<string>();
            while (true)
            {
                string cur = null;
                float best = float.MaxValue;
                foreach (KeyValuePair<string, float> kv in dist)
                    if (!done.Contains(kv.Key) && kv.Value < best) { best = kv.Value; cur = kv.Key; }
                if (cur == null) return null;
                if (cur == toId) break;
                done.Add(cur);
                foreach (TrackDef t in tracks)
                {
                    StationDef other = t.Other(cur);
                    if (other == null || done.Contains(other.Id)) continue;
                    if (usable != null && !usable(t)) continue;
                    float d = best + (t.Length > 0.01f ? t.Length : 1f);
                    if (!dist.TryGetValue(other.Id, out float old) || d < old - 1e-4f)
                    {
                        dist[other.Id] = d;
                        prev[other.Id] = cur;
                    }
                }
            }
            List<string> path = new List<string>();
            for (string s = toId; s != null; s = prev.TryGetValue(s, out string p) ? p : null)
            {
                path.Add(s);
                if (s == fromId) break;
            }
            path.Reverse();
            return path.Count > 0 && path[0] == fromId ? path : null;
        }
    }
}
