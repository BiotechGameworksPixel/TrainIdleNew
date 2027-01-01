using NUnit.Framework;
using TMPro;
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
