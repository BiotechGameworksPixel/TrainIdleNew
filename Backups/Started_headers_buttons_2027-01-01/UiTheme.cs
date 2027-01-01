using System;
using TMPro;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>The three looks of something clickable: at rest, mouse over it, held down.</summary>
    [Serializable]
    public struct UiStates
    {
        public Sprite normal;
        public Sprite hover;
        public Sprite pressed;

        public bool IsSet => normal != null;
    }

    /// <summary>A kind of important number: the colour of its text.</summary>
    [Serializable]
    public struct UiStat
    {
        public Color text;

        public UiStat(byte r, byte g, byte b)
        {
            text = new Color32(r, g, b, 0xFF);
        }
    }

    /// <summary>
    /// Every sprite slot and colour of the widget UI, in one asset (Assets/_Project/Data/UiTheme.asset).
    /// The slots point at the kit in Assets/_Project/Art/UINew (one art pixel = 2 UI units, so the sheets import at
    /// 50 pixels per unit) and at UINew/Extras for the few pieces the kit doesn't have yet.
    /// Swap art either way: draw over the PNG, or point a slot at another sprite and run
    /// TrainIdle ▸ UI ▸ Rebuild Widget UI (the prefabs keep their own copy of each sprite, so you can also just
    /// change it in the prefab).
    /// </summary>
    [CreateAssetMenu(menuName = "TrainIdle/UI Theme", fileName = "UiTheme")]
    public class UiTheme : ScriptableObject
    {
        [Header("Pixel size")]
        [Tooltip("Pixels Per Unit Multiplier of every kit image, the same number as on an Image. Lower = bigger pixels. " +
                 "Icons, buttons, rails and windows are sized to match: change it, then run TrainIdle ▸ UI ▸ Rebuild Widget UI.")]
        [Range(0.4f, 1.5f)] public float pixelsPerUnitMultiplier = 0.8f;

        /// <summary>
        /// UI units per art pixel of the kit: the canvas counts 100 pixels per unit, the sheets are imported at 50, so
        /// one art pixel is 2 units at a multiplier of 1 and 2.5 at 0.8.
        /// </summary>
        public float ArtPixel => 2f / Mathf.Max(0.1f, pixelsPerUnitMultiplier);

        [Header("Window")]
        [Tooltip("UIBase: icon plate top left, title band, content area.")]
        public Sprite panelFrame;
        [Header("Boards (behind each window; same layout and borders as UIBase, the grain repeats)")]
        [Tooltip("The manager's office: green rim, brass corners.")] public Sprite boardProfile;
        [Tooltip("Striped awning.")] public Sprite boardShop;
        [Tooltip("Cork notice board.")] public Sprite boardQuests;
        [Tooltip("Workshop steel.")] public Sprite boardSettings;
        [Tooltip("Freight crate.")] public Sprite boardInventory;
        [Tooltip("Locomotive red with a gold line.")] public Sprite boardFleet;
        [Tooltip("Parchment in brass, for the map and the route.")] public Sprite boardMap;
        [Tooltip("Drawing board, blueprint blue.")] public Sprite boardResearch;
        [Header("Window buttons and plates")]
        public UiStates closeButton;
        [Tooltip("The i beside the close button: starts the window's tour. 14 x 14 art pixels.")]
        public UiStates infoButton;
        [Tooltip("Copper plate with screws: money on the map, lane titles, messages.")]
        public Sprite namePlate;
        [Tooltip("The same plate in blue, for the less important one where two would show at the same time.")]
        public Sprite namePlateQuiet;
        [Tooltip("Behind the tooltips and the steps of a tour. Stretched by its borders.")]
        public Sprite tooltipPlate;

        [Header("Tour (what the i opens, on the tooltip plate)")]
        [Tooltip("Goes around what a step is about. See-through inside, stretched by its borders.")]
        public Sprite tourFrame;
        [Tooltip("From the plate to the frame, drawn pointing up.")]
        public Sprite tourPointer;
        public UiStates tourClose;

        [Header("Buttons")]
        [Tooltip("The yellow one: everything that costs money, such as wagons, locomotives, upgrades and research.")]
        public UiStates buttonBuy;
        [Tooltip("Claim, switched on, next.")]
        public UiStates buttonGo;
        [Tooltip("Everyday buttons: the light one, with a dark label.")]
        public UiStates buttonNeutral;
        [Tooltip("Opens another place, pointed like a signpost: research, other windows.")]
        public UiStates buttonOpen;
        [Tooltip("Tab of a window. Pressed = the open one.")]
        public UiStates buttonTab;
        [Tooltip("Filters, choices and switches, with round ends. Pressed = switched on.")]
        public UiStates buttonChoice;
        [Tooltip("The light one with an eye: shows the train of the line beside it (Profile).")]
        public UiStates buttonView;
        [Tooltip("Remove, sell, cancel.")]
        public UiStates buttonDanger;
        [Tooltip("The big orange one: a panel's main action. Drawn 19 art pixels high and at least 49 wide.")]
        public UiStates buttonMain;
        [Tooltip("The same orange as a small button (the answers of a decision).")]
        public UiStates buttonMainSmall;
        [Tooltip("Shown when a button can't be pressed right now.")]
        public Sprite buttonOff;
        [Tooltip("Square button: rails, map zoom, window buttons.")]
        public UiStates squareButton;
        public UiStates arrowLeft;
        public UiStates arrowRight;

        [Header("Checkbox, slider, scrollbar")]
        public Sprite checkboxOff;
        public Sprite checkboxOn;
        [Tooltip("Knob on a slider (the slider's track is the empty bar, its filled part the bar fill) and on every scrollbar.")]
        public UiStates sliderKnob;
        public Sprite scrollTrack;
        [Tooltip("Grip of the brake and speed levers. (The scrollbars use the slider knob.)")]
        public UiStates scrollHandle;
        [Tooltip("Round button under each lever of the console: puts the lever back to normal.")]
        public UiStates leverReset;
        [Tooltip("The horn on the console, 36 x 10 art pixels. No word on it.")]
        public UiStates hornButton;
        [Tooltip("The same while blowing it does something: the train is loading or about to arrive.")]
        public UiStates hornReady;
        [Tooltip("The speed meter at the bottom of the console, 38 x 15 art pixels: three dark digit places on the left, km/h on the right.")]
        public Sprite speedDisplay;
        [Tooltip("The speed meter's numbers, 0 to 9, 7 x 11 art pixels each.")]
        public Sprite[] speedDigits = new Sprite[0];

        [Header("Bars")]
        public Sprite barEmpty;
        public Sprite barFill;
        public Sprite barFillGood;
        public Sprite barFillInfo;
        public Sprite barFillBad;
        [Tooltip("Small line across a bar (cargo limit, condition floor).")]
        public Sprite barTick;

        [Header("Lists")]
        public Sprite row;
        public Sprite rowHighlight;
        [Tooltip("A page in the Settings: Sarp's border.")]
        public Sprite settingsTab;
        [Tooltip("The page that is open: the same border, lighter inside.")]
        public Sprite settingsTabPressed;
        [Tooltip("A setting. Square corners and a border of one pixel: the rows share it, so one line parts them.")]
        public Sprite settingsRow;
        public Sprite settingsRowHighlight;
        [Tooltip("A key of the keyboard (Settings, Controls). 15 x 16 art pixels with a free pixel all around; wider for longer names.")]
        public UiStates keyCap;
        [Tooltip("The same while it waits for the new key.")]
        public Sprite keyCapWaiting;
        [Tooltip("Plate behind a row's icon.")]
        public Sprite iconPlate;
        [Tooltip("White ring: picked or under the mouse.")]
        public Sprite outline;
        [Tooltip("Red exclamation mark: on a rail button, and over a train on the map that needs attention.")]
        public Sprite badge;

        [Header("Icons")]
        public Sprite iconProfile;
        public Sprite iconShop;
        public Sprite iconQuests;
        public Sprite iconSettings;
        public Sprite iconMap;
        public Sprite iconLines;
        public Sprite iconInventory;
        public Sprite iconResearch;

        [Header("Small signs")]
        public Sprite signPlus;
        public Sprite signMinus;
        public Sprite signFit;
        public Sprite signHide;
        public Sprite signLock;
        public Sprite signPin;
        [Tooltip("On the map device's button: only the map, in the corner.")]
        public Sprite signCorner;
        [Tooltip("On the same button in corner mode: back to the whole widget.")]
        public Sprite signFull;
        [Tooltip("On the button that turns a list's order around: smallest, or A, first.")]
        public Sprite signUp;
        [Tooltip("On the same button: biggest, or Z, first.")]
        public Sprite signDown;
        [Tooltip("The eye on the light button. Drawn in the button's own brown.")]
        public Sprite signView;
        [Tooltip("The pencil on the light button beside a line's name. The same brown.")]
        public Sprite signEdit;
        [Tooltip("The wrench on the blue button of a locomotive or wagon: opens its upgrades in the tech tree.")]
        public Sprite signWrench;
        [Tooltip("The field a name is typed in.")]
        public Sprite nameField;

        [Header("Console (bottom right) and left post")]
        [Tooltip("Column behind the rail buttons. The left rail uses it mirrored.")]
        public Sprite consoleRail;
        [Tooltip("Control panel column.")]
        public Sprite consoleControl;
        [Tooltip("The map device.")]
        public Sprite consoleMap;
        [Tooltip("The same device with a see-through screen, drawn over the map so its corners stay clean.")]
        public Sprite consoleMapRim;
        [Tooltip("Stands over the map device in corner mode, with the wear slider on it. 161 x 30 art pixels.")]
        public Sprite consoleHood;
        [Tooltip("Only the screen's rim, see-through inside: frame of the big map.")]
        public Sprite consoleScreen;

        [Header("Tech tree")]
        public Sprite techPlate;
        [Tooltip("Thin bar between two things that belong together.")]
        public Sprite pipe;
        [Tooltip("The board behind the tree, stretched by its borders.")]
        public Sprite treeBoard;
        [Tooltip("Pattern on the board, repeated. It moves with the tree. (The lines' colours are on PF_Panel_Research ▸ TreeGrid.)")]
        public Sprite treePattern;
        [Tooltip("On the box of a model that is locked.")]
        public Sprite techLock;
        [Tooltip("Frame round an era. Tinted per era.")]
        public Sprite eraFrame;

        [Header("Map lines")]
        public Sprite mapTrackLine;
        public Sprite mapRouteHighlight;

        [Header("World strip & backdrop")]
        public Sprite stripBottomBar;
        public Sprite stripBallast;
        public Sprite skyStar;

        [Header("Stats: one plate behind each group of them, and the colours of their texts on it")]
        [Tooltip("Stretched by its borders.")]
        public Sprite statGroup;
        [Tooltip("The greenish one: what a locomotive or wagon in the Shop can do, next to the other plate with what it takes.")]
        public Sprite statGroupOwn;
        [Tooltip("Small pictures in the texts: money, scrap_steel, brass_gears. Also the default sprite asset in TMP Settings, so every text finds them. Draw over Art/UINew/Extras/StatIcons.png to change them.")]
        public TMP_SpriteAsset statIcons;
        [Tooltip("Money coming in, bonuses and everything else that helps.")]
        public UiStat statGood = new UiStat(0x2F, 0x5E, 0x24);
        public UiStat statSpeed = new UiStat(0x2B, 0x4A, 0x86);
        [Tooltip("Seats, cargo room, wagons.")]
        public UiStat statRoom = new UiStat(0x6A, 0x37, 0x68);
        [Tooltip("Materials and money something takes.")]
        public UiStat statCost = new UiStat(0x6E, 0x41, 0x10);
        [Tooltip("What hurts, and materials you don't have enough of.")]
        public UiStat statBad = new UiStat(0x9A, 0x1F, 0x1C);
        [Tooltip("Counts and progress.")]
        public UiStat statPlain = new UiStat(0x2E, 0x1E, 0x29);
        public UiStat statXp = new UiStat(0x15, 0x60, 0xA0);
        [Tooltip("The word in front of a box: Takes, Pays.")]
        public UiStat statLead = new UiStat(0x6A, 0x2A, 0x12);

        [Tooltip("The word \"Tier 0\", \"Tier 1\", ... on a Shop card. A higher tier than there are colours gets the last one.")]
        public Color[] tierText =
        {
            new Color32(0x2E, 0x1E, 0x29, 0xFF), new Color32(0x2C, 0x6A, 0x1E, 0xFF), new Color32(0x1F, 0x4F, 0xA3, 0xFF),
            new Color32(0x7A, 0x24, 0x86, 0xFF), new Color32(0x9C, 0x36, 0x08, 0xFF),
        };

        /// <summary>The looks in the order of StatKind.</summary>
        public UiStat[] StatLooks => new[] { statGood, statSpeed, statRoom, statCost, statBad, statPlain, statXp, statLead };

        [Header("Text")]
        [Tooltip("TextMeshPro font of titles, headings, names, buttons and plates. To use another pixel font: TrainIdle ▸ UI ▸ Pixel Font.")]
        public TMP_FontAsset font;
        [Tooltip("The same font with a dark shadow below right: light text on buttons and metal.")]
        public Material fontEdge;
        [Tooltip("The same font with a dark line all around: text straight on the scenery or the map.")]
        public Material fontOutline;
        [Tooltip("The same font with a white line all around, one font pixel wide with square corners: window titles and headings.")]
        public Material fontContour;
        [Tooltip("TextMeshPro font of descriptions, values, hints and messages: a thinner one. Empty = the font above.")]
        public TMP_FontAsset textFont;
        public Material textFontEdge;
        public Material textFontOutline;
        public Material textFontContour;
        [Tooltip("Normal text: size of one font pixel in art pixels of the kit. 0.8 is 3 screen pixels where the kit has 3.75 or 4 (UI size 150%), 2 where it has 2.5 or 3.")]
        [Range(0.25f, 2f)] public float textPixel = 0.8f;
        [Tooltip("Window titles: size of one font pixel in art pixels. 1 = the same pixels as the kit; a little more so it isn't rounded down between two UI sizes.")]
        [Range(0.25f, 2f)] public float titlePixel = 16f / 15f;
        [Tooltip("Window titles and headings, inside their white contour.")]
        public Color textTitle = new Color32(0xA3, 0x4A, 0x16, 0xFF);
        [Tooltip("Contour round window titles and headings.")]
        public Color textContour = Color.white;
        [Tooltip("On the paper-coloured surfaces.")]
        public Color textMain = new Color32(0x2E, 0x1E, 0x29, 0xFF);
        public Color textMuted = new Color32(0x40, 0x2D, 0x37, 0xFF);
        public Color textAccent = new Color32(0x6A, 0x2A, 0x12, 0xFF);
        [Tooltip("On buttons, metal plates and the console.")]
        public Color textLight = new Color32(0xFF, 0xFA, 0xF0, 0xFF);
        public Color textLightMuted = new Color32(0xE6, 0xDC, 0xE4, 0xFF);
        [Tooltip("Edge behind light text.")]
        public Color textEdge = new Color32(0x24, 0x18, 0x26, 0xFF);
        [Tooltip("On a button that can't be pressed.")]
        public Color textOff = new Color32(0x5F, 0x4A, 0x48, 0xFF);
        [Tooltip("On the yellow buy buttons.")]
        public Color textOnBuy = new Color32(0x2E, 0x1E, 0x29, 0xFF);
        [Tooltip("On the copper name plate.")]
        public Color textOnPlate = new Color32(0x2A, 0x12, 0x18, 0xFF);
    }
}
