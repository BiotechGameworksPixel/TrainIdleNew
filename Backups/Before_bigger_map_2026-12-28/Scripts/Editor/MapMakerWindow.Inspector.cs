using System.Collections.Generic;
using System.Linq;
using TrainIdle.Data;
using TrainIdle.Game;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    public sealed partial class MapMakerWindow
    {
        [SerializeField] private bool foldMap = true, foldStyle, foldLayers = true, foldChecks = true, foldPalette = true, foldBrush = true;
        [SerializeField] private Vector2 paletteScroll;

        // ------------------------------------------------------------------ Inspector root

        private void DrawInspector()
        {
            GUILayout.Space(4f);
            if (tool == Tool.Prop || tool == Tool.Erase) DrawPaletteAndBrush();
            switch (sel)
            {
                case Sel.Station: DrawStationInspector((StationDef)selDef); break;
                case Sel.Track: DrawTrackInspector((TrackDef)selDef); break;
                case Sel.Area: DrawElement("areas", selIndex, "Area", map.areas.Count, true); DrawAreaExtras(selIndex); break;
                case Sel.Line: DrawElement("lines", selIndex, "River / road", map.lines.Count, true); break;
                case Sel.Prop: DrawElement("props", selIndex, "Sprite", map.props.Count, false); DrawPropExtras(selIndex); break;
                case Sel.Label: DrawElement("labels", selIndex, "Name", map.labels.Count, false); break;
                default: DrawMapInspector(); break;
            }
        }

        private static void Header(string text)
        {
            GUILayout.Space(6f);
            GUILayout.Label(text, EditorStyles.boldLabel);
        }

        // ------------------------------------------------------------------ Map (nothing selected)

        private void DrawMapInspector()
        {
            foldMap = EditorGUILayout.Foldout(foldMap, "Map", true, EditorStyles.foldoutHeader);
            if (foldMap)
            {
                EditorGUI.BeginChangeCheck();
                EditorGUILayout.PropertyField(mapSO.FindProperty("displayName"), new GUIContent("Name"));
                EditorGUILayout.PropertyField(mapSO.FindProperty("size"));
                EditorGUILayout.PropertyField(mapSO.FindProperty("pixelSize"), new GUIContent("Pixel size", "Map units per pixel (bigger = chunkier)."));
                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(EditorGUIUtility.labelWidth);
                foreach (float ps in new[] { 1f, 1.5f, 2f, 3f, 4f })
                    if (GUILayout.Toggle(Mathf.Approximately(map.pixelSize, ps), ps.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture), EditorStyles.miniButton) && !Mathf.Approximately(map.pixelSize, ps))
                        mapSO.FindProperty("pixelSize").floatValue = ps;
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.PropertyField(mapSO.FindProperty("spriteUnits"), new GUIContent("Sprite pixel size", "Map units per source pixel of a sprite at scale 1. Sprites keep their size when Pixel Size changes and get re-pixelated."));
                EditorGUILayout.PropertyField(mapSO.FindProperty("background"), new GUIContent("Ground colour"));
                EditorGUILayout.PropertyField(mapSO.FindProperty("backgroundPattern"), new GUIContent("Ground texture"));
                EditorGUILayout.PropertyField(mapSO.FindProperty("referenceLocomotive"), new GUIContent("Time reference loco", "Road times are typed for this locomotive (level 0)."));
                EditorGUILayout.PropertyField(mapSO.FindProperty("defaultTrackStyle"), new GUIContent("Default track style"));
                if (EditorGUI.EndChangeCheck()) { mapSO.ApplyModifiedProperties(); Changed(); }
                EditorGUILayout.LabelField("Content", $"{map.areas.Count} areas · {map.lines.Count} lines · {map.props.Count} sprites · {map.labels.Count} names · {stations.Count} stations · {tracks.Count} tracks", EditorStyles.wordWrappedMiniLabel);
            }

            foldStyle = EditorGUILayout.Foldout(foldStyle, "Pixel-art style", true, EditorStyles.foldoutHeader);
            if (foldStyle)
            {
                EditorGUI.BeginChangeCheck();
                foreach (string f in new[] { "outlineColor", "depthSortProps", "alphaCutoff", "posterize", "brightness", "saturation" })
                    EditorGUILayout.PropertyField(mapSO.FindProperty(f));
                if (EditorGUI.EndChangeCheck()) { mapSO.ApplyModifiedProperties(); Changed(); }
            }

            foldLayers = EditorGUILayout.Foldout(foldLayers, "Areas & lines", true, EditorStyles.foldoutHeader);
            if (foldLayers)
            {
                for (int i = map.areas.Count - 1; i >= 0; i--)
                {
                    MapArea a = map.areas[i];
                    if (a == null) continue;
                    EditorGUILayout.BeginHorizontal();
                    Rect sw = GUILayoutUtility.GetRect(14f, 14f, GUILayout.Width(14f));
                    EditorGUI.DrawRect(sw, a.fill);
                    if (GUILayout.Button((a.kind == MapAreaKind.Water ? "≈ " : "") + a.name + (a.region != null ? $"  [{a.region.DisplayName}]" : ""), EditorStyles.label)) Select(Sel.Area, i);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button(new GUIContent(a.hidden ? "◌" : "●", "Show / hide"), EditorStyles.miniButton, GUILayout.Width(22f))) { Undo.RecordObject(map, "Hide area"); a.hidden = !a.hidden; Changed(); }
                    if (GUILayout.Button(new GUIContent(a.locked ? "🔒" : "🔓", "Lock (can't be picked on the map)"), EditorStyles.miniButton, GUILayout.Width(24f))) { Undo.RecordObject(map, "Lock area"); a.locked = !a.locked; }
                    EditorGUILayout.EndHorizontal();
                }
                for (int i = 0; i < map.lines.Count; i++)
                {
                    MapLine l = map.lines[i];
                    if (l == null) continue;
                    EditorGUILayout.BeginHorizontal();
                    Rect sw = GUILayoutUtility.GetRect(14f, 14f, GUILayout.Width(14f));
                    EditorGUI.DrawRect(new Rect(sw.x, sw.center.y - 1.5f, sw.width, 3f), l.color);
                    if (GUILayout.Button($"{l.name}  ({l.kind})", EditorStyles.label)) Select(Sel.Line, i);
                    EditorGUILayout.EndHorizontal();
                }
                if (map.areas.Count == 0) GUILayout.Label("No areas yet: pick the Biome tool and click around a region.", EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button(new GUIContent("Assign station regions", "Give every station the region of the area it stands in."))) AssignRegions();
                if (GUILayout.Button(new GUIContent("Times → lengths", "Recompute every track's length from its time (after changing the reference locomotive)."))) RecomputeAllLengths();
                EditorGUILayout.EndHorizontal();
            }

            foldChecks = EditorGUILayout.Foldout(foldChecks, $"Checks ({problems.Count})", true, EditorStyles.foldoutHeader);
            if (foldChecks)
            {
                if (problems.Count == 0) GUILayout.Label("No problems found.", EditorStyles.miniLabel);
                for (int i = 0; i < problems.Count; i++)
                {
                    if (GUILayout.Button("• " + problems[i], EditorStyles.wordWrappedMiniLabel))
                    {
                        Object o = problemTargets[i];
                        if (o is StationDef s) Select(s); else if (o is TrackDef t) Select(t);
                    }
                }
            }
            GUILayout.Space(8f);
            EditorGUILayout.HelpBox("Scroll = zoom · middle / Alt+drag = pan · F = fit · Ctrl+D = duplicate · Delete = remove · Esc = cancel", MessageType.None);
        }

        // ------------------------------------------------------------------ Station

        private void DrawStationInspector(StationDef s)
        {
            if (s == null) { ClearSelection(); return; }
            Header("Station");
            SerializedObject so = new SerializedObject(s);
            so.Update();
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(so.FindProperty("displayName"), new GUIContent("Name"));
            using (new EditorGUI.DisabledScope(true)) EditorGUILayout.PropertyField(so.FindProperty("id"), new GUIContent("Id (save key)"));
            EditorGUILayout.PropertyField(so.FindProperty("mapPosition"), new GUIContent("Position"));
            EditorGUILayout.PropertyField(so.FindProperty("region"));
            EditorGUILayout.PropertyField(so.FindProperty("mapPinColor"), new GUIContent("Pin colour"));
            EditorGUILayout.PropertyField(so.FindProperty("buildingSprite"), new GUIContent("Building (strip)"));
            EditorGUILayout.PropertyField(so.FindProperty("description"));
            if (EditorGUI.EndChangeCheck()) { so.ApplyModifiedProperties(); trackHash = 0; if (liveSync) MapContent.SyncScene(map, stations, tracks, true); }

            RegionDef here = map.RegionAt(s.MapPosition);
            MapArea area = map.AreaAt(s.MapPosition, landOnly: true);
            EditorGUILayout.LabelField("Stands in", area != null ? area.name + (here != null ? $" ({here.DisplayName})" : "") : "no area");
            if (here != null && here != s.Region && GUILayout.Button($"Set region to {here.DisplayName}"))
            {
                so.FindProperty("region").objectReferenceValue = here;
                so.ApplyModifiedProperties();
            }

            Header("Tracks");
            List<TrackDef> mine = tracks.Where(t => t != null && (t.StationA == s || t.StationB == s)).ToList();
            if (mine.Count == 0) GUILayout.Label("Not connected yet: Track tool, click this station then another.", EditorStyles.wordWrappedMiniLabel);
            foreach (TrackDef t in mine)
            {
                StationDef other = t.StationA == s ? t.StationB : t.StationA;
                if (GUILayout.Button($"→ {(other != null ? other.DisplayName : "?")}   {FormatTime(TimeFor(t, ReferenceLoco()))}", EditorStyles.miniButton)) Select(t);
            }

            Header("Fastest trips from here");
            GUILayout.Label($"For {(ReferenceLoco() != null ? ReferenceLoco().DisplayName : "?")} (stops add the dock time in game).", EditorStyles.miniLabel);
            foreach (var kv in ShortestTimes(s).OrderBy(k => k.Value))
                if (kv.Key != s) EditorGUILayout.LabelField(kv.Key.DisplayName, FormatTime(kv.Value));

            GUILayout.Space(8f);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Select asset")) { Selection.activeObject = s; EditorGUIUtility.PingObject(s); }
            if (GUILayout.Button("Delete station…")) DeleteSelection();
            EditorGUILayout.EndHorizontal();
        }

        // ------------------------------------------------------------------ Track

        private void DrawTrackInspector(TrackDef t)
        {
            if (t == null) { ClearSelection(); return; }
            Header("Track");
            SerializedObject so = new SerializedObject(t);
            so.Update();
            LocomotiveDef refLoco = ReferenceLoco();
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(so.FindProperty("displayName"), new GUIContent("Name"));
            EditorGUILayout.LabelField("Joins", $"{(t.StationA != null ? t.StationA.DisplayName : "?")}  ↔  {(t.StationB != null ? t.StationB.DisplayName : "?")}");

            Header("Travel time");
            SerializedProperty secP = so.FindProperty("designSeconds"), lenP = so.FindProperty("length");
            float current = refLoco != null ? (float)TimeFor(t, refLoco) : 0f;
            float sec = EditorGUILayout.FloatField(new GUIContent("Time (s)", $"How long {(refLoco != null ? refLoco.DisplayName : "the reference locomotive")} takes at level 0. The length is worked out from it."), secP.floatValue > 0f ? secP.floatValue : current);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(EditorGUIUtility.labelWidth);
            foreach (float preset in new[] { 15f, 30f, 45f, 60f, 90f, 120f })
                if (GUILayout.Button(preset == 60f ? "1m" : preset == 120f ? "2m" : $"{preset:0}s", EditorStyles.miniButton)) sec = preset;
            EditorGUILayout.EndHorizontal();
            if (refLoco != null && !Mathf.Approximately(sec, secP.floatValue > 0f ? secP.floatValue : current) && sec > 0f)
            {
                secP.floatValue = sec;
                lenP.floatValue = LengthFor(sec, refLoco);
            }
            EditorGUILayout.PropertyField(lenP, new GUIContent("Length (units)", "What the game uses. Typing a length clears the typed time."));
            if (refLoco == null) EditorGUILayout.HelpBox("No locomotive found to turn times into lengths. Set Time reference loco on the map.", MessageType.Warning);
            float drawn = DrawnLength(t);
            EditorGUILayout.LabelField("Drawn on map", $"{drawn:0} map units");
            if (locos.Count > 0)
            {
                GUILayout.Label("Times by locomotive (level 0, no wagons' speed effects):", EditorStyles.miniLabel);
                foreach (LocomotiveDef l in locos)
                    EditorGUILayout.LabelField("   " + l.DisplayName, FormatTime(TimeFor(t, l)) + (l == refLoco ? "  ← reference" : ""), EditorStyles.miniLabel);
            }

            Header("Rules");
            EditorGUILayout.PropertyField(so.FindProperty("requiredRailLevel"));
            EditorGUILayout.PropertyField(so.FindProperty("scenic"));

            Header("Shape on the map");
            SerializedProperty use = so.FindProperty("useMapShape");
            EditorGUILayout.PropertyField(use, new GUIContent("Use this shape", "Off = the scene curve is kept as it is."));
            using (new EditorGUI.DisabledScope(!use.boolValue))
            {
                SerializedProperty mode = so.FindProperty("curveMode");
                int nm = GUILayout.Toolbar(mode.enumValueIndex, new[] { "Auto", "Straight", "Manual" });
                if (nm != mode.enumValueIndex)
                {
                    if (nm == (int)MapCurveMode.Manual && curves.TryGetValue(t, out var c))
                    {
                        // Freeze the current shape into handles.
                        so.FindProperty("handleA").vector2Value = c.p1 - c.a;
                        so.FindProperty("handleB").vector2Value = c.p2 - c.b;
                        so.FindProperty("curveBend").floatValue = 0f;
                    }
                    mode.enumValueIndex = nm;
                }
                if (mode.enumValueIndex == (int)MapCurveMode.Auto) EditorGUILayout.PropertyField(so.FindProperty("curveTension"), new GUIContent("Curviness"));
                if (mode.enumValueIndex != (int)MapCurveMode.Manual) EditorGUILayout.PropertyField(so.FindProperty("curveBend"), new GUIContent("Bend"));
                else
                {
                    EditorGUILayout.PropertyField(so.FindProperty("handleA"));
                    EditorGUILayout.PropertyField(so.FindProperty("handleB"));
                    GUILayout.Label("Drag the two orange handles on the map.", EditorStyles.miniLabel);
                }
                EditorGUILayout.PropertyField(so.FindProperty("mapStyle"), new GUIContent("Style", "Empty = the map's default track style."));
            }
            if (EditorGUI.EndChangeCheck())
            {
                if (!Mathf.Approximately(lenP.floatValue, t.Length) && Mathf.Approximately(secP.floatValue, t.DesignSeconds) && refLoco != null)
                    secP.floatValue = 0f; // length typed by hand
                if (!use.boolValue && (so.FindProperty("curveMode").enumValueIndex != (int)t.CurveMode || !Mathf.Approximately(so.FindProperty("curveBend").floatValue, t.CurveBend))) use.boolValue = true;
                so.ApplyModifiedProperties();
                trackHash = 0;
                if (liveSync) MapContent.SyncScene(map, stations, tracks, true);
            }
            GUILayout.Space(8f);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Select asset")) { Selection.activeObject = t; EditorGUIUtility.PingObject(t); }
            if (GUILayout.Button("Delete track…")) DeleteSelection();
            EditorGUILayout.EndHorizontal();
        }

        private static double BrakeSeconds()
        {
            GameBalance b = AssetDatabase.LoadAssetAtPath<GameBalance>(ProjectTools.BalancePath);
            return b != null ? b.arrivalBrakeSeconds : 0d;
        }

        private static double TimeFor(TrackDef t, LocomotiveDef l) =>
            t == null || l == null ? 0d : TravelTime.SecondsFor(t.Length, l.BaseSpeed, l.Acceleration, TravelTime.Deceleration(l.BaseSpeed, l.Acceleration, BrakeSeconds()));

        public static float LengthFor(float seconds, LocomotiveDef l) =>
            l == null ? 0f : Mathf.Max(1f, (float)TravelTime.DistanceFor(seconds, l.BaseSpeed, l.Acceleration, TravelTime.Deceleration(l.BaseSpeed, l.Acceleration, BrakeSeconds())));

        private static string FormatTime(double s)
        {
            if (s <= 0d) return "—";
            if (s < 90d) return $"{s:0.#} s";
            return $"{(int)(s / 60d)} min {s % 60d:00} s";
        }

        private float DrawnLength(TrackDef t)
        {
            SampleCurve(t, tmpPts);
            float d = 0f;
            for (int i = 1; i < tmpPts.Count; i++) d += Vector2.Distance(tmpPts[i - 1], tmpPts[i]);
            return d;
        }

        private Dictionary<StationDef, double> ShortestTimes(StationDef from)
        {
            LocomotiveDef l = ReferenceLoco();
            Dictionary<StationDef, double> best = new Dictionary<StationDef, double> { [from] = 0d };
            List<StationDef> open = new List<StationDef> { from };
            while (open.Count > 0)
            {
                StationDef cur = open.OrderBy(x => best[x]).First();
                open.Remove(cur);
                foreach (TrackDef t in tracks)
                {
                    if (t == null || (t.StationA != cur && t.StationB != cur)) continue;
                    StationDef nb = t.StationA == cur ? t.StationB : t.StationA;
                    if (nb == null) continue;
                    double d = best[cur] + TimeFor(t, l);
                    if (!best.TryGetValue(nb, out double old) || d < old - 1e-6) { best[nb] = d; if (!open.Contains(nb)) open.Add(nb); }
                }
            }
            return best;
        }

        private void RecomputeAllLengths()
        {
            LocomotiveDef l = ReferenceLoco();
            if (l == null) return;
            int n = 0;
            foreach (TrackDef t in tracks)
            {
                if (t == null || t.DesignSeconds <= 0f) continue;
                SerializedObject so = new SerializedObject(t);
                so.FindProperty("length").floatValue = LengthFor(t.DesignSeconds, l);
                so.ApplyModifiedProperties();
                n++;
            }
            ShowNotification(new GUIContent($"{n} track length(s) updated from their times."));
        }

        private void AssignRegions()
        {
            int n = 0;
            foreach (StationDef s in stations)
            {
                if (s == null) continue;
                RegionDef r = map.RegionAt(s.MapPosition);
                if (r == null || r == s.Region) continue;
                SerializedObject so = new SerializedObject(s);
                so.FindProperty("region").objectReferenceValue = r;
                so.ApplyModifiedProperties();
                n++;
            }
            ShowNotification(new GUIContent($"{n} station(s) got their area's region."));
            Validate();
        }

        // ------------------------------------------------------------------ Map elements (areas, lines, props, labels)

        private void DrawElement(string listName, int index, string title, int count, bool hasPoints)
        {
            if (index < 0 || index >= count) { ClearSelection(); return; }
            Header(title);
            SerializedProperty el = mapSO.FindProperty(listName).GetArrayElementAtIndex(index);
            EditorGUI.BeginChangeCheck();
            SerializedProperty it = el.Copy(), end = el.GetEndProperty();
            bool enter = true;
            while (it.NextVisible(enter) && !SerializedProperty.EqualContents(it, end))
            {
                enter = false;
                if (it.name == "points") { EditorGUILayout.LabelField("Points", $"{it.arraySize} (drag on the map; Shift+click an edge adds one, right-click deletes)"); continue; }
                EditorGUILayout.PropertyField(it, true);
            }
            if (EditorGUI.EndChangeCheck()) { mapSO.ApplyModifiedProperties(); Changed(); }

            GUILayout.Space(6f);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Duplicate")) DuplicateSelection();
            if (GUILayout.Button("Delete")) DeleteSelection();
            if (GUILayout.Button(new GUIContent("▲", "Draw later (on top)"), GUILayout.Width(26f))) MoveInList(listName, index, +1);
            if (GUILayout.Button(new GUIContent("▼", "Draw earlier (below)"), GUILayout.Width(26f))) MoveInList(listName, index, -1);
            EditorGUILayout.EndHorizontal();
        }

        private void MoveInList(string listName, int index, int dir)
        {
            SerializedProperty list = mapSO.FindProperty(listName);
            int to = index + dir;
            if (to < 0 || to >= list.arraySize) return;
            list.MoveArrayElement(index, to);
            mapSO.ApplyModifiedProperties();
            selIndex = to;
            Changed();
        }

        private void DrawAreaExtras(int i)
        {
            if (i < 0 || i >= map.areas.Count) return;
            MapArea a = map.areas[i];
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("Biome colour", "Reset the fill to this biome's default colour")))
            {
                Undo.RecordObject(map, "Biome colour");
                a.fill = MapDef.BiomeColor(a.biome, a.kind);
                Changed();
            }
            if (GUILayout.Button(new GUIContent("Add name", "Write the area's name on the map (toggle Show Label)")))
            {
                Undo.RecordObject(map, "Area name");
                a.showLabel = !a.showLabel;
                Changed();
            }
            EditorGUILayout.EndHorizontal();
            int inside = stations.Count(s => s != null && MapGeometry.Contains(MapGeometry.Outline(a.points, a.smooth), s.MapPosition));
            EditorGUILayout.LabelField("Stations inside", inside.ToString());
            if (a.region != null && GUILayout.Button($"Give those stations region {a.region.DisplayName}")) AssignRegions();
        }

        private void DrawPropExtras(int i)
        {
            if (i < 0 || i >= map.props.Count) return;
            MapProp p = map.props[i];
            if (p.sprite == null) return;
            int same = map.props.Count(q => q != null && q.sprite == p.sprite);
            EditorGUILayout.LabelField("Same sprite on map", same.ToString());
            EditorGUILayout.BeginHorizontal();
            if (!map.palette.Contains(p.sprite) && GUILayout.Button("Add to palette")) { Undo.RecordObject(map, "Palette"); map.palette.Add(p.sprite); }
            if (GUILayout.Button(new GUIContent("Remove all of these", "Deletes every copy of this sprite from the map")))
            {
                Undo.RecordObject(map, "Remove sprites");
                Sprite s = p.sprite;
                map.props.RemoveAll(q => q != null && q.sprite == s);
                ClearSelection();
                Changed();
            }
            EditorGUILayout.EndHorizontal();
        }

        // ------------------------------------------------------------------ Palette + brush

        private void DrawPaletteAndBrush()
        {
            foldPalette = EditorGUILayout.Foldout(foldPalette, $"Sprite palette ({map.palette.Count})", true, EditorStyles.foldoutHeader);
            if (foldPalette)
            {
                GUILayout.Label("Click = pick, Ctrl+click = pick several (the brush mixes them). Drop sprites / PNGs below. Right-click = remove.", EditorStyles.wordWrappedMiniLabel);
                const float cell = 46f;
                int cols = Mathf.Max(1, Mathf.FloorToInt((rightWidth - 30f) / (cell + 4f)));
                int rows = Mathf.CeilToInt((map.palette.Count + 1) / (float)cols);
                Rect area = GUILayoutUtility.GetRect(rightWidth - 20f, rows * (cell + 4f) + 4f);
                EditorGUI.DrawRect(area, new Color(0.18f, 0.18f, 0.18f));
                Event e = Event.current;
                for (int i = 0; i <= map.palette.Count; i++)
                {
                    Rect r = new Rect(area.x + 4f + (i % cols) * (cell + 4f), area.y + 4f + (i / cols) * (cell + 4f), cell, cell);
                    if (i == map.palette.Count)
                    {
                        if (GUI.Button(r, new GUIContent("+", "Add every sprite in a folder"))) AddPaletteFolder();
                        break;
                    }
                    Sprite s = map.palette[i];
                    bool picked = paletteSelection.Contains(i);
                    EditorGUI.DrawRect(r, picked ? new Color(0.35f, 0.6f, 0.95f) : new Color(0.27f, 0.27f, 0.27f));
                    if (s != null) DrawSpriteFit(new Rect(r.x + 3f, r.y + 3f, r.width - 6f, r.height - 6f), s);
                    if (e.type == EventType.MouseDown && r.Contains(e.mousePosition))
                    {
                        if (e.button == 1) { Undo.RecordObject(map, "Palette"); map.palette.RemoveAt(i); paletteSelection.Remove(i); e.Use(); break; }
                        if (e.control || e.command) { if (picked) paletteSelection.Remove(i); else paletteSelection.Add(i); }
                        else { paletteSelection.Clear(); paletteSelection.Add(i); }
                        if (tool != Tool.Erase) SetTool(Tool.Prop);
                        e.Use();
                    }
                }
                if ((e.type == EventType.DragUpdated || e.type == EventType.DragPerform) && area.Contains(e.mousePosition))
                {
                    List<Sprite> dropped = SpritesFrom(DragAndDrop.objectReferences);
                    if (dropped.Count > 0)
                    {
                        DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                        if (e.type == EventType.DragPerform)
                        {
                            DragAndDrop.AcceptDrag();
                            Undo.RecordObject(map, "Palette");
                            foreach (Sprite s in dropped) if (!map.palette.Contains(s)) map.palette.Add(s);
                            EditorUtility.SetDirty(map);
                        }
                        e.Use();
                    }
                }
            }

            foldBrush = EditorGUILayout.Foldout(foldBrush, tool == Tool.Erase ? "Eraser" : "Placing", true, EditorStyles.foldoutHeader);
            if (foldBrush)
            {
                if (tool == Tool.Prop)
                {
                    brushMode = GUILayout.Toolbar(brushMode ? 1 : 0, new[] { "Click to place", "Paint (brush)" }) == 1;
                    brushLayer = GUILayout.Toolbar(brushLayer, new[] { "Flat", "Objects", "Top" });
                    brushOutline = EditorGUILayout.Toggle(new GUIContent("Outline", "1-pixel outline around new sprites"), brushOutline);
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.LabelField("Scale", GUILayout.Width(EditorGUIUtility.labelWidth - 4f));
                    brushScaleMin = EditorGUILayout.FloatField(brushScaleMin, GUILayout.Width(40f));
                    EditorGUILayout.MinMaxSlider(ref brushScaleMin, ref brushScaleMax, 0.3f, 3f);
                    brushScaleMax = EditorGUILayout.FloatField(brushScaleMax, GUILayout.Width(40f));
                    EditorGUILayout.EndHorizontal();
                }
                if (brushMode || tool == Tool.Erase) brushRadius = EditorGUILayout.Slider("Brush size", brushRadius, 2f, 120f);
                if (tool == Tool.Prop && brushMode)
                {
                    brushSpacing = EditorGUILayout.Slider(new GUIContent("Spacing", "Smallest distance between sprites (map units)"), brushSpacing, 1f, 60f);
                    brushRandomFlip = EditorGUILayout.Toggle("Random flip", brushRandomFlip);
                    brushAvoidWater = EditorGUILayout.Toggle("Not on water", brushAvoidWater);
                    brushOnlyOn = (Biome)EditorGUILayout.EnumFlagsField(new GUIContent("Only on biome", "Paint only inside areas of these biomes (Everything = anywhere)"), brushOnlyOn);
                }
                if (tool == Tool.Erase) eraseOnlySelected = EditorGUILayout.Toggle(new GUIContent("Only picked sprites", "Erase only the sprites picked in the palette"), eraseOnlySelected);
            }
        }

        private void AddPaletteFolder()
        {
            string abs = EditorUtility.OpenFolderPanel("Add sprites from folder", Application.dataPath + "/_Project/Art", "");
            if (string.IsNullOrEmpty(abs)) return;
            string rel = abs.Replace('\\', '/');
            int at = rel.IndexOf("/Assets/", System.StringComparison.Ordinal);
            rel = at >= 0 ? rel.Substring(at + 1) : (rel.EndsWith("/Assets") ? "Assets" : null);
            if (rel == null) { ShowNotification(new GUIContent("Pick a folder inside the project.")); return; }
            Undo.RecordObject(map, "Palette");
            foreach (string guid in AssetDatabase.FindAssets("t:Sprite", new[] { rel }))
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)))
                    if (o is Sprite s && !map.palette.Contains(s)) map.palette.Add(s);
            EditorUtility.SetDirty(map);
        }

        private static void DrawSpriteFit(Rect r, Sprite s)
        {
            if (s == null || s.texture == null) return;
            Rect tr = s.textureRect;
            float k = Mathf.Min(r.width / tr.width, r.height / tr.height);
            if (k >= 1f) k = Mathf.Floor(k);
            Vector2 size = tr.size * k;
            Rect dst = new Rect(r.center.x - size.x * 0.5f, r.center.y - size.y * 0.5f, size.x, size.y);
            Texture t = s.texture;
            GUI.DrawTextureWithTexCoords(dst, t, new Rect(tr.x / t.width, tr.y / t.height, tr.width / t.width, tr.height / t.height), true);
        }

        // ------------------------------------------------------------------ Checks

        private void Validate()
        {
            problems.Clear();
            problemTargets.Clear();
            if (map == null) return;
            void Add(string msg, Object target) { problems.Add(msg); problemTargets.Add(target); }

            Rect bounds = map.Bounds;
            HashSet<StationDef> connected = new HashSet<StationDef>();
            HashSet<string> pairs = new HashSet<string>();
            foreach (TrackDef t in tracks)
            {
                if (t == null) continue;
                if (t.StationA == null || t.StationB == null) { Add($"Track '{t.DisplayName}' is missing a station.", t); continue; }
                if (t.StationA == t.StationB) Add($"Track '{t.DisplayName}' joins a station to itself.", t);
                connected.Add(t.StationA); connected.Add(t.StationB);
                string key = string.CompareOrdinal(t.StationA.Id, t.StationB.Id) < 0 ? t.StationA.Id + "|" + t.StationB.Id : t.StationB.Id + "|" + t.StationA.Id;
                if (!pairs.Add(key)) Add($"Two tracks join {t.StationA.DisplayName} and {t.StationB.DisplayName}.", t);
                if (t.Length < 5f) Add($"Track '{t.DisplayName}' is very short ({t.Length:0} units).", t);
                if (database != null && !database.Definitions.Contains(t)) Add($"Track '{t.DisplayName}' isn't in the game's definition database (the game won't see it).", t);
            }
            HashSet<string> names = new HashSet<string>(), ids = new HashSet<string>();
            foreach (StationDef s in stations)
            {
                if (s == null) continue;
                if (!connected.Contains(s)) Add($"{s.DisplayName} has no track.", s);
                if (!bounds.Contains(s.MapPosition)) Add($"{s.DisplayName} is outside the map.", s);
                if (!names.Add(s.DisplayName)) Add($"Two stations are called {s.DisplayName}.", s);
                if (!string.IsNullOrEmpty(s.Id) && !ids.Add(s.Id)) Add($"Two stations have the id '{s.Id}' (save files would mix them up).", s);
                MapArea a = map.AreaAt(s.MapPosition);
                if (a != null && a.kind == MapAreaKind.Water) Add($"{s.DisplayName} stands in water ({a.name}).", s);
                RegionDef r = map.RegionAt(s.MapPosition);
                if (r != null && s.Region != r) Add($"{s.DisplayName} stands in {r.DisplayName} but its region is {(s.Region != null ? s.Region.DisplayName : "empty")}.", s);
                foreach (StationDef o in stations)
                    if (o != null && o != s && o.GetInstanceID() > s.GetInstanceID() && Vector2.Distance(o.MapPosition, s.MapPosition) < 12f)
                        Add($"{s.DisplayName} and {o.DisplayName} overlap on the map.", s);
                if (database != null && !database.Definitions.Contains(s)) Add($"{s.DisplayName} isn't in the game's definition database.", s);
            }
            // Is the network in one piece?
            if (stations.Count > 1)
            {
                StationDef start = stations.FirstOrDefault(x => x != null && connected.Contains(x));
                if (start != null)
                {
                    HashSet<StationDef> seen = new HashSet<StationDef> { start };
                    Queue<StationDef> q = new Queue<StationDef>();
                    q.Enqueue(start);
                    while (q.Count > 0)
                    {
                        StationDef cur = q.Dequeue();
                        foreach (TrackDef t in tracks)
                        {
                            if (t == null || t.StationA == null || t.StationB == null) continue;
                            StationDef nb = t.StationA == cur ? t.StationB : t.StationB == cur ? t.StationA : null;
                            if (nb != null && seen.Add(nb)) q.Enqueue(nb);
                        }
                    }
                    int lost = connected.Count(x => !seen.Contains(x));
                    if (lost > 0) Add($"The rail network is in pieces: {lost} connected station(s) can't be reached from {start.DisplayName}.", null);
                }
            }
            for (int i = 0; i < map.areas.Count; i++)
                if (map.areas[i] != null && map.areas[i].points.Count < 3) Add($"Area '{map.areas[i].name}' has fewer than 3 points.", null);
            int missing = map.props.Count(p => p == null || p.sprite == null);
            if (missing > 0) Add($"{missing} sprite(s) on the map have no sprite set.", null);
            if (ReferenceLoco() == null) Add("No locomotive to turn road times into lengths.", null);
        }
    }
}
