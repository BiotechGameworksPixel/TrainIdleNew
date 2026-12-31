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
            Assert.AreEqual(300, s.uiSizePercent);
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
            Assert.AreEqual(300, WidgetSettings.Step(WidgetSettings.UiSizeSteps, 300, 1), "clamps at the end");
            Assert.AreEqual(130, WidgetSettings.Step(WidgetSettings.UiSizeSteps, 122, 1), "from the nearest step (120) one up");
            Assert.AreEqual(30, WidgetSettings.Step(WidgetSettings.ActiveFpsSteps, 0, 1, wrap: true), "wraps");
            Assert.AreEqual(WidgetAlignment.Right, WidgetSettings.Cycle(WidgetAlignment.Center));
            Assert.AreEqual(WidgetAlignment.Left, WidgetSettings.Cycle(WidgetAlignment.Right));
        }

        [Test]
        public void ResolveScale_FollowsWindowsScaling_AndFitsTheScreen()
        {
            WidgetSettings s = new WidgetSettings { crispPixels = true };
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
        public void SnapCrisp_PicksTheNearestWholePixelSize()
        {
            // Kit drawn at 2 units per art pixel (multiplier 1).
            Assert.AreEqual(1.5f, WidgetLayoutMath.SnapCrisp(1.37f));
            Assert.AreEqual(1.5f, WidgetLayoutMath.SnapCrisp(1.6f));
            Assert.AreEqual(2f, WidgetLayoutMath.SnapCrisp(2.2f));
            Assert.AreEqual(0.75f, WidgetLayoutMath.SnapCrisp(0.81f));
            Assert.AreEqual(0.25f, WidgetLayoutMath.SnapCrisp(0.1f));

            // Multiplier 0.8: 2.5 units per art pixel.
            const float art = 2f / 0.8f;
            Assert.AreEqual(0.8f, WidgetLayoutMath.SnapCrisp(0.75f, art), 1e-4f, "75 %: 2 pixels");
            Assert.AreEqual(0.8f, WidgetLayoutMath.SnapCrisp(1f, art), 1e-4f, "100 %: 2 pixels (2.5 is in between: the smaller)");
            Assert.AreEqual(1.2f, WidgetLayoutMath.SnapCrisp(1.25f, art), 1e-4f, "125 %: 3 pixels");
            Assert.AreEqual(1.6f, WidgetLayoutMath.SnapCrisp(1.5f, art), 1e-4f, "150 %: 4 pixels");
            Assert.AreEqual(2f, WidgetLayoutMath.SnapCrisp(2f, art), 1e-4f, "200 %: 5 pixels");
            Assert.AreEqual(1.2f, WidgetLayoutMath.SnapCrisp(1.5f, art, 1.45f), 1e-4f, "never bigger than what fits");
        }

        [Test]
        public void ResolveScale_WithTheKitsPixelSize_FitsCommonScreens()
        {
            // The numbers WidgetHudBuilder works out for a multiplier of 0.8.
            const float art = 2f / 0.8f, needWidth = 639f * art, needHeight = 240f + 250f * art;
            WidgetSettings s = new WidgetSettings();
            float At(float w, float h, float dpi) => WidgetLayoutMath.ResolveScale(w, h, dpi, s, out _, art, needWidth, needHeight);
            Assert.AreEqual(0.8f, At(1920, 1040, 96), 1e-4f, "1080p with a taskbar: 2 screen pixels per art pixel");
            Assert.AreEqual(1f, At(2560, 1400, 120), 1e-4f, "1440p at 125 %: 2.5");
            Assert.AreEqual(1.2f, At(3840, 2110, 144), 1e-4f, "4K at 150 %: 3");
            Assert.AreEqual(0.8f, At(1366, 728, 96), 1e-4f, "768p: 2");
            s.uiSizePercent = 150;
            Assert.AreEqual(1.2f, At(1920, 1040, 96), 1e-4f, "1080p with a taskbar still has room for 3");
        }

        [Test]
        public void UiSize_EveryStepIsAsBigAsItSays_AndStopsAtWhatFits()
        {
            const float art = 2.5f, needWidth = 1597.5f, needHeight = 865f;
            foreach ((float w, float h, float dpi) in new[] { (2560f, 1438f, 96f), (1920f, 1040f, 96f), (3840f, 2110f, 144f), (1366f, 728f, 96f) })
            {
                WidgetSettings s = new WidgetSettings();
                float full = WidgetLayoutMath.FullSize(h, dpi, s.scaleBasis, art), fit = WidgetLayoutMath.FitLimit(w, h, 1f, needWidth, needHeight);
                float Scale() => WidgetLayoutMath.ResolveScale(w, h, dpi, s, out _, art, needWidth, needHeight);
                foreach (int percent in WidgetSettings.UiSizeSteps)
                {
                    s.uiSizePercent = percent;
                    Assert.AreEqual(Mathf.Min(full * percent / 100f, fit), Scale(), 1e-4f, $"{w}: {percent}%");
                }
                foreach (bool crisp in new[] { false, true })
                {
                    s.crispPixels = crisp;
                    s.uiSizePercent = WidgetSettings.UiSizeSteps[0];
                    for (int i = 0; i < 30; i++)
                    {
                        float before = Scale();
                        int next = WidgetLayoutMath.StepSize(before, full, fit, 1, crisp, art);
                        if (next <= WidgetLayoutMath.SizePercent(before, full)) break;
                        s.uiSizePercent = next;
                        Assert.Greater(Scale(), before, $"{w}, crisp {crisp}: {next}% is bigger");
                        Assert.AreEqual(next, WidgetLayoutMath.SizePercent(Scale(), full), 1f, $"{w}, crisp {crisp}: the number is the size");
                    }
                    float biggest = Scale();
                    Assert.Less(WidgetLayoutMath.StepSize(biggest, full, fit, -1, crisp, art), WidgetLayoutMath.SizePercent(biggest, full), "one press down is smaller at once");
                    Assert.LessOrEqual(needHeight * biggest, h + 0.5f, "windows fit");
                    Assert.LessOrEqual(needWidth * biggest, w + 0.5f, "windows fit");
                }
            }
        }

        [Test]
        public void OldFiles_KeepTheSizeTheyHadOnScreen()
        {
            int Load(int percent, bool crisp)
            {
                WidgetSettings s = new WidgetSettings { version = 3, uiSizePercent = percent, crispPixels = crisp };
                s.Sanitize();
                Assert.IsFalse(s.crispPixels);
                s.Sanitize();
                return s.uiSizePercent;
            }
            Assert.AreEqual(100, Load(100, true), "2 pixels then and now");
            Assert.AreEqual(150, Load(110, true), "was rounded up to 3 pixels");
            Assert.AreEqual(190, Load(150, false), "3.75 pixels");
        }

        [Test]
        public void SceneZoom_StepsFromTheDefaultToTheNextOne()
        {
            Assert.AreEqual(175, WidgetSettings.StepSceneZoom(0, 150, 1));
            Assert.AreEqual(125, WidgetSettings.StepSceneZoom(0, 150, -1));
            Assert.AreEqual(100, WidgetSettings.StepSceneZoom(100, 150, -1));
        }

        [Test]
        public void NameShift_KeepsAStationNameInsideTheMapWithoutLeavingItsPin()
        {
            Assert.AreEqual(0f, WidgetLayoutMath.NameShift(0f, 60f, -400f, 400f), "room on both sides");
            Assert.AreEqual(20f, WidgetLayoutMath.NameShift(-360f, 60f, -400f, 400f), "left edge");
            Assert.AreEqual(-10f, WidgetLayoutMath.NameShift(350f, 60f, -400f, 400f), "right edge");
            Assert.AreEqual(60f, WidgetLayoutMath.NameShift(-500f, 60f, -400f, 400f), "pin out of view: the name goes with it");
            Assert.AreEqual(-60f, WidgetLayoutMath.NameShift(500f, 60f, -400f, 400f), "same on the right");
        }

        [Test]
        public void MoveOff_TakesTheShortestWayThatStaysOnScreen()
        {
            Rect screen = new Rect(0f, 0f, 1000f, 600f), console = new Rect(700f, 0f, 300f, 200f);
            Assert.AreEqual(Vector2.zero, WidgetLayoutMath.MoveOff(new Rect(100f, 100f, 300f, 200f), console, screen, 5f), "not in the way");
            Assert.AreEqual(new Vector2(0f, 105f), WidgetLayoutMath.MoveOff(new Rect(500f, 100f, 400f, 200f), console, screen, 5f), "up");
            Assert.AreEqual(new Vector2(-25f, 0f), WidgetLayoutMath.MoveOff(new Rect(320f, 100f, 400f, 200f), console, screen, 5f), "sideways is shorter");
            Assert.AreEqual(new Vector2(0f, 50f), WidgetLayoutMath.MoveOff(new Rect(0f, 50f, 1000f, 500f), console, screen, 5f), "no room to clear it: up to the top");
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
        public void AutoHiddenTaskbar_KeepsItsLineFree_AndAVisibleOneChangesNothing()
        {
            RectInt screen = new RectInt(0, 0, 2560, 1440);
            Assert.AreEqual(new RectInt(0, 0, 2560, 1438), WidgetLayoutMath.LeaveAutoHideLine(screen, screen, ScreenEdges.Bottom));
            Assert.AreEqual(new RectInt(2, 0, 2558, 1440), WidgetLayoutMath.LeaveAutoHideLine(screen, screen, ScreenEdges.Left));
            Assert.AreEqual(new RectInt(0, 2, 2558, 1438), WidgetLayoutMath.LeaveAutoHideLine(screen, screen, ScreenEdges.Top | ScreenEdges.Right));

            RectInt aboveTaskbar = new RectInt(0, 0, 2560, 1400);
            Assert.AreEqual(aboveTaskbar, WidgetLayoutMath.LeaveAutoHideLine(aboveTaskbar, screen, ScreenEdges.None), "always visible");
            Assert.AreEqual(aboveTaskbar, WidgetLayoutMath.LeaveAutoHideLine(aboveTaskbar, screen, ScreenEdges.Bottom), "already clear of the edge");

            RectInt second = new RectInt(-1920, 200, 1920, 1080); // a monitor to the left of the main one
            Assert.AreEqual(new RectInt(-1920, 200, 1920, 1078), WidgetLayoutMath.LeaveAutoHideLine(second, second, ScreenEdges.Bottom));
        }

        [Test]
        public void AutoHiddenTaskbar_DoesNotChangeTheWidgetsSize()
        {
            const float art = 2f / 0.8f, needWidth = 639f * art, needHeight = 240f + 250f * art;
            foreach (WidgetScaleBasis basis in new[] { WidgetScaleBasis.WindowsScaling, WidgetScaleBasis.ScreenHeight })
            foreach ((int w, int h, int dpi) in new[] { (1366, 768, 96), (1920, 1080, 96), (1920, 1080, 120), (2560, 1440, 96), (2560, 1440, 120), (3840, 2160, 144), (3840, 2160, 192) })
            {
                WidgetSettings s = new WidgetSettings { scaleBasis = basis };
                float At(int height) => WidgetLayoutMath.ResolveScale(w, height, dpi, s, out _, art, needWidth, needHeight);
                Assert.AreEqual(At(h), At(h - WidgetLayoutMath.AutoHideLine), 1e-4f, $"{w}x{h} at {dpi} dpi, {basis}");
            }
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
