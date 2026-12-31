using UnityEngine;

namespace TrainIdle.Data
{
    [CreateAssetMenu(menuName = "TrainIdle/Resource", fileName = "Resource_")]
    public class ResourceDef : GameDefinition
    {
        [Header("Cargo & Economy Properties")]
        [Tooltip("Delivery = station freight sold on arrival; UpgradeMaterial = salvaged/rewarded crafting & upgrade parts.")]
        [SerializeField] private ResourceCategory category;

        [Tooltip("Share of a cargo wagon's weight capacity used by one unit.")]
        [SerializeField, Min(0.01f)] private float weightPerUnit = 1f;

        [Tooltip("Money multiplier per delivered weight unit (Delivery category only).")]
        [SerializeField] private double baseValue = 1d;

        [Header("Pixel-Art Visuals")]
        [Tooltip("Color tint multiplied over this resource's Icon sprite in cargo & storage lists (White = pure pixel colors).")]
        [SerializeField] private Color iconTint = Color.white;

        [Tooltip("Colour of this resource's name and amount in the windows, wherever it shows. Has to read well on the cream boxes and on the rows. Transparent = like any other text.")]
        [SerializeField] private Color textColour = Color.clear;

        public ResourceCategory Category => category;
        public float WeightPerUnit => weightPerUnit > 0.01f ? weightPerUnit : 0.01f;
        public double BaseValue => baseValue;
        public Color IconTint => iconTint;
        public Color TextColour => textColour;
        public bool HasTextColour => textColour.a > 0f;
    }
}
