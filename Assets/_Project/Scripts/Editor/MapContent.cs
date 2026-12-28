using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainIdle.Data;
using TrainIdle.Game;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Map Maker support: making the map asset (from the current mini-map or empty), creating / deleting stations and
    /// tracks (registered in the definition database), pushing everything to the scene's mini-map (pins, curved tracks,
    /// the pixel map view), the starter sprite palette and PNG baking.
    /// </summary>
    public static class MapContent
    {
        public const string MapDir = "Assets/_Project/Data/Map";
        public const string DefaultMapPath = MapDir + "/Map_PineValley.asset";
        public const string PropArtDir = "Assets/_Project/Art/Map/Props";
        public const string PatternArtDir = "Assets/_Project/Art/Map/Patterns";
        public const string BakeDir = "Assets/_Project/Art/Map/Baked";
        public const string StationsDir = ProjectTools.DataRoot + "/Stations";
        public const string TracksDir = ProjectTools.DataRoot + "/Tracks";

        public static List<T> LoadAll<T>() where T : Object
        {
            List<T> list = new List<T>();
            foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name))
            {
                T a = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (a != null) list.Add(a);
            }
            return list;
        }

        /// <summary>The map's own size in map units (the region layer and the big map's content are this big).</summary>
        public static Vector2 MapSize()
        {
            MapDef m = FindDefaultMap();
            return m != null ? m.size : new Vector2(408f, 247f);
        }

        public static MapDef FindDefaultMap()
        {
            MapDef m = AssetDatabase.LoadAssetAtPath<MapDef>(DefaultMapPath);
            return m != null ? m : LoadAll<MapDef>().FirstOrDefault();
        }

        [MenuItem("TrainIdle/Map/Make Map From Current Mini-Map", priority = 291)]
        public static void CreateFromSceneMenu()
        {
            MapDef m = CreateFromScene();
            if (m != null) { Selection.activeObject = m; MapMakerWindow.Open(); }
        }

        // ------------------------------------------------------------------ Creating the map

        public static MapDef CreateEmpty()
        {
            ParallaxContent.EnsureFolder(MapDir);
            string path = AssetDatabase.GenerateUniqueAssetPath(MapDir + "/Map_New.asset");
            MapDef m = ScriptableObject.CreateInstance<MapDef>();
            m.displayName = "New map";
            FillDefaults(m);
            AssetDatabase.CreateAsset(m, path);
            AssetDatabase.SaveAssets();
            return m;
        }

        /// <summary>
        /// A map that looks like today's mini-map: same size and pixel size, the old background image as one flat sprite
        /// (so nothing changes until you start drawing), the starter palette, and the scene installed to show it.
        /// </summary>
        public static MapDef CreateFromScene()
        {
            ParallaxContent.EnsureFolder(MapDir);
            MapDef existing = AssetDatabase.LoadAssetAtPath<MapDef>(DefaultMapPath);
            if (existing != null && !EditorUtility.DisplayDialog("Map Maker", $"{DefaultMapPath} already exists. Make another one?", "Make another", "Use the existing one"))
                return existing;
            string path = existing != null ? AssetDatabase.GenerateUniqueAssetPath(DefaultMapPath) : DefaultMapPath;
            MapDef m = ScriptableObject.CreateInstance<MapDef>();
            FillDefaults(m);

            MiniMapWidgetView mini = FindMiniMap();
            RegionDef region = LoadAll<RegionDef>().OrderBy(r => r.MapOrder).FirstOrDefault();
            if (region != null) m.displayName = region.DisplayName;
            if (mini != null)
            {
                SerializedObject so = new SerializedObject(mini);
                RectTransform layer = so.FindProperty("regionLayer").objectReferenceValue as RectTransform;
                RectTransform tracksRt = so.FindProperty("tracksContainer").objectReferenceValue as RectTransform;
                Image bg = so.FindProperty("regionBackgroundImage").objectReferenceValue as Image;
                RectTransform sizeFrom = tracksRt != null ? tracksRt : layer;
                if (sizeFrom != null && sizeFrom.rect.width > 10f) m.size = new Vector2(Mathf.Round(sizeFrom.rect.width), Mathf.Round(sizeFrom.rect.height));
                PixelTrackRenderer ptr = tracksRt != null ? tracksRt.GetComponent<PixelTrackRenderer>() : null;
                if (ptr != null) m.pixelSize = ptr.PixelSize;
                if (so.FindProperty("defaultTrackStyle").objectReferenceValue is TrackStyle ts) m.defaultTrackStyle = ts;
                Sprite old = bg != null && bg.sprite != null ? bg.sprite : region != null ? region.MiniMapBackgroundSprite : null;
                if (old != null)
                {
                    // Keep the current look: the old background stretched over the whole map as a flat sprite.
                    float k = m.size.x / (old.rect.width * m.spriteUnits);
                    m.props.Add(new MapProp { sprite = old, position = new Vector2(0f, -m.size.y * 0.5f), scale = k, layer = 0, tint = bg != null ? bg.color : Color.white });
                    if (!Mathf.Approximately(old.rect.height * k * m.spriteUnits, m.size.y))
                        Debug.Log($"[TrainIdle] Map: the old background's aspect differs from the map's; it's fitted to the width.");
                }
            }
            AssetDatabase.CreateAsset(m, path);
            AssetDatabase.SaveAssets();
            if (mini != null) InstallView(m, mini);
            Debug.Log($"[TrainIdle] Map: made {path} ({m.size.x}×{m.size.y}, pixel size {m.pixelSize}).");
            return m;
        }

        private static void FillDefaults(MapDef m)
        {
            m.referenceLocomotive = LoadAll<LocomotiveDef>().OrderBy(l => l.RequiredRailLevel).ThenBy(l => l.BaseSpeed).FirstOrDefault();
            if (m.defaultTrackStyle == null) m.defaultTrackStyle = AssetDatabase.LoadAssetAtPath<TrackStyle>("Assets/_Project/Data/MapTrackStyles/TrackStyle_Rails.asset");
            m.palette = StarterPalette();
        }

        /// <summary>Every sprite in Art/Map/Props (the starter trees, mountains, towns…).</summary>
        public static List<Sprite> StarterPalette()
        {
            List<Sprite> list = new List<Sprite>();
            if (!AssetDatabase.IsValidFolder(PropArtDir)) return list;
            foreach (string guid in AssetDatabase.FindAssets("t:Sprite", new[] { PropArtDir }))
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)))
                    if (o is Sprite s && !list.Contains(s)) list.Add(s);
            return list.OrderBy(s => s.name).ToList();
        }

        // ------------------------------------------------------------------ Stations & tracks

        public static StationDef CreateStation(MapDef map, Vector2 pos, DefinitionDatabase db, List<StationDef> existing)
        {
            ParallaxContent.EnsureFolder(StationsDir);
            int n = existing.Count + 1;
            string name = $"New Station {n}";
            while (existing.Any(s => s != null && s.DisplayName == name)) name = $"New Station {++n}";
            string id = "station_" + n;
            while (existing.Any(s => s != null && s.Id == id)) id = "station_" + (++n);
            StationDef st = ScriptableObject.CreateInstance<StationDef>();
            string path = AssetDatabase.GenerateUniqueAssetPath($"{StationsDir}/Station_{name.Replace(" ", "")}.asset");
            AssetDatabase.CreateAsset(st, path);
            SerializedObject so = new SerializedObject(st);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("displayName").stringValue = name;
            so.FindProperty("mapPosition").vector2Value = pos;
            RegionDef r = map != null ? map.RegionAt(pos) : null;
            if (r == null) r = LoadAll<RegionDef>().OrderBy(x => x.MapOrder).FirstOrDefault();
            if (r != null) so.FindProperty("region").objectReferenceValue = r;
            so.ApplyModifiedPropertiesWithoutUndo();
            Register(db, st);
            AssetDatabase.SaveAssets();
            return st;
        }

        public static TrackDef CreateTrack(MapDef map, StationDef a, StationDef b, DefinitionDatabase db, LocomotiveDef refLoco)
        {
            ParallaxContent.EnsureFolder(TracksDir);
            TrackDef t = ScriptableObject.CreateInstance<TrackDef>();
            string an = a.DisplayName.Replace(" ", ""), bn = b.DisplayName.Replace(" ", "");
            string path = AssetDatabase.GenerateUniqueAssetPath($"{TracksDir}/Track_{an}_{bn}.asset");
            AssetDatabase.CreateAsset(t, path);
            SerializedObject so = new SerializedObject(t);
            so.FindProperty("id").stringValue = $"track_{a.Id}_{b.Id}";
            so.FindProperty("displayName").stringValue = $"{a.DisplayName} – {b.DisplayName}";
            so.FindProperty("stationA").objectReferenceValue = a;
            so.FindProperty("stationB").objectReferenceValue = b;
            so.FindProperty("useMapShape").boolValue = true;
            so.FindProperty("curveMode").enumValueIndex = (int)MapCurveMode.Auto;
            const float seconds = 30f;
            so.FindProperty("designSeconds").floatValue = seconds;
            so.FindProperty("length").floatValue = refLoco != null
                ? MapMakerWindow.LengthFor(seconds, refLoco)
                : Mathf.Max(10f, Vector2.Distance(a.MapPosition, b.MapPosition));
            so.ApplyModifiedPropertiesWithoutUndo();
            Register(db, t);
            AssetDatabase.SaveAssets();
            return t;
        }

        private static void Register(DefinitionDatabase db, GameDefinition def)
        {
            if (db == null || def == null || db.Definitions.Contains(def)) return;
            SerializedObject so = new SerializedObject(db);
            SerializedProperty list = so.FindProperty("definitions");
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = def;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Unregister(DefinitionDatabase db, GameDefinition def)
        {
            if (db == null || def == null) return;
            SerializedObject so = new SerializedObject(db);
            SerializedProperty list = so.FindProperty("definitions");
            for (int i = list.arraySize - 1; i >= 0; i--)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue != def) continue;
                list.GetArrayElementAtIndex(i).objectReferenceValue = null;
                list.DeleteArrayElementAtIndex(i);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static bool DeleteStation(StationDef s, List<TrackDef> tracks, DefinitionDatabase db)
        {
            if (s == null) return false;
            List<TrackDef> linked = tracks.Where(t => t != null && (t.StationA == s || t.StationB == s)).ToList();
            string msg = $"Move {s.DisplayName} to the trash?" + (linked.Count > 0 ? $"\n\nIts {linked.Count} track(s) go too: {string.Join(", ", linked.Select(t => t.DisplayName))}." : "") +
                         "\n\nPlayer saves that use this station's id would lose it. This can't be undone with Ctrl+Z (restore it from the OS trash).";
            if (!EditorUtility.DisplayDialog("Delete station", msg, "Delete", "Cancel")) return false;
            foreach (TrackDef t in linked) { Unregister(db, t); AssetDatabase.MoveAssetToTrash(AssetDatabase.GetAssetPath(t)); }
            Unregister(db, s);
            AssetDatabase.MoveAssetToTrash(AssetDatabase.GetAssetPath(s));
            AssetDatabase.SaveAssets();
            return true;
        }

        public static bool DeleteTrack(TrackDef t, DefinitionDatabase db)
        {
            if (t == null) return false;
            if (!EditorUtility.DisplayDialog("Delete track", $"Move the track {t.DisplayName} to the trash?\n\nTrains whose routes use it would need a new route. This can't be undone with Ctrl+Z.", "Delete", "Cancel")) return false;
            Unregister(db, t);
            AssetDatabase.MoveAssetToTrash(AssetDatabase.GetAssetPath(t));
            AssetDatabase.SaveAssets();
            return true;
        }

        // ------------------------------------------------------------------ Scene

        public static MiniMapWidgetView FindMiniMap() =>
            Object.FindObjectsByType<MiniMapWidgetView>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(m => m.gameObject.scene.IsValid());

        /// <summary>Adds / re-wires a MapPixelView on the mini-map's region layer, just above the old background image.</summary>
        public static MapPixelView InstallView(MapDef map, MiniMapWidgetView mini)
        {
            if (mini == null) return null;
            SerializedObject so = new SerializedObject(mini);
            RectTransform layer = so.FindProperty("regionLayer").objectReferenceValue as RectTransform;
            RectTransform tracksRt = so.FindProperty("tracksContainer").objectReferenceValue as RectTransform;
            Image bg = so.FindProperty("regionBackgroundImage").objectReferenceValue as Image;
            if (layer == null) return null;
            MapPixelView view = layer.GetComponentInChildren<MapPixelView>(true);
            if (view == null)
            {
                GameObject go = new GameObject("MapArt", typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(go, "Add map art");
                RectTransform rt = (RectTransform)go.transform;
                rt.SetParent(layer, false);
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.SetSiblingIndex(bg != null && bg.transform.parent == layer ? bg.transform.GetSiblingIndex() + 1 : 0);
                GameObject imgGo = new GameObject("MapPixels", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
                imgGo.transform.SetParent(rt, false);
                view = go.AddComponent<MapPixelView>();
                view.Configure(map, imgGo.GetComponent<RawImage>(), tracksRt != null ? tracksRt.GetComponent<PixelTrackRenderer>() : null, bg);
            }
            else
            {
                Undo.RecordObject(view, "Map view");
                SerializedObject vso = new SerializedObject(view);
                vso.FindProperty("map").objectReferenceValue = map;
                if (vso.FindProperty("trackRenderer").objectReferenceValue == null && tracksRt != null)
                    vso.FindProperty("trackRenderer").objectReferenceValue = tracksRt.GetComponent<PixelTrackRenderer>();
                if (vso.FindProperty("legacyBackground").objectReferenceValue == null) vso.FindProperty("legacyBackground").objectReferenceValue = bg;
                vso.ApplyModifiedProperties();
                view.Redraw();
            }
            EditorUtility.SetDirty(view);
            EditorSceneManager.MarkSceneDirty(mini.gameObject.scene);
            return view;
        }

        /// <summary>
        /// Pushes the map to the open scene's mini-map: pins at the stations' positions (new pins for new stations,
        /// pins of deleted stations removed), a curve for every track with its Map Maker shape, the pixel map view.
        /// </summary>
        public static string SyncScene(MapDef map, List<StationDef> stations, List<TrackDef> tracks, bool quiet)
        {
            MiniMapWidgetView mini = FindMiniMap();
            if (mini == null) return "No mini-map in the open scene.";
            SerializedObject so = new SerializedObject(mini);
            MapStationPinView pinPrefab = so.FindProperty("stationPinPrefab").objectReferenceValue as MapStationPinView;
            RectTransform layer = so.FindProperty("regionLayer").objectReferenceValue as RectTransform;
            RectTransform pinsRt = (so.FindProperty("stationsContainer").objectReferenceValue as RectTransform) ?? layer;
            RectTransform tracksRt = (so.FindProperty("tracksContainer").objectReferenceValue as RectTransform) ?? layer;
            Sprite lineSprite = so.FindProperty("lineSprite").objectReferenceValue as Sprite;
            SerializedProperty pinsProp = so.FindProperty("preplacedStationPins");
            int moved = 0, added = 0, removed = 0, curvesMade = 0;

            // Pins
            Dictionary<StationDef, MapStationPinView> pinOf = new Dictionary<StationDef, MapStationPinView>();
            for (int i = pinsProp.arraySize - 1; i >= 0; i--)
            {
                MapStationPinView pin = pinsProp.GetArrayElementAtIndex(i).objectReferenceValue as MapStationPinView;
                if (pin == null) { pinsProp.GetArrayElementAtIndex(i).objectReferenceValue = null; pinsProp.DeleteArrayElementAtIndex(i); continue; }
                if (pin.Station == null) // its station was deleted
                {
                    pinsProp.GetArrayElementAtIndex(i).objectReferenceValue = null;
                    pinsProp.DeleteArrayElementAtIndex(i);
                    if (!PrefabUtility.IsPartOfPrefabInstance(pin.gameObject) || PrefabUtility.IsAddedGameObjectOverride(pin.gameObject)) Undo.DestroyObjectImmediate(pin.gameObject);
                    else pin.gameObject.SetActive(false);
                    removed++;
                    continue;
                }
                pinOf[pin.Station] = pin;
            }
            foreach (StationDef s in stations)
            {
                if (s == null) continue;
                if (!pinOf.TryGetValue(s, out MapStationPinView pin))
                {
                    if (pinPrefab == null || pinsRt == null) continue;
                    GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(pinPrefab.gameObject, pinsRt);
                    Undo.RegisterCreatedObjectUndo(go, "Place map pin");
                    go.name = $"Pin_{s.Id}";
                    pin = go.GetComponent<MapStationPinView>();
                    SerializedObject pso = new SerializedObject(pin);
                    pso.FindProperty("station").objectReferenceValue = s;
                    pso.ApplyModifiedPropertiesWithoutUndo();
                    pinsProp.arraySize++;
                    pinsProp.GetArrayElementAtIndex(pinsProp.arraySize - 1).objectReferenceValue = pin;
                    pinOf[s] = pin;
                    added++;
                }
                if (pin.PinRect.anchoredPosition != s.MapPosition)
                {
                    Undo.RecordObject(pin.PinRect, "Move pin");
                    pin.PinRect.anchoredPosition = s.MapPosition;
                    moved++;
                }
                pin.Bind(s, 0, null);
            }
            so.ApplyModifiedProperties();

            // Towns behind the pins, under the tracks
            if (layer != null)
            {
                RectTransform townsRt = MapTownView.EnsureLayer(layer, tracksRt);
                Dictionary<StationDef, MapTownView> townOf = new Dictionary<StationDef, MapTownView>();
                foreach (MapTownView t in townsRt.GetComponentsInChildren<MapTownView>(true))
                {
                    if (t.Station == null) Undo.DestroyObjectImmediate(t.gameObject); // its station was deleted
                    else townOf[t.Station] = t;
                }
                foreach (StationDef s in stations)
                {
                    if (s == null || s.MapTownSprites.Count == 0 || !pinOf.TryGetValue(s, out MapStationPinView at)) continue;
                    if (!townOf.TryGetValue(s, out MapTownView town))
                    {
                        town = MapTownView.Create(s, townsRt, map != null ? map.pixelSize : 2.5f);
                        Undo.RegisterCreatedObjectUndo(town.gameObject, "Place town");
                    }
                    town.Refresh(0, false, at.PinRect.anchoredPosition);
                    EditorUtility.SetDirty(town);
                }
            }

            // Tracks
            if (tracksRt != null)
            {
                Dictionary<TrackDef, MapTrackView> views = new Dictionary<TrackDef, MapTrackView>();
                foreach (MapTrackView v in tracksRt.GetComponentsInChildren<MapTrackView>(true))
                {
                    if (v.Track == null) // its track was deleted
                    {
                        if (!PrefabUtility.IsPartOfPrefabInstance(v.gameObject) || PrefabUtility.IsAddedGameObjectOverride(v.gameObject)) Undo.DestroyObjectImmediate(v.gameObject);
                        else v.gameObject.SetActive(false);
                        continue;
                    }
                    views[v.Track] = v;
                }
                foreach (TrackDef t in tracks)
                {
                    if (t == null || t.StationA == null || t.StationB == null) continue;
                    if (!pinOf.TryGetValue(t.StationA, out MapStationPinView pa) || !pinOf.TryGetValue(t.StationB, out MapStationPinView pb)) continue;
                    if (!views.TryGetValue(t, out MapTrackView view))
                    {
                        view = MapTrackView.Create(t, tracksRt, pa.PinRect, pb.PinRect, lineSprite, Mathf.Max(8f, t.MapLineThickness));
                        Undo.RegisterCreatedObjectUndo(view.gameObject, "Draw track");
                        curvesMade++;
                    }
                    CurvedTrackGraphic c = view.Curve;
                    Undo.RecordObject(c, "Track shape");
                    c.SetEnds(pa.PinRect, pb.PinRect);
                    if (c.Style == null && map != null && map.defaultTrackStyle != null) c.Style = map.defaultTrackStyle;
                    MapTrackShape.Apply(t, c);
                    EditorUtility.SetDirty(c);
                }
                CurvedTrackNetwork net = tracksRt.GetComponent<CurvedTrackNetwork>();
                if (net != null) net.Recompute();
                PixelTrackRenderer ptr = tracksRt.GetComponent<PixelTrackRenderer>();
                if (ptr != null) ptr.MarkDirty();
            }

            // Pixel map
            if (map != null) InstallView(map, mini);
            EditorSceneManager.MarkSceneDirty(mini.gameObject.scene);
            SceneView.RepaintAll();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            string report = $"Mini-map synced: {moved} pin(s) moved, {added} added, {removed} removed, {curvesMade} track curve(s) made.";
            if (!quiet) Debug.Log("[TrainIdle] " + report);
            return report;
        }

        // ------------------------------------------------------------------ Bake

        public static string BakePng(MapDef map)
        {
            if (map == null) return null;
            MapRaster r = new MapRaster();
            r.Render(map, MapTextureSource.Shared);
            Texture2D t = new Texture2D(r.Width, r.Height, TextureFormat.RGBA32, false);
            t.SetPixels32(r.Pixels);
            t.Apply(false);
            ParallaxContent.EnsureFolder(BakeDir);
            string path = $"{BakeDir}/{map.name}_baked.png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            Debug.Log($"[TrainIdle] Map baked to {path} ({r.Width}×{r.Height} px, pixel size {r.PixelSize}). Tracks and stations are not in it.");
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            return path;
        }
    }
}
