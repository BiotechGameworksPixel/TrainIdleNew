using System;
using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;

namespace TrainIdle.Game
{
    /// <summary>Published when a station opens up for the first time (welfare reached or contract claimed).</summary>
    public readonly struct StationUnlocked
    {
        public readonly string StationId;
        public StationUnlocked(string stationId) { StationId = stationId; }
    }

    /// <summary>Published when a track becomes usable for the first time (both ends open and Rail Level reached).</summary>
    public readonly struct TrackUnlocked
    {
        public readonly string TrackId;
        public TrackUnlocked(string trackId) { TrackId = trackId; }
    }

    /// <summary>
    /// Decides which parts of the rail network the player may use, and explains why something is locked:
    /// <list type="bullet">
    /// <item>Stations open at a region Welfare Level and/or after claiming specific contracts.</item>
    /// <item>Tracks need both stations open and the region's Railroad Level (from Welfare).</item>
    /// <item>Locomotives need the region's Railroad Level and must support the region's biome.</item>
    /// </list>
    /// Unlock state is derived from Welfare and claimed contracts (both saved), so it needs no save data itself.
    /// </summary>
    public sealed class NetworkAccess : IDisposable
    {
        private readonly RailNetwork network;
        private readonly DevelopmentManager development;
        private Func<string, bool> isQuestCompleted;

        private readonly HashSet<string> knownOpenStations = new HashSet<string>();
        private readonly HashSet<string> knownOpenTracks = new HashSet<string>();
        private bool subscribed;

        /// <summary>
        /// Preview / testing: every station and track is open (GameBalance ▸ Preview: unlock everything).
        /// Locomotive biome and rail-level rules still apply.
        /// </summary>
        public bool UnlockAll { get; set; }

        public NetworkAccess(RailNetwork network, DevelopmentManager development)
        {
            this.network = network ?? throw new ArgumentNullException(nameof(network));
            this.development = development;
            ResetBaseline();
            EventBus.Subscribe<RegionWelfareChanged>(OnWelfareChanged);
            EventBus.Subscribe<QuestCompleted>(OnQuestCompleted);
            subscribed = true;
        }

        public void Dispose()
        {
            if (!subscribed) return;
            subscribed = false;
            EventBus.Unsubscribe<RegionWelfareChanged>(OnWelfareChanged);
            EventBus.Unsubscribe<QuestCompleted>(OnQuestCompleted);
        }

        /// <summary>Connects contract completion lookups (QuestManager is created after this service).</summary>
        public void SetQuestLookup(Func<string, bool> questCompleted)
        {
            isQuestCompleted = questCompleted;
            ResetBaseline();
        }

        /// <summary>
        /// Records what is open right now without announcing it. Call after loading a save so already-open
        /// stations are not announced again; anything that opens afterwards (e.g. during offline catch-up) is.
        /// </summary>
        public void ResetBaseline()
        {
            knownOpenStations.Clear();
            knownOpenTracks.Clear();
            foreach (StationDef s in network.Stations)
                if (IsStationUnlocked(s)) knownOpenStations.Add(s.Id);
            foreach (TrackDef t in network.Tracks)
                if (IsTrackUnlocked(t)) knownOpenTracks.Add(t.Id);
        }

        // ---- Stations ----

        public bool IsStationUnlocked(StationDef station) => GetStationLockReason(station) == null;

        public bool IsStationUnlocked(string stationId) => IsStationUnlocked(network.GetStation(stationId));

        /// <summary>Null if the station is open, otherwise a short player-facing reason.</summary>
        public string GetStationLockReason(StationDef station)
        {
            if (station == null) return "Unknown station.";
            if (UnlockAll) return null;

            RegionDef region = station.Region;
            int needWelfare = station.RequiredWelfareLevel;
            if (needWelfare > 0)
            {
                int welfare = development != null && region != null ? development.GetRegionWelfareLevel(region) : 0;
                if (welfare < needWelfare)
                    return $"{station.DisplayName} opens at {RegionName(region)} Welfare Lv.{needWelfare} (now Lv.{welfare}).";
            }

            IReadOnlyList<QuestDef> quests = station.UnlockQuests;
            if (quests != null)
            {
                for (int i = 0; i < quests.Count; i++)
                {
                    QuestDef q = quests[i];
                    if (q == null) continue;
                    bool done = isQuestCompleted != null && isQuestCompleted(q.Id);
                    if (!done)
                        return $"{station.DisplayName} opens after the contract '{q.DisplayName}'.";
                }
            }

            return null;
        }

        /// <summary>Short tag for buttons and map pins, e.g. "Welfare 2" or "Contract". Null if open.</summary>
        public string GetStationLockTag(StationDef station)
        {
            if (station == null || UnlockAll) return null;
            if (station.RequiredWelfareLevel > 0)
            {
                int welfare = development != null && station.Region != null ? development.GetRegionWelfareLevel(station.Region) : 0;
                if (welfare < station.RequiredWelfareLevel) return $"Welfare {station.RequiredWelfareLevel}";
            }
            return IsStationUnlocked(station) ? null : "Contract";
        }

