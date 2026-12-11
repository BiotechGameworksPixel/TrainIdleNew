using System.IO;
using NUnit.Framework;
using TrainIdle.Core;
using TrainIdle.Game;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>Desktop widget settings, scale / layout math and number formats.</summary>
    public class WidgetSettingsTests
    {
        [TearDown]
        public void TearDown()
        {
            BigNumber.Notation = NumberNotation.Suffixes;
            WidgetSettingsStore.UsePath(null);
        }

        [Test]
        public void Sanitize_ClampsValues_AndNeverStrandsAHiddenWidget()
        {
            WidgetSettings s = new WidgetSettings
            {
                uiSizePercent = 999, widthPercent = 10, opacityPercent = 0, idleFps = 0, autosaveSeconds = 1,
                trayIcon = false, showInTaskbar = false, minimizeToTray = true, monitorDevice = null,
            };
            s.Sanitize();
            Assert.AreEqual(250, s.uiSizePercent);
            Assert.AreEqual(50, s.widthPercent);
            Assert.AreEqual(20, s.opacityPercent);
            Assert.AreEqual(1, s.idleFps);
            Assert.AreEqual(5, s.autosaveSeconds);
            Assert.IsTrue(s.showInTaskbar, "no tray icon → the taskbar button is the way back");
            Assert.IsFalse(s.minimizeToTray);
            Assert.AreEqual("", s.monitorDevice);
        }

        [Test]
        public void Step_And_Cycle_Helpers()
        {
            Assert.AreEqual(110, WidgetSettings.Step(WidgetSettings.UiSizeSteps, 100, 1));
            Assert.AreEqual(90, WidgetSettings.Step(WidgetSettings.UiSizeSteps, 100, -1));
            Assert.AreEqual(250, WidgetSettings.Step(WidgetSettings.UiSizeSteps, 250, 1), "clamps at the end");
            Assert.AreEqual(150, WidgetSettings.Step(WidgetSettings.UiSizeSteps, 120, 1), "from the nearest step (125) one up");
            Assert.AreEqual(30, WidgetSettings.Step(WidgetSettings.ActiveFpsSteps, 0, 1, wrap: true), "wraps");
            Assert.AreEqual(WidgetAlignment.Right, WidgetSettings.Cycle(WidgetAlignment.Center));
            Assert.AreEqual(WidgetAlignment.Left, WidgetSettings.Cycle(WidgetAlignment.Right));
        }

        [Test]
        public void ResolveScale_FollowsWindowsScaling_AndFitsTheScreen()
        {
            WidgetSettings s = new WidgetSettings();
            Assert.AreEqual(1f, WidgetLayoutMath.ResolveScale(1920, 1040, 96, s, out bool limited), 1e-4f, "1080p at 100%");
            Assert.IsFalse(limited);
            Assert.AreEqual(1.5f, WidgetLayoutMath.ResolveScale(3840, 2110, 144, s, out _), 1e-4f, "4K at 150%");
            Assert.AreEqual(1f, WidgetLayoutMath.ResolveScale(2560, 1400, 120, s, out _), 1e-4f, "1440p at 125% → crisp 1×");

            float laptop = WidgetLayoutMath.ResolveScale(1366, 728, 96, s, out limited);
            Assert.IsTrue(limited, "768p can't fit the research panel at 1×");
            Assert.AreEqual(0.75f, laptop, 1e-4f);
            Assert.GreaterOrEqual(728f / laptop, WidgetLayoutMath.RequiredHeight, "everything fits");

            s.crispPixels = false;
            Assert.AreEqual(1.25f, WidgetLayoutMath.ResolveScale(2560, 1400, 120, s, out _), 1e-4f);
            s.scaleBasis = WidgetScaleBasis.ScreenHeight;
            Assert.AreEqual(1440f / 1080f, WidgetLayoutMath.ResolveScale(2560, 1440, 96, s, out _), 1e-3f);
            s.uiSizePercent = 150;
            s.scaleBasis = WidgetScaleBasis.WindowsScaling;
            Assert.AreEqual(1.5f, WidgetLayoutMath.ResolveScale(2200, 1400, 96, s, out _), 1e-4f, "UI size multiplies the basis");
            Assert.AreEqual(1920f / WidgetLayoutMath.RequiredWidth, WidgetLayoutMath.ResolveScale(1920, 1400, 96, s, out limited), 1e-4f, "capped by width");
            Assert.IsTrue(limited);
        }

        [Test]
        public void SnapCrisp_UsesHalfStepsFromOne()
        {
            Assert.AreEqual(1f, WidgetLayoutMath.SnapCrisp(1.37f));
            Assert.AreEqual(1.5f, WidgetLayoutMath.SnapCrisp(1.6f));
            Assert.AreEqual(2f, WidgetLayoutMath.SnapCrisp(2.2f));
            Assert.AreEqual(0.75f, WidgetLayoutMath.SnapCrisp(0.81f));
            Assert.AreEqual(0.25f, WidgetLayoutMath.SnapCrisp(0.1f));
        }

        [Test]
        public void FrameSpan_WidthAlignment_AndMinimumWidth()
        {
            (float x, float w) = WidgetLayoutMath.FrameSpan(1920f, 80, WidgetAlignment.Center);
            Assert.AreEqual(1536f, w);
            Assert.AreEqual(192f, x);
            (x, w) = WidgetLayoutMath.FrameSpan(1920f, 80, WidgetAlignment.Right);
            Assert.AreEqual(384f, x);
            (x, w) = WidgetLayoutMath.FrameSpan(1920f, 50, WidgetAlignment.Left);
            Assert.AreEqual(0f, x);
            Assert.AreEqual(WidgetLayoutMath.MinFrameWidth, w, "never narrower than the controls need");
            (x, w) = WidgetLayoutMath.FrameSpan(900f, 50, WidgetAlignment.Center);
            Assert.AreEqual(900f, w, "small canvas: whole width");

            Assert.AreEqual(48f, WidgetLayoutMath.ClampLift(1040f, 48));
            Assert.AreEqual(1040f - WidgetLayoutMath.RequiredHeight, WidgetLayoutMath.ClampLift(1040f, 400), 1e-3f, "keeps room for pop-ups");
        }

        [Test]
        public void Opacity_FadesOnlyWhenIdle()
        {
            WidgetSettings s = new WidgetSettings { opacityPercent = 90, fadeWhenIdle = true, idleOpacityPercent = 40, idleDelaySeconds = 10 };
            Assert.AreEqual(0.9f, WidgetLayoutMath.Opacity(s, false, 5f), 1e-4f);
            Assert.AreEqual(0.4f, WidgetLayoutMath.Opacity(s, false, 12f), 1e-4f);
            Assert.AreEqual(0.9f, WidgetLayoutMath.Opacity(s, true, 120f), 1e-4f, "pointing at it brings it back");
            s.fadeWhenIdle = false;
            Assert.AreEqual(0.9f, WidgetLayoutMath.Opacity(s, false, 120f), 1e-4f);
            Assert.AreEqual(0f, WidgetLayoutMath.MotionFactor(BackgroundMotion.Still));
            Assert.Less(WidgetLayoutMath.MotionFactor(BackgroundMotion.Calm), 1f);
        }

        [Test]
        public void NumberNotation_Formats()
        {
            BigNumber n = new BigNumber(12345678d);
            BigNumber.Notation = NumberNotation.Suffixes;
            Assert.AreEqual("12.35M", n.ToString());
            BigNumber.Notation = NumberNotation.Scientific;
            Assert.AreEqual("1.23e7", n.ToString());
            BigNumber.Notation = NumberNotation.Engineering;
            Assert.AreEqual("12.35e6", n.ToString());
            Assert.AreEqual("999", new BigNumber(999d).ToString(), "small numbers stay plain");
        }

        [Test]
        public void Store_SavesAndLoads()
        {
            string path = Path.Combine(Application.temporaryCachePath, "widget_settings_test.json");
            if (File.Exists(path)) File.Delete(path);
            WidgetSettingsStore.UsePath(path);
            int calls = 0;
            void OnChanged(WidgetSettings _) => calls++;
            WidgetSettingsStore.Changed += OnChanged;
            try
            {
                Assert.AreEqual(100, WidgetSettingsStore.Current.uiSizePercent, "defaults without a file");
                WidgetSettingsStore.Edit(s => { s.uiSizePercent = 150; s.numberFormat = NumberNotation.Scientific; s.alignment = WidgetAlignment.Left; });
                Assert.AreEqual(1, calls);
                Assert.IsTrue(File.Exists(path));
                Assert.AreEqual(NumberNotation.Scientific, BigNumber.Notation, "number format applies at once");

                WidgetSettingsStore.UsePath(path); // forget the cached copy
                Assert.AreEqual(150, WidgetSettingsStore.Current.uiSizePercent);
                Assert.AreEqual(WidgetAlignment.Left, WidgetSettingsStore.Current.alignment);

                File.WriteAllText(path, "{ not json");
                WidgetSettingsStore.UsePath(path);
                Assert.AreEqual(100, WidgetSettingsStore.Current.uiSizePercent, "a broken file falls back to defaults");
            }
            finally
            {
                WidgetSettingsStore.Changed -= OnChanged;
                if (File.Exists(path)) File.Delete(path);
            }
        }
    }
}
