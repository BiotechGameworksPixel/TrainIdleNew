using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.EditorTools;
using TrainIdle.Game;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>
    /// 2026-12 playtest pass: line management (swap a locomotive / retire a line), income-based upkeep, the content
    /// fixes (model upgrades everywhere, no delivery goods as research costs, welfare 4-5, contract chain) and the
    /// widget-player pacing measured by the playtest bot on the real content.
    /// </summary>
    public class ProgressionTests
    {
        private const string DatabasePath = "Assets/_Project/Data/DefinitionDatabase.asset";
        private const string BalancePath = "Assets/_Project/Data/GameBalance.asset";

        [SetUp] public void SetUp() => EventBus.Clear();
        [TearDown] public void TearDown() => EventBus.Clear();

        // ------------------------------------------------------------------ Synthetic rig (no tech tree)

        private static void SetField(object target, string name, object value)
        {
            System.Type t = target.GetType();
            while (t != null)
            {
                FieldInfo f = t.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
                if (f != null) { f.SetValue(target, value); return; }
                t = t.BaseType;
            }
            Assert.Fail($"Field '{name}' not found on {target.GetType().Name}.");
        }

        private static T Def<T>(string id) where T : GameDefinition
        {
            T d = ScriptableObject.CreateInstance<T>();
            d.name = id;
            SetField(d, "id", id);
            SetField(d, "displayName", id);
            return d;
        }

        private sealed class Rig
        {
            public DefinitionDatabase Db;
            public GameBalance Bal;
            public LocomotiveDef Old, New, Express;
            public WagonDef Coach, Box, Flatbed;
            public StationDef A, B;
            public Wallet Wallet = new Wallet();
            public FleetManager Fleet;

            public Rig()
            {
                TrainSetDef t0 = Def<TrainSetDef>("t0");
                SetField(t0, "upgradeLimit", 6);
                TrainSetDef t1 = Def<TrainSetDef>("t1");
                SetField(t1, "tier", 1);
                SetField(t1, "upgradeLimit", 8);

                Old = Loco("old", t0, 10f, 2, 1, 100d);
                New = Loco("new", t1, 14f, 3, 2, 1000d);
                Express = Loco("express", t1, 20f, 1, 1, 1000d);
                SetField(Express, "allowedWagonKinds", new List<WagonKind> { WagonKind.Coach });

                Coach = Wagon("coach", t0, WagonCategory.Passenger, WagonKind.Coach, 10f, 40d);
                Box = Wagon("box", t0, WagonCategory.Cargo, WagonKind.Standard, 20f, 50d);
                Flatbed = Wagon("flat", t0, WagonCategory.Cargo, WagonKind.HeavyFlatbed, 30f, 60d);

                A = Def<StationDef>("a");
                B = Def<StationDef>("b");
                TrackDef tr = Def<TrackDef>("ab");
                SetField(tr, "stationA", A);
                SetField(tr, "stationB", B);
                SetField(tr, "length", 500f);

                Db = ScriptableObject.CreateInstance<DefinitionDatabase>();
                Db.SetDefinitions(new GameDefinition[] { t0, t1, Old, New, Express, Coach, Box, Flatbed, A, B, tr });
                Bal = ScriptableObject.CreateInstance<GameBalance>();
                Bal.startingMoney = 0d;
                Bal.starterLocomotive = Old;
                Bal.starterWagons = new List<WagonDef> { Coach, Coach, Box };
                Bal.starterRouteFrom = A;
                Bal.starterRouteTo = B;
                Bal.sellRefund = 0.5f;
                Bal.maxTrains = 4;
                Bal.passengerFarePerUnit = 0.05d;
                Bal.cargoRatePerUnit = 0.02d;
                Bal.baseRepairFee = 10d;
                Bal.repairCostPerInvestedMoney = 0f;
                Bal.repairMinutesOfIncome = 6f;
                Fleet = new FleetManager(Db, Bal, RailNetwork.FromDatabase(Db), Wallet);
                Fleet.EnsureStarterFleet();
            }

            private static LocomotiveDef Loco(string id, TrainSetDef set, float speed, int p, int c, double money)
            {
                LocomotiveDef l = Def<LocomotiveDef>(id);
                SetField(l, "set", set);
                SetField(l, "baseSpeed", speed);
                SetField(l, "acceleration", 5f);
                SetField(l, "wagonSlots", p + c);
                SetField(l, "passengerSlots", p);
                SetField(l, "cargoSlots", c);
                SetField(l, "craftMoney", money);
                SetField(l, "upgradeCost", new UpgradeCostCurve { baseMoney = 10d, growth = 2d });
                return l;
            }

            private static WagonDef Wagon(string id, TrainSetDef set, WagonCategory cat, WagonKind kind, float cap, double money)
            {
                WagonDef w = Def<WagonDef>(id);
                SetField(w, "set", set);
                SetField(w, "category", cat);
                SetField(w, "kind", kind);
                SetField(w, "capacity", cap);
                SetField(w, "comfort", 1f);
                SetField(w, "craftMoney", money);
                return w;
            }
        }

        [Test]
        public void ReplaceLocomotive_KeepsRouteAndWagons_TradesInTheOldOne()
        {
            Rig rig = new Rig();
            TrainState train = rig.Fleet.Trains[0];
            train.locomotiveLevel = 3; // 10 + 20 + 40 spent on upgrades
            train.condition = 0.6d;
            List<string> route = new List<string>(train.route.stops);
            rig.Wallet.Add(new BigNumber(1000d));

            Assert.AreEqual(35d + 50d, rig.Fleet.GetLocomotiveTradeInValue(train).ToDouble(), 1e-6, "half of 100 craft + 70 upgrades");
            Assert.IsTrue(rig.Fleet.TryReplaceLocomotive(train.id, rig.New, out string msg), msg);
            Assert.AreEqual("new", train.locomotiveId);
            Assert.AreEqual(0, train.locomotiveLevel, "a new locomotive starts at Lv.0");
            Assert.AreEqual(1d, train.condition, 1e-9, "…in perfect condition");
            CollectionAssert.AreEqual(route, train.route.stops, "route kept");
            Assert.AreEqual(3, train.wagons.Count, "all wagons still fit");
            Assert.AreEqual(1000d - 1000d + 85d, rig.Wallet.Money.ToDouble(), 1e-6);
            Assert.AreEqual(1, rig.Fleet.Trains.Count, "no new line");
            Assert.IsNotNull(rig.Fleet.GetReplaceLocomotiveBlockReason(train, rig.New), "can't swap in the same model");
        }

        [Test]
        public void ReplaceLocomotive_SellsWagonsThatNoLongerFit()
        {
            Rig rig = new Rig();
            TrainState train = rig.Fleet.Trains[0];
            train.wagons[2] = new WagonState { defId = "flat" }; // coach, coach, flatbed
            rig.Wallet.Add(new BigNumber(1000d));

            List<int> drop = rig.Fleet.GetWagonsDroppedByLocomotive(train, rig.Express);
            CollectionAssert.AreEqual(new[] { 1, 2 }, drop, "express: 1 passenger slot, no flatbeds");
            Assert.IsTrue(rig.Fleet.TryReplaceLocomotive(train.id, rig.Express, out string msg), msg);
            Assert.AreEqual(1, train.wagons.Count);
            Assert.AreEqual("coach", train.wagons[0].defId);
            // 1000 - 1000 + trade-in 50 + coach 20 + flatbed 30
            Assert.AreEqual(100d, rig.Wallet.Money.ToDouble(), 1e-6);
        }

        [Test]
        public void RetireLine_RefundsHalf_AndKeepsAtLeastOneLine()
        {
            Rig rig = new Rig();
            Assert.IsNotNull(rig.Fleet.GetRetireBlockReason(rig.Fleet.Trains[0]), "the only line can't be retired");
            rig.Wallet.Add(new BigNumber(100d));
            Assert.IsTrue(rig.Fleet.TryCraftLocomotive(rig.Old, "a", out string r, out TrainState second), r);
            TrainState first = rig.Fleet.Trains[0];
            double expected = rig.Fleet.GetInvestedValue(first).ToDouble() * 0.5d;
            double before = rig.Wallet.Money.ToDouble();
            Assert.IsTrue(rig.Fleet.TryRetireTrain(first.id, out r), r);
            Assert.AreEqual(1, rig.Fleet.Trains.Count);
            Assert.AreEqual(second.id, rig.Fleet.SelectedTrainId);
            Assert.AreEqual(before + expected, rig.Wallet.Money.ToDouble(), 1e-6);
        }

        [Test]
        public void Upkeep_IsPricedFromTheTrainsIncome()
        {
            Rig rig = new Rig();
            TrainState train = rig.Fleet.Trains[0];
            train.docked = true; // no mid-route surcharge
            double perMin = rig.Fleet.EstimateIncomePerMinute(train).ToDouble();
            Assert.Greater(perMin, 0d);
            train.condition = 0d;
            Assert.AreEqual(10d + 6d * perMin, rig.Fleet.GetRepairCost(train).ToDouble(), 1e-3, "full repair = fee + 6 minutes of income");
            train.condition = 0.5d;
            Assert.AreEqual((10d + 6d * perMin) * 0.5d, rig.Fleet.GetRepairCost(train).ToDouble(), 1e-3);
        }

        // ------------------------------------------------------------------ Real content

        private DefinitionDatabase db;
        private GameBalance balance;

        private void LoadAssets()
        {
            db = AssetDatabase.LoadAssetAtPath<DefinitionDatabase>(DatabasePath);
            balance = AssetDatabase.LoadAssetAtPath<GameBalance>(BalancePath);
            Assert.IsNotNull(db);
            Assert.IsNotNull(balance);
        }

        [Test]
        public void RealContent_EveryTier1PlusModelHasResearchUpgrades()
        {
            LoadAssets();
            foreach (TechTreeDef tree in db.All<TechTreeDef>())
                foreach (TechSlot s in tree.Slots)
                {
                    if (s == null || s.kind != TechSlotKind.Model || s.tier < 1) continue;
                    if (s.item is WagonDef w && w.Category == WagonCategory.Special) continue;
                    Assert.IsNotEmpty(s.upgrades, $"{s.id} has nothing to research after unlocking it");
                }
        }

        [Test]
        public void RealContent_ResearchAndCraftingOnlyCostGatherableMaterials()
        {
            LoadAssets();
            void Check(IEnumerable<ResourceAmount> list, string where)
            {
                foreach (ResourceAmount m in list)
                    if (m.resource != null)
                        Assert.AreEqual(ResourceCategory.UpgradeMaterial, m.resource.Category,
                            $"{where} costs {m.resource.Id}, which salvage never gives (it is a delivery good)");
            }
            foreach (TechTreeDef tree in db.All<TechTreeDef>())
                foreach (TechSlot s in tree.Slots)
                {
                    if (s == null) continue;
                    Check(s.materials, s.id);
                    foreach (TechUpgrade u in s.upgrades) if (u != null) Check(u.materials, u.id);
                }
            foreach (LocomotiveDef l in db.All<LocomotiveDef>()) { Check(l.CraftMaterials, l.Id); Check(l.UpgradeCost.materials, l.Id); }
            foreach (WagonDef w in db.All<WagonDef>()) { Check(w.CraftMaterials, w.Id); Check(w.UpgradeCost.materials, w.Id); }
        }

        [Test]
        public void RealContent_LateGoals_WelfareFiveAndAContractChain()
        {
            LoadAssets();
            RegionDef valley = db.All<RegionDef>().First(r => r.Id == "pine_valley");
            Assert.AreEqual(5, valley.WelfareLevels.Count, "Welfare 1-5");
            for (int i = 1; i < valley.WelfareLevels.Count; i++)
                Assert.Greater(valley.WelfareLevels[i].cargoRequired, valley.WelfareLevels[i - 1].cargoRequired * 3d, "each level is a bigger goal");
            foreach (LocomotiveDef l in db.All<LocomotiveDef>().Where(l => l.Set != null && l.Set.Tier >= 4))
                Assert.GreaterOrEqual(l.CraftMinWelfare, 4, $"{l.Id}: Tier 4 needs Welfare 4");

            List<QuestDef> quests = db.All<QuestDef>().ToList();
            Assert.GreaterOrEqual(quests.Count, 18, "contracts from the first hour to the Electric era");
            Assert.IsTrue(quests.Any(q => q.Id == "golden_spike"), "a final contract");
            foreach (QuestDef q in quests)
                foreach (QuestDef pre in q.Prerequisites)
                    Assert.IsNotNull(pre, $"{q.Id} has a missing prerequisite");
            foreach (QuestDef q in quests.Where(q => q.Objectives.Any(o => o.type == ObjectiveType.ReachManagerLevel)))
                Assert.IsTrue(q.Objectives.All(o => o.amount > 0), q.Id);
        }

        // ------------------------------------------------------------------ Pacing (playtest bot)

        /// <summary>
        /// The widget player (open 9 h a day, a glance every 20 min, closed overnight with capped offline progress) on the
        /// real content. Targets from the 2026-12 playtest; update them together with docs/ROADMAP.md.
        /// </summary>
        [Test]
        public void WidgetPlayer_ReachesEachTierOnSchedule()
        {
            PlaytestProfile p = PlaytestProfile.WidgetWorker;
            p.days = 4;
            PlaytestBot.Report r = PlaytestBot.Run(p, (ctx, rep) =>
            {
                Assert.IsFalse(ctx.Fleet.Trains.Any(t => ctx.Fleet.GetLocomotive(t).Set.Tier == 0), "an old Tier 0 line was never replaced");
            });
            double H(string key) => r.FirstAt.TryGetValue(key, out double s) ? s / 3600d : double.PositiveInfinity;
            string log = r.ToMarkdown();

            Assert.That(H("line:2"), Is.LessThan(0.5d), "second line in the first half hour\n" + log);
            Assert.That(H("researched:iron_mare"), Is.InRange(1d, 4d), "Tier 1\n" + log);
            Assert.That(H("researched:steel_duke"), Is.InRange(3d, 10d), "Tier 2 on day 1\n" + log);
            Assert.That(H("researched:diesel_engines"), Is.InRange(10d, 42d), "Diesel era by day 2\n" + log);
            Assert.That(H("loco:diesel_workhorse"), Is.InRange(21d, 63d), "first Diesel line on day 2-3\n" + log);
            Assert.That(H("researched:electrification"), Is.InRange(42d, 84d), "Electrification on day 3-4\n" + log);
            Assert.That(H("welfare:5"), Is.GreaterThan(84d), "Welfare 5 is a late goal\n" + log);
            Assert.Less(r.ResearchSlotSecondsIdle / r.ResearchSlotSecondsTotal, 0.4d, "research slots mostly busy\n" + log);
        }
    }
}
