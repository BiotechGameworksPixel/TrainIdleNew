using System.Collections.Generic;
using NUnit.Framework;
using TrainIdle.Game;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>Movable panels (snap / keep on screen), hotkeys and the new widget settings.</summary>
    public class WidgetWindowTests
    {
        private static readonly Rect Screen1080 = new Rect(0f, 0f, 1920f, 1080f);

        [Test]
        public void PanelClamp_KeepsPanelFullyOnScreen()
        {
            // Dragged past the right and top edges.
            Rect panel = new Rect(1700f, 900f, 640f, 440f);
            Vector2 move = WidgetLayoutMath.PanelSnapAndClamp(panel, Screen1080, null, 230f, snap: false);
            Rect after = new Rect(panel.position + move, panel.size);
            Assert.AreEqual(1920f, after.xMax, 0.01f);
            Assert.AreEqual(1080f, after.yMax, 0.01f);

            // Past the bottom-left.
            panel = new Rect(-50f, -30f, 300f, 200f);
            move = WidgetLayoutMath.PanelSnapAndClamp(panel, Screen1080, null, 230f, snap: false);
            Assert.AreEqual(new Vector2(50f, 30f), move);
        }

        [Test]
        public void PanelClamp_TooBigPanel_KeepsTopLeftVisible()
        {
            Rect panel = new Rect(100f, -500f, 2400f, 1500f);
            Vector2 move = WidgetLayoutMath.PanelSnapAndClamp(panel, Screen1080, null, 230f, snap: false);
            Rect after = new Rect(panel.position + move, panel.size);
            Assert.AreEqual(0f, after.xMin, 0.01f, "left edge visible");
            Assert.AreEqual(1080f, after.yMax, 0.01f, "header visible");
        }

        [Test]
        public void PanelSnap_ToDockTop_ScreenEdge_AndOtherPanels()
        {
            // 8 px above the dock top → sits on it.
            Rect panel = new Rect(400f, 238f, 640f, 440f);
            Vector2 move = WidgetLayoutMath.PanelSnapAndClamp(panel, Screen1080, null, 230f, snap: true);
            Assert.AreEqual(-8f, move.y, 0.01f);

            // 10 px from the left edge → flush.
            panel = new Rect(10f, 500f, 300f, 200f);
            move = WidgetLayoutMath.PanelSnapAndClamp(panel, Screen1080, null, 230f, snap: true);
            Assert.AreEqual(-10f, move.x, 0.01f);

            // Right next to another panel (6 px gap) → touching it.
            Rect other = new Rect(200f, 400f, 400f, 300f);
            panel = new Rect(606f, 420f, 300f, 250f);
            move = WidgetLayoutMath.PanelSnapAndClamp(panel, Screen1080, new List<Rect> { other }, 230f, snap: true);
            Assert.AreEqual(-6f, move.x, 0.01f);

            // Far from everything → no snap.
            panel = new Rect(900f, 600f, 300f, 200f);
            move = WidgetLayoutMath.PanelSnapAndClamp(panel, Screen1080, new List<Rect> { other }, 230f, snap: true);
            Assert.AreEqual(Vector2.zero, move);
        }

        [Test]
        public void Hotkey_ValidKeys_VirtualKeys_AndText()
        {
            Assert.IsTrue(Hotkey.IsValidKey("W"));
            Assert.IsTrue(Hotkey.IsValidKey("7"));
            Assert.IsTrue(Hotkey.IsValidKey("F12"));
            Assert.IsFalse(Hotkey.IsValidKey("F25"));
            Assert.IsFalse(Hotkey.IsValidKey("Tab"));
            Assert.AreEqual(0x57, new Hotkey("W").VirtualKey);
            Assert.AreEqual(0x37, new Hotkey("7").VirtualKey);
            Assert.AreEqual(0x77, new Hotkey("F8").VirtualKey);
            Assert.AreEqual("Ctrl + Alt + W", new Hotkey("W").ToString());
            Assert.IsTrue(new Hotkey("w").SameAs(new Hotkey("W")));
            Assert.IsFalse(new Hotkey("W").SameAs(new Hotkey("W", ctrl: true, alt: false, shift: true)));
        }

        [Test]
        public void Sanitize_FixesHotkeys_AndPanelLayouts()
        {
            WidgetSettings s = new WidgetSettings
            {
                hotkeyShowHide = null,
                hotkeyLock = new Hotkey("q", ctrl: false, alt: false), // a bare letter would fire while typing
                hotkeyAlwaysOnTop = new Hotkey("F9", ctrl: false, alt: false), // F-keys alone are fine
                panelLayouts = new List<PanelLayout> { null, new PanelLayout { id = "" }, new PanelLayout { id = "Shop", x = 5, y = 6 } },
            };
            s.Sanitize();
            Assert.AreEqual("W", s.hotkeyShowHide.key, "missing → default");
            Assert.IsFalse(s.hotkeyLock.IsSet);
            Assert.AreEqual("F9", s.hotkeyAlwaysOnTop.key);
            Assert.AreEqual(1, s.panelLayouts.Count);
            Assert.AreEqual(WidgetSettings.CurrentVersion, s.version);
        }

        [Test]
        public void PanelLayouts_SaveAndReplace()
        {
            WidgetSettings s = new WidgetSettings();
            s.SetPanelLayout("Shop", 10.4f, 20.6f);
            s.SetPanelLayout("Shop", 30f, 40f);
            s.SetPanelLayout("Research", 1f, 2f);
            Assert.AreEqual(2, s.panelLayouts.Count);
            Assert.AreEqual(30f, s.GetPanelLayout("Shop").x);
            Assert.IsNull(s.GetPanelLayout("Fleet"));

            WidgetSettings copy = s.Clone();
            Assert.AreEqual(40f, copy.GetPanelLayout("Shop").y, "survives the JSON round trip");
        }

        [Test]
        public void NotificationKinds_CanBeSwitchedOff_FeedbackNever()
        {
            WidgetSettings s = new WidgetSettings { notifyResearch = false, notifyArrivals = false };
            Assert.IsFalse(s.Allows(NotifyKind.Research));
            Assert.IsFalse(s.Allows(NotifyKind.Arrivals));
            Assert.IsTrue(s.Allows(NotifyKind.LevelUps));
            Assert.IsTrue(s.Allows(NotifyKind.Feedback));
        }

        [Test]
        public void OldSettingsFile_GetsNewDefaults()
        {
            // A version-1 file has none of the new fields.
            WidgetSettings s = JsonUtility.FromJson<WidgetSettings>("{\"version\":1,\"uiSizePercent\":125}");
            s.Sanitize();
            Assert.AreEqual(160, s.uiSizePercent, "as big on screen as 125% was");
            Assert.IsTrue(s.allowMultiplePanels);
            Assert.IsTrue(s.rememberPanelPositions);
            Assert.IsTrue(s.quietWhenFullscreen);
            Assert.AreEqual("L", s.hotkeyLock.key);
            Assert.IsNotNull(s.panelLayouts);
        }
    }
}
