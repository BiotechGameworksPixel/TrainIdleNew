using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.Game;
using UnityEngine;

namespace TrainIdle.Tests
{
    public class Phase3InventoryAndQuestTests
    {
        private static void SetField(object target, string fieldName, object value)
        {
            System.Type t = target.GetType();
            while (t != null)
            {
                FieldInfo f = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
                if (f != null)
                {
                    f.SetValue(target, value);
                    return;
                }
                t = t.BaseType;
            }
            Assert.Fail($"Field '{fieldName}' not found on {target.GetType().Name}.");
        }

        private static T MakeDef<T>(string id) where T : GameDefinition
        {
            T def = ScriptableObject.CreateInstance<T>();
            def.name = id;
            SetField(def, "id", id);
            SetField(def, "displayName", id);
            return def;
        }

        private sealed class Phase3Rig : System.IDisposable
        {
            public DefinitionDatabase Db;
            public GameBalance Bal;
            public TrainSetDef Set;
            public ResourceDef Crates;      // Delivery: weight 1, baseValue 1.0
            public ResourceDef Lumber;      // Delivery: weight 1, baseValue 1.5
            public ResourceDef Steel;       // UpgradeMaterial: weight 2
            public ResourceDef Gears;       // UpgradeMaterial: weight 1
            public LocomotiveDef Loco;
            public WagonDef Coach;
            public WagonDef Boxcar;         // Cargo capacity = 20
            public RegionDef Region;
            public StationDef StA, StB;
            public TrackDef TrAB;
            public QuestDef QuestSupply;
            public QuestDef QuestSalvage;
            public QuestDef QuestTurnIn;
            public TravelEventDef EventSiding;

            public Wallet Wallet;
            public DevelopmentManager Dev;
            public InventoryManager Inv;
            public RailNetwork Net;
            public FleetManager Fleet;
            public QuestManager Quests;
            public EncounterManager Encounters;

