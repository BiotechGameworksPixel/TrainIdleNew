using NUnit.Framework;
using TrainIdle.Data;
using TrainIdle.EditorTools;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>The Shop's tabs and cards.</summary>
    public class ShopTabTests
    {
        [Test]
        public void Window_HasItsTabs_AndOneColumn()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WidgetHudBuilder.PanelPrefabPath("Shop"));
            Assert.IsTrue(prefab.GetComponent<ShopPanel>().HasTabs);
            Assert.AreEqual(1, prefab.GetComponentsInChildren<PanelColumn>(true).Length);
        }

        [Test]
        public void EveryModel_HasATab()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:WagonDef"))
            {
                WagonDef w = AssetDatabase.LoadAssetAtPath<WagonDef>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.AreEqual(w.Category.ToString(), ShopPanel.TabFor(w).ToString(), w.name);
            }
            LocomotiveDef loco = ScriptableObject.CreateInstance<LocomotiveDef>();
            Assert.AreEqual(ShopTab.Locomotives, ShopPanel.TabFor(loco));
            Object.DestroyImmediate(loco);
        }

        [Test]
        public void Card_MakesRoomForASecondButton_AndTakesItBack()
        {
            GameObject go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(WidgetHudBuilder.ShopCardPrefabPath));
            try
            {
                ShopCard card = go.GetComponent<ShopCard>();
                RectTransform buy = (RectTransform)card.BuyButton.transform;
                card.SetBuy("$5", null, true).SetOther(null);
                float whole = buy.rect.width;
                card.SetOther("Swap");
                Assert.IsTrue(card.OtherButton.gameObject.activeSelf);
                Assert.Less(buy.rect.width, whole);
                card.SetOther(null);
                Assert.IsFalse(card.OtherButton.gameObject.activeSelf);
                Assert.AreEqual(whole, buy.rect.width, 1e-3f);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
