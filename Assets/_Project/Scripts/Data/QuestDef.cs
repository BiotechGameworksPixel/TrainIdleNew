using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    [Serializable]
    public struct QuestObjective
    {
        public ObjectiveType type;
        public ResourceDef resource;
        public long amount;
    }

    [CreateAssetMenu(menuName = "TrainIdle/Quest", fileName = "Quest_")]
    public class QuestDef : GameDefinition
    {
        [Header("Progression & Objectives")]
        [Tooltip("Quests that must be claimed before this contract becomes active.")]
        [SerializeField] private List<QuestDef> prerequisites = new List<QuestDef>();
        [Tooltip("All objectives required to complete and claim this quest.")]
        [SerializeField] private List<QuestObjective> objectives = new List<QuestObjective>();
        [Tooltip("If true, claiming this quest spends any GatherResource objective amounts from Universal Storage.")]
        [SerializeField] private bool consumeGatheredResourcesOnClaim;

        [Header("Rewards")]
        [Tooltip("Cash paid into the player's Wallet when claimed.")]
        [SerializeField] private double rewardMoney;
        [Tooltip("Conductor/Manager XP awarded when claimed.")]
        [SerializeField, Min(0)] private int rewardXp;
        [Tooltip("Resources deposited directly into Universal Storage when claimed.")]
        [SerializeField] private List<ResourceAmount> rewardResources = new List<ResourceAmount>();

        public IReadOnlyList<QuestDef> Prerequisites => prerequisites;
        public IReadOnlyList<QuestObjective> Objectives => objectives;
        public bool ConsumeGatheredResourcesOnClaim => consumeGatheredResourcesOnClaim;
        public double RewardMoney => rewardMoney;
        public int RewardXp => rewardXp;
        public IReadOnlyList<ResourceAmount> RewardResources => rewardResources;
    }
}
