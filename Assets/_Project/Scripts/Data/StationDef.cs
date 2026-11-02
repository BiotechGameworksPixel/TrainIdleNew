using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    [CreateAssetMenu(menuName = "TrainIdle/Station", fileName = "Station_")]
    public class StationDef : GameDefinition
    {
        [SerializeField] private RegionDef region;
        [SerializeField] private Vector2 mapPosition;

        [Header("Economy")]
        [Tooltip("Resources this station sells/loads onto trains.")]
        [SerializeField] private List<ResourceDef> supplies = new List<ResourceDef>();
        [Tooltip("Resources this station buys (delivery destinations).")]
        [SerializeField] private List<ResourceDef> demands = new List<ResourceDef>();

        [Header("Services")]
        [SerializeField] private bool canCraftLocomotives;
        [SerializeField, Min(0)] private int requiredWelfareToCraft;

        public RegionDef Region => region;
        public Vector2 MapPosition => mapPosition;
        public IReadOnlyList<ResourceDef> Supplies => supplies;
        public IReadOnlyList<ResourceDef> Demands => demands;
        public bool CanCraftLocomotives => canCraftLocomotives;
        public int RequiredWelfareToCraft => requiredWelfareToCraft;
    }
}
