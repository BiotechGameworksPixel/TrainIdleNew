using System;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Editable prefab component for one active contract / quest row (PF_QuestRow).
    /// </summary>
    public sealed class QuestRowItemView : MonoBehaviour
    {
        [Header("Quest Row References")]
        [SerializeField] private UnityEngine.UI.Image rowBackground;
        [SerializeField] private UnityEngine.UI.Image iconImage;
        [SerializeField] private UnityEngine.UI.Text titleText;
        [SerializeField] private UnityEngine.UI.Text objectiveAndRewardText;
        [SerializeField] private RectTransform progressBarFill;
        [SerializeField] private UnityEngine.UI.Button claimButton;
        [SerializeField] private UnityEngine.UI.Text claimButtonLabel;

        public UnityEngine.UI.Image RowBackground => rowBackground;
        public UnityEngine.UI.Image IconImage => iconImage;
        public UnityEngine.UI.Text TitleText => titleText;
        public UnityEngine.UI.Text ObjectiveAndRewardText => objectiveAndRewardText;
        public RectTransform ProgressBarFill => progressBarFill;
        public UnityEngine.UI.Button ClaimButton => claimButton;
        public UnityEngine.UI.Text ClaimButtonLabel => claimButtonLabel;

        public void ConfigureReferences(
            UnityEngine.UI.Image bg,
            UnityEngine.UI.Image icon,
            UnityEngine.UI.Text title,
            UnityEngine.UI.Text details,
            RectTransform barFill,
            UnityEngine.UI.Button btn,
            UnityEngine.UI.Text btnLbl)
        {
            rowBackground = bg;
            iconImage = icon;
            titleText = title;
            objectiveAndRewardText = details;
            progressBarFill = barFill;
            claimButton = btn;
            claimButtonLabel = btnLbl;
        }

        public void Bind(
            string title,
            string details,
            Sprite icon,
            float progress01,
            bool canClaim,
            string buttonLabel,
            Color rowColor,
            Color buttonColor,
            Action onClaim)
        {
            if (rowBackground != null) rowBackground.color = rowColor;
            if (titleText != null) titleText.text = title;
            if (objectiveAndRewardText != null) objectiveAndRewardText.text = details;

            if (iconImage != null)
            {
                iconImage.gameObject.SetActive(icon != null);
                if (icon != null)
                {
                    iconImage.sprite = icon;
                    iconImage.preserveAspect = true;
                }
            }

            if (progressBarFill != null)
                progressBarFill.anchorMax = new Vector2(Mathf.Clamp01(progress01), 1f);

            if (claimButtonLabel != null)
                claimButtonLabel.text = buttonLabel;

            if (claimButton != null)
            {
                claimButton.interactable = canClaim;
                var img = claimButton.GetComponent<UnityEngine.UI.Image>();
                if (img != null) img.color = buttonColor;
                claimButton.onClick.RemoveAllListeners();
                if (canClaim && onClaim != null)
                    claimButton.onClick.AddListener(() => onClaim());
            }
        }
    }
}
