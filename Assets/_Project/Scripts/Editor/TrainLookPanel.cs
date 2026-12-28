using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using TrainIdle.Data;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// The "Look" section of the Tech Tree Designer for a locomotive or wagon:
    ///  • drop sprites / a sliced sheet to set the frames (locomotive wheels animate; wagons may too);
    ///  • animation speed (wheels matched to the ground, or a fixed fps);
    ///  • raise / join offset with automatic fixes, and a join check that reads the sprites' transparent edges;
    ///  • a live preview of the car coupled to its neighbours at true pixel scale, moving or stopped, with vibration;
    ///  • the locomotive's vibration (or the shared one) and the shared TrainLook settings (pixel scale, snug cars).
    /// Also used for dropping sprites straight onto a box in the canvas (<see cref="AssignFrames"/>).
    /// </summary>
    public sealed class TrainLookPanel
    {
        public const string LookAssetPath = "Assets/_Project/Data/TrainLook.asset";
        private const string BalancePath = "Assets/_Project/Data/GameBalance.asset";

        private bool showPreview = true, showFrames = true, showAnim = true, showPlace = true, showVibration = true, showShared;
        private bool moving = true;
        private float speedUi = 300f;      // ground speed in UI px / s (the strip's top speeds are ~250–800)
        private int userZoom;               // 0 = fit
        private bool showJoins = true;
        private bool pickSmoke; private bool pickLamp;
        private LocomotiveDef previewLoco;
        private readonly List<WagonDef> previewWagons = new List<WagonDef>();
        private int previewWagonCopies = 2;

        private readonly TrainMotion motion = new TrainMotion(7);
        private double lastDraw;
        private float scrollPx;              // sprite px
        private readonly List<float> phases = new List<float>();
        private readonly List<TrainCarInfo> cars = new List<TrainCarInfo>();
        private readonly List<Rect> rects = new List<Rect>();
        private readonly List<GameDefinition> carDefs = new List<GameDefinition>();
        private SerializedObject so;
        private Object soTarget;
        private UnityEditor.Editor lookEditor;
        private int focusFrame = -1;

        /// <summary>True while the preview needs constant repaints.</summary>
        public bool Animating { get; private set; }

        /// <summary>Call when the section isn't drawn this frame (stops the repaint loop).</summary>
        public void Idle() => Animating = false;

        // ================================================================== Public helpers

        /// <summary>Sprites from dragged objects: sprites as they are, textures / PNGs expanded to their slices, all in name order.</summary>
        public static List<Sprite> SpritesFrom(IEnumerable<Object> objects)
        {
            List<Sprite> list = new List<Sprite>();
            if (objects == null) return list;
            foreach (Object o in objects)
            {
                if (o is Sprite s) { if (!list.Contains(s)) list.Add(s); continue; }
                string path = o != null ? AssetDatabase.GetAssetPath(o) : null;
                if (string.IsNullOrEmpty(path)) continue;
                List<Sprite> sub = new List<Sprite>();
                foreach (Object a in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (a is Sprite sp) sub.Add(sp);
                sub.Sort((a, b) => NaturalCompare(a.name, b.name));
                foreach (Sprite sp in sub) if (!list.Contains(sp)) list.Add(sp);
            }
            list.Sort((a, b) => NaturalCompare(a.name, b.name));
            return list;
        }

        public static bool IsTrainModel(Object o) => o is LocomotiveDef || o is WagonDef;

        /// <summary>Sets (or with <paramref name="append"/> adds to) a model's frames. Updates the side sprite, and the icon if it was the old sprite or empty.</summary>
        public static void AssignFrames(GameDefinition item, IList<Sprite> sprites, bool append)
        {
            if (item == null || sprites == null || sprites.Count == 0) return;
            TrainSpriteLook look = item is LocomotiveDef l ? l.Look : item is WagonDef w ? w.Look : null;
            if (look == null) return;
            Sprite oldStill = Still(item);
            Undo.RecordObject(item, "Set train frames");
            List<Sprite> frames = append ? new List<Sprite>(look.frames ?? new List<Sprite>()) : new List<Sprite>();
            foreach (Sprite s in sprites) if (s != null) frames.Add(s);
            if (item is LocomotiveDef ld) ld.SetFrames(frames);
            else if (item is WagonDef wd) wd.SetFrames(frames);

            SerializedObject iso = new SerializedObject(item);
            SerializedProperty icon = iso.FindProperty("icon");
            if (icon != null && (icon.objectReferenceValue == null || icon.objectReferenceValue == oldStill))
            {
                icon.objectReferenceValue = frames.Count > 0 ? frames[0] : null;
                iso.ApplyModifiedProperties();
            }
            EditorUtility.SetDirty(item);
        }

        public static Sprite Still(GameDefinition d) => d is LocomotiveDef l ? l.SideViewSprite : d is WagonDef w ? w.SideViewSprite : null;
        private static TrainSpriteLook LookOf(GameDefinition d) => d is LocomotiveDef l ? l.Look : d is WagonDef w ? w.Look : null;
        private static Color TintOf(GameDefinition d) => d is LocomotiveDef l ? l.VisualTint : d is WagonDef w ? w.VisualTint : Color.white;

        public static GameBalance Balance() => AssetDatabase.LoadAssetAtPath<GameBalance>(BalancePath);

        /// <summary>The shared TrainLook (GameBalance.trainLook); creates and assigns it when asked.</summary>
        public static TrainLookDef LookAsset(bool create)
        {
            GameBalance bal = Balance();
            if (bal != null && bal.trainLook != null) return bal.trainLook;
            TrainLookDef look = AssetDatabase.LoadAssetAtPath<TrainLookDef>(LookAssetPath);
            if (look == null && create)
            {
                look = ScriptableObject.CreateInstance<TrainLookDef>();
                AssetDatabase.CreateAsset(look, LookAssetPath);
            }
            if (look != null && bal != null && bal.trainLook == null)
            {
                Undo.RecordObject(bal, "Assign TrainLook");
                bal.trainLook = look;
                EditorUtility.SetDirty(bal);
                AssetDatabase.SaveAssets();
            }
            return look;
        }

        [MenuItem("TrainIdle/Trains/Train Look Settings (pixel scale, snug cars, vibration)", priority = 40)]
        private static void SelectLookAsset()
        {
            Selection.activeObject = LookAsset(true);
            EditorGUIUtility.PingObject(Selection.activeObject);
        }

        // ================================================================== GUI

        /// <summary>Draws the Look section for <paramref name="item"/> (a LocomotiveDef or WagonDef).</summary>
        public void Draw(GameDefinition item, EditorWindow host)
        {
            Animating = false;
            if (!IsTrainModel(item)) return;
            if (so == null || soTarget != item)
            {
                so = new SerializedObject(item);
                soTarget = item;
                phases.Clear();
                focusFrame = -1;
                pickSmoke = false;
            }
            so.Update();
            bool isLoco = item is LocomotiveDef;
            TrainLookDef shared = LookAsset(false);
            TrainLookDef look = shared != null ? shared : TrainLookDef.Default;

            showPreview = EditorGUILayout.Foldout(showPreview, "Preview (true pixel scale)", true);
            if (showPreview) DrawPreview(item, look, host);

            DrawFrames(item, look);

            showAnim = EditorGUILayout.Foldout(showAnim, "Animation", true);
            if (showAnim) DrawAnimation(item, look);

            showPlace = EditorGUILayout.Foldout(showPlace, "Placement (raise, joins, tint" + (isLoco ? ", smoke" : "") + ")", true);
            if (showPlace) DrawPlacement(item, look);

            if (isLoco)
            {
                showVibration = EditorGUILayout.Foldout(showVibration, "Vibration / shake (engine working)", true);
                if (showVibration) DrawVibration((LocomotiveDef)item, shared);
            }

            showShared = EditorGUILayout.Foldout(showShared, "Shared train look (all trains: pixel scale, snug, default vibration)", true);
            if (showShared) DrawShared(shared);

            if (so.ApplyModifiedProperties()) host.Repaint();
        }

        // ------------------------------------------------------------------ Preview

        private void BuildConsist(GameDefinition item)
        {
            GameBalance bal = Balance();
            carDefs.Clear();
            if (item is LocomotiveDef l)
            {
                carDefs.Add(l);
                if (previewWagons.Count == 0 && bal != null && bal.starterWagons != null)
                    foreach (WagonDef w in bal.starterWagons) if (w != null) previewWagons.Add(w);
                foreach (WagonDef w in previewWagons) if (w != null) carDefs.Add(w);
            }
            else
            {
                if (previewLoco == null && bal != null) previewLoco = bal.starterLocomotive;
                carDefs.Add(previewLoco);
                for (int i = 0; i < Mathf.Max(1, previewWagonCopies); i++) carDefs.Add(item);
            }
            cars.Clear();
            foreach (GameDefinition d in carDefs)
                cars.Add(d is LocomotiveDef ld ? TrainCarInfo.From(ld) : TrainCarInfo.From(d as WagonDef));
            while (phases.Count < carDefs.Count) phases.Add(0f);
        }

        private void DrawPreview(GameDefinition item, TrainLookDef look, EditorWindow host)
        {
            BuildConsist(item);
            TrainLayout.Compute(look, cars, rects);
            float k = look.PixelScale;
            LocomotiveDef engine = carDefs.Count > 0 ? carDefs[0] as LocomotiveDef : null;
            TrainVibration vib = engine != null ? engine.VibrationOrDefault(look) : look.defaultVibration;

            // Controls.
            EditorGUILayout.BeginHorizontal();
            moving = GUILayout.Toggle(moving, moving ? "▶ Moving" : "❚❚ At station", EditorStyles.miniButton, GUILayout.Width(90f));
            GUILayout.Label("Speed", GUILayout.Width(40f));
            speedUi = GUILayout.HorizontalSlider(speedUi, 0f, 900f);
            GUILayout.Label($"{speedUi:0} px/s", GUILayout.Width(62f));
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Shudder now", EditorStyles.miniButton, GUILayout.Width(90f))) motion.TriggerShudder();
            showJoins = GUILayout.Toggle(showJoins, "Joins", EditorStyles.miniButton, GUILayout.Width(50f));
            GUILayout.Label("Zoom", GUILayout.Width(36f));
            userZoom = EditorGUILayout.IntPopup(userZoom, new[] { "Fit", "1×", "2×", "3×", "4×", "6×", "8×" }, new[] { 0, 1, 2, 3, 4, 6, 8 }, GUILayout.Width(52f));
            GUILayout.FlexibleSpace();
            if (item is WagonDef)
            {
                GUILayout.Label("×", GUILayout.Width(12f));
                previewWagonCopies = EditorGUILayout.IntSlider(previewWagonCopies, 1, 4, GUILayout.Width(110f));
            }
            EditorGUILayout.EndHorizontal();
            if (item is LocomotiveDef)
            {
                EditorGUI.BeginChangeCheck();
                int n = EditorGUILayout.IntSlider("Preview wagons", previewWagons.Count, 0, 5);
                if (EditorGUI.EndChangeCheck())
                {
                    while (previewWagons.Count < n) previewWagons.Add(previewWagons.Count > 0 ? previewWagons[previewWagons.Count - 1] : null);
                    while (previewWagons.Count > n) previewWagons.RemoveAt(previewWagons.Count - 1);
                }
                for (int i = 0; i < previewWagons.Count; i++)
                    previewWagons[i] = (WagonDef)EditorGUILayout.ObjectField($"   Wagon {i + 1}", previewWagons[i], typeof(WagonDef), false);
            }
            else previewLoco = (LocomotiveDef)EditorGUILayout.ObjectField("Preview locomotive", previewLoco, typeof(LocomotiveDef), false);

            Rect area = GUILayoutUtility.GetRect(10f, 4000f, 160f, 160f);
            if (rects.Count == 0) return;
            float totalW = -rects[rects.Count - 1].xMin / k;
            float totalH = 1f;
            foreach (Rect r in rects) totalH = Mathf.Max(totalH, (r.yMax) / k);
            int zoom = userZoom > 0 ? userZoom : Mathf.Clamp(Mathf.FloorToInt(Mathf.Min((area.width - 24f) / Mathf.Max(1f, totalW), (area.height - 44f) / Mathf.Max(1f, totalH + 3f))), 1, 8);

            float groundSprite = speedUi / k;
            bool isMoving = moving && speedUi > 1f;
            Event e = Event.current;
            if (e.type == EventType.Repaint)
            {
                double now = EditorApplication.timeSinceStartup;
                float dt = lastDraw > 0 ? Mathf.Clamp((float)(now - lastDraw), 0f, 0.1f) : 0f;
                lastDraw = now;
                motion.Step(vib, dt, groundSprite, isMoving, engine != null ? engine.ShakeAmount : 1f);
                if (isMoving) scrollPx += groundSprite * dt;
                for (int i = 0; i < carDefs.Count; i++)
                {
                    TrainSpriteLook l = LookOf(carDefs[i]);
                    if (l != null) phases[i] += l.FramesPerSecond(groundSprite, isMoving) * dt;
                }
            }
            Animating = true;

            EditorGUI.DrawRect(area, new Color(0.11f, 0.12f, 0.16f));
            GUI.BeginGroup(area);
            float railY = area.height - 26f;
            float noseX = area.width - 14f;

            // Ground: ballast, sleepers scrolling with the ground, the rail, and rail-joint ticks.
            EditorGUI.DrawRect(new Rect(0f, railY, area.width, area.height - railY), new Color(0.22f, 0.2f, 0.18f));
            float sleeperStep = 12f * zoom;
            float off = Mathf.Repeat(scrollPx * zoom, sleeperStep);
            for (float x = -off; x < area.width; x += sleeperStep)
                EditorGUI.DrawRect(new Rect(x, railY + zoom, 5f * zoom, 2f * zoom), new Color(0.36f, 0.27f, 0.2f));
            EditorGUI.DrawRect(new Rect(0f, railY, area.width, Mathf.Max(1f, zoom)), new Color(0.55f, 0.55f, 0.6f));
            if (vib != null && vib.enabled && vib.railJoints)
            {
                float js = vib.jointSpacingPx * zoom;
                float jo = Mathf.Repeat(scrollPx * zoom, js);
                for (float x = -jo; x < area.width; x += js)
                    EditorGUI.DrawRect(new Rect(x, railY - 1f, 1f, Mathf.Max(2f, zoom) + 1f), new Color(0.2f, 0.2f, 0.24f));
            }

            float shake = motion.TrainOffsetX() * zoom;
            Rect locoRect = default;
            for (int i = 0; i < rects.Count; i++)
            {
                Rect r = rects[i];
                float lift = motion.CarLift(i, -r.xMax / k, r.width / k);
                Rect d = new Rect(noseX + r.xMin / k * zoom + shake, railY - (r.yMin / k + lift) * zoom - r.height / k * zoom, r.width / k * zoom, r.height / k * zoom);
                GameDefinition def = carDefs[i];
                TrainSpriteLook l = LookOf(def);
                int frame = def == item && focusFrame >= 0 ? focusFrame : Mathf.FloorToInt(phases[i]);
                Sprite s = l != null ? l.GetFrame(frame, Still(def)) : Still(def);
                if (s != null) DrawSprite(d, s, TintOf(def));
                else EditorGUI.DrawRect(d, i == 0 ? new Color(0.8f, 0.2f, 0.15f) : new Color(0.28f, 0.44f, 0.58f));
                if (def == item) EditorGUI.DrawRect(new Rect(d.x, d.yMax + 3f + zoom, d.width, 2f), new Color(1f, 0.85f, 0.2f, 0.9f));
                if (i == 0) locoRect = d;
            }

            // Joins: green = touching, yellow = gap, red = overlap (from the sprites' transparent edges).
            if (showJoins)
                for (int i = 1; i < rects.Count; i++)
                {
                    int gap = VisibleGap(i, k);
                    float x = noseX + rects[i].xMax / k * zoom + shake;
                    Color c = gap == int.MinValue ? new Color(0.6f, 0.6f, 0.6f) : gap == 0 ? new Color(0.3f, 0.9f, 0.4f) : gap > 0 ? new Color(1f, 0.8f, 0.2f) : new Color(1f, 0.3f, 0.3f);
                    EditorGUI.DrawRect(new Rect(x - 1f, railY + 6f + zoom, 2f, 12f), c);
                }

            // Smoke point.
            if (item is LocomotiveDef sl && carDefs.Count > 0 && carDefs[0] == item)
            {
                Vector2 p = SmokePointUi(sl, rects[0].size, k) / k * zoom;
                Rect m = new Rect(locoRect.x + p.x - 3f, locoRect.yMax - p.y - 3f, 6f, 6f);
                EditorGUI.DrawRect(m, pickSmoke ? new Color(1f, 0.5f, 0.2f) : new Color(1f, 1f, 1f, 0.8f));
                if (sl.HasLampPoint)
                    EditorGUI.DrawRect(new Rect(locoRect.x + sl.LampPointPx.x * zoom - 3f, locoRect.yMax - sl.LampPointPx.y * zoom - 3f, 6f, 6f), pickLamp ? new Color(1f, 0.5f, 0.2f) : new Color(1f, 0.85f, 0.3f, 0.9f));
                if (pickLamp && e.type == EventType.MouseDown && e.button == 0 && locoRect.Contains(e.mousePosition))
                {
                    Undo.RecordObject(sl, "Set lamp");
                    sl.SetLampPointPx(new Vector2(Mathf.Round((e.mousePosition.x - locoRect.x) / zoom), Mathf.Round((locoRect.yMax - e.mousePosition.y) / zoom)));
                    EditorUtility.SetDirty(sl);
                    so.Update();
                    pickLamp = false;
                    e.Use();
                }
                if (pickSmoke && e.type == EventType.MouseDown && e.button == 0 && locoRect.Contains(e.mousePosition))
                {
                    Vector2 px = new Vector2(Mathf.Round((e.mousePosition.x - locoRect.x) / zoom), Mathf.Round((locoRect.yMax - e.mousePosition.y) / zoom));
                    Undo.RecordObject(sl, "Set smoke point");
                    sl.SetSmokePointPx(px);
                    EditorUtility.SetDirty(sl);
                    so.Update();
                    pickSmoke = false;
                    e.Use();
                }
            }

            GUI.Label(new Rect(6f, 4f, area.width - 12f, 18f),
                $"{zoom}× · {(isMoving ? $"{speedUi:0} px/s" : "stopped")}{(motion.ShudderActive(rects.Count) ? " · shudder" : "")}{(pickSmoke ? " · click the locomotive to set the smoke point" : pickLamp ? " · click the locomotive's lamp" : "")}",
                EditorStyles.whiteMiniLabel);
            GUI.EndGroup();

            if (showJoins) DrawJoinReport(item, k);
        }

        private static Vector2 SmokePointUi(LocomotiveDef l, Vector2 size, float k)
        {
            if (l.HasSmokePoint) return l.SmokePointPx * k;
            Vector2 legacy = l.VisualSize;
            Vector2 o = l.SmokeEmitterOffset;
            return new Vector2(o.x / Mathf.Max(1f, legacy.x) * size.x, o.y / Mathf.Max(1f, legacy.y) * size.y);
        }

        /// <summary>
        /// Visible gap in sprite px at join <paramref name="i"/> (between car i-1 ahead and car i behind), counting the
        /// transparent columns at the sprites' edges. int.MinValue = can't read the sprites.
        /// </summary>
        private int VisibleGap(int i, float k)
        {
            int layoutGap = Mathf.RoundToInt((rects[i - 1].xMin - rects[i].xMax) / k);
            if (!TryMargins(Still(carDefs[i - 1]), out RectOffset ahead) || !TryMargins(Still(carDefs[i]), out RectOffset behind))
                return int.MinValue;
            return layoutGap + ahead.left + behind.right;
        }

        private void DrawJoinReport(GameDefinition item, float k)
        {
            List<string> lines = new List<string>();
            int fixGap = int.MinValue;
            for (int i = 1; i < rects.Count; i++)
            {
                if (carDefs[i - 1] != item && carDefs[i] != item) continue;
                int gap = VisibleGap(i, k);
                string a = Name(carDefs[i - 1]), b = Name(carDefs[i]);
                string state = gap == int.MinValue ? "can't read the sprites" : gap == 0 ? "touching ✓" : gap > 0 ? $"gap {gap} px" : $"overlap {-gap} px";
                lines.Add($"{a} ↔ {b}: {state}");
                if (fixGap == int.MinValue && gap != int.MinValue && gap != 0) fixGap = gap;
            }
            // Wheel line: lowest opaque row of each car vs the rail.
            for (int i = 0; i < carDefs.Count; i++)
            {
                if (carDefs[i] != item || !TryMargins(Still(item), out RectOffset m)) continue;
                int bottom = Mathf.RoundToInt(rects[i].yMin / k) + m.bottom;
                if (bottom != 0) lines.Add($"{Name(item)} {(bottom > 0 ? $"floats {bottom} px above" : $"sinks {-bottom} px into")} the rail (Auto raise fixes it)");
                break;
            }
            if (lines.Count == 0) return;
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.HelpBox(string.Join("\n", lines), MessageType.None);
            using (new EditorGUI.DisabledScope(fixGap == int.MinValue))
                if (GUILayout.Button(new GUIContent("Fix\njoins", "Changes this model's join offset so its first join touches exactly."), GUILayout.Width(48f), GUILayout.Height(34f)))
                {
                    SerializedProperty j = so.FindProperty("look.joinOffsetPx");
                    j.intValue -= fixGap;
                }
            EditorGUILayout.EndHorizontal();
        }

        private static string Name(GameDefinition d) => d != null ? d.DisplayName : "(none)";

        // ------------------------------------------------------------------ Frames

        private void DrawFrames(GameDefinition item, TrainLookDef look)
        {
            TrainSpriteLook l = LookOf(item);
            int n = l.FrameCount;
            showFrames = EditorGUILayout.Foldout(showFrames, item is LocomotiveDef ? $"Frames ({n}) — drop your animation frames" : $"Sprite / frames ({n})", true);
            if (!showFrames) return;

            // Drop zone.
            Rect drop = GUILayoutUtility.GetRect(10f, 4000f, 40f, 40f);
            Event e = Event.current;
            bool hover = drop.Contains(e.mousePosition) && DragAndDrop.objectReferences.Length > 0;
            EditorGUI.DrawRect(drop, hover ? new Color(0.25f, 0.45f, 0.7f, 0.5f) : new Color(0f, 0f, 0f, 0.25f));
            GUI.Label(drop, item is LocomotiveDef
                ? "Drop sprites, a sliced sheet or PNG here → animation frames (name order).\nShift+drop adds to the end. You can also drop onto the box in the tree."
                : "Drop a sprite here (several = animated frames). Shift+drop adds.\nYou can also drop onto the box in the tree.", CenteredMini);
            if (hover && (e.type == EventType.DragUpdated || e.type == EventType.DragPerform))
            {
                List<Sprite> sprites = SpritesFrom(DragAndDrop.objectReferences);
                DragAndDrop.visualMode = sprites.Count > 0 ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
                if (e.type == EventType.DragPerform && sprites.Count > 0)
                {
                    DragAndDrop.AcceptDrag();
                    AssignFrames(item, sprites, e.shift);
                    so.Update();
                    focusFrame = -1;
                    e.Use();
                    GUIUtility.ExitGUI(); // the frame list changed size: start a fresh GUI pass
                }
                e.Use();
            }

            // Thumbnails.
            if (n > 0)
            {
                float thumb = 52f;
                int perRow = Mathf.Max(1, Mathf.FloorToInt((EditorGUIUtility.currentViewWidth - 40f) / (thumb + 4f)));
                List<Sprite> frames = l.frames;
                int at = carDefs.IndexOf(item);
                int playing = at >= 0 && at < phases.Count ? Mathf.FloorToInt(phases[at]) : 0;
                int shown = 0;
                for (int i = 0; i < frames.Count; i++)
                {
                    if (frames[i] == null) continue;
                    if (shown % perRow == 0) { if (shown > 0) EditorGUILayout.EndHorizontal(); EditorGUILayout.BeginHorizontal(); }
                    Rect r = GUILayoutUtility.GetRect(thumb, thumb, GUILayout.Width(thumb), GUILayout.Height(thumb));
                    bool current = focusFrame >= 0 ? focusFrame == shown : n > 1 && ((playing % n) + n) % n == shown;
                    EditorGUI.DrawRect(r, current ? new Color(0.9f, 0.7f, 0.2f, 0.6f) : new Color(0f, 0f, 0f, 0.3f));
                    DrawSprite(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 12f), frames[i], Color.white, true);
                    GUI.Label(new Rect(r.x, r.yMax - 12f, r.width, 12f), shown.ToString(), CenteredMini);
                    int index = i, visible = shown;
                    if (e.type == EventType.MouseDown && r.Contains(e.mousePosition))
                    {
                        if (e.button == 0) { focusFrame = focusFrame == visible ? -1 : visible; e.Use(); }
                        else if (e.button == 1) { FrameMenu(item, index); e.Use(); }
                    }
                    shown++;
                }
                if (shown > 0) EditorGUILayout.EndHorizontal();
                EditorGUILayout.LabelField(focusFrame >= 0 ? $"Showing frame {focusFrame} (click it again to play)." : "Click a frame to hold it in the preview; right-click to move or remove it.", EditorStyles.miniLabel);

                // Size / consistency.
                Sprite first = l.FirstFrame;
                Vector2Int size = new Vector2Int(Mathf.RoundToInt(first.rect.width), Mathf.RoundToInt(first.rect.height));
                List<string> odd = new List<string>();
                foreach (Sprite s in frames)
                    if (s != null && (Mathf.RoundToInt(s.rect.width) != size.x || Mathf.RoundToInt(s.rect.height) != size.y)) odd.Add($"{s.name} {s.rect.width:0}×{s.rect.height:0}");
                EditorGUILayout.LabelField($"{size.x} × {size.y} px  →  {size.x * look.PixelScale:0} × {size.y * look.PixelScale:0} UI px on the strip", EditorStyles.miniBoldLabel);
                if (odd.Count > 0) EditorGUILayout.HelpBox($"Frames should all be {size.x}×{size.y}; these differ: {string.Join(", ", odd)}. The car would jump.", MessageType.Warning);
                if (first.texture != null && first.texture.filterMode != FilterMode.Point)
                    EditorGUILayout.HelpBox("The sprite's texture isn't Point filtered, so pixels will look blurry.", MessageType.Info);
            }

            EditorGUILayout.BeginHorizontal();
            Texture2D sheet = (Texture2D)EditorGUILayout.ObjectField("Add from sheet", null, typeof(Texture2D), false);
            if (sheet != null) { AssignFrames(item, SpritesFrom(new Object[] { sheet }), n > 0 && Event.current.shift); so.Update(); GUIUtility.ExitGUI(); }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(n < 2))
            {
                if (GUILayout.Button("Sort by name", EditorStyles.miniButtonLeft))
                {
                    List<Sprite> f = new List<Sprite>(l.frames.FindAll(s => s != null));
                    f.Sort((a, b) => NaturalCompare(a.name, b.name));
                    AssignFrames(item, f, false); so.Update(); GUIUtility.ExitGUI();
                }
                if (GUILayout.Button("Reverse", EditorStyles.miniButtonMid))
                {
                    List<Sprite> f = new List<Sprite>(l.frames.FindAll(s => s != null));
                    f.Reverse();
                    AssignFrames(item, f, false); so.Update(); GUIUtility.ExitGUI();
                }
            }
            using (new EditorGUI.DisabledScope(n == 0))
                if (GUILayout.Button("Clear frames", EditorStyles.miniButtonRight))
                {
                    Undo.RecordObject(item, "Clear frames");
                    l.frames.Clear();
                    EditorUtility.SetDirty(item);
                    so.Update();
                    focusFrame = -1;
                    GUIUtility.ExitGUI();
                }
            EditorGUILayout.EndHorizontal();
            if (n == 0)
                EditorGUILayout.PropertyField(so.FindProperty("sideViewSprite"), new GUIContent("Still sprite (no frames)"));
        }

        private void FrameMenu(GameDefinition item, int index)
        {
            TrainSpriteLook l = LookOf(item);
            GenericMenu m = new GenericMenu();
            void Change(Action<List<Sprite>> a, string undo)
            {
                List<Sprite> f = new List<Sprite>(l.frames);
                a(f);
                Undo.RecordObject(item, undo);
                if (item is LocomotiveDef ld) ld.SetFrames(f); else if (item is WagonDef wd) wd.SetFrames(f);
                EditorUtility.SetDirty(item);
                so.Update();
                focusFrame = -1;
            }
            if (index > 0) m.AddItem(new GUIContent("Move left"), false, () => Change(f => { (f[index - 1], f[index]) = (f[index], f[index - 1]); }, "Move frame"));
            else m.AddDisabledItem(new GUIContent("Move left"));
            if (index < l.frames.Count - 1) m.AddItem(new GUIContent("Move right"), false, () => Change(f => { (f[index + 1], f[index]) = (f[index], f[index + 1]); }, "Move frame"));
            else m.AddDisabledItem(new GUIContent("Move right"));
            m.AddItem(new GUIContent("Duplicate"), false, () => Change(f => f.Insert(index, f[index]), "Duplicate frame"));
            m.AddItem(new GUIContent("Remove"), false, () => Change(f => f.RemoveAt(index), "Remove frame"));
            m.AddSeparator("");
            Sprite s = l.frames[index];
            m.AddItem(new GUIContent("Ping in Project"), false, () => EditorGUIUtility.PingObject(s));
            m.ShowAsContext();
        }

        // ------------------------------------------------------------------ Animation

        private void DrawAnimation(GameDefinition item, TrainLookDef look)
        {
            TrainSpriteLook l = LookOf(item);
            if (l.FrameCount < 2)
            {
                EditorGUILayout.HelpBox(item is LocomotiveDef
                    ? "Drop 2 or more frames above to animate the wheels."
                    : "One sprite = no animation. Drop several frames to animate this wagon's wheels too.", MessageType.None);
            }
            SerializedProperty p = so.FindProperty("look");
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(p.FindPropertyRelative("mode"));
            if (l.mode == TrainAnimMode.MatchGroundSpeed)
            {
                EditorGUILayout.PropertyField(p.FindPropertyRelative("wheelDiameterPx"), new GUIContent("Wheel diameter (px)"));
                EditorGUILayout.PropertyField(p.FindPropertyRelative("framesPerTurn"), new GUIContent("Frames per wheel turn", "0 = all frames are one turn."));
            }
            else EditorGUILayout.PropertyField(p.FindPropertyRelative("fps"));
            EditorGUILayout.PropertyField(p.FindPropertyRelative("speedMultiplier"));
            EditorGUI.indentLevel--;
            if (l.FrameCount >= 2)
            {
                float fpsNow = l.FramesPerSecond(speedUi / look.PixelScale, true);
                EditorGUILayout.LabelField(l.mode == TrainAnimMode.MatchGroundSpeed
                    ? $"At {speedUi:0} px/s: {fpsNow:0.#} fps ({fpsNow / Mathf.Max(1, l.framesPerTurn > 0 ? l.framesPerTurn : l.FrameCount):0.##} turns/s). Stops with the train."
                    : $"{fpsNow:0.#} fps{(l.mode == TrainAnimMode.FixedFpsWhileMoving ? " while moving" : ", always")}.", EditorStyles.miniLabel);
                if (l.mode == TrainAnimMode.MatchGroundSpeed && fpsNow > 30f)
                    EditorGUILayout.HelpBox("Over ~30 fps the wheels can look like they spin backwards. A bigger wheel diameter or more frames per turn helps.", MessageType.None);
            }
        }

        // ------------------------------------------------------------------ Placement

        private void DrawPlacement(GameDefinition item, TrainLookDef look)
        {
            SerializedProperty p = so.FindProperty("look");
            EditorGUI.indentLevel++;
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PropertyField(p.FindPropertyRelative("raisePx"), new GUIContent("Raise (px)", "Up (+) or down (−) in sprite pixels."));
            bool canRead = TryMargins(Still(item), out RectOffset m);
            using (new EditorGUI.DisabledScope(!canRead))
                if (GUILayout.Button(new GUIContent("Auto", "Puts the lowest visible pixel row (the wheels) exactly on the rail."), EditorStyles.miniButton, GUILayout.Width(44f)))
                    p.FindPropertyRelative("raisePx").intValue = -m.bottom;
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.PropertyField(p.FindPropertyRelative("joinOffsetPx"), new GUIContent(item is LocomotiveDef ? "Join behind (px)" : "Join in front (px)",
                "0 = touching. + adds space, − overlaps. Sprites sliced at the couplings need 0."));
            EditorGUILayout.PropertyField(so.FindProperty("visualTint"), new GUIContent("Tint"));
            if (item is LocomotiveDef loco)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.PropertyField(so.FindProperty("smokePointPx"), new GUIContent("Smoke point (px)", "From the sprite's bottom-left. (-1, -1) = old Smoke Emitter Offset."));
                pickSmoke = GUILayout.Toggle(pickSmoke, new GUIContent("Pick", "Then click the locomotive in the preview."), EditorStyles.miniButton, GUILayout.Width(40f));
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.PropertyField(so.FindProperty("lampPointPx"), new GUIContent("Headlamp (px)", "From the sprite's bottom-left: where the light shines from at night. (-1, -1) = the usual place."));
                pickLamp = GUILayout.Toggle(pickLamp, new GUIContent("Pick", "Then click the lamp in the preview."), EditorStyles.miniButton, GUILayout.Width(40f));
                if (pickLamp) pickSmoke = false;
                EditorGUILayout.EndHorizontal();
                if (!loco.HasSmokePoint) EditorGUILayout.LabelField("   Using the old Smoke Emitter Offset (scaled).", EditorStyles.miniLabel);
            }
            EditorGUI.indentLevel--;
            if (!look.sizeFromSprites || !look.snugCars)
                EditorGUILayout.HelpBox("The shared train look has " + (!look.sizeFromSprites ? "'Size from sprites' " : "") + (!look.snugCars ? "'Snug cars' " : "") +
                                        "off, so the old Visual Size / Coupler Gap values are used.", MessageType.Warning);
        }

        // ------------------------------------------------------------------ Vibration

        private void DrawVibration(LocomotiveDef loco, TrainLookDef shared)
        {
            // Per-locomotive modifier on top of whichever vibration it uses.
            SerializedProperty amount = so.FindProperty("shakeAmount");
            EditorGUILayout.Slider(amount, 0f, 2f, new GUIContent("Shake amount (this loco)", "0 = no shaking (bullet train), 1 = normal, 2 = double."));
            float a = amount.floatValue;
            EditorGUILayout.LabelField(a <= 0.001f ? "   Doesn't shake at all." : a < 0.4f ? "   Barely shakes (smooth modern train)." : a < 0.8f ? "   Shakes a little." : a <= 1.2f ? "   Normal shaking." : "   Rattles more than normal (old / heavy engine).", EditorStyles.miniLabel);

            SerializedProperty custom = so.FindProperty("customVibration");
            EditorGUILayout.BeginHorizontal();
            int pick = GUILayout.Toolbar(custom.boolValue ? 1 : 0, new[] { "Shared vibration", "This locomotive's own" }, EditorStyles.miniButton);
            EditorGUILayout.EndHorizontal();
            if ((pick == 1) != custom.boolValue)
            {
                custom.boolValue = pick == 1;
                if (pick == 1)
                {
                    so.ApplyModifiedProperties();
                    Undo.RecordObject(loco, "Own vibration");
                    loco.Vibration.CopyFrom((shared != null ? shared : TrainLookDef.Default).defaultVibration);
                    EditorUtility.SetDirty(loco);
                    so.Update();
                }
            }
            if (custom.boolValue)
            {
                DrawVibrationFields(so.FindProperty("vibration"));
                if (GUILayout.Button(new GUIContent("Reset to the soft defaults", "Gentle sway, smooth rail-joint bumps, slow shudders, eased movement."), EditorStyles.miniButton))
                {
                    so.ApplyModifiedProperties();
                    Undo.RecordObject(loco, "Soft vibration");
                    loco.Vibration.CopyFrom(new TrainVibration());
                    EditorUtility.SetDirty(loco);
                    so.Update();
                }
            }
            else
            {
                EditorGUILayout.HelpBox("Uses the shared vibration (below, under Shared train look). Pick 'This locomotive's own' to tune it just for this model — it starts as a copy.", MessageType.None);
            }
        }

        private static void DrawVibrationFields(SerializedProperty v)
        {
            if (v == null) return;
            EditorGUI.indentLevel++;
            SerializedProperty it = v.Copy();
            SerializedProperty end = v.GetEndProperty();
            bool enter = true;
            while (it.NextVisible(enter) && !SerializedProperty.EqualContents(it, end))
            {
                enter = false;
                EditorGUILayout.PropertyField(it, true);
            }
            EditorGUI.indentLevel--;
        }

        private void DrawShared(TrainLookDef shared)
        {
            if (shared == null)
            {
                EditorGUILayout.HelpBox("No TrainLook asset yet: the built-in defaults are used (pixel scale 2, snug cars, default vibration).", MessageType.Info);
                if (GUILayout.Button("Create TrainLook asset")) LookAsset(true);
                return;
            }
            UnityEditor.Editor.CreateCachedEditor(shared, null, ref lookEditor);
            SerializedObject lso = lookEditor.serializedObject;
            lso.Update();
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(lso.FindProperty("pixelScale"));
            EditorGUILayout.PropertyField(lso.FindProperty("sizeFromSprites"));
            EditorGUILayout.PropertyField(lso.FindProperty("snugCars"));
            EditorGUILayout.LabelField("Global track (every background)", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(lso.FindProperty("trackEnabled"), new GUIContent("Draw track"));
            SerializedProperty track = lso.FindProperty("track");
            EditorGUILayout.PropertyField(track.FindPropertyRelative("sprite"), new GUIContent("Track sprite"));
            EditorGUILayout.PropertyField(track.FindPropertyRelative("y"), new GUIContent("Track height (y)"));
            EditorGUILayout.PropertyField(track.FindPropertyRelative("scale"), new GUIContent("Track scale"));
            EditorGUILayout.PropertyField(lso.FindProperty("trainHeight"), new GUIContent("Train height (y)"));
            EditorGUILayout.LabelField("Default vibration", EditorStyles.boldLabel);
            DrawVibrationFields(lso.FindProperty("defaultVibration"));
            EditorGUI.indentLevel--;
            if (lso.ApplyModifiedProperties()) shared.MarkChanged();
            if (GUILayout.Button(new GUIContent("Reset vibration to the soft defaults", "Gentle sway, smooth rail-joint bumps, slow shudders, eased movement."), EditorStyles.miniButton))
            {
                Undo.RecordObject(shared, "Soft vibration");
                shared.defaultVibration.CopyFrom(new TrainVibration());
                EditorUtility.SetDirty(shared);
                shared.MarkChanged();
                lso.Update();
            }
            if (GUILayout.Button("Select TrainLook asset", EditorStyles.miniButton)) { Selection.activeObject = shared; EditorGUIUtility.PingObject(shared); }
        }

        // ================================================================== Pixels

        private static readonly Dictionary<string, (long stamp, Texture2D tex)> pixelCache = new Dictionary<string, (long, Texture2D)>();
        private static readonly Dictionary<Sprite, (long stamp, RectOffset m)> marginCache = new Dictionary<Sprite, (long, RectOffset)>();

        /// <summary>Transparent columns / rows at each edge of a sprite (read from its PNG). False if it can't be read.</summary>
        public static bool TryMargins(Sprite s, out RectOffset margins)
        {
            margins = null;
            if (s == null || s.texture == null) return false;
            string path = AssetDatabase.GetAssetPath(s.texture);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
            long stamp = File.GetLastWriteTimeUtc(path).Ticks;
            if (marginCache.TryGetValue(s, out var mc) && mc.stamp == stamp) { margins = mc.m; return margins != null; }

            Texture2D tex = null;
            if (pixelCache.TryGetValue(path, out var pc) && pc.stamp == stamp) tex = pc.tex;
            else
            {
                if (pc.tex != null) Object.DestroyImmediate(pc.tex);
                try
                {
                    tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                    if (!tex.LoadImage(File.ReadAllBytes(path))) { Object.DestroyImmediate(tex); tex = null; }
                }
                catch { tex = null; }
                pixelCache[path] = (stamp, tex);
            }
            if (tex == null || tex.width != s.texture.width || tex.height != s.texture.height) { marginCache[s] = (stamp, null); return false; }

            Rect r = s.rect;
            int x0 = Mathf.RoundToInt(r.x), y0 = Mathf.RoundToInt(r.y), w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
            Color32[] px = tex.GetPixels32();
            int tw = tex.width;
            bool Opaque(int x, int y) => px[(y0 + y) * tw + x0 + x].a > 8;
            int left = 0, right = 0, bottom = 0, top = 0;
            for (; left < w; left++) { bool any = false; for (int y = 0; y < h && !any; y++) any = Opaque(left, y); if (any) break; }
            for (; right < w; right++) { bool any = false; for (int y = 0; y < h && !any; y++) any = Opaque(w - 1 - right, y); if (any) break; }
            for (; bottom < h; bottom++) { bool any = false; for (int x = 0; x < w && !any; x++) any = Opaque(x, bottom); if (any) break; }
            for (; top < h; top++) { bool any = false; for (int x = 0; x < w && !any; x++) any = Opaque(x, h - 1 - top); if (any) break; }
            if (left >= w) { left = right = 0; bottom = top = 0; } // fully transparent
            margins = new RectOffset(left, right, top, bottom);
            marginCache[s] = (stamp, margins);
            return true;
        }

        // ================================================================== Drawing helpers

        private static GUIStyle centeredMini;
        private static GUIStyle CenteredMini => centeredMini ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, wordWrap = true };

        /// <summary>Draws a sprite into <paramref name="r"/> (stretched, or fitted keeping its aspect).</summary>
        public static void DrawSprite(Rect r, Sprite s, Color tint, bool fit = false)
        {
            if (s == null || s.texture == null) return;
            Texture2D tex = s.texture;
            Rect tr = s.textureRect;
            Rect uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
            if (fit)
            {
                float aspect = tr.width / Mathf.Max(1f, tr.height);
                if (aspect > r.width / Mathf.Max(1f, r.height)) { float h = r.width / aspect; r.y += (r.height - h) * 0.5f; r.height = h; }
                else { float w = r.height * aspect; r.x += (r.width - w) * 0.5f; r.width = w; }
            }
            Color old = GUI.color;
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(r, tex, uv);
            GUI.color = old;
        }

        private static readonly Regex Digits = new Regex(@"\d+|\D+");

        /// <summary>"Loco_2" before "Loco_10".</summary>
        public static int NaturalCompare(string a, string b)
        {
            if (a == b) return 0;
            if (a == null) return -1;
            if (b == null) return 1;
            MatchCollection ma = Digits.Matches(a), mb = Digits.Matches(b);
            for (int i = 0; i < Mathf.Min(ma.Count, mb.Count); i++)
            {
                string x = ma[i].Value, y = mb[i].Value;
                bool nx = char.IsDigit(x[0]), ny = char.IsDigit(y[0]);
                int c;
                if (nx && ny && long.TryParse(x, out long lx) && long.TryParse(y, out long ly)) c = lx.CompareTo(ly);
                else c = string.Compare(x, y, StringComparison.OrdinalIgnoreCase);
                if (c != 0) return c;
            }
            return ma.Count.CompareTo(mb.Count);
        }
    }
}
