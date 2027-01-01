using NUnit.Framework;
using TMPro;
using TrainIdle.Game;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Tests
{
    /// <summary>Every notification is the same red exclamation mark, without a number.</summary>
    public class NotifyMarkTests
    {
        [Test]
        public void RailButtons_ShowTheMarkAndNoText()
        {
            foreach (string name in new[] { "PF_LeftRail", "PF_TrainRail" })
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/UI/Widget/{name}.prefab");
                foreach (WidgetRailButton rb in prefab.GetComponentsInChildren<WidgetRailButton>(true))
                {
                    GameObject badge = (GameObject)new SerializedObject(rb).FindProperty("badgeRoot").objectReferenceValue;
                    Assert.IsNotNull(badge, rb.name);
                    Assert.IsEmpty(badge.GetComponentsInChildren<TMP_Text>(true), rb.name);
                    Image img = badge.GetComponent<Image>();
                    Assert.AreEqual("Badge", img.sprite.name, rb.name);
                    Assert.AreEqual(img.sprite.rect.size * 2.5f, img.rectTransform.sizeDelta, rb.name); // one art pixel = 2.5
                }
            }
        }

        [Test]
        public void ListRow_ShowsTheMarkOnlyWhenAsked()
        {
            GameObject root = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                UiListRow row = Object.Instantiate(AssetDatabase.LoadAssetAtPath<UiListRow>("Assets/_Project/Prefabs/UI/Widget/PF_UiListRow.prefab"), root.transform);
                Image mark = row.transform.Find("Content/Mark").GetComponent<Image>();
                Assert.AreEqual("Badge", mark.sprite.name);
                Assert.AreEqual(mark.sprite.rect.size * 2.5f, mark.rectTransform.sizeDelta);
                RectTransform button = (RectTransform)row.transform.Find("ButtonA");
                row.BeginFill().SetText("Train 1").SetButtonA("Open", () => { }).SetMark(true).EndFill();
                Assert.IsTrue(mark.gameObject.activeSelf);
                float x = button.anchoredPosition.x;
                Assert.LessOrEqual(x, mark.rectTransform.anchoredPosition.x - mark.rectTransform.sizeDelta.x, "the button stands left of the mark");
                row.BeginFill().SetText("Train 1").SetButtonA("Open", () => { }).SetMark(false).EndFill();
                Assert.AreEqual(x, button.anchoredPosition.x, "the buttons of a list line up");

                float Height(string text, bool on)
                {
                    row.BeginFill().SetText("Train 1", text).SetMark(on).EndFill();
                    ((ILayoutElement)row).CalculateLayoutInputVertical();
                    return row.preferredHeight;
                }
                float high = Height("One\nTwo\nThree\nFour", false);
                Assert.Less(Height("One", true), high, "a line that gets its mark loses its text, and the room for it");
                row.BeginFill().SetText("Train 1").EndFill();
                Assert.IsFalse(mark.gameObject.activeSelf);
            }
            finally { Object.DestroyImmediate(root); }
            Assert.IsTrue(TrainAttentionRules.NeedsPlayer(TrainAttention.FreeWagonSlot));
            Assert.IsFalse(TrainAttentionRules.NeedsPlayer(TrainAttention.BrokenDown), "starts again by itself");
        }

        [Test]
        public void MapMark_IsTheSameSprite()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/PF_MiniMapDevice.prefab");
            SerializedObject view = new SerializedObject(prefab.GetComponentInChildren<MiniMapWidgetView>(true));
            Sprite mark = (Sprite)view.FindProperty("attentionBadgeSprite").objectReferenceValue;
            Assert.AreEqual("Badge", mark != null ? mark.name : null);
            Assert.AreEqual(mark.rect.width * 2.5f, view.FindProperty("attentionBadgeSize").floatValue, 0.001f);
        }
    }
}
