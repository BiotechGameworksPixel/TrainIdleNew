using NUnit.Framework;
using TrainIdle.Data;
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
        public void Bottom_HasThreeButtons_ThatDontOverlap()
        {
            FleetPanel panel = AssetDatabase.LoadAssetAtPath<GameObject>(WidgetHudBuilder.PanelPrefabPath("Fleet")).GetComponent<FleetPanel>();
            Assert.IsTrue(panel.HasBottom);
            RectTransform bar = (RectTransform)panel.RetireButton.transform.parent, retire = (RectTransform)panel.RetireButton.transform,
                shop = (RectTransform)panel.ShopButton.transform, tree = (RectTransform)panel.TechTreeButton.transform;
            float width = ((RectTransform)panel.transform).sizeDelta.x + bar.sizeDelta.x;
            Assert.Less(width * 0.5f + retire.anchoredPosition.x + retire.sizeDelta.x * 0.5f, width + shop.anchoredPosition.x - shop.sizeDelta.x);
            Assert.LessOrEqual(shop.anchoredPosition.x, tree.anchoredPosition.x - tree.sizeDelta.x);
            TMPro.TMP_Text ask = panel.RetireButton.Label;
            Assert.LessOrEqual(ask.GetPreferredValues("Are you sure?").x, retire.sizeDelta.x + ask.rectTransform.sizeDelta.x);
        }

        [Test]
        public void Row_Alert_IsRed_AndGoesBack()
        {
            root = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            UiListRow row = Object.Instantiate(AssetDatabase.LoadAssetAtPath<UiListRow>("Assets/_Project/Prefabs/UI/Widget/PF_FleetRow.prefab"), root.transform);
            Assert.AreEqual(0f, row.GetComponent<Image>().color.a, "no box");
            TMPro.TMP_Text title = row.transform.Find("Content").GetComponentInChildren<TMPro.TMP_Text>();
            row.BeginFill().SetText("Bonuses", "x").EndFill();
            Color normal = title.color;
            row.BeginFill().SetText("Needs you", "no route").SetAlert(true).EndFill();
            Assert.Greater(title.color.r, title.color.g + 0.3f);
            row.BeginFill().SetText("Bonuses", "x").EndFill();
            Assert.AreEqual(normal, title.color);
            Assert.AreEqual(0f, row.GetComponent<Image>().color.a, "still no box");
        }

        [Test]
        public void Tooltip_OfAButton_WinsOverItsRow()
        {
            root = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            UiTooltip tip = new GameObject("Tip", typeof(RectTransform)).AddComponent<UiTooltip>();
            tip.transform.SetParent(root.transform, false);
            RectTransform plate = new GameObject("Plate", typeof(RectTransform)).GetComponent<RectTransform>();
            plate.SetParent(tip.transform, false);
            TMPro.TextMeshProUGUI text = new GameObject("Text", typeof(RectTransform)).AddComponent<TMPro.TextMeshProUGUI>();
            text.transform.SetParent(plate, false);
            tip.Configure(plate, text, 200f, 5f, 2.5f);
            plate.gameObject.SetActive(false);
            UiTooltipTarget row = new GameObject("Row", typeof(RectTransform)).AddComponent<UiTooltipTarget>(), button = new GameObject("Button", typeof(RectTransform)).AddComponent<UiTooltipTarget>();
            row.transform.SetParent(root.transform, false);
            button.transform.SetParent(row.transform, false);
            row.Text = "row";
            button.Text = "button";

            tip.Enter(button); tip.Enter(row); // Unity's order when the mouse comes straight onto the button
            tip.Tick(5f, false);
            Assert.AreEqual("button", text.text);
            tip.Leave(button); // onto the row beside it
            tip.Tick(5f, false);
            Assert.AreEqual("row", text.text);
            tip.Leave(row);
            tip.Tick(5f, false);
            Assert.IsFalse(tip.IsShowing);
        }

        [Test]
        public void OpenButton_ShowsAnEye_InsteadOfItsWord()
        {
            root = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            UiListRow row = Object.Instantiate(AssetDatabase.LoadAssetAtPath<UiListRow>(WidgetHudBuilder.RowPrefabPath), root.transform);
            UiTheme look = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/_Project/Data/UiTheme.asset");
            UiButton a = row.transform.Find("ButtonA").GetComponent<UiButton>();
            GameObject eye = a.Label.transform.Find("ViewSign").gameObject;

            row.BeginFill().SetText("Train 1", "Text").SetButtonA("Open", () => { }, true, UiButtonStyle.View).EndFill();
            Assert.IsTrue(eye.activeSelf);
            Assert.IsEmpty(a.Label.text);
            Assert.AreSame(look.buttonView.normal, a.GetComponent<Image>().sprite);
            Assert.AreEqual(21f * look.ArtPixel, ((RectTransform)a.transform).sizeDelta.x, 0.01f, "as wide as it is drawn");

            row.BeginFill().SetText("Train 1", "Text").SetButtonA("Claim", () => { }).EndFill();
            Assert.IsFalse(eye.activeSelf);
            Assert.AreEqual("Claim", a.Label.text);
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
            Color gold = card.LevelColour;
            Material outlined = card.transform.Find("Level").GetComponent<TMPro.TMP_Text>().fontSharedMaterial;
            card.SetLevel(3, 10);
            Color blue = card.LevelColour;
            Assert.Greater(blue.b, blue.r);
            Assert.AreNotSame(outlined, card.transform.Find("Level").GetComponent<TMPro.TMP_Text>().fontSharedMaterial, "only the highest level has the dark line");
            card.SetLevel(0, 10);
            Assert.AreNotEqual(blue, card.LevelColour);
            Assert.AreNotEqual(gold, card.LevelColour);
            Assert.Greater(gold.r, gold.b);
            card.SetLevel(10, 10);
            RectTransform level = (RectTransform)card.transform.Find("Level"), name = (RectTransform)card.transform.Find("Title");
            Assert.AreEqual(Vector2.one, level.anchorMin, "top right corner");
            Assert.LessOrEqual(name.anchoredPosition.x + name.sizeDelta.x, level.anchoredPosition.x - level.sizeDelta.x + 3f, "the name ends before the level");
            Assert.LessOrEqual(level.GetComponent<TMPro.TMP_Text>().GetPreferredValues("Lv.10/10").x, level.sizeDelta.x);
            Assert.Greater(Height("1\n2\n3\n4\n5\n6"), low + 40f);
            Assert.AreEqual(low, Height("One line"), 0.1f, "less text: low again");

            card.SetUp("Up $123.45K", null, true).SetTech("Tech", null).SetTakeOff("Take off", null).PlaceButtons();
            RectTransform up = (RectTransform)card.UpButton.transform, tech = (RectTransform)card.TechButton.transform, sell = (RectTransform)card.SellButton.transform;
            Assert.IsTrue(card.TechButton.Label.transform.Find("Wrench").gameObject.activeSelf);
            Assert.IsEmpty(card.TechButton.Label.text);
            Assert.Less(tech.sizeDelta.x, up.sizeDelta.x);
            Assert.LessOrEqual(tech.anchoredPosition.x, up.anchoredPosition.x - up.sizeDelta.x);
            Assert.LessOrEqual(sell.anchoredPosition.x, tech.anchoredPosition.x - tech.sizeDelta.x);
            card.SetTakeOff(null, null).PlaceButtons();
            Assert.IsFalse(sell.gameObject.activeSelf);
        }
    }
}
