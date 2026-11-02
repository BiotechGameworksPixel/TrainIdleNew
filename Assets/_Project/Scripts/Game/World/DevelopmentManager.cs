using System;
using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    public readonly struct TownLevelChanged
    {
        public readonly string StationId;
        public readonly int NewLevel;

        public TownLevelChanged(string stationId, int newLevel)
        {
            StationId = stationId;
            NewLevel = newLevel;
        }
    }

    public readonly struct RegionWelfareChanged
    {
        public readonly string RegionId;
        public readonly int NewWelfareLevel;
        public readonly int NewRailLevel;

        public RegionWelfareChanged(string regionId, int welfareLevel, int railLevel)
        {
            RegionId = regionId;
            NewWelfareLevel = welfareLevel;
            NewRailLevel = railLevel;
        }
    }

    /// <summary>
    /// Tracks cumulative cargo deliveries to stations (Town Development) and regions (Welfare &amp; Railroad Level).
    /// Cargo wagons build up towns (boosting station payouts) and region welfare (unlocking higher rail tiers).
    /// </summary>
    public sealed class DevelopmentManager : ISaveable
    {
        private const double TownLevelGrowth = 1.45d;

        [Serializable]
        private struct CargoEntry
        {
            public string id;
            public double cargo;
        }

        [Serializable]
        private class Snapshot
        {
            public List<CargoEntry> stations = new List<CargoEntry>();
            public List<CargoEntry> regions = new List<CargoEntry>();
        }

        private readonly Dictionary<string, double> stationCargo = new Dictionary<string, double>();
        private readonly Dictionary<string, double> regionCargo = new Dictionary<string, double>();

        public string SaveKey => "development";

        public void RecordCargoDelivery(StationDef station, double cargoAmount)
        {
            if (station == null || cargoAmount <= 0d) return;

            if (!string.IsNullOrEmpty(station.Id))
            {
                int oldLevel = GetStationLevel(station);
                stationCargo.TryGetValue(station.Id, out double cur);
                stationCargo[station.Id] = cur + cargoAmount;
                int newLevel = GetStationLevel(station);
                if (newLevel > oldLevel)
                    EventBus.Publish(new TownLevelChanged(station.Id, newLevel));
            }

            RegionDef region = station.Region;
            if (region != null && !string.IsNullOrEmpty(region.Id))
            {
                int oldWelfare = GetRegionWelfareLevel(region);
                regionCargo.TryGetValue(region.Id, out double curReg);
                regionCargo[region.Id] = curReg + cargoAmount;
                int newWelfare = GetRegionWelfareLevel(region);
                if (newWelfare > oldWelfare)
                    EventBus.Publish(new RegionWelfareChanged(region.Id, newWelfare, region.RailLevelAt(newWelfare)));
            }
        }

        public double GetStationCargo(string stationId) =>
            stationId != null && stationCargo.TryGetValue(stationId, out double v) ? v : 0d;

        public double GetRegionCargo(string regionId) =>
            regionId != null && regionCargo.TryGetValue(regionId, out double v) ? v : 0d;

        /// <summary>Town development level (0..station.MaxTownLevel).</summary>
        public int GetStationLevel(StationDef station)
        {
            if (station == null) return 0;
            double delivered = GetStationCargo(station.Id);
            double threshold = station.TownCargoPerLevel;
            double cumulative = 0d;
            int level = 0;

            while (level < station.MaxTownLevel)
            {
                if (delivered < cumulative + threshold) break;
                cumulative += threshold;
                threshold *= TownLevelGrowth;
                level++;
            }
            return level;
        }

        /// <summary>Normalized [0..1] progress towards the next Town Development Level.</summary>
        public float GetStationProgress01(StationDef station)
        {
            if (station == null) return 0f;
            double delivered = GetStationCargo(station.Id);
            double threshold = station.TownCargoPerLevel;
            double cumulative = 0d;
            int level = 0;

            while (level < station.MaxTownLevel)
            {
                if (delivered < cumulative + threshold)
                    return Mathf.Clamp01((float)((delivered - cumulative) / Math.Max(1e-6, threshold)));
                cumulative += threshold;
                threshold *= TownLevelGrowth;
                level++;
            }
            return 1f;
        }

        /// <summary>Payout multiplier granted by a station's Town Development Level (1.0 at Lv.0).</summary>
        public double GetStationPayoutMultiplier(StationDef station)
        {
            if (station == null) return 1d;
            return 1d + GetStationLevel(station) * Math.Max(0f, station.TownBonusPerLevel);
        }

        public int GetRegionWelfareLevel(RegionDef region) =>
            region != null ? region.EvaluateWelfareLevel(GetRegionCargo(region.Id)) : 0;

        public int GetRegionRailLevel(RegionDef region) =>
            region != null ? region.RailLevelAt(GetRegionWelfareLevel(region)) : 0;

        public float GetRegionWelfareProgress01(RegionDef region) =>
            region != null ? region.EvaluateWelfareProgress01(GetRegionCargo(region.Id)) : 0f;

        public double GetRegionNextCargoTarget(RegionDef region)
        {
            if (region == null || region.WelfareLevels.Count == 0) return 0d;
            int level = GetRegionWelfareLevel(region);
            int idx = Mathf.Min(level, region.WelfareLevels.Count - 1);
            return region.WelfareLevels[idx].cargoRequired;
        }

        public string Capture()
        {
            Snapshot snap = new Snapshot();
            foreach (var kv in stationCargo)
                snap.stations.Add(new CargoEntry { id = kv.Key, cargo = kv.Value });
            foreach (var kv in regionCargo)
                snap.regions.Add(new CargoEntry { id = kv.Key, cargo = kv.Value });
            return JsonUtility.ToJson(snap);
        }

        public void Restore(string json)
        {
            stationCargo.Clear();
            regionCargo.Clear();
            Snapshot snap = JsonUtility.FromJson<Snapshot>(json);
            if (snap == null) return;

            if (snap.stations != null)
                foreach (CargoEntry e in snap.stations)
                    if (!string.IsNullOrEmpty(e.id)) stationCargo[e.id] = e.cargo;

            if (snap.regions != null)
                foreach (CargoEntry e in snap.regions)
                    if (!string.IsNullOrEmpty(e.id)) regionCargo[e.id] = e.cargo;
        }
    }
}
