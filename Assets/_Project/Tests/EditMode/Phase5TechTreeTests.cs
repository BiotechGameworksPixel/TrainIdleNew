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
    /// <summary>
    /// Phase 5b: HOI4-style research tabs. Slots unlock crafting, upgrades live inside slots, timed research in slots,
    /// eras / exclusive groups / any-of / requirements, milestone rewards, obsolescence, per-model caps and wagon kinds,
    /// tier rule, slots per category, save migration, validation and the shared layout.
    /// </summary>
    public class Phase5TechTreeTests
    {
        // ------------------------------------------------------------------ Helpers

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

        private static TechSlot Slot(string id, GameDefinition item, string lane, int tier, double cost = 100d, params string[] prereqs) => new TechSlot
        {
            id = id, item = item, kind = item != null ? TechSlotKind.Model : TechSlotKind.Milestone, displayName = item == null ? id : null,
            laneId = lane, tier = tier, moneyCost = cost, researchSeconds = 0f, prerequisites = new List<string>(prereqs),
        };

        private static TechUpgrade Up(string id, double cost, params StatModifier[] effects) => new TechUpgrade
        {
            id = id, displayName = id, moneyCost = cost, moneyGrowth = 2d, maxRank = 1, researchSeconds = 0f,
            effects = new List<StatModifier>(effects),
        };

        private static List<TechLane> Lanes(params string[] ids)
        {
            List<TechLane> list = new List<TechLane>();
            for (int i = 0; i < ids.Length; i++) list.Add(new TechLane { id = ids[i], title = ids[i], column = i });
            return list;
        }

        private static List<TechTierRow> Tiers(int count)
        {
            List<TechTierRow> list = new List<TechTierRow>();
            for (int i = 0; i < count; i++) list.Add(new TechTierRow { tier = i, label = $"T{i}" });
            return list;
        }

        /// <summary>
        /// Locomotives tab: loco0 (start) → loco1, plus lanes a/b/c for extra slots.
        /// Passenger tab: coach0 (start), coach1 (needs loco1 researched — cross-tab requirement).
        /// Cargo tab: box0 (start).
        /// </summary>
        private sealed class Rig
        {
            public TrainSetDef Set0, Set1;
            public LocomotiveDef Loco0, Loco1, LocoX, LocoY;
            public WagonDef Coach0, Box0, Coach1, Tanker0;
            public StationDef Station;
            public TechTreeDef LocoTree, PassTree, CargoTree;
            public List<TechSlot> LocoSlots, PassSlots, CargoSlots;
            public List<TechEra> Eras = new List<TechEra>();
            public GameBalance Balance;
            public Wallet Wallet;
            public InventoryManager Inventory;
            public FleetManager Fleet;
            public TechTreeManager Tech;
            public DefinitionDatabase Db;

            public Rig(int maxTrains = 3, int researchSlots = 2, Action<Rig> customize = null)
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
                LocoX = MakeLoco("locox", Set1, 2, 2, 100d);
                LocoY = MakeLoco("locoy", Set1, 2, 2, 100d);
                Coach0 = MakeWagon("coach0", Set0, WagonCategory.Passenger, WagonKind.Coach, 10f);
                Box0 = MakeWagon("box0", Set0, WagonCategory.Cargo, WagonKind.Standard, 10f);
                Tanker0 = MakeWagon("tanker0", Set0, WagonCategory.Cargo, WagonKind.LiquidTanker, 10f);
                Coach1 = MakeWagon("coach1", Set1, WagonCategory.Passenger, WagonKind.Coach, 20f);
                Station = MakeDef<StationDef>("station_a");

                TechSlot s0 = Slot("loco0", Loco0, "std", 0);
                s0.researchedAtStart = true;
                LocoSlots = new List<TechSlot> { s0, Slot("loco1", Loco1, "std", 1, 200d, "loco0") };
                TechSlot c0 = Slot("coach0", Coach0, "coach", 0);
                c0.researchedAtStart = true;
                TechSlot c1 = Slot("coach1", Coach1, "coach", 1, 50d, "coach0");
                c1.requirements.Add(new TechRequirement { type = TechRequirementType.SlotResearched, text = "loco1" });
                PassSlots = new List<TechSlot> { c0, c1 };
                TechSlot b0 = Slot("box0", Box0, "box", 0);
                b0.researchedAtStart = true;
                TechSlot t0 = Slot("tanker0", Tanker0, "tank", 0);
                t0.researchedAtStart = true;
                CargoSlots = new List<TechSlot> { b0, t0 };

                customize?.Invoke(this);

                LocoTree = MakeDef<TechTreeDef>("tree_loco");
                LocoTree.SetContent(TechTab.Locomotives, Lanes("std", "a", "b", "c"), Tiers(4), Eras, LocoSlots, 0);
                PassTree = MakeDef<TechTreeDef>("tree_pass");
                PassTree.SetContent(TechTab.PassengerWagons, Lanes("coach"), Tiers(2), null, PassSlots, 1);
                CargoTree = MakeDef<TechTreeDef>("tree_cargo");
                CargoTree.SetContent(TechTab.CargoWagons, Lanes("box", "tank"), Tiers(1), null, CargoSlots, 2);

                Db = ScriptableObject.CreateInstance<DefinitionDatabase>();
                Db.SetDefinitions(new GameDefinition[]
                {
                    Set0, Set1, Loco0, Loco1, LocoX, LocoY, Coach0, Box0, Tanker0, Coach1, Station, LocoTree, PassTree, CargoTree
                });

                Balance = ScriptableObject.CreateInstance<GameBalance>();
                Balance.maxTrains = maxTrains;
                Balance.researchSlots = researchSlots;
                Balance.wearPerDistanceUnit = 0f;
                Balance.aheadOfTimePenaltyPerTier = 0f;

                Wallet = new Wallet();
                Wallet.Add(new BigNumber(100000d));
                Inventory = new InventoryManager(Db);
                DevelopmentManager dev = new DevelopmentManager();
                RailNetwork net = new RailNetwork(new[] { Station }, null);
                Fleet = new FleetManager(Db, Balance, net, Wallet, dev, Inventory);
                Tech = new TechTreeManager(Db, Wallet, Inventory, dev);
                Tech.SetFleet(Fleet);
                Tech.SetBalance(Balance);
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

            private static WagonDef MakeWagon(string id, TrainSetDef set, WagonCategory cat, WagonKind kind, float capacity)
            {
                WagonDef w = MakeDef<WagonDef>(id);
                SetPrivateField(w, "set", set);
                SetPrivateField(w, "category", cat);
                SetPrivateField(w, "kind", kind);
                SetPrivateField(w, "capacity", capacity);
                SetPrivateField(w, "comfort", 1f);
                SetPrivateField(w, "craftMoney", 10d);
                SetPrivateField(w, "upgradeCost", new UpgradeCostCurve { baseMoney = 10d, growth = 1d });
                return w;
            }

            public TechSlot LocoSlot(string id) => LocoSlots.Find(s => s.id == id);

            public TrainState Craft(LocomotiveDef loco)
            {
                Assert.IsTrue(Fleet.TryCraftLocomotive(loco, Station.Id, out string r, out TrainState t), r);
                return t;
            }

            public void Research(string slotId)
            {
                Assert.IsTrue(Tech.TryStartSlot(slotId, out string m), m);
                Assert.IsTrue(Tech.IsSlotResearched(slotId), $"{slotId} should be researched (instant)");
            }
        }

        // ------------------------------------------------------------------ Slots unlock crafting

        [Test]
        public void StarterSlots_AreCraftable_OthersNeedResearch()
        {
            Rig rig = new Rig();
            Assert.IsTrue(rig.Tech.IsItemUnlocked(rig.Loco0));
            Assert.IsFalse(rig.Tech.IsItemUnlocked(rig.Loco1));
            StringAssert.Contains("Research", rig.Fleet.GetLocomotiveCraftBlockReason(rig.Loco1));
            Assert.AreEqual(TechSlotState.Available, rig.Tech.GetSlotState(rig.LocoTree, rig.LocoSlot("loco1")));

            BigNumber before = rig.Wallet.Money;
            rig.Research("loco1");
            Assert.AreEqual((double)(before - new BigNumber(200d)), (double)rig.Wallet.Money, 1e-6);
            Assert.IsNull(rig.Fleet.GetLocomotiveCraftBlockReason(rig.Loco1));
            Assert.IsTrue(rig.Tech.IsSetUnlocked(rig.Set1));
        }

        [Test]
        public void TimedResearch_UsesResearchSlots_RunsOffline_AndCancelRefunds()
        {
            Rig rig = new Rig(researchSlots: 1, customize: r =>
            {
                r.LocoSlot("loco1").researchSeconds = 100f;
                TechSlot x = Slot("locox", r.LocoX, "a", 1, 10d, "loco0");
                x.researchSeconds = 50f;
                r.LocoSlots.Add(x);
            });
            BigNumber start = rig.Wallet.Money;

            Assert.IsTrue(rig.Tech.TryStartSlot("loco1", out string m), m);
            Assert.AreEqual(TechSlotState.Researching, rig.Tech.GetSlotState(rig.LocoTree, rig.LocoSlot("loco1")));
            Assert.IsFalse(rig.Tech.TryStartSlot("locox", out m), "only one research slot");
            StringAssert.Contains("busy", m);

            rig.Tech.Simulate(40d);
            Assert.IsFalse(rig.Tech.IsSlotResearched("loco1"));
            Assert.AreEqual(0.4f, rig.Tech.GetActive("loco1").Progress01, 1e-3);

            Assert.IsTrue(rig.Tech.CancelResearch("loco1", out m), m);
            Assert.AreEqual((double)start, (double)rig.Wallet.Money, 1e-6, "full refund by default");

            Assert.IsTrue(rig.Tech.TryStartSlot("loco1", out m), m);
            rig.Tech.Simulate(1000d); // e.g. an offline catch-up
            Assert.IsTrue(rig.Tech.IsSlotResearched("loco1"));
            Assert.AreEqual(1, rig.Tech.FreeResearchSlots);
        }

        [Test]
        public void ResearchSpeed_AndAheadOfTimePenalty_ChangeDuration()
        {
            Rig rig = new Rig();
            TechSlot s = rig.LocoSlot("loco1");
            s.researchSeconds = 100f;
            rig.Balance.researchSpeed = 2f;
            Assert.AreEqual(50f, rig.Tech.GetSlotResearchSeconds(s), 1e-3);

            s.tier = 3; // rail level 0 → tier 3 is 2 tiers ahead
            rig.Balance.researchSpeed = 1f;
            rig.Balance.aheadOfTimePenaltyPerTier = 0.5f;
            Assert.AreEqual(2, rig.Tech.TiersAhead(s));
            Assert.AreEqual(200f, rig.Tech.GetSlotResearchSeconds(s), 1e-3);
        }

        // ------------------------------------------------------------------ Upgrades inside slots

        [Test]
        public void Upgrade_AppliesToItsModelOnly_AndRanksCompound()
        {
            Rig rig = new Rig(customize: r =>
            {
                TechUpgrade speed = Up("speed", 100d, Mul(StatType.Speed, 1.1f));
                speed.maxRank = 3;
                r.LocoSlot("loco0").upgrades.Add(speed);
            });
            TechUpgrade up = rig.LocoSlot("loco0").upgrades[0];
            rig.Research("loco1");
            TrainState t0 = rig.Craft(rig.Loco0);
            TrainState t1 = rig.Craft(rig.Loco1);
            float base0 = rig.Fleet.GetStats(t0).MaxSpeed;
            float base1 = rig.Fleet.GetStats(t1).MaxSpeed;

            Assert.AreEqual(100d, (double)rig.Tech.GetUpgradeMoneyCost(up), 1e-6);
            Assert.IsTrue(rig.Tech.TryStartUpgrade("speed", out string m), m);
            Assert.AreEqual(200d, (double)rig.Tech.GetUpgradeMoneyCost(up), 1e-6);
            Assert.IsTrue(rig.Tech.TryStartUpgrade("speed", out m), m);

            Assert.AreEqual(2, rig.Tech.GetUpgradeRank("speed"));
            Assert.AreEqual(base0 * 1.21f, rig.Fleet.GetStats(t0).MaxSpeed, 1e-3);
            Assert.AreEqual(base1, rig.Fleet.GetStats(t1).MaxSpeed, 1e-3, "other locomotive models are untouched");
        }

        [Test]
        public void WagonUpgrade_AffectsEachCopyOfThatWagon()
        {
            Rig rig = new Rig(customize: r => r.PassSlots[1].upgrades.Add(Up("seats", 10d, Mul(StatType.PassengerCapacity, 1.5f))));
            rig.Research("loco1");
            rig.Research("coach1");
            TrainState t = rig.Craft(rig.Loco1);
            Assert.IsTrue(rig.Fleet.TryBuyWagon(t.id, rig.Coach0, out string r), r); // 10 seats
            Assert.IsTrue(rig.Fleet.TryBuyWagon(t.id, rig.Coach1, out r), r);        // 20 seats
            Assert.IsTrue(rig.Fleet.TryBuyWagon(t.id, rig.Coach1, out r), r);        // 20 seats
            Assert.AreEqual(50f, rig.Fleet.GetStats(t).PassengerCapacity, 1e-3);

            Assert.IsTrue(rig.Tech.TryStartUpgrade("seats", out string m), m);
            Assert.AreEqual(10f + 30f + 30f, rig.Fleet.GetStats(t).PassengerCapacity, 1e-3);
        }

        [Test]
        public void UpgradeNeedsItsSlot_Prerequisites_AndExclusiveLines()
        {
            Rig rig = new Rig(customize: r =>
            {
                TechUpgrade root = Up("root", 10d);
                TechUpgrade a = Up("a", 10d, Mul(StatType.Speed, 1.2f));
                TechUpgrade b = Up("b", 10d, Add(StatType.CargoSlots, 1f));
                TechUpgrade after = Up("after", 10d);
                a.prerequisites.Add("root"); a.line = "Spec";
                b.prerequisites.Add("root"); b.line = "Spec";
                after.prerequisites.Add(TechTreeDef.LinePrefix + "Spec");
                r.LocoSlot("loco1").upgrades.AddRange(new[] { root, a, b, after });
            });

            Assert.IsFalse(rig.Tech.TryStartUpgrade("root", out string m), "slot not researched yet");
            StringAssert.Contains("Research", m);
            rig.Research("loco1");
            Assert.IsFalse(rig.Tech.TryStartUpgrade("a", out _), "needs root first");
            Assert.IsFalse(rig.Tech.TryStartUpgrade("after", out _), "needs a line choice");
            Assert.IsTrue(rig.Tech.TryStartUpgrade("root", out _));
            Assert.IsTrue(rig.Tech.TryStartUpgrade("b", out _));
            Assert.IsFalse(rig.Tech.TryStartUpgrade("a", out m), "line already chosen");
            StringAssert.Contains("You chose", m);
            Assert.IsTrue(rig.Tech.TryStartUpgrade("after", out m), m);
        }

        [Test]
        public void UpgradeRequiredModelLevel_IsEnforced()
        {
            Rig rig = new Rig(customize: r =>
            {
                TechUpgrade u = Up("tuned", 10d);
                u.requiredModelLevel = 2;
                r.LocoSlot("loco0").upgrades.Add(u);
            });
            TrainState t = rig.Craft(rig.Loco0);
            Assert.IsFalse(rig.Tech.TryStartUpgrade("tuned", out string m));
            StringAssert.Contains("Lv.2", m);
            Assert.IsTrue(rig.Fleet.TryUpgradeLocomotive(t.id, out m), m);
            Assert.IsTrue(rig.Fleet.TryUpgradeLocomotive(t.id, out m), m);
            Assert.IsTrue(rig.Tech.TryStartUpgrade("tuned", out m), m);
        }

        // ------------------------------------------------------------------ Unlock rules

        [Test]
        public void ExclusiveGroup_ResearchingOneLocksTheOther()
        {
            Rig rig = new Rig(customize: r =>
            {
                TechSlot x = Slot("locox", r.LocoX, "a", 1, 10d, "loco0");
                TechSlot y = Slot("locoy", r.LocoY, "b", 1, 10d, "loco0");
                x.exclusiveGroup = y.exclusiveGroup = "doctrine";
                r.LocoSlots.Add(x);
                r.LocoSlots.Add(y);
            });
            rig.Research("locox");
            Assert.IsFalse(rig.Tech.TryStartSlot("locoy", out string m));
            StringAssert.Contains("Chose", m);
        }

        [Test]
        public void AnyOfPrerequisites_NeedJustOne()
        {
            Rig rig = new Rig(customize: r =>
            {
                TechSlot x = Slot("locox", r.LocoX, "a", 2, 10d);
                x.anyOfPrerequisites.AddRange(new[] { "loco1", "missing_never" });
                r.LocoSlots.Add(x);
            });
            Assert.IsFalse(rig.Tech.TryStartSlot("locox", out string m));
            StringAssert.Contains("one of", m);
            rig.Research("loco1");
            rig.Research("locox");
        }

        [Test]
        public void EraGate_BlocksItsTiersUntilTheMilestone_AndRevealSilhouette()
        {
            Rig rig = new Rig(customize: r =>
            {
                TechSlot gate = Slot("diesel_engines", null, "std", 2, 10d, "loco0");
                TechSlot x = Slot("locox", r.LocoX, "a", 2, 10d, "loco0");
                x.reveal = TechReveal.Silhouette;
                r.LocoSlots.Add(gate);
                r.LocoSlots.Add(x);
                r.Eras.Add(new TechEra { id = "diesel", title = "Diesel", fromTier = 2, toTier = 3, gateSlotId = "diesel_engines" });
            });
            TechSlot locox = rig.LocoSlot("locox");
            Assert.IsFalse(rig.Tech.TryStartSlot("locox", out string m));
            StringAssert.Contains("Diesel", m);
            Assert.AreEqual(TechSlotState.Locked, rig.Tech.GetSlotState(rig.LocoTree, locox),
                "prerequisites met, only the era is missing → shown as locked, not silhouette");

            rig.Research("diesel_engines");
            Assert.AreEqual(TechSlotState.Available, rig.Tech.GetSlotState(rig.LocoTree, locox));
        }

        [Test]
        public void UnknownModels_ShowOnlyOnceADirectlyConnectedOneIsResearched()
        {
            Rig rig = new Rig(customize: r =>
            {
                r.LocoSlots.Add(Slot("near", r.LocoX, "a", 2, 10d, "loco1"));
                r.LocoSlots.Add(Slot("far", null, "std", 3, 10d, "near"));
                TechSlot open = Slot("open", null, "b", 3, 10d, "near");
                open.reveal = TechReveal.Always;
                r.LocoSlots.Add(open);
            });
            TechSlotState State(string id) => rig.Tech.GetSlotState(rig.LocoTree, rig.LocoSlot(id));

            Assert.AreEqual(TechSlotState.Available, State("loco1"), "next to the first locomotive");
            Assert.AreEqual(TechSlotState.Silhouette, State("near"), "loco1 can be researched, but isn't yet");
            Assert.AreEqual(TechSlotState.Silhouette, State("far"));
            Assert.AreEqual(TechSlotState.Locked, State("open"), "set to be readable from the start");
            Assert.IsFalse(rig.Tech.IsKnown("near"));
            Assert.IsFalse(rig.Tech.TryStartSlot("near", out _));

            rig.Research("loco1");
            Assert.IsTrue(rig.Tech.IsKnown("near"));
            Assert.AreEqual(TechSlotState.Silhouette, State("far"), "two steps away stays unknown");
        }

        [Test]
        public void Lines_StartAndEndAtTheirBoxes_AndDifferentOnesNeverLieOnEachOther()
        {
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:TechTreeDef"))
            {
                TechTreeDef tree = UnityEditor.AssetDatabase.LoadAssetAtPath<TechTreeDef>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                TechTreeLayout layout = TechTreeLayout.Build(tree);
                TechTreeLinks links = TechTreeLinks.From(tree, layout);
                int wanted = 0, found = 0;
                foreach (TechSlot s in tree.Slots) wanted += s.prerequisites.FindAll(p => tree.FindSlot(p) != null).Count + s.anyOfPrerequisites.FindAll(p => tree.FindSlot(p) != null).Count;

                List<(TechTreeLinks.Line line, int y, int from, int to)> level = new List<(TechTreeLinks.Line, int, int, int)>();
                foreach (TechTreeLinks.Line line in links.Lines)
                    foreach (TechTreeLinks.Branch b in line.branches)
                    {
                        found++;
                        Rect Grown(string id)
                        {
                            Rect r = layout.SlotRect(tree.FindSlot(id));
                            return Rect.MinMaxRect(r.xMin / layout.ArtPixel - 1f, r.yMin / layout.ArtPixel - 1f, r.xMax / layout.ArtPixel + 1f, r.yMax / layout.ArtPixel + 1f);
                        }
                        Assert.IsTrue(Grown(line.parent).Contains((Vector2)b.points[0]), $"{line.parent} → {b.child} starts at its box");
                        Assert.IsTrue(Grown(b.child).Contains((Vector2)b.points[b.points.Count - 1]), $"{line.parent} → {b.child} ends at its box");
                        for (int k = 1; k < b.points.Count; k++)
                        {
                            Vector2Int p = b.points[k - 1], q = b.points[k];
                            Assert.IsTrue(p.x == q.x || p.y == q.y, "only level or upright");
                            if (p.y == q.y) level.Add((line, p.y, Mathf.Min(p.x, q.x), Mathf.Max(p.x, q.x)));
                        }
                    }
                Assert.AreEqual(wanted, found, $"every connection of {tree.name} has a line");
                foreach (var a in level)
                    foreach (var b in level)
                        if (a.line.parent != b.line.parent && a.from <= b.to && b.from <= a.to)
                            Assert.GreaterOrEqual(Mathf.Abs(a.y - b.y), 3, $"{tree.name}: {a.line.parent} and {b.line.parent}");

                Color32[] picture = links.Paint(_ => true, _ => true, TechTreeLinks.Colors.Default);
                Assert.AreEqual(links.Width * links.Height, picture.Length);
            }
        }

        [Test]
        public void Requirements_CrossTabSlot_TrainLines_AndModelOwned()
        {
            Rig rig = new Rig(customize: r =>
            {
                TechSlot x = Slot("locox", r.LocoX, "a", 1, 10d, "loco0");
                x.requirements.Add(new TechRequirement { type = TechRequirementType.TrainLines, intValue = 2 });
                x.requirements.Add(new TechRequirement { type = TechRequirementType.ModelOwned, model = r.Box0, intValue = 1 });
                r.LocoSlots.Add(x);
            });

            Assert.IsFalse(rig.Tech.TryStartSlot("coach1", out string m), "Iron coach needs the Tier 1 locomotive researched");
            rig.Research("loco1");
            rig.Research("coach1");

            TrainState t = rig.Craft(rig.Loco0);
            Assert.IsFalse(rig.Tech.TryStartSlot("locox", out m));
            rig.Craft(rig.Loco0);
            Assert.IsFalse(rig.Tech.TryStartSlot("locox", out m), "still needs a box0");
            Assert.IsTrue(rig.Fleet.TryBuyWagon(t.id, rig.Box0, out m), m);
            rig.Research("locox");
        }

        [Test]
        public void Milestones_GrantTrainLinesAndResearchSlots()
        {
            Rig rig = new Rig(maxTrains: 1, researchSlots: 1, customize: r =>
            {
                TechSlot m = Slot("telegraph", null, "a", 1, 10d, "loco0");
                m.grantsResearchSlots = 1;
                m.grantsTrainLines = 2;
                r.LocoSlots.Add(m);
            });
            Assert.AreEqual(1, rig.Fleet.MaxTrains);
            Assert.AreEqual(1, rig.Tech.ResearchSlotCount);
            rig.Research("telegraph");
            Assert.AreEqual(3, rig.Fleet.MaxTrains);
            Assert.AreEqual(2, rig.Tech.ResearchSlotCount);
        }

        [Test]
        public void Obsoletes_BlocksNewCrafting_ButNotRunningTrains()
        {
            Rig rig = new Rig(customize: r => r.LocoSlot("loco1").obsoletes.Add("loco0"));
            TrainState old = rig.Craft(rig.Loco0);
            rig.Research("loco1");
            Assert.IsTrue(rig.Tech.IsItemObsolete(rig.Loco0, out string by));
            Assert.AreEqual("loco1", by);
            Assert.IsNotNull(rig.Fleet.GetLocomotiveCraftBlockReason(rig.Loco0));
            Assert.AreSame(old, rig.Fleet.Trains[0], "the running Tier 0 line keeps going");
        }

        // ------------------------------------------------------------------ Per-model settings

        [Test]
        public void LevelCapOverride_BeatsTheSetCap()
        {
            Rig rig = new Rig();
            Assert.AreEqual(6, rig.Fleet.GetUpgradeLimit(rig.Loco0));
            SetPrivateField(rig.Loco0, "levelCapOverride", 9);
            Assert.AreEqual(9, rig.Fleet.GetUpgradeLimit(rig.Loco0));
            SetPrivateField(rig.Coach0, "levelCapOverride", 3);
            Assert.AreEqual(3, rig.Fleet.GetUpgradeLimit(rig.Coach0));
        }

        [Test]
        public void AllowedWagonKinds_LimitWhatALocomotiveCanPull()
        {
            Rig rig = new Rig();
            SetPrivateField(rig.Loco0, "allowedWagonKinds", new List<WagonKind> { WagonKind.Standard, WagonKind.Coach });
            TrainState t = rig.Craft(rig.Loco0);
            Assert.IsTrue(rig.Fleet.TryBuyWagon(t.id, rig.Box0, out string r), r);
            SetPrivateField(rig.Loco0, "cargoSlots", 3);
            Assert.IsFalse(rig.Fleet.TryBuyWagon(t.id, rig.Tanker0, out r));
            Assert.IsNotNull(r);
        }

        [Test]
        public void OlderLocomotive_CannotPullNewerTierWagons_ButNewerCanPullOlder()
        {
            Rig rig = new Rig();
            TrainState t0 = rig.Craft(rig.Loco0);
            rig.Research("loco1");
            rig.Research("coach1");
            TrainState t1 = rig.Craft(rig.Loco1);

            Assert.IsFalse(rig.Fleet.TryBuyWagon(t0.id, rig.Coach1, out string reason));
            StringAssert.Contains("Tier 1", reason);
            Assert.IsTrue(rig.Fleet.TryBuyWagon(t1.id, rig.Coach1, out reason), reason);
            Assert.IsTrue(rig.Fleet.TryBuyWagon(t1.id, rig.Coach0, out reason), reason);
        }

        [Test]
        public void UnresearchedWagon_CannotBeBought()
        {
            Rig rig = new Rig();
            rig.Research("loco1");
            TrainState t1 = rig.Craft(rig.Loco1);
            Assert.IsFalse(rig.Fleet.TryBuyWagon(t1.id, rig.Coach1, out string reason));
            StringAssert.Contains("Research", reason);
        }

        [Test]
        public void SlotsPerCategory_AreEnforced_AndAnUpgradeCanAddSlots()
        {
            Rig rig = new Rig(customize: r => r.LocoSlot("loco0").upgrades.Add(Up("extra_cargo", 10d, Add(StatType.CargoSlots, 1f))));
            TrainState t = rig.Craft(rig.Loco0); // 2 passenger + 1 cargo

            Assert.IsTrue(rig.Fleet.TryBuyWagon(t.id, rig.Box0, out _));
            Assert.IsFalse(rig.Fleet.TryBuyWagon(t.id, rig.Box0, out string reason));
            StringAssert.Contains("cargo", reason);
            Assert.IsTrue(rig.Fleet.TryBuyWagon(t.id, rig.Coach0, out _), "passenger slots are separate");

            Assert.IsTrue(rig.Tech.TryStartUpgrade("extra_cargo", out string m), m);
            Assert.AreEqual(2, rig.Fleet.GetStats(t).CargoSlots);
            Assert.IsTrue(rig.Fleet.TryBuyWagon(t.id, rig.Box0, out reason), reason);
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
            StringAssert.Contains("No free train line", reason);

            rig.Fleet.SelectNextTrain();
            Assert.AreEqual(a.id, rig.Fleet.SelectedTrainId, "wraps around");
        }

        // ------------------------------------------------------------------ Saves

        [Test]
        public void ResearchedSlots_Ranks_AndActiveProjects_SurviveSaveAndRestore()
        {
            Action<Rig> setup = r =>
            {
                r.LocoSlot("loco0").upgrades.Add(Up("speed", 10d, Mul(StatType.Speed, 1.1f)));
                TechSlot x = Slot("locox", r.LocoX, "a", 1, 10d, "loco0");
                x.researchSeconds = 100f;
                r.LocoSlots.Add(x);
            };
            Rig rig = new Rig(customize: setup);
            rig.Research("loco1");
            Assert.IsTrue(rig.Tech.TryStartUpgrade("speed", out string m), m);
            Assert.IsTrue(rig.Tech.TryStartSlot("locox", out m), m);
            rig.Tech.Simulate(30d);
            string json = rig.Tech.Capture();

            Rig fresh = new Rig(customize: setup);
            fresh.Tech.Restore(json);
            Assert.IsTrue(fresh.Tech.IsSlotResearched("loco1"));
            Assert.AreEqual(1, fresh.Tech.GetUpgradeRank("speed"));
            Assert.IsTrue(fresh.Tech.IsResearching("locox"));
            fresh.Tech.Simulate(70d);
            Assert.IsTrue(fresh.Tech.IsSlotResearched("locox"));
        }

        [Test]
        public void OldPhase5Save_MigratesThroughLegacyNodeIds()
        {
            Rig rig = new Rig(customize: r =>
            {
                r.LocoSlot("loco1").legacyNodeIds.Add("t0_capstone");
                r.LocoSlot("loco0").upgrades.Add(Up("t0_firebox", 10d, Mul(StatType.Speed, 1.1f)));
            });
            // Phase 5 saves only had node ids and ranks.
            rig.Tech.Restore("{\"nodeIds\":[\"t0_capstone\",\"t0_firebox\"],\"ranks\":[1,2]}");
            Assert.IsTrue(rig.Tech.IsSlotResearched("loco1"), "old capstone → Tier 1 locomotive slot");
            Assert.AreEqual(2, rig.Tech.GetUpgradeRank("t0_firebox"), "old node → upgrade with the same id");
            Assert.IsTrue(rig.Tech.IsItemUnlocked(rig.Loco1));
        }

        // ------------------------------------------------------------------ Validation & layout

        [Test]
        public void TreeValidation_FindsProblems()
        {
            LocomotiveDef loco = MakeDef<LocomotiveDef>("l");
            WagonDef coach = MakeDef<WagonDef>("w");
            TechTreeDef tree = MakeDef<TechTreeDef>("bad_tree");
            TechSlot x = Slot("x", loco, "lane", 0, 1d, "y");
            TechSlot y = Slot("y", null, "lane", 1, 1d, "x");
            TechSlot z = Slot("z", null, "lane", 1, 1d, "missing");
            TechSlot w = Slot("w", coach, "nowhere", 5, 1d);
            tree.SetContent(TechTab.Locomotives, Lanes("lane"), Tiers(2), null, new List<TechSlot> { x, y, z, w });

            List<string> errors = tree.Validate();
            Assert.IsTrue(errors.Exists(e => e.Contains("unknown slot 'missing'")), "unknown prerequisite");
            Assert.IsTrue(errors.Exists(e => e.Contains("loop")), "loop");
            Assert.IsTrue(errors.Exists(e => e.Contains("share the same cell")), "y and z share a cell");
            Assert.IsTrue(errors.Exists(e => e.Contains("unknown lane")), "unknown lane");
            Assert.IsTrue(errors.Exists(e => e.Contains("has no row")), "tier without a row");
            Assert.IsTrue(errors.Exists(e => e.Contains("only hold locomotives")), "wagon on the locomotive tab");
        }

        [Test]
        public void TreeZoom_StepsKeepLettersOnWholeScreenPixels()
        {
            foreach (float scale in new[] { 0.5f, 0.8f, 1f, 1.2f, 1.5f, 2f, 2.5f })
            {
                List<float> steps = TrainIdle.Game.UI.TechTreeGridView.ZoomSteps(2f, scale, 0.3f, 2f);
                CollectionAssert.IsOrdered(steps);
                CollectionAssert.AllItemsAreUnique(steps);
                Assert.Contains(1f, steps, $"{scale}: the normal size");
                Assert.Less(steps[0], 1f, $"{scale}: further away");
                Assert.Greater(steps[steps.Count - 1], 1f, $"{scale}: closer");
                foreach (float z in steps)
                {
                    if (z == 1f || z == 0.5f || z == 1.5f) continue; // the UI's own size and the extra steps of a small screen
                    float pixels = TrainIdle.Game.UI.PixelText.UnitsPerFontPixel(0.8f * z, 2.5f, scale) * scale;
                    Assert.AreEqual(Mathf.Round(pixels), pixels, 1e-3f, $"{scale} at {z}");
                }
            }
            CollectionAssert.AreEqual(new[] { 0.333f, 0.667f, 1f, 1.333f, 1.667f, 2f },
                TrainIdle.Game.UI.TechTreeGridView.ZoomSteps(2f, 1.5f, 0.3f, 2f).ConvertAll(z => Mathf.Round(z * 1000f) / 1000f));
        }

        [Test]
        public void TreeBoxes_HaveTheSizeOfTheLayout()
        {
            GameObject card = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(TrainIdle.EditorTools.WidgetHudBuilder.TechCardPrefabPath);
            TechTreeLayout layout = new TechTreeLayout();
            layout.SetArtPixel(2.5f);
            Assert.AreEqual(new Vector2(layout.CellWidth, layout.CellHeight), ((RectTransform)card.transform).sizeDelta);
        }

        [Test]
        public void Layout_PutsEraHeaderAboveItsTier_AndCellLookupRoundTrips()
        {
            Rig rig = new Rig(customize: r =>
            {
                r.LocoSlots.Add(Slot("gate", null, "std", 2, 1d, "loco1"));
                r.LocoSlots.Add(Slot("locox", r.LocoX, "b", 2, 1d, "loco1"));
                r.Eras.Add(new TechEra { id = "e", title = "Era", fromTier = 2, toTier = 3, gateSlotId = "gate" });
            });
            TechTreeLayout layout = TechTreeLayout.Build(rig.LocoTree);
            float gap = layout.RowTop(2) - layout.RowTop(1);
            Assert.AreEqual(layout.CellHeight + layout.GapY + layout.EraHeaderHeight, gap, 1e-3, "era header strip inserted");

            Rect gateRect = layout.SlotRect(rig.LocoSlot("gate"));
            Assert.Less(gateRect.yMax, layout.RowTop(2) + 0.01f, "gate milestone sits in the header, above the tier row");

            Rect cell = layout.SlotRect(rig.LocoSlot("locox"));
            Assert.IsTrue(layout.TryCellAt(cell.center, out int tier, out int col));
            Assert.AreEqual(2, tier);
            Assert.AreEqual(2, col);
            Assert.IsTrue(rig.LocoTree.Validate().TrueForAll(e => !e.Contains("same cell")), "gate is not in a cell");
        }
    }
}
