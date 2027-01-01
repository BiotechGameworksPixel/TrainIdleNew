using NUnit.Framework;
using TMPro;
using TrainIdle.Data;
using TrainIdle.EditorTools;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>The small pictures in front of money and materials.</summary>
    public class StatIconTests
    {
        private static TMP_Text Subtitle()
        {
            UiListRow row = AssetDatabase.LoadAssetAtPath<UiListRow>(WidgetHudBuilder.RowPrefabPath);
            return (TMP_Text)new SerializedObject(row).FindProperty("subtitle").objectReferenceValue;
        }

        [Test]
        public void TheListRow_HasAPictureForMoneyAndBothMaterials()
        {
            TMP_SpriteAsset icons = Subtitle().spriteAsset;
            Assert.IsNotNull(icons);
            Assert.AreSame(AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/_Project/Data/UiTheme.asset").statIcons, icons);
            Assert.IsNotNull(icons.spriteSheet);
            Assert.AreEqual(FilterMode.Point, icons.spriteSheet.filterMode);
            string steel = AssetDatabase.LoadAssetAtPath<ResourceDef>("Assets/_Project/Data/Resources/Resource_ScrapSteel.asset").Id;
            string gears = AssetDatabase.LoadAssetAtPath<ResourceDef>("Assets/_Project/Data/Resources/Resource_BrassGears.asset").Id;
            foreach (string name in new[] { "money", steel, gears })
                Assert.AreEqual($"<sprite name=\"{name}\">", Stat.Icon(icons, name));
        }

        [Test]
        public void AMissingPicture_KeepsItsPlaceEmpty()
        {
            Assert.AreEqual($"<sprite name=\"{Stat.NoIcon}\">", Stat.Icon(Subtitle().spriteAsset, "no_such_thing"));
            Assert.AreEqual("", Stat.Icon(null, "money"));
        }

        [Test]
        public void OnePixelOfThePicture_IsOneArtPixel()
        {
            TMP_Text text = Subtitle();
            float em = text.spriteAsset.faceInfo.pointSize;
            Assert.AreEqual(8f * AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/_Project/Data/UiTheme.asset").textPixel, em, 0.01f);
        }
    }
}
