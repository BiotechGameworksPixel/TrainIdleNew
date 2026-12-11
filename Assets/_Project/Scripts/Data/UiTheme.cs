using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>
    /// Every sprite slot and colour used by the widget UI, in one asset (Assets/_Project/Data/UiTheme.asset).
    /// Each slot points at its own PNG under Assets/_Project/Art/UI/Theme/, so art can be swapped per slot:
    /// replace the PNG, or point the slot at a different sprite. Nothing in the UI draws itself in code.
    /// Builder: TrainIdle ▸ UI ▸ Rebuild Widget UI.
    /// </summary>
    [CreateAssetMenu(menuName = "TrainIdle/UI Theme", fileName = "UiTheme")]
    public class UiTheme : ScriptableObject
    {
        [Header("Panels")]
        public Sprite panelFrame;
        public Sprite panelInset;
        public Sprite panelTitleTab;
        public Sprite panelCloseButton;
        public Sprite toastBackground;

        [Header("Buttons")]
        public Sprite buttonPrimary;
        public Sprite buttonSecondary;
        public Sprite buttonDanger;
        public Sprite buttonAccent;
        public Sprite buttonDisabled;

        [Header("Left rail (global)")]
        public Sprite railFrame;
        public Sprite railButton;
        public Sprite railButtonActive;
        public Sprite iconProfile;
        public Sprite iconShop;
        public Sprite iconQuests;
        public Sprite iconSettings;

        [Header("Window controls (desktop widget)")]
        [Tooltip("Hide the widget (to the tray / taskbar).")]
        public Sprite iconHide;
        [Tooltip("Lock: click-through everywhere except these buttons.")]
        public Sprite iconLock;
        [Tooltip("Pin: always on top.")]
        public Sprite iconPin;

        [Header("Train rail (current train)")]
        public Sprite iconInventory;
        public Sprite iconTrain;
        public Sprite iconFreeSlot;
        public Sprite iconSwitchTrain;
        public Sprite badge;

        [Header("Research / tech tree")]
        public Sprite iconResearch;
        [Tooltip("Small arrow on the Fleet rail button: cycles to the next train line.")]
        public Sprite iconCycleTrain;
        [Tooltip("Box frame per state: locked (or silhouette), available, researching, researched.")]
        public Sprite techCardLocked;
        public Sprite techCardAvailable;
        public Sprite techCardResearching;
        public Sprite techCardResearched;
        [Tooltip("Outline drawn over the selected box.")]
        public Sprite techCardSelected;
        [Tooltip("Required-prerequisite line, highlighted line (parent researched), and 'any of' (dotted, tiled) line.")]
        public Sprite techConnector;
        public Sprite techConnectorActive;
        public Sprite techConnectorAnyOf;
        [Tooltip("Frame around an era (like HOI4's 'Jet Engines' box). Tinted per era.")]
        public Sprite techEraFrame;
        [Tooltip("Column header behind each lane title. Tinted per lane.")]
        public Sprite techLaneHeader;

        [Header("Lists, slots & bars")]
        public Sprite listRow;
        public Sprite listRowHighlight;
        public Sprite itemSlot;
        public Sprite barBackground;
        public Sprite barFillCondition;
        public Sprite barFillProgress;
        public Sprite barFillDeliveries;
        public Sprite barFillMaterials;
        public Sprite barFillOverload;
        public Sprite barMarker;

        [Header("Map device")]
        public Sprite mapRouteIcon;
        public Sprite mapMoneyTab;
        public Sprite mapScreen;
        public Sprite mapTrackLine;
        public Sprite mapRouteHighlight;

        [Header("Control panel (decoration for now)")]
        public Sprite controlPanelBody;
        public Sprite controlPanelSlider;
        public Sprite controlPanelLamp;
        public Sprite controlPanelGauge;
        public Sprite controlPanelLever;

        [Header("World strip & backdrop")]
        public Sprite stripBottomBar;
        public Sprite stripBallast;
        public Sprite skyStar;

        [Header("Text")]
        public Font font;
        public Color textMain = new Color(0.95f, 0.93f, 0.90f, 1f);
        public Color textMuted = new Color(0.81f, 0.78f, 0.85f, 1f);
        public Color textAccent = new Color(1.00f, 0.76f, 0.48f, 1f);
        public Color textGood = new Color(0.55f, 0.86f, 0.60f, 1f);
        public Color textBad = new Color(1.00f, 0.60f, 0.54f, 1f);
    }
}