            public Phase3Rig()
            {
                EventBus.Clear();

                Set = MakeDef<TrainSetDef>("set_t1");
                SetField(Set, "tier", 1);
                SetField(Set, "upgradeLimit", 4);

                Crates = MakeDef<ResourceDef>("crates");
                SetField(Crates, "category", ResourceCategory.Delivery);
                SetField(Crates, "weightPerUnit", 1f);
                SetField(Crates, "baseValue", 1.0d);

                Lumber = MakeDef<ResourceDef>("lumber");
                SetField(Lumber, "category", ResourceCategory.Delivery);
                SetField(Lumber, "weightPerUnit", 1f);
                SetField(Lumber, "baseValue", 1.5d);

                Steel = MakeDef<ResourceDef>("steel");
                SetField(Steel, "category", ResourceCategory.UpgradeMaterial);
                SetField(Steel, "weightPerUnit", 2f);
                SetField(Steel, "baseValue", 0d);

                Gears = MakeDef<ResourceDef>("gears");
                SetField(Gears, "category", ResourceCategory.UpgradeMaterial);
                SetField(Gears, "weightPerUnit", 1f);
                SetField(Gears, "baseValue", 0d);

                Loco = MakeDef<LocomotiveDef>("loco_std");
                SetField(Loco, "set", Set);
                SetField(Loco, "role", LocomotiveRole.Standard);
                SetField(Loco, "baseSpeed", 10f);
                SetField(Loco, "acceleration", 5f);
                SetField(Loco, "wagonSlots", 4);
                SetField(Loco, "upgradeCost", new UpgradeCostCurve
                {
                    baseMoney = 40d,
                    growth = 2d,
                    materials = new List<ResourceAmount> { new ResourceAmount { resource = Steel, amount = 2L } },
                    materialGrowth = 1.5d,
                    materialsFromLevel = 1
                });

                Coach = MakeDef<WagonDef>("coach");
                SetField(Coach, "set", Set);
                SetField(Coach, "category", WagonCategory.Passenger);
                SetField(Coach, "kind", WagonKind.Coach);
                SetField(Coach, "capacity", 10f);
                SetField(Coach, "comfort", 1f);
                SetField(Coach, "craftMoney", 30d);

                Boxcar = MakeDef<WagonDef>("boxcar");
                SetField(Boxcar, "set", Set);
                SetField(Boxcar, "category", WagonCategory.Cargo);
                SetField(Boxcar, "capacity", 20f);
                SetField(Boxcar, "craftMoney", 40d);
                SetField(Boxcar, "craftMaterials", new List<ResourceAmount>
                {
                    new ResourceAmount { resource = Gears, amount = 2L }
                });

                Region = MakeDef<RegionDef>("valley");
                SetField(Region, "welfareLevels", new List<WelfareLevel>
                {
                    new WelfareLevel { cargoRequired = 100d, railLevel = 1 }
                });

                StA = MakeDef<StationDef>("st_a");
                SetField(StA, "region", Region);
                SetField(StA, "supplies", new List<ResourceDef> { Lumber });
                SetField(StA, "demands", new List<ResourceDef> { Crates });

                StB = MakeDef<StationDef>("st_b");
                SetField(StB, "region", Region);
                SetField(StB, "supplies", new List<ResourceDef> { Crates });
                SetField(StB, "demands", new List<ResourceDef> { Lumber });

                TrAB = MakeDef<TrackDef>("tr_ab");
                SetField(TrAB, "stationA", StA);
                SetField(TrAB, "stationB", StB);
                SetField(TrAB, "length", 100f);

                QuestSupply = MakeDef<QuestDef>("q_supply");
                SetField(QuestSupply, "objectives", new List<QuestObjective>
                {
                    new QuestObjective { type = ObjectiveType.DeliverResource, resource = Lumber, amount = 20L }
                });
                SetField(QuestSupply, "rewardMoney", 50d);
                SetField(QuestSupply, "rewardXp", 15);
                SetField(QuestSupply, "rewardResources", new List<ResourceAmount>
                {
                    new ResourceAmount { resource = Steel, amount = 2L }
                });

                QuestSalvage = MakeDef<QuestDef>("q_salvage_chain");
                SetField(QuestSalvage, "prerequisites", new List<QuestDef> { QuestSupply });
                SetField(QuestSalvage, "consumeGatheredResourcesOnClaim", false);
                SetField(QuestSalvage, "objectives", new List<QuestObjective>
                {
                    new QuestObjective { type = ObjectiveType.GatherResource, resource = Steel, amount = 3L }
                });
                SetField(QuestSalvage, "rewardMoney", 75d);
                SetField(QuestSalvage, "rewardXp", 20);

                QuestTurnIn = MakeDef<QuestDef>("q_turn_in");
                SetField(QuestTurnIn, "consumeGatheredResourcesOnClaim", true);
                SetField(QuestTurnIn, "objectives", new List<QuestObjective>
                {
                    new QuestObjective { type = ObjectiveType.GatherResource, resource = Gears, amount = 2L }
                });
                SetField(QuestTurnIn, "rewardMoney", 90d);

                EventSiding = MakeDef<TravelEventDef>("ev_siding");
                SetField(EventSiding, "choiceALabel", "Pry Steel");
                SetField(EventSiding, "choiceAMoneyCost", 10d);
                SetField(EventSiding, "choiceAConditionCost", 0.05f);
                SetField(EventSiding, "choiceACargoRewards", new List<ResourceAmount>
                {
                    new ResourceAmount { resource = Steel, amount = 1L }
                });
                SetField(EventSiding, "choiceBLabel", "Keep Rolling");
                SetField(EventSiding, "choiceBMoneyReward", 12d);

                Db = ScriptableObject.CreateInstance<DefinitionDatabase>();
                Db.SetDefinitions(new GameDefinition[]
                {
                    Set, Crates, Lumber, Steel, Gears, Loco, Coach, Boxcar,
                    Region, StA, StB, TrAB, QuestSupply, QuestSalvage, QuestTurnIn, EventSiding
                });

                Bal = ScriptableObject.CreateInstance<GameBalance>();
                Bal.startingMoney = 100d;
                Bal.starterLocomotive = Loco;
                Bal.starterWagons = new List<WagonDef> { Coach, Boxcar };
                Bal.starterRouteFrom = StA;
                Bal.starterRouteTo = StB;
                Bal.defaultDelivery = Crates;
                Bal.dockSeconds = 2f;
                Bal.wearPerDistanceUnit = 0f;
                Bal.overloadBufferRatio = 0.10f; // +10% overload buffer (20 -> max 22)
                Bal.demandedDeliveryBonus = 1.25f;

                Wallet = new Wallet();
                Dev = new DevelopmentManager();
                Inv = new InventoryManager(Db);
                Net = RailNetwork.FromDatabase(Db);
                Fleet = new FleetManager(Db, Bal, Net, Wallet, Dev, Inv);
                Quests = new QuestManager(Db, Wallet, Inv, Dev, Fleet);
                Encounters = new EncounterManager(Db, Bal, Wallet, Inv, Fleet, seed: 42);
            }

