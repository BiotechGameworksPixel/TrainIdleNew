using System;
using System.Collections.Generic;
using System.Linq;
using TrainIdle.Data;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// TrainIdle ▸ Art ▸ Building Maker. Drop house sprites in, say what each one is and what goes with what, and look at a street
    /// of random houses made from them. Keep the ones you like, see every town's own street, and put the kit into a
    /// parallax background. This file: window, toolbar and street; BuildingMakerWindow.Parts.cs: the parts and settings; BuildingMakerWindow.Faces.cs: marking the faces of a wall.
    /// </summary>
    public sealed partial class BuildingMakerWindow : EditorWindow
    {
        private enum View { Random, Town, Saved }

        [Serializable]
        private sealed class Lot
        {
            public int seed;
            public bool keep;
            public BuildingPlan plan;
        }

        /// <summary>A house in the street view.</summary>
        private struct Shown
        {
            public BuildingPlan Plan;
            public Sprite Sprite;
            public float X; // art pixels
            public bool Flip;
            public int Lot;
        }

        private const int LotCount = 18;
        private const float ToolbarH = 22f, FootH = 46f, StatusH = 20f;

        [SerializeField] private BuildingKitDef kit;
        [SerializeField] private View view = View.Random;
        [SerializeField] private List<Lot> lots = new List<Lot>();
        [SerializeField] private StationDef town;
        [SerializeField] private int zoom = 3;
        [SerializeField] private float pan;
        [SerializeField] private float streetH = 330f;
        [SerializeField] private float sideW = 390f;
        [SerializeField] private bool onlyPicked;
        [SerializeField] private int backdrop;

        [NonSerialized] private readonly List<Shown> shown = new List<Shown>();
        [NonSerialized] private readonly List<Sprite> sprites = new List<Sprite>();
        [NonSerialized] private Texture2D atlas;
        [NonSerialized] private TownStreet street;
        [NonSerialized] private int shownKey;
        [NonSerialized] private float shownWidth;
        [NonSerialized] private int house = -1;
        [NonSerialized] private BuildingKitCheck.Report report;
        [NonSerialized] private int reportVersion = -1, seenVersion = -1;
        [NonSerialized] private double changedAt;
        [NonSerialized] private List<StationDef> stations;
        [NonSerialized] private int dragging; // 1 = street splitter, 2 = side splitter, 3 = panning
        [NonSerialized] private Vector2 pressedAt;
        [NonSerialized] private bool panned;

        [MenuItem("TrainIdle/Art/Building Maker", priority = 45)]
        public static void OpenMenu() => Open(null);

        public static void Open(BuildingKitDef open)
        {
            BuildingMakerWindow w = GetWindow<BuildingMakerWindow>("Building Maker");
            w.minSize = new Vector2(940f, 600f);
            if (open != null) w.SetKit(open);
            w.Show();
        }

        public BuildingKitDef Kit => kit;

        /// <summary>A double-click on a kit in the Project window opens it here.</summary>
        [UnityEditor.Callbacks.OnOpenAsset]
        private static bool OnOpenAsset(int instanceId, int line)
        {
#pragma warning disable CS0618
            if (!(EditorUtility.InstanceIDToObject(instanceId) is BuildingKitDef k)) return false;
#pragma warning restore CS0618
            Open(k);
            return true;
        }

        private void OnEnable()
        {
            wantsMouseMove = true;
            Undo.undoRedoPerformed += OnUndo;
            if (kit == null) kit = BuildingContent.Kits().FirstOrDefault();
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndo;
            FreeStreet();
        }

        private void OnUndo()
        {
            if (kit != null) kit.MarkChanged();
            Repaint();
        }

        private void OnFocus() => stations = null;

        private void OnInspectorUpdate()
        {
            // Animated parts, edits made elsewhere and the check that runs a moment after the last change.
            if (kit != null && (kit.Version != seenVersion || reportVersion != kit.Version || kit.parts.Exists(p => p != null && p.IsAnimated))) Repaint();
        }

        private void SetKit(BuildingKitDef k)
        {
            if (k == kit) return;
            kit = k;
            lots.Clear();
            picked.Clear();
            house = -1;
            pan = 0f;
            report = null;
            reportVersion = -1;
            Repaint();
        }

        /// <summary>Every edit goes through here: undo, save, and the houses are made again.</summary>
        private void Edit(string what, Action change)
        {
            if (kit == null) return;
            Undo.RecordObject(kit, what);
            change();
            Changed();
        }

        private void Changed()
        {
            kit.MarkChanged();
            EditorUtility.SetDirty(kit);
            Repaint();
        }

        private List<StationDef> Towns => stations ??= BuildingContent.Stations();

        // ------------------------------------------------------------------ Window

        private void OnGUI()
        {
            if (Event.current.type == EventType.Layout) Styles.Ensure();
            Styles.Ensure();
            DrawToolbar(new Rect(0f, 0f, position.width, ToolbarH));
            Rect rest = new Rect(0f, ToolbarH, position.width, position.height - ToolbarH);
            if (kit == null) { DrawEmpty(rest); return; }

            if (kit.Version != seenVersion) { seenVersion = kit.Version; changedAt = EditorApplication.timeSinceStartup; }
            if (reportVersion != kit.Version && EditorApplication.timeSinceStartup - changedAt > 0.35 && Event.current.type == EventType.Layout)
            {
                report = BuildingKitCheck.Check(kit);
                reportVersion = kit.Version;
            }

            streetH = Mathf.Clamp(streetH, 180f, Mathf.Max(180f, position.height - 260f));
            sideW = Mathf.Clamp(sideW, 340f, Mathf.Max(340f, position.width - 360f));
            Rect top = new Rect(0f, ToolbarH, position.width, streetH);
            Rect split = new Rect(0f, top.yMax, position.width, 5f);
            Rect status = new Rect(0f, position.height - StatusH, position.width, StatusH);
            Rect bottom = new Rect(0f, split.yMax, position.width, status.y - split.yMax);
            Rect side = new Rect(bottom.xMax - sideW, bottom.y, sideW, bottom.height);
            Rect sideSplit = new Rect(side.x - 5f, bottom.y, 5f, bottom.height);
            Rect palette = new Rect(0f, bottom.y, sideSplit.x, bottom.height);

            MakeStreet(); // on every event: the toolbar above may just have switched to another view
            HandleSplitters(split, sideSplit);
            DrawStreet(top);
            DrawPalette(palette);
            DrawSide(side);
            EditorGUI.DrawRect(split, Styles.Border);
            EditorGUI.DrawRect(sideSplit, Styles.Border);
            DrawStatus(status);
            HandleKeys();
        }

        private void DrawEmpty(Rect r)
        {
            GUILayout.BeginArea(new Rect(r.center.x - 230f, r.center.y - 90f, 460f, 190f));
            GUILayout.Label("Random houses from your own sprites", Styles.Big);
            GUILayout.Label("A building kit holds the parts (ground floors, floors, roofs, doors, windows, extras) and what goes with what.", Styles.Wrap);
            GUILayout.Space(10f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("New kit", GUILayout.Height(28f))) NewKit();
            using (new EditorGUI.DisabledScope(!AssetDatabase.IsValidFolder(BuildingContent.ExampleArtDir)))
                if (GUILayout.Button("Open the example", GUILayout.Height(28f))) SetKit(BuildingContent.CreateExample());
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void NewKit()
        {
            string path = EditorUtility.SaveFilePanelInProject("New building kit", "Buildings_New", "asset", "Name of the kit", BuildingContent.KitDir);
            if (string.IsNullOrEmpty(path)) return;
            SetKit(BuildingContent.CreateKit(path));
        }

        private void HandleSplitters(Rect split, Rect side)
        {
            EditorGUIUtility.AddCursorRect(split, MouseCursor.ResizeVertical);
            EditorGUIUtility.AddCursorRect(side, MouseCursor.ResizeHorizontal);
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                if (split.Contains(e.mousePosition)) { dragging = 1; e.Use(); }
                else if (side.Contains(e.mousePosition)) { dragging = 2; e.Use(); }
            }
            else if (e.type == EventType.MouseDrag && (dragging == 1 || dragging == 2))
            {
                if (dragging == 1) streetH += e.delta.y; else sideW -= e.delta.x;
                e.Use();
                Repaint();
            }
            else if (e.rawType == EventType.MouseUp && (dragging == 1 || dragging == 2)) dragging = 0;
        }

        private void HandleKeys()
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || EditorGUIUtility.editingTextField || e.control || e.command || e.alt) return;
            switch (e.keyCode)
            {
                case KeyCode.Space: Shuffle(); break;
                case KeyCode.K: if (Selected(out Lot k)) k.keep = !k.keep; break;
                case KeyCode.N: NewHouse(house); break;
                case KeyCode.S: SaveHouse(house); break;
                case KeyCode.Delete:
                case KeyCode.Backspace:
                    if (view == View.Saved && house >= 0 && house < kit.saved.Count) { int at = house; Edit("Remove saved house", () => kit.saved.RemoveAt(at)); house = -1; }
                    else if (picked.Count > 0) DeletePicked();
                    break;
                default: return;
            }
            e.Use();
            Repaint();
        }

        // ------------------------------------------------------------------ Toolbar

        private void DrawToolbar(Rect r)
        {
            GUILayout.BeginArea(r, EditorStyles.toolbar);
            GUILayout.BeginHorizontal();
            BuildingKitDef nk = (BuildingKitDef)EditorGUILayout.ObjectField(kit, typeof(BuildingKitDef), false, GUILayout.Width(190f));
            if (nk != kit) SetKit(nk);
            if (GUILayout.Button(new GUIContent("New", "New, empty building kit"), EditorStyles.toolbarButton, GUILayout.Width(38f))) NewKit();
            if (kit != null)
            {
                GUILayout.Space(8f);
                View nv = (View)GUILayout.Toolbar((int)view, new[]
                {
                    new GUIContent("Random street", "Houses straight from the dice"),
                    new GUIContent("Town", "The street one of your towns really has in the game"),
                    new GUIContent($"Saved ({kit.saved.Count})", "Houses you saved: they turn up in every town now and then"),
                }, EditorStyles.toolbarButton, GUILayout.Width(280f));
                if (nv != view) { view = nv; house = -1; pan = 0f; centre = nv == View.Town; }
                GUILayout.Space(8f);
                if (view == View.Random)
                {
                    if (GUILayout.Button(new GUIContent("Shuffle", "New houses for every spot you haven't locked (Space)"), EditorStyles.toolbarButton, GUILayout.Width(60f))) Shuffle();
                    BuildingPart one = picked.Count == 1 ? kit.Find(picked[0]) : null;
                    using (new EditorGUI.DisabledScope(one == null || one.kind == BuildingPartKind.NotSorted))
                        onlyPicked = GUILayout.Toggle(onlyPicked, new GUIContent("Only with the chosen part", "Every house in the street uses the part you selected below"), EditorStyles.toolbarButton, GUILayout.Width(160f));
                }
                else if (view == View.Town) DrawTownPicker();
                GUILayout.FlexibleSpace();
                showFaces = GUILayout.Toggle(showFaces, new GUIContent("Faces", "Outline the marked faces: front blue, side orange"), EditorStyles.toolbarButton, GUILayout.Width(44f));
                GUILayout.Label("Zoom", EditorStyles.miniLabel);
                zoom = Mathf.RoundToInt(GUILayout.HorizontalSlider(zoom, 1f, 8f, GUILayout.Width(80f)));
                GUILayout.Label($"×{zoom}", EditorStyles.miniLabel, GUILayout.Width(20f));
                backdrop = EditorGUILayout.Popup(backdrop, Styles.Backdrops, EditorStyles.toolbarPopup, GUILayout.Width(72f));
                if (GUILayout.Button(new GUIContent("Put in the game ▾", "Which parallax backgrounds draw these houses"), EditorStyles.toolbarDropDown, GUILayout.Width(126f))) GameMenu();
            }
            else GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawTownPicker()
        {
            if (Towns.Count == 0) { GUILayout.Label("No stations in the project", EditorStyles.miniLabel); return; }
            if (town == null) town = Towns[0];
            int at = Mathf.Max(0, Towns.IndexOf(town));
            int n = EditorGUILayout.Popup(at, Towns.Select(t => t.DisplayName).ToArray(), EditorStyles.toolbarPopup, GUILayout.Width(150f));
            if (n != at) { town = Towns[n]; house = -1; centre = true; }
            if (GUILayout.Button(new GUIContent("Another street", "This town gets different houses from now on"), EditorStyles.toolbarButton, GUILayout.Width(100f)))
                EditTown(town, () => town.SetBuildings(town.BuildingKit, town.BuildingStyles, Random.Range(1, 99999)));
        }

        private void GameMenu()
        {
            GenericMenu m = new GenericMenu();
            List<(ParallaxBackgroundDef background, int layer)> uses = BuildingContent.LayersWith(kit);
            foreach ((ParallaxBackgroundDef b, int i) in uses)
            {
                string label = $"{b.name}: layer {i + 1} “{b.layers[i].name}”{(b.layers[i].enabled ? "" : " (off)")}".Replace('/', ' ');
                m.AddItem(new GUIContent(label + "/Open in the Parallax Simulator"), false, () => OpenLayer(b, i));
                m.AddItem(new GUIContent(label + (b.layers[i].enabled ? "/Turn off" : "/Turn on")), false, () =>
                {
                    Undo.RecordObject(b, "Toggle houses");
                    b.layers[i].enabled = !b.layers[i].enabled;
                    b.MarkChanged();
                    EditorUtility.SetDirty(b);
                });
            }
            if (uses.Count > 0) m.AddSeparator("");
            foreach (ParallaxBackgroundDef b in BuildingContent.Backgrounds())
            {
                ParallaxBackgroundDef bg = b;
                void Add(bool back)
                {
                    int i = BuildingContent.AddHouseLayer(bg, kit, back);
                    ShowNotification(new GUIContent($"{bg.name} draws these houses now (layer {i + 1})."));
                    OpenLayer(bg, i);
                }
                m.AddItem(new GUIContent("Add a row of houses to/" + bg.name), false, () => Add(false));
                m.AddItem(new GUIContent("Add a second row behind it to/" + bg.name), false, () => Add(true));
            }
            m.ShowAsContext();
        }

        private static void OpenLayer(ParallaxBackgroundDef b, int layer)
        {
            ParallaxSimulatorWindow.Open(b);
            GetWindow<ParallaxSimulatorWindow>().SelectedLayer = layer;
        }

        // ------------------------------------------------------------------ Which houses are shown

        private void Shuffle()
        {
            if (view == View.Town && town != null)
            {
                EditTown(town, () => town.SetBuildings(town.BuildingKit, town.BuildingStyles, Random.Range(1, 99999)));
                return;
            }
            view = View.Random;
            foreach (Lot l in lots) if (!l.keep) { l.seed = Random.Range(1, int.MaxValue); l.plan = null; }
            shownKey = 0;
            Repaint();
        }

        private bool Selected(out Lot lot)
        {
            lot = view == View.Random && house >= 0 && house < shown.Count && shown[house].Lot >= 0 ? lots[shown[house].Lot] : null;
            return lot != null;
        }

        private void NewHouse(int index)
        {
            if (view != View.Random || index < 0 || index >= shown.Count) return;
            Lot l = lots[shown[index].Lot];
            l.keep = false;
            l.seed = Random.Range(1, int.MaxValue);
            l.plan = null;
            shownKey = 0;
            Repaint();
        }

        private void SaveHouse(int index)
        {
            if (index < 0 || index >= shown.Count || view == View.Saved || shown[index].Plan == null) return;
            BuildingPlan plan = Copy(shown[index].Plan);
            if (kit.saved.Exists(s => s.LooksLike(plan))) { ShowNotification(new GUIContent("This house is saved already.")); return; }
            plan.name = $"House {kit.saved.Count + 1}";
            Edit("Save house", () => kit.saved.Add(plan));
            ShowNotification(new GUIContent($"Saved as {plan.name}. Saved houses turn up in every town."));
        }

        private static BuildingPlan Copy(BuildingPlan p) => new BuildingPlan
        {
            name = p.name, seed = p.seed, width = p.width, height = p.height, floors = p.floors, pieces = new List<BuildingPiece>(p.pieces),
        };

        private BuildingWish Wish()
        {
            BuildingPart one = onlyPicked && picked.Count == 1 ? kit.Find(picked[0]) : null;
            return one != null && one.kind != BuildingPartKind.NotSorted ? new BuildingWish { Must = one } : default;
        }

        [NonSerialized] private ParallaxLayerDef townLayer;
        [NonSerialized] private BuildingKitDef townLayerKit;
        [NonSerialized] private string townLayerIn;
        [NonSerialized] private double townLayerAt;

        /// <summary>The layer whose settings a town's street uses: the one in the game, or a normal house layer.</summary>
        private ParallaxLayerDef LayerForTowns(out string where)
        {
            // Looked up again every second: it searches the project.
            if (townLayer == null || townLayerKit != kit || EditorApplication.timeSinceStartup - townLayerAt > 1.0)
            {
                ParallaxLayerDef before = townLayerKit == kit && townLayerIn == null ? townLayer : null;
                townLayer = null;
                townLayerIn = null;
                townLayerKit = kit;
                townLayerAt = EditorApplication.timeSinceStartup;
                ParallaxBackgroundDef first = null;
                foreach ((ParallaxBackgroundDef b, int i) in BuildingContent.LayersWith(kit))
                {
                    if (!b.layers[i].townDensity || (first != null && b != first)) continue;
                    first = b; // its front row: the last one
                    townLayerIn = $"{b.name}, layer {i + 1}";
                    townLayer = b.layers[i];
                }
                if (townLayer == null)
                {
                    townLayer = before ?? BuildingContent.HouseLayer(kit);
                    townLayer.seed = 1;
                }
            }
            where = townLayerIn;
            return townLayer;
        }

        private void FreeStreet()
        {
            BuildingBaker.Destroy(atlas, sprites);
            atlas = null;
            street?.Dispose();
            street = null;
            shown.Clear();
            shownKey = 0;
        }

        /// <summary>Makes the houses for the current view again when something they depend on has changed.</summary>
        private void MakeStreet()
        {
            while (lots.Count < LotCount) lots.Add(new Lot { seed = Random.Range(1, int.MaxValue) });
            BuildingWish wish = Wish();
            int key;
            unchecked
            {
                key = kit.Version * 31 + (int)view + 1;
                key = key * 31 + (view == View.Random && wish.Must != null ? BuildingGenerator.Hash(wish.Must.id) : 0);
                if (view == View.Random) foreach (Lot l in lots) key = key * 31 + l.seed + (l.keep ? 1 : 0);
                if (view == View.Town && town != null)
                {
                    key = key * 31 + ParallaxTown.At(0f, town).Seed;
                    foreach (string s in town.BuildingStyles) key = key * 31 + BuildingGenerator.Hash(s);
                    key = key * 31 + (town.BuildingKit != null ? town.BuildingKit.GetInstanceID() + town.BuildingKit.Version : 0);
                    ParallaxLayerDef l = LayerForTowns(out _);
                    key = key * 31 + l.seed + Mathf.RoundToInt(l.gap * 7f + l.gapMax * 3f + l.townRange + l.townInside * 100f + l.townOutside * 1000f + l.blockMin * 11f + l.blockMax * 13f + l.lotMin * 17f + l.lotMax * 19f + l.edgeShare * 2300f + l.edgeGap * 23f);
                }
            }
            if (key == shownKey) return;
            FreeStreet();
            shownKey = key;

            if (view == View.Town)
            {
                if (town == null && Towns.Count > 0) town = Towns[0];
                ParallaxLayerDef layer = LayerForTowns(out _);
                BuildingKitDef k = town != null && town.BuildingKit != null ? town.BuildingKit : kit;
                street = TownStreet.ForTown(k, layer, 1f, town != null ? town.BuildingStyles : null, unchecked(ParallaxTown.At(0f, town).Seed * 31 + layer.seed));
                float left = 0f;
                foreach (TownStreet.House h in street.Houses) left = Mathf.Min(left, h.X);
                foreach (TownStreet.House h in street.Houses) shown.Add(new Shown { Plan = h.Plan, Sprite = h.Sprite, Flip = h.Flip, X = h.X - left, Lot = -1 });
                shown.Sort((a, b) => a.X.CompareTo(b.X));
                townMiddle = -left;
            }
            else
            {
                List<BuildingPlan> plans = new List<BuildingPlan>();
                if (view == View.Saved) plans.AddRange(kit.saved);
                else
                    foreach (Lot l in lots)
                    {
                        if (!l.keep || l.plan == null || !BuildingGenerator.CanUse(kit, l.plan, null)) l.plan = BuildingGenerator.Make(kit, l.seed, wish);
                        plans.Add(l.plan);
                    }
                atlas = BuildingBaker.Bake(kit, plans, sprites);
                float x = 0f;
                for (int i = 0; i < plans.Count; i++)
                {
                    if (plans[i] == null) continue;
                    shown.Add(new Shown { Plan = plans[i], Sprite = i < sprites.Count ? sprites[i] : null, X = x, Lot = view == View.Random ? i : -1 });
                    x += plans[i].width + 12f;
                }
            }
            shownWidth = 0f;
            foreach (Shown s in shown) shownWidth = Mathf.Max(shownWidth, s.X + s.Plan.width);
            if (house >= shown.Count) house = -1;
        }

        [NonSerialized] private float townMiddle;
        [NonSerialized] private bool centre; // a town just opened: start at its station

        // ------------------------------------------------------------------ Street

        private void DrawStreet(Rect r)
        {
            Event e = Event.current;
            Styles.Backdrop(r, backdrop);
            float floor = r.yMax - FootH;
            EditorGUI.DrawRect(new Rect(r.x, floor, r.width, FootH), Styles.Ground);
            EditorGUI.DrawRect(new Rect(r.x, floor, r.width, 2f), Styles.GroundEdge);

            float most = Mathf.Max(0f, shownWidth * zoom - r.width + 60f);
            if (centre && view == View.Town && shown.Count > 0) { pan = 30f + townMiddle * zoom - r.width * 0.5f; centre = false; }
            pan = Mathf.Clamp(pan, 0f, most);
            float left = r.x + (most > 0f ? 30f - pan : (r.width - shownWidth * zoom) * 0.5f);

            GUI.BeginClip(r);
            Vector2 mouse = e.mousePosition;
            int over = -1;
            float footY = floor - r.y;
            for (int i = 0; i < shown.Count; i++)
            {
                Shown s = shown[i];
                Rect h = new Rect(left - r.x + s.X * zoom, footY - s.Plan.height * zoom, s.Plan.width * zoom, s.Plan.height * zoom);
                if (h.xMax < 0f || h.x > r.width) continue;
                if (s.Sprite != null) Styles.Draw(h, s.Sprite, Color.white, s.Flip);
                DrawAnimated(s, h);
                if (showFaces) DrawHouseFaces(s.Plan, s.Flip, h, view == View.Town && town != null && town.BuildingKit != null ? town.BuildingKit : kit);
                Rect hit = new Rect(h.x, h.y, h.width, r.height - h.y);
                if (hit.Contains(mouse)) over = i;
                if (i == house) Styles.Outline(new Rect(h.x - 2f, h.y - 2f, h.width + 4f, h.height + 4f), Styles.Accent, 2f);
                else if (over == i && dragging == 0) Styles.Outline(new Rect(h.x - 1f, h.y - 1f, h.width + 2f, h.height + 2f), new Color(1f, 1f, 1f, 0.45f), 1f);
                DrawFoot(i, s, new Rect(h.x, footY + 4f, h.width, FootH - 6f));
            }
            if (view == View.Town && shown.Count > 0)
            {
                float mx = left - r.x + townMiddle * zoom;
                EditorGUI.DrawRect(new Rect(mx, 0f, 1f, footY), new Color(1f, 0.9f, 0.4f, 0.5f));
                GUI.Label(new Rect(mx + 4f, 4f, 260f, 16f), $"{(town != null ? town.DisplayName : "Town")}: the station stands here", Styles.Note);
            }
            if (shown.Count == 0)
                GUI.Label(new Rect(0f, r.height * 0.4f, r.width, 40f), view == View.Saved ? "No saved houses yet: press ★ under one you like." : "No houses yet. " + (report != null && report.Problems.Count > 0 ? report.Problems[0].Message : "Drop sprites into the sections below."), Styles.Centre);
            GUI.EndClip();

            // Info about the chosen house, top left.
            if (house >= 0 && house < shown.Count)
            {
                BuildingPlan p = shown[house].Plan;
                string text = $"{(string.IsNullOrEmpty(p.name) ? "House" : p.name)}: {(p.floors == 1 ? "1 floor" : p.floors + " floors")}, {p.width} × {p.height} px. " + string.Join(", ", p.pieces.Select(x => kit.Find(x.part)).Where(x => x != null).Select(x => x.Label).Distinct());
                GUI.Label(new Rect(r.x + 8f, r.y + (view == View.Town ? 22f : 5f), r.width - 16f, 32f), text, Styles.Note);
            }

            if (SectionDrop(r, BuildingPartKind.NotSorted)) Styles.Outline(r, Styles.Accent, 2f);
            HandleStreetMouse(r, over, left, floor);
        }

        private void DrawAnimated(Shown s, Rect h)
        {
            BuildingKitDef k = view == View.Town && town != null && town.BuildingKit != null ? town.BuildingKit : kit;
            foreach (BuildingPiece p in s.Plan.pieces)
            {
                BuildingPart part = k.Find(p.part);
                if (part == null || part.sprite == null || !part.IsAnimated) continue;
                int f = part.anim.FrameAt((float)EditorApplication.timeSinceStartup, ParallaxBackgroundDef.Hash01(s.Plan.seed, p.x));
                Sprite frame = f <= 0 || part.anim.frames[f - 1] == null ? part.sprite : part.anim.frames[f - 1];
                Styles.Draw(new Rect(h.x + (s.Flip ? s.Plan.width - p.x - p.width : p.x) * zoom, h.yMax - (p.y + p.height) * zoom, p.width * zoom, p.height * zoom), frame, BuildingBaker.Tint(k, part, p.colour), p.flip != s.Flip);
            }
        }

        /// <summary>Lock, new and save under each house.</summary>
        private void DrawFoot(int index, Shown s, Rect r)
        {
            float w = 26f, x = r.center.x - (view == View.Random ? w * 1.5f + 2f : w * 0.5f);
            Rect Next() { Rect b = new Rect(x, r.y, w, 20f); x += w + 2f; return b; }
            if (view == View.Random)
            {
                Lot l = lots[s.Lot];
                Color bg = GUI.backgroundColor;
                if (l.keep) GUI.backgroundColor = Styles.Accent;
                if (GUI.Button(Next(), Styles.Icon(l.keep ? "LockIcon-On" : "LockIcon", l.keep ? "■" : "□", l.keep ? "Locked: Shuffle leaves it alone (K)" : "Lock it: Shuffle leaves it alone (K)"), Styles.Mini)) { l.keep = !l.keep; house = index; }
                GUI.backgroundColor = bg;
                if (GUI.Button(Next(), Styles.Icon("Refresh", "↻", "Another house here (N)"), Styles.Mini)) { house = index; NewHouse(index); }
            }
            if (view != View.Saved)
            {
                if (GUI.Button(Next(), new GUIContent("★", "Save it: it turns up in every town now and then (S)"), Styles.Mini)) { house = index; SaveHouse(index); }
            }
            else if (GUI.Button(Next(), Styles.Icon("TreeEditor.Trash", "✕", "Don't keep this house (Del)"), Styles.Mini))
            {
                Edit("Remove saved house", () => kit.saved.RemoveAt(index));
                house = -1;
                GUIUtility.ExitGUI();
            }
        }

        private void HandleStreetMouse(Rect r, int over, float left, float floor)
        {
            Event e = Event.current;
            if (e.type == EventType.MouseMove && r.Contains(e.mousePosition)) Repaint();
            if (e.type == EventType.ScrollWheel && r.Contains(e.mousePosition))
            {
                if (e.control || e.command)
                {
                    float at = (e.mousePosition.x - left) / zoom;
                    zoom = Mathf.Clamp(zoom + (e.delta.y < 0f ? 1 : -1), 1, 8);
                    pan = 30f + at * zoom - (e.mousePosition.x - r.x);
                }
                else pan += (Mathf.Abs(e.delta.x) > Mathf.Abs(e.delta.y) ? e.delta.x : e.delta.y) * 24f;
                e.Use();
                Repaint();
            }
            if (e.type == EventType.MouseDown && r.Contains(e.mousePosition) && (e.button == 0 || e.button == 2))
            {
                dragging = 3;
                panned = false;
                pressedAt = e.mousePosition;
                GUI.FocusControl(null);
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && dragging == 3)
            {
                if ((e.mousePosition - pressedAt).sqrMagnitude > 16f) panned = true;
                if (panned) pan -= e.delta.x;
                e.Use();
                Repaint();
            }
            else if (e.rawType == EventType.MouseUp && dragging == 3)
            {
                dragging = 0;
                if (!panned && e.button == 0)
                {
                    house = over;
                    if (over >= 0) PickPartAt(shown[over], (e.mousePosition.x - left) / zoom - shown[over].X, (floor - e.mousePosition.y) / zoom);
                }
                Repaint();
            }
        }

        /// <summary>Clicking a house picks the part under the mouse, so its settings show.</summary>
        private void PickPartAt(Shown s, float x, float y)
        {
            if (s.Flip) x = s.Plan.width - 0.001f - x;
            for (int i = s.Plan.pieces.Count - 1; i >= 0; i--)
            {
                BuildingPiece p = s.Plan.pieces[i];
                if (x < p.x || x >= p.x + p.width || y < p.y || y >= p.y + p.height) continue;
                BuildingPart part = kit.Find(p.part);
                BuildingPixels.Image img = part != null ? BuildingPixels.Of(part.sprite) : null;
                if (img == null) continue;
                int sx = BuildingPixels.SourceColumn((int)x - p.x, p.width, img.W, part.CanStretch ? part.BorderLeft : 0, part.CanStretch ? part.BorderRight : 0, p.flip);
                int sy = Mathf.Clamp((int)y - p.y, 0, img.H - 1);
                if (img.Px[sy * img.W + sx].a < 30) continue;
                picked.Clear();
                picked.Add(part.id);
                tab = 0;
                return;
            }
        }

        private void DrawStatus(Rect r)
        {
            EditorGUI.DrawRect(r, Styles.Panel);
            string text = $"{kit.parts.Count} parts";
            if (report != null && report.Tried > 0) text += $"  ·  {Mathf.RoundToInt(100f * report.Made / report.Tried)}% of the random houses work out";
            if (view == View.Town)
            {
                LayerForTowns(out string where);
                text += where != null ? $"  ·  as in {where}" : "  ·  not in a background yet (Put in the game ▾)";
            }
            GUI.Label(new Rect(r.x + 8f, r.y + 2f, r.width * 0.5f, 16f), text, EditorStyles.miniLabel);
            GUI.Label(new Rect(r.width * 0.4f, r.y + 2f, r.width * 0.6f - 8f, 16f), "Space shuffles · click a part of a house for its settings · drag or scroll sideways · Ctrl + wheel zooms", Styles.RightMini);
        }
    }

    /// <summary>The kit asset itself: a button to the Building Maker, and the plain values for those who want them.</summary>
    [CustomEditor(typeof(BuildingKitDef))]
    internal sealed class BuildingKitEditor : UnityEditor.Editor
    {
        private bool all;

        public override void OnInspectorGUI()
        {
            BuildingKitDef kit = (BuildingKitDef)target;
            if (GUILayout.Button("Open in the Building Maker", GUILayout.Height(28f))) BuildingMakerWindow.Open(kit);
            EditorGUILayout.HelpBox($"{kit.parts.Count} parts, {kit.styles.Count} styles, {kit.saved.Count} saved houses.\nUsed by: "
                + (BuildingContent.LayersWith(kit) is var uses && uses.Count > 0 ? string.Join(", ", uses.Select(u => $"{u.background.name} (layer {u.layer + 1})")) : "no background yet"), MessageType.None);
            all = EditorGUILayout.Foldout(all, "All values", true);
            if (!all) return;
            EditorGUI.BeginChangeCheck();
            DrawDefaultInspector();
            if (EditorGUI.EndChangeCheck()) kit.MarkChanged();
        }
    }
}
