using TMPro;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using HorizontalLayoutGroup = UnityEngine.UI.HorizontalLayoutGroup;
using Image = UnityEngine.UI.Image;
using LayoutElement = UnityEngine.UI.LayoutElement;
using VerticalLayoutGroup = UnityEngine.UI.VerticalLayoutGroup;

namespace TrainIdle.EditorTools
{
    /// <summary>The side of the big map (what a route brings) and the window beside it with the route being made.</summary>
    public static partial class WidgetHudBuilder
    {
        /// <summary>
        /// Brings the existing PF_Panel_Map and PF_Panel_Route up to date without rebuilding them: the map's route column
        /// becomes a narrow side with the estimate and two buttons, the stops go to the Route window. Everything else stays as
        /// it is. Returns what it did.
        /// </summary>
        public static string SplitRouteFromMap()
        {
            theme = EnsureTheme();
            string log = "";
            EditPrefab(PanelPrefabPath(MapPanelName), root =>
            {
                MapPanel panel = root.GetComponent<MapPanel>();
                RectTransform window = (RectTransform)root.transform, body = window.Find("Body") as RectTransform;
                if (panel == null || body == null || body.Find("Side") != null) { log += "map: nothing to do; "; return false; }
                Transform column = body.Find("PlanColumn");
                if (column != null) Object.DestroyImmediate(column.gameObject);
                SerializedObject so = new SerializedObject(panel);
                so.FindProperty("right").objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();
                window.sizeDelta = P(MapPanelSize.x, MapPanelSize.y);
                if (body.Find("MapView") is RectTransform view) view.offsetMax = new Vector2(P(-(MapSideWidth + 7f)), view.offsetMax.y);
                ApplyFont(MakeMapSide(body, panel).gameObject);
                log += "map; ";
                return true;
            });
            PanelSpec spec = System.Array.Find(Panels, s => s.Name == "Route");
            EditPrefab(PanelPrefabPath(spec.Name), root =>
            {
                RoutePanel panel = root.GetComponent<RoutePanel>();
                RectTransform window = (RectTransform)root.transform;
                Transform column = window.Find("Body/LeftColumn"), stations = window.Find("Body/RightColumn");
                if (panel == null || column == null || column.Find("RouteMode") != null) { log += "route: nothing to do; "; return false; }
                if (stations != null) Object.DestroyImmediate(stations.gameObject);
                SerializedObject so = new SerializedObject(panel);
                so.FindProperty("right").objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();
                AddRouteMode(column, panel);
                ApplyFont(column.Find("RouteMode").gameObject);
                if (panel.TitleText != null) panel.TitleText.text = panel.Title;
                SizeWindow(window, spec);
                log += "route; ";
                return true;
            });
            Canvas canvas = FindWidgetCanvas();
            foreach ((string name, Vector2 size) in new[] { (MapPanelName, MapPanelSize), (spec.Name, spec.Size) })
            {
                if (!(canvas != null && canvas.transform.Find($"WidgetFrame/WidgetHud/Panels/Panel_{name}") is RectTransform shown)) { log += $"{name} not in the scene; "; continue; }
                shown.sizeDelta = P(size.x, size.y);
                PrefabUtility.RecordPrefabInstancePropertyModifications(shown);
                EditorSceneManager.MarkSceneDirty(shown.gameObject.scene);
            }
            AssetDatabase.SaveAssets();
            return log;
        }

