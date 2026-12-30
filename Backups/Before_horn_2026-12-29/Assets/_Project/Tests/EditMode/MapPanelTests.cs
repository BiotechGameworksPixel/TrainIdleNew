using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TrainIdle.Data;
using TrainIdle.Game;
using UnityEditor;

namespace TrainIdle.Tests.EditMode
{
    /// <summary>Big map planning: shortest track paths and the preview unlock switch.</summary>
    public class MapPanelTests
    {
        private static RailNetwork RealNetwork()
        {
            List<StationDef> stations = AssetDatabase.FindAssets("t:StationDef")
                .Select(g => AssetDatabase.LoadAssetAtPath<StationDef>(AssetDatabase.GUIDToAssetPath(g))).ToList();
            List<TrackDef> tracks = AssetDatabase.FindAssets("t:TrackDef")
                .Select(g => AssetDatabase.LoadAssetAtPath<TrackDef>(AssetDatabase.GUIDToAssetPath(g))).ToList();
            return new RailNetwork(stations, tracks);
        }

        [Test]
        public void FindPathFollowsTracksBetweenFarStations()
        {
            RailNetwork net = RealNetwork();
            List<StationDef> all = net.Stations.ToList();
            if (all.Count < 2) Assert.Ignore("No stations in the project.");
            int checkedPairs = 0;
            foreach (StationDef a in all)
                foreach (StationDef b in all)
                {
                    if (a == b) continue;
                    List<string> path = net.FindPath(a.Id, b.Id);
                    if (path == null) continue; // not connected
                    checkedPairs++;
                    Assert.AreEqual(a.Id, path[0]);
                    Assert.AreEqual(b.Id, path[path.Count - 1]);
                    for (int i = 1; i < path.Count; i++)
                        Assert.IsNotNull(net.FindTrack(path[i - 1], path[i]), $"{path[i - 1]} → {path[i]} has no track");
                    Assert.AreEqual(path.Count, path.Distinct().Count(), "no station twice");
                    // The path is a valid ping-pong route.
                    Assert.IsTrue(net.ValidateRoute(new RouteData { stops = path, mode = RouteMode.PingPong }, out string err) || path.Count < 2, err);
                }
            Assert.Greater(checkedPairs, 0);
        }

        [Test]
        public void FindPathRespectsUnusableTracks()
        {
            RailNetwork net = RealNetwork();
            TrackDef t = net.Tracks.FirstOrDefault();
            if (t == null) Assert.Ignore("No tracks in the project.");
            Assert.IsNull(net.FindPath(t.StationA.Id, t.StationB.Id, _ => false), "every track blocked = no path");
            Assert.AreEqual(new List<string> { t.StationA.Id }, net.FindPath(t.StationA.Id, t.StationA.Id));
            Assert.IsNull(net.FindPath("nope", t.StationA.Id));
        }

        [Test]
        public void UnlockAllOpensEveryStationAndTrack()
        {
            RailNetwork net = RealNetwork();
            NetworkAccess access = new NetworkAccess(net, new DevelopmentManager());
            try
            {
                access.UnlockAll = true;
                foreach (StationDef s in net.Stations)
                {
                    Assert.IsNull(access.GetStationLockReason(s), s.Id);
                    Assert.IsNull(access.GetStationLockTag(s), s.Id);
                }
                foreach (TrackDef t in net.Tracks) Assert.IsTrue(access.IsTrackUnlocked(t), t.name);
            }
            finally { access.Dispose(); }
        }
    }
}
