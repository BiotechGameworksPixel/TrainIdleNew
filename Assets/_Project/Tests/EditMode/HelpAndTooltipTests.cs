using NUnit.Framework;
using TMPro;
using TrainIdle.EditorTools;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>The i button with a window's help, and the tooltips on list rows.</summary>
    public class HelpAndTooltipTests
    {
        private GameObject root;

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
        }

        [Test]
        public void Tooltip_GoesUnder_OrAbove_AndStaysOnScreen()
        {
            Rect screen = new Rect(0f, 0f, 1000f, 600f);
            Vector2 size = new Vector2(200f, 40f);
            Assert.AreEqual(new Vector2(100f, 295f), UiTooltip.PlaceBeside(new Rect(100f, 300f, 300f, 50f), size, screen, 5f), "under it");
            Assert.AreEqual(new Vector2(100f, 115f), UiTooltip.PlaceBeside(new Rect(100f, 20f, 300f, 50f), size, screen, 5f), "no room: above it");
            Assert.AreEqual(800f, UiTooltip.PlaceBeside(new Rect(900f, 300f, 300f, 50f), size, screen, 5f).x, 1e-3f, "not past the right edge");
        }

        [Test]
        public void Tooltip_WaitsASecond_AndGoesWithTheMouse()
        {
            root = new GameObject("Hud", typeof(RectTransform));
            RectTransform tip = Child("Tooltip", root.transform), plate = Child("Plate", tip), label = Child("Text", plate);
            TextMeshProUGUI text = label.gameObject.AddComponent<TextMeshProUGUI>();
            UiTooltip tooltip = tip.gameObject.AddComponent<UiTooltip>();
            tooltip.Configure(plate, text, 500f, 5f, 2.5f);
            plate.gameObject.SetActive(false);
            UiTooltipTarget a = Child("A", root.transform).gameObject.AddComponent<UiTooltipTarget>();
            UiTooltipTarget b = Child("B", root.transform).gameObject.AddComponent<UiTooltipTarget>();
            a.Text = "What A does";

            tooltip.Enter(a);
            tooltip.Tick(0.6f, false);
            Assert.IsFalse(tooltip.IsShowing);
            tooltip.Tick(0.3f, true);
            tooltip.Tick(0.6f, false);
            Assert.IsFalse(tooltip.IsShowing, "a held button starts the second again");
            tooltip.Tick(0.5f, false);
            Assert.IsTrue(tooltip.IsShowing);
            Assert.AreEqual("What A does", text.text);

            tooltip.Leave(a);
            Assert.IsFalse(tooltip.IsShowing);
            tooltip.Enter(b);
            tooltip.Tick(5f, false);
            Assert.IsFalse(tooltip.IsShowing, "nothing to say");
        }

        [Test]
        public void Rows_HaveATooltip()
        {
            GameObject row = AssetDatabase.LoadAssetAtPath<GameObject>(WidgetHudBuilder.RowPrefabPath);
            root = Object.Instantiate(row);
            UiListRow r = root.GetComponent<UiListRow>();
            UiTooltipTarget target = root.GetComponent<UiTooltipTarget>();
            Assert.IsNotNull(target);
            r.BeginFill().SetText("Lift").SetTooltip("Space between the taskbar and the widget.").EndFill();
            Assert.AreEqual("Space between the taskbar and the widget.", target.Text);
            r.BeginFill().SetText("Width").EndFill();
            Assert.IsTrue(string.IsNullOrEmpty(target.Text), "a reused row doesn't keep the old one");
        }

        [Test]
        public void Windows_HaveHelp_ThatSwapsWithTheContents(
            [Values("Profile", "Shop", "Quests", "Settings", "Inventory", "Train", "Route", "Fleet", "Research", "Map")] string name)
        {
            root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(WidgetHudBuilder.PanelPrefabPath(name)));
            WidgetPanel panel = root.GetComponent<WidgetPanel>();
            Assert.IsTrue(panel.HasHelp);
            GameObject body = root.transform.Find("Body").gameObject;
            Assert.IsFalse(panel.IsHelpOpen);
            Assert.IsTrue(body.activeSelf);
            Assert.Greater(panel.HelpPage.GetComponentsInChildren<TMP_Text>(true).Length, 4);

            panel.ShowHelp(true);
            Assert.IsTrue(panel.IsHelpOpen);
            Assert.IsFalse(body.activeSelf);
            panel.ShowHelp(false);
            Assert.IsFalse(panel.IsHelpOpen);
            Assert.IsTrue(body.activeSelf);
        }

        private static RectTransform Child(string name, Transform parent)
        {
            RectTransform rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            return rt;
        }
    }
}
