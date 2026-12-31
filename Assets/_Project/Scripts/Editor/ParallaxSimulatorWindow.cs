using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// TrainIdle ▸ Art ▸ Parallax Simulator — build and tune a layered background for the bottom strip.
    ///
    /// Layout: toolbar · live preview of the real strip (1264 × 230 canvas px, ground, rails, a train) · transport bar
    /// (play, speed, view toggles) · layer list + depth map on the left · inspector on the right · status bar.
    /// Every edit changes the <see cref="ParallaxBackgroundDef"/> asset (with Undo), so a running game updates live.
    /// Parallax uses a logarithmic slider, so 0.001 → 0.01 gets as much room as 0.1 → 1.
    /// </summary>
    public sealed class ParallaxSimulatorWindow : EditorWindow, IHasCustomMenu
    {
        // Strip geometry (canvas pixels, y up from the strip's bottom edge).
        public const float ViewW = 1264f;
        public const float ViewH = 230f;
        private const float GroundY = 14f;
        private const float RailsY = 48f;
        /// <summary>Where the wheels stand: Train height (TrainLook), the same for every train and background.</summary>
        private float TrainY => SimTrainLook().trainHeight;
        private const float TrainRightX = 640f;
        private const float PixelsPerSimSpeed = 18f;
        private const float LabelW = 96f;
        private const float StatusH = 22f;
        private const float ToolbarH = 22f;

        private static readonly string[] ModeNames = { "Tile", "Stretch", "Scatter", "Occasional", "Row" };
        private static readonly string[] ModeHelp =
        {
            "Repeats edge to edge (plus Gap) forever: mountains, forests, plains.",
            "Fills the strip above Y and never scrolls: sky gradients.",
            "Single sprites at seeded random distances between Gap and Gap Max: poles, rocks, clouds.",
            "Shows up now and then at random times: wildlife, bird flocks, planes, balloons, shooting stars.",
            "Start, repeating middle, end: groups out in the country, one unbroken line through towns. Electric poles, fences, walls.",
        };
        private static readonly string[] BackdropNames = { "Checker", "Dark", "Desktop" };

        // ------------------------------------------------------------------ Persistent window state
        [SerializeField] private ParallaxBackgroundDef def;
        [SerializeField] private float groundSpeed = 300f;
        [SerializeField] private bool playing = true;
        [SerializeField] private bool showGround = true;
        [SerializeField] private bool showTrain = true;
        [SerializeField] private bool showGuides;
        [SerializeField] private bool showGameFrame = true;
        [SerializeField] private bool showTown = true;
        [Tooltip("Ground pixels between the preview's pretend towns.")]
        [SerializeField] private float townEvery = 6000f;
        [Tooltip("Which town passes by in the preview. Empty = all stations in turn.")]
        [SerializeField] private StationDef onlyTown;
        [System.NonSerialized] private List<StationDef> stations;

        /// <summary>
        /// The preview's pretend towns, like in the game: the one the train left and the next one, one every townEvery px. The
        /// first one comes in from the right.
        /// </summary>
        private void PreviewTowns(out ParallaxTown previous, out ParallaxTown next)
        {
            float spacing = Mathf.Max(800f, townEvery), dock = ViewW * 0.5f;
            float at = scroll + dock - ViewW - 500f;
            int n = Mathf.FloorToInt(at / spacing);
            float x = dock - (at - n * spacing);
            previous = ParallaxTown.At(x, PreviewStation(n));
            next = ParallaxTown.At(x + spacing, PreviewStation(n + 1));
            if (previous.Station != null) previous.Level = previous.Station.MaxTownLevel;
            if (next.Station != null) next.Level = next.Station.MaxTownLevel;
        }

        private StationDef PreviewStation(int n)
        {
            if (onlyTown != null) return onlyTown;
            if (stations == null) stations = BuildingContent.Stations();
            return stations.Count == 0 ? null : stations[((n % stations.Count) + stations.Count) % stations.Count];
        }

        private void UpdatePreviewTowns()
        {
            if (!showTown) { sim.SetTowns(ParallaxTown.None, ParallaxTown.None, ViewW * 0.5f); return; }
            PreviewTowns(out ParallaxTown previous, out ParallaxTown next);
            sim.SetTowns(previous, next, ViewW * 0.5f);
        }
        [System.NonSerialized] private float gameZoomCache = 1.5f, gameZoomCheckedAt = -99f;

        /// <summary>Background ▸ Lower ground in whole pixels: the preview draws the scene this much lower, like the game.</summary>
        private float Drop => def != null ? def.GroundDrop : 0f;

        /// <summary>The strip's default scene zoom (looked up every few seconds; 1.5 when no strip is in the scene).</summary>
        private float GameZoom
        {
            get
            {
                float now = (float)EditorApplication.timeSinceStartup;
                if (now - gameZoomCheckedAt > 3f)
                {
                    gameZoomCheckedAt = now;
                    gameZoomCache = FindFirstObjectByType<BottomStripWorldView>() != null ? BottomStripWorldView.DefaultZoomInScene : 1.5f;
                }
                return Mathf.Max(1f, gameZoomCache);
            }
        }
        [SerializeField] private bool showOutlines = true;
        [SerializeField] private bool crisp = true;
        [SerializeField] private int backdrop;
        [SerializeField] private bool driveGame;
        [SerializeField] private int selected = -1;
        [SerializeField] private int solo = -1;
        [SerializeField] private float leftWidth = 340f;
        [SerializeField] private bool foldSprite = true, foldMotion = true, foldPlacement = true, foldLook = true;
        [SerializeField] private bool foldBackground = true, foldShortcuts, foldVariation = true, foldEvents = true, foldTowns = true, foldRow = true;
        [SerializeField] private float zoom;                   // 0 = fit the whole strip
        [SerializeField] private Vector2 pan;                  // strip pixels at the preview's top-left when zoomed (y down)
        [SerializeField] private bool pixelGrid = true;
        [SerializeField] private int trainPreset = 1;          // 0 = game's starter train, 1..n = TrainIdler presets, -1 = custom
        [SerializeField] private float trainScale = 1f;        // canvas px per sprite pixel (TrainIdler sprites)
        [SerializeField] private float wagonGap = 1f;
        [SerializeField] private Sprite customLoco;
        [SerializeField] private Sprite[] customWagons = new Sprite[4];

        // ------------------------------------------------------------------ Runtime state
        private SerializedObject so;
        private ReorderableList list;
        private float scroll;
        private float simTime;
        private double lastTick, lastRepaint;
        private Vector2 listScroll, inspectorScroll;
        private readonly List<ParallaxPlacement> placements = new List<ParallaxPlacement>();
        private readonly List<ParallaxProblem> problems = new List<ParallaxProblem>();
        private int problemsVersion = -1;
        private ParallaxBackgroundDef problemsDef;
        private Sprite grass, ballast, rail, bottomBar;
        private string usedInGame;
        private float drawnSprites;
        private float inspectorWidth = 400f;

        // Preview interaction
        private Rect previewRect;
        private float previewK = 1f;
        private int hoverLayer = -1;
        private Vector2 hoverPoint;
        private int dragLayer = -1;
        private Vector2 dragStartMouse;
        private float dragStartY, dragStartOffset;
        private bool splitterDrag;
        private bool panDrag;
        private Vector2 panStart;
        private Rect viewport;
        private Vector2 previewOrigin;
        private readonly ParallaxSimulation sim = new ParallaxSimulation();
        private int depthDrag = -1;

        // ================================================================== Open / lifecycle

        [MenuItem("TrainIdle/Art/Parallax Simulator", priority = 45)]
        public static void Open()
        {
            ParallaxSimulatorWindow w = GetWindow<ParallaxSimulatorWindow>();
            w.titleContent = new GUIContent("Parallax Simulator", EditorGUIUtility.FindTexture("d_ViewToolOrbit") ?? EditorGUIUtility.FindTexture("ViewToolOrbit"));
            w.minSize = new Vector2(900f, 620f);
            w.Show();
        }

        /// <summary>Opens the simulator on a specific background (used by the asset inspector and double-click).</summary>
        public static void Open(ParallaxBackgroundDef d)
        {
            Open();
            GetWindow<ParallaxSimulatorWindow>().SetDef(d);
        }

        [UnityEditor.Callbacks.OnOpenAsset]
        private static bool OnOpenAsset(int instanceId, int line)
        {
#pragma warning disable CS0618
            if (!(EditorUtility.InstanceIDToObject(instanceId) is ParallaxBackgroundDef d)) return false;
#pragma warning restore CS0618
            Open(d);
            return true;
        }

        private void OnEnable()
        {
            wantsMouseMove = true;
            EditorApplication.update += OnEditorUpdate;
            Undo.undoRedoPerformed += OnUndoRedo;
            lastTick = EditorApplication.timeSinceStartup;
            grass = FindSprite("Spr_Bg_GrassStrip");
            ballast = FindSprite("Spr_Theme_StripBallast");
            rail = FindSprite("Spr_Bg_SteelRail");
            bottomBar = FindSprite("Spr_Theme_StripBottomBar");
            if (def == null) def = FindDefaultDef();
            SetDef(def, keepSelection: true);
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnEditorUpdate;
            Undo.undoRedoPerformed -= OnUndoRedo;
            ParallaxPreview.GroundSpeedOverride = null;
            sim.Dispose();
        }

        private void OnFocus()
        {
            usedInGame = null;
            stations = null;
        }

        private void OnUndoRedo()
        {
            if (def == null) return;
            def.MarkChanged();
            so?.Update();
            ClampSelection();
            Repaint();
        }

        private void SetDef(ParallaxBackgroundDef d, bool keepSelection = false)
        {
            def = d;
            so = d != null ? new SerializedObject(d) : null;
            list = null;
            usedInGame = null;
            problemsVersion = -1;
            sim.Reset();
            if (!keepSelection) { selected = d != null && d.layers.Count > 0 ? 0 : -1; solo = -1; }
            ClampSelection();
            Repaint();
        }

        private void ClampSelection()
        {
            int n = def != null ? def.layers.Count : 0;
            if (selected >= n) selected = n - 1;
            if (solo >= n) solo = -1;
        }

        private void OnEditorUpdate()
        {
            double now = EditorApplication.timeSinceStartup;
            // Real elapsed time: Unity calls this less often when the editor is idle (no mouse movement), so a small
            // cap here made the preview run slow until the mouse moved. Long gaps are split into small steps.
            float dt = Mathf.Clamp((float)(now - lastTick), 0f, 0.5f);
            lastTick = now;
            if (playing)
            {
                while (dt > 0f)
                {
                    float step = Mathf.Min(dt, 0.05f);
                    dt -= step;
                    scroll += groundSpeed * step;
                    simTime += step;
                    if (def != null) sim.Advance(def, scroll, simTime, ViewW, ViewH);
                    StepGameTrain(step);
                }
                // 60 fps like the game: every repaint redraws the whole window (layer list, inspector, preview).
                if (now - lastRepaint > 1.0 / 60.0) { lastRepaint = now; Repaint(); }
            }
            ParallaxPreview.GroundSpeedOverride = driveGame && Application.isPlaying ? (playing ? groundSpeed : 0f) : (float?)null;
        }

        private void OnInspectorUpdate()
        {
            if (!playing) Repaint(); // pick up edits made in the Inspector
        }

        public void AddItemsToMenu(GenericMenu menu)
        {
            menu.AddItem(new GUIContent("Reset view settings"), false, () =>
            {
                groundSpeed = 300f; playing = true; showGround = showTrain = showOutlines = crisp = true; showGuides = false;
                backdrop = 0; leftWidth = 340f; trainScale = 1f; wagonGap = 1f; trainPreset = 1;
                Repaint();
            });
            menu.AddItem(new GUIContent("Create AutumnForest example"), false, CreateExample);
        }

        // ================================================================== GUI root

        [System.NonSerialized] private double guiStart;
        [System.NonSerialized] private float guiMs;

        private void OnGUI()
        {
            if (Event.current.type == EventType.Repaint) guiStart = EditorApplication.timeSinceStartup;
            Styles.Init();
            if (def != null && (so == null || so.targetObject != def)) so = new SerializedObject(def);
            HandleShortcuts();

            DrawToolbar(new Rect(0f, 0f, position.width, ToolbarH));
            if (def == null)
            {
                DrawEmptyState(new Rect(0f, ToolbarH, position.width, position.height - ToolbarH));
                return;
            }
            if (Event.current.type == EventType.Layout) so.Update(); // once per frame, not on every GUI event
            RefreshProblems();

            // Preview: "Fit" shows the whole strip (snapped to whole-pixel zoom when Crisp); a zoom level shows part of it
            // with panning (middle mouse, scroll bars, Ctrl/Cmd + wheel zooms at the cursor).
            float y = ToolbarH + 6f;
            float maxW = position.width - 16f;
            float maxH = Mathf.Max(150f, (position.height - ToolbarH) * 0.42f);
            float k;
            Rect vp;
            bool needH = false, needV = false;
            if (zoom <= 0f)
            {
                k = Mathf.Min(maxW / ViewW, maxH / ViewH);
                if (crisp) k = k >= 1f ? Mathf.Floor(k) : Mathf.Floor(k * 4f) / 4f;
                k = Mathf.Max(0.25f, k);
                vp = new Rect(Mathf.Round((position.width - ViewW * k) * 0.5f), y, ViewW * k, ViewH * k);
                pan = Vector2.zero;
            }
            else
            {
                k = zoom;
                needV = ViewH * k > maxH + 0.5f;
                float vw = Mathf.Min(maxW - (needV ? 14f : 0f), ViewW * k);
                float vh = Mathf.Min(maxH, ViewH * k);
                needH = ViewW * k > vw + 0.5f;
                vp = new Rect(Mathf.Round((position.width - vw - (needV ? 14f : 0f)) * 0.5f), y, vw, vh);
                ClampPan(vp, k);
            }
            previewK = k;
            previewRect = vp;
            viewport = vp;
            previewOrigin = new Vector2(Mathf.Round(-pan.x * k), Mathf.Round((Drop - pan.y) * k)); // Lower ground pushes the scene down
            DrawPreview(vp, k);
            DrawZoomOverlay(vp);
            HandlePreviewInput(vp, k);
            HandleDragAndDrop(vp);
            y = vp.yMax + 2f;
            if (needV)
            {
                float ny = GUI.VerticalScrollbar(new Rect(vp.xMax + 2f, vp.y, 12f, vp.height), pan.y, vp.height / k, 0f, ViewH);
                if (!Mathf.Approximately(ny, pan.y)) { pan.y = ny; Repaint(); }
            }
            if (needH)
            {
                float nx = GUI.HorizontalScrollbar(new Rect(vp.x, y, vp.width, 12f), pan.x, vp.width / k, 0f, ViewW);
                if (!Mathf.Approximately(nx, pan.x)) { pan.x = nx; Repaint(); }
                y += 13f;
            }
            y += 4f;

            DrawTransportBar(new Rect(0f, y, position.width, 24f));
            y += 25f;
            DrawViewBar(new Rect(0f, y, position.width, 22f));
            y += 23f;

            Rect status = new Rect(0f, position.height - StatusH, position.width, StatusH);
            Rect body = new Rect(0f, y + 2f, position.width, status.y - y - 2f);
            EditorGUI.DrawRect(new Rect(0f, body.y - 1f, position.width, 1f), Styles.Border);
            leftWidth = Mathf.Clamp(leftWidth, 260f, position.width - 380f);
            Rect left = new Rect(body.x, body.y, leftWidth, body.height);
            Rect splitter = new Rect(left.xMax, body.y, 5f, body.height);
            Rect right = new Rect(splitter.xMax, body.y, body.width - splitter.xMax, body.height);

            DrawLayersPanel(left);
            DrawSplitter(splitter);
            DrawInspectorPanel(right);
            DrawStatusBar(status);

            if (so.ApplyModifiedProperties()) Changed();
            if (Event.current.type == EventType.Repaint)
                guiMs = Mathf.Lerp(guiMs, (float)((EditorApplication.timeSinceStartup - guiStart) * 1000.0), 0.15f);
        }

        // ================================================================== Toolbar

        private void DrawToolbar(Rect r)
        {
            GUILayout.BeginArea(r);
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            ParallaxBackgroundDef picked = (ParallaxBackgroundDef)EditorGUILayout.ObjectField(def, typeof(ParallaxBackgroundDef), false, GUILayout.Width(240f));
            if (picked != def) SetDef(picked);
            if (GUILayout.Button("New", EditorStyles.toolbarDropDown, GUILayout.Width(52f)))
            {
                GenericMenu m = new GenericMenu();
                m.AddItem(new GUIContent("Empty background…"), false, CreateEmpty);
                m.AddItem(new GUIContent("From a folder of PNGs…"), false, CreateFromFolder);
                m.AddItem(new GUIContent("AutumnForest example"), false, CreateExample);
                if (def != null) { m.AddSeparator(""); m.AddItem(new GUIContent("Duplicate this background"), false, DuplicateDef); }
                m.ShowAsContext();
            }
            GUILayout.FlexibleSpace();
            if (Application.isPlaying)
            {
                Color c = GUI.contentColor;
                GUI.contentColor = Styles.Live;
                GUILayout.Label(new GUIContent("● LIVE", "Play mode: every edit shows in the running game right away."), EditorStyles.toolbarButton);
                GUI.contentColor = c;
            }
            if (def != null)
            {
                if (GUILayout.Button(new GUIContent("Export", "Save the current frame as a PNG (uses the Ground / Train toggles)."), EditorStyles.toolbarDropDown, GUILayout.Width(60f)))
                {
                    GenericMenu m = new GenericMenu();
                    foreach (int s in new[] { 1, 2, 4 }) m.AddItem(new GUIContent($"PNG {s}× ({ViewW * s:0}×{ViewH * s:0})"), false, () => ExportPng(s));
                    m.ShowAsContext();
                }
                bool dirty = EditorUtility.IsDirty(def);
                if (GUILayout.Button(new GUIContent(dirty ? "Save *" : "Save", "Write the asset to disk (Ctrl/Cmd+S also works)."), EditorStyles.toolbarButton, GUILayout.Width(50f)))
                    AssetDatabase.SaveAssetIfDirty(def);
                if (GUILayout.Button(new GUIContent("Ping", "Show the asset in the Project window."), EditorStyles.toolbarButton)) EditorGUIUtility.PingObject(def);
                using (new EditorGUI.DisabledScope(Application.isPlaying))
                {
                    Color bg = GUI.backgroundColor;
                    GUI.backgroundColor = Styles.Go;
                    if (GUILayout.Button(new GUIContent("Use in game", Application.isPlaying
                            ? "Leave Play mode to install it (edits to the asset still show live)."
                            : "Make this the bottom strip's default background (prefab + open scene). Regions can still override it."),
                            EditorStyles.toolbarButton, GUILayout.Width(84f)))
                    {
                        AssetDatabase.SaveAssetIfDirty(def);
                        if (ParallaxContent.InstallInStrip(def)) ShowNotification(new GUIContent($"'{def.DisplayName}' is now the strip background."));
                        usedInGame = null;
                    }
                    GUI.backgroundColor = bg;
                }
            }
            EditorGUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawEmptyState(Rect r)
        {
            EditorGUI.DrawRect(r, Styles.PanelBg);
            Rect card = new Rect(r.center.x - 240f, r.y + 60f, 480f, 250f);
            EditorGUI.DrawRect(card, Styles.SectionBg);
            GUILayout.BeginArea(new Rect(card.x + 20f, card.y + 16f, card.width - 40f, card.height - 32f));
            GUILayout.Label("Parallax Simulator", Styles.Title);
            GUILayout.Label("Pick a background in the toolbar, or start one:", Styles.Hint);
            GUILayout.Space(10f);
            if (GUILayout.Button("Open the AutumnForest example", GUILayout.Height(28f))) CreateExample();
            if (GUILayout.Button("New empty background…", GUILayout.Height(24f))) CreateEmpty();
            if (GUILayout.Button("New from a folder of PNGs…", GUILayout.Height(24f))) CreateFromFolder();
            GUILayout.Space(10f);
            GUILayout.Label("Or drag sprites / PNGs onto this window: each becomes a layer.", Styles.Hint);
            GUILayout.EndArea();
            HandleDragAndDrop(r);
        }

        // ================================================================== Preview

        private interface ICanvas
        {
            void Sprite(Rect strip, Sprite s, Color tint, bool flip);
            void Fill(Rect strip, Color c);
        }

        /// <summary>Draws into the window: strip pixels × k, offset by the preview's corner.</summary>
        private sealed class GuiCanvas : ICanvas
        {
            public Vector2 Origin;
            public float K;
            public int Count;
            public Rect ToGui(Rect s) => new Rect(Origin.x + s.x * K, Origin.y + s.y * K, s.width * K, s.height * K);
            public void Sprite(Rect strip, Sprite s, Color tint, bool flip) { DrawSpriteGui(ToGui(strip), s, tint, flip); Count++; }
            public void Fill(Rect strip, Color c) => EditorGUI.DrawRect(ToGui(strip), c);
        }

        /// <summary>Draws into the active RenderTexture (PNG export). Strip pixels × scale, y down.</summary>
        private sealed class TextureCanvas : ICanvas
        {
            public float Scale;
            public float Shift; // Lower ground: the scene is drawn this many strip pixels lower
            public void Sprite(Rect strip, Sprite s, Color tint, bool flip)
            {
                if (s == null || s.texture == null) return;
                Rect uv = SpriteUv(s, flip);
                Graphics.DrawTexture(Scaled(strip), s.texture, uv, 0, 0, 0, 0, tint * 0.5f);
            }
            public void Fill(Rect strip, Color c) => Graphics.DrawTexture(Scaled(strip), Texture2D.whiteTexture, new Rect(0, 0, 1, 1), 0, 0, 0, 0, c * 0.5f);
            private Rect Scaled(Rect r) => new Rect(r.x * Scale, (r.y + Shift) * Scale, r.width * Scale, r.height * Scale);
        }

        /// <summary>Background colour, back layers, ground, train, front layers — shared by the preview and the PNG export.</summary>
        private void DrawScene(ICanvas c)
        {
            UpdatePreviewTowns();
            if (def.backgroundColor.a > 0.001f) c.Fill(new Rect(0f, -Drop, ViewW, ViewH + Drop), def.backgroundColor);
            for (int i = 0; i < def.layers.Count; i++)
                if (def.layers[i] != null && def.layers[i].DrawGroup == 0) DrawLayer(c, i);

            if (showGround)
            {
                StripSprite(c, bottomBar, 0f, 0f, ViewW, 14f, new Color(0.16f, 0.15f, 0.20f));
                bool globalTrack = SimTrainLook().HasTrack && !def.hideGlobalTrack;
                if (!def.customGround)
                {
                    StripSprite(c, grass, 0f, 14f, ViewW, 34f, new Color(0.34f, 0.47f, 0.24f));
                    StripSprite(c, ballast, 0f, 48f, ViewW, 10f, new Color(0.45f, 0.40f, 0.36f), tiled: true);
                    if (!globalTrack) StripSprite(c, rail, 0f, 56f, ViewW, 4f, new Color(0.65f, 0.65f, 0.70f));
                }
                // Ground layers (the background's own grass / ballast / sleepers / rails / trackside bits).
                for (int i = 0; i < def.layers.Count; i++)
                    if (def.layers[i] != null && def.layers[i].DrawGroup == 1) DrawLayer(c, i);
                // The global track (TrainLook ▸ Track): the same in every background, over the ground, under the train.
                if (globalTrack && solo < 0)
                {
                    TrainLookDef tl = SimTrainLook();
                    tl.GetTrackPlacements(scroll, simTime, 0f, ViewW, ViewH, placements);
                    foreach (ParallaxPlacement p in placements)
                        c.Sprite(ToStripRect(p, def.snapToPixels), tl.track.GetSpriteAt(p.Variant, p.AnimTime, p.AnimPhase), p.ColorFor(tl.track.tint), p.Flip);
                }
            }
            if (showTrain) DrawTrain(c);

            for (int i = 0; i < def.layers.Count; i++)
                if (def.layers[i] != null && def.layers[i].DrawGroup == 2) DrawLayer(c, i);
        }

        private void DrawLayer(ICanvas c, int index)
        {
            ParallaxLayerDef layer = def.layers[index];
            if (solo >= 0 && solo != index) return;
            sim.GetPlacements(def, layer, scroll, simTime, ViewW, ViewH + Drop, placements);
            foreach (ParallaxPlacement p in placements)
                c.Sprite(ToStripRect(p, def.snapToPixels), layer.SpriteFor(p), p.ColorFor(layer.tint), p.Flip);
        }

        /// <summary>Placement (y up) → strip rect (y down). Smooth (sub-pixel) like the game, unless the background snaps to pixels.</summary>
        private static Rect ToStripRect(ParallaxPlacement p, bool snap = false)
        {
            float h = Mathf.Round(p.Height);
            if (snap) return new Rect(Mathf.Round(p.X), ViewH - Mathf.Round(p.Y) - h, Mathf.Round(p.Width), h);
            return new Rect(p.X, ViewH - p.Y - h, Mathf.Round(p.Width), h);
        }

        private void StripSprite(ICanvas c, Sprite s, float x, float y, float w, float h, Color fallback, bool tiled = false)
        {
            Rect r = new Rect(x, ViewH - y - h, w, h);
            if (s == null || s.texture == null) { c.Fill(r, fallback); return; }
            if (!tiled) { c.Sprite(r, s, Color.white, false); return; }
            float tw = Mathf.Round(s.rect.width * (h / Mathf.Max(1f, s.rect.height)));
            float start = -Mathf.Repeat(scroll, Mathf.Max(1f, tw));
            for (float tx = start; tx < w; tx += tw) c.Sprite(new Rect(x + tx, r.y, tw, h), s, Color.white, false);
        }

        private void DrawTrain(ICanvas c)
        {
            if (trainPreset != 0)
            {
                IReadOnlyList<ParallaxTrainPresets.Preset> presets = ParallaxTrainPresets.All;
                if (trainPreset < 0)
                {
                    List<ParallaxTrainPresets.Car> cars = new List<ParallaxTrainPresets.Car>();
                    if (customLoco != null) cars.Add(new ParallaxTrainPresets.Car { Frames = new[] { customLoco } });
                    if (customWagons != null)
                        foreach (Sprite w in customWagons)
                            if (w != null) cars.Add(new ParallaxTrainPresets.Car { Frames = new[] { w } });
                    if (cars.Count > 0) { DrawSpriteTrain(c, cars); return; }
                }
                else if (trainPreset - 1 < presets.Count) { DrawSpriteTrain(c, presets[trainPreset - 1].Cars); return; }
            }
            DrawGameTrain(c);
        }

        /// <summary>Front car first; its right edge sits where the game's locomotive does. Animated cars cycle with distance.</summary>
        private void DrawSpriteTrain(ICanvas c, IReadOnlyList<ParallaxTrainPresets.Car> cars)
        {
            float x = TrainRightX;
            int frameStep = Mathf.FloorToInt(scroll / 10f);
            foreach (ParallaxTrainPresets.Car car in cars)
            {
                if (car?.Frames == null || car.Frames.Length == 0) continue;
                Sprite s = car.Frames[((frameStep % car.Frames.Length) + car.Frames.Length) % car.Frames.Length];
                if (s == null) continue;
                float w = Mathf.Round(s.rect.width * trainScale);
                float h = Mathf.Round(s.rect.height * trainScale);
                float y = TrainY - Mathf.Round(car.Lift * trainScale);
                x -= w;
                c.Sprite(new Rect(x, ViewH - y - h, w, h), s, Color.white, false);
                x -= wagonGap;
            }
        }

        [System.NonSerialized] private readonly TrainMotion gameTrainMotion = new TrainMotion();
        [System.NonSerialized] private readonly List<TrainCarInfo> gameTrainCars = new List<TrainCarInfo>();
        [System.NonSerialized] private readonly List<Rect> gameTrainRects = new List<Rect>();
        [System.NonSerialized] private GameBalance simBalance;

        private GameBalance SimBalance()
        {
            if (simBalance == null) simBalance = AssetDatabase.LoadAssetAtPath<GameBalance>("Assets/_Project/Data/GameBalance.asset");
            return simBalance;
        }

        private TrainLookDef SimTrainLook()
        {
            GameBalance bal = SimBalance();
            return bal != null && bal.trainLook != null ? bal.trainLook : TrainLookDef.Default;
        }

        /// <summary>Vibration of the game's starter train (same code as the strip).</summary>
        private void StepGameTrain(float dt)
        {
            GameBalance bal = SimBalance();
            TrainLookDef look = SimTrainLook();
            LocomotiveDef loco = bal != null ? bal.starterLocomotive : null;
            TrainVibration v = loco != null ? loco.VibrationOrDefault(look) : look.defaultVibration;
            gameTrainMotion.Step(v, dt, groundSpeed / look.PixelScale, playing && groundSpeed > 1f, loco != null ? loco.ShakeAmount : 1f);
        }

        /// <summary>Frame of an animated car for the current scroll / time (stateless, so scrubbing works too).</summary>
        private int SimFrame(TrainSpriteLook l, float pixelScale)
        {
            if (l == null || l.FrameCount < 2) return 0;
            float k = Mathf.Max(0f, l.speedMultiplier);
            switch (l.mode)
            {
                case TrainAnimMode.MatchGroundSpeed:
                    int perTurn = l.framesPerTurn > 0 ? l.framesPerTurn : l.FrameCount;
                    return Mathf.FloorToInt(Mathf.Abs(scroll) / pixelScale / (Mathf.PI * Mathf.Max(1f, l.wheelDiameterPx)) * perTurn * k);
                default:
                    return Mathf.FloorToInt(simTime * l.fps * k);
            }
        }

        /// <summary>The game's starter train, laid out, animated and shaking exactly like the strip.</summary>
        private void DrawGameTrain(ICanvas c)
        {
            GameBalance bal = SimBalance();
            TrainLookDef look = SimTrainLook();
            float k = look.PixelScale;
            LocomotiveDef loco = bal != null ? bal.starterLocomotive : null;
            List<TrainSpriteLook> looks = new List<TrainSpriteLook>();
            List<Sprite> stills = new List<Sprite>();
            List<Color> tints = new List<Color>();
            gameTrainCars.Clear();
            gameTrainCars.Add(TrainCarInfo.From(loco));
            looks.Add(loco != null ? loco.Look : null);
            stills.Add(loco != null ? loco.SideViewSprite : null);
            tints.Add(loco != null ? loco.VisualTint : Color.white);
            if (bal != null && bal.starterWagons != null)
                foreach (WagonDef w in bal.starterWagons)
                {
                    if (w == null) continue;
                    gameTrainCars.Add(TrainCarInfo.From(w));
                    looks.Add(w.Look);
                    stills.Add(w.SideViewSprite);
                    tints.Add(w.VisualTint);
                }
            TrainLayout.Compute(look, gameTrainCars, gameTrainRects);
            float shake = gameTrainMotion.TrainOffsetX() * k;
            for (int i = 0; i < gameTrainRects.Count; i++)
            {
                Rect r = gameTrainRects[i];
                float lift = gameTrainMotion.CarLift(i, -r.xMax / k, r.width / k) * k;
                Rect strip = new Rect(TrainRightX + r.xMin + shake, ViewH - TrainY - r.yMin - lift - r.height, r.width, r.height);
                Sprite s = looks[i] != null ? looks[i].GetFrame(SimFrame(looks[i], k), stills[i]) : stills[i];
                if (s != null) c.Sprite(strip, s, tints[i], false);
                else c.Fill(strip, i == 0 ? new Color(0.8f, 0.2f, 0.15f) : new Color(0.28f, 0.44f, 0.58f));
            }
        }

        private void DrawPreview(Rect r, float k)
        {
            // Frame + backdrop
            EditorGUI.DrawRect(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), Color.black);
            if (Event.current.type != EventType.Repaint) return;
            switch (backdrop)
            {
                case 0: DrawChecker(r); break;
                case 1: EditorGUI.DrawRect(r, new Color(0.10f, 0.11f, 0.16f)); break;
                default: EditorGUI.DrawRect(r, new Color(0.24f, 0.42f, 0.62f)); break; // desktop-ish blue
            }

            GUI.BeginClip(r);
            GuiCanvas canvas = new GuiCanvas { Origin = previewOrigin, K = k };
            DrawScene(canvas);
            drawnSprites = canvas.Count;

            if (zoom > 0f && pixelGrid && k >= 4f) DrawPixelGrid(r, k);

            // Selection / hover outlines
            if (selected >= 0 && selected < def.layers.Count && showOutlines)
                OutlineLayer(canvas, selected, Styles.Accent, true);
            if (hoverLayer >= 0 && hoverLayer != selected && hoverLayer < def.layers.Count && dragLayer < 0)
                OutlineLayer(canvas, hoverLayer, new Color(1f, 1f, 1f, 0.55f), false);

            if (showGuides) DrawGuides(canvas, k);
            if (showGameFrame) DrawGameFrame(canvas);
            if (showTown) DrawTownMarker(canvas);
            GUI.EndClip();

            // Overlays (window space)
            string speed = playing ? $"▶ {groundSpeed:0} px/s" : "❚❚ paused";
            GUI.Label(new Rect(r.x + 6f, r.y + 4f, 110f, 16f), speed, Styles.Overlay);
            if (zoom > 0f)
            {
                float x0 = pan.x, x1 = pan.x + r.width / k, y0 = ViewH - pan.y - r.height / k, y1 = ViewH - pan.y;
                string area = $"x {Mathf.Max(0f, x0):0}–{Mathf.Min(ViewW, x1):0}   y {Mathf.Max(0f, y0):0}–{Mathf.Min(ViewH, y1):0}";
                Vector2 size = Styles.Overlay.CalcSize(new GUIContent(area));
                GUI.Label(new Rect(r.x + 6f, r.yMax - size.y - 4f, size.x, size.y), area, Styles.Overlay);
            }
            if (solo >= 0 && solo < def.layers.Count)
                GUI.Label(new Rect(r.center.x - 120f, r.y + 4f, 240f, 16f), $"SOLO · {def.layers[solo].name}  (S to clear)", Styles.OverlayCenter);
            if (dragLayer >= 0 && dragLayer < def.layers.Count)
            {
                ParallaxLayerDef l = def.layers[dragLayer];
                Tooltip(Event.current.mousePosition, $"{l.name}   y {l.y:0}   offset {l.startOffset:0}");
            }
            else if (hoverLayer >= 0 && hoverLayer < def.layers.Count && r.Contains(Event.current.mousePosition))
            {
                ParallaxLayerDef l = def.layers[hoverLayer];
                Vector2 sp = StripPoint(Event.current.mousePosition);
                Tooltip(Event.current.mousePosition, $"{l.name}  ·  {ModeNames[(int)l.mode]}  ·  ×{ParallaxDepth.Format(l.parallax)}  ·  y {l.y:0}     ({sp.x:0}, {sp.y:0})");
            }
        }

        /// <summary>One line per strip pixel when zoomed in a lot, to judge pixel art.</summary>
        private void DrawPixelGrid(Rect r, float k)
        {
            Color c = new Color(0f, 0f, 0f, k >= 8f ? 0.22f : 0.14f);
            int x0 = Mathf.FloorToInt(pan.x), x1 = Mathf.CeilToInt(pan.x + r.width / k);
            for (int x = x0; x <= x1; x++) EditorGUI.DrawRect(new Rect(previewOrigin.x + x * k, 0f, 1f, r.height), c);
            int y0 = Mathf.FloorToInt(pan.y), y1 = Mathf.CeilToInt(pan.y + r.height / k);
            for (int y = y0; y <= y1; y++) EditorGUI.DrawRect(new Rect(0f, previewOrigin.y + y * k, r.width, 1f), c);
        }

        /// <summary>Zoom buttons in the preview's top-right corner (drawn before the preview handles the mouse).</summary>
        private void DrawZoomOverlay(Rect r)
        {
            float w = 252f;
            Rect bar = new Rect(r.xMax - w - 6f, r.y + 4f, w, 18f);
            if (Event.current.type == EventType.Repaint) Styles.Overlay.Draw(new Rect(bar.x - 3f, bar.y - 1f, bar.width + 6f, bar.height + 2f), false, false, false, false);
            float x = bar.x;
            Rect Next(float width) { Rect rr = new Rect(x, bar.y, width, bar.height); x += width + 2f; return rr; }
            if (GUI.Button(Next(22f), new GUIContent("−", "Zoom out (-)  ·  Ctrl/Cmd + wheel"), Styles.OverlayButton)) ZoomBy(-1, null);
            GUI.Label(Next(40f), zoom > 0f ? $"{zoom:0.##}×" : "Fit", Styles.OverlayCenterPlain);
            if (GUI.Button(Next(22f), new GUIContent("+", "Zoom in (+)  ·  Ctrl/Cmd + wheel"), Styles.OverlayButton)) ZoomBy(1, null);
            if (GUI.Button(Next(32f), new GUIContent("Fit", "Whole strip (0)"), Styles.OverlayButton)) { zoom = 0f; Repaint(); }
            if (GUI.Button(Next(40f), new GUIContent("Train", "Zoom in on the train and rails"), Styles.OverlayButton))
                FocusOn(new Rect(TrainRightX - 330f, ViewH - TrainY - 90f, 420f, 130f));
            if (GUI.Button(Next(40f), new GUIContent("Layer", "Zoom in on the selected layer"), Styles.OverlayButton)) FocusSelected();
            bool g = GUI.Toggle(Next(40f), pixelGrid, new GUIContent("Grid", "Pixel grid at 4× and more"), Styles.OverlayButton);
            if (g != pixelGrid) { pixelGrid = g; Repaint(); }
        }

        private static readonly float[] ZoomSteps = { 0.5f, 0.75f, 1f, 1.5f, 2f, 3f, 4f, 6f, 8f, 12f, 16f };

        /// <summary>Next zoom step in or out, keeping the point under <paramref name="anchor"/> (default: centre) still.</summary>
        private void ZoomBy(int dir, Vector2? anchor)
        {
            float cur = previewK;
            float next = -1f;
            if (dir > 0) { foreach (float z in ZoomSteps) if (z > cur + 0.01f) { next = z; break; } if (next < 0f) next = ZoomSteps[ZoomSteps.Length - 1]; }
            else { for (int i = ZoomSteps.Length - 1; i >= 0; i--) if (ZoomSteps[i] < cur - 0.01f) { next = ZoomSteps[i]; break; } }
            float fit = Mathf.Min((position.width - 16f) / ViewW, Mathf.Max(150f, (position.height - ToolbarH) * 0.42f) / ViewH);
            if (next < 0f || (dir < 0 && next < fit * 0.99f)) { zoom = 0f; Repaint(); return; }
            SetZoom(next, anchor);
        }

        private void SetZoom(float z, Vector2? anchor)
        {
            Vector2 gp = anchor ?? viewport.center;
            Vector2 local = gp - viewport.position;
            Vector2 strip = (local - previewOrigin) / previewK; // top-down strip pixels under the anchor
            zoom = Mathf.Clamp(z, 0.25f, 32f);
            pan = strip - local / zoom;
            Repaint();
        }

        /// <summary>Zooms so a strip rectangle (top-down pixels) fills the preview.</summary>
        private void FocusOn(Rect strip)
        {
            float maxW = position.width - 30f, maxH = Mathf.Max(150f, (position.height - ToolbarH) * 0.42f);
            float z = Mathf.Floor(Mathf.Min(maxW / Mathf.Max(8f, strip.width), maxH / Mathf.Max(8f, strip.height)));
            zoom = Mathf.Clamp(z, 2f, 16f);
            pan = strip.center - new Vector2(Mathf.Min(maxW, ViewW * zoom), Mathf.Min(maxH, ViewH * zoom)) / (2f * zoom);
            Repaint();
        }

        private void FocusSelected()
        {
            if (!HasSelection) return;
            sim.GetPlacements(def, def.layers[selected], scroll, simTime, ViewW, ViewH, placements);
            foreach (ParallaxPlacement p in placements)
            {
                Rect s = ToStripRect(p);
                if (s.xMax < 0f || s.x > ViewW) continue;
                FocusOn(new Rect(s.x - 20f, s.y - 20f, Mathf.Min(s.width, 600f) + 40f, Mathf.Min(s.height, 200f) + 40f));
                return;
            }
            ShowNotification(new GUIContent("Nothing of this layer is on screen right now."));
        }

        private void ClampPan(Rect vp, float k)
        {
            pan.x = Mathf.Clamp(pan.x, 0f, Mathf.Max(0f, ViewW - vp.width / k));
            pan.y = Mathf.Clamp(pan.y, 0f, Mathf.Max(0f, ViewH - vp.height / k));
        }

        /// <summary>Strip pixel (x from the left, y up from the bottom) under a window position.</summary>
        private Vector2 StripPoint(Vector2 gui)
        {
            Vector2 top = (gui - viewport.position - previewOrigin) / previewK;
            return new Vector2(top.x, ViewH - top.y);
        }

        private void OutlineLayer(GuiCanvas canvas, int index, Color col, bool baseline)
        {
            ParallaxLayerDef layer = def.layers[index];
            if (layer == null || !layer.enabled || (solo >= 0 && solo != index)) return;
            sim.GetPlacements(def, layer, scroll, simTime, ViewW, ViewH, placements);
            foreach (ParallaxPlacement p in placements) DrawOutline(canvas.ToGui(ToStripRect(p)), col, 1f);
            if (baseline)
            {
                Rect line = canvas.ToGui(new Rect(0f, ViewH - Mathf.Round(layer.y), ViewW, 0f));
                EditorGUI.DrawRect(new Rect(line.x, line.y, line.width, 1f), new Color(col.r, col.g, col.b, 0.8f));
            }
        }

        /// <summary>
        /// The part of the strip the game shows at its default scene zoom (zoom scales around the rails),
        /// after Lower ground. Everything outside it is cropped in game.
        /// </summary>
        private void DrawGameFrame(GuiCanvas canvas)
        {
            float z = GameZoom;
            Vector2 seen = new StripCamera(z, 0f, TrainY, Drop).HeightsSeen(ParallaxValidation.StripHeight);
            // Rects here are y-down from the top of the 230 px high preview.
            float w = ViewW / z;
            Rect world = new Rect((ViewW - w) * 0.5f, ViewH - seen.y, w, seen.y - seen.x);
            Rect g = canvas.ToGui(world);
            DrawOutline(g, new Color(1f, 0.85f, 0.25f, 0.9f), 1f);
            GUI.Label(new Rect(g.x + 4f, g.y + 2f, 260f, 16f), $"game view · zoom {z * 100f:0}%" + (Drop > 0f ? $" · ground lowered {Drop:0}" : ""), Styles.GuideLabel);
        }

        /// <summary>A flag where the preview's pretend town is (layers with Towns ▸ More near towns thicken around it).</summary>
        private void DrawTownMarker(GuiCanvas canvas)
        {
            PreviewTowns(out ParallaxTown previous, out ParallaxTown next);
            foreach (ParallaxTown town in new[] { previous, next })
            {
                if (town.X < -40f || town.X > ViewW + 40f) continue;
                Rect g = canvas.ToGui(new Rect(town.X, 0f, 0f, ViewH));
                EditorGUI.DrawRect(new Rect(g.x, g.y, 1f, g.height), new Color(1f, 0.85f, 0.3f, 0.55f));
                GUI.Label(new Rect(g.x + 3f, g.y + 18f, 160f, 16f), town.Station != null ? town.Station.DisplayName : "town", Styles.GuideLabel);
            }
        }

        private void DrawGuides(GuiCanvas canvas, float k)
        {
            void Line(float y, string label, Color c)
            {
                Rect g = canvas.ToGui(new Rect(0f, ViewH - y, ViewW, 0f));
                EditorGUI.DrawRect(new Rect(g.x, g.y, g.width, 1f), c);
                GUI.Label(new Rect(g.xMax - 130f, g.y - 15f, 126f, 16f), label, Styles.GuideLabel);
            }
            Line(GroundY, "ground 14", new Color(0.5f, 1f, 0.5f, 0.6f));
            Line(RailsY, "rails 48", new Color(0.3f, 1f, 1f, 0.7f));
            Line(TrainY, $"train {TrainY:0.#}", new Color(1f, 0.6f, 0.3f, 0.7f));
            Line(ViewH - 1f, "top 230", new Color(1f, 1f, 1f, 0.5f));
            // Ruler on the left: tick every 10 px, label every 50.
            for (int y = 0; y <= ViewH; y += 10)
            {
                Rect g = canvas.ToGui(new Rect(0f, ViewH - y, 0f, 0f));
                bool major = y % 50 == 0;
                EditorGUI.DrawRect(new Rect(0f, g.y, major ? 10f : 5f, 1f), new Color(1f, 1f, 1f, 0.7f));
                if (major && y > 0 && y < ViewH) GUI.Label(new Rect(12f, g.y - 8f, 40f, 16f), y.ToString(), Styles.GuideLabel);
            }
            // Train position
            Rect tx = canvas.ToGui(new Rect(TrainRightX, 0f, 0f, ViewH));
            EditorGUI.DrawRect(new Rect(tx.x, 0f, 1f, ViewH * k), new Color(1f, 0.6f, 0.3f, 0.35f));
        }

        private static void Tooltip(Vector2 at, string text)
        {
            Vector2 size = Styles.TooltipBox.CalcSize(new GUIContent(text));
            Rect r = new Rect(at.x + 14f, at.y + 16f, size.x, size.y);
            GUI.Label(r, text, Styles.TooltipBox);
        }

        // ------------------------------------------------------------------ Preview input

        private void HandlePreviewInput(Rect r, float k)
        {
            Event e = Event.current;
            Vector2 strip = StripPoint(e.mousePosition);
            int id = GUIUtility.GetControlID(FocusType.Passive, r);

            switch (e.type)
            {
                case EventType.MouseMove:
                    if (!r.Contains(e.mousePosition)) { if (hoverLayer != -1) { hoverLayer = -1; Repaint(); } break; }
                    // While playing, the play loop repaints anyway: only repaint here when the hovered layer changes.
                    int h = HitTest(strip);
                    bool layerChanged = h != hoverLayer;
                    bool moved = (strip - hoverPoint).sqrMagnitude > 1f;
                    hoverLayer = h;
                    hoverPoint = strip;
                    if (layerChanged || (moved && !playing)) Repaint();
                    break;

                case EventType.MouseDown when r.Contains(e.mousePosition):
                    if (e.button == 2 || (e.button == 0 && e.alt && e.control))
                    {
                        // Pan (middle mouse)
                        panDrag = true;
                        dragStartMouse = e.mousePosition;
                        panStart = pan;
                        GUIUtility.hotControl = id;
                        e.Use();
                    }
                    else if (e.button == 0)
                    {
                        int hit = HitTest(strip);
                        if (hit < 0) break;
                        SelectLayer(hit);
                        dragLayer = hit;
                        dragStartMouse = e.mousePosition;
                        dragStartY = def.layers[hit].y;
                        dragStartOffset = def.layers[hit].startOffset;
                        Undo.RecordObject(def, "Move parallax layer");
                        GUIUtility.hotControl = id;
                        e.Use();
                    }
                    else if (e.button == 1)
                    {
                        int hit = HitTest(strip);
                        if (hit >= 0) { SelectLayer(hit); LayerContextMenu(hit); e.Use(); }
                    }
                    break;

                case EventType.MouseDrag when GUIUtility.hotControl == id && panDrag:
                    if (zoom <= 0f) { zoom = previewK; }
                    pan = panStart - (e.mousePosition - dragStartMouse) / previewK;
                    e.Use();
                    Repaint();
                    break;

                case EventType.MouseDrag when GUIUtility.hotControl == id && dragLayer >= 0 && dragLayer < def.layers.Count:
                {
                    ParallaxLayerDef l = def.layers[dragLayer];
                    Vector2 d = (e.mousePosition - dragStartMouse) / k;
                    bool vertOnly = e.shift || l.mode == ParallaxLayerMode.Stretch || l.mode == ParallaxLayerMode.Occasional;
                    bool horizOnly = e.alt || EditorGUI.actionKey;
                    float ny = horizOnly ? dragStartY : Mathf.Round(dragStartY - d.y);
                    float no = vertOnly ? dragStartOffset : Mathf.Round(dragStartOffset - d.x);
                    if (!Mathf.Approximately(ny, l.y) || !Mathf.Approximately(no, l.startOffset))
                    {
                        l.y = ny;
                        l.startOffset = no;
                        def.MarkChanged();
                        EditorUtility.SetDirty(def);
                        so.Update();
                    }
                    e.Use();
                    Repaint();
                    break;
                }

                case EventType.MouseUp when GUIUtility.hotControl == id:
                    GUIUtility.hotControl = 0;
                    dragLayer = -1;
                    panDrag = false;
                    e.Use();
                    break;

                case EventType.ScrollWheel when r.Contains(e.mousePosition):
                    if (e.control || e.command) ZoomBy(e.delta.y < 0f ? 1 : -1, e.mousePosition);
                    else if (e.shift) groundSpeed = Mathf.Round(Mathf.Clamp(groundSpeed - e.delta.y * 20f, -600f, 2400f));
                    else if (zoom > 0f && Mathf.Abs(e.delta.x) > Mathf.Abs(e.delta.y)) pan.x += e.delta.x * 8f / previewK; // trackpad sideways = pan
                    else
                    {
                        scroll += e.delta.y * 24f; // scrub the scene
                        sim.Advance(def, scroll, simTime, ViewW, ViewH);
                    }
                    e.Use();
                    Repaint();
                    break;
            }
            if (r.Contains(e.mousePosition))
                EditorGUIUtility.AddCursorRect(r, panDrag ? MouseCursor.Pan : hoverLayer >= 0 ? MouseCursor.MoveArrow : MouseCursor.Arrow);
        }

        /// <summary>Layer under a strip point, front-most first (front layers, then back layers top to bottom; sky last).</summary>
        private int HitTest(Vector2 p)
        {
            List<int> order = new List<int>();
            for (int g = 2; g >= 0; g--)
                for (int i = def.layers.Count - 1; i >= 0; i--) if (def.layers[i] != null && def.layers[i].DrawGroup == g) order.Add(i);
            int stretchHit = -1;
            foreach (int i in order)
            {
                ParallaxLayerDef layer = def.layers[i];
                if (!layer.enabled || (solo >= 0 && solo != i)) continue;
                if (layer.mode == ParallaxLayerMode.Stretch)
                {
                    if (stretchHit < 0 && p.y >= layer.y) stretchHit = i;
                    continue;
                }
                sim.GetPlacements(def, layer, scroll, simTime, ViewW, ViewH, placements);
                foreach (ParallaxPlacement pl in placements)
                {
                    if (p.x < pl.X || p.x > pl.X + pl.Width || p.y < pl.Y || p.y > pl.Y + pl.Height) continue;
                    if (!OpaqueAt(layer.SpriteFor(pl), (p.x - pl.X) / pl.Width, (p.y - pl.Y) / pl.Height, pl.Flip)) continue;
                    return i;
                }
            }
            return stretchHit;
        }

        private static bool OpaqueAt(Sprite s, float u, float v, bool flip)
        {
            if (s == null || s.texture == null || !s.texture.isReadable) return true;
            if (flip) u = 1f - u;
            Rect tr = s.textureRect;
            return s.texture.GetPixel((int)(tr.x + u * tr.width), (int)(tr.y + v * tr.height)).a > 0.1f;
        }

        // ================================================================== Transport & train bars

        private void DrawTransportBar(Rect r)
        {
            EditorGUI.DrawRect(r, Styles.SectionBg);
            GUILayout.BeginArea(new Rect(r.x + 8f, r.y + 3f, r.width - 16f, r.height - 4f));
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button(playing ? Icon("PauseButton", "❚❚", "Pause (Space)") : Icon("PlayButton", "▶", "Play (Space)"), EditorStyles.miniButtonLeft, GUILayout.Width(30f), GUILayout.Height(18f)))
                playing = !playing;
            if (GUILayout.Button(Icon("Animation.NextKey", ">|", "Step 1/30 s (.)"), EditorStyles.miniButtonMid, GUILayout.Width(30f), GUILayout.Height(18f)))
                Step(1f / 30f);
            if (GUILayout.Button(Icon("Animation.FirstKey", "|<", "Back to the start (Home)"), EditorStyles.miniButtonRight, GUILayout.Width(30f), GUILayout.Height(18f)))
            Restart();

            GUILayout.Space(10f);
            GUILayout.Label(new GUIContent("Train speed", "Ground scroll speed in strip pixels per second. Shift + mouse wheel over the preview also changes it."), GUILayout.Width(74f));
            Rect sr = GUILayoutUtility.GetRect(80f, 18f, GUILayout.MinWidth(80f), GUILayout.MaxWidth(260f));
            float ns = GUI.HorizontalSlider(new Rect(sr.x, sr.y + 1f, sr.width, sr.height), Mathf.Clamp(groundSpeed, -600f, 2400f), -600f, 2400f);
            if (!Mathf.Approximately(ns, Mathf.Clamp(groundSpeed, -600f, 2400f))) groundSpeed = Mathf.Round(ns / 5f) * 5f;
            groundSpeed = EditorGUILayout.FloatField(groundSpeed, GUILayout.Width(50f));
            GUILayout.Label("px/s", Styles.Hint, GUILayout.Width(28f));
            float starter = StarterSpeed();
            SpeedChip("Stop", 0f, "Train stopped (drift still moves)");
            SpeedChip("Starter", starter, $"Starter locomotive at 1× time ({starter:0} px/s)");
            SpeedChip("Express", starter * 2.5f, "2.5× the starter speed");
            SpeedChip("×8", starter * 8f, "Starter at the game's top time scale (×8)");
            SpeedChip("Reverse", -starter, "Backwards, to check tiling seams");

            GUILayout.FlexibleSpace();
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
                driveGame = ToggleChip("Drive game", driveGame, Application.isPlaying ? "The real strip scrolls at this speed" : "Enter Play mode to drive the real strip at this speed");
            EditorGUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void SpeedChip(string label, float value, string tip)
        {
            bool on = Mathf.Abs(groundSpeed - value) < 0.5f;
            if (Chip(label, on, tip)) groundSpeed = Mathf.Round(value);
        }

        private void DrawViewBar(Rect r)
        {
            EditorGUI.DrawRect(r, Styles.SectionBg);
            GUILayout.BeginArea(new Rect(r.x + 8f, r.y + 1f, r.width - 16f, r.height - 1f));
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("View", Styles.Hint, GUILayout.Width(30f));
            showGround = ToggleChip("Ground", showGround, "Show the grass, ballast and rails");
            showTrain = ToggleChip("Train", showTrain, "Show a train on the rails");
            showOutlines = ToggleChip("Outlines", showOutlines, "Outline the selected layer's sprites (O)");
            showGuides = ToggleChip("Guides", showGuides, "Ground / rails / train lines and a pixel ruler (G)");
            crisp = ToggleChip("Crisp", crisp, "Snap the preview zoom to whole pixels so pixel art isn't blurred");
            showGameFrame = ToggleChip("Game view", showGameFrame, "Outline what the game shows at its default scene zoom (after Lower ground)");
            showTown = ToggleChip("Towns", showTown, "Pretend towns pass by (one every few thousand pixels) so layers with Towns ▸ More near towns show how they thicken and thin out");
            GUILayout.Space(4f);
            backdrop = EditorGUILayout.Popup(backdrop, BackdropNames, EditorStyles.miniPullDown, GUILayout.Width(72f));
            GUILayout.Space(14f);
            using (new EditorGUI.DisabledScope(!showTrain))
            {
                IReadOnlyList<ParallaxTrainPresets.Preset> presets = ParallaxTrainPresets.All;
                List<string> names = new List<string> { "Game: starter train" };
                foreach (ParallaxTrainPresets.Preset p in presets) names.Add(p.Name + "  (TrainIdler)");
                names.Add("Custom sprites…");
                int customIndex = names.Count - 1;
                int shown = trainPreset < 0 ? customIndex : Mathf.Clamp(trainPreset, 0, customIndex - 1);
                GUILayout.Label("Train", Styles.Hint, GUILayout.Width(32f));
                int picked = EditorGUILayout.Popup(shown, names.ToArray(), EditorStyles.miniPullDown, GUILayout.Width(230f));
                trainPreset = picked == customIndex ? -1 : picked;
                if (trainPreset != 0)
                {
                    GUILayout.Space(8f);
                    GUILayout.Label(new GUIContent("Scale", "Canvas pixels per sprite pixel. 1 = same pixel size as the parallax art."), Styles.Hint, GUILayout.Width(32f));
                    trainScale = Mathf.Round(GUILayout.HorizontalSlider(trainScale, 0.5f, 3f, GUILayout.Width(90f)) * 4f) / 4f;
                    GUILayout.Label($"{trainScale:0.##}×", Styles.Hint, GUILayout.Width(34f));
                    GUILayout.Label("Gap", Styles.Hint, GUILayout.Width(26f));
                    wagonGap = EditorGUILayout.FloatField(wagonGap, GUILayout.Width(30f));
                }
                if (trainPreset < 0)
                {
                    GUILayout.Space(8f);
                    customLoco = (Sprite)EditorGUILayout.ObjectField(customLoco, typeof(Sprite), false, GUILayout.Width(130f));
                    if (customWagons == null || customWagons.Length != 4) customWagons = new Sprite[4];
                    for (int i = 0; i < customWagons.Length; i++)
                        customWagons[i] = (Sprite)EditorGUILayout.ObjectField(customWagons[i], typeof(Sprite), false, GUILayout.Width(110f));
                }
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        // ================================================================== Layers panel

        private void DrawLayersPanel(Rect r)
        {
            EditorGUI.DrawRect(r, Styles.PanelBg);
            HandleDragAndDrop(r);
            GUILayout.BeginArea(new Rect(r.x + 6f, r.y + 6f, r.width - 10f, r.height - 8f));

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label($"Layers", Styles.Title);
            GUILayout.Label($"{def.layers.Count}", Styles.Badge);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Icon("Toolbar Plus More", "+", "Add a layer"), EditorStyles.miniButtonLeft, GUILayout.Width(30f))) AddLayerMenu();
            using (new EditorGUI.DisabledScope(!HasSelection))
            {
                if (GUILayout.Button(Icon("TreeEditor.Duplicate", "Dup", "Duplicate (Ctrl/Cmd+D)"), EditorStyles.miniButtonMid, GUILayout.Width(30f))) DuplicateLayer(selected);
                if (GUILayout.Button(Icon("TreeEditor.Trash", "Del", "Delete (Del)"), EditorStyles.miniButtonRight, GUILayout.Width(30f))) RemoveLayer(selected);
            }
            GUILayout.Space(4f);
            if (GUILayout.Button(new GUIContent("Sort by depth", "Reorder so slower (farther) layers draw first. Undo-able."), EditorStyles.miniButton))
                SortByDepth();
            EditorGUILayout.EndHorizontal();
            GUILayout.Label("Top = farthest back. Click a row or a sprite in the preview.", Styles.Hint);
            GUILayout.Space(2f);

            listScroll = EditorGUILayout.BeginScrollView(listScroll, GUILayout.ExpandHeight(true));
            BuildList();
            list.index = selected;
            list.DoLayoutList();
            Rect drop = GUILayoutUtility.GetRect(10f, 34f, GUILayout.ExpandWidth(true));
            GUI.Box(drop, "Drop sprites or PNGs here to add layers", Styles.DropZone);
            EditorGUILayout.EndScrollView();

            GUILayout.Space(4f);
            DrawDepthMap(GUILayoutUtility.GetRect(10f, 78f, GUILayout.ExpandWidth(true)));
            GUILayout.EndArea();
        }

        private void BuildList()
        {
            SerializedProperty layersProp = so.FindProperty("layers");
            if (list != null && list.serializedProperty != null && list.serializedProperty.serializedObject == so) return;
            list = new ReorderableList(so, layersProp, true, false, false, false)
            {
                elementHeight = 42f,
                headerHeight = 0f,
                footerHeight = 0f,
                showDefaultBackground = false,
                drawElementCallback = DrawListElement,
                drawElementBackgroundCallback = (rect, index, active, focused) =>
                {
                    if (index < 0) return;
                    if (index == selected) EditorGUI.DrawRect(rect, Styles.SelectedBg);
                    else if (index % 2 == 1) EditorGUI.DrawRect(rect, Styles.RowAlt);
                    if (index == selected) EditorGUI.DrawRect(new Rect(rect.x, rect.y, 3f, rect.height), Styles.Accent);
                },
                onSelectCallback = l => { selected = l.index; Repaint(); },
                onReorderCallbackWithDetails = (l, from, to) =>
                {
                    if (selected == from) selected = to;
                    solo = -1;
                },
            };
        }

        private void DrawListElement(Rect rect, int index, bool active, bool focused)
        {
            if (index >= def.layers.Count) return;
            SerializedProperty el = so.FindProperty("layers").GetArrayElementAtIndex(index);
            ParallaxLayerDef layer = def.layers[index];
            Event e = Event.current;
            if (e.type == EventType.ContextClick && rect.Contains(e.mousePosition))
            {
                SelectLayer(index);
                LayerContextMenu(index);
                e.Use();
            }

            SerializedProperty en = el.FindPropertyRelative("enabled");
            Rect eye = new Rect(rect.x + 2f, rect.y + 11f, 20f, 20f);
            if (GUI.Button(eye, en.boolValue ? Icon("scenevis_visible_hover", "On", "Enabled (in game too). H toggles.") : Icon("scenevis_hidden_hover", "Off", "Disabled (in game too). H toggles."), Styles.IconButton))
                en.boolValue = !en.boolValue;

            Color old = GUI.color;
            if (!en.boolValue) GUI.color = new Color(1f, 1f, 1f, 0.45f);

            Rect thumb = new Rect(rect.x + 26f, rect.y + 5f, 56f, 32f);
            DrawChecker(thumb, 6f);
            Sprite s = layer.buildings != null ? BuildingThumbs.Of(layer.buildings) : layer.sprite;
            if (s != null) DrawSpriteFit(thumb, s, layer.tint);
            DrawOutline(thumb, Styles.Border, 1f);

            float tx = thumb.xMax + 8f;
            float rightW = 64f;
            Rect nameR = new Rect(tx, rect.y + 5f, rect.xMax - tx - rightW, 18f);
            GUI.Label(nameR, layer.name, Styles.LayerName);
            string sprites = layer.buildings != null ? $"  ·  houses from {layer.buildings.name}" : layer.VariantCount > 1 ? $"  ·  {layer.VariantCount} sprites" : "";
            string sub = layer.mode == ParallaxLayerMode.Stretch
                ? $"Stretch  ·  y {layer.y:0}{sprites}"
                : layer.mode == ParallaxLayerMode.Occasional
                    ? $"Occasional  ·  every {FormatSeconds(Mathf.Min(layer.intervalMin, layer.intervalMax))}–{FormatSeconds(Mathf.Max(layer.intervalMin, layer.intervalMax))}  ·  ×{ParallaxDepth.Format(layer.parallax)}{sprites}"
                    : $"{ModeNames[(int)layer.mode]}  ·  ×{ParallaxDepth.Format(layer.parallax)} {ParallaxDepth.Describe(layer.parallax)}  ·  y {layer.y:0}" + (Mathf.Abs(layer.drift) > 0.001f ? $"  ·  drift {layer.drift:0.#}" : "") + sprites;
            GUI.Label(new Rect(tx, rect.y + 22f, rect.xMax - tx - rightW + 30f, 16f), sub, Styles.LayerSub);
            GUI.color = old;

            // Right side: front chip, warning, solo
            float rx = rect.xMax - 2f;
            Rect soloR = new Rect(rx - 22f, rect.y + 11f, 22f, 20f);
            bool isSolo = solo == index;
            Color bg = GUI.backgroundColor;
            if (isSolo) GUI.backgroundColor = Styles.Solo;
            if (GUI.Toggle(soloR, isSolo, new GUIContent("S", "Solo: preview only this layer (S)"), EditorStyles.miniButton) != isSolo)
                solo = isSolo ? -1 : index;
            GUI.backgroundColor = bg;
            rx = soloR.x - 4f;
            ParallaxProblemLevel? worst = WorstProblem(index);
            if (worst.HasValue)
            {
                Rect wr = new Rect(rx - 16f, rect.y + 13f, 16f, 16f);
                GUI.Label(wr, ProblemIcon(worst.Value, FirstProblem(index)));
                rx = wr.x - 2f;
            }
            if (layer.inFrontOfTrain)
            {
                Rect fr = new Rect(rx - 40f, rect.y + 13f, 38f, 16f);
                EditorGUI.DrawRect(fr, Styles.Front);
                GUI.Label(fr, "FRONT", Styles.ChipText);
                rx = fr.x - 2f;
            }
            else if (layer.isGround)
            {
                Rect gr = new Rect(rx - 48f, rect.y + 13f, 46f, 16f);
                EditorGUI.DrawRect(gr, Styles.Ground);
                GUI.Label(gr, "GROUND", Styles.ChipText);
                rx = gr.x - 2f;
            }
            if (layer.OnlyInTowns)
            {
                Rect tr = new Rect(rx - 38f, rect.y + 13f, 36f, 16f);
                EditorGUI.DrawRect(tr, Styles.Town);
                GUI.Label(tr, "TOWN", Styles.ChipText);
                rx = tr.x - 2f;
            }
            if (layer.HasSpriteAnims || (layer.pick == ParallaxPickMode.Animate && layer.VariantCount > 1))
            {
                Rect ar = new Rect(rx - 34f, rect.y + 13f, 32f, 16f);
                EditorGUI.DrawRect(ar, Styles.Anim);
                GUI.Label(ar, "ANIM", Styles.ChipText);
            }
        }

        private void LayerContextMenu(int index)
        {
            GenericMenu m = new GenericMenu();
            ParallaxLayerDef l = def.layers[index];
            m.AddItem(new GUIContent(l.enabled ? "Disable  (H)" : "Enable  (H)"), false, () => EditLayer(index, "Toggle layer", x => x.enabled = !x.enabled));
            m.AddItem(new GUIContent("Solo  (S)"), solo == index, () => { solo = solo == index ? -1 : index; Repaint(); });
            m.AddItem(new GUIContent("In front of train  (F)"), l.inFrontOfTrain, () => EditLayer(index, "Toggle front", x => { x.inFrontOfTrain = !x.inFrontOfTrain; if (x.inFrontOfTrain) x.isGround = false; }));
            m.AddItem(new GUIContent("Ground layer (moves with the rails)"), l.isGround && !l.inFrontOfTrain, () => EditLayer(index, "Toggle ground", x =>
            {
                x.isGround = !(x.isGround && !x.inFrontOfTrain);
                if (x.isGround) { x.inFrontOfTrain = false; x.parallax = 1f; }
            }));
            m.AddItem(new GUIContent("Town: only near stations  (T)"), l.OnlyInTowns, () => EditLayer(index, "Toggle town", x => x.SetTown(!x.OnlyInTowns)));
            m.AddSeparator("");
            m.AddItem(new GUIContent("Duplicate  (Ctrl/Cmd+D)"), false, () => DuplicateLayer(index));
            if (index > 0) m.AddItem(new GUIContent("Move back  (PgUp)"), false, () => MoveLayer(index, -1)); else m.AddDisabledItem(new GUIContent("Move back  (PgUp)"));
            if (index < def.layers.Count - 1) m.AddItem(new GUIContent("Move forward  (PgDn)"), false, () => MoveLayer(index, 1)); else m.AddDisabledItem(new GUIContent("Move forward  (PgDn)"));
            m.AddItem(new GUIContent("Ping sprite"), false, () => { if (l.sprite != null) EditorGUIUtility.PingObject(l.sprite); });
            m.AddSeparator("");
            m.AddItem(new GUIContent("Delete  (Del)"), false, () => RemoveLayer(index));
            m.ShowAsContext();
        }

        // ------------------------------------------------------------------ Depth map

        /// <summary>
        /// Every scrolling layer as a dot on a log axis of its parallax factor (left = far, right = foreground).
        /// Click a dot to select the layer, drag it sideways to change its parallax.
        /// </summary>
        private void DrawDepthMap(Rect r)
        {
            EditorGUI.DrawRect(r, Styles.SectionBg);
            GUI.Label(new Rect(r.x + 6f, r.y + 2f, 200f, 16f), "Depth map (drag dots)", Styles.Hint);
            Rect axis = new Rect(r.x + 14f, r.y + 22f, r.width - 28f, r.height - 40f);
            float AxisX(float v) => axis.x + ParallaxDepth.ToSlider(v) * axis.width;

            EditorGUI.DrawRect(new Rect(axis.x, axis.yMax, axis.width, 1f), Styles.Border);
            foreach ((string label, float v) in new[] { ("0", 0f), (".001", 0.001f), (".01", 0.01f), (".1", 0.1f), ("1", 1f), ("3", 3f) })
            {
                float x = AxisX(v);
                EditorGUI.DrawRect(new Rect(x, axis.y, 1f, axis.height + 3f), new Color(1f, 1f, 1f, 0.08f));
                GUI.Label(new Rect(x - 20f, axis.yMax + 2f, 40f, 14f), label, Styles.TickLabel);
            }

            Event e = Event.current;
            int id = GUIUtility.GetControlID(FocusType.Passive, r);
            int hover = -1;
            int rows = 3;
            for (int i = 0; i < def.layers.Count; i++)
            {
                ParallaxLayerDef l = def.layers[i];
                if (l == null || l.mode == ParallaxLayerMode.Stretch) continue;
                float x = AxisX(l.parallax);
                float y = axis.y + 4f + (i % rows) * ((axis.height - 8f) / (rows - 1));
                Rect dot = new Rect(x - 5f, y - 5f, 10f, 10f);
                if (dot.Contains(e.mousePosition)) hover = i;
                if (e.type == EventType.Repaint)
                {
                    Color c = !l.enabled ? new Color(0.5f, 0.5f, 0.5f, 0.5f) : l.inFrontOfTrain ? Styles.Front : new Color(0.75f, 0.82f, 0.95f);
                    if (i == selected) { EditorGUI.DrawRect(new Rect(dot.x - 2f, dot.y - 2f, 14f, 14f), Styles.Accent); }
                    EditorGUI.DrawRect(dot, c);
                }
            }
            if (hover >= 0 && e.type == EventType.Repaint)
            {
                ParallaxLayerDef l = def.layers[hover];
                GUI.Label(new Rect(r.xMax - 210f, r.y + 2f, 204f, 16f), $"{l.name}  ×{ParallaxDepth.Format(l.parallax)}", Styles.HintRight);
            }

            switch (e.type)
            {
                case EventType.MouseDown when e.button == 0 && hover >= 0:
                    SelectLayer(hover);
                    depthDrag = hover;
                    Undo.RecordObject(def, "Change parallax");
                    GUIUtility.hotControl = id;
                    e.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id && depthDrag >= 0 && depthDrag < def.layers.Count:
                    float t = Mathf.Clamp01((e.mousePosition.x - axis.x) / axis.width);
                    def.layers[depthDrag].parallax = ParallaxDepth.FromSlider(t);
                    def.MarkChanged();
                    EditorUtility.SetDirty(def);
                    so.Update();
                    e.Use();
                    Repaint();
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == id:
                    GUIUtility.hotControl = 0;
                    depthDrag = -1;
                    e.Use();
                    break;
            }
        }

        private void DrawSplitter(Rect r)
        {
            EditorGUI.DrawRect(new Rect(r.x + 2f, r.y, 1f, r.height), Styles.Border);
            EditorGUIUtility.AddCursorRect(r, MouseCursor.ResizeHorizontal);
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition)) { splitterDrag = true; e.Use(); }
            if (splitterDrag && e.type == EventType.MouseDrag) { leftWidth = e.mousePosition.x; e.Use(); Repaint(); }
            if (splitterDrag && e.rawType == EventType.MouseUp) splitterDrag = false;
        }

        // ================================================================== Inspector panel

        private bool HasSelection => def != null && selected >= 0 && selected < def.layers.Count;

        private void DrawInspectorPanel(Rect r)
        {
            EditorGUI.DrawRect(r, Styles.InspectorBg);
            inspectorWidth = r.width - 28f;
            GUILayout.BeginArea(new Rect(r.x + 8f, r.y + 6f, r.width - 12f, r.height - 8f));
            inspectorScroll = EditorGUILayout.BeginScrollView(inspectorScroll);
            EditorGUIUtility.labelWidth = LabelW;

            if (HasSelection) DrawLayerInspector();
            else
            {
                GUILayout.Label("No layer selected", Styles.Title);
                GUILayout.Label("Pick a layer on the left or click a sprite in the preview.", Styles.Hint);
                GUILayout.Space(6f);
            }

            GUILayout.Space(8f);
            DrawBackgroundSection();
            GUILayout.Space(4f);
            DrawShortcutsSection();
            GUILayout.Space(10f);
            EditorGUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawLayerInspector()
        {
            SerializedProperty el = so.FindProperty("layers").GetArrayElementAtIndex(selected);
            ParallaxLayerDef layer = def.layers[selected];
            SerializedProperty mode = el.FindPropertyRelative("mode");
            ParallaxLayerMode m = (ParallaxLayerMode)mode.enumValueIndex;

            // Header: enabled · name · front · menu
            EditorGUILayout.BeginHorizontal();
            SerializedProperty en = el.FindPropertyRelative("enabled");
            if (GUILayout.Button(en.boolValue ? Icon("scenevis_visible_hover", "On", "Enabled (H)") : Icon("scenevis_hidden_hover", "Off", "Disabled (H)"), Styles.IconButton, GUILayout.Width(22f), GUILayout.Height(22f)))
                en.boolValue = !en.boolValue;
            SerializedProperty nameP = el.FindPropertyRelative("name");
            string nn = EditorGUILayout.TextField(nameP.stringValue, Styles.NameField, GUILayout.Height(22f));
            if (nn != nameP.stringValue) nameP.stringValue = nn;
            SerializedProperty front = el.FindPropertyRelative("inFrontOfTrain");
            Color bg = GUI.backgroundColor;
            if (front.boolValue) GUI.backgroundColor = Styles.Front;
            bool nf = GUILayout.Toggle(front.boolValue, new GUIContent("In front of train", "Draw over the train and rails (F)"), EditorStyles.miniButton, GUILayout.Height(20f), GUILayout.Width(110f));
            GUI.backgroundColor = bg;
            if (nf != front.boolValue) { front.boolValue = nf; if (nf) el.FindPropertyRelative("isGround").boolValue = false; }
            SerializedProperty groundP = el.FindPropertyRelative("isGround");
            if (groundP.boolValue && !front.boolValue) GUI.backgroundColor = Styles.Ground;
            bool ng = GUILayout.Toggle(groundP.boolValue && !front.boolValue, new GUIContent("Ground",
                "Ground layer: moves with the rails and is drawn just under the train (grass, ballast, sleepers, rails, flowers by the track)."),
                EditorStyles.miniButton, GUILayout.Height(20f), GUILayout.Width(58f));
            GUI.backgroundColor = bg;
            if (ng != (groundP.boolValue && !front.boolValue))
            {
                groundP.boolValue = ng;
                if (ng) { front.boolValue = false; el.FindPropertyRelative("parallax").floatValue = 1f; }
            }
            bool town = layer.OnlyInTowns;
            if (town) GUI.backgroundColor = Styles.Town;
            bool nt = GUILayout.Toggle(town, new GUIContent("Town",
                "Town tag: the layer is only there near stations (T). It comes in from the side and leaves by the side. How far it reaches: Towns ▸ Town size."),
                EditorStyles.miniButton, GUILayout.Height(20f), GUILayout.Width(48f));
            GUI.backgroundColor = bg;
            if (nt != town)
            {
                el.FindPropertyRelative("town").boolValue = nt;
                if (layer.buildings != null)
                {
                    el.FindPropertyRelative("townDensity").boolValue = nt;
                    if (nt) el.FindPropertyRelative("townOutside").floatValue = 0f;
                }
                if (nt) foldTowns = true;
            }
            if (GUILayout.Button(Icon("_Menu", "...", "More"), Styles.IconButton, GUILayout.Width(22f), GUILayout.Height(22f))) LayerContextMenu(selected);
            EditorGUILayout.EndHorizontal();
            GUILayout.Label($"Layer {selected + 1} of {def.layers.Count}", Styles.Hint);
            if (groundP.boolValue && !front.boolValue)
            {
                SerializedProperty role = el.FindPropertyRelative("groundRole");
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(new GUIContent("Track part", "Which part of the track this Ground layer is: the Track panel (Background section) uses it to find the rails, sleepers, grass and ballast."), GUILayout.Width(LabelW));
                int nr = GUILayout.Toolbar(role.enumValueIndex, RoleNames, EditorStyles.miniButton);
                if (nr != role.enumValueIndex) role.enumValueIndex = nr;
                EditorGUILayout.EndHorizontal();
            }
            GUILayout.Space(4f);

            int nm = GUILayout.Toolbar(mode.enumValueIndex, ModeNames, GUILayout.Height(22f));
            if (nm != mode.enumValueIndex) {
                mode.enumValueIndex = nm;
                m = (ParallaxLayerMode)nm;
                if (m == ParallaxLayerMode.Row && layer.gap <= 0f) // from Tile: open land between the groups
                {
                    el.FindPropertyRelative("gap").floatValue = 700f;
                    el.FindPropertyRelative("gapMax").floatValue = 3000f;
                }
            }
            GUILayout.Label(ModeHelp[(int)m], Styles.Hint);
            GUILayout.Space(6f);

            foreach (ParallaxProblem p in problems)
                if (p.Layer == selected) EditorGUILayout.HelpBox(p.Message, ToMessageType(p.Level));

            DrawSpritesSection(el, layer, m);
            if (m == ParallaxLayerMode.Occasional) DrawOccasionalSection(el, layer);
            if (m == ParallaxLayerMode.Row) DrawRowSection(el, layer);

            // ---- Depth & motion
            if (m != ParallaxLayerMode.Stretch)
            {
                foldMotion = Section("Depth & motion", foldMotion, $"×{ParallaxDepth.Format(layer.parallax)}  {ParallaxDepth.Describe(layer.parallax)}");
                if (foldMotion)
                {
                    ParallaxControl(el.FindPropertyRelative("parallax"), layer);
                    GUILayout.Space(6f);
                    if (!layer.isGround)
                    {
                        SerializedProperty look = el.FindPropertyRelative("lookParallax");
                        SetFloat(look, Mathf.Max(0f, RangeRow(new GUIContent("Looking around", "How far the layer shifts when the player drags the view, compared to the rails. 0 = by itself: like Parallax, " +
                            "but clouds, balloons and birds move at least as much as the hills they are drawn between."), look.floatValue, 0f, 1.5f, 0.01f)));
                        if (look.floatValue <= 0f) GUILayout.Label($"By itself: ×{def.LookDepth(layer):0.###}", Styles.Hint);
                    }
                    SerializedProperty drift = el.FindPropertyRelative("drift");
                    if (m != ParallaxLayerMode.Row) SetFloat(drift, RangeRow(new GUIContent("Drift", "Extra px/s even when the train is stopped (wind on clouds). Negative = drifts right."), drift.floatValue, -60f, 60f, 0.5f));
                    if (m != ParallaxLayerMode.Row) ChipRow(new[] { ("None", 0f), ("Breeze", 3f), ("Wind", 8f), ("Gale", 20f), ("Backwards", -4f) }, drift.floatValue, v => SetFloat(drift, v), "{0} px/s");
                    float total = groundSpeed * layer.parallax + (m == ParallaxLayerMode.Row ? 0f : layer.drift);
                    float step = def.SpriteSize(layer).x + layer.gap;
                    string loop = m == ParallaxLayerMode.Tile && Mathf.Abs(total) > 0.01f ? $"  ·  one tile passes every {Mathf.Abs(step / total):0.#} s" : "";
                    GUILayout.Label($"On screen at {groundSpeed:0} px/s: moves {total:0.##} px/s{loop}", Styles.Hint);
                    GUILayout.Space(6f);
                }
            }

            // ---- Placement
            foldPlacement = Section("Placement", foldPlacement, $"y {layer.y:0}  ·  ×{layer.scale:0.##}");
            if (foldPlacement)
            {
                SerializedProperty y = el.FindPropertyRelative("y");
                SetFloat(y, RangeRow(new GUIContent("Y", "Bottom edge above the strip's bottom, in pixels. Drag the sprite in the preview to move it."), y.floatValue, -100f, ViewH, 1f));
                float h = def.SpriteSize(layer).y;
                ChipRow(new[] { ("Bottom", 0f), ("Ground", GroundY), ("Rails", RailsY), ("Train", TrainY), ("Top-align", Mathf.Round(ViewH - h)) }, y.floatValue, v => SetFloat(y, v), "y = {0}");

                SerializedProperty scale = el.FindPropertyRelative("scale");
                SetFloat(scale, Mathf.Max(0.05f, RangeRow(new GUIContent("Scale", "Size on top of the background's Pixel Scale. Whole numbers keep pixels even."), scale.floatValue, 0.25f, 4f, 0.05f)));
                ChipRow(new[] { ("½×", 0.5f), ("1×", 1f), ("2×", 2f), ("3×", 3f) }, scale.floatValue, v => SetFloat(scale, v), "scale {0}");

                if (m == ParallaxLayerMode.Tile || m == ParallaxLayerMode.Scatter)
                {
                    SerializedProperty gap = el.FindPropertyRelative("gap");
                    if (m == ParallaxLayerMode.Scatter)
                    {
                        SerializedProperty gapMax = el.FindPropertyRelative("gapMax");
                        MinMaxRow(new GUIContent("Gap range", "Distance between copies is random between these two (pixels)."), gap, gapMax, 0f, 1500f, 1f);
                        if (layer.buildings != null)
                        {
                            MinMaxRow(new GUIContent("Houses together", "This many houses stand close together (Gap range), then comes an open space."), el.FindPropertyRelative("blockMin"), el.FindPropertyRelative("blockMax"), 1f, 12f, 1f);
                            MinMaxRow(new GUIContent("Open space", "Yards and open lots between those blocks (pixels). Small ones are the most common. 0 – 0 = none: Gap range everywhere."), el.FindPropertyRelative("lotMin"), el.FindPropertyRelative("lotMax"), 0f, 1000f, 5f);
                        }
                    }
                    else
                        SetFloat(gap, RangeRow(new GUIContent("Gap", "Empty space between repeats (pixels)."), gap.floatValue, 0f, 800f, 1f));

                    SerializedProperty off = el.FindPropertyRelative("startOffset");
                    float maxOff = Mathf.Max(100f, def.SpriteSize(layer).x + layer.gap);
                    EditorGUILayout.BeginHorizontal();
                    float no = RangeRowInline(new GUIContent("Offset", "Shifts the layer sideways so similar layers don't line up. Drag sideways in the preview too."), off.floatValue, 0f, maxOff, 1f);
                    if (GUILayout.Button(new GUIContent("Random", "Random offset"), EditorStyles.miniButton, GUILayout.Width(60f))) no = Mathf.Round(Random.Range(0f, maxOff));
                    EditorGUILayout.EndHorizontal();
                    SetFloat(off, no);
                }
                GUILayout.Space(6f);
            }

            // ---- Variation
            if (m != ParallaxLayerMode.Stretch && m != ParallaxLayerMode.Row) DrawVariationSection(el, layer, m);
            if (m == ParallaxLayerMode.Tile || m == ParallaxLayerMode.Scatter || (m == ParallaxLayerMode.Occasional && layer.town)) DrawTownSection(el, layer);

            // ---- Look
            foldLook = Section("Look", foldLook, null);
            if (foldLook)
            {
                SerializedProperty tint = el.FindPropertyRelative("tint");
                EditorGUILayout.PropertyField(tint, new GUIContent("Tint", "Multiplies the sprite colour. Alpha = opacity (good for haze on far layers)."));
                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(LabelW + 2f);
                if (Chip("White", tint.colorValue == Color.white, "No tint")) tint.colorValue = Color.white;
                if (Chip("Haze", false, "Lighter and bluish: pushes a layer back")) tint.colorValue = new Color(0.80f, 0.86f, 0.98f, 1f);
                if (Chip("Dusk", false, "Warm orange")) tint.colorValue = new Color(1f, 0.82f, 0.66f, 1f);
                if (Chip("Shade", false, "Darker: good for foreground silhouettes")) tint.colorValue = new Color(0.55f, 0.55f, 0.62f, 1f);
                if (Chip("50%", false, "Half transparent")) { Color c = tint.colorValue; c.a = 0.5f; tint.colorValue = c; }
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
                GUILayout.Space(6f);
            }
        }

        // ------------------------------------------------------------------ Sprites (several, weighted / animated)

        private static readonly string[] PickNames = { "Random", "No repeat", "In order", "Animate" };
        private static readonly string[] PickHelp =
        {
            "Each copy picks a sprite at random, using the chances below.",
            "Random, but never the same sprite twice in a row.",
            "Copies use the sprites in list order, looping.",
            "The sprites are animation frames, played at the frame rate.",
        };

        // Per-sprite animation editing state
        private readonly HashSet<int> animOpen = new HashSet<int>();
        private int animOpenLayer = -1;

        /// <summary>Editable copy of one slot's animation (written back through the SerializedObject).</summary>
        private sealed class AnimCopy
        {
            public List<Sprite> Frames = new List<Sprite>();
            public float Fps = 8f;
            public bool PingPong;
            public bool RandomStart = true;
            public bool Has => Frames.Count > 0;

            public static AnimCopy From(ParallaxSpriteAnim a) => a == null
                ? new AnimCopy()
                : new AnimCopy { Frames = new List<Sprite>(a.frames ?? new List<Sprite>()), Fps = a.fps, PingPong = a.pingPong, RandomStart = a.randomStart };
        }

        private static List<AnimCopy> ReadAnims(ParallaxLayerDef layer, int count)
        {
            List<AnimCopy> list = new List<AnimCopy>();
            for (int i = 0; i < count; i++)
                list.Add(AnimCopy.From(layer.spriteAnims != null && i < layer.spriteAnims.Count ? layer.spriteAnims[i] : null));
            return list;
        }

        private void DrawSpritesSection(SerializedProperty el, ParallaxLayerDef layer, ParallaxLayerMode m)
        {
            if (animOpenLayer != selected) { animOpen.Clear(); animOpenLayer = selected; }
            if (m == ParallaxLayerMode.Tile || m == ParallaxLayerMode.Scatter)
            {
                if (DrawHousesSection(el, layer)) return;
            }
            int n = layer.VariantCount;
            foldSprite = Section(n > 1 ? $"Sprites ({n})" : "Sprite", foldSprite,
                layer.sprite != null ? $"{layer.sprite.rect.width:0}×{layer.sprite.rect.height:0} px" + (n > 1 ? $"  ·  {PickNames[(int)layer.pick]}" : "") + (layer.HasSpriteAnims ? "  ·  animated" : "") : "none");
            Rect top = GUILayoutUtility.GetLastRect();
            if (!foldSprite) { HandleSpriteDrop(top, layer); return; }

            List<Sprite> sprites = new List<Sprite> { layer.sprite };
            if (layer.variants != null) sprites.AddRange(layer.variants);
            List<float> weights = new List<float>();
            for (int i = 0; i < sprites.Count; i++) weights.Add(layer.weights != null && i < layer.weights.Count ? layer.weights[i] : 1f);
            List<AnimCopy> anims = ReadAnims(layer, sprites.Count);
            bool layerAnimates = layer.pick == ParallaxPickMode.Animate && sprites.Count > 1;
            bool weighted = m == ParallaxLayerMode.Row ? sprites.Count > 3 : sprites.Count > 1 && (layer.pick == ParallaxPickMode.Random || layer.pick == ParallaxPickMode.NoRepeat);
            float totalW = 0f;
            for (int i = 0; i < sprites.Count; i++) if (sprites[i] != null) totalW += Mathf.Max(0f, weights[i]);

            bool changed = false;
            int removeAt = -1, moveUp = -1, splitAt = -1;
            for (int i = 0; i < sprites.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                Rect th = GUILayoutUtility.GetRect(48f, 30f, GUILayout.Width(48f), GUILayout.Height(30f));
                DrawChecker(th, 5f);
                Sprite shown = sprites[i];
                if (!layerAnimates && anims[i].Has && shown != null)
                {
                    // Thumbnail plays the slot's animation.
                    ParallaxSpriteAnim tmp = new ParallaxSpriteAnim { frames = anims[i].Frames, fps = anims[i].Fps, pingPong = anims[i].PingPong, randomStart = false };
                    int f = tmp.FrameAt(simTime, 0f);
                    if (f > 0 && anims[i].Frames[f - 1] != null) shown = anims[i].Frames[f - 1];
                }
                if (shown != null) DrawSpriteFit(new Rect(th.x + 1f, th.y + 1f, th.width - 2f, th.height - 2f), shown, layer.tint);
                DrawOutline(th, i == 0 ? Styles.Accent : Styles.Border, 1f);
                EditorGUILayout.BeginVertical();
                GUILayout.Space(5f);
                EditorGUILayout.BeginHorizontal();
                if (m == ParallaxLayerMode.Row) GUILayout.Label(i == 0 ? "start" : i == sprites.Count - 1 ? "end" : "middle", Styles.Hint, GUILayout.Width(40f));
                Sprite ns = (Sprite)EditorGUILayout.ObjectField(sprites[i], typeof(Sprite), false, GUILayout.MinWidth(110f), GUILayout.Height(18f));
                if (ns != sprites[i]) { sprites[i] = ns; changed = true; }
                if (weighted)
                {
                    GUILayout.Label(new GUIContent("chance", "Relative chance of this sprite (0 = never)."), Styles.Hint, GUILayout.Width(40f));
                    float w = GUILayout.HorizontalSlider(Mathf.Clamp(weights[i], 0f, 5f), 0f, 5f, GUILayout.Width(70f));
                    if (!Mathf.Approximately(w, Mathf.Clamp(weights[i], 0f, 5f))) { weights[i] = Mathf.Round(w * 10f) / 10f; changed = true; }
                    float tw = EditorGUILayout.FloatField(weights[i], GUILayout.Width(34f));
                    if (!Mathf.Approximately(tw, weights[i])) { weights[i] = Mathf.Max(0f, tw); changed = true; }
                    float pct = totalW > 0f && sprites[i] != null ? Mathf.Max(0f, weights[i]) / totalW * 100f : 0f;
                    GUILayout.Label($"{pct:0}%", Styles.HintRight, GUILayout.Width(32f));
                }
                if (!layerAnimates && sprites[i] != null)
                {
                    bool open = animOpen.Contains(i);
                    Color obg = GUI.backgroundColor;
                    if (anims[i].Has) GUI.backgroundColor = Styles.Anim;
                    string label = anims[i].Has ? $"Anim {anims[i].Frames.Count + 1}" : "Anim";
                    bool nopen = GUILayout.Toggle(open, new GUIContent(label, anims[i].Has
                        ? $"This sprite is animated ({anims[i].Frames.Count + 1} frames at {anims[i].Fps:0.#} fps). Click to edit."
                        : "Animate just this sprite (other sprites of the layer stay still): add frames or slice a sheet."), EditorStyles.miniButton, GUILayout.Width(50f));
                    GUI.backgroundColor = obg;
                    if (nopen != open) { if (nopen) animOpen.Add(i); else animOpen.Remove(i); }
                }
                if (sprites[i] != null && (m == ParallaxLayerMode.Scatter || m == ParallaxLayerMode.Occasional) && IsSingleSheet(sprites[i]) && GUILayout.Button(new GUIContent("Split", "Cut this sheet into separate sprites (by transparent gaps) and use them all here."), EditorStyles.miniButton, GUILayout.Width(40f)))
                    splitAt = i;
                using (new EditorGUI.DisabledScope(i == 0))
                    if (GUILayout.Button(Icon("scrollup", "^", "Move up (the first sprite is the layer's main one)"), EditorStyles.miniButtonLeft, GUILayout.Width(24f))) moveUp = i;
                using (new EditorGUI.DisabledScope(sprites.Count <= 1))
                    if (GUILayout.Button(Icon("TreeEditor.Trash", "x", "Remove this sprite"), EditorStyles.miniButtonRight, GUILayout.Width(24f))) removeAt = i;
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                EditorGUILayout.EndHorizontal();

                if (!layerAnimates && sprites[i] != null && animOpen.Contains(i))
                    changed |= DrawSlotAnimation(i, sprites[i], anims[i]);
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("+ Slot", "Add an empty sprite slot"), EditorStyles.miniButtonLeft, GUILayout.Width(56f))) { sprites.Add(null); weights.Add(1f); anims.Add(new AnimCopy()); changed = true; }
            if (GUILayout.Button(new GUIContent("+ Selected", "Add the sprites / textures selected in the Project window"), EditorStyles.miniButtonMid, GUILayout.Width(76f)))
            {
                foreach (Sprite s in SpritesFrom(Selection.objects)) { sprites.Add(s); weights.Add(1f); anims.Add(new AnimCopy()); changed = true; }
            }
            using (new EditorGUI.DisabledScope(!weighted))
                if (GUILayout.Button(new GUIContent("Even chances", "Set every chance to 1"), EditorStyles.miniButtonRight, GUILayout.Width(86f)))
                { for (int i = 0; i < weights.Count; i++) weights[i] = 1f; changed = true; }
            if (sprites.Count == 1 && sprites[0] != null && SliceOptions(sprites[0]).Count > 0 &&
                GUILayout.Button(new GUIContent("Animate layer ▾", "Slice this sheet into animation frames and play the whole layer as one animation (water, waving grass)."), EditorStyles.miniButton, GUILayout.Width(104f)))
                ShowSliceMenu(sprites[0], frames => ApplyLayerAnimation(selected, frames));
            GUILayout.FlexibleSpace();
            GUILayout.Label("or drop sprites here", Styles.Hint);
            EditorGUILayout.EndHorizontal();

            // How sprites are picked
            if (sprites.Count > 1 && m != ParallaxLayerMode.Row)
            {
                SerializedProperty pick = el.FindPropertyRelative("pick");
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(new GUIContent("Pick", "How each copy chooses its sprite."), GUILayout.Width(LabelW));
                int np = GUILayout.Toolbar(pick.enumValueIndex, PickNames, EditorStyles.miniButton);
                if (np != pick.enumValueIndex) pick.enumValueIndex = np;
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(LabelW + 2f);
                GUILayout.Label(PickHelp[pick.enumValueIndex] + (np == (int)ParallaxPickMode.Animate && layer.HasSpriteAnims ? "  (Per-sprite animations are ignored in this mode.)" : ""), Styles.Hint);
                EditorGUILayout.EndHorizontal();
                if (np == (int)ParallaxPickMode.Animate)
                {
                    SerializedProperty fps = el.FindPropertyRelative("frameRate");
                    SetFloat(fps, Mathf.Max(0f, RangeRow(new GUIContent("Frame rate", "Frames per second."), fps.floatValue, 1f, 30f, 0.5f)));
                    SerializedProperty phase = el.FindPropertyRelative("randomPhase");
                    bool nph = EditorGUILayout.Toggle(new GUIContent("Random start", "Each copy starts on a random frame so they don't move in sync."), phase.boolValue);
                    if (nph != phase.boolValue) phase.boolValue = nph;
                }
            }
            if (layer.sprite != null)
            {
                Vector2 size = def.SpriteSize(layer);
                string info = $"In the strip: {size.x:0} × {size.y:0} px";
                if (m == ParallaxLayerMode.Tile && sprites.Count == 1) info += $"  ·  repeats every {size.x + layer.gap:0} px";
                if (m != ParallaxLayerMode.Stretch) info += $"  ·  top edge at {layer.y + size.y:0}" + (layer.y + size.y > ViewH ? " (cut at 230)" : "");
                GUILayout.Label(info, Styles.Hint);
            }
            Rect bottom = GUILayoutUtility.GetLastRect();
            GUILayout.Space(6f);

            // Structural edits (animations move with their sprite)
            if (splitAt >= 0)
            {
                List<Sprite> parts = SplitSheet(sprites[splitAt]);
                if (parts.Count > 0)
                {
                    sprites.RemoveAt(splitAt);
                    weights.RemoveAt(splitAt);
                    anims.RemoveAt(splitAt);
                    sprites.InsertRange(splitAt, parts);
                    weights.InsertRange(splitAt, Enumerable.Repeat(1f, parts.Count));
                    anims.InsertRange(splitAt, parts.Select(_ => new AnimCopy()));
                    changed = true;
                }
            }
            if (moveUp > 0)
            {
                (sprites[moveUp - 1], sprites[moveUp]) = (sprites[moveUp], sprites[moveUp - 1]);
                (weights[moveUp - 1], weights[moveUp]) = (weights[moveUp], weights[moveUp - 1]);
                (anims[moveUp - 1], anims[moveUp]) = (anims[moveUp], anims[moveUp - 1]);
                animOpen.Clear();
                changed = true;
            }
            if (removeAt >= 0 && sprites.Count > 1)
            {
                sprites.RemoveAt(removeAt);
                weights.RemoveAt(removeAt);
                anims.RemoveAt(removeAt);
                animOpen.Clear();
                changed = true;
            }
            if (Event.current.type != EventType.Layout && Event.current.type != EventType.Repaint)
            {
                Rect area = new Rect(top.x, top.y, top.width, Mathf.Max(top.height, bottom.yMax - top.y));
                List<Sprite> dropped = AcceptSpriteDrop(area);
                if (dropped != null) { foreach (Sprite s in dropped) { sprites.Add(s); weights.Add(1f); anims.Add(new AnimCopy()); } changed = true; }
            }
            if (changed) WriteSprites(el, sprites, weights, anims);
        }

        /// <summary>The frames, speed and options of one sprite slot's own animation. Returns true when it changed.</summary>
        private bool DrawSlotAnimation(int slot, Sprite still, AnimCopy a)
        {
            bool changed = false;
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(52f);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // Frames strip: frame 1 is the slot's sprite; click another frame to remove it.
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(new GUIContent("Frames", "Frame 1 is the sprite above. Click a frame to remove it. Drop sprites here to add frames."), Styles.Hint, GUILayout.Width(44f));
            Rect area = GUILayoutUtility.GetRect(10f, 26f, GUILayout.ExpandWidth(true), GUILayout.Height(26f));
            float x = area.x;
            int removeFrame = -1;
            int total = a.Frames.Count + 1;
            for (int f = 0; f < total && x + 24f <= area.xMax; f++)
            {
                Rect fr = new Rect(x, area.y + 1f, 24f, 24f);
                DrawChecker(fr, 4f);
                Sprite sp = f == 0 ? still : a.Frames[f - 1];
                if (sp != null) DrawSpriteFit(new Rect(fr.x + 1f, fr.y + 1f, 22f, 22f), sp, Color.white);
                DrawOutline(fr, f == 0 ? Styles.Accent : Styles.Border, 1f);
                if (f > 0 && GUI.Button(fr, new GUIContent("", $"Frame {f + 1}: click to remove"), GUIStyle.none)) removeFrame = f - 1;
                x += 26f;
            }
            if (x + 24f > area.xMax && total * 26f > area.width) GUI.Label(new Rect(area.xMax - 30f, area.y + 5f, 30f, 16f), $"+{total - Mathf.FloorToInt(area.width / 26f)}", Styles.HintRight);
            EditorGUILayout.EndHorizontal();
            if (removeFrame >= 0) { a.Frames.RemoveAt(removeFrame); changed = true; }
            if (Event.current.type == EventType.DragUpdated || Event.current.type == EventType.DragPerform)
            {
                List<Sprite> dropped = AcceptSpriteDrop(area);
                if (dropped != null) { a.Frames.AddRange(dropped); changed = true; }
            }

            // Frame sources
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("+ Selected", "Add the sprites selected in the Project window as more frames"), EditorStyles.miniButtonLeft, GUILayout.Width(76f)))
            { a.Frames.AddRange(SpritesFrom(Selection.objects)); changed = true; }
            int capturedLayer = selected;
            using (new EditorGUI.DisabledScope(SliceOptions(still).Count == 0))
                if (GUILayout.Button(new GUIContent("Slice sheet ▾", "The sprite above is a strip of frames: cut it into frames (they replace this animation)."), EditorStyles.miniButtonMid, GUILayout.Width(90f)))
                    ShowSliceMenu(still, frames => ApplySlotAnimation(capturedLayer, slot, frames));
            using (new EditorGUI.DisabledScope(!a.Has))
                if (GUILayout.Button(new GUIContent("Clear", "Remove the extra frames (the sprite stays, still)"), EditorStyles.miniButtonRight, GUILayout.Width(46f)))
                { a.Frames.Clear(); changed = true; }
            GUILayout.FlexibleSpace();
            if (a.Has) GUILayout.Label($"{total} frames · {(a.Fps > 0f ? (a.PingPong && total > 2 ? (2 * total - 2) / a.Fps : total / a.Fps) : 0f):0.##} s loop", Styles.Hint);
            EditorGUILayout.EndHorizontal();

            // Speed and options
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(new GUIContent("fps", "Frames per second"), Styles.Hint, GUILayout.Width(24f));
            float nf = GUILayout.HorizontalSlider(Mathf.Clamp(a.Fps, 0f, 30f), 0f, 30f, GUILayout.MinWidth(60f));
            if (!Mathf.Approximately(nf, Mathf.Clamp(a.Fps, 0f, 30f))) { a.Fps = Mathf.Round(nf * 2f) / 2f; changed = true; }
            float tf = EditorGUILayout.FloatField(a.Fps, GUILayout.Width(36f));
            if (!Mathf.Approximately(tf, a.Fps)) { a.Fps = Mathf.Max(0f, tf); changed = true; }
            bool pp = GUILayout.Toggle(a.PingPong, new GUIContent("Ping-pong", "Forward then backward (1-2-3-2-1)"), EditorStyles.miniButtonLeft, GUILayout.Width(70f));
            if (pp != a.PingPong) { a.PingPong = pp; changed = true; }
            bool rs = GUILayout.Toggle(a.RandomStart, new GUIContent("Random start", "Each copy starts on a random frame so copies don't move in sync"), EditorStyles.miniButtonRight, GUILayout.Width(86f));
            if (rs != a.RandomStart) { a.RandomStart = rs; changed = true; }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
            return changed;
        }

        // ------------------------------------------------------------------ Frames from a sheet

        /// <summary>Ways to cut <paramref name="sheet"/> into frames: frame counts that divide its width, or all sprites of a Multiple texture.</summary>
        private static List<(string label, int columns)> SliceOptions(Sprite sheet)
        {
            List<(string, int)> opts = new List<(string, int)>();
            if (sheet == null) return opts;
            string path = AssetDatabase.GetAssetPath(sheet);
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return opts;
            if (ti.spriteImportMode == SpriteImportMode.Multiple)
            {
                int count = ParallaxContent.LoadSprites(path).Count;
                if (count > 1) opts.Add(($"All {count} sprites of this sheet (left → right)", 0));
                return opts;
            }
            int w = Mathf.RoundToInt(sheet.rect.width), h = Mathf.RoundToInt(sheet.rect.height);
            if (w < 2 * Mathf.Max(1, h / 4)) return opts;
            for (int c = 2; c <= 32 && opts.Count < 14; c++)
            {
                if (w % c != 0) continue;
                int fw = w / c;
                if (fw < 2) break;
                opts.Add(($"{c} frames ({fw} × {h} px){(fw == h ? "  — square" : "")}", c));
            }
            return opts;
        }

        private static void ShowSliceMenu(Sprite sheet, System.Action<List<Sprite>> apply)
        {
            GenericMenu menu = new GenericMenu();
            foreach ((string label, int columns) in SliceOptions(sheet))
            {
                int cols = columns;
                menu.AddItem(new GUIContent(label), false, () =>
                {
                    List<Sprite> frames = cols == 0 ? AllSpritesLeftToRight(sheet) : SliceIntoFrames(sheet, cols);
                    if (frames.Count > 1) apply(frames);
                });
            }
            if (menu.GetItemCount() == 0) menu.AddDisabledItem(new GUIContent("This sprite isn't a strip of frames"));
            menu.ShowAsContext();
        }

        private static List<Sprite> AllSpritesLeftToRight(Sprite any)
        {
            return ParallaxContent.LoadSprites(AssetDatabase.GetAssetPath(any))
                .OrderBy(s => s.rect.x).ThenByDescending(s => s.rect.y).ToList();
        }

        /// <summary>
        /// Cuts a single-sprite strip into <paramref name="columns"/> equal frames (left to right) and returns them.
        /// Switches the texture to Sprite Mode: Multiple.
        /// </summary>
        public static List<Sprite> SliceIntoFrames(Sprite sheet, int columns, bool ask = true)
        {
            List<Sprite> result = new List<Sprite>();
            string path = AssetDatabase.GetAssetPath(sheet);
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti) || columns < 2) return result;
            int w = Mathf.RoundToInt(sheet.rect.width), h = Mathf.RoundToInt(sheet.rect.height);
            int fw = w / columns;
            if (ask && !EditorUtility.DisplayDialog("Slice into frames",
                    $"Cut '{Path.GetFileName(path)}' into {columns} frames of {fw} × {h} px (left to right)?\n\n" +
                    "This switches the texture to Sprite Mode: Multiple. Anything else that uses the whole sheet as one sprite will lose it.",
                    "Slice", "Cancel"))
                return result;
            string baseName = Path.GetFileNameWithoutExtension(path);
            int x0 = Mathf.RoundToInt(sheet.rect.x), y0 = Mathf.RoundToInt(sheet.rect.y);
