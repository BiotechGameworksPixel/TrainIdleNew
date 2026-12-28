using System;
using TrainIdle.Data;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Editable world-strip prefab component for clickable trackside ground pickups (PF_GroundPickupView).
    /// Placed inside PF_BottomTrainStrip so you can style its crate sprite, callout badge, and click target.
    /// </summary>
    public sealed class GroundPickupVisualView : MonoBehaviour
    {
        [Header("Pickup Visual References")]
        [SerializeField] private RectTransform rootRect;
        [SerializeField] private UnityEngine.UI.Button pickupButton;
        [SerializeField] private UnityEngine.UI.Image crateSpriteImage;
        [SerializeField] private UnityEngine.UI.Image itemIconOverlay;
        [SerializeField] private UnityEngine.UI.Image badgeBackground;
        [SerializeField] private UnityEngine.UI.Text promptLabel;

        public RectTransform RootRect => rootRect != null ? rootRect : (rootRect = GetComponent<RectTransform>());
        public UnityEngine.UI.Button PickupButton => pickupButton;
        public UnityEngine.UI.Image CrateSpriteImage => crateSpriteImage;
        public UnityEngine.UI.Text PromptLabel => promptLabel;

        public void ConfigureReferences(
            RectTransform root,
            UnityEngine.UI.Button button,
            UnityEngine.UI.Image crateImg,
            UnityEngine.UI.Image iconOverlay,
            UnityEngine.UI.Image badgeBg,
            UnityEngine.UI.Text label)
        {
            rootRect = root;
            pickupButton = button;
            crateSpriteImage = crateImg;
            itemIconOverlay = iconOverlay;
            badgeBackground = badgeBg;
            promptLabel = label;
        }

        public void BindClick(Action onClick)
        {
            if (pickupButton == null) return;
            pickupButton.onClick.RemoveAllListeners();
            if (onClick != null) pickupButton.onClick.AddListener(() => onClick());
        }

        public void ApplyPickup(ResourceDef resource, long amount)
        {
            if (resource == null) return;

            if (promptLabel != null)
                promptLabel.text = $"★ {amount}x {resource.DisplayName}";

            if (itemIconOverlay != null)
            {
                bool hasIcon = resource.Icon != null;
                itemIconOverlay.gameObject.SetActive(hasIcon);
                if (hasIcon)
                {
                    itemIconOverlay.sprite = resource.Icon;
                    itemIconOverlay.color = resource.IconTint;
                    itemIconOverlay.preserveAspect = true;
                }
            }
        }
    }
}
