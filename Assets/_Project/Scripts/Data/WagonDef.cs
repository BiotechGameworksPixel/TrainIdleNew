using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    [CreateAssetMenu(menuName = "TrainIdle/Wagon", fileName = "Wagon_")]
    public class WagonDef : GameDefinition
    {
        [SerializeField] private TrainSetDef set;
        [SerializeField] private WagonCategory category;
        [SerializeField] private WagonKind kind;

        [Header("Capacity")]
        [Tooltip("Passengers for passenger wagons, weight capacity for cargo wagons.")]
        [SerializeField, Min(0f)] private float capacity = 10f;
        [SerializeField, Min(0f)] private float comfort = 1f;
        [Tooltip("Small passive income from cargo, independent of deliveries.")]
        [SerializeField] private double passiveIncome;

        [Header("Requirements")]
        [SerializeField, Min(0)] private int requiredRailLevel;

        [Header("Crafting & Upgrades")]
        [SerializeField] private double craftMoney;
        [SerializeField] private List<ResourceAmount> craftMaterials = new List<ResourceAmount>();
        [SerializeField] private UpgradeCostCurve upgradeCost = new UpgradeCostCurve();

        [Header("Effects")]
        [SerializeField] private List<StatModifier> modifiers = new List<StatModifier>();

        public TrainSetDef Set => set;
        public WagonCategory Category => category;
        public WagonKind Kind => kind;
        public float Capacity => capacity;
        public float Comfort => comfort;
        public double PassiveIncome => passiveIncome;
        public int RequiredRailLevel => requiredRailLevel;
        public double CraftMoney => craftMoney;
        public IReadOnlyList<ResourceAmount> CraftMaterials => craftMaterials;
        public UpgradeCostCurve UpgradeCost => upgradeCost;
        public IReadOnlyList<StatModifier> Modifiers => modifiers;
    }
}
