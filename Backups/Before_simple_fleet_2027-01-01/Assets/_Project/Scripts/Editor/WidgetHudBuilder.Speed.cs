using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace TrainIdle.EditorTools
{
    /// <summary>The speed meter at the bottom of the console: how fast the selected train is going, in km/h.</summary>
    public static partial class WidgetHudBuilder
    {
        /// <summary>Upper edge of the speed meter, from the panel's top (art pixels): right under the two reset buttons.</summary>
        private const float SpeedTop = 95f;

        /// <summary>
        /// Puts the speed meter into the existing control panel prefab, without rebuilding it. Nothing that is
        /// there already is changed, so hand edits stay. Returns what it added.
        /// </summary>
        public static string AddConsoleSpeed()
        {
            theme = EnsureTheme();
            EnsureSpeedArt();
            bool added = false;
            EditPrefab(ControlPanelPrefabPath, root =>
            {
                ControlPanelView view = root.GetComponent<ControlPanelView>();
                RectTransform panel = (RectTransform)root.transform;
                return added = view != null && AddSpeedDisplay(view, panel);
            });
            return added ? "speed meter" : "nothing to do";
        }

        /// <summary>Import settings of the meter's pictures, and the ten digits in the theme if they are not there yet.</summary>
        private static void EnsureSpeedArt()
        {
            Sprite[] digits = new Sprite[10];
            for (int i = -1; i < 10; i++)
            {
                string path = i < 0 ? ExtrasDir + "/SpeedDisplay.png" : $"{ExtrasDir}/SpeedDigit_{i}.png";
                if (AssetImporter.GetAtPath(path) is TextureImporter ti && (ti.textureType != TextureImporterType.Sprite || !Mathf.Approximately(ti.spritePixelsPerUnit, 50f)))
                {
                    PixelArtSpritePostprocessor.ConfigureAsPixelArtSprite(ti, null, 50f);
                    ti.SaveAndReimport();
                }
                if (i >= 0) digits[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
            if (theme.speedDigits != null && theme.speedDigits.Length == 10) return;
            theme.speedDigits = digits;
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssetIfDirty(theme);
        }

        private static bool AddSpeedDisplay(ControlPanelView view, RectTransform panel)
        {
            if (theme.speedDisplay == null || theme.speedDigits == null || theme.speedDigits.Length < 10 || panel.Find("SpeedDisplay") != null) return false;
            Vector2 topLeft = new Vector2(0f, 1f);
            Image screen = MakeImage("SpeedDisplay", panel, theme.speedDisplay, false, raycast: true); // for the tooltip
            Place(screen.rectTransform, topLeft, topLeft, topLeft, P(3f, -SpeedTop), P(38f, 15f));
            Image[] digits = new Image[3];
            for (int i = 0; i < digits.Length; i++)
            {
                digits[i] = MakeImage($"Digit_{i + 1}", screen.rectTransform, theme.speedDigits[0], false);
                Place(digits[i].rectTransform, topLeft, topLeft, topLeft, P(2f + 8f * i, -2f), P(7f, 11f));
            }
            UiTooltipTarget tip = screen.gameObject.AddComponent<UiTooltipTarget>();
            tip.Text = "How fast this train is going now.";
            view.ConfigureSpeed(digits, theme.speedDigits, tip);
            view.ShowDigits(0);
            return true;
        }
    }
}
