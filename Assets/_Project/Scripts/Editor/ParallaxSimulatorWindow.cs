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
        private const float TrainY = 59f;
        private const float TrainRightX = 640f;
        private const float PixelsPerSimSpeed = 18f;
        private const float LabelW = 96f;
        private const float StatusH = 22f;
        private const float ToolbarH = 22f;

        private static readonly string[] ModeNames = { "Tile", "Stretch", "Scatter", "Occasional" };
        private static readonly string[] ModeHelp =
        {
            "Repeats edge to edge (plus Gap) forever: mountains, forests, plains.",
            "Fills the strip above Y and never scrolls: sky gradients.",
            "Single sprites at seeded random distances between Gap and Gap Max: poles, rocks, clouds.",
            "Shows up now and then at random times: wildlife, bird flocks, planes, balloons, shooting stars.",
        };
        private static readonly string[] BackdropNames = { "Checker", "Dark", "Desktop" };

        // ------------------------------------------------------------------ Persistent window state
        [SerializeField] private ParallaxBackgroundDef def;
        [SerializeField] private float groundSpeed = 300f;
        [SerializeField] private bool playing = true;
        [SerializeField] private bool showGround = true;
        [SerializeField] private bool showTrain = true;
        [SerializeField] private bool showGuides;
        [SerializeField] private bool showOutlines = true;
        [SerializeField] private bool crisp = true;
        [SerializeField] private int backdrop;
        [SerializeField] private bool driveGame;
        [SerializeField] private int selected = -1;
        [SerializeField] private int solo = -1;
        [SerializeField] private float leftWidth = 340f;
        [SerializeField] private bool foldSprite = true, foldMotion = true, foldPlacement = true, foldLook = true;
        [SerializeField] private bool foldBackground = true, foldShortcuts, foldVariation = true, foldEvents = true;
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
        }

        private void OnFocus() => usedInGame = null;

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
            float dt = Mathf.Min(0.1f, (float)(now - lastTick));
            lastTick = now;
            if (playing)
            {
                scroll += groundSpeed * dt;
                simTime += dt;
                if (def != null) sim.Advance(def, scroll, simTime, ViewW, ViewH);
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

        private void OnGUI()
        {
            Styles.Init();
            if (def != null && (so == null || so.targetObject != def)) so = new SerializedObject(def);
            HandleShortcuts();

            DrawToolbar(new Rect(0f, 0f, position.width, ToolbarH));
            if (def == null)
            {
                DrawEmptyState(new Rect(0f, ToolbarH, position.width, position.height - ToolbarH));
                return;
            }
            so.Update();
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
            previewOrigin = new Vector2(Mathf.Round(-pan.x * k), Mathf.Round(-pan.y * k));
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
            public void Sprite(Rect strip, Sprite s, Color tint, bool flip)
            {
                if (s == null || s.texture == null) return;
                Rect uv = SpriteUv(s, flip);
                Graphics.DrawTexture(Scaled(strip), s.texture, uv, 0, 0, 0, 0, tint * 0.5f);
            }
            public void Fill(Rect strip, Color c) => Graphics.DrawTexture(Scaled(strip), Texture2D.whiteTexture, new Rect(0, 0, 1, 1), 0, 0, 0, 0, c * 0.5f);
            private Rect Scaled(Rect r) => new Rect(r.x * Scale, r.y * Scale, r.width * Scale, r.height * Scale);
        }

        /// <summary>Background colour, back layers, ground, train, front layers — shared by the preview and the PNG export.</summary>
        private void DrawScene(ICanvas c)
        {
            if (def.backgroundColor.a > 0.001f) c.Fill(new Rect(0f, 0f, ViewW, ViewH), def.backgroundColor);
            for (int i = 0; i < def.layers.Count; i++)
                if (def.layers[i] != null && !def.layers[i].inFrontOfTrain) DrawLayer(c, i);

            if (showGround)
            {
                StripSprite(c, bottomBar, 0f, 0f, ViewW, 14f, new Color(0.16f, 0.15f, 0.20f));
                StripSprite(c, grass, 0f, 14f, ViewW, 34f, new Color(0.34f, 0.47f, 0.24f));
                StripSprite(c, ballast, 0f, 48f, ViewW, 10f, new Color(0.45f, 0.40f, 0.36f), tiled: true);
                StripSprite(c, rail, 0f, 56f, ViewW, 4f, new Color(0.65f, 0.65f, 0.70f));
            }
            if (showTrain) DrawTrain(c);

            for (int i = 0; i < def.layers.Count; i++)
                if (def.layers[i] != null && def.layers[i].inFrontOfTrain) DrawLayer(c, i);
        }

        private void DrawLayer(ICanvas c, int index)
        {
            ParallaxLayerDef layer = def.layers[index];
            if (solo >= 0 && solo != index) return;
            sim.GetPlacements(def, layer, scroll, simTime, ViewW, ViewH, placements);
            foreach (ParallaxPlacement p in placements)
                c.Sprite(ToStripRect(p), layer.GetSprite(p.Variant), p.ColorFor(layer.tint), p.Flip);
        }

        /// <summary>Placement (y up) → strip rect (y down), rounded to whole pixels like the game view.</summary>
        private static Rect ToStripRect(ParallaxPlacement p)
        {
            float h = Mathf.Round(p.Height);
            return new Rect(Mathf.Round(p.X), ViewH - Mathf.Round(p.Y) - h, Mathf.Round(p.Width), h);
        }

        private void StripSprite(ICanvas c, Sprite s, float x, float y, float w, float h, Color fallback, bool tiled = false)
        {
            Rect r = new Rect(x, ViewH - y - h, w, h);
            if (s == null || s.texture == null) { c.Fill(r, fallback); return; }
            if (!tiled) { c.Sprite(r, s, Color.white, false); return; }
            float tw = Mathf.Round(s.rect.width * (h / Mathf.Max(1f, s.rect.height)));
            float start = -Mathf.Repeat(scroll, Mathf.Max(1f, tw));
            for (float tx = start; tx < w; tx += tw) c.Sprite(new Rect(Mathf.Round(x + tx), r.y, tw, h), s, Color.white, false);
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

        private void DrawGameTrain(ICanvas c)
        {
            GameBalance bal = AssetDatabase.LoadAssetAtPath<GameBalance>("Assets/_Project/Data/GameBalance.asset");
            LocomotiveDef loco = bal != null ? bal.starterLocomotive : null;
            float x = TrainRightX;
            if (loco != null && loco.SideViewSprite != null)
            {
                Vector2 size = loco.VisualSize;
                x -= size.x;
                c.Sprite(new Rect(x, ViewH - TrainY - size.y, size.x, size.y), loco.SideViewSprite, loco.VisualTint, false);
            }
            else
            {
                x -= 132f;
                c.Fill(new Rect(x, ViewH - TrainY - 76f, 132f, 76f), new Color(0.8f, 0.2f, 0.15f));
            }
            if (bal == null || bal.starterWagons == null) return;
            foreach (WagonDef w in bal.starterWagons)
            {
                if (w == null || w.SideViewSprite == null) continue;
                Vector2 size = w.VisualSize;
                x -= size.x + 6f;
                c.Sprite(new Rect(x, ViewH - TrainY - size.y, size.x, size.y), w.SideViewSprite, w.VisualTint, false);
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
            Line(TrainY, "train 59", new Color(1f, 0.6f, 0.3f, 0.7f));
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
                    int h = HitTest(strip);
                    if (h != hoverLayer || (strip - hoverPoint).sqrMagnitude > 1f) { hoverLayer = h; hoverPoint = strip; Repaint(); }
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
            for (int i = def.layers.Count - 1; i >= 0; i--) if (def.layers[i] != null && def.layers[i].inFrontOfTrain) order.Add(i);
            for (int i = def.layers.Count - 1; i >= 0; i--) if (def.layers[i] != null && !def.layers[i].inFrontOfTrain) order.Add(i);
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
                    if (!OpaqueAt(layer.GetSprite(pl.Variant), (p.x - pl.X) / pl.Width, (p.y - pl.Y) / pl.Height, pl.Flip)) continue;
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
            Sprite s = layer.sprite;
            if (s != null) DrawSpriteFit(thumb, s, layer.tint);
            DrawOutline(thumb, Styles.Border, 1f);

            float tx = thumb.xMax + 8f;
            float rightW = 64f;
            Rect nameR = new Rect(tx, rect.y + 5f, rect.xMax - tx - rightW, 18f);
            GUI.Label(nameR, layer.name, Styles.LayerName);
            string sprites = layer.VariantCount > 1 ? $"  ·  {layer.VariantCount} sprites" : "";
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
            }
        }

        private void LayerContextMenu(int index)
        {
            GenericMenu m = new GenericMenu();
            ParallaxLayerDef l = def.layers[index];
            m.AddItem(new GUIContent(l.enabled ? "Disable  (H)" : "Enable  (H)"), false, () => EditLayer(index, "Toggle layer", x => x.enabled = !x.enabled));
            m.AddItem(new GUIContent("Solo  (S)"), solo == index, () => { solo = solo == index ? -1 : index; Repaint(); });
            m.AddItem(new GUIContent("In front of train  (F)"), l.inFrontOfTrain, () => EditLayer(index, "Toggle front", x => x.inFrontOfTrain = !x.inFrontOfTrain));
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
            if (nf != front.boolValue) front.boolValue = nf;
            if (GUILayout.Button(Icon("_Menu", "...", "More"), Styles.IconButton, GUILayout.Width(22f), GUILayout.Height(22f))) LayerContextMenu(selected);
            EditorGUILayout.EndHorizontal();
            GUILayout.Label($"Layer {selected + 1} of {def.layers.Count}", Styles.Hint);
            GUILayout.Space(4f);

            int nm = GUILayout.Toolbar(mode.enumValueIndex, ModeNames, GUILayout.Height(22f));
            if (nm != mode.enumValueIndex) { mode.enumValueIndex = nm; m = (ParallaxLayerMode)nm; }
            GUILayout.Label(ModeHelp[(int)m], Styles.Hint);
            GUILayout.Space(6f);

            foreach (ParallaxProblem p in problems)
                if (p.Layer == selected) EditorGUILayout.HelpBox(p.Message, ToMessageType(p.Level));

            DrawSpritesSection(el, layer, m);
            if (m == ParallaxLayerMode.Occasional) DrawOccasionalSection(el, layer);

            // ---- Depth & motion
            if (m != ParallaxLayerMode.Stretch)
            {
                foldMotion = Section("Depth & motion", foldMotion, $"×{ParallaxDepth.Format(layer.parallax)}  {ParallaxDepth.Describe(layer.parallax)}");
                if (foldMotion)
                {
                    ParallaxControl(el.FindPropertyRelative("parallax"), layer);
                    GUILayout.Space(6f);
                    SerializedProperty drift = el.FindPropertyRelative("drift");
                    SetFloat(drift, RangeRow(new GUIContent("Drift", "Extra px/s even when the train is stopped (wind on clouds). Negative = drifts right."), drift.floatValue, -60f, 60f, 0.5f));
                    ChipRow(new[] { ("None", 0f), ("Breeze", 3f), ("Wind", 8f), ("Gale", 20f), ("Backwards", -4f) }, drift.floatValue, v => SetFloat(drift, v), "{0} px/s");
                    float total = groundSpeed * layer.parallax + layer.drift;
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
            if (m != ParallaxLayerMode.Stretch) DrawVariationSection(el, layer, m);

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

        private void DrawSpritesSection(SerializedProperty el, ParallaxLayerDef layer, ParallaxLayerMode m)
        {
            int n = layer.VariantCount;
            foldSprite = Section(n > 1 ? $"Sprites ({n})" : "Sprite", foldSprite,
                layer.sprite != null ? $"{layer.sprite.rect.width:0}×{layer.sprite.rect.height:0} px" + (n > 1 ? $"  ·  {PickNames[(int)layer.pick]}" : "") : "none");
            Rect top = GUILayoutUtility.GetLastRect();
            if (!foldSprite) { HandleSpriteDrop(top, layer); return; }

            List<Sprite> sprites = new List<Sprite> { layer.sprite };
            if (layer.variants != null) sprites.AddRange(layer.variants);
            List<float> weights = new List<float>();
            for (int i = 0; i < sprites.Count; i++) weights.Add(layer.weights != null && i < layer.weights.Count ? layer.weights[i] : 1f);
            bool weighted = sprites.Count > 1 && (layer.pick == ParallaxPickMode.Random || layer.pick == ParallaxPickMode.NoRepeat);
            float totalW = 0f;
            for (int i = 0; i < sprites.Count; i++) if (sprites[i] != null) totalW += Mathf.Max(0f, weights[i]);

            bool changed = false;
            int removeAt = -1, moveUp = -1, splitAt = -1;
            for (int i = 0; i < sprites.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                Rect th = GUILayoutUtility.GetRect(48f, 30f, GUILayout.Width(48f), GUILayout.Height(30f));
                DrawChecker(th, 5f);
                if (sprites[i] != null) DrawSpriteFit(new Rect(th.x + 1f, th.y + 1f, th.width - 2f, th.height - 2f), sprites[i], layer.tint);
                DrawOutline(th, i == 0 ? Styles.Accent : Styles.Border, 1f);
                EditorGUILayout.BeginVertical();
                GUILayout.Space(5f);
                EditorGUILayout.BeginHorizontal();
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
                if (sprites[i] != null && (m == ParallaxLayerMode.Scatter || m == ParallaxLayerMode.Occasional) && IsSingleSheet(sprites[i]) && GUILayout.Button(new GUIContent("Split", "Cut this sheet into separate sprites (by transparent gaps) and use them all here."), EditorStyles.miniButton, GUILayout.Width(40f)))
                    splitAt = i;
                using (new EditorGUI.DisabledScope(i == 0))
                    if (GUILayout.Button(Icon("scrollup", "^", "Move up (the first sprite is the layer's main one)"), EditorStyles.miniButtonLeft, GUILayout.Width(24f))) moveUp = i;
                using (new EditorGUI.DisabledScope(sprites.Count <= 1))
                    if (GUILayout.Button(Icon("TreeEditor.Trash", "x", "Remove this sprite"), EditorStyles.miniButtonRight, GUILayout.Width(24f))) removeAt = i;
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("+ Slot", "Add an empty sprite slot"), EditorStyles.miniButtonLeft, GUILayout.Width(56f))) { sprites.Add(null); weights.Add(1f); changed = true; }
            if (GUILayout.Button(new GUIContent("+ Selected", "Add the sprites / textures selected in the Project window"), EditorStyles.miniButtonMid, GUILayout.Width(76f)))
            {
                foreach (Sprite s in SpritesFrom(Selection.objects)) { sprites.Add(s); weights.Add(1f); changed = true; }
            }
            using (new EditorGUI.DisabledScope(!weighted))
                if (GUILayout.Button(new GUIContent("Even chances", "Set every chance to 1"), EditorStyles.miniButtonRight, GUILayout.Width(86f)))
                { for (int i = 0; i < weights.Count; i++) weights[i] = 1f; changed = true; }
            GUILayout.FlexibleSpace();
            GUILayout.Label("or drop sprites here", Styles.Hint);
            EditorGUILayout.EndHorizontal();

            // How sprites are picked
            if (sprites.Count > 1)
            {
                SerializedProperty pick = el.FindPropertyRelative("pick");
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(new GUIContent("Pick", "How each copy chooses its sprite."), GUILayout.Width(LabelW));
                int np = GUILayout.Toolbar(pick.enumValueIndex, PickNames, EditorStyles.miniButton);
                if (np != pick.enumValueIndex) pick.enumValueIndex = np;
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(LabelW + 2f);
                GUILayout.Label(PickHelp[pick.enumValueIndex], Styles.Hint);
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

            // Structural edits
            if (splitAt >= 0)
            {
                List<Sprite> parts = SplitSheet(sprites[splitAt]);
                if (parts.Count > 0)
                {
                    sprites.RemoveAt(splitAt);
                    weights.RemoveAt(splitAt);
                    sprites.InsertRange(splitAt, parts);
                    weights.InsertRange(splitAt, Enumerable.Repeat(1f, parts.Count));
                    changed = true;
                }
            }
            if (moveUp > 0)
            {
                (sprites[moveUp - 1], sprites[moveUp]) = (sprites[moveUp], sprites[moveUp - 1]);
                (weights[moveUp - 1], weights[moveUp]) = (weights[moveUp], weights[moveUp - 1]);
                changed = true;
            }
            if (removeAt >= 0 && sprites.Count > 1)
            {
                sprites.RemoveAt(removeAt);
                weights.RemoveAt(removeAt);
                changed = true;
            }
            if (Event.current.type != EventType.Layout && Event.current.type != EventType.Repaint)
            {
                Rect area = new Rect(top.x, top.y, top.width, Mathf.Max(top.height, bottom.yMax - top.y));
                List<Sprite> dropped = AcceptSpriteDrop(area);
                if (dropped != null) { foreach (Sprite s in dropped) { sprites.Add(s); weights.Add(1f); } changed = true; }
            }
            if (changed) WriteSprites(el, sprites, weights);
        }

        private void HandleSpriteDrop(Rect area, ParallaxLayerDef layer)
        {
            List<Sprite> dropped = AcceptSpriteDrop(area);
            if (dropped == null) return;
            List<Sprite> sprites = new List<Sprite> { layer.sprite };
            if (layer.variants != null) sprites.AddRange(layer.variants);
            List<float> weights = new List<float>();
            for (int i = 0; i < sprites.Count; i++) weights.Add(layer.weights != null && i < layer.weights.Count ? layer.weights[i] : 1f);
            foreach (Sprite s in dropped) { sprites.Add(s); weights.Add(1f); }
            WriteSprites(so.FindProperty("layers").GetArrayElementAtIndex(selected), sprites, weights);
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
        private static void WriteSprites(SerializedProperty el, List<Sprite> sprites, List<float> weights)
        {
            // Keep a non-empty sprite first when possible.
            if (sprites.Count > 1 && sprites[0] == null)
            {
                int firstReal = sprites.FindIndex(s => s != null);
                if (firstReal > 0)
                {
                    (sprites[0], sprites[firstReal]) = (sprites[firstReal], sprites[0]);
                    (weights[0], weights[firstReal]) = (weights[firstReal], weights[0]);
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
            SerializedProperty sj = el.FindPropertyRelative("scaleJitter");
            SetFloat(sj, Mathf.Clamp(RangeRow(new GUIContent("Size ±", "Random size change of each copy (0.2 = 80–120%). Uneven pixels on pixel art."), sj.floatValue, 0f, 0.6f, 0.05f), 0f, 0.9f));
            SerializedProperty shj = el.FindPropertyRelative("shadeJitter");
            SetFloat(shj, Mathf.Clamp(RangeRow(new GUIContent("Light ±", "Random brightness change of each copy (0.15 = ±15%)."), shj.floatValue, 0f, 0.5f, 0.05f), 0f, 0.8f));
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
            EditorGUILayout.BeginHorizontal();
            SerializedProperty seed = el.FindPropertyRelative("seed");
            int ns = EditorGUILayout.IntField(new GUIContent("Seed", "Changes every random choice of this layer (distances, sprites, variation, timing)."), seed.intValue);
            if (GUILayout.Button(new GUIContent("Shuffle", "New random seed"), EditorStyles.miniButton, GUILayout.Width(60f))) ns = Random.Range(1, 99999);
            if (ns != seed.intValue) seed.intValue = ns;
            EditorGUILayout.EndHorizontal();
            GUILayout.Space(6f);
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
            SerializedProperty ba = el.FindPropertyRelative("bobAmplitude"), bf = el.FindPropertyRelative("bobFrequency");
            SetFloat(ba, Mathf.Max(0f, RangeRow(new GUIContent("Bob ±px", "Up-down bobbing (birds, balloons)."), ba.floatValue, 0f, 20f, 0.5f)));
            if (ba.floatValue > 0f) SetFloat(bf, Mathf.Max(0f, RangeRow(new GUIContent("Bob per s"), bf.floatValue, 0.05f, 4f, 0.05f)));
            GUILayout.Label("Parallax (below) still applies: 1 = stands on the ground and passes by with the rails, 0.01 = far in the sky.", Styles.Hint);
            GUILayout.Space(6f);
        }

        private static readonly string[] OccasionalPresets = { "Wildlife", "Bird flock", "Plane", "Balloon", "Pop-up", "Shooting star" };

        private static string PresetHint(string p) => p switch
        {
            "Wildlife" => "Stands by the tracks and passes with the rails, every 20–60 s while moving",
            "Bird flock" => "3–7 birds flying across high up, bobbing",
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
            switch (preset)
            {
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

        private void DrawBackgroundSection()
        {
            foldBackground = Section("Background", foldBackground, def.DisplayName);
            if (!foldBackground) return;
            SerializedProperty dn = so.FindProperty("displayName");
            if (dn != null) EditorGUILayout.PropertyField(dn, new GUIContent("Name"));
            SerializedProperty ps = so.FindProperty("pixelScale");
            SetFloat(ps, Mathf.Max(0.1f, RangeRow(new GUIContent("Pixel scale", "Canvas pixels per source pixel for every layer (1 = native size in the 230 px strip)."), ps.floatValue, 0.5f, 4f, 0.25f)));
            EditorGUILayout.PropertyField(so.FindProperty("backgroundColor"), new GUIContent("Fill colour", "Drawn behind every layer. Alpha 0 = transparent: the desktop shows through."));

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
                "H  enable / disable          S  solo          F  in front of train\n" +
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
            GUILayout.Label($"{def.layers.Count} layers  ·  {enabled} on  ·  {fronts} in front  ·  {drawnSprites:0} sprites drawn  ·  zoom {previewK:0.##}×  ·  scroll {scroll:0} px  ·  t {simTime:0.0} s", Styles.Status);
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
            m.AddSeparator("");
            m.AddItem(new GUIContent("Empty/Sky (stretch)"), false, () => AddLayer(new ParallaxLayerDef { name = "Sky", mode = ParallaxLayerMode.Stretch, parallax = 0f, y = 0f }));
            m.AddItem(new GUIContent("Empty/Clouds (scatter, drifting)"), false, () => AddLayer(new ParallaxLayerDef { name = "Clouds", mode = ParallaxLayerMode.Scatter, parallax = 0.002f, drift = 4f, y = 150f, gap = 60f, gapMax = 260f }));
            m.AddItem(new GUIContent("Empty/Mountains (far tile)"), false, () => AddLayer(new ParallaxLayerDef { name = "Mountains", parallax = 0.008f, y = 60f }));
            m.AddItem(new GUIContent("Empty/Forest (mid tile)"), false, () => AddLayer(new ParallaxLayerDef { name = "Forest", parallax = 0.1f, y = 50f }));
            m.AddItem(new GUIContent("Empty/Poles (scatter on the rails)"), false, () => AddLayer(new ParallaxLayerDef { name = "Poles", mode = ParallaxLayerMode.Scatter, parallax = 0.9f, y = 58f, gap = 180f, gapMax = 220f }));
            m.AddItem(new GUIContent("Empty/Foreground (in front of train)"), false, () => AddLayer(new ParallaxLayerDef { name = "Foreground", parallax = 1.4f, y = 0f, gap = 400f, inFrontOfTrain = true }));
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

        private void AddLayer(ParallaxLayerDef layer)
        {
            Undo.RecordObject(def, "Add parallax layer");
            // Insert at its depth: after the last layer of the same group that's slower or equal.
            int at = def.layers.Count;
            if (!layer.inFrontOfTrain)
            {
                at = 0;
                for (int i = 0; i < def.layers.Count; i++)
                {
                    ParallaxLayerDef l = def.layers[i];
                    if (l == null || l.inFrontOfTrain) break;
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
            DrawScene(new TextureCanvas { Scale = scale });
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
            if (!Mathf.Approximately(nlo, lo)) { if (isInt) loP.intValue = Mathf.Max(1, Mathf.RoundToInt(nlo)); else loP.floatValue = Mathf.Max(0f, nlo); }
            if (!Mathf.Approximately(nhi, hi)) { if (isInt) hiP.intValue = Mathf.Max(1, Mathf.RoundToInt(nhi)); else hiP.floatValue = Mathf.Max(0f, nhi); }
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
