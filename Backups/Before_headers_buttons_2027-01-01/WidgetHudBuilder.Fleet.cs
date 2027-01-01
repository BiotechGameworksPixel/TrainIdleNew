using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Image = UnityEngine.UI.Image;
using ScrollRect = UnityEngine.UI.ScrollRect;
using Text = TMPro.TextMeshProUGUI;

namespace TrainIdle.EditorTools
{
    /// <summary>The Fleet manager's cards for the parts of a train, and the Profile's tabs.</summary>
    public static partial class WidgetHudBuilder
    {
        public const string PartCardPrefabPath = WidgetPrefabDir + "/PF_TrainPartCard.prefab";

        /// <summary>One part of a train: picture on a plate, name, level in the top right corner, text beside it, and under them Sell, Tech and Up.</summary>
        private static TrainPartCard BuildPartCardPrefab()
        {
            const float side = 4f, plateWidth = 34f, plateHeight = 26f, textLeft = side + plateWidth + 4f, buttonHeight = 14f;
            Vector2 topLeft = new Vector2(0f, 1f), topRight = new Vector2(1f, 1f), middle = new Vector2(0.5f, 0.5f), lowRight = new Vector2(1f, 0f);
            GameObject go = new GameObject("PF_TrainPartCard", typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.sizeDelta = P(218f, 60f);
            Image frame = go.AddComponent<Image>();
            Dress(frame, theme.row, true);
            frame.raycastTarget = true; // for the mouse wheel

            Image plate = MakeImage("IconPlate", rt, theme.iconPlate, true);
            Place(plate.rectTransform, topLeft, topLeft, topLeft, P(side, -4f), P(plateWidth, plateHeight));
            Image icon = MakeImage("Icon", plate.rectTransform, theme.iconLines, false);
            Place(icon.rectTransform, middle, middle, middle, Vector2.zero, P(18f, 18f));
            icon.preserveAspect = true;

            Text title = MakeText("Title", rt, "Model", Normal, theme.textMain, TextAnchor.UpperLeft, face: Face.Head);
            Place(title.rectTransform, topLeft, topRight, topLeft, P(textLeft, -3f), P(-(textLeft + side), Line));
            title.OneLine(cut: true);

            Text text = MakeText("Text", rt, "Tier 0 passenger wagon · 18 seats\nNext level: +$47/min", Normal, theme.textMuted, TextAnchor.UpperLeft);
            Place(text.rectTransform, topLeft, topRight, topLeft, P(textLeft, -(3f + Mathf.Ceil(Line))), P(-(textLeft + side), Line));
            text.Wrapped();
            text.richText = true; // green and red parts

            UiButton Button(string name, string label, float x, UiStates look)
            {
                UiButton b = MakeButton(name, rt, label, big: false);
                Place((RectTransform)b.transform, lowRight, lowRight, lowRight, P(-x, 3f), P(36f, buttonHeight));
                SetSprite(b.transform, look.normal, true);
                SwapSprites(b.Button, b.GetComponent<Image>(), look);
                return b;
            }
            UiButton up = Button("UpButton", "Up $1", 3f, theme.buttonBuy);
            UiButton tech = Button("TechButton", "Tech", 41f, theme.buttonOpen);
            AddWrench(tech);
            UiButton sell = Button("SellButton", "Sell", 79f, theme.buttonDanger);

            TrainPartCard card = go.AddComponent<TrainPartCard>();
            card.Configure(icon, title, text, up, tech, sell, U, P(plateWidth - 4f, plateHeight - 4f), P(2f / 3f),
                P(3f + buttonHeight + 3f), P(4f + plateHeight), P(32f));
            card.ConfigureTooltip(go.AddComponent<UiTooltipTarget>());
            AddPartLevel(card, title);
            return SavePrefab<TrainPartCard>(go, PartCardPrefabPath);
        }

        /// <summary>The level in the card's top right corner, on the line of the name. The name gives it room.</summary>
        private static void AddPartLevel(TrainPartCard card, Text title)
        {
            const float room = 38f; // "Lv.10/10" and a gap
            RectTransform name = title.rectTransform;
            if (card.transform.Find("Level") is Transform old)
            {
                card.ConfigureLevel(old.GetComponent<Text>(), InkMaterial(Ink.Outline, Face.Head));
                EditorUtility.SetDirty(card);
                return;
            }
            Text level = MakeText("Level", card.transform, "Lv.1/6", Normal, theme.textMain, TextAnchor.UpperRight, face: Face.Head);
            Vector2 corner = new Vector2(1f, 1f);
            Place(level.rectTransform, corner, corner, corner, new Vector2(-P(5f), name.anchoredPosition.y), new Vector2(P(room), name.sizeDelta.y));
            level.transform.SetSiblingIndex(name.GetSiblingIndex() + 1);
            level.OneLine(cut: false);
            name.sizeDelta -= new Vector2(P(room), 0f);
            title.text = "Model";
            card.ConfigureLevel(level, InkMaterial(Ink.Outline, Face.Head));
            EditorUtility.SetDirty(card);
        }

        /// <summary>Gives the existing card its level text. Hand edits stay.</summary>
        public static string UpdatePartCard()
        {
            theme = EnsureTheme();
            EditPrefab(PartCardPrefabPath, root =>
            {
                TrainPartCard card = root.GetComponent<TrainPartCard>();
                AddPartLevel(card, (Text)new SerializedObject(card).FindProperty("title").objectReferenceValue);
                return true;
            });
            AssetDatabase.SaveAssets();
            return "part card";
        }

        /// <summary>The wrench instead of the word "Tech".</summary>
        private static void AddWrench(UiButton tech)
        {
            Sprite sign = theme.signWrench;
            Image wrench = tech.Label.transform.Find("Wrench")?.GetComponent<Image>();
            if (wrench == null) wrench = MakeImage("Wrench", tech.Label.rectTransform, sign, false);
            Vector2 middle = new Vector2(0.5f, 0.5f);
            Place(wrench.rectTransform, middle, middle, middle, Vector2.zero, P(sign.rect.width, sign.rect.height));
            tech.Label.text = "";
            tech.ConfigurePicture(wrench);
            if (!tech.TryGetComponent(out UiTooltipTarget tip)) tip = tech.gameObject.AddComponent<UiTooltipTarget>();
            tip.Text = "Upgrades in the Tech Tree";
            tip.Wait = 0.3f;
            EditorUtility.SetDirty(tech);
        }

        private const string FleetRowPrefabPath = WidgetPrefabDir + "/PF_FleetRow.prefab";

        /// <summary>PF_FleetRow: a variant of the list row without a box, so its texts stand on the window. Its button has a tooltip of its own.</summary>
        private static UiListRow FleetRowPrefab()
        {
            UiListRow existing = AssetDatabase.LoadAssetAtPath<UiListRow>(FleetRowPrefabPath);
            if (existing != null) return existing; // may hold hand edits
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RowPrefabPath));
            try
            {
                UiListRow made = go.GetComponent<UiListRow>();
                SerializedObject row = new SerializedObject(made);
                Image frame = (Image)row.FindProperty("frame").objectReferenceValue;
                frame.sprite = null;
                frame.color = Color.clear; // still there for the mouse: tooltips and the wheel
                row.FindProperty("frame").objectReferenceValue = null; // so the code doesn't paint it
                row.FindProperty("normalFrame").objectReferenceValue = null;
                row.FindProperty("highlightFrame").objectReferenceValue = null;
                row.FindProperty("plainLeft").floatValue = 0f; // in line with the text above
                row.FindProperty("alertColour").colorValue = theme.statBad.text;
                row.ApplyModifiedPropertiesWithoutUndo();
                UiTooltipTarget tip = go.transform.Find("ButtonA").gameObject.AddComponent<UiTooltipTarget>();
                tip.Wait = 0.3f;
                made.ConfigureButtonTip(tip);
                return PrefabUtility.SaveAsPrefabAsset(go, FleetRowPrefabPath).GetComponent<UiListRow>();
            }
            finally { Object.DestroyImmediate(go); }
        }

