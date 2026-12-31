using System.Collections.Generic;
using NUnit.Framework;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEngine;

namespace TrainIdle.Tests.EditMode
{
    public sealed class TrainLookTests
    {
        private readonly List<Object> made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in made) if (o != null) Object.DestroyImmediate(o);
            made.Clear();
        }

        private Sprite MakeSprite(int w, int h, string name = "s")
        {
            Texture2D t = new Texture2D(w, h);
            Sprite s = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 16f);
            s.name = name;
            made.Add(t);
            made.Add(s);
            return s;
        }

        private TrainLookDef Look(float scale = 2f)
        {
            TrainLookDef l = ScriptableObject.CreateInstance<TrainLookDef>();
            l.pixelScale = scale;
            made.Add(l);
            return l;
        }

        [Test]
        public void CarsSitSideBySideFromSpritePixels()
        {
            List<TrainCarInfo> cars = new List<TrainCarInfo>
            {
                new TrainCarInfo { Sprite = MakeSprite(66, 38), IsLocomotive = true, LegacyGap = 10f },
                new TrainCarInfo { Sprite = MakeSprite(60, 32), LegacyGap = 10f },
                new TrainCarInfo { Sprite = MakeSprite(47, 30), LegacyGap = 10f },
            };
            List<Rect> r = new List<Rect>();
            TrainLayout.Compute(Look(2f), cars, r);
            Assert.AreEqual(new Rect(-132f, 0f, 132f, 76f), r[0]);
            Assert.AreEqual(r[0].xMin, r[1].xMax, "wagon 1 touches the locomotive");
            Assert.AreEqual(r[1].xMin, r[2].xMax, "wagon 2 touches wagon 1");
            Assert.AreEqual(94f, r[2].width);
            foreach (Rect x in r) Assert.AreEqual(0f, x.yMin, "all on the rail");
        }

        [Test]
        public void JoinOffsetsAndRaiseAreInSpritePixels()
        {
            List<TrainCarInfo> cars = new List<TrainCarInfo>
            {
                new TrainCarInfo { Sprite = MakeSprite(40, 20), JoinOffsetPx = 1, RaisePx = -2 },
                new TrainCarInfo { Sprite = MakeSprite(30, 20), JoinOffsetPx = 2 },
                new TrainCarInfo { Sprite = MakeSprite(30, 20), JoinOffsetPx = -1 },
            };
            List<Rect> r = new List<Rect>();
            TrainLayout.Compute(Look(3f), cars, r);
            Assert.AreEqual(-6f, r[0].yMin);
            Assert.AreEqual((1 + 2) * 3f, r[0].xMin - r[1].xMax, "loco's 'behind' + wagon's 'in front'");
            Assert.AreEqual(-1 * 3f, r[1].xMin - r[2].xMax, "negative = overlap");
        }

        [Test]
        public void OldSizingWhenSpriteSizingIsOff()
        {
            TrainLookDef look = Look(2f);
            look.sizeFromSprites = false;
            look.snugCars = false;
            List<TrainCarInfo> cars = new List<TrainCarInfo>
            {
                new TrainCarInfo { Sprite = MakeSprite(66, 38), LegacySize = new Vector2(132f, 76f), LegacyGap = 10f },
                new TrainCarInfo { Sprite = MakeSprite(60, 32), LegacySize = new Vector2(120f, 64f), LegacyGap = 6f },
            };
            List<Rect> r = new List<Rect>();
            TrainLayout.Compute(look, cars, r);
            Assert.AreEqual(-142f, r[1].xMax, "first gap comes from the locomotive's coupler gap");
            Assert.AreEqual(120f, r[1].width);
        }

        [Test]
        public void FramesFallBackAndWrap()
        {
            TrainSpriteLook l = new TrainSpriteLook();
            Sprite still = MakeSprite(8, 8, "still");
            Assert.AreEqual(still, l.GetFrame(3, still));
            Sprite a = MakeSprite(8, 8, "a"), b = MakeSprite(8, 8, "b");
            l.frames = new List<Sprite> { a, null, b };
            Assert.AreEqual(2, l.FrameCount);
            Assert.AreEqual(a, l.GetFrame(0, still));
            Assert.AreEqual(b, l.GetFrame(1, still));
            Assert.AreEqual(a, l.GetFrame(2, still));
            Assert.AreEqual(b, l.GetFrame(-1, still));
        }

        [Test]
        public void WheelsMatchTheGround()
        {
            TrainSpriteLook l = new TrainSpriteLook { wheelDiameterPx = 10f, framesPerTurn = 8, mode = TrainAnimMode.MatchGroundSpeed };
            l.frames = new List<Sprite> { MakeSprite(4, 4), MakeSprite(4, 4) };
            // One wheel turn = π·10 px of ground → 8 frames.
            Assert.AreEqual(8f, l.FramesPerSecond(Mathf.PI * 10f, true), 1e-3f);
            Assert.AreEqual(0f, l.FramesPerSecond(100f, false), "stopped train = still wheels");
            l.mode = TrainAnimMode.FixedFpsAlways;
            l.fps = 6f;
            Assert.AreEqual(6f, l.FramesPerSecond(0f, false));
        }

        [Test]
        public void VibrationOnlyLiftsAndIsWholePixels()
        {
            TrainVibration v = new TrainVibration { wholePixels = true, rumblePx = 1.4f, shudderPx = 2f, shudderEverySeconds = new Vector2(0.5f, 1f), idlePx = 1f };
            TrainMotion m = new TrainMotion(3);
            bool sawLift = false;
            for (int i = 0; i < 600; i++)
            {
                m.Step(v, 1f / 60f, 200f, i < 300);
                for (int car = 0; car < 4; car++)
                {
                    float lift = m.CarLift(car, car * 40f, 40f);
                    Assert.GreaterOrEqual(lift, 0f);
                    Assert.AreEqual(Mathf.Round(lift), lift);
                    if (lift > 0f) sawLift = true;
                }
            }
            Assert.IsTrue(sawLift);
        }

        [Test]
        public void SoftVibrationNeverJumps()
        {
            // Default (soft) vibration: from one 60 fps frame to the next no car moves more than a small fraction of a
            // sprite pixel, joints and shudders included, so nothing pops.
            TrainVibration v = new TrainVibration { shudderEverySeconds = new Vector2(0.5f, 1f) };
            TrainMotion m = new TrainMotion(4);
            float[] last = new float[4];
            float maxStep = 0f, maxLift = 0f;
            for (int i = 0; i < 1200; i++)
            {
                m.Step(v, 1f / 60f, 220f, i < 900);
                for (int car = 0; car < 4; car++)
                {
                    float lift = m.CarLift(car, car * 60f, 60f);
                    Assert.GreaterOrEqual(lift, 0f);
                    if (i > 0) maxStep = Mathf.Max(maxStep, Mathf.Abs(lift - last[car]));
                    maxLift = Mathf.Max(maxLift, lift);
                    last[car] = lift;
                }
            }
            Assert.Greater(maxLift, 0.2f, "it still moves");
            Assert.Less(maxStep, 0.25f, "no frame-to-frame jumps");
        }

        [Test]
        public void AskingTwiceInOneFrameGivesTheSameLift()
        {
            TrainMotion m = new TrainMotion(2);
            TrainVibration v = new TrainVibration();
            for (int i = 0; i < 30; i++) m.Step(v, 1f / 60f, 200f, true);
            Assert.AreEqual(m.CarLift(1, 60f, 60f), m.CarLift(1, 60f, 60f));
        }

        [Test]
        public void DisabledVibrationDoesNothing()
        {
            TrainVibration v = new TrainVibration { enabled = false };
            TrainMotion m = new TrainMotion();
            for (int i = 0; i < 200; i++)
            {
                m.Step(v, 0.05f, 300f, true);
                Assert.AreEqual(0f, m.CarLift(0, 0f, 60f));
                Assert.AreEqual(0f, m.TrainOffsetX());
            }
        }

        [Test]
        public void ShakeAmountZeroMeansNoShaking()
        {
            TrainVibration v = new TrainVibration { rumblePx = 2f, shudderPx = 3f, shudderEverySeconds = new Vector2(0.2f, 0.3f), shudderSidePx = 2f };
            TrainMotion still = new TrainMotion(5), full = new TrainMotion(5);
            float fullSum = 0f;
            for (int i = 0; i < 300; i++)
            {
                still.Step(v, 1f / 60f, 200f, true, 0f);
                full.Step(v, 1f / 60f, 200f, true, 1f);
                for (int car = 0; car < 3; car++)
                {
                    Assert.AreEqual(0f, still.CarLift(car, car * 40f, 40f));
                    fullSum += full.CarLift(car, car * 40f, 40f);
                }
                Assert.AreEqual(0f, still.TrainOffsetX());
            }
            Assert.Greater(fullSum, 0f);
        }

        [Test]
        public void ShakeAmountScalesAndIsKeptPerLocomotive()
        {
            LocomotiveDef bullet = ScriptableObject.CreateInstance<LocomotiveDef>();
            made.Add(bullet);
            Assert.AreEqual(1f, bullet.ShakeAmount);
            bullet.SetShakeAmount(0.1f);
            Assert.AreEqual(0.1f, bullet.ShakeAmount, 1e-5f);
            bullet.SetShakeAmount(5f);
            Assert.AreEqual(2f, bullet.ShakeAmount);

            TrainVibration v = new TrainVibration { wholePixels = false, railJoints = false, shuddersWhileMoving = false, rumblePx = 1f };
            TrainMotion a = new TrainMotion(9), b = new TrainMotion(9);
            for (int i = 0; i < 120; i++)
            {
                a.Step(v, 1f / 60f, 200f, true, 1f);
                b.Step(v, 1f / 60f, 200f, true, 0.5f);
                Assert.AreEqual(a.CarLift(1, 50f, 40f) * 0.5f, b.CarLift(1, 50f, 40f), 1e-4f);
            }
        }

        [Test]
        public void GlobalTrackTilesAcrossTheWholeAreaAtPixelScaleOne()
        {
            TrainLookDef look = Look(2f);
            Assert.IsFalse(look.HasTrack, "no sprite = nothing to draw");
            look.track.sprite = MakeSprite(1088, 10);
            Assert.IsTrue(look.HasTrack);
            var p = new List<ParallaxPlacement>();
            look.GetTrackPlacements(5000f, 0f, -968f, 1904f + 968f, 230f, p);
            Assert.GreaterOrEqual(p.Count, 4);
            float min = float.MaxValue, max = float.MinValue;
            foreach (ParallaxPlacement q in p)
            {
                Assert.AreEqual(1088f, q.Width, "pixel scale 1 whatever the train or background scale");
                Assert.AreEqual(50f, q.Y);
                min = Mathf.Min(min, q.X); max = Mathf.Max(max, q.X + q.Width);
            }
            Assert.LessOrEqual(min, -968f);
            Assert.GreaterOrEqual(max, 1904f + 968f);
            look.trackEnabled = false;
            look.GetTrackPlacements(0f, 0f, 0f, 1904f, 230f, p);
            Assert.AreEqual(0, p.Count);
        }

        [Test]
        public void TrackTopIsTheUpperEdgeOfItsVisiblePixels()
        {
            TrainLookDef look = Look();
            Assert.AreEqual(TrainLookDef.DefaultTrainHeight, look.trainHeight, "older TrainLook assets keep the old height");
            look.track.sprite = MakeSprite(400, 11);
            look.track.y = 56f;
            Assert.AreEqual(67f, look.TrackTop());
            Assert.AreEqual(65f, look.TrackTop(2), "transparent rows at the top don't count");
            look.track.scale = 2f;
            Assert.AreEqual(78f, look.TrackTop());
        }

        [Test]
        public void SceneTrainFollowsTrainHeight_AndMovingItByHandChangesIt()
        {
            TrainLookDef look = Look();
            look.trainHeight = 66f;
            GameObject strip = new GameObject("Strip", typeof(RectTransform)), train = new GameObject("TrainVisual", typeof(RectTransform));
            made.Add(strip);
            RectTransform rt = (RectTransform)train.transform;
            rt.SetParent(strip.transform, false);
            rt.anchoredPosition = new Vector2(640f, 59f);
            BottomStripWorldView view = strip.AddComponent<BottomStripWorldView>();
            view.ConfigureSceneReferences(null, null, rt, null, null, null, null, null, null, null, null, null, null, null, null, null);
            Object[] selected = UnityEditor.Selection.objects;
            try
            {
                UnityEditor.Selection.activeGameObject = null;
                view.FollowTrainHeight(look);
                Assert.AreEqual(new Vector2(640f, 66f), rt.anchoredPosition, "the scene shows what the game shows");

                UnityEditor.Selection.activeGameObject = train;
                rt.anchoredPosition = new Vector2(600f, 70f);
                view.FollowTrainHeight(look);
                Assert.AreEqual(70f, look.trainHeight, "dragged in the scene");
                Assert.AreEqual(600f, rt.anchoredPosition.x);

                UnityEditor.Selection.activeGameObject = null;
                rt.anchoredPosition = new Vector2(600f, 59f);
                view.FollowTrainHeight(look);
                Assert.AreEqual(70f, rt.anchoredPosition.y, "a prefab revert or rebuild doesn't change the setting");
                Assert.AreEqual(70f, look.trainHeight);
            }
            finally { UnityEditor.Selection.objects = selected; }
        }

        [Test]
        public void LocomotiveFramesBecomeItsSprite()
        {
            LocomotiveDef loco = ScriptableObject.CreateInstance<LocomotiveDef>();
            made.Add(loco);
            Sprite f0 = MakeSprite(66, 38, "f0"), f1 = MakeSprite(66, 38, "f1");
            loco.SetFrames(new List<Sprite> { f0, f1 });
            Assert.AreEqual(f0, loco.SideViewSprite);
            Assert.AreEqual(2, loco.Look.FrameCount);
            TrainLookDef shared = Look();
            Assert.AreSame(shared.defaultVibration, loco.VibrationOrDefault(shared));
            loco.SetCustomVibration(true);
            Assert.AreSame(loco.Vibration, loco.VibrationOrDefault(shared));
        }

        [Test]
        public void SmokeStartsOnTopOfTheDrawnChimney()
        {
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:LocomotiveDef"))
            {
                LocomotiveDef loco = UnityEditor.AssetDatabase.LoadAssetAtPath<LocomotiveDef>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsTrue(loco.HasSmokePoint, loco.name + " has no Smoke Point (Tech Tree Designer > Look > Pick)");
                Sprite s = loco.SideViewSprite;
                Texture2D file = new Texture2D(2, 2);
                made.Add(file);
                file.LoadImage(System.IO.File.ReadAllBytes(UnityEditor.AssetDatabase.GetAssetPath(s)));
                int x = Mathf.FloorToInt(s.rect.x + loco.SmokePointPx.x), y = Mathf.FloorToInt(s.rect.y + loco.SmokePointPx.y);
                Assert.Greater(file.GetPixel(x, y - 1).a, 0.5f, loco.name + ": nothing is drawn under its smoke point");
                for (int up = y + 1; up < s.rect.yMax; up++)
                    Assert.Less(file.GetPixel(x, up).a, 0.5f, loco.name + ": its smoke starts inside the picture, not on top");
            }
        }

        [Test]
        public void OnlyTheWindowsOfALocomotiveLightUpAtNight()
        {
            // The night light takes clear blue for window glass (TI_IsGlass in TrainIdleSky.cginc): paint must not be that blue.
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:LocomotiveDef"))
            {
                LocomotiveDef loco = UnityEditor.AssetDatabase.LoadAssetAtPath<LocomotiveDef>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                Sprite s = loco.SideViewSprite;
                Texture2D file = new Texture2D(2, 2);
                made.Add(file);
                file.LoadImage(System.IO.File.ReadAllBytes(UnityEditor.AssetDatabase.GetAssetPath(s)));
                int solid = 0, glass = 0;
                foreach (Color c in file.GetPixels((int)s.rect.x, (int)s.rect.y, (int)s.rect.width, (int)s.rect.height))
                {
                    if (c.a < 0.5f) continue;
                    solid++;
                    if (c.b - c.r > 0.225f) glass++;
                }
                Assert.Less(glass, solid * 0.2f, loco.name + ": its paint is so blue that it glows like a window at night");
            }
        }
    }
}
