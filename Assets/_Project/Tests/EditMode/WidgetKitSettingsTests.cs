using System;
using NUnit.Framework;
using TrainIdle.Game;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TrainIdle.Tests.EditMode
{
    /// <summary>Settings adopted from WidgetKit: quiet hours, controls (key bindings), reduce motion, mute in background, v3 files.</summary>
    public sealed class WidgetKitSettingsTests
    {
        [Test]
        public void QuietHoursWrapPastMidnight()
        {
            WidgetSettings s = new WidgetSettings { quietHours = true, quietFrom = 22, quietTo = 8 };
            Assert.IsTrue(s.InQuietHours(new DateTime(2026, 1, 1, 23, 0, 0)));
            Assert.IsTrue(s.InQuietHours(new DateTime(2026, 1, 1, 3, 0, 0)));
            Assert.IsFalse(s.InQuietHours(new DateTime(2026, 1, 1, 8, 0, 0)), "end hour is exclusive");
            Assert.IsFalse(s.InQuietHours(new DateTime(2026, 1, 1, 12, 0, 0)));
            s.quietFrom = 13; s.quietTo = 15;
            Assert.IsTrue(s.InQuietHours(new DateTime(2026, 1, 1, 14, 30, 0)));
            Assert.IsFalse(s.InQuietHours(new DateTime(2026, 1, 1, 15, 0, 0)));
            s.quietHours = false;
            Assert.IsFalse(s.InQuietHours(new DateTime(2026, 1, 1, 14, 0, 0)), "off = never quiet");
        }

        [Test]
        public void OldFilesGetTheNewDefaults()
        {
            WidgetSettings s = JsonUtility.FromJson<WidgetSettings>("{\"version\":2,\"opacityPercent\":70}");
            s.Sanitize();
            Assert.AreEqual(70, s.opacityPercent);
            Assert.IsFalse(s.reduceMotion);
            Assert.IsFalse(s.quietHours);
            Assert.AreEqual(22, s.quietFrom);
            Assert.AreEqual(8, s.quietTo);
            Assert.IsFalse(s.muteInBackground);
            Assert.IsNotNull(s.keyBindings);
            Assert.AreEqual(WidgetSettings.CurrentVersion, s.version);
        }

        [Test]
        public void KeyBindingsUseDefaultsSwapAndRejectReservedKeys()
        {
            KeyBindings.Register("test.a", Key.J, "A");
            KeyBindings.Register("test.b", Key.K, "B");
            WidgetSettings s = new WidgetSettings();
            Assert.AreEqual(Key.J, KeyBindings.Get(s, "test.a"));
            Assert.IsTrue(KeyBindings.Set(s, "test.a", Key.K));
            Assert.AreEqual(Key.K, KeyBindings.Get(s, "test.a"));
            Assert.AreEqual(Key.J, KeyBindings.Get(s, "test.b"), "taking B's key gives B the old one");
            Assert.IsFalse(KeyBindings.Set(s, "test.a", Key.Escape));
            Assert.IsFalse(KeyBindings.Set(s, "test.a", Key.F1));
            Assert.IsFalse(KeyBindings.Set(s, "test.a", Key.LeftCtrl));
            Assert.IsFalse(KeyBindings.Set(s, "test.a", Key.Delete), "empties an action while rebinding");
            Assert.IsTrue(KeyBindings.Set(s, "test.a", Key.None), "no key is allowed");
            Assert.AreEqual(Key.None, KeyBindings.Get(s, "test.a"));
            s.keyBindings.Add(new KeyBindingEntry { action = "test.b", key = "Escape" });
            s.keyBindings.RemoveAll(e => e.action == "test.b" && e.key != "Escape");
            Assert.AreEqual(Key.K, KeyBindings.Get(s, "test.b"), "a reserved key in the file falls back to the default");
            Assert.AreEqual("5", KeyBindings.Label(Key.Digit5));
            Assert.AreEqual("—", KeyBindings.Label(Key.None));
        }

        [Test]
        public void PanelShortcutsHaveDistinctDefaults()
        {
            TrainIdle.Game.UI.WidgetHudController.RegisterShortcuts();
            var seen = new System.Collections.Generic.HashSet<Key>();
            foreach (var (id, key, _) in TrainIdle.Game.UI.WidgetHudController.PanelShortcuts)
            {
                Assert.IsFalse(KeyBindings.IsReserved(key), id + " uses a reserved key");
                Assert.IsTrue(seen.Add(key), id + " shares a key");
            }
        }

        [Test]
        public void SanitizeFixesBadHoursAndEmptyBindings()
        {
            WidgetSettings s = new WidgetSettings { quietFrom = 26, quietTo = -1, keyBindings = null };
            s.Sanitize();
            Assert.AreEqual(2, s.quietFrom);
            Assert.AreEqual(23, s.quietTo);
            Assert.IsNotNull(s.keyBindings);
        }
    }
}
