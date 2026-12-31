using System.Text;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;
using Text = TMPro.TextMeshProUGUI;

namespace TrainIdle.EditorTools
{
    /// <summary>Random occurrences: the decision window (PF_Panel_Occurrence) and the button and chips over the strip (PF_OccurrenceBar).</summary>
    public static partial class WidgetHudBuilder
    {
        public const string OccurrencePanelName = "Occurrence";
        public const string OccurrenceBarPrefabPath = WidgetPrefabDir + "/PF_OccurrenceBar.prefab";
        /// <summary>What helps and what hurts in a tooltip: light, for its dark plate.</summary>
        private static readonly Color TipGood = new Color32(0xC8, 0xF0, 0x7A, 0xFF), TipBad = new Color32(0xFF, 0xB8, 0xA8, 0xFF);
        private static readonly Vector2 OccurrencePanelSize = new Vector2(188f, 76f);
        private const float AnswerGap = 6f, AnswerWidth = 72f, OccurrencePad = 10f;
        /// <summary>Font pixels of the event's name, in art pixels: a good deal bigger than normal text.</summary>
        private const float OccurrenceTitle = 1.334f;

        /// <summary>
        /// Puts the window and the bar into the project as it is: prefabs that are there stay as they are, and in the scene only
        /// what is missing is added. Returns what it added.
        /// </summary>
        public static string AddOccurrences(Canvas canvas)
        {
            StringBuilder log = new StringBuilder();
            theme = EnsureTheme();
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PanelPrefabPath(OccurrencePanelName)) == null) { BuildOccurrencePanelPrefab(); log.Append("window; "); }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(OccurrenceBarPrefabPath) == null) { BuildOccurrenceBarPrefab(); log.Append("bar; "); }
            if (canvas != null && InstallOccurrences(canvas)) log.Append("both in the scene; ");
            return log.Length > 0 ? log.ToString() : "nothing to do";
        }

        /// <summary>Makes the window's prefab anew (overwrites hand edits) and gives the one in the scene its size and place.</summary>
        public static void RebuildOccurrenceWindow(Canvas canvas)
        {
            theme = EnsureTheme();
            BuildOccurrencePanelPrefab();
            OccurrencePanel window = canvas != null ? canvas.GetComponentInChildren<OccurrencePanel>(true) : null;
            if (window == null) return;
            RectTransform made = (RectTransform)AssetDatabase.LoadAssetAtPath<GameObject>(PanelPrefabPath(OccurrencePanelName)).transform;
            window.Rect.sizeDelta = made.sizeDelta;
            window.Rect.anchoredPosition = made.anchoredPosition;
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        }

        /// <summary>Makes the prefab of the Decide! button and the chips anew (overwrites hand edits).</summary>
        public static void RebuildOccurrenceBar()
        {
            theme = EnsureTheme();
            BuildOccurrenceBarPrefab();
        }

        private static bool InstallOccurrences(Canvas canvas)
        {
            WidgetHudController controller = canvas.GetComponentInChildren<WidgetHudController>(true);
            Transform panelsRoot = controller != null ? controller.transform.Find("Panels") : null;
            if (panelsRoot == null) return false;
            bool added = false;
            if (controller.GetComponentInChildren<OccurrenceBar>(true) == null)
            {
                RectTransform bar = InstantiateAt(OccurrenceBarPrefabPath, controller.transform);
                bar.SetSiblingIndex(panelsRoot.GetSiblingIndex()); // under the windows
                added = true;
            }
            if (controller.GetComponentInChildren<OccurrencePanel>(true) == null)
            {
                RectTransform window = InstantiateAt(PanelPrefabPath(OccurrencePanelName), panelsRoot);
                window.gameObject.SetActive(false);
                SerializedObject so = new SerializedObject(controller);
                SerializedProperty list = so.FindProperty("panels");
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = window.GetComponent<WidgetPanel>();
                so.ApplyModifiedPropertiesWithoutUndo();
                added = true;
            }
            if (added) EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            return added;
        }

        /// <summary>
        /// The small window: Sarp's frame, the name of the event in big letters with a white edge, a short description, and
        /// two small buttons. What an answer does is the tooltip of its button. The height follows the description.
        /// </summary>
        private static void BuildOccurrencePanelPrefab()
        {
            GameObject go = new GameObject($"PF_Panel_{OccurrencePanelName}", typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            // In the middle of the strip you can see, over the messages.
            Vector2 low = new Vector2(0.5f, 0f);
            Place(rt, low, low, low, new Vector2(P(Mathf.Round((RailWidth - ConsoleWidth) * 0.5f)), PanelBottom), P(OccurrencePanelSize.x, OccurrencePanelSize.y));
            Image frame = go.AddComponent<Image>();
            Dress(frame, DecisionFrame(), true);
            frame.raycastTarget = true;
            Column(go, 2f, new Vector4(OccurrencePad + 2f, OccurrencePad + 2f, OccurrencePad, OccurrencePad));
            go.AddComponent<UnityEngine.UI.ContentSizeFitter>().verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            float titleLine = theme.font.faceInfo.lineHeight * OccurrenceTitle;
            Vector2 topLeft = new Vector2(0f, 1f), topRight = new Vector2(1f, 1f);
            Image drag = MakeImage("DragArea", rt, null, false, raycast: true);
            drag.color = new Color(1f, 1f, 1f, 0f);
            drag.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;
            Place(drag.rectTransform, topLeft, topRight, new Vector2(0.5f, 1f), Vector2.zero, P(0f, OccurrencePad + titleLine));
            PanelDragHandle handle = drag.gameObject.AddComponent<PanelDragHandle>();

            Text title = MakeText("Title", rt, "Your decision", OccurrenceTitle, theme.textMain, TextAnchor.UpperLeft, Ink.Contour, Face.Head);
            title.OneLine(cut: false);
            title.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = P(titleLine);
            Text story = MakeText("Story", rt, "What happened, in a sentence or two.", Normal, theme.textMain, TextAnchor.UpperLeft);
            story.Wrapped();

            Image closeImg = MakeImage("CloseButton", rt, theme.tourClose.normal, false, raycast: true);
            closeImg.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;
            Place(closeImg.rectTransform, topRight, topRight, topRight, P(2f, 2f), P(14f, 14f));
            Button close = closeImg.gameObject.AddComponent<Button>();
            SwapSprites(close, closeImg, theme.tourClose);

            RectTransform answers = MakeRect("Answers", rt);
            UnityEngine.UI.HorizontalLayoutGroup row = answers.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            row.spacing = P(AnswerGap);
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            row.childAlignment = TextAnchor.UpperCenter;
            row.padding.top = (int)P(2f);
            OccurrenceChoiceCard[] cards = { MakeAnswer("Answer_0", answers), MakeAnswer("Answer_1", answers) };

            OccurrencePanel panel = go.AddComponent<OccurrencePanel>();
            panel.ConfigureOccurrence(story, cards);
            FinishPanel(rt, panel, title, close, null, null, handle);
            SavePrefab<RectTransform>(go, PanelPrefabPath(OccurrencePanelName));
        }

        /// <summary>One answer: its button, with a tooltip that says what it does and comes up quickly.</summary>
        private static OccurrenceChoiceCard MakeAnswer(string name, Transform parent)
        {
            UiButton pick = MakeButton(name, parent, "An answer", big: false);
            pick.Label.OneLine(cut: false);
            SmallOrange(pick);
            UnityEngine.UI.LayoutElement size = pick.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            size.minWidth = size.preferredWidth = P(AnswerWidth);
            size.minHeight = size.preferredHeight = P(14f);
            UiTooltipTarget tip = pick.gameObject.AddComponent<UiTooltipTarget>();
            tip.Wait = 0.15f;

            OccurrenceChoiceCard card = pick.gameObject.AddComponent<OccurrenceChoiceCard>();
            card.Configure(pick, tip, TipGood, TipBad);
            return card;
        }

        /// <summary>A small button whose main look is orange instead of green.</summary>
        private static void SmallOrange(UiButton b)
        {
            SerializedObject so = new SerializedObject(b);
            so.FindProperty("main.normal").objectReferenceValue = theme.buttonMainSmall.normal;
            so.FindProperty("main.hover").objectReferenceValue = theme.buttonMainSmall.hover;
            so.FindProperty("main.pressed").objectReferenceValue = theme.buttonMainSmall.pressed;
            so.ApplyModifiedPropertiesWithoutUndo();
            SwapSprites(b.Button, b.GetComponent<Image>(), theme.buttonMainSmall);
            b.GetComponent<Image>().sprite = theme.buttonMainSmall.normal;
        }

        /// <summary>Children below each other, as wide as the parent. <paramref name="pad"/>: left, right, top, bottom in art pixels.</summary>
        private static void Column(GameObject go, float gap, Vector4 pad)
        {
            UnityEngine.UI.VerticalLayoutGroup col = go.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            col.spacing = P(gap);
            col.padding = new RectOffset((int)P(pad.x), (int)P(pad.y), (int)P(pad.z), (int)P(pad.w));
            col.childControlWidth = col.childControlHeight = true;
            col.childForceExpandWidth = true;
            col.childForceExpandHeight = false;
        }

        /// <summary>Sarp's frame of the decision window. The borders keep its worn corners whole.</summary>
        private static Sprite DecisionFrame()
        {
            const string path = ExtrasDir + "/DecisionFrame.png";
            if (AssetImporter.GetAtPath(path) is TextureImporter import && import.spriteBorder == Vector4.zero)
            {
                import.textureType = TextureImporterType.Sprite;
                import.spriteImportMode = SpriteImportMode.Single;
                import.spritePixelsPerUnit = 50f;
                import.spriteBorder = new Vector4(21f, 9f, 21f, 19f);
                import.filterMode = FilterMode.Point;
                import.mipmapEnabled = false;
                import.textureCompression = TextureImporterCompression.Uncompressed;
                import.npotScale = TextureImporterNPOTScale.None;
                TextureImporterSettings s = new TextureImporterSettings();
                import.ReadTextureSettings(s);
                s.spriteMeshType = SpriteMeshType.FullRect;
                import.SetTextureSettings(s);
                import.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void BuildOccurrenceBarPrefab()
        {
            GameObject go = new GameObject("PF_OccurrenceBar", typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            // Over the scenery's sky, right of the rail and the window buttons.
            Place(rt, Vector2.zero, Vector2.zero, Vector2.zero, P(RailWidth + 3f, Mathf.Round(StripHeight / U) - 24f), P(60f, 19f));
            UnityEngine.UI.HorizontalLayoutGroup row = go.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            row.spacing = P(2f);
            row.childAlignment = TextAnchor.LowerLeft;
            row.childControlWidth = row.childControlHeight = false;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            UnityEngine.UI.ContentSizeFitter fit = go.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            fit.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            UiButton decide = MakeButton("DecideButton", rt, "Decide!", big: true);
            ((RectTransform)decide.transform).sizeDelta = P(52f, 19f);
            decide.gameObject.AddComponent<UiTooltipTarget>().Text = "Something came up and waits for your decision. Take your time.";

            Vector2 topLeft = new Vector2(0f, 1f);
            Image plate = MakeImage("Chip", rt, theme.row, true, raycast: true);
            plate.rectTransform.sizeDelta = P(38f, 19f);
            Image icon = MakeImage("Icon", plate.rectTransform, theme.iconQuests, false);
            Place(icon.rectTransform, topLeft, topLeft, new Vector2(0.5f, 0.5f), P(10f, -9.5f), P(17f, 17f));
            icon.preserveAspect = true;
            Text time = MakeText("Time", plate.rectTransform, "25m", Normal, theme.textMain, TextAnchor.UpperLeft, face: Face.Head);
            Place(time.rectTransform, topLeft, topLeft, topLeft, P(20f, -5.5f), P(29f, Line));
            time.OneLine(cut: false);

            // Only under the mouse: the name over the time, and the bar beside it. The mask uncovers them as the chip grows.
            RectTransform details = MakeRect("Details", plate.rectTransform);
            Stretch(details, P(20f, 1f), P(-2f, -1f));
            details.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            Text name = MakeText("Name", details, "The event", Normal, theme.textMain, TextAnchor.UpperLeft, face: Face.Head);
            Place(name.rectTransform, topLeft, topLeft, topLeft, P(0f, -0.5f), P(100f, Line));
            name.OneLine(cut: false);
            UiBar left = MakeBar("Left", details, new[] { theme.barFill }, 0);
            Place((RectTransform)left.transform, topLeft, new Vector2(1f, 1f), topLeft, P(0f, -11.5f), P(-1f, 3f));
            details.gameObject.SetActive(false);
            OccurrenceChip chip = plate.gameObject.AddComponent<OccurrenceChip>();
            chip.Configure(icon, time, left, plate.gameObject.AddComponent<UiTooltipTarget>(), details, name, P(-5.5f), P(-9.5f), P(3f), U, TipGood, TipBad);

            go.AddComponent<OccurrenceBar>().Configure(decide, chip);
            SavePrefab<RectTransform>(go, OccurrenceBarPrefabPath);
        }
    }
}
