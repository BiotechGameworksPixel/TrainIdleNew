using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.Game;
using UnityEditor;

namespace TrainIdle.Tests
{
    /// <summary>Builds (docs/BUILDS.md) on the real content: points, path ranks, giving points back, saves and standing orders.</summary>
    public class BuildPathTests
    {
        private static readonly string[] Paths = { "freight", "city", "tour", "valley" };
        private DefinitionDatabase db;
        private GameBalance balance;
        private string savePath;
        private GameContext ctx;

        [SetUp]
        public void SetUp()
        {
            EventBus.Clear();
            db = AssetDatabase.LoadAssetAtPath<DefinitionDatabase>("Assets/_Project/Data/DefinitionDatabase.asset");
            balance = AssetDatabase.LoadAssetAtPath<GameBalance>("Assets/_Project/Data/GameBalance.asset");
            savePath = Path.Combine(Path.GetTempPath(), $"trainidle_builds_{System.Guid.NewGuid():N}.json");
            ctx = NewGame();
            ctx.Fleet.EnsureStarterFleet(grantStartingMoney: true);
        }

        [TearDown]
        public void TearDown()
        {
            ctx?.Dispose();
            new SaveSystem(savePath).Delete();
            EventBus.Clear();
        }

        private GameContext NewGame() => new GameContext(db, balance, new SystemTimeProvider(), new SaveSystem(savePath));

        /// <summary>Marks slots as researched the way a save does.</summary>
        private void Know(params string[] slots)
        {
            string json = ctx.Tech.Capture();
            string list = string.Join(",", ResearchedIn(json).Concat(slots).Distinct().Select(s => $"\"{s}\""));
            ctx.Tech.Restore(System.Text.RegularExpressions.Regex.Replace(json, "\"researchedSlots\":\\s*\\[[^\\]]*\\]", $"\"researchedSlots\":[{list}]"));
        }

        private static IEnumerable<string> ResearchedIn(string json)
        {
            var m = System.Text.RegularExpressions.Regex.Match(json, "\"researchedSlots\":\\s*\\[([^\\]]*)\\]");
            Assert.IsTrue(m.Success, "researchedSlots missing in the save");
            return m.Groups[1].Value.Split(',').Select(s => s.Trim().Trim('"')).Where(s => s.Length > 0);
        }

        private void Take(string path)
        {
            string id = $"build_{path}_{ctx.Tech.GetPathRank(path) + 1}";
            Assert.IsTrue(ctx.Tech.TryStartSlot(id, out string why), $"{id}: {why}");
        }

        private WagonDef Wagon(string id) { Assert.IsTrue(db.TryGet(id, out WagonDef w), id); return w; }
        private LocomotiveDef Loco(string id) { Assert.IsTrue(db.TryGet(id, out LocomotiveDef l), id); return l; }

        private TrainStats Stats(string loco, params string[] wagons) =>
            TrainStats.Calculate(Loco(loco), 0, wagons.Select(Wagon).ToList(), wagons.Select(w => new WagonState { defId = w }).ToList(), balance, null, ctx.Tech.FleetEffects);

        // ------------------------------------------------------------------ Points

        [Test]
        public void ThereAreFarMoreRanksThanPoints()
        {
            Assert.AreEqual(0, ctx.Tech.BuildPoints);
            Know("iron_mare", "steel_duke", "diesel_engines", "electrification");
            Assert.AreEqual(5, ctx.Tech.BuildPoints);
            Assert.AreEqual(20, ctx.Tech.GetTree(TechTab.Builds).Slots.Count);
        }

        [Test]
        public void ARankCostsAPoint_AndNeedsTheOneBefore()
        {
            Assert.IsFalse(ctx.Tech.TryStartSlot("build_tour_1", out _), "no point yet");
            Know("iron_mare");
            Assert.IsFalse(ctx.Tech.TryStartSlot("build_tour_2", out _), "rank 1 first");
            BigNumber money = ctx.Wallet.Money;
            Take("tour");
            Assert.AreEqual(1, ctx.Tech.GetPathRank("tour"));
            Assert.AreEqual(0, ctx.Tech.FreeBuildPoints);
            Assert.AreEqual(money.ToDouble(), ctx.Wallet.Money.ToDouble(), 1e-6, "ranks cost no money");
            Assert.IsFalse(ctx.Tech.TryStartSlot("build_city_1", out _), "the point is spent");
        }

        [Test]
        public void PointsCanBeTakenBackForAPrice_AndModelsStay()
        {
            Know("iron_mare", "steel_duke", "iron_ox", "steel_titan");
            Take("freight");
            Take("freight");
            BigNumber price = ctx.Tech.BuildResetPrice;
            ctx.Wallet.Add(price);
            BigNumber before = ctx.Wallet.Money;
            Assert.IsTrue(ctx.Tech.TryResetBuild(out string why), why);
            Assert.AreEqual((before - price).ToDouble(), ctx.Wallet.Money.ToDouble(), 1e-3);
            Assert.AreEqual(2, ctx.Tech.FreeBuildPoints);
            Assert.AreEqual(0, ctx.Tech.FleetEffects.Count);
            Assert.IsTrue(ctx.Tech.IsItemUnlocked(Loco("steel_titan")), "a researched model stays");
        }