            public void Dispose()
            {
                Encounters?.Dispose();
                Quests?.Dispose();
                EventBus.Clear();
            }
        }

        [Test]
        public void SharedCargoCapacity_MaterialsOnTrainReduceAutoLoadedDeliveriesAndTripIncome()
        {
            using Phase3Rig rig = new Phase3Rig();
            rig.Fleet.EnsureStarterFleet(grantStartingMoney: true);
            TrainState train = rig.Fleet.Trains[0];

            // Docked at StA (supplies Lumber, weight 1): full 20/20 normal capacity loaded with Lumber
            Assert.AreEqual(20L, InventoryManager.GetTrainCargoAmount(train, "lumber"));
            BigNumber fullIncomePerMin = rig.Fleet.EstimateIncomePerMinute(train);
            train.autoStoreMaterialsAtStop = false; // this is about what happens when materials stay aboard

            // Simulate departing and completing 1 leg to StB (dockRemaining=0.5 + travel=12 => 13s)
            rig.Fleet.Simulate(13.0d);
            Assert.IsTrue(train.docked);
            Assert.AreEqual("st_b", train.route.stops[train.stopIndex]);
            // Arrived at StB: Lumber was sold, and StB auto-restocked 20x Crates
            Assert.AreEqual(0L, InventoryManager.GetTrainCargoAmount(train, "lumber"));
            Assert.AreEqual(20L, InventoryManager.GetTrainCargoAmount(train, "crates"));

            // Put 4x Gears in Universal Storage and withdraw 4x Gears (4 wt) onto the docked train:
            // Auto-loaded station Crates yield 4 units back to the platform so total stays 20/20 (16 Crates + 4 Gears)
            rig.Inv.Add(rig.Gears, 4L);
            Assert.IsTrue(rig.Fleet.TryWithdrawCargoItem(train.id, "gears", 4L, out string wMsg), wMsg);
            Assert.AreEqual(4L, InventoryManager.GetTrainCargoAmount(train, "gears"));
            Assert.AreEqual(16L, InventoryManager.GetTrainCargoAmount(train, "crates"));
            Assert.AreEqual(20f, rig.Inv.GetTrainTotalWeight(train), 1e-4f);

            // Carrying 4 wt of UpgradeMaterials leaves less room for Deliveries -> lower estimated /m income AND lower next-leg payout!
            BigNumber reducedIncomePerMin = rig.Fleet.EstimateIncomePerMinute(train);
            Assert.Less(reducedIncomePerMin.ToDouble(), fullIncomePerMin.ToDouble());

            // Storing the 4x Gears back to Universal Storage immediately re-restocks Crates to 20/20 and restores full /m income!
            Assert.IsTrue(rig.Fleet.TryStoreCargoItem(train.id, "gears", 4L, out _));
            Assert.AreEqual(20L, InventoryManager.GetTrainCargoAmount(train, "crates"));
            Assert.AreEqual(fullIncomePerMin.ToDouble(), rig.Fleet.EstimateIncomePerMinute(train).ToDouble(), 1e-4d);
        }