        // ---- Tracks ----

        public bool IsTrackUnlocked(TrackDef track) => GetTrackLockReason(track) == null;

        /// <summary>Null if the track is usable, otherwise a short player-facing reason.</summary>
        public string GetTrackLockReason(TrackDef track)
        {
            if (track == null) return "Unknown track.";
            if (UnlockAll) return null;

            string a = GetStationLockReason(track.StationA);
            if (a != null) return a;
            string b = GetStationLockReason(track.StationB);
            if (b != null) return b;

            if (track.RequiredRailLevel > 0)
            {
                RegionDef region = RegionOf(track);
                int rail = GetRailLevel(region);
                if (rail < track.RequiredRailLevel)
                    return $"The {track.StationA.DisplayName} – {track.StationB.DisplayName} line needs Rail Lv.{track.RequiredRailLevel} " +
                           $"(now Lv.{rail}). Raise {RegionName(region)} Welfare.";
            }

            return null;
        }

        // ---- Locomotives ----

        /// <summary>Null if the locomotive may run in the region, otherwise why not.</summary>
        public string GetLocomotiveLockReason(LocomotiveDef loco, RegionDef region)
        {
            if (loco == null || region == null) return null;

            if (!loco.CanOperateIn(region.Biome))
                return $"{loco.DisplayName} isn't built for {region.Biome} regions like {region.DisplayName}.";

            int rail = GetRailLevel(region);
            if (rail < loco.RequiredRailLevel)
                return $"{loco.DisplayName} needs Rail Lv.{loco.RequiredRailLevel} in {region.DisplayName} (now Lv.{rail}). " +
                       "Deliver more cargo there to raise Welfare.";

            return null;
        }

        // ---- Routes ----

        /// <summary>Checks every stop, leg and the locomotive against the unlock rules.</summary>
        public bool ValidateRouteAccess(RouteData route, LocomotiveDef loco, out string reason)
        {
            reason = null;
            if (route == null) return true;

            HashSet<RegionDef> regions = new HashSet<RegionDef>();
            for (int i = 0; i < route.stops.Count; i++)
            {
                StationDef station = network.GetStation(route.stops[i]);
                reason = GetStationLockReason(station);
                if (reason != null) return false;
                if (station.Region != null) regions.Add(station.Region);

                if (i > 0)
                {
                    reason = GetTrackLockReason(network.FindTrack(route.stops[i - 1], route.stops[i]));
                    if (reason != null) return false;
                }
            }

            if (route.mode == RouteMode.Loop && route.stops.Count >= 3)
            {
                reason = GetTrackLockReason(network.FindTrack(route.stops[route.stops.Count - 1], route.stops[0]));
                if (reason != null) return false;
            }

            foreach (RegionDef region in regions)
            {
                reason = GetLocomotiveLockReason(loco, region);
                if (reason != null) return false;
            }

            return true;
        }

        // ---- Next unlock hint ----

        /// <summary>The locked station with the lowest Welfare requirement in a region, for "next unlock" hints.</summary>
        public StationDef GetNextWelfareUnlock(RegionDef region)
        {
            StationDef best = null;
            foreach (StationDef s in network.Stations)
            {
                if (s.Region != region || IsStationUnlocked(s) || s.RequiredWelfareLevel <= 0) continue;
                if (best == null || s.RequiredWelfareLevel < best.RequiredWelfareLevel) best = s;
            }
            return best;
        }

        // ---- Change detection ----

        private void OnWelfareChanged(RegionWelfareChanged _) => AnnounceNewUnlocks();
        private void OnQuestCompleted(QuestCompleted _) => AnnounceNewUnlocks();

        /// <summary>Publishes StationUnlocked / TrackUnlocked for anything that opened since the last check.</summary>
        public void AnnounceNewUnlocks()
        {
            foreach (StationDef s in network.Stations)
            {
                if (knownOpenStations.Contains(s.Id) || !IsStationUnlocked(s)) continue;
                knownOpenStations.Add(s.Id);
                EventBus.Publish(new StationUnlocked(s.Id));
            }
            foreach (TrackDef t in network.Tracks)
            {
                if (knownOpenTracks.Contains(t.Id) || !IsTrackUnlocked(t)) continue;
                knownOpenTracks.Add(t.Id);
                EventBus.Publish(new TrackUnlocked(t.Id));
            }
        }

        private int GetRailLevel(RegionDef region) =>
            development != null && region != null ? development.GetRegionRailLevel(region) : 0;

        private static RegionDef RegionOf(TrackDef track) =>
            track.StationA != null ? track.StationA.Region : (track.StationB != null ? track.StationB.Region : null);

        private static string RegionName(RegionDef region) => region != null ? region.DisplayName : "the region";
    }
}
