using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Editable scene/prefab component for the station depot building in the bottom train strip.
    /// Automatically swaps building sprite per StationDef if assigned.
    /// </summary>
    public sealed class StationVisualView : MonoBehaviour
    {
        [Header("Station Depot References")]
        [SerializeField] private RectTransform rootRect;
        [SerializeField] private UnityEngine.UI.Image buildingImage;
        [SerializeField] private UnityEngine.UI.Image signBackground;
        [SerializeField] private UnityEngine.UI.Text signLabel;

        private StationDef lastStation;

        public RectTransform RootRect => rootRect != null ? rootRect : (RectTransform)transform;
        public UnityEngine.UI.Image BuildingImage => buildingImage;
        public UnityEngine.UI.Text SignLabel => signLabel;

        /// <summary>Top edge of the name sign above the building's foot (0 without a sign).</summary>
        public float SignTop
        {
            get
            {
                if (signBackground == null) return 0f;
                RectTransform s = signBackground.rectTransform;
                return s.anchorMin.y * RootRect.rect.height + s.anchoredPosition.y + s.rect.height * (1f - s.pivot.y);
            }
        }

        public void ConfigureReferences(RectTransform root, UnityEngine.UI.Image building,
            UnityEngine.UI.Image signBg, UnityEngine.UI.Text signTxt)
        {
            rootRect = root;
            buildingImage = building;
            signBackground = signBg;
            signLabel = signTxt;
        }

        public void ApplyStation(StationDef station, string titleText)
        {
            if (signLabel != null)
                signLabel.text = titleText;

            if (station == null || station == lastStation) return;
            lastStation = station;

            if (RootRect != null)
                RootRect.sizeDelta = station.BuildingSize;

            if (buildingImage != null)
            {
                if (station.BuildingSprite != null)
                    buildingImage.sprite = station.BuildingSprite;
                buildingImage.color = station.BuildingTint;
            }
        }
    }
}