        [Test]
        public void Overloading_AllowsPlusTenPercentBuffer_ThenJettisonsLowestValueDeliveriesEqualToExcess()
        {
            using Phase3Rig rig = new Phase3Rig();
            rig.Fleet.EnsureStarterFleet();
            TrainState train = rig.Fleet.Trains[0];

            // Load mixed deliveries totaling 20.0 weight (normal capacity = 20, +10% max overload = 22.0):
            // 10x Crates (value 1.0/wt) + 10x Lumber (value 1.5/wt)
            train.cargo.Clear();
            InventoryManager.AddToCargoList(train.cargo, "crates", 10L);
            InventoryManager.AddToCargoList(train.cargo, "lumber", 10L);
            train.docked = false;

            // 1. Pick up 1x Scrap Steel (2.0 wt): fits cleanly inside the +10% overload buffer (22.0 / 20.0, 0 jettisoned!)
            bool okBuffer = rig.Inv.TryAddPickupToTrain(
                train, 20f, 0.10f, rig.Steel, 1L,
                out long added1, out long tossed1, out _);

            Assert.IsTrue(okBuffer);
            Assert.AreEqual(1L, added1);
            Assert.AreEqual(0L, tossed1);
            Assert.IsTrue(rig.Inv.IsTrainOverloaded(train, 20f));
            Assert.AreEqual(22f, rig.Inv.GetTrainTotalWeight(train), 1e-4f);
            Assert.AreEqual(10L, InventoryManager.GetTrainCargoAmount(train, "crates"));
            Assert.AreEqual(10L, InventoryManager.GetTrainCargoAmount(train, "lumber"));

            // 2. Pick up ANOTHER 2x Scrap Steel (4.0 wt): exceeds max overload 22.0 by 4.0 wt ->
            // must throw out 4x cheapest Delivery (Crates, value 1.0 < Lumber 1.5), preserving all 10x Lumber!
            bool okJettison = rig.Inv.TryAddPickupToTrain(
                train, 20f, 0.10f, rig.Steel, 2L,
                out long added2, out long tossed2, out _);

            Assert.IsTrue(okJettison);
            Assert.AreEqual(2L, added2);
            Assert.AreEqual(4L, tossed2);
            Assert.AreEqual(22f, rig.Inv.GetTrainTotalWeight(train), 1e-4f);
            Assert.AreEqual(3L, InventoryManager.GetTrainCargoAmount(train, "steel"));  // 6 wt
            Assert.AreEqual(6L, InventoryManager.GetTrainCargoAmount(train, "crates")); // 6 wt (4 tossed!)
            Assert.AreEqual(10L, InventoryManager.GetTrainCargoAmount(train, "lumber")); // 10 wt untouched!
        }

        [Test]
        public void Overloading_RejectsExcessMaterialsWhenHoldIsPackedWithMaterialsAlone()
        {
            using Phase3Rig rig = new Phase3Rig();
            rig.Fleet.EnsureStarterFleet();
            TrainState train = rig.Fleet.Trains[0];

            // Fill entire max overload (22.0 wt) purely with Scrap Steel (11 * 2 wt = 22 wt, zero Deliveries left to toss)
            train.cargo.Clear();
            InventoryManager.AddToCargoList(train.cargo, "steel", 11L);
            train.docked = false;

            bool ok = rig.Inv.TryAddPickupToTrain(
                train, 20f, 0.10f, rig.Gears, 1L,
                out long added, out long tossed, out string feedback);

            Assert.IsFalse(ok);
            Assert.AreEqual(0L, added);
            Assert.AreEqual(0L, tossed);
            Assert.AreEqual(22f, rig.Inv.GetTrainTotalWeight(train), 1e-4f);
            StringAssert.Contains("packed with materials", feedback);
        }

