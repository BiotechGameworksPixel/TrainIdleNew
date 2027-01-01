using System;
using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;

namespace TrainIdle.Game
{
    /// <summary>
    /// Sectors opened one by one (GameBalance ▸ Sector Prices): the price depends on how many are open, not on which. The
    /// free towns of a new game stay open in every sector. In an older save a sector counts as open once a town that costs
    /// money is open in it, so nobody loses a town.
    /// </summary>
    public sealed partial class NetworkAccess
    {
        private readonly HashSet<string> openedSectors = new HashSet<string>();
        private IReadOnlyList<double> sectorPrices;
        private string sectorsNeedSlot;
        private Func<string, bool> isResearched;
        private Func<string, string> titleOf;

        /// <summary>Without this call (or without prices) every sector is open.</summary>
        public void SetSectorRules(IReadOnlyList<double> prices, string needSlot, Func<string, bool> researched, Func<string, string> title)
        {
            sectorPrices = prices;
            sectorsNeedSlot = needSlot;
            isResearched = researched;
            titleOf = title;
            ResetBaseline();
        }

        /// <summary>The player is far enough to open sectors.</summary>
        public bool SectorsAvailable => string.IsNullOrEmpty(sectorsNeedSlot) || (isResearched != null && isResearched(sectorsNeedSlot));

        public bool IsSectorOpen(SectorDef sector)
        {
            if (sector == null || UnlockAll || sectorPrices == null || sectorPrices.Count == 0) return true;
            if (sector.OpenAtStart || openedSectors.Contains(sector.Id)) return true;
            foreach (StationDef s in network.Stations)
                if (s.Sector == sector && s.OpenPrice > 0d && opened.Contains(s.Id)) return true;
            return false;
        }

        /// <summary>What the next sector costs, whichever it is.</summary>
        public BigNumber NextSectorPrice => sectorPrices == null || sectorPrices.Count == 0 ? BigNumber.Zero
            : new BigNumber(sectorPrices[Math.Min(OpenedSectorCount, sectorPrices.Count - 1)]);

        /// <summary>Open sectors besides those of a new game (0 without sector rules).</summary>
        public int OpenedSectorCount
        {
            get
            {
                if (sectorPrices == null || sectorPrices.Count == 0) return 0;
                HashSet<SectorDef> open = new HashSet<SectorDef>();
                foreach (StationDef s in network.Stations)
                    if (s.Sector != null && !s.Sector.OpenAtStart && IsSectorOpen(s.Sector)) open.Add(s.Sector);
                return open.Count;
            }
        }

        /// <summary>Closed, and only the money is missing.</summary>
        public bool CanOpenSector(SectorDef sector) => sector != null && !IsSectorOpen(sector) && SectorsAvailable;

        public bool TryOpenSector(SectorDef sector, Wallet wallet, out string reason)
        {
            reason = null;
            if (sector == null) { reason = "Unknown sector."; return false; }
            if (IsSectorOpen(sector)) { reason = $"{sector.DisplayName} is already open."; return false; }
            if (!SectorsAvailable) { reason = GetSectorLockReason(sector); return false; }
            BigNumber price = NextSectorPrice;
            if (wallet == null || !wallet.TrySpend(price)) { reason = $"{sector.DisplayName} costs ${price} to open."; return false; }
            openedSectors.Add(sector.Id);
            EventBus.Publish(new SectorOpened(sector.Id));
            AnnounceNewUnlocks();
            return true;
        }

        private string GetSectorLockReason(SectorDef sector) => SectorsAvailable
            ? $"{sector.DisplayName} is closed. Opening the sector costs ${NextSectorPrice}: click a town in it on the map."
            : $"{sector.DisplayName} can be opened after {(titleOf != null ? titleOf(sectorsNeedSlot) : sectorsNeedSlot)} is researched.";

        private bool IsBehindClosedSector(StationDef station) =>
            (station.OpenPrice > 0d || station.RequiredWelfareLevel > 0 || (station.UnlockQuests != null && station.UnlockQuests.Count > 0))
            && !IsSectorOpen(station.Sector);
    }
}
