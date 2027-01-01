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
        public void Money_GetsOneNoteInFront()
        {
            Assert.AreEqual($"Finish {Note}$50", Stat.Pictures("Finish $50"));
            Assert.AreEqual("50 trips", Stat.Pictures("50 trips"));
            string marked = Stat.Pictures(Stat.Good("+$35/min"));
            StringAssert.StartsWith($"<nobr>{Note}<link=", marked);
            Assert.AreEqual(marked, Stat.Pictures(marked), "only once");
        }

        [Test]
        public void LinesWithoutAPicture_KeepItsPlaceEmpty()
        {
            GameObject go = new GameObject("t", typeof(RectTransform));
            try
            {
                TMP_Text t = go.AddComponent<TextMeshProUGUI>();
                string empty = Stat.Icon(Stat.NoIcon);
                t.SetStats($"{Stat.Good("$500")}\n{Stat.Xp("20 XP")}\nwords");
                string[] lines = t.text.Split('\n');
                StringAssert.Contains(Note, lines[0]);
                StringAssert.DoesNotContain(empty, lines[0]);
                StringAssert.Contains(empty, lines[1]);
                StringAssert.DoesNotContain(empty, lines[2]);
                t.SetStats(Stat.After("Pays", $"{Stat.Good("$500")}\n{Stat.Xp("20 XP")}"));
                StringAssert.Contains(empty, t.text.Split('\n')[1]);
                t.SetStats($"{Stat.Speed("Speed 5")}\n{Stat.Room("4 wagons")}");
                StringAssert.DoesNotContain("<sprite", t.text);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
