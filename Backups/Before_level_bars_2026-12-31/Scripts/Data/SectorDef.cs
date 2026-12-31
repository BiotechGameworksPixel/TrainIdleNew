using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>
    /// A sector: a few neighbouring towns inside a region that lean towards one way of playing (freight, commuters, tourists,
    /// fine goods). Some of its towns want something else on purpose, so a good line crosses sectors.
    /// Which towns belong to it: StationDef ▸ Sector. Names and borders on the map: Map Maker (names, lines).
    /// </summary>
    [CreateAssetMenu(menuName = "TrainIdle/Sector", fileName = "Sector_")]
    public sealed class SectorDef : GameDefinition
    {
        [Tooltip("Region this sector is part of.")]
        [SerializeField] private RegionDef region;
        [Tooltip("Build path most of its towns suit (freight, city, tour, valley). Only a label: the towns decide the pay.")]
        [SerializeField] private string leansTo;
        [Tooltip("Open in a new game. The others are opened for money (GameBalance ▸ Sector Prices).")]
        [SerializeField] private bool openAtStart;

        public RegionDef Region => region;
        public string LeansTo => leansTo;
        public bool OpenAtStart => openAtStart;
    }
}
