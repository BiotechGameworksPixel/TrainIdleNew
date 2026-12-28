using TMPro;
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
        [Tooltip("Plate with the station's name. Switched off in the scene (Sarp, 28 Dec): turn the object on to see names again.")]
        [SerializeField] private UnityEngine.UI.Image signBackground;
        [SerializeField] private TMP_Text signLabel;

        private StationDef lastStation;
        private float signWidth; // the widest it may get: as made in the prefab

        public RectTransform RootRect => rootRect != null ? rootRect : (RectTransform)transform;
        public UnityEngine.UI.Image BuildingImage => buildingImage;
        public TMP_Text SignLabel => signLabel;

        /// <summary>Top edge of the name sign above the building's foot (0 without a sign, or with the sign switched off).</summary>
        public float SignTop
        {
            get
            {
                if (signBackground == null || !signBackground.gameObject.activeSelf) return 0f;
                RectTransform s = signBackground.rectTransform;
                return s.anchorMin.y * RootRect.rect.height + s.anchoredPosition.y + s.rect.height * (1f - s.pivot.y);
            }
        }

        public void ConfigureReferences(RectTransform root, UnityEngine.UI.Image building,
            UnityEngine.UI.Image signBg, TMP_Text signTxt)
        {
            rootRect = root;
            buildingImage = building;
            signBackground = signBg;
            signLabel = signTxt;
        }

        public void ApplyStation(StationDef station, string titleText)
        {
            if (signLabel != null && signLabel.text != titleText)
            {
                signLabel.text = titleText;
                // The plate is as wide as the name, so more of the building shows.
                if (signBackground != null)
                {
                    if (signWidth <= 0f) signWidth = signBackground.rectTransform.sizeDelta.x;
                    float edges = signBackground.rectTransform.rect.width - signLabel.rectTransform.rect.width;
                    float width = Mathf.Min(signWidth, Mathf.Ceil((signLabel.GetPreferredValues(titleText).x + edges + 6f) * 0.5f) * 2f);
                    signBackground.rectTransform.sizeDelta = new Vector2(width, signBackground.rectTransform.sizeDelta.y);
                }
            }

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
