using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TrainIdle.Data;
using TrainIdle.Game;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>The Inventory's list of owned locomotives and wagons, and the tabs in its window.</summary>
    public class InventoryTabTests
    {
        private static void SetField(object target, string name, object value)
        {
            for (System.Type t = target.GetType(); t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
                if (f == null) continue;
                f.SetValue(target, value);
                return;
            }
            Assert.Fail($"Field '{name}' not found.");
        }

        private static T Def<T>(string name, int tier) where T : GameDefinition
        {
            TrainSetDef set = ScriptableObject.CreateInstance<TrainSetDef>();
            SetField(set, "tier", tier);
            T d = ScriptableObject.CreateInstance<T>();
            SetField(d, "id", name);
            SetField(d, "displayName", name);
            SetField(d, "set", set);
            return d;
        }

        private static List<StockItem> Stock()
        {
            TrainState one = new TrainState { id = 1 }, two = new TrainState { id = 2 };
            WagonDef coach = Def<WagonDef>("Coach", 0), box = Def<WagonDef>("Box", 1), van = Def<WagonDef>("Van", 0);
            SetField(coach, "category", WagonCategory.Passenger);
            SetField(box, "category", WagonCategory.Cargo);
            SetField(van, "category", WagonCategory.Special);
            return new List<StockItem>
            {
                new StockItem(one, 0, -1, Def<LocomotiveDef>("Mare", 1), null, 3),
                new StockItem(one, 0, 0, null, coach, 5),
                new StockItem(one, 0, 1, null, box, 1),
                new StockItem(two, 1, -1, Def<LocomotiveDef>("Arrow", 2), null, 0),
                new StockItem(two, 1, 0, null, van, 2),
            };
        }

        private static string Names(StockFilter filter, StockSort sort, bool descending) =>
            string.Join(" ", OwnedStock.Pick(Stock(), filter, sort, descending).Select(i => i.Name));

        [Test]
        public void Filters_ShowTheirKind()
        {
            Assert.AreEqual("Mare Coach Box Arrow Van", Names(StockFilter.All, StockSort.Train, false));
            Assert.AreEqual("Mare Arrow", Names(StockFilter.Locomotives, StockSort.Train, false));
            Assert.AreEqual("Coach", Names(StockFilter.Passenger, StockSort.Train, false));
            Assert.AreEqual("Box", Names(StockFilter.Cargo, StockSort.Train, false));
            Assert.AreEqual("Van", Names(StockFilter.Special, StockSort.Train, false));
        }

        [Test]
        public void Sorting_WorksBothWays_AndKeepsTrainOrderForEqualOnes()
        {
            Assert.AreEqual("Arrow Mare Box Coach Van", Names(StockFilter.All, StockSort.Tier, true));
            Assert.AreEqual("Coach Van Mare Box Arrow", Names(StockFilter.All, StockSort.Tier, false));
            Assert.AreEqual("Coach Mare Van Box Arrow", Names(StockFilter.All, StockSort.Level, true));
            Assert.AreEqual("Arrow Box Coach Mare Van", Names(StockFilter.All, StockSort.Name, false));
            Assert.AreEqual("Arrow Van Mare Coach Box", Names(StockFilter.All, StockSort.Train, true));
        }

        [Test]
        public void Window_HasItsTabs()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/Widget/PF_Panel_Inventory.prefab");
            Assert.IsNotNull(prefab);
            Assert.IsTrue(prefab.GetComponent<InventoryPanel>().HasTabs);
        }

        [Test]
        public void OneSortButton_GoesThroughAll_AndTheArrowStandsLeftOfIt()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/Widget/PF_Panel_Inventory.prefab");
            GameObject window = Object.Instantiate(prefab);
            try
            {
                InventoryPanel panel = window.GetComponent<InventoryPanel>();
                Assert.IsTrue(panel.HasSortButton);
                Transform row = panel.SortButton.transform.parent;
                Assert.AreEqual(1, row.GetComponentsInChildren<UiButton>(true).Length);
                Assert.AreEqual(panel.SortButton.transform.GetSiblingIndex() - 1, panel.OrderButton.transform.GetSiblingIndex());

                panel.TurnOrder();
                foreach (StockSort next in new[] { StockSort.Tier, StockSort.Level, StockSort.Name, StockSort.Train })
                {
                    panel.NextSort();
                    Assert.AreEqual(next, panel.Sort);
                    Assert.IsTrue(panel.Descending, "the arrow stays as it is");
                }
                panel.TurnOrder();
                Assert.IsFalse(panel.Descending);
            }
            finally { Object.DestroyImmediate(window); }
        }
    }
}
