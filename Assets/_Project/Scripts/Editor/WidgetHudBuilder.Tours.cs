using System.Collections.Generic;
using System.Text;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;
using Text = TMPro.TextMeshProUGUI;

namespace TrainIdle.EditorTools
{
    /// <summary>The i button of the windows and the plate its tour shows on (PF_UiTour). The steps are in Data/Tours (<see cref="UiTourContent"/>).</summary>
    public static partial class WidgetHudBuilder
    {
        public const string TourPrefabPath = WidgetPrefabDir + "/PF_UiTour.prefab";
        private const float InfoSize = 14f, TourWidth = 190f, TourSide = 8f, TourTop = 17f, TourLow = 24f;

        /// <summary>
        /// Gives the windows as they are the small i and their tour, and takes the old help pages out. What is there already is
        /// left alone, so hand edits stay. Returns what it changed.
        /// </summary>
        public static string AddTours(Canvas canvas)
        {
            StringBuilder log = new StringBuilder();
            foreach ((string name, float border) in new[] { ("Tooltip", 3f), ("TourFrame", 5f), ("TourPointer", 0f), ("TourClose_Normal", 0f), ("TourClose_Hover", 0f), ("TourClose_Pressed", 0f) })
                if (AssetImporter.GetAtPath($"{ExtrasDir}/{name}.png") is TextureImporter ti && !Mathf.Approximately(ti.spritePixelsPerUnit, 50f))
                {
                    PixelArtSpritePostprocessor.ConfigureAsPixelArtSprite(ti, Vector4.one * border, 50f);
                    ti.SaveAndReimport();
                }
            theme = EnsureTheme();
            int made = UiTourContent.EnsureAll();
            if (made > 0) log.Append(made).Append(" tours; ");

            List<string> names = new List<string>();
            foreach (PanelSpec spec in Panels) names.Add(spec.Name);
            names.Add(ResearchPanelName);
            names.Add(MapPanelName);
            foreach (string name in names)
                EditPrefab(PanelPrefabPath(name), root =>
                {
                    WidgetPanel panel = root.GetComponent<WidgetPanel>();
                    Transform page = root.transform.Find("HelpPage");
                    if (panel == null || (panel.HasTour && page == null)) return false;
                    if (page != null) Object.DestroyImmediate(page.gameObject);
                    if (!AddInfoButton((RectTransform)root.transform, panel)) return false;
                    log.Append(name).Append("; ");
                    return true;
                });

            if (AssetDatabase.LoadAssetAtPath<GameObject>(TourPrefabPath) == null) { BuildTourPrefab(); log.Append("plate; "); }
            WidgetHudController hud = canvas != null ? canvas.GetComponentInChildren<WidgetHudController>(true) : null;
            if (hud != null && InstallTour((RectTransform)hud.transform))
            {
                EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
                log.Append("plate in the scene");
            }
            AssetDatabase.SaveAssets();
            return log.Length > 0 ? log.ToString() : "nothing to do";
        }

        /// <summary>The i beside the close button, with the window's tour. Windows without one get no i.</summary>
        private static bool AddInfoButton(RectTransform window, WidgetPanel panel)
        {
            UiTourDef tour = UiTourContent.For(panel.Id);
            RectTransform close = window.Find("CloseButton") as RectTransform;
            if (tour == null || close == null) return false;
            Button button = panel.HelpButton;
            if (button == null)
            {
                Image face = MakeImage("InfoButton", window, theme.infoButton.normal, false, raycast: true);
                face.transform.SetSiblingIndex(close.GetSiblingIndex());
                button = face.gameObject.AddComponent<Button>();
                SwapSprites(button, face, theme.infoButton);
            }
            Vector2 corner = new Vector2(1f, 1f);
            Place((RectTransform)button.transform, corner, corner, corner, close.anchoredPosition - P(21f, 3f), P(InfoSize, InfoSize));
            panel.ConfigureTour(button, tour);
            return true;
        }

        /// <summary>Over the windows, under messages and tooltips.</summary>
        private static bool InstallTour(RectTransform hud)
        {
            Transform panels = hud.Find("Panels");
            if (panels == null || hud.GetComponentInChildren<UiTour>(true) != null) return false;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(TourPrefabPath) == null) BuildTourPrefab();
            RectTransform tour = InstantiateAt(TourPrefabPath, hud);
            tour.SetSiblingIndex(panels.GetSiblingIndex() + 1);
            return true;
        }

        private static void BuildTourPrefab()
        {
            Vector2 topLeft = new Vector2(0f, 1f), topRight = new Vector2(1f, 1f), middle = new Vector2(0.5f, 0.5f), lowRight = new Vector2(1f, 0f), low = new Vector2(0.5f, 0f);
            GameObject go = new GameObject("PF_UiTour", typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            Stretch(rt, Vector2.zero, Vector2.zero);

            Image frame = MakeImage("Frame", rt, theme.tourFrame, true);
            Place(frame.rectTransform, middle, middle, Vector2.zero, P(-95f, 30f), P(100f, 30f));
            Image plate = MakeImage("Plate", rt, theme.tooltipPlate, true, raycast: true);
            Place(plate.rectTransform, middle, middle, Vector2.zero, P(-95f, -50f), P(TourWidth, 74f));
            Image pointer = MakeImage("Pointer", rt, theme.tourPointer, false);
            Place(pointer.rectTransform, middle, middle, new Vector2(0.5f, 0f), P(0f, 23f), P(11f, 6f));

            Text title = MakeText("Title", plate.rectTransform, "What it is", Normal, theme.textLight, TextAnchor.UpperLeft, Ink.Edge, face: Face.Head);
            Place(title.rectTransform, topLeft, topRight, topLeft, P(TourSide, -6f), P(-(2f * TourSide + 14f), Line));
            title.OneLine(cut: true);
            Text text = MakeText("Text", plate.rectTransform, "What it does, in a sentence or two.", Normal, theme.textLight, TextAnchor.UpperLeft);
            Stretch(text.rectTransform, P(TourSide, TourLow), P(-TourSide, -TourTop));
            text.Wrapped();

            UiButton prev = MakeButton("PrevButton", plate.rectTransform, "Prev", big: false);
            Place((RectTransform)prev.transform, Vector2.zero, Vector2.zero, Vector2.zero, P(TourSide - 1f, 6f), P(41f, 14f));
            UiButton next = MakeButton("NextButton", plate.rectTransform, "Next", big: false);
            Place((RectTransform)next.transform, lowRight, lowRight, lowRight, P(1f - TourSide, 6f), P(41f, 14f));
            Text count = MakeText("Count", plate.rectTransform, "1/9", Normal, theme.textLightMuted, TextAnchor.MiddleCenter);
            Place(count.rectTransform, low, low, low, P(0f, 6f), P(60f, 14f));
            count.OneLine(cut: false);

            Image close = MakeImage("CloseButton", plate.rectTransform, theme.tourClose.normal, false, raycast: true);
            Place(close.rectTransform, topRight, topRight, topRight, P(-3f, -3f), P(14f, 14f));
            Button closeButton = close.gameObject.AddComponent<Button>();
            SwapSprites(closeButton, close, theme.tourClose);

            go.AddComponent<UiTour>().Configure(frame.rectTransform, plate.rectTransform, pointer.rectTransform, title, text, count, prev, next, closeButton,
                P(3f), P(6f), P(TourTop + TourLow), U);
            SavePrefab<RectTransform>(go, TourPrefabPath);
        }
    }
}
