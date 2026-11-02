using NUnit.Framework;
using TrainIdle.Core;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Tests
{
    public class DataTests
    {
        private T Create<T>(string name) where T : GameDefinition
        {
            T def = ScriptableObject.CreateInstance<T>();
            def.name = name;
            // OnValidate is editor-driven; trigger id generation like the inspector would.
            typeof(GameDefinition).GetMethod("OnValidate",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(def, null);
            return def;
        }

        [Test]
        public void IdIsGeneratedFromName()
        {
            ResourceDef steel = Create<ResourceDef>("Steel Plate");
            Assert.AreEqual("steel_plate", steel.Id);
        }

        [Test]
        public void Database_LooksUpByIdAndType()
        {
            ResourceDef steel = Create<ResourceDef>("steel");
            LocomotiveDef loco = Create<LocomotiveDef>("loco_basic");
            DefinitionDatabase db = ScriptableObject.CreateInstance<DefinitionDatabase>();
            db.SetDefinitions(new GameDefinition[] { steel, loco });

            Assert.AreSame(steel, db.Get<ResourceDef>("steel"));
            Assert.IsTrue(db.TryGet("loco_basic", out LocomotiveDef found));
            Assert.AreSame(loco, found);

            // Right id, wrong type
            Assert.IsFalse(db.TryGet("steel", out LocomotiveDef _));
            Assert.Throws<System.Collections.Generic.KeyNotFoundException>(() => db.Get<ResourceDef>("missing"));
        }

        [Test]
        public void Database_ValidateFindsDuplicatesAndNulls()
        {
            ResourceDef a = Create<ResourceDef>("same");
            ResourceDef b = Create<ResourceDef>("same");
            DefinitionDatabase db = ScriptableObject.CreateInstance<DefinitionDatabase>();
            db.SetDefinitions(new GameDefinition[] { a, b, null });

            Assert.AreEqual(2, db.Validate().Count);
        }

        [Test]
        public void UpgradeCostCurve_GrowsGeometrically()
        {
            UpgradeCostCurve curve = new UpgradeCostCurve { baseMoney = 100, growth = 2, materialGrowth = 2 };

            Assert.AreEqual(100, curve.MoneyCostAt(0).ToDouble(), 1e-6);
            Assert.AreEqual(400, curve.MoneyCostAt(2).ToDouble(), 1e-6);
            Assert.AreEqual(40, curve.MaterialCostAt(new ResourceAmount { amount = 10 }, 2));
        }

        [Test]
        public void Locomotive_BiomeSupportUsesFlags()
        {
            LocomotiveDef loco = Create<LocomotiveDef>("loco");
            // default supports Temperate only
            Assert.IsTrue(loco.CanOperateIn(Biome.Temperate));
            Assert.IsFalse(loco.CanOperateIn(Biome.Cold));
        }

        [Test]
        public void Region_RailLevelFollowsWelfare()
        {
            RegionDef region = Create<RegionDef>("region");
            var field = typeof(RegionDef).GetField("welfareLevels",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            field.SetValue(region, new System.Collections.Generic.List<WelfareLevel>
            {
                new WelfareLevel { cargoRequired = 100, railLevel = 1 },
                new WelfareLevel { cargoRequired = 500, railLevel = 2 },
            });

            Assert.AreEqual(0, region.RailLevelAt(0));
            Assert.AreEqual(1, region.RailLevelAt(1));
            Assert.AreEqual(2, region.RailLevelAt(2));
            Assert.AreEqual(2, region.RailLevelAt(99)); // clamps at max level
        }
    }
}
