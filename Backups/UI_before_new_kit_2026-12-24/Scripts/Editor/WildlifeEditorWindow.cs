using System.Collections.Generic;
using System.Linq;
using TrainIdle.Data;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// TrainIdle ▸ Art ▸ Wildlife Editor: the station birds in one place.
    /// Left: settings (who, how many, how skittish, coming back) and each species with animated previews.
    /// Right: the station building big — click to add a perch, drag to move it, right-click to delete — and a live
    /// preview that runs the same flock simulation as the game: Train arrives / waits / leaves, birds return, repopulate.
    /// </summary>
    public sealed class WildlifeEditorWindow : EditorWindow
    {
        // Strip numbers (BottomStripWorldView): where the station sits when docked / enters / leaves, and the train's front.
        private const float DockedX = 580f, EnterX = 1700f, ExitX = -240f, BaseY = 56f, TrainRestX = 640f;
        private const float ArriveTime = 5f, LeaveTime = 2.5f, ViewW = 1100f, ViewH = 230f;

        [SerializeField] private StationWildlifeDef settings;
        [SerializeField] private int stationIndex;       // 0 = default building, 1.. = StationDef
        [SerializeField] private bool closeUp = true;
        [SerializeField] private float previewSpeed = 1f;
        [SerializeField] private float leftWidth = 380f;
        [SerializeField] private Vector2 leftScroll;
        [SerializeField] private bool foldSettings = true, foldSpecies = true, foldStation = true;

        private enum Phase { Waiting, Arriving, Docked, Leaving, Gone }

        private readonly PerchedBirdFlock flock = new PerchedBirdFlock();
        private readonly List<Vector2> perchPx = new List<Vector2>();
        private List<StationDef> stations = new List<StationDef>();
        private SerializedObject settingsSO;
        private readonly Dictionary<CritterDef, SerializedObject> critterSO = new Dictionary<CritterDef, SerializedObject>();
        private readonly Dictionary<CritterDef, bool> critterFold = new Dictionary<CritterDef, bool>();
        private Phase phase = Phase.Docked;
        private float phaseTime, stationX = DockedX;
        private double lastTime;
        private float animClock;
        private int dragPerch = -1, hoverPerch = -1;
        private int seed = 1;
        private Sprite defaultBuilding;
        private Rect canvasRect;
        private float camX, camY, zoom = 1f;

        [MenuItem("TrainIdle/Art/Wildlife Editor", priority = 46)]
        public static void Open()
        {
            WildlifeEditorWindow w = GetWindow<WildlifeEditorWindow>();
            w.titleContent = new GUIContent("Wildlife", EditorGUIUtility.IconContent("d_PreMatCube").image);
            w.minSize = new Vector2(900f, 520f);
            w.Show();
        }

        private void OnEnable()
        {
            if (settings == null) settings = AssetDatabase.LoadAssetAtPath<StationWildlifeDef>(WildlifeContent.DefaultSettingsPath);
            RefreshStations();
            defaultBuilding = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Sprites/World/Spr_Station_Depot.png");
            lastTime = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
            Undo.undoRedoPerformed += OnUndo;
            Repopulate(docked: true);
        }

        private void OnDisable()
        {
            EditorApplication.update -= Tick;
            Undo.undoRedoPerformed -= OnUndo;
        }

        private void OnUndo() { settingsSO?.Update(); RebuildPerches(); Repaint(); }

        private void RefreshStations()
        {
            stations = AssetDatabase.FindAssets("t:StationDef").Select(g => AssetDatabase.LoadAssetAtPath<StationDef>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(s => s != null).OrderBy(s => s.DisplayName).ToList();
            stationIndex = Mathf.Clamp(stationIndex, 0, stations.Count);
        }

        private StationDef Station => stationIndex > 0 && stationIndex <= stations.Count ? stations[stationIndex - 1] : null;
        private StationWildlifeDef Effective => Station != null && Station.WildlifeOverride != null ? Station.WildlifeOverride : settings;
        private bool UsesOwnPerches => Station != null && Station.BirdPerches != null && Station.BirdPerches.Count > 0;
        private Vector2 BuildingSize => Station != null ? Station.BuildingSize : new Vector2(248f, 112f);
        private Sprite BuildingSprite => Station != null && Station.BuildingSprite != null ? Station.BuildingSprite : defaultBuilding;

        /// <summary>The perch list being edited: the station's own ones, or the settings' default ones.</summary>
        private List<Vector2> EditedPerches
        {
            get
            {
                if (UsesOwnPerches) return Station.BirdPerches;
                StationWildlifeDef d = Effective;
                return d != null ? d.perches : null;
            }
        }

        private Object PerchOwner => UsesOwnPerches ? Station : (Object)Effective;

        // ------------------------------------------------------------------ Simulation

        private void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            float dt = Mathf.Min(0.1f, (float)(now - lastTime)) * previewSpeed;
            lastTime = now;
            animClock += dt;
            phaseTime += dt;
            bool moving = false, docked = false;
            switch (phase)
            {
                case Phase.Waiting:
                    stationX = EnterX;
                    break;
                case Phase.Arriving:
                {
                    // Eases in like a braking train.
                    float t = Mathf.Clamp01(phaseTime / ArriveTime);
                    stationX = Mathf.Lerp(EnterX, DockedX, 1f - (1f - t) * (1f - t));
                    moving = t < 1f;
                    if (t >= 1f) { phase = Phase.Docked; phaseTime = 0f; }
                    break;
                }
                case Phase.Docked:
                    stationX = DockedX; docked = true;
                    break;
                case Phase.Leaving:
                {
                    float t = Mathf.Clamp01(phaseTime / LeaveTime);
                    stationX = Mathf.Lerp(DockedX, ExitX, t * t);
                    moving = true;
                    if (t >= 1f) { phase = Phase.Gone; phaseTime = 0f; }
                    break;
                }
                case Phase.Gone:
                    stationX = ExitX;
                    break;
            }
            flock.Update(dt, NoseX - stationX, moving, docked);
            Repaint();
        }

        private float NoseX => TrainRestX + 130f;

        private void Repopulate(bool docked)
        {
            RebuildPerches();
            seed++;
            flock.Begin(Effective, perchPx, seed * 7919, docked);
        }

        private void RebuildPerches()
        {
            perchPx.Clear();
            List<Vector2> norm = UsesOwnPerches ? Station.BirdPerches : Effective != null ? Effective.perches : null;
            Vector2 size = BuildingSize;
            if (norm != null) foreach (Vector2 n in norm) perchPx.Add(new Vector2(Mathf.Round(n.x * size.x), Mathf.Round(n.y * size.y)));
            flock.SetPerches(perchPx);
        }

        private void StartArrival()
        {
            phase = Phase.Waiting;
            Repopulate(docked: false);
            phase = Phase.Arriving; phaseTime = 0f;
        }

        // ------------------------------------------------------------------ GUI

        private void OnGUI()
        {
            if (settingsSO == null || settingsSO.targetObject != settings) settingsSO = settings != null ? new SerializedObject(settings) : null;
            DrawToolbar();
            Rect body = new Rect(0f, 22f, position.width, position.height - 22f);
            Rect left = new Rect(body.x, body.y, leftWidth, body.height);
            Rect right = new Rect(left.xMax + 4f, body.y, body.width - left.width - 4f, body.height);
            GUILayout.BeginArea(left);
            leftScroll = EditorGUILayout.BeginScrollView(leftScroll);
            DrawLeft();
            EditorGUILayout.EndScrollView();
            GUILayout.EndArea();
            EditorGUI.DrawRect(new Rect(left.xMax + 1f, body.y, 2f, body.height), new Color(0f, 0f, 0f, 0.3f));
            DrawRight(right);
        }

        private void DrawToolbar()
        {
            GUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label("Settings", GUILayout.Width(56f));
            StationWildlifeDef ns = (StationWildlifeDef)EditorGUILayout.ObjectField(settings, typeof(StationWildlifeDef), false, GUILayout.Width(220f));
            if (ns != settings) { settings = ns; settingsSO = null; Repopulate(phase == Phase.Docked); }
            if (settings == null && GUILayout.Button("Create wildlife content", EditorStyles.toolbarButton))
            {
                WildlifeContent.EnsureAll(addAmbientToAutumnForest: false);
                settings = AssetDatabase.LoadAssetAtPath<StationWildlifeDef>(WildlifeContent.DefaultSettingsPath);
                Repopulate(true);
            }
            GUILayout.Space(10f);
            GUILayout.Label("Station", GUILayout.Width(48f));
            string[] names = new[] { "Default building" }.Concat(stations.Select(s => s.DisplayName)).ToArray();
            int ni = EditorGUILayout.Popup(stationIndex, names, EditorStyles.toolbarPopup, GUILayout.Width(180f));
            if (ni != stationIndex) { stationIndex = ni; Repopulate(phase == Phase.Docked); }
            if (GUILayout.Button(new GUIContent("↻", "Find stations again"), EditorStyles.toolbarButton, GUILayout.Width(22f))) RefreshStations();
            GUILayout.FlexibleSpace();
            closeUp = GUILayout.Toggle(closeUp, new GUIContent("Close-up", "Zoom on the building (off = the whole strip)"), EditorStyles.toolbarButton);
            GUILayout.Label("Speed", GUILayout.Width(38f));
            previewSpeed = GUILayout.HorizontalSlider(previewSpeed, 0.1f, 3f, GUILayout.Width(80f));
            GUILayout.Label($"{previewSpeed:0.0}×", GUILayout.Width(30f));
            GUILayout.EndHorizontal();
        }

        // ------------------------------------------------------------------ Left: settings

        private void DrawLeft()
        {
            if (settings == null)
            {
                EditorGUILayout.HelpBox("No Station Wildlife settings yet. Click Create wildlife content (toolbar) to make the Pigeon, Sparrow and default settings, or pick your own asset.", MessageType.Info);
                return;
            }
            DrawStationSection();
            StationWildlifeDef eff = Effective;
            if (eff != settings) EditorGUILayout.HelpBox($"This station uses its own settings: {eff.name}. Edits below change that asset.", MessageType.None);
            SerializedObject so = eff == settings ? settingsSO : SO(eff);
            so.Update();
            foldSettings = EditorGUILayout.Foldout(foldSettings, "Birds at stations", true, EditorStyles.foldoutHeader);
            if (foldSettings)
            {
                EditorGUI.BeginChangeCheck();
                SerializedProperty p = so.GetIterator();
                p.NextVisible(true); // m_Script
                while (p.NextVisible(false))
                {
                    if (p.name == "perches") continue; // placed on the building, right
                    EditorGUILayout.PropertyField(p, true);
                }
                if (EditorGUI.EndChangeCheck()) { so.ApplyModifiedProperties(); critterSO.Clear(); }
                int n = eff.perches != null ? eff.perches.Count : 0;
                EditorGUILayout.LabelField("Default perches", $"{n} — click the building to add, drag to move, right-click to delete", EditorStyles.miniLabel);
            }

            foldSpecies = EditorGUILayout.Foldout(foldSpecies, "Species", true, EditorStyles.foldoutHeader);
            if (foldSpecies && eff.species != null)
            {
                foreach (CritterDef c in eff.species.Where(x => x != null).Distinct()) DrawCritter(c);
                if (GUILayout.Button(new GUIContent("New species…", "A new Critter asset (copy of the first species) to edit and add to the list"))) NewSpecies(eff);
            }
        }

        private SerializedObject SO(Object o)
        {
            if (o is CritterDef c)
            {
                if (!critterSO.TryGetValue(c, out SerializedObject so) || so.targetObject == null) critterSO[c] = so = new SerializedObject(c);
                return so;
            }
            return new SerializedObject(o);
        }

        private void DrawStationSection()
        {
            StationDef st = Station;
            foldStation = EditorGUILayout.Foldout(foldStation, st == null ? "Default building" : "Station: " + st.DisplayName, true, EditorStyles.foldoutHeader);
            if (foldStation)
            {
                if (st == null)
                {
                    EditorGUILayout.LabelField("Every station without its own perches uses the default perches on this building.", EditorStyles.wordWrappedMiniLabel);
                }
                else
                {
                    SerializedObject so = new SerializedObject(st);
                    so.Update();
                    EditorGUI.BeginChangeCheck();
                    EditorGUILayout.PropertyField(so.FindProperty("noBirds"), new GUIContent("No birds here"));
                    EditorGUILayout.PropertyField(so.FindProperty("wildlifeOverride"), new GUIContent("Own settings", "Empty = the default settings (toolbar)."));
                    bool own = UsesOwnPerches;
                    bool nown = EditorGUILayout.Toggle(new GUIContent("Own perches", "Place perches just for this station's building. Off = the default perches."), own);
                    if (EditorGUI.EndChangeCheck())
                    {
                        so.ApplyModifiedProperties();
                        if (nown != own)
                        {
                            Undo.RecordObject(st, "Own perches");
                            st.BirdPerches.Clear();
                            if (nown) st.BirdPerches.AddRange(Effective != null ? Effective.perches : new List<Vector2>(StationWildlifeDef.DefaultPerches));
                            EditorUtility.SetDirty(st);
                        }
                        Repopulate(phase == Phase.Docked);
                    }
                    if (st.BirdPerches.Count == 0 && !own && st.BuildingSprite != null && st.BuildingSprite != defaultBuilding)
                        EditorGUILayout.HelpBox("This station has its own building sprite: turn on Own perches to place birds on its roof.", MessageType.Info);
                }
            }
            GUILayout.Space(4f);
        }

        private void DrawCritter(CritterDef c)
        {
            if (!critterFold.TryGetValue(c, out bool open)) open = false;
            EditorGUILayout.BeginHorizontal();
            open = EditorGUILayout.Foldout(open, c.displayName, true);
            GUILayout.FlexibleSpace();
            // Animated thumbnails: idle, fly.
            DrawAnimThumb(c.idle, c.spritesFaceRight, 28f);
            DrawAnimThumb(c.fly, c.spritesFaceRight, 28f);
            if (GUILayout.Button(new GUIContent("Select", "Show the asset"), EditorStyles.miniButton, GUILayout.Width(48f))) { Selection.activeObject = c; EditorGUIUtility.PingObject(c); }
            EditorGUILayout.EndHorizontal();
            critterFold[c] = open;
            if (!open) return;
            EditorGUI.indentLevel++;
            SerializedObject so = SO(c);
            so.Update();
            EditorGUI.BeginChangeCheck();
            SerializedProperty p = so.GetIterator();
            p.NextVisible(true);
            while (p.NextVisible(false)) EditorGUILayout.PropertyField(p, true);
            if (EditorGUI.EndChangeCheck()) so.ApplyModifiedProperties();
            // Every animation, playing.
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(EditorGUI.indentLevel * 15f);
            GUILayout.Label("Idle", EditorStyles.miniLabel, GUILayout.Width(26f)); DrawAnimThumb(c.idle, true, 40f);
            for (int i = 0; i < c.fidgets.Count; i++) { GUILayout.Label("F" + (i + 1), EditorStyles.miniLabel, GUILayout.Width(18f)); DrawAnimThumb(c.fidgets[i], true, 40f); }
            GUILayout.Label("Fly", EditorStyles.miniLabel, GUILayout.Width(22f)); DrawAnimThumb(c.fly, true, 40f);
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
            EditorGUI.indentLevel--;
            GUILayout.Space(4f);
        }

        private void DrawAnimThumb(CritterAnim a, bool faceRight, float size)
        {
            Rect r = GUILayoutUtility.GetRect(size, size, GUILayout.Width(size), GUILayout.Height(size));
            EditorGUI.DrawRect(r, new Color(0.55f, 0.7f, 0.85f, 1f));
            if (a == null || !a.HasFrames) return;
            float dur = a.Duration;
            float t = a.loop || dur <= 0f ? animClock : animClock % (dur + 0.6f); // one-shots replay with a short pause
            Sprite s = a.FrameAt(t);
            if (s == null) return;
            float k = Mathf.Floor(Mathf.Min((size - 4f) / s.rect.width, (size - 4f) / s.rect.height));
            k = Mathf.Max(1f, k);
            Vector2 sz = s.rect.size * k;
            DrawSprite(new Rect(r.center.x - sz.x * 0.5f, r.center.y - sz.y * 0.5f, sz.x, sz.y), s, false, Color.white);
        }

        private void NewSpecies(StationWildlifeDef eff)
        {
            CritterDef src = eff.species.FirstOrDefault(x => x != null);
            string path = EditorUtility.SaveFilePanelInProject("New species", "Critter_New", "asset", "Name the new species", WildlifeContent.DataDir);
            if (string.IsNullOrEmpty(path)) return;
            CritterDef c = src != null ? Instantiate(src) : CreateInstance<CritterDef>();
            c.displayName = System.IO.Path.GetFileNameWithoutExtension(path).Replace("Critter_", "");
            AssetDatabase.CreateAsset(c, path);
            Undo.RecordObject(eff, "Add species");
            eff.species.Add(c);
            while (eff.weights.Count < eff.species.Count) eff.weights.Add(1f);
            EditorUtility.SetDirty(eff);
            AssetDatabase.SaveAssets();
            critterFold[c] = true;
        }

        // ------------------------------------------------------------------ Right: building + preview

        private void DrawRight(Rect r)
        {
            // Preview controls
            Rect bar = new Rect(r.x + 6f, r.y + 6f, r.width - 12f, 24f);
            GUILayout.BeginArea(bar);
            GUILayout.BeginHorizontal();
            Color bg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.55f, 0.9f, 0.6f);
            if (GUILayout.Button(new GUIContent("Train arrives", "New birds sit on the roof, then the train rolls in from the right and they fly off as it gets close."), GUILayout.Height(22f))) StartArrival();
            GUI.backgroundColor = bg;
            if (GUILayout.Button(new GUIContent("Train leaves", "The train pulls out: the birds still sitting fly off."), GUILayout.Height(22f)))
            {
                if (phase != Phase.Docked) { phase = Phase.Docked; stationX = DockedX; }
                phase = Phase.Leaving; phaseTime = 0f;
            }
            if (GUILayout.Button(new GUIContent("Bird returns", "One bird flies back to a free perch now."), GUILayout.Height(22f))) flock.CallOneBack(NoseX - stationX);
            if (GUILayout.Button(new GUIContent("Startle", "Every sitting bird flies off now."), GUILayout.Height(22f))) flock.StartleAll(NoseX - stationX);
            if (GUILayout.Button(new GUIContent("Repopulate", "Roll new birds with the train waiting at the station."), GUILayout.Height(22f))) { phase = Phase.Docked; phaseTime = 0f; Repopulate(true); }
            GUILayout.FlexibleSpace();
            GUILayout.Label(Status(), EditorStyles.miniLabel);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            canvasRect = new Rect(r.x + 6f, bar.yMax + 6f, r.width - 12f, r.height - bar.height - 36f);
            SetCamera();
            DrawScene();
            HandlePerchInput();
            GUI.Label(new Rect(canvasRect.x, canvasRect.yMax + 2f, canvasRect.width, 18f),
                $"Perches ({(UsesOwnPerches ? "this station's own" : "default")}): click the building to add · drag to move · right-click to delete.   Red mark = where the train's front makes the nearest sitting bird fly off.",
                EditorStyles.miniLabel);
        }

        private string Status()
        {
            int sit = flock.Count(PerchedBirdFlock.BirdState.Perched) + flock.Count(PerchedBirdFlock.BirdState.Alert);
            int fly = flock.Count(PerchedBirdFlock.BirdState.Flying) + flock.Count(PerchedBirdFlock.BirdState.Landing);
            return $"{phase}  ·  {sit} sitting · {fly} flying";
        }

        private void SetCamera()
        {
            Vector2 size = BuildingSize;
            if (closeUp)
            {
                zoom = Mathf.Max(1f, Mathf.Floor(Mathf.Min(canvasRect.width / (size.x * 1.7f), canvasRect.height / (size.y * 2.4f)) * 2f) / 2f);
                camX = DockedX + size.x * 0.5f;
                camY = BaseY + size.y * 0.75f;
            }
            else
            {
                zoom = Mathf.Min(canvasRect.width / ViewW, canvasRect.height / ViewH);
                camX = ViewW * 0.5f;
                camY = ViewH * 0.5f;
            }
        }

        private Vector2 ToScreen(float x, float y) =>
            new Vector2(canvasRect.center.x + (x - camX) * zoom, canvasRect.center.y - (y - camY) * zoom);

        private Vector2 ToStrip(Vector2 screen) =>
            new Vector2(camX + (screen.x - canvasRect.center.x) / zoom, camY - (screen.y - canvasRect.center.y) / zoom);

        private void DrawScene()
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.BeginClip(canvasRect);
            Rect local = new Rect(0f, 0f, canvasRect.width, canvasRect.height);
            Vector2 off = canvasRect.position;
            // Sky + ground
            EditorGUI.DrawRect(local, new Color(0.62f, 0.78f, 0.9f));
            float groundTop = ToScreen(0f, BaseY).y - off.y;
            EditorGUI.DrawRect(new Rect(0f, groundTop, local.width, local.height - groundTop), new Color(0.35f, 0.55f, 0.3f));
            float railY = ToScreen(0f, 59f).y - off.y;
            EditorGUI.DrawRect(new Rect(0f, railY - 2f * zoom, local.width, Mathf.Max(1f, 2f * zoom)), new Color(0.55f, 0.58f, 0.62f));
            // Strip top edge (where birds leave the view)
            float top = ToScreen(0f, ViewH).y - off.y;
            if (top > 0f) EditorGUI.DrawRect(new Rect(0f, top, local.width, 1f), new Color(1f, 1f, 1f, 0.35f));

            // Building
            Vector2 size = BuildingSize;
            Vector2 bl = ToScreen(stationX, BaseY) - off;
            Rect br = new Rect(bl.x, bl.y - size.y * zoom, size.x * zoom, size.y * zoom);
            Sprite b = BuildingSprite;
            Color tint = Station != null ? Station.BuildingTint : Color.white;
            if (b != null) DrawSprite(br, b, false, tint);
            else EditorGUI.DrawRect(br, new Color(0.45f, 0.35f, 0.3f));

            // Train: a block whose right edge is the train's front
            Vector2 nose = ToScreen(NoseX, 59f) - off;
            Rect tr = new Rect(nose.x - 130f * zoom, nose.y - 40f * zoom, 130f * zoom, 40f * zoom);
            EditorGUI.DrawRect(tr, new Color(0.2f, 0.18f, 0.22f, 0.85f));
            GUI.Label(new Rect(tr.x + 4f, tr.y + 2f, tr.width, 16f), "train →", EditorStyles.whiteMiniLabel);

            // Perches
            for (int i = 0; i < perchPx.Count; i++)
            {
                Vector2 p = ToScreen(stationX + perchPx[i].x, BaseY + perchPx[i].y) - off;
                Color c = i == dragPerch ? new Color(1f, 0.85f, 0.2f) : i == hoverPerch ? new Color(1f, 1f, 1f) : new Color(1f, 1f, 1f, 0.6f);
                EditorGUI.DrawRect(new Rect(p.x - 4f, p.y - 1f, 8f, 2f), c);
                EditorGUI.DrawRect(new Rect(p.x - 1f, p.y - 7f, 2f, 6f), c);
            }

            // Startle mark: where the train's front makes the nearest sitting bird fly off
            int nearestBird = -1; float nearestDx = float.MaxValue;
            for (int i = 0; i < flock.Birds.Count; i++)
            {
                PerchedBirdFlock.Bird bird = flock.Birds[i];
                if (bird.State != PerchedBirdFlock.BirdState.Perched) continue;
                float dx = bird.Pos.x + stationX - NoseX;
                if (dx < nearestDx) { nearestDx = dx; nearestBird = i; }
            }
            if (nearestBird >= 0)
            {
                PerchedBirdFlock.Bird bird = flock.Birds[nearestBird];
                Vector2 a = ToScreen(stationX + bird.Pos.x - bird.StartleAt, BaseY) - off;
                Vector2 bp = ToScreen(stationX + bird.Pos.x, BaseY + bird.Pos.y) - off;
                EditorGUI.DrawRect(new Rect(a.x - 1f, a.y - 24f * zoom, 2f, 24f * zoom), new Color(1f, 0.3f, 0.3f, 0.8f));
                EditorGUI.DrawRect(new Rect(a.x, bp.y + 2f, Mathf.Max(0f, bp.x - a.x), 1f), new Color(1f, 0.3f, 0.3f, 0.5f));
            }

            // Birds
            foreach (PerchedBirdFlock.Bird bird in flock.Birds)
            {
                Sprite s = PerchedBirdFlock.SpriteFor(bird);
                if (s == null) continue;
                float k = bird.Species != null ? bird.Species.scale : 1f;
                Vector2 p = PerchedBirdFlock.DrawPosition(bird);
                Vector2 sp = ToScreen(stationX + Mathf.Round(p.x), BaseY + Mathf.Round(p.y)) - off;
                Vector2 sz = new Vector2(Mathf.Round(s.rect.width * k), Mathf.Round(s.rect.height * k)) * zoom;
                float shade = 1f + bird.Shade;
                DrawSprite(new Rect(sp.x - sz.x * 0.5f, sp.y - sz.y, sz.x, sz.y), s, PerchedBirdFlock.Mirrored(bird), new Color(shade, shade, shade, 1f));
            }
            GUI.EndClip();
        }

        private static void DrawSprite(Rect r, Sprite s, bool mirror, Color tint)
        {
            if (s == null || s.texture == null) return;
            Rect tr = s.textureRect;
            Texture t = s.texture;
            Rect uv = new Rect(tr.x / t.width, tr.y / t.height, tr.width / t.width, tr.height / t.height);
            if (mirror) uv = new Rect(uv.xMax, uv.y, -uv.width, uv.height);
            Color old = GUI.color;
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(r, t, uv, true);
            GUI.color = old;
        }

        // ------------------------------------------------------------------ Perch editing

        private void HandlePerchInput()
        {
            Event e = Event.current;
            List<Vector2> list = EditedPerches;
            Object owner = PerchOwner;
            if (list == null || owner == null) return;
            Vector2 size = BuildingSize;
            Vector2 strip = ToStrip(e.mousePosition);
            Vector2 local = new Vector2(strip.x - stationX, strip.y - BaseY);
            Vector2 norm = new Vector2(Mathf.Clamp01(Mathf.Round(local.x) / size.x), Mathf.Clamp(Mathf.Round(local.y) / size.y, 0f, 1.5f));

            int near = -1; float best = 10f;
            for (int i = 0; i < perchPx.Count; i++)
            {
                Vector2 p = ToScreen(stationX + perchPx[i].x, BaseY + perchPx[i].y);
                float d = Vector2.Distance(p, e.mousePosition);
                if (d < best) { best = d; near = i; }
            }
            if (e.type == EventType.MouseMove && near != hoverPerch) { hoverPerch = near; Repaint(); }
            if (!canvasRect.Contains(e.mousePosition) && dragPerch < 0) return;
            bool editable = phase == Phase.Docked || phase == Phase.Gone || phase == Phase.Waiting;

            switch (e.type)
            {
                case EventType.MouseDown when e.button == 0 && editable:
                    if (near >= 0) dragPerch = near;
                    else if (local.x >= 0f && local.x <= size.x && local.y >= 0f && local.y <= size.y * 1.5f)
                    {
                        Undo.RecordObject(owner, "Add perch");
                        list.Add(norm);
                        EditorUtility.SetDirty(owner);
                        dragPerch = list.Count - 1;
                        RebuildPerches();
                        Repopulate(phase == Phase.Docked);
                    }
                    e.Use();
                    break;
                case EventType.MouseDrag when dragPerch >= 0 && dragPerch < list.Count:
                    Undo.RecordObject(owner, "Move perch");
                    list[dragPerch] = norm;
                    EditorUtility.SetDirty(owner);
                    RebuildPerches();
                    e.Use();
                    break;
                case EventType.MouseUp when dragPerch >= 0:
                    dragPerch = -1;
                    AssetDatabase.SaveAssetIfDirty(owner);
                    e.Use();
                    break;
                case EventType.MouseDown when e.button == 1 && near >= 0:
                    Undo.RecordObject(owner, "Delete perch");
                    list.RemoveAt(near);
                    EditorUtility.SetDirty(owner);
                    hoverPerch = -1;
                    Repopulate(phase == Phase.Docked);
                    e.Use();
                    break;
            }
        }
    }
}
