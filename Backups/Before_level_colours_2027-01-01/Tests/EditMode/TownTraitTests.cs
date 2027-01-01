using System.Collections.Generic;
using NUnit.Framework;
using TrainIdle.Data;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.Tests.EditMode
{
    /// <summary>Town characteristics: each kind of town favours a different kind of wagon.</summary>
    public class TownTraitTests
    {
        private readonly List<Object> made = new List<Object>();

        [TearDown]
        public void Clean() { foreach (Object o in made) if (o != null) Object.DestroyImmediate(o); made.Clear(); }

        private StationDef Town(params TownTrait[] traits)
        {
            StationDef st = ScriptableObject.CreateInstance<StationDef>();
            st.SetTownTraits(traits);
            st.ApplyTraitPresets(); // the sliders decide the pay; traits are presets
            made.Add(st);
            return st;
        }

        /// <summary>Money per leg-unit for a passenger wagon (seats × comfort fit), no region weights.</summary>
        private static float Seats(StationDef st, float seats, float comfort, int level = 0)
        {
            st.GetPayProfile(level, out float pv, out float pc, out _, out _);
            return seats * (Mathf.Min(1f, comfort) * pv + Mathf.Max(0f, comfort - 1f) * pc);
        }

        private static float Cargo(StationDef st, float tonnes, float care)
        {
            st.GetPayProfile(0, out _, out _, out float cv, out float need);
            return tonnes * TownTraits.CargoSuitability(care, cv, need);
        }

        [Test]
        public void OrdinaryTownIsNeutralForPlainWagons()
        {
            StationDef st = Town();
            st.GetPayProfile(0, out float pv, out float pc, out float cv, out float need);
            Assert.AreEqual(1f, pv, 1e-5f); Assert.AreEqual(1f, pc, 1e-5f); Assert.AreEqual(1f, cv, 1e-5f);
            Assert.AreEqual(TownTraits.DefaultCareNeed, need, 1e-5f);
            Assert.AreEqual(1f, TownTraits.CargoSuitability(1f, cv, need), 1e-5f, "a plain boxcar earns exactly as before");
            Assert.AreEqual("Ordinary town", st.TownTraitNames);
        }

        [Test]
        public void CommuterTownsPreferCoachesUpscaleCitiesPreferParlors()
        {
            // Tier 1: Iron Coach 20 seats ×1.1, Iron Parlor 9 seats ×2.7.
            StationDef commuter = Town(TownTrait.CommuterTown), upscale = Town(TownTrait.UpscaleCity);
            Assert.Greater(Seats(commuter, 20f, 1.1f), Seats(commuter, 9f, 2.7f), "commuters: many cheap seats win");
            Assert.Greater(Seats(upscale, 9f, 2.7f), Seats(upscale, 20f, 1.1f), "upscale: comfort wins");
        }

        [Test]
        public void ArtisanTownsPreferCarefulVansTradeHubsPreferBulk()
        {
            // Tier 1: Padded Van 17 t care 2.0, Iron Flatbed 34 t care 0.6, Iron Hopper 26 t care 0.75.
            StationDef artisan = Town(TownTrait.ArtisanTown), hub = Town(TownTrait.TradeHub), plain = Town();
            Assert.Greater(Cargo(artisan, 17f, 2f), Cargo(artisan, 34f, 0.6f), "delicate goods: the padded van wins");
            Assert.Greater(Cargo(artisan, 17f, 2f), Cargo(artisan, 26f, 0.75f));
            Assert.Greater(Cargo(hub, 34f, 0.6f), Cargo(hub, 17f, 2f), "bulk: the flatbed wins");
            Assert.Greater(Cargo(plain, 34f, 0.6f), Cargo(plain, 17f, 2f), "ordinary towns still like big loads");
            Assert.Greater(Cargo(hub, 34f, 0.6f), Cargo(plain, 34f, 0.6f), "trade hubs pay more per tonne");
        }

        [Test]
        public void TownsGetPosherAsTheyGrow()
        {
            StationDef st = Town(), boom = Town(TownTrait.Boomtown);
            st.GetPayProfile(0, out float pv0, out float pc0, out _, out _);
            st.GetPayProfile(10, out float pv10, out float pc10, out _, out _);
            Assert.Greater(pc10, pc0, "comfort pays more at a bigger town");
            Assert.Less(pv10, pv0, "cheap seats pay a little less");
            boom.GetPayProfile(10, out _, out float bc10, out _, out _);
            boom.GetPayProfile(0, out _, out float bc0, out _, out _);
            Assert.Greater(bc10 / bc0, pc10 / pc0, "boomtowns get posh faster");
        }

        [Test]
        public void SlidersRunFromComfortToCrowdsAndCarefulToBulk()
        {
            TownTraits.PassengerPay(1f, 1f, out float seats, out float comfort);
            Assert.AreEqual(1.6f, seats, 1e-4f); Assert.AreEqual(0.4f, comfort, 1e-4f);
            TownTraits.PassengerPay(-1f, 1f, out seats, out comfort);
            Assert.AreEqual(0.7f, seats, 1e-4f); Assert.AreEqual(1.9f, comfort, 1e-4f);
            TownTraits.PassengerPay(0f, 1f, out seats, out comfort);
            Assert.AreEqual(1f, seats, 1e-4f); Assert.AreEqual(1f, comfort, 1e-4f);
            TownTraits.CargoPay(1f, 1f, out float tonnes, out float need);
            Assert.AreEqual(1.6f, tonnes, 1e-4f); Assert.AreEqual(0f, need, 1e-4f);
            TownTraits.CargoPay(-1f, 1f, out tonnes, out need);
            Assert.AreEqual(0.8f, tonnes, 1e-4f); Assert.AreEqual(2f, need, 1e-4f);
            TownTraits.PassengerPay(0f, 0.5f, out seats, out _);
            Assert.AreEqual(0.5f, seats, 1e-4f, "demand scales everything");
        }

        [Test]
        public void TraitsArePresetsAndDescribeThemselves()
        {
            StationDef st = Town(TownTrait.TradeHub, TownTrait.ArtisanTown);
            Assert.AreEqual(0f, st.CargoLean, 1e-4f, "two presets average: bulk + careful = middle");
            Assert.AreEqual("Trade hub · Artisan town", st.TownTraitNames);
            StationDef hub = Town(TownTrait.TradeHub);
            Assert.AreEqual(1f, hub.CargoLean, 1e-4f);
            StringAssert.Contains("bulk", Town(TownTrait.MiningCamp).Wants(0));
            StringAssert.Contains("few passengers", Town(TownTrait.MiningCamp).Wants(0));
            StringAssert.Contains("careful", Town(TownTrait.ArtisanTown).Wants(0));
            StringAssert.Contains("seats", Town(TownTrait.CommuterTown).Wants(0));
            StringAssert.Contains("comfort", Town(TownTrait.UpscaleCity).Wants(0));
            StringAssert.Contains("[----o----]", TownTraits.Bar(0f, "Comfort", "Crowds"));
            StringAssert.Contains("[--------o]", TownTraits.Bar(1f, "Comfort", "Crowds"));
        }

        [Test]
        public void TheKnobMovesTowardsComfortAsTheTownGrows()
        {
            StationDef st = Town();
            Assert.AreEqual(0f, st.PassengerLeanAt(0), 1e-5f);
            Assert.Less(st.PassengerLeanAt(10), -0.2f);
            Assert.AreEqual(-1f, Town(TownTrait.UpscaleCity).PassengerLeanAt(30), 1e-5f, "never past the end");
        }

        [Test]
        public void EveryTraitHasANameAndDescription()
        {
            foreach (TownTrait t in System.Enum.GetValues(typeof(TownTrait)))
            {
                if (t == TownTrait.None) continue;
                TownTraitInfo info = TownTraits.Get(t);
                Assert.IsFalse(string.IsNullOrEmpty(info.Description), t.ToString());
                Assert.AreNotEqual("—", info.Name, t.ToString());
            }
        }

        [Test]
        public void ProjectContent_TownsHaveTraitsAndCarefulVansExist()
        {
            int towns = 0, withTraits = 0;
            foreach (string g in AssetDatabase.FindAssets("t:StationDef"))
            {
                StationDef st = AssetDatabase.LoadAssetAtPath<StationDef>(AssetDatabase.GUIDToAssetPath(g));
                towns++;
                if (st.HasTownTraits) withTraits++;
            }
            if (withTraits == 0) Assert.Ignore("Run TrainIdle ▸ Setup ▸ Ensure Town Characteristics.");
            Assert.AreEqual(towns, withTraits, "every town has a character");
            int moved = 0;
            foreach (string g in AssetDatabase.FindAssets("t:StationDef"))
            {
                StationDef st = AssetDatabase.LoadAssetAtPath<StationDef>(AssetDatabase.GUIDToAssetPath(g));
                if (Mathf.Abs(st.PassengerLean) > 0.05f || Mathf.Abs(st.CargoLean) > 0.05f) moved++;
            }
            Assert.GreaterOrEqual(moved, towns - 1, "the towns' sliders are set (not all in the middle)");
            int vans = 0;
            foreach (string g in AssetDatabase.FindAssets("t:WagonDef"))
            {
                WagonDef w = AssetDatabase.LoadAssetAtPath<WagonDef>(AssetDatabase.GUIDToAssetPath(g));
                if (w.Kind == WagonKind.CarefulVan) { vans++; Assert.Greater(w.Care, 1.4f, w.Id); }
                if (w.Kind == WagonKind.HeavyFlatbed) Assert.Less(w.Care, 1f, w.Id + " is rough");
            }
            Assert.GreaterOrEqual(vans, 4);
        }
    }
}
