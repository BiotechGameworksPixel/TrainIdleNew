using System;
using TMPro;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Lightweight uGUI factory helpers for the editor builders. Texts are TextMeshPro, in the font set in
    /// Project Settings ▸ TextMesh Pro (the game's pixel font) until a builder gives them the theme's.
    /// </summary>
    public static class UiBuilder
    {
        public static RectTransform CreateRect(string name, Transform parent,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta, Vector2? pivot = null)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            return rt;
        }

        public static UnityEngine.UI.Image CreatePanel(string name, Transform parent, Color color,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta, Vector2? pivot = null,
            bool raycastTarget = true, Sprite sprite = null, bool sliced = false)
        {
            RectTransform rt = CreateRect(name, parent, anchorMin, anchorMax, anchoredPos, sizeDelta, pivot);
            UnityEngine.UI.Image img = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            if (sprite != null && sliced)
                img.type = UnityEngine.UI.Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = raycastTarget;
            return img;
        }

        public static TextMeshProUGUI CreateText(string name, Transform parent, string content,
            float fontSize, Color color, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            RectTransform rt = CreateRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            TextMeshProUGUI txt = rt.gameObject.AddComponent<TextMeshProUGUI>();
            txt.text = content;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = UiText.Align(alignment);
            txt.Wrapped();
            txt.parseCtrlCharacters = false; // a "\n" in a file path is not a new line
            txt.raycastTarget = false;
            return txt;
        }

        public static UnityEngine.UI.Button CreateButton(string name, Transform parent, string label,
            int fontSize, Color bgColor, Color textColor, Action onClick, out TextMeshProUGUI labelText,
            Sprite bgSprite = null, bool sliced = false)
        {
            UnityEngine.UI.Image bg = CreatePanel(name, parent, bgColor,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120f, 30f),
                sprite: bgSprite, sliced: sliced);

            UnityEngine.UI.Button btn = bg.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = bg;

            UnityEngine.UI.ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            cb.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            cb.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.65f);
            btn.colors = cb;

            labelText = CreateText("Label", bg.transform, label, fontSize, textColor, TextAnchor.MiddleCenter);
            labelText.rectTransform.offsetMin = new Vector2(6f, 2f);
            labelText.rectTransform.offsetMax = new Vector2(-6f, -2f);

            if (onClick != null) btn.onClick.AddListener(() => onClick());
            return btn;
        }

        public static RectTransform CreateLine(string name, Transform parent, Vector2 from, Vector2 to, float thickness, Color color)
        {
            Vector2 delta = to - from;
            float length = delta.magnitude;
            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;

            UnityEngine.UI.Image img = CreatePanel(name, parent, color,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                (from + to) * 0.5f, new Vector2(length, thickness),
                raycastTarget: false);
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
            return img.rectTransform;
        }
    }
}
