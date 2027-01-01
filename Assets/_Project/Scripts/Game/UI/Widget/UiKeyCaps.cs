using System;
using TMPro;
using TrainIdle.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The keys of an action, drawn as the caps of a keyboard ("Ctrl" "Alt" "W"), from the right. Together they are one
    /// button: a click starts waiting for another key. Only in PF_SettingsRow.
    /// </summary>
    public sealed class UiKeyCaps : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        [Tooltip("One per key, left to right. Unused ones are hidden.")]
        [SerializeField] private Image[] caps = new Image[0];
        [Tooltip("The label on each cap.")]
        [SerializeField] private TMP_Text[] labels = new TMP_Text[0];
        [SerializeField] private UiStates look;
        [Tooltip("The single cap shown while it waits for a key.")]
        [SerializeField] private Sprite waitingLook;
        [SerializeField] private Color labelColor = Color.black;
        [SerializeField] private Color waitingLabelColor = Color.white;

        [Header("Sizes in UI units")]
        [SerializeField] private float artPixel = 2.5f;
        [Tooltip("Narrowest cap: a single letter.")]
        [SerializeField] private float leastWidth = 37.5f;
        [Tooltip("Cap left and right of its label, together.")]
        [SerializeField] private float aroundLabel = 25f;

        /// <summary>All caps together, in UI units.</summary>
        public float Width => ((RectTransform)transform).sizeDelta.x;

        private Action onClick;
        private bool over, held, waiting;

        public void Configure(Image[] keyCaps, TMP_Text[] keyLabels, UiStates states, Sprite waitingSprite, Color text, Color textWaiting,
            float unitsPerArtPixel, float least, float around)
        {
            caps = keyCaps; labels = keyLabels; look = states; waitingLook = waitingSprite; labelColor = text; waitingLabelColor = textWaiting;
            artPixel = unitsPerArtPixel; leastWidth = least; aroundLabel = around;
        }

        /// <param name="keys">One label per cap.</param>
        /// <param name="isWaiting">The next key pressed counts: the caps light up.</param>
        public void Set(string[] keys, bool isWaiting, Action click)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            onClick = click;
            waiting = isWaiting;
            int count = Mathf.Min(keys != null ? keys.Length : 0, Mathf.Min(caps.Length, labels.Length));
            float x = 0f;
            for (int i = caps.Length - 1; i >= 0; i--)
            {
                if (caps[i] == null) continue;
                bool show = i < count;
                if (caps[i].gameObject.activeSelf != show) caps[i].gameObject.SetActive(show);
                if (!show) continue;
                if (labels[i].text != keys[i]) labels[i].text = keys[i];
                Color c = waiting ? waitingLabelColor : labelColor;
                if (labels[i].color != c) labels[i].color = c;
                float w = Mathf.Max(leastWidth, Mathf.Ceil((labels[i].preferredWidth + aroundLabel) / artPixel) * artPixel);
                RectTransform rt = caps[i].rectTransform;
                Vector2 size = new Vector2(w, rt.sizeDelta.y), pos = new Vector2(-x, rt.anchoredPosition.y);
                if (rt.sizeDelta != size) rt.sizeDelta = size;
                if (rt.anchoredPosition != pos) rt.anchoredPosition = pos;
                x += w;
            }
            RectTransform own = (RectTransform)transform;
            if (!Mathf.Approximately(own.sizeDelta.x, x)) own.sizeDelta = new Vector2(x, own.sizeDelta.y);
            Paint();
        }

        public void Hide()
        {
            over = held = false;
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        public void OnPointerEnter(PointerEventData e) { over = true; Paint(); }
        public void OnPointerExit(PointerEventData e) { over = held = false; Paint(); }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            held = true;
            Paint();
        }

        public void OnPointerUp(PointerEventData e) { held = false; Paint(); }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) onClick?.Invoke();
        }

        private void OnDisable() => over = held = false;

        private void Paint()
        {
            Sprite s = waiting && waitingLook != null ? waitingLook : held ? look.pressed : over ? look.hover : look.normal;
            if (s == null) return;
            foreach (Image cap in caps)
                if (cap != null && cap.sprite != s) cap.sprite = s;
            // The held cap is two art pixels lower, its label goes with it.
            float y = s == look.pressed && !waiting ? -artPixel : artPixel;
            foreach (TMP_Text label in labels)
                if (label != null && !Mathf.Approximately(label.rectTransform.anchoredPosition.y, y)) label.rectTransform.anchoredPosition = new Vector2(0f, y);
        }
    }
}
