using System.IO;
using NUnit.Framework;
using TrainIdle.EditorTools;
using TrainIdle.Game;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TrainIdle.Tests
{
    /// <summary>Settings with four pages: changing keys, and old files whose options are gone.</summary>
    public class SimpleSettingsTests
    {
        private string path;
        private int changes;

        [SetUp]
        public void SetUp()
        {
            path = Path.Combine(Path.GetTempPath(), $"train_idle_settings_{System.Guid.NewGuid():N}.json");
            WidgetSettingsStore.UsePath(path);
            WidgetHudController.RegisterShortcuts();
            changes = 0;
        }

        [TearDown]
        public void TearDown()
        {
            KeyBindings.CancelCapture();
            WidgetSettingsStore.UsePath(null);
            if (File.Exists(path)) File.Delete(path);
        }

        private static string Action(WidgetPanelId id) => WidgetHudController.ShortcutAction(id);

        private void Wait(WidgetPanelId id) => KeyBindings.BeginCapture(Action(id), () => changes++);

        /// <summary>What a restart of the game reads.</summary>
        private static Key Reloaded(WidgetPanelId id)
        {
            WidgetSettingsStore.Load();
            return KeyBindings.Get(Action(id));
        }

        [Test]
        public void AFreeKey_IsTakenAtOnce_AndSaved()
        {
            Wait(WidgetPanelId.Map);
            KeyBindings.CapturePress(Key.LeftShift);
            Assert.AreEqual(Action(WidgetPanelId.Map), KeyBindings.CapturingAction, "a modifier alone doesn't count");
            KeyBindings.CapturePress(Key.J);
            Assert.IsNull(KeyBindings.CapturingAction);
            Assert.AreEqual(1, changes);
            Assert.AreEqual(Key.J, Reloaded(WidgetPanelId.Map));
        }

        [Test]
        public void ATakenKey_IsAskedAbout_AndSwapsWhenPressedAgain()
        {
            Wait(WidgetPanelId.Map);
            KeyBindings.CapturePress(Key.B);
            StringAssert.Contains("Shop", KeyBindings.CaptureMessage);
            Assert.AreEqual(Key.M, KeyBindings.Get(Action(WidgetPanelId.Map)), "nothing changed yet");
            KeyBindings.CapturePress(Key.I);
            StringAssert.Contains("Inventory", KeyBindings.CaptureMessage);
            KeyBindings.CapturePress(Key.B);
            Assert.IsNotNull(KeyBindings.CapturingAction, "B was not the last one asked about");
            KeyBindings.CapturePress(Key.B);
            Assert.IsNull(KeyBindings.CapturingAction);
            Assert.AreEqual(Key.B, Reloaded(WidgetPanelId.Map));
            Assert.AreEqual(Key.M, KeyBindings.Get(Action(WidgetPanelId.Shop)));
            KeyBindings.Set(Action(WidgetPanelId.Map), Key.M);
            Assert.AreEqual(Key.B, KeyBindings.Get(Action(WidgetPanelId.Shop)), "and back");
            Assert.AreEqual(0, WidgetSettingsStore.Current.keyBindings.Count, "defaults are not written down");
        }

        [Test]
        public void EscKeeps_DeleteEmpties_FixedKeysAreRefused()
        {
            Wait(WidgetPanelId.Map);
            KeyBindings.CapturePress(Key.F11);
            Assert.IsNotNull(KeyBindings.CaptureMessage);
            KeyBindings.CapturePress(Key.F1);
            Assert.IsNotNull(KeyBindings.CaptureMessage);
            KeyBindings.CapturePress(Key.Escape);
            Assert.IsNull(KeyBindings.CapturingAction);
            Assert.IsNull(KeyBindings.CaptureMessage);
            Assert.AreEqual(Key.M, Reloaded(WidgetPanelId.Map));
            Wait(WidgetPanelId.Map);
            KeyBindings.CapturePress(Key.Delete);
            Assert.AreEqual(Key.None, Reloaded(WidgetPanelId.Map));
        }

        [Test]
        public void AKeyThatWorksFromAnyApp_IsRefused()
        {
            WidgetSettingsStore.Edit(s => GlobalHotkeys.Set(s, GlobalHotkeys.All[0], new Hotkey("F8", false, false)));
            Wait(WidgetPanelId.Map);
            KeyBindings.CapturePress(Key.F8);
            KeyBindings.CapturePress(Key.F8);
            StringAssert.Contains(GlobalHotkeys.All[0].Name, KeyBindings.CaptureMessage);
            Assert.AreEqual(Key.M, KeyBindings.Get(Action(WidgetPanelId.Map)));
        }

        [Test]
        public void GlobalHotkeys_Swap_Empty_AndGoBack()
        {
            WidgetSettings s = new WidgetSettings();
            GlobalHotkeys.Entry show = GlobalHotkeys.All[0], corner = GlobalHotkeys.All[1];
            Assert.IsTrue(show.IsDefault(s));
            Assert.AreSame(corner, GlobalHotkeys.UsedBy(s, new Hotkey("C"), show));
            GlobalHotkeys.Set(s, show, new Hotkey("C"));
            Assert.AreEqual("C", s.hotkeyShowHide.key);
            Assert.AreEqual("W", s.hotkeyCorner.key);
            Assert.IsFalse(corner.IsDefault(s));
            GlobalHotkeys.Set(s, show, new Hotkey(""));
            s.Sanitize();
            Assert.IsFalse(s.hotkeyShowHide.IsSet, "stays empty");
            Assert.AreEqual("W", s.hotkeyCorner.key);
            GlobalHotkeys.ResetAll(s);
            foreach (GlobalHotkeys.Entry e in GlobalHotkeys.All) Assert.IsTrue(e.IsDefault(s), e.Name);
        }

        [Test]
        public void OldFiles_LoseOnlyTheChoicesThatAreGone()
        {
            WidgetSettings s = new WidgetSettings
            {
                version = 4, uiSizePercent = 190, crispPixels = true, liftPixels = 16, skyHeightPercent = 40, weather = WeatherLevel.Gentle,
                sceneZoomPercent = 161, masterVolume = 30, opacityPercent = 70, widthPercent = 60, fadeWhenIdle = true, trayIcon = false,
                idleFps = 5, quietHours = true, notifyContracts = false, backgroundMotion = BackgroundMotion.Still, closePanelsOnClickOutside = true,
            };
            s.keyBindings.Add(new KeyBindingEntry { action = "panel.Map", key = "J" });
            s.keyBindings.Add(new KeyBindingEntry { action = "panel.Train", key = "Y" });
            s.Sanitize();
            Assert.AreEqual(190, s.uiSizePercent);
            Assert.IsTrue(s.crispPixels);
            Assert.AreEqual(16, s.liftPixels);
            Assert.AreEqual(40, s.skyHeightPercent);
            Assert.AreEqual(WeatherLevel.Gentle, s.weather);
            Assert.AreEqual(161, s.sceneZoomPercent);
            Assert.AreEqual(30, s.masterVolume);
            Assert.AreEqual(70, s.opacityPercent);
            Assert.AreEqual("W", s.hotkeyShowHide.key);
            Assert.AreEqual(1, s.keyBindings.Count);
            Assert.AreEqual(100, s.widthPercent);
            Assert.IsFalse(s.fadeWhenIdle);
            Assert.IsTrue(s.trayIcon);
            Assert.AreEqual(30, s.idleFps);
            Assert.IsFalse(s.quietHours);
            Assert.IsTrue(s.notifyContracts);
            Assert.AreEqual(BackgroundMotion.Full, s.backgroundMotion);
            Assert.IsFalse(s.closePanelsOnClickOutside);

            WidgetSettings off = new WidgetSettings { version = 4, globalHotkeys = false };
            off.Sanitize();
            Assert.IsTrue(off.globalHotkeys);
            foreach (GlobalHotkeys.Entry e in GlobalHotkeys.All) Assert.IsFalse(e.Get(off).IsSet, $"{e.Name}: was off, stays off");
        }

        [Test]
        public void TheWindow_HasNoTour_AndItsRowsHaveKeyCaps()
        {
            WidgetPanel panel = AssetDatabase.LoadAssetAtPath<GameObject>(WidgetHudBuilder.PanelPrefabPath("Settings")).GetComponent<WidgetPanel>();
            Assert.IsFalse(panel.HasTour);
            Assert.IsNull(panel.transform.Find("InfoButton"));
            GameObject row = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/Widget/PF_SettingsRow.prefab"));
            try
            {
                UiListRow r = row.GetComponent<UiListRow>();
                UiKeyCaps keys = row.GetComponentInChildren<UiKeyCaps>(true);
                Assert.IsNotNull(keys);
                int clicks = 0;
                r.BeginFill().SetText("Show").SetKeys(new[] { "Ctrl", "Alt", "W" }, false, () => clicks++).EndFill();
                Assert.IsTrue(keys.gameObject.activeSelf);
                Assert.IsTrue(keys.transform.Find("Cap_2").gameObject.activeSelf);
                Assert.IsFalse(keys.transform.Find("Cap_3").gameObject.activeSelf);
                keys.OnPointerClick(new UnityEngine.EventSystems.PointerEventData(null));
                Assert.AreEqual(1, clicks);
                r.BeginFill().SetText("Volume").EndFill();
                Assert.IsFalse(keys.gameObject.activeSelf, "a reused row has no keys");
            }
            finally { Object.DestroyImmediate(row); }
        }
    }
}
