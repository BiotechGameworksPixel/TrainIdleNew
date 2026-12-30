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
        /// <summary>Every station along the way, also the ones the train only passes through.</summary>
        public List<string> stops = new List<string>();
        /// <summary>True = passes through without stopping, station by station. Shorter than the stops (older saves): it stops at the rest.</summary>
        public List<bool> pass = new List<bool>();
        public RouteMode mode;

        public RouteData Clone() => new RouteData
        {
            stops = new List<string>(stops), pass = pass != null ? new List<bool>(pass) : new List<bool>(), mode = mode
        };

        /// <summary>The train drives through this station. Never at the first one, nor at the far end of a ping-pong line.</summary>
        public bool Passes(int index) =>
            pass != null && index > 0 && index < pass.Count && index < stops.Count && pass[index] && !(mode == RouteMode.PingPong && index == stops.Count - 1);

        public void SetPass(int index, bool passes)
        {
            if (pass == null) pass = new List<bool>();
            while (pass.Count <= index) pass.Add(false);
            pass[index] = passes;
        }

        public void Add(string stationId, bool passes = false)
        {
            stops.Add(stationId);
            SetPass(stops.Count - 1, passes);
        }

        public void RemoveRange(int index, int count)
        {
            if (pass != null && index < pass.Count) pass.RemoveRange(index, Math.Min(count, pass.Count - index));
            stops.RemoveRange(index, count);
        }

        /// <summary>How many entries the train stops at.</summary>
        public int StopCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < stops.Count; i++) if (!Passes(i)) n++;
                return n;
            }
        }

        /// <summary>The different stations the train stops at.</summary>
        public HashSet<string> StationsServed()
        {
            HashSet<string> served = new HashSet<string>();
            for (int i = 0; i < stops.Count; i++) if (!Passes(i)) served.Add(stops[i]);
            return served;
        }

        /// <summary>The next entry on the way from one entry to another.</summary>
        public int Towards(int at, int to) => mode == RouteMode.Loop ? (at + 1) % stops.Count : at + Math.Sign(to - at);
    }

    /// <summary>The way from one stop to the next: one track, or several when the train passes through stations.</summary>
    public readonly struct RailLeg
    {
        public readonly bool Exists;
        public readonly float Length;
        /// <summary>Share of it on scenic tracks, 0..1.</summary>
        public readonly float Scenic;

        public RailLeg(float length, float scenic)
        {
            Exists = true;
            Length = length;
            Scenic = scenic;
        }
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

            return ValidatePassing(route, out error);
        }

        /// <summary>A train needs two stops, can't turn round where it doesn't stop, and every trip leads to another station.</summary>
        private bool ValidatePassing(RouteData route, out string error)
        {
            error = null;
            int count = route.stops.Count;
            if (route.StopCount < 2) { error = "The train has to stop at 2 stations at least."; return false; }
            for (int i = 1; i < count; i++)
                if (route.Passes(i) && route.stops[i - 1] == route.stops[(i + 1) % count])
                {
                    error = $"The train turns round at {Name(route.stops[i])}, so it has to stop there.";
                    return false;
                }
            string last = route.stops[0];
            for (int i = 1; i <= count; i++)
            {
                if (i == count && route.mode != RouteMode.Loop) break;
                if (i < count && route.Passes(i)) continue;
                string stop = route.stops[i % count];
                if (stop == last) { error = $"The train would come back to {Name(stop)} without a stop on the way."; return false; }
                last = stop;
            }
            return true;
        }

        /// <summary>The way between two entries of a route. Doesn't exist when a track is missing or they are the same entry.</summary>
        public RailLeg GetLeg(RouteData route, int from, int to)
        {
            int count = route != null ? route.stops.Count : 0;
            if (from == to || from < 0 || to < 0 || from >= count || to >= count) return default;
            float length = 0f, scenic = 0f;
            for (int at = from; at != to;)
            {
                int next = route.Towards(at, to);
                TrackDef track = FindTrack(route.stops[at], route.stops[next]);
                if (track == null) return default;
                length += track.Length;
                if (track.Scenic) scenic += track.Length;
                at = next;
            }
            return new RailLeg(length, length > 0f ? scenic / length : 0f);
        }

        /// <summary>Index of the stop after <paramref name="index"/> (stations it passes through are skipped); updates the ping-pong direction.</summary>
        public static int NextStopIndex(RouteData route, int index, ref int direction)
        {
            int count = route.stops.Count;
            if (count < 2) return index;
            int stop = index;
            for (int i = 0; i < count; i++)
            {
                stop = NextStationIndex(route, stop, ref direction);
                if (!route.Passes(stop)) break;
            }
            return stop;
        }

        private static int NextStationIndex(RouteData route, int index, ref int direction)
        {
            int count = route.stops.Count;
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
