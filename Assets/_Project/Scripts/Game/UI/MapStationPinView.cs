using System;
using TMPro;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Editable scene/prefab component for a city/station pin on the bottom-right mini-map (PF_MapStationPin).
    /// Drag pins in the Scene View and run "Save Scene Pin Positions To StationDef Assets" on MiniMapWidgetView!
    /// </summary>
    public sealed class MapStationPinView : MonoBehaviour
    {
        [Header("City / Station Data")]
        [SerializeField] private StationDef station;

        [Header("Pin Visual References")]
        [SerializeField] private RectTransform pinRect;
        [SerializeField] private UnityEngine.UI.Button pinButton;
        [SerializeField] private UnityEngine.UI.Image pinIconImage;
        [SerializeField] private TMP_Text cityNameLabel;
        [Tooltip("Pin of a station that isn't open yet. Empty = the normal pin, faded.")]
        [SerializeField] private Sprite lockedSprite;

        public StationDef Station => station;
        public RectTransform PinRect => pinRect != null ? pinRect : (RectTransform)transform;
        public UnityEngine.UI.Button PinButton => pinButton;
        public UnityEngine.UI.Image PinIconImage => pinIconImage;
        public TMP_Text CityNameLabel => cityNameLabel;

        public void ConfigureReferences(StationDef def, RectTransform rect,
            UnityEngine.UI.Button btn, UnityEngine.UI.Image icon, TMP_Text lbl)
        {
            station = def;
            pinRect = rect;
            pinButton = btn;
            pinIconImage = icon;
            cityNameLabel = lbl;
        }

        public void Bind(StationDef def, int townLevel, Action<StationDef> onClicked)
        {
            station = def;
            if (def == null) return;

            if (pinIconImage != null)
            {
                if (def.MapPinSprite != null)
                    pinIconImage.sprite = def.MapPinSprite;
                pinIconImage.color = def.MapPinColor;
            }

            RefreshLabel(townLevel);

            if (pinButton != null)
            {
                pinButton.onClick.RemoveAllListeners();
                if (onClicked != null)
                    pinButton.onClick.AddListener(() => onClicked(def));
            }
        }

        private bool brief;

        /// <summary>Only the name, without its second line (level, price): a map seen from far away.</summary>
        public void SetBrief(bool on)
        {
            if (brief == on) return;
            brief = on;
            RefreshLabel(lastTownLevel);
        }

        private string lockTag;
        private int lastTownLevel;

        public void RefreshLabel(int townLevel)
        {
            lastTownLevel = townLevel;
            if (cityNameLabel == null || station == null) return;
            if (brief) { cityNameLabel.text = station.DisplayName; return; }
            if (!string.IsNullOrEmpty(lockTag))
                cityNameLabel.text = $"{station.DisplayName}\n({lockTag})";
            else
                cityNameLabel.text = townLevel > 0 ? $"{station.DisplayName}\nLv.{townLevel}" : station.DisplayName;
        }

        private bool dimmed;
        public bool IsLocked => dimmed;

        /// <summary>
        /// Shows a short tag after the station name, e.g. "Welfare 2" (locked) or "NEW +80%".
        /// <paramref name="dim"/> greys the pin out (locked stations). Pass null to clear.
        /// </summary>
        public void SetLocked(string tag, bool dim = true)
        {
            lockTag = tag;
            dimmed = tag != null && dim;
            float alpha = IsLocked && lockedSprite == null ? 0.4f : 1f;
            if (pinIconImage != null)
            {
                if (IsLocked && lockedSprite != null) pinIconImage.sprite = lockedSprite;
                else if (station != null && station.MapPinSprite != null) pinIconImage.sprite = station.MapPinSprite;
                Color c = station != null ? station.MapPinColor : pinIconImage.color;
                c.a *= alpha;
                pinIconImage.color = c;
            }
            if (cityNameLabel != null)
            {
                Color lc = cityNameLabel.color;
                lc.a = IsLocked ? 0.8f : 1f;
                cityNameLabel.color = lc;
            }
            RefreshLabel(lastTownLevel);
        }
    }
}
