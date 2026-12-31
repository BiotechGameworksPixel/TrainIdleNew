using System.IO;
using System.Linq;
using NUnit.Framework;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.Game;
using UnityEditor;

namespace TrainIdle.Tests
{
    /// <summary>Tiers 0 to 2 as planned in docs/BUILDS.md: know-how, sectors opened one by one, a rhythm of its own for every build.</summary>
    public sealed class TierPlanTests
    {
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
            savePath = Path.Combine(Path.GetTempPath(), $"trainidle_tiers_{System.Guid.NewGuid():N}.json");
            ctx = new GameContext(db, balance, new SystemTimeProvider(), new SaveSystem(savePath));
            ctx.Fleet.EnsureStarterFleet(grantStartingMoney: true);
        }

        [TearDown]
        public void TearDown()
        {
            ctx?.Dispose();
            new SaveSystem(savePath).Delete();
            EventBus.Clear();
        }

        private void Know(params string[] slots)
        {
            string json = ctx.Tech.Capture();
            string had = System.Text.RegularExpressions.Regex.Match(json, "\"researchedSlots\":\\s*\\[([^\\]]*)\\]").Groups[1].Value;
            string all = string.Join(",", had.Split(',').Where(s => s.Length > 0).Concat(slots.Select(s => $"\"{s}\"")).Distinct());
            ctx.Tech.Restore(System.Text.RegularExpressions.Regex.Replace(json, "\"researchedSlots\":\\s*\\[[^\\]]*\\]", $"\"researchedSlots\":[{all}]"));
        }

        private TechSlot Slot(string id) { Assert.IsTrue(ctx.Tech.TryFindSlot(id, out _, out TechSlot s), id); return s; }

        [Test]
        public void TheNextTierGetsQuicker_WithEveryModelOfThisOne()
        {
            Assert.AreEqual(1f, ctx.Tech.NextTierFactor(Slot("iron_mare")), 1e-4f, "the tutorial doesn't wait");
            Know("iron_mare", "steel_duke");
            Assert.AreEqual(4.5f, ctx.Tech.NextTierFactor(Slot("diesel_engines")), 1e-3f);
            Assert.AreEqual(1f, ctx.Tech.NextTierFactor(Slot("steel_titan")), 1e-4f, "this tier is normal");
            Know("steel_titan", "steel_flatbed", "steel_fullback", "steel_boxcar");
            Assert.AreEqual(2.5f, ctx.Tech.NextTierFactor(Slot("diesel_engines")), 1e-3f);
            Know("steel_commuter", "steel_arrow", "steel_pacer", "steel_sprinter", "steel_terrier", "steel_grandee");
            Assert.AreEqual(1f, ctx.Tech.NextTierFactor(Slot("diesel_engines")), 1e-4f);
        }

        [Test]
        public void ModelsOfOlderTiers_AreQuick_ToCatchUpAfterChangingTheBuild()
        {
            Know("iron_mare", "steel_duke");
            float before = ctx.Tech.GetSlotResearchSeconds(Slot("steel_terrier"));
            Know("diesel_engines", "diesel_workhorse");
            Assert.AreEqual(before * ctx.Balance.olderTierResearchFactor, ctx.Tech.GetSlotResearchSeconds(Slot("steel_terrier")), 1f);
            Assert.AreEqual(1f, ctx.Tech.NextTierFactor(Slot("eco_shunter")), 1e-4f, "this tier is normal");
        }

        [Test]
        public void SectorsOpenOneByOne_InAnyOrder_AndAreSaved()
        {
            StationDef quarry = ctx.Network.GetStation("goldenfield");
            Assert.IsTrue(ctx.Access.IsStationUnlocked("millbrook"), "the starting towns are open everywhere");
            Assert.IsFalse(ctx.Access.CanBeBought(quarry));
            Assert.IsFalse(ctx.Access.TryOpenSector(quarry.Sector, ctx.Wallet, out _), "needs Steel Duke");
            Know("iron_mare", "steel_duke");
            Assert.AreEqual(250000d, ctx.Access.NextSectorPrice.ToDouble(), 1d);
            ctx.Wallet.Add(new BigNumber(1e9));
            Assert.IsTrue(ctx.Access.TryOpenSector(quarry.Sector, ctx.Wallet, out string why), why);
            Assert.IsTrue(ctx.Access.CanBeBought(quarry));
            Assert.AreEqual(900000d, ctx.Access.NextSectorPrice.ToDouble(), 1d);
            string json = ctx.Access.Capture();
            ctx.Access.Restore("{\"opened\":[]}");
            Assert.IsFalse(ctx.Access.IsSectorOpen(quarry.Sector));
            ctx.Access.Restore(json);
            Assert.IsTrue(ctx.Access.IsSectorOpen(quarry.Sector));
        }