        /// <summary>The three numbers on one plate, a note, and the Edit route and New route buttons at the bottom.</summary>
        private static RectTransform MakeMapSide(RectTransform body, MapPanel panel)
        {
            RectTransform side = MakeRect("Side", body);
            DockRight(side, MapSideWidth);
            Stack(side, 3f);

            // One plate for the three of them.
            Image plate = MakeImage("Estimate", side, theme.statGroup, true, raycast: true); // the tooltip needs the mouse
            RectTransform cards = plate.rectTransform;
            Stack(cards, 10f);
            cards.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(0, 0, Mathf.RoundToInt(P(8f)), Mathf.RoundToInt(P(8f)));
            UiStat[] looks = { theme.statGood, theme.statSpeed, theme.statRoom, theme.statCost, theme.statBad, theme.statPlain };
            TMP_Text Card(string name, string label, string icon, string example)
            {
                RectTransform part = MakeRect(name, cards);
                LayoutHeight(part.gameObject, P(27f));
                Vector2 top = new Vector2(0f, 1f);
                Image sign = MakeImage("Icon", part, StatIcon(icon), false);
                Place(sign.rectTransform, top, top, top, P(6f, 0f), P(11f, 11f));
                TMP_Text words = MakeText("Label", part, label, Normal, theme.textMain, TextAnchor.MiddleLeft);
                Place(words.rectTransform, top, new Vector2(1f, 1f), top, P(21f, 0f), P(-24f, 11f));
                words.OneLine(cut: false);
                TMP_Text value = MakeText("Value", part, example, Big, theme.textMain, TextAnchor.MiddleLeft, face: Face.Head);
                Place(value.rectTransform, top, new Vector2(1f, 1f), top, P(6f, -13f), P(-10f, 14f));
                value.OneLine(cut: false);
                PlatesBehind(value, looks, null); // the frame is the plate of all three
                return value;
            }
            TMP_Text time = Card("RunTime", "Time per run", "Time", "12m 40s");
            TMP_Text money = Card("RunMoney", "Money per run", "Money", "+$1,200");
            TMP_Text perMinute = Card("Efficiency", "Efficiency", "Efficiency", "+$95/min");
            RouteEstimateView view = cards.gameObject.AddComponent<RouteEstimateView>();
            view.Configure(time, money, perMinute, cards.gameObject.AddComponent<UiTooltipTarget>());

            TMP_Text note = MakeText("Note", side, "Compared to now", Normal, theme.textMuted, TextAnchor.UpperLeft);
            PlatesBehind(note, looks, theme.statGroup);

            MakeRect("Space", side).gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f; // the buttons stand at the bottom
            UiButton edit = MakeButton("EditRouteButton", side, "Edit route", big: true);
            LayoutHeight(edit.gameObject, P(19f));
            UiButton create = MakeButton("NewRouteButton", side, "New route", big: true);
            LayoutHeight(create.gameObject, P(19f));

            panel.ConfigureSide(view, note, edit, create);
            return side;
        }

        private static void Stack(RectTransform rt, float spacing)
        {
            VerticalLayoutGroup v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = P(spacing);
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
        }

        /// <summary>Ping-Pong / Loop above the stops of the Route window.</summary>
        private static void AddRouteMode(Transform column, RoutePanel panel)
        {
            RectTransform row = MakeRect("RouteMode", column);
            row.SetSiblingIndex(1); // under the header
            LayoutHeight(row.gameObject, P(14f));
            HorizontalLayoutGroup hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = P(3f);
            hl.childControlWidth = hl.childControlHeight = true;
            hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            UiButton Mode(string name, string label, string tip)
            {
                UiButton b = MakeButton(name, row, label, big: false);
                LayoutElement le = b.gameObject.AddComponent<LayoutElement>();
                le.minWidth = le.preferredWidth = P(41f);
                le.flexibleWidth = 1f;
                b.gameObject.AddComponent<UiTooltipTarget>().Text = tip;
                return b;
            }
            panel.ConfigureMode(Mode("PingPongButton", "Ping-Pong", "There and back. The train rests at both ends."),
                Mode("LoopButton", "Loop", "Round and round. The train rests at the first stop."));
        }

        /// <summary>Extras/StatIcon_*.png, imported like the kit: sharp, 50 pixels per unit.</summary>
        private static Sprite StatIcon(string name)
        {
            string path = $"{ExtrasDir}/StatIcon_{name}.png";
            if (AssetImporter.GetAtPath(path) is TextureImporter import && (import.textureType != TextureImporterType.Sprite || import.filterMode != FilterMode.Point || import.spriteImportMode != SpriteImportMode.Single))
            {
                import.textureType = TextureImporterType.Sprite;
                import.spriteImportMode = SpriteImportMode.Single;
                import.spritePixelsPerUnit = 50f;
                import.filterMode = FilterMode.Point;
                import.mipmapEnabled = false;
                import.textureCompression = TextureImporterCompression.Uncompressed;
                import.npotScale = TextureImporterNPOTScale.None;
                import.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
