using System;
using System.Collections.Generic;
using TrainIdle.Data;

namespace TrainIdle.Game
{
    public enum StockFilter { All, Locomotives, Passenger, Cargo, Special }

    public enum StockSort { Tier, Level, Name }

    /// <summary>One locomotive or wagon the player owns that is on no train.</summary>
    public readonly struct StockItem
    {
        public readonly SpareLocomotive SpareLocomotive;
        public readonly WagonState SpareWagon;
        public readonly LocomotiveDef Locomotive;
        public readonly WagonDef Wagon;
        /// <summary>Position in the list before sorting: equal ones stay in this order.</summary>
        public readonly int Index;

        public StockItem(SpareLocomotive spare, LocomotiveDef model, int index)
        {
            SpareLocomotive = spare; Locomotive = model; SpareWagon = null; Wagon = null; Index = index;
        }

        public StockItem(WagonState spare, WagonDef model, int index)
        {
            SpareWagon = spare; Wagon = model; SpareLocomotive = null; Locomotive = null; Index = index;
        }

        public bool IsLocomotive => Locomotive != null;
        public int Level => IsLocomotive ? SpareLocomotive.level : SpareWagon.level;
        public string Name => IsLocomotive ? Locomotive.DisplayName : Wagon.DisplayName;
        public TrainSetDef Set => IsLocomotive ? Locomotive.Set : Wagon.Set;
        public int Tier => Set != null ? Set.Tier : 0;
    }

    /// <summary>The spare locomotives and wagons in one list, for the Inventory's first tab. What is on a train isn't in it.</summary>
    public static class OwnedStock
    {
        public static List<StockItem> Collect(FleetManager fleet)
        {
            List<StockItem> items = new List<StockItem>();
            foreach (SpareLocomotive s in fleet.SpareLocomotives)
                if (fleet.GetLocomotive(s) is LocomotiveDef loco) items.Add(new StockItem(s, loco, items.Count));
            foreach (WagonState w in fleet.SpareWagons)
                if (fleet.GetWagon(w) is WagonDef wagon) items.Add(new StockItem(w, wagon, items.Count));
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

        /// <summary>The items that pass the filter, in order.</summary>
        public static List<StockItem> Pick(List<StockItem> items, StockFilter filter, StockSort sort, bool descending)
        {
            List<StockItem> list = items.FindAll(i => Matches(i, filter));
            list.Sort((a, b) =>
            {
                int c;
                switch (sort)
                {
                    case StockSort.Level: c = a.Level.CompareTo(b.Level); break;
                    case StockSort.Name: c = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); break;
                    default: c = a.Tier.CompareTo(b.Tier); break;
                }
                if (c != 0) return descending ? -c : c;
                return a.Index.CompareTo(b.Index);
            });
            return list;
        }
    }
}
