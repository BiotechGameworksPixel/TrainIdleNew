using System;
using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game
{
    /// <summary>XP gained (any source). Published after the XP is added.</summary>
    public readonly struct ManagerXpGained
    {
        public readonly int Amount;
        public readonly string Source;
        public ManagerXpGained(int amount, string source) { Amount = amount; Source = source; }
    }

    /// <summary>The Manager reached a new level (published once per level, rewards already granted).</summary>
    public readonly struct ManagerLevelUp
    {
        public readonly int Level;
        public readonly string Title;
        public readonly string Rewards;
        public ManagerLevelUp(int level, string title, string rewards) { Level = level; Title = title; Rewards = rewards; }
    }

    /// <summary>
    /// Phase 6 — the Manager (Conductor) level. XP comes from trips, deliveries, contracts, research, new train lines
    /// and welfare growth (amounts in <see cref="ManagerLevelsDef"/>); each level grants what the table says
    /// (train lines, research slots, research speed, Auto-Repair, money). Works live and offline (it listens to the
    /// same events the simulation publishes). Saves that predate Phase 6 get their XP rebuilt from what they already did.
    /// </summary>
    public sealed class ManagerProgression : ISaveable, IDisposable
    {
        [Serializable]
        private class Snapshot
        {
            public double xp;
            public int rewardedLevel = 1;
            public List<string> sourceKeys = new List<string>();
            public List<double> sourceXp = new List<double>();
        }

        private readonly ManagerLevelsDef table;
        private readonly DefinitionDatabase definitions;
        private readonly Wallet wallet;
        private readonly FleetManager fleet;
        private readonly QuestManager quests;
        private readonly DevelopmentManager development;
        private TechTreeManager tech;

        private double xp;
        private int rewardedLevel = 1;
        private bool restoredFromSave;
        private readonly Dictionary<string, double> xpBySource = new Dictionary<string, double>();

        public ManagerProgression(ManagerLevelsDef levels, DefinitionDatabase definitions, Wallet wallet, FleetManager fleet,
            QuestManager quests, DevelopmentManager development)
        {
            table = levels;
            this.definitions = definitions;
            this.wallet = wallet;
            this.fleet = fleet;
            this.quests = quests;
            this.development = development;

            EventBus.Subscribe<TrainArrived>(OnTrainArrived);
            EventBus.Subscribe<ResourceDelivered>(OnResourceDelivered);
            EventBus.Subscribe<QuestCompleted>(OnQuestCompleted);
            EventBus.Subscribe<TechResearched>(OnTechResearched);
            EventBus.Subscribe<TrainCreated>(OnTrainCreated);
            EventBus.Subscribe<TownLevelChanged>(OnTownLevelChanged);
            EventBus.Subscribe<RegionWelfareChanged>(OnRegionWelfareChanged);
            EventBus.Subscribe<GameEvents.GameLoaded>(OnGameLoaded);
        }

        public void SetTechTree(TechTreeManager techTree) => tech = techTree;

        public void Dispose()
        {
            EventBus.Unsubscribe<TrainArrived>(OnTrainArrived);
            EventBus.Unsubscribe<ResourceDelivered>(OnResourceDelivered);
            EventBus.Unsubscribe<QuestCompleted>(OnQuestCompleted);
            EventBus.Unsubscribe<TechResearched>(OnTechResearched);
            EventBus.Unsubscribe<TrainCreated>(OnTrainCreated);
            EventBus.Unsubscribe<TownLevelChanged>(OnTownLevelChanged);
            EventBus.Unsubscribe<RegionWelfareChanged>(OnRegionWelfareChanged);
            EventBus.Unsubscribe<GameEvents.GameLoaded>(OnGameLoaded);
        }

        // ------------------------------------------------------------------ Queries

        public bool HasLevelTable => table != null && table.levels != null && table.levels.Count > 0;
        public ManagerLevelsDef Table => table;
        public double Xp => xp;
        public int Level => HasLevelTable ? table.LevelForXp(xp) : 1;
        public int MaxLevel => HasLevelTable ? table.MaxLevel : 1;
        public bool IsMaxLevel => Level >= MaxLevel;
        public string Title => HasLevelTable ? table.TitleAt(Level) : "Conductor";

        /// <summary>Train lines from levels (base + level rewards). Research milestones are added by the FleetManager.</summary>
        public int TrainLines => HasLevelTable ? table.TrainLinesAt(Level) : 1;
        public int BonusResearchSlots => HasLevelTable ? table.ResearchSlotsAt(Level) : 0;
        public float ResearchSpeedBonus => HasLevelTable ? table.ResearchSpeedBonusAt(Level) : 0f;

        /// <summary>XP gathered inside the current level and needed for the next one (0/0 at max level).</summary>
        public void GetLevelProgress(out double into, out double needed)
        {
            into = 0d;
            needed = 0d;
            if (!HasLevelTable || IsMaxLevel) return;
            long from = table.XpForLevel(Level);
            long to = table.XpForLevel(Level + 1);
            into = Math.Max(0d, xp - from);
            needed = Math.Max(1d, to - from);
        }

        public float Progress01
        {
            get
            {
                GetLevelProgress(out double into, out double needed);
                return needed > 0d ? Mathf.Clamp01((float)(into / needed)) : 1f;
            }
        }

        /// <summary>XP earned per source ("Trips", "Contracts", …) since Phase 6 (or rebuilt for old saves).</summary>
        public IReadOnlyDictionary<string, double> XpBySource => xpBySource;

        // ------------------------------------------------------------------ XP

        /// <summary>Adds XP and grants every level reached (rewards, events).</summary>
        public void AddXp(double amount, string source)
        {
            if (amount <= 0d) return;
            xp += amount;
            if (!string.IsNullOrEmpty(source))
            {
                xpBySource.TryGetValue(source, out double cur);
                xpBySource[source] = cur + amount;
            }
            EventBus.Publish(new ManagerXpGained((int)Math.Round(amount), source));
            GrantLevelRewards(payMoney: true);
        }

        private void GrantLevelRewards(bool payMoney)
        {
            if (!HasLevelTable) return;
            int level = Level;
            while (rewardedLevel < level)
            {
                rewardedLevel++;
                ManagerLevel l = table.Get(rewardedLevel);
                if (l == null) continue;
                if (payMoney && l.moneyReward > 0d) wallet?.Add(new BigNumber(l.moneyReward));
                if (l.unlocksAutoRepair) fleet?.UnlockAutoRepair();
                if (payMoney)
                {
                    EventBus.Publish(new ManagerLevelUp(rewardedLevel, table.TitleAt(rewardedLevel), table.DescribeRewards(rewardedLevel)));
                    EventBus.Publish(new FleetChanged(0));
                }
            }
        }

        private void OnTrainArrived(TrainArrived e)
        {
            if (table == null || e.Income <= BigNumber.Zero) return;
            AddXp(table.xpPerTrip * e.Share, "Trips");
            // Phase 7: a Caboose adds its bonus on top (shown as its own XP source).
            TrainState train = fleet != null ? fleet.GetTrain(e.TrainId) : null;
            float bonus = train != null ? fleet.GetStats(train).ManagerXpBonus : 0f;
            if (bonus > 0f) AddXp(table.xpPerTrip * bonus * e.Share, "Caboose crews");
        }

        private void OnResourceDelivered(ResourceDelivered e)
        {
            if (table != null && e.Amount > 0) AddXp(table.xpPerDelivery * e.Share, "Deliveries");
        }

        private void OnQuestCompleted(QuestCompleted e)
        {
            if (table == null || definitions == null || !definitions.TryGet(e.QuestId, out QuestDef q)) return;
            AddXp(q.RewardXp * Math.Max(0f, table.contractXpMultiplier), "Contracts");
        }

        private void OnTechResearched(TechResearched e)
        {
            if (table == null || tech == null) return;
            if (tech.TryFindSlot(e.NodeId, out _, out TechSlot slot) && slot.kind == TechSlotKind.BuildRank) return; // free, and can be taken back
            if (slot != null)
                AddXp(table.xpPerResearchedModel * (Math.Max(0, slot.tier) + 1), "Research");
            else if (tech.TryFindUpgrade(e.NodeId, out _, out _, out _))
                AddXp(table.xpPerResearchedUpgrade, "Research");
        }

        private void OnTrainCreated(TrainCreated e)
        {
            // The very first (starter) train is not crafted.
            if (table != null && fleet != null && fleet.Trains.Count > 1) AddXp(table.xpPerNewLine, "New lines");
        }

        private void OnTownLevelChanged(TownLevelChanged e)
        {
            if (table != null && e.NewLevel > 0) AddXp(table.xpPerTownLevel * e.NewLevel, "Welfare");
        }

        private void OnRegionWelfareChanged(RegionWelfareChanged e)
        {
            if (table != null && e.NewWelfareLevel > 0) AddXp(table.xpPerRegionWelfareLevel * e.NewWelfareLevel, "Welfare");
        }

        // ------------------------------------------------------------------ Old saves

        /// <summary>
        /// A save from before Phase 6 has no manager data: rebuild XP from what the player already did
        /// (contracts, trips, extra lines, research, town levels). No level-up money or toasts for it.
        /// </summary>
        private void OnGameLoaded(GameEvents.GameLoaded _)
        {
            if (restoredFromSave || table == null) return;
            restoredFromSave = true;
            RebuildFromHistory();
        }

        public void RebuildFromHistory()
        {
            xp = 0d;
            xpBySource.Clear();
            if (table == null) return;

            void Add(double amount, string source)
            {
                if (amount <= 0d) return;
                xp += amount;
                xpBySource.TryGetValue(source, out double cur);
                xpBySource[source] = cur + amount;
            }

            if (quests != null) Add(quests.ClaimedConductorXp * table.contractXpMultiplier, "Contracts");
            if (fleet != null)
            {
                long trips = 0;
                foreach (TrainState t in fleet.Trains) trips += Math.Max(0, t.tripsCompleted);
                Add((double)trips * table.xpPerTrip, "Trips");
                Add(Math.Max(0, fleet.Trains.Count - 1) * (double)table.xpPerNewLine, "New lines");
            }
            if (tech != null)
            {
                foreach (TechTreeDef tree in tech.Trees)
                    foreach (TechSlot s in tree.Slots)
                    {
                        if (s == null) continue;
                        if (!s.researchedAtStart && s.kind != TechSlotKind.BuildRank && tech.IsSlotResearched(s.id))
                            Add(table.xpPerResearchedModel * (Math.Max(0, s.tier) + 1), "Research");
                        foreach (TechUpgrade u in s.upgrades)
                            if (u != null) Add(tech.GetUpgradeRank(u.id) * (double)table.xpPerResearchedUpgrade, "Research");
                    }
            }
            if (development != null && definitions != null)
                foreach (StationDef st in definitions.All<StationDef>())
                {
                    int lv = development.GetStationLevel(st);
                    for (int i = 1; i <= lv; i++) Add(table.xpPerTownLevel * i, "Welfare");
                }

            rewardedLevel = 1;
            GrantLevelRewards(payMoney: false);
            EventBus.Publish(new FleetChanged(0));
        }

        // ------------------------------------------------------------------ Save

        public string SaveKey => "manager";

        public string Capture()
        {
            Snapshot snap = new Snapshot { xp = xp, rewardedLevel = rewardedLevel };
            foreach (KeyValuePair<string, double> kv in xpBySource)
            {
                snap.sourceKeys.Add(kv.Key);
                snap.sourceXp.Add(kv.Value);
            }
            return JsonUtility.ToJson(snap);
        }

        public void Restore(string json)
        {
            restoredFromSave = true;
            xp = 0d;
            rewardedLevel = 1;
            xpBySource.Clear();
            Snapshot snap = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Snapshot>(json);
            if (snap == null) return;
            xp = Math.Max(0d, snap.xp);
            rewardedLevel = Math.Max(1, snap.rewardedLevel);
            if (snap.sourceKeys != null)
                for (int i = 0; i < snap.sourceKeys.Count && i < snap.sourceXp.Count; i++)
                    xpBySource[snap.sourceKeys[i]] = snap.sourceXp[i];
            // Re-apply one-off unlocks (Auto-Repair) for the levels already reached.
            if (HasLevelTable && table.AutoRepairAt(Level)) fleet?.UnlockAutoRepair();
            // Levels added to the table later: grant them quietly.
            GrantLevelRewards(payMoney: false);
        }
    }
}
