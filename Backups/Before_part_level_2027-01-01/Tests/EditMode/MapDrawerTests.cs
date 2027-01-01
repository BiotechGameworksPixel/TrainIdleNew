using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TrainIdle.Data;
using TrainIdle.Game;
using TrainIdle.Game.UI;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Tests
{
    /// <summary>The button beside the map that puts the map away.</summary>
    public class MapDrawerTests
    {
        private GameObject root;

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
            WidgetSettingsStore.UsePath(null);
        }

        [Test]
        public void Strip_GrowsWithTheConsole_ButNotPastTheWidget()
        {
            (float right, float covered) = WidgetLayoutMath.StripBesideConsole(-425f, 215f, 0f);
            Assert.AreEqual(-425f, right, 1e-3f);
            Assert.AreEqual(215f, covered, 1e-3f);

            (right, covered) = WidgetLayoutMath.StripBesideConsole(-425f, 215f, 200f);
            Assert.AreEqual(-225f, right, 1e-3f);
            Assert.AreEqual(215f, covered, 1e-3f, "half way: still runs on behind the map");

            (right, covered) = WidgetLayoutMath.StripBesideConsole(-425f, 215f, 457.5f);
            Assert.AreEqual(0f, right, 1e-3f, "ends at the widget's edge");
            Assert.AreEqual(182.5f, covered, 1e-3f, "only rail and control panel lie over it");
        }

        [Test]
        public void MapGoesAway_AndEverythingComesBackWhereItWas()
        {
            root = new GameObject("Frame", typeof(RectTransform));
            ((RectTransform)root.transform).sizeDelta = new Vector2(1600f, 900f);
            RectTransform map = Part("Map", new Vector2(0f, 0f), new Vector2(457.5f, 337.5f));
            RectTransform control = Part("Control", new Vector2(-457.5f, 3f), new Vector2(110f, 280f));
            RectTransform key = Part("Key", new Vector2(-460f, 282.5f), new Vector2(30f, 42.5f));
            Image face = key.gameObject.AddComponent<Image>();
            Button button = key.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            Sprite hide = MakeSprite(), show = MakeSprite();
            MapDrawer drawer = key.gameObject.AddComponent<MapDrawer>();
            drawer.Configure(button, new UiStates { normal = hide }, new UiStates { normal = show }, map, null, new List<RectTransform> { key, control });

            drawer.JumpTo(true);
            Assert.IsTrue(drawer.MapHidden);
            Assert.AreEqual(457.5f, drawer.Shift, 1e-3f);
            Assert.AreEqual(457.5f, map.anchoredPosition.x, 1e-3f, "the map stands outside");
            Assert.AreEqual(0f, control.anchoredPosition.x, 1e-3f, "the control panel stands at the edge");
            Assert.LessOrEqual(key.anchoredPosition.x, 0f, "the button is still there");
            Assert.AreEqual(show, face.sprite);
            CanvasGroup group = map.GetComponent<CanvasGroup>();
            Assert.AreEqual(0f, group.alpha);
            Assert.IsFalse(group.blocksRaycasts);
            Assert.IsTrue(map.gameObject.activeSelf, "the big map copies it");

            drawer.JumpTo(false);
            Assert.AreEqual(new Vector2(0f, 0f), map.anchoredPosition);
            Assert.AreEqual(new Vector2(-457.5f, 3f), control.anchoredPosition);
            Assert.AreEqual(new Vector2(-460f, 282.5f), key.anchoredPosition);
            Assert.AreEqual(hide, face.sprite);
            Assert.AreEqual(1f, group.alpha);
            Assert.IsTrue(group.blocksRaycasts);
            Object.DestroyImmediate(hide);
            Object.DestroyImmediate(show);
        }

        [Test]
        public void Choice_IsRemembered_AndOldFilesShowTheMap()
        {
            string path = Path.Combine(Application.temporaryCachePath, "map_drawer_test.json");
            try
            {
                File.WriteAllText(path, "{\"version\":4,\"uiSizePercent\":125}");
                WidgetSettingsStore.UsePath(path);
                Assert.IsFalse(WidgetSettingsStore.Current.mapHidden);
                WidgetSettingsStore.Edit(s => s.mapHidden = true);
                WidgetSettingsStore.UsePath(path); // forget the cached copy
                Assert.IsTrue(WidgetSettingsStore.Current.mapHidden);
                Assert.AreEqual(125, WidgetSettingsStore.Current.uiSizePercent);
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        private RectTransform Part(string name, Vector2 pos, Vector2 size)
        {
            RectTransform rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(root.transform, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private static Sprite MakeSprite() => Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 2f, 2f), Vector2.zero);
    }
}
