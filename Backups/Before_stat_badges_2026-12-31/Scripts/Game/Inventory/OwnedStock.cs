using System;
using System.Collections.Generic;
using TrainIdle.Data;

namespace TrainIdle.Game
{
    public enum StockFilter { All, Locomotives, Passenger, Cargo, Special }

    public enum StockSort { Train, Tier, Level, Name }

    /// <summary>One locomotive or wagon the player owns, and the train it is on.</summary>
    public readonly struct StockItem
    {
        public readonly TrainState Train;
        /// <summary>Position of the train in the list of lines.</summary>
        public readonly int Line;
        /// <summary>Position in the train's wagons, -1 for the locomotive.</summary>
        public readonly int WagonIndex;
        public readonly LocomotiveDef Locomotive;
        public readonly WagonDef Wagon;
        public readonly int Level;

        public StockItem(TrainState train, int line, int wagonIndex, LocomotiveDef locomotive, WagonDef wagon, int level)
        {
            Train = train; Line = line; WagonIndex = wagonIndex; Locomotive = locomotive; Wagon = wagon; Level = level;
        }

        public bool IsLocomotive => Locomotive != null;
        public string Name => IsLocomotive ? Locomotive.DisplayName : Wagon.DisplayName;
        public TrainSetDef Set => IsLocomotive ? Locomotive.Set : Wagon.Set;
        public int Tier => Set != null ? Set.Tier : 0;
    }

    /// <summary>The locomotives and wagons of all train lines in one list, for the Inventory's first tab.</summary>
    public static class OwnedStock
    {
        public static List<StockItem> Collect(FleetManager fleet)
        {
            List<StockItem> items = new List<StockItem>();
            for (int line = 0; line < fleet.Trains.Count; line++)
            {
                TrainState train = fleet.Trains[line];
                LocomotiveDef loco = fleet.GetLocomotive(train);
                if (loco != null) items.Add(new StockItem(train, line, -1, loco, null, train.locomotiveLevel));
                List<WagonDef> defs = fleet.GetWagonDefs(train);
                for (int i = 0; i < train.wagons.Count; i++)
                    if (i < defs.Count && defs[i] != null) items.Add(new StockItem(train, line, i, null, defs[i], train.wagons[i].level));
            }
            return items;
        }

        public static bool Matches(StockItem item, StockFilter filter)
        {
            switch (filter)
            {
                case StockFilter.Locomotives: return item.IsLocomotive;
                case StockFilter.Passenger: return !item.IsLocomotive && item.Wagon.Category == WagonCategory.Passenger;
                case StockFilter.Cargo: return !item.IsLocomotive && item.Wagon.Category == WagonCategory.Cargo;
                case StockFilter.Special: return !item.IsLocomotive && item.Wagon.Category == WagonCategory.Special;
                default: return true;
            }
        }

        public static int Count(List<StockItem> items, StockFilter filter)
        {
            int n = 0;
            foreach (StockItem item in items) if (Matches(item, filter)) n++;
            return n;
        }

        /// <summary>The items that pass the filter, in order. Equal ones stay in the order of the trains.</summary>
        public static List<StockItem> Pick(List<StockItem> items, StockFilter filter, StockSort sort, bool descending)
        {
            List<StockItem> list = items.FindAll(i => Matches(i, filter));
            list.Sort((a, b) =>
            {
                int c;
                switch (sort)
                {
                    case StockSort.Tier: c = a.Tier.CompareTo(b.Tier); break;
                    case StockSort.Level: c = a.Level.CompareTo(b.Level); break;
                    case StockSort.Name: c = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); break;
                    default: c = a.Line.CompareTo(b.Line); break;
                }
                if (c != 0) return descending ? -c : c;
                c = a.Line.CompareTo(b.Line);
                return c != 0 ? c : a.WagonIndex.CompareTo(b.WagonIndex);
            });
            return list;
        }
    }
}
