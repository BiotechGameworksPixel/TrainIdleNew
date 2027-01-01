using System.Collections.Generic;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GridLayoutGroup = UnityEngine.UI.GridLayoutGroup;
using Image = UnityEngine.UI.Image;
using ScrollRect = UnityEngine.UI.ScrollRect;
using Text = TMPro.TextMeshProUGUI;

namespace TrainIdle.EditorTools
{
    /// <summary>The Shop's tabs and cards.</summary>
    public static partial class WidgetHudBuilder
    {
        public const string ShopCardPrefabPath = WidgetPrefabDir + "/PF_ShopCard.prefab";

        /// <summary>Two rows of three cards; more of them go on to the right. The same height on every tab.</summary>
        private static Vector2 ShopPanelSize => new Vector2(458f, 250f);
        private const float ShopCardWidth = 141f, ShopCardHeight = 93f, ShopCardGap = 4f;
        private const float ShopNoteTop = 45f, ShopNoteHeight = 25f; // two lines, between the picture and the buttons
        private const float ShopTabWidth = 72f;

        /// <summary>One card: name, picture on a plate with the stats beside it, note, buy button (and Swap on its left).</summary>
        private static ShopCard BuildShopCardPrefab()
        {
            const float side = 4f, plateWidth = 48f, plateHeight = 30f, buttonHeight = 19f, otherWidth = 45f;
            Vector2 topLeft = new Vector2(0f, 1f), topRight = new Vector2(1f, 1f), middle = new Vector2(0.5f, 0.5f);
            GameObject go = new GameObject("PF_ShopCard", typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.sizeDelta = P(ShopCardWidth, ShopCardHeight);
            Image frame = go.AddComponent<Image>();
            Dress(frame, theme.row, true);
            frame.raycastTarget = true; // for the tooltip and the mouse wheel

            // Picture and texts: this part fades on a card you can't buy, the buttons don't.
            RectTransform content = MakeRect("Content", rt);
            Stretch(content, Vector2.zero, Vector2.zero);
            CanvasGroup group = content.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;

            Text title = MakeText("Title", content, "Model", Normal, theme.textMain, TextAnchor.UpperLeft, face: Face.Head);
            Place(title.rectTransform, topLeft, topRight, topLeft, P(side + 1f, -3f), P(-2f * (side + 1f), Line));
            title.OneLine(cut: true);

            Image plate = MakeImage("IconPlate", content, theme.iconPlate, true);
            Place(plate.rectTransform, topLeft, topLeft, topLeft, P(side, -12f), P(plateWidth, plateHeight));
            Image icon = MakeImage("Icon", plate.rectTransform, theme.iconShop, false);
            Place(icon.rectTransform, middle, middle, middle, Vector2.zero, P(18f, 18f));
            icon.preserveAspect = true;

            Text stats = MakeText("Stats", content, "Speed 5\n4 wagons", Normal, theme.textMuted, TextAnchor.MiddleLeft);
            Place(stats.rectTransform, topLeft, topRight, topLeft, P(side + plateWidth + 4f, -12f), P(-(2f * side + plateWidth + 4f), plateHeight));
            stats.OneLine(cut: false);

            Text note = MakeText("Note", content, "+$120/min", Normal, theme.textAccent, TextAnchor.UpperLeft);
            Place(note.rectTransform, topLeft, topRight, topLeft, P(side + 1f, -ShopNoteTop), P(-2f * (side + 1f), ShopNoteHeight));
            note.Wrapped(cut: true);

            UiButton other = MakeButton("OtherButton", rt, "Swap", big: true);
            Place((RectTransform)other.transform, Vector2.zero, Vector2.zero, Vector2.zero, P(3f, 3f), P(otherWidth, buttonHeight));
            UiButton buy = MakeButton("BuyButton", rt, "$1.2K", big: true);
            SetSprite((RectTransform)buy.transform, theme.buttonBuy.normal, true);
            SwapSprites(buy.Button, buy.GetComponent<Image>(), theme.buttonBuy);
            RectTransform b = (RectTransform)buy.transform;
            b.anchorMin = Vector2.zero;
            b.anchorMax = new Vector2(1f, 0f);
            b.pivot = new Vector2(1f, 0f);
            b.offsetMin = P(3f, 3f);
            b.offsetMax = P(-3f, 3f + buttonHeight);
            other.gameObject.SetActive(false);

            ShopCard card = go.AddComponent<ShopCard>();
            // Two screen pixels per pixel of the picture where the kit has three: the same as the texts.
            card.Configure(frame, icon, title, stats, note, buy, other, go.AddComponent<UiTooltipTarget>(), group,
                P(plateWidth - 4f, plateHeight - 4f), P(2f / 3f), P(otherWidth + 2f));
            AddTier(card, stats, note);
            return SavePrefab<ShopCard>(go, ShopCardPrefabPath);
        }

        /// <summary>The tier over the stats in the face of the headings, and the greenish plate behind what the thing can do.</summary>
        private static void AddTier(ShopCard card, Text stats, Text note)
        {
            RectTransform s = stats.rectTransform;
            Transform old = s.parent.Find("Tier");
            Text tier = old != null ? old.GetComponent<Text>() : MakeText("Tier", s.parent, "Tier 1", Normal, theme.tierText[1], TextAnchor.UpperLeft, face: Face.Head);
            if (old == null)
            {
                // The tier takes the top line of the room beside the picture, the stats the rest.
                float line = P(Mathf.Ceil(Line));
                RectTransform t = tier.rectTransform;
                t.anchorMin = s.anchorMin; t.anchorMax = s.anchorMax; t.pivot = s.pivot;
                t.anchoredPosition = s.anchoredPosition;
                t.sizeDelta = new Vector2(s.sizeDelta.x, line);
                t.SetSiblingIndex(s.GetSiblingIndex() + 1);
                tier.OneLine(cut: false);
                s.anchoredPosition -= new Vector2(0f, line);
                s.sizeDelta -= new Vector2(0f, line);
                stats.alignment = UiText.Align(TextAnchor.UpperLeft);
                stats.text = "Speed 5\n4 wagons";
            }
            UiStat[] looks = theme.StatLooks;
            PlatesBehind(stats, looks, theme.statGroupOwn);
            StatPlates rest = PlatesBehind(note, looks, theme.statGroup), own = PlatesBehind(note, looks, theme.statGroupOwn, "NoteOwnPlates");
            card.ConfigureTier(tier, (Color[])theme.tierText.Clone(), own, rest);
            EditorUtility.SetDirty(card);
        }

        /// <summary>Gives the existing card its tier and plates, and after a change in the theme their new colours. Hand edits stay.</summary>
        public static string UpdateShopCard()
        {
            theme = EnsureTheme();
            string log = "no card";
            EditPrefab(ShopCardPrefabPath, root =>
            {
                ShopCard card = root.GetComponent<ShopCard>();
                SerializedObject so = new SerializedObject(card);
                Text Of(string field) => (Text)so.FindProperty(field).objectReferenceValue;
                AddTier(card, Of("stats"), Of("note"));
                log = "card";
                return true;
            });
            AssetDatabase.SaveAssets();
            return log;
        }

        /// <summary>Tabs on the window, and the left column's list as a grid of cards over the whole width.</summary>
        private static bool AddShopTabs(RectTransform window, ShopPanel panel, PanelColumn column, ShopCard card)
        {
            if (column == null || card == null || panel.HasTabs) return false;
            UiButton[] tabs = AddWindowTabs(window, ShopTabWidth, "Locomotives", "Passenger", "Cargo", "Special");

            ScrollRect scroll = column.GetComponentInChildren<ScrollRect>(true);
            RectTransform content = scroll.content;
            Object.DestroyImmediate(content.GetComponent<UnityEngine.UI.VerticalLayoutGroup>());
            GridLayoutGroup grid = content.gameObject.AddComponent<GridLayoutGroup>();
            panel.ConfigureCards(tabs, scroll, content, card);
            LayShopRows(window, column);
            return true;
        }

        /// <summary>Two rows of cards that fill up from top to bottom and go on to the right, and the line about the train at the end of the tabs.</summary>
        private static bool LayShopRows(RectTransform window, PanelColumn column)
        {
            ScrollRect scroll = column != null ? column.GetComponentInChildren<ScrollRect>(true) : null;
            if (scroll == null || !scroll.content.TryGetComponent(out GridLayoutGroup grid)) return false;
            grid.cellSize = P(ShopCardWidth, ShopCardHeight);
            grid.spacing = P(ShopCardGap, ShopCardGap);
            grid.startAxis = GridLayoutGroup.Axis.Vertical;
            grid.constraint = GridLayoutGroup.Constraint.FixedRowCount;
            grid.constraintCount = 2;

            RectTransform content = scroll.content, list = (RectTransform)scroll.transform;
            Vector2 corner = new Vector2(0f, 1f);
            content.anchorMin = content.anchorMax = content.pivot = corner;
            content.anchoredPosition = Vector2.zero;
            UnityEngine.UI.ContentSizeFitter fit = content.GetComponent<UnityEngine.UI.ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            scroll.horizontal = true;
            scroll.vertical = false;
            // A notch of the wheel (6, see the scene's input module) is one column. Negative: down goes to the right.
            scroll.scrollSensitivity = -P((ShopCardWidth + ShopCardGap) / 6f);
            if (list.Find("Scrollbar") is Transform upright) Object.DestroyImmediate(upright.gameObject);
            Stretch(scroll.viewport, P(0f, GutterBelow), Vector2.zero);
            if (list.Find("ScrollbarBottom") == null) MakeScrollbar(list, scroll, true, 0f);
            if (list.Find("EmptyHint") is RectTransform hint) Stretch(hint, P(0f, 3f), P(0f, -2f));

            // Beside the tabs, so the cards have the whole window under them.
            if (window.Find("Tabs") is RectTransform tabs)
            {
                float width = 4f * (ShopTabWidth + 2f) - 2f;
                tabs.sizeDelta = P(width, TabHeight);
                foreach (Transform tab in tabs)
                    if (tab.TryGetComponent(out UnityEngine.UI.LayoutElement room)) room.preferredWidth = P(ShopTabWidth);
                if (column.transform.Find("Header") is RectTransform header)
                {
                    if (!header.TryGetComponent(out UnityEngine.UI.LayoutElement free)) free = header.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                    free.ignoreLayout = true;
                    Vector2 right = new Vector2(1f, 1f);
                    Place(header, right, right, new Vector2(1f, 0f), P(-1f, 3f), P(ShopPanelSize.x - BodyRight - TabsLeft - width - 8f, TabHeight));
                    header.GetComponent<Text>().alignment = UiText.Align(TextAnchor.MiddleRight);
                }
            }
            return true;
        }

        /// <summary>Gives the existing Shop its two rows and its lower cards. Everything else in the two prefabs stays. Returns what it changed.</summary>
        public static string PutShopInTwoRows()
        {
            theme = EnsureTheme();
            string log = "";
            EditPrefab(ShopCardPrefabPath, root =>
            {
                ((RectTransform)root.transform).sizeDelta = P(ShopCardWidth, ShopCardHeight);
                foreach (string name in new[] { "Note", "NotePlates", "NoteOwnPlates" })
                {
                    if (!(root.transform.Find($"Content/{name}") is RectTransform note)) continue;
                    note.anchoredPosition = new Vector2(note.anchoredPosition.x, -P(ShopNoteTop));
                    note.sizeDelta = new Vector2(note.sizeDelta.x, P(ShopNoteHeight));
                }
                log += "card; ";
                return true;
            });
            EditPrefab(PanelPrefabPath("Shop"), root =>
            {
                RectTransform window = (RectTransform)root.transform;
                Transform left = window.Find("Body/LeftColumn");
                if (left == null || !LayShopRows(window, left.GetComponent<PanelColumn>())) return false;
                foreach (PanelSpec spec in Panels) if (spec.Name == "Shop") SizeWindow(window, spec);
                log += "window; ";
                return true;
            });
            AssetDatabase.SaveAssets();
            return log;
        }

        /// <summary>
        /// Gives the existing Shop window its tabs and cards without rebuilding it, and the window in the open scene its new
        /// size. Returns what it changed.
        /// </summary>
        public static string UpdateShopPanel()
        {
            theme = EnsureTheme();
            string log = "nothing to do; ";
            ShopCard card = AssetDatabase.LoadAssetAtPath<ShopCard>(ShopCardPrefabPath);
            if (card == null) card = BuildShopCardPrefab();
            EditPrefab(PanelPrefabPath("Shop"), root =>
            {
                ShopPanel panel = root.GetComponent<ShopPanel>();
                RectTransform window = (RectTransform)root.transform;
                Transform left = window.Find("Body/LeftColumn"), right = window.Find("Body/RightColumn");
                if (panel == null || left == null || !AddShopTabs(window, panel, left.GetComponent<PanelColumn>(), card)) return false;
                if (right != null) Object.DestroyImmediate(right.gameObject);
                window.sizeDelta = P(ShopPanelSize.x, ShopPanelSize.y);

                SerializedObject so = new SerializedObject(panel);
                so.FindProperty("right").objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();
                ApplyFont(root);
                log = "tabs and cards; ";
                return true;
            });

            Canvas canvas = FindWidgetCanvas();
            ShopPanel shown = canvas != null ? canvas.GetComponentInChildren<ShopPanel>(true) : null;
            Vector2 size = P(ShopPanelSize.x, ShopPanelSize.y);
            if (shown != null && shown.Rect.sizeDelta != size)
            {
                shown.Rect.sizeDelta = size;
                PrefabUtility.RecordPrefabInstancePropertyModifications(shown.Rect);
                EditorSceneManager.MarkSceneDirty(shown.gameObject.scene);
                log += "size in the scene";
            }
            AssetDatabase.SaveAssets();
            return log;
        }
    }
}