        private const string FleetBottomName = "Bottom";
        private const float FleetBottomHeight = 14f;

        /// <summary>Under both columns: Retire in the middle, Shop and Tech Tree at the right end.</summary>
        private static bool AddFleetBottom(FleetPanel panel)
        {
            if (panel == null || panel.HasBottom) return false;
            RectTransform bar = MakeRect(FleetBottomName, panel.transform);
            bar.anchorMin = Vector2.zero;
            bar.anchorMax = new Vector2(1f, 0f);
            bar.pivot = new Vector2(0.5f, 0f);
            bar.offsetMin = P(BodyLeft, BodyBottom);
            bar.offsetMax = P(-BodyRight, BodyBottom + FleetBottomHeight);
            bar.SetSiblingIndex(panel.transform.Find("Body").GetSiblingIndex() + 1);

            UiButton Make(string name, string label, Vector2 anchor, float x, float width, UiStates look)
            {
                UiButton b = MakeButton(name, bar, label, big: false);
                Place((RectTransform)b.transform, anchor, anchor, anchor, P(x, 0f), P(width, FleetBottomHeight));
                SetSprite(b.transform, look.normal, true);
                SwapSprites(b.Button, b.GetComponent<Image>(), look);
                return b;
            }
            Vector2 right = new Vector2(1f, 0f), middle = new Vector2(0.5f, 0f);
            // The middle of the window, not of the bar: the board's left edge is wider.
            UiButton retire = Make("RetireButton", "Retire", middle, (BodyRight - BodyLeft) * 0.5f, 74f, theme.buttonDanger);
            UiButton tree = Make("TechTreeButton", "Tech Tree", right, 0f, 58f, theme.buttonOpen);
            UiButton shop = Make("ShopButton", "Shop", right, -61f, 38f, theme.buttonOpen);
            panel.ConfigureBottom(retire, retire.gameObject.AddComponent<UiTooltipTarget>(), shop, tree);
            return true;
        }

