using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    [CreateAssetMenu(menuName = "TrainIdle/Locomotive", fileName = "Loco_")]
    public class LocomotiveDef : GameDefinition
    {
        [SerializeField] private TrainSetDef set;
        [SerializeField] private LocomotiveRole role;

        [Header("Performance")]
        [SerializeField, Min(0f)] private float baseSpeed = 1f;
        [SerializeField, Min(0f)] private float acceleration = 1f;
        [SerializeField, Min(1)] private int wagonSlots = 3;

        [Header("Requirements")]
        [SerializeField, Min(0)] private int requiredRailLevel;
        [SerializeField] private Biome supportedBiomes = Biome.Temperate;

        [Header("Crafting & Upgrades")]
        [SerializeField] private double craftMoney;
        [SerializeField] private List<ResourceAmount> craftMaterials = new List<ResourceAmount>();
        [Tooltip("Welfare level a station's region needs before this can be crafted there.")]
        [SerializeField, Min(0)] private int craftMinWelfare;
        [SerializeField] private UpgradeCostCurve upgradeCost = new UpgradeCostCurve();

        [Header("Maintenance & Effects")]
        [SerializeField, Min(0f)] private float maintenanceRate = 1f;
        [SerializeField] private List<StatModifier> modifiers = new List<StatModifier>();

        public TrainSetDef Set => set;
        public LocomotiveRole Role => role;
        public float BaseSpeed => baseSpeed;
        public float Acceleration => acceleration;
        public int WagonSlots => wagonSlots;
        public int RequiredRailLevel => requiredRailLevel;
        public Biome SupportedBiomes => supportedBiomes;
        public double CraftMoney => craftMoney;
        public IReadOnlyList<ResourceAmount> CraftMaterials => craftMaterials;
        public int CraftMinWelfare => craftMinWelfare;
        public UpgradeCostCurve UpgradeCost => upgradeCost;
        public float MaintenanceRate => maintenanceRate;
        public IReadOnlyList<StatModifier> Modifiers => modifiers;

        /// <summary>True if this locomotive can run in a region of the given biome.</summary>
        public bool CanOperateIn(Biome biome) => (supportedBiomes & biome) != 0;
    }
}
