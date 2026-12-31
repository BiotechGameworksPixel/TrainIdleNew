using System.IO;
using NUnit.Framework;
using TrainIdle.Game;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>Corner mode: only the map device, in a corner.</summary>
    public class CornerModeTests
    {
        private string path;

        [SetUp]
        public void SetUp() => path = Path.Combine(Application.temporaryCachePath, "corner_mode_test.json");

        [TearDown]
        public void TearDown()
        {
            WidgetSettingsStore.UsePath(null);
            if (File.Exists(path)) File.Delete(path);
        }

        [Test]
        public void Frame_IsTheDevice_InTheChosenCorner()
        {
            Assert.AreEqual((1140f, 460f), WidgetLayoutMath.CornerSpan(1600f, 460f, false));
            Assert.AreEqual((0f, 460f), WidgetLayoutMath.CornerSpan(1600f, 460f, true));
            Assert.AreEqual((0f, 300f), WidgetLayoutMath.CornerSpan(300f, 460f, false), "never past the screen");
        }

        [Test]
        public void Choice_IsRemembered_AndOldFilesShowTheWholeWidget()
        {
            File.WriteAllText(path, "{\"version\":3,\"uiSizePercent\":125}");
            WidgetSettingsStore.UsePath(path);
            Assert.IsFalse(WidgetSettingsStore.Current.cornerMode);
            Assert.AreEqual("C", WidgetSettingsStore.Current.hotkeyCorner.key, "old files get the new hotkey");
            WidgetSettingsStore.Edit(s => { s.cornerMode = true; s.cornerLeft = true; });
            WidgetSettingsStore.UsePath(path); // forget the cached copy
            Assert.IsTrue(WidgetSettingsStore.Current.cornerMode);
            Assert.IsTrue(WidgetSettingsStore.Current.cornerLeft);
            Assert.AreEqual(125, WidgetSettingsStore.Current.uiSizePercent);
        }

        [Test]
        public void Prefab_HasTheButton_AndTheHoodShowsOnlyInTheCorner()
        {
            GameObject map = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/PF_MiniMapDevice.prefab"));
            try
            {
                WidgetSettingsStore.UsePath(path);
                CornerModeView view = map.GetComponent<CornerModeView>();
                Assert.IsNotNull(view);
                Assert.IsNotNull(map.transform.Find("CornerButton"));
                Assert.IsNotNull(view.Hood.GetComponent<ControlPanelView>(), "the wear slider");
                Assert.IsFalse(view.Hood.gameObject.activeSelf);
                view.Show(true);
                Assert.IsTrue(view.Hood.gameObject.activeSelf);
                Assert.Greater(view.Height, ((RectTransform)map.transform).rect.height, "stands out over the device");
                view.Show(false);
                Assert.IsFalse(view.Hood.gameObject.activeSelf);
            }
            finally { Object.DestroyImmediate(map); }
        }
    }
}
