using System;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// One box in the research grid (PF_TechSlotCard): frame sprite per state, model icon, name, a cost / time /
    /// status line and a progress bar while researching. Silhouette state shows a dark icon and "???".
    /// </summary>
    public sealed class TechSlotCard : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Button button;
        [SerializeField] private UnityEngine.UI.Image frame;
        [SerializeField] private UnityEngine.UI.Image icon;
        [SerializeField] private UnityEngine.UI.Image selectedOutline;
        [SerializeField] private UnityEngine.UI.Text title;
        [SerializeField] private UnityEngine.UI.Text status;
        [SerializeField] private UiBar progressBar;
        [SerializeField] private CanvasGroup group;

        [Header("Frame sprites per state")]
        [SerializeField] private Sprite lockedSprite;
        [SerializeField] private Sprite availableSprite;
        [SerializeField] private Sprite researchingSprite;
        [SerializeField] private Sprite researchedSprite;

        [Header("Silhouette")]
        [SerializeField] private Color silhouetteColor = new Color(0.08f, 0.07f, 0.10f, 1f);

        private Action onClick;
        private bool wired;

        public RectTransform Rect => (RectTransform)transform;

        public void Configure(UnityEngine.UI.Button btn, UnityEngine.UI.Image frameImg, UnityEngine.UI.Image iconImg,
            UnityEngine.UI.Image outline, UnityEngine.UI.Text titleText, UnityEngine.UI.Text statusText, UiBar bar,
            CanvasGroup canvasGroup, Sprite locked, Sprite available, Sprite researching, Sprite researched)
        {
            button = btn; frame = frameImg; icon = iconImg; selectedOutline = outline; title = titleText; status = statusText;
            progressBar = bar; group = canvasGroup;
            lockedSprite = locked; availableSprite = available; researchingSprite = researching; researchedSprite = researched;
        }

        public void SetClick(Action click)
        {
            onClick = click;
            if (wired || button == null) return;
            wired = true;
            button.onClick.AddListener(() => onClick?.Invoke());
        }

        public void Bind(TechSlotState state, string titleText, Sprite iconSprite, string statusText, float progress01, bool selected)
        {
            bool silhouette = state == TechSlotState.Silhouette;
            if (title != null) title.text = silhouette ? "???" : titleText;
            if (status != null) status.text = silhouette ? "" : statusText ?? "";

            if (icon != null)
            {
                icon.sprite = iconSprite;
                icon.enabled = iconSprite != null;
                icon.preserveAspect = true;
                icon.color = silhouette ? silhouetteColor : Color.white;
            }

            if (frame != null)
            {
                Sprite s;
                switch (state)
                {
                    case TechSlotState.Researched: s = researchedSprite; break;
                    case TechSlotState.Researching: s = researchingSprite; break;
                    case TechSlotState.Available: s = availableSprite; break;
                    default: s = lockedSprite; break;
                }
                if (s != null && frame.sprite != s) frame.sprite = s;
            }

            if (progressBar != null)
            {
                bool show = state == TechSlotState.Researching;
                if (progressBar.gameObject.activeSelf != show) progressBar.gameObject.SetActive(show);
                if (show) progressBar.SetValue(progress01);
            }

            if (selectedOutline != null && selectedOutline.gameObject.activeSelf != selected)
                selectedOutline.gameObject.SetActive(selected);
            if (group != null) group.alpha = state == TechSlotState.Locked ? 0.75f : 1f;
        }
    }
}