        [Test]
        public void OlderSaves_GetTheirPoints_AndKeepEveryModel()
        {
            Know("iron_mare", "steel_duke", "diesel_engines", "diesel_mule");
            Assert.AreEqual(3, ctx.Tech.FreeBuildPoints);
            Assert.IsTrue(ctx.Tech.IsItemUnlocked(Loco("diesel_mule")));
        }

        [Test]
        public void TheBuildIsSaved()
        {
            Know("iron_mare", "steel_duke");
            Take("city");
            Take("valley");
            string json = ctx.Tech.Capture();
            ctx.Dispose();
            ctx = NewGame();
            ctx.Tech.Restore(json);
            Assert.AreEqual(1, ctx.Tech.GetPathRank("city"));
            Assert.AreEqual(1, ctx.Tech.GetPathRank("valley"));
            Assert.Greater(ctx.Tech.FleetEffects.Count, 0);
        }

        // ------------------------------------------------------------------ Paths open models

        [Test]
        public void EveryTierHasATrainForEveryPath()
        {
            foreach (string path in Paths)
                for (int tier = 2; tier <= 4; tier++)
                {
                    List<TechSlot> mine = db.All<TechTreeDef>().SelectMany(t => t.Slots)
                        .Where(s => s.tier == tier && s.requirements.Any(r => r.type == TechRequirementType.PathRank && r.text == path)).ToList();
                    Assert.IsTrue(mine.Any(s => s.item is LocomotiveDef), $"{path} has no Tier {tier} locomotive");
                    Assert.IsTrue(mine.Any(s => s.item is WagonDef), $"{path} has no Tier {tier} wagon");
                    foreach (TechSlot s in mine)
                        Assert.AreEqual(tier - 1, s.requirements.First(r => r.type == TechRequirementType.PathRank).intValue, s.id);
                }
        }

        [Test]
        public void APathsModelsNeedItsRank_AndNoBoxNeedsAnotherPathsModel()
        {
            TechTreeDef tree = ctx.Tech.GetTree(TechTab.Locomotives);
            Know("iron_mare", "iron_ox", "steel_duke", "steel_flatbed");
            StringAssert.Contains("Freight Baron", ctx.Tech.GetSlotLockReason(tree, tree.FindSlot("steel_titan")));
            Take("freight");
            Assert.IsNull(ctx.Tech.GetSlotLockReason(tree, tree.FindSlot("steel_titan")));

            Dictionary<string, string> pathOf = new Dictionary<string, string>();
            foreach (TechSlot s in db.All<TechTreeDef>().SelectMany(t => t.Slots))
            {
                TechRequirement r = s.requirements.Find(q => q.type == TechRequirementType.PathRank);
                if (r != null) pathOf[s.id] = r.text;
            }
            foreach (TechSlot s in db.All<TechTreeDef>().SelectMany(t => t.Slots))
            {
                pathOf.TryGetValue(s.id, out string mine);
                foreach (string p in s.prerequisites.Concat(s.requirements.Where(r => r.type == TechRequirementType.SlotResearched).Select(r => r.text)))
                    if (pathOf.TryGetValue(p, out string theirs)) Assert.AreEqual(mine, theirs, $"{s.id} needs {p}");
            }
        }

        [Test]
        public void AFinishedPath_PaysMoreForItsOwnTrains_AndLessForOthers()
        {
            Know("iron_mare", "steel_duke", "diesel_engines", "electrification");
            TrainStats plainFreight = Stats("steel_titan", "steel_flatbed", "steel_flatbed"), plainSeats = Stats("steel_duke", "steel_commuter");
            for (int i = 0; i < 5; i++) Take("freight");
            TrainStats freight = Stats("steel_titan", "steel_flatbed", "steel_flatbed"), seats = Stats("steel_duke", "steel_commuter");
            Assert.AreEqual(1f, plainFreight.CargoPay, 1e-4f);
            Assert.Greater(freight.CargoPay, 1.4f);
            Assert.AreEqual(plainFreight.CargoSlots + 1, freight.CargoSlots);
            Assert.AreEqual(1f, plainSeats.PassengerPay, 1e-4f);
            Assert.Less(seats.PassengerPay, 0.85f);
        }

        [Test]
        public void AKindBonusCountsForItsShareOfTheLoad()
        {
            Know("iron_mare");
            Take("freight");
            float all = Stats("steel_titan", "steel_flatbed", "steel_flatbed").CargoPay;
            float mixed = Stats("steel_titan", "steel_flatbed", "steel_boxcar").CargoPay;
            Assert.AreEqual(1.1f * 1.8f, all, 1e-3f);
            Assert.That(mixed, Is.InRange(1.3f, 1.8f));
        }

