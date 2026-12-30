using System.Collections.Generic;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using HorizontalLayoutGroup = UnityEngine.UI.HorizontalLayoutGroup;
using LayoutElement = UnityEngine.UI.LayoutElement;

namespace TrainIdle.EditorTools
{
    /// <summary>Window tabs that any panel can use, and the tabs of the Inventory.</summary>
    public static partial class WidgetHudBuilder
    {
        private static Vector2 InventoryPanelSize => new Vector2(400f, 224f);

        // ------------------------------------------------------------------ For every window

        /// <summary>
        /// A row of tabs under a window's title band, like the research window's, and the body moved down to make room. The panel
        /// shows the open one with <c>Set(..., open ? Accent : Secondary).SetChosen(open)</c>. The help page hides "Tabs" by itself
        /// when they are there before <see cref="AddHelp"/>.
        /// </summary>
        private static UiButton[] AddWindowTabs(RectTransform window, float tabWidth, params string[] labels)
        {
            RectTransform bar = MakeRect("Tabs", window);
            Vector2 corner = new Vector2(0f, 1f);
            Place(bar, corner, corner, corner, P(TabsLeft, -TabsTop), P(labels.Length * (tabWidth + 2f) - 2f, TabHeight));
            if (window.Find("Body") is RectTransform body)
            {
                bar.SetSiblingIndex(body.GetSiblingIndex());
                body.offsetMax = new Vector2(body.offsetMax.x, -P(TabsTop + TabHeight + 3f));
            }
            return FillButtonRow(bar, "Tab", tabWidth, labels);
        }

        /// <summary>A row of small buttons in a column, for filters and sorting.</summary>
        private static UiButton[] AddButtonRow(string name, Transform column, int siblingIndex, float buttonWidth, params string[] labels)
        {
            RectTransform row = MakeRect(name, column);
            row.SetSiblingIndex(siblingIndex);
            LayoutHeight(row.gameObject, P(14f));
            return FillButtonRow(row, "Button", buttonWidth, labels);
        }

        private static UiButton[] FillButtonRow(RectTransform row, string name, float width, string[] labels)
        {
            HorizontalLayoutGroup group = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.spacing = P(2f);
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = true;
            List<UiButton> made = new List<UiButton>();
            for (int i = 0; i < labels.Length; i++)
            {
                UiButton b = MakeButton($"{name}_{i}", row, labels[i], big: false);
                b.gameObject.AddComponent<LayoutElement>().preferredWidth = P(width);
                made.Add(b);
            }
            return made.ToArray();
        }

        // ------------------------------------------------------------------ Inventory

        /// <summary>
        /// The two tabs and the list of locomotives and wagons with its filter and sort buttons. The cargo hold and the storage
        /// keep their columns: they are the second tab.
        /// </summary>
        private static bool AddInventoryTabs(RectTransform window, InventoryPanel panel, UiListRow rowPrefab)
        {
            Transform body = window.Find("Body");
            if (body == null || rowPrefab == null || panel.HasTabs) return false;
            UiButton[] tabs = AddWindowTabs(window, 100f, "Trains and Wagons", "Materials");

            PanelColumn trains = MakeColumn("TrainsColumn", body, new ColumnSpec(BarKind.None, 0), rowPrefab);
            trains.transform.SetAsFirstSibling();
            UiButton[] filters = AddButtonRow("Filters", trains.transform, 1, 68f, "All", "Locomotives", "Passenger", "Cargo", "Special");
            filters[1].GetComponent<LayoutElement>().preferredWidth = P(80f); // room for the count behind the longer words
            filters[2].GetComponent<LayoutElement>().preferredWidth = P(74f);
            UiButton[] sorts = AddButtonRow("Sorting", trains.transform, 2, 68f, "Train", "Tier", "Level", "Name");
            TMPro.TextMeshProUGUI by = MakeText("SortLabel", sorts[0].transform.parent, "Sort by", Normal, theme.textMuted, TextAnchor.MiddleLeft);
            by.gameObject.AddComponent<LayoutElement>().preferredWidth = P(68f);
            by.transform.SetAsFirstSibling();
            by.OneLine(cut: true);

            foreach (string column in new[] { "LeftColumn", "RightColumn" })
                if (body.Find(column) != null) body.Find(column).gameObject.SetActive(false); // the first tab is the open one
            panel.ConfigureTabs(tabs, trains, filters, sorts);
            return true;
        }

        /// <summary>
        /// Gives the existing Inventory window its tabs without rebuilding it, and the window in the open scene its new size.
        /// Returns what it changed.
        /// </summary>
        public static string UpdateInventoryPanel()
        {
            theme = EnsureTheme();
            string log = "nothing to do";
            UiListRow row = AssetDatabase.LoadAssetAtPath<UiListRow>(RowPrefabPath);
            EditPrefab(PanelPrefabPath("Inventory"), root =>
            {
                InventoryPanel panel = root.GetComponent<InventoryPanel>();
                RectTransform window = (RectTransform)root.transform;
                if (panel == null || !AddInventoryTabs(window, panel, row)) return false;
                window.sizeDelta = P(InventoryPanelSize.x, InventoryPanelSize.y);
                if (panel.HelpPage != null)
                {
                    List<GameObject> hides = new List<GameObject> { window.Find("Body").gameObject, window.Find("Tabs").gameObject };
                    SerializedObject so = new SerializedObject(panel);
                    SerializedProperty list = so.FindProperty("helpHides");
                    list.arraySize = hides.Count;
                    for (int i = 0; i < hides.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = hides[i];
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                // The old topic didn't know about tabs.
                foreach (TMPro.TextMeshProUGUI t in root.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true))
                    if (t.text.StartsWith("What the train carries:")) t.text = "On the Materials tab. " + t.text;
                ApplyFont(root);
                log = "tabs; ";
                return true;
            });
            log += $"{AddMissingHelp(WidgetPanelId.Inventory, "Inventory")} help topics; ";

            Canvas canvas = FindWidgetCanvas();
            InventoryPanel shown = canvas != null ? canvas.GetComponentInChildren<InventoryPanel>(true) : null;
            Vector2 size = P(InventoryPanelSize.x, InventoryPanelSize.y);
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
