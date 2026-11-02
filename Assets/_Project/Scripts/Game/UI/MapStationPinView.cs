using System;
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
        [SerializeField] private UnityEngine.UI.Text cityNameLabel;

        public StationDef Station => station;
        public RectTransform PinRect => pinRect != null ? pinRect : (RectTransform)transform;
        public UnityEngine.UI.Button PinButton => pinButton;
        public UnityEngine.UI.Image PinIconImage => pinIconImage;
        public UnityEngine.UI.Text CityNameLabel => cityNameLabel;

        public void ConfigureReferences(StationDef def, RectTransform rect,
            UnityEngine.UI.Button btn, UnityEngine.UI.Image icon, UnityEngine.UI.Text lbl)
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

        public void RefreshLabel(int townLevel)
        {
            if (cityNameLabel == null || station == null) return;
            cityNameLabel.text = townLevel > 0 ? $"{station.DisplayName} [Lv.{townLevel}]" : station.DisplayName;
        }
    }
}
