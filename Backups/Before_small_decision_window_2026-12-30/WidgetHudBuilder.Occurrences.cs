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
        private static readonly Vector2 OccurrencePanelSize = new Vector2(330f, 142f);
        private const float AnswerGap = 6f, StoryHeight = 27f;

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

        private static void BuildOccurrencePanelPrefab()
        {
            RectTransform rt = MakeWindow($"PF_Panel_{OccurrencePanelName}", "Your decision", theme.iconQuests, OccurrencePanelSize, false,
                out Text title, out Button close, out PanelDragHandle handle, out RectTransform body);
            // In the middle of the strip you can see, over the messages.
            Vector2 low = new Vector2(0.5f, 0f);
            Place(rt, low, low, low, new Vector2(P(Mathf.Round((RailWidth - ConsoleWidth) * 0.5f)), PanelBottom), P(OccurrencePanelSize.x, OccurrencePanelSize.y));

            Vector2 topLeft = new Vector2(0f, 1f), topRight = new Vector2(1f, 1f);
            Text story = MakeText("Story", body, "What happened.", Normal, theme.textMain, TextAnchor.UpperLeft);
            Place(story.rectTransform, topLeft, topRight, topLeft, Vector2.zero, P(0f, StoryHeight));
            story.Wrapped();

            RectTransform answers = MakeRect("Answers", body);
            Stretch(answers, Vector2.zero, P(0f, -StoryHeight));
            UnityEngine.UI.HorizontalLayoutGroup row = answers.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            row.spacing = P(AnswerGap);
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = true;
            OccurrenceChoiceCard[] cards = { MakeAnswer("Answer_0", answers), MakeAnswer("Answer_1", answers) };

            OccurrencePanel panel = rt.gameObject.AddComponent<OccurrencePanel>();
            panel.ConfigureOccurrence(rt.Find("Icon").GetComponent<Image>(), story, cards);
            FinishPanel(rt, panel, title, close, null, null, handle);
            title.rectTransform.sizeDelta = P(255f, 12f);
            SavePrefab<RectTransform>(rt.gameObject, PanelPrefabPath(OccurrencePanelName));
        }

        private static OccurrenceChoiceCard MakeAnswer(string name, Transform parent)
        {
            Vector2 topLeft = new Vector2(0f, 1f), topRight = new Vector2(1f, 1f);
            Image frame = MakeImage(name, parent, theme.row, true, raycast: true);
            UnityEngine.UI.LayoutElement le = frame.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            le.minWidth = le.preferredWidth = P(100f);
            le.flexibleWidth = 1f;

            Text title = MakeText("Title", frame.rectTransform, "An answer", Normal, theme.textMain, TextAnchor.UpperLeft, face: Face.Head);
            Place(title.rectTransform, topLeft, topRight, topLeft, P(5f, -4f), P(-10f, Line));
            title.OneLine(cut: true);
            Text effects = MakeText("Effects", frame.rectTransform, "+10% Fares\n-10% Freight pay", Normal, theme.textMain, TextAnchor.UpperLeft);
            Stretch(effects.rectTransform, P(5f, 24f), P(-5f, -14f));
            effects.Wrapped();
            effects.richText = true;

            UiButton pick = MakeButton("ChooseButton", frame.rectTransform, "Choose", big: true);
            Vector2 low = new Vector2(1f, 0f);
            Place((RectTransform)pick.transform, low, low, low, P(-3f, 3f), P(82f, 19f));
            Text time = MakeText("Duration", frame.rectTransform, "For 30m", Normal, theme.textMuted, TextAnchor.MiddleLeft);
            Place(time.rectTransform, Vector2.zero, Vector2.zero, Vector2.zero, P(5f, 3f), P(56f, 19f));
            time.OneLine(cut: false);

            OccurrenceChoiceCard card = frame.gameObject.AddComponent<OccurrenceChoiceCard>();
            card.Configure(title, effects, time, pick);
            return card;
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
            plate.rectTransform.sizeDelta = P(50f, 19f);
            Image icon = MakeImage("Icon", plate.rectTransform, theme.iconQuests, false);
            Place(icon.rectTransform, topLeft, topLeft, new Vector2(0.5f, 0.5f), P(10f, -9.5f), P(17f, 17f));
            icon.preserveAspect = true;
            Text time = MakeText("Time", plate.rectTransform, "25m", Normal, theme.textMain, TextAnchor.UpperLeft, face: Face.Head);
            Place(time.rectTransform, topLeft, topLeft, topLeft, P(20f, -3f), P(29f, Line));
            time.OneLine(cut: false);
            UiBar left = MakeBar("Left", plate.rectTransform, new[] { theme.barFill }, 0);
            Place((RectTransform)left.transform, topLeft, topLeft, topLeft, P(20f, -13f), P(26f, 3f));
            OccurrenceChip chip = plate.gameObject.AddComponent<OccurrenceChip>();
            chip.Configure(icon, time, left, plate.gameObject.AddComponent<UiTooltipTarget>());

            go.AddComponent<OccurrenceBar>().Configure(decide, chip);
            SavePrefab<RectTransform>(go, OccurrenceBarPrefabPath);
        }
    }
}
