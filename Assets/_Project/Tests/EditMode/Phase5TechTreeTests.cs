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
    /// <summary>Phase 5: tech trees, set unlocks, tier rules, slots per category, crafting = new train line.</summary>
    public class Phase5TechTreeTests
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

        private static StatModifier Mul(StatType s, float v) => new StatModifier { stat = s, op = ModifierOp.Multiply, value = v };
        private static StatModifier Add(StatType s, float v) => new StatModifier { stat = s, op = ModifierOp.Add, value = v };

        private static TechNode Node(string id, TechBranch branch, double cost, params StatModifier[] effects) => new TechNode
        {
            id = id, displayName = id, branch = branch, moneyCost = cost, moneyGrowth = 2d, maxRank = 1,
            effects = new List<StatModifier>(effects)
        };

        private sealed class Rig
        {
            public TrainSetDef Set0, Set1;
            public LocomotiveDef Loco0, Loco1;
            public WagonDef Coach0, Box0, Coach1;
            public StationDef Station;
            public ResourceDef Steel;
            public TechTreeDef Tree0, Tree1;
            public Wallet Wallet;
            public InventoryManager Inventory;
            public FleetManager Fleet;
            public TechTreeManager Tech;
            public DefinitionDatabase Db;

            public Rig(List<TechNode> tree0Nodes = null, int maxTrains = 3)
            {
                Set0 = MakeDef<TrainSetDef>("set0");
                SetPrivateField(Set0, "tier", 0);
                SetPrivateField(Set0, "upgradeLimit", 6);
                Set1 = MakeDef<TrainSetDef>("set1");
                SetPrivateField(Set1, "tier", 1);
                SetPrivateField(Set1, "upgradeLimit", 8);
                SetPrivateField(Set1, "unlockedAtStart", false);

                Loco0 = MakeLoco("loco0", Set0, 2, 1, 100d);
                Loco1 = MakeLoco("loco1", Set1, 3, 2, 500d);
                Coach0 = MakeWagon("coach0", Set0, WagonCategory.Passenger, 10f);
                Box0 = MakeWagon("box0", Set0, WagonCategory.Cargo, 10f);
                Coach1 = MakeWagon("coach1", Set1, WagonCategory.Passenger, 20f);
                Station = MakeDef<StationDef>("station_a");
                Steel = MakeDef<ResourceDef>("steel");
                SetPrivateField(Steel, "category", ResourceCategory.UpgradeMaterial);

                Tree0 = MakeDef<TechTreeDef>("tree0");
                List<TechNode> nodes = tree0Nodes ?? new List<TechNode>
                {
                    Node("speed", TechBranch.Locomotive, 100d, Mul(StatType.Speed, 1.1f)),
                    Node("capstone", TechBranch.Locomotive, 200d),
                };
                foreach (TechNode n in nodes)
                    if (n.id == "capstone") n.unlocksSet = Set1;
                Tree0.SetContent(Set0, nodes);
                Tree1 = MakeDef<TechTreeDef>("tree1");
                Tree1.SetContent(Set1, new List<TechNode> { Node("t1_seats", TechBranch.Passenger, 100d, Mul(StatType.PassengerCapacity, 1.5f)) });

                Db = ScriptableObject.CreateInstance<DefinitionDatabase>();
                Db.SetDefinitions(new GameDefinition[] { Set0, Set1, Loco0, Loco1, Coach0, Box0, Coach1, Station, Steel, Tree0, Tree1 });

                GameBalance balance = ScriptableObject.CreateInstance<GameBalance>();
                balance.maxTrains = maxTrains;
                balance.wearPerDistanceUnit = 0f;

                Wallet = new Wallet();
                Wallet.Add(new BigNumber(100000d));
                Inventory = new InventoryManager(Db);
                DevelopmentManager dev = new DevelopmentManager();
                RailNetwork net = new RailNetwork(new[] { Station }, null);
                Fleet = new FleetManager(Db, balance, net, Wallet, dev, Inventory);
                Tech = new TechTreeManager(Db, Wallet, Inventory, dev);
                Tech.SetFleet(Fleet);
                Fleet.SetTechTree(Tech);
            }

            private static LocomotiveDef MakeLoco(string id, TrainSetDef set, int pSlots, int cSlots, double price)
            {
                LocomotiveDef l = MakeDef<LocomotiveDef>(id);
                SetPrivateField(l, "set", set);
                SetPrivateField(l, "baseSpeed", 10f);
                SetPrivateField(l, "acceleration", 5f);
                SetPrivateField(l, "passengerSlots", pSlots);
                SetPrivateField(l, "cargoSlots", cSlots);
                SetPrivateField(l, "craftMoney", price);
                SetPrivateField(l, "upgradeCost", new UpgradeCostCurve { baseMoney = 10d, growth = 1d });
                return l;
            }

            private static WagonDef MakeWagon(string id, TrainSetDef set, WagonCategory cat, float capacity)
            {
                WagonDef w = MakeDef<WagonDef>(id);
                SetPrivateField(w, "set", set);
                SetPrivateField(w, "category", cat);
                SetPrivateField(w, "capacity", capacity);
                SetPrivateField(w, "comfort", 1f);
                SetPrivateField(w, "craftMoney", 10d);
                SetPrivateField(w, "upgradeCost", new UpgradeCostCurve { baseMoney = 10d, growth = 1d });
                return w;
            }

            public TrainState Craft(LocomotiveDef loco)
            {
                Assert.IsTrue(Fleet.TryCraftLocomotive(loco, Station.Id, out string r, out TrainState t), r);
                return t;
            }
        }

        [Test]
        public void Research_SpendsMoney_AndAppliesLocomotiveEffect()
        {
            Rig rig = new Rig();
            TrainState train = rig.Craft(rig.Loco0);
            float before = rig.Fleet.GetStats(train).MaxSpeed;
            BigNumber money = rig.Wallet.Money;

            Assert.IsTrue(rig.Tech.TryResearch("speed", out string msg), msg);
            Assert.AreEqual(1, rig.Tech.GetRank("speed"));
            Assert.AreEqual((double)(money - new BigNumber(100d)), (double)rig.Wallet.Money, 1e-6);
            Assert.AreEqual(before * 1.1f, rig.Fleet.GetStats(train).MaxSpeed, 1e-3);
            Assert.IsFalse(rig.Tech.TryResearch("speed", out _), "max rank 1");
        }

        [Test]
        public void Ranks_CompoundMultiplyEffects_AndCostGrows()
        {
            TechNode ranked = Node("speed", TechBranch.Locomotive, 100d, Mul(StatType.Speed, 1.1f));
            ranked.maxRank = 3;
            Rig rig = new Rig(new List<TechNode> { ranked });
            TrainState train = rig.Craft(rig.Loco0);
            float baseSpeed = rig.Fleet.GetStats(train).MaxSpeed;

            Assert.AreEqual(100d, (double)rig.Tech.GetMoneyCost(ranked), 1e-6);
            rig.Tech.TryResearch("speed", out _);
            Assert.AreEqual(200d, (double)rig.Tech.GetMoneyCost(ranked), 1e-6);
            rig.Tech.TryResearch("speed", out _);
            Assert.AreEqual(baseSpeed * 1.21f, rig.Fleet.GetStats(train).MaxSpeed, 1e-3);
        }

        [Test]
        public void Prerequisites_AndExclusiveLines_AreEnforced()
        {
            TechNode root = Node("root", TechBranch.Locomotive, 10d);
            TechNode a = Node("a", TechBranch.Locomotive, 10d, Mul(StatType.Speed, 1.2f));
            TechNode b = Node("b", TechBranch.Locomotive, 10d, Add(StatType.CargoSlots, 1f));
            TechNode after = Node("after", TechBranch.Locomotive, 10d);
            a.prerequisites.Add("root"); a.line = "Spec";
            b.prerequisites.Add("root"); b.line = "Spec";
            after.prerequisites.Add(TechTreeDef.LinePrefix + "Spec");
            Rig rig = new Rig(new List<TechNode> { root, a, b, after });

            Assert.IsFalse(rig.Tech.TryResearch("a", out _), "needs root first");
            Assert.IsFalse(rig.Tech.TryResearch("after", out _), "needs a line choice");
            Assert.IsTrue(rig.Tech.TryResearch("root", out _));
            Assert.IsTrue(rig.Tech.TryResearch("b", out _));
            Assert.IsFalse(rig.Tech.TryResearch("a", out string reason), "line already chosen");
            StringAssert.Contains("Line chosen", reason);
            Assert.IsTrue(rig.Tech.TryResearch("after", out _), "any node of the line satisfies line: prerequisite");
        }

        [Test]
        public void Capstone_UnlocksNextSet_ForLocomotiveCrafting()
        {
            Rig rig = new Rig();
            rig.Craft(rig.Loco0);
            Assert.IsFalse(rig.Tech.IsSetUnlocked(rig.Set1));
            Assert.IsNotNull(rig.Fleet.GetLocomotiveCraftBlockReason(rig.Loco1));

            Assert.IsTrue(rig.Tech.TryResearch("capstone", out string msg), msg);
            Assert.IsTrue(rig.Tech.IsSetUnlocked(rig.Set1));
            Assert.IsNull(rig.Fleet.GetLocomotiveCraftBlockReason(rig.Loco1));
        }

        [Test]
        public void OlderLocomotive_CannotPullNewerTierWagons_ButNewerCanPullOlder()
        {
            Rig rig = new Rig();
            TrainState t0 = rig.Craft(rig.Loco0);
            rig.Tech.TryResearch("capstone", out _);
            TrainState t1 = rig.Craft(rig.Loco1);

            Assert.IsFalse(rig.Fleet.TryBuyWagon(t0.id, rig.Coach1, out string reason));
            StringAssert.Contains("Tier 1", reason);
            Assert.IsTrue(rig.Fleet.TryBuyWagon(t1.id, rig.Coach1, out reason), reason);
            Assert.IsTrue(rig.Fleet.TryBuyWagon(t1.id, rig.Coach0, out reason), reason);
        }

        [Test]
        public void LockedSet_WagonsCannotBeBought()
        {
            Rig rig = new Rig();
            rig.Craft(rig.Loco0);
            // Even with a Tier 1 loco hand-placed, the set itself is still locked.
            TrainState fake = rig.Fleet.Trains[0];
            fake.locomotiveId = rig.Loco1.Id;
            Assert.IsFalse(rig.Fleet.TryBuyWagon(fake.id, rig.Coach1, out string reason));
            StringAssert.Contains("locked", reason);
        }

        [Test]
        public void SlotsPerCategory_AreEnforced_AndTechCanAddSlots()
        {
            TechNode extra = Node("extra_cargo", TechBranch.Locomotive, 10d, Add(StatType.CargoSlots, 1f));
            Rig rig = new Rig(new List<TechNode> { extra });
            TrainState t = rig.Craft(rig.Loco0); // 2 passenger + 1 cargo

            Assert.IsTrue(rig.Fleet.TryBuyWagon(t.id, rig.Box0, out _));
            Assert.IsFalse(rig.Fleet.TryBuyWagon(t.id, rig.Box0, out string reason));
            StringAssert.Contains("cargo", reason);
            Assert.IsTrue(rig.Fleet.TryBuyWagon(t.id, rig.Coach0, out _), "passenger slots are separate");

            rig.Tech.TryResearch("extra_cargo", out _);
            Assert.AreEqual(2, rig.Fleet.GetStats(t).CargoSlots);
            Assert.IsTrue(rig.Fleet.TryBuyWagon(t.id, rig.Box0, out reason), reason);
        }

        [Test]
        public void PassengerBranch_AffectsOnlyThatSetsPassengerWagons()
        {
            Rig rig = new Rig();
            rig.Tech.TryResearch("capstone", out _);
            TrainState t1 = rig.Craft(rig.Loco1);
            rig.Fleet.TryBuyWagon(t1.id, rig.Coach0, out _); // 10 seats, Tier 0
            rig.Fleet.TryBuyWagon(t1.id, rig.Coach1, out _); // 20 seats, Tier 1
            Assert.AreEqual(30f, rig.Fleet.GetStats(t1).PassengerCapacity, 1e-3);

            Assert.IsTrue(rig.Tech.TryResearch("t1_seats", out string msg), msg);
            Assert.AreEqual(10f + 30f, rig.Fleet.GetStats(t1).PassengerCapacity, 1e-3, "x1.5 only on the Tier 1 coach");
        }

        [Test]
        public void CraftingLocomotive_StartsNewSelectedTrain_UpToLimit()
        {
            Rig rig = new Rig(maxTrains: 2);
            TrainState a = rig.Craft(rig.Loco0);
            BigNumber before = rig.Wallet.Money;
            TrainState b = rig.Craft(rig.Loco0);

            Assert.AreEqual(2, rig.Fleet.Trains.Count);
            Assert.AreNotEqual(a.id, b.id);
            Assert.AreEqual(b.id, rig.Fleet.SelectedTrainId, "new line is selected");
            Assert.AreEqual(rig.Station.Id, b.route.stops[0]);
            Assert.IsTrue(b.docked);
            Assert.AreEqual((double)(before - new BigNumber(100d)), (double)rig.Wallet.Money, 1e-6);

            Assert.IsFalse(rig.Fleet.TryCraftLocomotive(rig.Loco0, rig.Station.Id, out string reason, out _));
            StringAssert.Contains("limit", reason);

            rig.Fleet.SelectNextTrain();
            Assert.AreEqual(a.id, rig.Fleet.SelectedTrainId, "wraps around");
        }

        [Test]
        public void ResearchRanks_SurviveSaveAndRestore()
        {
            Rig rig = new Rig();
            rig.Tech.TryResearch("capstone", out _);
            string json = rig.Tech.Capture();

            Rig fresh = new Rig();
            fresh.Tech.Restore(json);
            Assert.AreEqual(1, fresh.Tech.GetRank("capstone"));
            Assert.IsTrue(fresh.Tech.IsSetUnlocked(fresh.Set1));
        }

        [Test]
        public void TreeValidation_FindsUnknownPrerequisitesAndLoops()
        {
            TechTreeDef tree = MakeDef<TechTreeDef>("bad_tree");
            TechNode x = Node("x", TechBranch.Locomotive, 1d);
            TechNode y = Node("y", TechBranch.Locomotive, 1d);
            x.prerequisites.Add("y");
            y.prerequisites.Add("x");
            TechNode z = Node("z", TechBranch.Cargo, 1d);
            z.prerequisites.Add("missing");
            tree.SetContent(MakeDef<TrainSetDef>("s"), new List<TechNode> { x, y, z });

            List<string> errors = tree.Validate();
            Assert.IsTrue(errors.Exists(e => e.Contains("unknown node 'missing'")));
            Assert.IsTrue(errors.Exists(e => e.Contains("loop")));
        }
    }
}
