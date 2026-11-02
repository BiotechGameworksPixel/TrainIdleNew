using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>
    /// A locomotive "set": a locomotive plus its matching wagons. Upgrading hits the set's limit,
    /// then the player moves on to the next tier.
    /// </summary>
    [CreateAssetMenu(menuName = "TrainIdle/Train Set", fileName = "Set_")]
    public class TrainSetDef : GameDefinition
    {
        [SerializeField, Min(1)] private int tier = 1;

        [Tooltip("Upgrade level cap shared by this set's locomotive and wagons.")]
        [SerializeField, Min(1)] private int upgradeLimit = 10;

        public int Tier => tier;
        public int UpgradeLimit => upgradeLimit;
    }
}
