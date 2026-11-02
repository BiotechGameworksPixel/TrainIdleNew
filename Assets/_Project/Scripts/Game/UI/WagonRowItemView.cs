using System;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Editable prefab component for one attached wagon row in the management drawer (PF_WagonListRow).
    /// </summary>
    public sealed class WagonRowItemView : MonoBehaviour
    {
        [Header("Row UI References")]
        [SerializeField] private UnityEngine.UI.Image rowBackground;
        [SerializeField] private UnityEngine.UI.Image wagonPreviewImage;
        [SerializeField] private UnityEngine.UI.Text infoLabel;
        [SerializeField] private UnityEngine.UI.Button upgradeButton;
        [SerializeField] private UnityEngine.UI.Text upgradeButtonLabel;
        [SerializeField] private UnityEngine.UI.Button sellButton;
        [SerializeField] private UnityEngine.UI.Text sellButtonLabel;

        public UnityEngine.UI.Image RowBackground => rowBackground;
        public UnityEngine.UI.Image WagonPreviewImage => wagonPreviewImage;
        public UnityEngine.UI.Text InfoLabel => infoLabel;
        public UnityEngine.UI.Button UpgradeButton => upgradeButton;
        public UnityEngine.UI.Text UpgradeButtonLabel => upgradeButtonLabel;
        public UnityEngine.UI.Button SellButton => sellButton;
        public UnityEngine.UI.Text SellButtonLabel => sellButtonLabel;

        public void ConfigureReferences(
            UnityEngine.UI.Image bg,
            UnityEngine.UI.Image preview,
            UnityEngine.UI.Text info,
            UnityEngine.UI.Button upBtn,
            UnityEngine.UI.Text upLbl,
            UnityEngine.UI.Button sBtn,
            UnityEngine.UI.Text sLbl)
        {
            rowBackground = bg;
            wagonPreviewImage = preview;
            infoLabel = info;
            upgradeButton = upBtn;
            upgradeButtonLabel = upLbl;
            sellButton = sBtn;
            sellButtonLabel = sLbl;
        }

        public void Bind(string info, Sprite previewSprite, Color previewTint,
            string upgradeText, bool canUpgrade, Action onUpgrade,
            string sellText, Action onSell)
        {
            if (infoLabel != null) infoLabel.text = info;

            if (wagonPreviewImage != null)
            {
                Sprite sp = previewSprite;
                wagonPreviewImage.gameObject.SetActive(sp != null);
                if (sp != null)
                {
                    wagonPreviewImage.sprite = sp;
                    wagonPreviewImage.color = previewTint;
                    wagonPreviewImage.preserveAspect = true;
                }
            }

            if (upgradeButtonLabel != null) upgradeButtonLabel.text = upgradeText;
            if (upgradeButton != null)
            {
                upgradeButton.interactable = canUpgrade;
                upgradeButton.onClick.RemoveAllListeners();
                if (onUpgrade != null) upgradeButton.onClick.AddListener(() => onUpgrade());
            }

            if (sellButtonLabel != null) sellButtonLabel.text = sellText;
            if (sellButton != null)
            {
                sellButton.onClick.RemoveAllListeners();
                if (onSell != null) sellButton.onClick.AddListener(() => onSell());
            }
        }
    }
}