        [Test]
        public void AnOlderSaveKeepsTheSectorsItUses()
        {
            StationDef quarry = ctx.Network.GetStation("goldenfield");
            ctx.Access.Restore("{\"opened\":[\"goldenfield\"]}");
            Assert.IsTrue(ctx.Access.IsStationUnlocked(quarry));
            Assert.IsTrue(ctx.Access.IsSectorOpen(quarry.Sector));
        }

        [Test]
        public void AProjectInLineStartsByItself_AlsoOffline()
        {
            Know("iron_mare");
            ctx.Wallet.Add(new BigNumber(1e9));
            foreach (ResourceDef r in db.All<ResourceDef>()) ctx.Inventory.Add(r, 1000L);
            Assert.IsTrue(ctx.Tech.TryStartSlot("iron_coach", out string why), why);
            Assert.IsTrue(ctx.Tech.TryStartSlot("iron_hopper", out why), why);
            Assert.IsFalse(ctx.Tech.TryStartSlot("water_tanker", out _), "one may wait, not two");
            Assert.AreEqual(1, ctx.Tech.RunningResearch);
            ctx.Tech.Simulate(600d);
            Assert.IsTrue(ctx.Tech.IsSlotResearched("iron_coach"));
            Assert.AreEqual(450f - 150f, ctx.Tech.GetActive("iron_hopper").remaining, 1f, "it started when the first was done");
        }

        [Test]
        public void TheContractsLeadIntoTier2()
        {
            QuestDef Quest(string id) { Assert.IsTrue(db.TryGet(id, out QuestDef q), id); return q; }
            Assert.AreEqual(0L, ctx.Quests.GetObjectiveProgress(Quest("age_of_steel"), 0));
            Know("iron_mare", "steel_duke");
            Assert.AreEqual(2L, ctx.Quests.GetObjectiveProgress(Quest("age_of_steel"), 0));
            Assert.IsTrue(ctx.Tech.TryStartSlot("build_freight_1", out string why), why);
            Assert.AreEqual(1L, ctx.Quests.GetObjectiveProgress(Quest("choose_direction"), 0));
            ctx.Wallet.Add(new BigNumber(1e9));
            Assert.IsTrue(ctx.Access.TryOpenSector(ctx.Network.GetStation("goldenfield").Sector, ctx.Wallet, out why), why);
            Assert.AreEqual(1L, ctx.Quests.GetObjectiveProgress(Quest("new_sector"), 0));
        }

        [Test]
        public void EveryResearchFromTier1On_CostsSteelAndGears()
        {
            string[] both = { "scrap_steel", "brass_gears" };
            foreach (TechSlot s in ctx.Tech.Trees.SelectMany(t => t.Slots).Where(s => s != null && s.tier > 0 && s.item != null))
            {
                if (s.id != "iron_mare") // the tutorial's last step needs only steel
                    Assert.IsTrue(both.All(m => s.materials.Any(x => x.resource.Id == m && x.amount > 0)), s.id);
                foreach (TechUpgrade u in s.upgrades)
                    Assert.IsTrue(both.All(m => u.materials.Any(x => x.resource.Id == m && x.amount > 0)), u.id);
            }
        }

        [TestCase("freight", "iron_ox", "steel_fullback", "diesel_engines")]
        [TestCase("city", "iron_comet", "steel_highcap", "diesel_engines")]
        [TestCase("tour", "iron_parlor", "observation_car", "diesel_engines")]
        [TestCase("valley", "padded_van", "oil_tanker", "diesel_engines")]
        public void ABuildStartsInTier1_AndHasToImproviseLater(string path, string first, string late, string comesWith)
        {
            Know("iron_mare");
            Assert.AreEqual(1, ctx.Tech.FreeBuildPoints);
            Assert.IsTrue(ctx.Tech.TryStartSlot($"build_{path}_1", out string why), why);
            Assert.IsTrue(ctx.Tech.TryFindSlot(first, out TechTreeDef tree, out TechSlot s));
            Assert.IsNull(ctx.Tech.GetSlotLockReason(tree, s), first);
            Assert.IsTrue(Slot(late).requirements.Any(r => r.type == TechRequirementType.SlotResearched && r.text == comesWith), late);
        }

        [Test]
        public void LinesAndResearchSlotsAddUp()
        {
            int lines = db.All<TechTreeDef>().SelectMany(t => t.Slots).Sum(s => s.grantsTrainLines);
            int slots = db.All<TechTreeDef>().SelectMany(t => t.Slots).Sum(s => s.grantsResearchSlots);
            Assert.AreEqual(10, balance.managerLevels.TrainLinesAt(15) + lines);
            Assert.AreEqual(1, balance.researchSlots);
            Assert.AreEqual(2, slots);
        }
    }
}
