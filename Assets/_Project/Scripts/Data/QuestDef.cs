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
        [SerializeField] private List<QuestDef> prerequisites = new List<QuestDef>();
        [SerializeField] private List<QuestObjective> objectives = new List<QuestObjective>();

        [Header("Rewards")]
        [SerializeField] private double rewardMoney;
        [SerializeField, Min(0)] private int rewardXp;
        [SerializeField] private List<ResourceAmount> rewardResources = new List<ResourceAmount>();

        public IReadOnlyList<QuestDef> Prerequisites => prerequisites;
        public IReadOnlyList<QuestObjective> Objectives => objectives;
        public double RewardMoney => rewardMoney;
        public int RewardXp => rewardXp;
        public IReadOnlyList<ResourceAmount> RewardResources => rewardResources;
    }
}
