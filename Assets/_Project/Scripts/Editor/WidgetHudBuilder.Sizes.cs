using TrainIdle.Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using HorizontalLayoutGroup = UnityEngine.UI.HorizontalLayoutGroup;
using HorizontalOrVerticalLayoutGroup = UnityEngine.UI.HorizontalOrVerticalLayoutGroup;
using LayoutElement = UnityEngine.UI.LayoutElement;
using VerticalLayoutGroup = UnityEngine.UI.VerticalLayoutGroup;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Every window has its own size: the width is in <see cref="Panels"/>, the height follows the content between the two
    /// numbers below (<see cref="WidgetPanel"/> does that in the game). The map and the tech tree keep one size.
    /// </summary>
    public static partial class WidgetHudBuilder
    {
        /// <summary>Least height, most height above the train strip, and most above the console, where the right rail's windows stand (art pixels).</summary>
        private const float LeastHeight = 90f, MostHeight = 250f, MostHeightRight = 230f;
        private const float ColumnGap = 8f;

        /// <summary>Width, columns, and the room its height may take. Changes a finished window; doesn't add or remove anything you see.</summary>
        private static void SizeWindow(RectTransform window, PanelSpec spec)
        {
            WidgetPanel panel = window.GetComponent<WidgetPanel>();
            RectTransform body = window.Find("Body") as RectTransform;
            if (panel == null || body == null) return;
            window.sizeDelta = P(spec.Size.x, spec.Size.y);
            bool tabs = window.Find("Tabs") != null;
            body.offsetMin = P(BodyLeft, BodyBottom + (window.Find(FleetBottomName) != null ? FleetBottomHeight + 4f : 0f));
            body.offsetMax = P(-BodyRight, tabs ? -(TabsTop + TabHeight + 3f) : -BodyTop);

            if (spec.Stacked && body.TryGetComponent(out HorizontalLayoutGroup sideBySide))
            {
                Object.DestroyImmediate(sideBySide);
                VerticalLayoutGroup stack = body.gameObject.AddComponent<VerticalLayoutGroup>();
                stack.spacing = P(ColumnGap);
                stack.childControlWidth = stack.childControlHeight = true;
                stack.childForceExpandWidth = true;
                stack.childForceExpandHeight = false;
            }
            if (body.Find("LeftColumn") is RectTransform left && left.TryGetComponent(out LayoutElement room))
            {
                bool own = spec.LeftWidth > 0f && !spec.Stacked;
                room.minWidth = room.preferredWidth = own ? P(spec.LeftWidth) : 100f;
                room.flexibleWidth = own ? 0f : 1f;
            }
            if (body.Find("RightColumn") is RectTransform right && right.TryGetComponent(out PanelColumn column))
                column.ConfigureListHeight(P(spec.RightListMost));
            // The two buttons under the cargo hold have two lines of text.
            if (panel is InventoryPanel && body.Find("LeftColumn/Footer") is Transform footer) LayoutHeight(footer.gameObject, P(23f));
            if (panel is SettingsPanel && body.Find("LeftColumn") is RectTransform pages) MakePageMenu(pages);
            if (panel is SettingsPanel && body.Find("RightColumn") is RectTransform options) JoinRows(options, SettingsRowPrefab());
            if (panel is FleetPanel && body.Find("LeftColumn") is RectTransform about) UseRows(about, FleetRowPrefab());
            if (panel is QuestsPanel && body.Find("LeftColumn") is RectTransform contracts) UseRows(contracts, ContractRowPrefab());
            // The Shop always has room for its two rows: it doesn't jump from tab to tab.
            panel.ConfigureHeight(body, new Vector2(P(panel is ShopPanel ? spec.Size.y : LeastHeight), P(spec.RightSide ? MostHeightRight : MostHeight)), U);
        }

        /// <summary>The pages of the Settings as one closed menu: no heading (the window says it) and no gaps, so all of them fit without scrolling.</summary>
        private static void MakePageMenu(RectTransform column)
        {
            Transform header = column.Find("Header");
            if (header != null) header.gameObject.SetActive(false);
            JoinRows(column, SettingsTabPrefab());
        }

        /// <summary>No gaps: each row lies over the border of the one before, so one line of a pixel parts them.</summary>
        private static void JoinRows(RectTransform column, UiListRow prefab)
        {
            Transform content = column.Find("List/Viewport/Content");
            if (content != null && content.TryGetComponent(out HorizontalOrVerticalLayoutGroup rows)) rows.spacing = P(-1f); // neighbours share an edge
            UseRows(column, prefab);
        }

        private static void UseRows(RectTransform column, UiListRow prefab)
        {
            if (!column.TryGetComponent(out PanelColumn list)) return;
            SerializedObject so = new SerializedObject(list);
            so.FindProperty("rowPrefab").objectReferenceValue = prefab;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The filter buttons are as wide as their words with a count of two digits.</summary>
        private static void SizeFilters(UiButton[] filters)
        {
            float[] widths = { 38f, 78f, 68f, 50f, 56f };
            for (int i = 0; i < filters.Length && i < widths.Length; i++)
                filters[i].GetComponent<LayoutElement>().preferredWidth = P(widths[i]);
        }

        /// <summary>
        /// Gives the existing windows their own sizes without rebuilding them, in their prefabs and in the open scene. Where
        /// they stand and everything in them stays. Returns what it changed.
        /// </summary>
        public static string SizeWindows()
        {
            theme = EnsureTheme();
            string log = "";
            Canvas canvas = FindWidgetCanvas();
            void InScene(string name, Vector2 size)
            {
                Transform shown = canvas != null ? canvas.transform.Find($"WidgetFrame/WidgetHud/Panels/Panel_{name}") : null;
                if (!(shown is RectTransform rt)) { log += $"{name} not in the scene; "; return; }
                if (rt.sizeDelta == size) return;
                rt.sizeDelta = size;
                PrefabUtility.RecordPrefabInstancePropertyModifications(rt);
                EditorSceneManager.MarkSceneDirty(rt.gameObject.scene);
                log += $"{name} in the scene; ";
            }
            foreach (PanelSpec spec in Panels)
            {
                EditPrefab(PanelPrefabPath(spec.Name), root =>
                {
                    RectTransform window = (RectTransform)root.transform;
                    SizeWindow(window, spec);
                    if (window.Find("Body/TrainsColumn/Filters") is Transform filters) SizeFilters(filters.GetComponentsInChildren<UiButton>(true));
                    log += $"{spec.Name}; ";
                    return true;
                });
                InScene(spec.Name, P(spec.Size.x, spec.Size.y));
            }
            EditPrefab(PanelPrefabPath(MapPanelName), root =>
            {
                RectTransform window = (RectTransform)root.transform;
                window.sizeDelta = P(MapPanelSize.x, MapPanelSize.y);
                if (window.Find("Body") is RectTransform body) body.offsetMax = P(-BodyRight, -BodyTop);
                log += "Map; ";
                return true;
            });
            InScene(MapPanelName, P(MapPanelSize.x, MapPanelSize.y));
            AssetDatabase.SaveAssets();
            return log;
        }
    }
}
