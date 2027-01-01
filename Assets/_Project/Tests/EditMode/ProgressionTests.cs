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
                Bal.swapKeepsLevels = 0f; // tests that want it switch it on
                Bal.maxTrains = 4;
                Bal.passengerFarePerUnit = 0.05d;
                Bal.cargoRatePerUnit = 0.02d;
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
        public void ReplaceLocomotive_KeepsRouteAndWagons_AndTheOldOne()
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
            Assert.AreEqual(0d, rig.Wallet.Money.ToDouble(), 1e-6, "nothing is traded in");
            SpareLocomotive old = rig.Fleet.SpareLocomotives.Single();
            Assert.AreEqual("old", old.defId);
            Assert.AreEqual(3, old.level);
            Assert.AreEqual(0.6d, old.condition, 1e-9, "as worn as it was");
            Assert.AreEqual(85d, rig.Fleet.GetSellValue(old).ToDouble(), 1e-6);
            Assert.AreEqual(1, rig.Fleet.Trains.Count, "no new line");
            Assert.IsNotNull(rig.Fleet.GetReplaceLocomotiveBlockReason(train, rig.New), "can't swap in the same model");
        }

        [Test]
        public void ReplaceLocomotive_KeepsPartOfTheLevel_AndPaysBackOnlyTheRest()
        {
            Rig rig = new Rig();
            rig.Bal.swapKeepsLevels = 0.67f;
            TrainState train = rig.Fleet.Trains[0];
            train.locomotiveLevel = 6; // 10 + 20 + 40 + 80 + 160 + 320
            rig.Wallet.Add(new BigNumber(1000d));

            Assert.AreEqual(4, rig.Fleet.GetLevelAfterSwap(train, rig.New), "two thirds of Lv.6");
            Assert.AreEqual(4, rig.Fleet.SketchWithLocomotive(train, rig.New).locomotiveLevel, "the Shop preview shows the same level");
            Assert.AreEqual(50d + 240d, rig.Fleet.GetLocomotiveTradeInValue(train).ToDouble(), 1e-6, "half of 100 craft + the two levels that are lost");
            Assert.IsTrue(rig.Fleet.TryReplaceLocomotive(train.id, rig.New, out string msg), msg);
            Assert.AreEqual(4, train.locomotiveLevel);
            Assert.AreEqual(290d, rig.Fleet.GetSellValue(rig.Fleet.SpareLocomotives.Single()).ToDouble(), 1e-6);
            Assert.IsTrue(rig.Fleet.TrySellSpare(rig.Fleet.SpareLocomotives.Single()));
            Assert.AreEqual(290d, rig.Wallet.Money.ToDouble(), 1e-6);
            Assert.AreEqual(0, rig.Fleet.SpareLocomotives.Count);

            // The levels it took over were never paid for on this locomotive, so they are not paid back later either.
            Assert.AreEqual(500d, rig.Fleet.GetLocomotiveTradeInValue(train).ToDouble(), 1e-6, "only half of its 1000 craft price");
        }

        [Test]
        public void ReplaceLocomotive_KeepsWagonsThatNoLongerFit()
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
            Assert.AreEqual(0d, rig.Wallet.Money.ToDouble(), 1e-6);
            CollectionAssert.AreEqual(new[] { "coach", "flat" }, rig.Fleet.SpareWagons.Select(w => w.defId));
            foreach (WagonState w in rig.Fleet.SpareWagons.ToList()) Assert.IsTrue(rig.Fleet.TrySellSpare(w));
            Assert.AreEqual(50d, rig.Wallet.Money.ToDouble(), 1e-6, "coach 20 + flatbed 30");
        }

        [Test]
        public void Spares_SwitchBackAndForth_KeepTheirLevelAndWear_AndMakeNoFreeLevels()
        {
            Rig rig = new Rig();
            rig.Bal.swapKeepsLevels = 0.67f;
            TrainState train = rig.Fleet.Trains[0];
            train.locomotiveLevel = 6;
            train.condition = 0.7d;
            rig.Wallet.Add(new BigNumber(3000d));
            Assert.IsTrue(rig.Fleet.TryReplaceLocomotive(train.id, rig.New, out string r), r);
            train.condition = 0.9d;

            Assert.IsTrue(rig.Fleet.TryUseSpare(train.id, rig.Fleet.SpareLocomotives.Single(), out r), r);
            Assert.AreEqual("old", train.locomotiveId);
            Assert.AreEqual(6, train.locomotiveLevel);
            Assert.AreEqual(0.7d, train.condition, 1e-9, "switching is no repair");
            SpareLocomotive t1 = rig.Fleet.SpareLocomotives.Single();
            Assert.AreEqual("new", t1.defId);
            Assert.AreEqual(4, t1.level);
            Assert.AreEqual(500d, rig.Fleet.GetSellValue(t1).ToDouble(), 1e-6);

            Assert.AreEqual(0, rig.Fleet.GetLevelAfterSwap(train, rig.Express), "its levels already moved on once");
            train.locomotiveLevel = 6 + 3;
            Assert.AreEqual(2, rig.Fleet.GetLevelAfterSwap(train, rig.Express), "only the three new ones count");
        }

        [Test]
        public void SpareWagon_ComesOffAndGoesOnAgain_WithItsLevel_AndIsSaved()
        {
            Rig rig = new Rig();
            TrainState train = rig.Fleet.Trains[0];
            train.wagons[0].level = 2;
            Assert.IsTrue(rig.Fleet.TryTakeOffWagon(train.id, 0, out string r), r);
            Assert.AreEqual(2, train.wagons.Count);
            Assert.AreEqual(0d, rig.Wallet.Money.ToDouble(), 1e-9);

            FleetManager loaded = new FleetManager(rig.Db, rig.Bal, RailNetwork.FromDatabase(rig.Db), rig.Wallet);
            loaded.Restore(rig.Fleet.Capture());
            WagonState spare = loaded.SpareWagons.Single();
            Assert.AreEqual(2, spare.level);
            loaded.Simulate(3600d);
            Assert.AreEqual(1, loaded.SpareWagons.Count);
            Assert.IsTrue(loaded.TryUseSpare(train.id, spare, out r), r);
            Assert.AreEqual(0, loaded.SpareWagons.Count);
            Assert.AreEqual(2, loaded.Trains[0].wagons[2].level);
            loaded.Trains[0].wagons[0].level = 1;

            loaded.Restore("{\"nextTrainId\":2,\"trains\":[]}");
            Assert.AreEqual(0, loaded.SpareWagons.Count + loaded.SpareLocomotives.Count, "a save from before there were spares");
        }

        [Test]
        public void BoughtWithoutAFreeLine_GoesToTheInventory_AndStartsALineLater()
        {
            Rig rig = new Rig();
            rig.Bal.maxTrains = 1;
            rig.Wallet.Add(new BigNumber(1000d));
            Assert.IsFalse(rig.Fleet.TryCraftLocomotive(rig.New, "a", out _, out _));
            Assert.IsTrue(rig.Fleet.TryBuySpare(rig.New, out string r), r);
            Assert.AreEqual(0d, rig.Wallet.Money.ToDouble(), 1e-6);
            SpareLocomotive spare = rig.Fleet.FindSpare(rig.New);
            Assert.IsNotNull(spare);
            Assert.IsFalse(rig.Fleet.TryStartLine(spare, "a", out _, out _), "no free line");
            rig.Bal.maxTrains = 2;
            Assert.IsTrue(rig.Fleet.TryStartLine(spare, "a", out r, out TrainState line), r);
            Assert.AreEqual("new", line.locomotiveId);
            Assert.AreEqual(0, rig.Fleet.SpareLocomotives.Count);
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
            // Open hours per tier (targets in docs/ROADMAP.md: 10 min, 1 h, 3 h, 6 h, 8 h). The bot's purchases fall on
            // different check-ins after small changes, so the ranges are wide.
            double Tier(int t) => r.TierOpenSeconds(t) / 3600d;
            Assert.That(Tier(0), Is.InRange(0.1d, 0.6d), "Tier 0\n" + log);
            Assert.That(Tier(1), Is.InRange(0.7d, 2.5d), "Tier 1\n" + log);
            Assert.That(Tier(2), Is.InRange(2d, 5d), "Tier 2\n" + log);
            Assert.That(Tier(3), Is.InRange(4d, 9d), "Tier 3\n" + log);
            Assert.That(Tier(4), Is.InRange(4d, 13d), "Tier 4, up to the Golden Spike contract\n" + log);
        }
    }
}
