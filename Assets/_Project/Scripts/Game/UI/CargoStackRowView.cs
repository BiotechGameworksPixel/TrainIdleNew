using System;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Editable prefab component for one cargo or Universal Storage stack row (PF_CargoStackRow).
    /// </summary>
    public sealed class CargoStackRowView : MonoBehaviour
    {
        [Header("Row UI References")]
        [SerializeField] private UnityEngine.UI.Image rowBackground;
        [SerializeField] private UnityEngine.UI.Image iconImage;
        [SerializeField] private UnityEngine.UI.Text infoLabel;
        [SerializeField] private UnityEngine.UI.Button actionButton;
        [SerializeField] private UnityEngine.UI.Text actionButtonLabel;

        public UnityEngine.UI.Image RowBackground => rowBackground;
        public UnityEngine.UI.Image IconImage => iconImage;
        public UnityEngine.UI.Text InfoLabel => infoLabel;
        public UnityEngine.UI.Button ActionButton => actionButton;
        public UnityEngine.UI.Text ActionButtonLabel => actionButtonLabel;

        public void ConfigureReferences(
            UnityEngine.UI.Image bg,
            UnityEngine.UI.Image icon,
            UnityEngine.UI.Text info,
            UnityEngine.UI.Button btn,
            UnityEngine.UI.Text btnLbl)
        {
            rowBackground = bg;
            iconImage = icon;
            infoLabel = info;
            actionButton = btn;
            actionButtonLabel = btnLbl;
        }

        public void Bind(
            string infoText,
            Sprite iconSprite,
            Color iconTint,
            Color rowTint,
            bool showAction,
            string actionText,
            bool actionInteractable,
            Action onAction)
        {
            if (rowBackground != null) rowBackground.color = rowTint;
            if (infoLabel != null) infoLabel.text = infoText;

            if (iconImage != null)
            {
                iconImage.gameObject.SetActive(iconSprite != null);
                if (iconSprite != null)
                {
                    iconImage.sprite = iconSprite;
                    iconImage.color = iconTint;
                    iconImage.preserveAspect = true;
                }
            }

            if (actionButton != null)
            {
                actionButton.gameObject.SetActive(showAction);
                actionButton.interactable = actionInteractable;
                actionButton.onClick.RemoveAllListeners();
                if (showAction && onAction != null)
                    actionButton.onClick.AddListener(() => onAction());
            }

            if (actionButtonLabel != null && showAction)
                actionButtonLabel.text = actionText;
        }
    }
}
