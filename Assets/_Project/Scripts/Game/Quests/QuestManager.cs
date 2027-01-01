using System;
using System.Collections.Generic;
using System.Text;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    public readonly struct QuestsChanged { }

    public readonly struct QuestCompleted
    {
        public readonly string QuestId;
        public QuestCompleted(string questId) { QuestId = questId; }
    }

    /// <summary>
    /// Tracks active and completed contracts (<see cref="QuestDef"/>), prerequisite chains,
    /// DeliverResource / GatherResource / TransportPassengers / UpgradeAnyTrain / ReachWelfareLevel objectives,
    /// and distributes money + Universal Storage resource rewards when claimed.
    /// </summary>
    public sealed class QuestManager : ISaveable, IDisposable
    {
        [Serializable]
        private class QuestProgressEntry
        {
            public string questId;
            public List<long> objectiveCounts = new List<long>();
        }

        [Serializable]
        private class Snapshot
        {
            public int claimedConductorXp;
            public List<string> completedQuestIds = new List<string>();
            public List<QuestProgressEntry> progress = new List<QuestProgressEntry>();
        }

        private readonly DefinitionDatabase definitions;
        private readonly Wallet wallet;
        private readonly InventoryManager inventory;
        private readonly DevelopmentManager development;
        private readonly FleetManager fleet;

        private readonly HashSet<string> completedIds = new HashSet<string>();
        private readonly Dictionary<string, List<long>> objectiveProgress = new Dictionary<string, List<long>>();
        private int claimedConductorXp;
        private bool subscribed;

        public QuestManager(
            DefinitionDatabase definitions,
            Wallet wallet,
            InventoryManager inventory,
            DevelopmentManager development,
            FleetManager fleet)
        {
            this.definitions = definitions;
            this.wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            this.inventory = inventory;
            this.development = development;
            this.fleet = fleet;

            SubscribeEvents();
        }

        private Func<int> managerLevel;

        /// <summary>Backs ReachManagerLevel objectives (set by GameContext).</summary>
        public void SetManagerLevelLookup(Func<int> level) => managerLevel = level;

        private Func<int> locomotiveTier, buildRanks, openSectors;

        /// <summary>Backs ResearchLocomotiveTier, TakeBuildRanks and OpenSectors objectives (set by GameContext).</summary>
        public void SetPlanLookups(Func<int> bestLocomotiveTier, Func<int> ranksTaken, Func<int> sectorsOpened)
        {
            locomotiveTier = bestLocomotiveTier;
            buildRanks = ranksTaken;
            openSectors = sectorsOpened;
        }

        public string SaveKey => "quests";
        public int ClaimedConductorXp => claimedConductorXp;
        public IReadOnlyCollection<string> CompletedQuestIds => completedIds;

        private void SubscribeEvents()
        {
            if (subscribed) return;
            subscribed = true;
            EventBus.Subscribe<ResourceDelivered>(OnResourceDelivered);
            EventBus.Subscribe<PassengersTransported>(OnPassengersTransported);
            EventBus.Subscribe<TrainPartUpgraded>(OnTrainPartUpgraded);
            EventBus.Subscribe<ResourceObtained>(OnResourceObtained);
            EventBus.Subscribe<RegionWelfareChanged>(OnWelfareChanged);
            EventBus.Subscribe<InventoryChanged>(OnInventoryChanged);
            EventBus.Subscribe<ResearchChanged>(OnResearchChanged);
            EventBus.Subscribe<SectorOpened>(OnSectorOpened);
        }

        public void Dispose()
        {
            if (!subscribed) return;
            subscribed = false;
            EventBus.Unsubscribe<ResourceDelivered>(OnResourceDelivered);
            EventBus.Unsubscribe<PassengersTransported>(OnPassengersTransported);
            EventBus.Unsubscribe<TrainPartUpgraded>(OnTrainPartUpgraded);
            EventBus.Unsubscribe<ResourceObtained>(OnResourceObtained);
            EventBus.Unsubscribe<RegionWelfareChanged>(OnWelfareChanged);
            EventBus.Unsubscribe<InventoryChanged>(OnInventoryChanged);
            EventBus.Unsubscribe<ResearchChanged>(OnResearchChanged);
            EventBus.Unsubscribe<SectorOpened>(OnSectorOpened);
        }

        public List<QuestDef> GetAllQuests()
        {
            List<QuestDef> list = new List<QuestDef>();
            if (definitions == null) return list;
            foreach (QuestDef q in definitions.All<QuestDef>())
                if (q != null) list.Add(q);
            return list;
        }

        public List<QuestDef> GetActiveAndClaimableQuests()
        {
            List<QuestDef> all = GetAllQuests();
            List<QuestDef> result = new List<QuestDef>();

            for (int i = 0; i < all.Count; i++)
            {
                QuestDef q = all[i];
                if (!IsCompleted(q) && IsUnlocked(q))
                    result.Add(q);
            }

            result.Sort((a, b) =>
            {
                bool ca = CanClaim(a);
                bool cb = CanClaim(b);
                if (ca != cb) return ca ? -1 : 1;
                return string.CompareOrdinal(a.Id, b.Id);
            });
            return result;
        }

        public bool IsCompleted(QuestDef quest) =>
            quest != null && !string.IsNullOrEmpty(quest.Id) && completedIds.Contains(quest.Id);

        public bool IsCompleted(string questId) =>
            !string.IsNullOrEmpty(questId) && completedIds.Contains(questId);

        public bool IsUnlocked(QuestDef quest)
        {
            if (quest == null) return false;
            if (quest.Prerequisites == null || quest.Prerequisites.Count == 0) return true;

            for (int i = 0; i < quest.Prerequisites.Count; i++)
            {
                QuestDef pre = quest.Prerequisites[i];
                if (pre != null && !IsCompleted(pre))
                    return false;
            }
            return true;
        }

        public long GetObjectiveProgress(QuestDef quest, int objectiveIndex)
        {
            if (quest == null || objectiveIndex < 0 || objectiveIndex >= quest.Objectives.Count) return 0L;
            QuestObjective obj = quest.Objectives[objectiveIndex];
            long target = Math.Max(1L, obj.amount);

            if (IsCompleted(quest)) return target;

            long recorded = GetRecordedCount(quest, objectiveIndex);

            switch (obj.type)
            {
                case ObjectiveType.GatherResource:
                    if (obj.resource == null) return Math.Min(target, recorded);
                    if (quest.ConsumeGatheredResourcesOnClaim)
                    {
                        long inUniversal = inventory != null ? inventory.GetAmount(obj.resource.Id) : 0L;
                        return Math.Min(target, inUniversal);
                    }
                    long heldNow = GetTotalHeldEverywhere(obj.resource.Id);
                    return Math.Min(target, Math.Max(recorded, heldNow));

                case ObjectiveType.ReachWelfareLevel:
                    return Math.Min(target, Math.Max(recorded, GetHighestRegionWelfareLevel()));

                case ObjectiveType.UpgradeAnyTrain:
                    return Math.Min(target, Math.Max(recorded, GetTotalFleetUpgrades()));

                case ObjectiveType.ReachManagerLevel:
                    return Math.Min(target, Math.Max(recorded, managerLevel != null ? managerLevel() : 0));

                case ObjectiveType.CraftLocomotive:
                    // Every crafted locomotive is its own train line beyond the starter train.
                    return Math.Min(target, Math.Max(recorded, fleet != null ? Math.Max(0, fleet.Trains.Count - 1) : 0));

                case ObjectiveType.ResearchLocomotiveTier:
                    return Math.Min(target, Math.Max(recorded, locomotiveTier != null ? locomotiveTier() : 0));

                case ObjectiveType.TakeBuildRanks:
                    return Math.Min(target, Math.Max(recorded, buildRanks != null ? buildRanks() : 0));

                case ObjectiveType.OpenSectors:
                    return Math.Min(target, Math.Max(recorded, openSectors != null ? openSectors() : 0));

                default:
                    return Math.Min(target, recorded);
            }
        }

        public float GetQuestProgress01(QuestDef quest)
        {
            if (quest == null || quest.Objectives == null || quest.Objectives.Count == 0) return 1f;
            if (IsCompleted(quest)) return 1f;

            float sum = 0f;
            for (int i = 0; i < quest.Objectives.Count; i++)
            {
                long target = Math.Max(1L, quest.Objectives[i].amount);
                long cur = GetObjectiveProgress(quest, i);
                sum += Mathf.Clamp01((float)cur / target);
            }
            return sum / quest.Objectives.Count;
        }

        public bool CanClaim(QuestDef quest)
        {
            if (quest == null || IsCompleted(quest) || !IsUnlocked(quest)) return false;
            for (int i = 0; i < quest.Objectives.Count; i++)
            {
                long target = Math.Max(1L, quest.Objectives[i].amount);
                if (GetObjectiveProgress(quest, i) < target)
                    return false;
            }
            return true;
        }

        public int CountClaimableQuests()
        {
            List<QuestDef> all = GetAllQuests();
            int count = 0;
            for (int i = 0; i < all.Count; i++)
                if (CanClaim(all[i])) count++;
            return count;
        }

        public bool TryClaim(QuestDef quest, out string message)
        {
            if (quest == null)
            {
                message = "Quest not found.";
                return false;
            }
            if (IsCompleted(quest))
            {
                message = "Quest already claimed.";
                return false;
            }
            if (!IsUnlocked(quest))
            {
                message = "Complete prerequisite contracts first.";
                return false;
            }

            for (int i = 0; i < quest.Objectives.Count; i++)
            {
                QuestObjective obj = quest.Objectives[i];
                long target = Math.Max(1L, obj.amount);
                if (GetObjectiveProgress(quest, i) < target)
                {
                    if (obj.type == ObjectiveType.GatherResource && quest.ConsumeGatheredResourcesOnClaim && obj.resource != null)
                        message = $"Store {target}x {obj.resource.DisplayName} in Universal Storage to turn in.";
                    else
                        message = $"Contract incomplete ({FormatObjectiveLine(quest, i)}).";
                    return false;
                }
            }

            if (quest.ConsumeGatheredResourcesOnClaim && inventory != null)
            {
                for (int i = 0; i < quest.Objectives.Count; i++)
                {
                    QuestObjective obj = quest.Objectives[i];
                    if (obj.type == ObjectiveType.GatherResource && obj.resource != null && obj.amount > 0L)
                        inventory.TryConsume(obj.resource.Id, obj.amount);
                }
            }

            completedIds.Add(quest.Id);

            StringBuilder rewardSummary = new StringBuilder();
            if (quest.RewardMoney > 0d)
            {
                BigNumber cash = new BigNumber(quest.RewardMoney);
                wallet.Add(cash);
                rewardSummary.Append($"+${cash}");
            }

            if (quest.RewardXp > 0)
            {
                claimedConductorXp += quest.RewardXp;
                if (rewardSummary.Length > 0) rewardSummary.Append(", ");
                rewardSummary.Append($"+{quest.RewardXp} XP");
            }

            if (quest.RewardResources != null && inventory != null)
            {
                for (int i = 0; i < quest.RewardResources.Count; i++)
                {
                    ResourceAmount r = quest.RewardResources[i];
                    if (r.resource == null || r.amount <= 0L) continue;
                    inventory.Add(r.resource, r.amount, countAsGathered: true);
                    if (rewardSummary.Length > 0) rewardSummary.Append(", ");
                    rewardSummary.Append($"+{r.amount} {r.resource.DisplayName}");
                }
            }

            message = $"Claimed '{quest.DisplayName}' ({rewardSummary})!";
            EventBus.Publish(new QuestCompleted(quest.Id));
            EventBus.Publish(new QuestsChanged());
            return true;
        }

        public string FormatObjectiveLine(QuestDef quest, int index)
        {
            if (quest == null || index < 0 || index >= quest.Objectives.Count) return "";
            QuestObjective obj = quest.Objectives[index];
            long cur = GetObjectiveProgress(quest, index);
            long target = Math.Max(1L, obj.amount);
            string what = obj.resource != null ? obj.resource.DisplayName : "freight";
            string progress = $"{Number(cur)} of {Number(target)}";

            switch (obj.type)
            {
                case ObjectiveType.DeliverResource: return $"Deliver {what}: {progress}";
                case ObjectiveType.GatherResource: return $"{(quest.ConsumeGatheredResourcesOnClaim ? "Store" : "Gather")} {what}: {progress}";
                case ObjectiveType.TransportPassengers: return $"Carry passengers: {progress}";
                case ObjectiveType.UpgradeAnyTrain: return $"Upgrade trains and wagons: {progress}";
                case ObjectiveType.ReachWelfareLevel: return $"Region Welfare Lv.{target} (now Lv.{cur})";
                case ObjectiveType.ReachManagerLevel: return $"Manager Lv.{target} (now Lv.{cur})";
                case ObjectiveType.CraftLocomotive: return $"Build locomotives for new lines: {progress}";
                case ObjectiveType.ResearchLocomotiveTier: return $"Research a Tier {target} locomotive (now Tier {cur})";
                case ObjectiveType.TakeBuildRanks: return $"Choose ranks on the Builds page: {progress}";
                case ObjectiveType.OpenSectors: return $"Open sectors on the map: {progress}";
                default: return progress;
            }
        }

        private static string Number(long n) => n.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>"$250K, 20 Scrap Steel, 90 XP".</summary>
        public static string FormatRewardShort(QuestDef quest)
        {
            if (quest == null) return "";
            List<string> parts = new List<string>();
            if (quest.RewardMoney > 0d) parts.Add($"${new BigNumber(quest.RewardMoney)}");
            if (quest.RewardResources != null)
                foreach (ResourceAmount r in quest.RewardResources)
                    if (r.resource != null && r.amount > 0L) parts.Add($"{r.amount} {r.resource.DisplayName}");
            if (quest.RewardXp > 0) parts.Add($"{quest.RewardXp} XP");
            return string.Join(", ", parts);
        }

        /// <summary>Claims every finished contract. Returns how many and what they paid.</summary>
        public int ClaimAll(out string summary)
        {
            int n = 0;
            BigNumber before = wallet.LifetimeEarned;
            // Claiming can finish the next contract at once (levels, money): go on until nothing is left.
            for (bool again = true; again;)
            {
                again = false;
                foreach (QuestDef q in GetActiveAndClaimableQuests())
                    if (CanClaim(q) && TryClaim(q, out _)) { n++; again = true; }
            }
            summary = n == 0 ? "No finished contracts." : $"{n} contract{(n > 1 ? "s" : "")} claimed: +${wallet.LifetimeEarned - before} and materials!";
            return n;
        }

        // ---- Event Listeners ----

        private void OnResourceDelivered(ResourceDelivered e)
        {
            if (e.Amount <= 0L) return;
            bool changed = false;

            foreach (QuestDef q in GetAllQuests())
            {
                if (IsCompleted(q) || !IsUnlocked(q)) continue;
                for (int i = 0; i < q.Objectives.Count; i++)
                {
                    QuestObjective obj = q.Objectives[i];
                    if (obj.type != ObjectiveType.DeliverResource) continue;
                    if (obj.resource != null && obj.resource.Id != e.ResourceId) continue;

                    AddRecordedCount(q, i, e.Amount);
                    changed = true;
                }
            }

            if (changed) EventBus.Publish(new QuestsChanged());
        }

        private void OnPassengersTransported(PassengersTransported e)
        {
            if (e.Count <= 0) return;
            bool changed = false;

            foreach (QuestDef q in GetAllQuests())
            {
                if (IsCompleted(q) || !IsUnlocked(q)) continue;
                for (int i = 0; i < q.Objectives.Count; i++)
                {
                    if (q.Objectives[i].type != ObjectiveType.TransportPassengers) continue;
                    AddRecordedCount(q, i, e.Count);
                    changed = true;
                }
            }

            if (changed) EventBus.Publish(new QuestsChanged());
        }

        private void OnTrainPartUpgraded(TrainPartUpgraded e)
        {
            bool changed = false;
            foreach (QuestDef q in GetAllQuests())
            {
                if (IsCompleted(q) || !IsUnlocked(q)) continue;
                for (int i = 0; i < q.Objectives.Count; i++)
                {
                    if (q.Objectives[i].type != ObjectiveType.UpgradeAnyTrain) continue;
                    AddRecordedCount(q, i, 1L);
                    changed = true;
                }
            }

            if (changed) EventBus.Publish(new QuestsChanged());
        }

        private void OnResourceObtained(ResourceObtained e)
        {
            if (e.Amount <= 0L || string.IsNullOrEmpty(e.ResourceId)) return;
            bool changed = false;

            foreach (QuestDef q in GetAllQuests())
            {
                if (IsCompleted(q) || !IsUnlocked(q)) continue;
                for (int i = 0; i < q.Objectives.Count; i++)
                {
                    QuestObjective obj = q.Objectives[i];
                    if (obj.type != ObjectiveType.GatherResource) continue;
                    if (obj.resource != null && obj.resource.Id != e.ResourceId) continue;

                    AddRecordedCount(q, i, e.Amount);
                    changed = true;
                }
            }

            if (changed) EventBus.Publish(new QuestsChanged());
        }

        private void OnWelfareChanged(RegionWelfareChanged _) => EventBus.Publish(new QuestsChanged());
        private void OnResearchChanged(ResearchChanged e) { if (e.Completed) EventBus.Publish(new QuestsChanged()); }
        private void OnSectorOpened(SectorOpened _) => EventBus.Publish(new QuestsChanged());
        private void OnInventoryChanged(InventoryChanged _) => EventBus.Publish(new QuestsChanged());

        private long GetRecordedCount(QuestDef quest, int index)
        {
            if (quest == null || string.IsNullOrEmpty(quest.Id)) return 0L;
            if (!objectiveProgress.TryGetValue(quest.Id, out List<long> list)) return 0L;
            return index >= 0 && index < list.Count ? list[index] : 0L;
        }

        private void AddRecordedCount(QuestDef quest, int index, long delta)
        {
            if (quest == null || string.IsNullOrEmpty(quest.Id) || delta <= 0L) return;
            if (!objectiveProgress.TryGetValue(quest.Id, out List<long> list))
            {
                list = new List<long>();
                objectiveProgress[quest.Id] = list;
            }
            while (list.Count <= index) list.Add(0L);
            list[index] += delta;
        }

        private long GetTotalHeldEverywhere(string resourceId)
        {
            if (string.IsNullOrEmpty(resourceId)) return 0L;
            long total = inventory != null ? inventory.GetAmount(resourceId) : 0L;
            if (fleet != null)
            {
                for (int i = 0; i < fleet.Trains.Count; i++)
                    total += InventoryManager.GetTrainCargoAmount(fleet.Trains[i], resourceId);
            }
            return total;
        }

        private int GetHighestRegionWelfareLevel()
        {
            if (development == null || definitions == null) return 0;
            int max = 0;
            foreach (RegionDef r in definitions.All<RegionDef>())
            {
                int lv = development.GetRegionWelfareLevel(r);
                if (lv > max) max = lv;
            }
            return max;
        }

        private long GetTotalFleetUpgrades()
        {
            if (fleet == null) return 0L;
            long sum = 0L;
            for (int i = 0; i < fleet.Trains.Count; i++)
            {
                TrainState t = fleet.Trains[i];
                sum += Math.Max(0, t.locomotiveLevel);
                for (int w = 0; w < t.wagons.Count; w++)
                    sum += Math.Max(0, t.wagons[w].level);
            }
            // Spares keep their levels; the ones that moved on to a newer locomotive count there.
            foreach (SpareLocomotive s in fleet.SpareLocomotives) sum += Math.Max(0, s.level - s.inheritedLevels);
            foreach (WagonState w in fleet.SpareWagons) sum += Math.Max(0, w.level);
            return sum;
        }

        // ---- Persistence ----

        public string Capture()
        {
            Snapshot snap = new Snapshot
            {
                claimedConductorXp = claimedConductorXp,
                completedQuestIds = new List<string>(completedIds)
            };

            foreach (var kv in objectiveProgress)
            {
                snap.progress.Add(new QuestProgressEntry
                {
                    questId = kv.Key,
                    objectiveCounts = new List<long>(kv.Value)
                });
            }
            return JsonUtility.ToJson(snap);
        }

        public void Restore(string json)
        {
            completedIds.Clear();
            objectiveProgress.Clear();
            claimedConductorXp = 0;

            Snapshot snap = JsonUtility.FromJson<Snapshot>(json);
            if (snap != null)
            {
                claimedConductorXp = Math.Max(0, snap.claimedConductorXp);
                if (snap.completedQuestIds != null)
                {
                    for (int i = 0; i < snap.completedQuestIds.Count; i++)
                        if (!string.IsNullOrEmpty(snap.completedQuestIds[i]))
                            completedIds.Add(snap.completedQuestIds[i]);
                }

                if (snap.progress != null)
                {
                    for (int i = 0; i < snap.progress.Count; i++)
                    {
                        QuestProgressEntry e = snap.progress[i];
                        if (!string.IsNullOrEmpty(e.questId) && e.objectiveCounts != null)
                            objectiveProgress[e.questId] = new List<long>(e.objectiveCounts);
                    }
                }
            }
            EventBus.Publish(new QuestsChanged());
        }
    }
}
