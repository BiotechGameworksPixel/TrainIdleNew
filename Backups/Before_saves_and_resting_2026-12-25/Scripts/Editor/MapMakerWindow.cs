using System.Collections.Generic;
using System.Linq;
using TrainIdle.Data;
using TrainIdle.Game;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// TrainIdle ▸ Map ▸ Map Maker. Draw the region map and its rail network in one place:
    /// stations, curved tracks with travel times, biome / region areas with wobbly borders, lakes, rivers and roads,
    /// any sprites (trees, mountains, towns…) with a scatter brush, and names — all shown as the game's pixel art at
    /// the map's Pixel Size. Changes are saved to the MapDef / StationDef / TrackDef assets and pushed to the scene's
    /// mini-map (Live sync). Undo works for everything except creating / deleting assets.
    /// </summary>
    public sealed partial class MapMakerWindow : EditorWindow
    {
        private enum Tool { Select, Station, Track, Area, Water, Line, Prop, Erase, Label }
        private enum Sel { None, Station, Track, Area, Line, Prop, Label }

        private static readonly (Tool tool, string label, string key, string tip)[] Tools =
        {
            (Tool.Select, "Select", "V", "Select and move anything. Drag points of the selected area / line. Shift+click an edge to add a point, right-click a point to delete it."),
            (Tool.Station, "Station", "S", "Click to add a station (makes a StationDef). Drag stations to move them."),
            (Tool.Track, "Track", "T", "Click one station, then another, to join them with a track (makes a TrackDef)."),
            (Tool.Area, "Biome", "B", "Click points to outline a biome / region area. Click the first point, double-click or press Enter to finish."),
            (Tool.Water, "Water", "W", "Outline a lake / sea the same way."),
            (Tool.Line, "River", "R", "Click points for a river, road or path. Double-click or Enter to finish."),
            (Tool.Prop, "Sprites", "P", "Place sprites from the palette (click), or paint them with the brush (drag). Drop any sprite from the Project here."),
            (Tool.Erase, "Erase", "E", "Drag to remove sprites under the brush."),
            (Tool.Label, "Name", "N", "Click to write a name on the map."),
        };

        [SerializeField] private MapDef map;
        [SerializeField] private Tool tool = Tool.Select;
        [SerializeField] private float zoom = 2f;
        [SerializeField] private Vector2 pan;
        [SerializeField] private bool liveSync = true;
        [SerializeField] private bool snapToPixels = true;
        [SerializeField] private bool showGrid, showAreas = true, showLines = true, showProps = true, showLabels = true, showStations = true, showTracks = true, showOutlines = true;
        [SerializeField] private float rightWidth = 330f;
        [SerializeField] private Vector2 rightScroll;
        // Brush
        [SerializeField] private bool brushMode;
        [SerializeField] private float brushRadius = 18f;
        [SerializeField] private float brushSpacing = 9f;
        [SerializeField] private float brushScaleMin = 0.85f, brushScaleMax = 1.15f;
        [SerializeField] private bool brushRandomFlip = true, brushAvoidWater = true, brushOutline;
        [SerializeField] private int brushLayer = 1;
        [SerializeField] private Biome brushOnlyOn = Biome.All;
        [SerializeField] private bool eraseOnlySelected;
        [SerializeField] private List<int> paletteSelection = new List<int> { 0 };

        // Selection
        private Sel sel = Sel.None;
        private int selIndex = -1;           // area / line / prop / label index
        private Object selDef;               // station / track
        private int dragPoint = -1, dragHandle = -1;
        private bool dragging;
        private Vector2 dragOffset;
        private readonly List<Vector2> drafting = new List<Vector2>();
        private StationDef trackStart;
        private Vector2 mouseMap;
        private double lastClickTime;

        // Data
        private List<StationDef> stations = new List<StationDef>();
        private List<TrackDef> tracks = new List<TrackDef>();
        private List<LocomotiveDef> locos = new List<LocomotiveDef>();
        private DefinitionDatabase database;
        private SerializedObject mapSO;
        private List<string> problems = new List<string>();
        private readonly List<Object> problemTargets = new List<Object>();

        // Drawing
        private readonly MapRaster raster = new MapRaster();
        private Texture2D mapTex, trackTex;
        private int rasterVersion = -1;
        private float rasterPixelSize;
        private int trackHash;
        private Rect canvas;
        private readonly Dictionary<TrackDef, (Vector2 a, Vector2 p1, Vector2 p2, Vector2 b)> curves = new Dictionary<TrackDef, (Vector2, Vector2, Vector2, Vector2)>();
        private readonly List<Vector2> tmpPts = new List<Vector2>();
        private readonly List<float> tmpDist = new List<float>();
        private readonly List<Vector2> outlineTmp = new List<Vector2>();

        [MenuItem("TrainIdle/Map/Map Maker", priority = 290)]
        public static void Open()
        {
            MapMakerWindow w = GetWindow<MapMakerWindow>();
            w.titleContent = new GUIContent("Map Maker");
            w.minSize = new Vector2(980f, 560f);
            w.Show();
        }

        // ------------------------------------------------------------------ Lifecycle

        private void OnEnable()
        {
            if (map == null) map = MapContent.FindDefaultMap();
            RefreshDefs();
            Undo.undoRedoPerformed += OnUndoRedo;
            wantsMouseMove = true;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
            if (mapTex != null) DestroyImmediate(mapTex);
            if (trackTex != null) DestroyImmediate(trackTex);
        }

        private void OnFocus() => RefreshDefs();

        private void OnUndoRedo()
        {
            if (map != null) map.MarkChanged();
            mapSO?.Update();
            trackHash = 0;
            if (liveSync) MapContent.SyncScene(map, stations, tracks, quiet: true);
            Repaint();
        }

        private void RefreshDefs()
        {
            stations = MapContent.LoadAll<StationDef>();
            tracks = MapContent.LoadAll<TrackDef>();
            locos = MapContent.LoadAll<LocomotiveDef>().OrderBy(l => l.BaseSpeed).ToList();
            database = MapContent.LoadAll<DefinitionDatabase>().FirstOrDefault();
            trackHash = 0;
            Validate();
        }

        private void Changed(string what = null)
        {
            if (map == null) return;
            EditorUtility.SetDirty(map);
            map.MarkChanged();
            trackHash = 0;
            if (liveSync) MapContent.SyncScene(map, stations, tracks, quiet: true);
            Repaint();
        }

        // ------------------------------------------------------------------ GUI root

        private void OnGUI()
        {
            if (map != null && (mapSO == null || mapSO.targetObject != map)) mapSO = new SerializedObject(map);
            DrawToolbar();
            if (map == null)
            {
                GUILayout.Space(30f);
                EditorGUILayout.HelpBox("No map yet. Make one from the current mini-map (keeps its look, stations and tracks) or start empty.", MessageType.Info);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Make map from the current mini-map", GUILayout.Height(28f))) { map = MapContent.CreateFromScene(); RefreshDefs(); }
                if (GUILayout.Button("New empty map", GUILayout.Height(28f))) { map = MapContent.CreateEmpty(); RefreshDefs(); }
                EditorGUILayout.EndHorizontal();
                return;
            }
            float top = 22f;
            Rect left = new Rect(0f, top, 92f, position.height - top);
            Rect right = new Rect(position.width - rightWidth, top, rightWidth, position.height - top);
            canvas = new Rect(left.xMax, top, right.x - left.xMax, position.height - top - 20f);
            DrawToolColumn(left);
            DrawCanvas();
            DrawStatusBar(new Rect(canvas.x, canvas.yMax, canvas.width, 20f));
            GUILayout.BeginArea(right);
            rightScroll = EditorGUILayout.BeginScrollView(rightScroll);
            mapSO.Update();
            DrawInspector();
            EditorGUILayout.EndScrollView();
            GUILayout.EndArea();
            EditorGUI.DrawRect(new Rect(right.x - 1f, top, 1f, right.height), new Color(0f, 0f, 0f, 0.4f));
            HandleKeys();
        }

        private void DrawToolbar()
        {
            GUILayout.BeginHorizontal(EditorStyles.toolbar);
            MapDef nm = (MapDef)EditorGUILayout.ObjectField(map, typeof(MapDef), false, GUILayout.Width(200f));
            if (nm != map) { map = nm; mapSO = null; rasterVersion = -1; ClearSelection(); }
            if (map != null)
            {
                GUILayout.Space(8f);
                GUILayout.Label(new GUIContent("Pixel size", "Map units per pixel. Bigger = chunkier pixel art. Everything is redrawn on this grid, tracks too."), GUILayout.Width(58f));
                float ps = GUILayout.HorizontalSlider(map.pixelSize, 0.5f, 6f, GUILayout.Width(110f));
                ps = Mathf.Round(ps * 4f) / 4f;
                float typed = EditorGUILayout.FloatField(ps, EditorStyles.toolbarTextField, GUILayout.Width(36f));
                if (!Mathf.Approximately(typed, map.pixelSize))
                {
                    Undo.RecordObject(map, "Pixel size");
                    map.pixelSize = Mathf.Clamp(typed, 0.25f, 16f);
                    Changed();
                }
                GUILayout.Space(8f);
                snapToPixels = GUILayout.Toggle(snapToPixels, new GUIContent("Snap", "Snap positions to the pixel grid"), EditorStyles.toolbarButton);
                showGrid = GUILayout.Toggle(showGrid, new GUIContent("Grid", "Show the pixel grid (G)"), EditorStyles.toolbarButton);
                showOutlines = GUILayout.Toggle(showOutlines, new GUIContent("Outlines", "Show area / line outlines over the art"), EditorStyles.toolbarButton);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(new GUIContent("Frame", "Fit the map in the view (F)"), EditorStyles.toolbarButton)) FrameAll();
                liveSync = GUILayout.Toggle(liveSync, new GUIContent("Live sync", "Push every change to the mini-map in the open scene right away"), EditorStyles.toolbarButton);
                if (GUILayout.Button(new GUIContent("Sync scene", "Update the mini-map in the open scene: pins, tracks and the pixel map"), EditorStyles.toolbarButton))
                    ShowNotification(new GUIContent(MapContent.SyncScene(map, stations, tracks, quiet: false)));
                if (GUILayout.Button(new GUIContent("Bake PNG", "Save the map art as a PNG (e.g. for the store page or to paint over)"), EditorStyles.toolbarButton))
                    MapContent.BakePng(map);
                if (GUILayout.Button(new GUIContent("Check", "Run the map checks"), EditorStyles.toolbarButton)) { Validate(); sel = Sel.None; }
            }
            GUILayout.EndHorizontal();
        }

        private void DrawToolColumn(Rect r)
        {
            GUILayout.BeginArea(new Rect(r.x + 4f, r.y + 4f, r.width - 8f, r.height - 8f));
            foreach (var t in Tools)
            {
                bool on = tool == t.tool;
                Color bg = GUI.backgroundColor;
                if (on) GUI.backgroundColor = new Color(0.45f, 0.75f, 1f);
                if (GUILayout.Button(new GUIContent($"{t.label}  ({t.key})", t.tip), GUILayout.Height(26f))) SetTool(t.tool);
                GUI.backgroundColor = bg;
            }
            GUILayout.Space(10f);
            GUILayout.Label("Show", EditorStyles.miniBoldLabel);
            bool changed = false;
            changed |= ToggleSmall(ref showAreas, "Areas");
            changed |= ToggleSmall(ref showLines, "Rivers");
            changed |= ToggleSmall(ref showProps, "Sprites");
            changed |= ToggleSmall(ref showLabels, "Names");
            ToggleSmall(ref showTracks, "Tracks");
            ToggleSmall(ref showStations, "Stations");
            if (changed) rasterVersion = -1;
            GUILayout.EndArea();
        }

        private static bool ToggleSmall(ref bool v, string label)
        {
            bool n = GUILayout.Toggle(v, label, EditorStyles.miniButton);
            if (n == v) return false;
            v = n;
            return true;
        }

        private void SetTool(Tool t)
        {
            tool = t;
            drafting.Clear();
            trackStart = null;
            Repaint();
        }

        private void DrawStatusBar(Rect r)
        {
            EditorGUI.DrawRect(r, new Color(0.16f, 0.16f, 0.16f));
            string hint = Tools.First(t => t.tool == tool).tip;
            if (tool == Tool.Track && trackStart != null) hint = $"From {trackStart.DisplayName}: click the other station (Esc to cancel).";
            if ((tool == Tool.Area || tool == Tool.Water || tool == Tool.Line) && drafting.Count > 0) hint = $"{drafting.Count} point(s). Enter / double-click to finish, Esc to cancel, Backspace removes the last point.";
            Vector2Int px = map.PixelDims;
            GUI.Label(new Rect(r.x + 6f, r.y + 2f, r.width - 220f, 18f), hint, EditorStyles.miniLabel);
            GUI.Label(new Rect(r.xMax - 210f, r.y + 2f, 205f, 18f), $"({mouseMap.x:0}, {mouseMap.y:0})  ·  {px.x}×{px.y} px  ·  {zoom:0.#}×", EditorStyles.miniLabel);
        }

        // ------------------------------------------------------------------ Canvas

        private Vector2 M2S(Vector2 m) => canvas.center + pan + new Vector2(m.x, -m.y) * zoom;

        private Vector2 S2M(Vector2 s)
        {
            Vector2 d = (s - canvas.center - pan) / zoom;
            return new Vector2(d.x, -d.y);
        }

        private Vector2 Snap(Vector2 m)
        {
            if (!snapToPixels || map == null) return m;
            float ps = map.pixelSize;
            Vector2 o = -map.size * 0.5f;
            return o + new Vector2(Mathf.Round((m.x - o.x) / ps), Mathf.Round((m.y - o.y) / ps)) * ps;
        }

        private void FrameAll()
        {
            if (map == null) return;
            zoom = Mathf.Max(0.25f, Mathf.Min((canvas.width - 40f) / map.size.x, (canvas.height - 40f) / map.size.y));
            pan = Vector2.zero;
            Repaint();
        }

        [System.NonSerialized] private bool framedOnce;

        private void DrawCanvas()
        {
            Event e = Event.current;
            if (zoom <= 0f || float.IsNaN(zoom)) zoom = 2f;
            if (!framedOnce && canvas.width > 50f) { framedOnce = true; FrameAll(); }
            if (e.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(canvas, new Color(0.13f, 0.13f, 0.14f));
                EnsureMapTexture();
                EnsureTrackTexture();
                GUI.BeginClip(canvas);
                Vector2 off = canvas.position;
                Rect mr = MapScreenRect();
                mr.position -= off;
                if (mapTex != null) GUI.DrawTexture(mr, mapTex, ScaleMode.StretchToFill, false);
                if (showTracks && trackTex != null) GUI.DrawTexture(mr, trackTex, ScaleMode.StretchToFill, true);
                if (showGrid && map.pixelSize * zoom >= 4f) DrawGrid(mr);
                GUI.EndClip();
                DrawOverlays();
            }
            HandleCanvasInput();
        }

        private Rect MapScreenRect()
        {
            Vector2 a = M2S(new Vector2(-map.size.x * 0.5f, map.size.y * 0.5f));
            Vector2 b = M2S(new Vector2(map.size.x * 0.5f, -map.size.y * 0.5f));
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        private void DrawGrid(Rect mr)
        {
            Vector2Int d = map.PixelDims;
            Color c = new Color(0f, 0f, 0f, 0.12f);
            float sx = mr.width / d.x, sy = mr.height / d.y;
            for (int x = 1; x < d.x; x++) EditorGUI.DrawRect(new Rect(mr.x + x * sx, mr.y, 1f, mr.height), c);
            for (int y = 1; y < d.y; y++) EditorGUI.DrawRect(new Rect(mr.x, mr.y + y * sy, mr.width, 1f), c);
        }

        private void EnsureMapTexture()
        {
            if (map == null) return;
            if (mapTex != null && rasterVersion == map.version && Mathf.Approximately(rasterPixelSize, map.pixelSize)) return;
            rasterVersion = map.version;
            rasterPixelSize = map.pixelSize;
            raster.ShowAreas = showAreas; raster.ShowLines = showLines; raster.ShowProps = showProps; raster.ShowLabels = showLabels;
            raster.Render(map, MapTextureSource.Shared);
            if (mapTex == null || mapTex.width != raster.Width || mapTex.height != raster.Height)
            {
                if (mapTex != null) DestroyImmediate(mapTex);
                mapTex = new Texture2D(raster.Width, raster.Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            }
            mapTex.SetPixels32(raster.Pixels);
            mapTex.Apply(false);
            trackHash = 0;
        }

        // ------------------------------------------------------------------ Tracks (same shapes as the game)

        private void ComputeCurves()
        {
            curves.Clear();
            // Auto tangents: pair the tracks at each station so trains flow straight through (CurvedTrackNetwork rules).
            Dictionary<StationDef, List<(TrackDef t, bool atStart, Vector2 dir)>> nodes = new Dictionary<StationDef, List<(TrackDef, bool, Vector2)>>();
            foreach (TrackDef t in tracks)
            {
                if (t == null || t.StationA == null || t.StationB == null || t.StationA == t.StationB) continue;
                Vector2 ab = t.StationB.MapPosition - t.StationA.MapPosition;
                if (ab.sqrMagnitude < 1e-6f) continue;
                ab.Normalize();
                AddNode(nodes, t.StationA, (t, true, ab));
                AddNode(nodes, t.StationB, (t, false, -ab));
            }
            Dictionary<TrackDef, Vector2> ta = new Dictionary<TrackDef, Vector2>(), tb = new Dictionary<TrackDef, Vector2>();
            List<Vector2> dirs = new List<Vector2>();
            foreach (var kv in nodes)
            {
                var ends = kv.Value;
                int[] partner = new int[ends.Count];
                dirs.Clear();
                foreach (var e in ends) dirs.Add(e.dir);
                TrackCurveMath.PairThroughNode(dirs, 0.1f, partner);
                for (int i = 0; i < ends.Count; i++)
                {
                    bool paired = partner[i] >= 0;
                    Vector2 tan = TrackCurveMath.PairedTangent(ends[i].dir, paired ? ends[partner[i]].dir : Vector2.zero, paired);
                    if (ends[i].atStart) ta[ends[i].t] = tan; else tb[ends[i].t] = tan;
                }
            }
            foreach (TrackDef t in tracks)
            {
                if (t == null || t.StationA == null || t.StationB == null) continue;
                Vector2 a = t.StationA.MapPosition, b = t.StationB.MapPosition, p1, p2;
                MapCurveMode mode = t.UseMapShape ? t.CurveMode : MapCurveMode.Auto;
                float tension = t.UseMapShape ? t.CurveTension : 0.35f, bend = t.UseMapShape ? t.CurveBend : 0f;
                switch (mode)
                {
                    case MapCurveMode.Straight: TrackCurveMath.ControlPoints(a, b, Vector2.zero, Vector2.zero, 1f / 3f, bend, out p1, out p2); break;
                    case MapCurveMode.Manual: p1 = a + t.HandleA; p2 = b + t.HandleB; break;
                    default:
                        ta.TryGetValue(t, out Vector2 x); tb.TryGetValue(t, out Vector2 y);
                        TrackCurveMath.ControlPoints(a, b, x, y, tension, bend, out p1, out p2);
                        break;
                }
                curves[t] = (a, p1, p2, b);
            }
        }

        private static void AddNode(Dictionary<StationDef, List<(TrackDef, bool, Vector2)>> nodes, StationDef s, (TrackDef, bool, Vector2) e)
        {
            if (!nodes.TryGetValue(s, out var l)) nodes[s] = l = new List<(TrackDef, bool, Vector2)>();
            l.Add(e);
        }

        private void EnsureTrackTexture()
        {
            int h = TrackHash();
            if (trackTex != null && h == trackHash) return;
            trackHash = h;
            ComputeCurves();
            Vector2Int d = map.PixelDims;
            Color32[] px = new Color32[d.x * d.y];
            float ps = map.pixelSize;
            Vector2 o = -map.size * 0.5f;
            foreach (var kv in curves)
            {
                TrackDef t = kv.Key;
                var c = kv.Value;
                TrackStyle st = t.MapStyle != null ? t.MapStyle : map.defaultTrackStyle;
                TrackCurveMath.Sample((c.a - o) / ps, (c.p1 - o) / ps, (c.p2 - o) / ps, (c.b - o) / ps, 1.5f, tmpPts, tmpDist);
                Color tint = st != null ? st.tint : Color.white;
                if (t.CustomMapColor.a > 0.01f) tint *= t.CustomMapColor;
                PixelTrackRaster.Draw(px, null, d.x, d.y, tmpPts, tmpDist, Pattern(st), tint, st == null || st.fitWholeTiles,
                    st != null ? st.underlayPixels : 0, st != null ? st.underlayColor : Color.clear);
            }
            if (trackTex == null || trackTex.width != d.x || trackTex.height != d.y)
            {
                if (trackTex != null) DestroyImmediate(trackTex);
                trackTex = new Texture2D(d.x, d.y, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            }
            trackTex.SetPixels32(px);
            trackTex.Apply(false);
        }

        private static PixelTrackRaster.Pattern Pattern(TrackStyle st)
        {
            Sprite s = st != null ? st.pattern : null;
            if (s == null || !MapTextureSource.Shared.GetPixels(s.texture, out Color32[] all, out int tw, out int th))
                return new PixelTrackRaster.Pattern { Pixels = null, Width = 6, Height = 3 };
            Rect r = s.textureRect;
            int x0 = Mathf.RoundToInt(r.x), y0 = Mathf.RoundToInt(r.y), w = Mathf.Max(1, Mathf.RoundToInt(r.width)), h = Mathf.Max(1, Mathf.RoundToInt(r.height));
            Color32[] p = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) p[y * w + x] = all[(y0 + y) * tw + x0 + x];
            return new PixelTrackRaster.Pattern { Pixels = p, Width = w, Height = h };
        }

        private int TrackHash()
        {
            unchecked
            {
                int h = 17 + map.version * 3 + Mathf.RoundToInt(map.pixelSize * 100f);
                foreach (TrackDef t in tracks)
                {
                    if (t == null) continue;
                    h = h * 31 + t.GetInstanceID();
                    if (t.StationA != null) h = h * 31 + t.StationA.MapPosition.GetHashCode();
                    if (t.StationB != null) h = h * 31 + t.StationB.MapPosition.GetHashCode();
                    h = h * 31 + (int)t.CurveMode + (t.UseMapShape ? 7 : 0);
                    h = h * 31 + t.CurveTension.GetHashCode() + t.CurveBend.GetHashCode() * 3 + t.HandleA.GetHashCode() * 5 + t.HandleB.GetHashCode() * 7;
                    h = h * 31 + (t.MapStyle != null ? t.MapStyle.GetInstanceID() : 0);
                }
                return h;
            }
        }

        private void SampleCurve(TrackDef t, List<Vector2> into)
        {
            into.Clear();
            if (!curves.TryGetValue(t, out var c)) return;
            TrackCurveMath.Sample(c.a, c.p1, c.p2, c.b, 2f, into, tmpDist);
        }

        // ------------------------------------------------------------------ Overlays

        private void DrawOverlays()
        {
            GUI.BeginClip(canvas);
            Vector2 off = canvas.position;
            Handles.BeginGUI();

            // Area / line outlines
            if (showOutlines)
            {
                for (int i = 0; i < map.areas.Count; i++)
                {
                    MapArea a = map.areas[i];
                    if (a == null || a.hidden || a.points.Count < 2) continue;
                    bool selected = sel == Sel.Area && selIndex == i;
                    MapGeometry.Outline(a.points, a.smooth, 8, outlineTmp);
                    Color c = selected ? new Color(1f, 0.9f, 0.3f, 1f) : (a.kind == MapAreaKind.Water ? new Color(0.6f, 0.85f, 1f, 0.5f) : new Color(1f, 1f, 1f, 0.35f));
                    DrawPoly(outlineTmp, true, c, selected ? 2.5f : 1.2f, off);
                }
                for (int i = 0; i < map.lines.Count; i++)
                {
                    MapLine l = map.lines[i];
                    if (l == null || l.hidden || l.points.Count < 2) continue;
                    bool selected = sel == Sel.Line && selIndex == i;
                    MapGeometry.Path(l.points, l.smooth, 8, outlineTmp);
                    DrawPoly(outlineTmp, false, selected ? new Color(1f, 0.9f, 0.3f, 1f) : new Color(0.7f, 0.9f, 1f, 0.35f), selected ? 2.5f : 1f, off);
                }
            }

            // Selected area / line points
            List<Vector2> pts = SelectedPoints();
            if (pts != null)
                for (int i = 0; i < pts.Count; i++)
                {
                    Vector2 s = M2S(pts[i]) - off;
                    EditorGUI.DrawRect(new Rect(s.x - 4f, s.y - 4f, 8f, 8f), i == dragPoint ? new Color(1f, 0.85f, 0.2f) : Color.white);
                    EditorGUI.DrawRect(new Rect(s.x - 3f, s.y - 3f, 6f, 6f), new Color(0.2f, 0.2f, 0.2f));
                }

            // Selected prop / label box
            if (sel == Sel.Prop && selIndex >= 0 && selIndex < map.props.Count)
                DrawBox(MapRaster.PropRect(map, map.props[selIndex]), new Color(1f, 0.9f, 0.3f), off);
            if (sel == Sel.Label && selIndex >= 0 && selIndex < map.labels.Count)
                DrawBox(LabelRect(map.labels[selIndex]), new Color(1f, 0.9f, 0.3f), off);

            // Tracks: selected outline + manual handles
            if (showTracks && sel == Sel.Track && selDef is TrackDef st && curves.TryGetValue(st, out var cv))
            {
                SampleCurve(st, tmpPts);
                DrawPoly(tmpPts, false, new Color(1f, 1f, 1f, 0.9f), 4f, off);
                Vector2 a = M2S(cv.a) - off, b = M2S(cv.b) - off, h1 = M2S(cv.p1) - off, h2 = M2S(cv.p2) - off;
                Handles.color = new Color(1f, 0.8f, 0.3f, 0.9f);
                Handles.DrawAAPolyLine(1.5f, a, h1);
                Handles.DrawAAPolyLine(1.5f, b, h2);
                Handles.DrawSolidDisc(h1, Vector3.forward, 5f);
                Handles.DrawSolidDisc(h2, Vector3.forward, 5f);
            }

            // Track being drawn
            if (tool == Tool.Track && trackStart != null)
            {
                Handles.color = new Color(1f, 1f, 1f, 0.8f);
                Handles.DrawDottedLine(M2S(trackStart.MapPosition) - off, M2S(mouseMap) - off, 4f);
            }

            // Area / line being drawn
            if (drafting.Count > 0)
            {
                List<Vector2> preview = new List<Vector2>(drafting) { mouseMap };
                DrawPoly(preview, tool != Tool.Line && drafting.Count > 1, new Color(1f, 0.9f, 0.3f), 2f, off);
                foreach (Vector2 p in drafting) { Vector2 s = M2S(p) - off; EditorGUI.DrawRect(new Rect(s.x - 3f, s.y - 3f, 6f, 6f), Color.white); }
            }

            // Stations
            if (showStations)
            {
                GUIStyle label = new GUIStyle(EditorStyles.whiteMiniLabel) { alignment = TextAnchor.UpperCenter };
                foreach (StationDef s in stations)
                {
                    if (s == null) continue;
                    Vector2 p = M2S(s.MapPosition) - off;
                    bool selected = sel == Sel.Station && selDef == s;
                    bool isStart = trackStart == s;
                    Handles.color = new Color(0f, 0f, 0f, 0.6f);
                    Handles.DrawSolidDisc(p, Vector3.forward, 7f);
                    Handles.color = selected || isStart ? new Color(1f, 0.85f, 0.25f) : (s.MapPinColor.a > 0.01f ? s.MapPinColor : Color.white);
                    Handles.DrawSolidDisc(p, Vector3.forward, 5f);
                    Rect lr = new Rect(p.x - 70f, p.y + 7f, 140f, 16f);
                    GUI.Label(new Rect(lr.x + 1f, lr.y + 1f, lr.width, lr.height), s.DisplayName, ShadowStyle(label));
                    GUI.Label(lr, s.DisplayName, label);
                }
            }

            // Brush circle
            if ((tool == Tool.Prop && brushMode) || tool == Tool.Erase)
            {
                Handles.color = tool == Tool.Erase ? new Color(1f, 0.4f, 0.4f, 0.8f) : new Color(0.6f, 1f, 0.6f, 0.8f);
                Handles.DrawWireDisc(M2S(mouseMap) - off, Vector3.forward, brushRadius * zoom);
            }
            Handles.EndGUI();
            GUI.EndClip();
        }

        private static GUIStyle shadowStyle;

        private static GUIStyle ShadowStyle(GUIStyle baseStyle)
        {
            if (shadowStyle == null) shadowStyle = new GUIStyle(baseStyle);
            shadowStyle.alignment = baseStyle.alignment;
            shadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            return shadowStyle;
        }

        private void DrawPoly(List<Vector2> mapPts, bool closed, Color c, float width, Vector2 off)
        {
            if (mapPts.Count < 2) return;
            Vector3[] s = new Vector3[mapPts.Count + (closed ? 1 : 0)];
            for (int i = 0; i < mapPts.Count; i++) s[i] = M2S(mapPts[i]) - off;
            if (closed) s[s.Length - 1] = s[0];
            Handles.color = c;
            Handles.DrawAAPolyLine(width, s);
        }

        private void DrawBox(Rect mapRect, Color c, Vector2 off)
        {
            Vector2 a = M2S(new Vector2(mapRect.xMin, mapRect.yMax)) - off, b = M2S(new Vector2(mapRect.xMax, mapRect.yMin)) - off;
            Handles.color = c;
            Handles.DrawAAPolyLine(1.5f, a, new Vector3(b.x, a.y), b, new Vector3(a.x, b.y), a);
        }

        private Rect LabelRect(MapLabel l)
        {
            Vector2 s = MapRaster.TextSize(map, l.text, l.size) + Vector2.one * map.pixelSize * 2f;
            return new Rect(l.position - s * 0.5f, s);
        }

        private List<Vector2> SelectedPoints()
        {
            if (sel == Sel.Area && selIndex >= 0 && selIndex < map.areas.Count) return map.areas[selIndex].points;
            if (sel == Sel.Line && selIndex >= 0 && selIndex < map.lines.Count) return map.lines[selIndex].points;
            return null;
        }

        // ------------------------------------------------------------------ Input

        private void HandleCanvasInput()
        {
            Event e = Event.current;
            bool inside = canvas.Contains(e.mousePosition);
            if (inside || dragging) mouseMap = S2M(e.mousePosition);
            if (e.type == EventType.MouseMove && inside) Repaint();

            // Zoom / pan
            if (e.type == EventType.ScrollWheel && inside)
            {
                Vector2 before = S2M(e.mousePosition);
                zoom = Mathf.Clamp(zoom * (e.delta.y > 0f ? 1f / 1.15f : 1.15f), 0.2f, 40f);
                Vector2 after = M2S(before);
                pan += e.mousePosition - after;
                e.Use();
                return;
            }
            if (e.type == EventType.MouseDrag && (e.button == 2 || (e.button == 0 && e.alt)))
            {
                pan += e.delta;
                e.Use();
                return;
            }

            // Drag & drop sprites onto the map = place them
            if ((e.type == EventType.DragUpdated || e.type == EventType.DragPerform) && inside)
            {
                List<Sprite> dropped = SpritesFrom(DragAndDrop.objectReferences);
                if (dropped.Count > 0)
                {
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    if (e.type == EventType.DragPerform)
                    {
                        DragAndDrop.AcceptDrag();
                        Undo.RecordObject(map, "Place sprites");
                        Vector2 at = Snap(mouseMap);
                        foreach (Sprite s in dropped)
                        {
                            if (!map.palette.Contains(s)) map.palette.Add(s);
                            map.props.Add(new MapProp { sprite = s, position = at, layer = 1 });
                            at.x += s.rect.width * map.spriteUnits;
                        }
                        Select(Sel.Prop, map.props.Count - 1);
                        Changed();
                    }
                    e.Use();
                }
                return;
            }

            if (!inside && !dragging) return;
            switch (tool)
            {
                case Tool.Select: SelectInput(e); break;
                case Tool.Station: StationInput(e); break;
                case Tool.Track: TrackInput(e); break;
                case Tool.Area:
                case Tool.Water:
                case Tool.Line: DraftInput(e); break;
                case Tool.Prop: PropInput(e); break;
                case Tool.Erase: EraseInput(e); break;
                case Tool.Label: LabelInput(e); break;
            }
        }

        private void HandleKeys()
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || EditorGUIUtility.editingTextField) return;
            switch (e.keyCode)
            {
                case KeyCode.V: SetTool(Tool.Select); break;
                case KeyCode.S when !e.control && !e.command: SetTool(Tool.Station); break;
                case KeyCode.T: SetTool(Tool.Track); break;
                case KeyCode.B: SetTool(Tool.Area); break;
                case KeyCode.W: SetTool(Tool.Water); break;
                case KeyCode.R: SetTool(Tool.Line); break;
                case KeyCode.P: SetTool(Tool.Prop); break;
                case KeyCode.E: SetTool(Tool.Erase); break;
                case KeyCode.N: SetTool(Tool.Label); break;
                case KeyCode.G: showGrid = !showGrid; break;
                case KeyCode.F: FrameAll(); break;
                case KeyCode.Escape: drafting.Clear(); trackStart = null; if (tool == Tool.Select) ClearSelection(); break;
                case KeyCode.Return:
                case KeyCode.KeypadEnter: FinishDraft(); break;
                case KeyCode.Backspace when drafting.Count > 0: drafting.RemoveAt(drafting.Count - 1); break;
                case KeyCode.Delete:
                case KeyCode.Backspace: DeleteSelection(); break;
                case KeyCode.D when e.control || e.command: DuplicateSelection(); break;
                default: return;
            }
            e.Use();
            Repaint();
        }

        // --- Select tool

        private void SelectInput(Event e)
        {
            if (e.type == EventType.MouseDown && e.button == 1)
            {
                // Right-click a point of the selected area / line: delete it
                int pi = PointUnderMouse();
                List<Vector2> pts = SelectedPoints();
                if (pi >= 0 && pts != null && pts.Count > (sel == Sel.Area ? 3 : 2))
                {
                    Undo.RecordObject(map, "Delete point");
                    pts.RemoveAt(pi);
                    Changed();
                    e.Use();
                }
                return;
            }
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                dragPoint = dragHandle = -1;
                // 1. Handles / points of the current selection
                if (sel == Sel.Track && selDef is TrackDef t && t.CurveMode == MapCurveMode.Manual && t.UseMapShape && curves.TryGetValue(t, out var c))
                {
                    if (Vector2.Distance(M2S(c.p1), e.mousePosition) < 8f) dragHandle = 0;
                    else if (Vector2.Distance(M2S(c.p2), e.mousePosition) < 8f) dragHandle = 1;
                    if (dragHandle >= 0) { dragging = true; e.Use(); return; }
                }
                List<Vector2> pts = SelectedPoints();
                if (pts != null)
                {
                    int pi = PointUnderMouse();
                    if (pi >= 0) { dragPoint = pi; dragging = true; Undo.RecordObject(map, "Move point"); e.Use(); return; }
                    if (e.shift)
                    {
                        bool closed = sel == Sel.Area;
                        int edge = MapGeometry.NearestEdge(pts, mouseMap, closed, out float d);
                        if (edge >= 0 && d * zoom < 10f)
                        {
                            Undo.RecordObject(map, "Add point");
                            pts.Insert(edge + 1, Snap(mouseMap));
                            dragPoint = edge + 1;
                            dragging = true;
                            Changed();
                            e.Use();
                            return;
                        }
                    }
                }
                // 2. Pick
                Pick(e.mousePosition, out Sel kind, out int index, out Object def);
                if (kind == Sel.Station) Select(def as StationDef);
                else if (kind == Sel.Track) Select(def as TrackDef);
                else Select(kind, index);
                if (kind != Sel.None && kind != Sel.Track)
                {
                    dragging = true;
                    dragOffset = ItemPosition() - mouseMap;
                    RecordForDrag();
                }
                e.Use();
                return;
            }
            if (e.type == EventType.MouseDrag && e.button == 0 && dragging)
            {
                Vector2 m = Snap(mouseMap);
                if (dragHandle >= 0 && selDef is TrackDef t && curves.TryGetValue(t, out var c))
                {
                    SerializedObject so = new SerializedObject(t);
                    if (dragHandle == 0) so.FindProperty("handleA").vector2Value = mouseMap - c.a;
                    else so.FindProperty("handleB").vector2Value = mouseMap - c.b;
                    so.ApplyModifiedProperties();
                    trackHash = 0;
                    if (liveSync) MapContent.SyncScene(map, stations, tracks, quiet: true);
                }
                else if (dragPoint >= 0 && SelectedPoints() is List<Vector2> pts && dragPoint < pts.Count)
                {
                    pts[dragPoint] = m;
                    map.MarkChanged();
                    EditorUtility.SetDirty(map);
                }
                else MoveItemTo(Snap(mouseMap + dragOffset));
                e.Use();
                Repaint();
                return;
            }
            if (e.type == EventType.MouseUp && e.button == 0 && dragging)
            {
                dragging = false;
                dragPoint = dragHandle = -1;
                Changed();
                e.Use();
            }
        }

        private int PointUnderMouse()
        {
            List<Vector2> pts = SelectedPoints();
            if (pts == null) return -1;
            for (int i = pts.Count - 1; i >= 0; i--)
                if (Vector2.Distance(M2S(pts[i]), Event.current.mousePosition) < 7f) return i;
            return -1;
        }

        private void Pick(Vector2 screen, out Sel kind, out int index, out Object def)
        {
            kind = Sel.None; index = -1; def = null;
            Vector2 m = S2M(screen);
            if (showStations)
                foreach (StationDef s in stations)
                    if (s != null && Vector2.Distance(M2S(s.MapPosition), screen) < 8f) { kind = Sel.Station; def = s; return; }
            if (showLabels)
                for (int i = map.labels.Count - 1; i >= 0; i--)
                    if (map.labels[i] != null && !map.labels[i].locked && !map.labels[i].hidden && LabelRect(map.labels[i]).Contains(m)) { kind = Sel.Label; index = i; return; }
            if (showProps)
            {
                // Top-most first: the reverse of the draw order.
                for (int layer = 2; layer >= 0; layer--)
                {
                    int best = -1; float bestY = float.MaxValue;
                    for (int i = 0; i < map.props.Count; i++)
                    {
                        MapProp p = map.props[i];
                        if (p == null || p.sprite == null || p.hidden || p.locked || p.layer != layer) continue;
                        if (!MapRaster.PropRect(map, p).Contains(m)) continue;
                        if (p.position.y < bestY || best < 0) { bestY = p.position.y; best = i; }
                    }
                    if (best >= 0) { kind = Sel.Prop; index = best; return; }
                }
            }
            if (showTracks)
            {
                float bestD = 6f / zoom;
                foreach (TrackDef t in tracks)
                {
                    if (t == null) continue;
                    SampleCurve(t, tmpPts);
                    for (int i = 0; i < tmpPts.Count - 1; i++)
                    {
                        float d = MapGeometry.DistanceToSegment(m, tmpPts[i], tmpPts[i + 1], out _);
                        if (d < bestD) { bestD = d; kind = Sel.Track; def = t; }
                    }
                }
                if (kind == Sel.Track) return;
            }
            if (showLines)
                for (int i = map.lines.Count - 1; i >= 0; i--)
                {
                    MapLine l = map.lines[i];
                    if (l == null || l.hidden || l.locked || l.points.Count < 2) continue;
                    MapGeometry.Path(l.points, l.smooth, 8, outlineTmp);
                    if (MapGeometry.NearestEdge(outlineTmp, m, false, out float d) >= 0 && d * zoom < 6f) { kind = Sel.Line; index = i; return; }
                }
            if (showAreas)
                for (int i = map.areas.Count - 1; i >= 0; i--)
                {
                    MapArea a = map.areas[i];
                    if (a == null || a.hidden || a.locked || a.points.Count < 3) continue;
                    if (MapGeometry.Contains(MapGeometry.Outline(a.points, a.smooth, 8, outlineTmp), m)) { kind = Sel.Area; index = i; return; }
                }
        }

        private Vector2 ItemPosition()
        {
            switch (sel)
            {
                case Sel.Station: return ((StationDef)selDef).MapPosition;
                case Sel.Prop: return map.props[selIndex].position;
                case Sel.Label: return map.labels[selIndex].position;
                case Sel.Area: return map.areas[selIndex].points.Count > 0 ? map.areas[selIndex].points[0] : Vector2.zero;
                case Sel.Line: return map.lines[selIndex].points.Count > 0 ? map.lines[selIndex].points[0] : Vector2.zero;
            }
            return mouseMap;
        }

        private void RecordForDrag()
        {
            if (sel == Sel.Station) Undo.RecordObject(selDef, "Move station");
            else Undo.RecordObject(map, "Move");
        }

        private void MoveItemTo(Vector2 p)
        {
            switch (sel)
            {
                case Sel.Station:
                {
                    StationDef s = (StationDef)selDef;
                    s.SetMapPositionInEditor(p);
                    EditorUtility.SetDirty(s);
                    trackHash = 0;
                    if (liveSync) MapContent.SyncScene(map, stations, tracks, quiet: true);
                    break;
                }
                case Sel.Prop: map.props[selIndex].position = p; break;
                case Sel.Label: map.labels[selIndex].position = p; break;
                case Sel.Area: Translate(map.areas[selIndex].points, p); break;
                case Sel.Line: Translate(map.lines[selIndex].points, p); break;
            }
            if (sel != Sel.Station) { map.MarkChanged(); EditorUtility.SetDirty(map); }
        }

        private static void Translate(List<Vector2> pts, Vector2 newFirst)
        {
            if (pts.Count == 0) return;
            Vector2 d = newFirst - pts[0];
            for (int i = 0; i < pts.Count; i++) pts[i] += d;
        }

        // --- Station tool

        private void StationInput(Event e)
        {
            if (e.type != EventType.MouseDown || e.button != 0) return;
            Pick(e.mousePosition, out Sel kind, out _, out Object def);
            if (kind == Sel.Station) { Select(def as StationDef); dragging = true; dragOffset = ((StationDef)def).MapPosition - mouseMap; Undo.RecordObject(def, "Move station"); SetTool(Tool.Select); e.Use(); return; }
            StationDef s = MapContent.CreateStation(map, Snap(mouseMap), database, stations);
            if (s != null) { RefreshDefs(); Select(s); Changed(); }
            e.Use();
        }

        // --- Track tool

        private void TrackInput(Event e)
        {
            if (e.type == EventType.MouseDown && e.button == 1) { trackStart = null; e.Use(); return; }
            if (e.type != EventType.MouseDown || e.button != 0) return;
            StationDef hit = null;
            foreach (StationDef s in stations)
                if (s != null && Vector2.Distance(M2S(s.MapPosition), e.mousePosition) < 9f) { hit = s; break; }
            if (hit == null)
            {
                // Click on empty ground with a start picked: make a new station there and connect it.
                if (trackStart != null && e.shift)
                {
                    hit = MapContent.CreateStation(map, Snap(mouseMap), database, stations);
                    RefreshDefs();
                }
                else { e.Use(); return; }
            }
            if (trackStart == null) { trackStart = hit; e.Use(); return; }
            if (hit == trackStart) { trackStart = null; e.Use(); return; }
            TrackDef existing = tracks.FirstOrDefault(t => t != null && ((t.StationA == trackStart && t.StationB == hit) || (t.StationA == hit && t.StationB == trackStart)));
            if (existing != null) { Select(existing); ShowNotification(new GUIContent("Those two are already joined.")); }
            else
            {
                TrackDef t = MapContent.CreateTrack(map, trackStart, hit, database, ReferenceLoco());
                RefreshDefs();
                Select(t);
                Changed();
            }
            trackStart = e.shift ? hit : null; // Shift: keep chaining from the new end
            e.Use();
        }

        // --- Area / water / line drafting

        private void DraftInput(Event e)
        {
            if (e.type == EventType.MouseDown && e.button == 1) { if (drafting.Count > 0) drafting.RemoveAt(drafting.Count - 1); e.Use(); return; }
            if (e.type != EventType.MouseDown || e.button != 0) return;
            Vector2 p = Snap(mouseMap);
            bool dbl = EditorApplication.timeSinceStartup - lastClickTime < 0.3;
            lastClickTime = EditorApplication.timeSinceStartup;
            if (dbl && drafting.Count >= 2) { FinishDraft(); e.Use(); return; }
            if (tool != Tool.Line && drafting.Count >= 3 && Vector2.Distance(M2S(drafting[0]), e.mousePosition) < 8f) { FinishDraft(); e.Use(); return; }
            drafting.Add(p);
            e.Use();
        }

        private void FinishDraft()
        {
            if (map == null) return;
            if (tool == Tool.Line && drafting.Count >= 2)
            {
                Undo.RecordObject(map, "Add river / road");
                MapLine l = new MapLine { name = $"River {map.lines.Count + 1}", points = new List<Vector2>(drafting) };
                map.lines.Add(l);
                drafting.Clear();
                Select(Sel.Line, map.lines.Count - 1);
                Changed();
                return;
            }
            if ((tool == Tool.Area || tool == Tool.Water) && drafting.Count >= 3)
            {
                Undo.RecordObject(map, "Add area");
                bool water = tool == Tool.Water;
                Biome b = water ? Biome.Coastal : Biome.Temperate;
                MapArea a = new MapArea
                {
                    name = water ? $"Lake {map.areas.Count(x => x.kind == MapAreaKind.Water) + 1}" : $"Area {map.areas.Count + 1}",
                    kind = water ? MapAreaKind.Water : MapAreaKind.Land,
                    biome = b,
                    fill = MapDef.BiomeColor(b, water ? MapAreaKind.Water : MapAreaKind.Land),
                    points = new List<Vector2>(drafting),
                    shore = water ? new Color(0.8f, 0.92f, 1f, 0.9f) : new Color(0f, 0f, 0f, 0f),
                    edgeWobble = water ? 1f : 1.5f,
                };
                if (MapGeometry.SignedArea(a.points) < 0f) a.points.Reverse();
                map.areas.Add(a);
                drafting.Clear();
                Select(Sel.Area, map.areas.Count - 1);
                Changed();
            }
        }

        // --- Sprites

        private void PropInput(Event e)
        {
            List<Sprite> picks = PaletteSprites();
            if (picks.Count == 0)
            {
                if (e.type == EventType.MouseDown && e.button == 0) { ShowNotification(new GUIContent("Add sprites to the palette first (right side), or drop one here.")); e.Use(); }
                return;
            }
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                Undo.RecordObject(map, brushMode ? "Paint sprites" : "Place sprite");
                if (brushMode) PaintAt(mouseMap, picks);
                else
                {
                    Sprite s = picks[Random.Range(0, picks.Count)];
                    map.props.Add(NewProp(s, Snap(mouseMap)));
                    Select(Sel.Prop, map.props.Count - 1);
                }
                dragging = brushMode;
                map.MarkChanged();
                e.Use();
                return;
            }
            if (e.type == EventType.MouseDrag && e.button == 0 && brushMode && dragging)
            {
                PaintAt(mouseMap, picks);
                map.MarkChanged();
                e.Use();
                Repaint();
                return;
            }
            if (e.type == EventType.MouseUp && e.button == 0) { dragging = false; Changed(); e.Use(); }
        }

        private MapProp NewProp(Sprite s, Vector2 p) => new MapProp
        {
            sprite = s,
            position = p,
            layer = brushLayer,
            outline = brushOutline,
            scale = Mathf.Approximately(brushScaleMin, brushScaleMax) ? brushScaleMin : 1f,
        };

        private void PaintAt(Vector2 center, List<Sprite> picks)
        {
            // A few tries per call; keep Spacing between sprites on the same layer.
            int tries = Mathf.Clamp(Mathf.RoundToInt(brushRadius * brushRadius / (brushSpacing * brushSpacing)), 1, 12);
            for (int k = 0; k < tries; k++)
            {
                Vector2 p = center + Random.insideUnitCircle * brushRadius;
                p = Snap(p);
                if (!map.Bounds.Contains(p)) continue;
                if (brushAvoidWater) { MapArea a = map.AreaAt(p); if (a != null && a.kind == MapAreaKind.Water) continue; }
                if (brushOnlyOn != Biome.All) { MapArea a = map.AreaAt(p, landOnly: true); if (a == null || (a.biome & brushOnlyOn) == 0) continue; }
                bool tooClose = false;
                foreach (MapProp q in map.props)
                    if (q != null && q.layer == brushLayer && (q.position - p).sqrMagnitude < brushSpacing * brushSpacing) { tooClose = true; break; }
                if (tooClose) continue;
                MapProp np = NewProp(picks[Random.Range(0, picks.Count)], p);
                np.scale = Random.Range(Mathf.Min(brushScaleMin, brushScaleMax), Mathf.Max(brushScaleMin, brushScaleMax));
                np.flipX = brushRandomFlip && Random.value < 0.5f;
                map.props.Add(np);
            }
            EditorUtility.SetDirty(map);
        }

        private void EraseInput(Event e)
        {
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && e.button == 0)
            {
                if (e.type == EventType.MouseDown) Undo.RecordObject(map, "Erase sprites");
                HashSet<Sprite> only = eraseOnlySelected ? new HashSet<Sprite>(PaletteSprites()) : null;
                int removed = map.props.RemoveAll(p => p != null && !p.locked && (p.position - mouseMap).sqrMagnitude < brushRadius * brushRadius && (only == null || only.Contains(p.sprite)));
                if (removed > 0) { map.MarkChanged(); EditorUtility.SetDirty(map); if (sel == Sel.Prop) ClearSelection(); }
                dragging = true;
                e.Use();
                Repaint();
            }
            else if (e.type == EventType.MouseUp && e.button == 0) { dragging = false; Changed(); e.Use(); }
        }

        private List<Sprite> PaletteSprites()
        {
            List<Sprite> r = new List<Sprite>();
            foreach (int i in paletteSelection)
                if (i >= 0 && i < map.palette.Count && map.palette[i] != null) r.Add(map.palette[i]);
            return r;
        }

        // --- Labels

        private void LabelInput(Event e)
        {
            if (e.type != EventType.MouseDown || e.button != 0) return;
            Undo.RecordObject(map, "Add name");
            MapArea area = map.AreaAt(mouseMap);
            map.labels.Add(new MapLabel { text = area != null ? area.name : "Name", position = Snap(mouseMap) });
            Select(Sel.Label, map.labels.Count - 1);
            Changed();
            e.Use();
        }

        // ------------------------------------------------------------------ Selection helpers

        private void ClearSelection() { sel = Sel.None; selIndex = -1; selDef = null; }

        private void Select(Sel kind, int index)
        {
            sel = kind; selIndex = index; selDef = null;
            GUI.FocusControl(null);
        }

        private void Select(StationDef s) { sel = s != null ? Sel.Station : Sel.None; selDef = s; selIndex = -1; GUI.FocusControl(null); }
        private void Select(TrackDef t) { sel = t != null ? Sel.Track : Sel.None; selDef = t; selIndex = -1; GUI.FocusControl(null); }

        private void DeleteSelection()
        {
            switch (sel)
            {
                case Sel.Area: Undo.RecordObject(map, "Delete area"); map.areas.RemoveAt(selIndex); break;
                case Sel.Line: Undo.RecordObject(map, "Delete line"); map.lines.RemoveAt(selIndex); break;
                case Sel.Prop: Undo.RecordObject(map, "Delete sprite"); map.props.RemoveAt(selIndex); break;
                case Sel.Label: Undo.RecordObject(map, "Delete name"); map.labels.RemoveAt(selIndex); break;
                case Sel.Station:
                    if (!MapContent.DeleteStation((StationDef)selDef, tracks, database)) return;
                    RefreshDefs();
                    break;
                case Sel.Track:
                    if (!MapContent.DeleteTrack((TrackDef)selDef, database)) return;
                    RefreshDefs();
                    break;
                default: return;
            }
            ClearSelection();
            Changed();
        }

        private void DuplicateSelection()
        {
            Vector2 nudge = Vector2.one * map.pixelSize * 6f;
            Undo.RecordObject(map, "Duplicate");
            switch (sel)
            {
                case Sel.Area: { MapArea c = map.areas[selIndex].Clone(); c.name += " copy"; for (int i = 0; i < c.points.Count; i++) c.points[i] += nudge; map.areas.Add(c); Select(Sel.Area, map.areas.Count - 1); break; }
                case Sel.Line: { MapLine c = map.lines[selIndex].Clone(); for (int i = 0; i < c.points.Count; i++) c.points[i] += nudge; map.lines.Add(c); Select(Sel.Line, map.lines.Count - 1); break; }
                case Sel.Prop: { MapProp c = map.props[selIndex].Clone(); c.position += nudge; map.props.Add(c); Select(Sel.Prop, map.props.Count - 1); break; }
                case Sel.Label: { MapLabel c = map.labels[selIndex].Clone(); c.position += nudge; map.labels.Add(c); Select(Sel.Label, map.labels.Count - 1); break; }
                default: return;
            }
            Changed();
        }

        private LocomotiveDef ReferenceLoco() => map.referenceLocomotive != null ? map.referenceLocomotive : locos.FirstOrDefault();

        private static List<Sprite> SpritesFrom(Object[] objects)
        {
            List<Sprite> result = new List<Sprite>();
            foreach (Object o in objects)
            {
                if (o is Sprite s) { if (!result.Contains(s)) result.Add(s); continue; }
                if (o is Texture2D)
                    foreach (Object a in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(o)))
                        if (a is Sprite t && !result.Contains(t)) result.Add(t);
            }
            return result;
        }
    }
}
