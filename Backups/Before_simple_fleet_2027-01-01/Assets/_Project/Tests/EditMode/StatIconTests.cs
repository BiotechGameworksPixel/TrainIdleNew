using NUnit.Framework;
using TMPro;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>The small pictures in front of money and materials.</summary>
    public class StatIconTests
    {
        private const string Note = "<sprite name=\"money\">";
        private static UiTheme Theme => AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/_Project/Data/UiTheme.asset");
        private static ResourceDef Resource(string name) => AssetDatabase.LoadAssetAtPath<ResourceDef>($"Assets/_Project/Data/Resources/Resource_{name}.asset");

        [Test]
        public void EveryText_FindsThePictures()
        {
            TMP_SpriteAsset icons = TMP_Settings.defaultSpriteAsset;
            Assert.IsNotNull(icons);
            Assert.AreSame(Theme.statIcons, icons);
            Assert.AreEqual(FilterMode.Point, icons.spriteSheet.filterMode);
            Assert.AreEqual(8f * Theme.textPixel, icons.faceInfo.pointSize, 0.01f, "one pixel of a picture is one art pixel");
            Assert.AreEqual(Note, Stat.Icon("money"));
            Assert.IsNotEmpty(Stat.Icon(Resource("ScrapSteel")));
            Assert.IsNotEmpty(Stat.Icon(Resource("BrassGears")));
            Assert.IsNotEmpty(Stat.Icon(Stat.NoIcon));
            Assert.IsEmpty(Stat.Icon("no_such_thing"));
        }

        [Test]
        public void Money_GetsOneNoteInFront_OnlyWhileThereIsOne()
        {
            if (!Stat.MoneyPicture)
            {
                Assert.AreEqual("Finish $50", Stat.Pictures("Finish $50"));
                Assert.AreEqual(Stat.Good("+$35/min"), Stat.Pictures(Stat.Good("+$35/min")));
                return;
            }
            Assert.AreEqual($"Finish {Note}$50", Stat.Pictures("Finish $50"));
            Assert.AreEqual("50 trips", Stat.Pictures("50 trips"));
            string marked = Stat.Pictures(Stat.Good("+$35/min"));
            StringAssert.StartsWith($"<nobr>{Note}<link=", marked);
            Assert.AreEqual(marked, Stat.Pictures(marked), "only once");
        }

        [Test]
        public void OnlyAMaterialWithoutAPicture_KeepsItsPlaceEmpty()
        {
            GameObject go = new GameObject("t", typeof(RectTransform));
            try
            {
                TMP_Text t = go.AddComponent<TextMeshProUGUI>();
                string empty = Stat.Icon(Stat.NoIcon);
                ResourceDef scrap = Resource("ScrapSteel"), lumber = Resource("ResinLumber");
                string paid = $"{Stat.Good("$500")}\n{Stat.Of(scrap, "2 Scrap Steel")}\n{Stat.Of(lumber, "3 Resin Lumber")}\n{Stat.Xp("20 XP")}";
                foreach (string text in new[] { $"{paid}\nwords", Stat.After("Pays", paid) })
                {
                    t.SetStats(text);
                    string[] lines = t.text.Split('\n');
                    Assert.AreEqual(Stat.MoneyPicture, lines[0].Contains(Note));
                    StringAssert.DoesNotContain(empty, lines[0]);
                    StringAssert.Contains(Stat.Icon(scrap), lines[1]);
                    StringAssert.Contains(empty, lines[2]);
                    Assert.AreEqual(Stat.MoneyPicture, lines[3].Contains(empty), "XP starts at the edge, like the money");
                }
                t.SetStats(Stat.Of(lumber, "3 Resin Lumber"));
                StringAssert.DoesNotContain("<sprite", t.text, "alone it needs no empty place");
                t.SetStats($"{Stat.Speed("Speed 5")}\n{Stat.Room("4 wagons")}");
                StringAssert.DoesNotContain("<sprite", t.text);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
