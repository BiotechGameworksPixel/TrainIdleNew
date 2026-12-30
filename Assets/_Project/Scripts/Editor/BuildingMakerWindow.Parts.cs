using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainIdle.Data;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace TrainIdle.EditorTools
{
    /// <summary>The lower half of the Building Maker: all parts by what they are, and the settings on the right.</summary>
    public sealed partial class BuildingMakerWindow
    {
        private static readonly (BuildingPartKind kind, string title, string one, string hint)[] Kinds =
        {
            (BuildingPartKind.NotSorted, "Not sorted yet", "", "Choose what each one is on the right, or drag it into its section."),
            (BuildingPartKind.GroundFloor, "Ground floors", "ground floor", "Every house starts with one."),
            (BuildingPartKind.Floor, "Upper floors", "upper floor", "Stacked on the ground floor."),
            (BuildingPartKind.RoofFloor, "Roof floors", "roof floor", "Under the roof, gables drawn on it."),
            (BuildingPartKind.Roof, "Roofs", "roof", "On top. Without any: flat tops."),
            (BuildingPartKind.Door, "Doors", "door", "One on every ground floor."),
            (BuildingPartKind.Window, "Windows", "window", "In columns on the walls."),
            (BuildingPartKind.OnWall, "On the walls", "thing on a wall", "Signs, awnings, lamps, boxes."),
            (BuildingPartKind.OnRoof, "On the roofs", "thing on a roof", "Chimneys, antennas, flags."),
            (BuildingPartKind.Beside, "Next to the house", "thing next to a house", "Barrels, fences, trees."),
            (BuildingPartKind.WholeHouse, "Whole houses", "whole house", "Finished drawings: a church."),
        };
        /// <summary>Sections up to this one stand on the left when there's room for two columns.</summary>
        private const int FirstColumn = 6;

        private const float CellW = 74f, CellH = 82f;
        private const string DragKey = "TrainIdle.BuildingParts";

        [SerializeField] private List<string> picked = new List<string>();
        [SerializeField] private int tab;
        [NonSerialized] private int shownTab = -1;
        [NonSerialized] private Vector2 paletteScroll, sideScroll;
        [NonSerialized] private string newStyle = "";
        [NonSerialized] private string pressedPart;
        [NonSerialized] private Vector2 partPressedAt;

        private static string KindName(BuildingPartKind k) => Kinds.First(x => x.kind == k).title;

        // ------------------------------------------------------------------ Palette

        private void DrawPalette(Rect r)
        {
            EditorGUI.DrawRect(r, Styles.Panel);
            float w = r.width - 16f;
            List<BuildingPart>[] groups = Kinds.Select(k => kit.parts.FindAll(p => p != null && p.kind == k.kind)).ToArray();
            int problems = report != null ? Mathf.Min(4, report.Problems.Count) : 0;

            // Wide enough: the house itself on the left, everything that is added to it on the right.
            bool two = w >= 640f;
            float half = two ? Mathf.Floor((w - 4f) * 0.5f) : w;
            float Height(int n, float width) => 24f + (n == 0 ? 42f : Mathf.Ceil(n / (float)Columns(width)) * CellH + 6f);
            Rect[] at = new Rect[Kinds.Length];
            // One place to drop everything at once, bigger while there's nothing yet.
            Rect any = new Rect(6f, problems > 0 ? problems * 22f + 8f : 5f, w - 12f, kit.parts.Count == 0 ? 60f : 24f);
            float y0 = any.yMax + 5f;
            if (groups[0].Count > 0) { at[0] = new Rect(0f, y0, w, Height(groups[0].Count, w)); y0 = at[0].yMax; }
            float left = y0, right = y0;
            for (int i = 1; i < Kinds.Length; i++)
            {
                bool second = two && i > FirstColumn;
                float h = Height(groups[i].Count, half), y = second ? right : left;
                at[i] = new Rect(second ? half + 4f : 0f, y, half, h);
                if (second) right += h; else left += h;
            }
            float total = Mathf.Max(left, right);

            paletteScroll = GUI.BeginScrollView(r, paletteScroll, new Rect(0f, 0f, w, total + 24f), false, true);
            for (int i = 0; i < problems; i++)
            {
                BuildingKitCheck.Problem p = report.Problems[i];
                Rect line = new Rect(6f, 4f + i * 22f, w - 12f, 20f);
                EditorGUI.DrawRect(line, p.Serious ? Styles.Bad : Styles.Warn);
                if (GUI.Button(line, new GUIContent("  " + p.Message + (i == 3 && report.Problems.Count > 4 ? $"  (+{report.Problems.Count - 4} more)" : ""), p.Part != null ? "Show the part" : p.Message), Styles.Problem) && p.Part != null)
                { picked.Clear(); picked.Add(p.Part); tab = 0; }
            }
            bool overAny = SectionDrop(any, BuildingPartKind.NotSorted);
            GUI.Box(any, kit.parts.Count == 0 ? "Drop your sprites, sliced sheets or a whole folder here.\nThey're sorted by their names (roof, door, window, chimney...); drag them to another section if one is wrong."
                : "Drop sprites, sliced sheets or a folder here: sorted by name. Or drop them right into a section.", Styles.Drop);
            if (overAny) Styles.Outline(any, Styles.Accent, 2f);
            for (int i = 0; i < Kinds.Length; i++)
            {
                if (i == 0 && groups[0].Count == 0) continue;
                (BuildingPartKind kind, string title, string _, string hint) = Kinds[i];
                Rect s = at[i];
                bool drop = SectionDrop(s, kind);
                EditorGUI.DrawRect(new Rect(s.x, s.y, s.width, 22f), i == 0 ? Styles.Warn : Styles.Head);
                GUI.Label(new Rect(s.x + 8f, s.y + 3f, 150f, 16f), $"{title}  {(groups[i].Count > 0 ? groups[i].Count.ToString() : "")}", EditorStyles.boldLabel);
                GUI.Label(new Rect(s.x + 150f, s.y + 4f, s.width - 180f, 16f), new GUIContent(hint, hint), Styles.Hint);
                if (GUI.Button(new Rect(s.xMax - 26f, s.y + 2f, 22f, 18f), new GUIContent("+", $"Add a sprite to {title}"), EditorStyles.miniButton)) PickSprite(kind);
                if (groups[i].Count == 0) GUI.Box(new Rect(s.x + 8f, s.y + 27f, s.width - 16f, 32f), "Drop sprites here", Styles.Drop);
                int columns = Columns(s.width);
                for (int k = 0; k < groups[i].Count; k++)
                    DrawCell(new Rect(s.x + 6f + k % columns * CellW, s.y + 26f + k / columns * CellH, CellW - 4f, CellH - 4f), groups[i][k]);
                if (drop) Styles.Outline(new Rect(s.x + 1f, s.y + 1f, s.width - 2f, s.height - 2f), Styles.Accent, 2f);
            }
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0) { picked.Clear(); GUI.FocusControl(null); Repaint(); }
            GUI.EndScrollView();
        }

        private static int Columns(float width) => Mathf.Max(1, Mathf.FloorToInt((width - 8f) / CellW));

        private void DrawCell(Rect r, BuildingPart p)
        {
            Event e = Event.current;
            bool on = picked.Contains(p.id);
            Rect pic = new Rect(r.x + 1f, r.y + 1f, r.width - 2f, 52f);
            if (e.type == EventType.Repaint)
            {
                if (on) EditorGUI.DrawRect(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), Styles.AccentSoft);
                Styles.Checker(pic, 6f);
                Color old = GUI.color;
                if (!p.enabled) GUI.color = new Color(1f, 1f, 1f, 0.3f);
                if (p.sprite != null) Styles.Fit(new Rect(pic.x + 2f, pic.y + 2f, pic.width - 4f, pic.height - 4f), p.sprite, Color.white);
                else GUI.Label(pic, "no sprite", Styles.CentreMini);
                GUI.color = old;
                Styles.Outline(pic, on ? Styles.Accent : Styles.Border, on ? 2f : 1f);
                GUI.Label(new Rect(r.x, r.y + 53f, r.width, 14f), new GUIContent(p.Label, p.Label), Styles.CellName);
                string sub = p.kind == BuildingPartKind.NotSorted ? $"{p.W}×{p.H}" : !p.enabled ? "off" : p.kind == BuildingPartKind.WholeHouse || report == null ? $"{p.W}×{p.H}" : $"in {Mathf.RoundToInt(report.Share(p.id) * 100f)}%";
                GUI.Label(new Rect(r.x, r.y + 65f, r.width, 12f), sub, Styles.CellSub);
                if (p.IsAnimated) GUI.Label(new Rect(pic.xMax - 16f, pic.y + 1f, 16f, 14f), new GUIContent("▶", "Animated"), Styles.CellSub);
            }
            if (!r.Contains(e.mousePosition)) return;
            switch (e.type)
            {
                case EventType.MouseDown when e.button == 0:
                    pressedPart = p.id;
                    facePicked = -1;
                    partPressedAt = e.mousePosition;
                    if (e.control || e.command) { if (!picked.Remove(p.id)) picked.Add(p.id); }
                    else if (!on) { picked.Clear(); picked.Add(p.id); }
                    tab = 0;
                    GUI.FocusControl(null);
                    e.Use();
                    Repaint();
                    break;
                case EventType.MouseDrag when pressedPart == p.id && (e.mousePosition - partPressedAt).sqrMagnitude > 25f:
                    DragAndDrop.PrepareStartDrag();
                    DragAndDrop.SetGenericData(DragKey, picked.ToArray());
                    DragAndDrop.objectReferences = new Object[0];
                    DragAndDrop.StartDrag(picked.Count > 1 ? $"{picked.Count} parts" : p.Label);
                    pressedPart = null;
                    e.Use();
                    break;
                case EventType.MouseUp when e.button == 0:
                    if (pressedPart == p.id && !(e.control || e.command) && picked.Count > 1) { picked.Clear(); picked.Add(p.id); Repaint(); }
                    pressedPart = null;
                    break;
                case EventType.ContextClick:
                    if (!on) { picked.Clear(); picked.Add(p.id); }
                    PartMenu();
                    e.Use();
                    break;
            }
        }

        private void PartMenu()
        {
            GenericMenu m = new GenericMenu();
            foreach ((BuildingPartKind kind, string title, string _, string _) in Kinds)
            {
                BuildingPartKind k = kind;
                if (k != BuildingPartKind.NotSorted) m.AddItem(new GUIContent("This is/" + title), picked.All(id => kit.Find(id)?.kind == k), () => SetKind(k));
            }
            m.AddItem(new GUIContent("In use"), picked.All(id => kit.Find(id)?.enabled == true), () => Edit("Toggle part", () =>
            {
                bool on = !picked.All(id => kit.Find(id)?.enabled == true);
                foreach (BuildingPart p in Picked()) p.enabled = on;
            }));
            m.AddSeparator("");
            m.AddItem(new GUIContent("Copy with the same settings"), false, () => Edit("Copy part", () =>
            {
                List<string> made = new List<string>();
                foreach (BuildingPart p in Picked().ToList())
                {
                    BuildingPart c = CopyOf(p);
                    c.name = p.Label + " copy";
                    kit.parts.Insert(kit.parts.IndexOf(p) + 1, c);
                    made.Add(c.id);
                }
                picked = made;
            }));
            m.AddItem(new GUIContent("Show the sprite in the Project window"), false, () => { BuildingPart p = Picked().FirstOrDefault(); if (p != null) EditorGUIUtility.PingObject(p.sprite); });
            m.AddItem(new GUIContent("Delete"), false, DeletePicked);
            m.ShowAsContext();
        }

        private BuildingPart CopyOf(BuildingPart p)
        {
            BuildingPart c = JsonUtility.FromJson<BuildingPart>(JsonUtility.ToJson(p));
            c.sprite = p.sprite;
            c.anim.frames = new List<Sprite>(p.anim.frames);
            c.id = kit.NewId();
            return c;
        }

        private IEnumerable<BuildingPart> Picked() => picked.Select(id => kit.Find(id)).Where(p => p != null);

        private void SetKind(BuildingPartKind kind) => Edit("Sort parts", () =>
        {
            foreach (BuildingPart p in Picked().ToList())
            {
                if (p.kind == kind) continue;
                p.kind = kind;
                if (kind == BuildingPartKind.OnRoof && p.overlap == 0) p.overlap = 3;
                if (kind == BuildingPartKind.RoofFloor) p.share = 1f;
            }
        });

        private void DeletePicked()
        {
            List<BuildingPart> list = Picked().ToList();
            if (list.Count == 0) return;
            Edit("Delete parts", () =>
            {
                foreach (BuildingPart p in list) kit.parts.Remove(p);
                foreach (BuildingPart o in kit.parts)
                    foreach (BuildingPart p in list) { o.never.Remove(p.id); o.always.Remove(p.id); }
            });
            picked.Clear();
        }

        // ------------------------------------------------------------------ Adding sprites

        private const int PickerId = 0x5EAF;
        [NonSerialized] private BuildingPartKind pickerKind;

        private void PickSprite(BuildingPartKind kind)
        {
            pickerKind = kind;
            EditorGUIUtility.ShowObjectPicker<Sprite>(null, false, "", PickerId);
        }

        private void HandlePicker()
        {
            Event e = Event.current;
            if (e.type != EventType.ExecuteCommand || e.commandName != "ObjectSelectorClosed" || EditorGUIUtility.GetObjectPickerControlID() != PickerId) return;
            if (EditorGUIUtility.GetObjectPickerObject() is Sprite s) AddSprites(new List<Sprite> { s }, pickerKind);
            e.Use();
        }

        /// <summary>Takes sprites, sheets, folders and PNG files dropped on a section, or parts dragged from another one. True while something hovers over it.</summary>
        private bool SectionDrop(Rect r, BuildingPartKind kind)
        {
            Event e = Event.current;
            if ((e.type != EventType.DragUpdated && e.type != EventType.DragPerform && e.type != EventType.Repaint) || !r.Contains(e.mousePosition)) return false;
            string[] own = DragAndDrop.GetGenericData(DragKey) as string[];
            bool files = DragAndDrop.paths.Any(p => p.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && !p.StartsWith("Assets"));
            bool sprites = DragAndDrop.objectReferences.Any(o => o is Sprite || o is Texture2D || o is DefaultAsset);
            if (own == null && !files && !sprites) return false;
            if (e.type == EventType.Repaint) return DragAndDrop.visualMode != DragAndDropVisualMode.None;
            DragAndDrop.visualMode = own != null ? DragAndDropVisualMode.Move : DragAndDropVisualMode.Copy;
            if (e.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                if (own != null)
                {
                    DragAndDrop.SetGenericData(DragKey, null);
                    picked = own.ToList();
                    if (kind != BuildingPartKind.NotSorted) SetKind(kind);
                }
                else
                {
                    List<Sprite> list = BuildingContent.SpritesIn(DragAndDrop.objectReferences);
                    if (files) list.AddRange(CopyIn(DragAndDrop.paths));
                    AddSprites(list, kind);
                }
            }
            e.Use();
            Repaint();
            return true;
        }

        /// <summary>PNG files from outside the project are copied into Art/Buildings/&lt;kit&gt;.</summary>
        private List<Sprite> CopyIn(string[] paths)
        {
            string folder = $"{BuildingContent.ArtDir}/{kit.name.Replace("Buildings_", "")}";
            BuildingContent.EnsureFolder(folder);
            List<Object> made = new List<Object>();
            foreach (string p in paths)
            {
                if (!p.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || p.StartsWith("Assets")) continue;
                string to = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{Path.GetFileName(p)}");
                File.Copy(p, to);
                AssetDatabase.ImportAsset(to, ImportAssetOptions.ForceSynchronousImport);
                made.Add(AssetDatabase.LoadAssetAtPath<Texture2D>(to));
            }
            return BuildingContent.SpritesIn(made);
        }

        private void AddSprites(List<Sprite> list, BuildingPartKind kind)
        {
            list.RemoveAll(s => s == null);
            if (list.Count == 0) { ShowNotification(new GUIContent("No sprites in there. Slice the sheet in the Sprite Editor first.")); return; }
            Edit("Add parts", () =>
            {
                picked.Clear();
                List<string> names = kit.parts.Select(p => p.name).Concat(list.Select(s => s.name)).ToList();
                foreach (Sprite s in list)
                {
                    BuildingPart p = kit.AddPart(s, kind == BuildingPartKind.NotSorted ? BuildingNames.KindOf(s.name) : kind);
                    BuildingNames.Apply(p, names);
                    picked.Add(p.id);
                }
                // "Wall_Brick" and no ground floor anywhere: the walls are used for both.
                if (kind != BuildingPartKind.NotSorted || kit.parts.Exists(p => p.kind == BuildingPartKind.GroundFloor)) return;
                foreach (BuildingPart p in Picked().Where(p => p.kind == BuildingPartKind.Floor).ToList())
                {
                    BuildingPart upper = CopyOf(p);
                    p.kind = BuildingPartKind.GroundFloor;
                    kit.parts.Add(upper);
                    picked.Add(upper.id);
                }
            });
            report = null; // the old check knows nothing about them
            tab = 0;
        }

        // ------------------------------------------------------------------ Right side

        private void DrawSide(Rect r)
        {
            HandlePicker();
            EditorGUI.DrawRect(r, Styles.Panel);
            GUILayout.BeginArea(new Rect(r.x + 6f, r.y + 4f, r.width - 10f, r.height - 6f));
            int now = GUILayout.Toolbar(tab, new[] { "Part", "House", "Towns" }, GUILayout.Height(22f));
            if (now != tab || shownTab != now) { tab = shownTab = now; sideScroll = Vector2.zero; }
            sideScroll = EditorGUILayout.BeginScrollView(sideScroll, false, true, GUIStyle.none, GUI.skin.verticalScrollbar, GUI.skin.scrollView);
            GUILayout.BeginVertical(GUILayout.Width(SideInner));
            float label = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 124f;
            if (tab == 0) DrawPartTab();
            else if (tab == 1) DrawHouseTab();
            else DrawTownsTab();
            EditorGUIUtility.labelWidth = label;
            GUILayout.Space(20f);
            GUILayout.EndVertical();
            EditorGUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        /// <summary>Room for the settings on the right, beside the scrollbar.</summary>
        private float SideInner => sideW - 32f;

        private void DrawPartTab()
        {
            List<BuildingPart> list = Picked().ToList();
            GUILayout.Space(4f);
            if (list.Count == 0)
            {
                GUILayout.Label("Drop sprites into the sections on the left, then click one here to say how it's used. Clicking a part of a house in the street works too.", Styles.Wrap);
                return;
            }
            if (list.Count > 1)
            {
                GUILayout.Label($"{list.Count} parts", EditorStyles.boldLabel);
                DrawKindButtons(list);
                if (list.All(o => o.SitsOnFace)) DrawFaceChoice(list);
                DrawStyles(list);
                GUILayout.Space(8f);
                if (GUILayout.Button("Delete these parts")) DeletePicked();
                return;
            }

            BuildingPart p = list[0];
            GUILayout.BeginHorizontal();
            Rect pic = GUILayoutUtility.GetRect(84f, 84f, GUILayout.Width(84f), GUILayout.Height(84f));
            Styles.Checker(pic, 7f);
            if (p.sprite != null) Styles.Fit(new Rect(pic.x + 3f, pic.y + 3f, pic.width - 6f, pic.height - 6f), p.sprite, Color.white);
            Styles.Outline(pic, Styles.Border, 1f);
            GUILayout.Space(4f);
            GUILayout.BeginVertical();
            string name = EditorGUILayout.DelayedTextField(p.name);
            if (name != p.name) Edit("Rename part", () => p.name = name);
            Sprite sprite = (Sprite)EditorGUILayout.ObjectField(p.sprite, typeof(Sprite), false, GUILayout.Height(18f));
            if (sprite != p.sprite) Edit("Change sprite", () => p.sprite = sprite);
            GUILayout.Label(p.sprite != null ? $"{p.W} × {p.H} pixels" : "Choose a sprite", Styles.Hint);
            GUILayout.BeginHorizontal();
            bool on = GUILayout.Toggle(p.enabled, new GUIContent("In use", "Off: stays in the kit but no house gets it"));
            if (on != p.enabled) Edit("Toggle part", () => p.enabled = on);
            if (GUILayout.Button(new GUIContent("Delete", "Take it out of the kit (the sprite stays in the project)"), EditorStyles.miniButton, GUILayout.Width(54f))) { DeletePicked(); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();

            foreach (BuildingKitCheck.Problem problem in report != null ? report.Problems : new List<BuildingKitCheck.Problem>())
                if (problem.Part == p.id) EditorGUILayout.HelpBox(problem.Message, MessageType.Warning);

            DrawKindButtons(list);
            if (p.kind == BuildingPartKind.NotSorted) return;

            bool extra = p.kind == BuildingPartKind.OnRoof || p.kind == BuildingPartKind.OnWall || p.kind == BuildingPartKind.Beside;
            if (extra)
            {
                Slide("Houses with one", "Of the houses it goes with", p.share, 0f, 1f, v => p.share = v, v => $"{Mathf.RoundToInt(v * 100f)}%");
            }
            else
            {
                Slide("How often", "Compared to the others of its kind: 2 = twice as often", p.often, 0f, 4f, v => p.often = Mathf.Round(v * 10f) / 10f, v => v <= 0f ? "never" : $"×{v:0.#}");
            }
            if (report != null && p.kind != BuildingPartKind.WholeHouse) GUILayout.Label($"In {Mathf.RoundToInt(report.Share(p.id) * 100f)}% of all houses.", Styles.Hint);

            if (p.kind == BuildingPartKind.RoofFloor) Slide("Houses with one", "Of the houses it goes with. The others get their roof right on the last floor", p.share, 0f, 1f, v => p.share = v, v => $"{Mathf.RoundToInt(v * 100f)}%");

            if (p.IsWall) DrawFaces(p);
            DrawStyles(list);
            GUILayout.Space(6f);
            GUILayout.Label("Settings", EditorStyles.boldLabel);
            if (p.SitsOnFace) DrawFaceChoice(list);
            if (p.kind == BuildingPartKind.Door || p.kind == BuildingPartKind.OnWall)
                Whole("May stick out", "On walls with marked faces: pixels it may reach past its face on each side (a canopy)", p.overhang, 0, 20, v => p.overhang = v);
            switch (p.kind)
            {
                case BuildingPartKind.GroundFloor:
                case BuildingPartKind.Floor:
                case BuildingPartKind.RoofFloor:
                case BuildingPartKind.Roof:
                    DrawWidth(p);
                    if (p.kind == BuildingPartKind.Roof) Tick("Needs a roof floor", "On: only on houses with a roof floor (a gable roof that is open underneath)", p.needsRoofFloor, v => p.needsRoofFloor = v);
                    if (p.kind == BuildingPartKind.Roof) Whole("Sticks out", "Pixels past the wall on each side (roofs that repeat, or one-piece roofs on walls that repeat)", p.overhang, 0, 30, v => p.overhang = v);
                    if (p.kind != BuildingPartKind.GroundFloor) Whole("Overlaps below", "Pixels it covers of the part under it", p.overlap, 0, 30, v => p.overlap = v);
                    FloorsRow(p);
                    if (p.IsWall)
                    {
                        Tick("Gets windows", "Off when the windows are already drawn on it", p.takesWindows, v => p.takesWindows = v);
                        if (p.kind == BuildingPartKind.GroundFloor) Tick("Gets a door", "Off when the door is already drawn on it", p.takesDoor, v => p.takesDoor = v);
                        Whole("Edge kept free", "Windows and doors keep this many pixels from its sides", p.sideMargin, 0, 40, v => p.sideMargin = v);
                        Tick("Centre windows", "Halfway up the wall. Off: set how high they sit", p.windowHeight < 0, v => p.windowHeight = v ? -1 : 8);
                        if (p.windowHeight >= 0) Whole("Window height", "Pixels from the wall's bottom to the window", p.windowHeight, 0, 80, v => p.windowHeight = v);
                    }
                    break;
                case BuildingPartKind.OnWall:
                    Choice("Place", p.spot, new[] { "Over the door", "Beside the door", "Under windows", "Anywhere", "At the side edge" }, v => p.spot = v);
                    if (p.spot == BuildingWallSpot.UnderWindows || p.spot == BuildingWallSpot.Anywhere) Whole("At most", "On one house (0 = no limit)", p.most, 0, 20, v => p.most = v);
                    Whole("Overlap", "Pixels it covers of the door, window or wall it hangs on", p.overlap, 0, 20, v => p.overlap = v);
                    Whole("Move up", "Pixels up (or down)", p.raise, -20, 20, v => p.raise = v);
                    break;
                case BuildingPartKind.OnRoof:
                    Tick("Behind the roof", "A chimney: the roof covers its foot. Off: stands in front (a flag, an antenna)", p.behindRoof, v => p.behindRoof = v);
                    Whole("Sinks in", "Pixels its foot goes into the roof", p.overlap, 0, 20, v => p.overlap = v);
                    Whole("At most", "On one house (0 = up to 2)", p.most, 0, 6, v => p.most = v);
                    break;
                case BuildingPartKind.Beside:
                    Whole("Overlap", "Pixels it stands in front of the house", p.overlap, 0, 30, v => p.overlap = v);
                    break;
                case BuildingPartKind.WholeHouse:
                    Tick("One per town", "A church, a town hall: never two in one town", p.onePerTown, v => p.onePerTown = v);
                    GUILayout.Label("House ▸ Whole houses sets how often they turn up.", Styles.Hint);
                    break;
            }
            if (p.canFlip && !p.Mirrors) GUILayout.Label(p.IsWall ? "Never mirrored: its faces are marked." : "Never mirrored: it's drawn for one face.", Styles.Hint);
            else Tick("May be mirrored", "Off for signs with text", p.canFlip, v => p.canFlip = v);
            Choice("Colour", p.colour, new[] { "As drawn", "One of the wall colours", "One of the roof colours", "One of the detail colours" }, v => p.colour = v);
            DrawAnimation(p);
            if (p.kind != BuildingPartKind.WholeHouse) DrawGoesWith(p);
        }

        private void DrawKindButtons(List<BuildingPart> list)
        {
            GUILayout.Space(6f);
            GUILayout.Label("What is it?", EditorStyles.boldLabel);
            for (int row = 0; 1 + row * 3 < Kinds.Length; row++)
            {
                GUILayout.BeginHorizontal();
                for (int i = 0; i < 3 && 1 + row * 3 + i < Kinds.Length; i++)
                {
                    (BuildingPartKind kind, string title, string _, string hint) = Kinds[1 + row * 3 + i];
                    Color bg = GUI.backgroundColor;
                    if (list.All(p => p.kind == kind)) GUI.backgroundColor = Styles.Accent;
                    if (GUILayout.Button(new GUIContent(title, hint), EditorStyles.miniButton, GUILayout.Width((SideInner - 14f) / 3f))) SetKind(kind);
                    GUI.backgroundColor = bg;
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(4f);
        }

        // ------------------------------------------------------------------ Styles and "goes with"

        private void DrawStyles(List<BuildingPart> list)
        {
            GUILayout.Space(4f);
            GUILayout.Label(new GUIContent("Styles", "Parts go together when they share a style. A part without any goes with everything."), EditorStyles.boldLabel);
            float w = SideInner - 8f, x = 0f;
            GUILayout.BeginHorizontal();
            foreach (string style in kit.styles.ToList())
            {
                string s = style;
                bool all = list.All(p => p.styles.Contains(s)), some = list.Any(p => p.styles.Contains(s));
                float need = Styles.Chip.CalcSize(new GUIContent(s)).x + 6f;
                if (x + need > w) { GUILayout.FlexibleSpace(); GUILayout.EndHorizontal(); GUILayout.BeginHorizontal(); x = 0f; }
                x += need;
                Color bg = GUI.backgroundColor;
                if (all) GUI.backgroundColor = Styles.Accent; else if (some) GUI.backgroundColor = Styles.AccentSoft;
                if (GUILayout.Button(s, Styles.Chip, GUILayout.ExpandWidth(false)))
                    Edit("Change styles", () => { foreach (BuildingPart p in list) { p.styles.Remove(s); if (!all) p.styles.Add(s); } });
                GUI.backgroundColor = bg;
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            newStyle = EditorGUILayout.TextField(newStyle, GUILayout.Width(120f));
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(newStyle)))
                if (GUILayout.Button(new GUIContent("Add style", "A new style, given to the chosen parts"), EditorStyles.miniButton, GUILayout.Width(70f)))
                {
                    string s = newStyle.Trim();
                    Edit("Add style", () =>
                    {
                        if (!kit.styles.Exists(o => string.Equals(o, s, StringComparison.OrdinalIgnoreCase))) kit.styles.Add(s);
                        foreach (BuildingPart p in list) if (!p.styles.Contains(s)) p.styles.Add(s);
                    });
                    newStyle = "";
                    GUI.FocusControl(null);
                }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            if (list.Count == 1 && list[0].styles.Count == 0) GUILayout.Label("No style: goes with everything.", Styles.Hint);
        }

        /// <summary>Every other part as a small picture: green goes with this one, red doesn't. A click switches a pair by hand.</summary>
        private void DrawGoesWith(BuildingPart p)
        {
            GUILayout.Space(8f);
            GUILayout.Label("Goes with", EditorStyles.boldLabel);
            GUILayout.Label("Click a part to allow or forbid it with this one. A dot marks what you set by hand; the rest follows the styles.", Styles.HintWrap);
            const float cell = 46f;
            int columns = Mathf.Max(3, Mathf.FloorToInt((SideInner - 4f) / cell));
            foreach ((BuildingPartKind kind, string title, string _, string _) in Kinds)
            {
                if (kind == BuildingPartKind.NotSorted || kind == BuildingPartKind.WholeHouse || kind == p.kind && kind != BuildingPartKind.Floor) continue;
                List<BuildingPart> others = kit.parts.FindAll(o => o != null && o.kind == kind && o != p);
                if (others.Count == 0) continue;
                GUILayout.BeginHorizontal();
                GUILayout.Label(title, Styles.Hint);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(new GUIContent("all", "Goes with all of them"), EditorStyles.miniButtonLeft, GUILayout.Width(30f))) Edit("Allow all", () => { foreach (BuildingPart o in others) BuildingKitDef.SetPair(p, o, true); });
                if (GUILayout.Button(new GUIContent("none", "Goes with none of them"), EditorStyles.miniButtonMid, GUILayout.Width(38f))) Edit("Forbid all", () => { foreach (BuildingPart o in others) BuildingKitDef.SetPair(p, o, false); });
                if (GUILayout.Button(new GUIContent("by style", "Forget what was set by hand"), EditorStyles.miniButtonRight, GUILayout.Width(54f)))
                    Edit("Follow styles", () => { foreach (BuildingPart o in others) { p.never.Remove(o.id); p.always.Remove(o.id); o.never.Remove(p.id); o.always.Remove(p.id); } });
                GUILayout.EndHorizontal();
                int rows = Mathf.CeilToInt(others.Count / (float)columns);
                Rect area = GUILayoutUtility.GetRect(columns * cell, rows * cell);
                for (int i = 0; i < others.Count; i++)
                {
                    BuildingPart o = others[i];
                    Rect r = new Rect(area.x + i % columns * cell, area.y + i / columns * cell, cell - 4f, cell - 4f);
                    bool together = BuildingKitDef.GoTogether(p, o);
                    string why = BuildingKitCheck.WhyNot(kit, p, o);
                    bool byHand = p.never.Contains(o.id) || o.never.Contains(p.id) || p.always.Contains(o.id) || o.always.Contains(p.id);
                    Color edge = !together ? Styles.No : why != null ? Styles.Maybe : Styles.Yes;
                    Styles.Checker(r, 5f);
                    Color old = GUI.color;
                    if (!together) GUI.color = new Color(1f, 1f, 1f, 0.35f);
                    if (o.sprite != null) Styles.Fit(new Rect(r.x + 3f, r.y + 3f, r.width - 6f, r.height - 6f), o.sprite, Color.white);
                    GUI.color = old;
                    Styles.Outline(r, edge, 2f);
                    if (byHand) EditorGUI.DrawRect(new Rect(r.xMax - 8f, r.y + 3f, 5f, 5f), Color.white);
                    if (GUI.Button(r, new GUIContent("", $"{o.Label}: {(why ?? "goes together.")}{(byHand ? " Set by hand." : "")}"), GUIStyle.none))
                        Edit("Change what goes together", () => BuildingKitDef.SetPair(p, o, !together));
                }
                GUILayout.Space(2f);
            }
        }

        // ------------------------------------------------------------------ Parts of the part tab

        private void DrawWidth(BuildingPart p)
        {
            Choice("Width", p.width, new[] { "One piece, as drawn", "Repeats its middle", "Pieces side by side" }, v => p.width = v);
            if (p.width == BuildingPartWidth.RepeatMiddle)
            {
                GUILayout.BeginHorizontal();
                EditorGUILayout.PrefixLabel(new GUIContent("Edges that stay", "Pixels at the left and right that are drawn once; what's between them repeats. Taken from the sprite's borders unless you change them here."));
                int l = EditorGUILayout.DelayedIntField(p.BorderLeft, GUILayout.Width(40f)), r = EditorGUILayout.DelayedIntField(p.BorderRight, GUILayout.Width(40f));
                if (l != p.BorderLeft) Edit("Edges", () => p.edgeLeft = Mathf.Clamp(l, 0, p.W));
                if (r != p.BorderRight) Edit("Edges", () => p.edgeRight = Mathf.Clamp(r, 0, p.W));
                GUILayout.Label($"middle: {Mathf.Max(0, p.W - p.BorderLeft - p.BorderRight)} px", Styles.Hint);
                GUILayout.EndHorizontal();
                if (!p.CanStretch) EditorGUILayout.HelpBox("Nothing is left between the edges to repeat: it's used as one piece.", MessageType.Warning);
            }
            else if (p.width == BuildingPartWidth.SideBySide)
            {
                Choice("Place in the row", p.rowPlace, new[] { "Anywhere", "Only in between", "At both ends (mirrored right)", "Left end", "Right end" }, v => p.rowPlace = v);
                Whole("At most", "In one row (0 = no limit): a piece with a drawn door", p.most, 0, 20, v => p.most = v);
                GUILayout.Label("Rows are made of pieces with the same height.", Styles.Hint);
            }
        }

        private void FloorsRow(BuildingPart p)
        {
            GUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel(new GUIContent("Houses with", "Only used on houses this high (ground floor counts)"));
            float lo = p.minFloors, hi = Mathf.Min(p.maxFloors, 12);
            EditorGUILayout.MinMaxSlider(ref lo, ref hi, 1f, 12f);
            int a = Mathf.RoundToInt(lo), b = Mathf.RoundToInt(hi);
            GUILayout.Label(a == b ? $"{a} floor{(a == 1 ? "" : "s")}" : b >= 12 ? (a == 1 ? "any height" : $"{a}+ floors") : $"{a}–{b} floors", GUILayout.Width(70f));
            GUILayout.EndHorizontal();
            int most = b >= 12 ? 20 : b;
            if (a != p.minFloors || (most != p.maxFloors && !(p.maxFloors > 12 && most == 20))) Edit("Floors", () => { p.minFloors = a; p.maxFloors = most; });
        }

        private void DrawAnimation(BuildingPart p)
        {
            GUILayout.Space(4f);
            GUILayout.Label(new GUIContent("Animation", "The sprite above is frame 1. Drop the other frames here: smoke, a flag, a blinking sign."), EditorStyles.boldLabel);
            for (int i = 0; i < p.anim.frames.Count; i++)
            {
                GUILayout.BeginHorizontal();
                int at = i;
                Sprite f = (Sprite)EditorGUILayout.ObjectField($"Frame {i + 2}", p.anim.frames[i], typeof(Sprite), false, GUILayout.Height(18f));
                if (f != p.anim.frames[i]) Edit("Change frame", () => p.anim.frames[at] = f);
                bool gone = GUILayout.Button("−", EditorStyles.miniButton, GUILayout.Width(22f));
                GUILayout.EndHorizontal();
                if (gone) { Edit("Remove frame", () => p.anim.frames.RemoveAt(at)); GUIUtility.ExitGUI(); }
            }
            Rect box = GUILayoutUtility.GetRect(10f, 22f, GUILayout.ExpandWidth(true));
            GUI.Box(box, p.anim.frames.Count == 0 ? "Drop frames here to animate it" : "Drop more frames here", Styles.Drop);
            Event e = Event.current;
            if ((e.type == EventType.DragUpdated || e.type == EventType.DragPerform) && box.Contains(e.mousePosition) && DragAndDrop.objectReferences.Any(o => o is Sprite || o is Texture2D))
            {
                DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                if (e.type == EventType.DragPerform)
                {
                    DragAndDrop.AcceptDrag();
                    List<Sprite> frames = BuildingContent.SpritesIn(DragAndDrop.objectReferences);
                    frames.Remove(p.sprite);
                    Edit("Add frames", () => p.anim.frames.AddRange(frames));
                }
                e.Use();
            }
            if (p.anim.frames.Count == 0) return;
            Slide("Speed", "Frames per second", p.anim.fps, 0f, 24f, v => p.anim.fps = Mathf.Round(v * 2f) * 0.5f, v => $"{v:0.#} fps");
            Tick("Back and forth", "1-2-3-2-1 instead of 1-2-3-1-2-3", p.anim.pingPong, v => p.anim.pingPong = v);
        }

        // ------------------------------------------------------------------ House tab

        private void DrawHouseTab()
        {
            GUILayout.Space(4f);
            GUILayout.Label("Size", EditorStyles.boldLabel);
            Range("Floors", "With the ground floor", kit.minFloors, kit.maxFloors, 1, 12, (a, b) => { kit.minFloors = a; kit.maxFloors = b; }, "");
            if (kit.parts.Exists(p => p != null && p.kind == BuildingPartKind.RoofFloor)) GUILayout.Label("The roof floor comes on top of these.", Styles.Hint);
            Slide("Mostly", "How the heights are spread between the two numbers above", kit.height, 0f, 1f, v => kit.height = v, v => v < 0.35f ? "low" : v > 0.65f ? "high" : "mixed");
            Range("Wall width", "For walls that repeat their middle or are made of pieces side by side", kit.minWidth, kit.maxWidth, 8, 240, (a, b) => { kit.minWidth = a; kit.maxWidth = b; }, " px");
            Tick("Highest in the middle", "The middle of town gets the highest houses, its edge the lowest", kit.tallInTheMiddle, v => kit.tallInTheMiddle = v);
            Whole("Floors step in", "An upper floor may be this many pixels narrower on each side", kit.maxStep, 0, 40, v => kit.maxStep = v);
            Whole("Roofs stick out", "A one-piece roof may be this many pixels wider on each side", kit.maxOverhang, 0, 60, v => kit.maxOverhang = v);

            GUILayout.Space(8f);
            GUILayout.Label("Look", EditorStyles.boldLabel);
            Tick("Same upper floors", "All upper floors of a house use one part", kit.sameFloors, v => kit.sameFloors = v);
            Tick("Same windows", "All windows of a house are the same", kit.sameWindows, v => kit.sameWindows = v);
            Slide("Windows", "How many of the possible columns are used", kit.windowDensity, 0f, 1f, v => kit.windowDensity = v, v => v < 0.3f ? "few" : v > 0.7f ? "many" : "some");
            Whole("Between windows", "Pixels at least", kit.windowGap, 0, 40, v => kit.windowGap = v);

            GUILayout.Space(8f);
            GUILayout.Label("Mixed in along a street", EditorStyles.boldLabel);
            Slide("Saved houses", "Share of the houses in a town that are ones you saved", kit.savedHouses, 0f, 1f, v => kit.savedHouses = v, v => $"{Mathf.RoundToInt(v * 100f)}%");
            Slide("Whole houses", "Share that are finished drawings (church, water tower)", kit.wholeHouses, 0f, 1f, v => kit.wholeHouses = v, v => $"{Mathf.RoundToInt(v * 100f)}%");

            GUILayout.Space(8f);
            Colours("Wall colours", kit.wallColours);
            Colours("Roof colours", kit.roofColours);
            Colours("Detail colours", kit.detailColours);

            GUILayout.Space(8f);
            GUILayout.Label("Styles", EditorStyles.boldLabel);
            for (int i = 0; i < kit.styles.Count; i++)
            {
                int at = i;
                string old = kit.styles[i];
                GUILayout.BeginHorizontal();
                string s = EditorGUILayout.DelayedTextField(old);
                GUILayout.Label($"{kit.parts.Count(p => p != null && p.styles.Contains(old))} parts", Styles.Hint, GUILayout.Width(54f));
                bool gone = GUILayout.Button(new GUIContent("−", "Remove the style from every part"), EditorStyles.miniButton, GUILayout.Width(22f));
                GUILayout.EndHorizontal();
                if (!string.IsNullOrWhiteSpace(s) && s != old && !kit.styles.Contains(s.Trim()))
                    Edit("Rename style", () => { kit.styles[at] = s.Trim(); foreach (BuildingPart p in kit.parts) { int k = p.styles.IndexOf(old); if (k >= 0) p.styles[k] = s.Trim(); } });
                if (gone) { Edit("Remove style", () => { kit.styles.RemoveAt(at); foreach (BuildingPart p in kit.parts) p.styles.Remove(old); }); GUIUtility.ExitGUI(); }
            }
            GUILayout.Label("New ones: Part ▸ Styles ▸ Add style.", Styles.Hint);
        }

        private void Colours(string title, List<Color> list)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(new GUIContent(title, "Each house picks one; parts say which list tints them. White = as drawn."), GUILayout.Width(90f));
            for (int i = 0; i < list.Count; i++)
            {
                int at = i;
                Color c = EditorGUILayout.ColorField(GUIContent.none, list[i], false, false, false, GUILayout.Width(26f));
                if (c != list[i]) Edit("Change colour", () => list[at] = c);
            }
            if (GUILayout.Button(new GUIContent("+", "Add a colour"), EditorStyles.miniButton, GUILayout.Width(20f))) Edit("Add colour", () => list.Add(Color.white));
            using (new EditorGUI.DisabledScope(list.Count == 0))
                if (GUILayout.Button(new GUIContent("−", "Remove the last colour"), EditorStyles.miniButton, GUILayout.Width(20f))) Edit("Remove colour", () => list.RemoveAt(list.Count - 1));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        // ------------------------------------------------------------------ Towns tab

        private void EditTown(StationDef t, Action change)
        {
            if (t == null) return;
            Undo.RecordObject(t, "Change town houses");
            change();
            EditorUtility.SetDirty(t);
            shownKey = 0;
            Repaint();
        }

        private void DrawTownsTab()
        {
            GUILayout.Space(4f);
            GUILayout.Label("Every town keeps its own street. Pick the styles that suit it, or give it another kit.", Styles.Wrap);
            DrawGrowth();
            foreach (StationDef t in Towns)
            {
                GUILayout.Space(6f);
                GUILayout.BeginHorizontal();
                Color bg = GUI.backgroundColor;
                if (view == View.Town && town == t) GUI.backgroundColor = Styles.Accent;
                if (GUILayout.Button(new GUIContent(t.DisplayName, "Show its street"), EditorStyles.miniButton, GUILayout.Width(130f))) { town = t; view = View.Town; house = -1; centre = true; }
                GUI.backgroundColor = bg;
                GUILayout.Label(t.TownTraitNames, Styles.Hint);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(new GUIContent("Another street", "Different houses from now on"), EditorStyles.miniButton, GUILayout.Width(92f)))
                { town = t; view = View.Town; EditTown(t, () => t.SetBuildings(t.BuildingKit, t.BuildingStyles, Random.Range(1, 99999))); }
                GUILayout.EndHorizontal();

                BuildingKitDef k = t.BuildingKit != null ? t.BuildingKit : kit;
                GUILayout.BeginHorizontal();
                foreach (string style in k.styles)
                {
                    string s = style;
                    bool on = t.BuildingStyles.Contains(s);
                    if (on) GUI.backgroundColor = Styles.Accent;
                    if (GUILayout.Button(new GUIContent(s, t.BuildingStyles.Count == 0 ? "All styles are used. Click to use only this one." : on ? "Used here" : "Not used here"), Styles.Chip, GUILayout.ExpandWidth(false)))
                        EditTown(t, () =>
                        {
                            List<string> list = t.BuildingStyles.ToList();
                            if (!list.Remove(s)) list.Add(s);
                            t.SetBuildings(t.BuildingKit, list, t.BuildingSeed);
                        });
                    GUI.backgroundColor = bg;
                }
                if (t.BuildingStyles.Count == 0) GUILayout.Label("all styles", Styles.Hint);
                GUILayout.FlexibleSpace();
                BuildingKitDef nk = (BuildingKitDef)EditorGUILayout.ObjectField(t.BuildingKit, typeof(BuildingKitDef), false, GUILayout.Width(110f));
                if (nk != t.BuildingKit) EditTown(t, () => t.SetBuildings(nk, t.BuildingStyles, t.BuildingSeed));
                GUILayout.EndHorizontal();
            }
        }

        [NonSerialized] private List<(ParallaxBackgroundDef background, int layer)> uses;
        [NonSerialized] private BuildingKitDef usesOf;
        [NonSerialized] private double usesAt;

        /// <summary>One switch for every row of houses this kit has in the game.</summary>
        private void DrawGrowth()
        {
            if (Event.current.type == EventType.Layout && (uses == null || usesOf != kit || EditorApplication.timeSinceStartup - usesAt > 1.0))
            {
                uses = BuildingContent.LayersWith(kit);
                usesOf = kit;
                usesAt = EditorApplication.timeSinceStartup;
            }
            if (uses == null) return;
            if (uses.Count == 0) { GUILayout.Label("Not in the game yet: Put in the game ▾, top right.", Styles.HintWrap); return; }
            bool on = uses.All(u => u.layer < u.background.layers.Count && u.background.layers[u.layer].growWithTown);
            bool now = GUILayout.Toggle(on, new GUIContent("Towns grow with their level", "A new town is a few houses around its station. Every town level adds houses and spreads them further out, until all of them stand at the highest level."));
            if (now == on) return;
            foreach ((ParallaxBackgroundDef b, int i) in uses)
            {
                Undo.RecordObject(b, "Towns grow");
                b.layers[i].growWithTown = now;
                b.MarkChanged();
                EditorUtility.SetDirty(b);
            }
        }

        // ------------------------------------------------------------------ Rows

        private void Slide(string label, string tip, float value, float min, float max, Action<float> set, Func<float, string> text)
        {
            GUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel(new GUIContent(label, tip));
            float v = GUILayout.HorizontalSlider(value, min, max, GUILayout.MinWidth(80f));
            GUILayout.Label(text(value), GUILayout.Width(52f));
            GUILayout.EndHorizontal();
            if (!Mathf.Approximately(v, value)) Edit(label, () => set(v));
        }

        private void Whole(string label, string tip, int value, int min, int max, Action<int> set)
        {
            int v = EditorGUILayout.IntSlider(new GUIContent(label, tip), Mathf.Clamp(value, min, max), min, max);
            if (v != value && v != Mathf.Clamp(value, min, max)) Edit(label, () => set(v));
        }

        private void Tick(string label, string tip, bool value, Action<bool> set)
        {
            bool v = EditorGUILayout.Toggle(new GUIContent(label, tip), value);
            if (v != value) Edit(label, () => set(v));
        }

        private void Choice<T>(string label, T value, string[] names, Action<T> set) where T : Enum
        {
            int at = Convert.ToInt32(value);
            int v = EditorGUILayout.Popup(new GUIContent(label), at, names.Select(n => new GUIContent(n)).ToArray());
            if (v != at) Edit(label, () => set((T)Enum.ToObject(typeof(T), v)));
        }

        private void Range(string label, string tip, int lo, int hi, int min, int max, Action<int, int> set, string unit)
        {
            GUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel(new GUIContent(label, tip));
            float a = lo, b = hi;
            EditorGUILayout.MinMaxSlider(ref a, ref b, min, max);
            int na = Mathf.RoundToInt(a), nb = Mathf.RoundToInt(b);
            GUILayout.Label($"{lo}–{hi}{unit}", GUILayout.Width(62f));
            GUILayout.EndHorizontal();
            if (na != lo || nb != hi) Edit(label, () => set(na, Mathf.Max(na, nb)));
        }

        // ------------------------------------------------------------------ Look

        private static class Styles
        {
            public static readonly Color Accent = new Color(0.27f, 0.56f, 0.95f), AccentSoft = new Color(0.27f, 0.56f, 0.95f, 0.35f);
            public static readonly Color Yes = new Color(0.36f, 0.72f, 0.38f), No = new Color(0.80f, 0.32f, 0.28f), Maybe = new Color(0.86f, 0.68f, 0.26f);
            public static readonly Color Ground = new Color(0.47f, 0.40f, 0.24f), GroundEdge = new Color(0.62f, 0.53f, 0.30f);
            public static readonly string[] Backdrops = { "Evening", "Day", "Dark", "Checker" };
            public static Color Panel, Head, Border, Warn, Bad;
            public static GUIStyle Big, Wrap, Hint, HintWrap, Note, Centre, CentreMini, RightMini, CellName, CellSub, Drop, Problem, Chip, Mini;
            private static readonly Dictionary<string, GUIContent> Icons = new Dictionary<string, GUIContent>();
            private static Texture2D checker, sky;
            private static int skyShown = -1;
            private static bool ready;

            public static void Ensure()
            {
                if (ready && Big != null) return;
                ready = true;
                bool dark = EditorGUIUtility.isProSkin;
                Panel = dark ? new Color(0.20f, 0.20f, 0.21f) : new Color(0.80f, 0.80f, 0.80f);
                Head = dark ? new Color(0.25f, 0.25f, 0.27f) : new Color(0.72f, 0.72f, 0.73f);
                Border = dark ? new Color(0.12f, 0.12f, 0.12f) : new Color(0.55f, 0.55f, 0.55f);
                Warn = dark ? new Color(0.42f, 0.34f, 0.14f) : new Color(0.98f, 0.88f, 0.56f);
                Bad = dark ? new Color(0.45f, 0.20f, 0.18f) : new Color(0.98f, 0.70f, 0.66f);
                Color soft = dark ? new Color(0.66f, 0.66f, 0.68f) : new Color(0.32f, 0.32f, 0.34f);
                Big = new GUIStyle(EditorStyles.boldLabel) { fontSize = 16 };
                Wrap = new GUIStyle(EditorStyles.label) { wordWrap = true };
                Hint = new GUIStyle(EditorStyles.miniLabel) { wordWrap = false, normal = { textColor = soft } };
                HintWrap = new GUIStyle(Hint) { wordWrap = true };
                Note = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true, normal = { textColor = new Color(1f, 1f, 1f, 0.92f) } };
                Centre = new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true, normal = { textColor = Color.white } };
                CentreMini = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter };
                RightMini = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleRight, normal = { textColor = soft } };
                CellName = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.UpperCenter, clipping = TextClipping.Clip };
                CellSub = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.UpperCenter, fontSize = 9, normal = { textColor = soft } };
                Drop = new GUIStyle(EditorStyles.helpBox) { alignment = TextAnchor.MiddleCenter, fontSize = 11 };
                Problem = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
                Chip = new GUIStyle(EditorStyles.miniButton) { padding = new RectOffset(8, 8, 2, 2), margin = new RectOffset(2, 2, 2, 2), fixedHeight = 0f };
                Mini = new GUIStyle(EditorStyles.miniButton) { padding = new RectOffset(2, 2, 1, 1), fixedHeight = 0f };
            }

            public static GUIContent Icon(string icon, string fallback, string tip)
            {
                string key = icon + "|" + tip;
                if (Icons.TryGetValue(key, out GUIContent c)) return c;
                Texture t = EditorGUIUtility.isProSkin ? EditorGUIUtility.FindTexture("d_" + icon) : null;
                if (t == null) t = EditorGUIUtility.FindTexture(icon);
                return Icons[key] = t != null ? new GUIContent(t, tip) : new GUIContent(fallback, tip);
            }

            public static void Outline(Rect r, Color c, float w)
            {
                EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, w), c);
                EditorGUI.DrawRect(new Rect(r.x, r.yMax - w, r.width, w), c);
                EditorGUI.DrawRect(new Rect(r.x, r.y, w, r.height), c);
                EditorGUI.DrawRect(new Rect(r.xMax - w, r.y, w, r.height), c);
            }

            public static void Draw(Rect r, Sprite s, Color tint, bool flip)
            {
                if (s == null || s.texture == null || Event.current.type != EventType.Repaint) return;
                Rect tr = s.textureRect;
                Rect uv = new Rect(tr.x / s.texture.width, tr.y / s.texture.height, tr.width / s.texture.width, tr.height / s.texture.height);
                if (flip) uv = new Rect(uv.xMax, uv.y, -uv.width, uv.height);
                Color old = GUI.color;
                GUI.color = old * tint;
                GUI.DrawTextureWithTexCoords(r, s.texture, uv, true);
                GUI.color = old;
            }

            /// <summary>As big as fits, in whole pixel steps when it's enlarged.</summary>
            public static void Fit(Rect box, Sprite s, Color tint)
            {
                float k = Mathf.Min(box.width / s.rect.width, box.height / s.rect.height);
                if (k >= 1f) k = Mathf.Floor(k);
                Vector2 size = new Vector2(s.rect.width * k, s.rect.height * k);
                Draw(new Rect(Mathf.Round(box.center.x - size.x * 0.5f), Mathf.Round(box.center.y - size.y * 0.5f), size.x, size.y), s, tint, false);
            }

            public static void Checker(Rect r, float cell)
            {
                if (Event.current.type != EventType.Repaint) return;
                if (checker == null)
                {
                    checker = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave };
                    Color a = new Color(0.42f, 0.42f, 0.44f), b = new Color(0.36f, 0.36f, 0.38f);
                    checker.SetPixels(new[] { a, b, b, a });
                    checker.Apply();
                }
                GUI.DrawTextureWithTexCoords(r, checker, new Rect(0f, 0f, r.width / (cell * 2f), r.height / (cell * 2f)), false);
            }

            public static void Backdrop(Rect r, int which)
            {
                if (Event.current.type != EventType.Repaint) return;
                if (which == 3) { Checker(r, 10f); return; }
                if (which == 2) { EditorGUI.DrawRect(r, new Color(0.13f, 0.14f, 0.20f)); return; }
                if (sky == null || skyShown != which)
                {
                    if (sky == null) sky = new Texture2D(1, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                    Color low = which == 0 ? new Color(0.98f, 0.76f, 0.52f) : new Color(0.80f, 0.90f, 0.95f), high = which == 0 ? new Color(0.52f, 0.44f, 0.58f) : new Color(0.42f, 0.62f, 0.82f);
                    for (int y = 0; y < 32; y++) sky.SetPixel(0, y, Color.Lerp(low, high, y / 31f));
                    sky.Apply();
                    skyShown = which;
                }
                GUI.DrawTexture(r, sky, ScaleMode.StretchToFill);
            }
        }
    }
}
