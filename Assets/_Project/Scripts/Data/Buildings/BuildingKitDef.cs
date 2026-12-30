using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>What a sprite is used for in a building.</summary>
    public enum BuildingPartKind
    {
        /// <summary>Just dropped in: not used until you say what it is.</summary>
        NotSorted,
        GroundFloor,
        Floor,
        Roof,
        Door,
        Window,
        /// <summary>Chimneys, antennas, weathervanes.</summary>
        OnRoof,
        /// <summary>Signs, awnings, lamps, flower boxes.</summary>
        OnWall,
        /// <summary>Stands on the ground next to the house: barrels, fences, trees.</summary>
        Beside,
        /// <summary>A finished house (church, water tower): used as it is, in between the others.</summary>
        WholeHouse,
        /// <summary>The storey right under the roof, with its gables drawn on it. One at most, on top of all floors.</summary>
        RoofFloor, // new kinds go to the end: kits save the number
    }

    /// <summary>Which way a part of a wall faces, on houses drawn at an angle. For a door, window or sign: which face it is drawn for.</summary>
    public enum BuildingFace { Any, Front, Side }

    /// <summary>A rectangle on a wall's sprite that faces one way (pixels from the sprite's bottom left).</summary>
    [Serializable]
    public struct BuildingFaceRegion
    {
        public BuildingFace face;
        public int x, y, width, height;
    }

    /// <summary>How a wall or roof gets as wide as its house.</summary>
    public enum BuildingPartWidth
    {
        /// <summary>Always as drawn.</summary>
        OnePiece,
        /// <summary>The part between the sprite's left and right border (Sprite Editor) repeats.</summary>
        RepeatMiddle,
        /// <summary>Several pieces next to each other, picked at random.</summary>
        SideBySide,
    }

    /// <summary>Which places in a row a side-by-side piece can take.</summary>
    public enum BuildingRowPlace { Anywhere, Middle, Ends, LeftEnd, RightEnd }

    /// <summary>Where something on a wall goes.</summary>
    public enum BuildingWallSpot { OverDoor, BesideDoor, UnderWindows, Anywhere, SideEdge }

    /// <summary>Which of the kit's colour lists tints a part.</summary>
    public enum BuildingColour { AsDrawn, Walls, Roofs, Details }

    /// <summary>One sprite of a <see cref="BuildingKitDef"/> and where it may be used.</summary>
    [Serializable]
    public class BuildingPart
    {
        [Tooltip("Stable id: saved houses and the lists below use it.")]
        public string id;
        public string name;
        public bool enabled = true;
        public BuildingPartKind kind;
        public Sprite sprite;
        [Tooltip("How often it's picked, compared to the other parts of its kind (2 = twice as often).")]
        [Min(0f)] public float often = 1f;
        [Tooltip("Styles it belongs to (brick, wood…). Parts go together when they share a style. None = goes with everything.")]
        public List<string> styles = new List<string>();
        [Tooltip("Parts it is never used with (ids).")]
        public List<string> never = new List<string>();
        [Tooltip("Parts it may be used with although their styles differ (ids).")]
        public List<string> always = new List<string>();

        [Header("Walls and roofs")]
        public BuildingPartWidth width;
        [Tooltip("Repeat middle: pixels at the left that stay as drawn. -1 = the sprite's left border (Sprite Editor).")]
        public int edgeLeft = -1;
        [Tooltip("The same at the right.")]
        public int edgeRight = -1;
        [Tooltip("Side by side: which place in the row.")]
        public BuildingRowPlace rowPlace;
        [Tooltip("Pixels it covers of the part under it (eaves over a wall, a chimney's foot behind the roof).")]
        public int overlap;
        [Tooltip("Roof that repeats its middle: how far it sticks out on each side.")]
        public int overhang = 2;
        [Tooltip("Only on houses with at least this many floors.")]
        [Min(1)] public int minFloors = 1;
        [Tooltip("Only on houses with at most this many floors.")]
        [Min(1)] public int maxFloors = 20;
        [Tooltip("Wall: put windows on it. Off when the windows are already in the drawing.")]
        public bool takesWindows = true;
        [Tooltip("Ground floor: put a door on it. Off when the door is already in the drawing.")]
        public bool takesDoor = true;
        [Tooltip("Wall: windows and doors keep this far from its sides (pixels).")]
        [Min(0)] public int sideMargin = 4;
        [Tooltip("Wall: how high windows sit (pixels from its bottom). -1 = in the middle.")]
        public int windowHeight = -1;
        [Tooltip("Wall drawn at an angle: which part of it faces which way. Doors, windows and signs stay inside a face they are drawn for. None = the whole wall is one flat front.")]
        public List<BuildingFaceRegion> faces = new List<BuildingFaceRegion>();
        [Tooltip("Roof: only on a roof floor (its open gable shows the wall drawn there).")]
        public bool needsRoofFloor;

        [Header("Extras")]
        [Tooltip("Door, window, thing on a wall: the faces it is drawn for.")]
        public BuildingFace face;
        [Tooltip("Share of the houses that get one (0.3 = about 3 in 10).")]
        [Range(0f, 1f)] public float share = 0.4f;
        [Tooltip("At most this many on one house (0 = no limit).")]
        [Min(0)] public int most = 1;
        public BuildingWallSpot spot = BuildingWallSpot.OverDoor;
        [Tooltip("Drawn behind the roof (a chimney). Off = in front of it.")]
        public bool behindRoof = true;
        [Tooltip("Moves it up (or down) by this many pixels.")]
        public int raise;
        [Tooltip("Whole house: at most one per town (a church, a town hall).")]
        public bool onePerTown;

        [Header("Look")]
        [Tooltip("May be mirrored. Off for signs with text.")]
        public bool canFlip = true;
        public BuildingColour colour = BuildingColour.AsDrawn;
        [Tooltip("Animation: the sprite is frame 1, these are the rest (smoke, a flag, a blinking sign).")]
        public ParallaxSpriteAnim anim = new ParallaxSpriteAnim();

        public bool Usable => enabled && sprite != null && often > 0f && kind != BuildingPartKind.NotSorted;
        public int W => sprite != null ? Mathf.RoundToInt(sprite.rect.width) : 0;
        public int H => sprite != null ? Mathf.RoundToInt(sprite.rect.height) : 0;
        public bool IsWall => kind == BuildingPartKind.GroundFloor || kind == BuildingPartKind.Floor || kind == BuildingPartKind.RoofFloor;
        /// <summary>Doors, windows and things on walls: they sit on one face of a house.</summary>
        public bool SitsOnFace => kind == BuildingPartKind.Door || kind == BuildingPartKind.Window || kind == BuildingPartKind.OnWall;
        /// <summary>A wall with marked faces.</summary>
        public bool HasFaces => IsWall && faces != null && faces.Count > 0;
        /// <summary>May it hang on a face like this?</summary>
        public bool Fits(BuildingFace on) => !SitsOnFace || face == BuildingFace.Any || face == on;
        /// <summary>Has this wall a face for the part? A wall without marks is all front.</summary>
        public bool TakesFaceOf(BuildingPart o) => HasFaces ? faces.Exists(f => o.Fits(f.face)) : o.Fits(BuildingFace.Front);
        /// <summary>May be mirrored on its own. Not when it's drawn for one face, or has faces: light and angle would be wrong.</summary>
        public bool Mirrors => canFlip && !HasFaces && !(SitsOnFace && face != BuildingFace.Any);
        public bool IsAnimated => anim != null && anim.IsAnimated;
        /// <summary>Pixels at the left and right that aren't repeated.</summary>
        public int BorderLeft => edgeLeft >= 0 ? edgeLeft : sprite != null ? Mathf.RoundToInt(sprite.border.x) : 0;
        public int BorderRight => edgeRight >= 0 ? edgeRight : sprite != null ? Mathf.RoundToInt(sprite.border.z) : 0;
        /// <summary>Repeats its middle and there is something to repeat.</summary>
        public bool CanStretch => width == BuildingPartWidth.RepeatMiddle && W - BorderLeft - BorderRight > 0;
        public string Label => !string.IsNullOrEmpty(name) ? name : sprite != null ? sprite.name : "(no sprite)";
    }

    /// <summary>One sprite of a finished house, in pixels from the house's left edge and the ground (y up).</summary>
    [Serializable]
    public struct BuildingPiece
    {
        public string part;
        public int x, y, width, height;
        public bool flip;
        /// <summary>0 = as drawn, 1.. = that entry of the part's colour list.</summary>
        public int colour;
    }

    /// <summary>A house: which part goes where. The sprites are looked up in the kit, so repainting one changes every house.</summary>
    [Serializable]
    public class BuildingPlan
    {
        public string name;
        public int seed;
        public int width, height, floors;
        /// <summary>Back to front.</summary>
        public List<BuildingPiece> pieces = new List<BuildingPiece>();

        /// <summary>Same parts in the same places.</summary>
        public bool LooksLike(BuildingPlan o)
        {
            if (o == null || o.width != width || o.height != height || o.pieces.Count != pieces.Count) return false;
            for (int i = 0; i < pieces.Count; i++)
                if (pieces[i].part != o.pieces[i].part || pieces[i].x != o.pieces[i].x || pieces[i].y != o.pieces[i].y || pieces[i].colour != o.pieces[i].colour) return false;
            return true;
        }
    }

    /// <summary>
    /// House parts and the rules for putting them together. <see cref="BuildingGenerator"/> makes random houses from it,
    /// <see cref="TownStreet"/> lines them up for a town. Edit it in TrainIdle ▸ Art ▸ Building Maker; a parallax layer
    /// draws it when its "Building kit" is set.
    /// </summary>
    [CreateAssetMenu(menuName = "TrainIdle/Building Kit", fileName = "Buildings_")]
    public class BuildingKitDef : ScriptableObject
    {
        public List<BuildingPart> parts = new List<BuildingPart>();
        [Tooltip("Names of the styles parts can have.")]
        public List<string> styles = new List<string>();

        [Header("Size")]
        [Tooltip("Floors of a house, with the ground floor.")]
        [Min(1)] public int minFloors = 1;
        [Min(1)] public int maxFloors = 3;
        [Tooltip("Left: mostly low houses. Right: mostly high ones.")]
        [Range(0f, 1f)] public float height = 0.5f;
        [Tooltip("Width of walls that repeat their middle or are made of side-by-side pieces (pixels).")]
        [Min(4)] public int minWidth = 34;
        [Min(4)] public int maxWidth = 72;
        [Tooltip("A floor may be narrower than the one under it by this many pixels on each side.")]
        [Min(0)] public int maxStep = 3;
        [Tooltip("A one-piece roof may stick out this many pixels on each side.")]
        [Min(0)] public int maxOverhang = 8;

        [Header("Look")]
        [Tooltip("All upper floors of a house use the same part.")]
        public bool sameFloors = true;
        [Tooltip("All windows of a house are the same.")]
        public bool sameWindows = true;
        [Tooltip("Left: few windows. Right: as many as fit.")]
        [Range(0f, 1f)] public float windowDensity = 0.7f;
        [Tooltip("Smallest distance between two windows (pixels).")]
        [Min(0)] public int windowGap = 4;
        [Tooltip("How many houses along a street are Whole houses (church, water tower).")]
        [Range(0f, 1f)] public float wholeHouses = 0.1f;
        [Tooltip("The highest houses stand in the middle of town, low ones at its edge.")]
        public bool tallInTheMiddle = true;

        [Header("Colours (each house picks one; parts say which list tints them)")]
        public List<Color> wallColours = new List<Color>();
        public List<Color> roofColours = new List<Color>();
        public List<Color> detailColours = new List<Color>();

        [Header("Saved houses")]
        [Tooltip("Houses you kept in the Building Maker.")]
        public List<BuildingPlan> saved = new List<BuildingPlan>();
        [Tooltip("How many houses along a street are saved ones.")]
        [Range(0f, 1f)] public float savedHouses = 0.25f;

        [NonSerialized] private int version;
        [NonSerialized] private Dictionary<string, BuildingPart> byId;

        /// <summary>Goes up with every edit, so streets that show it are made again.</summary>
        public int Version => version;

        public void MarkChanged()
        {
            version++;
            byId = null;
        }

        private void OnEnable() => MarkChanged();
#if UNITY_EDITOR
        private void OnValidate()
        {
            GiveIds();
            MarkChanged();
        }
#endif

        /// <summary>Parts added or copied in the Inspector get an id of their own.</summary>
        public void GiveIds()
        {
            HashSet<string> seen = new HashSet<string>();
            foreach (BuildingPart p in parts)
            {
                if (p == null) continue;
                if (string.IsNullOrEmpty(p.id) || !seen.Add(p.id)) { p.id = NewId(); seen.Add(p.id); }
            }
        }

        public BuildingPart Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (byId == null || byId.Count != parts.Count)
            {
                byId = new Dictionary<string, BuildingPart>();
                foreach (BuildingPart p in parts)
                    if (p != null && !string.IsNullOrEmpty(p.id)) byId[p.id] = p;
            }
            return byId.TryGetValue(id, out BuildingPart found) ? found : null;
        }

        /// <summary>Adds a sprite as a new part with a fresh id.</summary>
        public BuildingPart AddPart(Sprite sprite, BuildingPartKind kind)
        {
            BuildingPart p = new BuildingPart
            {
                id = NewId(), sprite = sprite, name = sprite != null ? sprite.name : "Part", kind = kind,
                width = sprite != null && sprite.border.x + sprite.border.z > 0f ? BuildingPartWidth.RepeatMiddle : BuildingPartWidth.OnePiece,
                overlap = kind == BuildingPartKind.OnRoof ? 3 : 0,
                canFlip = kind != BuildingPartKind.OnWall,
                share = kind == BuildingPartKind.RoofFloor ? 1f : 0.4f,
            };
            parts.Add(p);
            MarkChanged();
            return p;
        }

        public string NewId()
        {
            string id;
            do id = Guid.NewGuid().ToString("N").Substring(0, 8);
            while (parts.Exists(p => p != null && p.id == id));
            return id;
        }

        public List<Color> ColoursOf(BuildingColour c)
        {
            switch (c)
            {
                case BuildingColour.Walls: return wallColours;
                case BuildingColour.Roofs: return roofColours;
                case BuildingColour.Details: return detailColours;
                default: return null;
            }
        }

        // ------------------------------------------------------------------ What goes with what

        /// <summary>
        /// May the two be in one house? "Never" wins, then "always", then the styles: they have to share one, or one of
        /// them has none.
        /// </summary>
        public static bool GoTogether(BuildingPart a, BuildingPart b)
        {
            if (a == null || b == null || ReferenceEquals(a, b)) return true;
            if (a.never.Contains(b.id) || b.never.Contains(a.id)) return false;
            if (a.always.Contains(b.id) || b.always.Contains(a.id)) return true;
            return ShareStyle(a.styles, b.styles);
        }

        /// <summary>True when the lists share a style or one of them is empty.</summary>
        public static bool ShareStyle(IReadOnlyList<string> a, IReadOnlyList<string> b)
        {
            if (a == null || b == null || a.Count == 0 || b.Count == 0) return true;
            for (int i = 0; i < a.Count; i++)
                for (int k = 0; k < b.Count; k++)
                    if (string.Equals(a[i], b[k], StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>
        /// Allows or forbids a pair by hand: only as much as is needed on top of the styles, so changing a style later still
        /// works for pairs you never touched.
        /// </summary>
        public static void SetPair(BuildingPart a, BuildingPart b, bool allowed)
        {
            if (a == null || b == null || ReferenceEquals(a, b)) return;
            a.never.Remove(b.id); b.never.Remove(a.id);
            a.always.Remove(b.id); b.always.Remove(a.id);
            bool byStyle = ShareStyle(a.styles, b.styles);
            if (allowed && !byStyle) a.always.Add(b.id);
            if (!allowed && byStyle) a.never.Add(b.id);
        }
    }
}
