using System;
using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>A checkbox: an empty and a filled sprite on a button.</summary>
    public sealed class UiToggle : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image box;
        [SerializeField] private Sprite offSprite;
        [SerializeField] private Sprite onSprite;

        private Action onClick;
        private bool wired;

        public bool IsOn { get; private set; }

        public void Configure(Button btn, Image image, Sprite off, Sprite on)
        {
            button = btn; box = image; offSprite = off; onSprite = on;
        }

        public void Set(bool on, Action click, bool interactable = true)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            IsOn = on;
            onClick = click;
            if (!wired && button != null)
            {
                wired = true;
                button.onClick.AddListener(() => onClick?.Invoke());
            }
            if (button != null) button.interactable = interactable;
            Sprite s = on ? onSprite : offSprite;
            if (box != null && s != null && box.sprite != s) box.sprite = s;
            if (box != null) box.color = new Color(1f, 1f, 1f, interactable ? 1f : 0.5f);
        }

        public void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }
    }
}
