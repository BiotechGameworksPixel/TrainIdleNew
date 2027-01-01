using NUnit.Framework;
using TrainIdle.EditorTools;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Tests
{
    /// <summary>The Fleet manager's boxes for the parts of a train, and the Profile's tabs.</summary>
    public class FleetManagerTests
    {
        private GameObject root;

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
        }

        [Test]
        public void Windows_HaveTheirParts()
        {
            Assert.IsTrue(AssetDatabase.LoadAssetAtPath<GameObject>(WidgetHudBuilder.PanelPrefabPath("Fleet")).GetComponent<FleetPanel>().HasParts);
            Assert.IsTrue(AssetDatabase.LoadAssetAtPath<GameObject>(WidgetHudBuilder.PanelPrefabPath("Profile")).GetComponent<ProfilePanel>().HasTabs);
        }

        [Test]
        public void Levels_AreTexts_NotBars()
        {
            foreach (string path in new[] { WidgetHudBuilder.PartCardPrefabPath, WidgetHudBuilder.PanelPrefabPath("Profile") })
                Assert.IsEmpty(AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<UiBar>(true), path);
        }

        [Test]
        public void Card_IsAsHighAsItsText_AndItsButtonsDontOverlap()
        {
            root = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            TrainPartCard card = Object.Instantiate(AssetDatabase.LoadAssetAtPath<TrainPartCard>(WidgetHudBuilder.PartCardPrefabPath), root.transform);
            float Height(string text)
            {
                card.SetText("Passenger Coach", text);
                ((ILayoutElement)card).CalculateLayoutInputVertical();
                return card.preferredHeight;
            }
            float low = Height("One line");
            card.SetLevel(10, 10);
            Assert.AreEqual("Lv.10/10", card.Level);
            RectTransform level = (RectTransform)card.transform.Find("Level"), name = (RectTransform)card.transform.Find("Title");
            Assert.AreEqual(Vector2.one, level.anchorMin, "top right corner");
            Assert.LessOrEqual(name.anchoredPosition.x + name.sizeDelta.x, level.anchoredPosition.x - level.sizeDelta.x + 3f, "the name ends before the level");
            Assert.LessOrEqual(level.GetComponent<TMPro.TMP_Text>().GetPreferredValues("Lv.10/10").x, level.sizeDelta.x);
            Assert.Greater(Height("1\n2\n3\n4\n5\n6"), low + 40f);
            Assert.AreEqual(low, Height("One line"), 0.1f, "less text: low again");

            card.SetUp("Up $123.45K", null, true).SetTech("Tech", null).SetTakeOff("Take off", null).PlaceButtons();
            RectTransform up = (RectTransform)card.UpButton.transform, tech = (RectTransform)card.TechButton.transform, sell = (RectTransform)card.SellButton.transform;
            Assert.LessOrEqual(tech.anchoredPosition.x, up.anchoredPosition.x - up.sizeDelta.x);
            Assert.LessOrEqual(sell.anchoredPosition.x, tech.anchoredPosition.x - tech.sizeDelta.x);
            card.SetTakeOff(null, null).PlaceButtons();
            Assert.IsFalse(sell.gameObject.activeSelf);
        }
    }
}
