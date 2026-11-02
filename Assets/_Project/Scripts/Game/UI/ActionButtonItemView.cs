using System;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Editable prefab component for shop wagon buttons (PF_ShopWagonButton) and route stop buttons (PF_RouteStopButton).
    /// </summary>
    public sealed class ActionButtonItemView : MonoBehaviour
    {
        [Header("Button References")]
        [SerializeField] private UnityEngine.UI.Button button;
        [SerializeField] private UnityEngine.UI.Image backgroundImage;
        [SerializeField] private UnityEngine.UI.Image iconImage;
        [SerializeField] private UnityEngine.UI.Text labelText;

        public UnityEngine.UI.Button Button => button;
        public UnityEngine.UI.Image BackgroundImage => backgroundImage;
        public UnityEngine.UI.Image IconImage => iconImage;
        public UnityEngine.UI.Text LabelText => labelText;

        public void ConfigureReferences(UnityEngine.UI.Button btn, UnityEngine.UI.Image bg,
            UnityEngine.UI.Image icon, UnityEngine.UI.Text lbl)
        {
            button = btn;
            backgroundImage = bg;
            iconImage = icon;
            labelText = lbl;
        }

        public void Bind(string text, Sprite optionalIcon, Action onClick)
        {
            if (labelText != null) labelText.text = text;
            if (iconImage != null)
            {
                iconImage.gameObject.SetActive(optionalIcon != null);
                if (optionalIcon != null)
                {
                    iconImage.sprite = optionalIcon;
                    iconImage.preserveAspect = true;
                }
            }

            if (button != null)
            {
                button.onClick.RemoveAllListeners();
                if (onClick != null) button.onClick.AddListener(() => onClick());
            }
        }
    }
}