        [Test]
        public void StationUniversalStorage_StoreRequiresDocked_AndQueuedUnloadRunsBeforeRestock()
        {
            using Phase3Rig rig = new Phase3Rig();
            rig.Fleet.EnsureStarterFleet();
            TrainState train = rig.Fleet.Trains[0];

            // Depart StA (dockSeconds = 2s -> simulate 3s so train is mid-route!)
            rig.Fleet.Simulate(3d);
            Assert.IsFalse(train.docked);

            // Pick up 2x Scrap Steel (4 wt) mid-route (pushes 20 -> 22 + tosses 2 Lumber -> 18 Lumber + 2 Steel = 22 wt)
            Assert.IsTrue(rig.Inv.TryAddPickupToTrain(train, 20f, 0.10f, rig.Steel, 2L, out _, out _, out _));

            // Direct transfer to Universal Storage while moving is blocked
            Assert.IsFalse(rig.Fleet.TryStoreCargoItem(train.id, "steel", 2L, out string reason));
            StringAssert.Contains("docked", reason);

            // Queue "Store @ Next Stop" while in transit
            Assert.IsTrue(rig.Fleet.TryStoreAllMaterialsOrQueue(train.id, out _));
            Assert.IsTrue(train.storeMaterialsNextStop);

            // Finish leg to StB (0.5s dock + 12.0s travel = 12.5s -> 3.0s + 10.5s = 13.5s, squarely docked at StB)
            rig.Fleet.Simulate(10.5d);
            Assert.IsTrue(train.docked);
            Assert.IsFalse(train.storeMaterialsNextStop);

            // Both Scrap Steel were unloaded to Universal Storage BEFORE StB restocked, so StB loaded full 20/20 Crates!
            Assert.AreEqual(2L, rig.Inv.GetAmount("steel"));
            Assert.AreEqual(0L, InventoryManager.GetTrainCargoAmount(train, "steel"));
            Assert.AreEqual(20L, InventoryManager.GetTrainCargoAmount(train, "crates"));
        }

        [Test]
        public void MaterialCosts_EnforcedOnLocomotiveUpgradesAndWagonPurchasesFromUniversalStorage()
        {
            using Phase3Rig rig = new Phase3Rig();
            rig.Fleet.EnsureStarterFleet();
            rig.Wallet.Add(new BigNumber(1000d));
            TrainState train = rig.Fleet.Trains[0];

            // Loco Lv.0 -> Lv.1 costs $40 + 2x Scrap Steel in Universal Storage
            Assert.IsFalse(rig.Fleet.TryUpgradeLocomotive(train.id, out string missingSteel));
            StringAssert.Contains("steel", missingSteel);

            rig.Inv.Add(rig.Steel, 2L);
            Assert.IsTrue(rig.Fleet.TryUpgradeLocomotive(train.id, out string upErr), upErr);
            Assert.AreEqual(1, train.locomotiveLevel);
            Assert.AreEqual(0L, rig.Inv.GetAmount("steel"));

            // Buying a second Boxcar costs $40 + 2x Gears in Universal Storage
            Assert.IsFalse(rig.Fleet.TryBuyWagon(train.id, rig.Boxcar, out string missingGears));
            StringAssert.Contains("gears", missingGears);

            rig.Inv.Add(rig.Gears, 2L);
            Assert.IsTrue(rig.Fleet.TryBuyWagon(train.id, rig.Boxcar, out string buyErr), buyErr);
            Assert.AreEqual(3, train.wagons.Count);
            Assert.AreEqual(0L, rig.Inv.GetAmount("gears"));
        }

