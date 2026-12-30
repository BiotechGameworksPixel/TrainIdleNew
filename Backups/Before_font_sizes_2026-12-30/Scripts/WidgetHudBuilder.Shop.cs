using System.Collections.Generic;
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

        /// <summary>Four cards side by side, two rows of them in view.</summary>
        private static Vector2 ShopPanelSize => new Vector2(500f, 250f);
        private const float ShopCardWidth = 111f, ShopCardHeight = 95f, ShopCardGap = 4f;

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

            Text stats = MakeText("Stats", content, "Tier 1\nSpeed 5\n4 wagons", Normal, theme.textMuted, TextAnchor.MiddleLeft);
            Place(stats.rectTransform, topLeft, topRight, topLeft, P(side + plateWidth + 4f, -12f), P(-(2f * side + plateWidth + 4f), plateHeight));
            stats.OneLine(cut: false);

            Text note = MakeText("Note", content, "+$120/min", Normal, theme.textAccent, TextAnchor.UpperLeft);
            Place(note.rectTransform, topLeft, topRight, topLeft, P(side + 1f, -44f), P(-2f * (side + 1f), 4f * Line + 1f));
            note.Wrapped(cut: true);

            UiButton other = MakeButton("OtherButton", rt, "Swap", big: true);
            Place((RectTransform)other.transform, Vector2.zero, Vector2.zero, Vector2.zero, P(3f, 3f), P(otherWidth, buttonHeight));
            UiButton buy = MakeButton("BuyButton", rt, "$1.2K", big: true);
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
            return SavePrefab<ShopCard>(go, ShopCardPrefabPath);
        }

        /// <summary>Tabs on the window, and the left column's list as a grid of cards over the whole width.</summary>
        private static bool AddShopTabs(RectTransform window, ShopPanel panel, PanelColumn column, ShopCard card)
        {
            if (column == null || card == null || panel.HasTabs) return false;
            UiButton[] tabs = AddWindowTabs(window, 80f, "Locomotives", "Passenger", "Cargo", "Special");

            ScrollRect scroll = column.GetComponentInChildren<ScrollRect>(true);
            RectTransform content = scroll.content;
            Object.DestroyImmediate(content.GetComponent<UnityEngine.UI.VerticalLayoutGroup>());
            GridLayoutGroup grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = P(ShopCardWidth, ShopCardHeight);
            grid.spacing = P(ShopCardGap, ShopCardGap);
            grid.constraint = GridLayoutGroup.Constraint.Flexible;
            panel.ConfigureCards(tabs, scroll, content, card);
            return true;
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
                SerializedProperty hides = so.FindProperty("helpHides");
                hides.arraySize = 2;
                hides.GetArrayElementAtIndex(0).objectReferenceValue = window.Find("Body").gameObject;
                hides.GetArrayElementAtIndex(1).objectReferenceValue = window.Find("Tabs").gameObject;
                so.ApplyModifiedPropertiesWithoutUndo();
                ApplyFont(root);
                log = "tabs and cards; ";
                return true;
            });
            log += $"{AddMissingHelp(WidgetPanelId.Shop, "Shop")} help topics; ";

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