#pragma warning disable CS0618 // TextureImporter.spritesheet still works in Unity 6; the 2D Sprite package API would add a dependency.
            ti.spriteImportMode = SpriteImportMode.Multiple;
            ti.spritesheet = Enumerable.Range(0, columns).Select(i => new SpriteMetaData
            {
                name = $"{baseName}_f{i}", rect = new Rect(x0 + i * fw, y0, fw, h), alignment = (int)SpriteAlignment.BottomCenter, pivot = new Vector2(0.5f, 0f),
            }).ToArray();
#pragma warning restore CS0618
            ti.SaveAndReimport();
            return AllSpritesLeftToRight(AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault());
        }

        /// <summary>Frames become sprite slot <paramref name="slot"/>'s animation (frame 1 replaces the slot's sprite).</summary>
        private void ApplySlotAnimation(int layerIndex, int slot, List<Sprite> frames)
        {
            if (def == null || layerIndex < 0 || layerIndex >= def.layers.Count || frames == null || frames.Count == 0) return;
            EditLayer(layerIndex, "Animate sprite", l =>
            {
                if (slot == 0) l.sprite = frames[0];
                else if (l.variants != null && slot - 1 < l.variants.Count) l.variants[slot - 1] = frames[0];
                else return;
                if (l.spriteAnims == null) l.spriteAnims = new List<ParallaxSpriteAnim>();
                while (l.spriteAnims.Count <= slot) l.spriteAnims.Add(new ParallaxSpriteAnim());
                if (l.spriteAnims[slot] == null) l.spriteAnims[slot] = new ParallaxSpriteAnim();
                l.spriteAnims[slot].frames = frames.Skip(1).ToList();
                if (l.spriteAnims[slot].fps <= 0f) l.spriteAnims[slot].fps = 8f;
            });
            animOpen.Add(slot);
        }

        /// <summary>The whole layer plays <paramref name="frames"/> as one animation (Pick = Animate).</summary>
        private void ApplyLayerAnimation(int layerIndex, List<Sprite> frames)
        {
            if (def == null || layerIndex < 0 || layerIndex >= def.layers.Count || frames == null || frames.Count < 2) return;
            EditLayer(layerIndex, "Animate layer", l =>
            {
                l.sprite = frames[0];
                l.variants = frames.Skip(1).ToList();
                l.weights = new List<float>();
                l.spriteAnims = new List<ParallaxSpriteAnim>();
                l.pick = ParallaxPickMode.Animate;
                if (l.frameRate <= 0f) l.frameRate = 8f;
            });
        }

        /// <summary>Adds Grass, Ballast, Sleepers and Rails Ground layers copied from the strip's built-in ground, and turns on Own ground.</summary>
        private void MakeEditableGround()
        {
            if (def == null) return;
            float k = Mathf.Max(0.1f, def.pixelScale);
            Sprite tie = FindSprite("Spr_Bg_RailTie");
            List<ParallaxLayerDef> add = new List<ParallaxLayerDef>();
            add.Add(new ParallaxLayerDef { name = "Grass", isGround = true, groundRole = ParallaxGroundRole.Grass, parallax = 1f, sprite = grass, y = GroundY, scale = 2f / k });
            add.Add(new ParallaxLayerDef { name = "Ballast", isGround = true, groundRole = ParallaxGroundRole.Ballast, parallax = 1f, sprite = ballast, y = 50f, scale = 1f / k });
            add.Add(new ParallaxLayerDef { name = "Sleepers", isGround = true, groundRole = ParallaxGroundRole.Sleepers, parallax = 1f, sprite = tie, y = 50f, scale = 1.5f / k, gap = 22f });
            add.Add(new ParallaxLayerDef { name = "Rails", isGround = true, groundRole = ParallaxGroundRole.Rails, parallax = 1f, sprite = rail, y = 57f, scale = 1f / k });
            Undo.RecordObject(def, "Make editable ground");
            int at = 0;
            for (int i = 0; i < def.layers.Count; i++)
                if (def.layers[i] != null && !def.layers[i].inFrontOfTrain) at = i + 1;
            def.layers.InsertRange(at, add);
            def.customGround = true;
            Changed();
            SelectLayer(at);
            Debug.Log("[TrainIdle] " + ParallaxContent.InstallGroundInStrip());
            ShowNotification(new GUIContent("Ground is now 4 editable Ground layers"));
        }

        private void HandleSpriteDrop(Rect area, ParallaxLayerDef layer)
        {
            List<Sprite> dropped = AcceptSpriteDrop(area);
            if (dropped == null) return;
            List<Sprite> sprites = new List<Sprite> { layer.sprite };
            if (layer.variants != null) sprites.AddRange(layer.variants);
            List<float> weights = new List<float>();
            for (int i = 0; i < sprites.Count; i++) weights.Add(layer.weights != null && i < layer.weights.Count ? layer.weights[i] : 1f);
            List<AnimCopy> anims = ReadAnims(layer, sprites.Count);
            foreach (Sprite s in dropped) { sprites.Add(s); weights.Add(1f); anims.Add(new AnimCopy()); }
            WriteSprites(so.FindProperty("layers").GetArrayElementAtIndex(selected), sprites, weights, anims);
        }

        /// <summary>Drag & drop of sprites / textures onto a rect: returns what was dropped (on DragPerform), else null.</summary>
        private static List<Sprite> AcceptSpriteDrop(Rect area)
        {
            Event e = Event.current;
            if ((e.type != EventType.DragUpdated && e.type != EventType.DragPerform) || !area.Contains(e.mousePosition)) return null;
            List<Sprite> sprites = SpritesFrom(DragAndDrop.objectReferences);
            if (sprites.Count == 0) return null;
            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            e.Use();
            if (e.type != EventType.DragPerform) return null;
            DragAndDrop.AcceptDrag();
            return sprites;
        }

        /// <summary>Sprites from a selection / drop: sprites as-is, textures expanded to all their sprites.</summary>
        private static List<Sprite> SpritesFrom(Object[] objects)
        {
            List<Sprite> result = new List<Sprite>();
            foreach (Object o in objects)
            {
                if (o is Sprite s) { if (!result.Contains(s)) result.Add(s); continue; }
                if (o is Texture2D)
                    foreach (Sprite t in ParallaxContent.LoadSprites(AssetDatabase.GetAssetPath(o)))
                        if (!result.Contains(t)) result.Add(t);
            }
            return result;
        }

        /// <summary>Writes the sprite list back: [0] = main sprite, the rest = variants, weights alongside.</summary>
        private static void WriteSprites(SerializedProperty el, List<Sprite> sprites, List<float> weights) =>
            WriteSprites(el, sprites, weights, null);

        /// <summary>Same, plus each slot's own animation (kept with its sprite when slots move).</summary>
        private static void WriteSprites(SerializedProperty el, List<Sprite> sprites, List<float> weights, List<AnimCopy> anims)
        {
            // Keep a non-empty sprite first when possible.
            if (sprites.Count > 1 && sprites[0] == null)
            {
                int firstReal = sprites.FindIndex(s => s != null);
                if (firstReal > 0)
                {
                    (sprites[0], sprites[firstReal]) = (sprites[firstReal], sprites[0]);
                    (weights[0], weights[firstReal]) = (weights[firstReal], weights[0]);
                    if (anims != null && firstReal < anims.Count) (anims[0], anims[firstReal]) = (anims[firstReal], anims[0]);
                }
            }
            el.FindPropertyRelative("sprite").objectReferenceValue = sprites.Count > 0 ? sprites[0] : null;
            SerializedProperty variants = el.FindPropertyRelative("variants");
            variants.arraySize = Mathf.Max(0, sprites.Count - 1);
            for (int i = 1; i < sprites.Count; i++) variants.GetArrayElementAtIndex(i - 1).objectReferenceValue = sprites[i];
            SerializedProperty w = el.FindPropertyRelative("weights");
            bool allOne = weights.TrueForAll(x => Mathf.Approximately(x, 1f));
            w.arraySize = allOne ? 0 : weights.Count;
            if (!allOne) for (int i = 0; i < weights.Count; i++) w.GetArrayElementAtIndex(i).floatValue = weights[i];
            if (anims != null) WriteAnims(el, anims, sprites.Count);
        }

        private static void WriteAnims(SerializedProperty el, List<AnimCopy> anims, int slots)
        {
            int count = Mathf.Min(anims.Count, slots);
            while (count > 0 && (anims[count - 1] == null || !anims[count - 1].Has)) count--; // no trailing still slots
            SerializedProperty arr = el.FindPropertyRelative("spriteAnims");
            arr.arraySize = count;
            for (int i = 0; i < count; i++)
            {
                AnimCopy a = anims[i] ?? new AnimCopy();
                SerializedProperty e = arr.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("fps").floatValue = a.Fps;
                e.FindPropertyRelative("pingPong").boolValue = a.PingPong;
                e.FindPropertyRelative("randomStart").boolValue = a.RandomStart;
                SerializedProperty fr = e.FindPropertyRelative("frames");
                fr.arraySize = a.Frames.Count;
                for (int j = 0; j < a.Frames.Count; j++) fr.GetArrayElementAtIndex(j).objectReferenceValue = a.Frames[j];
            }
        }

        private static bool IsSingleSheet(Sprite s)
        {
            string path = AssetDatabase.GetAssetPath(s);
            return !string.IsNullOrEmpty(path) && AssetImporter.GetAtPath(path) is TextureImporter ti && ti.spriteImportMode == SpriteImportMode.Single
                   && s.rect.width >= 32f && s.rect.width > s.rect.height * 1.5f;
        }

        /// <summary>
        /// Cuts a single-sprite sheet into one sprite per island of opaque pixels (left to right) and returns them.
        /// Changes the texture's import settings (Sprite Mode → Multiple), so other places using the whole sheet lose it.
        /// </summary>
        public static List<Sprite> SplitSheet(Sprite sheet, bool ask = true)
        {
            List<Sprite> result = new List<Sprite>();
            string path = AssetDatabase.GetAssetPath(sheet);
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return result;
            if (ask && !EditorUtility.DisplayDialog("Split sprite sheet",
                    $"Cut '{Path.GetFileName(path)}' into separate sprites at its transparent gaps?\n\n" +
                    "This switches the texture to Sprite Mode: Multiple. Anything else that uses the whole sheet as one sprite will lose it.",
                    "Split", "Cancel"))
                return result;

            bool wasReadable = ti.isReadable;
            if (!wasReadable) { ti.isReadable = true; ti.SaveAndReimport(); }
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            List<Rect> rects = FindIslands(tex);
            if (rects.Count <= 1)
            {
                if (!wasReadable) { ti.isReadable = false; ti.SaveAndReimport(); }
                result.Add(sheet);
                return result;
            }
            string baseName = Path.GetFileNameWithoutExtension(path);
#pragma warning disable CS0618 // TextureImporter.spritesheet still works in Unity 6; the 2D Sprite package API would add a dependency.
            ti.spriteImportMode = SpriteImportMode.Multiple;
            ti.spritesheet = rects.Select((r, i) => new SpriteMetaData
            {
                name = $"{baseName}_{i}", rect = r, alignment = (int)SpriteAlignment.BottomCenter, pivot = new Vector2(0.5f, 0f),
            }).ToArray();
#pragma warning restore CS0618
            ti.isReadable = wasReadable;
            ti.SaveAndReimport();
            return ParallaxContent.LoadSprites(path);
        }

        /// <summary>Columns of fully transparent pixels split the sheet; each part is trimmed to its opaque pixels.</summary>
        private static List<Rect> FindIslands(Texture2D tex)
        {
            List<Rect> rects = new List<Rect>();
            Color32[] px = tex.GetPixels32();
            int w = tex.width, h = tex.height;
            bool[] used = new bool[w];
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                    if (px[y * w + x].a > 8) { used[x] = true; break; }
            int start = -1;
            for (int x = 0; x <= w; x++)
            {
                bool on = x < w && used[x];
                if (on && start < 0) start = x;
                if (!on && start >= 0)
                {
                    int yMin = h, yMax = -1;
                    for (int cx = start; cx < x; cx++)
                        for (int y = 0; y < h; y++)
                            if (px[y * w + cx].a > 8) { if (y < yMin) yMin = y; if (y > yMax) yMax = y; }
                    if (yMax >= yMin) rects.Add(new Rect(start, yMin, x - start, yMax - yMin + 1));
                    start = -1;
                }
            }
            return rects;
        }

        // ------------------------------------------------------------------ Variation

        /// <summary>Building kit of the layer. True when it has one: the sprite list isn't used then.</summary>
        private bool DrawHousesSection(SerializedProperty el, ParallaxLayerDef layer)
        {
            SerializedProperty kitP = el.FindPropertyRelative("buildings");
            if (layer.buildings == null && !layer.townDensity && layer.sprite != null)
                return false; // an ordinary sprite layer: the field would only be in the way (it's in the + menu)
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(new GUIContent("Building kit", "Random houses from this kit instead of sprites. Every town gets its own street."), GUILayout.Width(LabelW));
            Object nk = EditorGUILayout.ObjectField(kitP.objectReferenceValue, typeof(BuildingKitDef), false);
            if (nk != kitP.objectReferenceValue) kitP.objectReferenceValue = nk;
            using (new EditorGUI.DisabledScope(nk == null))
                if (GUILayout.Button(new GUIContent("Open", "Building Maker"), EditorStyles.miniButton, GUILayout.Width(46f))) BuildingMakerWindow.Open(nk as BuildingKitDef);
            EditorGUILayout.EndHorizontal();
            if (nk == null) { GUILayout.Space(4f); return false; }
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(LabelW + 2f);
            GUILayout.Label("Each town keeps the same street. Another seed gives other streets.", Styles.Hint);
            if (GUILayout.Button(new GUIContent("Other streets", "New random seed for this layer"), EditorStyles.miniButton, GUILayout.Width(90f)))
                el.FindPropertyRelative("seed").intValue = Random.Range(1, 99999);
            EditorGUILayout.EndHorizontal();
            GUILayout.Space(6f);
            return true;
        }

        /// <summary>Row mode: how long the groups are, how far apart, and the unbroken line through towns.</summary>
        private void DrawRowSection(SerializedProperty el, ParallaxLayerDef layer)
        {
            int lo = Mathf.Max(2, Mathf.Min(layer.rowMin, layer.rowMax)), hi = Mathf.Max(lo, Mathf.Max(layer.rowMin, layer.rowMax));
            foldRow = Section("Row", foldRow, layer.town ? "only near stations" : $"groups of {lo}–{hi}" + (layer.rowThroughTowns ? "  ·  unbroken through towns" : ""));
            if (!foldRow) return;
            GUILayout.Label("Sprites in this order: start, middle, end. More sprites between the first and the last are other middles.", Styles.Hint);
            using (new EditorGUI.DisabledScope(layer.town))
            {
                MinMaxRow(new GUIContent("Group size", "Pieces in one group out in the country, start and end included."), el.FindPropertyRelative("rowMin"), el.FindPropertyRelative("rowMax"), 2f, 30f, 1f);
                MinMaxRow(new GUIContent("Open land", "Distance between two groups (pixels), rounded to whole pieces. Larger = groups turn up less often."), el.FindPropertyRelative("gap"), el.FindPropertyRelative("gapMax"), 0f, 6000f, 50f);
            }
            SerializedProperty through = el.FindPropertyRelative("rowThroughTowns");
            using (new EditorGUI.DisabledScope(layer.town))
            {
                bool nt = EditorGUILayout.ToggleLeft(new GUIContent("Unbroken line through towns", "Around a station the pieces run on without a gap, from before the town until after it."), layer.town || through.boolValue);
                if (!layer.town && nt != through.boolValue) through.boolValue = nt;
            }
            if (layer.town || through.boolValue)
            {
                SerializedProperty size = el.FindPropertyRelative("townRange");
                SetFloat(size, Mathf.Max(50f, RangeRow(new GUIContent("Town size", "How far the unbroken line reaches to each side of the station (pixels of this layer)."), size.floatValue, 100f, 5000f, 50f)));
                PreviewTownsRow();
            }
            EditorGUILayout.BeginHorizontal();
            SerializedProperty seed = el.FindPropertyRelative("seed");
            int ns = EditorGUILayout.IntField(new GUIContent("Seed", "Changes where the groups stand and how long they are."), seed.intValue);
            if (GUILayout.Button(new GUIContent("Shuffle", "New random seed"), EditorStyles.miniButton, GUILayout.Width(60f))) ns = Random.Range(1, 99999);
            if (ns != seed.intValue) seed.intValue = ns;
            EditorGUILayout.EndHorizontal();
            GUILayout.Space(6f);
        }

        private void DrawVariationSection(SerializedProperty el, ParallaxLayerDef layer, ParallaxLayerMode m)
        {
            string summary = layer.HasVariation || layer.flipAlternate
                ? string.Join("  ·  ", new[]
                {
                    layer.yJitter > 0f ? $"y ±{layer.yJitter:0}" : null,
                    layer.scaleJitter > 0f ? $"size ±{layer.scaleJitter * 100f:0}%" : null,
                    layer.shadeJitter > 0f ? $"light ±{layer.shadeJitter * 100f:0}%" : null,
                    layer.randomFlip ? "random flip" : layer.flipAlternate ? "mirror 2nd" : null,
                }.Where(s => s != null))
                : "all copies the same";
            foldVariation = Section("Variation", foldVariation, summary);
            if (!foldVariation) return;
            if (m == ParallaxLayerMode.Tile && layer.HasVariation)
                GUILayout.Label("Tiles with variation are laid out one by one (32 per cycle) instead of plain repeats.", Styles.Hint);
            SerializedProperty yj = el.FindPropertyRelative("yJitter");
            SetFloat(yj, Mathf.Max(0f, RangeRow(new GUIContent("Height ±", "Random up/down shift of each copy (pixels)."), yj.floatValue, 0f, 80f, 1f)));
            bool houses = layer.buildings != null; // sizes and mirroring are the building kit's business
            if (!houses)
            {
                SerializedProperty sj = el.FindPropertyRelative("scaleJitter");
                SetFloat(sj, Mathf.Clamp(RangeRow(new GUIContent("Size ±", "Random size change of each copy (0.2 = 80–120%). Uneven pixels on pixel art."), sj.floatValue, 0f, 0.6f, 0.05f), 0f, 0.9f));
            }
            SerializedProperty shj = el.FindPropertyRelative("shadeJitter");
            SetFloat(shj, Mathf.Clamp(RangeRow(new GUIContent("Light ±", "Random brightness change of each copy (0.15 = ±15%)."), shj.floatValue, 0f, 0.5f, 0.05f), 0f, 0.8f));
            if (!houses)
            {
                EditorGUILayout.BeginHorizontal();
                SerializedProperty rf = el.FindPropertyRelative("randomFlip");
                bool nrf = EditorGUILayout.ToggleLeft(new GUIContent("Random mirror", "Mirror copies at random."), rf.boolValue, GUILayout.Width(130f));
                if (nrf != rf.boolValue) rf.boolValue = nrf;
                if (m != ParallaxLayerMode.Occasional)
                {
                    SerializedProperty flip = el.FindPropertyRelative("flipAlternate");
                    using (new EditorGUI.DisabledScope(rf.boolValue))
                    {
                        bool nfl = EditorGUILayout.ToggleLeft(new GUIContent("Mirror every 2nd", "Flip every other copy to hide the tiling."), flip.boolValue, GUILayout.Width(140f));
                        if (nfl != flip.boolValue) flip.boolValue = nfl;
                    }
                }
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.BeginHorizontal();
            SerializedProperty seed = el.FindPropertyRelative("seed");
            int ns = EditorGUILayout.IntField(new GUIContent("Seed", "Changes every random choice of this layer (distances, sprites, variation, timing)."), seed.intValue);
            if (GUILayout.Button(new GUIContent("Shuffle", "New random seed"), EditorStyles.miniButton, GUILayout.Width(60f))) ns = Random.Range(1, 99999);
            if (ns != seed.intValue) seed.intValue = ns;
            EditorGUILayout.EndHorizontal();
            GUILayout.Space(6f);
        }

        // ------------------------------------------------------------------ Towns

        private void DrawTownSection(SerializedProperty el, ParallaxLayerDef layer)
        {
            string summary = layer.OnlyInTowns ? $"only near stations, {layer.townRange:0} px to each side" : layer.townDensity
                ? $"{layer.townOutside * 100f:0}% → {layer.townInside * 100f:0}% within {layer.townRange:0} px"
                : "same everywhere";
            foldTowns = Section("Towns", foldTowns, summary);
            if (!foldTowns) return;
            if (layer.town && layer.buildings == null)
            {
                GUILayout.Label(layer.mode == ParallaxLayerMode.Occasional ? "Only turns up while a station is near."
                    : layer.mode == ParallaxLayerMode.Tile ? "Town tag: the first copy stands in the middle of the station, the others to both sides."
                    : "Town tag: only near stations, every town a bit different.", Styles.Hint);
                SerializedProperty size = el.FindPropertyRelative("townRange");
                SetFloat(size, Mathf.Max(50f, RangeRow(new GUIContent("Town size", "How far the layer reaches to each side of the station (pixels)."), size.floatValue, 100f, 3000f, 50f)));
                PreviewTownsRow();
                GUILayout.Space(6f);
                return;
            }
            SerializedProperty on = el.FindPropertyRelative("townDensity");
            bool non = EditorGUILayout.ToggleLeft(new GUIContent(layer.buildings != null ? "A street in every town" : "More near towns (houses, fences, lamp posts…)",
                "The copies thicken as the train comes up to a station and thin out after it leaves. Each copy is decided " +
                "off-screen, so nothing pops where you can see it. Turn on 'Towns' in the View bar to preview."), on.boolValue);
            if (non != on.boolValue) on.boolValue = non;
            using (new EditorGUI.DisabledScope(!on.boolValue))
            {
                SerializedProperty inside = el.FindPropertyRelative("townInside");
                SetFloat(inside, Mathf.Clamp01(RangeRow(new GUIContent("At a town", "Share of the copies shown right at a station (1 = all)."), inside.floatValue, 0f, 1f, 0.05f)));
                SerializedProperty outside = el.FindPropertyRelative("townOutside");
                SetFloat(outside, Mathf.Clamp01(RangeRow(new GUIContent("Countryside", "Share shown far from any station (0 = none: only near towns)."), outside.floatValue, 0f, 1f, 0.05f)));
                SerializedProperty range = el.FindPropertyRelative("townRange");
                SetFloat(range, Mathf.Max(50f, RangeRow(new GUIContent("Town size", "How far from the station (pixels) the copies start to thicken. The count eases in and out over this distance."), range.floatValue, 100f, 3000f, 50f)));
                if (layer.buildings != null)
                {
                    SerializedProperty grow = el.FindPropertyRelative("growWithTown");
                    bool ng = EditorGUILayout.ToggleLeft(new GUIContent("Towns grow with their level", "A new town is a few houses around its station. Every town level adds houses and spreads them further out, up to Town size at the highest level."), grow.boolValue);
                    if (ng != grow.boolValue) grow.boolValue = ng;
                    SerializedProperty share = el.FindPropertyRelative("edgeShare"), last = el.FindPropertyRelative("edgeGap");
                    SetFloat(share, Mathf.Clamp(RangeRow(new GUIContent("Edge of town", "Outer share of the town where houses get fewer, with a larger gap after each one. 0 = the street ends all at once."), share.floatValue, 0f, 0.95f, 0.05f), 0f, 0.95f));
                    SetFloat(last, Mathf.Max(0f, RangeRow(new GUIContent("Last gap", "Gap between the last houses of a full-grown town (pixels). A smaller town has a shorter edge and smaller gaps."), last.floatValue, 0f, 1500f, 10f)));
                }
                else DrawHouseGroups(layer);
                PreviewTownsRow();
            }
            GUILayout.Space(6f);
        }

        /// <summary>Painted land with houses: the sheet of the same land without them.</summary>
        private void DrawHouseGroups(ParallaxLayerDef layer)
        {
            if (layer.mode != ParallaxLayerMode.Tile && layer.mode != ParallaxLayerMode.Scatter) return;
            int groups = 0;
            Texture2D now = null;
            if (layer.houseSprites != null)
                foreach (ParallaxHouseSprite s in layer.houseSprites)
                {
                    if (s == null) continue;
                    groups += s.groups.Count;
                    if (now == null && s.plain != null) now = s.plain.texture;
                }
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(new GUIContent("Without houses", "For painted land with houses on it: the sheet with the same land without houses, cut the same way. " +
                "The land then stays everywhere, and only the groups of houses get more near towns."), GUILayout.Width(LabelW));
            Texture2D chosen = (Texture2D)EditorGUILayout.ObjectField(now, typeof(Texture2D), false, GUILayout.Height(18f));
            bool again = now != null && GUILayout.Button(new GUIContent("Find again", "After you changed the art"), EditorStyles.miniButton, GUILayout.Width(76f));
            EditorGUILayout.EndHorizontal();
            if (now != null) GUILayout.Label($"{groups} groups of houses in {layer.houseSprites.Count} sprites.", Styles.Hint);
            if (chosen == now && !again) return;
            List<ParallaxHouseSprite> found = chosen != null ? ParallaxHouseFinder.Find(layer, chosen) : new List<ParallaxHouseSprite>();
            if (found == null) { ShowNotification(new GUIContent("That sheet has no sprites at the same places.")); return; }
            int index = selected; // after this window has written its own fields
            EditorApplication.delayCall += () => { EditLayer(index, "Houses on the land", l => l.houseSprites = found); Repaint(); };
        }

        private void PreviewTownsRow()
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(new GUIContent("Preview towns every", "Ground pixels between the preview's pretend towns (simulator only)."), GUILayout.Width(LabelW));
            townEvery = Mathf.Max(800f, EditorGUILayout.FloatField(townEvery, GUILayout.Width(70f)));
            GUILayout.Label("px", Styles.Hint);
            onlyTown = (StationDef)EditorGUILayout.ObjectField(GUIContent.none, onlyTown, typeof(StationDef), false, GUILayout.Width(150f));
            GUILayout.Label(onlyTown == null ? "all towns in turn" : "", Styles.Hint);
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
            if (!showTown) GUILayout.Label("Turn on 'Towns' in the View bar to see it here.", Styles.Hint);
        }

        // ------------------------------------------------------------------ Occasional (random times)

        private static readonly string[] AreaNames = { "From the edge", "In view" };
        private static readonly string[] DirectionNames = { "Left", "Right", "Random" };

        private void DrawOccasionalSection(SerializedProperty el, ParallaxLayerDef layer)
        {
            float lo = Mathf.Min(layer.intervalMin, layer.intervalMax), hi = Mathf.Max(layer.intervalMin, layer.intervalMax);
            foldEvents = Section("Random appearances", foldEvents, $"every {FormatSeconds(lo)}–{FormatSeconds(hi)}");
            if (!foldEvents) return;

            // Live controls
            EditorGUILayout.BeginHorizontal();
            Color bg = GUI.backgroundColor;
            GUI.backgroundColor = Styles.Go;
            if (GUILayout.Button(new GUIContent("Appear now", "Spawn one right away (also starts playback)"), GUILayout.Width(100f), GUILayout.Height(22f)))
            {
                playing = true;
                sim.Trigger(def, layer, ViewW, ViewH);
            }
            GUI.backgroundColor = bg;
            float next = sim.NextIn(layer);
            string status = !layer.autoSpawn ? "auto spawn off" : next >= 0f ? $"next in {next:0.0} s" : (playing ? "starting…" : "paused");
            GUILayout.Label($"{status}  ·  {sim.ActiveCount(layer)} on screen  ·  appeared {sim.SpawnCount(layer)}×", Styles.Hint, GUILayout.Height(22f));
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            // Presets
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(new GUIContent("Presets", "Sets timing and movement (not the sprites)."), GUILayout.Width(LabelW));
            foreach (string p in OccasionalPresets)
                if (Chip(p, false, PresetHint(p))) EditLayer(selected, "Occasional preset", l => ApplyOccasionalPreset(l, p));
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
            GUILayout.Space(4f);

            GUILayout.Label("When", Styles.SubHeader);
            MinMaxRow(new GUIContent("Every (s)", "Time between appearances: random between these two."), el.FindPropertyRelative("intervalMin"), el.FindPropertyRelative("intervalMax"), 0.5f, 300f, 0.5f);
            SerializedProperty imin = el.FindPropertyRelative("intervalMin"), imax = el.FindPropertyRelative("intervalMax");
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(LabelW + 2f);
            foreach ((string label, float a, float b) in new[] { ("5–10 s", 5f, 10f), ("15–45 s", 15f, 45f), ("1–2 min", 60f, 120f), ("3–5 min", 180f, 300f), ("10–20 min", 600f, 1200f) })
                if (Chip(label, Mathf.Approximately(imin.floatValue, a) && Mathf.Approximately(imax.floatValue, b), null)) { imin.floatValue = a; imax.floatValue = b; }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
            float avg = (lo + hi) * 0.5f;
            GUILayout.Label($"About {(avg > 0f ? 60f / avg : 0f):0.#} per minute  ·  {(avg > 0f ? 3600f / avg : 0f):0} per hour", Styles.Hint);
            SerializedProperty fd = el.FindPropertyRelative("firstDelay");
            SetFloat(fd, Mathf.Max(0f, RangeRow(new GUIContent("First after (s)", "Delay before the first appearance (after start or a background change)."), fd.floatValue, 0f, 120f, 0.5f)));
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(LabelW + 2f);
            SerializedProperty auto = el.FindPropertyRelative("autoSpawn");
            bool na = EditorGUILayout.ToggleLeft(new GUIContent("Automatic", "Off = only when the game calls ParallaxBackgroundView.TriggerEvent(\"" + layer.name + "\")."), auto.boolValue, GUILayout.Width(100f));
            if (na != auto.boolValue) auto.boolValue = na;
            SerializedProperty wm = el.FindPropertyRelative("onlyWhenMoving");
            bool nwm = EditorGUILayout.ToggleLeft(new GUIContent("Only while the train moves", "The timer pauses at stations."), wm.boolValue, GUILayout.Width(190f));
            if (nwm != wm.boolValue) wm.boolValue = nwm;
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
            SerializedProperty ma = el.FindPropertyRelative("maxActive");
            int nma = EditorGUILayout.IntSlider(new GUIContent("Max at once", "Most groups on screen together; the timer waits while full."), ma.intValue, 1, 10);
            if (nma != ma.intValue) ma.intValue = nma;

            GUILayout.Space(4f);
            GUILayout.Label("How many", Styles.SubHeader);
            MinMaxRow(new GUIContent("Group size", "How many appear together (a flock, a herd)."), el.FindPropertyRelative("groupMin"), el.FindPropertyRelative("groupMax"), 1f, 20f, 1f);
            if (Mathf.Max(layer.groupMin, layer.groupMax) > 1)
            {
                SerializedProperty sp = el.FindPropertyRelative("groupSpacing");
                SetFloat(sp, Mathf.Max(0f, RangeRow(new GUIContent("Spacing", "Gap between group members (pixels, ±25%). Use Height ± in Variation to spread them vertically."), sp.floatValue, 0f, 200f, 1f)));
                SerializedProperty fm = el.FindPropertyRelative("formation");
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(new GUIContent("Formation", "Line: one after another. V: a V behind the leader (geese). Cluster: a loose bunch (crows, butterflies)."), GUILayout.Width(LabelW));
                int nfm = GUILayout.Toolbar(fm.enumValueIndex, FormationNames, EditorStyles.miniButton);
                if (nfm != fm.enumValueIndex) fm.enumValueIndex = nfm;
                EditorGUILayout.EndHorizontal();
            }

            GUILayout.Space(4f);
            GUILayout.Label("Where & how long", Styles.SubHeader);
            SerializedProperty area = el.FindPropertyRelative("spawnArea");
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(new GUIContent("Appears", "From the edge: slides in from off-screen on the side it moves in from. In view: fades in somewhere on screen."), GUILayout.Width(LabelW));
            int nar = GUILayout.Toolbar(area.enumValueIndex, AreaNames, EditorStyles.miniButton);
            if (nar != area.enumValueIndex) area.enumValueIndex = nar;
            EditorGUILayout.EndHorizontal();
            MinMaxRow(new GUIContent("Stays (s)", "Random lifetime between these two. 0 – 0 = until it leaves the screen."), el.FindPropertyRelative("lifeMin"), el.FindPropertyRelative("lifeMax"), 0f, 60f, 0.1f);
            SerializedProperty fi = el.FindPropertyRelative("fadeIn"), fo = el.FindPropertyRelative("fadeOut");
            SetFloat(fi, Mathf.Max(0f, RangeRow(new GUIContent("Fade in (s)"), fi.floatValue, 0f, 3f, 0.05f)));
            SetFloat(fo, Mathf.Max(0f, RangeRow(new GUIContent("Fade out (s)", "Only used when it has a lifetime."), fo.floatValue, 0f, 3f, 0.05f)));

            GUILayout.Space(4f);
            GUILayout.Label("Its own movement", Styles.SubHeader);
            SerializedProperty speed = el.FindPropertyRelative("moveSpeed");
            SetFloat(speed, Mathf.Max(0f, RangeRow(new GUIContent("Speed (px/s)", "On top of the parallax scroll: birds ~40, planes ~30 (far away), shooting stars ~250."), speed.floatValue, 0f, 400f, 1f)));
            if (speed.floatValue > 0f)
            {
                SerializedProperty dir = el.FindPropertyRelative("moveDirection");
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(new GUIContent("Direction", "Left = same way the scenery moves, Right = same way as the train."), GUILayout.Width(LabelW));
                int ndir = GUILayout.Toolbar(dir.enumValueIndex, DirectionNames, EditorStyles.miniButton);
                if (ndir != dir.enumValueIndex) dir.enumValueIndex = ndir;
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(LabelW + 2f);
                SerializedProperty face = el.FindPropertyRelative("faceMovement");
                bool nface = EditorGUILayout.ToggleLeft(new GUIContent("Face the way it moves", "Mirror the sprite to face its direction."), face.boolValue, GUILayout.Width(160f));
                if (nface != face.boolValue) face.boolValue = nface;
                SerializedProperty fr = el.FindPropertyRelative("spritesFaceRight");
                using (new EditorGUI.DisabledScope(!nface))
                {
                    bool nfr = EditorGUILayout.ToggleLeft(new GUIContent("Sprites drawn facing right"), fr.boolValue, GUILayout.Width(170f));
                    if (nfr != fr.boolValue) fr.boolValue = nfr;
                }
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
            }
            if (speed.floatValue > 0f)
            {
                SerializedProperty sj = el.FindPropertyRelative("speedJitter");
                float pct = RangeRow(new GUIContent("Speed ±%", "Each one's own speed varies by this much, so a flock spreads out naturally. Keep 0 for a tight V."), sj.floatValue * 100f, 0f, 90f, 1f);
                SetFloat(sj, Mathf.Clamp(pct / 100f, 0f, 0.9f));
            }
            MinMaxRow(new GUIContent("Climb (px/s)", "Drifts up (+) or down (−) while on screen, random per member between these two. 0 – 0 = level."), el.FindPropertyRelative("climbMin"), el.FindPropertyRelative("climbMax"), -60f, 60f, 0.5f);
            SerializedProperty ba = el.FindPropertyRelative("bobAmplitude"), bf = el.FindPropertyRelative("bobFrequency");
            SetFloat(ba, Mathf.Max(0f, RangeRow(new GUIContent("Bob ±px", "Up-down bobbing (birds, balloons)."), ba.floatValue, 0f, 20f, 0.5f)));
            if (ba.floatValue > 0f) SetFloat(bf, Mathf.Max(0f, RangeRow(new GUIContent("Bob per s"), bf.floatValue, 0.05f, 4f, 0.05f)));
            GUILayout.Label("Parallax (below) still applies: 1 = stands on the ground and passes by with the rails, 0.01 = far in the sky.", Styles.Hint);
            GUILayout.Space(6f);
        }

        private static readonly string[] RoleNames = { "—", "Grass", "Ballast", "Sleepers", "Rails" };
        private static readonly string[] FormationNames = { "Line", "V", "Cluster" };
        private static readonly string[] OccasionalPresets = { "Wildlife", "Bird flock", "Far birds (V)", "Crows", "Butterflies", "Plane", "Balloon", "Pop-up", "Shooting star" };

        private static string PresetHint(string p) => p switch
        {
            "Wildlife" => "Stands by the tracks and passes with the rails, every 20–60 s while moving",
            "Bird flock" => "3–7 birds flying across high up, bobbing",
            "Far birds (V)" => "5–9 tiny birds in a V far away, every 30–90 s",
            "Crows" => "1–3 crows flapping across the middle distance, loosely bunched, drifting up and down",
            "Butterflies" => "A few butterflies fluttering by the tracks (Random pick + per-sprite animation)",
            "Plane" => "Far away, crossing slowly to the right every 1–3 min",
            "Balloon" => "Drifts and bobs slowly in the sky",
            "Pop-up" => "Fades in on screen next to the tracks, then passes by",
            "Shooting star" => "A quick streak across the top that fades out",
            _ => null,
        };

        /// <summary>Timing / movement presets for Occasional layers (sprites are kept).</summary>
        public static void ApplyOccasionalPreset(ParallaxLayerDef l, string preset)
        {
            l.mode = ParallaxLayerMode.Occasional;
            l.autoSpawn = true;
            l.maxActive = 1;
            l.groupMin = l.groupMax = 1;
            l.lifeMin = l.lifeMax = 0f;
            l.fadeIn = 0.2f; l.fadeOut = 0.5f;
            l.bobAmplitude = 0f; l.bobFrequency = 1f;
            l.moveSpeed = 0f; l.moveDirection = ParallaxMoveDirection.Left;
            l.faceMovement = true;
            l.onlyWhenMoving = false;
            l.spawnArea = ParallaxSpawnArea.FromEdge;
            l.drift = 0f;
            l.yJitter = 0f;
            l.formation = ParallaxFormation.Line;
            l.speedJitter = 0f;
            l.climbMin = l.climbMax = 0f;
            switch (preset)
            {
                case "Far birds (V)":
                    l.parallax = 0.02f; l.y = 165f; l.yJitter = 20f; l.intervalMin = 30f; l.intervalMax = 90f;
                    l.groupMin = 5; l.groupMax = 9; l.groupSpacing = 7f; l.formation = ParallaxFormation.V;
                    l.moveSpeed = 24f; l.moveDirection = ParallaxMoveDirection.Random; l.climbMin = -0.5f; l.climbMax = 1.5f;
                    l.bobAmplitude = 1f; l.bobFrequency = 0.6f; l.fadeIn = 0f;
                    if (l.VariantCount > 1) { l.pick = ParallaxPickMode.Animate; l.frameRate = 5f; l.randomPhase = true; }
                    break;
                case "Crows":
                    l.parallax = 0.12f; l.y = 125f; l.yJitter = 25f; l.intervalMin = 40f; l.intervalMax = 100f;
                    l.groupMin = 1; l.groupMax = 3; l.groupSpacing = 26f; l.formation = ParallaxFormation.Cluster;
                    l.moveSpeed = 55f; l.moveDirection = ParallaxMoveDirection.Random; l.speedJitter = 0.15f; l.climbMin = -4f; l.climbMax = 6f;
                    l.bobAmplitude = 2f; l.bobFrequency = 0.9f; l.fadeIn = 0f;
                    if (l.VariantCount > 1) { l.pick = ParallaxPickMode.Animate; l.frameRate = 8f; l.randomPhase = true; }
                    break;
                case "Butterflies":
                    l.parallax = 1f; l.y = 42f; l.yJitter = 16f; l.intervalMin = 8f; l.intervalMax = 20f; l.maxActive = 3;
                    l.groupMin = 1; l.groupMax = 2; l.groupSpacing = 14f; l.formation = ParallaxFormation.Cluster;
                    l.spawnArea = ParallaxSpawnArea.InView; l.lifeMin = 5f; l.lifeMax = 10f; l.fadeIn = 0.6f; l.fadeOut = 0.8f;
                    l.moveSpeed = 16f; l.moveDirection = ParallaxMoveDirection.Random; l.speedJitter = 0.4f; l.climbMin = -3f; l.climbMax = 4f;
                    l.bobAmplitude = 5f; l.bobFrequency = 1.8f;
                    if (l.pick == ParallaxPickMode.Animate) l.pick = ParallaxPickMode.Random;
                    break;
                case "Wildlife":
                    l.parallax = 1f; l.y = 50f; l.intervalMin = 20f; l.intervalMax = 60f; l.onlyWhenMoving = true;
                    l.groupMax = 2; l.groupSpacing = 30f; l.randomFlip = true; l.fadeIn = 0f;
                    if (l.VariantCount > 1 && l.pick == ParallaxPickMode.Animate) l.pick = ParallaxPickMode.NoRepeat;
                    break;
                case "Bird flock":
                    l.parallax = 0.05f; l.y = 150f; l.yJitter = 18f; l.intervalMin = 25f; l.intervalMax = 70f;
                    l.groupMin = 3; l.groupMax = 7; l.groupSpacing = 12f; l.moveSpeed = 45f; l.moveDirection = ParallaxMoveDirection.Random;
                    l.bobAmplitude = 3f; l.bobFrequency = 1.2f; l.fadeIn = 0f;
                    if (l.VariantCount > 1) { l.pick = ParallaxPickMode.Animate; l.frameRate = 8f; l.randomPhase = true; }
                    break;
                case "Plane":
                    l.parallax = 0.01f; l.y = 190f; l.yJitter = 15f; l.intervalMin = 60f; l.intervalMax = 180f;
                    l.moveSpeed = 30f; l.moveDirection = ParallaxMoveDirection.Right; l.fadeIn = 0f;
                    break;
                case "Balloon":
                    l.parallax = 0.02f; l.y = 150f; l.yJitter = 30f; l.intervalMin = 45f; l.intervalMax = 120f;
                    l.moveSpeed = 6f; l.moveDirection = ParallaxMoveDirection.Random; l.bobAmplitude = 4f; l.bobFrequency = 0.25f; l.fadeIn = 0f;
                    break;
                case "Pop-up":
                    l.parallax = 1f; l.y = 50f; l.intervalMin = 10f; l.intervalMax = 30f; l.spawnArea = ParallaxSpawnArea.InView;
                    l.fadeIn = 0.4f; l.randomFlip = true;
                    break;
                case "Shooting star":
                    l.parallax = 0f; l.y = 195f; l.yJitter = 20f; l.intervalMin = 20f; l.intervalMax = 60f; l.spawnArea = ParallaxSpawnArea.InView;
                    l.moveSpeed = 260f; l.moveDirection = ParallaxMoveDirection.Left; l.lifeMin = 0.6f; l.lifeMax = 1.2f; l.fadeIn = 0.05f; l.fadeOut = 0.4f;
                    break;
            }
        }

        private static string FormatSeconds(float s) => s >= 120f ? $"{s / 60f:0.#} min" : $"{s:0.#} s";

        /// <summary>Parallax: number field with ÷/× nudges, a logarithmic slider (wheel = fine), depth presets.</summary>
        private void ParallaxControl(SerializedProperty p, ParallaxLayerDef layer)
        {
            float v = p.floatValue;
            float nv = v;
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(new GUIContent("Parallax", "How fast the layer scrolls compared to the rails. 0 = fixed, 1 = rails, >1 = foreground.\n" +
                                                                  "The slider is logarithmic. [ and ] nudge by 10% (Shift: 50%). Mouse wheel over the slider = 5%."), GUILayout.Width(LabelW));
            float typed = EditorGUILayout.FloatField(v, GUILayout.Width(80f));
            if (!Mathf.Approximately(typed, v)) nv = Mathf.Max(0f, typed);
            if (GUILayout.Button(new GUIContent("÷", "10% slower ([)  ·  Shift: 50%"), EditorStyles.miniButtonLeft, GUILayout.Width(26f)))
                nv = ParallaxDepth.Nudge(v, Event.current.shift ? 1f / 1.5f : 1f / 1.1f);
            if (GUILayout.Button(new GUIContent("×", "10% faster (])  ·  Shift: 50%"), EditorStyles.miniButtonRight, GUILayout.Width(26f)))
                nv = ParallaxDepth.Nudge(v, Event.current.shift ? 1.5f : 1.1f);
            GUILayout.Label($"{ParallaxDepth.Describe(v)}  ·  {groundSpeed * v:0.##} px/s at {groundSpeed:0} px/s", Styles.Hint, GUILayout.Height(18f));
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            // Log slider + tick labels
            Rect row = GUILayoutUtility.GetRect(10f, 20f, GUILayout.ExpandWidth(true));
            Rect sr = new Rect(row.x + LabelW + 2f, row.y + 1f, row.width - LabelW - 4f, 18f);
            float t = ParallaxDepth.ToSlider(v);
            float nt = GUI.HorizontalSlider(sr, t, 0f, 1f);
            if (!Mathf.Approximately(nt, t)) nv = ParallaxDepth.FromSlider(nt);
            Event e = Event.current;
            if (e.type == EventType.ScrollWheel && sr.Contains(e.mousePosition))
            {
                nv = ParallaxDepth.Nudge(v, e.delta.y < 0f ? 1.05f : 1f / 1.05f);
                e.Use();
            }
            Rect ticks = GUILayoutUtility.GetRect(10f, 12f, GUILayout.ExpandWidth(true));
            float span = sr.width - 10f; // slider thumb travel
            foreach ((string label, float tv) in new[] { ("fixed", 0f), (".001", 0.001f), (".01", 0.01f), (".1", 0.1f), ("1", 1f), ("3", 3f) })
            {
                float x = sr.x + 5f + ParallaxDepth.ToSlider(tv) * span;
                EditorGUI.DrawRect(new Rect(x, ticks.y - 2f, 1f, 3f), new Color(1f, 1f, 1f, 0.35f));
                GUI.Label(new Rect(x - 20f, ticks.y, 40f, 12f), label, Styles.TickLabel);
            }
            GUILayout.Space(2f);

            // Depth presets
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(LabelW + 2f);
            float used = LabelW + 2f;
            foreach ((string label, float pv, string hint) in ParallaxDepth.Presets)
            {
                GUIContent c = new GUIContent(label, $"{hint}  (×{ParallaxDepth.Format(pv)})");
                float w = Styles.Chip.CalcSize(c).x + 2f;
                if (used + w > inspectorWidth) { GUILayout.FlexibleSpace(); EditorGUILayout.EndHorizontal(); EditorGUILayout.BeginHorizontal(); GUILayout.Space(LabelW + 2f); used = LabelW + 2f; }
                used += w;
                if (Chip(c, Mathf.Abs(v - pv) < 1e-6f)) nv = pv;
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            if (!Mathf.Approximately(nv, v)) p.floatValue = Mathf.Max(0f, nv);
        }

        /// <summary>Ground layer with this role, or else one named like it (older backgrounds). -1 = none.</summary>
        private int FindGroundLayer(ParallaxGroundRole role)
        {
            for (int i = 0; i < def.layers.Count; i++)
                if (def.layers[i] != null && def.layers[i].isGround && def.layers[i].groundRole == role) return i;
            string name = role.ToString();
            for (int i = 0; i < def.layers.Count; i++)
                if (def.layers[i] != null && def.layers[i].isGround && def.layers[i].groundRole == ParallaxGroundRole.None
                    && def.layers[i].name != null && def.layers[i].name.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0) return i;
            return -1;
        }

        private const string TrackArtFolder = "Assets/_Project/Art/Parallax/Track";

        /// <summary>Quick rails / sleepers / grass / ballast swap: the sprite of each role's Ground layer, sleeper spacing, ready-made looks.</summary>
        private void DrawTrackPanel()
        {
            GUILayout.Space(4f);
            DrawGlobalTrack();
            GUILayout.Space(6f);
            GUILayout.Label("This background's own ground", Styles.SubHeader);
            int rails = FindGroundLayer(ParallaxGroundRole.Rails), ties = FindGroundLayer(ParallaxGroundRole.Sleepers);
            int grassL = FindGroundLayer(ParallaxGroundRole.Grass), ballastL = FindGroundLayer(ParallaxGroundRole.Ballast);
            if (rails < 0 && ties < 0 && grassL < 0 && ballastL < 0)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(LabelW + 2f);
                GUILayout.Label("The rails are the strip's built-in ones. Click Make editable ground to change them here.", Styles.Hint);
                EditorGUILayout.EndHorizontal();
                return;
            }
            TrackSpriteRow("Rails", rails, "Spr_Rail_", new[] { ("Steel", "Spr_Bg_SteelRail"), ("Rusty", "Spr_Rail_Rusty"), ("Dark", "Spr_Rail_Dark") });
            TrackSpriteRow("Sleepers", ties, "Spr_Tie_", new[] { ("Wood", "Spr_Bg_RailTie"), ("Concrete", "Spr_Tie_Concrete"), ("Dark wood", "Spr_Tie_DarkWood") });
            if (ties >= 0)
            {
                ParallaxLayerDef t = def.layers[ties];
                float ng = RangeRow(new GUIContent("Sleeper gap", "Pixels between sleepers (the Sleepers layer's Gap)."), t.gap, 0f, 80f, 1f);
                if (!Mathf.Approximately(ng, t.gap)) EditLayer(ties, "Sleeper gap", l => { l.gap = Mathf.Max(0f, ng); if (l.gapMax > 0f && l.gapMax < l.gap) l.gapMax = l.gap; });
            }
            TrackSpriteRow("Ballast", ballastL, null, null);
            TrackSpriteRow("Grass", grassL, null, null);
            if (rails >= 0)
            {
                ParallaxLayerDef r = def.layers[rails];
                float ny = RangeRow(new GUIContent("Rail height", "y of the rails. The train has its own height: Train height, above."), r.y, 40f, 70f, 1f);
                if (!Mathf.Approximately(ny, r.y)) EditLayer(rails, "Rail height", l => l.y = Mathf.Round(ny));
            }
        }

        [SerializeField] private bool trainWithTrack = true;

        /// <summary>y of the upper edge of the rails under the train here: the global track, this background's own Rails layer or the strip's built-in rail.</summary>
        private float RailsTop()
        {
            TrainLookDef look = SimTrainLook();
            int Empty(Sprite s) => TrainLookPanel.TryMargins(s, out RectOffset m) ? m.top : 0;
            if (look.HasTrack && !def.hideGlobalTrack) return look.TrackTop(Empty(look.track.sprite));
            int rails = FindGroundLayer(ParallaxGroundRole.Rails);
            if (rails < 0 || !def.layers[rails].enabled || def.layers[rails].sprite == null) return RailsY + 12f; // the built-in rail: y 56, 4 high
            ParallaxLayerDef l = def.layers[rails];
            return l.y + (l.sprite.rect.height - Empty(l.sprite)) * l.scale * def.pixelScale;
        }

        /// <summary>The global track (TrainLook asset): one setting for every background. This background can opt out.</summary>
        private void DrawGlobalTrack()
        {
            GUILayout.Label("Track and train — global (the same in every background)", Styles.SubHeader);
            TrainLookDef look = TrainLookPanel.LookAsset(false);
            if (look == null)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(LabelW + 2f);
                if (GUILayout.Button("Create TrainLook asset (holds the global track)", EditorStyles.miniButton)) TrainLookPanel.LookAsset(true);
                EditorGUILayout.EndHorizontal();
                return;
            }
            ParallaxLayerDef t = look.track;
            void EditLook(string undo, System.Action a)
            {
                Undo.RecordObject(look, undo);
                a();
                look.MarkChanged();
                EditorUtility.SetDirty(look);
                Repaint();
            }

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(new GUIContent("Draw track", "Off = no global track anywhere (backgrounds then use their own rails or the strip's built-in ones)."), GUILayout.Width(LabelW));
            bool on = EditorGUILayout.Toggle(look.trackEnabled, GUILayout.Width(18f));
            if (on != look.trackEnabled) EditLook("Global track on/off", () => look.trackEnabled = on);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(new GUIContent("Select asset", "TrainLook asset: the global track, pixel scale and vibration."), EditorStyles.miniButton, GUILayout.Width(80f)))
            { Selection.activeObject = look; EditorGUIUtility.PingObject(look); }
            EditorGUILayout.EndHorizontal();

            using (new EditorGUI.DisabledScope(!look.trackEnabled))
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label(new GUIContent("Track sprite", "One wide sprite with the rails and sleepers that repeats. Drop a PNG / sprite here."), GUILayout.Width(LabelW));
                Sprite ns = (Sprite)EditorGUILayout.ObjectField(t.sprite, typeof(Sprite), false, GUILayout.Height(18f));
                if (ns != t.sprite) EditLook("Global track sprite", () => t.sprite = ns);
                EditorGUILayout.EndHorizontal();
                float ny = RangeRow(new GUIContent("Track height", "y of the track sprite's bottom edge in the strip."), t.y, 30f, 70f, 1f);
                if (!Mathf.Approximately(ny, t.y))
                    EditLook("Global track height", () =>
                    {
                        float by = Mathf.Round(ny) - t.y;
                        t.y += by;
                        if (trainWithTrack) look.trainHeight += by;
                    });
                float nsc = RangeRow(new GUIContent("Track scale", "1 = the sprite's own pixels."), t.scale, 0.25f, 4f, 0.25f);
                if (!Mathf.Approximately(nsc, t.scale)) EditLook("Global track scale", () => t.scale = Mathf.Max(0.05f, nsc));
                if (t.sprite != null)
                {
                    EditorGUILayout.BeginHorizontal();
                    GUILayout.Space(LabelW + 2f);
                    GUILayout.Label($"{t.sprite.rect.width:0} × {t.sprite.rect.height:0} px · {AssetDatabase.GetAssetPath(t.sprite)}", Styles.Hint);
                    EditorGUILayout.EndHorizontal();
                }
            }

            // The train stands on the track, so its height is global too.
            float nh = RangeRow(new GUIContent("Train height", "Where the wheels stand: y of the train's lowest pixels in the strip, for every train and every background. " +
                "The game and the scene follow. Moving TrainVisual up or down in the scene changes it too."), look.trainHeight, 30f, 100f, 1f);
            if (!Mathf.Approximately(nh, look.trainHeight)) EditLook("Train height", () => look.trainHeight = nh);
            float onRails = RailsTop() - 1f, off = look.trainHeight - onRails;
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(LabelW + 2f);
            using (new EditorGUI.DisabledScope(Mathf.Abs(off) < 0.01f))
                if (GUILayout.Button(new GUIContent("On the rails", $"Puts the wheels on the upper edge of the rails (y {onRails:0.#}: they overlap it by one pixel)."), EditorStyles.miniButton, GUILayout.Width(84f)))
                    EditLook("Train on the rails", () => look.trainHeight = onRails);
            trainWithTrack = EditorGUILayout.ToggleLeft(new GUIContent("Moves with the track", "Track height takes the train along. Off: the two move on their own."), trainWithTrack, GUILayout.Width(148f));
            GUILayout.Label(Mathf.Abs(off) < 0.01f ? "Wheels on the rails." : off < 0f ? $"{-off:0.#} px too low for these rails." : $"{off:0.#} px above the rails.", Styles.Hint);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(new GUIContent("Hide here", "Don't draw the global track in this background only."), GUILayout.Width(LabelW));
            bool hide = EditorGUILayout.Toggle(def.hideGlobalTrack, GUILayout.Width(18f));
            if (hide != def.hideGlobalTrack)
            {
                Undo.RecordObject(def, "Hide global track");
                def.hideGlobalTrack = hide;
                Changed();
            }
            GUILayout.Label("this background only", Styles.Hint);
            EditorGUILayout.EndHorizontal();
        }

        private void TrackSpriteRow(string label, int layerIndex, string prefix, (string label, string sprite)[] looks)
        {
            if (layerIndex < 0) return;
            ParallaxLayerDef l = def.layers[layerIndex];
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent(label, "Select the " + l.name + " layer"), EditorStyles.label, GUILayout.Width(LabelW))) SelectLayer(layerIndex);
            Sprite ns = (Sprite)EditorGUILayout.ObjectField(l.sprite, typeof(Sprite), false, GUILayout.Height(18f));
            if (ns != l.sprite) EditLayer(layerIndex, label + " sprite", x => x.sprite = ns);
            EditorGUILayout.EndHorizontal();
            if (looks == null) return;
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(LabelW + 2f);
            foreach ((string lookLabel, string spriteName) in looks)
            {
                Sprite s = FindSprite(spriteName);
                using (new EditorGUI.DisabledScope(s == null))
                    if (Chip(lookLabel, s != null && l.sprite == s, s == null ? "Missing: run TrainIdle ▸ Art ▸ Wildlife ▸ Create Wildlife Content" : spriteName))
                        EditLayer(layerIndex, label + " look", x => x.sprite = s);
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        private void DrawBackgroundSection()
        {
            foldBackground = Section("Background", foldBackground, def.DisplayName);
            if (!foldBackground) return;
            SerializedProperty dn = so.FindProperty("displayName");
            if (dn != null) EditorGUILayout.PropertyField(dn, new GUIContent("Name"));
            SerializedProperty ps = so.FindProperty("pixelScale");
            SetFloat(ps, Mathf.Max(0.1f, RangeRow(new GUIContent("Pixel scale", "Canvas pixels per source pixel for every layer (1 = native size in the 230 px strip)."), ps.floatValue, 0.5f, 4f, 0.25f)));
            EditorGUILayout.PropertyField(so.FindProperty("backgroundColor"), new GUIContent("Fill colour", "Drawn behind every layer. Alpha 0 = transparent: the desktop shows through."));
            EditorGUILayout.PropertyField(so.FindProperty("snapToPixels"), new GUIContent("Snap to pixels", "Off (default): layers glide smoothly. On: they move in whole pixels (steppy retro look)."));

            // Ground
            GUILayout.Space(4f);
            SerializedProperty cg = so.FindProperty("customGround");
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(new GUIContent("Ground", "The grass, ballast, sleepers and rails under the train."), GUILayout.Width(LabelW));
            bool ncg = GUILayout.Toggle(cg.boolValue, new GUIContent(cg.boolValue ? "Own ground (Ground layers)" : "Strip's built-in ground",
                "On: this background draws the ground with its Ground layers and the strip hides its built-in grass, ballast, sleepers and rails. Off: the built-in ground shows (Ground layers draw on top of it)."),
                EditorStyles.miniButton);
            if (ncg != cg.boolValue) cg.boolValue = ncg;
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(LabelW + 2f);
            int groundCount = def.layers.Count(l => l != null && l.isGround && !l.inFrontOfTrain);
            if (GUILayout.Button(new GUIContent(groundCount == 0 ? "Make editable ground" : "Add the built-in ground again",
                    "Adds Grass, Ballast, Sleepers and Rails as Ground layers (copies of the strip's built-in ground) and turns on Own ground. Then change their sprites, animate them, add flowers…"),
                    EditorStyles.miniButtonLeft))
                MakeEditableGround();
            if (GUILayout.Button(new GUIContent("+ Ground layer", "An empty Ground layer (moves with the rails)."), EditorStyles.miniButtonRight, GUILayout.Width(100f)))
                AddLayer(new ParallaxLayerDef { name = "Ground", isGround = true, parallax = 1f, y = GroundY });
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(LabelW + 2f);
            GUILayout.Label(groundCount == 0 ? "No Ground layers yet." : $"{groundCount} Ground layer(s){(cg.boolValue ? "" : " on top of the built-in ground")}.", Styles.Hint);
            EditorGUILayout.EndHorizontal();
            SerializedProperty gd = so.FindProperty("groundDrop");
            float ngd = RangeRow(new GUIContent("Lower ground",
                "Pushes the whole scene (ground, track, train, scenery) down so less ground and more sky and scenery shows. " +
                "The strip's bottom crops the ground and the sky stretches to fill the top. The yellow 'Game view' box shows what the game will show."),
                gd.floatValue, 0f, 100f, 1f);
            if (!Mathf.Approximately(ngd, gd.floatValue)) SetFloat(gd, Mathf.Max(0f, Mathf.Round(ngd)));
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(LabelW + 2f);
            float railsTop = RailsTop();
            GUILayout.Label(gd.floatValue <= 0f ? "0 = ground at the strip's bottom (default)."
                : gd.floatValue > railsTop ? $"Lowered {gd.floatValue:0} px: the rails (up to y {railsTop:0}) are cut off in game."
                : $"Lowered {gd.floatValue:0} px: {gd.floatValue:0} px of ground cropped, {gd.floatValue:0} px more sky.", Styles.Hint);
            EditorGUILayout.EndHorizontal();
            DrawTrackPanel();

            if (usedInGame == null) usedInGame = FindUsage();
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Used in game", GUILayout.Width(LabelW));
            GUILayout.Label(usedInGame, Styles.Hint);
            EditorGUILayout.EndHorizontal();

            int errors = problems.Count(p => p.Level == ParallaxProblemLevel.Error);
            int warnings = problems.Count(p => p.Level == ParallaxProblemLevel.Warning);
            int infos = problems.Count - errors - warnings;
            GUILayout.Space(4f);
            if (problems.Count == 0) GUILayout.Label("No problems found.", Styles.Hint);
            else
            {
                GUILayout.Label($"Checks: {errors} error(s), {warnings} warning(s), {infos} note(s)", Styles.Hint);
                foreach (ParallaxProblem p in problems)
                {
                    EditorGUILayout.BeginHorizontal();
                    GUILayout.Label(ProblemIcon(p.Level, null), GUILayout.Width(18f), GUILayout.Height(18f));
                    string who = p.Layer >= 0 && p.Layer < def.layers.Count ? def.layers[p.Layer].name + ": " : "";
                    if (GUILayout.Button(who + p.Message, Styles.LinkLabel) && p.Layer >= 0) SelectLayer(p.Layer);
                    EditorGUILayout.EndHorizontal();
                }
            }
            GUILayout.Space(6f);
        }

        private void DrawShortcutsSection()
        {
            foldShortcuts = Section("Shortcuts & tips", foldShortcuts, null);
            if (!foldShortcuts) return;
            GUILayout.Label(
                "Space  play / pause          .  step          Home  restart\n" +
                "↑ ↓  select layer            PgUp / PgDn  move layer back / forward\n" +
                "[ ]  parallax −/+ 10%  (Shift: 50%)\n" +
                "H  enable / disable          S  solo          F  in front of train          T  town\n" +
                "G  guides          O  outlines          Ctrl/Cmd+D  duplicate          Del  delete\n" +
                "+ / −  zoom          0  fit          middle mouse  pan          Ctrl/Cmd + wheel  zoom at the cursor\n\n" +
                "Preview: click a sprite to select it, drag to move it (Shift = vertical only, Alt = sideways only),\n" +
                "right-click for the layer menu, mouse wheel to scrub, Shift + wheel for train speed.\n" +
                "Sprites: drop several sprites on a layer's Sprites section, set their chances, or Animate them as frames.\n" +
                "Occasional layers: press \"Appear now\" to test without waiting.\n" +
                "Depth map: drag a dot sideways to change that layer's parallax.\n" +
                "Everything is undo-able (Ctrl/Cmd+Z). In Play mode, edits show in the running game.", Styles.Mono);
        }

        // ================================================================== Status bar

        private void DrawStatusBar(Rect r)
        {
            EditorGUI.DrawRect(r, Styles.SectionBg);
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, 1f), Styles.Border);
            GUILayout.BeginArea(new Rect(r.x + 8f, r.y + 2f, r.width - 16f, r.height - 2f));
            EditorGUILayout.BeginHorizontal();
            int enabled = def.layers.Count(l => l != null && l.enabled);
            int fronts = def.layers.Count(l => l != null && l.enabled && l.inFrontOfTrain);
            GUILayout.Label($"{def.layers.Count} layers  ·  {enabled} on  ·  {fronts} in front  ·  {drawnSprites:0} sprites drawn  ·  draw {guiMs:0.0} ms  ·  zoom {previewK:0.##}×  ·  scroll {scroll:0} px  ·  t {simTime:0.0} s", Styles.Status);
            GUILayout.FlexibleSpace();
            int errors = problems.Count(p => p.Level == ParallaxProblemLevel.Error);
            int warnings = problems.Count(p => p.Level == ParallaxProblemLevel.Warning);
            if (errors + warnings > 0)
            {
                ParallaxProblem first = problems.FirstOrDefault(p => p.Level != ParallaxProblemLevel.Info);
                if (GUILayout.Button(new GUIContent($"{errors + warnings} issue(s)", ProblemIconTex(errors > 0 ? ParallaxProblemLevel.Error : ParallaxProblemLevel.Warning), "Select the first layer with an issue"), Styles.Status))
                {
                    if (first.Layer >= 0) SelectLayer(first.Layer);
                    foldBackground = true;
                }
            }
            else GUILayout.Label("No issues", Styles.Status);
            GUILayout.Space(10f);
            GUILayout.Label(EditorUtility.IsDirty(def) ? "Unsaved changes" : "Saved", Styles.Status);
            EditorGUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        // ================================================================== Shortcuts

        private void HandleShortcuts()
        {
            Event e = Event.current;
            if (def == null) return;

            if (e.type == EventType.ValidateCommand && (e.commandName == "Duplicate" || e.commandName == "SoftDelete" || e.commandName == "Delete") && HasSelection && !EditorGUIUtility.editingTextField)
            { e.Use(); return; }
            if (e.type == EventType.ExecuteCommand && HasSelection && !EditorGUIUtility.editingTextField)
            {
                if (e.commandName == "Duplicate") { DuplicateLayer(selected); e.Use(); return; }
                if (e.commandName == "SoftDelete" || e.commandName == "Delete") { RemoveLayer(selected); e.Use(); return; }
            }

            if (e.type != EventType.KeyDown || EditorGUIUtility.editingTextField) return;
            bool used = true;
            switch (e.keyCode)
            {
                case KeyCode.Space: playing = !playing; break;
                case KeyCode.Home: Restart(); break;
                case KeyCode.Equals:
                case KeyCode.KeypadPlus: ZoomBy(1, null); break;
                case KeyCode.Minus:
                case KeyCode.KeypadMinus: ZoomBy(-1, null); break;
                case KeyCode.Alpha0:
                case KeyCode.Keypad0: zoom = 0f; break;
                case KeyCode.Period: playing = false; Step(1f / 30f); break;
                case KeyCode.Comma: playing = false; Step(-1f / 30f); break;
                case KeyCode.G when !EditorGUI.actionKey: showGuides = !showGuides; break;
                case KeyCode.O when !EditorGUI.actionKey: showOutlines = !showOutlines; break;
                case KeyCode.UpArrow: if (def.layers.Count > 0) SelectLayer(Mathf.Max(0, selected - 1)); break;
                case KeyCode.DownArrow: if (def.layers.Count > 0) SelectLayer(Mathf.Min(def.layers.Count - 1, selected + 1)); break;
                case KeyCode.PageUp when HasSelection: MoveLayer(selected, -1); break;
                case KeyCode.PageDown when HasSelection: MoveLayer(selected, 1); break;
                case KeyCode.S when HasSelection && !EditorGUI.actionKey: solo = solo == selected ? -1 : selected; break;
                case KeyCode.H when HasSelection && !EditorGUI.actionKey: EditLayer(selected, "Toggle layer", l => l.enabled = !l.enabled); break;
                case KeyCode.T when HasSelection && !EditorGUI.actionKey: EditLayer(selected, "Toggle town", l => l.SetTown(!l.OnlyInTowns)); break;
                case KeyCode.F when HasSelection && !EditorGUI.actionKey: EditLayer(selected, "Toggle front", l => l.inFrontOfTrain = !l.inFrontOfTrain); break;
                case KeyCode.LeftBracket when HasSelection:
                    EditLayer(selected, "Parallax", l => l.parallax = ParallaxDepth.Nudge(l.parallax, e.shift ? 1f / 1.5f : 1f / 1.1f)); break;
                case KeyCode.RightBracket when HasSelection:
                    EditLayer(selected, "Parallax", l => l.parallax = ParallaxDepth.Nudge(l.parallax, e.shift ? 1.5f : 1.1f)); break;
                default: used = false; break;
            }
            if (used) { e.Use(); Repaint(); }
        }

        private void Restart()
        {
            scroll = 0f;
            simTime = 0f;
            sim.Reset();
            Repaint();
        }

        private void Step(float seconds)
        {
            scroll += groundSpeed * seconds;
            simTime += seconds;
            if (def != null) sim.Advance(def, scroll, simTime, ViewW, ViewH);
            Repaint();
        }

        // ================================================================== Layer edits

        private void SelectLayer(int index)
        {
            selected = index;
            if (list != null) list.index = index;
            GUI.FocusControl(null);
            Repaint();
        }

        private void EditLayer(int index, string undo, System.Action<ParallaxLayerDef> edit)
        {
            if (index < 0 || index >= def.layers.Count) return;
            Undo.RecordObject(def, undo);
            edit(def.layers[index]);
            Changed();
        }

        private void AddLayerMenu()
        {
            GenericMenu m = new GenericMenu();
            m.AddItem(new GUIContent("Sprites from a PNG…"), false, AddSpritesFromPicker);
            foreach (BuildingKitDef kit in BuildingContent.Kits())
            {
                BuildingKitDef k = kit;
                m.AddItem(new GUIContent("Houses (building kit)/" + k.name), false, () => AddLayer(BuildingContent.HouseLayer(k)));
            }
            m.AddItem(new GUIContent("Houses (building kit)/Building Maker…"), false, () => BuildingMakerWindow.Open(null));
            m.AddSeparator("");
            m.AddItem(new GUIContent("Empty/Sky (stretch)"), false, () => AddLayer(new ParallaxLayerDef { name = "Sky", mode = ParallaxLayerMode.Stretch, parallax = 0f, y = 0f }));
            m.AddItem(new GUIContent("Empty/Clouds (scatter, drifting)"), false, () => AddLayer(new ParallaxLayerDef { name = "Clouds", mode = ParallaxLayerMode.Scatter, parallax = 0.002f, drift = 4f, y = 150f, gap = 60f, gapMax = 260f }));
            m.AddItem(new GUIContent("Empty/Mountains (far tile)"), false, () => AddLayer(new ParallaxLayerDef { name = "Mountains", parallax = 0.008f, y = 60f }));
            m.AddItem(new GUIContent("Empty/Forest (mid tile)"), false, () => AddLayer(new ParallaxLayerDef { name = "Forest", parallax = 0.1f, y = 50f }));
            m.AddItem(new GUIContent("Empty/Poles (scatter on the rails)"), false, () => AddLayer(new ParallaxLayerDef { name = "Poles", mode = ParallaxLayerMode.Scatter, parallax = 0.9f, y = 58f, gap = 180f, gapMax = 220f }));
            m.AddItem(new GUIContent("Empty/Row (start, middle, end: electric poles, fences)"), false, () => AddLayer(new ParallaxLayerDef { name = "Row", mode = ParallaxLayerMode.Row, parallax = 0.25f, y = GroundY, gap = 700f, gapMax = 3000f, townRange = 2300f }));
            m.AddItem(new GUIContent("Empty/Foreground (in front of train)"), false, () => AddLayer(new ParallaxLayerDef { name = "Foreground", parallax = 1.4f, y = 0f, gap = 400f, inFrontOfTrain = true }));
            m.AddItem(new GUIContent("Ground/Make editable ground (grass, ballast, sleepers, rails)"), false, MakeEditableGround);
            m.AddItem(new GUIContent("Ground/Ground tile (grass, dirt, snow)"), false, () => AddLayer(new ParallaxLayerDef { name = "Ground", isGround = true, parallax = 1f, y = GroundY }));
            m.AddItem(new GUIContent("Ground/Trackside bits (scatter: flowers, stones)"), false, () => AddLayer(new ParallaxLayerDef { name = "Trackside", isGround = true, mode = ParallaxLayerMode.Scatter, parallax = 1f, y = 44f, gap = 20f, gapMax = 140f, randomFlip = true }));
            m.AddItem(new GUIContent("Ground/Rails (tile)"), false, () => AddLayer(new ParallaxLayerDef { name = "Rails", isGround = true, parallax = 1f, y = 57f }));
            m.AddItem(new GUIContent("Animated/Animated tile layer (water, waving grass)"), false, () => AddLayer(new ParallaxLayerDef { name = "Animated tile", parallax = 0.3f, y = GroundY, pick = ParallaxPickMode.Animate, frameRate = 6f }));
            m.AddItem(new GUIContent("Animated/Animated props (scatter: windmills, flags, fires)"), false, () => AddLayer(new ParallaxLayerDef { name = "Animated props", mode = ParallaxLayerMode.Scatter, parallax = 0.5f, y = 52f, gap = 120f, gapMax = 420f }));
            m.AddItem(new GUIContent("Animated/Animated ground (flowing stream by the track)"), false, () => AddLayer(new ParallaxLayerDef { name = "Animated ground", isGround = true, parallax = 1f, y = GroundY, pick = ParallaxPickMode.Animate, frameRate = 6f }));
            m.AddItem(new GUIContent("Wildlife/Far birds in a V (sky)"), false, () => AddWildlifeLayer("Far birds"));
            m.AddItem(new GUIContent("Wildlife/Crows (middle distance)"), false, () => AddWildlifeLayer("Crows"));
            m.AddItem(new GUIContent("Wildlife/Butterflies (by the tracks)"), false, () => AddWildlifeLayer("Butterflies"));
            m.AddItem(new GUIContent("Wildlife/Butterflies (in front of the train)"), false, () => AddWildlifeLayer("Front butterflies"));
            m.AddSeparator("Wildlife/");
            m.AddItem(new GUIContent("Wildlife/Station birds… (Wildlife Editor)"), false, () => EditorApplication.ExecuteMenuItem("TrainIdle/Art/Wildlife Editor"));
            foreach (string preset in OccasionalPresets)
            {
                string p = preset;
                m.AddItem(new GUIContent("Occasional (random times)/" + p), false, () =>
                {
                    ParallaxLayerDef l = new ParallaxLayerDef { name = p };
                    ApplyOccasionalPreset(l, p);
                    if (HasSelection && def.layers[selected].sprite != null && def.layers[selected].mode != ParallaxLayerMode.Stretch)
                    {
                        // Start from the selected layer's sprites so there's something to see.
                        l.sprite = def.layers[selected].sprite;
                        l.variants = new List<Sprite>(def.layers[selected].variants ?? new List<Sprite>());
                    }
                    AddLayer(l);
                });
            }
            m.ShowAsContext();
        }

        /// <summary>Adds a ready-made wildlife layer with its sprites (made by Create Wildlife Content if missing).</summary>
        private void AddWildlifeLayer(string kind)
        {
            ParallaxLayerDef l = WildlifeContent.MakeAmbientLayer(kind);
            if (l == null) { ShowNotification(new GUIContent("Couldn't find the wildlife sprites.")); return; }
            AddLayer(l);
        }

        private void AddLayer(ParallaxLayerDef layer)
        {
            Undo.RecordObject(def, "Add parallax layer");
            // Insert at its depth: after the last layer of the same group that's slower or equal.
            int at = def.layers.Count;
            if (layer.isGround && !layer.inFrontOfTrain)
            {
                // Ground goes after the scenery and after the other ground layers, before the front layers.
                at = 0;
                for (int i = 0; i < def.layers.Count; i++)
                    if (def.layers[i] != null && !def.layers[i].inFrontOfTrain) at = i + 1;
            }
            else if (!layer.inFrontOfTrain)
            {
                at = 0;
                for (int i = 0; i < def.layers.Count; i++)
                {
                    ParallaxLayerDef l = def.layers[i];
                    if (l == null || l.inFrontOfTrain || l.isGround) break;
                    if (layer.mode == ParallaxLayerMode.Stretch ? l.mode == ParallaxLayerMode.Stretch : (l.mode == ParallaxLayerMode.Stretch || l.parallax <= layer.parallax)) at = i + 1;
                }
            }
            def.layers.Insert(at, layer);
            Changed();
            SelectLayer(at);
        }

        private void RemoveLayer(int index)
        {
            if (index < 0 || index >= def.layers.Count) return;
            Undo.RecordObject(def, "Remove parallax layer");
            def.layers.RemoveAt(index);
            Changed();
            selected = Mathf.Min(index, def.layers.Count - 1);
            solo = -1;
        }

        private void DuplicateLayer(int index)
        {
            if (index < 0 || index >= def.layers.Count) return;
            Undo.RecordObject(def, "Duplicate parallax layer");
            ParallaxLayerDef src = def.layers[index];
            ParallaxLayerDef copy = JsonUtility.FromJson<ParallaxLayerDef>(JsonUtility.ToJson(src));
            copy.sprite = src.sprite;
            copy.variants = new List<Sprite>(src.variants ?? new List<Sprite>());
            copy.buildings = src.buildings;
            copy.name += " copy";
            copy.startOffset += 137f;
            def.layers.Insert(index + 1, copy);
            Changed();
            SelectLayer(index + 1);
        }

        private void MoveLayer(int index, int delta)
        {
            int to = index + delta;
            if (index < 0 || index >= def.layers.Count || to < 0 || to >= def.layers.Count) return;
            Undo.RecordObject(def, "Move parallax layer");
            ParallaxLayerDef l = def.layers[index];
            def.layers.RemoveAt(index);
            def.layers.Insert(to, l);
            if (solo == index) solo = to;
            Changed();
            SelectLayer(to);
        }

        private void SortByDepth()
        {
            ParallaxLayerDef current = HasSelection ? def.layers[selected] : null;
            Undo.RecordObject(def, "Sort layers by depth");
            if (!ParallaxValidation.SortByDepth(def)) { ShowNotification(new GUIContent("Already in depth order.")); return; }
            solo = -1;
            Changed();
            if (current != null) SelectLayer(def.layers.IndexOf(current));
            ShowNotification(new GUIContent("Layers sorted: far → near."));
        }

        private void AddSpritesFromPicker()
        {
            string path = EditorUtility.OpenFilePanel("Add a sprite PNG (inside the project)", ParallaxContent.ParallaxArtDir, "png");
            if (string.IsNullOrEmpty(path)) return;
            string rel = ToProjectPath(path);
            if (rel == null) { ShowNotification(new GUIContent("Pick a PNG inside the project's Assets folder.")); return; }
            AddLayersFromPaths(new[] { rel });
        }

        private void AddLayersFromPaths(IEnumerable<string> paths)
        {
            foreach (string p in paths)
            {
                List<Sprite> sprites = ParallaxContent.LoadSprites(p);
                if (sprites.Count == 0) continue;
                AddLayer(new ParallaxLayerDef
                {
                    name = ObjectNames.NicifyVariableName(Path.GetFileNameWithoutExtension(p)),
                    sprite = sprites[0],
                    variants = sprites.Skip(1).ToList(),
                    mode = sprites.Count > 1 ? ParallaxLayerMode.Scatter : ParallaxLayerMode.Tile,
                    gap = sprites.Count > 1 ? 40f : 0f,
                    parallax = 0.1f,
                });
            }
        }

        private void HandleDragAndDrop(Rect area)
        {
            Event e = Event.current;
            if (e.type != EventType.DragUpdated && e.type != EventType.DragPerform) return;
            if (!area.Contains(e.mousePosition)) return;
            List<string> paths = new List<string>();
            foreach (Object o in DragAndDrop.objectReferences)
            {
                string p = AssetDatabase.GetAssetPath(o);
                if ((o is Sprite || o is Texture2D) && !paths.Contains(p)) paths.Add(p);
            }
            if (paths.Count == 0) return;
            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (e.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                if (def == null) CreateEmpty();
                if (def != null) AddLayersFromPaths(paths);
            }
            e.Use();
        }

        private void Changed()
        {
            def.MarkChanged();
            EditorUtility.SetDirty(def);
            so?.Update();
            ClampSelection();
            Repaint();
        }

        private void RefreshProblems()
        {
            if (problemsDef == def && problemsVersion == def.Version) return;
            problemsDef = def;
            problemsVersion = def.Version;
            ParallaxValidation.FindProblems(def, problems);
        }

        private ParallaxProblemLevel? WorstProblem(int layer)
        {
            ParallaxProblemLevel? worst = null;
            foreach (ParallaxProblem p in problems)
                if (p.Layer == layer && p.Level != ParallaxProblemLevel.Info && (!worst.HasValue || p.Level > worst.Value)) worst = p.Level;
            return worst;
        }

        private string FirstProblem(int layer)
        {
            foreach (ParallaxProblem p in problems) if (p.Layer == layer && p.Level != ParallaxProblemLevel.Info) return p.Message;
            return null;
        }

        // ================================================================== Create / export

        private void CreateEmpty()
        {
            ParallaxContent.EnsureFolder(ParallaxContent.ParallaxDataDir);
            string path = EditorUtility.SaveFilePanelInProject("New parallax background", "Parallax_New", "asset", "", ParallaxContent.ParallaxDataDir);
            if (string.IsNullOrEmpty(path)) return;
            ParallaxBackgroundDef d = CreateInstance<ParallaxBackgroundDef>();
            AssetDatabase.CreateAsset(d, path);
            SerializedObject s = new SerializedObject(d);
            s.FindProperty("id").stringValue = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            s.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            ProjectTools.RebuildDatabase();
            SetDef(d);
        }

        private void CreateFromFolder()
        {
            string folder = EditorUtility.OpenFolderPanel("Folder with layer PNGs (inside the project)", ParallaxContent.ParallaxArtDir, "");
            if (string.IsNullOrEmpty(folder)) return;
            string rel = ToProjectPath(folder);
            if (rel == null) { ShowNotification(new GUIContent("Pick a folder inside the project's Assets folder.")); return; }
            ParallaxContent.EnsureFolder(ParallaxContent.ParallaxDataDir);
            string asset = AssetDatabase.GenerateUniqueAssetPath($"{ParallaxContent.ParallaxDataDir}/Parallax_{Path.GetFileName(rel)}.asset");
            ParallaxBackgroundDef d = ParallaxContent.CreateFromFolder(rel, asset);
            if (d == null) ShowNotification(new GUIContent("No PNGs in that folder."));
            else SetDef(d);
        }

        private void CreateExample()
        {
            ParallaxBackgroundDef d = ParallaxContent.EnsureAutumnForest(overwrite: false);
            if (d != null) SetDef(d);
        }

        private void DuplicateDef()
        {
            string src = AssetDatabase.GetAssetPath(def);
            string dst = AssetDatabase.GenerateUniqueAssetPath(src.Replace(".asset", "_Copy.asset"));
            AssetDatabase.CopyAsset(src, dst);
            ParallaxBackgroundDef d = AssetDatabase.LoadAssetAtPath<ParallaxBackgroundDef>(dst);
            SerializedObject s = new SerializedObject(d);
            s.FindProperty("id").stringValue = Path.GetFileNameWithoutExtension(dst).ToLowerInvariant();
            s.ApplyModifiedPropertiesWithoutUndo();
            ProjectTools.RebuildDatabase();
            SetDef(d);
        }

        private void ExportPng(int scale)
        {
            string dir = EditorPrefs.GetString("TrainIdle.ParallaxExportDir", Path.GetFullPath(Application.dataPath + "/.."));
            string path = EditorUtility.SaveFilePanel("Export preview PNG", dir, $"{def.name}_{scale}x.png", "png");
            if (string.IsNullOrEmpty(path)) return;
            EditorPrefs.SetString("TrainIdle.ParallaxExportDir", Path.GetDirectoryName(path));
            ExportPngTo(path, scale);
            ShowNotification(new GUIContent($"Saved {Path.GetFileName(path)}"));
            if (ToProjectPath(path) != null) AssetDatabase.Refresh();
        }

        /// <summary>Renders the current frame (same as the preview, without overlays) to a PNG file.</summary>
        public void ExportPngTo(string path, int scale)
        {
            Texture2D tex = RenderFrame(scale);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            DestroyImmediate(tex);
        }

        /// <summary>Renders the current frame to a new texture (strip size × scale). Caller destroys it.</summary>
        public Texture2D RenderFrame(int scale)
        {
            scale = Mathf.Clamp(scale, 1, 8);
            int w = (int)ViewW * scale, h = (int)ViewH * scale;
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(true, true, new Color(0f, 0f, 0f, 0f));
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, w, h, 0f);
            DrawScene(new TextureCanvas { Scale = scale, Shift = Drop });
            GL.PopMatrix();
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            return tex;
        }

        /// <summary>Test hooks: set the simulated position/time and whether the clock runs.</summary>
        public void SetSimulation(float scrollPx, float timeSeconds, bool play)
        {
            scroll = scrollPx;
            simTime = timeSeconds;
            playing = play;
            Repaint();
        }

        public ParallaxBackgroundDef Background => def;
        public int SelectedLayer { get => selected; set => SelectLayer(value); }

        private string FindUsage()
        {
            List<string> uses = new List<string>();
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ParallaxContent.StripPrefabPath);
            ParallaxBackgroundView view = prefab != null ? prefab.GetComponentInChildren<ParallaxBackgroundView>(true) : null;
            if (view != null && view.Background == def) uses.Add("default strip background");
            foreach (string guid in AssetDatabase.FindAssets("t:RegionDef"))
            {
                RegionDef region = AssetDatabase.LoadAssetAtPath<RegionDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (region != null && region.ParallaxBackground == def) uses.Add($"region {region.DisplayName}");
            }
            return uses.Count > 0 ? string.Join(", ", uses) : "not used yet (press \"Use in game\" or set it on a RegionDef)";
        }

        // ================================================================== Small GUI helpers

        private bool Section(string title, bool open, string right)
        {
            Rect r = GUILayoutUtility.GetRect(10f, 24f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(r, Styles.SectionBg);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - 1f, r.width, 1f), Styles.Border);
            bool o = EditorGUI.Foldout(new Rect(r.x + 6f, r.y + 4f, r.width - 180f, 16f), open, title, true, Styles.SectionFoldout);
            if (!string.IsNullOrEmpty(right)) GUI.Label(new Rect(r.xMax - 220f, r.y + 4f, 214f, 16f), right, Styles.HintRight);
            GUILayout.Space(4f);
            return o;
        }

        private static bool Chip(string text, bool on, string tip = null) => Chip(new GUIContent(text, tip), on);

        private static bool Chip(GUIContent c, bool on)
        {
            Color bg = GUI.backgroundColor;
            if (on) GUI.backgroundColor = Styles.Accent;
            bool clicked = GUILayout.Button(c, on ? Styles.ChipOn : Styles.Chip, GUILayout.ExpandWidth(false));
            GUI.backgroundColor = bg;
            return clicked;
        }

        private static bool ToggleChip(string text, bool on, string tip)
        {
            Color bg = GUI.backgroundColor;
            if (on) GUI.backgroundColor = Styles.Accent;
            bool v = GUILayout.Toggle(on, new GUIContent(text, tip), Styles.Chip, GUILayout.ExpandWidth(false));
            GUI.backgroundColor = bg;
            return v;
        }

        private void ChipRow((string label, float value)[] items, float current, System.Action<float> set, string tipFormat)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(LabelW + 2f);
            foreach ((string label, float value) in items)
                if (Chip(label, Mathf.Abs(current - value) < 0.001f, string.Format(tipFormat, value))) set(value);
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        /// <summary>Label + slider + unclamped number field. Slider moves snap to <paramref name="step"/>.</summary>
        private static float RangeRow(GUIContent label, float value, float min, float max, float step)
        {
            EditorGUILayout.BeginHorizontal();
            float v = RangeRowInline(label, value, min, max, step);
            EditorGUILayout.EndHorizontal();
            return v;
        }

        private static float RangeRowInline(GUIContent label, float value, float min, float max, float step)
        {
            EditorGUILayout.LabelField(label, GUILayout.Width(LabelW));
            Rect sr = GUILayoutUtility.GetRect(40f, 18f, GUILayout.ExpandWidth(true));
            float clamped = Mathf.Clamp(value, min, max);
            float nv = GUI.HorizontalSlider(new Rect(sr.x, sr.y + 1f, sr.width, sr.height), clamped, min, max);
            if (!Mathf.Approximately(nv, clamped)) value = step > 0f ? Mathf.Round(nv / step) * step : nv;
            return EditorGUILayout.FloatField(value, GUILayout.Width(56f));
        }

        /// <summary>Label + min field + min-max slider + max field, for a float or int pair. Slider moves snap to <paramref name="step"/>.</summary>
        private static void MinMaxRow(GUIContent label, SerializedProperty loP, SerializedProperty hiP, float min, float max, float step)
        {
            bool isInt = loP.propertyType == SerializedPropertyType.Integer;
            float lo = isInt ? loP.intValue : loP.floatValue;
            float hi = isInt ? hiP.intValue : hiP.floatValue;
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(label, GUILayout.Width(LabelW));
            float nlo = EditorGUILayout.FloatField(lo, GUILayout.Width(46f));
            float sLo = Mathf.Clamp(lo, min, max), sHi = Mathf.Clamp(hi, min, max);
            float oLo = sLo, oHi = sHi;
            EditorGUILayout.MinMaxSlider(ref sLo, ref sHi, min, max);
            float nhi = hi;
            if (!Mathf.Approximately(sLo, oLo)) nlo = step > 0f ? Mathf.Round(sLo / step) * step : sLo;
            if (!Mathf.Approximately(sHi, oHi)) nhi = step > 0f ? Mathf.Round(sHi / step) * step : sHi;
            nhi = EditorGUILayout.FloatField(nhi, GUILayout.Width(46f));
            EditorGUILayout.EndHorizontal();
            float floor = Mathf.Min(0f, min);
            if (!Mathf.Approximately(nlo, lo)) { if (isInt) loP.intValue = Mathf.Max(1, Mathf.RoundToInt(nlo)); else loP.floatValue = Mathf.Max(floor, nlo); }
            if (!Mathf.Approximately(nhi, hi)) { if (isInt) hiP.intValue = Mathf.Max(1, Mathf.RoundToInt(nhi)); else hiP.floatValue = Mathf.Max(floor, nhi); }
        }

        private static void SetFloat(SerializedProperty p, float v)
        {
            if (!Mathf.Approximately(p.floatValue, v)) p.floatValue = v;
        }

        private static MessageType ToMessageType(ParallaxProblemLevel l) =>
            l == ParallaxProblemLevel.Error ? MessageType.Error : l == ParallaxProblemLevel.Warning ? MessageType.Warning : MessageType.Info;

        private static GUIContent ProblemIcon(ParallaxProblemLevel l, string tip) => new GUIContent(ProblemIconTex(l), tip);

        private static Texture ProblemIconTex(ParallaxProblemLevel l) =>
            Icon(l == ParallaxProblemLevel.Error ? "console.erroricon.sml" : l == ParallaxProblemLevel.Warning ? "console.warnicon.sml" : "console.infoicon.sml", "!", null).image;

        private static readonly Dictionary<string, GUIContent> IconCache = new Dictionary<string, GUIContent>();

        /// <summary>Built-in editor icon (dark/light variant) with a text fallback if Unity doesn't have it.</summary>
        private static GUIContent Icon(string name, string fallback, string tooltip)
        {
            string key = name + "|" + tooltip;
            if (IconCache.TryGetValue(key, out GUIContent c)) return c;
            Texture t = null;
            if (EditorGUIUtility.isProSkin) t = EditorGUIUtility.FindTexture("d_" + name);
            if (t == null) t = EditorGUIUtility.FindTexture(name);
            c = t != null ? new GUIContent(t, tooltip) : new GUIContent(fallback, tooltip);
            IconCache[key] = c;
            return c;
        }

        private static void DrawChecker(Rect r, float cell = 12f)
        {
            if (Event.current.type != EventType.Repaint) return;
            Texture2D tex = Styles.Checker;
            GUI.DrawTextureWithTexCoords(r, tex, new Rect(0f, 0f, r.width / (cell * 2f), r.height / (cell * 2f)), false);
        }

        private static Rect SpriteUv(Sprite s, bool flip)
        {
            Texture2D tex = s.texture;
            Rect tr = s.textureRect;
            Rect uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
            if (flip) uv = new Rect(uv.xMax, uv.y, -uv.width, uv.height);
            return uv;
        }

        private static void DrawSpriteGui(Rect r, Sprite s, Color tint, bool flip)
        {
            if (s == null || s.texture == null || Event.current.type != EventType.Repaint) return;
            Color old = GUI.color;
            GUI.color = old * tint;
            GUI.DrawTextureWithTexCoords(r, s.texture, SpriteUv(s, flip), true);
            GUI.color = old;
        }

        private static void DrawSpriteFit(Rect box, Sprite s, Color tint)
        {
            float k = Mathf.Min(box.width / s.rect.width, box.height / s.rect.height);
            if (k >= 1f) k = Mathf.Floor(k);
            Vector2 size = new Vector2(s.rect.width * k, s.rect.height * k);
            DrawSpriteGui(new Rect(box.center.x - size.x * 0.5f, box.center.y - size.y * 0.5f, size.x, size.y), s, tint, false);
        }

        private static void DrawOutline(Rect r, Color c, float w)
        {
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, w), c);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - w, r.width, w), c);
            EditorGUI.DrawRect(new Rect(r.x, r.y, w, r.height), c);
            EditorGUI.DrawRect(new Rect(r.xMax - w, r.y, w, r.height), c);
        }

        private static string ToProjectPath(string absolute)
        {
            string root = Path.GetFullPath(Application.dataPath + "/..").Replace('\\', '/');
            string abs = Path.GetFullPath(absolute).Replace('\\', '/');
            return abs.StartsWith(root + "/Assets") ? abs.Substring(root.Length + 1) : null;
        }

        private static float StarterSpeed()
        {
            GameBalance bal = AssetDatabase.LoadAssetAtPath<GameBalance>("Assets/_Project/Data/GameBalance.asset");
            float speed = bal != null && bal.starterLocomotive != null ? bal.starterLocomotive.BaseSpeed : 14f;
            return speed * PixelsPerSimSpeed;
        }

        private static ParallaxBackgroundDef FindDefaultDef()
        {
            BottomStripWorldView strip = Object.FindFirstObjectByType<BottomStripWorldView>(FindObjectsInactive.Include);
            if (strip != null && strip.ParallaxView != null && strip.ParallaxView.Background != null) return strip.ParallaxView.Background;
            string guid = AssetDatabase.FindAssets("t:ParallaxBackgroundDef").FirstOrDefault();
            return guid != null ? AssetDatabase.LoadAssetAtPath<ParallaxBackgroundDef>(AssetDatabase.GUIDToAssetPath(guid)) : null;
        }

        private static Sprite FindSprite(string name)
        {
            foreach (string guid in AssetDatabase.FindAssets(name + " t:Sprite"))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(p) == name) return AssetDatabase.LoadAssetAtPath<Sprite>(p);
            }
            return null;
        }

        // ================================================================== Styles

        private static class Styles
        {
            private static bool ready;
            private static bool readyPro;
            public static GUIStyle Title, Hint, HintRight, Badge, LayerName, LayerSub, ChipText, Chip, ChipOn, IconButton, NameField,
                SectionFoldout, SubHeader, Overlay, OverlayCenter, OverlayCenterPlain, OverlayButton, TooltipBox, GuideLabel, TickLabel, DropZone, Status, LinkLabel, Mono;
            public static Color Ground, Anim, Town;
            public static Color Accent, Front, Solo, Go, Live, Border, PanelBg, InspectorBg, SectionBg, SelectedBg, RowAlt;
            public static Texture2D Checker;

            public static void Init()
            {
                bool pro = EditorGUIUtility.isProSkin;
                if (ready && readyPro == pro && Checker != null) return;
                ready = true;
                readyPro = pro;

                Accent = new Color(0.27f, 0.58f, 1f);
                Front = new Color(0.95f, 0.55f, 0.18f);
                Ground = new Color(0.42f, 0.62f, 0.28f);
                Town = new Color(0.80f, 0.45f, 0.36f);
                Anim = new Color(0.62f, 0.42f, 0.86f);
                Solo = new Color(1f, 0.82f, 0.25f);
                Go = new Color(0.55f, 1f, 0.55f);
                Live = new Color(1f, 0.35f, 0.3f);
                Border = pro ? new Color(0f, 0f, 0f, 0.45f) : new Color(0f, 0f, 0f, 0.2f);
                PanelBg = pro ? new Color(0.19f, 0.19f, 0.19f) : new Color(0.80f, 0.80f, 0.80f);
                InspectorBg = pro ? new Color(0.22f, 0.22f, 0.22f) : new Color(0.85f, 0.85f, 0.85f);
                SectionBg = pro ? new Color(0.16f, 0.16f, 0.16f) : new Color(0.76f, 0.76f, 0.76f);
                SelectedBg = pro ? new Color(0.17f, 0.30f, 0.48f) : new Color(0.62f, 0.75f, 0.95f);
                RowAlt = pro ? new Color(1f, 1f, 1f, 0.025f) : new Color(0f, 0f, 0f, 0.03f);
                Color text = pro ? new Color(0.86f, 0.86f, 0.86f) : new Color(0.1f, 0.1f, 0.1f);
                Color dim = pro ? new Color(0.62f, 0.62f, 0.62f) : new Color(0.32f, 0.32f, 0.32f);

                Title = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13 };
                Hint = new GUIStyle(EditorStyles.miniLabel) { wordWrap = false, alignment = TextAnchor.MiddleLeft };
                Hint.normal.textColor = dim;
                HintRight = new GUIStyle(Hint) { alignment = TextAnchor.MiddleRight };
                Badge = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, padding = new RectOffset(6, 6, 1, 1), margin = new RectOffset(2, 2, 4, 2) };
                Badge.normal.background = SolidTex(pro ? new Color(1f, 1f, 1f, 0.1f) : new Color(0f, 0f, 0f, 0.1f));
                Badge.normal.textColor = text;
                LayerName = new GUIStyle(EditorStyles.boldLabel) { clipping = TextClipping.Clip };
                LayerSub = new GUIStyle(EditorStyles.miniLabel) { clipping = TextClipping.Clip };
                LayerSub.normal.textColor = dim;
                ChipText = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 9 };
                ChipText.normal.textColor = Color.white;
                Chip = new GUIStyle(EditorStyles.miniButton) { fixedHeight = 18f, padding = new RectOffset(7, 7, 1, 2), margin = new RectOffset(1, 1, 2, 2) };
                ChipOn = new GUIStyle(Chip) { fontStyle = FontStyle.Bold };
                ChipOn.normal.textColor = Color.white;
                IconButton = new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleCenter, padding = new RectOffset(1, 1, 1, 1) };
                NameField = new GUIStyle(EditorStyles.textField) { fontSize = 13, fontStyle = FontStyle.Bold, fixedHeight = 22f, alignment = TextAnchor.MiddleLeft };
                SectionFoldout = new GUIStyle(EditorStyles.foldout) { fontStyle = FontStyle.Bold };
                Overlay = new GUIStyle(EditorStyles.miniBoldLabel) { padding = new RectOffset(5, 5, 1, 1) };
                Overlay.normal.textColor = Color.white;
                Overlay.normal.background = SolidTex(new Color(0f, 0f, 0f, 0.45f));
                OverlayCenter = new GUIStyle(Overlay) { alignment = TextAnchor.MiddleCenter };
                OverlayCenter.normal.background = SolidTex(new Color(0.55f, 0.42f, 0.05f, 0.85f));
                OverlayCenterPlain = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter };
                OverlayCenterPlain.normal.textColor = Color.white;
                OverlayButton = new GUIStyle(EditorStyles.miniButton) { fixedHeight = 18f, padding = new RectOffset(4, 4, 1, 2), margin = new RectOffset(0, 0, 0, 0) };
                SubHeader = new GUIStyle(EditorStyles.miniBoldLabel) { margin = new RectOffset(4, 4, 4, 0) };
                SubHeader.normal.textColor = text;
                TooltipBox = new GUIStyle(EditorStyles.miniLabel) { padding = new RectOffset(6, 6, 3, 3) };
                TooltipBox.normal.textColor = Color.white;
                TooltipBox.normal.background = SolidTex(new Color(0.08f, 0.08f, 0.1f, 0.9f));
                GuideLabel = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.LowerRight };
                GuideLabel.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
                TickLabel = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.UpperCenter, fontSize = 9, padding = new RectOffset(0, 0, 0, 0) };
                TickLabel.normal.textColor = dim;
                DropZone = new GUIStyle(EditorStyles.helpBox) { alignment = TextAnchor.MiddleCenter, fontSize = 10 };
                DropZone.normal.textColor = dim;
                Status = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleLeft, imagePosition = ImagePosition.ImageLeft, fixedHeight = 18f };
                Status.normal.textColor = dim;
                LinkLabel = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true };
                LinkLabel.normal.textColor = text;
                LinkLabel.hover.textColor = Accent;
                Mono = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true, richText = false };
                Mono.normal.textColor = dim;

                Checker = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
                Color a = pro ? new Color(0.30f, 0.30f, 0.30f) : new Color(0.92f, 0.92f, 0.92f);
                Color b = pro ? new Color(0.24f, 0.24f, 0.24f) : new Color(0.80f, 0.80f, 0.80f);
                Checker.SetPixels(new[] { a, b, b, a });
                Checker.Apply();
            }

            private static Texture2D SolidTex(Color c)
            {
                Texture2D t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                t.SetPixel(0, 0, c);
                t.Apply();
                return t;
            }
        }
    }
}
