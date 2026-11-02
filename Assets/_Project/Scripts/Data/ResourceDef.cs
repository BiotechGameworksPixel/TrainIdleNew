using UnityEngine;

namespace TrainIdle.Data
{
    [CreateAssetMenu(menuName = "TrainIdle/Resource", fileName = "Resource_")]
    public class ResourceDef : GameDefinition
    {
        [SerializeField] private ResourceCategory category;

        [Tooltip("Share of a cargo wagon's weight capacity used by one unit.")]
        [SerializeField, Min(0f)] private float weightPerUnit = 1f;

        [Tooltip("Money per delivered unit (Delivery category only).")]
        [SerializeField] private double baseValue = 1d;

        public ResourceCategory Category => category;
        public float WeightPerUnit => weightPerUnit;
        public double BaseValue => baseValue;
    }
}
