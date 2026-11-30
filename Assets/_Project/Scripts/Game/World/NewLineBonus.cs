using System;
using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>
    /// Temporary payout boost for newly opened stations, so expanding the network pays off right away.
    /// When a station opens, deliveries arriving there pay +<see cref="GameBalance.newLineBonusPeak"/>
    /// (e.g. +100%), fading linearly to +0% over <see cref="GameBalance.newLineBonusSeconds"/> of game time
    /// (live and offline). Saved so the fade continues across sessions.
    /// </summary>
    public sealed class NewLineBonus : ISimulated, ISaveable, IDisposable
    {
        [Serializable]
        private struct Entry
        {
            public string stationId;
            public double remainingSeconds;
        }

        [Serializable]
        private class Snapshot
        {
            public List<Entry> entries = new List<Entry>();
        }

        private readonly GameBalance balance;
        private readonly Dictionary<string, double> remaining = new Dictionary<string, double>();
        private bool subscribed;

        public NewLineBonus(GameBalance balance)
        {
            this.balance = balance;
            EventBus.Subscribe<StationUnlocked>(OnStationUnlocked);
            subscribed = true;
        }

        public string SaveKey => "newLineBonus";

        public double DurationSeconds => balance != null ? Math.Max(1d, balance.newLineBonusSeconds) : 3d * 3600d;
        public double Peak => balance != null ? Math.Max(0d, balance.newLineBonusPeak) : 1d;

        public void Dispose()
        {
            if (!subscribed) return;
            subscribed = false;
            EventBus.Unsubscribe<StationUnlocked>(OnStationUnlocked);
        }

        private void OnStationUnlocked(StationUnlocked e) => Start(e.StationId);

        /// <summary>Starts (or restarts) the full bonus for a station.</summary>
        public void Start(string stationId)
        {
            if (string.IsNullOrEmpty(stationId) || Peak <= 0d) return;
            remaining[stationId] = DurationSeconds;
        }

        /// <summary>1 + current bonus for deliveries to this station (1 = no bonus).</summary>
        public double GetPayoutMultiplier(string stationId) => 1d + GetBonus(stationId);

        /// <summary>Current extra payout, 0..Peak (1.0 = +100%).</summary>
        public double GetBonus(string stationId)
        {
            if (stationId == null || !remaining.TryGetValue(stationId, out double left) || left <= 0d) return 0d;
            return Peak * Math.Clamp(left / DurationSeconds, 0d, 1d);
        }

        public double GetRemainingSeconds(string stationId) =>
            stationId != null && remaining.TryGetValue(stationId, out double left) ? Math.Max(0d, left) : 0d;

        public IEnumerable<string> ActiveStations
        {
            get
            {
                foreach (var kv in remaining)
                    if (kv.Value > 0d) yield return kv.Key;
            }
        }

        public void Simulate(double deltaSeconds)
        {
            if (deltaSeconds <= 0d || remaining.Count == 0) return;
            List<string> keys = new List<string>(remaining.Keys);
            foreach (string k in keys)
            {
                double left = remaining[k] - deltaSeconds;
                if (left <= 0d) remaining.Remove(k);
                else remaining[k] = left;
            }
        }

        public string Capture()
        {
            Snapshot snap = new Snapshot();
            foreach (var kv in remaining)
                snap.entries.Add(new Entry { stationId = kv.Key, remainingSeconds = kv.Value });
            return JsonUtility.ToJson(snap);
        }

        public void Restore(string json)
        {
            remaining.Clear();
            Snapshot snap = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Snapshot>(json);
            if (snap?.entries == null) return;
            foreach (Entry e in snap.entries)
                if (!string.IsNullOrEmpty(e.stationId) && e.remainingSeconds > 0d)
                    remaining[e.stationId] = Math.Min(e.remainingSeconds, DurationSeconds);
        }
    }
}
