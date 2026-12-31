using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>How a parallax layer repeats.</summary>
    public enum ParallaxLayerMode
    {
        /// <summary>The sprite repeats edge to edge (plus Gap) forever: mountains, forests, plains.</summary>
        Tile,
        /// <summary>The sprite fills the whole strip and does not scroll: sky gradients.</summary>
        Stretch,
        /// <summary>Single sprites at random distances between Gap and Gap Max (seeded): poles, animals, rocks.</summary>
        Scatter,
        /// <summary>Appears now and then at random times (every Interval Min–Max seconds): wildlife, birds, planes, balloons.</summary>
        Occasional,
        /// <summary>Rows with a start, a repeating middle and an end: groups in the country, one unbroken line through towns (electric poles, fences).</summary>
        Row
    }

    /// <summary>Which of a layer's sprites each copy shows.</summary>
    public enum ParallaxPickMode
    {
        /// <summary>Random, using each sprite's weight.</summary>
        Random,
        /// <summary>Random, but never the same sprite twice in a row.</summary>
        NoRepeat,
        /// <summary>In list order, looping.</summary>
        Sequence,
        /// <summary>The sprites are animation frames played at Frame Rate.</summary>
        Animate
    }

    /// <summary>Where an Occasional sprite appears.</summary>
    public enum ParallaxSpawnArea
    {
        /// <summary>Just off-screen, on the side it moves in from.</summary>
        FromEdge,
        /// <summary>Somewhere inside the strip (fades in and out in place).</summary>
        InView
    }

    public enum ParallaxMoveDirection { Left, Right, Random }

    /// <summary>How the members of an Occasional group are arranged.</summary>
    public enum ParallaxFormation
    {
        /// <summary>One after another (a herd walking, a line of geese).</summary>
        Line,
        /// <summary>A V behind the leader (migrating birds).</summary>
        V,
        /// <summary>A loose random bunch (sparrows, butterflies).</summary>
        Cluster
    }

    /// <summary>How the day's light and the weather treat a layer.</summary>
    public enum ParallaxLightKind
    {
        /// <summary>Found from the layer: a still full-width picture is the sky, "cloud" in a name is clouds, animals, balloons and houses are things, the rest is land.</summary>
        Auto,
        /// <summary>Hills, grass, trees, painted in evening light: turn green at noon, get snow, cloud shadows and sunny sides.</summary>
        Land,
        Cloud,
        /// <summary>The painted sky: replaced by the moving one while Sky And Weather is on.</summary>
        Sky,
        /// <summary>Things in their own colours (animals, balloons, houses): lit, but never recoloured.</summary>
        Thing,
        /// <summary>Always as painted.</summary>
        None
    }

    public enum ParallaxSwitch { Auto, On, Off }

    /// <summary>What a Ground layer is, so the simulator's quick Track controls can find it.</summary>
    public enum ParallaxGroundRole { None, Grass, Ballast, Sleepers, Rails }

    /// <summary>
    /// Makes one sprite slot of a layer an animation: the slot's sprite is frame 1, <see cref="frames"/> are the rest.
    /// Other slots of the same layer can stay still (e.g. one windmill that turns among still houses).
    /// </summary>
    [Serializable]
    public class ParallaxSpriteAnim
    {
        [Tooltip("Frames after the slot's own sprite (which is frame 1). Empty = a still sprite.")]
        public List<Sprite> frames = new List<Sprite>();
        [Tooltip("Frames per second.")]
        [Min(0f)] public float fps = 8f;
        [Tooltip("Play forward then backward (1-2-3-2-1) instead of looping (1-2-3-1-2-3).")]
        public bool pingPong;
        [Tooltip("Each copy starts on a random frame so copies don't move in sync.")]
        public bool randomStart = true;

        public bool IsAnimated => frames != null && frames.Count > 0 && fps > 0f;

        /// <summary>Frame index (0 = the slot's sprite) for a time and a per-copy phase (0..1).</summary>
        public int FrameAt(float time, float phase01)
        {
            int n = 1 + (frames != null ? frames.Count : 0);
            if (n <= 1 || fps <= 0f) return 0;
            int period = pingPong && n > 2 ? 2 * n - 2 : n;
            int f = (int)Mathf.Floor(time * fps + (randomStart ? phase01 * period : 0f));
            f = ((f % period) + period) % period;
            return f < n ? f : period - f;
        }
    }

    /// <summary>One layer of a parallax background. Units are canvas pixels of the bottom strip (1264 × 230).</summary>
    [Serializable]
    public class ParallaxLayerDef
    {
        public string name = "Layer";
        public bool enabled = true;
        public ParallaxLayerMode mode = ParallaxLayerMode.Tile;
        [Tooltip("Random houses from this kit instead of sprites (Tile and Scatter). Make kits in TrainIdle ▸ Art ▸ Building Maker.")]
        public BuildingKitDef buildings;
        public Sprite sprite;
        [Tooltip("More sprites for this layer. Each copy picks one (see Pick).")]
        public List<Sprite> variants = new List<Sprite>();
        [Tooltip("Chance of each sprite (main sprite first, then variants). Missing entries count as 1.")]
        public List<float> weights = new List<float>();
        [Tooltip("Random (weighted), No Repeat, Sequence (in order) or Animate (all sprites are frames).")]
        public ParallaxPickMode pick = ParallaxPickMode.Random;
        [Tooltip("Animate: frames per second.")]
        [Min(0f)] public float frameRate = 8f;
        [Tooltip("Animate: each copy starts on a random frame so they don't move in sync.")]
        public bool randomPhase = true;
        [Tooltip("Per-sprite animations, by slot (0 = main sprite, then variants). A slot without frames stays still.")]
        public List<ParallaxSpriteAnim> spriteAnims = new List<ParallaxSpriteAnim>();

        [Header("Ground")]
        [Tooltip("Ground layer: scrolls with the rails (ignores the Scenery motion setting) and is drawn after the scenery, " +
                 "just under the train: grass, ballast, sleepers, rails, flowers by the track.")]
        public bool isGround;
        [Tooltip("Which part of the track this Ground layer is (for the quick Track controls).")]
        public ParallaxGroundRole groundRole;

        [Header("Motion")]
        [Tooltip("How fast it scrolls compared to the rails: 0 = fixed (sky), 0.005 = far mountains, 1 = rails, >1 = foreground.")]
        [ParallaxFactor] public float parallax = 0.5f;
        [Tooltip("How far it shifts when you look around, compared to the rails. 0 = by itself: like Parallax, but things that float " +
                 "(clouds, balloons, birds) move at least as much as the hills they are drawn between.")]
        [Min(0f)] public float lookParallax;
        [Tooltip("Extra movement in pixels per second even when the train is stopped (wind on clouds). Negative = drifts right.")]
        public float drift;

        [Header("Placement")]
        [Tooltip("Bottom edge of the sprite, in pixels above the bottom of the strip (rails sit around 48–60).")]
        public float y = 48f;
        [Tooltip("Size multiplier on top of the background's Pixel Scale (1 = one source pixel per canvas pixel).")]
        [Min(0.05f)] public float scale = 1f;
        [Tooltip("Tile: space between repeats. Scatter: smallest distance between items, Row: between groups (pixels).")]
        public float gap;
        [Tooltip("Scatter: largest distance between items, Row: between groups (pixels).")]
        public float gapMax = 400f;
        [Tooltip("Shifts the whole layer sideways (pixels), so similar layers don't line up.")]
        public float startOffset;
        [Tooltip("Mirror every other repeat to hide the tiling.")]
        public bool flipAlternate;
        [Tooltip("Random seed for distances, sprite picks and variation.")]
        public int seed = 1;

        [Header("Variation (per copy)")]
        [Tooltip("Random up/down shift of each copy, ± pixels.")]
        [Min(0f)] public float yJitter;
        [Tooltip("Random size change of each copy, ± fraction (0.2 = 80–120%). Non-whole sizes make pixels uneven.")]
        [Range(0f, 0.9f)] public float scaleJitter;
        [Tooltip("Mirror copies at random.")]
        public bool randomFlip;
        [Tooltip("Random brightness change of each copy, ± fraction.")]
        [Range(0f, 0.8f)] public float shadeJitter;

        [Header("Occasional (random times)")]
        [Tooltip("Seconds between appearances: a random time between Min and Max.")]
        [Min(0.05f)] public float intervalMin = 15f;
        [Min(0.05f)] public float intervalMax = 45f;
        [Tooltip("Seconds before the first appearance.")]
        [Min(0f)] public float firstDelay = 3f;
        [Tooltip("Off = only appears when the game triggers it (ParallaxBackgroundView.TriggerEvent).")]
        public bool autoSpawn = true;
        [Tooltip("The timer only runs while the train is moving (wildlife by the tracks).")]
        public bool onlyWhenMoving;
        [Tooltip("Most groups on screen at once; the timer waits while full.")]
        [Min(1)] public int maxActive = 1;
        [Tooltip("How many appear together (a flock of birds, a herd).")]
        [Min(1)] public int groupMin = 1;
        [Min(1)] public int groupMax = 1;
        [Tooltip("Distance between members of a group (pixels).")]
        [Min(0f)] public float groupSpacing = 24f;
        [Tooltip("How a group is arranged: in a line, in a V behind the leader, or a loose bunch.")]
        public ParallaxFormation formation = ParallaxFormation.Line;
        [Tooltip("Each member's own speed varies by ± this fraction (0.2 = 80–120%), so a group drifts apart naturally.")]
        [Range(0f, 0.9f)] public float speedJitter;
        [Tooltip("Up/down drift in pixels per second while on screen (random per member between Min and Max; + = rising).")]
        public float climbMin;
        public float climbMax;
        public ParallaxSpawnArea spawnArea = ParallaxSpawnArea.FromEdge;
        [Tooltip("Seconds it stays (random Min–Max). 0 = until it leaves the screen.")]
        [Min(0f)] public float lifeMin;
        [Min(0f)] public float lifeMax;
        [Min(0f)] public float fadeIn = 0.3f;
        [Min(0f)] public float fadeOut = 0.5f;
        [Tooltip("Its own speed in pixels per second, on top of the parallax scroll (birds, planes).")]
        [Min(0f)] public float moveSpeed;
        public ParallaxMoveDirection moveDirection = ParallaxMoveDirection.Left;
        [Tooltip("Mirror the sprite so it faces where it's going.")]
        public bool faceMovement = true;
        [Tooltip("The sprites are drawn facing right (used by Face Movement).")]
        public bool spritesFaceRight = true;
        [Tooltip("Up-down bobbing, ± pixels (birds, balloons).")]
        [Min(0f)] public float bobAmplitude;
        [Tooltip("Bobs per second.")]
        [Min(0f)] public float bobFrequency = 1f;

        [Header("Row (start, middle, end)")]
        [Tooltip("Smallest number of pieces in a group out in the country (start and end included). Gap and Gap Max = open land between groups.")]
        [Min(2)] public int rowMin = 4;
        [Tooltip("Largest number of pieces in a group.")]
        [Min(2)] public int rowMax = 8;
        [Tooltip("One line without gaps around every station, Town Range to each side.")]
        public bool rowThroughTowns = true;

        [Header("Towns (houses, fences, lamp posts…)")]
        [Tooltip("Town tag: the layer is only there around stations. Its middle stands at the platform; it comes into the picture " +
                 "from the side and leaves by the side. Town Range = how far it reaches to each side.")]
        public bool town;
        [Tooltip("More copies of this layer near towns: they thicken as the train approaches a station and thin out " +
                 "after it leaves. Each copy is decided off-screen, so nothing pops in or out where you can see it.")]
        public bool townDensity;
        [Tooltip("Share of the copies shown right at a town (1 = all of them).")]
        [Range(0f, 1f)] public float townInside = 1f;
        [Tooltip("Share of the copies shown far from any town (0 = none: houses only near towns).")]
        [Range(0f, 1f)] public float townOutside;
        [Tooltip("How far from a station (canvas pixels) the copies start to thicken. The count eases in and out over this distance.")]
        [Min(50f)] public float townRange = 900f;
        [Tooltip("Houses from a building kit: a new town is a few houses around its station. Every town level adds houses and " +
                 "spreads them further out, up to Town Range at the highest level.")]
        public bool growWithTown;
        [Tooltip("Houses from a building kit: smallest number of houses that stand close together (Gap) before an open space.")]
        [Min(1)] public int blockMin = 1;
        [Tooltip("Largest number of houses that stand close together before an open space.")]
        [Min(1)] public int blockMax = 4;
        [Tooltip("Smallest open space between two blocks of houses: an alley or a yard (pixels).")]
        [Min(0f)] public float lotMin;
        [Tooltip("Largest open space between two blocks of houses (pixels). Small ones are the most common. 0 = no blocks: Gap everywhere.")]
        [Min(0f)] public float lotMax;
        [Tooltip("Outer share of a town where its houses get fewer and fewer, with a larger gap after each one, until they stop. 0 = the street ends all at once.")]
        [Range(0f, 0.95f)] public float edgeShare = 0.6f;
        [Tooltip("Gap between the last houses of a full-grown town (pixels). A smaller town has a shorter edge and smaller gaps.")]
        [Min(0f)] public float edgeGap = 600f;
        [Tooltip("Painted land with houses on it, paired with the same land without houses. With 'More near towns' every group of " +
                 "houses comes and goes on its own and the land stays. Filled in by the Parallax Simulator (Towns ▸ Without houses).")]
        public List<ParallaxHouseSprite> houseSprites = new List<ParallaxHouseSprite>();

        /// <summary>Its painted houses come and go by group, more of them near towns.</summary>
        public bool HasHouseGroups => townDensity && !town && buildings == null && houseSprites != null && houseSprites.Count > 0
            && (mode == ParallaxLayerMode.Tile || mode == ParallaxLayerMode.Scatter) && pick != ParallaxPickMode.Animate;

        public ParallaxHouseSprite HouseSprite(Sprite full)
        {
            foreach (ParallaxHouseSprite s in houseSprites) if (s != null && s.full == full && s.full != null && s.plain != null) return s;
            return null;
        }

        /// <summary>Only there around stations: the Town tag, or a building kit without houses in the countryside.</summary>
        public bool OnlyInTowns => town || (buildings != null && townDensity && townOutside <= 0f);

        /// <summary>Building kits: every town has its own street.</summary>
        public bool HasTownStreets => town || townDensity;

        /// <summary>Puts the Town tag on or takes it off (a building kit without it stands everywhere).</summary>
        public void SetTown(bool on)
        {
            town = on;
            if (buildings == null) return;
            townDensity = on;
            if (on) townOutside = 0f;
        }

        /// <summary>Share of copies shown at a town presence (0 = far away, 1 = at the station), eased.</summary>
        public float TownShare(float presence01)
        {
            float p = Mathf.Clamp01(presence01);
            p = p * p * (3f - 2f * p); // smoothstep: eases in and out
            return Mathf.Lerp(townOutside, townInside, p);
        }

        [Header("Look")]
        public Color tint = Color.white;
        [Tooltip("Draw in front of the train and rails (foreground grass, bushes, poles).")]
        public bool inFrontOfTrain;

        /// <summary>Ground layers: height of the sprite's solid part (sprite pixels), measured in the editor. -1 = not yet.</summary>
        [HideInInspector] public float solidTop = -1f;
        [HideInInspector] public Sprite solidSprite;

        [Header("Sky and weather")]
        [Tooltip("How the day's light treats this layer. Auto finds out by itself. Occasional layers have no windows that light up at night, unless this is Thing.")]
        public ParallaxLightKind light = ParallaxLightKind.Auto;
        [Tooltip("Bends in the wind (trees, bushes, tall grass). Auto: layers with tree, bush, forest or grass in a name that are near enough.")]
        public ParallaxSwitch sway = ParallaxSwitch.Auto;
        [Tooltip("Throws a shadow on the ground in front of it. Auto: near trees, fences, props and houses.")]
        public ParallaxSwitch shadow = ParallaxSwitch.Auto;

        /// <summary>Something to draw: a sprite or a building kit.</summary>
        public bool HasContent => sprite != null || buildings != null;

        /// <summary>The sprite of a copy: a house of the building kit, or one of the layer's own (animated) sprites.</summary>
        public Sprite SpriteFor(ParallaxPlacement p) => p.Sprite != null ? p.Sprite : GetSpriteAt(p.Variant, p.AnimTime, p.AnimPhase);

        /// <summary>Sprite by index (0 = main sprite, then variants). Falls back to the main sprite.</summary>
        public Sprite GetSprite(int variant)
        {
            if (variant <= 0 || variants == null || variants.Count == 0) return sprite;
            Sprite v = variants[(variant - 1) % variants.Count];
            return v != null ? v : sprite;
        }

        public int VariantCount => 1 + (variants != null ? variants.Count : 0);

        /// <summary>The animation of sprite slot <paramref name="slot"/>, or null when that slot is still.</summary>
        public ParallaxSpriteAnim SpriteAnim(int slot)
        {
            if (spriteAnims == null || slot < 0 || slot >= spriteAnims.Count) return null;
            ParallaxSpriteAnim a = spriteAnims[slot];
            return a != null && a.IsAnimated ? a : null;
        }

        /// <summary>True when at least one sprite slot has its own animation.</summary>
        public bool HasSpriteAnims
        {
            get
            {
                if (spriteAnims == null) return false;
                foreach (ParallaxSpriteAnim a in spriteAnims) if (a != null && a.IsAnimated) return true;
                return false;
            }
        }

        /// <summary>
        /// The sprite to draw for a copy: slot <paramref name="variant"/>'s current animation frame (or its still sprite).
        /// <paramref name="time"/> in seconds, <paramref name="phase01"/> = the copy's random start (0..1).
        /// </summary>
        public Sprite GetSpriteAt(int variant, float time, float phase01)
        {
            Sprite still = GetSprite(variant);
            if (pick == ParallaxPickMode.Animate) return still; // the whole layer is one animation: slots are its frames
            ParallaxSpriteAnim a = SpriteAnim(Mathf.Clamp(variant, 0, VariantCount - 1));
            if (a == null) return still;
            int f = a.FrameAt(time, phase01);
            if (f <= 0) return still;
            Sprite fr = a.frames[f - 1];
            return fr != null ? fr : still;
        }

        /// <summary>0 = behind the train (scenery), 1 = ground (under the train), 2 = in front of the train.</summary>
        public int DrawGroup => inFrontOfTrain ? 2 : isGround ? 1 : 0;

        /// <summary>Weight of sprite <paramref name="index"/> (missing = 1, negative = 0; empty sprite slots = 0).</summary>
        public float Weight(int index)
        {
            if (index > 0 && (variants == null || index - 1 >= variants.Count || variants[index - 1] == null)) return 0f;
            if (index == 0 && sprite == null) return 0f;
            if (weights == null || index >= weights.Count) return 1f;
            return Mathf.Max(0f, weights[index]);
        }

        /// <summary>Weighted pick for a random number in [0, 1).</summary>
        public int PickWeighted(double r)
        {
            int n = VariantCount;
            if (n <= 1) return 0;
            float total = 0f;
            for (int i = 0; i < n; i++) total += Weight(i);
            if (total <= 0f) return Mathf.Min(n - 1, (int)(r * n));
            float target = (float)r * total;
            for (int i = 0; i < n; i++)
            {
                target -= Weight(i);
                if (target < 0f) return i;
            }
            return n - 1;
        }

        /// <summary>Animation frame for a time (seconds) and a per-copy phase (frames).</summary>
        public int AnimFrame(float time, float phase)
        {
            int n = VariantCount;
            if (n <= 1 || frameRate <= 0f) return 0;
            int f = (int)Mathf.Floor(time * frameRate + phase);
            return ((f % n) + n) % n;
        }

        /// <summary>True when copies differ from each other (needs the per-copy layout, not plain tiling).</summary>
        public bool HasVariation =>
            (VariantCount > 1 && pick != ParallaxPickMode.Animate) || yJitter > 0f || scaleJitter > 0f || randomFlip || shadeJitter > 0f;
    }

    /// <summary>Where one copy of a layer's sprite goes this frame (canvas pixels, x from the strip's left edge).</summary>
    public struct ParallaxPlacement
    {
        public float X;
        public float Y;
        public float Width;
        public float Height;
        public bool Flip;
        public int Variant;
        /// <summary>Its own sprite (a house from a building kit). Null = the layer's sprite number <see cref="Variant"/>.</summary>
        public Sprite Sprite;
        /// <summary>Brightness change (-1..1, 0 = none).</summary>
        public float Shade;
        /// <summary>0 = fully visible, 1 = invisible (fade in / out).</summary>
        public float Fade;
        /// <summary>Clock for per-sprite animations (seconds; an Occasional sprite's age).</summary>
        public float AnimTime;
        /// <summary>Random start of per-sprite animations for this copy (0..1).</summary>
        public float AnimPhase;
        /// <summary>Stable number of this copy (the same every frame while it scrolls by).</summary>
        public int CopyId;
        /// <summary>Where this copy sits along the layer (layer pixels; doesn't change while it scrolls by).</summary>
        public float LayerX;

        /// <summary>Final colour for this copy: the layer tint with Shade and Fade applied.</summary>
        public Color ColorFor(Color tint)
        {
            float k = 1f + Shade;
            return new Color(Mathf.Clamp01(tint.r * k), Mathf.Clamp01(tint.g * k), Mathf.Clamp01(tint.b * k), tint.a * Mathf.Clamp01(1f - Fade));
        }
    }

    /// <summary>
    /// A layered background for the bottom train strip (sky, clouds, mountains, forests, foreground props).
    /// Edit it in TrainIdle ▸ Art ▸ Parallax Simulator; the game picks it up live (also in Play mode).
    /// A region can override the default background (RegionDef ▸ Parallax Background).
    /// </summary>
    [CreateAssetMenu(menuName = "TrainIdle/Parallax Background", fileName = "Parallax_")]
    public class ParallaxBackgroundDef : GameDefinition
    {
        [Tooltip("Canvas pixels per source pixel for every layer (1 = native pixel size in the 230-pixel strip).")]
        [Min(0.1f)] public float pixelScale = 1f;
        [Tooltip("Filled behind every layer (alpha 0 = transparent, the desktop shows through).")]
        public Color backgroundColor = new Color(0f, 0f, 0f, 0f);
        [Tooltip("Off (default): layers glide smoothly. On: every layer moves in whole pixels (the old, steppy retro look).")]
        public bool snapToPixels;
        [Tooltip("Back to front. Layers marked 'In Front Of Train' are drawn over the train, in this order.")]
        public List<ParallaxLayerDef> layers = new List<ParallaxLayerDef>();
        [Tooltip("This background draws its own ground with Ground layers, so the strip hides its built-in grass, ballast, sleepers and rails.")]
        public bool customGround;
        [Tooltip("Don't draw the global track (TrainLook ▸ Track) in this background, e.g. a scene with its own special track.")]
        public bool hideGlobalTrack;
        [Tooltip("Lower ground: pushes the whole scene (ground, track, train, scenery) down by this many pixels so less ground " +
                 "and more sky and scenery shows. The strip's bottom edge crops the ground; the sky stretches to fill the top. " +
                 "Past the rails' height (about 48) the rails start to be cut off.")]
        [Min(0f)] public float groundDrop;

        [Header("Sky and weather")]
        [Tooltip("Keep the painted sky and colours of this background: no day and night, no weather.")]
        public bool keepPaintedSky;
        [Tooltip("The land is painted in evening light, and may turn green towards noon. 0 = it keeps its colours all day (autumn), 1 = a green summer land.")]
        [Range(0f, 1f)] public float greenAtNoon;
        [Tooltip("Height (pixels) where the land ends and the sky begins, for the sun and the moon. 0 = worked out from the far hills.")]
        [Min(0f)] public float horizon;

        /// <summary>
        /// Height of the ground's surface (pixels above the bottom of the world): the solid top of the highest Ground
        /// layer. Follows every change of height or size at once. 0 = this background has no ground of its own.
        /// </summary>
        public float GroundSurface
        {
            get
            {
                float best = 0f;
                if (!customGround) return best;
                foreach (ParallaxLayerDef l in layers)
                {
                    if (l == null || !l.enabled || !l.isGround || l.inFrontOfTrain || l.mode != ParallaxLayerMode.Tile || l.sprite == null) continue;
                    if (l.groundRole == ParallaxGroundRole.Rails || l.groundRole == ParallaxGroundRole.Sleepers) continue;
                    float full = l.sprite.rect.height, solid = l.solidTop >= 0f && l.solidSprite == l.sprite ? l.solidTop : full;
                    best = Mathf.Max(best, l.y + SpriteSize(l).y * solid / Mathf.Max(1f, full));
                }
                return best;
            }
        }

#if UNITY_EDITOR
        /// <summary>Looks at the pictures of the Ground layers: tufts of grass above the solid part don't count as ground.</summary>
        public void MeasureGround()
        {
            foreach (ParallaxLayerDef l in layers)
            {
                if (l == null || !l.isGround || l.sprite == null || l.solidSprite == l.sprite) continue;
                l.solidSprite = l.sprite;
                l.solidTop = SolidTop(l.sprite);
                UnityEditor.EditorUtility.SetDirty(this);
            }
        }

        private static float SolidTop(Sprite s)
        {
            string path = UnityEditor.AssetDatabase.GetAssetPath(s);
            if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) return s.rect.height;
            Texture2D t = new Texture2D(2, 2);
            try
            {
                if (!t.LoadImage(System.IO.File.ReadAllBytes(path))) return s.rect.height;
                float k = t.height / (float)Mathf.Max(1, s.texture.height); // imported smaller than the file
                int x0 = Mathf.RoundToInt(s.rect.x * k), y0 = Mathf.RoundToInt(s.rect.y * k), w = Mathf.RoundToInt(s.rect.width * k), h = Mathf.RoundToInt(s.rect.height * k);
                Color32[] px = t.GetPixels32();
                for (int y = h - 1; y >= 0; y--)
                {
                    int solid = 0;
                    for (int x = 0; x < w; x++) if (px[(y0 + y) * t.width + x0 + x].a > 127) solid++;
                    if (solid * 10 >= w * 6) return (y + 1) / k;
                }
                return s.rect.height;
            }
            finally { DestroyImmediate(t); }
        }
