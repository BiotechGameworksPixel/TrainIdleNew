using System;
using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;

namespace TrainIdle.Game
{
    /// <summary>How much your lines bring to a town, in traffic points (GameBalance ▸ Busy towns).</summary>
    public struct TownTraffic
    {
        public double Passengers;
        public double Freight;
    }

    /// <summary>
    /// Busy towns: every line brings the same number of traffic points, split into passengers and freight by its wagons and
    /// over its stops by how often it calls there. A town takes some of each at full pay; above that everybody arriving there
    /// is paid less. Nothing waits or queues, and it only depends on which lines exist, so it is the same live and offline.
    /// </summary>
    public sealed partial class FleetManager
    {
        /// <summary>
        /// Traffic of every town. With <paramref name="train"/> (a real train or a sketch of one) that line counts as it would
        /// be: on <paramref name="line"/>, or on its own line without one.
        /// </summary>
        public Dictionary<string, TownTraffic> GetTraffic(TrainState train = null, RouteData line = null)
        {
            Dictionary<string, TownTraffic> traffic = new Dictionary<string, TownTraffic>();
            int self = train == null ? 0 : train.sketchOf != 0 ? train.sketchOf : train.id;
            foreach (TrainState t in trains)
                if (train == null || t.id != self) AddTraffic(traffic, t, LineOf(t));
            if (train != null) AddTraffic(traffic, train, line ?? LineOf(train));
            return traffic;
        }

        /// <summary>Traffic of one town with all lines as they are now.</summary>
        public TownTraffic GetTownTraffic(string stationId) =>
            stationId != null && GetTraffic().TryGetValue(stationId, out TownTraffic t) ? t : default;

        /// <summary>The share of the full pay a town still gives at this much traffic (1 = everything, 0.8 = 20% less).</summary>
        public double GetBusyPay(double points)
        {
            if (balance == null) return 1d;
            double extra = points - Math.Max(0f, balance.townFreeTraffic);
            return extra <= 1e-9 ? 1d : 1d / (1d + Math.Max(0f, balance.busyTownPenalty) * extra);
        }

        /// <summary>What your other lines gain (or lose, below zero) per minute when this train runs on another line.</summary>
        public double EstimateOtherLinesChange(TrainState train, RouteData line)
        {
            if (train == null || balance == null || balance.busyTownPenalty <= 0f) return 0d;
            Dictionary<string, TownTraffic> now = GetTraffic(), then = GetTraffic(train, line);
            int self = train.sketchOf != 0 ? train.sketchOf : train.id;
            double change = 0d;
            foreach (TrainState t in trains)
                if (t.id != self) change += EstimateLine(t, null, then).IncomePerMinute.ToDouble() - EstimateLine(t, null, now).IncomePerMinute.ToDouble();
            return change;
        }

        private void AddTraffic(Dictionary<string, TownTraffic> traffic, TrainState train, RouteData line)
        {
            if (balance == null || line == null || line.stops.Count < 2) return;
            int passenger = 0, cargo = 0;
            foreach (WagonState w in train.wagons)
            {
                if (definitions == null || string.IsNullOrEmpty(w.defId) || !definitions.TryGet(w.defId, out WagonDef def)) continue;
                if (def.Category == WagonCategory.Passenger) passenger++;
                else if (def.Category == WagonCategory.Cargo) cargo++;
            }
            if (passenger + cargo == 0) return;

            // Arrivals in one round: a loop calls once at every stop, there and back twice at the ones in between.
            // Towns the train passes through get nothing.
            int count = line.stops.Count, calls = line.StopCount;
            if (calls < 2) return;
            bool loop = line.mode == RouteMode.Loop;
            double perArrival = Math.Max(0f, balance.trafficPerLine) / (loop ? calls : 2 * (calls - 1));
            double share = (double)passenger / (passenger + cargo);
            for (int i = 0; i < count; i++)
            {
                if (line.Passes(i)) continue;
                double points = perArrival * (loop || i == 0 || i == count - 1 ? 1 : 2);
                traffic.TryGetValue(line.stops[i], out TownTraffic t);
                t.Passengers += points * share;
                t.Freight += points * (1d - share);
                traffic[line.stops[i]] = t;
            }
        }
    }
}
