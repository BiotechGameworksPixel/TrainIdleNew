using System.Collections.Generic;
using System.IO;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// TrainIdle ▸ Scene ▸ Sync Scene With Game: makes the open Bootstrap scene look and behave in the Editor exactly
    /// like the running game, with real objects you can edit, and without touching anything you changed by hand.
    /// <list type="bullet">
    /// <item>Removes the old placeholder mountain / cloud / tree layers from the strip (the parallax scenery replaced them
    /// and is now drawn in Edit mode too).</item>
    /// <item>Creates the WidgetFrame (the game used to build it at start-up) so the hierarchy is the same in both.</item>
    /// <item>Gives every pop-up panel prefab a "DragArea" header (drag to move the panel) and writes the real panel
    /// titles into the title labels, so what you see in the prefab is what the game shows.</item>
    /// <item>Places a map pin for every station that was only created at runtime and draws the track lines, so the map
    /// in the Editor is complete (drag pins to move stations on the map).</item>
    /// </list>
    /// Safe to run again: it only adds what is missing.
    /// </summary>
    public static class SceneSyncTools
    {
        private const string PanelPrefabDir = "Assets/_Project/Prefabs/UI/Widget";
        private const float DragAreaHeight = 40f;
        private static readonly string[] LegacyStripLayers = { "MountainLayer", "CloudLayer", "TreeLayer" };

        [MenuItem("TrainIdle/Scene/Sync Scene With Game", priority = 10)]
        public static void SyncFromMenu()
        {
            string report = Sync();
            EditorUtility.DisplayDialog("Sync Scene With Game", report, "OK");
        }

        /// <summary>Runs every step; returns a short report.</summary>
        public static string Sync()
        {
            List<string> done = new List<string>();
            done.Add(RemoveLegacyStripLayers());
            done.Add(EnsurePanelDragAreas());

            Canvas canvas = WidgetHudBuilder.FindWidgetCanvas();
            if (canvas == null)
            {
                done.Add("WidgetCanvas not found in the open scene: open Assets/_Project/Scenes/Bootstrap.unity for the scene steps.");
            }
            else
            {
                done.Add(RemoveLegacyStripLayersInScene(canvas));
                done.Add(EnsureWidgetFrame(canvas));
                done.Add(ParallaxContent.InstallGroundInStrip());
                done.Add(SkyContent.Ensure());
                done.Add(EnsureMapPins(canvas));
                EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
                EditorSceneManager.SaveScene(canvas.gameObject.scene);
            }
            AssetDatabase.SaveAssets();
            done.RemoveAll(string.IsNullOrEmpty);
            string report = string.Join("\n", done);
            Debug.Log("[TrainIdle] Sync Scene With Game:\n" + report);
            return report;
        }

        // ------------------------------------------------------------------ Strip

        private static string RemoveLegacyStripLayers()
        {
            string path = WidgetPrefabAndSceneBuilder.BottomStripPrefabPath;
            if (!File.Exists(path)) return "Strip prefab not found (skipped).";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            int removed = 0;
            try
            {
                foreach (string name in LegacyStripLayers)
                {
                    Transform t = root.transform.Find(name);
                    if (t == null) continue;
                    Object.DestroyImmediate(t.gameObject);
                    removed++;
                }
                if (removed > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            return removed > 0 ? $"Strip: removed {removed} old placeholder scenery layer(s); the parallax scenery now shows in Edit mode."
                               : "Strip: already clean.";
        }

        private static string RemoveLegacyStripLayersInScene(Canvas canvas)
        {
            BottomStripWorldView strip = canvas.GetComponentInChildren<BottomStripWorldView>(true);
            if (strip == null) return null;
            int removed = 0;
            foreach (string name in LegacyStripLayers)
            {
                Transform t = strip.transform.Find(name);
                if (t == null) continue;
                if (PrefabUtility.IsPartOfPrefabInstance(t.gameObject) && !PrefabUtility.IsAddedGameObjectOverride(t.gameObject))
                    continue; // removed with the prefab
                Undo.DestroyObjectImmediate(t.gameObject);
                removed++;
            }
            return removed > 0 ? $"Strip (scene): removed {removed} leftover layer(s)." : null;
        }

        // ------------------------------------------------------------------ Frame

        private static string EnsureWidgetFrame(Canvas canvas)
        {
            WidgetLayoutController layout = canvas.GetComponent<WidgetLayoutController>();
            if (layout == null) return "WidgetLayoutController missing on WidgetCanvas (skipped frame).";
            SerializedObject so = new SerializedObject(layout);
            SerializedProperty frameProp = so.FindProperty("frame");
            SerializedProperty groupProp = so.FindProperty("frameGroup");
            if (frameProp.objectReferenceValue != null) return "WidgetFrame: already in the scene.";

            Transform canvasT = canvas.transform;
            Transform existing = canvasT.Find("WidgetFrame");
            RectTransform frame;
            if (existing != null) frame = (RectTransform)existing;
            else
            {
                GameObject go = new GameObject("WidgetFrame", typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(go, "Create WidgetFrame");
                frame = (RectTransform)go.transform;
                frame.SetParent(canvasT, false);
            }
            frame.anchorMin = Vector2.zero;
            frame.anchorMax = Vector2.one;
            frame.pivot = new Vector2(0.5f, 0f);
            frame.offsetMin = Vector2.zero;
            frame.offsetMax = Vector2.zero;

            List<Transform> move = new List<Transform>();
            for (int i = 0; i < canvasT.childCount; i++)
            {
                Transform c = canvasT.GetChild(i);
                if (c == frame || c.name == "SimulatedDesktopBackdrop") continue;
                move.Add(c);
            }
            foreach (Transform c in move) Undo.SetTransformParent(c, frame, "Move into WidgetFrame");
            Transform backdrop = canvasT.Find("SimulatedDesktopBackdrop");
            frame.SetSiblingIndex(backdrop != null ? backdrop.GetSiblingIndex() + 1 : 0);

            CanvasGroup group = frame.GetComponent<CanvasGroup>();
            if (group == null) group = Undo.AddComponent<CanvasGroup>(frame.gameObject);
            frameProp.objectReferenceValue = frame;
            groupProp.objectReferenceValue = group;
            so.ApplyModifiedProperties();
            return $"WidgetFrame: created in the scene and moved {move.Count} object(s) into it (the game no longer builds it at start-up).";
        }

        // ------------------------------------------------------------------ Panels

        private static string EnsurePanelDragAreas()
        {
            if (!Directory.Exists(PanelPrefabDir)) return "Panel prefabs not found (skipped).";
            int added = 0, titled = 0;
            foreach (string path in Directory.GetFiles(PanelPrefabDir, "PF_Panel_*.prefab"))
            {
                string p = path.Replace('\\', '/');
                GameObject root = PrefabUtility.LoadPrefabContents(p);
                bool changed = false;
                try
                {
                    WidgetPanel panel = root.GetComponent<WidgetPanel>();
                    if (panel == null) continue;

                    PanelDragHandle handle = root.GetComponentInChildren<PanelDragHandle>(true);
                    if (handle == null)
                    {
                        GameObject go = new GameObject("DragArea", typeof(RectTransform));
                        RectTransform rt = (RectTransform)go.transform;
                        rt.SetParent(root.transform, false);
                        rt.SetSiblingIndex(0); // behind the title tab, tabs and close button
                        rt.anchorMin = new Vector2(0f, 1f);
                        rt.anchorMax = new Vector2(1f, 1f);
                        rt.pivot = new Vector2(0.5f, 1f);
                        rt.anchoredPosition = Vector2.zero;
                        rt.sizeDelta = new Vector2(0f, DragAreaHeight);
                        Image img = go.AddComponent<Image>();
                        img.color = new Color(1f, 1f, 1f, 0f); // invisible, still catches the mouse
                        img.raycastTarget = true;
                        handle = go.AddComponent<PanelDragHandle>();
                        added++;
                        changed = true;
                    }

                    SerializedObject so = new SerializedObject(panel);
                    SerializedProperty dh = so.FindProperty("dragHandle");
                    if (dh != null && dh.objectReferenceValue != handle)
                    {
                        dh.objectReferenceValue = handle;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        changed = true;
                    }

                    TMPro.TMP_Text title = panel.TitleText;
                    if (title != null && title.text != panel.Title)
                    {
                        title.text = panel.Title;
                        titled++;
                        changed = true;
                    }

                    if (changed) PrefabUtility.SaveAsPrefabAsset(root, p);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
            return $"Panels: {added} got a DragArea header, {titled} title label(s) now show the in-game title.";
        }

        // ------------------------------------------------------------------ Map

        private static string EnsureMapPins(Canvas canvas)
        {
            MiniMapWidgetView map = canvas.GetComponentInChildren<MiniMapWidgetView>(true);
            if (map == null) return "Map not found (skipped).";
            SerializedObject so = new SerializedObject(map);
            MapStationPinView pinPrefab = so.FindProperty("stationPinPrefab").objectReferenceValue as MapStationPinView;
            RectTransform stations = so.FindProperty("stationsContainer").objectReferenceValue as RectTransform;
            RectTransform region = so.FindProperty("regionLayer").objectReferenceValue as RectTransform;
            RectTransform tracks = so.FindProperty("tracksContainer").objectReferenceValue as RectTransform;
            Sprite lineSprite = so.FindProperty("lineSprite").objectReferenceValue as Sprite;
            Color defaultColor = so.FindProperty("defaultTrackColor").colorValue;
            Color scenicColor = so.FindProperty("scenicTrackColor").colorValue;
            SerializedProperty pinsProp = so.FindProperty("preplacedStationPins");
            if (stations == null) stations = region;
            if (tracks == null) tracks = region;
            if (pinPrefab == null || stations == null) return "Map: no pin prefab or station container (skipped).";

            Dictionary<string, Vector2> positions = new Dictionary<string, Vector2>();
            HashSet<string> placed = new HashSet<string>();
            for (int i = 0; i < pinsProp.arraySize; i++)
            {
                MapStationPinView pin = pinsProp.GetArrayElementAtIndex(i).objectReferenceValue as MapStationPinView;
                if (pin == null || pin.Station == null) continue;
                placed.Add(pin.Station.Id);
                positions[pin.Station.Id] = pin.PinRect.anchoredPosition;
            }

            int added = 0;
            List<StationDef> all = LoadAll<StationDef>();
            foreach (StationDef st in all)
            {
                if (st == null || placed.Contains(st.Id)) continue;
                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(pinPrefab.gameObject, stations);
                Undo.RegisterCreatedObjectUndo(go, "Place map pin");
                go.name = $"Pin_{st.Id}";
                MapStationPinView pin = go.GetComponent<MapStationPinView>();
                SerializedObject pso = new SerializedObject(pin);
                pso.FindProperty("station").objectReferenceValue = st;
                pso.ApplyModifiedPropertiesWithoutUndo();
                pin.PinRect.anchoredPosition = st.MapPosition;
                pin.Bind(st, 0, null);
                pinsProp.arraySize++;
                pinsProp.GetArrayElementAtIndex(pinsProp.arraySize - 1).objectReferenceValue = pin;
                positions[st.Id] = st.MapPosition;
                added++;
            }
            so.ApplyModifiedProperties();

            // Curved tracks: one MapTrackView per TrackDef, hooked to its two pins. Existing ones (and your edits to
            // them) are kept; old straight Image lines are replaced.
            Dictionary<string, MapStationPinView> pinById = new Dictionary<string, MapStationPinView>();
            for (int i = 0; i < pinsProp.arraySize; i++)
            {
                MapStationPinView pin = pinsProp.GetArrayElementAtIndex(i).objectReferenceValue as MapStationPinView;
                if (pin != null && pin.Station != null && !pinById.ContainsKey(pin.Station.Id)) pinById[pin.Station.Id] = pin;
            }
            int lines = 0, kept = 0, replaced = 0;
            if (tracks != null)
            {
                if (tracks.GetComponent<CurvedTrackNetwork>() == null) Undo.AddComponent<CurvedTrackNetwork>(tracks.gameObject);
                Dictionary<TrackDef, MapTrackView> existing = new Dictionary<TrackDef, MapTrackView>();
                HashSet<string> prefabsWithStraightTracks = new HashSet<string>();
                for (int i = tracks.childCount - 1; i >= 0; i--)
                {
                    GameObject c = tracks.GetChild(i).gameObject;
                    MapTrackView v = c.GetComponent<MapTrackView>();
                    if (v != null && v.Track != null && !existing.ContainsKey(v.Track)) { existing[v.Track] = v; continue; }
                    if (v != null || !c.name.StartsWith("Track_")) continue;
                    if (PrefabUtility.IsPartOfPrefabInstance(c) && !PrefabUtility.IsAddedGameObjectOverride(c))
                    {
                        string prefabPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(c);
                        if (!string.IsNullOrEmpty(prefabPath)) prefabsWithStraightTracks.Add(prefabPath);
                        continue;
                    }
                    Undo.DestroyObjectImmediate(c);
                    replaced++;
                }
                foreach (string prefabPath in prefabsWithStraightTracks) replaced += RemoveStraightTracksFromPrefab(prefabPath);
                foreach (TrackDef t in LoadAll<TrackDef>())
                {
                    if (t == null || t.StationA == null || t.StationB == null) continue;
                    if (!pinById.TryGetValue(t.StationA.Id, out MapStationPinView pa) || !pinById.TryGetValue(t.StationB.Id, out MapStationPinView pb)) continue;
                    if (existing.TryGetValue(t, out MapTrackView view))
                    {
                        Undo.RecordObject(view.Curve, "Hook track");
                        view.Curve.SetEnds(pa.PinRect, pb.PinRect);
                        kept++;
                        continue;
                    }
                    view = MapTrackView.Create(t, tracks, pa.PinRect, pb.PinRect, lineSprite, Mathf.Max(8f, t.MapLineThickness));
                    if (so.FindProperty("defaultTrackStyle")?.objectReferenceValue is TrackStyle defStyle) view.Curve.Style = defStyle;
                    Color col = t.CustomMapColor.a > 0.01f ? t.CustomMapColor : (t.Scenic ? scenicColor : defaultColor);
                    view.Curve.color = col;
                    Undo.RegisterCreatedObjectUndo(view.gameObject, "Draw curved track");
                    lines++;
                }
                tracks.GetComponent<CurvedTrackNetwork>().Recompute();
            }
            string pixel = MapTrackTools.EnsurePixelRenderer(map);
            if (replaced > 0 || lines > 0 || kept > 0)
                return $"Map: {added} pin(s) placed; curved tracks: {lines} created, {kept} kept, {replaced} old straight line(s) replaced. {pixel}";
            return $"Map: {added} pin(s) placed for stations that only appeared in-game, {lines} track line(s) drawn.";
        }

        /// <summary>Deletes the old straight Image track lines baked into the map prefab (curved tracks replace them).</summary>
        private static int RemoveStraightTracksFromPrefab(string path)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            int removed = 0;
            try
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null || !t.name.StartsWith("Track_") || t.parent == null || t.parent.name != "TracksContainer") continue;
                    if (t.GetComponent<MapTrackView>() != null || t.GetComponent<Image>() == null) continue;
                    Object.DestroyImmediate(t.gameObject);
                    removed++;
                }
                if (removed > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            return removed;
        }

        private static List<T> LoadAll<T>() where T : Object
        {
            List<T> list = new List<T>();
            foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name))
            {
                T a = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (a != null) list.Add(a);
            }
            return list;
        }
    }
}
