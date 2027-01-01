using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Tests
{
    /// <summary>The windows don't all stand on the same board, and every board keeps the layout of the kit's UIBase.</summary>
    public class WindowBoardTests
    {
        private static Image Frame(string name)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/UI/Widget/PF_Panel_{name}.prefab");
            Assert.IsNotNull(prefab, name);
            return prefab.GetComponent<Image>();
        }

        [Test]
        public void EveryWindow_HasItsOwnBoard()
        {
            HashSet<Sprite> seen = new HashSet<Sprite>();
            foreach (string name in new[] { "Profile", "Shop", "Quests", "Settings", "Inventory", "Fleet", "Map", "Research", "Welcome" })
            {
                Sprite board = Frame(name).sprite;
                Assert.IsNotNull(board, name);
                Assert.IsTrue(seen.Add(board), $"{name} has the board of another window ({board.name})");
            }
        }

        [Test]
        public void SettingsRows_ShareOneLineOfAPixel()
        {
            Transform content = Frame("Settings").transform.Find("Body/RightColumn/List/Viewport/Content");
            Assert.AreEqual(-2.5f, content.GetComponent<VerticalLayoutGroup>().spacing, 0.001f); // one art pixel
            SerializedObject column = new SerializedObject(content.GetComponentInParent<TrainIdle.Game.UI.PanelColumn>(true));
            Component row = (Component)column.FindProperty("rowPrefab").objectReferenceValue;
            Assert.AreEqual("SettingsRow", row.GetComponent<Image>().sprite.name);
        }

        [Test]
        public void SettingsTabsAndRows_HaveDifferentFonts()
        {
            Object FontOfTitle(string prefab)
            {
                GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/UI/Widget/{prefab}.prefab");
                SerializedObject row = new SerializedObject(go.GetComponent<TrainIdle.Game.UI.UiListRow>());
                return new SerializedObject(row.FindProperty("title").objectReferenceValue).FindProperty("m_fontAsset").objectReferenceValue;
            }
            Assert.IsNotNull(FontOfTitle("PF_SettingsRow"));
            Assert.AreNotEqual(FontOfTitle("PF_SettingsTab"), FontOfTitle("PF_SettingsRow"));
        }

        [Test]
        public void Boards_HaveTheBordersOfTheKitsWindow()
        {
            Sprite kit = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/UINew/UIBase.png");
            foreach (string name in new[] { "Profile", "Shop", "Quests", "Settings", "Inventory", "Fleet", "Map", "Research" })
            {
                Image frame = Frame(name);
                Assert.AreEqual(kit.border, frame.sprite.border, name);
                Assert.AreEqual(kit.pixelsPerUnit, frame.sprite.pixelsPerUnit, name);
                Assert.AreEqual(Image.Type.Tiled, frame.type, name);
            }
        }
    }
}
