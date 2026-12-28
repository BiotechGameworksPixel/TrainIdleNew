using System;
using System.Collections.Generic;
using TrainIdle.Data;
using TrainIdle.Game;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// TrainIdle ▸ Tech Tree ▸ Designer — a HOI4-style editor for the research tabs.
    ///
    /// Canvas (left, drawn with the same <see cref="TechTreeLayout"/> as the game):
    ///  • click a box to select it, drag it to another cell (dropping on a box swaps them);
    ///  • Ctrl/Cmd-click a box, then click another = "required by" link (add Shift for an "any of" link; again removes it);
    ///  • right-click an empty cell to add a new locomotive / wagon / milestone (creates the asset) or an existing model;
    ///  • right-click a box for links, reveal, start state, duplicate and delete. Del deletes, Esc cancels.
    ///  • drop sprites / a sliced sheet from the Project onto a locomotive or wagon box = its frames (Shift adds).
    /// Inspector (right): problems, tree settings (lanes, tier rows, eras), the model's Look (frames, animation, joins,
    /// live preview, vibration — <see cref="TrainLookPanel"/>), every field of the selected slot
    /// (unlock conditions, cost, time, upgrades, rewards) and the model asset's own stats inline
    /// (speed, slots, capacity, level cap, allowed wagon kinds, craft cost, …).
    /// </summary>
    public sealed class TechTreeDesignerWindow : EditorWindow
    {
        private const string DataRoot = "Assets/_Project/Data";
        private const float InspectorWidth = 440f;
        private const float ToolbarHeight = 22f;

        private readonly List<TechTreeDef> trees = new List<TechTreeDef>();
        private readonly TechTreeLayout layout = new TechTreeLayout();
        private TechTreeDef tree;
        [NonSerialized] private SerializedObject so;
        private string selectedId;
        private Vector2 canvasScroll;
        private Vector2 inspectorScroll;
        private float zoom = 0.8f;

        // Transient interaction state (not kept across script reloads).
        [NonSerialized] private string dragId;
        [NonSerialized] private Vector2 dragStart;
        [NonSerialized] private Vector2 dragPos;
        [NonSerialized] private bool dragging;
        [NonSerialized] private string linkFrom;
        [NonSerialized] private bool linkAnyOf;

        [NonSerialized] private UnityEditor.Editor itemEditor;
        private bool showProblems = true;
        private bool showTreeSettings;
        private bool showSlot = true;
        private bool showModel = true;
        [NonSerialized] private List<string> problems = new List<string>();

        [NonSerialized] private GUIStyle boxTitle, boxSmall, laneTitle, tierLabel, eraTitle, tag;

        // Look section (sprites, animation, vibration) and sprite drops onto boxes.
        [NonSerialized] private TrainLookPanel lookPanel;
        private bool showLook = true;
        [NonSerialized] private string dropHoverId;
        [NonSerialized] private double lastLookRepaint;

        private TrainLookPanel LookPanel => lookPanel ??= new TrainLookPanel();

        private void OnEditorTick()
        {
            if (lookPanel == null || !lookPanel.Animating) return;
            double now = EditorApplication.timeSinceStartup;
            if (now - lastLookRepaint < 1.0 / 40.0) return;
            lastLookRepaint = now;
            Repaint();
        }

        [MenuItem("TrainIdle/Tech Tree/Designer", priority = 30)]
        public static void Open()
        {
            TechTreeDesignerWindow w = GetWindow<TechTreeDesignerWindow>();
            w.titleContent = new GUIContent("Tech Tree Designer");
            w.minSize = new Vector2(900f, 500f);
            w.Show();
        }

        /// <summary>Opens the designer on a tree (double-click a TechTreeDef asset).</summary>
        [UnityEditor.Callbacks.OnOpenAsset]
        private static bool OnOpenAsset(int instanceId, int line)
        {
            if (!(EditorUtility.InstanceIDToObject(instanceId) is TechTreeDef t)) return false;
            Open();
            TechTreeDesignerWindow w = GetWindow<TechTreeDesignerWindow>();
            w.RefreshTrees();
            w.SelectTree(t);
            return true;
        }

        /// <summary>Shows a tab and selects one of its boxes (e.g. from other tools).</summary>
        public void SelectSlot(TechTreeDef t, string slotId)
        {
            RefreshTrees();
            if (t != null && t != tree) SelectTree(t);
            selectedId = slotId;
            Repaint();
        }

        private void OnEnable()
        {
            RefreshTrees();
            Undo.undoRedoPerformed += OnUndoRedo;
            EditorApplication.update += OnEditorTick;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
            EditorApplication.update -= OnEditorTick;
            if (itemEditor != null) DestroyImmediate(itemEditor);
        }

        private void OnFocus() => RefreshTrees();

        private void OnUndoRedo()
        {
            so?.Update();
            Repaint();
        }

        private void RefreshTrees()
        {
            trees.Clear();
            foreach (string guid in AssetDatabase.FindAssets("t:TechTreeDef"))
            {
                TechTreeDef t = AssetDatabase.LoadAssetAtPath<TechTreeDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (t != null && !t.IsLegacyFormat) trees.Add(t);
            }
            trees.Sort((a, b) => a.TabOrder != b.TabOrder ? a.TabOrder.CompareTo(b.TabOrder) : a.Tab.CompareTo(b.Tab));
            if (tree == null || !trees.Contains(tree)) SelectTree(trees.Count > 0 ? trees[0] : null);
        }

        private void SelectTree(TechTreeDef t)
        {
            tree = t;
            so = t != null ? new SerializedObject(t) : null;
            selectedId = null;
            linkFrom = null;
            dragId = null;
        }

        // ================================================================== GUI

        private void OnGUI()
        {
            InitStyles();
            DrawToolbar();

            if (tree == null)
            {
                GUILayout.Space(20f);
                EditorGUILayout.HelpBox("No tech trees yet. Create the example trees (Locomotives / Passenger Wagons / Cargo Wagons) " +
                                        "or a blank one with + Tree.", MessageType.Info);
                if (GUILayout.Button("Create / Migrate Example Trees", GUILayout.Height(30f))) CreateExamples();
                return;
            }

            // After a script reload the window keeps 'tree' but loses the SerializedObject.
            if (so == null || so.targetObject != tree) so = new SerializedObject(tree);
            if (problems == null) problems = new List<string>();
            so.Update();
            if (Event.current.type == EventType.Layout) problems = CollectProblems();

            Rect canvasRect = new Rect(0f, ToolbarHeight, position.width - InspectorWidth, position.height - ToolbarHeight);
            Rect inspectorRect = new Rect(position.width - InspectorWidth, ToolbarHeight, InspectorWidth, position.height - ToolbarHeight);
            DrawCanvas(canvasRect);
            DrawInspector(inspectorRect);
        }

        private void DrawToolbar()
        {
            GUILayout.BeginHorizontal(EditorStyles.toolbar);
            foreach (TechTreeDef t in trees)
            {
                bool on = t == tree;
                bool now = GUILayout.Toggle(on, $" {t.DisplayName} ", EditorStyles.toolbarButton);
                if (now && !on) SelectTree(t);
            }
            if (GUILayout.Button("+ Tree", EditorStyles.toolbarButton)) CreateTree();
            GUILayout.FlexibleSpace();

            if (linkFrom != null)
                GUILayout.Label($"Linking from '{linkFrom}' ({(linkAnyOf ? "any of" : "required")}) — click a box, Esc cancels",
                    EditorStyles.toolbarButton);

            GUILayout.Label("Zoom", GUILayout.Width(36f));
            zoom = GUILayout.HorizontalSlider(zoom, 0.4f, 1.4f, GUILayout.Width(90f));
            if (tree != null && GUILayout.Button("+ Tier", EditorStyles.toolbarButton)) AddTierRow();
            if (tree != null && GUILayout.Button("+ Lane", EditorStyles.toolbarButton)) AddLane(tree.ColumnCount);
            if (tree != null && GUILayout.Button("+ Era", EditorStyles.toolbarButton)) AddEra();
            if (GUILayout.Button("Examples ▾", EditorStyles.toolbarDropDown))
            {
                GenericMenu m = new GenericMenu();
                m.AddItem(new GUIContent("Create / Migrate Example Trees"), false, CreateExamples);
                m.AddItem(new GUIContent("Reset Example Trees (overwrite)"), false, () => { TechTreeExamples.ResetFromMenu(); RefreshTrees(); });
                m.ShowAsContext();
            }
            if (GUILayout.Button("Rebuild Database", EditorStyles.toolbarButton)) ProjectTools.RebuildDatabase();
            if (tree != null && GUILayout.Button("Ping", EditorStyles.toolbarButton)) EditorGUIUtility.PingObject(tree);
            GUILayout.EndHorizontal();
        }

        // ================================================================== Canvas

        private Rect Z(Rect r) => new Rect(r.x * zoom, r.y * zoom, r.width * zoom, r.height * zoom);
        private Vector2 Z(Vector2 p) => p * zoom;

        private void DrawCanvas(Rect area)
        {
            layout.Rebuild(tree);
            Rect content = new Rect(0f, 0f, (layout.Width + 200f) * zoom, (layout.Height + 160f) * zoom);
            canvasScroll = GUI.BeginScrollView(area, canvasScroll, content);
            EditorGUI.DrawRect(new Rect(0f, 0f, Mathf.Max(content.width, area.width), Mathf.Max(content.height, area.height)),
                new Color(0.13f, 0.13f, 0.16f));

            // Row stripes + tier labels.
            int i = 0;
            foreach (int tier in tree.SortedTiers())
            {
                Rect row = new Rect(0f, layout.RowTop(tier) - layout.GapY * 0.5f, layout.Width + 200f, layout.CellHeight + layout.GapY);
                if (i++ % 2 == 0) EditorGUI.DrawRect(Z(row), new Color(1f, 1f, 1f, 0.025f));
                TechTierRow r = tree.FindTier(tier);
                string label = r != null ? r.label : $"Tier {tier}";
                if (r != null && r.set != null) label += $"\ncap Lv.{r.set.UpgradeLimit}";
                GUI.Label(Z(layout.TierLabelRect(tier)), label, tierLabel);
            }

            // Eras.
            foreach (KeyValuePair<TechEra, Rect> kv in layout.EraRects)
            {
                Rect r = Z(kv.Value);
                Color c = kv.Key.tint;
                EditorGUI.DrawRect(r, new Color(c.r, c.g, c.b, 0.07f));
                DrawOutline(r, new Color(c.r, c.g, c.b, 0.9f), 2f);
                Rect title = new Rect(r.x + (layout.CellWidth + 16f) * zoom, r.y + 6f * zoom, 600f, 22f);
                string gateNote = tree.FindSlot(kv.Key.gateSlotId) == null && !string.IsNullOrEmpty(kv.Key.gateSlotId)
                    ? $"   (gate '{kv.Key.gateSlotId}' is on another tab)" : "";
                GUI.Label(title, kv.Key.title + gateNote, eraTitle);
            }

            // Lanes.
            foreach (TechLane lane in tree.Lanes)
            {
                if (lane == null) continue;
                Rect r = Z(layout.LaneRect(lane));
                EditorGUI.DrawRect(r, new Color(lane.tint.r * 0.45f, lane.tint.g * 0.45f, lane.tint.b * 0.45f, 1f));
                EditorGUI.DrawRect(new Rect(r.x, r.yMax - 2f, r.width, 2f), lane.tint);
                GUI.Label(r, new GUIContent(lane.title, lane.description), laneTitle);
                // Faint column guides.
                for (int c = 0; c < Mathf.Max(1, lane.width); c++)
                {
                    float x = (layout.ColumnX(lane.column + c) + layout.CellWidth * 0.5f) * zoom;
                    EditorGUI.DrawRect(new Rect(x, r.yMax, 1f, (layout.Height - layout.HeaderHeight) * zoom), new Color(1f, 1f, 1f, 0.03f));
                }
            }

            // Connectors.
            foreach (TechSlot s in tree.Slots)
            {
                if (s == null) continue;
                foreach (string p in s.prerequisites) DrawConnector(p, s, false);
                foreach (string p in s.anyOfPrerequisites) DrawConnector(p, s, true);
            }

            // Boxes.
            foreach (TechSlot s in tree.Slots)
                if (s != null && !(dragging && s.id == dragId)) DrawSlot(s, Z(layout.SlotRect(s)), 1f);

            // Drag ghost + target cell.
            if (dragging && dragId != null)
            {
                TechSlot s = tree.FindSlot(dragId);
                if (layout.TryCellAt(dragPos / zoom, out int tier, out int col))
                {
                    Rect target = new Rect(layout.ColumnX(col), layout.RowTop(tier), layout.CellWidth, layout.CellHeight);
                    DrawOutline(Z(target), tree.LaneAtColumn(col) != null ? Color.yellow : Color.red, 2f);
                }
                if (s != null)
                {
                    Rect ghost = Z(layout.SlotRect(s));
                    ghost.center = dragPos;
                    DrawSlot(s, ghost, 0.75f);
                }
            }

            // Link rubber band.
            if (linkFrom != null)
            {
                TechSlot from = tree.FindSlot(linkFrom);
                if (from != null)
                {
                    Handles.color = linkAnyOf ? new Color(0.6f, 0.8f, 1f) : new Color(1f, 0.8f, 0.3f);
                    Handles.DrawAAPolyLine(3f, Z(layout.SlotRect(from)).center, Event.current.mousePosition);
                    Repaint();
                }
            }

            HandleCanvasEvents();
            GUI.EndScrollView();

            if (tree.Slots.Count == 0)
                EditorGUI.HelpBox(new Rect(area.x + 20f, area.y + 60f, 420f, 44f),
                    "Empty tree. Add lanes and tier rows (toolbar), then right-click a cell to add a model.", MessageType.Info);
        }

        private void DrawConnector(string parentId, TechSlot child, bool anyOf)
        {
            TechSlot parent = tree.FindSlot(parentId);
            if (parent == null) return;
            List<Vector2> pts = TechTreeLayout.ConnectorPoints(layout.SlotRect(parent), layout.SlotRect(child));
            bool hot = parent.id == selectedId || child.id == selectedId;
            Handles.color = anyOf ? new Color(0.55f, 0.75f, 1f, hot ? 1f : 0.7f) : new Color(0.9f, 0.85f, 0.75f, hot ? 1f : 0.55f);
            for (int k = 0; k < pts.Count - 1; k++)
            {
                Vector3 a = Z(pts[k]), b = Z(pts[k + 1]);
                if (anyOf) Handles.DrawDottedLine(a, b, 4f);
                else Handles.DrawAAPolyLine(hot ? 4f : 2.5f, a, b);
            }
            Vector2 end = Z(pts[pts.Count - 1]);
            EditorGUI.DrawRect(new Rect(end.x - 3f, end.y - 5f, 6f, 5f), Handles.color);
        }

        private void DrawSlot(TechSlot s, Rect r, float alpha)
        {
            TechLane lane = tree.FindLane(s.laneId);
            Color baseCol = s.kind == TechSlotKind.Milestone
                ? new Color(0.55f, 0.36f, 0.16f)
                : (lane != null ? new Color(lane.tint.r * 0.32f, lane.tint.g * 0.32f, lane.tint.b * 0.32f) : new Color(0.25f, 0.25f, 0.28f));
            baseCol.a = alpha;
            EditorGUI.DrawRect(r, baseCol);

            Color border = new Color(0.45f, 0.45f, 0.5f);
            if (s.researchedAtStart) border = new Color(0.45f, 0.85f, 0.45f);
            if (s.id == selectedId) border = Color.yellow;
            if (s.id == linkFrom) border = new Color(1f, 0.6f, 0.2f);
            if (s.id == dropHoverId) border = new Color(0.3f, 0.85f, 1f);
            DrawOutline(r, border, s.id == selectedId || s.id == dropHoverId ? 3f : 1.5f);

            float pad = 5f * zoom;
            Rect iconRect = new Rect(r.x + pad, r.y + pad, r.height - pad * 2f, r.height - pad * 2f);
            Color tint = s.item is LocomotiveDef li ? li.VisualTint : s.item is WagonDef wi ? wi.VisualTint : Color.white;
            if (s.reveal != TechReveal.Visible) tint *= new Color(0.55f, 0.55f, 0.6f, 1f);
            DrawSprite(iconRect, s.Icon, tint);

            Rect text = new Rect(iconRect.xMax + pad, r.y + pad * 0.6f, r.xMax - iconRect.xMax - pad * 2f, r.height);
            GUI.Label(new Rect(text.x, text.y, text.width, 18f * zoom + 4f), s.Title, boxTitle);

            string line2 = s.researchedAtStart ? "Start" : $"${Short(s.moneyCost)} · {ShortTime(s.researchSeconds)}";
            if (s.kind == TechSlotKind.Model && s.item != null)
            {
                int cap = LevelCap(s.item);
                if (cap > 0) line2 += $" · Lv{cap}";
            }
            GUI.Label(new Rect(text.x, text.y + 17f * zoom, text.width, 16f * zoom + 2f), line2, boxSmall);

            // Tags.
            List<string> tags = new List<string>();
            if (s.upgrades.Count > 0) tags.Add($"{s.upgrades.Count} upg");
            if (s.requirements.Count > 0) tags.Add($"{s.requirements.Count} req");
            if (!string.IsNullOrEmpty(s.exclusiveGroup)) tags.Add("excl");
            if (s.reveal == TechReveal.Silhouette) tags.Add("???");
            if (s.reveal == TechReveal.Hidden) tags.Add("hidden");
            if (s.grantsResearchSlots > 0) tags.Add($"+{s.grantsResearchSlots} slot");
            if (s.grantsTrainLines > 0) tags.Add($"+{s.grantsTrainLines} line");
            if (s.obsoletes.Count > 0) tags.Add("obsoletes");
            if (s.kind == TechSlotKind.Model && s.item == null) tags.Add("NO MODEL");
            int frames = s.item is LocomotiveDef fl ? fl.Look.FrameCount : s.item is WagonDef fw ? fw.Look.FrameCount : 0;
            if (frames > 1) tags.Add($"anim {frames}");
            if (tags.Count > 0)
                GUI.Label(new Rect(text.x, r.yMax - 17f * zoom - 2f, text.width, 16f * zoom + 2f), string.Join(" · ", tags), tag);
        }

        private void HandleCanvasEvents()
        {
            Event e = Event.current;
            Vector2 p = e.mousePosition / zoom;
            switch (e.type)
            {
                case EventType.MouseDown when e.button == 0:
                {
                    TechSlot hit = SlotAt(p);
                    if (linkFrom != null)
                    {
                        if (hit != null && hit.id != linkFrom) ToggleLink(linkFrom, hit.id, linkAnyOf);
                        linkFrom = null;
                        e.Use();
                        break;
                    }
                    Select(hit);
                    if (hit != null && (e.control || e.command))
                    {
                        linkFrom = hit.id;
                        linkAnyOf = e.shift;
                    }
                    else if (hit != null)
                    {
                        dragId = hit.id;
                        dragStart = e.mousePosition;
                        dragging = false;
                    }
                    e.Use();
                    break;
                }
                case EventType.MouseDrag when e.button == 0 && dragId != null:
                    if (!dragging && (e.mousePosition - dragStart).sqrMagnitude > 25f) dragging = true;
                    dragPos = e.mousePosition;
                    e.Use();
                    Repaint();
                    break;
                case EventType.MouseUp when e.button == 0:
                    if (dragging && dragId != null && layout.TryCellAt(p, out int tier, out int col)) MoveSlot(dragId, tier, col);
                    dragId = null;
                    dragging = false;
                    Repaint();
                    break;
                case EventType.ContextClick:
                {
                    TechSlot hit = SlotAt(p);
                    if (hit != null) { Select(hit); SlotMenu(hit); }
                    else if (layout.TryCellAt(p, out int t, out int c)) CellMenu(t, c);
                    e.Use();
                    break;
                }
                // Drop sprites / a sliced sheet onto a locomotive or wagon box = its frames (Shift adds to the end).
                case EventType.DragUpdated:
                case EventType.DragPerform:
                {
                    TechSlot hit = SlotAt(p);
                    List<Sprite> sprites = hit != null && TrainLookPanel.IsTrainModel(hit.item)
                        ? TrainLookPanel.SpritesFrom(DragAndDrop.objectReferences) : null;
                    dropHoverId = sprites != null && sprites.Count > 0 ? hit.id : null;
                    DragAndDrop.visualMode = dropHoverId != null ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
                    if (e.type == EventType.DragPerform && dropHoverId != null)
                    {
                        DragAndDrop.AcceptDrag();
                        TrainLookPanel.AssignFrames(hit.item, sprites, e.shift);
                        Select(hit);
                        showLook = true;
                        dropHoverId = null;
                        e.Use();
                        Repaint();
                        GUIUtility.ExitGUI(); // the inspector's frame list changed: redraw from scratch
                    }
                    e.Use();
                    Repaint();
                    break;
                }
                case EventType.DragExited:
                    dropHoverId = null;
                    Repaint();
                    break;
                case EventType.KeyDown when e.keyCode == KeyCode.Escape:
                    linkFrom = null;
                    dragId = null;
                    dragging = false;
                    e.Use();
                    Repaint();
                    break;
                case EventType.KeyDown when (e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace) && !string.IsNullOrEmpty(selectedId)
                                            && GUIUtility.keyboardControl == 0:
                    DeleteSlot(selectedId, false);
                    e.Use();
                    break;
            }
        }

        private TechSlot SlotAt(Vector2 p)
        {
            for (int i = tree.Slots.Count - 1; i >= 0; i--)
            {
                TechSlot s = tree.Slots[i];
                if (s != null && layout.SlotRect(s).Contains(p)) return s;
            }
            return null;
        }

        private void Select(TechSlot s)
        {
            selectedId = s != null ? s.id : null;
            GUIUtility.keyboardControl = 0;
            Repaint();
        }

        // ================================================================== Menus

        private void CellMenu(int tier, int col)
        {
            GenericMenu m = new GenericMenu();
            TechLane lane = tree.LaneAtColumn(col);
            if (lane == null)
            {
                m.AddItem(new GUIContent($"Add lane at column {col}"), false, () => AddLane(col));
                m.ShowAsContext();
                return;
            }
            string where = $"{lane.title}, tier {tier}";
            switch (tree.Tab)
            {
                case TechTab.Locomotives:
                    m.AddItem(new GUIContent($"New locomotive here ({where})"), false, () => NewModel<LocomotiveDef>(tier, col, WagonCategory.Passenger));
                    break;
                case TechTab.PassengerWagons:
                    m.AddItem(new GUIContent($"New passenger wagon here ({where})"), false, () => NewModel<WagonDef>(tier, col, WagonCategory.Passenger));
                    m.AddItem(new GUIContent($"New special wagon here ({where})"), false, () => NewModel<WagonDef>(tier, col, WagonCategory.Special));
                    break;
                default:
                    m.AddItem(new GUIContent($"New cargo wagon here ({where})"), false, () => NewModel<WagonDef>(tier, col, WagonCategory.Cargo));
                    m.AddItem(new GUIContent($"New special wagon here ({where})"), false, () => NewModel<WagonDef>(tier, col, WagonCategory.Special));
                    break;
            }
            m.AddItem(new GUIContent("New milestone here (no model: gates, research slots, train lines)"), false, () => NewMilestone(tier, col));

            // Models that are in no tree yet.
            HashSet<GameDefinition> used = new HashSet<GameDefinition>();
            foreach (TechTreeDef t in trees)
                foreach (TechSlot s in t.Slots)
                    if (s != null && s.item != null) used.Add(s.item);
            string filter = tree.Tab == TechTab.Locomotives ? "t:LocomotiveDef" : "t:WagonDef";
            bool any = false;
            foreach (string guid in AssetDatabase.FindAssets(filter))
            {
                GameDefinition d = AssetDatabase.LoadAssetAtPath<GameDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (d == null || used.Contains(d)) continue;
                if (d is WagonDef w && w.Category != WagonCategory.Special && (w.Category == WagonCategory.Cargo) != (tree.Tab == TechTab.CargoWagons)) continue;
                any = true;
                GameDefinition captured = d;
                m.AddItem(new GUIContent($"Existing model here/{d.DisplayName} ({d.name})"), false, () => AddExisting(captured, tier, col));
            }
            if (!any) m.AddDisabledItem(new GUIContent("Existing model here/(every model is already in a tree)"));
            m.AddSeparator("");
            m.AddItem(new GUIContent("Add lane after the last one"), false, () => AddLane(tree.ColumnCount));
            m.ShowAsContext();
        }

        private void SlotMenu(TechSlot s)
        {
            GenericMenu m = new GenericMenu();
            m.AddItem(new GUIContent("Link: this is REQUIRED by… (then click a box)"), false, () => { linkFrom = s.id; linkAnyOf = false; });
            m.AddItem(new GUIContent("Link: this is one of the ANY-OF options for… (then click a box)"), false, () => { linkFrom = s.id; linkAnyOf = true; });
            foreach (string p in new List<string>(s.prerequisites))
                m.AddItem(new GUIContent($"Remove prerequisite/{TitleOf(p)} (required)"), false, () => ToggleLink(p, s.id, false));
            foreach (string p in new List<string>(s.anyOfPrerequisites))
                m.AddItem(new GUIContent($"Remove prerequisite/{TitleOf(p)} (any of)"), false, () => ToggleLink(p, s.id, true));
            m.AddSeparator("");
            foreach (TechReveal r in (TechReveal[])Enum.GetValues(typeof(TechReveal)))
            {
                TechReveal captured = r;
                m.AddItem(new GUIContent($"Reveal/{r}"), s.reveal == r, () => Edit("Reveal", () => s.reveal = captured));
            }
            m.AddItem(new GUIContent("Researched at start"), s.researchedAtStart, () => Edit("Start state", () => s.researchedAtStart = !s.researchedAtStart));
            m.AddItem(new GUIContent("Make it the gate of…/New era starting at this tier"), false, () => AddEra(s));
            foreach (TechEra era in tree.Eras)
            {
                if (era == null) continue;
                TechEra captured = era;
                m.AddItem(new GUIContent($"Make it the gate of…/{era.title}"), era.gateSlotId == s.id, () => Edit("Era gate", () => captured.gateSlotId = s.id));
            }
            m.AddSeparator("");
            if (s.item != null)
            {
                m.AddItem(new GUIContent("Select model asset"), false, () => { Selection.activeObject = s.item; EditorGUIUtility.PingObject(s.item); });
                m.AddItem(new GUIContent("Duplicate (copies the model asset)"), false, () => Duplicate(s));
            }
            m.AddItem(new GUIContent("Delete slot (keeps the model asset)"), false, () => DeleteSlot(s.id, false));
            if (s.item != null) m.AddItem(new GUIContent("Delete slot AND move the model asset to the trash"), false, () => DeleteSlot(s.id, true));
            m.ShowAsContext();
        }

        // ================================================================== Edits

        private void Edit(string label, Action change)
        {
            Undo.RecordObject(tree, $"Tech Tree: {label}");
            change();
            EditorUtility.SetDirty(tree);
            so.Update();
            Repaint();
        }

        private void MoveSlot(string id, int tier, int col)
        {
            TechSlot s = tree.FindSlot(id);
            TechLane lane = tree.LaneAtColumn(col);
            if (s == null) return;
            if (lane == null)
            {
                ShowNotification(new GUIContent($"No lane covers column {col}. Right-click there ▸ Add lane."));
                return;
            }
            TechSlot other = tree.SlotAtCell(tier, col);
            Edit("Move slot", () =>
            {
                if (other != null && other != s)
                {
                    other.tier = s.tier;
                    other.laneId = s.laneId;
                    other.subColumn = s.subColumn;
                }
                s.tier = tier;
                s.laneId = lane.id;
                s.subColumn = col - lane.column;
            });
        }

        private void ToggleLink(string parentId, string childId, bool anyOf)
        {
            TechSlot child = tree.FindSlot(childId);
            if (child == null || parentId == childId) return;
            Edit(anyOf ? "Any-of link" : "Required link", () =>
            {
                List<string> list = anyOf ? child.anyOfPrerequisites : child.prerequisites;
                List<string> otherList = anyOf ? child.prerequisites : child.anyOfPrerequisites;
                if (!list.Remove(parentId))
                {
                    otherList.Remove(parentId);
                    list.Add(parentId);
                }
            });
            if (tree.Validate().Exists(p => p.Contains("prerequisite loop")))
                ShowNotification(new GUIContent("That link makes a loop — undo it (Ctrl+Z)."));
        }

        private void DeleteSlot(string id, bool trashModel)
        {
            TechSlot s = tree.FindSlot(id);
            if (s == null) return;
            GameDefinition item = s.item;
            if (trashModel && item != null &&
                !EditorUtility.DisplayDialog("Delete model", $"Move '{AssetDatabase.GetAssetPath(item)}' to the trash? Saves that own it will drop it.", "Delete", "Cancel"))
                return;
            Edit("Delete slot", () => tree.RemoveSlot(id));
            if (selectedId == id) selectedId = null;
            if (trashModel && item != null)
            {
                AssetDatabase.MoveAssetToTrash(AssetDatabase.GetAssetPath(item));
                ProjectTools.RebuildDatabase();
            }
        }

        private void NewMilestone(int tier, int col)
        {
            TechLane lane = tree.LaneAtColumn(col);
            string id = UniqueSlotId("milestone");
            TechSlot s = new TechSlot
            {
                id = id, kind = TechSlotKind.Milestone, displayName = "New Milestone", laneId = lane.id, tier = tier,
                subColumn = col - lane.column,
                icon = AssetDatabase.LoadAssetAtPath<Sprite>(WidgetHudBuilder.ThemeArtDir + "/Spr_Theme_IconResearch.png"),
            };
            Edit("New milestone", () => tree.AddSlot(s));
            selectedId = id;
        }

        private void NewModel<T>(int tier, int col, WagonCategory category) where T : GameDefinition
        {
            TechLane lane = tree.LaneAtColumn(col);
            TechTierRow row = tree.FindTier(tier);
            bool loco = typeof(T) == typeof(LocomotiveDef);
            string folder = loco ? DataRoot + "/Locomotives" : DataRoot + "/Wagons";
            string baseName = loco ? "Loco_New" : (category == WagonCategory.Special ? "Wagon_NewSpecial" : "Wagon_New");
            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{baseName}.asset");
            string id = UniqueSlotId(loco ? "new_loco" : "new_wagon");

            T asset = CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            SerializedObject a = new SerializedObject(asset);
            a.FindProperty("id").stringValue = id;
            a.FindProperty("displayName").stringValue = loco ? "New Locomotive" : "New Wagon";
            a.FindProperty("description").stringValue = $"Made in the Tech Tree Designer ({lane.title}, tier {tier}).";
            if (row != null && row.set != null) a.FindProperty("set").objectReferenceValue = row.set;

            // Start from the stats of a neighbour in the same lane, so numbers are in the right ballpark.
            GameDefinition template = NearestModelInLane(lane.id, tier);
            if (template != null && template.GetType() == typeof(T))
            {
                SerializedObject t = new SerializedObject(template);
                SerializedProperty it = t.GetIterator();
                for (bool enter = true; it.NextVisible(enter); enter = false)
                {
                    if (it.name == "m_Script" || it.name == "id" || it.name == "displayName" || it.name == "description" || it.name == "set") continue;
                    a.CopyFromSerializedProperty(it);
                }
            }
            if (!loco)
            {
                a.FindProperty("category").enumValueIndex = (int)category;
                if (category == WagonCategory.Special && template == null) a.FindProperty("kind").enumValueIndex = (int)WagonKind.Caboose;
            }
            a.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            ProjectTools.RebuildDatabase();

            TechSlot s = new TechSlot { id = id, item = asset, laneId = lane.id, tier = tier, subColumn = col - lane.column };
            Edit("New model", () => tree.AddSlot(s));
            selectedId = id;
        }

        private void AddExisting(GameDefinition item, int tier, int col)
        {
            TechLane lane = tree.LaneAtColumn(col);
            string id = UniqueSlotId(string.IsNullOrEmpty(item.Id) ? item.name.ToLowerInvariant() : item.Id);
            TechSlot s = new TechSlot { id = id, item = item, laneId = lane.id, tier = tier, subColumn = col - lane.column };
            Edit("Add model", () => tree.AddSlot(s));
            selectedId = id;
        }

        private void Duplicate(TechSlot s)
        {
            if (s.item == null) return;
            // Free cell: same tier to the right, else the next tiers.
            int col = -1, tier = s.tier;
            List<int> tiers = tree.SortedTiers();
            for (int ti = Mathf.Max(0, tiers.IndexOf(s.tier)); ti < tiers.Count && col < 0; ti++)
                for (int c = 0; c < tree.ColumnCount; c++)
                    if (tree.LaneAtColumn(c) != null && tree.SlotAtCell(tiers[ti], c) == null) { col = c; tier = tiers[ti]; break; }
            if (col < 0)
            {
                ShowNotification(new GUIContent("No free cell — add a lane or tier first."));
                return;
            }

            string src = AssetDatabase.GetAssetPath(s.item);
            string dst = AssetDatabase.GenerateUniqueAssetPath(src.Replace(".asset", "_Copy.asset"));
            AssetDatabase.CopyAsset(src, dst);
            GameDefinition copy = AssetDatabase.LoadAssetAtPath<GameDefinition>(dst);
            string id = UniqueSlotId(s.id + "_copy");
            SerializedObject a = new SerializedObject(copy);
            a.FindProperty("id").stringValue = id;
            a.FindProperty("displayName").stringValue = s.item.DisplayName + " (Copy)";
            a.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            ProjectTools.RebuildDatabase();

            // Deep copy through serialization: InsertArrayElementAtIndex duplicates the element.
            int index = -1;
            for (int i = 0; i < tree.Slots.Count; i++) if (tree.Slots[i] == s) { index = i; break; }
            if (index < 0) return;
            so.Update();
            so.FindProperty("slots").InsertArrayElementAtIndex(index);
            so.ApplyModifiedProperties();
            TechSlot clone = tree.Slots[index + 1];
            TechLane lane = tree.LaneAtColumn(col);
            Edit("Duplicate", () =>
            {
                clone.id = id;
                clone.item = copy;
                clone.researchedAtStart = false;
                clone.legacyNodeIds.Clear();
                foreach (TechUpgrade u in clone.upgrades) if (u != null) u.id = UniqueUpgradeId(u.id + "_copy");
                clone.tier = tier;
                clone.laneId = lane.id;
                clone.subColumn = col - lane.column;
            });
            selectedId = id;
        }

        private void AddLane(int column)
        {
            string id = $"lane_{column}";
            while (tree.FindLane(id) != null) id += "_b";
            Edit("Add lane", () => tree.AddLane(new TechLane { id = id, title = "New Lane", column = column, width = 1, tint = Color.white }));
            showTreeSettings = true;
        }

        private void AddTierRow()
        {
            List<int> t = tree.SortedTiers();
            int next = t.Count > 0 ? t[t.Count - 1] + 1 : 0;
            TrainSetDef set = null;
            foreach (string guid in AssetDatabase.FindAssets("t:TrainSetDef"))
            {
                TrainSetDef s = AssetDatabase.LoadAssetAtPath<TrainSetDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (s != null && s.Tier == next) set = s;
            }
            Edit("Add tier", () => tree.AddTier(new TechTierRow { tier = next, label = set != null ? $"T{next}\n{set.DisplayName}" : $"Tier {next}", set = set }));
        }

        private void AddEra(TechSlot gate = null)
        {
            List<int> t = tree.SortedTiers();
            int from = gate != null ? gate.tier : (t.Count > 0 ? t[t.Count - 1] : 0);
            Edit("Add era", () => tree.AddEra(new TechEra
            {
                id = $"era_{from}_{tree.Eras.Count}", title = "New Era", fromTier = from, toTier = from,
                gateSlotId = gate != null ? gate.id : "", tint = new Color(0.82f, 0.42f, 0.15f, 1f),
            }));
            showTreeSettings = true;
        }

        private void CreateTree()
        {
            string path = EditorUtility.SaveFilePanelInProject("New tech tree", "Tech_New", "asset", "Save the new tech tree", DataRoot + "/TechTrees");
            if (string.IsNullOrEmpty(path)) return;
            TechTreeDef t = CreateInstance<TechTreeDef>();
            AssetDatabase.CreateAsset(t, path);
            SerializedObject a = new SerializedObject(t);
            a.FindProperty("id").stringValue = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            a.FindProperty("displayName").stringValue = "New Tab";
            a.ApplyModifiedPropertiesWithoutUndo();
            t.AddLane(new TechLane { id = "main", title = "Main", column = 0 });
            t.AddTier(new TechTierRow { tier = 0, label = "Tier 0" });
            EditorUtility.SetDirty(t);
            AssetDatabase.SaveAssets();
            ProjectTools.RebuildDatabase();
            RefreshTrees();
            SelectTree(t);
            showTreeSettings = true;
        }

        private void CreateExamples()
        {
            TechTreeExamples.CreateFromMenu();
            RefreshTrees();
        }

        // ================================================================== Inspector

        private void DrawInspector(Rect area)
        {
            lookPanel?.Idle();
            EditorGUI.DrawRect(new Rect(area.x - 1f, area.y, 1f, area.height), new Color(0f, 0f, 0f, 0.6f));
            GUILayout.BeginArea(new Rect(area.x + 6f, area.y + 4f, area.width - 10f, area.height - 6f));
            inspectorScroll = EditorGUILayout.BeginScrollView(inspectorScroll);
            EditorGUIUtility.labelWidth = 150f;

            // Problems.
            showProblems = EditorGUILayout.Foldout(showProblems, problems.Count == 0 ? "Problems: none ✓" : $"Problems ({problems.Count})", true);
            if (showProblems && problems.Count > 0)
                foreach (string p in problems) EditorGUILayout.HelpBox(p, MessageType.Warning);

            // Tree settings.
            showTreeSettings = EditorGUILayout.Foldout(showTreeSettings, $"Tab settings — {tree.name}", true, EditorStyles.foldoutHeader);
            if (showTreeSettings)
            {
                EditorGUI.indentLevel++;
                foreach (string f in new[] { "id", "displayName", "description", "tab", "tabOrder", "lanes", "tiers", "eras" })
                {
                    SerializedProperty prop = so.FindProperty(f);
                    if (prop != null) EditorGUILayout.PropertyField(prop, true);
                }
                EditorGUILayout.HelpBox("Lanes = columns (Express, Sleeper, …). Tier rows = the rows (and which Train Set / level cap they use). " +
                                        "Eras = framed blocks of tiers that need their gate milestone (it may be on another tab).", MessageType.None);
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space(6f);
            TechSlot slot = !string.IsNullOrEmpty(selectedId) ? tree.FindSlot(selectedId) : null;
            if (slot == null)
            {
                EditorGUILayout.HelpBox("Click a box to edit it. Right-click an empty cell to add one.\n" +
                                        "Ctrl/Cmd-click a box then another = required link (+Shift = any-of).", MessageType.Info);
            }
            else
            {
                DrawSlotInspector(slot);
            }

            EditorGUILayout.EndScrollView();
            GUILayout.EndArea();
            if (so.ApplyModifiedProperties()) Repaint();
        }

        private void DrawSlotInspector(TechSlot slot)
        {
            int index = -1;
            for (int i = 0; i < tree.Slots.Count; i++)
                if (tree.Slots[i] == slot) { index = i; break; }
            if (index < 0) return;
            SerializedProperty sp = so.FindProperty("slots").GetArrayElementAtIndex(index);

            EditorGUILayout.LabelField(slot.Title, EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(Summary(slot), MessageType.None);

            if (TrainLookPanel.IsTrainModel(slot.item))
            {
                showLook = EditorGUILayout.Foldout(showLook, "Look — sprites, animation & vibration", true, EditorStyles.foldoutHeader);
                if (showLook) LookPanel.Draw(slot.item, this);
                EditorGUILayout.Space(6f);
            }

            showSlot = EditorGUILayout.Foldout(showSlot, "Slot (unlocking, cost & time, upgrades, rewards)", true, EditorStyles.foldoutHeader);
            if (showSlot)
            {
                EditorGUI.indentLevel++;
                SerializedProperty it = sp.Copy();
                SerializedProperty end = sp.GetEndProperty();
                bool enter = true;
                while (it.NextVisible(enter) && !SerializedProperty.EqualContents(it, end))
                {
                    enter = false;
                    if (it.name == "item" && slot.kind != TechSlotKind.Model) continue;
                    EditorGUILayout.PropertyField(it, true);
                }
                EditorGUI.indentLevel--;
            }

            if (slot.item == null) return;
            EditorGUILayout.Space(6f);
            showModel = EditorGUILayout.Foldout(showModel, $"Model stats — {slot.item.name} (shared by every copy)", true, EditorStyles.foldoutHeader);
            if (!showModel) return;
            EditorGUILayout.HelpBox("These live on the model asset: speed, acceleration, passenger / cargo slots, allowed wagon kinds, " +
                                    "level cap override, craft cost, maintenance, condition floor, capacity, comfort…", MessageType.None);
            UnityEditor.Editor.CreateCachedEditor(slot.item, null, ref itemEditor);
            if (itemEditor != null)
            {
                EditorGUI.BeginChangeCheck();
                itemEditor.OnInspectorGUI();
                if (EditorGUI.EndChangeCheck()) Repaint();
            }
        }

        private string Summary(TechSlot s)
        {
            List<string> lines = new List<string>();
            TechLane lane = tree.FindLane(s.laneId);
            lines.Add($"{s.kind} · lane {(lane != null ? lane.title : s.laneId)} · tier {s.tier} · id '{s.id}'");
            lines.Add(s.researchedAtStart
                ? "Researched at the start of a new game."
                : $"Research: ${Short(s.moneyCost)}{MatText(s.materials)} · {TechTreeManager.FormatSeconds(s.researchSeconds)}");
            if (s.item != null) lines.Add($"Level cap: Lv.{LevelCap(s.item)}{(LevelCapOverride(s.item) > 0 ? " (override)" : " (from its set)")}");
            if (s.item is LocomotiveDef l)
            {
                string kinds = l.AllowedWagonKinds.Count == 0 ? "any wagon" : string.Join(", ", l.AllowedWagonKinds);
                lines.Add($"{l.Role} · {l.BaseSpeed:0.#} speed · {l.PassengerSlots}P + {l.CargoSlots}C · pulls {kinds}");
            }
            else if (s.item is WagonDef w)
                lines.Add($"{w.Category} / {w.Kind} · capacity {w.Capacity:0.#} · comfort x{w.Comfort:0.##}{(w.PassiveIncome > 0 ? $" · +${w.PassiveIncome:0.##}/s" : "")}");

            if (s.prerequisites.Count > 0) lines.Add("Needs: " + string.Join(", ", s.prerequisites.ConvertAll(TitleOf)));
            if (s.anyOfPrerequisites.Count > 0) lines.Add("Needs one of: " + string.Join(", ", s.anyOfPrerequisites.ConvertAll(TitleOf)));
            TechEra era = tree.EraOf(s.tier);
            if (era != null && !string.IsNullOrEmpty(era.gateSlotId) && era.gateSlotId != s.id) lines.Add($"Era: {era.title} (gate '{era.gateSlotId}')");
            List<TechSlot> kids = tree.ChildrenOf(s.id);
            if (kids.Count > 0) lines.Add("Leads to: " + string.Join(", ", kids.ConvertAll(k => k.Title)));
            if (!string.IsNullOrEmpty(s.exclusiveGroup))
            {
                List<string> rivals = new List<string>();
                foreach (TechSlot o in tree.Slots)
                    if (o != null && o != s && o.exclusiveGroup == s.exclusiveGroup) rivals.Add(o.Title);
                lines.Add($"Exclusive with: {(rivals.Count > 0 ? string.Join(", ", rivals) : "(nothing else in group yet)")}");
            }
            return string.Join("\n", lines);
        }

        // ================================================================== Problems

        private List<string> CollectProblems()
        {
            List<string> list = tree.Validate();
            foreach (TechSlot s in tree.Slots)
            {
                if (s == null) continue;
                if (!s.researchedAtStart && s.prerequisites.Count == 0 && s.anyOfPrerequisites.Count == 0 && s.requirements.Count == 0
                    && tree.EraOf(s.tier) == null && !tree.IsEraGate(s.id))
                    list.Add($"'{s.Title}' has no prerequisites or requirements — it is researchable from the start. Intended?");
                if (s.kind == TechSlotKind.Model && s.item is LocomotiveDef l && l.WagonSlots <= 0)
                    list.Add($"'{s.Title}' has no wagon slots.");
                foreach (TechRequirement r in s.requirements)
                {
                    if (r == null) continue;
                    if ((r.type == TechRequirementType.ModelOwned || r.type == TechRequirementType.ModelAtLevel) && r.model == null)
                        list.Add($"'{s.Title}': a {r.type} requirement has no model.");
                    if (r.type == TechRequirementType.QuestCompleted && r.quest == null)
                        list.Add($"'{s.Title}': a QuestCompleted requirement has no quest.");
                    if ((r.type == TechRequirementType.SlotResearched || r.type == TechRequirementType.UpgradeResearched) && string.IsNullOrEmpty(r.text))
                        list.Add($"'{s.Title}': a {r.type} requirement has no id in Text.");
                }
            }
            // Ids unique across every tree (saves key on them).
            HashSet<string> mine = new HashSet<string>();
            foreach (TechSlot s in tree.Slots) if (s != null) mine.Add(s.id);
            foreach (TechTreeDef t in trees)
            {
                if (t == tree) continue;
                foreach (TechSlot s in t.Slots)
                    if (s != null && mine.Contains(s.id)) list.Add($"Slot id '{s.id}' is also used on the {t.DisplayName} tab.");
            }
            return list;
        }

        // ================================================================== Helpers

        private string UniqueSlotId(string wanted)
        {
            string id = wanted;
            int n = 2;
            while (SlotIdUsed(id)) id = $"{wanted}_{n++}";
            return id;
        }

        private bool SlotIdUsed(string id)
        {
            foreach (TechTreeDef t in trees)
                if (t.FindSlot(id) != null) return true;
            foreach (GameDefinition d in AllDefs())
                if (d != null && d.Id == id) return true;
            return false;
        }

        private string UniqueUpgradeId(string wanted)
        {
            string id = wanted;
            int n = 2;
            bool Used(string x)
            {
                foreach (TechTreeDef t in trees)
                    foreach (TechSlot s in t.Slots)
                        if (s != null && s.FindUpgrade(x) != null) return true;
                return false;
            }
            while (Used(id)) id = $"{wanted}_{n++}";
            return id;
        }

        private static IEnumerable<GameDefinition> AllDefs()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:LocomotiveDef t:WagonDef"))
                yield return AssetDatabase.LoadAssetAtPath<GameDefinition>(AssetDatabase.GUIDToAssetPath(guid));
        }

        private GameDefinition NearestModelInLane(string laneId, int tier)
        {
            GameDefinition best = null;
            int bestDist = int.MaxValue;
            foreach (TechSlot s in tree.Slots)
            {
                if (s == null || s.item == null) continue;
                int d = Mathf.Abs(s.tier - tier) + (s.laneId == laneId ? 0 : 100);
                if (d < bestDist) { bestDist = d; best = s.item; }
            }
            return best;
        }

        private string TitleOf(string slotId)
        {
            TechSlot s = tree.FindSlot(slotId);
            return s != null ? s.Title : slotId;
        }

        private static int LevelCapOverride(GameDefinition item) =>
            item is LocomotiveDef l ? l.LevelCapOverride : item is WagonDef w ? w.LevelCapOverride : 0;

        private static int LevelCap(GameDefinition item)
        {
            int o = LevelCapOverride(item);
            if (o > 0) return o;
            TrainSetDef set = item is LocomotiveDef l ? l.Set : item is WagonDef w ? w.Set : null;
            return set != null ? set.UpgradeLimit : 0;
        }

        private static string MatText(List<ResourceAmount> mats)
        {
            if (mats == null || mats.Count == 0) return "";
            List<string> parts = new List<string>();
            foreach (ResourceAmount m in mats)
                if (m.resource != null && m.amount > 0) parts.Add($"{m.amount} {m.resource.DisplayName}");
            return parts.Count > 0 ? " + " + string.Join(", ", parts) : "";
        }

        private static string ShortTime(float seconds)
        {
            if (seconds <= 0f) return "instant";
            if (seconds >= 3600f) return seconds % 3600f < 60f ? $"{seconds / 3600f:0}h" : $"{seconds / 3600f:0.#}h";
            if (seconds >= 60f) return $"{seconds / 60f:0}m";
            return $"{seconds:0}s";
        }

        private static string Short(double v)
        {
            if (v >= 1e6) return $"{v / 1e6:0.#}M";
            if (v >= 1e3) return $"{v / 1e3:0.#}k";
            return $"{v:0}";
        }

        private static void DrawOutline(Rect r, Color c, float w)
        {
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, w), c);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - w, r.width, w), c);
            EditorGUI.DrawRect(new Rect(r.x, r.y, w, r.height), c);
            EditorGUI.DrawRect(new Rect(r.xMax - w, r.y, w, r.height), c);
        }

        private static void DrawSprite(Rect r, Sprite s, Color tint)
        {
            if (s == null || s.texture == null) return;
            Texture2D tex = s.texture;
            Rect tr = s.textureRect;
            Rect uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
            float aspect = tr.width / Mathf.Max(1f, tr.height);
            Rect fit = r;
            if (aspect > 1f) { fit.height = r.width / aspect; fit.y += (r.height - fit.height) * 0.5f; }
            else { fit.width = r.height * aspect; fit.x += (r.width - fit.width) * 0.5f; }
            Color old = GUI.color;
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(fit, tex, uv);
            GUI.color = old;
        }

        private void InitStyles()
        {
            int size = Mathf.RoundToInt(11f * Mathf.Clamp(zoom, 0.6f, 1.3f));
            if (boxTitle != null && boxTitle.fontSize == size) return;
            boxTitle = new GUIStyle(EditorStyles.boldLabel) { fontSize = size, clipping = TextClipping.Clip, normal = { textColor = Color.white } };
            boxSmall = new GUIStyle(EditorStyles.miniLabel) { fontSize = Mathf.Max(8, size - 2), clipping = TextClipping.Clip, normal = { textColor = new Color(0.85f, 0.85f, 0.85f) } };
            tag = new GUIStyle(boxSmall) { normal = { textColor = new Color(1f, 0.8f, 0.5f) } };
            laneTitle = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = size, normal = { textColor = Color.white } };
            tierLabel = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleLeft, fontSize = size, wordWrap = true, normal = { textColor = new Color(0.9f, 0.85f, 0.7f) } };
            eraTitle = new GUIStyle(EditorStyles.boldLabel) { fontSize = size + 3, normal = { textColor = new Color(1f, 0.85f, 0.6f) } };
        }
    }
}
