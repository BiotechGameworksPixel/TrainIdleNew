using UnityEngine;
using UnityEngine.UI;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// Three small buttons above the left rail: hide (to the tray / taskbar), lock (click-through everything
    /// except these buttons) and pin (always on top). They stay clickable while the widget is locked, and in the
    /// Editor they stay visible while the widget is "hidden" so it can be brought back.
    /// Built by TrainIdle ▸ UI ▸ Rebuild Widget UI.
    /// </summary>
    public sealed class WindowControls : MonoBehaviour
    {
        [SerializeField] private Button hideButton;
        [SerializeField] private Button lockButton;
        [SerializeField] private Button pinButton;
        [SerializeField] private Image hideBackground;
        [SerializeField] private Image lockBackground;
        [SerializeField] private Image pinBackground;
        [SerializeField] private Sprite normalSprite;
        [SerializeField] private Sprite activeSprite;
        [SerializeField] private CanvasGroup group;

        public RectTransform Rect => (RectTransform)transform;

        public void Configure(Button hide, Button lockB, Button pin, Image hideBg, Image lockBg, Image pinBg, Sprite normal, Sprite active, CanvasGroup canvasGroup)
        {
            hideButton = hide; lockButton = lockB; pinButton = pin;
            hideBackground = hideBg; lockBackground = lockBg; pinBackground = pinBg;
            normalSprite = normal; activeSprite = active; group = canvasGroup;
        }

        private void Start()
        {
            if (group != null) group.ignoreParentGroups = true; // stays visible / clickable while the widget fades or hides
            Hook(hideButton, () => DesktopWidgetWindow.Instance?.ToggleVisible());
            Hook(lockButton, () => DesktopWidgetWindow.Instance?.ToggleLocked());
            Hook(pinButton, () => DesktopWidgetWindow.Instance?.ToggleAlwaysOnTop());
            if (DesktopWidgetWindow.Instance != null) DesktopWidgetWindow.Instance.StateChanged += Refresh;
            WidgetSettingsStore.Changed += OnSettings;
            Refresh();
        }

        private void OnDestroy()
        {
            if (DesktopWidgetWindow.Instance != null) DesktopWidgetWindow.Instance.StateChanged -= Refresh;
            WidgetSettingsStore.Changed -= OnSettings;
        }

        private static void Hook(Button b, UnityEngine.Events.UnityAction action)
        {
            if (b == null) return;
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(action);
        }

        private void OnSettings(WidgetSettings _) => Refresh();

        private void Refresh()
        {
            WidgetSettings s = WidgetSettingsStore.Current;
            DesktopWidgetWindow w = DesktopWidgetWindow.Instance;
            bool hidden = w != null && w.IsHidden;
            SetActive(hideBackground, hidden);
            SetActive(lockBackground, s.locked);
            SetActive(pinBackground, s.alwaysOnTop);
            // Locked or hidden: only these buttons remain, so keep them easy to see.
            if (group != null) group.alpha = 1f;
            // Players who turn the bar off can still use the tray icon or the hotkeys.
            bool show = s.showWindowControls || s.locked || hidden;
            if (gameObject.activeSelf != show) gameObject.SetActive(show);
        }

        private void SetActive(Image bg, bool on)
        {
            if (bg == null) return;
            Sprite sp = on && activeSprite != null ? activeSprite : normalSprite;
            if (sp != null && bg.sprite != sp) bg.sprite = sp;
        }
    }
}