        [Test]
        public void Quests_TracksDeliveriesGatherMilestonesTurnInConsumePrerequisitesAndRewards()
        {
            using Phase3Rig rig = new Phase3Rig();
            rig.Fleet.EnsureStarterFleet(grantStartingMoney: true);

            // Prerequisite chain: QuestSalvage is locked until QuestSupply is claimed
            Assert.IsTrue(rig.Quests.IsUnlocked(rig.QuestSupply));
            Assert.IsFalse(rig.Quests.IsUnlocked(rig.QuestSalvage));

            // Deliver 20x Lumber from StA -> StB (13.5s)
            rig.Fleet.Simulate(13.5d);
            Assert.IsTrue(rig.Quests.CanClaim(rig.QuestSupply));

            BigNumber beforeClaim = rig.Wallet.Money;
            Assert.IsTrue(rig.Quests.TryClaim(rig.QuestSupply, out _));
            Assert.Greater(rig.Wallet.Money.ToDouble(), beforeClaim.ToDouble() + 49.9d);
            Assert.AreEqual(15, rig.Quests.ClaimedConductorXp);
            Assert.AreEqual(2L, rig.Inv.GetAmount("steel")); // Rewarded 2x Steel into Universal Storage!

            // QuestSalvage is now unlocked and already sees 2/3 Steel from the reward!
            Assert.IsTrue(rig.Quests.IsUnlocked(rig.QuestSalvage));
            Assert.AreEqual(2L, rig.Quests.GetObjectiveProgress(rig.QuestSalvage, 0));

            // Salvage 1 more Steel -> completes 3/3 without consuming on claim
            rig.Inv.Add(rig.Steel, 1L, countAsGathered: true);
            Assert.IsTrue(rig.Quests.CanClaim(rig.QuestSalvage));
            Assert.IsTrue(rig.Quests.TryClaim(rig.QuestSalvage, out _));
            Assert.AreEqual(3L, rig.Inv.GetAmount("steel")); // Milestone quest keeps all 3 Steel!
            Assert.AreEqual(35, rig.Quests.ClaimedConductorXp);

            // Consume-on-claim turn-in quest (requires 2x Gears in Universal Storage and spends them)
            rig.Inv.Add(rig.Gears, 2L, countAsGathered: true);
            Assert.IsTrue(rig.Quests.CanClaim(rig.QuestTurnIn));
            Assert.IsTrue(rig.Quests.TryClaim(rig.QuestTurnIn, out _));
            Assert.AreEqual(0L, rig.Inv.GetAmount("gears"));
        }

        [Test]
        public void Encounters_GroundPickupsTravelEventChoicesAfkSafeExpiryAndOfflineSalvage()
        {
            using Phase3Rig rig = new Phase3Rig();
            rig.Fleet.EnsureStarterFleet(grantStartingMoney: true);
            TrainState train = rig.Fleet.Trains[0];
            rig.Fleet.Simulate(3d); // In transit

            // 1. Ground pickup collection
            rig.Encounters.ForceSpawnGroundPickup(rig.Gears, 2L);
            Assert.IsTrue(rig.Encounters.CurrentPickup.IsActive);
            Assert.IsTrue(rig.Encounters.TryCollectGroundPickup(train.id, out _));
            Assert.IsFalse(rig.Encounters.CurrentPickup.IsActive);
            Assert.AreEqual(2L, InventoryManager.GetTrainCargoAmount(train, "gears"));

            // 2. Travel Event Choice A (-$10, -5% condition, +1x Scrap Steel)
            rig.Encounters.ForceSpawnTravelEvent(rig.EventSiding);
            Assert.IsTrue(rig.Encounters.CurrentEvent.IsActive);
            double condBefore = train.condition;
            Assert.IsTrue(rig.Encounters.TryResolveTravelEvent(train.id, chooseOptionA: true, out _));
            Assert.IsFalse(rig.Encounters.CurrentEvent.IsActive);
            Assert.AreEqual(condBefore - 0.05d, train.condition, 1e-4d);
            Assert.AreEqual(1L, InventoryManager.GetTrainCargoAmount(train, "steel"));

            // 3. Travel Event AFK auto-expiry resolves Choice B safely (+$12, train never freezes!)
            rig.Bal.travelEventExpirySeconds = 8f;
            rig.Encounters.ForceSpawnTravelEvent(rig.EventSiding);
            BigNumber moneyBeforeExpiry = rig.Wallet.Money;
            for (int i = 0; i < 9; i++)
                rig.Encounters.Simulate(1.0d); // 9s > 8s expiry

            Assert.IsFalse(rig.Encounters.CurrentEvent.IsActive);
            Assert.AreEqual(moneyBeforeExpiry.ToDouble() + 12d, rig.Wallet.Money.ToDouble(), 1e-4d);

            // 4. Passive salvage: a running train collects materials into Universal Storage while travelling,
            //    including during an offline fast-forward (coarse steps), which is summarised afterwards.
            long before = rig.Inv.GetAmount("steel") + rig.Inv.GetAmount("gears");
            rig.Encounters.Simulate(3600d);
            EventBus.Publish(new GameEvents.OfflineProgressApplied(3600d, 3600d));
            long offlineSalvaged = rig.Inv.GetAmount("steel") + rig.Inv.GetAmount("gears") - before;
            Assert.Greater(offlineSalvaged, 0L);
            StringAssert.Contains("+", rig.Encounters.LastOfflineSalvageSummary);
        }

