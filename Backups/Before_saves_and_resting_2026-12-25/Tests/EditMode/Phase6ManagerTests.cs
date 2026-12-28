using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.Game;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>Phase 6: Manager (Conductor) XP and levels, level rewards, train-line limits, attention flags.</summary>
    public class Phase6ManagerTests
    {
        private static void SetPrivateField(object target, string fieldName, object value)
        {
            Type t = target.GetType();
            while (t != null)
            {
                FieldInfo f = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
                if (f != null) { f.SetValue(target, value); return; }
                t = t.BaseType;
            }
            throw new MissingFieldException(target.GetType().Name, fieldName);
        }

        private static T MakeDef<T>(string id) where T : GameDefinition
        {
            T def = ScriptableObject.CreateInstance<T>();
            SetPrivateField(def, "id", id);
            SetPrivateField(def, "displayName", id);
            return def;
        }

        private static ManagerLevelsDef Table()
        {
            ManagerLevelsDef t = ScriptableObject.CreateInstance<ManagerLevelsDef>();
            t.xpPerTrip = 3;
            t.xpPerDelivery = 1;
            t.contractXpMultiplier = 2f;
            t.xpPerResearchedModel = 10;
            t.xpPerResearchedUpgrade = 3;
            t.xpPerNewLine = 25;
            t.xpPerTownLevel = 0;
            t.xpPerRegionWelfareLevel = 0;
            t.baseTrainLines = 1;
            t.levels = new List<ManagerLevel>
            {
                new ManagerLevel { totalXp = 0, title = "Trainee" },
                new ManagerLevel { totalXp = 10, title = "Conductor", trainLines = 1 },
                new ManagerLevel { totalXp = 30, researchSlots = 1, unlocksAutoRepair = true, moneyReward = 100d, researchSpeedBonus = 0.5f },
                new ManagerLevel { totalXp = 1000, title = "Baron", trainLines = 2 },
            };
            return t;
        }

        private sealed class Rig : IDisposable
        {
            public TrainSetDef Set;
            public LocomotiveDef Loco;
            public WagonDef Coach;
            public StationDef StationA, StationB;
            public QuestDef Quest;
            public TechTreeDef Tree;
            public GameBalance Balance;
            public Wallet Wallet;
            public InventoryManager Inventory;
            public FleetManager Fleet;
            public TechTreeManager Tech;
            public ManagerProgression Manager;
            public DefinitionDatabase Db;
            public readonly List<ManagerLevelUp> LevelUps = new List<ManagerLevelUp>();

            public Rig(ManagerLevelsDef table = null, bool useTable = true)
            {
                Set = MakeDef<TrainSetDef>("set0");
                SetPrivateField(Set, "tier", 0);
                SetPrivateField(Set, "upgradeLimit", 6);
                Loco = MakeDef<LocomotiveDef>("loco0");
                SetPrivateField(Loco, "set", Set);
                SetPrivateField(Loco, "baseSpeed", 10f);
                SetPrivateField(Loco, "passengerSlots", 2);
                SetPrivateField(Loco, "cargoSlots", 1);
                SetPrivateField(Loco, "craftMoney", 10d);
                Coach = MakeDef<WagonDef>("coach0");
                SetPrivateField(Coach, "set", Set);
                SetPrivateField(Coach, "category", WagonCategory.Passenger);
                SetPrivateField(Coach, "capacity", 10f);
                SetPrivateField(Coach, "craftMoney", 1d);
                StationA = MakeDef<StationDef>("station_a");
                StationB = MakeDef<StationDef>("station_b");
                Quest = MakeDef<QuestDef>("quest_a");
                SetPrivateField(Quest, "rewardXp", 7);

                TechSlot start = new TechSlot { id = "loco0", item = Loco, laneId = "l", tier = 0, researchedAtStart = true };
                TechSlot gated = new TechSlot { id = "milestone_x", kind = TechSlotKind.Milestone, displayName = "X", laneId = "l", tier = 2, researchSeconds = 0f, moneyCost = 0d };
                gated.prerequisites.Add("loco0");
                gated.requirements.Add(new TechRequirement { type = TechRequirementType.ManagerLevel, intValue = 2 });
                Tree = MakeDef<TechTreeDef>("tree");
                Tree.SetContent(TechTab.Locomotives,
                    new List<TechLane> { new TechLane { id = "l", column = 0 } },
                    new List<TechTierRow> { new TechTierRow { tier = 0 }, new TechTierRow { tier = 1 }, new TechTierRow { tier = 2 } },
                    null, new List<TechSlot> { start, gated });

                Db = ScriptableObject.CreateInstance<DefinitionDatabase>();
                Db.SetDefinitions(new GameDefinition[] { Set, Loco, Coach, StationA, StationB, Quest, Tree });

                Balance = ScriptableObject.CreateInstance<GameBalance>();
                Balance.maxTrains = 4;
                Balance.researchSlots = 2;
                Balance.autoRepairUnlockedAtStart = false;
                Balance.wearPerDistanceUnit = 0f;
                Balance.managerLevels = useTable ? (table ?? Table()) : null;

                Wallet = new Wallet();
                Wallet.Add(new BigNumber(1000d));
                Inventory = new InventoryManager(Db);
                DevelopmentManager dev = new DevelopmentManager();
                RailNetwork net = new RailNetwork(new[] { StationA, StationB }, null);
                Fleet = new FleetManager(Db, Balance, net, Wallet, dev, Inventory);
                Tech = new TechTreeManager(Db, Wallet, Inventory, dev);
                Tech.SetFleet(Fleet);
                Tech.SetBalance(Balance);
                Fleet.SetTechTree(Tech);
                Manager = new ManagerProgression(Balance.managerLevels, Db, Wallet, Fleet, null, dev);
                Manager.SetTechTree(Tech);
                Fleet.SetManager(Manager);
                Tech.SetManager(Manager);
                EventBus.Subscribe<ManagerLevelUp>(OnLevelUp);
            }

            private void OnLevelUp(ManagerLevelUp e) => LevelUps.Add(e);

            public void Trips(int n, double income = 5d)
            {
                for (int i = 0; i < n; i++) EventBus.Publish(new TrainArrived(1, "station_a", new BigNumber(income)));
            }

            public TrainState Craft()
            {
                Assert.IsTrue(Fleet.TryCraftLocomotive(Loco, StationA.Id, out string r, out TrainState t), r);
                return t;
            }

            public void Dispose()
            {
                EventBus.Unsubscribe<ManagerLevelUp>(OnLevelUp);
                Manager.Dispose();
            }
        }

        // ------------------------------------------------------------------ XP & levels

        [Test]
        public void Trips_GiveXp_LevelUp_RaisesTrainLineLimit()
        {
            using (Rig rig = new Rig())
            {
                Assert.AreEqual(1, rig.Manager.Level);
                Assert.AreEqual(1, rig.Fleet.MaxTrains, "base train lines from the table, not GameBalance.maxTrains");

                rig.Trips(3);
                Assert.AreEqual(9d, rig.Manager.Xp, 1e-6);
                Assert.AreEqual(1, rig.Manager.Level);
                rig.Trips(1);
                Assert.AreEqual(2, rig.Manager.Level);
                Assert.AreEqual(2, rig.Fleet.MaxTrains);
                Assert.AreEqual(1, rig.LevelUps.Count);
                Assert.AreEqual("Conductor", rig.LevelUps[0].Title);
                StringAssert.Contains("train line", rig.LevelUps[0].Rewards);
            }
        }

        [Test]
        public void ArrivalWithoutIncome_GivesNoXp()
        {
            using (Rig rig = new Rig())
            {
                rig.Trips(5, income: 0d);
                Assert.AreEqual(0d, rig.Manager.Xp, 1e-6);
            }
        }

        [Test]
        public void LevelRewards_Money_AutoRepair_ResearchSlotsAndSpeed()
        {
            using (Rig rig = new Rig())
            {
                BigNumber before = rig.Wallet.Money;
                Assert.IsFalse(rig.Fleet.AutoRepairUnlocked);
                Assert.AreEqual(2, rig.Tech.ResearchSlotCount);

                rig.Manager.AddXp(30d, "Test"); // jumps two levels at once
                Assert.AreEqual(3, rig.Manager.Level);
                Assert.AreEqual(2, rig.LevelUps.Count, "one event per level reached");
                Assert.AreEqual((double)(before + new BigNumber(100d)), (double)rig.Wallet.Money, 1e-6);
                Assert.IsTrue(rig.Fleet.AutoRepairUnlocked);
                Assert.AreEqual(3, rig.Tech.ResearchSlotCount);
                Assert.AreEqual(0.5f, rig.Manager.ResearchSpeedBonus, 1e-4);
            }
        }

        [Test]
        public void Contracts_Research_AndNewLines_GiveXp()
        {
            using (Rig rig = new Rig())
            {
                EventBus.Publish(new QuestCompleted("quest_a"));
                Assert.AreEqual(14d, rig.Manager.Xp, 1e-6, "7 XP × contract multiplier 2");

                EventBus.Publish(new TechResearched("milestone_x", 1));
                Assert.AreEqual(14d + 30d, rig.Manager.Xp, 1e-6, "10 × (tier 2 + 1)");

                rig.Craft();
                Assert.AreEqual(44d, rig.Manager.Xp, 1e-6, "the first line is not a 'new' line");
                rig.Craft();
                Assert.AreEqual(69d, rig.Manager.Xp, 1e-6);
                Assert.IsTrue(rig.Manager.XpBySource.ContainsKey("Contracts"));
                Assert.IsTrue(rig.Manager.XpBySource.ContainsKey("New lines"));
            }
        }

        [Test]
        public void TrainLineLimit_BlocksCrafting_UntilLevelUp()
        {
            using (Rig rig = new Rig())
            {
                rig.Craft();
                Assert.IsFalse(rig.Fleet.TryCraftLocomotive(rig.Loco, rig.StationA.Id, out string reason, out _));
                StringAssert.Contains("limit", reason);
                rig.Trips(4);
                rig.Craft();
                Assert.AreEqual(2, rig.Fleet.Trains.Count);
            }
        }

        [Test]
        public void ManagerLevelRequirement_GatesResearch()
        {
            using (Rig rig = new Rig())
            {
                Assert.IsFalse(rig.Tech.TryStartSlot("milestone_x", out string m));
                StringAssert.Contains("Manager Lv.2", m);
                rig.Trips(4);
                Assert.IsTrue(rig.Tech.TryStartSlot("milestone_x", out m), m);
            }
        }

        [Test]
        public void WithoutLevelTable_GameBalanceMaxTrainsStillApplies()
        {
            using (Rig rig = new Rig(useTable: false))
            {
                Assert.IsFalse(rig.Manager.HasLevelTable);
                Assert.AreEqual(4, rig.Fleet.MaxTrains);
                rig.Trips(10);
                Assert.AreEqual(0d, rig.Manager.Xp, 1e-6);
            }
        }

        // ------------------------------------------------------------------ Saves

        [Test]
        public void SaveRestore_KeepsXp_WithoutRepeatingLevelUps()
        {
            string json;
            using (Rig rig = new Rig())
            {
                rig.Trips(5); // 15 XP, Lv.2
                json = rig.Manager.Capture();
            }
            using (Rig fresh = new Rig())
            {
                fresh.Manager.Restore(json);
                Assert.AreEqual(15d, fresh.Manager.Xp, 1e-6);
                Assert.AreEqual(2, fresh.Manager.Level);
                Assert.AreEqual(0, fresh.LevelUps.Count);
                fresh.Trips(1);
                Assert.AreEqual(0, fresh.LevelUps.Count, "still Lv.2");
            }
        }

        [Test]
        public void OldSave_WithoutManagerData_RebuildsXpOnLoad()
        {
            using (Rig rig = new Rig())
            {
                rig.Balance.maxTrains = 4;
                TrainState a = rig.Craft();
                a.tripsCompleted = 4; // 12 XP
                BigNumber money = rig.Wallet.Money;

                EventBus.Publish(new GameEvents.GameLoaded()); // the save had no "manager" module
                Assert.AreEqual(12d, rig.Manager.Xp, 1e-6);
                Assert.AreEqual(2, rig.Manager.Level);
                Assert.AreEqual(0, rig.LevelUps.Count, "no toasts / money for rebuilt levels");
                Assert.AreEqual((double)money, (double)rig.Wallet.Money, 1e-6);
            }
        }

        // ------------------------------------------------------------------ Attention & table

        [Test]
        public void AttentionFlags_NoRoute_Worn_FreeSlot()
        {
            using (Rig rig = new Rig())
            {
                TrainState t = rig.Craft(); // docked at one station, no wagons
                GameContextFree(rig, t, out TrainAttention flags);
                Assert.IsTrue((flags & TrainAttention.NoRoute) != 0);
                Assert.IsTrue((flags & TrainAttention.FreeWagonSlot) != 0);
                Assert.IsFalse((flags & TrainAttention.Worn) != 0);

                t.condition = 0.5d;
                GameContextFree(rig, t, out flags);
                Assert.IsTrue((flags & TrainAttention.Worn) != 0);
                Assert.IsTrue(TrainAttentionRules.IsUrgent(flags));
                Assert.IsFalse(TrainAttentionRules.IsUrgent(TrainAttention.FreeWagonSlot), "a free slot is only a hint");
                StringAssert.Contains("worn", TrainAttentionRules.Describe(flags));
            }
        }

        /// <summary>Evaluates flags with the rig's systems (no GameContext.Current needed).</summary>
        private static void GameContextFree(Rig rig, TrainState t, out TrainAttention flags)
        {
            flags = TrainAttentionRules.Evaluate(rig.Fleet, rig.Inventory, rig.Balance, t);
        }

        [Test]
        public void LevelTable_Validate_FindsBadRows()
        {
            ManagerLevelsDef t = Table();
            Assert.AreEqual(0, t.Validate().Count);
            t.levels[2].totalXp = 5;
            Assert.IsTrue(t.Validate().Exists(e => e.Contains("more XP")));
            Assert.AreEqual(1 + 1 + 0 + 2, t.TrainLinesAt(4));
            Assert.AreEqual("Conductor", t.TitleAt(3), "an empty title keeps the previous one");
        }
    }
}
