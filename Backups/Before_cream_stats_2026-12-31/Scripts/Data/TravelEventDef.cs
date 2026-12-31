using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>
    /// Authored random trackside encounter presented while a train is travelling.
    /// Never freezes an AFK desktop-widget train: if the timer expires, Choice B resolves safely.
    /// </summary>
    [CreateAssetMenu(menuName = "TrainIdle/Travel Event", fileName = "Event_")]
    public class TravelEventDef : GameDefinition
    {
        [Header("Encounter Weight")]
        [Tooltip("Relative spawn weight when rolling a random travel event.")]
        [SerializeField, Min(0.05f)] private float selectionWeight = 1f;

        [Header("Choice A (Active Salvage / Risk)")]
        [Tooltip("Button label for Choice A.")]
        [SerializeField] private string choiceALabel = "Salvage Materials";
        [Tooltip("Optional money cost required to pick Choice A.")]
        [SerializeField, Min(0f)] private double choiceAMoneyCost;
        [Tooltip("Optional train condition [0..0.45] worn away by picking Choice A (never causes instant 0% breakdown below 5%).")]
        [SerializeField, Range(0f, 0.45f)] private float choiceAConditionCost;
        [Tooltip("Instant cash reward granted by Choice A.")]
        [SerializeField, Min(0f)] private double choiceAMoneyReward;
        [Tooltip("Items loaded into the active train's cargo hold (uses +overload buffer & delivery jettison rules).")]
        [SerializeField] private List<ResourceAmount> choiceACargoRewards = new List<ResourceAmount>();
        [Tooltip("Feedback message shown after picking Choice A.")]
        [SerializeField] private string choiceAResultText = "Loaded trackside salvage aboard!";

        [Header("Choice B (Safe Option & AFK Auto-Expiry Fallback)")]
        [Tooltip("Button label for Choice B.")]
        [SerializeField] private string choiceBLabel = "Keep Rolling";
        [Tooltip("Instant cash reward granted by Choice B.")]
        [SerializeField, Min(0f)] private double choiceBMoneyReward;
        [Tooltip("Optional items loaded into the train's cargo hold on Choice B.")]
        [SerializeField] private List<ResourceAmount> choiceBCargoRewards = new List<ResourceAmount>();
        [Tooltip("Feedback message shown after picking Choice B.")]
        [SerializeField] private string choiceBResultText = "Kept rolling safely on schedule.";

        public float SelectionWeight => selectionWeight;
        public string ChoiceALabel => string.IsNullOrEmpty(choiceALabel) ? "Option A" : choiceALabel;
        public double ChoiceAMoneyCost => choiceAMoneyCost;
        public float ChoiceAConditionCost => choiceAConditionCost;
        public double ChoiceAMoneyReward => choiceAMoneyReward;
        public IReadOnlyList<ResourceAmount> ChoiceACargoRewards => choiceACargoRewards;
        public string ChoiceAResultText => choiceAResultText;

        public string ChoiceBLabel => string.IsNullOrEmpty(choiceBLabel) ? "Option B" : choiceBLabel;
        public double ChoiceBMoneyReward => choiceBMoneyReward;
        public IReadOnlyList<ResourceAmount> ChoiceBCargoRewards => choiceBCargoRewards;
        public string ChoiceBResultText => choiceBResultText;
    }
}
