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

        [Tooltip("Only for models that have no tech tree slot: open from the start? Models in a tech tree unlock by research.")]
        [SerializeField] private bool unlockedAtStart = true;

        public int Tier => tier;
        public int UpgradeLimit => upgradeLimit;
        public bool UnlockedAtStart => unlockedAtStart;
    }
}