        [Test]
        public void Persistence_SaveAndLoadRoundTripsUniversalStorageTrainCargoAndQuestProgress()
        {
            string tempSavePath = Path.Combine(Path.GetTempPath(), $"train_idle_phase3_test_{System.Guid.NewGuid():N}.json");
            try
            {
                using (Phase3Rig rigA = new Phase3Rig())
                {
                    rigA.Fleet.EnsureStarterFleet(grantStartingMoney: true);
                    TrainState tA = rigA.Fleet.Trains[0];
                    tA.autoStoreMaterialsAtStop = true;
                    InventoryManager.AddToCargoList(tA.cargo, "gears", 2L);
                    rigA.Inv.Add(rigA.Steel, 5L, countAsGathered: true);

                    rigA.Fleet.Simulate(13.0d); // Completes QuestSupply (20 Lumber delivered) + auto-stores 2 Gears at StB!
                    Assert.IsTrue(rigA.Quests.TryClaim(rigA.QuestSupply, out _));

                    SaveManager savesA = new SaveManager(new SaveSystem(tempSavePath), new SystemTimeProvider());
                    savesA.Register(rigA.Wallet);
                    savesA.Register(rigA.Dev);
                    savesA.Register(rigA.Inv);
                    savesA.Register(rigA.Fleet);
                    savesA.Register(rigA.Quests);
                    savesA.Save();
                }

                using (Phase3Rig rigB = new Phase3Rig())
                {
                    SaveManager savesB = new SaveManager(new SaveSystem(tempSavePath), new SystemTimeProvider());
                    savesB.Register(rigB.Wallet);
                    savesB.Register(rigB.Dev);
                    savesB.Register(rigB.Inv);
                    savesB.Register(rigB.Fleet);
                    savesB.Register(rigB.Quests);

                    Assert.IsTrue(savesB.Load());
                    Assert.AreEqual(7L, rigB.Inv.GetAmount("steel")); // 5 initial + 2 quest reward
                    Assert.AreEqual(2L, rigB.Inv.GetAmount("gears")); // auto-stored on arrival at StB!
                    Assert.IsTrue(rigB.Fleet.Trains[0].autoStoreMaterialsAtStop);
                    Assert.AreEqual(20L, InventoryManager.GetTrainCargoAmount(rigB.Fleet.Trains[0], "crates"));
                    Assert.IsTrue(rigB.Quests.IsCompleted(rigB.QuestSupply));
                    Assert.AreEqual(15, rigB.Quests.ClaimedConductorXp);
                }
            }
            finally
            {
                if (File.Exists(tempSavePath)) File.Delete(tempSavePath);
                if (File.Exists(tempSavePath + ".bak")) File.Delete(tempSavePath + ".bak");
            }
        }
    }
}
