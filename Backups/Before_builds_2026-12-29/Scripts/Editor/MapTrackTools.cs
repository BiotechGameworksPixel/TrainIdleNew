using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Inspector buttons + Scene View handles for <see cref="CurvedTrackGraphic"/>: drag the two round handles to bend a
    /// track by hand (it switches to Manual and keeps the shape), or send it back to Auto.
    /// </summary>
    [CustomEditor(typeof(CurvedTrackGraphic)), CanEditMultipleObjects]
    public sealed class CurvedTrackGraphicEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox("Select the track and drag the two round handles in the Scene View to bend it. " +
                                    "Auto mode lets the parent's Curved Track Network flow tracks smoothly through stations.", MessageType.None);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Auto curve")) Apply(t => t.Mode = CurvedTrackGraphic.CurveMode.Auto, "Auto curve");
                if (GUILayout.Button("Straight")) Apply(t => t.Mode = CurvedTrackGraphic.CurveMode.Straight, "Straight track");
                if (GUILayout.Button("Manual (keep shape)")) Apply(t => t.ConvertToManual(), "Manual curve");
            }
        }

        private void Apply(System.Action<CurvedTrackGraphic> change, string undo)
        {
            foreach (Object o in targets)
            {
                if (!(o is CurvedTrackGraphic t)) continue;
                Undo.RecordObject(t, undo);
                change(t);
                EditorUtility.SetDirty(t);
            }
            SceneView.RepaintAll();
        }

        private void OnSceneGUI()
        {
            CurvedTrackGraphic t = (CurvedTrackGraphic)target;
            if (t == null || t.Follow != null || !t.isActiveAndEnabled) return;
            t.GetWorldControlPoints(out Vector3 a, out Vector3 p1, out Vector3 p2, out Vector3 b);

            Handles.color = new Color(1f, 0.8f, 0.3f, 0.9f);
            Handles.DrawBezier(a, b, p1, p2, Handles.color, null, 2f);
            Handles.DrawDottedLine(a, p1, 3f);
            Handles.DrawDottedLine(b, p2, 3f);

            float s1 = HandleUtility.GetHandleSize(p1) * 0.09f;
            float s2 = HandleUtility.GetHandleSize(p2) * 0.09f;
            EditorGUI.BeginChangeCheck();
            Vector3 n1 = Handles.FreeMoveHandle(p1, s1, Vector3.zero, Handles.SphereHandleCap);
            Vector3 n2 = Handles.FreeMoveHandle(p2, s2, Vector3.zero, Handles.SphereHandleCap);
            if (!EditorGUI.EndChangeCheck()) return;

            Undo.RecordObject(t, "Bend track");
            if (t.Mode != CurvedTrackGraphic.CurveMode.Manual) t.ConvertToManual();
            RectTransform rt = t.rectTransform;
            Vector2 la = rt.InverseTransformPoint(a), lb = rt.InverseTransformPoint(b);
            t.HandleA = (Vector2)rt.InverseTransformPoint(n1) - la;
            t.HandleB = (Vector2)rt.InverseTransformPoint(n2) - lb;
            EditorUtility.SetDirty(t);
        }
    }

    /// <summary>Keeps track pattern PNGs readable (the pixel renderer copies their pixels) and crisp.</summary>
    public sealed class MapTrackTexturePostprocessor : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(MapTrackTools.Folder)) return;
            if (!(assetImporter is TextureImporter ti)) return;
            if (!ti.isReadable) ti.isReadable = true;
            if (ti.filterMode != FilterMode.Point) ti.filterMode = FilterMode.Point;
            if (ti.textureCompression != TextureImporterCompression.Uncompressed) ti.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }

    /// <summary>
    /// Map track setup: the pixel renderer, the selection-outline material and the track styles.
    /// Everything it makes is a normal asset or scene object you can edit afterwards.
    /// </summary>
    public static class MapTrackTools
    {
        public const string Folder = "Assets/_Project/Art/UI/MapTracks/";
        public const string RailsPath = Folder + "Spr_MapTrack_Rails.png";
        public const string DirtRoadPath = Folder + "Spr_MapTrack_DirtRoad.png";
        public const string CobblePath = Folder + "Spr_MapTrack_Cobble.png";
        public const string OutlineMaterialPath = Folder + "Mat_MapSelectionOutline.mat";
        public const string OutlineShaderName = "TrainIdle/UI/Pixel Selection Outline";
        public const string StyleFolder = "Assets/_Project/Data/MapTrackStyles/";
        public const string RailsStylePath = StyleFolder + "TrackStyle_Rails.asset";
        public const string DirtRoadStylePath = StyleFolder + "TrackStyle_DirtRoad.asset";
        public const string CobbleStylePath = StyleFolder + "TrackStyle_Cobblestones.asset";

        [MenuItem("TrainIdle/Map/Track Style ▸ Rails", priority = 300)]
        public static void UseRails() => ApplyStyle(EnsureStyles().rails);

        [MenuItem("TrainIdle/Map/Track Style ▸ Dirt Road", priority = 301)]
        public static void UseDirtRoad() => ApplyStyle(EnsureStyles().dirt);

        [MenuItem("TrainIdle/Map/Track Style ▸ Cobblestones", priority = 302)]
        public static void UseCobble() => ApplyStyle(EnsureStyles().cobble);

        [MenuItem("TrainIdle/Map/Set Up Pixel Track Renderer", priority = 310)]
        public static void SetUpFromMenu()
        {
            MiniMapWidgetView map = Object.FindFirstObjectByType<MiniMapWidgetView>(FindObjectsInactive.Include);
            Debug.Log("[TrainIdle] " + (map != null ? EnsurePixelRenderer(map) : "No mini-map in the open scene."));
        }

        [MenuItem("TrainIdle/Map/Reset Tracks To Auto Curves", priority = 320)]
        public static void ResetToAuto()
        {
            int n = 0;
            foreach (MapTrackView v in Object.FindObjectsByType<MapTrackView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Undo.RecordObject(v.Curve, "Reset tracks to auto");
                v.Curve.Mode = CurvedTrackGraphic.CurveMode.Auto;
                v.Curve.Bend = 0f;
                EditorUtility.SetDirty(v.Curve);
                n++;
            }
            Debug.Log($"[TrainIdle] {n} map track(s) set back to Auto curves.");
        }

        // ------------------------------------------------------------------ Styles

        public static (TrackStyle rails, TrackStyle dirt, TrackStyle cobble) EnsureStyles()
        {
            foreach (string p in new[] { RailsPath, DirtRoadPath, CobblePath }) MakeReadable(p);
            return (EnsureStyle(RailsStylePath, RailsPath), EnsureStyle(DirtRoadStylePath, DirtRoadPath), EnsureStyle(CobbleStylePath, CobblePath));
        }

        private static TrackStyle EnsureStyle(string path, string spritePath)
        {
            TrackStyle style = AssetDatabase.LoadAssetAtPath<TrackStyle>(path);
            if (style != null) return style;
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Data/MapTrackStyles"))
                AssetDatabase.CreateFolder("Assets/_Project/Data", "MapTrackStyles");
            style = ScriptableObject.CreateInstance<TrackStyle>();
            style.pattern = PixelArtSpritePostprocessor.ImportAndLoadSprite(spritePath);
            AssetDatabase.CreateAsset(style, path);
            AssetDatabase.SaveAssets();
            return style;
        }

        private static void MakeReadable(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
            if (ti.isReadable && ti.filterMode == FilterMode.Point) return;
            ti.isReadable = true;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }

        /// <summary>Points every map track (and the mini-map's own default) at <paramref name="style"/>.</summary>
        public static string ApplyStyle(TrackStyle style)
        {
            if (style == null) return "No style.";
            int n = 0;
            foreach (MapTrackView v in Object.FindObjectsByType<MapTrackView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                CurvedTrackGraphic c = v.Curve;
                Undo.RecordObject(c, "Track style");
                c.Style = style;
                c.Sprite = style.pattern;
                c.color = Color.white;
                EditorUtility.SetDirty(c);
                n++;
            }
            foreach (MiniMapWidgetView map in Object.FindObjectsByType<MiniMapWidgetView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                SerializedObject so = new SerializedObject(map);
                so.FindProperty("lineSprite").objectReferenceValue = style.pattern;
                SerializedProperty ds = so.FindProperty("defaultTrackStyle");
                if (ds != null) ds.objectReferenceValue = style;
                so.ApplyModifiedProperties();
            }
            if (n > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            string msg = $"Track style '{style.name}' put on {n} map track(s).";
            Debug.Log("[TrainIdle] " + msg);
            return msg;
        }

        // ------------------------------------------------------------------ Pixel renderer

        public static Material EnsureOutlineMaterial()
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(OutlineMaterialPath);
            if (m != null) return m;
            Shader sh = Shader.Find(OutlineShaderName);
            if (sh == null) return null;
            m = new Material(sh) { name = "Mat_MapSelectionOutline" };
            AssetDatabase.CreateAsset(m, OutlineMaterialPath);
            AssetDatabase.SaveAssets();
            return m;
        }

        /// <summary>Adds the PixelTrackRenderer (+ its two output images and the outline material) to the map's TracksContainer.</summary>
        public static string EnsurePixelRenderer(MiniMapWidgetView map)
        {
            SerializedObject so = new SerializedObject(map);
            RectTransform tracks = so.FindProperty("tracksContainer").objectReferenceValue as RectTransform;
            if (tracks == null) tracks = so.FindProperty("regionLayer").objectReferenceValue as RectTransform;
            if (tracks == null) return "Map has no TracksContainer (skipped pixel renderer).";

            bool created = false;
            PixelTrackRenderer r = tracks.GetComponent<PixelTrackRenderer>();
            if (r == null) { r = Undo.AddComponent<PixelTrackRenderer>(tracks.gameObject); created = true; }

            RawImage tracksOut = FindOrMakeRawImage(tracks, "PixelTracks");
            RawImage selOut = FindOrMakeRawImage(tracks, "SelectionOutline");
            tracksOut.transform.SetAsLastSibling();
            selOut.transform.SetAsLastSibling();

            Image reference = null;
            foreach (MapStationPinView pin in map.PreplacedStationPins)
                if (pin != null && pin.PinIconImage != null && pin.PinIconImage.sprite != null) { reference = pin.PinIconImage; break; }

            SerializedObject rso = new SerializedObject(r);
            rso.FindProperty("tracksImage").objectReferenceValue = tracksOut;
            rso.FindProperty("selectionImage").objectReferenceValue = selOut;
            if (rso.FindProperty("selectionMaterial").objectReferenceValue == null)
                rso.FindProperty("selectionMaterial").objectReferenceValue = EnsureOutlineMaterial();
            if (rso.FindProperty("pixelSizeReference").objectReferenceValue == null)
                rso.FindProperty("pixelSizeReference").objectReferenceValue = reference;
            rso.ApplyModifiedProperties();
            r.MarkDirty();
            EditorSceneManager.MarkSceneDirty(map.gameObject.scene);
            return created ? $"Pixel track renderer added (pixel size {r.PixelSize:0.##} units, matched to '{(reference != null ? reference.sprite.name : "default")}')."
                           : $"Pixel track renderer: already set up (pixel size {r.PixelSize:0.##} units).";
        }

        private static RawImage FindOrMakeRawImage(RectTransform parent, string name)
        {
            Transform t = parent.Find(name);
            if (t != null && t.TryGetComponent(out RawImage existing)) return existing;
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.transform.SetParent(parent, false);
            RawImage img = go.GetComponent<RawImage>();
            img.raycastTarget = false;
            return img;
        }
    }
}