#endif

        /// <summary>Lower ground in whole pixels (never negative).</summary>
        public float GroundDrop => Mathf.Max(0f, Mathf.Round(groundDrop));

        [NonSerialized] private int version;

        /// <summary>Bumped on every edit so running views rebuild (live editing in Play mode).</summary>
        public int Version => version;
        public void MarkChanged() => version++;

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            version++;
        }
#endif

        // ------------------------------------------------------------------ Shared placement math

        /// <summary>Size of one copy of the layer's sprite in canvas pixels.</summary>
        public Vector2 SpriteSize(ParallaxLayerDef layer, int variant = 0)
        {
            Sprite s = layer?.GetSprite(variant);
            if (s == null) return Vector2.zero;
            float k = Mathf.Max(0.05f, pixelScale) * Mathf.Max(0.05f, layer.scale);
            return new Vector2(s.rect.width * k, s.rect.height * k);
        }

        /// <summary>Horizontal scroll of a layer for a ground scroll distance and time (pixels).</summary>
        public static float LayerScroll(ParallaxLayerDef layer, float groundScroll, float time) =>
            groundScroll * layer.parallax + (layer.mode == ParallaxLayerMode.Row ? 0f : time * layer.drift) + layer.startOffset; // rows stand on the ground

        /// <summary>
        /// Fills <paramref name="results"/> with every copy of the layer visible in a view <paramref name="viewWidth"/>
        /// wide. Used by the game view and the simulator, so both look the same. Occasional layers need a running
        /// <see cref="ParallaxSimulation"/> (they have state), so they return nothing here.
        /// </summary>
        /// <summary>
        /// How far a layer shifts when the player looks around (0 = not at all, 1 = like the rails). Hills and houses: by their
        /// own parallax. What floats in the air was often given next to none, so that it hangs there while the train drives;
        /// looking around, it goes with the hills right behind and in front of it.
        /// </summary>
        public float LookDepth(ParallaxLayerDef layer)
        {
            if (layer == null || layer.mode == ParallaxLayerMode.Stretch) return 0f;
            if (layer.isGround) return 1f;
            if (layer.lookParallax > 0f) return layer.lookParallax;
            if (layer.inFrontOfTrain || !Floats(layer)) return layer.parallax;
            float behind = 0f, front = float.MaxValue;
            bool passed = false;
            foreach (ParallaxLayerDef l in layers)
            {
                if (l == layer) { passed = true; continue; }
                if (l == null || !l.enabled || !l.HasContent || l.DrawGroup != 0 || l.parallax <= 0f || Floats(l)) continue;
                if (passed) front = Mathf.Min(front, l.parallax);
                else behind = Mathf.Max(behind, l.parallax);
            }
            if (behind <= 0f) return layer.parallax;
            float between = front < float.MaxValue ? Mathf.Sqrt(behind * Mathf.Max(behind, front)) : behind;
            return Mathf.Max(layer.parallax, between);
        }

        private static bool Floats(ParallaxLayerDef l) => l.mode == ParallaxLayerMode.Occasional || SkyLayers.KindOf(l) == ParallaxLightKind.Cloud;

        public void GetPlacements(ParallaxLayerDef layer, float groundScroll, float time, float viewWidth, float viewHeight,
            List<ParallaxPlacement> results) =>
            GetPlacements(layer, groundScroll, time, 0f, viewWidth, viewHeight, results);

        /// <summary>
        /// Like the other overload, for the span <paramref name="xMin"/>..<paramref name="xMax"/> (canvas pixels; xMin may be
        /// negative): the strip fills a wider area than it shows so you can drag to look around and nothing pops in.
        /// Layers with a building kit return nothing here either: their streets live in <see cref="ParallaxSimulation"/>.
        /// </summary>
        /// <param name="shift">Shows another stretch of the same endless layer (pixels along it).</param>
        public void GetPlacements(ParallaxLayerDef layer, float groundScroll, float time, float xMin, float xMax, float viewHeight,
            List<ParallaxPlacement> results, float shift = 0f)
        {
            float viewWidth = xMax;
            results.Clear();
            if (layer == null || !layer.enabled || layer.sprite == null || layer.buildings != null) return;
            bool animate = layer.pick == ParallaxPickMode.Animate && layer.VariantCount > 1;

            if (layer.mode == ParallaxLayerMode.Stretch)
            {
                results.Add(new ParallaxPlacement
                {
                    X = xMin, Y = layer.y, Width = viewWidth - xMin, Height = Mathf.Max(1f, viewHeight - layer.y),
                    Variant = animate ? layer.AnimFrame(time, 0f) : 0,
                    AnimTime = time,
                });
                return;
            }
            if (layer.mode == ParallaxLayerMode.Occasional || layer.mode == ParallaxLayerMode.Row) return; // these live in ParallaxSimulation

            float scroll = LayerScroll(layer, groundScroll, time) + shift;
            if (layer.mode == ParallaxLayerMode.Tile && !layer.HasVariation)
            {
                Vector2 size = SpriteSize(layer);
                float step = Mathf.Max(1f, size.x + layer.gap);
                float first = Mathf.Floor((scroll + xMin) / step);
                float x = first * step - scroll;
                int index = (int)first;
                for (int guard = 0; x < viewWidth && guard < 512; guard++, index++, x += step)
                    results.Add(new ParallaxPlacement
                    {
                        X = x, Y = layer.y, Width = size.x, Height = size.y,
                        Flip = layer.flipAlternate && (index & 1) == 1,
                        Variant = animate ? layer.AnimFrame(time, layer.randomPhase ? Hash01(layer.seed, index) * layer.VariantCount : 0f) : 0,
                        AnimTime = time,
                        AnimPhase = Hash01(layer.seed + 101, index),
                        CopyId = index,
                        LayerX = index * step,
                    });
                return;
            }

            // Tile with variation, or Scatter: a seeded period of copies that repeats.
            PeriodCache cache = GetPeriod(layer);
            if (cache.Period <= 1f) return;
            float cycle = Mathf.Floor((scroll + xMin) / cache.Period);
            for (int c = 0; c < 64; c++)
            {
                float cycleIndex = cycle + c;
                float cycleBase = cycleIndex * cache.Period;
                float cycleStart = cycleBase - scroll;
                if (cycleStart > viewWidth) break;
                for (int i = 0; i < cache.Count; i++)
                {
                    PeriodItem it = cache.Items[i];
                    float x = cycleStart + it.Offset;
                    if (x > viewWidth) break;
                    if (x + it.Width < xMin) continue;
                    results.Add(new ParallaxPlacement
                    {
                        X = x, Y = layer.y + it.YOffset, Width = it.Width, Height = it.Height,
                        Flip = it.Flip, Shade = it.Shade,
                        Variant = animate ? layer.AnimFrame(time, it.Phase) : it.Variant,
                        AnimTime = time,
                        AnimPhase = it.AnimPhase,
                        CopyId = unchecked((int)cycleIndex * 4099 + i),
                        LayerX = cycleBase + it.Offset,
                    });
                }
            }
        }

        /// <summary>Deterministic 0..1 value for a seed and an index.</summary>
        public static float Hash01(int seed, int index)
        {
            unchecked
            {
                uint h = (uint)(seed * 73856093) ^ (uint)(index * 19349663) ^ 0x9E3779B9u;
                h ^= h >> 16; h *= 0x7feb352d; h ^= h >> 15; h *= 0x846ca68b; h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        private struct PeriodItem
        {
            public float Offset, Width, Height, YOffset, Shade, Phase, AnimPhase;
            public int Variant;
            public bool Flip;
        }

        private sealed class PeriodCache
        {
            public int Version = -1;
            public PeriodItem[] Items = new PeriodItem[0];
            public int Count;
            public float Period;
        }

        [NonSerialized] private Dictionary<ParallaxLayerDef, PeriodCache> periodCache = new Dictionary<ParallaxLayerDef, PeriodCache>();

        private PeriodCache GetPeriod(ParallaxLayerDef layer)
        {
            if (periodCache == null) periodCache = new Dictionary<ParallaxLayerDef, PeriodCache>();
            if (!periodCache.TryGetValue(layer, out PeriodCache cache))
            {
                cache = new PeriodCache();
                periodCache[layer] = cache;
            }
            if (cache.Version == version) return cache;

            cache.Version = version;
            int variants = layer.VariantCount;
            int baseCount = layer.mode == ParallaxLayerMode.Tile ? 32 : 16;
            // Sequences repeat cleanly: make the period a multiple of the sprite count (and even, for alternating flips).
            int count = layer.pick == ParallaxPickMode.Sequence && variants > 1 ? variants * Mathf.Max(1, Mathf.CeilToInt(baseCount / (float)variants)) : baseCount;
            if ((count & 1) == 1) count *= 2;
            if (cache.Items.Length < count) cache.Items = new PeriodItem[count];
            cache.Count = count;

            System.Random rng = new System.Random(layer.seed * 7919 + 17);
            bool animate = layer.pick == ParallaxPickMode.Animate;
            float minGap = layer.mode == ParallaxLayerMode.Tile ? layer.gap : Mathf.Max(1f, layer.gap);
            float maxGap = layer.mode == ParallaxLayerMode.Tile ? layer.gap : Mathf.Max(minGap, layer.gapMax);
            int last = -1;
            float x = 0f;
            for (int i = 0; i < count; i++)
            {
                int v = animate ? 0 : PickStateless(layer, rng, i, last);
                last = v;
                float s = 1f + (layer.scaleJitter > 0f ? ((float)rng.NextDouble() * 2f - 1f) * layer.scaleJitter : 0f);
                Vector2 size = SpriteSize(layer, v) * s;
                cache.Items[i] = new PeriodItem
                {
                    Offset = x,
                    Width = size.x,
                    Height = size.y,
                    Variant = v,
                    YOffset = layer.yJitter > 0f ? Mathf.Round(((float)rng.NextDouble() * 2f - 1f) * layer.yJitter) : 0f,
                    Shade = layer.shadeJitter > 0f ? ((float)rng.NextDouble() * 2f - 1f) * layer.shadeJitter : 0f,
                    Flip = layer.randomFlip ? rng.NextDouble() < 0.5 : layer.flipAlternate && (i & 1) == 1,
                    Phase = animate && layer.randomPhase ? (float)rng.NextDouble() * variants : 0f,
                    AnimPhase = Hash01(layer.seed + 101, i), // not from rng: keeps existing layouts unchanged
                };
                x += size.x + minGap + (float)rng.NextDouble() * (maxGap - minGap);
            }
            cache.Period = x;
            return cache;
        }

        private static int PickStateless(ParallaxLayerDef layer, System.Random rng, int index, int last)
        {
            int n = layer.VariantCount;
            if (n <= 1) return 0;
            switch (layer.pick)
            {
                case ParallaxPickMode.Sequence:
                    for (int k = 0; k < n; k++)
                    {
                        int v = (index + k) % n;
                        if (layer.Weight(v) > 0f) return v;
                    }
                    return 0;
                case ParallaxPickMode.NoRepeat:
                {
                    int v = layer.PickWeighted(rng.NextDouble());
                    for (int tries = 0; v == last && tries < 6; tries++) v = layer.PickWeighted(rng.NextDouble());
                    return v;
                }
                default:
                    return layer.PickWeighted(rng.NextDouble());
            }
        }
    }
}
