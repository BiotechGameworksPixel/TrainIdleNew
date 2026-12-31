using NUnit.Framework;
using TrainIdle.Data;
using TrainIdle.EditorTools;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>The tours the windows' i buttons start.</summary>
    public class UiTourTests
    {
        private GameObject root;

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
        }

        [Test]
        public void Windows_HaveATour_WhoseFixedPartsExist(
            [Values("Profile", "Shop", "Quests", "Settings", "Inventory", "Route", "Fleet", "Research", "Map")] string name)
        {
            root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(WidgetHudBuilder.PanelPrefabPath(name)));
            WidgetPanel panel = root.GetComponent<WidgetPanel>();
            Assert.IsTrue(panel.HasTour);
            Assert.IsNull(root.transform.Find("HelpPage"), "the old page is gone");
            Rect button = ((RectTransform)panel.HelpButton.transform).rect;
            Assert.AreEqual(button.width, button.height, 1e-3f, "the i is square");
            Assert.Less(button.width, ((RectTransform)root.transform.Find("CloseButton")).rect.width);

            Assert.Greater(panel.Tour.steps.Count, 4);
            foreach (UiTourStep s in panel.Tour.steps)
            {
                Assert.IsNotEmpty(s.title);
                Assert.IsNotEmpty(s.text, s.title);
                Assert.IsNotEmpty(s.target, s.title);
                foreach (string part in $"{s.target}|{s.elsewhere}".Split('|', '+'))
                {
                    string path = part.Trim();
                    if (path.Length > 0 && path[0] != '@') Assert.IsNotNull(root.transform.Find(path), $"{s.title}: {path}");
                }
                // What the game makes can be missing: then there has to be a place to point at.
                if (s.target.Contains("@")) Assert.IsNotEmpty(s.elsewhere + (s.target.Contains("Body/") ? "x" : ""), s.title);
            }
        }

        [Test]
        public void Plate_GoesWhereThereIsRoom_AndNeverOverTheTarget()
        {
            Rect screen = new Rect(0f, 0f, 1000f, 600f);
            Vector2 size = new Vector2(300f, 150f);
            Check(new Rect(400f, 300f, 100f, 50f), UiTour.Side.Below);
            Check(new Rect(400f, 100f, 100f, 50f), UiTour.Side.Above);
            Check(new Rect(100f, 50f, 100f, 500f), UiTour.Side.Right);
            Check(new Rect(800f, 50f, 100f, 500f), UiTour.Side.Left);
            Check(new Rect(990f, 300f, 10f, 50f), UiTour.Side.Below);
            Check(new Rect(50f, 50f, 900f, 500f), UiTour.Side.Over);

            void Check(Rect target, UiTour.Side side)
            {
                Assert.AreEqual(side, UiTour.PlaceBeside(target, size, screen, 10f, out Rect at));
                if (side != UiTour.Side.Over) Assert.IsFalse(at.Overlaps(target), side.ToString());
                Assert.IsTrue(at.xMin >= 0f && at.yMin >= 0f && at.xMax <= 1000f && at.yMax <= 600f, $"on screen, {side}");
            }
        }

        [Test]
        public void Rows_AreFoundByName_AndForgetItWhenReused()
        {
            root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(WidgetHudBuilder.PanelPrefabPath("Fleet")));
            WidgetPanel panel = root.GetComponent<WidgetPanel>();
            PanelColumn column = root.transform.Find("Body/LeftColumn").GetComponent<PanelColumn>();
            column.BeginRows();
            UiListRow row = column.AddRow().SetKey("rest").SetText("Rest").SetButtonA("Finish", null);
            column.EndRows();
            Assert.AreSame(row.transform, panel.FindTourTarget("@rest"));
            Assert.IsNotNull(panel.FindTourTarget("@rest/ButtonA"));
            Assert.IsNull(panel.FindTourTarget("@rest/ButtonB"), "a hidden button isn't there");

            column.BeginRows();
            column.AddRow().SetText("Something else");
            column.EndRows();
            Assert.IsNull(panel.FindTourTarget("@rest"));
        }

        [Test]
        public void Tour_GoesForwardAndBack_AndEndsAfterTheLastStep()
        {
            root = new GameObject("Hud", typeof(RectTransform), typeof(Canvas));
            GameObject window = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(WidgetHudBuilder.PanelPrefabPath("Fleet")), root.transform);
            WidgetPanel panel = window.GetComponent<WidgetPanel>();
            UiTour tour = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(WidgetHudBuilder.TourPrefabPath), root.transform).GetComponent<UiTour>();

            tour.Begin(panel);
            Assert.AreSame(panel, tour.Panel);
            Assert.AreEqual(0, tour.Index);
            Assert.IsTrue(tour.IsShowing);
            tour.Prev();
            Assert.AreEqual(0, tour.Index);
            tour.Next();
            Assert.AreEqual(1, tour.Index);
            tour.Prev();
            Assert.AreEqual(0, tour.Index);
            tour.Next();
            tour.Next();
            Assert.AreEqual("@needs", panel.Tour.steps[tour.Index].target);
            Assert.IsFalse(tour.TargetFound, "no rows in an empty window: it points at the list");
            for (int i = tour.Index; i < panel.Tour.steps.Count; i++) tour.Next();
            Assert.IsNull(tour.Panel);
            Assert.IsFalse(tour.IsShowing);
        }
    }
}