        private static void DropFooter(Transform column)
        {
            SerializedObject so = new SerializedObject(column.GetComponent<PanelColumn>());
            SerializedProperty root = so.FindProperty("footerRoot");
            if (root.objectReferenceValue != null) Object.DestroyImmediate(root.objectReferenceValue);
            root.objectReferenceValue = null;
            so.FindProperty("footerButtons").arraySize = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Takes the boxes off the left side, puts the buttons at the bottom and the wrench on the cards. Hand edits stay.</summary>
        public static string SimplifyFleetManager()
        {
            theme = EnsureTheme();
            if (theme.signWrench == null) return "wrench missing";
            EditPrefab(PartCardPrefabPath, root => { AddWrench(root.GetComponent<TrainPartCard>().TechButton); return true; });
            UiListRow row = FleetRowPrefab();
            string log = "wrench; ";
            EditPrefab(PanelPrefabPath("Fleet"), root =>
            {
                FleetPanel panel = root.GetComponent<FleetPanel>();
                if (!AddFleetBottom(panel)) return false;
                RectTransform body = (RectTransform)root.transform.Find("Body");
                DropFooter(body.Find("LeftColumn"));
                DropFooter(body.Find("RightColumn"));
                UseRows((RectTransform)body.Find("LeftColumn"), row);
                body.offsetMin = P(BodyLeft, BodyBottom + FleetBottomHeight + 4f);
                log += "window; ";
                return true;
            });
            AssetDatabase.SaveAssets();
            return log;
        }

        /// <summary>The pencil at the end of the line's name and the field that lies over the name while the player types.</summary>
        private static bool AddLineName(FleetPanel panel, PanelColumn column)
        {
            if (panel == null || column == null || panel.LineName != null || !(column.transform.Find("Header") is RectTransform header)) return false;
            const float buttonWidth = 21f;
            Vector2 right = new Vector2(1f, 0.5f);

            UiButton button = MakeButton("RenameButton", header, "", big: false);
            Place((RectTransform)button.transform, right, right, right, Vector2.zero, P(buttonWidth, 14f));
            SetSprite(button.transform, theme.buttonView.normal, true);
            SwapSprites(button.Button, button.GetComponent<Image>(), theme.buttonView);
            AddViewSign(button, theme.signEdit);
            button.Label.transform.Find("ViewSign").gameObject.SetActive(true);
            Text name = header.GetComponent<Text>();
            name.margin = new Vector4(0f, 0f, P(buttonWidth + 2f), 0f); // the name stops before the pencil

            Image plate = MakeImage("NameField", header, theme.nameField, true, raycast: true);
            Stretch(plate.rectTransform, P(-3f, -2f), P(0f, 2f));
            RectTransform view = MakeRect("Viewport", plate.rectTransform);
            Stretch(view, P(3f, 1f), P(-3f, -1f));
            view.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            Text typed = MakeText("Text", view, "", Normal, theme.textMain, TextAnchor.MiddleLeft, face: Face.Head);
            Stretch(typed.rectTransform, Vector2.zero, Vector2.zero);
            typed.OneLine(cut: false);
            typed.richText = false;

            TMPro.TMP_InputField field = plate.gameObject.AddComponent<TMPro.TMP_InputField>();
            field.textViewport = view;
            field.textComponent = typed;
            field.fontAsset = typed.font;
            field.pointSize = typed.fontSize;
            field.lineType = TMPro.TMP_InputField.LineType.SingleLine;
            field.characterLimit = TrainIdle.Game.FleetManager.LineNameLength;
            field.richText = false;
            field.onFocusSelectAll = true;
            field.restoreOriginalTextOnEscape = true;
            field.customCaretColor = true;
            field.caretColor = theme.textMain;
            field.caretWidth = 2;
            field.selectionColor = new Color(0.376f, 0.486f, 0.722f, 0.45f);
            field.transition = UnityEngine.UI.Selectable.Transition.None;
            field.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            plate.gameObject.SetActive(false);

            LineNameField names = header.gameObject.AddComponent<LineNameField>();
            names.Configure(button, field);
            panel.ConfigureLineName(names);
            return true;
        }

        /// <summary>Gives the existing Fleet manager the pencil for the line's name. Hand edits stay.</summary>
        public static string UpdateLineName()
        {
            theme = EnsureTheme();
            if (theme.signEdit == null || theme.nameField == null) return "sprites missing";
            string log = "nothing to do";
            EditPrefab(PanelPrefabPath("Fleet"), root =>
            {
                FleetPanel panel = root.GetComponent<FleetPanel>();
                if (!AddLineName(panel, root.transform.Find("Body/LeftColumn").GetComponent<PanelColumn>())) return false;
                log = "done";
                return true;
            });
            AssetDatabase.SaveAssets();
            return log;
        }

        private static bool AddParts(FleetPanel panel, PanelColumn column, TrainPartCard card)
        {
            ScrollRect scroll = column != null ? column.GetComponentInChildren<ScrollRect>(true) : null;
            if (scroll == null || card == null) return false;
            panel.ConfigureParts(card, scroll.content);
            return true;
        }

        /// <summary>Three tabs, one column each: the lines on the left column, the Manager on a new one, the region on the right one.</summary>
        private static bool AddProfileTabs(RectTransform window, ProfilePanel panel, UiListRow rowPrefab)
        {
            Transform body = window.Find("Body");
            if (body == null || rowPrefab == null || panel.HasTabs) return false;
            UiButton[] tabs = AddWindowTabs(window, 66f, "Lines", "Manager", "Region");
            PanelColumn manager = MakeColumn("ManagerColumn", body, new ColumnSpec(BarKind.None, 0), rowPrefab);
            manager.gameObject.SetActive(false);
            if (body.Find("RightColumn") is Transform region) region.gameObject.SetActive(false); // the first tab is the open one
            panel.ConfigureTabs(tabs, manager);
            return true;
        }

        /// <summary>Puts a new column in the place of an old one.</summary>
        private static PanelColumn ReplaceColumn(Transform body, string name, ColumnSpec spec, UiListRow rowPrefab)
        {
            Transform old = body.Find(name);
            int index = old != null ? old.GetSiblingIndex() : body.childCount;
            if (old != null) Object.DestroyImmediate(old.gameObject);
            PanelColumn made = MakeColumn(name, body, spec, rowPrefab);
            made.transform.SetSiblingIndex(index);
            return made;
        }

        private static PanelSpec SpecOf(string name) => System.Array.Find(Panels, p => p.Name == name);

        /// <summary>
        /// Turns the existing Train lines window into the Fleet manager, gives the Profile its tabs, and takes the Train window
        /// out of the scene and the project. Frames, titles and places of the windows stay. Returns what it changed.
        /// </summary>
        public static string UpdateFleetManager()
        {
            theme = EnsureTheme();
            string log = "";
            UiListRow row = AssetDatabase.LoadAssetAtPath<UiListRow>(RowPrefabPath);
            TrainPartCard card = AssetDatabase.LoadAssetAtPath<TrainPartCard>(PartCardPrefabPath);
            if (card == null) { card = BuildPartCardPrefab(); log += "card; "; }

            EditPrefab(PanelPrefabPath("Fleet"), root =>
            {
                FleetPanel panel = root.GetComponent<FleetPanel>();
                Transform body = root.transform.Find("Body");
                if (panel == null || body == null || panel.HasParts) return false;
                PanelSpec spec = SpecOf("Fleet");
                PanelColumn left = ReplaceColumn(body, "LeftColumn", spec.Left, row), right = ReplaceColumn(body, "RightColumn", spec.Right, row);
                SetColumns(panel, left, right);
                AddParts(panel, right, card);
                panel.TitleText.text = panel.Title;
                SizeWindow((RectTransform)root.transform, spec);
                ApplyFont(root);
                log += "Fleet manager; ";
                return true;
            });

            EditPrefab(PanelPrefabPath("Profile"), root =>
            {
                ProfilePanel panel = root.GetComponent<ProfilePanel>();
                Transform body = root.transform.Find("Body");
                if (panel == null || body == null || panel.HasTabs) return false;
                PanelSpec spec = SpecOf("Profile");
                PanelColumn left = ReplaceColumn(body, "LeftColumn", spec.Left, row);
                SetColumns(panel, left, body.Find("RightColumn").GetComponent<PanelColumn>());
                AddProfileTabs((RectTransform)root.transform, panel, row);
                SizeWindow((RectTransform)root.transform, spec);
                ApplyFont(root);
                log += "Profile; ";
                return true;
            });

            Canvas canvas = FindWidgetCanvas();
            WidgetHudController hud = canvas != null ? canvas.GetComponentInChildren<WidgetHudController>(true) : null;
            if (hud != null)
            {
                Transform train = hud.transform.Find("Panels/Panel_Train");
                SerializedObject so = new SerializedObject(hud);
                SerializedProperty list = so.FindProperty("panels");
                for (int i = list.arraySize - 1; i >= 0; i--)
                {
                    Object p = list.GetArrayElementAtIndex(i).objectReferenceValue;
                    if (p != null && (train == null || ((Component)p).transform != train)) continue;
                    list.GetArrayElementAtIndex(i).objectReferenceValue = null;
                    list.DeleteArrayElementAtIndex(i);
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                if (train != null) { Object.DestroyImmediate(train.gameObject); log += "Train window out of the scene; "; }
                foreach (string name in new[] { "Fleet", "Profile" })
                {
                    if (!(hud.transform.Find($"Panels/Panel_{name}") is RectTransform shown)) { log += $"{name} NOT in the scene; "; continue; }
                    shown.sizeDelta = P(SpecOf(name).Size.x, SpecOf(name).Size.y);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(shown);
                }
                EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
            }
            AssetDatabase.SaveAssets();
            return log;
        }

        private static void SetColumns(WidgetPanel panel, PanelColumn left, PanelColumn right)
        {
            SerializedObject so = new SerializedObject(panel);
            so.FindProperty("left").objectReferenceValue = left;
            so.FindProperty("right").objectReferenceValue = right;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
