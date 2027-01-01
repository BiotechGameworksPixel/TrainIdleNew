using System;
using System.Collections.Generic;
using TrainIdle.Data;

namespace TrainIdle.Game
{
    /// <summary>A standing order of a town as the player sees it.</summary>
    public readonly struct TownOrder
    {
        public readonly TownServiceInfo Info;
        /// <summary>Extra pay for a load that provides it completely (0.2 = +20%).</summary>
        public readonly float Bonus;
        /// <summary>Town level from which it counts (0 = already does).</summary>
        public readonly int FromLevel;
        public TownOrder(TownServiceInfo info, float bonus, int fromLevel) { Info = info; Bonus = bonus; FromLevel = fromLevel; }
        public bool Open => FromLevel <= 0;
    }

    /// <summary>Standing orders: towns pay more for the services they ask for (GameBalance ▸ Town Services, StationDef ▸ Services).</summary>
    public sealed partial class FleetManager
    {
        /// <summary>What this town asks for now, and what it will ask for once it has grown.</summary>
        public List<TownOrder> GetTownOrders(StationDef town)
        {
            List<TownOrder> list = new List<TownOrder>();
            TownServicesDef def = balance != null ? balance.townServices : null;
            if (town == null || def == null) return list;
            int level = development != null ? development.GetStationLevel(town) : 0;
            for (int i = 0; i < town.Services.Count; i++)
            {
                TownServiceInfo info = def.Find(town.Services[i]);
                if (info == null) continue;
                bool open = i == 0 || level >= def.secondServiceLevel;
                list.Add(new TownOrder(info, def.BonusAt(info, open ? level : def.secondServiceLevel), open ? 0 : def.secondServiceLevel));
            }
            return list;
        }

        /// <summary>1 + what the town adds to this train's fares (or freight money) for the services it asks for.</summary>
        public double ServiceFactor(TrainStats stats, StationDef town, float legLength, bool passengers, double townFreight = 0d)
        {
            TownServicesDef def = balance != null ? balance.townServices : null;
            if (town == null || def == null || town.Services.Count == 0) return 1d;
            int level = development != null ? development.GetStationLevel(town) : 0;
            double extra = 0d;
            for (int i = 0; i < town.Services.Count; i++)
            {
                if (i > 0 && level < def.secondServiceLevel) break;
                TownServiceInfo info = def.Find(town.Services[i]);
                if (info == null || info.passengers != passengers || (passengers && legLength < info.minLegLength)) continue;
                double part = def.BonusAt(info, level) * info.TripFactor(legLength) * stats.ServiceShare(info);
                // Special freight: a town has orders for about one such train; more of them share the bonus.
                extra += info.longTripFactor > 1f ? part / Math.Max(1d, townFreight / Math.Max(0.1d, def.specialOrders)) : part;
            }
            return 1d + extra * Math.Max(0f, stats.ServicePay);
        }

        /// <summary>Stats that weren't calculated from a train (tests, default) have no pay factor: they count as 1.</summary>
        private static double PayFactor(float factor) => factor > 0f ? factor : 1d;
    }
}
