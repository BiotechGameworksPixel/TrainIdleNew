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
        public void Cards_StandInTwoRows_ThatFitTheWindow_AndGoOnToTheSide()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WidgetHudBuilder.PanelPrefabPath("Shop"));
            UnityEngine.UI.ScrollRect scroll = prefab.GetComponentInChildren<UnityEngine.UI.ScrollRect>(true);
            UnityEngine.UI.GridLayoutGroup grid = scroll.content.GetComponent<UnityEngine.UI.GridLayoutGroup>();
            Assert.IsTrue(scroll.horizontal && !scroll.vertical);
            Assert.AreEqual(UnityEngine.UI.GridLayoutGroup.Constraint.FixedRowCount, grid.constraint);
            Assert.AreEqual(2, grid.constraintCount);
            RectTransform body = (RectTransform)prefab.transform.Find("Body");
            float room = prefab.GetComponent<WidgetPanel>().HeightRange.x + body.sizeDelta.y + scroll.viewport.sizeDelta.y;
            Assert.LessOrEqual(2f * grid.cellSize.y + grid.spacing.y, room + 0.1f);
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
        public void Card_ShowsItsTierOverTheStats_EachInItsOwnColour()
        {
            UiTheme theme = AssetDatabase.LoadAssetAtPath<UiTheme>(WidgetHudBuilder.ThemeAssetPath);
            GameObject go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(WidgetHudBuilder.ShopCardPrefabPath));
            try
            {
                ShopCard card = go.GetComponent<ShopCard>();
                Assert.IsTrue(card.HasTier);
                TMPro.TMP_Text tier = go.transform.Find("Content/Tier").GetComponent<TMPro.TMP_Text>();
                RectTransform stats = (RectTransform)go.transform.Find("Content/Stats");
                Assert.LessOrEqual(stats.anchoredPosition.y, tier.rectTransform.anchoredPosition.y - tier.rectTransform.sizeDelta.y + 0.1f);
                var seen = new System.Collections.Generic.HashSet<Color>();
                for (int t = 0; t <= 4; t++)
                {
                    card.SetTier(t);
                    Assert.AreEqual($"Tier {t}", tier.text);
                    Assert.AreEqual(theme.tierText[t], tier.color);
                    Assert.IsTrue(seen.Add(tier.color), tier.text);
                }
                Assert.AreNotSame(theme.statGroup, theme.statGroupOwn);
            }
            finally { Object.DestroyImmediate(go); }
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
