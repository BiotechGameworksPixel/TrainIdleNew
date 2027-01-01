using System.Collections.Generic;
using System.Linq;
using TrainIdle.Data;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>Marking which part of a wall faces which way: a big picture of the sprite with rectangles to draw, drag and resize.</summary>
    public sealed partial class BuildingMakerWindow
    {
        private const int EdgeL = 1, EdgeR = 2, EdgeB = 4, EdgeT = 8;

        [SerializeField] private BuildingFace faceBrush = BuildingFace.Front;
        [SerializeField] private bool showFaces;
        [System.NonSerialized] private int facePicked = -1, faceEdges;
        [System.NonSerialized] private string faceOf;
        [System.NonSerialized] private bool faceNew;
        [System.NonSerialized] private Vector2Int faceFrom;
        [System.NonSerialized] private BuildingFaceRegion faceStart;
        [System.NonSerialized] private readonly List<BuildingGenerator.Area> faceAreas = new List<BuildingGenerator.Area>();

        private static Color FaceColour(BuildingFace f) => f == BuildingFace.Side ? new Color(1f, 0.55f, 0.15f) : new Color(0.25f, 0.8f, 1f);
        private static string FaceName(BuildingFace f) => f == BuildingFace.Side ? "Side" : "Front";

        private void DrawFaces(BuildingPart p)
        {
            if (p.sprite == null || p.W < 1 || p.H < 1) return;
            if (faceOf != p.id) { faceOf = p.id; facePicked = -1; }
            if (facePicked >= p.faces.Count) facePicked = -1;

            GUILayout.Space(6f);
            GUILayout.Label(new GUIContent("Faces", "For houses drawn at an angle: doors, windows and signs stay inside a face they are drawn for."), EditorStyles.boldLabel);
            GUILayout.Label(p.faces.Count == 0 ? "No faces marked: the whole wall is one flat front. Drag over the picture to mark a face, or let the tool find the corner."
                : "Drag on an empty spot to mark a face. Drag a face or its edges to change it. Nothing is put on parts you leave unmarked.", Styles.HintWrap);

            GUILayout.BeginHorizontal();
            Color bg = GUI.backgroundColor;
            BuildingFace shownFace = facePicked >= 0 ? p.faces[facePicked].face : faceBrush;
            foreach (BuildingFace f in new[] { BuildingFace.Front, BuildingFace.Side })
            {
                if (shownFace == f) GUI.backgroundColor = FaceColour(f);
                if (GUILayout.Button(new GUIContent(FaceName(f), facePicked >= 0 ? "What the chosen face is" : "What the next face you mark is"), EditorStyles.miniButton, GUILayout.Width(56f)))
                {
                    faceBrush = f;
                    if (facePicked >= 0) ChangeFace(p, facePicked, r => { r.face = f; return r; });
                }
                GUI.backgroundColor = bg;
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(new GUIContent("Find the corner", "Marks both faces, split where the light changes. The lighter one becomes the front."), EditorStyles.miniButton)) FindCorner(p);
            using (new EditorGUI.DisabledScope(p.faces.Count < 1))
                if (GUILayout.Button(new GUIContent("Swap", "Front becomes side and side becomes front"), EditorStyles.miniButton))
                    Edit("Swap faces", () =>
                    {
                        for (int i = 0; i < p.faces.Count; i++)
                        {
                            BuildingFaceRegion r = p.faces[i];
                            r.face = r.face == BuildingFace.Side ? BuildingFace.Front : BuildingFace.Side;
                            p.faces[i] = r;
                        }
                    });
            GUILayout.EndHorizontal();

            // The picture, as big as fits.
            float k = Mathf.Min((SideInner - 12f) / p.W, 260f / p.H);
            if (k >= 1f) k = Mathf.Floor(k);
            Rect area = GUILayoutUtility.GetRect(SideInner - 8f, p.H * k + 8f);
            Rect pic = new Rect(Mathf.Round(area.center.x - p.W * k * 0.5f), Mathf.Round(area.center.y - p.H * k * 0.5f), p.W * k, p.H * k);
            HandleFaces(p, area, pic, k);
            if (Event.current.type == EventType.Repaint)
            {
                Styles.Checker(area, 6f);
                Styles.Draw(pic, p.sprite, Color.white, false);
                for (int i = 0; i < p.faces.Count; i++) DrawFace(FaceRect(p.faces[i], pic, k), p.faces[i].face, i == facePicked);
                Styles.Outline(area, Styles.Border, 1f);
            }

            if (facePicked >= 0)
            {
                BuildingFaceRegion r = p.faces[facePicked];
                GUILayout.BeginHorizontal();
                int Box(string label, string tip, int value)
                {
                    GUILayout.Label(new GUIContent(label, tip), Styles.Hint, GUILayout.ExpandWidth(false));
                    return EditorGUILayout.DelayedIntField(value, GUILayout.Width(34f));
                }
                BuildingFaceRegion n = r;
                n.x = Box("left", "Pixels from the sprite's left edge", r.x);
                n.y = Box("up", "Pixels from the sprite's bottom", r.y);
                n.width = Box("wide", "Pixels", r.width);
                n.height = Box("high", "Pixels", r.height);
                bool gone = GUILayout.Button(new GUIContent("Remove", "Take this mark away (Del)"), EditorStyles.miniButton);
                GUILayout.EndHorizontal();
                if (!n.Equals(r)) ChangeFace(p, facePicked, _ => n);
                if (gone) RemoveFace(p);
            }

            List<BuildingPart> same = kit.parts.FindAll(o => o != null && o != p && o.IsWall && o.sprite != null && o.W == p.W);
            GUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(p.faces.Count == 0))
            {
                if (GUILayout.Button(new GUIContent("Clear all", "One flat front again"), EditorStyles.miniButton)) { Edit("Clear faces", () => p.faces.Clear()); facePicked = -1; }
                if (same.Count > 0 && GUILayout.Button(new GUIContent($"Copy to the walls as wide as this ({same.Count})", string.Join(", ", same.Select(o => o.Label)) + ": replaces their marks"), EditorStyles.miniButton))
                    Edit("Copy faces", () => { foreach (BuildingPart o in same) o.faces = p.faces.Select(f => Inside(f, o)).Where(f => f.height > 0).ToList(); });
            }
            GUILayout.EndHorizontal();
        }

        private void ChangeFace(BuildingPart p, int at, System.Func<BuildingFaceRegion, BuildingFaceRegion> change) =>
            Edit("Change face", () => p.faces[at] = Inside(change(p.faces[at]), p));

        private void RemoveFace(BuildingPart p)
        {
            int at = facePicked;
            facePicked = -1;
            Edit("Remove face", () => p.faces.RemoveAt(at));
            GUIUtility.ExitGUI();
        }

        private static BuildingFaceRegion Inside(BuildingFaceRegion r, BuildingPart p)
        {
            r.x = Mathf.Clamp(r.x, 0, Mathf.Max(0, p.W - 1));
            r.y = Mathf.Clamp(r.y, 0, Mathf.Max(0, p.H - 1));
            r.width = Mathf.Clamp(r.width, 1, p.W - r.x);
            r.height = Mathf.Clamp(r.height, 1, p.H - r.y);
            return r;
        }

        private void FindCorner(BuildingPart p)
        {
            BuildingPixels.Image img = BuildingPixels.Of(p.sprite);
            int corner = BuildingCorner.Find(img, out bool leftIsLighter);
            // Up to where the wall is still full width: a gable above it is under the roof.
            int High(int from, int to)
            {
                int high = p.H;
                for (int x = from; x < to; x++) if (img.Top[x] > 0) high = Mathf.Min(high, img.Top[x]);
                return Mathf.Max(1, high);
            }
            Edit("Find the corner", () => p.faces = new List<BuildingFaceRegion>
            {
                new BuildingFaceRegion { face = leftIsLighter ? BuildingFace.Front : BuildingFace.Side, width = corner, height = High(0, corner) },
                new BuildingFaceRegion { face = leftIsLighter ? BuildingFace.Side : BuildingFace.Front, x = corner, width = p.W - corner, height = High(corner, p.W) },
            });
            facePicked = -1;
        }

        private static Rect FaceRect(BuildingFaceRegion r, Rect pic, float k) => new Rect(pic.x + r.x * k, pic.yMax - (r.y + r.height) * k, r.width * k, r.height * k);

        private static void DrawFace(Rect r, BuildingFace face, bool on)
        {
            Color c = FaceColour(face);
            EditorGUI.DrawRect(r, new Color(c.r, c.g, c.b, on ? 0.28f : 0.16f));
            Styles.Outline(r, on ? Color.white : c, on ? 2f : 1f);
            if (r.width > 34f && r.height > 16f) GUI.Label(new Rect(r.x + 3f, r.y + 2f, r.width - 4f, 16f), FaceName(face), Styles.Note);
        }

        /// <summary>Which edges of the rectangle the mouse is at: 0 = inside, -1 = not on it.</summary>
        private static int EdgesAt(Rect r, Vector2 m)
        {
            const float near = 5f;
            if (m.x < r.x - near || m.x > r.xMax + near || m.y < r.y - near || m.y > r.yMax + near) return -1;
            int e = 0;
            if (Mathf.Abs(m.x - r.x) <= near) e |= EdgeL; else if (Mathf.Abs(m.x - r.xMax) <= near) e |= EdgeR;
            if (Mathf.Abs(m.y - r.y) <= near) e |= EdgeT; else if (Mathf.Abs(m.y - r.yMax) <= near) e |= EdgeB;
            return e;
        }

        private void HandleFaces(BuildingPart p, Rect area, Rect pic, float k)
        {
            Event e = Event.current;
            int id = GUIUtility.GetControlID("BuildingFaces".GetHashCode(), FocusType.Passive, area);
            Vector2Int Pixel() => new Vector2Int(Mathf.Clamp(Mathf.RoundToInt((e.mousePosition.x - pic.x) / k), 0, p.W), Mathf.Clamp(Mathf.RoundToInt((pic.yMax - e.mousePosition.y) / k), 0, p.H));
            int Over(out int edges)
            {
                // The chosen one first, so its edges can be grabbed where two faces meet.
                if (facePicked >= 0 && (edges = EdgesAt(FaceRect(p.faces[facePicked], pic, k), e.mousePosition)) >= 0) return facePicked;
                for (int i = p.faces.Count - 1; i >= 0; i--)
                    if ((edges = EdgesAt(FaceRect(p.faces[i], pic, k), e.mousePosition)) >= 0) return i;
                edges = 0;
                return -1;
            }

            switch (e.GetTypeForControl(id))
            {
                case EventType.Repaint:
                {
                    int over = Over(out int edges);
                    bool x = (edges & (EdgeL | EdgeR)) != 0, y = (edges & (EdgeT | EdgeB)) != 0;
                    bool falling = (edges & EdgeL) != 0 == ((edges & EdgeT) != 0);
                    EditorGUIUtility.AddCursorRect(area, over < 0 ? MouseCursor.Arrow : x && y ? falling ? MouseCursor.ResizeUpLeft : MouseCursor.ResizeUpRight
                        : x ? MouseCursor.ResizeHorizontal : y ? MouseCursor.ResizeVertical : MouseCursor.MoveArrow);
                    break;
                }
                case EventType.MouseDown when e.button == 0 && area.Contains(e.mousePosition):
                    facePicked = Over(out faceEdges);
                    faceNew = facePicked < 0;
                    faceFrom = Pixel();
                    if (!faceNew) { faceStart = p.faces[facePicked]; faceBrush = faceStart.face; }
                    GUIUtility.hotControl = id;
                    GUI.FocusControl(null);
                    e.Use();
                    Repaint();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id:
                {
                    Vector2Int at = Pixel();
                    if (faceNew)
                    {
                        BuildingFaceRegion r = new BuildingFaceRegion
                        {
                            face = faceBrush, x = Mathf.Min(at.x, faceFrom.x), y = Mathf.Min(at.y, faceFrom.y),
                            width = Mathf.Abs(at.x - faceFrom.x), height = Mathf.Abs(at.y - faceFrom.y),
                        };
                        if (facePicked < 0 && (r.width < 3 || r.height < 3)) { e.Use(); break; } // a click isn't a face
                        if (facePicked < 0) { Edit("Mark face", () => p.faces.Add(r)); facePicked = p.faces.Count - 1; }
                        else ChangeFace(p, facePicked, _ => r);
                    }
                    else if (facePicked >= 0 && facePicked < p.faces.Count)
                    {
                        BuildingFaceRegion r = faceStart;
                        int dx = at.x - faceFrom.x, dy = at.y - faceFrom.y, right = r.x + r.width, top = r.y + r.height;
                        if (faceEdges == 0) { r.x = Mathf.Clamp(r.x + dx, 0, p.W - r.width); r.y = Mathf.Clamp(r.y + dy, 0, p.H - r.height); }
                        if ((faceEdges & EdgeL) != 0) { r.x = Mathf.Clamp(r.x + dx, 0, right - 1); r.width = right - r.x; }
                        if ((faceEdges & EdgeR) != 0) r.width = Mathf.Clamp(right + dx, r.x + 1, p.W) - r.x;
                        if ((faceEdges & EdgeB) != 0) { r.y = Mathf.Clamp(r.y + dy, 0, top - 1); r.height = top - r.y; }
                        if ((faceEdges & EdgeT) != 0) r.height = Mathf.Clamp(top + dy, r.y + 1, p.H) - r.y;
                        if (!r.Equals(p.faces[facePicked])) ChangeFace(p, facePicked, _ => r);
                    }
                    e.Use();
                    break;
                }
                case EventType.MouseUp when GUIUtility.hotControl == id:
                    GUIUtility.hotControl = 0;
                    e.Use();
                    Repaint();
                    break;
                case EventType.MouseMove when area.Contains(e.mousePosition):
                    Repaint();
                    break;
            }
            // Not through the control: keys only go to the one that has the focus, and the whole part would be deleted.
            if (e.type == EventType.KeyDown && facePicked >= 0 && !EditorGUIUtility.editingTextField && (e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace))
            {
                e.Use();
                RemoveFace(p);
            }
        }

        /// <summary>Which faces a door, window or sign is drawn for.</summary>
        private void DrawFaceChoice(List<BuildingPart> list)
        {
            GUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel(new GUIContent("Drawn for", "Which faces of a house it may sit on. Drawn for one face, it's never mirrored."));
            Color bg = GUI.backgroundColor;
            foreach (BuildingFace f in new[] { BuildingFace.Any, BuildingFace.Front, BuildingFace.Side })
            {
                if (list.All(p => p.face == f)) GUI.backgroundColor = f == BuildingFace.Any ? Styles.Accent : FaceColour(f);
                if (GUILayout.Button(f == BuildingFace.Any ? "Any face" : FaceName(f), EditorStyles.miniButton)) Edit("Drawn for", () => { foreach (BuildingPart p in list) p.face = f; });
                GUI.backgroundColor = bg;
            }
            GUILayout.EndHorizontal();
        }

        /// <summary>Outlines the marked faces of a house in the street.</summary>
        private void DrawHouseFaces(BuildingPlan plan, bool flip, Rect h, BuildingKitDef k)
        {
            if (Event.current.type != EventType.Repaint) return;
            foreach (BuildingPiece piece in plan.pieces)
            {
                BuildingPart part = k.Find(piece.part);
                if (part == null || !part.HasFaces) continue;
                faceAreas.Clear();
                BuildingGenerator.AddFaces(faceAreas, part, piece.x, piece.y, piece.width, piece.flip);
                foreach (BuildingGenerator.Area a in faceAreas)
                    Styles.Outline(new Rect(h.x + (flip ? plan.width - a.X - a.W : a.X) * zoom, h.yMax - (a.Y + a.H) * zoom, a.W * zoom, a.H * zoom), FaceColour(a.Face), 1f);
            }
        }
    }
}
