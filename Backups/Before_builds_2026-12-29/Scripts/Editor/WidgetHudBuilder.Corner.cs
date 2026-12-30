using System.Text;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;
using Text = TMPro.TextMeshProUGUI;

namespace TrainIdle.EditorTools
{
    /// <summary>Corner mode: its button on the map device and the hood with the wear slider.</summary>
    public static partial class WidgetHudBuilder
    {
        private const float HoodWidth = 161f, HoodHeight = 30f, HoodBottom = 126f;

        /// <summary>
        /// Puts corner mode into the project as it is: adds what is missing to the theme and the prefabs. Nothing that is there
        /// already is changed, so hand edits stay. Returns what it added.
        /// </summary>
        public static string AddCornerMode()
        {
            StringBuilder log = new StringBuilder();
            foreach (string n in new[] { "Sign_Corner", "Sign_Full", "ConsoleHood" })
            {
                if (!(AssetImporter.GetAtPath($"{ExtrasDir}/{n}.png") is TextureImporter ti) || Mathf.Approximately(ti.spritePixelsPerUnit, 50f)) continue;
                PixelArtSpritePostprocessor.ConfigureAsPixelArtSprite(ti, null, 50f);
                ti.SaveAndReimport();
            }
            theme = EnsureTheme();
            EditPrefab(WidgetPrefabAndSceneBuilder.MiniMapPrefabPath, root =>
            {
                if (!AddCornerParts((RectTransform)root.transform)) return false;
                log.Append("button and hood on the map device; ");
                return true;
            });
            int help = AddMissingHelp(WidgetPanelId.Settings, "Settings");
            if (help > 0) log.Append("help topic; ");
            AssetDatabase.SaveAssetIfDirty(theme);
            return log.Length > 0 ? log.ToString() : "nothing to do";
        }

        private static bool AddCornerParts(RectTransform root)
        {
            if (root.GetComponent<CornerModeView>() != null || theme.consoleHood == null) return false;

            // Behind the device: it looks like a part of the console that came up.
            Image hood = MakeImage("CornerHood", root, theme.consoleHood, false, raycast: true);
            Place(hood.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), P(0f, HoodBottom), P(HoodWidth, HoodHeight));
            hood.transform.SetAsFirstSibling();

            Vector2 topLeft = new Vector2(0f, 1f);
            Text worn = MakeText("Readout", hood.rectTransform, "Worn 50%", Normal, theme.textLight, TextAnchor.MiddleCenter, Ink.Edge, face: Face.Head);
            Place(worn.rectTransform, topLeft, topLeft, topLeft, P(13f, -7.5f), P(46f, 9f));
            worn.OneLine(cut: false);

            Image bar = MakeImage("WearBar", hood.rectTransform, theme.barEmpty, true, raycast: true);
            Place(bar.rectTransform, topLeft, topLeft, topLeft, P(63f, -10f), P(82f, 3f));
            bar.raycastPadding = new Vector4(-4f, -4f, -4f, -4f) * U;
            RectTransform inside = MakeRect("Inside", bar.rectTransform);
            Stretch(inside, P(1f, 1f), P(-1f, -1f));
            Image fill = MakeImage("Fill", inside, null, false);
            Stretch(fill.rectTransform, Vector2.zero, Vector2.zero);
            fill.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            Image knob = MakeImage("Knob", bar.rectTransform, theme.sliderKnob.normal, false);
            Center(knob.rectTransform, P(10f, 10f));
            knob.rectTransform.anchoredPosition = P(0f, 0.5f);
            bar.gameObject.AddComponent<UiTooltipTarget>().Text =
                "How worn out this train is. At 100% it drives at its slowest and rests longest at the end of the line.";

            // The console's own instrument, without levers.
            ControlPanelView wear = hood.gameObject.AddComponent<ControlPanelView>();
            wear.Configure(null, null, null, null, U);
            wear.ConfigureWear(knob.rectTransform, fill, worn);
            hood.gameObject.SetActive(false);

            // Right of the money plate, at the same height.
            Button key = MakeSquareButton("CornerButton", root, theme.signCorner, P(13f, 14f), P(9f, 9f));
            Place((RectTransform)key.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), P(-4f, 0f), P(13f, 14f));
            UiTooltipTarget tip = key.gameObject.AddComponent<UiTooltipTarget>();
            tip.Text = "Only the map, in the corner.";
            root.gameObject.AddComponent<CornerModeView>().Configure(key, key.transform.Find("Sign").GetComponent<Image>(),
                theme.signCorner, theme.signFull, tip, hood.rectTransform);
            return true;
        }
    }
}
