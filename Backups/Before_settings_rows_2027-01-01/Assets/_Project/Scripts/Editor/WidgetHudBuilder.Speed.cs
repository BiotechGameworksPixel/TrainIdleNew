using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;
using Image = UnityEngine.UI.Image;
using Text = TMPro.TextMeshProUGUI;

namespace TrainIdle.EditorTools
{
    /// <summary>The small screen at the bottom of the console: how fast the selected train is going.</summary>
    public static partial class WidgetHudBuilder
    {
        /// <summary>Upper edge of the speed's screen, from the panel's top (art pixels): right under the two reset buttons.</summary>
        private const float SpeedTop = 102f;

        /// <summary>
        /// Puts the speed's screen into the existing control panel prefab, without rebuilding it. Nothing that is
        /// there already is changed, so hand edits stay. Returns what it added.
        /// </summary>
        public static string AddConsoleSpeed()
        {
            string image = ExtrasDir + "/SpeedDisplay.png";
            if (AssetImporter.GetAtPath(image) is TextureImporter ti && !Mathf.Approximately(ti.spritePixelsPerUnit, 50f))
            {
                PixelArtSpritePostprocessor.ConfigureAsPixelArtSprite(ti, null, 50f);
                ti.SaveAndReimport();
            }
            theme = EnsureTheme();
            bool added = false;
            EditPrefab(ControlPanelPrefabPath, root =>
            {
                ControlPanelView view = root.GetComponent<ControlPanelView>();
                RectTransform panel = (RectTransform)root.transform;
                return added = view != null && AddSpeedDisplay(view, panel);
            });
            AssetDatabase.SaveAssets();
            return added ? "speed display" : "nothing to do";
        }

        private static bool AddSpeedDisplay(ControlPanelView view, RectTransform panel)
        {
            if (theme.speedDisplay == null || panel.Find("SpeedDisplay") != null) return false;
            Vector2 topLeft = new Vector2(0f, 1f);
            Image screen = MakeImage("SpeedDisplay", panel, theme.speedDisplay, false, raycast: true); // for the tooltip
            Place(screen.rectTransform, topLeft, topLeft, topLeft, P(4f, -SpeedTop), P(36f, 8f));
            Text number = MakeText("Speed", screen.rectTransform, "0.0", Normal, new Color32(0xFF, 0xD8, 0x77, 0xFF), TextAnchor.MiddleCenter);
            Stretch(number.rectTransform, P(12f, 0f), P(-1f, 0f));
            number.OneLine(cut: false);
            UiTooltipTarget tip = screen.gameObject.AddComponent<UiTooltipTarget>();
            tip.Text = "How fast this train is going now.";
            view.ConfigureSpeed(number, tip);
            return true;
        }
    }
}