        [Test]
        public void ABuildSpreadTooThin_IsNoticed_AndTakingPointsBackSolvesIt()
        {
            Know("iron_mare", "steel_duke", "diesel_engines", "diesel_workhorse", "electrification");
            foreach (string path in new[] { "freight", "city", "tour", "valley" }) { Take(path); Assert.IsFalse(ctx.Tech.BuildIsSpreadTooThin); }
            Take("freight");
            Assert.IsTrue(ctx.Tech.BuildIsSpreadTooThin, "2 + 1 + 1 + 1 opens no Tier 4 locomotive");
            ctx.Wallet.Add(ctx.Tech.BuildResetPrice);
            Assert.IsTrue(ctx.Tech.TryResetBuild(out string why), why);
            for (int i = 0; i < 3; i++) Take("tour");
            Assert.IsFalse(ctx.Tech.BuildIsSpreadTooThin);
        }

        // ------------------------------------------------------------------ Standing orders

        [Test]
        public void EveryTownAsksForSomething_AndEveryServiceIsAskedForAndCanBeBrought()
        {
            HashSet<TownService> asked = new HashSet<TownService>();
            foreach (StationDef st in db.All<StationDef>())
            {
                Assert.AreEqual(2, st.Services.Count, st.Id);
                foreach (TownService s in st.Services) { asked.Add(s); Assert.IsNotNull(balance.townServices.Find(s), $"{st.Id}: {s}"); }
            }
            foreach (TownServiceInfo info in balance.townServices.services)
            {
                Assert.IsTrue(asked.Contains(info.service), $"nobody asks for {info.service}");
                Assert.IsTrue(db.All<WagonDef>().Any(w => info.kinds.Contains(w.Kind)), $"no wagon brings {info.service}");
            }
        }

        [Test]
        public void ATownPaysMoreForWhatItAsksFor_AndTheSecondOrderComesWithItsLevel()
        {
            Assert.IsTrue(db.TryGet("ironvale_quarry", out StationDef quarry)); // bulk freight, then mixed goods
            TrainStats flat = Stats("iron_mare", "iron_flatbed"), box = Stats("iron_mare", "iron_hopper"), tank = Stats("iron_mare", "water_tanker");
            Assert.Greater(ctx.Fleet.ServiceFactor(flat, quarry, 5000f, false), 1.1d);
            Assert.AreEqual(1d, ctx.Fleet.ServiceFactor(box, quarry, 5000f, false), 1e-6);
            Assert.AreEqual(1d, ctx.Fleet.ServiceFactor(tank, quarry, 5000f, false), 1e-6, "it doesn't want liquids");
            Assert.AreEqual(balance.townServices.secondServiceLevel, ctx.Fleet.GetTownOrders(quarry)[1].FromLevel);
            Assert.AreEqual(1d, ctx.Fleet.ServiceFactor(flat, null, 5000f, false), 1e-6);
        }

        [Test]
        public void SalonsAloneAreNotAFirstClassTrain()
        {
            TownServiceInfo first = balance.townServices.Find(TownService.FirstClass);
            float Share(params string[] wagons) => Stats("steel_duke", wagons).ServiceShare(first);
            Assert.AreEqual(0.25f, Share("steel_commuter", "dining_car"), 1e-4f);
            Assert.AreEqual(0.375f, Share("steel_commuter", "dining_car", "dining_car"), 1e-4f, "the second one counts half");
            Assert.Less(Share("steel_commuter", "dining_car", "dining_car", "dining_car", "dining_car"), 0.5f);
            Assert.AreEqual(1f, Share("iron_parlor", "iron_parlor"), 1e-4f);
        }

        [Test]
        public void SpecialFreight_IsWantedByAFewTowns_AndPaysMostOnLongTrips()
        {
            System.Func<StationDef, bool> wants = s => s.Services.Any(x => x == TownService.Liquids || x == TownService.Valuables || x == TownService.FragileGoods);
            List<StationDef> towns = db.All<StationDef>().Where(wants).ToList();
            Assert.That(towns.Count, Is.InRange(4, 7));
            Assert.IsTrue(db.TryGet("millbrook", out StationDef town));
            TrainStats tank = Stats("iron_mare", "water_tanker"), box = Stats("iron_mare", "iron_hopper");
            double near = ctx.Fleet.ServiceFactor(tank, town, 4000f, false), far = ctx.Fleet.ServiceFactor(tank, town, 12000f, false);
            Assert.Greater(near, 1.1d);
            Assert.AreEqual((near - 1d) * balance.townServices.Find(TownService.Liquids).longTripFactor, far - 1d, 1e-3);
            Assert.Less(ctx.Fleet.ServiceFactor(tank, town, 12000f, false, 3d), far, "too many trains share the orders");
            Assert.AreEqual(1d, ctx.Fleet.ServiceFactor(box, town, 12000f, false), 1e-6, "ordinary freight gets nothing");
        }

        [Test]
        public void NightTrainsHaveToComeALongWay()
        {
            Assert.IsTrue(db.TryGet("stillwater", out StationDef town));
            TrainStats sleeper = Stats("iron_mare", "night_sleeper");
            Assert.AreEqual(1d, ctx.Fleet.ServiceFactor(sleeper, town, 3000f, true), 1e-6);
            Assert.Greater(ctx.Fleet.ServiceFactor(sleeper, town, 7000f, true), 1.1d);
        }
    }
}
