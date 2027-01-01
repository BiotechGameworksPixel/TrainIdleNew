using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using TrainIdle.Data;
using TrainIdle.EditorTools;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.Tests
{
    /// <summary>The pixel font on every text: whole screen pixels, all signs there, nothing left in the old text component.</summary>
    public class PixelTextTests
    {
        private static UiTheme Theme => AssetDatabase.LoadAssetAtPath<UiTheme>(WidgetHudBuilder.ThemeAssetPath);

        [Test]
        public void FontPixels_GrowWithTheUi_AndAreWholeScreenPixelsWhenClose()
        {
            const float art = 2.5f, normal = 0.8f, title = 16f / 15f;
            float Screen(float size, float scale) => PixelText.UnitsPerFontPixel(size, art, scale) * scale;
            Assert.AreEqual(1.6f, Screen(normal, 0.8f), 1e-3f, "kit pixel 2: in between, in proportion");
            Assert.AreEqual(2.4f, Screen(normal, 1.2f), 1e-3f, "kit pixel 3");
            Assert.AreEqual(2f, Screen(normal, 1.04f), 1e-3f, "close to 2: 2");
            Assert.AreEqual(3f, Screen(normal, 1.6f), 1e-3f, "kit pixel 4: rounded down, so it always fits");
            for (float scale = 0.55f; scale < 2.4f; scale += 0.08f)
                Assert.Less(Screen(normal, scale + 0.08f) / Screen(normal, scale), (scale + 0.08f) / scale * 1.08f, $"{scale}: text never jumps");
            Assert.AreEqual(3f, Screen(normal, 1.5f), 1e-3f, "kit pixel 3.75");
            Assert.AreEqual(4f, Screen(title, 1.5f), 1e-3f, "titles there");
            Assert.AreEqual(3f, Screen(title, 1.2f), 1e-3f, "titles: as big as the kit's pixels");
            Assert.AreEqual(1f, Screen(normal, 0.4f), 1e-3f, "never less than one");
            Assert.AreEqual(normal * art, PixelText.UnitsPerFontPixel(normal, art, 0f), 1e-4f, "no screen known: as it is");
        }

        [Test]
        public void Fonts_HaveEveryLetterAndSignTheGameUses()
        {
            foreach (TMP_FontAsset font in new[] { Theme.font, Theme.textFont })
            {
                Assert.IsNotNull(font, "the theme has a font for titles and one for descriptions");
                foreach (char c in "ABCXYZabcxyz0123456789 .,:;!?+-/%$()[]<>=&'\"ÇĞİÖŞÜçğıöşüé·•—–…→←↔↻▸◂▲▼●★✓✗×°«»−≥≤±‘’“”")
                    Assert.IsTrue(font.HasCharacter(c), $"'{c}' ({(int)c:X4}) is missing in {font.name}");
                Assert.AreEqual(FilterMode.Point, font.atlasTexture.filterMode);
                Assert.AreEqual(3f, font.characterLookupTable[' '].glyph.metrics.horizontalAdvance, 1e-3f);
            }
        }

        [Test]
        public void EveryTextInThePrefabs_IsTextMeshProInOneOfTheThemesFonts()
        {
            List<string> wrong = new List<string>();
            foreach (string path in PixelFontMaker.PrefabPaths())
            {
                GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                foreach (UnityEngine.UI.Text old in root.GetComponentsInChildren<UnityEngine.UI.Text>(true)) wrong.Add($"{path}: {old.name} is an old Text");
                foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true))
                    if (t.font != Theme.font && t.font != Theme.textFont) wrong.Add($"{path}: {t.name} has the font {(t.font != null ? t.font.name : "none")}");
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        [Test]
        public void Contour_IsALineAllAroundInBothFonts()
        {
            foreach ((TMP_FontAsset font, Material contour) in new[] { (Theme.font, Theme.fontContour), (Theme.textFont, Theme.textFontContour) })
            {
                Assert.IsNotNull(contour, $"{font.name} has a contour look");
                Assert.AreEqual(2f, contour.GetFloat("_EdgeMode"), "all around, corners too");
                Assert.Greater(contour.GetColor("_EdgeColor").grayscale, 0.9f, "white");
                Assert.AreSame(font.atlasTexture, contour.GetTexture("_MainTex"), "draws the letters of its own font");
            }
        }

        [Test]
        public void TitlesAndDescriptions_HaveTheirOwnFont()
        {
            Assert.AreNotSame(Theme.font, Theme.textFont);
            HashSet<string> titles = new HashSet<string> { "Title", "Header" }, texts = new HashSet<string> { "Subtitle", "Info", "EmptyHint", "Status" };
            int found = 0;
            foreach (string path in PixelFontMaker.PrefabPaths())
                foreach (TMP_Text t in AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<TMP_Text>(true))
                {
                    // The settings have the thin font, so they look different from the tabs beside them.
                    bool setting = path.EndsWith("/PF_SettingsRow.prefab");
                    if (titles.Contains(t.name)) Assert.AreSame(setting ? Theme.textFont : Theme.font, t.font, $"{path}: {t.name}");
                    else if (texts.Contains(t.name)) Assert.AreSame(Theme.textFont, t.font, $"{path}: {t.name}");
                    else continue;
                    found++;
                }
            Assert.Greater(found, 20);
        }
    }
}
